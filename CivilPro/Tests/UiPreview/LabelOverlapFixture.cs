// UI-only doubles. No Autodesk native DLL is loaded or drawing modified.
using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using CivilPro.LabelOverlap;
namespace Autodesk.AutoCAD.Geometry
{
    public struct Point3d
    {
        public double X,Y,Z;
        public Point3d(double x,double y,double z){X=x;Y=y;Z=z;}
        public override string ToString()=>"("+X+", "+Y+", "+Z+")";
    }
}
namespace CivilPro.LabelOverlap
{
    public sealed class LabelOverlapService:IDisposable
    {
        public static LabelOverlapService LastCreated;
        public bool Disposed;
        public LabelWindowContext State=new LabelWindowContext{Available=true};
        public LabelOverlapService(Autodesk.AutoCAD.ApplicationServices.Document document=null){LastCreated=this;}
        public LabelWindowContext WindowContext()=>State;
        public void Dispose(){Disposed=true;}
        public int SelectedCount=>1;
        public string LastCategory;public string[] LastKeys;
        public bool LastExact;public double LastX,LastY;
        public System.Collections.Generic.List<OverlapElement> ScanCatalog()=>OverlapCategories.All.Select((c,i)=>new OverlapElement{Key="fixture-"+i,Category=c,Name=c=="Pipe Networks"?"Storm pipe P-01":c+" element",LabelCount=2}).ToList();
        public void SetScope(string category,System.Collections.Generic.IEnumerable<string> keys){LastCategory=category;LastKeys=keys.ToArray();if(LastKeys.Length==0)throw new InvalidOperationException("No checked elements.");}
        public OverlapPlan Preview(double gap,double radius,Action<string,int,int,TimeSpan> progress,bool exactOffset=false,double offsetX=0,double offsetY=0)
        {
            LastExact=exactOffset;LastX=offsetX;LastY=offsetY;
            var p=new OverlapPlan{Gap=gap,DrawingRevision=State.Revision,Summary="Fixture: 3 annotations scanned; 1 proposed move; pinned labels fixed."};
            p.Rows.Add(new OverlapMove{Id=new Autodesk.AutoCAD.DatabaseServices.ObjectId{Value=1},Handle="A1",Type="PipeLabel",Layer="Drainage labels",Status="Ready",Include=true,Stamp="fixture",Original=new Autodesk.AutoCAD.Geometry.Point3d(1,1,0),Target=new Autodesk.AutoCAD.Geometry.Point3d(exactOffset?1+offsetX:5,exactOffset?1+offsetY:3,0)});
            p.Envelopes.Add(new OverlapEnvelope{Handle="A1",MinX=0,MinY=0,MaxX=3,MaxY=2,AfterMinX=5,AfterMinY=4,AfterMaxX=8,AfterMaxY=6,Conflicting=true,Moved=true});
            p.Envelopes.Add(new OverlapEnvelope{Handle="A2",MinX=1,MinY=1,MaxX=4,MaxY=3,AfterMinX=1,AfterMinY=1,AfterMaxX=4,AfterMaxY=3,Conflicting=true});
            p.Rows.Add(new OverlapMove{Handle="A2",Type="StructureLabel",Status="Skipped: pinned",Stamp="fixture"});
            progress("Fixture scan",3,3,TimeSpan.FromSeconds(1));return p;
        }
        public int Apply(OverlapPlan plan,Action<string,int,int,TimeSpan> progress)=>throw new InvalidOperationException("UI fixture must never apply native changes.");
    }
}
internal static class LabelOverlapFixture
{
    private static System.Collections.Generic.IEnumerable<Control> All(Control root){foreach(Control c in root.Controls){yield return c;foreach(var n in All(c))yield return n;}}
    public static void Verify(string output)
    {
        var service=new LabelOverlapService();
        using(var form=new CivilPro.Commands.LabelOverlapperDialog(service))
        {
            form.StartPosition=FormStartPosition.Manual;form.Location=new Point(-20000,-20000);form.ShowInTaskbar=false;form.Show();
            // Test-owned form only: deliver Shown so the detached catalog loads.
            // Production never pumps messages inside a native transaction.
            System.Windows.Forms.Application.DoEvents();
            var controls=All(form).ToList();var apply=controls.OfType<Button>().Single(b=>b.Text=="Apply checked moves");
            if(apply.Enabled)throw new Exception("Apply must require preview.");
            var category=controls.OfType<ComboBox>().Single(c=>c.Name=="ElementCategory");
            var elements=controls.OfType<CheckedListBox>().Single();
            if(category.Items.Count<8||elements.Items.Count!=1||elements.CheckedItems.Count!=0)throw new Exception("Category catalog must load automatically without selecting elements.");
            if(controls.OfType<Button>().Single(b=>b.Text=="Scan / Preview").Enabled)throw new Exception("Preview must be disabled with no checked elements.");
            elements.SetItemChecked(0,true);
            var summary=controls.OfType<Label>().Single(l=>l.Name=="SelectionSummary");
            if(!summary.Text.Contains("1 / 1 checked")||!summary.Text.Contains("2 labels"))throw new Exception("Selection count must match the checked source and label counts.");
            controls.OfType<Button>().Single(b=>b.Text=="Scan / Preview").PerformClick();
            if(service.LastCategory!="Pipe Networks"||service.LastKeys.Single()!="fixture-0")throw new Exception("Only checked category elements may be sent for preview.");
            if(!apply.Enabled||controls.OfType<DataGridView>().Single().Rows.Count!=2)throw new Exception("Preview binding or apply state failed.");
            var previewGrid=controls.OfType<DataGridView>().Single();previewGrid.Rows[0].Cells[0].Value=false;form.UpdateHostContext();
            if(apply.Enabled)throw new Exception("Apply must be disabled when all move rows are unchecked.");
            previewGrid.Rows[0].Cells[0].Value=true;form.UpdateHostContext();if(!apply.Enabled)throw new Exception("Rechecking a ready move must enable Apply.");
            var exact=controls.OfType<CheckBox>().Single(c=>c.Name=="ExactLabelOffset");var xOffset=controls.OfType<NumericUpDown>().Single(c=>c.Name=="LabelOffsetX");var yOffset=controls.OfType<NumericUpDown>().Single(c=>c.Name=="LabelOffsetY");
            if(xOffset.Enabled||yOffset.Enabled)throw new Exception("Manual offsets must be disabled in automatic mode.");
            exact.Checked=true;xOffset.Value=5;yOffset.Value=-2;
            if(apply.Enabled||!xOffset.Enabled||!yOffset.Enabled)throw new Exception("Offset mode/values must invalidate old preview.");
            controls.OfType<Button>().Single(b=>b.Text=="Scan / Preview").PerformClick();
            if(!service.LastExact||service.LastX!=5||service.LastY!=-2)throw new Exception("Exact offset inputs did not reach preview.");
            var rows=(System.ComponentModel.BindingList<OverlapMove>)controls.OfType<DataGridView>().Single().DataSource;
            if(rows[0].OffsetX!=5||rows[0].OffsetY!=-2||!controls.OfType<DataGridView>().Single().Columns.Cast<DataGridViewColumn>().Any(c=>c.HeaderText=="X offset"))throw new Exception("Preview must show signed X/Y offset columns.");
            foreach(var size in new[]{new Size(1100,760),form.MinimumSize})
            {
                form.Size=size;form.PerformLayout();form.Update();
                foreach(var b in controls.Where(c=>c is Button||c==xOffset||c==yOffset||c==exact||c==summary))
                {var p=form.PointToClient(b.PointToScreen(Point.Empty));if(p.X<0||p.Y<0||p.X+b.Width>form.ClientSize.Width||p.Y+b.Height>form.ClientSize.Height)throw new Exception("Clipped Label Overlapper action: "+b.Text);}
                var tabs=controls.OfType<TabControl>().Single();for(int i=0;i<tabs.TabPages.Count;i++){tabs.SelectedIndex=i;form.Update();using(var bmp=new Bitmap(form.Width,form.Height)){form.DrawToBitmap(bmp,new Rectangle(Point.Empty,form.Size));bmp.Save(Path.Combine(output,"LabelOverlapper-"+size.Width+"-"+i+".png"));}}
            }
            var pin=controls.OfType<CheckBox>().Single(c=>c.Name=="CivilProPin");pin.Checked=true;if(!form.TopMost)throw new Exception("Pin failed.");pin.Checked=false;
            service.State.Available=false;service.State.Message="Finish active command.";form.UpdateHostContext();
            if(apply.Enabled||controls.OfType<Button>().Single(b=>b.Text=="Refresh drawing").Enabled)throw new Exception("Host command must block native actions.");
            service.State.Available=true;form.UpdateHostContext();if(!apply.Enabled)throw new Exception("View-only host access should retain unchanged preview.");
            service.State.Available=false;service.State.OtherDrawing=true;form.UpdateHostContext();
            service.State.Available=true;service.State.OtherDrawing=false;form.UpdateHostContext();if(apply.Enabled)throw new Exception("Drawing switch must invalidate preview.");
            controls.OfType<Button>().Single(b=>b.Text=="Scan / Preview").PerformClick();
            service.State.Revision++;form.UpdateHostContext();if(apply.Enabled||elements.Items.Count!=0)throw new Exception("Drawing change must clear stale catalog and preview.");
            controls.OfType<Button>().Single(b=>b.Text=="Refresh drawing").PerformClick();
            service.State.Revision++;controls.OfType<Button>().Single(b=>b.Text=="Refresh drawing").PerformClick();
            if(elements.Items.Count!=1)throw new Exception("Refreshing before timer delivery must retain the freshly loaded catalog.");
            controls.OfType<NumericUpDown>().First().Value+=1;if(apply.Enabled)throw new Exception("Changed settings must invalidate preview.");
            category.SelectedItem="Structures";if(apply.Enabled||elements.CheckedItems.Count!=0||((OverlapElement)elements.Items[0]).Category!="Structures")throw new Exception("Category change must reset scope and invalidate preview.");
            foreach(string c in OverlapCategories.All){category.SelectedItem=c;if(elements.Items.Count!=1||elements.CheckedItems.Count!=0)throw new Exception("Category filtering failed: "+c);}
            form.Close();
        }
        VerifyModelessCommand();
        Console.WriteLine("Label Overlapper UI fixture passed: category preview, exact signed offsets and columns, invalidation, minimum-size controls, pin and schematic rendering. Native service untested.");
    }
    private static void VerifyModelessCommand()
    {
        var manager=Autodesk.AutoCAD.ApplicationServices.Application.DocumentManager;
        var doc=new Autodesk.AutoCAD.ApplicationServices.Document();manager.MdiActiveDocument=doc;
        int shows=0;Form opened=null;
        Autodesk.AutoCAD.ApplicationServices.Application.ModelessFixture=form=>{shows++;opened=form;form.ShowInTaskbar=false;form.StartPosition=FormStartPosition.Manual;form.Location=new Point(-20000,-20000);form.Show();};
        try
        {
            var command=new CivilPro.Commands.LabelOverlapperCommand();command.Open();System.Windows.Forms.Application.DoEvents();command.Open();
            if(shows!=1||opened==null||opened.Modal||manager.DestroyHandlers!=1)throw new Exception("Command must reuse one modeless window with one drawing-close handler.");
            var service=LabelOverlapService.LastCreated;manager.RaiseDestroy(doc);
            if(!opened.IsDisposed||!service.Disposed||manager.DestroyHandlers!=0)throw new Exception("Closing the bound drawing must dispose the modeless window/service and detach events.");
            System.Windows.Forms.Application.DoEvents(); // Drain test-owned close messages before testing a new window.
            manager.MdiActiveDocument=new Autodesk.AutoCAD.ApplicationServices.Document();command.Open();System.Windows.Forms.Application.DoEvents();
            var secondService=LabelOverlapService.LastCreated;All(opened).OfType<Button>().Single(b=>b.Text=="Close").PerformClick();
            if(shows!=2||!opened.IsDisposed||!secondService.Disposed||manager.DestroyHandlers!=0)throw new Exception("Modeless Close button must close, clean events and permit reopening.");
            System.Windows.Forms.Application.DoEvents();command.Open();System.Windows.Forms.Application.DoEvents();
            var disposedService=LabelOverlapService.LastCreated;opened.Dispose();
            if(shows!=3||!disposedService.Disposed||manager.DestroyHandlers!=0)throw new Exception("Direct form disposal must also release the service and document event handler.");
        }
        finally{opened?.Dispose();Autodesk.AutoCAD.ApplicationServices.Application.ModelessFixture=null;manager.MdiActiveDocument=null;}
        Console.WriteLine("Modeless Label Overlapper command fixture passed: one reusable non-modal window and drawing-close cleanup; no native host execution.");
    }
}
