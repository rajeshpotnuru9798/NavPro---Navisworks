using System;
using System.Diagnostics;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.Windows;
namespace CivilPro.Services
{
    public sealed class ProgressReporter
    {
        private readonly Editor _editor; private readonly Stopwatch _watch = Stopwatch.StartNew(); private readonly Pane _pane; private readonly Action<string, int?> _callback; private DateTime _last; private int _total;
        public ProgressReporter(Editor editor, Action<string, int?> callback = null) { _editor = editor; _callback = callback; _last = DateTime.MinValue; try { _pane = new Pane { Style = PaneStyles.Normal, MinimumWidth = 280, MaximumWidth = 520, Text = "Bind XREF | Ready", ToolTipText = "CivilPro Bind XREF progress", Visible = true }; Application.StatusBar.Panes.Add(_pane); Application.StatusBar.Update(); } catch { _pane = null; } }
        public void SetWorkload(int total) { _total = Math.Max(0, total); }
        public void Report(string stage, int? percent = null, int total = 0, int done = 0)
        {
            if ((DateTime.UtcNow - _last).TotalMilliseconds < 350 && percent.HasValue) return;
            _last = DateTime.UtcNow; var text = percent.HasValue ? string.Format("{0}%", percent.Value) : "indeterminate";
            var estimate = ""; if (done > 0 && total > done) estimate = string.Format(" approx. remaining {0:g}", TimeSpan.FromTicks((_watch.Elapsed.Ticks / done) * (total - done)));
            var status = string.Format("Bind XREF | {0} | {1} | elapsed {2:g}{3}", stage, text, _watch.Elapsed, estimate);
            if (_callback != null) _callback(status, percent);
            if (_pane != null && !_pane.IsDisposed) { _pane.Text = status; _pane.ToolTipText = status; _pane.Visible = true; try { Application.StatusBar.Update(); } catch { } }
            _editor.WriteMessage("\n[CivilPro] {0}.", status);
        }
        public TimeSpan Elapsed { get { return _watch.Elapsed; } }
    }
}
