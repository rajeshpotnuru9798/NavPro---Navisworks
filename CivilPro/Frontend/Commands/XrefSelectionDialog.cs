using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using CivilPro.Models;
namespace CivilPro.Commands
{
    internal sealed class XrefSelectionDialog : Form
    {
        private readonly CheckedListBox list = new CheckedListBox();
        private readonly TextBox search = new TextBox();
        private readonly ComboBox typeFilter = new ComboBox();
        private readonly ComboBox layerMode = new ComboBox { Name = "LayerVisibilityMode", Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList, DropDownWidth = 220 };
        private readonly Label layerScope = new Label { AutoSize = false, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(6,0,0,0) };
        public XrefLayerMode LayerMode => (XrefLayerMode)layerMode.SelectedIndex;
        private readonly Label progressStatus = new Label { Name = "BindProgressStatus" };
        private readonly ProgressBar progressBar = new ProgressBar();
        private readonly IList<XrefCandidate> candidates;
        private bool busy;
        public event System.Action<IList<XrefCandidate>> BindRequested;
        public IList<XrefCandidate> Selected { get { return list.CheckedItems.Cast<XrefCandidate>().ToList(); } }
        public XrefSelectionDialog(IList<XrefCandidate> candidates)
        {
            this.candidates = candidates; Text = "CivilPro — Bind XREF"; Width = 1050; Height = 520; MinimumSize = new Size(1000, 500); StartPosition = FormStartPosition.CenterParent; Font = new Font("Segoe UI", 9F);
            var top = new TableLayoutPanel { Dock = DockStyle.Top, Height = 70, ColumnCount = 3, RowCount = 2 };
            top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,60));top.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,185));top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,40));
            top.RowStyles.Add(new RowStyle(SizeType.Absolute,35));top.RowStyles.Add(new RowStyle(SizeType.Absolute,25));
            var filters = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1 };
            filters.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,55));filters.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));filters.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,120));
            search.Dock=DockStyle.Fill;
            typeFilter.Dock=DockStyle.Fill; typeFilter.DropDownStyle = ComboBoxStyle.DropDownList; typeFilter.Items.AddRange(new object[] { "All types", "Attached", "Overlay" }); typeFilter.SelectedIndex = 0;
            filters.Controls.Add(new Label { Text = "Filter:", AutoSize = false, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(4, 0, 0, 0) },0,0); filters.Controls.Add(search,1,0); filters.Controls.Add(typeFilter,2,0);
            layerMode.Items.AddRange(new object[]{"Keep Layers Intact","Reset all layers"});layerMode.SelectedIndex=0;
            layerMode.SelectedIndexChanged+=(_,__)=>UpdateLayerScope();UpdateLayerScope();
            var hints=new ToolTip();hints.SetToolTip(layerMode,"Selected XREF layers only. Keep: source drawing on/off and frozen states. Reset: turn on and thaw. Colours, linetypes, locks and viewport overrides are not reset.");
            FormClosed+=(_,__)=>hints.Dispose();
            progressStatus.Text = "Ready - select XREFs to bind"; progressStatus.Dock = DockStyle.Fill; progressStatus.TextAlign = ContentAlignment.MiddleLeft; progressStatus.Padding = new Padding(6, 0, 0, 0); progressStatus.AutoEllipsis = true;
            progressBar.Dock = DockStyle.Fill; progressBar.Style = ProgressBarStyle.Marquee; progressBar.Visible = false;
            top.Controls.Add(filters,0,0);top.Controls.Add(layerMode,1,0);top.Controls.Add(progressStatus,2,0);top.Controls.Add(layerScope,0,1);top.SetColumnSpan(layerScope,2);top.Controls.Add(progressBar,2,1);
            search.TextChanged += (s, e) => RefreshList(); typeFilter.SelectedIndexChanged += (s, e) => RefreshList();
            list.Dock = DockStyle.Fill; list.CheckOnClick = true; list.Font = new Font("Segoe UI", 9F);
            var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 45, FlowDirection = FlowDirection.RightToLeft };
            var ok = new Button { Text = "Bind Selected", Width = 110 };
            ok.Click += (s, e) =>
            {
                if (busy) return;
                if (Selected.Count == 0) { MessageBox.Show(this, "Select at least one XREF.", "Bind XREF"); return; }
                var selected = Selected; busy = true; list.Enabled = search.Enabled = typeFilter.Enabled = layerMode.Enabled = false;
                foreach (Control action in buttons.Controls) action.Enabled = false;
                try { SetBusy("Binding selected XREFs — native calls cannot safely be cancelled", null); BindRequested?.Invoke(selected); }
                finally { busy = false; if (!IsDisposed) { list.Enabled = search.Enabled = typeFilter.Enabled = layerMode.Enabled = true; foreach (Control action in buttons.Controls) action.Enabled = true; } }
            };
            var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, Width = 90 };
            var all = new Button { Text = "Select All", Width = 90 }; all.Click += (s, e) => { for (var i = 0; i < list.Items.Count; i++) list.SetItemChecked(i, true); };
            var none = new Button { Text = "Clear All", Width = 90 }; none.Click += (s, e) => { for (var i = 0; i < list.Items.Count; i++) list.SetItemChecked(i, false); };
            buttons.Controls.Add(ok); buttons.Controls.Add(cancel); buttons.Controls.Add(all); buttons.Controls.Add(none); Controls.Add(list); Controls.Add(top); Controls.Add(buttons); AcceptButton = ok; CancelButton = cancel; RefreshList();
            FormClosing += (_, e) => { if (busy && DialogResult != DialogResult.OK) e.Cancel = true; };
            CivilPro.Ui.DialogTheme.Apply(this, "Bind XREF", "Attached and overlay drawings • true Bind • original DWG files retained", ok);
        }
        public void SetBusy(string message, int? percent) { progressStatus.Text = message; progressBar.Visible = true; if (percent.HasValue) { progressBar.Style = ProgressBarStyle.Continuous; progressBar.Value = Math.Max(0, Math.Min(100, percent.Value)); } else progressBar.Style = ProgressBarStyle.Marquee; Refresh(); }
        public void Complete() { DialogResult = DialogResult.OK; Close(); }
        private void UpdateLayerScope() { layerScope.Text = LayerMode == XrefLayerMode.KeepLayersIntact ? "Selected XREF layers: retain source drawing on/off and frozen states" : "Selected XREF layers: turn on and thaw; host layers stay unchanged"; }
        private void RefreshList()
        {
            var query = (search.Text ?? string.Empty).Trim(); var type = typeFilter.SelectedItem as string; list.Items.Clear();
            foreach (var item in candidates.Where(x => (type == "All types" || x.Type == type) && (query.Length == 0 || x.Name.IndexOf(query, System.StringComparison.OrdinalIgnoreCase) >= 0 || x.Path.IndexOf(query, System.StringComparison.OrdinalIgnoreCase) >= 0))) list.Items.Add(item, true);
        }
    }
}
