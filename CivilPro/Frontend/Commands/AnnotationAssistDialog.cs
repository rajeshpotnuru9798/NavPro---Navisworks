using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using System.Xml.Linq;
using CivilPro.Annotation;
using CivilPro.Ui;

namespace CivilPro.Commands
{
    public sealed class AnnotationAssistDialog : Form
    {
        private readonly Func<AnnotationCatalog> scan;
        private readonly Func<IEnumerable<AnnotationChange>, int> apply;
        private readonly Func<IEnumerable<string>, int> locate;
        private AnnotationCatalog catalog;
        private List<AnnotationStyle> visibleStyles = new List<AnnotationStyle>();
        private readonly BindingList<AnnotationMapping> mappings = new BindingList<AnnotationMapping>();
        private BindingList<AnnotationChange> changes = new BindingList<AnnotationChange>();
        private readonly ComboBox category = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 285 };
        private readonly TextBox search = new TextBox { Width = 210 };
        private readonly ComboBox target = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
        private readonly DataGridView usage = Grid(), mappingGrid = Grid(), preview = Grid();
        private readonly TextBox audit = new TextBox { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both, WordWrap = false };
        private readonly Label status = new Label { Dock = DockStyle.Fill, AutoEllipsis = true, TextAlign = ContentAlignment.MiddleLeft };
        private readonly Button applyButton = new Button { Text = "Apply checked changes", Width = 185, Enabled = false };
        private readonly Button previewButton = new Button { Text = "Preview changes", Width = 145 };
        private readonly Button close = new Button { Text = "Close", Width = 85, DialogResult = DialogResult.Cancel };
        private readonly TabControl tabs = new TabControl { Dock = DockStyle.Fill };
        private bool busy;
        private static DataGridView Grid() => new DataGridView { Dock = DockStyle.Fill, AutoGenerateColumns = false,
            ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false, RowHeadersVisible = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None };
        private static void Column(DataGridView grid, string name, string property, int width)
            => grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = name, DataPropertyName = property, Width = width, ReadOnly = true });
        public AnnotationAssistDialog(Func<AnnotationCatalog> scan, Func<IEnumerable<AnnotationChange>, int> apply, Func<IEnumerable<string>, int> locate)
        {
            this.scan = scan; this.apply = apply; this.locate = locate;
            Text = "CivilPro — Annotation Assist"; ClientSize = new Size(1120, 640); MinimumSize = new Size(1010, 660);
            StartPosition = FormStartPosition.CenterParent; AutoScaleMode = AutoScaleMode.Font;
            var root = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(12), ColumnCount = 1, RowCount = 4 };
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 44)); root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 54)); root.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
            var filter = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false };
            var refresh = Button("Refresh drawing", 135, RefreshCatalog);
            filter.Controls.AddRange(new Control[] { refresh, new Label { Text = "Category", AutoSize = true, Padding = new Padding(5, 7, 0, 0) }, category,
                new Label { Text = "Find style", AutoSize = true, Padding = new Padding(5, 7, 0, 0) }, search });
            root.Controls.Add(filter, 0, 0); root.Controls.Add(tabs, 0, 1); root.Controls.Add(status, 0, 2);
            var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = false };
            actions.Controls.AddRange(new Control[] { close, applyButton, previewButton }); root.Controls.Add(actions, 0, 3); Controls.Add(root);

            var dashboard = new TabPage("Style usage");
            var dash = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
            dash.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); dash.RowStyles.Add(new RowStyle(SizeType.Absolute, 42)); dash.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
            Column(usage, "Category", "Category", 245); Column(usage, "Style", "Name", 420);
            Column(usage, "Assignments", "Count", 105); Column(usage, "Blocked", "Blocked", 90);
            dash.Controls.Add(usage, 0, 0);
            var mapbar = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3 };
            mapbar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150)); mapbar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); mapbar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 155));
            mapbar.Controls.Add(new Label { Text = "Replace selected with", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 0);
            mapbar.Controls.Add(target, 1, 0); mapbar.Controls.Add(Button("Add mapping", 140, AddMapping), 2, 0); dash.Controls.Add(mapbar, 0, 1);
            var findbar = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false };
            findbar.Controls.Add(Button("Find / zoom usage", 155, LocateUsage));
            findbar.Controls.Add(new Label { Text = "Counts cover direct assignments in model/paper space; they do not prove a style is unused.", AutoSize = true, Padding = new Padding(4, 8, 0, 0) });
            dash.Controls.Add(findbar, 0, 2); dashboard.Controls.Add(dash); tabs.TabPages.Add(dashboard);

            var mappingPage = new TabPage("Style mappings");
            var mapLayout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
            mapLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); mapLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
            Column(mappingGrid, "Category", "Category", 250); Column(mappingGrid, "Current style", "Source", 350); Column(mappingGrid, "Replacement style", "Target", 350);
            mappingGrid.DataSource = mappings; mapLayout.Controls.Add(mappingGrid, 0, 0);
            var mapActions = new FlowLayoutPanel { Dock = DockStyle.Fill };
            mapActions.Controls.AddRange(new Control[] { Button("Remove selected", 145, RemoveMapping), Button("Save preset…", 125, SavePreset), Button("Load preset…", 125, LoadPreset) });
            mapLayout.Controls.Add(mapActions, 0, 1); mappingPage.Controls.Add(mapLayout); tabs.TabPages.Add(mappingPage);

            var previewPage = new TabPage("Change preview"); preview.ReadOnly = false;
            preview.Columns.Add(new DataGridViewCheckBoxColumn { HeaderText = "Apply", DataPropertyName = "Apply", Width = 55 });
            Column(preview, "Handle", "Handle", 85); Column(preview, "Assignment", "Slot", 90); Column(preview, "Object type", "Type", 165);
            Column(preview, "Status", "Status", 230); Column(preview, "Layer", "Layer", 180); Column(preview, "Current style", "Before", 240); Column(preview, "New style", "After", 240);
            previewPage.Controls.Add(preview); tabs.TabPages.Add(previewPage);
            var auditPage = new TabPage("Scan notes / exclusions"); auditPage.Controls.Add(audit); tabs.TabPages.Add(auditPage);

            category.SelectedIndexChanged += (_, __) => Filter(); search.TextChanged += (_, __) => Filter();
            usage.CurrentCellChanged += (_, __) => Targets();
            preview.CurrentCellDirtyStateChanged += (_, __) => { if (preview.IsCurrentCellDirty) preview.CommitEdit(DataGridViewDataErrorContexts.Commit); };
            preview.CellValueChanged += (_, __) => UpdateApply();
            preview.CellBeginEdit += (_, e) => { if (changes[e.RowIndex].Status != "Ready") e.Cancel = true; };
            previewButton.Click += (_, __) => Run(PreviewChanges);
            applyButton.Click += (_, __) => Run(ApplyChanges);
            AcceptButton = previewButton; CancelButton = close;
            DialogTheme.Apply(this, "Annotation Assist", "Inspect style usage • map replacements • review and apply a guarded batch", previewButton, applyButton);
            Shown += (_, __) => Run(RefreshCatalog);
            FormClosing += (_, e) => { if (busy) e.Cancel = true; };
        }
        private Button Button(string text, int width, Action action)
        {
            var button = new Button { Text = text, Width = width }; button.Click += (_, __) => Run(action); return button;
        }
        private void Run(Action action)
        {
            if (busy) return; busy = true; UseWaitCursor = true;
            try { action(); }
            catch (Exception ex) { InvalidatePreview(); status.Text = ex.Message; MessageBox.Show(this, ex.Message, "Annotation Assist", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
            finally { UseWaitCursor = false; busy = false; UpdateApply(); }
        }
        private void InvalidatePreview()
        {
            changes = new BindingList<AnnotationChange>(); preview.DataSource = changes; applyButton.Enabled = false;
        }
        private void RefreshCatalog()
        {
            InvalidatePreview(); catalog = scan();
            var selected = category.SelectedItem as string;
            category.Items.Clear(); category.Items.Add("All categories");
            category.Items.AddRange(catalog.Styles.Select(s => s.Category).Distinct().OrderBy(s => s).Cast<object>().ToArray());
            category.SelectedItem = selected != null && category.Items.Contains(selected) ? selected : "All categories";
            Filter();
            audit.Text = "Scope: direct Civil entities in local model and paper-space blocks. Nested blocks/XREF contents are excluded.\r\n" +
                "Label groups, contour groups, pressure-specific categories, tables, bands and command defaults are not managed.\r\n" +
                "Point-group-controlled styles are blocked. No override/reset or reposition commands are issued; check native label appearance after replacement.\r\n\r\n" +
                string.Join("\r\n", catalog.Warnings);
            status.Text = catalog.Styles.Count + " styles; " + catalog.Items.Count + " direct assignments; " + catalog.Items.Count(i => !string.IsNullOrEmpty(i.Problem)) +
                " blocked; " + catalog.Warnings.Count + " scan notes. Drawing not saved.";
        }
        private void Filter()
        {
            if (catalog == null) return;
            var selected = category.SelectedItem as string;
            visibleStyles = catalog.Styles.Where(s => (selected == "All categories" || selected == s.Category) &&
                s.Name.IndexOf(search.Text, StringComparison.OrdinalIgnoreCase) >= 0).OrderBy(s => s.Category).ThenBy(s => s.Name).ToList();
            var counts = catalog.Items.GroupBy(i => i.StyleKey).ToDictionary(g => g.Key,
                g => new { Count = g.Count(), Blocked = g.Count(i => !string.IsNullOrEmpty(i.Problem)) });
            usage.DataSource = visibleStyles.Select(s => new { s.Category, s.Name,
                Count = counts.TryGetValue(s.Key, out var count) ? count.Count : 0,
                Blocked = counts.TryGetValue(s.Key, out var blocked) ? blocked.Blocked : 0 }).ToList();
            Targets();
        }
        private AnnotationStyle SelectedStyle => usage.CurrentRow == null || usage.CurrentRow.Index >= visibleStyles.Count ? null : visibleStyles[usage.CurrentRow.Index];
        private void Targets()
        {
            var source = SelectedStyle;
            target.DataSource = source == null ? new List<AnnotationStyle>() : catalog.Styles.Where(s => s.Category == source.Category && s.Key != source.Key).OrderBy(s => s.Name).ToList();
        }
        private void AddMapping()
        {
            var source = SelectedStyle; var replacement = target.SelectedItem as AnnotationStyle;
            if (source == null || replacement == null || replacement.Key == source.Key || replacement.Category != source.Category) throw new InvalidOperationException("Choose a source and a compatible replacement style.");
            var old = mappings.FirstOrDefault(m => m.Category == source.Category && m.Source == source.Name);
            if (old != null) mappings.Remove(old);
            mappings.Add(new AnnotationMapping { Category = source.Category, Source = source.Name, Target = replacement.Name });
            InvalidatePreview(); status.Text = mappings.Count + " mappings. Preview changes to review affected objects.";
        }
        private void RemoveMapping()
        {
            if (mappingGrid.CurrentRow != null) mappings.RemoveAt(mappingGrid.CurrentRow.Index);
            InvalidatePreview();
        }
        private void PreviewChanges()
        {
            InvalidatePreview(); if (mappings.Count == 0) throw new InvalidOperationException("Add at least one style mapping first.");
            catalog = scan(); Filter(); changes = new BindingList<AnnotationChange>(AnnotationPlanner.Preview(catalog, mappings));
            preview.DataSource = changes; tabs.SelectedIndex = 2; UpdateApply();
            status.Text = changes.Count(c => c.Apply) + " ready assignments; " + changes.Count(c => c.Status != "Ready") + " blocked. Uncheck rows to exclude them. Horizontal scroll shows full details.";
        }
        private void UpdateApply() => applyButton.Enabled = changes.Any(c => c.Apply && c.Status == "Ready");
        private void ApplyChanges()
        {
            preview.EndEdit();
            var selected = changes.Where(c => c.Apply).ToArray();
            if (selected.Length == 0) throw new InvalidOperationException("No checked changes.");
            if (MessageBox.Show(this, "Replace " + selected.Length + " style assignments in the current drawing?\r\n\r\nThe tool does not save the drawing. Review the result before saving.",
                "Annotation Assist", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
            applyButton.Enabled = false;
            status.Text = "Applying and verifying the checked assignments. This transaction cannot be interrupted.";
            status.Refresh();
            int count = apply(selected); InvalidatePreview(); RefreshCatalog();
            status.Text = "Applied and verified " + count + " assignments. Drawing has unsaved changes; review in Civil 3D before saving.";
        }
        private void LocateUsage()
        {
            var source = SelectedStyle; if (source == null) return;
            var handles = catalog.Items.Where(i => i.StyleKey == source.Key).Select(i => i.Handle).Distinct().ToArray();
            if (handles.Length == 0) throw new InvalidOperationException("No direct assignments for this style in the scanned scope.");
            int count = locate(handles); status.Text = "Selected " + count + " objects in the current space. Close the dialog to inspect; switch layouts for other usages.";
        }
        private void SavePreset()
        {
            if (mappings.Count == 0) throw new InvalidOperationException("Add mappings before saving a preset.");
            using (var dialog = new SaveFileDialog { Filter = "Annotation Assist preset (*.xml)|*.xml", FileName = "AnnotationAssist.xml" })
                if (dialog.ShowDialog(this) == DialogResult.OK)
                    new XDocument(new XElement("AnnotationAssist", new XAttribute("version", "1"), mappings.Select(m => new XElement("Map",
                        new XAttribute("category", m.Category), new XAttribute("source", m.Source), new XAttribute("target", m.Target))))).Save(dialog.FileName);
        }
        private void LoadPreset()
        {
            using (var dialog = new OpenFileDialog { Filter = "Annotation Assist preset (*.xml)|*.xml" })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                // No external entities or DTD processing; presets contain names, never executable commands/IDs.
                var settings = new System.Xml.XmlReaderSettings { DtdProcessing = System.Xml.DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 1024 * 1024 };
                XDocument xml; using (var reader = System.Xml.XmlReader.Create(dialog.FileName, settings)) xml = XDocument.Load(reader);
                if (xml.Root?.Name != "AnnotationAssist" || (string)xml.Root.Attribute("version") != "1") throw new InvalidOperationException("Unsupported preset format.");
                var loaded = xml.Root.Elements("Map").Select(e => new AnnotationMapping { Category = (string)e.Attribute("category"), Source = (string)e.Attribute("source"), Target = (string)e.Attribute("target") }).ToList();
                AnnotationPlanner.Preview(catalog, loaded); // Validate all before replacing existing mappings.
                mappings.Clear(); foreach (var mapping in loaded) mappings.Add(mapping);
                InvalidatePreview(); tabs.SelectedIndex = 1; status.Text = "Loaded " + mappings.Count + " mappings. Preview required.";
            }
        }
    }
}


