using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using CivilPro.Models;
internal static class XrefLayerUiFixture
{
    private static IEnumerable<Control> All(Control root) { foreach(Control child in root.Controls){yield return child;foreach(var nested in All(child))yield return nested;} }
    public static void Verify()
    {
        string folder=Path.GetFullPath("Tests/Artifacts/XrefLayers");Directory.CreateDirectory(folder);
        using(var form=new CivilPro.Commands.XrefSelectionDialog(new List<XrefCandidate>{new XrefCandidate{Name="Site",Path="C:/Example/Site.dwg",Type="Attached",Status="Resolved"}}))
        {
            form.ShowInTaskbar=false;form.StartPosition=FormStartPosition.Manual;form.Location=new Point(-20000,-20000);form.Show();form.PerformLayout();
            var mode=All(form).OfType<ComboBox>().Single(c=>c.Name=="LayerVisibilityMode");
            if(form.LayerMode!=XrefLayerMode.KeepLayersIntact || mode.Items.Count!=2)throw new Exception("Safe default/two options missing");
            if((string)mode.Items[0]!="Keep Layers Intact" || (string)mode.Items[1]!="Reset all layers")throw new Exception("Wrong option captions");
            mode.SelectedIndex=1;if(form.LayerMode!=XrefLayerMode.ResetAllLayers)throw new Exception("Mode selection not propagated");
            bool called=false;form.BindRequested+=_=>{called=true;if(mode.Enabled)throw new Exception("Mode remains editable during binding");};
            All(form).OfType<Button>().Single(b=>b.Text=="Bind Selected").PerformClick();
            if(!called || !mode.Enabled)throw new Exception("Busy/re-enable flow failed");
            foreach(var size in new[]{new Size(1290,740),form.MinimumSize})
            {
                form.Size=size;form.PerformLayout();AllToolsFixture.VerifyTheme(form);
                var rect=form.RectangleToClient(mode.RectangleToScreen(mode.ClientRectangle));
                if(rect.Right>form.ClientSize.Width || rect.Left<0)throw new Exception("Layer dropdown clipped");
                var status=All(form).OfType<Label>().Single(l=>l.Name=="BindProgressStatus");
                var statusRect=form.RectangleToClient(status.RectangleToScreen(status.ClientRectangle));
                if(rect.IntersectsWith(statusRect))throw new Exception("Layer dropdown overlaps status");
                using(var bitmap=new Bitmap(form.Width,form.Height)){form.DrawToBitmap(bitmap,new Rectangle(Point.Empty,form.Size));bitmap.Save(Path.Combine(folder,"Bind-XREF-"+size.Width+".png"));}
            }
        }
        Console.WriteLine("PASS XREF options/captions/default, busy wiring, mode propagation, minimum layout and shared theme. No native binding executed.");
    }
}
