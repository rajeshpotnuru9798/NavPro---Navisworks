using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
#if !LENGTH_FIXTURE
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using CadApplication = Autodesk.AutoCAD.ApplicationServices.Application;
#endif

namespace CivilPro.Commands
{
#if !LENGTH_FIXTURE
    public sealed class LengthCalculatorCommand
    {
        [CommandMethod("CIVILPRO_LENGTHCALCULATOR", CommandFlags.UsePickSet)]
        public void Run()
        {
            var document = CadApplication.DocumentManager.MdiActiveDocument;
            if (document == null) return;
            try
            {
                bool selected;
                using (var scope = new LengthScopeDialog())
                {
                    if (CadApplication.ShowModalDialog(scope) != DialogResult.OK) return;
                    selected = scope.SelectedItems;
                }
                ObjectId[] ids = null;
                if (selected)
                {
                    var result = document.Editor.SelectImplied();
                    if (result.Status != PromptStatus.OK || result.Value.Count == 0)
                        result = document.Editor.GetSelection(new PromptSelectionOptions { MessageForAdding = "\nSelect model-space polylines: " });
                    if (result.Status != PromptStatus.OK) return;
                    ids = result.Value.GetObjectIds();
                }
                var rows = new List<LengthResult>();
                string units;
                using (var transaction = document.Database.TransactionManager.StartTransaction())
                {
                    var table = (BlockTable)transaction.GetObject(document.Database.BlockTableId, OpenMode.ForRead);
                    var modelId = table[BlockTableRecord.ModelSpace];
                    var model = (BlockTableRecord)transaction.GetObject(modelId, OpenMode.ForRead);
                    if (!selected) ids = model.Cast<ObjectId>().ToArray();
                    units = document.Database.Insunits.ToString();
                    foreach (var id in ids.Distinct())
                    {
                        Entity entity;
                        try { entity = transaction.GetObject(id, OpenMode.ForRead, false) as Entity; }
                        catch (System.Exception ex) { rows.Add(new LengthResult { Status = "Not read: " + ex.Message }); continue; }
                        if (entity == null) continue;
                        if (!(entity is Polyline) && !(entity is Polyline2d) && !(entity is Polyline3d))
                        { if (selected) rows.Add(new LengthResult { Handle = id.Handle.ToString(), Status = "Not a supported polyline" }); continue; }
                        var row = new LengthResult();
                        try
                        {
                            row.Handle = id.Handle.ToString(); row.Layer = entity.Layer; row.Type = entity.GetType().Name;
                            if (entity.OwnerId != modelId) { row.Status = "Not in model space"; rows.Add(row); continue; }
                            var curve = (Curve)entity;
                            double length = curve.GetDistanceAtParameter(curve.EndParam) - curve.GetDistanceAtParameter(curve.StartParam);
                            if (double.IsNaN(length) || double.IsInfinity(length) || length < 0) throw new InvalidOperationException("Invalid native length");
                            row.Length = length; row.Status = "Measured";
                        }
                        catch (System.Exception ex) { row.Status = "Not measured: " + ex.Message; }
                        rows.Add(row);
                    }
                }
                using (var results = new LengthResultsDialog(rows, units, selected)) CadApplication.ShowModalDialog(results);
            }
            catch (System.Exception ex) { document.Editor.WriteMessage("\n[CivilPro] Polyline Length Calculator: {0}\n", ex.Message); }
        }
    }

#endif
    internal sealed class LengthResult
    {
        public string Handle = "", Layer = "", Type = "", Status = "";
        public double? Length;
    }

    internal sealed class LengthScopeDialog : Form
    {
        private readonly RadioButton selected = new RadioButton { Text = "Selected items — choose polylines in the drawing", AutoSize = true, Checked = true };
        public bool SelectedItems => selected.Checked;
        public LengthScopeDialog()
        {
            Text = "CivilPro — Polyline Length Calculator"; Size = new Size(690, 350); MinimumSize = new Size(630, 330);
            StartPosition = FormStartPosition.CenterScreen; AutoScaleMode = AutoScaleMode.Dpi;
            var root = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(16), ColumnCount = 1, RowCount = 3 };
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 35)); root.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); root.RowStyles.Add(new RowStyle(SizeType.Absolute, 45));
            root.Controls.Add(new Label { Text = "Choose which polylines to measure:", Dock = DockStyle.Fill }, 0, 0);
            var choices = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = System.Windows.Forms.FlowDirection.TopDown, WrapContents = false, AutoScroll = true };
            choices.Controls.Add(selected);
            choices.Controls.Add(new RadioButton { Text = "Items present in the model — scan all model-space polylines", AutoSize = true });
            choices.Controls.Add(new Label { Text = "2D and 3D polylines • native drawing units • read-only", AutoSize = true, Margin = new Padding(3, 14, 3, 0) });
            root.Controls.Add(choices, 0, 1);
            var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = System.Windows.Forms.FlowDirection.RightToLeft };
            var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, AutoSize = true };
            var run = new Button { Text = "Continue", DialogResult = DialogResult.OK, AutoSize = true };
            actions.Controls.Add(cancel); actions.Controls.Add(run); root.Controls.Add(actions, 0, 2); Controls.Add(root);
            AcceptButton = run; CancelButton = cancel;
            CivilPro.Ui.DialogTheme.Apply(this, "Polyline Length Calculator", "Select a scope • measure without changing the drawing", run);
        }
    }

    internal sealed class LengthResultsDialog : Form
    {
        public LengthResultsDialog(IList<LengthResult> results, string units, bool selected)
        {
            Text = "CivilPro — Polyline Length Calculator"; Size = new Size(940, 640); MinimumSize = new Size(760, 500);
            StartPosition = FormStartPosition.CenterScreen; AutoScaleMode = AutoScaleMode.Dpi;
            var root = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(12), ColumnCount = 1, RowCount = 3 };
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 70)); root.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); root.RowStyles.Add(new RowStyle(SizeType.Absolute, 45));
            int measured = results.Count(r => r.Length.HasValue), skipped = results.Count - measured;
            double total = results.Where(r => r.Length.HasValue).Sum(r => r.Length.Value);
            string unit = LengthCalculatorReport.UnitLabel(units);
            root.Controls.Add(new Label { Dock = DockStyle.Fill, AutoEllipsis = true, Text = string.Format(CultureInfo.CurrentCulture, "{0}  |  Measured: {1}  |  Not measured: {2}\nTotal: {3:N3} {4}{5}", selected ? "Selected items" : "Items present in model", measured, skipped, total, unit, skipped > 0 ? " — partial total" : "") }, 0, 0);
            var grid = new DataGridView { Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, RowHeadersVisible = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect };
            grid.Columns.Add("Handle", "Handle"); grid.Columns.Add("Layer", "Layer"); grid.Columns.Add("Type", "Type"); grid.Columns.Add("Length", "Length"); grid.Columns.Add("Status", "Status");
            foreach (var row in results) grid.Rows.Add(row.Handle, row.Layer, row.Type, row.Length.HasValue ? row.Length.Value.ToString("N3", CultureInfo.CurrentCulture) : "—", row.Status);
            root.Controls.Add(grid, 0, 1);
            var close = new Button { Text = "Close", AutoSize = true, DialogResult = DialogResult.OK };
            var export = new Button { Name = "ExportExcel", Text = "Export Excel…", AutoSize = true, Enabled = results.Count > 0 };
            export.Click += (_, __) => ExportExcel(results, units, selected, total, skipped);
            var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = System.Windows.Forms.FlowDirection.RightToLeft, WrapContents = false, AutoScroll = true };
            actions.Controls.Add(close); actions.Controls.Add(export);
            actions.Controls.Add(new Label { Name = "OverallLength", AutoSize = true, Margin = new Padding(3, 9, 14, 3), Text = string.Format(CultureInfo.CurrentCulture, "Overall length: {0:N3} {1}{2}", total, unit, skipped > 0 ? " — partial total" : "") });
            root.Controls.Add(actions, 0, 2);
            Controls.Add(root); AcceptButton = close; CancelButton = close;
            CivilPro.Ui.DialogTheme.Apply(this, "Polyline Length Calculator", "Native polyline lengths • model space • read-only", export);
        }

        private void ExportExcel(IList<LengthResult> results, string units, bool selected, double total, int skipped)
        {
            using (var dialog = new SaveFileDialog { Title = "Export length results", Filter = "Excel workbook (*.xlsx)|*.xlsx", DefaultExt = "xlsx", AddExtension = true, OverwritePrompt = false, FileName = "CivilPro-Length-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".xlsx" })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    LengthCalculatorReport.Write(dialog.FileName, results, units, selected);
                    MessageBox.Show(this, "Excel workbook created:\n" + dialog.FileName, "Polyline Length Calculator", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                catch (System.Exception ex) { MessageBox.Show(this, "Could not export the Excel workbook: " + ex.Message, "Polyline Length Calculator", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
            }
        }
    }

    internal static class LengthCalculatorReport
    {
        public static string UnitLabel(string units) => string.IsNullOrWhiteSpace(units) || units == "Undefined" || units == "Unitless" ? "drawing units (unspecified)" : "drawing units (INSUNITS: " + units + "; verify project units)";
        public static void Write(string path, IList<LengthResult> results, string units, bool selected)
        {
            if (results == null || results.Count == 0) throw new ArgumentException("There are no results to export.");
            int measured = results.Count(r => r.Length.HasValue), skipped = results.Count - measured;
            double total = results.Where(r => r.Length.HasValue).Sum(r => r.Length.Value);
            if (double.IsNaN(total) || double.IsInfinity(total)) throw new InvalidOperationException("The total exceeds the supported numeric range.");
            var summary = new CivilPro.NetworkInsights.InsightSheet { Name = "Summary", Headers = new[] { "Item", "Value" }, Widths = new[] { 28d, 58d } };
            summary.Rows.Add(new object[] { "Scope", selected ? "Selected items" : "Items present in model" });
            summary.Rows.Add(new object[] { "Overall length", total });
            summary.Rows.Add(new object[] { "Length units", UnitLabel(units) });
            summary.Rows.Add(new object[] { "Measured", measured });
            summary.Rows.Add(new object[] { "Not measured", skipped });
            summary.Rows.Add(new object[] { "Total status", skipped > 0 ? "Partial total — review unmeasured rows" : "All listed items measured" });
            var detail = new CivilPro.NetworkInsights.InsightSheet { Name = "Polylines", Headers = new[] { "Handle", "Layer", "Type", "Length (drawing units)", "Status" }, Widths = new[] { 18d, 32d, 22d, 25d, 52d } };
            foreach (var row in results) detail.Rows.Add(new object[] { row.Handle, row.Layer, row.Type, row.Length.HasValue ? (object)row.Length.Value : null, row.Status });
            CivilPro.NetworkInsights.FormattedWorkbookWriter.Write(path, new[] { summary, detail }, System.Threading.CancellationToken.None);
        }
    }
}
