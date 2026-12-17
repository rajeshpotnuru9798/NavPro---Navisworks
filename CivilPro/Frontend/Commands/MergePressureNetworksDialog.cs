using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using CivilPro.Models;
using CivilPro.Services;

namespace CivilPro.Commands
{
    public sealed class MergePressureNetworksDialog : Form
    {
        private readonly PressureNetworkMergeService service;
        private readonly ComboBox destination = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly CheckedListBox sources = new CheckedListBox { Dock = DockStyle.Fill, CheckOnClick = true, HorizontalScrollbar = true };
        private readonly Label stage = new Label { Dock = DockStyle.Fill, Text = "Ready — choose destination and sources" };
        private readonly Label time = new Label { Dock = DockStyle.Fill, Text = "Remaining: approximate; calculating after the first verified merge" };
        private readonly ProgressBar progress = new ProgressBar { Dock = DockStyle.Fill, Maximum = 100 };
        private readonly Button start = new Button { Text = "Start native-assisted batch", AutoSize = true };
        private readonly Button close = new Button { Text = "Close", AutoSize = true };
        private readonly Timer timer = new Timer { Interval = 500 };
        private readonly Stopwatch watch = new Stopwatch();
        private bool busy;
        private int done, total;

        public MergePressureNetworksDialog(PressureNetworkMergeService service, IList<PressureNetworkOption> networks)
        {
            this.service = service;
            Text = "CivilPro — MergePressureNetworks"; ClientSize = new Size(900, 600); MinimumSize = new Size(850, 580);
            Font = new Font("Segoe UI", 9F); StartPosition = FormStartPosition.CenterScreen; AutoScaleMode = AutoScaleMode.Dpi;
            var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, Padding = new Padding(16) };
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 88)); root.RowStyles.Add(new RowStyle(SizeType.Absolute, 64)); root.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); root.RowStyles.Add(new RowStyle(SizeType.Absolute, 130)); root.RowStyles.Add(new RowStyle(SizeType.Absolute, 42)); Controls.Add(root);
            root.Controls.Add(new Label { Dock = DockStyle.Fill, Text = "Native-assisted batch: select several SOURCE pressure networks and one DESTINATION.\nAutodesk will ask you to select that source and destination again for EACH merge.\nIncludes pipe-run networks. Completed native merges remain if you cancel or a later operation fails.\nUse a drawing copy first. The drawing is never saved automatically." }, 0, 0);
            var targetGroup = new GroupBox { Text = "Destination pressure network", Dock = DockStyle.Fill, Padding = new Padding(8) }; targetGroup.Controls.Add(destination); root.Controls.Add(targetGroup, 0, 1);
            destination.Items.AddRange(networks.Where(n => !n.ReadOnly).Cast<object>().ToArray());
            var sourceGroup = new GroupBox { Text = "Select source pressure networks (pipes / fittings / appurtenances / pipe runs)", Dock = DockStyle.Fill, Padding = new Padding(8) }; sourceGroup.Controls.Add(sources); root.Controls.Add(sourceGroup, 0, 2);
            var statusGroup = new GroupBox { Text = "Status / approximate ETA", Dock = DockStyle.Fill, Padding = new Padding(8) };
            var statusGrid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
            statusGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, 44)); statusGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, 20)); statusGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            statusGrid.Controls.Add(stage, 0, 0); statusGrid.Controls.Add(progress, 0, 1); statusGrid.Controls.Add(time, 0, 2); statusGroup.Controls.Add(statusGrid); root.Controls.Add(statusGroup, 0, 3);
            var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft }; actions.Controls.Add(close); actions.Controls.Add(start); root.Controls.Add(actions, 0, 4);
            destination.SelectedIndexChanged += (_, __) => { sources.Items.Clear(); foreach (var n in networks.Where(n => n.Id != ((PressureNetworkOption)destination.SelectedItem).Id)) sources.Items.Add(n); };
            sources.ItemCheck += (_, e) => { var n = (PressureNetworkOption)sources.Items[e.Index]; if (n.ReadOnly || n.PartCount == 0) { e.NewValue = CheckState.Unchecked; stage.Text = "Reference or empty networks cannot be selected as sources."; } };
            if (destination.Items.Count > 0) destination.SelectedIndex = 0;
            start.Click += (_, __) => StartBatch();
            close.Click += (_, __) => { if (busy) service.RequestCancel(); else Close(); };
            FormClosing += (_, e) => { if (busy) { e.Cancel = true; service.RequestCancel(); } };
            FormClosed += (_, __) => { timer.Dispose(); service.Dispose(); };
            timer.Tick += (_, __) => UpdateTime();
            service.Progress += (message, completed, count, elapsed, native) => { done = completed; total = count; stage.Text = message; progress.Style = native ? ProgressBarStyle.Marquee : ProgressBarStyle.Continuous; if (!native) progress.Value = count > 0 ? completed * 100 / count : 0; UpdateTime(); statusGroup.Refresh(); };
            service.Finished += message => { busy = false; watch.Stop(); timer.Stop(); destination.Enabled = sources.Enabled = false; start.Enabled = false; close.Text = "Close"; stage.Text = message; progress.Style = ProgressBarStyle.Continuous; progress.Value = total > 0 ? done * 100 / total : 0; time.Text = "Verified " + done + "/" + total + " merges; elapsed " + watch.Elapsed.ToString(@"hh\:mm\:ss") + ". Drawing not saved."; };
            CivilPro.Ui.DialogTheme.Apply(this, "MergePressureNetworks", "Native-assisted batch • confirm each pair • inspect completed merges", start);
        }
        private void StartBatch()
        {
            var selected = sources.CheckedItems.Cast<PressureNetworkOption>().ToList();
            if (destination.SelectedItem == null || selected.Count == 0) { stage.Text = "Choose a destination and at least one different source."; return; }
            if (MessageBox.Show(this, "Autodesk dialogs will appear for each source. Select exactly the source and destination shown in the status area.\n\nNative merges are separate undo operations, not one all-or-nothing transaction. Completed changes remain on cancellation. Continue?", "Confirm native-assisted batch", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) != DialogResult.OK) return;
            try { watch.Restart(); busy = true; destination.Enabled = sources.Enabled = start.Enabled = false; close.Text = "Cancel after current merge"; service.Start((PressureNetworkOption)destination.SelectedItem, selected); timer.Start(); }
            catch (System.Exception ex) { busy = false; watch.Stop(); timer.Stop(); destination.Enabled = sources.Enabled = start.Enabled = true; close.Text = "Close"; stage.Text = ex.Message; }
        }
        private void UpdateTime()
        {
            // Average elapsed time per verified network includes user selections.
            // It is approximate, not native entity-level progress or a guarantee.
            string remaining = done > 0 ? TimeSpan.FromSeconds(Math.Min(864000, watch.Elapsed.TotalSeconds / done * Math.Max(0, total - done))).ToString(@"hh\:mm\:ss") : "calculating";
            time.Text = "Elapsed " + watch.Elapsed.ToString(@"hh\:mm\:ss") + " | Remaining ≈ " + remaining + " | " + done + "/" + total + " verified (" + (total > 0 ? done * 100 / total : 0) + "%)";
        }
    }
}
