using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Autodesk.AutoCAD.ApplicationServices;
using CivilPro.Models;
using CivilPro.Services;

namespace CivilPro.Commands
{
    public sealed class MergeAlignmentsDialog : Form
    {
        private readonly AlignmentMergeService service;
        private readonly Document document;
        private readonly ComboBox destination = new ComboBox { Name = "Destination", Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList, DropDownWidth = 780 };
        private readonly CheckedListBox sources = new CheckedListBox { Name = "Sources", Dock = DockStyle.Fill, CheckOnClick = true, HorizontalScrollbar = true };
        private readonly Label stage = new Label { Name = "Stage", Dock = DockStyle.Fill, Text = "Ready — choose destination and sources", AutoEllipsis = true };
        private readonly Label time = new Label { Name = "TimeEstimate", Dock = DockStyle.Fill, Text = "Elapsed 00:00:00 | Remaining ≈ calculating after the first geometry piece" };
        private readonly ProgressBar progress = new ProgressBar { Name = "Progress", Dock = DockStyle.Fill, Maximum = 100 };
        private readonly Button start = new Button { Text = "Merge", Width = 120 };
        private readonly Button close = new Button { Text = "Close", Width = 100 };
        private bool busy;

        public MergeAlignmentsDialog(AlignmentMergeService service, Document document, IList<AlignmentOption> alignments)
        {
            this.service = service; this.document = document;
            Text = "CivilPro — MergeAlignments"; ClientSize = new Size(900, 620); MinimumSize = new Size(880, 620);
            StartPosition = FormStartPosition.CenterParent; Font = new Font("Segoe UI", 9F);
            var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, Padding = new Padding(16) };
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 110)); root.RowStyles.Add(new RowStyle(SizeType.Absolute, 65)); root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 125)); root.RowStyles.Add(new RowStyle(SizeType.Absolute, 42)); Controls.Add(root);
            root.Controls.Add(new Label { Dock = DockStyle.Fill, Text = "Join horizontal geometry to the END of an existing destination. Sources are kept.\nLines, circular curves and supported spirals are copied as fixed geometry; source groups/constraints are not transferred.\nSources are automatically ordered/reversed by endpoints. Gaps, branches and duplicate geometry are rejected.\nProfiles, corridors, labels, station equations and design data are NOT merged. Destination dependents may update.\nEndpoint tolerance: 0.000001 drawing units; no snapping or bridge lines. Cancellation is available before starting only." }, 0, 0);
            var destinationGroup = new GroupBox { Text = "Destination (independent siteless alignment; existing geometry/settings retained)", Dock = DockStyle.Fill, Padding = new Padding(10, 8, 10, 10) };
            destinationGroup.Controls.Add(destination); root.Controls.Add(destinationGroup, 0, 1);
            var sourceGroup = new GroupBox { Text = "Select source alignments — originals and their associated data will be retained", Dock = DockStyle.Fill, Padding = new Padding(10) };
            sourceGroup.Controls.Add(sources); root.Controls.Add(sourceGroup, 0, 2);
            var statusGroup = new GroupBox { Text = "Progress / approximate time estimate", Dock = DockStyle.Fill, Padding = new Padding(10) };
            var grid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 30)); grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 20)); grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            grid.Controls.Add(stage, 0, 0); grid.Controls.Add(progress, 0, 1); grid.Controls.Add(time, 0, 2); statusGroup.Controls.Add(grid); root.Controls.Add(statusGroup, 0, 3);
            var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft }; actions.Controls.Add(close); actions.Controls.Add(start); root.Controls.Add(actions, 0, 4);
            AcceptButton = start; CancelButton = close;
            destination.Items.AddRange(alignments.Where(a => !a.ReadOnly && a.DestinationRestriction == null).Cast<object>().ToArray());
            destination.SelectedIndexChanged += (_, __) => { sources.Items.Clear(); foreach (var alignment in alignments.Where(a => a.Id != ((AlignmentOption)destination.SelectedItem).Id)) sources.Items.Add(alignment); };
            sources.ItemCheck += (_, e) => { var alignment = (AlignmentOption)sources.Items[e.Index]; if (alignment.ReadOnly || alignment.Entities == 0) { e.NewValue = CheckState.Unchecked; stage.Text = "Reference and empty source alignments cannot be selected."; } };
            if (destination.Items.Count > 0) destination.SelectedIndex = 0; else { start.Enabled = false; stage.Text = "No independent siteless destination available."; }
            close.Click += (_, __) => Close(); FormClosing += (_, e) => { if (busy) e.Cancel = true; };
            start.Click += (_, __) =>
            {
                var selected = sources.CheckedItems.Cast<AlignmentOption>().ToList();
                if (destination.SelectedItem == null || selected.Count == 0) { stage.Text = "Choose a destination and at least one different source."; return; }
                if (MessageBox.Show(this, "Append " + selected.Count + " source alignment(s) to the destination END?\n\nOnly connected horizontal geometry will be copied, as fixed entities. Source alignments are KEPT. Profiles, corridors, labels, station equations, speeds and superelevation/cant are not combined. Destination dependents may update.\n\nAll additions commit together; a failure aborts the transaction. Native calls cannot safely be cancelled. No automatic save. Test on a drawing copy and inspect the result before saving.", "Confirm alignment geometry merge", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) != DialogResult.OK) return;
                busy = true; destination.Enabled = sources.Enabled = start.Enabled = close.Enabled = false; var watch = Stopwatch.StartNew();
                try
                {
                    var result = service.Merge(document, ((AlignmentOption)destination.SelectedItem).Id, selected.Select(a => a.Id).ToList(), (message, done, total, elapsed, native) =>
                    {
                        stage.Text = message; progress.Style = native ? ProgressBarStyle.Marquee : ProgressBarStyle.Continuous;
                        int percent = total > 0 ? (int)((long)done * 100 / total) : 0; if (!native) progress.Value = percent;
                        // Percent counts completed geometry additions, not hidden
                        // work inside Autodesk Update/Commit. ETA is an elapsed
                        // average, not a promised duration; refresh at safe boundaries.
                        string remaining = done > 0 && done < total ? "≈ " + TimeSpan.FromSeconds(Math.Min(864000, elapsed.TotalSeconds / done * (total - done))).ToString(@"hh\:mm\:ss") : done == 0 ? "calculating" : "final verification/commit — unknown";
                        time.Text = "Elapsed " + elapsed.ToString(@"hh\:mm\:ss") + " | Remaining " + remaining + "\n" + done + "/" + total + " geometry pieces added (" + percent + "%). Native work can pause updates.";
                        statusGroup.Refresh();
                    });
                    progress.Style = ProgressBarStyle.Continuous; progress.Value = 100;
                    stage.Text = "Completed — " + result.SourcesMerged + " sources merged; originals kept. Drawing updated, not saved.";
                    time.Text = result.SegmentsAdded + " geometry pieces; " + result.SourcesReversed + " reversed copies. Elapsed " + result.Elapsed.ToString(@"hh\:mm\:ss") + ".\nReview profiles, corridors and other dependent objects before saving.";
                }
                catch (System.Exception ex) { progress.Style = ProgressBarStyle.Continuous; progress.Value = 0; stage.Text = "Merge failed — no merge transaction committed."; time.Text = ex.Message + " | Elapsed " + watch.Elapsed.ToString(@"hh\:mm\:ss"); try { document.Editor.WriteMessage("\n[CivilPro] MergeAlignments failed: {0}\n", ex.Message); } catch { } }
                finally { busy = false; close.Enabled = true; }
            };
            CivilPro.Ui.DialogTheme.Apply(this, "MergeAlignments", "Connected horizontal geometry • sources retained • verified transaction", start);
        }
    }
}
