using System;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Autodesk.AutoCAD.Runtime;
using CivilPro.Models;
using CivilPro.Services;
using CadApplication = Autodesk.AutoCAD.ApplicationServices.Application;

namespace CivilPro.Commands
{
    public sealed class MergePipeNetworksCommand
    {
        [CommandMethod("CIVILPRO_MERGEPIPENETWORKS", CommandFlags.Modal)]
        public void MergeNetworks()
        {
            var document = CadApplication.DocumentManager.MdiActiveDocument;
            if (document == null) return;
            try
            {
                var service = new PipeNetworkMergeService();
                var networks = service.Inspect(document);
                if (networks.Count(n => !n.ReadOnly) < 2) { document.Editor.WriteMessage("\n[CivilPro] At least two editable gravity pipe networks are required. Pressure networks are not supported.\n"); return; }
                using (var dialog = new Form { Text = "CivilPro — MergePipeNetworks", ClientSize = new Size(760, 520), MinimumSize = new Size(760, 520), StartPosition = FormStartPosition.CenterParent, Font = new Font("Segoe UI", 9F) })
                {
                    var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, Padding = new Padding(16) };
                    root.RowStyles.Add(new RowStyle(SizeType.Absolute, 50)); root.RowStyles.Add(new RowStyle(SizeType.Absolute, 70));
                    root.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); root.RowStyles.Add(new RowStyle(SizeType.Absolute, 120)); root.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
                    dialog.Controls.Add(root);
                    root.Controls.Add(new Label { Dock = DockStyle.Fill, Text = "Merge gravity pipe networks into one existing destination.\nAfter verified transfer, the selected source networks are deleted." }, 0, 0);
                    var target = new ComboBox { Dock = DockStyle.Bottom, DropDownStyle = ComboBoxStyle.DropDownList };
                    target.Items.AddRange(networks.Where(n => !n.ReadOnly).Cast<object>().ToArray());
                    var targetGroup = new GroupBox { Text = "Destination network (retains its settings)", Dock = DockStyle.Fill }; targetGroup.Controls.Add(target); root.Controls.Add(targetGroup, 0, 1);
                    var sources = new CheckedListBox { Dock = DockStyle.Fill, CheckOnClick = true };
                    var sourceGroup = new GroupBox { Text = "Select source networks to merge", Dock = DockStyle.Fill }; sourceGroup.Controls.Add(sources); root.Controls.Add(sourceGroup, 0, 2);
                    var status = new Label { Dock = DockStyle.Top, Height = 36, Text = "Ready — choose destination and sources" };
                    var estimate = new Label { Dock = DockStyle.Bottom, Height = 28, Text = "Remaining: approximate, available after the first network is processed" };
                    var bar = new ProgressBar { Dock = DockStyle.Fill, Maximum = 100 };
                    var progressGroup = new GroupBox { Text = "Progress / approximate time estimate", Dock = DockStyle.Fill };
                    var statusGrid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
                    statusGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, 34)); statusGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, 20)); statusGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
                    status.Dock = estimate.Dock = DockStyle.Fill;
                    statusGrid.Controls.Add(status, 0, 0); statusGrid.Controls.Add(bar, 0, 1); statusGrid.Controls.Add(estimate, 0, 2);
                    progressGroup.Controls.Add(statusGrid); root.Controls.Add(progressGroup, 0, 3);
                    var merge = new Button { Text = "Merge", Width = 120 }; var cancel = new Button { Text = "Close", Width = 100 };
                    var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft }; actions.Controls.Add(cancel); actions.Controls.Add(merge); root.Controls.Add(actions, 0, 4);
                    bool busy = false;
                    target.SelectedIndexChanged += (_, __) => { sources.Items.Clear(); foreach (var n in networks.Where(n => n.Id != ((PipeNetworkOption)target.SelectedItem).Id)) sources.Items.Add(n); };
                    sources.ItemCheck += (_, e) => { if (((PipeNetworkOption)sources.Items[e.Index]).ReadOnly) { e.NewValue = CheckState.Unchecked; status.Text = "Read-only reference networks cannot be merged."; } };
                    target.SelectedIndex = 0;
                    cancel.Click += (_, __) => dialog.Close();
                    dialog.FormClosing += (_, e) => { if (busy) e.Cancel = true; };
                    merge.Click += (_, __) =>
                    {
                        var selected = sources.CheckedItems.Cast<PipeNetworkOption>().ToList();
                        if (selected.Count == 0) { status.Text = "Select at least one source network."; return; }
                        if (MessageBox.Show(dialog, "Move all pipes and structures from " + selected.Count + " source network(s) into the destination, then DELETE those source networks after verifying they are empty?\n\nThe destination and transferred parts are retained. Network-only source annotations may be removed. Transfers and deletions commit together; a failure aborts the transaction.\n\nCancellation is not safe during the native merge. The drawing will not be saved automatically.", "Confirm merge and source deletion", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) != DialogResult.OK) return;
                        busy = true; target.Enabled = sources.Enabled = merge.Enabled = cancel.Enabled = false;
                        var watch = Stopwatch.StartNew();
                        try
                        {
                            service.Merge(document, ((PipeNetworkOption)target.SelectedItem).Id, selected.Select(n => n.Id).ToList(), (stage, done, total, elapsed) =>
                            {
                                status.Text = stage; bar.Style = stage.EndsWith("— native operation", StringComparison.Ordinal) ? ProgressBarStyle.Marquee : ProgressBarStyle.Continuous;
                                if (bar.Style == ProgressBarStyle.Continuous) bar.Value = done * 100 / Math.Max(1, total);
                                string remaining = done > 0 ? TimeSpan.FromSeconds(Math.Min(864000, elapsed.TotalSeconds / done * (total - done))).ToString(@"hh\:mm\:ss") : "calculating";
                                estimate.Text = "Elapsed " + elapsed.ToString(@"hh\:mm\:ss") + " | Remaining ≈ " + remaining + " | " + done + "/" + total + " parts";
                                progressGroup.Refresh();
                            });
                            bar.Style = ProgressBarStyle.Continuous; bar.Value = 100;
                            status.Text = "Completed — " + selected.Count + " source networks merged and deleted; drawing updated, not saved.";
                            estimate.Text = "Total elapsed: " + watch.Elapsed.ToString(@"hh\:mm\:ss");
                        }
                        catch (System.Exception ex) { bar.Style = ProgressBarStyle.Continuous; bar.Value = 0; status.Text = "Merge failed — no merge transaction committed."; estimate.Text = ex.Message; document.Editor.WriteMessage("\n[CivilPro] Merge failed: {0}\n", ex.Message); }
                        finally { busy = false; cancel.Enabled = true; }
                    };
                    CivilPro.Ui.DialogTheme.Apply(dialog, "MergePipeNetworks", "Gravity networks • verified part transfer • merged source networks deleted", merge);
                    CadApplication.ShowModalDialog(dialog);
                }
            }
            catch (System.Exception ex) { document.Editor.WriteMessage("\n[CivilPro] MergePipeNetworks: {0}\n", ex.Message); }
        }
    }
}
