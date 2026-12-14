using System;
using System.Linq;
using System.Windows.Forms;
using Autodesk.Navisworks.Api;
using NavPro.Backend.Core;
using NavPro.Backend.Models;
using NavPro.Backend.Services;
using NavPro.Frontend.Ui;

namespace NavPro.Frontend.Dialogs
{
    public sealed class ClashDecisionAssistantDialog : ReviewToolForm
    {
        private readonly ComboBox mode = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 190 };
        private readonly NumericUpDown radius = new NumericUpDown { Minimum = 0.001M, Maximum = 1000000, DecimalPlaces = 3, Value = 5, Width = 85 };
        private readonly TextBox match = new TextBox { Width = 120 }, owner = new TextBox { Width = 120 };
        private ReviewSnapshot snapshot;
        public ClashDecisionAssistantDialog(Document document) : this(new ClashReviewSession(document)) { }
        internal ClashDecisionAssistantDialog(ClashReviewSession session) : base("Clash Decision Assistant", session)
        {
            mode.Items.AddRange(new object[] { "Distance clusters (3D)", "Shared element A", "Shared element B", "Model pair" }); mode.SelectedIndex = 0;
            Option("Group by", mode); Option("Radius (document units)", radius); Option("Rule: test name contains", match); Option("Suggest discipline", owner);
            Help.Text = "Proposals are read-only. A rule suggests an owner when the test name contains the supplied text; verify all suggestions. Distance clusters may span more than the radius. No design resolution is simulated.";
            AddButton(Actions, "Load and propose", () => Guard(Load)); AddButton(Actions, "Show first clash", () => Guard(Show)); AddButton(Actions, "Export agenda CSV", () => Guard(ExportGrid));
            Column("Test", 190); Column("Proposed topic / grouping reason", 310); Column("Clashes", 75); Column("Suggested discipline", 160); Column("Possible duplicate pairs", 150); Column("Decision / next action", 250, true); Column("Status", 110, true);
            FinishLayout();
        }
        protected override void InvalidateWork(string message) { snapshot = null; Results.Rows.Clear(); base.InvalidateWork(message); }
        private void Load()
        {
            snapshot = Session.ReadSnapshot(SelectedTestIds); Results.Rows.Clear();
            var selectedMode = mode.SelectedIndex == 0 ? ClashGroupingMode.DistanceCluster : mode.SelectedIndex == 1 ? ClashGroupingMode.SharedElementA : mode.SelectedIndex == 2 ? ClashGroupingMode.SharedElementB : ClashGroupingMode.ModelPair;
            var plan = SmartGroupingPlanner.Build(snapshot, selectedMode, null, (double)radius.Value, "Decision", false);
            foreach (var group in plan.Groups)
            {
                var members = snapshot.Clashes.Where(c => c.TestId == group.TestId && group.ResultIds.Contains(c.Id)).ToList();
                var duplicates = members.Where(c => !string.IsNullOrEmpty(c.KeyA) && !string.IsNullOrEmpty(c.KeyB)).GroupBy(c => string.CompareOrdinal(c.KeyA, c.KeyB) <= 0 ? c.KeyA + "|" + c.KeyB : c.KeyB + "|" + c.KeyA).Sum(g => Math.Max(0, g.Count() - 1));
                string suggested = !string.IsNullOrWhiteSpace(match.Text) && group.TestName.IndexOf(match.Text.Trim(), StringComparison.OrdinalIgnoreCase) >= 0 ? owner.Text.Trim() : "Not suggested";
                int i = Results.Rows.Add(group.TestName, group.Name, members.Count, suggested, duplicates + " (same item pair; review)", "", "Unresolved"); Results.Rows[i].Tag = group;
            }
            Status.Text = plan.Groups.Count + " proposed topics; " + plan.GroupedResults + " clashes grouped for review; " + plan.Skipped + " not proposed. Decision text stays in this window or exported CSV.";
        }
        private void Show()
        {
            if (snapshot == null || !(Results.CurrentRow?.Tag is ReviewGroup group)) throw new InvalidOperationException("Select a proposed topic first.");
            Session.Validate(snapshot); Session.ShowClash(snapshot.Clashes.First(c => c.TestId == group.TestId && c.Id == group.ResultIds[0]));
        }
    }
}
