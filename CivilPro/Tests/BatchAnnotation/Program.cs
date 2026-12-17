using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using CivilPro.BatchAnnotation;
using CivilPro.Commands;

internal static class Program
{
    private static int passed;
    private static void Check(bool ok,string name){if(!ok)throw new Exception(name);passed++;Console.WriteLine("PASS "+name);}
    private static void Reject(Action action,string name){try{action();}catch(ArgumentException){Check(true,name);return;}catch(InvalidOperationException){Check(true,name);return;}throw new Exception("Accepted: "+name);}
    private static BatchOptions Options()=>new BatchOptions{Type="Pipe Networks",Style="S1",Elements=new List<string>{"A"}};
    private static IEnumerable<Control> Children(Control c){foreach(Control child in c.Controls){yield return child;foreach(var n in Children(child))yield return n;}}
    private static T Find<T>(Control c,string name) where T:Control=>Children(c).OfType<T>().Single(x=>x.Name==name);
    private static BatchCatalog Catalog()
    {
        var c=new BatchCatalog();foreach(var type in BatchTypes.All){c.Elements.Add(new BatchElement{Key=type+"A",Type=type,Name="Long example "+type+" name",Parent="Site Example"});c.Elements.Add(new BatchElement{Key=type+"B",Type=type,Name="Locked example",Parent="Network B",Problem="Source layer locked"});}
        foreach(var g in new[]{"Pipe Networks","Pressure Pipe Networks","Structures","Appurtenances","Fittings","Grading","Grading curve","Spot elevation","Slope","Marker"})c.Styles.Add(new BatchStyle{Group=g,Key=g+"Style",Name="Project approved — "+g});return c;
    }
    [STAThread]private static int Main()
    {
        try
        {
            Options().Validate();Check(true,"Valid pipe options");
            var a=new LabelBox(0,0,2,1);Check(!LabelCollisionPlanner.Clear(a,new[]{new LabelBox(1,0,3,1)},0),"Overlapping envelopes detected");Check(LabelCollisionPlanner.Clear(a,new[]{new LabelBox(3,0,4,1)},.5),"Separated envelopes accepted");Check(!LabelCollisionPlanner.Clear(a,new[]{new LabelBox(2.1,0,3,1)},.5),"Minimum gap enforced");Check(LabelCollisionPlanner.Offsets(25).Count()==48&&LabelCollisionPlanner.Offsets(25).All(p=>Math.Sqrt(p.Item1*p.Item1+p.Item2*p.Item2)<=25.0000001),"Bounded 48-candidate movement search");Reject(()=>new LabelBox(0,0,double.NaN,1),"Invalid extents rejected");var invalidLayout=Options();invalidLayout.LabelGap=-1;Reject(invalidLayout.Validate,"Negative label gap rejected");invalidLayout=Options();invalidLayout.SearchRadius=0;Reject(invalidLayout.Validate,"Zero movement radius rejected");
            Check(BatchTypes.All.Length==8,"All eight element categories");
            Check(BatchTypes.StyleGroup("Corridor","Slope")=="Slope"&&BatchTypes.StyleGroup("Pipe Networks","Slope")=="Pipe Networks","Type-specific style groups");
            var o=Options();o.Type="Fake";Reject(o.Validate,"Unknown type rejected");o=Options();o.Elements.Clear();Reject(o.Validate,"No checked elements rejected");o=Options();o.Elements.Add("A");Reject(o.Validate,"Duplicate elements rejected");o=Options();o.Style=null;Reject(o.Validate,"Missing style rejected");
            o=Options();o.Type="Grading";Reject(o.Validate,"Grading requires curve style");o.CurveStyle="C1";o.Validate();Check(true,"Grading line+curve styles");
            o=Options();o.Type="Surfaces";Reject(o.Validate,"Spot elevation requires marker");o.Marker="M1";o.Validate();Check(true,"Spot elevation marker accepted");o.Mode="Bogus";Reject(o.Validate,"Invalid terrain mode rejected");o.Mode="Slope";o.Marker=null;o.Validate();Check(true,"Slope does not require marker");
            foreach(var value in new[]{0,1,double.NaN,double.PositiveInfinity}){o=Options();o.Ratio=value;Reject(o.Validate,"Invalid relative ratio "+value);}
            o=Options();o.Spacing=0;Reject(o.Validate,"Zero grid spacing rejected");o=Options();o.Limit=10001;Reject(o.Validate,"Oversized batch rejected");o=Options();o.DuplicateTolerance=0;Reject(o.Validate,"Zero duplicate tolerance rejected");
            var pts=BatchPlanner.Grid(0,0,20,20,10,9).ToList();Check(pts.Count==9&&pts.Last().Item1==20,"Deterministic complete grid");Reject(()=>BatchPlanner.Grid(0,0,20,20,10,8).ToList(),"Grid cap fails, never truncates");Reject(()=>BatchPlanner.Grid(10,0,0,20,10,20).ToList(),"Reversed terrain bounds rejected");
            var plan=new BatchPlan{Options=Options()};var row=new BatchPlacement{Status="Ready",Element="A",Type="Pipe Networks",Ratio=.5,Include=true};plan.Rows.Add(row);BatchPlanner.ValidateChecked(plan,new[]{row});Check(true,"Checked ready preview accepted");Reject(()=>BatchPlanner.ValidateChecked(plan,new BatchPlacement[0]),"Empty checked batch rejected");Reject(()=>BatchPlanner.ValidateChecked(plan,new[]{row,row}),"Repeated checked row rejected");row.Status="Blocked";Reject(()=>BatchPlanner.ValidateChecked(plan,new[]{row}),"Blocked row cannot bypass check");
            Application.EnableVisualStyles();string folder=Path.GetFullPath("Tests/Artifacts/BatchAnnotation");Directory.CreateDirectory(folder);int nativeCalls=0;
            using(var form=new BatchAnnotationDialog(Catalog,options=>{options.Validate();return new BatchPlan{Options=options,Rows=new List<BatchPlacement>{new BatchPlacement{Element=options.Elements[0],Name="Ready example",Type=options.Type,Status="Ready",Include=true,Ratio=.5},new BatchPlacement{Element=options.Elements[0]+"B",Name="Existing example",Type=options.Type,Status="Existing label skipped"}}};},(p,rows,progress)=>{nativeCalls++;return rows.Count;}))
            {
                form.ShowInTaskbar=false;form.StartPosition=FormStartPosition.Manual;form.Location=new Point(-20000,-20000);form.Show();form.RefreshCatalog();form.PerformLayout();
                var type=Find<ComboBox>(form,"ElementType");var list=Find<CheckedListBox>(form,"Elements");var pin=Find<CheckBox>(form,"CivilProPin");
                Check(type.Items.Count==8&&!form.TopMost,"All categories and unpinned default");pin.Checked=true;Check(form.TopMost,"Pin enables topmost");pin.Checked=false;Check(!form.TopMost,"Unpin restores normal window");
                Check(Find<CheckBox>(form,"AvoidOverlaps").Checked&&Find<CheckBox>(form,"ArrangeExisting").Checked,"Auto layout includes checked existing labels by default");
                Check(list.CheckedItems.Count==0,"No automatic whole-drawing labeling");list.SetItemChecked(0,true);Check(list.CheckedItems.Count==0,"Blocked item cannot be checked");list.SetItemChecked(1,true);form.PreviewLabels();Check(form.CurrentPlan.Rows.Count==2,"Ready and existing preview rows shown");Check(nativeCalls==0,"Preview never invokes creation");
                var confirmed=Find<CheckBox>(form,"ConfirmBatch");confirmed.Checked=true;Check(Find<Button>(form,"ApplyBatch").Enabled,"Confirmed preview enables Apply");Find<NumericUpDown>(form,"RelativePosition").Value=.6M;Check(!confirmed.Checked&&form.CurrentPlan==null&&!Find<Button>(form,"ApplyBatch").Enabled,"Setting changes invalidate preview and confirmation");
                foreach(string category in BatchTypes.All)
                {
                    type.SelectedItem=category;Check(list.Items.Cast<BatchElement>().All(e=>e.Type==category),"Only selected type listed: "+category);
                    var styles=Find<ComboBox>(form,"LabelStyle");Check(styles.Items.Cast<BatchStyle>().All(s=>s.Group==BatchTypes.StyleGroup(category,"Spot elevation")),"Compatible styles only: "+category);
                    list.SetItemChecked(1,true);Find<Button>(form,"PreviewBatch").PerformClick();Check(Find<Label>(form,"ElapsedEstimate").Text.StartsWith("Elapsed"),"Preview displays elapsed time: "+category);
                    foreach(Size size in new[]{form.Size,form.MinimumSize})
                    {
                        form.Size=size;form.PerformLayout();form.Update();
                        foreach(var c in Children(form).Where(c=>c.Visible&&(c is Button||c is NumericUpDown||c is ComboBox||c is ProgressBar)))
                        {var pt=form.PointToClient(c.PointToScreen(Point.Empty));Check(pt.X>=0&&pt.X+c.Width<=form.ClientSize.Width&&pt.Y+c.Height<=form.ClientSize.Height,"Control fits "+category+" / "+c.Name);}
                    }
                    using(var bmp=new Bitmap(form.Width,form.Height)){form.DrawToBitmap(bmp,new Rectangle(Point.Empty,form.Size));bmp.Save(Path.Combine(folder,category.Replace(" ","-")+".png"));}
                }
                Find<ComboBox>(form,"TerrainMode").SelectedIndex=1;
                Check(Find<ComboBox>(form,"LabelStyle").Items.Cast<BatchStyle>().All(s=>s.Group=="Slope"),"Terrain mode switches to slope styles");
                Check(!Find<ComboBox>(form,"MarkerStyle").Enabled&&form.CurrentPlan==null,"Slope needs no marker and invalidates preview");
                Find<Button>(form,"PreviewBatch").PerformClick();Check(form.CurrentPlan.Options.Mode=="Slope","Slope mode retained in preview");
                Check(nativeCalls==0,"No native create or confirmation dialogs executed by fixtures");
                var layoutTabs=Children(form).OfType<TabControl>().Single();layoutTabs.SelectedIndex=2;form.PerformLayout();form.Update();
                foreach(var c in Children(form).Where(c=>c.Visible&&(c is CheckBox||c is NumericUpDown))){var pt=form.PointToClient(c.PointToScreen(Point.Empty));Check(pt.X+c.Width<=form.ClientSize.Width&&pt.Y+c.Height<=form.ClientSize.Height,"Overlap setting fits: "+c.Name);}
                using(var bmp=new Bitmap(form.Width,form.Height)){form.DrawToBitmap(bmp,new Rectangle(Point.Empty,form.Size));bmp.Save(Path.Combine(folder,"Overlap-settings.png"));}
            }
            using(var stream=System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("CivilPro.Frontend.Assets.BatchAnnotation.xaml"))
            {var icon=(System.Windows.Media.DrawingImage)System.Windows.Markup.XamlReader.Load(stream);Check(icon.Width==32&&icon.Height==32,"Embedded icon loads at 32 units");}
            Console.WriteLine(passed+" planner/UI checks passed. Native label creation, transaction rollback and Civil UI integration NOT exercised.");return 0;
        }catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
    }
}
