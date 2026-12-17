using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using CivilPro.Models;
using CivilPro.Services;
namespace CivilPro.Commands
{
    public sealed class PressurePipeGeneratorDialog : Form
    {
        private readonly PressureGeneratorService service;private readonly Document document;
        private readonly ComboBox source=Choice("SourceType"),network=Choice("TargetNetwork"),list=Choice("PartsList"),pipe=Choice("PipeSize"),bend=Choice("BendFitting"),outputLayer=Choice("OutputLayer");
        private readonly CheckBox followSurface=new CheckBox{Name="FollowSurface",Text="Enable surface-based crown-cover routing",AutoSize=true};
        private readonly ComboBox surface=Choice("RoutingSurface");
        private readonly NumericUpDown cover=RoutingNumber("SurfaceCover",.9M),outside=RoutingNumber("OutsideDiameter",.3M),spacing=RoutingNumber("SurfaceSpacing",5M),curveTolerance=RoutingNumber("CurveTolerance",.02M);
        private static NumericUpDown RoutingNumber(string name,decimal value)=>new NumericUpDown{Name=name,Value=value,Minimum=.000001M,Maximum=100000M,DecimalPlaces=6,Dock=DockStyle.Fill};
        private readonly TextBox name=new TextBox{Name="NetworkName",Text="CivilPro Pressure Network",Dock=DockStyle.Fill};
        private readonly NumericUpDown maximum=new NumericUpDown{Name="MaximumDeflection",DecimalPlaces=3,Minimum=0,Maximum=15,Value=3,Width=90},elevation=new NumericUpDown{Name="AlignmentElevation",DecimalPlaces=3,Minimum=-10000000,Maximum=10000000,Width=115};
        private readonly NumericUpDown offset=new NumericUpDown{Name="VerticalOffset",DecimalPlaces=3,Minimum=-1000000,Maximum=1000000,Width=100};
        private readonly CheckBox reverse=new CheckBox{Name="ReverseDirection",Text="Reverse route direction",AutoSize=true},selectCreated=new CheckBox{Name="SelectCreated",Text="Select created parts on completion",Checked=true,AutoSize=true};
        private readonly Button select=new Button{Name="SelectSources",Text="Select objects…",AutoSize=true},previewButton=new Button{Name="Preview",Text="Review / Preview",AutoSize=true},generate=new Button{Name="Generate",Text="Generate network",AutoSize=true},close=new Button{Name="Close",Text="Close",AutoSize=true};
        private readonly Label selected=new Label{Name="SourceCount",Text="No source objects selected",AutoSize=true},stage=new Label{Name="Stage",Dock=DockStyle.Fill,AutoEllipsis=true},time=new Label{Name="ElapsedEstimate",Dock=DockStyle.Fill,AutoEllipsis=true};
        private readonly ProgressBar progress=new ProgressBar{Name="Progress",Dock=DockStyle.Fill};
        private readonly DataGridView grid=new DataGridView{Name="RoutePreview",Dock=DockStyle.Fill,ReadOnly=true,AllowUserToAddRows=false,AllowUserToDeleteRows=false,RowHeadersVisible=false,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill};
        private readonly Label note=new Label{Name="Limitations",Dock=DockStyle.Fill,Text="Part-based connected routes; sources retained. Alignments use the explicit centreline elevation entered. No profile following, tees, endpoint tie-ins or automatic save. Catalog bend angle must match the 3D turn; unsupported geometry blocks the whole batch."};
        private readonly ToolTip tips=new ToolTip();private ObjectId[] sources=new ObjectId[0];private List<PressureRoute> preview;
        private bool filling,busy,completed;
        public PressurePipeGeneratorDialog(PressureGeneratorService service,Document document,PressureGeneratorCatalog catalog)
        {
            this.service=service;this.document=document;cover.Minimum=0;
            Text="CivilPro — Pressure Pipe Generator";ClientSize=new Size(1040,800);MinimumSize=new Size(1020,900);StartPosition=FormStartPosition.CenterParent;Font=CivilPro.Ui.DialogTheme.CreateFont(9);
            var root=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=8,Padding=new Padding(14)};root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            foreach(int h in new[]{52,90,108,132,0,64,76,42})root.RowStyles.Add(new RowStyle(h==0?SizeType.Percent:SizeType.Absolute,h==0?100:h));Controls.Add(root);
            var first=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=3,RowCount=1};first.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,240));first.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,150));first.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));first.Controls.Add(source,0,0);first.Controls.Add(select,1,0);first.Controls.Add(selected,2,0);root.Controls.Add(first,0,0);
            var networks=Rows("Destination pressure network",2);AddRow(networks,0,"Network",network);AddRow(networks,1,"New network name",name);root.Controls.Add(networks.Parent,0,1);
            var parts=Rows("Catalog parts — available pressure parts lists in this drawing",3);AddRow(parts,0,"Parts list",list);AddRow(parts,1,"Pipe size / material",pipe);AddRow(parts,2,"Bend fitting",bend);root.Controls.Add(parts.Parent,0,2);
            var values=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false};values.Controls.AddRange(new Control[]{TextLabel("Maximum Deflection (°)"),maximum,TextLabel("Alignment centreline Z ("+catalog.Units+")"),elevation});            var options=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=3};options.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));options.RowStyles.Add(new RowStyle(SizeType.Absolute,42));options.RowStyles.Add(new RowStyle(SizeType.Absolute,42));options.RowStyles.Add(new RowStyle(SizeType.Percent,100));options.Controls.Add(values,0,0);
            var placement=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false};placement.Controls.AddRange(new Control[]{TextLabel("Vertical offset Z ("+catalog.Units+")"),offset,reverse,selectCreated});options.Controls.Add(placement,0,1);
            var layerRow=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2};layerRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,160));layerRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));layerRow.Controls.Add(TextLabel("New parts output layer"),0,0);layerRow.Controls.Add(outputLayer,1,0);options.Controls.Add(layerRow,0,2);root.Controls.Add(options,0,3);
            grid.Columns.Add("Source","Source");grid.Columns.Add("Pipes","Pipes");grid.Columns.Add("Arcs","Arcs");grid.Columns.Add("Bends","Bends");grid.Columns.Add("Status","Validation / proposed result");grid.Columns[0].FillWeight=25;foreach(int i in new[]{1,2,3})grid.Columns[i].FillWeight=6;grid.Columns[4].FillWeight=57;            var routeTabs=new TabControl{Dock=DockStyle.Fill};var routePage=new TabPage("Route preview");routePage.Controls.Add(grid);routeTabs.TabPages.Add(routePage);var surfacePage=new TabPage("Surface-Based Pressure Routing");var surfaceOptions=new TableLayoutPanel{Dock=DockStyle.Top,Height=292,ColumnCount=2,RowCount=7};surfaceOptions.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,300));surfaceOptions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));for(int r=0;r<7;r++)surfaceOptions.RowStyles.Add(new RowStyle(SizeType.Absolute,34));surfaceOptions.Controls.Add(followSurface,0,0);surfaceOptions.SetColumnSpan(followSurface,2);AddRow(surfaceOptions,1,"Ground surface",surface);AddRow(surfaceOptions,2,"Required crown cover (drawing units)",cover);AddRow(surfaceOptions,3,"Actual pipe OUTSIDE diameter (drawing units)",outside);AddRow(surfaceOptions,4,"Surface sampling interval",spacing);AddRow(surfaceOptions,5,"Plan curve chord tolerance",curveTolerance);surfaceOptions.Controls.Add(new Label{Text="Sampled 3D route; curves use explicit chord tolerance. No continuous-cover guarantee. Positive Z offsets are blocked. Match outside diameter to the catalog size.",Dock=DockStyle.Fill},0,6);surfaceOptions.SetColumnSpan(surfaceOptions.GetControlFromPosition(0,6),2);surfacePage.Controls.Add(surfaceOptions);routeTabs.TabPages.Add(surfacePage);root.Controls.Add(routeTabs,0,4);root.Controls.Add(note,0,5);
            var status=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=3};status.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));status.RowStyles.Add(new RowStyle(SizeType.Absolute,25));status.RowStyles.Add(new RowStyle(SizeType.Absolute,16));status.RowStyles.Add(new RowStyle(SizeType.Percent,100));status.Controls.Add(stage,0,0);status.Controls.Add(progress,0,1);status.Controls.Add(time,0,2);root.Controls.Add(status,0,6);
            var actions=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=System.Windows.Forms.FlowDirection.RightToLeft,WrapContents=false};actions.Controls.AddRange(new Control[]{close,generate,previewButton});root.Controls.Add(actions,0,7);CancelButton=close;AcceptButton=previewButton;
            outputLayer.Items.Add(new PressureGeneratorChoice{Name="<Use network layer defaults>"});outputLayer.Items.AddRange(catalog.Layers.OrderBy(l=>l.Name).Cast<object>().ToArray());outputLayer.SelectedIndex=0;
            surface.Items.AddRange(catalog.Surfaces.Cast<object>().ToArray());if(surface.Items.Count>0)surface.SelectedIndex=0;
            source.Items.AddRange(new object[]{"Polyline","Feature line","Alignment"});network.Items.Add(new PressureGeneratorChoice{Name="<Create new pressure network>"});network.Items.AddRange(catalog.Networks.Cast<object>().ToArray());list.Items.AddRange(catalog.Lists.Cast<object>().ToArray());
            source.SelectedIndexChanged+=(_,__)=>{sources=new ObjectId[0];selected.Text="No source objects selected";elevation.Enabled=source.SelectedIndex==2;InvalidateReview();};
            network.SelectedIndexChanged+=(_,__)=>{if(filling)return;bool create=network.SelectedIndex==0;name.Enabled=create;list.Enabled=create;if(!create){var target=(PressureGeneratorChoice)network.SelectedItem;list.SelectedItem=list.Items.Cast<PressureGeneratorChoice>().FirstOrDefault(x=>x.Id==target.PartsListId);}InvalidateReview();};
            list.SelectedIndexChanged+=(_,__)=>LoadParts();pipe.SelectedIndexChanged+=(_,__)=>InvalidateReview();bend.SelectedIndexChanged+=(_,__)=>InvalidateReview();name.TextChanged+=(_,__)=>InvalidateReview();maximum.ValueChanged+=(_,__)=>InvalidateReview();elevation.ValueChanged+=(_,__)=>InvalidateReview();
            offset.ValueChanged+=(_,__)=>InvalidateReview();reverse.CheckedChanged+=(_,__)=>InvalidateReview();selectCreated.CheckedChanged+=(_,__)=>InvalidateReview();outputLayer.SelectedIndexChanged+=(_,__)=>InvalidateReview();
            tips.SetToolTip(offset,"Centreline Z offset added to all source elevations, or to the entered alignment elevation. This is NOT cover depth.");tips.SetToolTip(outputLayer,"Only newly created pipes and fittings use this layer. Existing parts and network layer defaults are retained. Only visible, unlocked local layers are listed.");
            followSurface.CheckedChanged+=(_,__)=>InvalidateReview();surface.SelectedIndexChanged+=(_,__)=>InvalidateReview();foreach(var input in new[]{cover,outside,spacing,curveTolerance})input.ValueChanged+=(_,__)=>InvalidateReview();
            select.Click+=(_,__)=>Pick();previewButton.Click+=(_,__)=>Review();generate.Click+=(_,__)=>Generate();close.Click+=(_,__)=>Close();FormClosing+=(_,e)=>{if(busy)e.Cancel=true;};
            tips.SetToolTip(maximum,"Maximum joint deflection in degrees. Larger turns need the selected elbow. Catalog limits are checked too. This value does not change catalog standards.");tips.SetToolTip(bend,"Choose an elbow with matching diameter, joint end types and exact 3D bend angle. Each selected route uses this same elbow size.");tips.SetToolTip(elevation,"Alignments have no inherent vertical design. This version creates the alignment path at this explicit centreline elevation; existing profiles are not followed.");
            CivilPro.Ui.DialogTheme.Apply(this,"Pressure Pipe Generator","Polyline • Feature line • Alignment | catalog parts • preview • verified batch",generate);
            source.SelectedIndex=0;network.SelectedIndex=0;if(list.Items.Count>0)list.SelectedIndex=0;
            stage.Text=catalog.Lists.Count==0?"No pressure parts lists found. Configure the pressure catalog and add parts to a drawing parts list first.":"Choose source type, select objects, choose parts, then Review / Preview.";
            time.Text=string.IsNullOrEmpty(catalog.Warning)?"Cancellation is available before Generate. Native creation cannot safely be interrupted.":catalog.Warning;tips.SetToolTip(time,time.Text);UpdateActions();
        }
        private static ComboBox Choice(string name)=>new ComboBox{Name=name,Dock=DockStyle.Fill,DropDownStyle=ComboBoxStyle.DropDownList,DropDownWidth=1000};
        private static Label TextLabel(string text)=>new Label{Text=text,AutoSize=true,Margin=new Padding(3,7,8,0)};
        private static TableLayoutPanel Rows(string title,int count)
        {
            var box=new GroupBox{Text=title,Dock=DockStyle.Fill};var table=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=count};table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,160));table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));for(int i=0;i<count;i++)table.RowStyles.Add(new RowStyle(SizeType.Percent,100F/count));box.Controls.Add(table);return table;
        }
        private static void AddRow(TableLayoutPanel table,int row,string label,Control control){table.Controls.Add(TextLabel(label),0,row);table.Controls.Add(control,1,row);}
        private void InvalidateReview(){if(filling||busy)return;preview=null;grid.Rows.Clear();progress.Value=0;stage.Text="Selections changed — review before generating.";UpdateActions();}
        private void UpdateActions(){generate.Enabled=!busy&&!completed&&preview!=null&&preview.Count>0&&preview.All(r=>r.Error==null);previewButton.Enabled=!busy&&!completed&&sources.Length>0&&pipe.SelectedItem!=null;select.Enabled=!busy&&!completed;}
        private void LoadParts()
        {
            filling=true;try{pipe.Items.Clear();bend.Items.Clear();bend.Items.Add(new PressureGeneratorChoice{Name="<No elbow selected>"});var selectedList=list.SelectedItem as PressureGeneratorChoice;if(selectedList!=null){pipe.Items.AddRange(service.Parts(document,selectedList.Id,false).Cast<object>().ToArray());bend.Items.AddRange(service.Parts(document,selectedList.Id,true).Cast<object>().ToArray());}if(pipe.Items.Count>0)pipe.SelectedIndex=0;bend.SelectedIndex=0;}catch(System.Exception ex){stage.Text="Catalog inspection failed: "+ex.Message;}finally{filling=false;InvalidateReview();}
        }
        private void Pick()
        {
            try
            {
                using(document.Editor.StartUserInteraction(Handle))
                {
                    var result=document.Editor.GetSelection(new PromptSelectionOptions{MessageForAdding="\nSelect one or more "+source.Text+" objects for pressure pipe generation: "});
                    if(result.Status!=PromptStatus.OK){stage.Text="Selection cancelled; previous selection retained.";return;}
                    sources=result.Value.GetObjectIds().Distinct().ToArray();
                }
                selected.Text=sources.Length+" source object(s) selected";InvalidateReview();
            }catch(System.Exception ex){stage.Text="Selection failed: "+ex.Message;}
        }
        private PressureGeneratorSelection Selection()
        {
            var selectedList=list.SelectedItem as PressureGeneratorChoice??throw new ArgumentException("Choose a parts list.");var selectedPipe=pipe.SelectedItem as PressureGeneratorChoice??throw new ArgumentException("Choose a pipe size.");
            return new PressureGeneratorSelection{Sources=sources,NetworkId=(network.SelectedItem as PressureGeneratorChoice)?.Id??ObjectId.Null,PartsListId=selectedList.Id,SurfaceId=(surface.SelectedItem as PressureGeneratorChoice)?.Id??ObjectId.Null,OutputLayerId=(outputLayer.SelectedItem as PressureGeneratorChoice)?.Id??ObjectId.Null,PipeGuid=selectedPipe.Guid,BendGuid=(bend.SelectedItem as PressureGeneratorChoice)?.Guid,Settings=new PressureGeneratorSettings{SourceKind=(PressureSourceKind)source.SelectedIndex,FollowSurface=followSurface.Checked,SurfaceCover=(double)cover.Value,OutsideDiameter=(double)outside.Value,SampleSpacing=(double)spacing.Value,CurveTolerance=(double)curveTolerance.Value,VerticalOffset=(double)offset.Value,ReverseDirection=reverse.Checked,SelectCreatedParts=selectCreated.Checked,CreateNetwork=network.SelectedIndex==0,NewNetworkName=name.Text,AlignmentElevation=(double)elevation.Value,MaximumDeflectionDegrees=(double)maximum.Value}};
        }
        private void Review()
        {
            try{preview=service.Preview(document,Selection());grid.Rows.Clear();foreach(var route in preview){int row=grid.Rows.Add(route.Source,route.Segments.Count,route.Segments.Count(s=>s.IsArc),route.BendJoints.Count,route.Error??"Ready — connected part-based route; source retained");grid.Rows[row].DefaultCellStyle.ForeColor=route.Error==null?CivilPro.Ui.DialogTheme.Ink:Color.Firebrick;grid.Rows[row].Cells[4].ToolTipText=route.Error??"Bend angle, socket length and native connections are verified during generation; any failure rolls back the whole batch.";}int blocked=preview.Count(r=>r.Error!=null);stage.Text=blocked>0?blocked+" blocked source(s). Correct or reselect before generating; no partial batch.":preview.Count+" routes ready: "+preview.Sum(r=>r.Segments.Count)+" pipes, "+preview.Sum(r=>r.BendJoints.Count)+" proposed bends.";}
            catch(System.Exception ex){preview=null;stage.Text="Preview failed: "+ex.Message;tips.SetToolTip(stage,stage.Text);}UpdateActions();
        }
        private void Generate()
        {
            if(preview==null||preview.Any(r=>r.Error!=null))return;
            if(MessageBox.Show(this,"Generate the reviewed pressure routes?\n\nSources and existing parts are retained. This creates connected part-based pressure pipes, not path-based PipeRun objects. Exact selected elbow geometry and catalog connections must fit; otherwise the entire batch is rolled back. Native calls cannot safely be cancelled mid-call. The DWG will not be saved automatically.","Pressure Pipe Generator — confirm",MessageBoxButtons.OKCancel,MessageBoxIcon.Information)!=DialogResult.OK)return;
            var selection=Selection();busy=true;foreach(var input in new Control[]{source,network,list,pipe,bend,name,maximum,elevation,offset,reverse,selectCreated,outputLayer,followSurface,surface,cover,outside,spacing,curveTolerance,select,previewButton,generate,close})input.Enabled=false;
            try
            {
                var result=service.Generate(document,selection,preview,p=>{stage.Text=p.Stage;progress.Style=p.Native?ProgressBarStyle.Marquee:ProgressBarStyle.Continuous;if(!p.Native&&p.Total>0)progress.Value=Math.Min(99,p.Done*100/p.Total);string eta=p.Done>0&&p.Done<p.Total?"≈ "+TimeSpan.FromSeconds(Math.Min(864000,p.Elapsed.TotalSeconds/p.Done*(p.Total-p.Done))).ToString(@"hh\:mm\:ss"):"unknown during native work / commit";time.Text=p.Done+"/"+p.Total+" work units | Elapsed "+p.Elapsed.ToString(@"hh\:mm\:ss")+" | Remaining "+eta;stage.Refresh();progress.Refresh();time.Refresh();});
                if(selection.Settings.SelectCreatedParts)try{service.SelectCreated(document,result);}catch(System.Exception ex){document.Editor.WriteMessage("\n[CivilPro] Network committed, but result selection failed: {0}\n",ex.Message);}
                completed=true;progress.Style=ProgressBarStyle.Continuous;progress.Value=100;stage.Text="Completed — "+result.Sources+" sources, "+result.Pipes+" pipes, "+result.Bends+" bends, "+result.DirectJoints+" direct joints. Drawing modified; NOT saved.";time.Text="Network: "+result.Network+" | Total elapsed "+result.Elapsed.ToString(@"hh\:mm\:ss")+". Review in model and run Civil 3D Design Check before saving.";document.Editor.WriteMessage("\n[CivilPro] Pressure Pipe Generator: {0}\n{1}\n",stage.Text,time.Text);
            }
            catch(System.Exception ex){progress.Style=ProgressBarStyle.Continuous;progress.Value=0;stage.Text="Generation failed — transaction not committed; no generated batch retained.";time.Text=ex.Message;tips.SetToolTip(time,ex.ToString());document.Editor.WriteMessage("\n[CivilPro] Pressure Pipe Generator failed; batch rolled back: {0}\n",ex.Message);}
            finally{busy=false;close.Enabled=true;if(!completed){foreach(var input in new Control[]{source,network,list,pipe,bend,maximum,offset,reverse,selectCreated,outputLayer,followSurface,surface,cover,outside,spacing,curveTolerance})input.Enabled=true;name.Enabled=network.SelectedIndex==0;list.Enabled=network.SelectedIndex==0;elevation.Enabled=source.SelectedIndex==2;preview=null;}UpdateActions();}
        }
        protected override void Dispose(bool disposing){if(disposing)tips.Dispose();base.Dispose(disposing);}
    }
}





