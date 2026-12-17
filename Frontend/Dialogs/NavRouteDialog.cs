using System;
using System.Collections.Generic;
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
    internal sealed class NavRouteDialog : Form
    {
        private readonly Document document;
        private readonly NavRouteService service;
        private readonly DataGridView points = new DataGridView { Dock = DockStyle.Fill, AllowUserToAddRows = false, RowHeadersVisible = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, SelectionMode = DataGridViewSelectionMode.FullRowSelect };
        private readonly NumericUpDown offset = new NumericUpDown { DecimalPlaces = 3, Minimum = -10000, Maximum = 10000, Value = 2, Width = 90 }, speed = new NumericUpDown { DecimalPlaces = 2, Minimum = 0.01M, Maximum = 10000, Value = 3, Width = 90 };
        private readonly Label status = new Label { Dock = DockStyle.Fill, AutoSize = true, Text = "Select a road surface in the model and load it." };
        private readonly Timer timer = new Timer { Interval = 40 };
        private readonly System.Diagnostics.Stopwatch clock = new System.Diagnostics.Stopwatch();
        private List<ModelItem> surface = new List<ModelItem>(); private List<CoverPoint> route; private Tool previous; private bool picking; private double travelled; private bool modelChanged;
        public NavRouteDialog(Document document)
        {
            this.document = document; service = new NavRouteService(document); Name = "NavRoute"; Text = "NavPro | NavRoute"; Width = 1000; Height = 650; MinimumSize = new System.Drawing.Size(720, 480); StartPosition = FormStartPosition.CenterParent;
            var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, Padding = new Padding(10) }; root.RowStyles.Add(new RowStyle(SizeType.AutoSize)); root.RowStyles.Add(new RowStyle(SizeType.AutoSize)); root.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); root.RowStyles.Add(new RowStyle(SizeType.AutoSize)); root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.Controls.Add(new Label { Text = "NavRoute — surface walkthrough", AutoSize = true, Font = new System.Drawing.Font(Font.FontFamily, 16, System.Drawing.FontStyle.Bold) }, 0, 0);
            var bar = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill }; var load = Button("Load selected surface", LoadSurface); var pick = Button("Start picking", StartPicking); var stop = Button("Stop picking", StopPicking); var remove = Button("Remove point", Remove); var generate = Button("Generate route", Generate); var play = Button("Play", Play); var pause = Button("Pause", Pause);
            foreach (var b in new[] { load, pick, stop, Button("All", () => points.SelectAll()), Button("None", () => points.ClearSelection()), remove, Button("Save points XML", SavePoints), Button("Load points XML", LoadPoints) }) bar.Controls.Add(b); bar.Controls.Add(new Label { Text = "Height above surface", AutoSize = true, Padding = new Padding(3, 8, 0, 0) }); bar.Controls.Add(offset); bar.Controls.Add(new Label { Text = "Speed / sec", AutoSize = true, Padding = new Padding(3, 8, 0, 0) }); bar.Controls.Add(speed); foreach (var b in new[] { generate, play, pause }) bar.Controls.Add(b); root.Controls.Add(bar, 0, 1);
            points.Columns.Add("X", "X"); points.Columns.Add("Y", "Y"); points.Columns.Add("Z", "Picked Z"); root.Controls.Add(points, 0, 2); root.Controls.Add(new Label { Text = "Pick points on the model; coordinates and speed use document units. Edit X/Y to adjust. Generated elevations follow the selected surface mesh.", AutoSize = true }, 0, 3); root.Controls.Add(status, 0, 4); Controls.Add(root);
            points.CellValueChanged += (s, e) => InvalidateRoute(); offset.ValueChanged += (s, e) => InvalidateRoute(); document.Models.CollectionChanged += ModelChanged; document.Models.ModelTransformChanged += ModelChanged; document.Models.ModelItemPropertiesChanged += ModelChanged; document.UnitsChanged += ModelChanged; timer.Tick += (s, e) => { try { Step(); } catch (Exception ex) { Pause(); status.Text = ex.Message; } }; FormClosed += (s, e) => { Pause(); StopPicking(); timer.Dispose(); document.Models.CollectionChanged -= ModelChanged; document.Models.ModelTransformChanged -= ModelChanged; document.Models.ModelItemPropertiesChanged -= ModelChanged; document.UnitsChanged -= ModelChanged; }; DialogTheme.Apply(this, generate);
        }
        private Button Button(string label, Action action) { var b = new Button { Text = label, AutoSize = true }; b.Click += (s, e) => { try { action(); } catch (Exception ex) { MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); } }; return b; }
        private void InvalidateRoute() { Pause(); route = null; }
        private void ModelChanged(object sender, EventArgs e) { modelChanged = true; }
        private void LoadSurface() { service.Guard(); surface = document.CurrentSelection.SelectedItems.ToList(); if (surface.Count == 0) throw new InvalidOperationException("Select a road or grading surface in the model first."); modelChanged = false; InvalidateRoute(); status.Text = surface.Count + " surface selections loaded. Start picking route points."; }
        private void StartPicking()
        {
            service.Guard(); if (picking) return; if (document.Tool.Value == Tool.CustomToolPlugin) throw new InvalidOperationException("Switch to a standard navigation tool first.");
            var record = App.Plugins.FindPlugin("CoordinateSpotPick." + NavProIdentity.DeveloperId) as ToolPluginRecord; var plugin = record?.LoadPlugin() as CoordinateSpotPlugin; if (plugin == null) throw new InvalidOperationException("Point picking is unavailable.");
            previous = document.Tool.Value; CoordinateSpotPlugin.Picked = p => { if (App.ActiveDocument == document) { points.Rows.Add(p.X, p.Y, p.Z); InvalidateRoute(); } }; try { document.Tool.SetCustomToolPlugin(plugin); picking = true; } catch { CoordinateSpotPlugin.Picked = null; throw; } status.Text = "Click along the road in the model; stop picking when finished.";
        }
        private void StopPicking() { if (!picking) return; picking = false; CoordinateSpotPlugin.Picked = null; if (App.ActiveDocument == document && document.Tool.Value == Tool.CustomToolPlugin && document.Tool.CustomToolPluginId == "CoordinateSpotPick." + NavProIdentity.DeveloperId) document.Tool.Value = previous; }
        private void Remove() { foreach (DataGridViewRow row in points.SelectedRows) points.Rows.Remove(row); InvalidateRoute(); }
        private List<CoverPoint> CurrentPoints()
        { points.EndEdit(); return points.Rows.Cast<DataGridViewRow>().Select(r => new CoverPoint(Convert.ToDouble(r.Cells[0].Value), Convert.ToDouble(r.Cells[1].Value), Convert.ToDouble(r.Cells[2].Value))).ToList(); }
        private void SavePoints()
        {
            service.Guard(); var data = new NavRouteFile { Units = document.Units.ToString(), Offset = (double)offset.Value, Speed = (double)speed.Value }; data.Points.AddRange(CurrentPoints());
            using (var dialog = new SaveFileDialog { Filter = "NavRoute XML (*.xml)|*.xml", FileName = "NavRoute.xml", AddExtension = true, DefaultExt = "xml" }) if (dialog.ShowDialog(this) == DialogResult.OK) { NavRouteXml.Write(dialog.FileName, data); status.Text = data.Points.Count + " points saved. The selected surface is not stored."; }
        }
        private void LoadPoints()
        {
            service.Guard(); using (var dialog = new OpenFileDialog { Filter = "NavRoute XML (*.xml)|*.xml", CheckFileExists = true })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return; var data = NavRouteXml.Read(dialog.FileName);
                if (!string.Equals(data.Units, document.Units.ToString(), StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("Route units (" + data.Units + ") differ from the document units (" + document.Units + "). Use a matching-unit document; coordinates were not changed.");
                if (data.Offset < (double)offset.Minimum || data.Offset > (double)offset.Maximum || data.Speed < (double)speed.Minimum || data.Speed > (double)speed.Maximum) throw new InvalidOperationException("Saved offset or speed is outside the supported range.");
                if (points.Rows.Count > 0 && MessageBox.Show(this, "Replace the current picked points with the points in this file?", Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                StopPicking(); InvalidateRoute(); surface.Clear(); points.Rows.Clear(); foreach (var point in data.Points) points.Rows.Add(point.X, point.Y, point.Z); offset.Value = (decimal)data.Offset; speed.Value = (decimal)data.Speed;
                status.Text = data.Points.Count + " points loaded. Load the appropriate surface and generate the route before playback; verify coordinates and model alignment.";
            }
        }
        private void Generate() { StopPicking(); if (modelChanged) throw new InvalidOperationException("Model or units changed. Reload the surface and review the route points."); var list = points.Rows.Cast<DataGridViewRow>().Select(r => new Point3D(Convert.ToDouble(r.Cells[0].Value), Convert.ToDouble(r.Cells[1].Value), Convert.ToDouble(r.Cells[2].Value))).ToList(); route = service.Generate(list, surface, (double)offset.Value); if (modelChanged) { route = null; throw new InvalidOperationException("Model changed during route generation. Reload the surface."); } travelled = 0; status.Text = route.Count + " surface vertices generated. Press Play to review; geometry is model tessellation."; }
        private void Play() { if (route == null || route.Count < 2) throw new InvalidOperationException("Generate a valid route first."); if (travelled >= Length()) travelled = 0; clock.Restart(); timer.Start(); }
        private void Pause() { timer.Stop(); clock.Stop(); }
        private double Length() { double n = 0; for (int i = 1; i < route.Count; i++) n += Distance(route[i - 1], route[i]); return n; }
        private static double Distance(CoverPoint a, CoverPoint b) { double x = b.X - a.X, y = b.Y - a.Y, z = b.Z - a.Z; return Math.Sqrt(x * x + y * y + z * z); }
        private void Step() { service.Guard(); if (modelChanged) { route = null; throw new InvalidOperationException("Model or units changed. Reload the surface and generate the route again."); } travelled += clock.Elapsed.TotalSeconds * (double)speed.Value; clock.Restart(); double remaining = travelled; for (int i = 1; i < route.Count; i++) { var a = route[i - 1]; var b = route[i]; double d = Distance(a, b); if (d <= 1e-10) continue; if (remaining <= d) { double t = remaining / d; service.Move(new CoverPoint(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t, a.Z + (b.Z - a.Z) * t), b); status.Text = "Walkthrough: " + travelled.ToString("F2") + " / " + Length().ToString("F2") + " " + document.Units; return; } remaining -= d; } Pause(); status.Text = "Walkthrough complete. Press Play to replay."; }
    }
}
