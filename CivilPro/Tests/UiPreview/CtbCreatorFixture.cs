// Real dialog, test-owned model snapshot. No Autodesk host/drawing calls.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using CivilPro.PlotStyles;
internal static class CtbCreatorFixture
{
    private static IEnumerable<Control> Descendants(Control root){foreach(Control child in root.Controls){yield return child;foreach(var nested in Descendants(child))yield return nested;}}
    public static void Verify(string folder)
    {
        var catalog=new CtbLayerCatalog{DrawingName="CTB preview example.dwg",UsesCtb=true};
        catalog.Palette[1]=0xff0000;catalog.Palette[2]=0xffff00;catalog.Palette[3]=0x00ff00;catalog.Palette[5]=0x0000ff;
        catalog.Layers.AddRange(new[]{
            new LayerPlotInfo{Name="C-ROAD-CENTRELINE",Aci=1,Rgb=0xff0000,LineweightHundredths=25,Linetype="CENTER",Plottable=true},
            new LayerPlotInfo{Name="C-ROAD-BOUNDARY",Aci=1,Rgb=0xff0000,LineweightHundredths=50,Linetype="Continuous",Plottable=true},
            new LayerPlotInfo{Name="C-TOPO-MAJOR",Aci=2,Rgb=0xffff00,LineweightHundredths=35,Linetype="Continuous",Plottable=true},
            new LayerPlotInfo{Name="C-RGB-EXAMPLE",Rgb=0x3ac0ba,LineweightHundredths=25,Linetype="Continuous",Plottable=true}});
        using(var form=new CivilPro.Commands.CtbCreatorDialog(catalog))
        {
            form.ShowInTaskbar=false;form.StartPosition=FormStartPosition.Manual;form.Location=new Point(-20000,-20000);form.Show();form.PerformLayout();form.Update();
            AllToolsFixture.VerifyTheme(form);
            var controls=Descendants(form).ToList();var create=controls.OfType<Button>().Single(b=>b.Name=="CreateCtb");
            if(create.Enabled)throw new Exception("CTB creation enabled before preview.");
            form.BuildPreview();
            var grid=controls.OfType<DataGridView>().Single(g=>g.Name=="CtbStandards");
            var audit=controls.OfType<DataGridView>().Single(g=>g.Name=="CtbLayers");
            if(grid.Rows.Count!=255||audit.Rows.Count!=4||!audit.ReadOnly)throw new Exception("CTB preview/layer audit incomplete.");
            if(!grid.Columns["Aci"].ReadOnly||!grid.Columns["Layers"].ReadOnly||grid.Columns["Lineweight"].ReadOnly)throw new Exception("CTB column edit safety incorrect.");
            var warning=controls.OfType<TextBox>().Single(t=>t.Name=="CtbWarnings");
            if(!warning.Text.Contains("TrueColor")||!warning.Text.Contains("ACI 1"))throw new Exception("CTB warnings absent.");
            controls.OfType<TextBox>().Single(t=>t.Name=="OutputCtb").Text=Path.GetFullPath(Path.Combine(folder,"preview-not-written.ctb"));
            var reviewed=controls.OfType<CheckBox>().Single(c=>c.Name=="ReviewedCtb");
            if(create.Enabled)throw new Exception("CTB creation enabled before reviewed confirmation.");
            reviewed.Checked=true;if(!create.Enabled)throw new Exception("Reviewed preview cannot proceed.");
            grid.Rows[0].Cells["Lineweight"].Value="0.35 mm";grid.EndEdit();if(reviewed.Checked||create.Enabled)throw new Exception("Preview edit did not invalidate review.");
            reviewed.Checked=true;controls.OfType<ComboBox>().Single(c=>c.Name=="OutputColorMode").SelectedIndex=1;
            if(grid.Rows.Count!=0||reviewed.Checked||create.Enabled)throw new Exception("Settings change did not invalidate preview.");
            form.BuildPreview();form.PerformLayout();form.Update();
            foreach(Size size in new[]{form.Size,form.MinimumSize})
            {
                form.Size=size;form.PerformLayout();form.Update();AllToolsFixture.VerifyTheme(form);
                foreach(var button in controls.OfType<Button>().Where(b=>b.Visible))
                {
                    var bounds=new Rectangle(form.PointToClient(button.PointToScreen(Point.Empty)),button.Size);
                    if(!form.ClientRectangle.Contains(bounds))throw new Exception("CTB action extends beyond window: "+button.Text+" "+bounds+" client "+form.ClientRectangle);
                }
                var bar=controls.OfType<ProgressBar>().Single(p=>p.Name=="CtbProgress");if(bar.Width<200||bar.Height<12)throw new Exception("CTB progress clipped.");
                using(var image=new Bitmap(form.Width,form.Height)){form.DrawToBitmap(image,new Rectangle(Point.Empty,form.Size));image.Save(Path.Combine(folder,"CTB-Creator-"+form.Width+".png"));}
            }
            Console.WriteLine("CTB UI: 255 editable standard entries, read-only layer audit, TrueColor/conflict warnings, mandatory preview/review, review invalidation and minimum-size rendering passed. No CTB file or drawing written by UI fixture.");
        }
    }
}
