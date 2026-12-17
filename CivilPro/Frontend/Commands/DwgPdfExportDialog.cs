using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Autodesk.AutoCAD.ApplicationServices;
using CivilPro.Export;
using CadApplication = Autodesk.AutoCAD.ApplicationServices.Application;

namespace CivilPro.Commands
{
    public sealed class DwgPdfExportDialog : Form
    {
        private readonly Document document;
        private readonly List<ExportDrawingItem> drawings = new List<ExportDrawingItem>();
        private readonly TreeView tree = new TreeView { Dock = DockStyle.Fill, CheckBoxes = true, ShowNodeToolTips = true };
        private readonly TabControl tabs = new TabControl { Dock = DockStyle.Fill };
        private readonly TextBox outputFolder = new TextBox { Dock = DockStyle.Fill };
        private readonly TextBox prefix = new TextBox { Width = 170 }, suffix = new TextBox { Width = 170 };
        private readonly CheckBox dwg = new CheckBox { Text = "DWG", Checked = true, AutoSize = true }, pdf = new CheckBox { Text = "PDF", Checked = true, AutoSize = true };
#if AUTOCAD_HOST
        private readonly ComboBox dwgMode = Combo("Plain AutoCAD — separate DWG for each paper layout", "Keep model + selected layouts — one DWG");
#else
        private readonly ComboBox dwgMode = Combo("Plain AutoCAD — separate DWG for each paper layout", "Editable Civil 3D — one DWG with model + selected layouts");
#endif
#if AUTOCAD_HOST
        private readonly ComboBox dwgYear = Combo("2018 (AutoCAD DWG format)", "2013", "2010", "2007", "2004", "2000");
#else
        private readonly ComboBox dwgYear = Combo("2018 (AutoCAD/Civil 3D 2018–2024)", "2013", "2010", "2007", "2004", "2000");
#endif
        private readonly ComboBox xrefs = Combo("Keep linked (plain-layout engine binds visible XREFs)", "Ignore / detach direct XREFs", "Bind — preserve prefixes", "Bind and explode", "Insert — merge names", "Insert and explode");
        private readonly ComboBox collision = Combo("Keep both (numbered filename)", "Skip existing output", "Replace output with backup");
        private readonly ComboBox pdfMode = Combo("One PDF per layout", "Multi-sheet PDF per drawing", "One combined PDF for all drawings");
        private readonly ComboBox device = Combo(), media = Combo("Use each layout's saved paper size"), style = Combo("Use each layout's saved plot style");
        private readonly ComboBox pageSetup = Combo("Use each layout's saved page setup");
        private readonly TextBox pageSetupFile = new TextBox { Dock = DockStyle.Fill, ReadOnly = true };
        private readonly ComboBox area = Combo("Saved plot area", "Layout", "Extents");
        private readonly ComboBox orientation = Combo("Saved orientation", "Portrait (0°)", "Landscape (90°)");
        private readonly CheckBox fit = Check("Fit to paper (overrides saved scale)", false), lineweights = Check("Plot lineweights", true);
        private readonly NumericUpDown vector = Number(1200), raster = Number(400);
        private readonly CheckBox layers = Check("Include layers", true), links = Check("Include hyperlinks", true), bookmarks = Check("Create bookmarks", true), fonts = Check("Capture embeddable TrueType fonts", true), geometry = Check("Convert all text to geometry", false), merge = Check("Merge overlapping lines", false);
        private readonly TextBox log = new TextBox { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both, WordWrap = false };
        private readonly Label stage = new Label { Dock = DockStyle.Top, Height = 38, Text = "Ready — select drawings and layouts", AutoEllipsis = true };
        private readonly Label time = new Label { Dock = DockStyle.Bottom, Height = 26, Text = "Elapsed: 00:00 | Remaining: approximate, not yet available" };
        private readonly ProgressBar progress = new ProgressBar { Dock = DockStyle.Fill, Minimum = 0, Maximum = 100 };
        private readonly Button start = new Button { Name = "ExportFiles", Text = "Export DWG / PDF", Width = 150 }, close = new Button { Text = "Close", Width = 105 };
        private readonly CheckBox checkBeforeExport = new CheckBox { Name = "CheckBeforeExport", Text = "Check drawings before export", Checked = true, AutoSize = true };
        private bool exportAfterPreflight;
        private DrawingExportOptions pendingExportOptions;
        private readonly Button advanced = new Button { Text = "Autodesk Civil 3D advanced export…", AutoSize = true };
        private readonly Timer timer = new Timer { Interval = 500 };
        private readonly Stopwatch watch = new Stopwatch();
        private DwgPdfExportService service;
        private ExportPreflightService preflightService;
        private ExportProgress latest;
        private bool busy, checking;
        public bool WorkflowBusy=>busy;
        private readonly PictureBox icon = new PictureBox { Width = 40, Height = 40, SizeMode = PictureBoxSizeMode.CenterImage };

        public DwgPdfExportDialog(Document document)
        {
            this.document = document;
            Text = "CivilPro — Smart DWG Export"; StartPosition = FormStartPosition.CenterScreen;
            Size = new Size(1100, 800); MinimumSize = new Size(1000, 700);
            Font = new Font("Segoe UI", 9F); AutoScaleMode = AutoScaleMode.Dpi;
            using (var stream = typeof(DwgPdfExportDialog).Assembly.GetManifestResourceStream("CivilPro.Frontend.Assets.DwgPdfExport.png"))
            { if (stream != null) { using (var image = Image.FromStream(stream)) icon.Image = new Bitmap(image); } }
            var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(12) };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 140)); root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 140)); root.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
            Controls.Add(root);
            var header = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2 };
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 52)); header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 48));
            var heading = new FlowLayoutPanel { Dock = DockStyle.Fill };
            heading.Controls.Add(icon);
            heading.Controls.Add(new Label { Text = "Smart DWG Export\nQueue drawings, inspect likely issues, then export selected layouts.", AutoSize = true, Padding = new Padding(4, 4, 0, 0) });
            header.Controls.Add(heading, 0, 0);
            var status = new GroupBox { Text = "Export status", Dock = DockStyle.Fill, Padding = new Padding(10) };
            var statusGrid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
            statusGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            statusGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
            statusGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, 20));
            statusGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            stage.Dock = DockStyle.Fill; time.Dock = DockStyle.Fill;
            statusGrid.Controls.Add(stage, 0, 0); statusGrid.Controls.Add(progress, 0, 1); statusGrid.Controls.Add(time, 0, 2);
            status.Controls.Add(statusGrid);
            header.Controls.Add(status, 1, 0); root.Controls.Add(header, 0, 0);
            root.Controls.Add(tabs, 0, 1);
            BuildDrawingsTab(); BuildDwgTab(); BuildPdfTab();
            var results = new TabPage("Results / log"); results.Controls.Add(log); tabs.TabPages.Add(results);
            var output = Grid();
            var folderRow = new TableLayoutPanel { Dock = DockStyle.Top, Height = 38, ColumnCount = 2 };
            folderRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); folderRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 95));
            folderRow.Controls.Add(outputFolder, 0, 0); folderRow.Controls.Add(Button("Browse…", (_, __) => PickOutput()), 1, 0);
            Row(output, "Output folder", folderRow);
            var naming = Flow(dwg, pdf, new Label { Text = "Prefix", AutoSize = true }, prefix, new Label { Text = "Suffix", AutoSize = true }, suffix);
            Row(output, "Files / naming", naming); Row(output, "Existing outputs", Flow(collision, checkBeforeExport));
            root.Controls.Add(output, 0, 2);
            var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft };
            actions.Controls.Add(close); actions.Controls.Add(start); actions.Controls.Add(advanced);
            actions.Controls.Add(Button("Open output folder", (_, __) => OpenFolder())); root.Controls.Add(actions, 0, 3);
            pdfMode.SelectedIndex = 1;
            try
            {
                foreach (string value in DwgPdfExportService.PdfDevices()) device.Items.Add(value);
                int defaultDevice = device.FindStringExact("DWG To PDF.pc3");
                if (device.Items.Count > 0) device.SelectedIndex = defaultDevice >= 0 ? defaultDevice : 0;
                foreach (string value in DwgPdfExportService.PlotStyles()) style.Items.Add(value);
                RefreshMedia(); AddDrawing(DwgPdfExportService.InspectActive(document));
            }
            catch (System.Exception ex) { Append("Inspection: " + ex.Message); }
            device.SelectedIndexChanged += (_, __) => RefreshMedia();
            tree.AfterCheck += TreeAfterCheck;
            start.Click += (_, __) => { if (checkBeforeExport.Checked) StartPreflight(true); else StartExport(); };
            close.Click += (_, __) => { if (busy) { if (service != null) service.RequestCancel(); if (preflightService != null) preflightService.RequestCancel(); close.Enabled = false; } else Close(); };
#if AUTOCAD_HOST
            advanced.Visible=false;advanced.Enabled=false;
#else
            advanced.Click += (_, __) => { Close(); document.SendStringToExecute("_.EXPORTC3DDRAWING ", true, false, false); };
#endif
            timer.Tick += (_, __) => UpdateTime();
            FormClosing += (_, e) => { if (busy) { e.Cancel = true; if (service != null) service.RequestCancel(); if (preflightService != null) preflightService.RequestCancel(); close.Enabled = false; } };
            FormClosed += (_, __) => { timer.Dispose(); icon.Image?.Dispose(); };
            CivilPro.Ui.DialogTheme.Apply(this, "Smart DWG Export", "Batch drawing export • read-only preflight • controlled output", start);
        }
        private void BuildDrawingsTab()
        {
            var tab = new TabPage("Drawings / layouts"); tabs.TabPages.Add(tab);
            var buttons = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 45 };
            buttons.Controls.Add(Button("Browse DWGs…", (_, __) => BrowseDrawings()));
            buttons.Controls.Add(Button("Add folder…", (_, __) => BrowseFolder()));
            buttons.Controls.Add(Button("Add current drawing", (_, __) => Inspect(() => AddDrawing(DwgPdfExportService.InspectActive(document)))));
            buttons.Controls.Add(Button("Remove selected", (_, __) => RemoveSelected()));
            buttons.Controls.Add(Button("Check all layouts", (_, __) => CheckSheets(true)));
            buttons.Controls.Add(Button("Clear all", (_, __) => CheckSheets(false)));
            tab.Controls.Add(tree); tab.Controls.Add(buttons);
            tab.Controls.Add(new Label { Text = "Model is optional. Plain DWG exports paper-space layouts only; editable DWG retains the 3D model. PDF honors saved page setups unless overridden.", Dock = DockStyle.Bottom, Height = 38 });
        }
        private void BuildDwgTab()
        {
            var tab = new TabPage("DWG options"); tabs.TabPages.Add(tab); var grid = Grid(); tab.Controls.Add(grid);
            Row(grid, "DWG output mode", dwgMode); Row(grid, "DWG file version", dwgYear); Row(grid, "External DWG references", xrefs);
            Row(grid, "Plain layout export", Info("Uses Autodesk's EXPORTLAYOUT engine. Each selected paper layout becomes a separate model-space drawing containing its visible viewport geometry. The engine may bind/explode visible XREFs even when Keep linked is selected."));
            Row(grid, "Editable Civil 3D output", Info("One drawing per source, keeping model space, selected layouts and Civil 3D objects. Older DWG versions do not downgrade Civil object versions; recipients need compatible Civil 3D or object enablers."));
            Row(grid, "Advanced Civil conversion", Info("For Civil feature-line / parcel / survey 2D or 3D polyline conversion and other specialized native settings, use the Autodesk Civil 3D advanced export button below. These settings are not simulated by this layout exporter."));
            Row(grid, "Reference safety", Info("True Bind preserves $n$ name prefixes. Insert deliberately merges names. Missing or unloaded references prevent requested bindings. Source files are never saved. Data-shortcut references are not DWG XREFs and may retain external project dependencies."));
        }
        private void BuildPdfTab()
        {
            var tab = new TabPage("PDF / page setup"); tabs.TabPages.Add(tab); var grid = Grid(); tab.Controls.Add(grid);
            Row(grid, "PDF grouping", pdfMode); Row(grid, "Installed PDF plotter", device); Row(grid, "Paper size (canonical)", media); Row(grid, "Plot style CTB/STB", style);
            var setupRow = new TableLayoutPanel { Dock = DockStyle.Top, Height = 38, ColumnCount = 3 };
            setupRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); setupRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 100)); setupRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 70));
            setupRow.Controls.Add(pageSetupFile, 0, 0); setupRow.Controls.Add(Button("DWG / DWT…", (_, __) => BrowsePageSetup()), 1, 0);
            setupRow.Controls.Add(Button("Clear", (_, __) => { pageSetupFile.Clear(); pageSetup.Items.Clear(); pageSetup.Items.Add("Use each layout's saved page setup"); pageSetup.SelectedIndex = 0; }), 2, 0);
            Row(grid, "Page-setup source", setupRow); Row(grid, "Named page setup", pageSetup);
            Row(grid, "Plot area / orientation", Flow(area, orientation)); Row(grid, "Scale / lineweights", Flow(fit, lineweights));
            Row(grid, "PDF quality (DPI)", Flow(new Label { Text = "Vector", AutoSize = true }, vector, new Label { Text = "Raster", AutoSize = true }, raster));
            Row(grid, "PDF content", Flow(layers, links, bookmarks)); Row(grid, "Fonts / lines", Flow(fonts, geometry, merge));
            Row(grid, "Notes", Info("Defaults retain each layout's paper size, plot area, scale, rotation and plot style. Any override applies only to disposable copies. CTB/STB must match the drawing's plot-style mode. Saved Model page setups must be valid; paper-space page setups cannot be applied to Model."));
        }
        private static TableLayoutPanel Grid()
        {
            var grid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, AutoScroll = true, Padding = new Padding(10), AutoSize = false };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 200)); grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); return grid;
        }
        private static void Row(TableLayoutPanel grid, string name, Control control)
        {
            int row = grid.RowCount++; grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            grid.Controls.Add(new Label { Text = name, AutoSize = true, Margin = new Padding(0, 8, 6, 6) }, 0, row);
            control.Margin = new Padding(3, 5, 3, 5); if (!(control is FlowLayoutPanel)) control.Dock = DockStyle.Top;
            grid.Controls.Add(control, 1, row);
        }
        private static ComboBox Combo(params string[] items)
        { var combo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 300, DropDownWidth = 600 }; combo.Items.AddRange(items); if (items.Length > 0) combo.SelectedIndex = 0; return combo; }
        private static CheckBox Check(string text, bool value) => new CheckBox { Text = text, Checked = value, AutoSize = true };
        private static NumericUpDown Number(int value) => new NumericUpDown { Minimum = 150, Maximum = 4800, Increment = 50, Value = value, Width = 90 };
        private static Button Button(string text, EventHandler handler)
        { var button = new Button { Text = text, AutoSize = true, Height = 29 }; button.Click += handler; return button; }
        private static Label Info(string text) => new Label { Text = text, AutoSize = true, MaximumSize = new Size(760, 0), Padding = new Padding(0, 4, 0, 6) };
        private static FlowLayoutPanel Flow(params Control[] controls)
        { var panel = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = true }; panel.Controls.AddRange(controls); return panel; }
        private void Inspect(Action action)
        {
            UseWaitCursor = true; stage.Text = "Inspecting drawings…"; stage.Refresh();
            try { action(); } catch (System.Exception ex) { Append("Inspection failed: " + ex.Message); MessageBox.Show(this, ex.Message, "Smart DWG Export", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
            finally { UseWaitCursor = false; stage.Text = "Ready — select layouts and export settings"; }
        }
        private void BrowseDrawings()
        {
            using (var dialog = new OpenFileDialog { Title = "Select CAD drawings to export", Filter = "DWG drawings (*.dwg)|*.dwg", Multiselect = true, CheckFileExists = true })
                if (dialog.ShowDialog(this) == DialogResult.OK)
                    foreach (string file in dialog.FileNames) Inspect(() => AddDrawing(DwgPdfExportService.InspectFile(file)));
        }
        private void BrowseFolder()
        {
            using (var dialog = new FolderBrowserDialog { Description = "Choose a source drawing folder" })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                var choice = MessageBox.Show(this, "Include DWGs in subfolders?", "Smart DWG Export", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
                if (choice == DialogResult.Cancel) return;
                Inspect(() => {
                    foreach (string file in Directory.EnumerateFiles(dialog.SelectedPath, "*.dwg", choice == DialogResult.Yes ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly))
                    { try { AddDrawing(DwgPdfExportService.InspectFile(file)); } catch (System.Exception ex) { Append(file + ": " + ex.Message); } }
                });
            }
        }
        private void AddDrawing(ExportDrawingItem drawing)
        {
            if (drawings.Any(d => string.Equals(d.SourcePath, drawing.SourcePath, StringComparison.OrdinalIgnoreCase))) return;
            drawings.Add(drawing); checking = true;
            var node = new TreeNode(drawing.DisplayName + (drawing.FromActiveDrawing ? " [current / unsaved snapshot]" : "")) { Tag = drawing, ToolTipText = drawing.SourcePath, Checked = true };
            foreach (var layout in drawing.Layouts) node.Nodes.Add(new TreeNode(layout.Name + (layout.IsModel ? " [Model — optional]" : "")) { Tag = layout, Checked = layout.Selected });
            tree.Nodes.Add(node); node.Expand(); checking = false;
            if (outputFolder.Text.Length == 0)
            {
                string folder = Path.GetDirectoryName(drawing.SourcePath);
                if (!string.IsNullOrEmpty(folder) && Directory.Exists(folder)) outputFolder.Text = Path.Combine(folder, "CivilPro Exports");
            }
        }
        private void TreeAfterCheck(object sender, TreeViewEventArgs e)
        {
            if (checking) return;
            checking = true;
            if (e.Node.Tag is ExportDrawingItem)
                foreach (TreeNode node in e.Node.Nodes) { var item = (ExportLayoutItem)node.Tag; node.Checked = e.Node.Checked && !item.IsModel; item.Selected = node.Checked; }
            else if (e.Node.Tag is ExportLayoutItem layout)
            { layout.Selected = e.Node.Checked; e.Node.Parent.Checked = e.Node.Parent.Nodes.Cast<TreeNode>().Any(n => n.Checked); }
            checking = false;
        }
        private void RemoveSelected()
        {
            var node = tree.SelectedNode; if (node == null) return; if (node.Parent != null) node = node.Parent;
            drawings.Remove((ExportDrawingItem)node.Tag); tree.Nodes.Remove(node);
        }
        private void CheckSheets(bool selected)
        {
            checking = true;
            foreach (TreeNode node in tree.Nodes)
            { node.Checked = selected; foreach (TreeNode child in node.Nodes) { var sheet = (ExportLayoutItem)child.Tag; child.Checked = selected && !sheet.IsModel; sheet.Selected = child.Checked; } }
            checking = false;
        }
        private void PickOutput()
        {
            using (var dialog = new FolderBrowserDialog { Description = "Choose destination for exported DWG/PDF files", SelectedPath = outputFolder.Text })
                if (dialog.ShowDialog(this) == DialogResult.OK) outputFolder.Text = dialog.SelectedPath;
        }
        private void RefreshMedia()
        {
            media.Items.Clear(); media.Items.Add("Use each layout's saved paper size"); media.SelectedIndex = 0;
            if (device.SelectedItem == null) return;
            try { foreach (var value in DwgPdfExportService.MediaNames(device.SelectedItem.ToString())) media.Items.Add(value); }
            catch (System.Exception ex) { Append("Plotter media: " + ex.Message); }
        }
        private void BrowsePageSetup()
        {
            using (var dialog = new OpenFileDialog { Filter = "Drawing / template (*.dwg;*.dwt)|*.dwg;*.dwt", Title = "Choose named page-setup source", CheckFileExists = true })
                if (dialog.ShowDialog(this) == DialogResult.OK) Inspect(() => {
                    var setups = DwgPdfExportService.PageSetups(dialog.FileName);
                    if (setups.Length == 0) throw new ArgumentException("No named page setups exist in this file.");
                    pageSetupFile.Text = dialog.FileName; pageSetup.Items.Clear(); pageSetup.Items.AddRange(setups); pageSetup.SelectedIndex = 0;
                });
        }
        private DrawingExportOptions Options()
        {
            return new DrawingExportOptions { OutputFolder = outputFolder.Text, Prefix = prefix.Text, Suffix = suffix.Text,
                ExportDwg = dwg.Checked, ExportPdf = pdf.Checked, DwgMode = (DwgOutputMode)dwgMode.SelectedIndex,
                DwgYear = new[] { 2018, 2013, 2010, 2007, 2004, 2000 }[dwgYear.SelectedIndex], Xrefs = (ExportXrefs)xrefs.SelectedIndex,
                Collision = (ExportCollision)collision.SelectedIndex, PdfMode = (PdfOutputMode)pdfMode.SelectedIndex,
                PdfDevice = device.SelectedItem?.ToString() ?? "", Media = media.SelectedIndex > 0 ? media.SelectedItem.ToString() : "",
                PlotStyle = style.SelectedIndex > 0 ? style.SelectedItem.ToString() : "", PageSetupFile = pageSetupFile.Text,
                PageSetupName = pageSetupFile.Text.Length > 0 ? pageSetup.SelectedItem?.ToString() ?? "" : "",
                PlotArea = area.SelectedIndex, Orientation = orientation.SelectedIndex, FitToPaper = fit.Checked, PlotLineweights = lineweights.Checked,
                VectorDpi = (int)vector.Value, RasterDpi = (int)raster.Value, IncludeLayers = layers.Checked, Hyperlinks = links.Checked,
                Bookmarks = bookmarks.Checked, CaptureFonts = fonts.Checked, TextAsGeometry = geometry.Checked, MergeLines = merge.Checked };
        }
        private void StartExport(DrawingExportOptions checkedOptions = null)
        {
            try
            {
                var settings = checkedOptions ?? Options(); settings.Validate();
                if (!drawings.Any(d => d.Layouts.Any(l => l.Selected))) throw new ArgumentException("Select at least one layout.");
                // Lock the controls before subscribing to idle work. Host APIs all
                // execute on the UI thread; no unsafe background database calls.
                service = new DwgPdfExportService(); service.Progress += OnProgress; service.Record += row => Append(row.Status + " | " + row.Source + " | " + row.Sheet + " | " + row.Output + " | " + row.Message);
                service.Finished += OnFinished; busy = true; EnableOptions(false); watch.Restart(); timer.Start();
                service.Start(document, drawings, settings);
            }
            catch (System.Exception ex) { busy = false; timer.Stop(); EnableOptions(true); Append("Cannot start: " + ex.Message); MessageBox.Show(this, ex.Message, "Smart DWG Export", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        }
        private void StartPreflight(bool thenExport = false)
        {
            try
            {
                var settings = Options(); settings.Validate();
                if (!drawings.Any(d => d.Layouts.Any(l => l.Selected))) throw new ArgumentException("Select at least one layout.");
                exportAfterPreflight = thenExport; pendingExportOptions = thenExport ? settings : null;
                preflightService = new ExportPreflightService();
                preflightService.Progress += OnProgress;
                preflightService.Record += row => Append(row.Status + " | " + row.Source + " | " + row.Sheet + " | " + row.Output + " | " + row.Message);
                preflightService.Finished += OnPreflightFinished;
                busy = true; EnableOptions(false); watch.Restart(); timer.Start();
                preflightService.Start(document, drawings, settings);
            }
            catch (System.Exception ex) { exportAfterPreflight = false; pendingExportOptions = null; busy = false; timer.Stop(); EnableOptions(true); Append("Preflight could not start: " + ex.Message); MessageBox.Show(this, ex.Message, "Smart DWG Export", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        }
        private void EnableOptions(bool enabled)
        {
            for (int i = 0; i < 3; i++) tabs.TabPages[i].Enabled = enabled;
            outputFolder.Parent.Parent.Enabled = enabled; start.Enabled = enabled; advanced.Enabled = enabled;
            close.Text = enabled ? "Close" : "Cancel after current operation"; close.Width = enabled ? 105 : 220; close.Enabled = true;
        }
        private void OnProgress(ExportProgress update)
        {
            latest = update; stage.Text = update.Stage;
            progress.Style = update.AtomicOperation ? ProgressBarStyle.Marquee : ProgressBarStyle.Continuous;
            if (!update.AtomicOperation && update.Total > 0) progress.Value = Math.Min(100, update.Completed * 100 / update.Total);
            UpdateTime(); stage.Refresh(); progress.Refresh(); time.Refresh();
        }
        private void UpdateTime()
        {
            double elapsed = watch.Elapsed.TotalSeconds;
            string remaining = latest != null && latest.Completed > 0 ? TimeSpan.FromSeconds(Math.Min(864000, elapsed / latest.Completed * Math.Max(0, latest.Total - latest.Completed))).ToString(@"hh\:mm\:ss") : "calculating";
            string percentage = latest != null && latest.Total > 0 ? " | " + latest.Completed * 100 / latest.Total + "% of jobs complete" : "";
            // Equal-job elapsed-time extrapolation, NOT native byte/entity progress.
            // Native atomic calls can prevent timer ticks; publisher sheet events
            // update when available. Never pump messages inside a transaction.
            time.Text = "Elapsed " + watch.Elapsed.ToString(@"hh\:mm\:ss") + " | Remaining ≈ " + remaining + percentage;
        }
        private void OnFinished(DrawingExportResult result)
        {
            busy = false; timer.Stop(); watch.Stop(); EnableOptions(true); progress.Style = ProgressBarStyle.Continuous;
            if (!result.Cancelled) progress.Value = 100;
            var successful = result.Records.Where(r => r.Status == "Succeeded").ToList();
            int dwgs = successful.Select(r => r.Output).Distinct(StringComparer.OrdinalIgnoreCase).Count(p => p != null && p.EndsWith(".dwg", StringComparison.OrdinalIgnoreCase));
            int pdfs = successful.Select(r => r.Output).Distinct(StringComparer.OrdinalIgnoreCase).Count(p => p != null && p.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase));
            string outcome = result.Cancelled ? "Cancelled — completed files retained" : dwgs + pdfs == 0 ? "No DWG or PDF files exported — review Failed / Skipped rows" : result.Records.Any(r => r.Status == "Failed") ? "Export finished with failures — review Results" : "Export completed";
            string summary = outcome +
                "\r\nDWG files: " + dwgs + " | PDF files: " + pdfs + " | PDF sheets: " + successful.Count(r => r.Output != null && r.Output.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase)) +
                "\r\nFailed: " + result.Records.Count(r => r.Status == "Failed") + " | Skipped: " + result.Records.Count(r => r.Status == "Skipped") +
                " | Warnings: " + result.Records.Count(r => r.Status == "Warning") + "\r\nElapsed: " + result.Elapsed.ToString(@"hh\:mm\:ss") + "\r\nSource drawings unchanged. Output folder: " + outputFolder.Text;
            stage.Text = outcome;
            if (dwgs + pdfs == 0) progress.Value = 0;
            time.Text = "Elapsed " + result.Elapsed.ToString(@"hh\:mm\:ss") + " | Export finished";
            Append(summary); tabs.SelectedIndex = 3;
            try { document.Editor.WriteMessage("\n[CivilPro] " + summary.Replace("\r\n", "\n") + "\n"); } catch { }
        }
        private void OnPreflightFinished(DrawingExportResult result)
        {
            busy = false; timer.Stop(); watch.Stop(); EnableOptions(true); progress.Style = ProgressBarStyle.Continuous;
            progress.Value = result.Cancelled || latest == null || latest.Total == 0 ? 0 : Math.Min(100, latest.Completed * 100 / latest.Total);
            int failed = result.Records.Count(r => r.Status == "Failed");
            int warnings = result.Records.Count(r => r.Status == "Warning");
            int ready = result.Records.Count(r => r.Status == "Ready");
            bool continueExport = exportAfterPreflight && !result.Cancelled && failed == 0;
            var checkedOptions = pendingExportOptions;
            exportAfterPreflight = false; pendingExportOptions = null;
            string summary = (result.Cancelled ? "Preflight cancelled" : failed == 0 ? "Preflight complete — no blocking issues found" : "Preflight complete — review blocking issues") +
                "\r\nReady checks: " + ready + " | Warnings: " + warnings + " | Failed checks: " + failed +
                "\r\nElapsed: " + result.Elapsed.ToString(@"hh\:mm\:ss") + "\r\nSource drawings unchanged. Check details are shown in this dialog." +
                "\r\n" + (continueExport ? "Starting the selected DWG/PDF export jobs now." : "No DWG/PDF files were created. Review the check results before retrying.") +
                "\r\nNote: Civil 3D data-shortcut source projects and final native plotting behavior need review in Civil 3D.";
            stage.Text = result.Cancelled ? "Preflight cancelled — no export started" : failed == 0 ? "Check complete — preparing DWG/PDF export" : "Export not started — preflight found blocking issues";
            time.Text = "Elapsed " + result.Elapsed.ToString(@"hh\:mm\:ss") + " | Preflight finished";
            Append(summary); tabs.SelectedIndex = 3;
            try { document.Editor.WriteMessage("\n[CivilPro] " + summary.Replace("\r\n", "\n") + "\n"); } catch { }
            if (continueExport) StartExport(checkedOptions);
        }
        private void Append(string message) { log.AppendText(message + Environment.NewLine); }
        private void OpenFolder()
        {
            try { if (!Directory.Exists(outputFolder.Text)) throw new IOException("Output folder does not yet exist."); Process.Start(new ProcessStartInfo { FileName = Path.GetFullPath(outputFolder.Text), UseShellExecute = true }); }
            catch (System.Exception ex) { MessageBox.Show(this, ex.Message, "Smart DWG Export"); }
        }
    }
}

