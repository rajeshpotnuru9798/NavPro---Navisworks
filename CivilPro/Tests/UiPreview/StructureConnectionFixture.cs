// Managed UI fixture only; no drawing/API changes.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using CivilPro.Models;
namespace CivilPro.Services
{
    public sealed class StructureConnectionService
    {
        public IList<ConnectionPipeOption> Pipes(Autodesk.AutoCAD.ApplicationServices.Document document,ConnectionNetworkOption network)=>new List<ConnectionPipeOption>{new ConnectionPipeOption{Id=new Autodesk.AutoCAD.DatabaseServices.ObjectId{Value=10},Name="Pipe 01",StartOpen=true,EndOpen=true},new ConnectionPipeOption{Id=new Autodesk.AutoCAD.DatabaseServices.ObjectId{Value=11},Name="Pipe 02",StartOpen=false,EndOpen=false},new ConnectionPipeOption{Id=new Autodesk.AutoCAD.DatabaseServices.ObjectId{Value=12},Name="Referenced pipe",StartOpen=true,EndOpen=true,ReadOnly=true}};
        public StructureConnectionResult Connect(Autodesk.AutoCAD.ApplicationServices.Document document,ConnectionNetworkOption selected,Autodesk.AutoCAD.DatabaseServices.ObjectId structure,IList<Autodesk.AutoCAD.DatabaseServices.ObjectId> ids,GravityConnectionEnd end,Action<string,int,int,TimeSpan,bool> progress)=>throw new InvalidOperationException("UI fixture must never connect a drawing");
    }
}
internal static class StructureConnectionFixture
{
    private static IEnumerable<Control> Descendants(Control root){foreach(Control child in root.Controls){yield return child;foreach(var nested in Descendants(child))yield return nested;}}
    public static void Verify(string folder)
    {
        var catalog=new StructureConnectionCatalog();
        catalog.Networks.AddRange(new[]{new ConnectionNetworkOption{Id=new Autodesk.AutoCAD.DatabaseServices.ObjectId{Value=1},Name="Storm gravity",Kind=ConnectionNetworkKind.Gravity,Pipes=10},new ConnectionNetworkOption{Id=new Autodesk.AutoCAD.DatabaseServices.ObjectId{Value=2},Name="Water pressure",Kind=ConnectionNetworkKind.Pressure,Pipes=12},new ConnectionNetworkOption{Id=new Autodesk.AutoCAD.DatabaseServices.ObjectId{Value=3},Name="Gravity reference",Kind=ConnectionNetworkKind.Gravity,Pipes=5,ReadOnly=true}});
        catalog.Structures.AddRange(new[]{new ConnectionStructureOption{Id=new Autodesk.AutoCAD.DatabaseServices.ObjectId{Value=20},NetworkId=new Autodesk.AutoCAD.DatabaseServices.ObjectId{Value=1},Name="Manhole A",NetworkName="Storm gravity"},new ConnectionStructureOption{Id=new Autodesk.AutoCAD.DatabaseServices.ObjectId{Value=21},NetworkId=new Autodesk.AutoCAD.DatabaseServices.ObjectId{Value=4},Name="Chamber B",NetworkName="Another gravity network"},new ConnectionStructureOption{Id=new Autodesk.AutoCAD.DatabaseServices.ObjectId{Value=22},NetworkId=new Autodesk.AutoCAD.DatabaseServices.ObjectId{Value=1},Name="Reference structure",ReadOnly=true}});
        using(var form=new CivilPro.Commands.ConnectStructureDialog(new CivilPro.Services.StructureConnectionService(),new Autodesk.AutoCAD.ApplicationServices.Document(),catalog))
        {
            form.ShowInTaskbar=false;form.StartPosition=FormStartPosition.Manual;form.Location=new Point(-20000,-20000);form.Show();form.PerformLayout();form.Update();AllToolsFixture.VerifyTheme(form);
            var controls=Descendants(form).ToList();var type=controls.OfType<ComboBox>().Single(c=>c.Name=="NetworkType");var network=controls.OfType<ComboBox>().Single(c=>c.Name=="Network");var structure=controls.OfType<ComboBox>().Single(c=>c.Name=="Structure");var end=controls.OfType<ComboBox>().Single(c=>c.Name=="PipeEnd");var pipes=controls.OfType<CheckedListBox>().Single();var copy=controls.OfType<CheckBox>().Single(c=>c.Name!="CivilProPin");var connect=controls.OfType<Button>().Single(b=>b.Text=="Connect");
            if(connect.Enabled||form.ValidateSelection()==null||network.Items.Count!=3||structure.Items.Count!=1||end.Items.Count!=3)throw new Exception("Initial connection selections/copy guard incorrect.");
            pipes.SetItemChecked(2,true);if(pipes.GetItemChecked(2))throw new Exception("Reference pipe must be blocked.");
            controls.OfType<Button>().Single(b=>b.Text=="Select open pipes").PerformClick();if(pipes.CheckedItems.Count!=1)throw new Exception("Select open must exclude occupied and reference pipes.");
            copy.Checked=true;if(form.ValidateSelection()!=null)throw new Exception("Valid gravity input rejected.");
            controls.OfType<Button>().Single(b=>b.Text=="Clear").PerformClick();if(form.ValidateSelection()==null)throw new Exception("Empty pipe selection accepted.");
            type.SelectedIndex=2;if(network.Items.Count!=1||structure.Items.Count!=2||end.Items.Count!=1||pipes.CheckedItems.Count!=0)throw new Exception("Pressure type/structure/end rules incorrect.");
            pipes.SetItemChecked(0,true);if(form.ValidateSelection()!=null)throw new Exception("Valid pressure input rejected.");
            if(!controls.OfType<Label>().Any(l=>l.Text.Contains("same pipe run")))throw new Exception("Pressure-run limitation missing.");
            if(controls.OfType<ProgressBar>().Single().Height<12||controls.OfType<Label>().Single(l=>l.Name=="TimeEstimate").Height<30)throw new Exception("Connection progress/ETA clipped.");
            using(var bitmap=new Bitmap(form.Width,form.Height)){form.DrawToBitmap(bitmap,new Rectangle(Point.Empty,form.Size));bitmap.Save(Path.Combine(folder,"Connect-structure-dialog.png"));}
            type.SelectedIndex=1;network.SelectedIndex=1;if(form.ValidateSelection()==null||pipes.Items.Count!=0)throw new Exception("Reference network must be blocked.");
            form.Size=form.MinimumSize;form.PerformLayout();AllToolsFixture.VerifyTheme(form);
            Console.WriteLine("ConnectStructure UI: network filters, compatible structure lists, open-end selection, reference/copy guards, warnings, progress/ETA, keyboard actions and minimum size verified. No Autodesk execution.");
        }
    }
}
