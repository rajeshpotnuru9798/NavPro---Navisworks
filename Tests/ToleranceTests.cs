using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using Autodesk.Navisworks.Api;
using Autodesk.Navisworks.Api.Clash;
using NavPro.Backend.Models;
using NavPro.Backend.Services;
using NavPro.Frontend.Dialogs;
internal static class ToleranceTests
{
    private static void Check(bool value, string name) { if (!value) throw new Exception(name); Console.WriteLine("PASS Tolerance: " + name); }
    private static void Reject(System.Action action, string name)
    { bool rejected = false; try { action(); } catch (InvalidOperationException) { rejected = true; } Check(rejected, name); }
    public static void Run()
    {
        var doc = new Document(); Autodesk.Navisworks.Api.Application.ActiveDocument = doc;
        var data = ((DocumentClash)doc.Clash).TestsData;
        var a = new ClashTest { DisplayName = "A", TestType = ClashTestType.Hard, Tolerance = .01 };
        var b = new ClashTest { DisplayName = "B", TestType = ClashTestType.Clearance, Tolerance = .02 };
        var c = new ClashTest { DisplayName = "C", TestType = ClashTestType.Duplicate, Tolerance = .04 };
        var group = new GroupItem(); group.Children.Add(b); data.Tests.Add(a); data.Tests.Add(group); data.Tests.Add(c);
        a.Children.Add(new SavedItem { DisplayName = "Existing result" });
        var service = new ClashToleranceService(doc);
        CheckWorkbook(service);
        CheckDisplayUnits();
        Autodesk.Navisworks.Api.Application.ActiveDocument = doc;
        Check(service.ReadTests().Count == 3, "discovers grouped tests without counting results");
        var selected = service.ReadTests().Take(2).ToList();
        Check(service.RunTests(selected.Take(1)) == 1 && data.RunCount == 1 && data.RunNames.Single() == selected[0].Name,
            "reruns only explicitly selected test by current GUID");
        Reject(() => service.RunTests(new ClashToleranceItem[0]), "rejects empty rerun selection");
        Reject(() => service.RunTests(new[] { selected[0], selected[0] }), "rejects duplicate rerun selection");
        Reject(() => service.RunTests(new[] { new ClashToleranceItem(Guid.NewGuid().ToString("D"), "Deleted", ClashTestType.Hard, 0, Units.Meters) }),
            "prevalidates missing test before rerun");
        var plan = service.Preview(selected, 30, Units.Millimeters, null);
        Check(Math.Abs(plan[0].Tolerance - .03) < 1e-12 && plan[1].Type == ClashTestType.Clearance && data.EditCount == 0, "preview converts units and preserves mixed types without writes");
        Check(service.Apply(plan) == 2 && data.EditCount == 2 && a.Children.Count == 1 && a.Rules == "Preserved rules" && c.Tolerance == .04, "edits selected copies only; leaves unchecked test alone (adapter)");
        foreach (var type in new[] { ClashTestType.Hard, ClashTestType.HardConservative, ClashTestType.Clearance, ClashTestType.Duplicate })
        { var next = service.Preview(service.ReadTests().Take(1), 0, Units.Meters, type); service.Apply(next); Check(a.TestType == type && a.Tolerance == 0, "supports " + type + " and zero tolerance"); }
        var unchanged = service.Preview(service.ReadTests().Take(1), 0, Units.Meters, null);
        int writes = data.EditCount, transactions = doc.Transactions;
        Check(service.Apply(unchanged) == 0 && data.EditCount == writes && doc.Transactions == transactions, "unchanged batch performs no writes");
        foreach (double invalid in new[] { -1d, double.NaN, double.PositiveInfinity }) Reject(() => service.Preview(selected, invalid, Units.Meters, null), "rejects invalid tolerance " + invalid);
        Reject(() => service.Preview(new ClashToleranceItem[0], 1, Units.Meters, null), "rejects empty selection");
        Reject(() => service.Preview(new[] { selected[0], selected[0] }, 1, Units.Meters, null), "rejects duplicate selection");
        Reject(() => service.Preview(service.ReadTests(), 1, Units.Meters, ClashTestType.Custom), "rejects unsupported replacement type");
        plan = service.Preview(service.ReadTests().Take(2), 1, Units.Meters, null); b.Tolerance = .5;
        Reject(() => service.Apply(plan), "rejects stale batch before editing any test"); Check(data.EditCount == writes, "stale second test causes zero partial writes");
        plan = service.Preview(service.ReadTests(), 1, Units.Meters, null); doc.Units = Units.Feet;
        Reject(() => service.Apply(plan), "rejects document unit change"); doc.Units = Units.Meters;
        plan = service.Preview(service.ReadTests(), 1, Units.Meters, null); group.Children.Clear();
        Reject(() => service.Apply(plan), "rejects removed selected test"); group.Children.Add(b);
        Autodesk.Navisworks.Api.Application.ActiveDocument = new Document();
        Reject(() => service.ReadTests(), "rejects switched document"); Autodesk.Navisworks.Api.Application.ActiveDocument = doc;
        Exception threadError = null; var thread = new Thread(() => { try { service.ReadTests(); } catch (Exception ex) { threadError = ex; } }); thread.Start(); thread.Join();
        Check(threadError is InvalidOperationException, "rejects background API access");
        CheckUiPreview(service, doc.Units);
        RenderDialog();
    }
    private static void CheckUiPreview(ClashToleranceService service, Units units)
    {
        using (var form = new ClashToleranceDialog(service, units))
        {
            var tolerance = Field<NumericUpDown>(form, "tolerance"); tolerance.Value = .07M;
            var preview = Descendants(form).OfType<Button>().Single(button => button.Text == "Preview changes");
            var grid = Field<DataGridView>(form, "grid"); var apply = Field<Button>(form, "apply");
            var rerun = Field<Button>(form, "rerun");
            Check(rerun.Text == "Re-Run Clashes" && rerun.Enabled, "shows rerun action for checked tests");
            Field<TextBox>(form,"testFilter").Text="NavProQA";
            form.ShowInTaskbar = false; form.StartPosition = FormStartPosition.Manual; form.Location = new Point(-20000, -20000); form.Show();
            System.Windows.Forms.Application.DoEvents();
            Check(Field<TextBox>(form,"testFilter").Text=="" && grid.Rows.Cast<DataGridViewRow>().All(r=>r.Visible), "opening recovers from a filter hiding every loaded test");
            var filter = Field<TextBox>(form, "testFilter"); filter.Text = "NavProQA";
            Check(!grid.Rows.Cast<DataGridViewRow>().Any(r=>r.Visible) && Field<Label>(form,"status").Text.Contains("No matches"), "zero-match filter explains hidden tests");
            Descendants(form).OfType<Button>().Single(button=>button.Text=="Clear filter").PerformClick();
            Check(grid.Rows.Cast<DataGridViewRow>().All(r=>r.Visible), "Clear filter restores loaded tests");
            preview.PerformClick(); Check(apply.Enabled && grid.Rows[0].Cells[8].Value.ToString() == "Update", "dialog previews checked batch");
            Field<ComboBox>(form, "type").SelectedIndex = 2; Check(!apply.Enabled, "type change invalidates preview");
            preview.PerformClick(); grid.Rows[0].Cells[0].Value = false; Check(!apply.Enabled, "test selection invalidates preview");
            Descendants(form).OfType<Button>().Single(button => button.Text == "Select none").PerformClick();
            preview.PerformClick(); Check(!apply.Enabled && Field<Label>(form, "status").Text.Contains("Select at least one"), "empty selection has actionable feedback");
            Descendants(form).OfType<Button>().Single(button => button.Text == "Close").PerformClick(); Check(form.IsDisposed, "Close button closes modeless window");
        }
    }
    private static void CheckWorkbook(ClashToleranceService service)
    {
        string path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".xlsx");
        var items=service.ReadTests().Take(2).ToList();
        try
        {
            ClashToleranceWorkbook.Write(path,items);
            Check(ClashToleranceWorkbook.Read(path,service.ReadTests()).All(p=>!p.Changed),"Excel roundtrip preserves original tolerances and mixed types");
            EditWorkbook(path,"F2","0.035"); EditWorkbook(path,"F3","0.055");
            var plan=ClashToleranceWorkbook.Read(path,service.ReadTests());
            Check(Math.Abs(plan[0].Tolerance-.035)<1e-12 && Math.Abs(plan[1].Tolerance-.055)<1e-12 && plan[1].Type==items[1].Type,"Excel stages individual unit-converted values and preserves types");
            using(var form=new ClashToleranceDialog(service,Units.Meters))
            {
                form.StageWorkbook(path);
                Check(Field<Button>(form,"apply").Enabled && Field<DataGridView>(form,"grid").Rows.Cast<DataGridViewRow>().Count(r=>Convert.ToBoolean(r.Cells[0].Value))==2,"Excel import stages only workbook tests without applying");
            }
            EditWorkbook(path,"F2","-1"); Reject(()=>ClashToleranceWorkbook.Read(path,service.ReadTests()),"Excel rejects negative values before native writes");
            EditWorkbook(path,"F2","NaN"); Reject(()=>ClashToleranceWorkbook.Read(path,service.ReadTests()),"Excel rejects nonfinite values");
            EditWorkbook(path,"F2","0.035"); EditWorkbook(path,"G2","invalid"); Reject(()=>ClashToleranceWorkbook.Read(path,service.ReadTests()),"Excel rejects invalid units");
            ClashToleranceWorkbook.Write(path,items); EditWorkbook(path,"A3",items[0].Id); Reject(()=>ClashToleranceWorkbook.Read(path,service.ReadTests()),"Excel rejects duplicate test IDs");
            ClashToleranceWorkbook.Write(path,items); EditWorkbook(path,"D2","999"); Reject(()=>ClashToleranceWorkbook.Read(path,service.ReadTests()),"Excel rejects edited or stale baseline");
            ClashToleranceWorkbook.Write(path,items); EditWorkbook(path,"F2","35",true); Reject(()=>ClashToleranceWorkbook.Read(path,service.ReadTests()),"Excel rejects formulas instead of trusting cached results");
        }
        finally {if(File.Exists(path))File.Delete(path);}
    }
    private static void EditWorkbook(string path,string address,string value,bool formula=false)
    {
        using(var stream=File.Open(path,FileMode.Open,FileAccess.ReadWrite))
        using(var zip=new System.IO.Compression.ZipArchive(stream,System.IO.Compression.ZipArchiveMode.Update))
        {
            var entry=zip.GetEntry("xl/worksheets/sheet1.xml"); System.Xml.Linq.XDocument xml;
            using(var read=entry.Open())xml=System.Xml.Linq.XDocument.Load(read);
            System.Xml.Linq.XNamespace ns="http://schemas.openxmlformats.org/spreadsheetml/2006/main";
            var cell=xml.Descendants(ns+"c").Single(c=>(string)c.Attribute("r")==address); cell.RemoveNodes(); cell.Attribute("t")?.Remove();
            if(formula)cell.Add(new System.Xml.Linq.XElement(ns+"f","1+34"));
            cell.Add(new System.Xml.Linq.XElement(ns+"v",value));
            entry.Delete(); using(var write=zip.CreateEntry("xl/worksheets/sheet1.xml").Open())xml.Save(write);
        }
    }
    private static void CheckDisplayUnits()
    {
        var doc=new Document { Units=Units.Feet };
        Autodesk.Navisworks.Api.Application.ActiveDocument=doc;
        var data=((DocumentClash)doc.Clash).TestsData;
        var test=new ClashTest { DisplayName="Feet model",Tolerance=1,TestType=ClashTestType.Clearance,MergeComposites=true };
        data.Tests.Add(test); var service=new ClashToleranceService(doc);
        string path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".xlsx");
        try
        {
            ClashToleranceWorkbook.Write(path,service.ReadTests());
            var cells=ApprovedRuleTable.ReadWorkbook(path)[1];
            Check(cells[3]=="0.3048" && cells[5]=="0.3048" && cells[6]=="Meters","Excel baseline and editable value use Meters for a Feet document");
            Check(!ClashToleranceWorkbook.Read(path,service.ReadTests()).Single().Changed,"Meters workbook roundtrip preserves native Feet bit pattern");
            EditWorkbook(path,"G2","Millimeters");
            Reject(()=>ClashToleranceWorkbook.Read(path,service.ReadTests()),"Excel rejects non-Meters units");
            ClashToleranceWorkbook.Write(path,service.ReadTests()); EditWorkbook(path,"F2","0.5");
            using(var form=new ClashToleranceDialog(service,Units.Feet))
            {
                var combo=Field<ComboBox>(form,"units");var grid=Field<DataGridView>(form,"grid");
                Check((Units)combo.SelectedItem==Units.Meters && (string)grid.Rows[0].Cells[3].Value=="0.3048 Meters","Feet document defaults to Meters in current column");
                form.StageWorkbook(path); var imported=Field<System.Collections.Generic.List<ClashToleranceChange>>(form,"plan");
                Check((string)grid.Rows[0].Cells[5].Value=="0.5 Meters","import preview displays Meters rather than native Feet");
                combo.SelectedItem=Units.Millimeters;
                Check((string)grid.Rows[0].Cells[3].Value=="304.8 Millimeters" && (string)grid.Rows[0].Cells[5].Value=="500 Millimeters","unit selector converts both review columns to Millimeters");
                Check(Field<Button>(form,"apply").Enabled && ReferenceEquals(imported,Field<System.Collections.Generic.List<ClashToleranceChange>>(form,"plan")) && Math.Abs((double)Field<NumericUpDown>(form,"tolerance").Value-304.8)<1e-8,"display conversion preserves staged plan and physical input");
                combo.SelectedItem=Units.Inches;
                Check((string)grid.Rows[0].Cells[3].Value=="12 Inches" && ((string)grid.Rows[0].Cells[5].Value).EndsWith(" Inches"),"both review columns convert to Inches");
                Check(Math.Abs(double.Parse(((string)grid.Rows[0].Cells[5].Value).Split(' ')[0],System.Globalization.CultureInfo.CurrentCulture)-.5/.0254)<1e-6 && data.EditCount==0,"Inches preview has correct magnitude without native writes");
                ClashToleranceWorkbook.Write(path,service.ReadTests());
                Check(ApprovedRuleTable.ReadWorkbook(path)[1][6]=="Meters","Excel remains Meters while UI displays Inches");
                Check(service.Apply(imported)==1 && Math.Abs(test.Tolerance-.5/.3048)<1e-12 && test.MergeComposites && test.TestType==ClashTestType.Clearance,"import applies Meters as native Feet without changing type or composite");
            }
            using(var reopened=new ClashToleranceDialog(service,Units.Feet))
                Check((Units)Field<ComboBox>(reopened,"units").SelectedItem==Units.Meters,"each new window resets display units to Meters");
        }
        finally {if(File.Exists(path))File.Delete(path);}
    }
    private static T Field<T>(object value, string name) => (T)value.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(value);
    private static void RenderDialog()
    {
        Directory.CreateDirectory("Tests/Artifacts");
        using (var form = new ClashToleranceDialog(null, Units.Meters))
        {
            Field<NumericUpDown>(form, "tolerance").Value = .03M;
            var grid = Field<DataGridView>(form, "grid");
            grid.Rows.Add(true, "H_CI-Irrigation_VS_CS-Storm", "Hard", "0.01 Meters", "Hard", "0.03 Meters", "Disabled", "Disabled", "Update");
            Field<Label>(form, "status").Text = "1 test to update. Review proposed values.";
            form.ShowInTaskbar = false; form.StartPosition = FormStartPosition.Manual; form.Location = new Point(-20000, -20000);
            form.Show(); form.PerformLayout();
            foreach (var size in new[] { new Size(1020, 720), form.MinimumSize })
            {
                form.Size = size; form.PerformLayout();
                foreach (var name in new[] { "tolerance", "units", "type", "apply", "rerun", "hint" })
                {
                    var control = Field<Control>(form, name);
                    var bounds = form.RectangleToClient(control.RectangleToScreen(control.ClientRectangle));
                    Check(form.ClientRectangle.Contains(bounds), name + " fits at " + size);
                }
                using (var bitmap = new Bitmap(form.Width, form.Height)) { form.DrawToBitmap(bitmap, new Rectangle(Point.Empty, bitmap.Size)); bitmap.Save("Tests/Artifacts/ToleranceUpdater-" + size.Width + ".png"); }
            }
            var apply = Field<Button>(form, "apply"); Check(!apply.Enabled, "apply disabled before preview");
            // Changing any setting must discard the reviewed plan.
            apply.Enabled = true; Field<NumericUpDown>(form, "tolerance").Value += .01M;
            Check(!apply.Enabled && grid.Rows[0].Cells[4].Value == null, "input changes clear proposed values and disable apply");
            var check = Descendants(form).OfType<CheckBox>().Single(c => c.Text == "Pin window"); check.Checked = true; Check(form.TopMost, "pin enables stay-on-top"); check.Checked = false;
            form.Close(); Check(form.IsDisposed, "Close disposes modeless dialog");
        }
    }
    private static System.Collections.Generic.IEnumerable<Control> Descendants(Control parent)
    { foreach (Control child in parent.Controls) { yield return child; foreach (var next in Descendants(child)) yield return next; } }
}
