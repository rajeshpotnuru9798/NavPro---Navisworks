using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using CivilPro.Revizto;

namespace CivilPro.Commands
{
    internal sealed class ClashLocateRequest
    {
        public ReviztoClash Clash;public string[] Handles;public ClashPoint Point;public DrawingIdentity Drawing;public Action<string> Completed;
    }
    internal sealed class ClashMapRequest
    {
        public ClashSide Side;public DrawingIdentity Drawing;public Action<string> Completed;
    }
    internal sealed class ReviztoClashesControl : UserControl
    {
        private readonly Func<DrawingIdentity> identity;
        private readonly Action<ClashLocateRequest> locate;
        private readonly Action<ClashMapRequest> mapObject;
        private readonly ComboBox account=Choice(),project=Choice(),test=Choice(),statusFilter=Choice(),side=Choice();
        private readonly TextBox search=new TextBox{Dock=DockStyle.Fill},assignee=new TextBox{Width=140},discipline=new TextBox{Width=140};
        private readonly DataGridView grid=new DataGridView{Dock=DockStyle.Fill,ReadOnly=true,AllowUserToAddRows=false,AllowUserToDeleteRows=false,MultiSelect=false,SelectionMode=DataGridViewSelectionMode.FullRowSelect,VirtualMode=true,RowHeadersVisible=false,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.None};
        private readonly Label message=new Label{Dock=DockStyle.Fill,AutoEllipsis=true},scope=new Label{Dock=DockStyle.Fill,AutoEllipsis=true};
        private readonly ProgressBar progress=new ProgressBar{Dock=DockStyle.Fill};
        private readonly Button connect=Button("Connect…"),disconnect=Button("Disconnect"),refresh=Button("Refresh clashes"),cancel=Button("Cancel"),locateButton=Button("Locate object"),pointButton=Button("Zoom to clash XYZ"),mapA=Button("Map side A…"),mapB=Button("Map side B…"),load=Button("Load mapping"),save=Button("Save mapping");
        private readonly TextBox scale=Number(),dx=Number("0"),dy=Number("0"),dz=Number("0"),yaw=Number("0");
        private readonly CheckBox alignmentConfirmed=new CheckBox{Text="I verified coordinate units, origin and rotation",AutoSize=true};
        private readonly ToolTip tips=new ToolTip();
        private readonly List<ReviztoClash> clashes=new List<ReviztoClash>();
        private List<ReviztoClash> visible=new List<ReviztoClash>();
        private readonly Dictionary<string,string> disciplines=new Dictionary<string,string>(StringComparer.Ordinal);
        private ClashMapping mapping;
        private ReviztoApiClient client;
        private CancellationTokenSource pending;
        private bool filling,busy;
        private string alignmentFingerprint;
        public ReviztoClashesControl(Func<DrawingIdentity> identity,Action<ClashLocateRequest> locate,Action<ClashMapRequest> mapObject)
        {
            this.identity=identity;this.locate=locate;this.mapObject=mapObject;Dock=DockStyle.Fill;
            var root=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=8,Padding=new Padding(8)};root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            foreach(int height in new[]{64,42,100,76,0,82,130,70})root.RowStyles.Add(new RowStyle(height==0?SizeType.Percent:SizeType.Absolute,height==0?100:height));Controls.Add(root);
            var header=new Panel{Dock=DockStyle.Fill};var title=new Label{Text="Revizto Clashes",Dock=DockStyle.Top,Height=30,Font=CivilPro.Ui.DialogTheme.CreateFont(15,FontStyle.Bold)};var subtitle=new Label{Text="Locate mapped objects • coordinate fallback • read-only review",Dock=DockStyle.Fill};header.Controls.Add(subtitle);header.Controls.Add(title);root.Controls.Add(header,0,0);
            root.Controls.Add(Flow(connect,disconnect,refresh,cancel),0,1);
            var selectors=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=3};selectors.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,75));selectors.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));for(int i=0;i<3;i++)selectors.RowStyles.Add(new RowStyle(SizeType.Percent,33.33F));
            Row(selectors,0,"Account",account);Row(selectors,1,"Project",project);Row(selectors,2,"Clash set",test);root.Controls.Add(selectors,0,2);
            var filters=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=2};filters.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,60));filters.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,40));filters.RowStyles.Add(new RowStyle(SizeType.Percent,50));filters.RowStyles.Add(new RowStyle(SizeType.Percent,50));
            filters.Controls.Add(search,0,0);filters.Controls.Add(statusFilter,1,0);filters.Controls.Add(Flow(new Label{Text="Assignee",AutoSize=true},assignee),0,1);filters.Controls.Add(Flow(new Label{Text="Discipline",AutoSize=true},discipline),1,1);root.Controls.Add(filters,0,3);
            statusFilter.Items.Add("All statuses");statusFilter.SelectedIndex=0;side.Items.AddRange(new[]{"Both sides","Side A","Side B"});side.SelectedIndex=0;side.Width=100;side.Dock=DockStyle.None;
            grid.Columns.Add(new DataGridViewLinkColumn{Name="ClashId",HeaderText="Clash ID",Width=90,TrackVisitedState=false});
            foreach(var column in new[]{new[]{"Status","Status"},new[]{"Name","Clash"},new[]{"ModelA","Model A"},new[]{"ModelB","Model B"},new[]{"Assignee","Assignee"},new[]{"Discipline","Discipline (mapping)"},new[]{"Match","Match / located side"}})grid.Columns.Add(new DataGridViewTextBoxColumn{Name=column[0],HeaderText=column[1],Width=column[0]=="Match"?260:140});
            grid.CellValueNeeded+=(_,e)=>{if(e.RowIndex>=0&&e.RowIndex<visible.Count)e.Value=Cell(visible[e.RowIndex],e.ColumnIndex);};grid.CellContentClick+=(_,e)=>{if(e.RowIndex>=0&&e.ColumnIndex==0)LocateSelected();};root.Controls.Add(grid,0,4);
            var matching=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=2};matching.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));matching.RowStyles.Add(new RowStyle(SizeType.Percent,50));matching.RowStyles.Add(new RowStyle(SizeType.Percent,50));matching.Controls.Add(Flow(side,locateButton,mapA,mapB),0,0);matching.Controls.Add(Flow(load,save),0,1);root.Controls.Add(matching,0,5);
            var coordinates=new GroupBox{Text="Clash coordinates — API feet → drawing units",Dock=DockStyle.Fill};var coord=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=3};coord.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));coord.RowStyles.Add(new RowStyle(SizeType.Absolute,36));coord.RowStyles.Add(new RowStyle(SizeType.Absolute,32));coord.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            coord.Controls.Add(Flow(Label("Scale"),scale,Label("dX"),dx,Label("dY"),dy,Label("dZ"),dz,Label("Z°"),yaw),0,0);coord.Controls.Add(alignmentConfirmed,0,1);coord.Controls.Add(Flow(pointButton),0,2);coordinates.Controls.Add(coord);root.Controls.Add(coordinates,0,6);
            var footer=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=3};footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));footer.RowStyles.Add(new RowStyle(SizeType.Absolute,15));footer.RowStyles.Add(new RowStyle(SizeType.Percent,50));footer.RowStyles.Add(new RowStyle(SizeType.Percent,50));footer.Controls.Add(progress,0,0);footer.Controls.Add(message,0,1);footer.Controls.Add(scope,0,2);root.Controls.Add(footer,0,7);
            CivilPro.Ui.DialogTheme.ApplyPalette(this,locateButton,connect);header.BackColor=CivilPro.Ui.DialogTheme.Brand;title.ForeColor=subtitle.ForeColor=Color.White;
            tips.SetToolTip(search,"Search clash ID/name or either source model.");tips.SetToolTip(discipline,"Matches explicit Discipline values in the loaded mapping. Revizto clash export does not supply a discipline field.");tips.SetToolTip(scale,"Multiply API feet by this scale, then rotate about Z and add dX/dY/dZ in drawing units. No CRS reprojection is performed.");tips.SetToolTip(mapA,"Explicitly associate the API's first recorded A-side object with a local model-space CAD entity. Mapping is a JSON sidecar; the DWG is not edited.");
            connect.Click+=async(_,__)=>{using(var settings=new ReviztoConnectionDialog())if(settings.ShowDialog(this)==DialogResult.OK){Disconnect();client=new ReviztoApiClient(settings.Settings);await Run(async token=>{Say("Complete Revizto sign-in and consent in your browser…");await client.SignInAsync(token);Fill(account,await client.AccountsAsync(token));await LoadProjects(token);});}};
            disconnect.Click+=(_,__)=>Disconnect();cancel.Click+=(_,__)=>CancelPending();refresh.Click+=async(_,__)=>await Run(LoadClashes);
            account.SelectedIndexChanged+=async(_,__)=>{if(!filling)await Run(LoadProjects);};project.SelectedIndexChanged+=async(_,__)=>{if(!filling)await Run(LoadTests);};test.SelectedIndexChanged+=async(_,__)=>{if(!filling)await Run(LoadClashes);};
            search.TextChanged+=(_,__)=>Filter();assignee.TextChanged+=(_,__)=>Filter();discipline.TextChanged+=(_,__)=>Filter();statusFilter.SelectedIndexChanged+=(_,__)=>{if(!filling)Filter();};
            locateButton.Click+=(_,__)=>LocateSelected();pointButton.Click+=(_,__)=>LocatePoint();mapA.Click+=(_,__)=>MapSelected(true);mapB.Click+=(_,__)=>MapSelected(false);load.Click+=(_,__)=>LoadMapping();save.Click+=(_,__)=>SaveMapping();
            foreach(var input in new[]{scale,dx,dy,dz,yaw})input.TextChanged+=(_,__)=>alignmentConfirmed.Checked=false;
            Say("Not connected. Use Connect to configure an approved Revizto OAuth app.");scope.Text="Model synchronization is not verified; use a publishing mapping or confirm exact A/B mappings.";SetBusy(false);InitializeUnits();
        }
        private static Label Label(string text)=>new Label{Text=text,AutoSize=true,Margin=new Padding(2,7,0,0)};
        private static TextBox Number(string value="")=>new TextBox{Text=value,Width=65};
        private static ComboBox Choice()=>new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Dock=DockStyle.Fill,DropDownWidth=450};
        private static Button Button(string text)=>new Button{Text=text,AutoSize=true};
        private static FlowLayoutPanel Flow(params Control[] controls){var flow=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=true,Margin=Padding.Empty};flow.Controls.AddRange(controls);return flow;}
        private static void Row(TableLayoutPanel root,int row,string title,Control control){root.Controls.Add(new Label{Text=title,AutoSize=true,Margin=new Padding(3,6,3,0)},0,row);root.Controls.Add(control,1,row);}
        private ReviztoChoice Selected(ComboBox box)=>box.SelectedItem as ReviztoChoice;
        private string ProjectId=>Selected(project)?.Uuid??throw new InvalidOperationException("Select a Revizto project first.");
        private ReviztoClash SelectedClash=>grid.CurrentCell!=null&&grid.CurrentCell.RowIndex<visible.Count?visible[grid.CurrentCell.RowIndex]:throw new InvalidOperationException("Select a clash first.");
        private void Say(string text){if(IsDisposed)return;if(InvokeRequired){BeginInvoke((Action)(()=>Say(text)));return;}message.Text=text;tips.SetToolTip(message,text);}
        private async Task Run(Func<CancellationToken,Task> action)
        {
            if(busy)return;pending=new CancellationTokenSource();SetBusy(true);
            try{await action(pending.Token);}catch(OperationCanceledException){Say("Cancelled. No drawing changes or partial clash list published.");}catch(Exception ex){Say(ex.Message);}finally{pending.Dispose();pending=null;if(!IsDisposed)SetBusy(false);}
        }
        private void SetBusy(bool value)
        {
            busy=value;foreach(var control in new Control[]{connect,disconnect,refresh,account,project,test,locateButton,pointButton,mapA,mapB,load,save})control.Enabled=!value;cancel.Enabled=value;
            refresh.Enabled=!value&&client!=null&&Selected(test)!=null;disconnect.Enabled=!value&&client!=null;
            progress.Style=value?ProgressBarStyle.Marquee:ProgressBarStyle.Continuous;
        }
        private IProgress<ReviztoProgress> Progress()=>new Progress<ReviztoProgress>(p=>{if(IsDisposed)return;progress.Style=p.Total>0?ProgressBarStyle.Continuous:ProgressBarStyle.Marquee;if(p.Total>0)progress.Value=Math.Min(100,(int)((long)p.Completed*100/p.Total));string eta=p.Completed>0?TimeSpan.FromSeconds(Math.Min(864000,p.Elapsed.TotalSeconds/p.Completed*Math.Max(0,p.Total-p.Completed))).ToString(@"hh\:mm\:ss"):"calculating";Say(p.Stage+" "+p.Completed+"/"+p.Total+" | elapsed "+p.Elapsed.ToString(@"hh\:mm\:ss")+" | remaining ≈ "+eta);});
        private void Fill(ComboBox combo,List<ReviztoChoice> choices){filling=true;try{combo.Items.Clear();combo.Items.AddRange(choices.Cast<object>().ToArray());combo.SelectedIndex=choices.Count>0?0:-1;}finally{filling=false;}}
        private void ClearClashes(){clashes.Clear();visible.Clear();grid.RowCount=0;alignmentConfirmed.Checked=false;}
        private async Task LoadProjects(CancellationToken token){ClearClashes();Fill(project,new List<ReviztoChoice>());Fill(test,new List<ReviztoChoice>());if(client==null||Selected(account)==null){Say("No accessible accounts. Check API access and account authorization.");return;}Fill(project,await client.ProjectsAsync(Selected(account).Uuid,token,Progress()));await LoadTests(token);}
        private async Task LoadTests(CancellationToken token){ClearClashes();Fill(test,new List<ReviztoChoice>());if(client==null||Selected(project)==null){Say("No accessible projects in this account.");return;}Fill(test,await client.TestsAsync(ProjectId,token,Progress()));await LoadClashes(token);}
        private async Task LoadClashes(CancellationToken token)
        {
            ClearClashes();if(client==null||Selected(test)==null){Say("No accessible clash sets in this project.");return;}
            var loaded=await client.ClashesAsync(ProjectId,Selected(test).Uuid,token,Progress());clashes.AddRange(loaded);
            filling=true;try{statusFilter.Items.Clear();statusFilter.Items.Add("All statuses");statusFilter.Items.AddRange(clashes.Select(c=>c.Status).Distinct().OrderBy(s=>s).Cast<object>().ToArray());statusFilter.SelectedIndex=0;}finally{filling=false;}
            Filter();InitializeUnits();Say("Loaded "+clashes.Count+" clashes. Click a clash ID to locate mapped A/B objects.");
        }
        private string Discipline(ClashSide item){string result;return item!=null&&disciplines.TryGetValue((item.Model??"")+"\n"+(item.ObjectId??""),out result)?result:"";}
        private void Filter(){string query=search.Text.Trim();visible=clashes.Where(c=>(query.Length==0||(c.Id+" "+c.Name+" "+c.A.Model+" "+c.B.Model).IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0)&&(statusFilter.SelectedIndex<=0||c.Status==statusFilter.SelectedItem.ToString())&&(assignee.Text.Length==0||c.Assignee.IndexOf(assignee.Text,StringComparison.OrdinalIgnoreCase)>=0)&&(discipline.Text.Length==0||(Discipline(c.A)+" "+Discipline(c.B)).IndexOf(discipline.Text,StringComparison.OrdinalIgnoreCase)>=0)).ToList();grid.RowCount=visible.Count;grid.Invalidate();}
        private object Cell(ReviztoClash clash,int column){switch(column){case 0:return string.IsNullOrEmpty(clash.Id)?"No number":clash.Id;case 1:return clash.Status;case 2:return clash.Name;case 3:return clash.A.Model;case 4:return clash.B.Model;case 5:return clash.Assignee;case 6:return Discipline(clash.A)+" / "+Discipline(clash.B);default:return clash.MatchStatus;}}
        private void QueueLocate(ClashLocateRequest request)
        {
            if(busy)throw new InvalidOperationException("Finish the current operation first.");
            var completed=request.Completed;SetBusy(true);cancel.Enabled=false;
            request.Completed=text=>{if(IsDisposed)return;SetBusy(false);completed?.Invoke(text);};
            try{locate(request);}catch{SetBusy(false);throw;}
        }
        private void QueueMap(ClashMapRequest request)
        {
            if(busy)throw new InvalidOperationException("Finish the current operation first.");
            var completed=request.Completed;SetBusy(true);cancel.Enabled=false;
            request.Completed=text=>{if(IsDisposed)return;SetBusy(false);completed?.Invoke(text);};
            try{mapObject(request);}catch{SetBusy(false);throw;}
        }
        private void LocateSelected()
        {
            try
            {
                var clash=SelectedClash;var drawing=identity();var handles=new List<string>();var notes=new List<string>();
                foreach(var item in new[]{new{Side=clash.A,Label="A",Enabled=side.SelectedIndex!=2},new{Side=clash.B,Label="B",Enabled=side.SelectedIndex!=1}}.Where(s=>s.Enabled))
                {try{var match=ClashMatchPolicy.Match(mapping,ProjectId,drawing,item.Side);if(match==null)notes.Add(item.Label+": no matching object");else{handles.Add(match.Handle);notes.Add(item.Label+": mapped");}}catch(Exception ex){notes.Add(item.Label+": "+ex.Message);}}
                if(handles.Count==0){clash.MatchStatus=string.Join("; ",notes);grid.Invalidate();throw new InvalidOperationException(clash.MatchStatus+". Map the object or use the explicit XYZ fallback.");}
                QueueLocate(new ClashLocateRequest{Clash=clash,Drawing=drawing,Handles=handles.Distinct(StringComparer.OrdinalIgnoreCase).ToArray(),Completed=text=>{clash.MatchStatus=string.Join("; ",notes)+" | "+text;grid.Invalidate();Say(clash.MatchStatus);}});
            }catch(Exception ex){Say(ex.Message);}
        }
        private static double Value(TextBox input){double value;if(!double.TryParse(input.Text,NumberStyles.Float,CultureInfo.InvariantCulture,out value)||!CoordinateAlignment.Finite(value))throw new ArgumentException("Enter finite coordinate numbers using a decimal point.");return value;}
        private void InitializeUnits(){try{var drawing=identity();alignmentFingerprint=drawing.Fingerprint;scale.Text=drawing.FeetToDrawingUnits>0?drawing.FeetToDrawingUnits.ToString("G17",CultureInfo.InvariantCulture):"";alignmentConfirmed.Checked=false;scope.Text=drawing.Name+" | units "+drawing.Units+" | model sync not independently verified";}catch(Exception ex){scope.Text=ex.Message;}}
        private void LocatePoint()
        {
            try{var clash=SelectedClash;var drawing=identity();if(drawing.Fingerprint!=alignmentFingerprint){InitializeUnits();throw new InvalidOperationException("Drawing changed. Recheck the coordinate alignment.");}var alignment=new CoordinateAlignment{Scale=Value(scale),OffsetX=Value(dx),OffsetY=Value(dy),OffsetZ=Value(dz),RotationDegrees=Value(yaw),Confirmed=alignmentConfirmed.Checked};QueueLocate(new ClashLocateRequest{Clash=clash,Drawing=drawing,Point=alignment.Transform(clash.Coordinates),Completed=text=>{clash.MatchStatus="Clash area only — "+text;grid.Invalidate();Say(clash.MatchStatus+" | coordinate source: "+clash.Coordinates.Source);}});}catch(Exception ex){Say(ex.Message);}
        }
        private void MapSelected(bool first)
        {
            try{var drawing=identity();var clash=SelectedClash;var item=first?clash.A:clash.B;if(string.IsNullOrEmpty(item.ObjectId)||string.IsNullOrEmpty(item.Model))throw new InvalidOperationException("The API has no recorded object/model for this side.");string projectId=ProjectId;
                if(mapping!=null&&(mapping.ProjectUuid!=projectId||mapping.DrawingFingerprint!=drawing.Fingerprint))throw new InvalidOperationException("Loaded mapping belongs to another drawing/project. Load the right map or disconnect and start a new session.");
                QueueMap(new ClashMapRequest{Side=item,Drawing=drawing,Completed=handle=>{if(string.IsNullOrEmpty(handle)){Say("Mapping cancelled.");return;}if(mapping==null)mapping=new ClashMapping{ProjectUuid=projectId,DrawingFingerprint=drawing.Fingerprint,PublishedProjectRevision=Selected(project)?.Revision};var previous=mapping.Entries.SingleOrDefault(e=>e.Model==item.Model&&e.ReviztoObjectId==item.ObjectId);if(previous!=null&&MessageBox.Show(this,"Replace the existing mapping for this model/object?","Confirm mapping",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;if(previous!=null)mapping.Entries.Remove(previous);mapping.Entries.Add(new ClashMappingEntry{Model=item.Model,ReviztoObjectId=item.ObjectId,Handle=handle,DrawingVersion=drawing.Version});Reindex();Say("Mapped side "+(first?"A":"B")+" to handle "+handle+". Save mapping to keep this sidecar; DWG unchanged.");}});
            }catch(Exception ex){Say(ex.Message);}
        }
        private void Reindex(){disciplines.Clear();if(mapping!=null)foreach(var item in mapping.Entries)disciplines[item.Model+"\n"+item.ReviztoObjectId]=item.Discipline??"";grid.Invalidate();}
        private void LoadMapping(){try{using(var picker=new OpenFileDialog{Filter="CivilPro mapping JSON|*.json",Title="Load publishing/object mapping"})if(picker.ShowDialog(this)==DialogResult.OK){var loaded=ClashMappingStore.Load(picker.FileName);mapping=loaded;Reindex();Say("Mapping loaded. Project, drawing fingerprint and per-object drawing version are checked when locating.");}}catch(Exception ex){Say(ex.Message);}}
        private void SaveMapping(){try{if(mapping==null)throw new InvalidOperationException("Map an object or load a mapping first.");using(var picker=new SaveFileDialog{Filter="CivilPro mapping JSON|*.json",DefaultExt="json",AddExtension=true,OverwritePrompt=true,FileName="CivilPro-Revizto-Mapping.json"})if(picker.ShowDialog(this)==DialogResult.OK){ClashMappingStore.Save(picker.FileName,mapping);Say("Mapping saved. No drawing or Revizto project was edited.");}}catch(Exception ex){Say(ex.Message);}}
        public void CancelPending(){pending?.Cancel();}
        private void Disconnect(){CancelPending();client?.Dispose();client=null;ClearClashes();mapping=null;Reindex();Fill(account,new List<ReviztoChoice>());Fill(project,new List<ReviztoChoice>());Fill(test,new List<ReviztoChoice>());Say("Disconnected. Tokens cleared from this session.");SetBusy(false);}
        protected override void Dispose(bool disposing){if(disposing){CancelPending();client?.Dispose();tips.Dispose();}base.Dispose(disposing);}
    }
}

