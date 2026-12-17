using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using CivilPro.PlotStyles;

namespace CivilPro.Commands
{
    public sealed class CtbCreatorDialog : Form
    {
        private CtbLayerCatalog catalog;
        private readonly Func<CtbLayerCatalog> refresh;
        private readonly ComboBox color=new ComboBox{Name="OutputColorMode",DropDownStyle=ComboBoxStyle.DropDownList,Width=135};
        private readonly ComboBox weight=new ComboBox{Name="WeightPolicy",DropDownStyle=ComboBoxStyle.DropDownList,Width=235};
        private readonly CheckBox xrefs=new CheckBox{Name="IncludeXrefs",Text="Include XREF layer records",Checked=true,AutoSize=true};
        private readonly Button preview=new Button{Name="PreviewCtb",Text="Preview CTB standards",Width=190};
        private readonly Button reload=new Button{Text="Refresh layers",Width=125};
        private readonly Button create=new Button{Name="CreateCtb",Text="Create CTB",Width=130,Enabled=false};
        private readonly Button close=new Button{Text="Close",Width=100};
        private readonly Button browse=new Button{Text="Browse…",Width=95};
        private readonly TextBox path=new TextBox{Name="OutputCtb",Dock=DockStyle.Fill};
        private readonly CheckBox reviewed=new CheckBox{Name="ReviewedCtb",Text="I reviewed the preview and warnings; I accept the displayed conflicts/fallbacks. The drawing will not be changed.",Dock=DockStyle.Fill};
        private readonly Label summary=new Label{Name="CtbSummary",Dock=DockStyle.Fill,AutoEllipsis=true};
        private readonly Label stage=new Label{Name="CtbStatus",Dock=DockStyle.Fill,AutoEllipsis=true,Text="Ready — generate and review the CTB standard before creation."};
        private readonly Label timing=new Label{Dock=DockStyle.Fill,Text="Elapsed 00:00:00 | ETA unavailable until writing; disk timing is unpredictable."};
        private readonly ProgressBar progress=new ProgressBar{Name="CtbProgress",Maximum=4,Dock=DockStyle.Fill};
        private readonly DataGridView grid=Grid("CtbStandards");
        private readonly DataGridView layers=Grid("CtbLayers");
        private readonly TextBox warnings=new TextBox{Name="CtbWarnings",Multiline=true,ReadOnly=true,Dock=DockStyle.Fill,ScrollBars=ScrollBars.Vertical};
        private readonly BindingList<CtbPreviewRow> rows=new BindingList<CtbPreviewRow>();
        private readonly Stopwatch clock=new Stopwatch();
        private readonly System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer{Interval=250};
        private bool busy,ready,changing,publishing;
        private CancellationTokenSource cancellation;
        public string CreatedPath { get; private set; }
        private static DataGridView Grid(string name) => new DataGridView{Name=name,Dock=DockStyle.Fill,AutoGenerateColumns=false,AllowUserToAddRows=false,AllowUserToDeleteRows=false,RowHeadersVisible=false,BackgroundColor=Color.White,SelectionMode=DataGridViewSelectionMode.CellSelect,MultiSelect=false,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.None};
        public CtbCreatorDialog(CtbLayerCatalog catalog,Func<CtbLayerCatalog> refresh=null)
        {
            this.catalog=catalog??throw new ArgumentNullException(nameof(catalog));this.refresh=refresh;
            Text="CivilPro — CTB Creator";ClientSize=new Size(1160,690);MinimumSize=new Size(980,690);Font=new Font("Segoe UI",9F);StartPosition=FormStartPosition.CenterParent;
            var root=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(14),ColumnCount=1,RowCount=8};Controls.Add(root);
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute,80));root.RowStyles.Add(new RowStyle(SizeType.Absolute,37));root.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute,95));root.RowStyles.Add(new RowStyle(SizeType.Absolute,42));root.RowStyles.Add(new RowStyle(SizeType.Absolute,36));root.RowStyles.Add(new RowStyle(SizeType.Absolute,70));root.RowStyles.Add(new RowStyle(SizeType.Absolute,42));
            var options=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=true};root.Controls.Add(options,0,0);
            color.Items.AddRange(Enum.GetNames(typeof(CtbOutputColor)));color.SelectedIndex=0;
            weight.Items.AddRange(new object[]{"Derive per ACI from layers","Preserve layer/object lineweights"});weight.SelectedIndex=0;
            options.Controls.AddRange(new Control[]{new Label{Text="Plot colour",AutoSize=true,Padding=new Padding(0,6,0,0)},color,weight,xrefs,preview,reload});
            root.Controls.Add(summary,0,1);
            var tabs=new TabControl{Dock=DockStyle.Fill};var standards=new TabPage("CTB standard — all 255 colours");var audit=new TabPage("Layer audit — read-only");tabs.TabPages.AddRange(new[]{standards,audit});standards.Controls.Add(grid);audit.Controls.Add(layers);root.Controls.Add(tabs,0,2);
            AddText(grid,"ACI","Aci",48,true);AddText(grid,"Layers","LayerCount",55,true);AddText(grid,"Contributing layer names","Layers",220,true);AddText(grid,"Layer weights","SourceLineweights",130,true);
            grid.Columns.Add(new DataGridViewComboBoxColumn{Name="OutputColor",HeaderText="Output colour",DataPropertyName="OutputColor",DataSource=Enum.GetNames(typeof(CtbOutputColor)),Width=105});
            grid.Columns.Add(new DataGridViewComboBoxColumn{Name="Lineweight",HeaderText="Plot lineweight",DataPropertyName="Lineweight",DataSource=CtbStandardRules.WeightChoices,Width=105});
            AddText(grid,"Screen %","Screening",65,false);
            grid.Columns.Add(new DataGridViewCheckBoxColumn{HeaderText="Dither",DataPropertyName="Dithering",Width=50});AddText(grid,"Notes / conflict resolution","Note",380,true);
            grid.DataSource=rows;
            layers.ReadOnly=true;AddText(layers,"Layer name","Name",280,true);AddText(layers,"ACI (blank = non-indexed)","Aci",140,true);AddText(layers,"RGB integer","Rgb",95,true);AddText(layers,"Weight (0.01mm; negative=inherited)","LineweightHundredths",210,true);AddText(layers,"Linetype","Linetype",130,true);
            foreach(var field in new[]{"Plottable","Off","Frozen","Xref"})layers.Columns.Add(new DataGridViewCheckBoxColumn{HeaderText=field,DataPropertyName=field,Width=70});
            root.Controls.Add(warnings,0,3);
            var output=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=3,RowCount=1};output.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,90));output.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));output.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,105));
            output.Controls.Add(new Label{Text="New CTB file",Dock=DockStyle.Fill},0,0);output.Controls.Add(path,1,0);output.Controls.Add(browse,2,0);root.Controls.Add(output,0,4);
            root.Controls.Add(reviewed,0,5);
            var status=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=3};status.RowStyles.Add(new RowStyle(SizeType.Absolute,24));status.RowStyles.Add(new RowStyle(SizeType.Absolute,22));status.RowStyles.Add(new RowStyle(SizeType.Percent,100));status.Controls.Add(stage,0,0);status.Controls.Add(timing,0,1);status.Controls.Add(progress,0,2);root.Controls.Add(status,0,6);
            status.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            var actions=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.RightToLeft};actions.Controls.AddRange(new Control[]{close,create});root.Controls.Add(actions,0,7);
            AcceptButton=preview;CancelButton=close;
            preview.Click+=(s,e)=>BuildPreview();
            reload.Enabled=refresh!=null;reload.Click+=(s,e)=>{try{this.catalog=this.refresh();InvalidatePreview();ShowCatalog();}catch(Exception ex){ShowError(ex);}};
            color.SelectedIndexChanged+=(s,e)=>InvalidatePreview();weight.SelectedIndexChanged+=(s,e)=>InvalidatePreview();xrefs.CheckedChanged+=(s,e)=>InvalidatePreview();
            reviewed.CheckedChanged+=(s,e)=>UpdateActions();path.TextChanged+=(s,e)=>UpdateActions();
            browse.Click+=(s,e)=>{using(var dialog=new SaveFileDialog{Filter="Colour-dependent plot styles (*.ctb)|*.ctb",DefaultExt="ctb",AddExtension=true,FileName="CivilPro-Layer-Standard.ctb",OverwritePrompt=true})if(dialog.ShowDialog(this)==DialogResult.OK)path.Text=dialog.FileName;};
            grid.CurrentCellDirtyStateChanged+=(s,e)=>{if(grid.IsCurrentCellDirty)grid.CommitEdit(DataGridViewDataErrorContexts.Commit);};
            grid.CellValueChanged+=(s,e)=>{if(!changing){reviewed.Checked=false;stage.Text="Preview edited — review the complete standard again before creating.";UpdateActions();}};
            grid.CellFormatting+=(s,e)=>{if(e.RowIndex>=0&&e.RowIndex<rows.Count&&e.ColumnIndex==0){var swatch=Color.FromArgb(rows[e.RowIndex].Rgb|unchecked((int)0xff000000));e.CellStyle.BackColor=swatch;e.CellStyle.ForeColor=swatch.R*0.299+swatch.G*0.587+swatch.B*0.114<128?Color.White:Color.Black;}};
            grid.CellValidating+=(s,e)=>{if(grid.Columns[e.ColumnIndex].DataPropertyName=="Screening"&&(!int.TryParse(Convert.ToString(e.FormattedValue),out int screen)||screen<0||screen>100)){e.Cancel=true;stage.Text="Screening must be a whole number from 0 to 100.";}};
            grid.DataError+=(s,e)=>{e.ThrowException=false;reviewed.Checked=false;stage.Text="Invalid preview value: select a listed colour/weight and enter screening 0–100.";};
            create.Click+=async(s,e)=>await CreateAsync();
            close.Click+=(s,e)=>{if(busy){if(!publishing)cancellation.Cancel();}else Close();};
            FormClosing+=(s,e)=>{if(busy){e.Cancel=true;if(!publishing)cancellation.Cancel();}};
            timer.Tick+=(s,e)=>timing.Text="Elapsed "+clock.Elapsed.ToString(@"hh\:mm\:ss")+" | ETA unavailable (small file / I/O-dependent); progress counts stages, not native plot work.";
            FormClosed+=(s,e)=>timer.Dispose();ShowCatalog();
            CivilPro.Ui.DialogTheme.Apply(this,"CTB Creator","Review the layer-derived standard, edit ACI settings, then automatically write a new CTB. Drawing stays unchanged.",preview,create);
        }
        private static void AddText(DataGridView view,string title,string field,int width,bool readOnly) => view.Columns.Add(new DataGridViewTextBoxColumn{Name=field,HeaderText=title,DataPropertyName=field,Width=width,ReadOnly=readOnly});
        private void ShowCatalog()
        {
            layers.DataSource=new BindingList<LayerPlotInfo>(catalog.Layers);
            summary.Text=Path.GetFileName(catalog.DrawingName)+" | "+catalog.Layers.Count+" layers | "+(catalog.UsesCtb?"CTB drawing":"STB drawing — not automatically converted");
            warnings.Text="Preview is a CTB standards table, not a rendering of the drawing. Existing CTBs are never overwritten.\r\nReview TrueColor exclusions, shared-colour weight conflicts and object/viewport overrides before plotting.";
        }
        private void InvalidatePreview()
        {
            if(busy)return;ready=false;reviewed.Checked=false;changing=true;try{rows.Clear();}finally{changing=false;}stage.Text="Settings changed — click Preview CTB standards.";UpdateActions();
        }
        public void BuildPreview()
        {
            try
            {
                grid.EndEdit();var plan=CtbStandardPlanner.Build(catalog,(CtbOutputColor)color.SelectedIndex,weight.SelectedIndex==0,xrefs.Checked);
                changing=true;try{rows.Clear();foreach(var row in plan.Rows)rows.Add(row);}finally{changing=false;}
                ready=true;reviewed.Checked=false;warnings.Text=string.Join("\r\n",plan.Warnings.Select(w=>"• "+w));
                stage.Text="Preview ready — 255 ACI entries. Edit output colour, plot lineweight, screening or dithering; then confirm review.";UpdateActions();
            }
            catch(Exception ex){InvalidatePreview();ShowError(ex);}
        }
        private void UpdateActions()
        {
            create.Enabled=!busy&&ready&&reviewed.Checked&&!string.IsNullOrWhiteSpace(path.Text);
            preview.Enabled=color.Enabled=weight.Enabled=xrefs.Enabled=path.Enabled=browse.Enabled=grid.Enabled=reviewed.Enabled=!busy;
            reload.Enabled=!busy&&refresh!=null;close.Text=busy?(publishing?"Finishing…":"Cancel"):"Close";
        }
        private void ShowError(Exception ex){stage.Text="Error: "+ex.Message;MessageBox.Show(this,ex.Message,"CivilPro — CTB Creator",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
        private sealed class WriteProgress{public string Stage;public int Completed;}
        private async Task CreateAsync()
        {
            if(busy||!ready||!reviewed.Checked)return;
            List<CtbStyle> styles;string output;
            try{if(!ValidateChildren()||!grid.EndEdit())return;BindingContext[rows].EndCurrentEdit();if(!reviewed.Checked)throw new InvalidOperationException("The preview changed. Review and confirm the final values again before creation.");styles=rows.Select(CtbStandardRules.ToStyle).ToList();output=Path.GetFullPath(path.Text);}catch(Exception ex){ShowError(ex);return;}
            cancellation=new CancellationTokenSource();busy=true;publishing=false;clock.Restart();timer.Start();UpdateActions();
            var report=new Progress<WriteProgress>(p=>{if(!busy)return;stage.Text="Step "+p.Completed+"/4 — "+p.Stage;progress.Value=p.Completed;publishing=p.Completed==4;UpdateActions();});
            try
            {
                // ONLY pure data/compression/file I/O on this worker. All Autodesk access finished on UI thread.
                await Task.Run(()=>CtbFileService.Create(output,styles,cancellation.Token,(s,n)=>((IProgress<WriteProgress>)report).Report(new WriteProgress{Stage=s,Completed=n})));
                CreatedPath=output;stage.Text="Completed — 255 entries saved and checksums verified. Drawing unchanged. "+output;progress.Value=4;
            }
            catch(OperationCanceledException){stage.Text="Cancelled before publishing. No CTB was published; drawing unchanged.";progress.Value=0;}
            catch(Exception ex){ShowError(ex);}
            finally{timer.Stop();clock.Stop();timing.Text="Total elapsed "+clock.Elapsed.ToString(@"hh\:mm\:ss")+" | File creation only; native editor and plotting not tested by this operation.";busy=false;publishing=false;cancellation.Dispose();cancellation=null;reviewed.Checked=false;UpdateActions();}
        }
    }
}
