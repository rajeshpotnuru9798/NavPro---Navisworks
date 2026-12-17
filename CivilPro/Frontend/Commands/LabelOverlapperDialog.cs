using System;
using System.ComponentModel;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using CivilPro.LabelOverlap;
using CivilPro.Ui;

namespace CivilPro.Commands
{
    public sealed class LabelOverlapperDialog:Form
    {
#if AUTOCAD_HOST
        private const string HostScopeNotes="AutoCAD model-space text, MText, MLeader text and dimension text. Leader arrows/dimension geometry stay attached; nested blocks, attributes, proxies and Civil 3D labels are not supported.";
#else
        private const string HostScopeNotes="Grading is feature-line labels; Corridor is corridor-surface labels. Grouped labels/text are fixed obstacles; COGO point labels and nested/XREF annotations are not scanned.";
#endif
        private readonly LabelOverlapService service;
        private OverlapPlan plan;
        private bool busy;
        private bool hostUnavailable;
        private long lastRevision;
        private int checkedElements;
        private double lastPaintMilliseconds;
        private readonly ToolTip tips=new ToolTip{AutoPopDelay=15000};
        private readonly Label selectionSummary=new Label{Name="SelectionSummary",Width=155,Height=32,Text="0 elements checked"};
        private readonly Timer hostTimer=new Timer{Interval=400};
        private System.Collections.Generic.List<OverlapElement> catalog=new System.Collections.Generic.List<OverlapElement>();
        private readonly ComboBox category=new ComboBox{Name="ElementCategory",Dock=DockStyle.Fill,DropDownStyle=ComboBoxStyle.DropDownList};
        private readonly CheckedListBox elements=new CheckedListBox{Name="CategoryElements",Dock=DockStyle.Fill,CheckOnClick=true,HorizontalScrollbar=true,IntegralHeight=false};
        private readonly Button refresh=new Button{Text="Refresh drawing",AutoSize=true},selectAll=new Button{Text="Check all listed",AutoSize=true},clear=new Button{Text="Clear checks",AutoSize=true};
        private readonly DataGridView grid=new DataGridView{Dock=DockStyle.Fill,AutoGenerateColumns=false,AllowUserToAddRows=false,AllowUserToDeleteRows=false,RowHeadersVisible=false,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.DisplayedCells};
        private readonly NumericUpDown gap=new NumericUpDown{Value=.5M,DecimalPlaces=3,Maximum=100000,Width=90},radius=new NumericUpDown{Value=25,DecimalPlaces=3,Minimum=.001M,Maximum=1000000,Width=90};
        private readonly NumericUpDown offsetX=new NumericUpDown{Name="LabelOffsetX",DecimalPlaces=3,Minimum=-1000000,Maximum=1000000,Dock=DockStyle.Fill,Enabled=false},offsetY=new NumericUpDown{Name="LabelOffsetY",DecimalPlaces=3,Minimum=-1000000,Maximum=1000000,Dock=DockStyle.Fill,Enabled=false};
        private readonly CheckBox exactOffset=new CheckBox{Name="ExactLabelOffset",Text="Use exact X/Y offset (no automatic search)",AutoSize=true};
        private readonly Label status=new Label{Dock=DockStyle.Fill,Text="Scan to preview proposed moves. No automatic drawing save.",AutoEllipsis=true};
        private readonly ProgressBar progress=new ProgressBar{Dock=DockStyle.Fill};
        private readonly Button scan=new Button{Text="Scan / Preview",AutoSize=true},apply=new Button{Text="Apply checked moves",AutoSize=true,Enabled=false};
        private readonly OverlapCanvas canvas=new OverlapCanvas{Dock=DockStyle.Fill};
        private readonly TextBox details=new TextBox{Dock=DockStyle.Fill,ReadOnly=true,Multiline=true,ScrollBars=ScrollBars.Both,WordWrap=false};
        public LabelOverlapperDialog(LabelOverlapService service)
        {
            this.service=service;Text="CivilPro — Label Overlapper";ClientSize=new Size(1100,800);MinimumSize=new Size(950,760);StartPosition=FormStartPosition.CenterParent;
            var root=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(12),ColumnCount=1,RowCount=8};root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            foreach(float h in new[]{38f,165f,76f,65f,0f,28f,24f,42f})root.RowStyles.Add(h==0?new RowStyle(SizeType.Percent,100):new RowStyle(SizeType.Absolute,h));Controls.Add(root);
            category.Items.AddRange(OverlapCategories.All);var categoryRow=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1};categoryRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,100));categoryRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));categoryRow.Controls.Add(new Label{Text="1. Category",Dock=DockStyle.Fill},0,0);categoryRow.Controls.Add(category,1,0);root.Controls.Add(categoryRow,0,0);
            var selection=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1};selection.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));selection.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,165));selection.Controls.Add(elements,0,0);var selectionActions=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,WrapContents=false};selectionActions.Controls.AddRange(new Control[]{refresh,selectAll,clear,selectionSummary});selection.Controls.Add(selectionActions,1,0);root.Controls.Add(selection,0,1);
            var settings=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=8,RowCount=2};for(int i=0;i<8;i++)settings.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,12.5f));settings.RowStyles.Add(new RowStyle(SizeType.Absolute,34));settings.RowStyles.Add(new RowStyle(SizeType.Absolute,34));
            var fields=new Control[]{new Label{Text="Minimum gap",Dock=DockStyle.Fill},gap,new Label{Text="Search radius",Dock=DockStyle.Fill},radius,new Label{Text="X offset",Dock=DockStyle.Fill},offsetX,new Label{Text="Y offset",Dock=DockStyle.Fill},offsetY};for(int i=0;i<fields.Length;i++)settings.Controls.Add(fields[i],i,0);
            var mode=new FlowLayoutPanel{Dock=DockStyle.Fill};mode.Controls.Add(exactOffset);mode.Controls.Add(new Label{Text="Signed drawing units; WCS axes; original label position + offset",AutoSize=true});settings.Controls.Add(mode,0,1);settings.SetColumnSpan(mode,8);root.Controls.Add(settings,0,2);
            root.Controls.Add(new Label{Dock=DockStyle.Fill,Text="Modeless: choose category → check elements → preview → apply. Drawing edits require Refresh and a new preview. Finish other commands first.\n"+HostScopeNotes+" Native transactions are synchronous and non-cancellable."},0,3);
            var tabs=new TabControl{Dock=DockStyle.Fill};var list=new TabPage("Move preview");list.Controls.Add(grid);tabs.TabPages.Add(list);var visual=new TabPage("Before / After envelopes");visual.Controls.Add(canvas);tabs.TabPages.Add(visual);var notes=new TabPage("Scan summary");notes.Controls.Add(details);tabs.TabPages.Add(notes);root.Controls.Add(tabs,0,4);
            grid.Columns.Add(new DataGridViewCheckBoxColumn{HeaderText="Move",DataPropertyName="Include"});foreach(var p in new[]{"Handle","Type","Layer","Before","After","OffsetX","OffsetY","Status"})grid.Columns.Add(new DataGridViewTextBoxColumn{HeaderText=p=="OffsetX"?"X offset":p=="OffsetY"?"Y offset":p,DataPropertyName=p,ReadOnly=true});
            grid.CurrentCellDirtyStateChanged+=(s,e)=>{if(grid.IsCurrentCellDirty)grid.CommitEdit(DataGridViewDataErrorContexts.Commit);};
            grid.CellBeginEdit+=(s,e)=>{if(e.ColumnIndex==0&&plan!=null&&e.RowIndex>=0&&e.RowIndex<plan.Rows.Count&&plan.Rows[e.RowIndex].Status!="Ready")e.Cancel=true;};
            grid.CellValueChanged+=(s,e)=>{if(e.ColumnIndex==0)UpdateHostContext();};
            root.Controls.Add(status,0,5);root.Controls.Add(progress,0,6);var actions=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.RightToLeft};var close=new Button{Text="Close",AutoSize=true,DialogResult=DialogResult.Cancel};actions.Controls.AddRange(new Control[]{close,apply,scan});root.Controls.Add(actions,0,7);CancelButton=close;
            close.Click+=(s,e)=>Close();FormClosing+=(s,e)=>{if(busy)e.Cancel=true;};
            Action invalidate=()=>{plan=null;grid.DataSource=null;apply.Enabled=false;canvas.Plan=null;canvas.Invalidate();status.Text="Settings changed — scan again.";};gap.ValueChanged+=(s,e)=>invalidate();radius.ValueChanged+=(s,e)=>invalidate();
            offsetX.ValueChanged+=(s,e)=>invalidate();offsetY.ValueChanged+=(s,e)=>invalidate();exactOffset.CheckedChanged+=(s,e)=>{offsetX.Enabled=offsetY.Enabled=exactOffset.Checked;radius.Enabled=!exactOffset.Checked;invalidate();};
            Action populate=()=>{invalidate();elements.Items.Clear();foreach(var element in catalog.Where(x=>x.Category==(string)category.SelectedItem))elements.Items.Add(element,false);UpdateSelectionCount();status.Text=elements.Items.Count==0?"No existing labels found in this category. Choose another category or Refresh after adding labels.":elements.Items.Count+" labeled elements. Check the elements whose labels may move; nothing is selected automatically.";};
            category.SelectedIndexChanged+=(s,e)=>populate();elements.ItemCheck+=(s,e)=>{invalidate();UpdateSelectionCount(e);};
            Action load=()=>{invalidate();catalog=service.ScanCatalog();lastRevision=service.WindowContext().Revision;populate();details.Text="Inventory: "+catalog.Sum(x=>x.LabelCount)+" top-level annotations across "+catalog.Count+" labeled elements. "+HostScopeNotes;};
            refresh.Click+=(s,e)=>Run(load);selectAll.Click+=(s,e)=>{for(int i=0;i<elements.Items.Count;i++)elements.SetItemChecked(i,true);};clear.Click+=(s,e)=>{for(int i=0;i<elements.Items.Count;i++)elements.SetItemChecked(i,false);};
            lastRevision=service.WindowContext().Revision;
            hostTimer.Tick+=(s,e)=>UpdateHostContext();Disposed+=(s,e)=>{hostTimer.Dispose();tips.Dispose();};
            category.SelectedIndex=0;Shown+=(s,e)=>{Run(load);lastRevision=service.WindowContext().Revision;hostTimer.Start();};
            scan.Click+=(s,e)=>Run(()=>{plan=null;apply.Enabled=false;service.SetScope((string)category.SelectedItem,elements.CheckedItems.Cast<OverlapElement>().Select(x=>x.Key));plan=service.Preview((double)gap.Value,(double)radius.Value,Report,exactOffset.Checked,(double)offsetX.Value,(double)offsetY.Value);grid.DataSource=new BindingList<OverlapMove>(plan.Rows);canvas.Plan=plan;canvas.Invalidate();status.Text=plan.Summary;details.Text=plan.Summary+Environment.NewLine+Environment.NewLine+"Envelope preview shows all proposed moves. Unchecked moves are revalidated at Apply; scan again after changing settings."+Environment.NewLine+string.Join(Environment.NewLine,plan.Rows.Select(x=>x.Handle+" | "+x.Type+" | "+x.Status));apply.Enabled=plan.Rows.Any(x=>x.Status=="Ready");});
            apply.Click+=(s,e)=>{grid.EndEdit();if(MessageBox.Show(this,"Move the checked Ready labels? Changes remain unsaved in the active drawing.","CivilPro — Confirm label moves",MessageBoxButtons.OKCancel)!=DialogResult.OK)return;Run(()=>{int n=service.Apply(plan,Report);status.Text=n+" labels moved and verified. Drawing modified; not saved. Scan again before further changes.";plan=null;apply.Enabled=false;});};
            DialogTheme.Apply(this,"Label Overlapper","Move labels only for selected objects; keep other labels fixed",scan,apply);
            tips.SetToolTip(offsetX,"Signed WCS X displacement from the original label position, in drawing units. Z is preserved.");tips.SetToolTip(offsetY,"Signed WCS Y displacement from the original label position, in drawing units. Z is preserved.");tips.SetToolTip(exactOffset,"Exact mode never substitutes another position. Final overlaps block the batch.");tips.SetToolTip(gap,"Minimum clearance between conservative XY annotation bounds; bounds can include leaders.");tips.SetToolTip(radius,"Maximum candidate movement in automatic mode. Ignored for exact X/Y offsets.");
            status.TextChanged+=(s,e)=>tips.SetToolTip(status,status.Text);
        }
        private bool CanApply()=>plan!=null&&plan.Rows.Any(r=>r.Include)&&plan.Rows.Where(r=>r.Include).All(r=>r.Status=="Ready");
        private void UpdateSelectionCount(ItemCheckEventArgs change=null)
        {
            checkedElements=0;int labels=0;
            for(int i=0;i<elements.Items.Count;i++)
                if(change!=null&&i==change.Index?change.NewValue==CheckState.Checked:elements.GetItemChecked(i))
                {checkedElements++;labels+=((OverlapElement)elements.Items[i]).LabelCount;}
            selectionSummary.Text=checkedElements+" / "+elements.Items.Count+" checked\n"+labels+" labels in scope";
            UpdateHostContext();
        }
        private void Report(string stage,int done,int total,TimeSpan elapsed)
        {
            if(done<total&&elapsed.TotalMilliseconds-lastPaintMilliseconds<120)return;
            lastPaintMilliseconds=elapsed.TotalMilliseconds;
            progress.Style=total>0?ProgressBarStyle.Continuous:ProgressBarStyle.Marquee;progress.Maximum=Math.Max(1,total);progress.Value=Math.Min(done,progress.Maximum);
            string eta=done>=5?TimeSpan.FromSeconds(elapsed.TotalSeconds/done*(total-done)).ToString(@"hh\:mm\:ss"):"calculating";
            status.Text=stage+" | "+done+"/"+total+" | elapsed "+elapsed.ToString(@"hh\:mm\:ss")+" | approximate remaining "+eta;
            status.Refresh();progress.Refresh(); // Repaint only; never pump database reentrancy with DoEvents.
        }
        private void Run(Action action)
        {
            busy=true;lastPaintMilliseconds=-120;
            scan.Enabled=gap.Enabled=radius.Enabled=category.Enabled=elements.Enabled=refresh.Enabled=selectAll.Enabled=clear.Enabled=offsetX.Enabled=offsetY.Enabled=exactOffset.Enabled=false;apply.Enabled=false;UseWaitCursor=true;
            try{action();}catch(System.Exception ex){plan=null;status.Text="Failed; no moves committed: "+ex.Message;MessageBox.Show(this,status.Text,"Label Overlapper");}
            finally{busy=false;UseWaitCursor=false;scan.Enabled=gap.Enabled=category.Enabled=elements.Enabled=refresh.Enabled=selectAll.Enabled=clear.Enabled=exactOffset.Enabled=true;offsetX.Enabled=offsetY.Enabled=exactOffset.Checked;radius.Enabled=!exactOffset.Checked;apply.Enabled=plan!=null&&plan.Rows.Any(x=>x.Status=="Ready");UpdateHostContext();}
        }
        internal void UpdateHostContext()
        {
            if(busy||IsDisposed)return;
            var context=service.WindowContext();
            if(context.Revision!=lastRevision)
            {
                lastRevision=context.Revision;plan=null;grid.DataSource=null;canvas.Plan=null;canvas.Invalidate();
                catalog.Clear();elements.Items.Clear();checkedElements=0;selectionSummary.Text="0 elements checked\nRefresh drawing to reload";details.Text="Drawing changed. Refresh drawing, recheck elements and create a new preview.";
                status.Text=details.Text;
            }
            if(context.OtherDrawing&&plan!=null)
            {plan=null;grid.DataSource=null;canvas.Plan=null;canvas.Invalidate();}
            refresh.Enabled=context.Available;scan.Enabled=context.Available&&checkedElements>0;
            apply.Enabled=context.Available&&CanApply();
            if(!context.Available)status.Text=context.Message;
            else if(hostUnavailable)status.Text="Original drawing active. Refresh after edits, or preview the checked elements.";
            hostUnavailable=!context.Available;
        }
        private sealed class OverlapCanvas:Control
        {
            public OverlapPlan Plan;
            public OverlapCanvas(){DoubleBuffered=true;}
            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);var boxes=Plan?.Envelopes;
                e.Graphics.DrawString("Conservative XY envelopes (includes leaders). Orange: conflict; blue: proposed move; gray: fixed/clear.",Font,Brushes.Black,10,10);
                e.Graphics.DrawString("BEFORE",Font,Brushes.DarkOrange,20,38);e.Graphics.DrawString("AFTER — all proposed moves",Font,Brushes.Blue,Width/2+20,38);
                if(boxes==null||boxes.Count==0)return;
                double minX=boxes.Min(x=>Math.Min(x.MinX,x.AfterMinX)),maxX=boxes.Max(x=>Math.Max(x.MaxX,x.AfterMaxX));
                double minY=boxes.Min(x=>Math.Min(x.MinY,x.AfterMinY)),maxY=boxes.Max(x=>Math.Max(x.MaxY,x.AfterMaxY));
                double scale=Math.Min(Math.Max(1,Width/2-60)/Math.Max(1,maxX-minX),Math.Max(1,Height-110)/Math.Max(1,maxY-minY));
                for(int side=0;side<2;side++)foreach(var b in boxes)
                {
                    double x=side==0?b.MinX:b.AfterMinX,y=side==0?b.MaxY:b.AfterMaxY,w=side==0?b.MaxX-b.MinX:b.AfterMaxX-b.AfterMinX,h=side==0?b.MaxY-b.MinY:b.AfterMaxY-b.AfterMinY;
                    var rect=new RectangleF(side*Width/2+20+(float)((x-minX)*scale),75+(float)((maxY-y)*scale),Math.Max(1,(float)(w*scale)),Math.Max(1,(float)(h*scale)));
                    using(var pen=new Pen(side==1&&b.Moved?DialogTheme.Brand:b.Conflicting?Color.DarkOrange:Color.Gray,1.5f))e.Graphics.DrawRectangle(pen,rect.X,rect.Y,rect.Width,rect.Height);
                    if(boxes.Count<=150)e.Graphics.DrawString(b.Handle,Font,Brushes.Black,rect.X,rect.Y);
                }
            }
        }
    }
}
