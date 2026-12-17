// UI-only test doubles: no Autodesk drawing/native command operations.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using CivilPro.Models;
namespace Autodesk.AutoCAD.DatabaseServices
{
    public struct ObjectId
    {
        public int Value;
        public static bool operator ==(ObjectId a, ObjectId b) => a.Value == b.Value;
        public static bool operator !=(ObjectId a, ObjectId b) => a.Value != b.Value;
        public override bool Equals(object other) => other is ObjectId id && id.Value == Value;
        public override int GetHashCode() => Value;
    }
}
namespace CivilPro.Services
{
    public sealed class PressureNetworkMergeService : IDisposable
    {
        public event Action<string, int, int, TimeSpan, bool> Progress;
        public event Action<string> Finished;
        public void Start(PressureNetworkOption target, IList<PressureNetworkOption> sources) { Progress?.Invoke("Fixture", 0, sources.Count, TimeSpan.Zero, false); }
        public void RequestCancel() { Finished?.Invoke("Fixture cancelled"); }
        public void Dispose() { }
    }
}
internal static class PressureFixture
{
    private static IEnumerable<Control> Descendants(Control root)
    { foreach (Control child in root.Controls) { yield return child; foreach (var c in Descendants(child)) yield return c; } }
    public static void Verify(string folder)
    {
        var networks = new List<PressureNetworkOption> {
            new PressureNetworkOption { Id = new Autodesk.AutoCAD.DatabaseServices.ObjectId { Value = 1 }, Name = "Water main", Pipes = 10, Fittings = 3, Appurtenances = 1, HasPipeRuns = true },
            new PressureNetworkOption { Id = new Autodesk.AutoCAD.DatabaseServices.ObjectId { Value = 2 }, Name = "Water branch", Pipes = 6, Fittings = 2, HasPipeRuns = true },
            new PressureNetworkOption { Id = new Autodesk.AutoCAD.DatabaseServices.ObjectId { Value = 3 }, Name = "Reference supply", Pipes = 5, ReadOnly = true } };
        using (var form = new CivilPro.Commands.MergePressureNetworksDialog(new CivilPro.Services.PressureNetworkMergeService(), networks))
        {
            form.ShowInTaskbar = false; form.StartPosition = FormStartPosition.Manual; form.Location = new Point(-20000, -20000);
            form.Show(); form.PerformLayout(); form.Update();
            AllToolsFixture.VerifyTheme(form);
            var destination = Descendants(form).OfType<ComboBox>().Single(); var list = Descendants(form).OfType<CheckedListBox>().Single();
            if (destination.Items.Count != 2 || list.Items.Count != 2) throw new Exception("Pressure network lists incorrect.");
            list.SetItemChecked(1, true); if (list.GetItemChecked(1)) throw new Exception("Reference source must be blocked.");
            list.SetItemChecked(0, true); if (!list.GetItemChecked(0)) throw new Exception("Editable source must be selectable.");
            destination.SelectedIndex = 1;
            if (list.Items.Cast<PressureNetworkOption>().Any(n => n.Id == ((PressureNetworkOption)destination.SelectedItem).Id)) throw new Exception("Destination cannot be a source.");
            var bar = Descendants(form).OfType<ProgressBar>().Single(); if (bar.Height < 12 || bar.Width < 100) throw new Exception("Pressure progress bar clipped.");
            if (!Descendants(form).OfType<Label>().Any(l => l.Text.Contains("again for EACH merge"))) throw new Exception("Native-assisted notice missing.");
            using (var bitmap = new Bitmap(form.Width, form.Height)) { form.DrawToBitmap(bitmap, new Rectangle(Point.Empty, form.Size)); bitmap.Save(Path.Combine(folder, "Merge-pressure-networks-dialog.png")); }
            Console.WriteLine("Pressure dialog fixture: selection, destination exclusion, reference rejection, native-assistance notice and progress verified. No native merge executed.");
        }
    }
}
