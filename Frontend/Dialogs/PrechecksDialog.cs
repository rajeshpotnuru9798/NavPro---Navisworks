using System;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using Autodesk.Navisworks.Api;
using NavPro.Backend.Models;
using NavPro.Backend.Services;
using NavPro.Frontend.Ui;

namespace NavPro.Frontend.Dialogs
{
    internal sealed class PrechecksDialog : Form
    {
        private readonly Document document;
        private readonly CheckedListBox sets = new CheckedListBox { Dock = DockStyle.Fill, CheckOnClick = true, HorizontalScrollbar = true };
        private readonly TextBox models = new TextBox { Dock = DockStyle.Fill, Multiline = true, ScrollBars = ScrollBars.Vertical };
        private readonly TextBox pairs = new TextBox { Dock = DockStyle.Fill, Multiline = true, ScrollBars = ScrollBars.Vertical };
        private readonly TextBox tolerance = new TextBox { Width = 95 };
        private readonly ComboBox units = new ComboBox { Width = 130, DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly DataGridView report = new DataGridView { Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, RowHeadersVisible = false };
        private readonly Label summary = new Label { Dock = DockStyle.Fill, AutoSize = true, Text = "Enter project expectations and run checks." };
        public PrechecksDialog(Document document)
        {
            this.document = document; Text = "NavPro | Prechecks"; Name = "Prechecks"; Width = 1200; Height = 780; MinimumSize = new System.Drawing.Size(800, 550); StartPosition = FormStartPosition.CenterParent;
            var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, Padding = new Padding(10) };
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize)); root.RowStyles.Add(new RowStyle(SizeType.Percent, 43)); root.RowStyles.Add(new RowStyle(SizeType.AutoSize)); root.RowStyles.Add(new RowStyle(SizeType.Percent, 57)); root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.Controls.Add(new Label { Text = "Prechecks — coordination readiness", Font = new System.Drawing.Font(Font.FontFamily, 16, System.Drawing.FontStyle.Bold), AutoSize = true }, 0, 0);
            var inputs = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 2 }; for (int i = 0; i < 3; i++) inputs.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33f)); inputs.RowStyles.Add(new RowStyle(SizeType.AutoSize)); inputs.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            inputs.Controls.Add(new Label { Text = "Expected model filenames (one per line)", AutoSize = true }, 0, 0); inputs.Controls.Add(new Label { Text = "Search Sets to evaluate", AutoSize = true }, 1, 0); inputs.Controls.Add(new Label { Text = "Required set pairs: full path A | full path B", AutoSize = true }, 2, 0);
            inputs.Controls.Add(models, 0, 1); inputs.Controls.Add(sets, 1, 1); inputs.Controls.Add(pairs, 2, 1); root.Controls.Add(inputs, 0, 1);
            var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
            var all = new Button { Text = "All" }; var none = new Button { Text = "None" }; var run = new Button { Text = "Run prechecks", AutoSize = true }; var copy = new Button { Text = "Copy report", AutoSize = true };
            units.Items.Add("(not specified)"); foreach (var unit in Enum.GetNames(typeof(Units))) units.Items.Add(unit); units.SelectedIndex = 0;
            actions.Controls.Add(all); actions.Controls.Add(none); actions.Controls.Add(new Label { Text = "Expected units", AutoSize = true, Padding = new Padding(5, 8, 0, 0) }); actions.Controls.Add(units); actions.Controls.Add(new Label { Text = "Expected tolerance (document units)", AutoSize = true, Padding = new Padding(5, 8, 0, 0) }); actions.Controls.Add(tolerance); actions.Controls.Add(run); actions.Controls.Add(copy); root.Controls.Add(actions, 0, 2);
            report.Columns.Add("Status", "Status"); report.Columns.Add("Check", "Check"); report.Columns.Add("Detail", "Finding / action"); report.Columns[2].FillWeight = 240; root.Controls.Add(report, 0, 3); root.Controls.Add(summary, 0, 4); Controls.Add(root);
            foreach (var set in new ClashMatrixService(document).ReadSnapshot().Sets.Where(s => s.IsSearchSet)) sets.Items.Add(set, true);
            all.Click += (s, e) => { for (int i = 0; i < sets.Items.Count; i++) sets.SetItemChecked(i, true); }; none.Click += (s, e) => { for (int i = 0; i < sets.Items.Count; i++) sets.SetItemChecked(i, false); };
            run.Click += (s, e) => { try { double value; double? expected = null; if (!string.IsNullOrWhiteSpace(tolerance.Text)) { if (!double.TryParse(tolerance.Text, NumberStyles.Float, CultureInfo.CurrentCulture, out value) || double.IsNaN(value) || double.IsInfinity(value) || value < 0) { MessageBox.Show(this, "Enter a valid non-negative expected tolerance."); return; } expected = value; } run.Enabled = false; UseWaitCursor = true; var results = new PrechecksService(document).Run(models.Lines, sets.CheckedItems.Cast<ClashSetChoice>(), pairs.Lines, units.SelectedIndex == 0 ? null : units.Text, expected); report.Rows.Clear(); foreach (var result in results) report.Rows.Add(result.Status, result.Check, result.Detail); int blockers = results.Count(x => x.Status == "Blocker"), warnings = results.Count(x => x.Status == "Warning"); summary.Text = (blockers > 0 ? "BLOCKER" : warnings > 0 ? "WARNING" : "READY") + " — " + blockers + " blockers, " + warnings + " warnings, " + results.Count(x => x.Status == "Ready") + " ready. Review all findings before a coordination run."; } catch (Exception ex) { MessageBox.Show(this, ex.Message, "Prechecks", MessageBoxButtons.OK, MessageBoxIcon.Warning); } finally { run.Enabled = true; UseWaitCursor = false; } };
            copy.Click += (s, e) => { if (report.Rows.Count == 0) return; var text = summary.Text + Environment.NewLine + string.Join(Environment.NewLine, report.Rows.Cast<DataGridViewRow>().Select(r => string.Join(" | ", r.Cells.Cast<DataGridViewCell>().Select(c => Convert.ToString(c.Value))))); Clipboard.SetText(text); };
            DialogTheme.Apply(this, run);
        }
    }
}
