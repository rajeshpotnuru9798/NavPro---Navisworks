// UI-only managed service double: never accesses an Autodesk drawing.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using CivilPro.Models;
namespace CivilPro.Services
{
    public sealed class AlignmentMergeService
    {
        public AlignmentMergeResult Merge(Autodesk.AutoCAD.ApplicationServices.Document doc, Autodesk.AutoCAD.DatabaseServices.ObjectId target, IList<Autodesk.AutoCAD.DatabaseServices.ObjectId> sources, Action<string,int,int,TimeSpan,bool> progress)
        { throw new InvalidOperationException("UI fixture must not merge a drawing"); }
    }
}
internal static class AlignmentFixture
{
    private static IEnumerable<Control> Descendants(Control root)
    { foreach (Control child in root.Controls) { yield return child; foreach (var nested in Descendants(child)) yield return nested; } }
    public static void Verify(string folder)
    {
        var alignments = new List<AlignmentOption> {
            new AlignmentOption { Id=new Autodesk.AutoCAD.DatabaseServices.ObjectId {Value=1}, Name="Main road — destination", Entities=12, Length=1200 },
            new AlignmentOption { Id=new Autodesk.AutoCAD.DatabaseServices.ObjectId {Value=2}, Name="East extension", Entities=6, Length=650 },
            new AlignmentOption { Id=new Autodesk.AutoCAD.DatabaseServices.ObjectId {Value=3}, Name="Survey reference", Entities=8, ReadOnly=true, DestinationRestriction="Reference" },
            new AlignmentOption { Id=new Autodesk.AutoCAD.DatabaseServices.ObjectId {Value=4}, Name="Dynamic offset", Entities=7, DestinationRestriction="Dynamic offset" },
            new AlignmentOption { Id=new Autodesk.AutoCAD.DatabaseServices.ObjectId {Value=5}, Name="Empty", Entities=0, DestinationRestriction="Empty" } };
        using (var form = new CivilPro.Commands.MergeAlignmentsDialog(new CivilPro.Services.AlignmentMergeService(),new Autodesk.AutoCAD.ApplicationServices.Document(),alignments))
        {
            form.ShowInTaskbar=false; form.StartPosition=FormStartPosition.Manual; form.Location=new Point(-20000,-20000); form.Show(); form.PerformLayout(); form.Update();
            AllToolsFixture.VerifyTheme(form);
            var controls=Descendants(form).ToList(); var target=controls.OfType<ComboBox>().Single(); var sources=controls.OfType<CheckedListBox>().Single();
            if (target.Items.Count!=2 || sources.Items.Count!=4) throw new Exception("Alignment selection lists are incorrect.");
            for (int i=0;i<sources.Items.Count;i++) { var item=(AlignmentOption)sources.Items[i]; sources.SetItemChecked(i,true); if (sources.GetItemChecked(i)!=( !item.ReadOnly && item.Entities>0)) throw new Exception("Source guard incorrect: "+item.Name); }
            target.SelectedIndex=1;
            if (sources.Items.Cast<AlignmentOption>().Any(a=>a.Id==((AlignmentOption)target.SelectedItem).Id) || sources.CheckedItems.Count!=0) throw new Exception("Destination exclusion/selection reset failed.");
            var bar=controls.OfType<ProgressBar>().Single(); var estimate=controls.OfType<Label>().Single(c=>c.Name=="TimeEstimate");
            if (bar.Height<12 || bar.Width<100 || estimate.Height<30 || !estimate.Text.Contains("Remaining")) throw new Exception("Alignment status/ETA not visible.");
            if (!controls.OfType<Label>().Any(l=>l.Text.Contains("Sources are kept.") && l.Text.Contains("NOT merged"))) throw new Exception("Geometry-only/source-retention warning missing.");
            if (form.AcceptButton==null || form.CancelButton==null) throw new Exception("Alignment keyboard actions missing.");
            using (var bitmap=new Bitmap(form.Width,form.Height)) { form.DrawToBitmap(bitmap,new Rectangle(Point.Empty,form.Size)); bitmap.Save(Path.Combine(folder,"Merge-alignments-dialog.png")); }
            form.Size=form.MinimumSize; form.PerformLayout();
            foreach (var button in controls.OfType<Button>()) if (button.Bottom>button.Parent.ClientSize.Height) throw new Exception("Alignment actions clipped at minimum size.");
            Console.WriteLine("Alignment dialog fixture: multi-selection, destination exclusion, read-only/empty guards, warnings, visible progress/ETA and keyboard actions verified. No Autodesk execution.");
        }
    }
}
