// UI-only fixture: no Autodesk assemblies or real drawing operations.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using CivilPro.Export;

namespace Autodesk.AutoCAD.ApplicationServices
{
    public sealed class Document { public string Name {get;set;}="Fixture.dwg"; public string LastCommand {get;private set;} public Editor Editor { get; } = new Editor(); public void SendStringToExecute(string a, bool b, bool c, bool d) { LastCommand=a; } }
    public sealed class Editor { public void WriteMessage(string message, params object[] values) { if(message.Contains("Label Overlapper:"))Console.WriteLine("Fixture command error: "+message); } }
    public delegate void DocumentCollectionEventHandler(object sender,DocumentCollectionEventArgs args);
    public sealed class DocumentCollectionEventArgs:EventArgs{public Document Document{get;set;}}
    public sealed class DocumentCollection
    {
        public Document MdiActiveDocument { get; set; }
        public event DocumentCollectionEventHandler DocumentToBeDestroyed;
        public int DestroyHandlers=>DocumentToBeDestroyed?.GetInvocationList().Length??0;
        public void RaiseDestroy(Document document)=>DocumentToBeDestroyed?.Invoke(this,new DocumentCollectionEventArgs{Document=document});
    }
    public static class Application
    {
        public static event EventHandler Idle;
        public static DocumentCollection DocumentManager { get; } = new DocumentCollection();
        public static void RaiseIdle() => Idle?.Invoke(null, EventArgs.Empty);
        public static Action<Form> ModalFixture;
        public static void ShowModalDialog(Form form) => ModalFixture?.Invoke(form);
        public static Action<Form> ModelessFixture;
        public static void ShowModelessDialog(Form form)=>ModelessFixture?.Invoke(form);
    }
}
namespace CivilPro.Export
{
    public sealed class ExportPreflightService
    {
        public static int Starts;
        public static DrawingExportResult NextResult;
        public event Action<ExportProgress> Progress;
        public event Action<ExportRecord> Record;
        public event Action<DrawingExportResult> Finished;
        public void Start(Autodesk.AutoCAD.ApplicationServices.Document d,IList<ExportDrawingItem> list,DrawingExportOptions options)
        {Starts++; var result=NextResult??new DrawingExportResult(); NextResult=null; Progress?.Invoke(new ExportProgress{Stage="Fixture preflight",Total=1});Record?.Invoke(new ExportRecord());Finished?.Invoke(result);}
        public void RequestCancel() { }
    }
    public sealed class ExportProgress { public string Stage; public int Completed; public int Total; public bool AtomicOperation; public TimeSpan Elapsed; }
    public sealed class DwgPdfExportService
    {
        public static int Starts;
        public static DrawingExportOptions LastOptions;
        public static DrawingExportResult NextResult;
        public event Action<ExportProgress> Progress;
        public event Action<ExportRecord> Record;
        public event Action<DrawingExportResult> Finished;
        public void Start(Autodesk.AutoCAD.ApplicationServices.Document d, IList<ExportDrawingItem> list, DrawingExportOptions options)
        { Starts++; LastOptions=options; var result=NextResult??new DrawingExportResult(); NextResult=null; Progress?.Invoke(new ExportProgress { Stage = "Fixture", Total = 1 }); Record?.Invoke(new ExportRecord()); Finished?.Invoke(result); }
        public void RequestCancel() { }
        public static ExportDrawingItem InspectActive(Autodesk.AutoCAD.ApplicationServices.Document d)
        {
            var item = new ExportDrawingItem { DisplayName = "Site Example", SourcePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Site Example.dwg"), FromActiveDrawing = true };
            item.Layouts.Add(new ExportLayoutItem { Name = "Model", IsModel = true });
            item.Layouts.Add(new ExportLayoutItem { Name = "Sheet 01 — General arrangement", Selected = true });
            item.Layouts.Add(new ExportLayoutItem { Name = "Sheet 02 — Plan and profile", Selected = true });
            return item;
        }
        public static ExportDrawingItem InspectFile(string file) => InspectActive(null);
        public static string[] PdfDevices() => new[] { "DWG To PDF.pc3", "AutoCAD PDF (High Quality Print).pc3" };
        public static string[] PlotStyles() => new[] { "monochrome.ctb", "acad.ctb" };
        public static string[] MediaNames(string device) => new[] { "ISO_full_bleed_A1_(841.00_x_594.00_MM)", "ISO_A3_(420.00_x_297.00_MM)" };
        public static string[] PageSetups(string file) => new[] { "A1 Landscape" };
    }
}
internal static class Preview
{
    private static IEnumerable<Control> Descendants(Control control)
    { foreach (Control child in control.Controls) { yield return child; foreach (var nested in Descendants(child)) yield return nested; } }
    [STAThread]
    private static int Main(string[] args)
    {
        try
        {
            System.Windows.Forms.Application.EnableVisualStyles();
            if(args.Length>0 && args[0]=="--xref-layers") { XrefLayerUiFixture.Verify(); return 0; }
            if(args.Length>0 && args[0]=="--export-workflow") { ExportWorkflowFixture.Verify(); return 0; }
            RibbonFixture.Verify();
            string folder = Path.GetFullPath(args.Length > 0 ? args[0] : "Tests/Artifacts"); Directory.CreateDirectory(folder);
            LabelOverlapFixture.Verify(folder);
            using (var form = new CivilPro.Commands.DwgPdfExportDialog(new Autodesk.AutoCAD.ApplicationServices.Document()))
            {
                form.ShowInTaskbar = false;
                form.StartPosition = FormStartPosition.Manual; form.Location = new Point(-20000, -20000);
                // Show only this test-owned window off screen so WinForms realizes
                // every child handle. Never interact with Civil 3D or desktop apps.
                form.Show(); form.PerformLayout();
                AllToolsFixture.VerifyTheme(form);
                var tabs = Descendants(form).OfType<TabControl>().Single();
                foreach (TabPage tab in tabs.TabPages)
                {
                    tabs.SelectedTab = tab; tab.CreateControl(); form.PerformLayout(); form.Update();
                    using (var bitmap = new Bitmap(form.Width, form.Height))
                    { form.DrawToBitmap(bitmap, new Rectangle(Point.Empty, form.Size)); bitmap.Save(Path.Combine(folder, "Export-dialog-" + tab.TabIndex + "-" + tabs.SelectedIndex + ".png")); }
                }
                var bar = Descendants(form).OfType<ProgressBar>().Single();
                if (bar.Width < 100 || bar.Height < 12) throw new Exception("Progress bar has insufficient visible space: " + bar.Size);
                var image = Descendants(form).OfType<PictureBox>().Single();
                if (image.Image == null || image.Image.Width != 32) throw new Exception("Embedded dialog icon missing or wrong size.");
                foreach (Size size in new[] { new Size(1100, 800), new Size(1000, 700) })
                {
                    form.Size = size; form.PerformLayout();
                    var label = Descendants(form).OfType<Label>().Single(c => c.Text == "Existing outputs");
                    var point = label.Parent.PointToClient(label.PointToScreen(new Point(0, label.Height)));
                    if (point.Y > label.Parent.ClientSize.Height) throw new Exception("Output collision setting is clipped at " + size);
                }
                Console.WriteLine("UI fixture rendered four tabs. Progress bar: " + bar.Size + "; embedded icon: " + image.Image.Size + ". No Civil 3D API tests performed.");
            }
            using (var form = new CivilPro.Commands.ContactInfoDialog())
            {
                form.StartPosition = FormStartPosition.Manual; form.Location = new Point(-20000, -20000);
                form.Show(); form.PerformLayout(); form.Update();
                AllToolsFixture.VerifyTheme(form);
                var details = Descendants(form).OfType<TextBox>().Single(c => c.Name == "ContactDetails");
                if (details.Text != "Contact to Potnuru.Rajesh@jacobs.com" || !details.ReadOnly) throw new Exception("Contact information is incorrect or editable.");
                if(Descendants(form).OfType<Label>().Single(c=>c.Name=="PublisherInfo").Text!="Publisher: Rajesh Potnuru - Jacobs")throw new Exception("Publisher attribution missing.");
                var image = Descendants(form).OfType<PictureBox>().Single();
                if (image.Image == null || image.Image.Width != 32 || image.Image.Height != 32) throw new Exception("Contact icon missing or not 32×32.");
                var buttons = Descendants(form).OfType<Button>().ToList();
                if (!buttons.Any(b => b.Text == "Copy email") || !buttons.Any(b => b.Text == "Close")) throw new Exception("Contact buttons missing.");
                if (form.CancelButton == null || form.AcceptButton == null) throw new Exception("Contact dialog lacks keyboard close actions.");
                foreach (var button in buttons)
                    if (button.Bottom > button.Parent.ClientSize.Height) throw new Exception("Contact action is clipped: " + button.Text);
                using (var bitmap = new Bitmap(form.Width, form.Height))
                { form.DrawToBitmap(bitmap, new Rectangle(Point.Empty, form.Size)); bitmap.Save(Path.Combine(folder, "Contact-info-dialog.png")); }
                Console.WriteLine("Contact fixture: exact read-only email, 32×32 embedded icon, Copy/Close and keyboard actions verified. No email sent or clipboard changed.");
            }
            PressureFixture.Verify(folder);
            AlignmentFixture.Verify(folder);
            AllToolsFixture.Verify(folder);
            PressureSplitFixture.Verify(folder);
            StructureConnectionFixture.Verify(folder);
            CtbCreatorFixture.Verify(folder);
            ManholeAlignFixture.Verify(folder);
            NetworkInsightFixture.Verify(folder);
            return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }
}
