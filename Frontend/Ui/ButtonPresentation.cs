using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.CompilerServices;
using System.Windows.Forms;

namespace NavPro.Frontend.Ui
{
    /// <summary>Draw themed buttons once, rather than drawing the native face and painting over it.</summary>
    public class ActionButton : Button
    {
        internal ButtonPresentation.State Presentation { get; set; }
        public ActionButton()
        { SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true); }
        protected override void OnPaint(PaintEventArgs e)
        {
            if (Presentation != null && Presentation.OwnsPainting) Presentation.Draw(e);
            else base.OnPaint(e);
        }
    }

    /// <summary>Presentation only: native Button still owns Click, validation, mnemonics and DialogResult.</summary>
    internal static class ButtonPresentation
    {
        private static readonly ConditionalWeakTable<Button, State> states = new ConditionalWeakTable<Button, State>();
        private static readonly Font symbols = new Font("Segoe MDL2 Assets", 10F, FontStyle.Regular);
        internal static State Attach(Button button, bool primary = false)
        {
            var state = states.GetValue(button, b => new State(b));
            state.Primary = primary;
            return state;
        }

        internal sealed class State
        {
            private readonly Button button;
            private Timer timer; // Created on first interaction; never enabled while idle.
            private readonly Stopwatch elapsed = new Stopwatch();
            private bool hovered, pressed, layoutDirty = true;
            private double from, to, amount;
            private string glyph;
            private bool showGlyph;
            private Rectangle textBounds, iconBounds;
            private Bitmap cachedFace;
            private Color cachedBackground, cachedForeground, cachedBorder;
            internal bool Primary { get; set; }
            internal bool IsAnimating => timer != null && timer.Enabled;
            internal bool OwnsPainting => button.Image == null && button.BackgroundImage == null && button.TextAlign == ContentAlignment.MiddleCenter;
            private bool MotionAllowed => SystemInformation.IsMenuAnimationEnabled && !SystemInformation.HighContrast && !SystemInformation.TerminalServerSession;

            internal State(Button button)
            {
                this.button = button;
                if (button.AutoSize) button.Padding = new Padding(10, 3, 10, 3);
                if (button is ActionButton action) action.Presentation = this;
                else button.Paint += (_, e) => Draw(e);
                button.MouseEnter += (_, __) => { hovered = true; Transition(0.65); };
                button.MouseLeave += (_, __) => { hovered = pressed = false; Transition(0); };
                button.MouseDown += (_, e) => { if (e.Button == MouseButtons.Left) { pressed = true; Transition(1); } };
                button.MouseUp += (_, __) => { pressed = false; Transition(hovered ? 0.65 : 0); };
                button.KeyDown += (_, e) => { if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) { pressed = true; Transition(1); } };
                button.KeyUp += (_, e) => { if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) { pressed = false; Transition(hovered ? 0.65 : 0); } };
                button.LostFocus += (_, __) => { pressed = false; Transition(hovered ? 0.65 : 0); };
                button.MouseCaptureChanged += (_, __) => { if (!button.Capture && pressed) { pressed = false; Transition(hovered ? 0.65 : 0); } };
                button.EnabledChanged += (_, __) => { if (!button.Enabled) Reset(); button.Invalidate(); };
                button.VisibleChanged += (_, __) => { if (!button.Visible) Reset(); };
                button.TextChanged += (_, __) => InvalidateLayout();
                button.FontChanged += (_, __) => InvalidateLayout();
                button.SizeChanged += (_, __) => InvalidateLayout();
                button.RightToLeftChanged += (_, __) => InvalidateLayout();
                button.Disposed += (_, __) => { timer?.Stop(); timer?.Dispose(); timer = null; cachedFace?.Dispose(); cachedFace = null; };
            }

            private void InvalidateLayout()
            { layoutDirty = true; cachedFace?.Dispose(); cachedFace = null; }

            private void Reset()
            { timer?.Stop(); elapsed.Reset(); hovered = pressed = false; amount = from = to = 0; }

            private void Transition(double target)
            {
                if (!button.Enabled || button.IsDisposed) return;
                // No delays, worker threads, message pumping or native calls. A blocked host
                // simply skips animation frames; the operation always takes priority.
                from = amount; to = target;
                if (!MotionAllowed || !button.Visible || Math.Abs(to - from) < 0.01)
                { amount = to; timer?.Stop(); button.Invalidate(); return; }
                if (timer == null) { timer = new Timer { Interval = 20 }; timer.Tick += Tick; }
                elapsed.Restart(); timer.Start(); button.Invalidate();
            }

            private void Tick(object sender, EventArgs e)
            {
                if (button.IsDisposed || !button.Visible || !button.Enabled || !MotionAllowed) { amount = to; timer.Stop(); }
                else
                {
                    double progress = Math.Min(1, elapsed.Elapsed.TotalMilliseconds / 140.0);
                    amount = from + (to - from) * (1 - Math.Pow(1 - progress, 3));
                    if (progress >= 1) timer.Stop();
                }
                if (!button.IsDisposed) button.Invalidate();
            }

            private void Layout(Graphics graphics)
            {
                textBounds = Rectangle.Inflate(button.ClientRectangle, -3, -2);
                glyph = Glyph(button.Text);
                int textWidth = TextRenderer.MeasureText(graphics, button.Text, button.Font, Size.Empty, TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Width;
                // Existing fixed-width layouts keep their geometry. Omit an icon rather
                // than crowd, truncate or unexpectedly resize its action label.
                showGlyph = button.Image == null && glyph != null && button.TextAlign == ContentAlignment.MiddleCenter && textWidth + 34 < button.ClientSize.Width;
                if (showGlyph)
                {
                    int left = Math.Max(5, (button.ClientSize.Width - textWidth - 24) / 2);
                    iconBounds = new Rectangle(left, 0, 18, button.ClientSize.Height);
                    textBounds = new Rectangle(left + 22, 0, button.ClientSize.Width - left - 26, button.ClientSize.Height);
                }
                layoutDirty = false;
            }

            internal void Draw(PaintEventArgs e)
            {
                // Preserve explicitly configured native image/alignment combinations.
                if (button.Image != null || button.BackgroundImage != null || button.TextAlign != ContentAlignment.MiddleCenter) return;
                if (layoutDirty) Layout(e.Graphics);
                bool highContrast = SystemInformation.HighContrast;
                Color foreground = !button.Enabled ? (highContrast ? SystemColors.GrayText : Color.FromArgb(130, 121, 134)) : (highContrast ? SystemColors.ControlText : Primary ? Color.White : DialogTheme.Ink);
                Color idle = highContrast ? SystemColors.Control : !button.Enabled ? DialogTheme.Neutral : Primary ? DialogTheme.Brand : Color.White;
                Color active = highContrast ? SystemColors.Control : Primary ? DialogTheme.BrandDeep : Color.FromArgb(241, 218, 242);
                Color background = button.Enabled ? Blend(idle, active, amount) : idle;
                Color border = highContrast ? SystemColors.ControlText : Primary && button.Enabled ? DialogTheme.Brand : amount > 0.1 && button.Enabled ? DialogTheme.Brand : Color.FromArgb(192, 182, 198);
                // Cache only the stationary face. Transition frames draw directly and
                // never allocate bitmaps. Focus remains live and outside the cache.
                if (!IsAnimating && !pressed && button.Width > 0 && button.Height > 0)
                {
                    if (cachedFace == null || cachedBackground != background || cachedForeground != foreground || cachedBorder != border || Math.Abs(cachedFace.HorizontalResolution - e.Graphics.DpiX) > 0.1f)
                    {
                        // GDI TextRenderer does not preserve an ARGB bitmap's alpha.
                        // An opaque RGB face prevents hollow/doubled glyphs on compositing.
                        cachedFace?.Dispose(); cachedFace = new Bitmap(button.Width,button.Height,System.Drawing.Imaging.PixelFormat.Format24bppRgb);
                        cachedFace.SetResolution(e.Graphics.DpiX,e.Graphics.DpiY);
                        cachedBackground=background;cachedForeground=foreground;cachedBorder=border;
                        using(var graphics=Graphics.FromImage(cachedFace)) DrawFace(graphics,background,foreground,border);
                    }
                    e.Graphics.DrawImageUnscaled(cachedFace,0,0);
                }
                else DrawFace(e.Graphics,background,foreground,border);
                if (button.Focused) ControlPaint.DrawFocusRectangle(e.Graphics, Rectangle.Inflate(button.ClientRectangle, -3, -3), foreground, background);
            }

            private void DrawFace(Graphics graphics,Color background,Color foreground,Color border)
            {
                using (var brush = new SolidBrush(background)) graphics.FillRectangle(brush, button.ClientRectangle);
                using (var pen = new Pen(border)) graphics.DrawRectangle(pen, 0, 0, Math.Max(0, button.Width - 1), Math.Max(0, button.Height - 1));
                var bounds = textBounds;
                if (pressed && MotionAllowed) bounds.Offset(0, 1); // Paint offset only; never triggers layout.
                var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding;
                flags |= showGlyph ? TextFormatFlags.Left : TextFormatFlags.HorizontalCenter;
                if (!button.UseMnemonic) flags |= TextFormatFlags.NoPrefix;
                if (button.RightToLeft == RightToLeft.Yes) flags |= TextFormatFlags.RightToLeft;
                if (showGlyph) TextRenderer.DrawText(graphics, glyph, symbols, iconBounds, foreground, background, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                TextRenderer.DrawText(graphics, button.Text, button.Font, bounds, foreground, background, flags);
            }

            private static Color Blend(Color a, Color b, double value) => Color.FromArgb((int)(a.R + (b.R - a.R) * value), (int)(a.G + (b.G - a.G) * value), (int)(a.B + (b.B - a.B) * value));
            private static string Glyph(string text)
            {
                string value = (text ?? "").Replace("&", "").Trim().ToLowerInvariant();
                if (value.StartsWith("export")) return "\uE896";
                if (value.StartsWith("import")) return "\uE898";
                if (value.StartsWith("refresh") || value.StartsWith("reload")) return "\uE72C";
                if (value.StartsWith("preview") || value.StartsWith("find") || value.StartsWith("show") || value.StartsWith("view")) return "\uE721";
                if (value.StartsWith("load") || value.StartsWith("open")) return "\uE838";
                if (value.StartsWith("save")) return "\uE74E";
                if (value.StartsWith("copy")) return "\uE8C8";
                if (value.StartsWith("apply") || value.StartsWith("create") || value.StartsWith("update")) return "\uE73E";
                if (value.StartsWith("run") || value.StartsWith("re-run") || value.StartsWith("generate") || value.StartsWith("check vertical")) return "\uE768";
                if (value.StartsWith("cancel") || value == "close") return "\uE711";
                return null;
            }
        }
    }
}
