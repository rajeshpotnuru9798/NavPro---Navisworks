using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using CivilPro.BatchAnnotation;
using CivilPro.Ui;

namespace CivilPro.Commands
{
    public sealed class BatchAnnotationDialog:Form
    {
        private readonly Func<BatchCatalog> scan;private readonly Func<BatchOptions,BatchPlan> previewAction;private readonly Func<BatchPlan,IList<BatchPlacement>,Action<string,int,int,TimeSpan>,int> applyAction;
        private BatchCatalog catalog=new BatchCatalog();private BatchPlan plan;private bool busy;
        private readonly ComboBox type=Combo("ElementType"),style=Combo("LabelStyle"),curve=Combo("CurveStyle"),marker=Combo("MarkerStyle"),mode=Combo("TerrainMode");
        private readonly CheckedListBox elements=new CheckedListBox{Name="Elements",Dock=DockStyle.Fill,CheckOnClick=true,HorizontalScrollbar=true,IntegralHeight=false};
        private readonly NumericUpDown ratio=Num("RelativePosition",.5M,.01M,.99M),spacing=Num("TerrainSpacing",20,.01M,1000000),dx=Num("StructureOffsetX",2,-1000000,1000000),dy=Num("StructureOffsetY",2,-1000000,1000000),direction=Num("PartDirection",0,-360,360),limit=Num("BatchLimit",1000,1,10000),tolerance=Num("DuplicateTolerance",.01M,.000001M,100);
        private readonly ComboBox layer=Combo("LabelLayer");
        private readonly CheckBox avoid=new CheckBox{Name="AvoidOverlaps",Text="Automatically rearrange labels",Checked=true,AutoSize=true},existingLayout=new CheckBox{Name="ArrangeExisting",Text="Also rearrange existing labels on checked objects",Checked=true,AutoSize=true};
        private readonly NumericUpDown gap=Num("LabelGap",.5M,0,1000000),radius=Num("SearchRadius",25,.001M,1000000);
        private readonly CheckBox skip=new CheckBox{Name="SkipExisting",Text="Skip existing labels at the same attachment/location",Checked=true,Dock=DockStyle.Fill},confirm=new CheckBox{Name="ConfirmBatch",Text="I reviewed the checked preview rows, styles, model units and label layer.",Dock=DockStyle.Fill};
        private readonly Label help=new Label{Dock=DockStyle.Fill},status=new Label{Name="Status",Dock=DockStyle.Fill,AutoEllipsis=true},elapsed=new Label{Name="ElapsedEstimate",Dock=DockStyle.Fill,AutoEllipsis=true};
        private readonly ProgressBar progress=new ProgressBar{Name="BatchProgress",Dock=DockStyle.Fill};
        private readonly DataGridView grid=new DataGridView{Name="PlacementPreview",Dock=DockStyle.Fill,AutoGenerateColumns=false,AllowUserToAddRows=false,AllowUserToDeleteRows=false,RowHeadersVisible=false,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.DisplayedCells};
        private readonly TextBox notes=new TextBox{Multiline=true,ReadOnly=true,Dock=DockStyle.Fill,ScrollBars=ScrollBars.Both,WordWrap=false};
        private readonly Button preview=new Button{Name="PreviewBatch",Text="Preview labels",Dock=DockStyle.Fill},apply=new Button{Name="ApplyBatch",Text="Create checked labels",Dock=DockStyle.Fill,Enabled=false};
        private readonly List<Control> inputs=new List<Control>();private readonly TabControl tabs=new TabControl{Dock=DockStyle.Fill};
        public BatchPlan CurrentPlan=>plan;
        private static ComboBox Combo(string name)=>new ComboBox{Name=name,DropDownStyle=ComboBoxStyle.DropDownList,Dock=DockStyle.Fill};
        private static NumericUpDown Num(string name,decimal value,decimal min,decimal max)=>new NumericUpDown{Name=name,Minimum=min,Maximum=max,Value=value,DecimalPlaces=3,Dock=DockStyle.Fill};
        private static TableLayoutPanel Table(int columns,int rows){var t=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=columns,RowCount=rows};return t;}
        public BatchAnnotationDialog(Func<BatchCatalog> scan,Func<BatchOptions,BatchPlan> preview,Func<BatchPlan,IList<BatchPlacement>,Action<string,int,int,TimeSpan>,int> apply)
        {
            this.scan=scan;previewAction=preview;applyAction=apply;Text="CivilPro — Batch Annotation";ClientSize=new Size(1160,720);MinimumSize=new Size(1060,730);StartPosition=FormStartPosition.CenterScreen;
            var root=Table(1,5);root.Padding=new Padding(12);root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));root.RowStyles.Add(new RowStyle(SizeType.Absolute,290));root.RowStyles.Add(new RowStyle(SizeType.Absolute,58));root.RowStyles.Add(new RowStyle(SizeType.Percent,100));root.RowStyles.Add(new RowStyle(SizeType.Absolute,96));root.RowStyles.Add(new RowStyle(SizeType.Absolute,40));Controls.Add(root);
            var top=Table(2,1);top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,45));top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,55));root.Controls.Add(top,0,0);
            var left=Table(1,3);left.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));left.RowStyles.Add(new RowStyle(SizeType.Absolute,34));left.RowStyles.Add(new RowStyle(SizeType.Percent,100));left.RowStyles.Add(new RowStyle(SizeType.Absolute,38));left.Controls.Add(type,0,0);left.Controls.Add(elements,0,1);var buttons=new FlowLayoutPanel{Dock=DockStyle.Fill,Margin=Padding.Empty};
            foreach(var pair in new[]{Tuple.Create("Refresh",(Action)RefreshCatalog),Tuple.Create("Select eligible",(Action)(()=>{for(int i=0;i<elements.Items.Count;i++)elements.SetItemChecked(i,string.IsNullOrEmpty(((BatchElement)elements.Items[i]).Problem));})),Tuple.Create("Clear",(Action)(()=>{for(int i=0;i<elements.Items.Count;i++)elements.SetItemChecked(i,false);}))}){var b=new Button{Text=pair.Item1,AutoSize=true};b.Click+=(s,e)=>Run(pair.Item2);buttons.Controls.Add(b);inputs.Add(b);}left.Controls.Add(buttons,0,2);top.Controls.Add(left,0,0);
            var settings=Table(4,8);settings.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,160));settings.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));settings.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,145));settings.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));for(int i=0;i<8;i++)settings.RowStyles.Add(new RowStyle(SizeType.Absolute,35));top.Controls.Add(settings,1,0);
            Action<string,Control,int,int> field=(name,c,col,row)=>{settings.Controls.Add(new Label{Text=name,Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft},col,row);settings.Controls.Add(c,col+1,row);inputs.Add(c);};
            field("Label style",style,0,0);settings.SetColumnSpan(style,3);field("Curve style (grading)",curve,0,1);settings.SetColumnSpan(curve,3);field("Surface label mode",mode,0,2);field("Marker style",marker,2,2);field("Pipe/segment ratio",ratio,0,3);field("Terrain grid spacing",spacing,2,3);field("Structure X offset",dx,0,4);field("Structure Y offset",dy,2,4);field("Part direction (deg)",direction,0,5);field("Total batch cap",limit,2,5);field("Existing output layer",layer,0,6);field("Duplicate XY tolerance",tolerance,2,6);settings.Controls.Add(skip,0,7);settings.SetColumnSpan(skip,4);limit.DecimalPlaces=0;tolerance.DecimalPlaces=6;
            root.Controls.Add(help,0,1);root.Controls.Add(tabs,0,2);var p=new TabPage("Label preview");p.Controls.Add(grid);tabs.TabPages.Add(p);var n=new TabPage("Scope / scan notes");n.Controls.Add(notes);tabs.TabPages.Add(n);
            grid.Columns.Add(new DataGridViewCheckBoxColumn{HeaderText="Apply",DataPropertyName="Include"});foreach(string property in new[]{"Action","Name","Element","Type","Ratio","X","Y","Z","Status","LayoutResult"})grid.Columns.Add(new DataGridViewTextBoxColumn{HeaderText=property,DataPropertyName=property,ReadOnly=true});
            var layoutTab=new TabPage("Overlap settings");var layout=Table(2,6);layout.Padding=new Padding(12);layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,250));layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));for(int i=0;i<4;i++)layout.RowStyles.Add(new RowStyle(SizeType.Absolute,36));layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));layout.Controls.Add(avoid,0,0);layout.SetColumnSpan(avoid,2);layout.Controls.Add(existingLayout,0,1);layout.SetColumnSpan(existingLayout,2);layout.Controls.Add(new Label{Text="Minimum label gap (model units)",Dock=DockStyle.Fill},0,2);layout.Controls.Add(gap,1,2);layout.Controls.Add(new Label{Text="Maximum movement (model units)",Dock=DockStyle.Fill},0,3);layout.Controls.Add(radius,1,3);var layoutHelp=new TextBox{Multiline=true,ReadOnly=true,Dock=DockStyle.Fill,Text="Only checked new/existing labels are movable. Pinned, locked, referenced and unsupported labels are protected. Other model-space annotations are fixed obstacles. A bounded nearest-ring search uses conservative WCS XY label extents, which may include leaders. Missing/stale bounds or crowded layouts are reported, not certified clear. Not a viewport/paper-space, geometry-clearance or leader-crossing solver.",ScrollBars=ScrollBars.Vertical};layout.Controls.Add(layoutHelp,0,4);layout.SetColumnSpan(layoutHelp,2);layoutTab.Controls.Add(layout);tabs.TabPages.Add(layoutTab);inputs.AddRange(new Control[]{avoid,existingLayout,gap,radius});
            var state=Table(1,4);state.Margin=Padding.Empty;state.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));foreach(int h in new[]{24,24,24,24})state.RowStyles.Add(new RowStyle(SizeType.Absolute,h));state.Controls.Add(confirm,0,0);state.Controls.Add(status,0,1);state.Controls.Add(elapsed,0,2);state.Controls.Add(progress,0,3);root.Controls.Add(state,0,3);
            var actions=Table(4,1);actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));foreach(int w in new[]{160,200,95})actions.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,w));actions.Controls.Add(this.preview,1,0);actions.Controls.Add(this.apply,2,0);var close=new Button{Text="Close",Dock=DockStyle.Fill};close.Click+=(s,e)=>Close();actions.Controls.Add(close,3,0);root.Controls.Add(actions,0,4);inputs.AddRange(new Control[]{type,elements,skip,confirm,close,this.preview});
            type.Items.AddRange(BatchTypes.All);mode.Items.AddRange(new object[]{"Spot elevation","Slope"});mode.SelectedIndex=0;
            // Keep the layout explanation reachable at the minimum window size.
            var overlapPage=tabs.TabPages[2];var overlapBody=(TableLayoutPanel)overlapPage.Controls[0];overlapPage.Controls.Remove(overlapBody);var overlapScroll=new Panel{Dock=DockStyle.Fill,AutoScroll=true};overlapBody.Dock=DockStyle.Top;overlapBody.Height=300;overlapScroll.Controls.Add(overlapBody);overlapPage.Controls.Add(overlapScroll);
            type.SelectedIndexChanged+=(s,e)=>Filter();mode.SelectedIndexChanged+=(s,e)=>Styles();
            foreach(var c in new Control[]{style,curve,marker,mode,layer,ratio,spacing,dx,dy,direction,limit,tolerance,skip,avoid,existingLayout,gap,radius})
            {if(c is ComboBox cb)cb.SelectedIndexChanged+=(s,e)=>InvalidatePlan();else if(c is NumericUpDown num)num.ValueChanged+=(s,e)=>InvalidatePlan();else if(c is CheckBox box)box.CheckedChanged+=(s,e)=>InvalidatePlan();else c.TextChanged+=(s,e)=>InvalidatePlan();}
            elements.ItemCheck+=(s,e)=>{if(e.NewValue==CheckState.Checked&&!string.IsNullOrEmpty(((BatchElement)elements.Items[e.Index]).Problem)){e.NewValue=CheckState.Unchecked;status.Text="This object is blocked: "+((BatchElement)elements.Items[e.Index]).Problem;}InvalidatePlan();};confirm.CheckedChanged+=(s,e)=>UpdateApply();
            grid.CurrentCellDirtyStateChanged+=(s,e)=>{if(grid.IsCurrentCellDirty)grid.CommitEdit(DataGridViewDataErrorContexts.Commit);};grid.CellValueChanged+=(s,e)=>{confirm.Checked=false;UpdateApply();};grid.CellBeginEdit+=(s,e)=>{if(plan==null||plan.Rows[e.RowIndex].Status!="Ready")e.Cancel=true;};
            this.preview.Click+=(s,e)=>Run(PreviewLabels);this.apply.Click+=(s,e)=>Run(ApplyLabels);FormClosing+=(s,e)=>{if(busy)e.Cancel=true;};Shown+=(s,e)=>Run(RefreshCatalog);
            AcceptButton=this.preview;CancelButton=close;DialogTheme.Apply(this,"Batch Annotation","Choose one infrastructure type • select native styles • preview • create checked labels",this.preview,this.apply);
        }
        public bool WorkflowBusy=>busy;
        private void InvalidatePlan(){plan=null;grid.DataSource=null;confirm.Checked=false;UpdateApply();}
        private void UpdateApply(){apply.Enabled=!busy&&plan!=null&&confirm.Checked&&plan.Rows.Any(r=>r.Include&&r.Status=="Ready");}
        private void Run(Action action)
        {
            if(busy)return;busy=true;grid.Enabled=false;foreach(var c in inputs)c.Enabled=false;apply.Enabled=false;progress.Style=ProgressBarStyle.Marquee;status.Text="Processing native drawing data — safe cancellation is available before starting only.";status.Refresh();progress.Refresh();var watch=Stopwatch.StartNew();
            try{action();}catch(Exception ex){status.Text="Failed: "+ex.Message;notes.Text+="\r\n"+ex.Message;plan=null;confirm.Checked=false;}finally{busy=false;grid.Enabled=true;foreach(var c in inputs)c.Enabled=true;progress.Style=ProgressBarStyle.Continuous;elapsed.Text="Elapsed "+watch.Elapsed.ToString(@"hh\:mm\:ss")+" | Native calls have no internal progress or safe cancellation";EnableSettings();UpdateApply();}
        }
        public void RefreshCatalog(){InvalidatePlan();catalog=scan();notes.Text=string.Join("\r\n",catalog.Notes);layer.Items.Clear();layer.Items.Add("(Current layer)");layer.Items.AddRange(catalog.Layers.OrderBy(n=>n).Cast<object>().ToArray());layer.SelectedIndex=0;if(type.SelectedIndex<0)type.SelectedIndex=0;else Filter();status.Text="Select type, objects and existing DWG styles. Preview does not modify the drawing.";}
        private void Filter(){InvalidatePlan();elements.Items.Clear();foreach(var e in catalog.Elements.Where(e=>e.Type==(string)type.SelectedItem).OrderBy(e=>e.Parent).ThenBy(e=>e.Name))elements.Items.Add(e,false);Styles();}
        private void Styles()
        {
            InvalidatePlan();string kind=(string)type.SelectedItem,group=BatchTypes.StyleGroup(kind,(string)mode.SelectedItem);style.DataSource=catalog.Styles.Where(s=>s.Group==group).OrderBy(s=>s.Name).ToList();curve.DataSource=catalog.Styles.Where(s=>s.Group=="Grading curve").OrderBy(s=>s.Name).ToList();marker.DataSource=catalog.Styles.Where(s=>s.Group=="Marker").OrderBy(s=>s.Name).ToList();EnableSettings();
        }
        private void EnableSettings()
        {
            bool terrain=BatchTypes.Terrain((string)type.SelectedItem),grading=(string)type.SelectedItem=="Grading";mode.Enabled=spacing.Enabled=tolerance.Enabled=!busy&&terrain;marker.Enabled=!busy&&terrain&&(string)mode.SelectedItem=="Spot elevation";curve.Enabled=!busy&&grading;dx.Enabled=dy.Enabled=!busy&&(string)type.SelectedItem=="Structures";direction.Enabled=!busy&&((string)type.SelectedItem=="Fittings"||(string)type.SelectedItem=="Appurtenances");ratio.Enabled=!busy&&!terrain&&(string)type.SelectedItem!="Structures";
            help.Text=(grading?"GRADING: selected feature-line PI segments, not grading faces. ":terrain?"TERRAIN: grid-based spot/slope labels on selected surfaces; corridor uses existing surfaces. ":"PLAN: gravity pipes, structures and pressure parts are separate types. ")+"Overlap settings can move checked existing labels; preview Action distinguishes create/rearrange. Other labels are protected. Review unresolved results.";
        }
        private BatchOptions Options()=>new BatchOptions{AvoidOverlaps=avoid.Checked,ArrangeExisting=existingLayout.Checked,LabelGap=(double)gap.Value,SearchRadius=(double)radius.Value,Type=(string)type.SelectedItem,Elements=elements.CheckedItems.Cast<BatchElement>().Select(e=>e.Key).ToList(),Style=(style.SelectedItem as BatchStyle)?.Key,CurveStyle=(string)type.SelectedItem=="Grading"?(curve.SelectedItem as BatchStyle)?.Key:null,Marker=BatchTypes.Terrain((string)type.SelectedItem)&&(string)mode.SelectedItem=="Spot elevation"?(marker.SelectedItem as BatchStyle)?.Key:null,Mode=(string)mode.SelectedItem,Ratio=(double)ratio.Value,Spacing=(double)spacing.Value,OffsetX=(double)dx.Value,OffsetY=(double)dy.Value,DirectionDegrees=(double)direction.Value,Limit=(int)limit.Value,DuplicateTolerance=(double)tolerance.Value,Layer=layer.SelectedIndex<=0?null:layer.Text,SkipExisting=skip.Checked};
        public void PreviewLabels(){plan=previewAction(Options());grid.DataSource=new BindingList<BatchPlacement>(plan.Rows);confirm.Checked=false;status.Text=plan.Summary;notes.Text=string.Join("\r\n",catalog.Notes.Concat(plan.Notes));progress.Value=0;}
        public void ApplyLabels()
        {
            grid.EndEdit();if(plan==null||!confirm.Checked)throw new InvalidOperationException("Preview and confirm first.");var selected=plan.Rows.Where(r=>r.Include).ToList();BatchPlanner.ValidateChecked(plan,selected);
            if(MessageBox.Show(this,"Apply "+selected.Count+" checked rows? Rows marked Rearrange existing may move those labels; their styles/layers are retained. Other existing labels and source geometry are protected. The batch aborts on failure before commit. No save or mid-batch cancellation.","Batch Annotation",MessageBoxButtons.OKCancel,MessageBoxIcon.Warning)!=DialogResult.OK)return;
            int count=applyAction(plan,selected,(stage,done,total,time)=>{bool verifying=stage.StartsWith("Verifying",StringComparison.Ordinal);progress.Style=verifying?ProgressBarStyle.Marquee:ProgressBarStyle.Continuous;progress.Value=total>0?(int)(100.0*done/total):0;status.Text=stage+" | "+done+"/"+total;elapsed.Text="Elapsed "+time.ToString(@"hh\:mm\:ss")+" | Approx. remaining "+(verifying?"unavailable during verification/commit":done>=3&&time.TotalSeconds>=1?TimeSpan.FromSeconds(time.TotalSeconds*(total-done)/done).ToString(@"hh\:mm\:ss"):"estimating")+" (creation only; commit excluded)";status.Refresh();elapsed.Refresh();progress.Refresh();});
            notes.Text+="\r\n"+string.Join("\r\n",plan.Notes);string layoutSummary=plan.LayoutSummary;grid.Refresh();plan=null;confirm.Checked=false;status.Text="Completed: "+count+" new labels. Drawing NOT saved. "+layoutSummary;progress.Value=100;tabs.SelectedIndex=1;
        }
    }
}

