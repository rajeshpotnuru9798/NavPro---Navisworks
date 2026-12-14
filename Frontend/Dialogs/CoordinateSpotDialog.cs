using System;
using System.Linq;
using System.Windows.Forms;
using Autodesk.Navisworks.Api;
using Autodesk.Navisworks.Api.Plugins;
using NavPro.Backend.Services;
using NavPro.Classes;
using NavPro.Frontend.Plugins;
using NavPro.Frontend.Ui;
using App = Autodesk.Navisworks.Api.Application;

namespace NavPro.Frontend.Dialogs
{
    public sealed class CoordinateSpotDialog : Form
    {
        private readonly Document document;
        private readonly ListBox list = new ListBox { Dock = DockStyle.Fill, SelectionMode = SelectionMode.MultiExtended };
        private readonly Label status = new Label { Dock = DockStyle.Bottom, Height = 40 };
        private CoordinateSpots data;
        private Tool previous;
        private bool picking;
        public CoordinateSpotDialog(Document document)
        {
            this.document = document; Text = "NavPro | Coordinates Spotter"; Width = 720; Height = 460; MinimumSize = new System.Drawing.Size(560, 340);
            data = CoordinateSpotStore.Read(document);
            list.Format += FormatSpot; list.FormattingEnabled = true;
            var controls = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 95, Padding = new Padding(8), AutoScroll = true };
            controls.Controls.Add(MakeButton("Start spotting", Start));
            controls.Controls.Add(MakeButton("Stop spotting", Stop));
            controls.Controls.Add(MakeButton("All", () => { for (int i = 0; i < list.Items.Count; i++) list.SetSelected(i, true); }));
            controls.Controls.Add(MakeButton("None", () => list.ClearSelected()));
            controls.Controls.Add(MakeButton("Remove selected", Remove));
            controls.Controls.Add(MakeButton("Export CSV", Export));
            Controls.Add(list); Controls.Add(status); Controls.Add(controls); DialogTheme.Apply(this);
            var render = App.Plugins.FindPlugin("CoordinateSpotRender." + NavProIdentity.DeveloperId) as RenderPluginRecord;
            if (render == null || render.LoadPlugin() == null) throw new InvalidOperationException("Coordinate display plugin could not be loaded.");
            CoordinateSpotRenderPlugin.Document = document; CoordinateSpotRenderPlugin.Data = data;
            FormClosed += (s,e) => { Stop(); CoordinateSpotRenderPlugin.Document = null; CoordinateSpotRenderPlugin.Data = null; Redraw(); };
            RefreshList();
        }
        private Button MakeButton(string title, Action action)
        {
            var b = new Button { Text = title, AutoSize = true };
            b.Click += (s,e) => { try { action(); } catch (Exception ex) { MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Information); } };
            return b;
        }
        private void CheckDocument() { if (App.ActiveDocument != document) throw new InvalidOperationException("The active document changed. Reopen the tool."); }
        private void Start()
        {
            CheckDocument(); if (picking) return;
            if (document.Tool.Value == Tool.CustomToolPlugin) throw new InvalidOperationException("Switch to a standard navigation tool before spotting.");
            var record = App.Plugins.FindPlugin("CoordinateSpotPick." + NavProIdentity.DeveloperId) as ToolPluginRecord;
            var plugin = record == null ? null : record.LoadPlugin() as CoordinateSpotPlugin;
            if (plugin == null) throw new InvalidOperationException("Coordinate picking plugin could not be loaded.");
            previous = document.Tool.Value;
            CoordinateSpotPlugin.Picked = point => {
                try {
                    CheckDocument();
                    var spot = new CoordinateSpot { Name = "Point " + (data.Items.Count + 1), X = point.X, Y = point.Y, Z = point.Z, ColorRgb = CoordinateSpotStore.NextColor(data.Items.Select(p => p.ColorRgb)) };
                    data.Items.Add(spot);
                    try { CoordinateSpotStore.Save(document, data); } catch { data.Items.Remove(spot); throw; }
                    RefreshList();
                } catch (Exception ex) { MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error); }
            };
            try { document.Tool.SetCustomToolPlugin(plugin); picking = true; }
            catch { CoordinateSpotPlugin.Picked = null; throw; }
            status.Text = "Click model surfaces to add points. Coordinates are in " + document.Units + ".";
        }
        private void Stop()
        {
            if (!picking) return; picking = false; CoordinateSpotPlugin.Picked = null;
            if (App.ActiveDocument == document && document.Tool.Value == Tool.CustomToolPlugin && string.Equals(document.Tool.CustomToolPluginId, "CoordinateSpotPick." + NavProIdentity.DeveloperId, StringComparison.OrdinalIgnoreCase)) document.Tool.Value = previous;
            status.Text = data.Items.Count + " saved points in " + document.Units + "."; Redraw();
        }
        private void Remove()
        {
            CheckDocument(); var selected = list.SelectedItems.Cast<CoordinateSpot>().ToList();
            if (selected.Count == 0) throw new InvalidOperationException("Select one or more points first.");
            if (MessageBox.Show(this, "Remove " + selected.Count + " selected coordinate points?", Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
            var original = data.Items.ToList(); foreach (var point in selected) data.Items.Remove(point);
            try { CoordinateSpotStore.Save(document, data); } catch { data.Items.Clear(); data.Items.AddRange(original); throw; }
            RefreshList();
        }
        private void Export()
        {
            CheckDocument();
            using (var save = new SaveFileDialog { Filter = "CSV files (*.csv)|*.csv", FileName = "Coordinates.csv" })
                if (save.ShowDialog(this) == DialogResult.OK)
                    NavPro.Backend.Core.ReviewCsv.Write(save.FileName, new[] { new[] { "Name", "X", "Y", "Z", "Units" } }.Concat(data.Items.Select(p => new[] { p.Name, p.X.ToString("R", System.Globalization.CultureInfo.InvariantCulture), p.Y.ToString("R", System.Globalization.CultureInfo.InvariantCulture), p.Z.ToString("R", System.Globalization.CultureInfo.InvariantCulture), data.Units })));
        }
        private void RefreshList()
        {
            list.Items.Clear(); foreach (var item in data.Items) list.Items.Add(item);
            status.Text = data.Items.Count + " saved points. Units: " + document.Units + "."; Redraw();
        }
        private void FormatSpot(object sender, ListControlConvertEventArgs e)
        {
            var p = e.ListItem as CoordinateSpot;
            if (p != null) e.Value = string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0}   X {1:0.00}   Y {2:0.00}   Z {3:0.00}", p.Name, p.X, p.Y, p.Z);
        }
        private void Redraw() { if (App.ActiveDocument == document && document.ActiveView != null) document.ActiveView.RequestDelayedRedraw(ViewRedrawRequests.All); }
    }
}
