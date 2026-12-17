using System;
using System.Drawing;
using System.Windows.Forms;
namespace CivilPro.Commands
{
    internal sealed class BindProgressDialog : Form
    {
        private readonly Label status = new Label(); private readonly ProgressBar bar = new ProgressBar();
        public BindProgressDialog()
        {
            Text = "CivilPro - Bind XREF"; Width = 560; Height = 145; StartPosition = FormStartPosition.CenterParent; ControlBox = false;
            status.Dock = DockStyle.Top; status.Height = 55; Padding = new Padding(12); status.Text = "Preparing Bind XREF..."; bar.Dock = DockStyle.Bottom; bar.Height = 24; bar.Style = ProgressBarStyle.Marquee;
            Controls.Add(bar); Controls.Add(status);
            CivilPro.Ui.DialogTheme.Apply(this, "Bind XREF", "Processing references • native stages may pause UI updates");
        }
        public void UpdateStatus(string message, int? percent)
        {
            if (IsDisposed) return; status.Text = message; if (percent.HasValue) { bar.Style = ProgressBarStyle.Continuous; bar.Value = Math.Max(0, Math.Min(100, percent.Value)); } else bar.Style = ProgressBarStyle.Marquee; Refresh();
        }
    }
}
