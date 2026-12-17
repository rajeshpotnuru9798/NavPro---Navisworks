using System;
using System.ComponentModel;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using CivilPro.ManholeAlign;
namespace CivilPro.Commands
{
    public sealed class ManholeAlignDialog:Form
    {
        private readonly IManholeAlignService service;private ManholeCatalog catalog;private ManholePreview preview;
        private readonly ComboBox surface=new ComboBox{Name="GradingSurface",Dock=DockStyle.Fill,DropDownStyle=ComboBoxStyle.DropDownList,DropDownWidth=800};
        private readonly CheckedListBox structures=new CheckedListBox{Name="Manholes",Dock=DockStyle.Fill,CheckOnClick=true,HorizontalScrollbar=true};
        private readonly NumericUpDown tolerance=new NumericUpDown{Name="LevelTolerance",DecimalPlaces=4,Increment=0.001M,Minimum=0,Maximum=1000,Value=0.001M,Width=110};
        private readonly NumericUpDown textHeight=new NumericUpDown{Name="PreviewTextHeight",DecimalPlaces=3,Increment=0.1M,Minimum=0.001M,Maximum=10000,Value=1,Width=100};
        private readonly DataGridView grid=new DataGridView{Name="LevelPreview",Dock=DockStyle.Fill,AutoGenerateColumns=false,AllowUserToAddRows=false,AllowUserToDeleteRows=false,RowHeadersVisible=false,BackgroundColor=Color.White};
        private readonly TabControl tabs=new TabControl{Name="ManholeTabs",Dock=DockStyle.Fill};
        private readonly TextBox summary=new TextBox{Name="ManholeSummary",Dock=DockStyle.Fill,Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical};
        private readonly Label stage=new Label{Name="ManholeStage",Dock=DockStyle.Fill,AutoEllipsis=true,Text="Select a grading surface and check actual manholes, then Preview levels."};
        private readonly Label time=new Label{Name="ManholeTime",Dock=DockStyle.Fill,Text="Elapsed 00:00:00 | Approx. remaining unavailable until progress is measured."};
        private readonly ProgressBar progress=new ProgressBar{Dock=DockStyle.Fill,Maximum=100};
        private readonly Button build=new Button{Name="PreviewLevels",Text="Preview levels",Width=130};
        private readonly Button highlight=new Button{Name="ReviewDrawing",Text="Review in drawing",Width=150,Enabled=false};
        private readonly Button apply=new Button{Name="ApplyLevels",Text="Apply checked changes",Width=180,Enabled=false};
        private readonly Button close=new Button{Text="Close",Width=90};
        private readonly Button refresh=new Button{Text="Refresh model list",Width=150};
        private readonly CheckBox confirm=new CheckBox{Name="ConfirmRimControls",Dock=DockStyle.Fill,Text="I reviewed the preview on a drawing COPY. For checked changes, I accept manual rim control (auto OFF) and sumps controlled ByElevation to preserve their levels."};
        private readonly Button all=new Button{Text="Check eligible",Width=125},none=new Button{Text="Clear checks",Width=120};
        private bool busy,updating;public ManholeAlignResult Result{get;private set;}
        public ManholeAlignDialog(IManholeAlignService service,ManholeCatalog catalog)
        {
            this.service=service;this.catalog=catalog;Text="CivilPro — Manhole Align";ClientSize=new Size(1120,660);MinimumSize=new Size(1000,690);StartPosition=FormStartPosition.CenterParent;Font=new Font("Segoe UI",9F);
            var root=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=6,Padding=new Padding(14)};root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute,112));root.RowStyles.Add(new RowStyle(SizeType.Percent,100));root.RowStyles.Add(new RowStyle(SizeType.Absolute,72));root.RowStyles.Add(new RowStyle(SizeType.Absolute,52));root.RowStyles.Add(new RowStyle(SizeType.Absolute,88));root.RowStyles.Add(new RowStyle(SizeType.Absolute,44));Controls.Add(root);
            var settings=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=2};settings.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,150));settings.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));settings.RowStyles.Add(new RowStyle(SizeType.Absolute,30));settings.RowStyles.Add(new RowStyle(SizeType.Absolute,76));
            settings.Controls.Add(new Label{Text="Grading surface",Dock=DockStyle.Fill},0,0);settings.Controls.Add(surface,1,0);
            var numbers=new FlowLayoutPanel{Dock=DockStyle.Fill};numbers.Controls.AddRange(new Control[]{new Label{Text="Mismatch tolerance (drawing units)",AutoSize=true},tolerance,new Label{Text="Temporary label height",AutoSize=true},textHeight,refresh});settings.Controls.Add(numbers,1,1);root.Controls.Add(settings,0,0);
            var sourceTab=new TabPage("1  Select manholes");var previewTab=new TabPage("2  Preview level changes");var summaryTab=new TabPage("3  Summary / numbers");tabs.TabPages.AddRange(new[]{sourceTab,previewTab,summaryTab});root.Controls.Add(tabs,0,1);
            var selector=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=3};selector.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));selector.RowStyles.Add(new RowStyle(SizeType.Absolute,44));selector.RowStyles.Add(new RowStyle(SizeType.Percent,100));selector.RowStyles.Add(new RowStyle(SizeType.Absolute,40));
            selector.Controls.Add(new Label{Dock=DockStyle.Fill,Text="Select actual manholes by their Civil 3D number/name and family. Junction type alone does not prove a structure is a manhole. Blocked entries cannot be checked."},0,0);selector.Controls.Add(structures,0,1);var selectionButtons=new FlowLayoutPanel{Dock=DockStyle.Fill};selectionButtons.Controls.AddRange(new Control[]{all,none});selector.Controls.Add(selectionButtons,0,2);sourceTab.Controls.Add(selector);previewTab.Controls.Add(grid);summaryTab.Controls.Add(summary);
            grid.Columns.Add(new DataGridViewCheckBoxColumn{Name="Selected",HeaderText="Apply",DataPropertyName="Selected",Width=50});
            Add("Number / name","Number",150);Add("Network","Network",140);Add("Current rim","CurrentRim",100,"F4");Add("Grading / proposed rim","ProposedRim",140,"F4");Add("Change (+raise / -lower)","Difference",145,"+0.0000;-0.0000;0.0000");Add("Status","Status",245);Add("Control settings AFTER apply","Controls",340);
            root.Controls.Add(new Label{Dock=DockStyle.Fill,Text="RIM/TOP level only, sampled at the structure's XY centre. Sumps and pipes are verified unchanged; the operation aborts if native setters alter them. Pressure-connected structures, headwalls/null nodes and referenced/locked objects are unsupported. Units are the drawing's units. Cancel before Apply: no safe mid-batch cancellation."},0,2);
            root.Controls.Add(confirm,0,3);
            var status=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=3};status.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));status.RowStyles.Add(new RowStyle(SizeType.Absolute,23));status.RowStyles.Add(new RowStyle(SizeType.Absolute,35));status.RowStyles.Add(new RowStyle(SizeType.Percent,100));status.Controls.Add(stage,0,0);status.Controls.Add(time,0,1);status.Controls.Add(progress,0,2);root.Controls.Add(status,0,4);
            var actions=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.RightToLeft};actions.Controls.AddRange(new Control[]{close,apply,highlight,build});root.Controls.Add(actions,0,5);AcceptButton=build;CancelButton=close;
            surface.SelectedIndexChanged+=(s,e)=>InvalidatePreview();tolerance.ValueChanged+=(s,e)=>InvalidatePreview();
            structures.ItemCheck+=(s,e)=>{if(busy){e.NewValue=e.CurrentValue;return;}if(e.NewValue==CheckState.Checked&&!string.IsNullOrEmpty(((ManholeOption)structures.Items[e.Index]).Restriction)){e.NewValue=CheckState.Unchecked;stage.Text=((ManholeOption)structures.Items[e.Index]).Restriction;}InvalidatePreview();};
            all.Click+=(s,e)=>{for(int i=0;i<structures.Items.Count;i++)structures.SetItemChecked(i,string.IsNullOrEmpty(((ManholeOption)structures.Items[i]).Restriction));};none.Click+=(s,e)=>{for(int i=0;i<structures.Items.Count;i++)structures.SetItemChecked(i,false);};
            build.Click+=(s,e)=>BuildPreview();confirm.CheckedChanged+=(s,e)=>UpdateActions();
            grid.CurrentCellDirtyStateChanged+=(s,e)=>{if(grid.IsCurrentCellDirty)grid.CommitEdit(DataGridViewDataErrorContexts.Commit);};
            grid.CellBeginEdit+=(s,e)=>{if(preview!=null&&!preview.Rows[e.RowIndex].CanChange)e.Cancel=true;};
            grid.CellValueChanged+=(s,e)=>{if(!updating){confirm.Checked=false;UpdateSummary();UpdateActions();}};
            grid.DataBindingComplete+=(s,e)=>{if(preview==null)return;foreach(DataGridViewRow row in grid.Rows){var item=(ManholeProposal)row.DataBoundItem;row.DefaultCellStyle.BackColor=item.Status=="Raise"?Color.FromArgb(220,249,230):item.Status=="Lower"?Color.FromArgb(255,237,216):Color.FromArgb(238,241,245);}};
            grid.CellFormatting+=(s,e)=>{if(e.Value is double value&&!ManholeAlignPlanner.Finite(value)){e.Value="—";e.FormattingApplied=true;}};
            highlight.Click+=(s,e)=>{if(preview==null)return;try{grid.EndEdit();service.ReviewInDrawing(preview,(double)textHeight.Value,Handle);}catch(Exception ex){Error(ex);}};
            apply.Click+=(s,e)=>Apply();close.Click+=(s,e)=>{if(!busy)Close();};refresh.Click+=(s,e)=>{try{catalog=service.Inspect();FillCatalog();}catch(Exception ex){Error(ex);}};
            FormClosing+=(s,e)=>{if(busy)e.Cancel=true;};FillCatalog();CivilPro.Ui.DialogTheme.Apply(this,"Manhole Align","Preview grading-based rim changes, inspect temporary drawing labels, then apply one verified batch.",build,apply);
        }
        private void Add(string caption,string name,int width,string format=null){var column=new DataGridViewTextBoxColumn{HeaderText=caption,DataPropertyName=name,Name=name,ReadOnly=true,Width=width};if(format!=null)column.DefaultCellStyle.Format=format;grid.Columns.Add(column);}
        private void FillCatalog(){InvalidatePreview();surface.Items.Clear();surface.Items.AddRange(catalog.Surfaces.Cast<object>().ToArray());if(surface.Items.Count>0)surface.SelectedIndex=0;structures.Items.Clear();structures.Items.AddRange(catalog.Structures.Cast<object>().ToArray());}
        private void InvalidatePreview(){if(busy)return;preview=null;updating=true;try{grid.DataSource=null;}finally{updating=false;}confirm.Checked=false;summary.Text="Preview required. No levels have been changed.";UpdateActions();}
        private void UpdateActions()
        {
            bool has=preview!=null&&preview.Rows.Any(r=>r.Selected&&r.CanChange);apply.Enabled=!busy&&has&&confirm.Checked;highlight.Enabled=!busy&&has;build.Enabled=!busy;surface.Enabled=tolerance.Enabled=textHeight.Enabled=structures.Enabled=refresh.Enabled=all.Enabled=none.Enabled=grid.Enabled=confirm.Enabled=close.Enabled=!busy;
        }
        private void UpdateSummary()
        {
            if(preview==null)return;
            summary.Text="Grading surface: "+preview.SurfaceName+"\r\n"+preview.Summary+"\r\nChecked changes: "+preview.Rows.Count(r=>r.Selected&&r.CanChange)+"\r\n\r\n"+string.Join("\r\n",preview.Rows.Select(r=>string.Format("{0} / {1}: {2:F4} → {3:F4} | {4} | {5}",r.Number,r.Network,r.CurrentRim,r.ProposedRim,r.Status,r.Controls)));
        }
        private void Progress(string name,int done,int total,TimeSpan elapsed)
        {
            stage.Text=name+" | "+done+"/"+total;progress.Value=total==0?0:(int)Math.Min(100,100.0*done/total);
            string remaining=done>=2&&elapsed.TotalSeconds>=1?TimeSpan.FromSeconds(Math.Max(0,elapsed.TotalSeconds*(total-done)/done)).ToString(@"hh\:mm\:ss"):"unavailable";
            time.Text="Elapsed "+elapsed.ToString(@"hh\:mm\:ss")+" | Approx. remaining "+remaining+" (item work only; commit excluded).";
            stage.Refresh();time.Refresh();progress.Refresh(); // Paint only; no DoEvents in a live transaction.
        }
        public void BuildPreview()
        {
            if(busy)return;
            try
            {
                if(surface.SelectedItem==null||structures.CheckedItems.Count==0)throw new InvalidOperationException("Select a grading surface and check at least one actual manhole.");
                busy=true;UpdateActions();confirm.Checked=false;
                preview=service.Preview(((ManholeSurfaceOption)surface.SelectedItem).Id,structures.CheckedItems.Cast<ManholeOption>().Select(m=>m.Id).ToList(),(double)tolerance.Value,Progress);
                updating=true;try{grid.DataSource=new BindingList<ManholeProposal>(preview.Rows);}finally{updating=false;}UpdateSummary();tabs.SelectedIndex=1;stage.Text=preview.Summary+" — review the preview before Apply.";
            }
            catch(Exception ex){preview=null;grid.DataSource=null;Error(ex);}
            finally{busy=false;UpdateActions();}
        }
        private void Apply()
        {
            if(busy||preview==null||!confirm.Checked)return;
            if(MessageBox.Show(this,"Apply the CHECKED rim changes? Automatic rim adjustment will be OFF and sumps controlled ByElevation. Pipes/sump elevations are not to move. The drawing will NOT be saved.","Manhole Align — confirm changes",MessageBoxButtons.YesNo,MessageBoxIcon.Warning)!=DialogResult.Yes)return;
            try
            {
                grid.EndEdit();if(!confirm.Checked)throw new InvalidOperationException("Selection changed. Review and confirm the checked rows again.");busy=true;UpdateActions();
                Result=service.Apply(preview,true,Progress);stage.Text=Result.Summary;summary.Text=Result.Summary+"\r\n"+(Result.DisplayWarning??"Changes committed. Inspect native geometry, labels and profiles before saving.")+"\r\n\r\n"+summary.Text;tabs.SelectedIndex=2;preview=null;confirm.Checked=false;
            }
            catch(Exception ex){preview=null;confirm.Checked=false;Error(ex);}
            finally{busy=false;UpdateActions();}
        }
        private void Error(Exception ex){stage.Text="Manhole Align: "+ex.Message;MessageBox.Show(this,ex.Message,"CivilPro — Manhole Align",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
    }
}
