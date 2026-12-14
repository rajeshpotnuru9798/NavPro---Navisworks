using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using NavPro.Backend.Services;
using NavPro.Frontend.Ui;

namespace NavPro.Frontend.Dialogs
{
    public sealed class CoordinationChangeLogDialog : Form
    {
        private readonly object document;
        private readonly TextBox filter = new TextBox { Width = 250, AccessibleName = "Filter change log" };
        private readonly DataGridView actionGrid = CreateGrid();
        private readonly DataGridView deltaGrid = CreateGrid();
        private readonly Label actionStatus = new Label { AutoSize = true };
        private readonly Label deltaStatus = new Label { AutoSize = true };
        private readonly Label deltaSummary = new Label { AutoSize = true, Font = DialogTheme.CreateFont(10, FontStyle.Bold) };
        private readonly TextBox revisionName = new TextBox { Width = 170, AccessibleName = "Clash revision label" };
        private readonly ComboBox baseline = new ComboBox { Width = 230, DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "Baseline clash revision" };
        private readonly ComboBox current = new ComboBox { Width = 230, DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "Current clash revision" };
        private List<CoordinationChange> visible = new List<CoordinationChange>();

        public CoordinationChangeLogDialog(object document)
        {
            this.document = document;
            Text = "NavPro | Coordination Change Log"; Font = DialogTheme.CreateFont(9.5f); AutoScaleMode = AutoScaleMode.Dpi;
            Size = new Size(1150, 720); MinimumSize = new Size(980, 620); StartPosition = FormStartPosition.CenterParent;

            var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Padding = new Padding(12) };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); root.RowStyles.Add(new RowStyle(SizeType.AutoSize)); root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.Controls.Add(new Label { AutoSize = true, MaximumSize = new Size(1080, 0), Margin = new Padding(0, 0, 0, 10), Text = "Review NavPro actions or compare two saved clash snapshots. Clash changes are matched by result GUID; replacements may appear as a removal and an addition. This is a local review aid, not a complete native audit or Undo history.", Font = DialogTheme.CreateFont(10, FontStyle.Bold) }, 0, 0);

            var tabs = new TabControl { Dock = DockStyle.Fill, Name = "CoordinationChangeLogTabs" };
            tabs.TabPages.Add(BuildActionHistoryTab());
            tabs.TabPages.Add(BuildClashChangesTab());
            root.Controls.Add(tabs, 0, 1);
            Controls.Add(root);
            DialogTheme.Apply(this);
            ReloadActions();
            ReloadRevisions();
        }

        private static DataGridView CreateGrid()
        {
            var grid = new DataGridView { Dock = DockStyle.Fill, AllowUserToAddRows = false, AllowUserToDeleteRows = false,
                ReadOnly = true, RowHeadersVisible = false, AutoGenerateColumns = false, RowTemplate = { Height = 30 },
                SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = false };
            grid.CellToolTipTextNeeded += (s, e) => { if (e.RowIndex >= 0 && e.ColumnIndex >= 0) e.ToolTipText = Convert.ToString(grid.Rows[e.RowIndex].Cells[e.ColumnIndex].Value, CultureInfo.CurrentCulture); };
            return grid;
        }

        private TabPage BuildActionHistoryTab()
        {
            var page = new TabPage("Action history");
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = new Padding(8) };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); layout.RowStyles.Add(new RowStyle(SizeType.AutoSize)); layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            var tools = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = true };
            tools.Controls.Add(new Label { Text = "Filter", AutoSize = true, Margin = new Padding(3, 8, 2, 3) }); tools.Controls.Add(filter);
            var refresh = new ActionButton { Text = "Refresh", AutoSize = true }; refresh.Click += (s, e) => ReloadActions(); tools.Controls.Add(refresh);
            var export = new ActionButton { Text = "Export visible log CSV", AutoSize = true }; export.Click += (s, e) => Export(); tools.Controls.Add(export);
            var pin = new CheckBox { Text = "Pin window", AutoSize = true, Margin = new Padding(8, 7, 3, 3) }; pin.CheckedChanged += (s, e) => TopMost = pin.Checked; tools.Controls.Add(pin);
            layout.Controls.Add(tools, 0, 0);
            foreach (var field in new[] { "TimeUtc", "User", "Tool", "Scope", "Before", "After", "Outcome" })
                actionGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = field == "TimeUtc" ? "Time (UTC)" : field, DataPropertyName = field,
                    AutoSizeMode = field == "Scope" || field == "Before" || field == "After" ? DataGridViewAutoSizeColumnMode.Fill : DataGridViewAutoSizeColumnMode.DisplayedCells,
                    MinimumWidth = field == "Scope" || field == "Before" || field == "After" ? 120 : 80 });
            layout.Controls.Add(actionGrid, 0, 1);
            var footer = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true }; footer.Controls.Add(actionStatus);
            var close = new ActionButton { Text = "Close", AutoSize = true }; close.Click += (s, e) => Close(); footer.Controls.Add(close); CancelButton = close;
            layout.Controls.Add(footer, 0, 2);
            filter.TextChanged += (s, e) => ReloadActions();
            page.Controls.Add(layout);
            return page;
        }

        private TabPage BuildClashChangesTab()
        {
            var page = new TabPage("Clash changes");
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(8) };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); layout.RowStyles.Add(new RowStyle(SizeType.AutoSize)); layout.RowStyles.Add(new RowStyle(SizeType.AutoSize)); layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.Controls.Add(new Label { AutoSize = true, MaximumSize = new Size(1060, 0), Text = "Capture a named snapshot after a clash run. Select a baseline and a newer snapshot to see added, removed and changed results, including status, description, group and location changes." }, 0, 0);

            var captureRow = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = true, Margin = new Padding(0, 8, 0, 4) };
            captureRow.Controls.Add(new Label { Text = "Snapshot name", AutoSize = true, Margin = new Padding(3, 8, 2, 3) }); captureRow.Controls.Add(revisionName);
            var capture = new ActionButton { Text = "Capture current clashes", AutoSize = true }; capture.Click += (s, e) => CaptureRevision(); captureRow.Controls.Add(capture);
            captureRow.Controls.Add(new Label { Text = "Compare", AutoSize = true, Margin = new Padding(12, 8, 2, 3) });
            captureRow.Controls.Add(baseline); captureRow.Controls.Add(new Label { Text = "to", AutoSize = true, Margin = new Padding(2, 8, 2, 3) }); captureRow.Controls.Add(current);
            var compare = new ActionButton { Text = "Compare snapshots", AutoSize = true }; compare.Click += (s, e) => CompareRevisions(); captureRow.Controls.Add(compare);
            layout.Controls.Add(captureRow, 0, 1);

            deltaGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Change", DataPropertyName = "Change", Width = 100 });
            deltaGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Result GUID", DataPropertyName = "ResultId", Width = 210 });
            deltaGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Previous details", DataPropertyName = "Before", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, MinimumWidth = 220 });
            deltaGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Current details", DataPropertyName = "After", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, MinimumWidth = 220 });
            layout.Controls.Add(deltaGrid, 0, 2);
            var footer = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false };
            footer.Controls.Add(deltaSummary); footer.Controls.Add(deltaStatus);
            layout.Controls.Add(footer, 0, 3);
            page.Controls.Add(layout);
            return page;
        }

        private void ReloadActions()
        {
            var all = CoordinationChangeLog.Read(document);
            visible = all.Where(row => string.Join(" ", row.TimeUtc, row.User, row.Tool, row.Scope, row.Before, row.After, row.Outcome).IndexOf(filter.Text, StringComparison.CurrentCultureIgnoreCase) >= 0).ToList();
            actionGrid.DataSource = null; actionGrid.DataSource = visible;
            actionStatus.Text = (CoordinationChangeLog.PersistenceError == null ? "" : CoordinationChangeLog.PersistenceError + " | ") + visible.Count + " of " + all.Count + " recorded NavPro actions. Refresh after other NavPro actions.";
        }

        private void ReloadRevisions()
        {
            var revisions = CoordinationChangeLog.ReadRevisions(document).Select(r => new RevisionChoice(r)).ToList();
            baseline.DataSource = null; current.DataSource = null;
            baseline.DataSource = revisions.ToList(); current.DataSource = revisions.ToList();
            if (revisions.Count > 1) { baseline.SelectedIndex = revisions.Count - 2; current.SelectedIndex = revisions.Count - 1; }
            else if (revisions.Count == 1) { baseline.SelectedIndex = 0; current.SelectedIndex = 0; }
            deltaGrid.DataSource = null;
            deltaSummary.Text = revisions.Count == 0 ? "No clash snapshots yet" : revisions.Count + " named snapshot" + (revisions.Count == 1 ? "" : "s") + " saved for this document";
            deltaStatus.Text = revisions.Count < 2 ? "Capture a snapshot now and another after a later clash run to compare changes." : "Select any two snapshots; comparisons match result GUIDs.";
        }

        private void CaptureRevision()
        {
            try
            {
                if (!(document is Autodesk.Navisworks.Api.Document native)) throw new InvalidOperationException("Open a native model first.");
                string label = revisionName.Text.Trim();
                if (label.Length == 0) label = "Snapshot " + DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.CurrentCulture);
                using (var session = new ClashReviewSession(native))
                {
                    var rows = session.ReadSnapshot(session.ReadTests().Select(t => t.Id), includeItemMetadata: false).Clashes;
                    var results = rows.GroupBy(r => r.Identity).ToDictionary(g => g.Key, g => new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(new { g.First().TestName, g.First().Name, g.First().Description, Status = g.First().Status.ToString(), g.First().ParentGroup, g.First().X, g.First().Y, g.First().Z }));
                    CoordinationChangeLog.CaptureRevision(native, label, results);
                }
                revisionName.Clear(); ReloadRevisions();
                deltaStatus.Text = "Captured '" + label + "' locally with " + CoordinationChangeLog.ReadRevisions(document).Last().Results.Count.ToString("N0", CultureInfo.CurrentCulture) + " clash results.";
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        }

        private void CompareRevisions()
        {
            var before = (baseline.SelectedItem as RevisionChoice)?.Revision;
            var after = (current.SelectedItem as RevisionChoice)?.Revision;
            if (before == null || after == null) { deltaStatus.Text = "Capture at least two snapshots before comparing."; return; }
            if (before == after || before.Name == after.Name) { deltaStatus.Text = "Choose two different snapshots."; return; }
            if (string.CompareOrdinal(before.TimeUtc, after.TimeUtc) > 0) { var swap = before; before = after; after = swap; }
            var differences = CoordinationChangeLog.Compare(before, after);
            var displayRows = differences.Select(d => new DifferenceDisplayRow { Change = d.Change, ResultId = d.ResultId, Before = FormatResult(d.Before), After = FormatResult(d.After) }).ToList();
            deltaGrid.DataSource = null; deltaGrid.DataSource = displayRows;
            int added = differences.Count(d => d.Change == "Added"), removed = differences.Count(d => d.Change == "Removed"), changed = differences.Count(d => d.Change == "Changed");
            deltaSummary.Text = before.Name + "  →  " + after.Name + "     Added " + added.ToString("N0") + "   Removed " + removed.ToString("N0") + "   Changed " + changed.ToString("N0");
            deltaStatus.Text = differences.Count == 0 ? "No captured result-field differences." : differences.Count.ToString("N0") + " changed results. Unchanged results are hidden.";
        }

        private static string FormatResult(string json)
        {
            if (string.IsNullOrEmpty(json)) return "";
            try
            {
                var values = new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<Dictionary<string, object>>(json);
                object get(string key) => values.TryGetValue(key, out var value) ? value : null;
                string name = Convert.ToString(get("Name"), CultureInfo.CurrentCulture);
                string test = Convert.ToString(get("TestName"), CultureInfo.CurrentCulture);
                string status = Convert.ToString(get("Status"), CultureInfo.CurrentCulture);
                string group = Convert.ToString(get("ParentGroup"), CultureInfo.CurrentCulture);
                string description = Convert.ToString(get("Description"), CultureInfo.CurrentCulture);
                string coordinates = string.Join(", ", new[] { "X", "Y", "Z" }.Select(k => get(k)).Where(v => v != null).Select(v => Convert.ToString(v, CultureInfo.CurrentCulture)));
                var parts = new List<string>();
                if (!string.IsNullOrWhiteSpace(test) || !string.IsNullOrWhiteSpace(name)) parts.Add(test + (string.IsNullOrWhiteSpace(test) || string.IsNullOrWhiteSpace(name) ? "" : " / ") + name);
                if (!string.IsNullOrWhiteSpace(status)) parts.Add("Status: " + status);
                if (!string.IsNullOrWhiteSpace(group)) parts.Add("Group: " + group);
                if (!string.IsNullOrWhiteSpace(coordinates)) parts.Add("Location: " + coordinates);
                if (!string.IsNullOrWhiteSpace(description)) parts.Add("Description: " + description);
                return string.Join("  |  ", parts);
            }
            catch { return json; }
        }

        private sealed class DifferenceDisplayRow
        {
            public string Change { get; set; }
            public string ResultId { get; set; }
            public string Before { get; set; }
            public string After { get; set; }
        }

        private sealed class RevisionChoice
        {
            public CoordinationRevision Revision { get; }
            public RevisionChoice(CoordinationRevision revision) { Revision = revision; }
            public override string ToString()
            {
                DateTime parsed;
                string date = DateTime.TryParse(Revision.TimeUtc, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out parsed) ? parsed.ToLocalTime().ToString("g", CultureInfo.CurrentCulture) : Revision.TimeUtc;
                return Revision.Name + " · " + date;
            }
        }

        private void Export()
        {
            using (var save = new SaveFileDialog { Filter = "CSV (*.csv)|*.csv", FileName = "NavPro-coordination-change-log.csv" })
                if (save.ShowDialog(this) == DialogResult.OK)
                    try { CoordinationChangeLog.Export(save.FileName, visible); actionStatus.Text = "Exported " + visible.Count + " entries."; }
                    catch (Exception ex) { MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }
    }
}
