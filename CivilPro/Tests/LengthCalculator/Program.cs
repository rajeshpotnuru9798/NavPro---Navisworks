using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Windows.Forms;
using CivilPro.Commands;
namespace CivilPro.NetworkInsights { public static class InsightMath { public static bool Finite(double d) => !double.IsNaN(d) && !double.IsInfinity(d); } }
internal static class Program
{
    static IEnumerable<Control> All(Control root) { foreach(Control c in root.Controls) { yield return c; foreach(var child in All(c)) yield return child; } }
    static string Read(ZipArchive zip,string name) { using(var reader=new StreamReader(zip.GetEntry(name).Open())) return reader.ReadToEnd(); }
    [STAThread] static int Main()
    {
        try {
            Application.EnableVisualStyles();
            var rows=new List<LengthResult>{new LengthResult{Handle="A1",Layer="=literal",Type="Polyline",Length=12.3456,Status="Measured"},new LengthResult{Handle="A2",Status="Not measured: test"}};
            string dir=Path.Combine("Tests","Artifacts","LengthCalculator-"+Guid.NewGuid().ToString("N")); Directory.CreateDirectory(dir);
            string file=Path.Combine(dir,"Report.xlsx"); LengthCalculatorReport.Write(file,rows,"Meters",true);
            using(var zip=ZipFile.OpenRead(file)) { string summary=Read(zip,"xl/worksheets/sheet1.xml"), detail=Read(zip,"xl/worksheets/sheet2.xml");
                if(!summary.Contains("12.3456")||!summary.Contains("Partial total")||!summary.Contains("INSUNITS: Meters")||!detail.Contains("=literal")||detail.Contains("<f>"))throw new Exception("Workbook values or literal text incorrect"); }
            var original=File.ReadAllBytes(file); bool rejected=false;
            try { LengthCalculatorReport.Write(file,rows,"Meters",true); } catch(IOException) { rejected=true; }
            if(!rejected || !original.SequenceEqual(File.ReadAllBytes(file)))throw new Exception("Existing workbook was not protected");
            using(var form=new LengthResultsDialog(rows,"Meters",true)) {
                form.ShowInTaskbar=false; form.StartPosition=FormStartPosition.Manual; form.Location=new Point(-20000,-20000); form.Size=form.MinimumSize; form.Show(); form.PerformLayout(); form.Update();
                var controls=All(form).ToList(); var button=controls.Single(c=>c.Name=="ExportExcel"); var label=controls.Single(c=>c.Name=="OverallLength");
                if(!button.Enabled||!label.Text.Contains("partial total"))throw new Exception("Export or partial total missing");
                foreach(var control in new[]{button,label})if(control.Right>control.Parent.ClientSize.Width||control.Bottom>control.Parent.ClientSize.Height)throw new Exception("Clipped action: "+control.Name);
                using(var bitmap=new Bitmap(form.Width,form.Height)){form.DrawToBitmap(bitmap,new Rectangle(0,0,bitmap.Width,bitmap.Height));bitmap.Save(Path.Combine(dir,"Minimum.png"));}
            }
            using(var form=new LengthResultsDialog(new List<LengthResult>(),"Undefined",false)) { if(All(form).Single(c=>c.Name=="ExportExcel").Enabled)throw new Exception("Empty export should be disabled"); }
            Console.WriteLine("Length Calculator workbook, partial totals, literal text, overwrite protection and minimum-size UI checks passed. Native Civil 3D was not exercised. PREVIEW="+Path.GetFullPath(dir));return 0;
        } catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
    }
}
