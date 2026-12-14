using System;
using System.Linq;
using System.Windows.Forms;
using Autodesk.Navisworks.Api;
using Autodesk.Navisworks.Api.Plugins;
using NavPro.Backend.Core;
using NavPro.Backend.Services;
using NavPro.Classes;
using NavPro.Frontend.Plugins;
using NavPro.Frontend.Ui;
using App = Autodesk.Navisworks.Api.Application;

namespace NavPro.Frontend.Dialogs
{
    public sealed class ZoneCreatorDialog : Form
    {
        private readonly Document document;
        private readonly TextBox zoneName = new TextBox { Width = 200 };
        private readonly NumericUpDown min = new NumericUpDown { DecimalPlaces = 3, Minimum = -100000000, Maximum = 100000000, Width = 120 };
        private readonly NumericUpDown max = new NumericUpDown { DecimalPlaces = 3, Minimum = -100000000, Maximum = 100000000, Value = 10, Width = 120 };
        private readonly ListBox zones = new ListBox { Dock = DockStyle.Fill };
        private readonly Label status = new Label { Dock = DockStyle.Bottom, Height = 40, Text = "Draw a polygon by clicking model surfaces, then set elevations and save." };
        private Tool previousTool;
        private bool drawing;
        public ZoneCreatorDialog(Document document)
        {
            this.document = document;
            Text = "NavPro | Zone Creator"; Width = 700; Height = 500; MinimumSize = new System.Drawing.Size(600, 380);
            var top = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 130, AutoScroll = true, Padding = new Padding(8) };
            top.Controls.Add(new Label { Text = "Zone name", AutoSize = true }); top.Controls.Add(zoneName);
            top.Controls.Add(new Label { Text = "Minimum Z", AutoSize = true }); top.Controls.Add(min);
            top.Controls.Add(new Label { Text = "Maximum Z", AutoSize = true }); top.Controls.Add(max);
            var start = Button("Start drawing", StartDrawing); var undo = Button("Remove last point", Undo); var save = Button("Save zone", SaveZone); var cancel = Button("Cancel", StopDrawing); var delete = Button("Delete selected zone", DeleteZone);
            var edit = Button("Edit selected zone", EditZone);
            top.Controls.AddRange(new Control[] { start, undo, save, cancel, delete, edit,
                Button("Zoom to zone", ZoomZone), Button("Restore deleted", RestoreZone),
                Button("Export zones", ExportZones), Button("Import zones", ImportZones), Button("Clash counts", ShowCounts) });
            var visible = new CheckBox { Text = "Show zones", Checked = true, AutoSize = true };
            var selectedOnly = new CheckBox { Text = "Selected only", AutoSize = true };
            var width = new NumericUpDown { Minimum = 1, Maximum = 8, Value = 4, Width = 50 };
            top.Controls.Add(visible); top.Controls.Add(selectedOnly); top.Controls.Add(new Label { Text = "Line width", AutoSize = true }); top.Controls.Add(width);
            visible.CheckedChanged += (s,e) => { ZoneRenderPlugin.Visible = visible.Checked; Redraw(); };
            selectedOnly.CheckedChanged += (s,e) => { ZoneRenderPlugin.OnlyZone = selectedOnly.Checked ? (zones.SelectedItem as DefinedZone)?.Name ?? "" : null; Redraw(); };
            zones.SelectedIndexChanged += (s,e) => { if (selectedOnly.Checked) { ZoneRenderPlugin.OnlyZone = (zones.SelectedItem as DefinedZone)?.Name ?? ""; Redraw(); } };
            width.ValueChanged += (s,e) => { ZoneRenderPlugin.Width = (double)width.Value; Redraw(); };
            ZoneRenderPlugin.Visible = true; ZoneRenderPlugin.OnlyZone = null; ZoneRenderPlugin.Width = 4;
            top.Height = 170;
            Controls.Add(zones); Controls.Add(status); Controls.Add(top); DialogTheme.Apply(this, save);
            zones.DrawMode = DrawMode.OwnerDrawFixed;
            zones.DrawItem += (s,e) => {
                if (e.Index < 0) return;
                var zone = (DefinedZone)zones.Items[e.Index];
                e.DrawBackground();
                using (var brush = new System.Drawing.SolidBrush(System.Drawing.Color.FromArgb(255, (zone.ColorRgb >> 16) & 255, (zone.ColorRgb >> 8) & 255, zone.ColorRgb & 255)))
                    e.Graphics.FillRectangle(brush, e.Bounds.Left + 3, e.Bounds.Top + 3, 14, Math.Max(1, e.Bounds.Height - 6));
                e.Graphics.DrawString(ZoneLabel(zone), e.Font, System.Drawing.SystemBrushes.ControlText, e.Bounds.Left + 22, e.Bounds.Top);
                e.DrawFocusRectangle();
            };
            FormClosed += (s,e) => { StopDrawing(); ZoneRenderPlugin.Document = null; ZoneRenderPlugin.Zones = new System.Collections.Generic.List<DefinedZone>(); Redraw(); };
            RefreshZones();
            var render = App.Plugins.FindPlugin("ZoneRender." + NavProIdentity.DeveloperId) as RenderPluginRecord;
            if (render == null || render.LoadPlugin() == null) throw new InvalidOperationException("The zone display plugin could not be loaded.");
            ZoneRenderPlugin.Document = document; Redraw();
        }
        private Button Button(string text, Action action)
        {
            var button = new Button { Text = text, AutoSize = true };
            button.Click += (s,e) => { try { action(); } catch (Exception ex) { MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Information); } };
            return button;
        }
        private void CheckDocument()
        {
            if (App.ActiveDocument != document) throw new InvalidOperationException("The active document changed. Reopen Zone Creator.");
        }
        private void StartDrawing()
        {
            CheckDocument(); ZoneRepository.Read(document);
            if (drawing) throw new InvalidOperationException("Finish or cancel the current boundary first.");
            if (document.Tool.Value == Tool.CustomToolPlugin) throw new InvalidOperationException("Switch to a standard Navisworks navigation tool before drawing a zone.");
            var record = App.Plugins.FindPlugin("ZoneDraw." + NavProIdentity.DeveloperId) as ToolPluginRecord;
            var plugin = record == null ? null : record.LoadPlugin() as ZoneDrawPlugin;
            if (plugin == null) throw new InvalidOperationException("The zone drawing plugin could not be loaded.");
            previousTool = document.Tool.Value; ZoneDrawPlugin.Points.Clear();
            ZoneDrawPlugin.Picked = p => status.Text = ZoneDrawPlugin.Points.Count + " vertices picked. Click model surfaces; use Save zone when finished.";
            ZoneDrawPlugin.KeyAction = key => { try { if (key == 8) Undo(); else if (key == 13) SaveZone(); else StopDrawing(); } catch (Exception ex) { MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Information); } };
            try { document.Tool.SetCustomToolPlugin(plugin); drawing = true; }
            catch { ZoneDrawPlugin.Picked = null; throw; }
            status.Text = "Click model surfaces in the view to draw the boundary. The XY positions form the plan polygon.";
        }
        private void StopDrawing()
        {
            if (!drawing) return;
            ZoneDrawPlugin.Picked = null; ZoneDrawPlugin.KeyAction = null; ZoneDrawPlugin.Points.Clear(); drawing = false;
            if (App.ActiveDocument == document && document.Tool.Value == Tool.CustomToolPlugin &&
                string.Equals(document.Tool.CustomToolPluginId, "ZoneDraw." + NavProIdentity.DeveloperId, StringComparison.OrdinalIgnoreCase))
                document.Tool.Value = previousTool;
            status.Text = "Drawing ended.";
        }
        private void Undo()
        {
            if (!drawing || ZoneDrawPlugin.Points.Count == 0) return;
            ZoneDrawPlugin.Points.RemoveAt(ZoneDrawPlugin.Points.Count - 1);
            status.Text = ZoneDrawPlugin.Points.Count + " vertices picked.";
            Redraw();
        }
        private void SaveZone()
        {
            CheckDocument();
            if (!drawing || document.Tool.Value != Tool.CustomToolPlugin || !string.Equals(document.Tool.CustomToolPluginId, "ZoneDraw." + NavProIdentity.DeveloperId, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Start drawing and pick the boundary in the model first.");
            var zone = new DefinedZone { Name = zoneName.Text, MinimumZ = (double)min.Value, MaximumZ = (double)max.Value,
                Vertices = ZoneDrawPlugin.Points.Select(p => new ZoneGeometry.Point(p.X, p.Y)).ToList() };
            zone.Validate();
            var overlapping = ZoneRepository.Read(document).Zones.Where(z => z.MaximumZ >= zone.MinimumZ && zone.MaximumZ >= z.MinimumZ && ZoneGeometry.Overlaps(z.Vertices, zone.Vertices)).Select(z => z.Name).ToArray();
            if (overlapping.Length > 0 && MessageBox.Show(this, "This zone overlaps or touches: " + string.Join(", ", overlapping) + ". Clashes in multiple zones will be skipped by zone grouping. Save anyway?", "Overlapping zones", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
            ZoneRepository.Add(document, zone); StopDrawing(); RefreshZones();
            status.Text = "Zone saved locally for this document path in " + document.Units + ".";
        }
        private void RefreshZones()
        {
            zones.Items.Clear();
            var current = ZoneRepository.Read(document).Zones;
            foreach (var z in current) zones.Items.Add(z);
            ZoneRenderPlugin.Zones = current; Redraw();
        }
        private static string ZoneLabel(DefinedZone z) => z.Name + " — Z " + z.MinimumZ + " to " + z.MaximumZ + " — " + z.Vertices.Count + " vertices";
        private void DeleteZone()
        {
            CheckDocument();
            if (!(zones.SelectedItem is DefinedZone selected)) throw new InvalidOperationException("Select a zone to delete.");
            if (MessageBox.Show(this, "Delete zone '" + selected.Name + "'? This cannot be undone. Existing clash groups will remain unchanged.", "Delete zone", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
            ZoneRepository.Delete(document, selected.Name); RefreshZones(); status.Text = "Zone deleted. Re-export dashboards to refresh zone counts.";
        }
        private void EditZone()
        {
            CheckDocument();
            if (drawing) throw new InvalidOperationException("Finish or cancel the current drawing first.");
            if (!(zones.SelectedItem is DefinedZone selected)) throw new InvalidOperationException("Select a zone first.");
            using (var editor = new Form { Text = "Edit zone", Width = 560, Height = 520, StartPosition = FormStartPosition.CenterParent })
            {
                var panel = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, Padding = new Padding(12), WrapContents = false };
                var name = new TextBox { Text = selected.Name, Width = 250, MaxLength = 100 };
                var lower = new NumericUpDown { DecimalPlaces = 3, Minimum = min.Minimum, Maximum = min.Maximum, Width = 150 };
                var upper = new NumericUpDown { DecimalPlaces = 3, Minimum = max.Minimum, Maximum = max.Maximum, Width = 150 };
                if (selected.MinimumZ < (double)lower.Minimum || selected.MinimumZ > (double)lower.Maximum || selected.MaximumZ < (double)upper.Minimum || selected.MaximumZ > (double)upper.Maximum)
                    throw new InvalidOperationException("Zone elevations are outside the editor's supported range.");
                lower.Value = (decimal)selected.MinimumZ; upper.Value = (decimal)selected.MaximumZ;
                var color = new Button { Text = "Choose color", AutoSize = true };
                int rgb = selected.ColorRgb;
                color.Click += (s,e) => { using (var picker = new ColorDialog { Color = System.Drawing.Color.FromArgb(255, (rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255), FullOpen = true }) if (picker.ShowDialog(editor) == DialogResult.OK) rgb = (picker.Color.R << 16) | (picker.Color.G << 8) | picker.Color.B; };
                var apply = new Button { Text = "Apply", DialogResult = DialogResult.OK, AutoSize = true };
                panel.Controls.Add(new Label { Text = "Name", AutoSize = true }); panel.Controls.Add(name);
                var row = new FlowLayoutPanel { AutoSize = true };
                row.Controls.Add(new Label { Text = "Minimum Z", AutoSize = true }); row.Controls.Add(lower);
                row.Controls.Add(new Label { Text = "Maximum Z", AutoSize = true }); row.Controls.Add(upper);
                var vertices = new TextBox { Multiline = true, ScrollBars = ScrollBars.Vertical, Width = 480, Height = 180,
                    Text = string.Join("\r\n", selected.Vertices.Select(p => p.X.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + "," + p.Y.ToString("R", System.Globalization.CultureInfo.InvariantCulture))) };
                panel.Controls.Add(row); panel.Controls.Add(color); panel.Controls.Add(new Label { Text = "Boundary vertices: X,Y per line (document units)", AutoSize = true }); panel.Controls.Add(vertices); panel.Controls.Add(apply); editor.Controls.Add(panel); editor.AcceptButton = apply; DialogTheme.Apply(editor, apply);
                if (editor.ShowDialog(this) != DialogResult.OK) return;
                var points = new System.Collections.Generic.List<ZoneGeometry.Point>();
                foreach (string line in vertices.Lines.Where(l => !string.IsNullOrWhiteSpace(l)))
                {
                    var parts = line.Split(',');
                    if (parts.Length != 2 || !double.TryParse(parts[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double x) || !double.TryParse(parts[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double y))
                        throw new InvalidOperationException("Each vertex must contain numeric X,Y coordinates.");
                    points.Add(new ZoneGeometry.Point(x, y));
                }
                var replacement = new DefinedZone { Name = name.Text, MinimumZ = (double)lower.Value, MaximumZ = (double)upper.Value, ColorRgb = rgb, Vertices = points };
                ZoneRepository.Update(document, selected, replacement); RefreshZones(); status.Text = "Zone updated. Re-export dashboards and preview grouping again.";
            }
        }
        private DefinedZone SelectedZone()
        {
            CheckDocument();
            return zones.SelectedItem as DefinedZone ?? throw new InvalidOperationException("Select a zone first.");
        }
        private void ZoomZone()
        {
            var z = SelectedZone();
            using (var box = new BoundingBox3D(new Point3D(z.Vertices.Min(p => p.X), z.Vertices.Min(p => p.Y), z.MinimumZ), new Point3D(z.Vertices.Max(p => p.X), z.Vertices.Max(p => p.Y), z.MaximumZ)))
            using (var view = document.CurrentViewpoint.Value.CreateCopy())
            {
                view.ZoomBox(box); document.CurrentViewpoint.CopyFrom(view);
            }
        }
        private void RestoreZone() { CheckDocument(); ZoneRepository.RestoreLast(document); RefreshZones(); status.Text = "Last deleted zone restored."; }
        private void ExportZones()
        {
            CheckDocument();
            using (var dialog = new SaveFileDialog { Filter = "Zone data (*.json)|*.json", FileName = "NavPro-Zones.json" })
                if (dialog.ShowDialog(this) == DialogResult.OK) { ZoneRepository.Export(document, dialog.FileName); status.Text = "Zones exported."; }
        }
        private void ImportZones()
        {
            CheckDocument();
            using (var dialog = new OpenFileDialog { Filter = "Zone data (*.json)|*.json", CheckFileExists = true })
                if (dialog.ShowDialog(this) == DialogResult.OK)
                {
                    if (MessageBox.Show(this, "Import zones using this document's coordinates and units? Confirm that both models use the same coordinate system.", "Import zones", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
                    int count = ZoneRepository.Import(document, dialog.FileName); RefreshZones(); status.Text = count + " zones imported.";
                }
        }
        private void ShowCounts()
        {
            var selected = SelectedZone();
            using (var session = new ClashReviewSession(document))
            {
                var tests = session.ReadTests();
                if (tests.Count == 0) { MessageBox.Show(this, "No clash tests found.", Text); return; }
                var snapshot = session.ReadSnapshot(tests.Select(t => t.Id), false);
                var all = ZoneRepository.Read(document).Zones;
                var members = snapshot.Clashes.Where(c => selected.Contains(c.X, c.Y, c.Z)).ToList();
                int overlap = members.Count(c => DefinedZone.Match(all, c.X, c.Y, c.Z).Count > 1);
                MessageBox.Show(this, selected.Name + ": " + members.Count + " clash centres; " + overlap + " also match other zones. Counts reflect saved clash results.", "Zone clash counts");
            }
        }
        private void Redraw()
        {
            if (App.ActiveDocument == document && document.ActiveView != null) document.ActiveView.RequestDelayedRedraw(ViewRedrawRequests.All);
        }
    }
}
