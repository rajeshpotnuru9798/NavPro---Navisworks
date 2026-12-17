using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
using CivilPro.Export;

internal static class ExportWorkflowFixture
{
    private static T Field<T>(object instance,string name) => (T)instance.GetType().GetField(name,BindingFlags.NonPublic|BindingFlags.Instance).GetValue(instance);
    private static int checks;
    private static void Check(bool value,string message) { if(!value)throw new Exception(message);checks++;Console.WriteLine("PASS "+message); }
    public static void Verify()
    {
        string folder=Path.GetFullPath("Tests/Artifacts/SmartDwgExport"); Directory.CreateDirectory(folder);
        using(var form=new CivilPro.Commands.DwgPdfExportDialog(new Autodesk.AutoCAD.ApplicationServices.Document()))
        {
            form.ShowInTaskbar=false;form.StartPosition=FormStartPosition.Manual;form.Location=new Point(-20000,-20000);form.Show();form.PerformLayout();
            Field<TextBox>(form,"outputFolder").Text=folder;
            var start=Field<Button>(form,"start");var auto=Field<CheckBox>(form,"checkBeforeExport");
            var log=Field<TextBox>(form,"log");var stage=Field<Label>(form,"stage");
            Check(start.Text=="Export DWG / PDF" && auto.Checked,"primary action explicitly exports; preflight enabled by default");
            int exports=DwgPdfExportService.Starts, checksBefore=ExportPreflightService.Starts;
            start.PerformClick();
            Check(ExportPreflightService.Starts==checksBefore+1 && DwgPdfExportService.Starts==exports+1,"primary action advances from successful check into real export adapter");
            Check(DwgPdfExportService.LastOptions.ExportDwg && DwgPdfExportService.LastOptions.ExportPdf,"both selected output formats passed to export adapter");
            Check(stage.Text.StartsWith("No DWG or PDF files exported"),"zero file result cannot be reported as success");
            exports=DwgPdfExportService.Starts;
            Check(form.GetType().GetField("preflight",BindingFlags.NonPublic|BindingFlags.Instance)==null && !log.Text.Contains("Report:"),"no report-only action or report-file output in the dialog");
            var failed=new DrawingExportResult();failed.Records.Add(new ExportRecord{Status="Failed",Message="Fixture invalid page setup"});ExportPreflightService.NextResult=failed;
            start.PerformClick();Check(DwgPdfExportService.Starts==exports && stage.Text.Contains("blocking issues"),"failed preflight blocks automatic export with actionable state");
            ExportPreflightService.NextResult=new DrawingExportResult{Cancelled=true};start.PerformClick();
            Check(DwgPdfExportService.Starts==exports && stage.Text.Contains("cancelled"),"cancelled preflight never starts export");
            checksBefore=ExportPreflightService.Starts;auto.Checked=false;
            var success=new DrawingExportResult();success.Records.Add(new ExportRecord{Status="Succeeded",Output=Path.Combine(folder,"fixture.dwg")});success.Records.Add(new ExportRecord{Status="Succeeded",Output=Path.Combine(folder,"fixture.pdf")});DwgPdfExportService.NextResult=success;
            start.PerformClick();Check(ExportPreflightService.Starts==checksBefore && DwgPdfExportService.Starts==exports+1,"optional direct export bypasses check-only adapter");
            Check(log.Text.Contains("DWG files: 1 | PDF files: 1") && stage.Text=="Export completed","verified file results appear in final DWG/PDF summary");
            Field<TabControl>(form,"tabs").SelectedIndex=0;
            form.Size=form.MinimumSize;form.PerformLayout();
            foreach(var button in new[]{start,Field<Button>(form,"close")}) { var bounds=form.RectangleToClient(button.RectangleToScreen(button.ClientRectangle)); Check(bounds.Left>=0 && bounds.Right<=form.ClientSize.Width && bounds.Bottom<=form.ClientSize.Height,"action fits minimum size: "+button.Text); }
            using(var bitmap=new Bitmap(form.Width,form.Height)){form.DrawToBitmap(bitmap,new Rectangle(Point.Empty,form.Size));bitmap.Save(Path.Combine(folder,"Smart-DWG-Export.png"));}
        }
        Console.WriteLine(checks+" managed export-workflow checks passed. No Autodesk native DWG/PDF export was exercised.");
    }
}
