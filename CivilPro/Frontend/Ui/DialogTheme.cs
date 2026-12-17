using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows.Forms;

namespace CivilPro.Ui
{
    /// <summary>Shared CivilPro shell; deliberately independent of Autodesk APIs.</summary>
    public static class DialogTheme
    {
        // Match NavPro's current purple/magenta palette. See Docs/Jacobs-Branding.md.
        public static readonly Color Canvas = Color.FromArgb(250, 247, 250);
        public static readonly Color Ink = Color.FromArgb(51, 43, 55);
        public static readonly Color Brand = Color.FromArgb(165, 0, 164); // #A500A4
        public static readonly Color BrandDeep = Color.FromArgb(124, 0, 123); // #7C007B
        public static readonly Color Accent = Brand;
        public static readonly Color Highlight = Color.FromArgb(211, 112, 207);
        public static readonly Color Neutral = Color.FromArgb(235, 231, 235);
        public static readonly Color Selection = Color.FromArgb(244, 221, 243);
        public static readonly string FontFamilyName = ResolveFontFamily();
        private static string ResolveFontFamily()
        {
            using(var fonts=new System.Drawing.Text.InstalledFontCollection())
            {
                var names=fonts.Families.Select(f=>f.Name).ToArray();
                return names.FirstOrDefault(n=>string.Equals(n,"Jacobs Chronos",StringComparison.OrdinalIgnoreCase))
                    ?? names.FirstOrDefault(n=>string.Equals(n,"Arial",StringComparison.OrdinalIgnoreCase)) ?? SystemFonts.MessageBoxFont.FontFamily.Name;
            }
        }
        public static Font CreateFont(float size,FontStyle style=FontStyle.Regular)=>new Font(FontFamilyName,size,style);
        private static readonly ConditionalWeakTable<Form, object> themed = new ConditionalWeakTable<Form, object>();
        public static void ApplyPalette(Control content,params Button[] primaryActions)
        {
            content.BackColor=Canvas;content.ForeColor=Ink;Style(content);
            foreach(var button in primaryActions){button.BackColor=Brand;button.ForeColor=Color.White;button.FlatAppearance.BorderColor=Brand;button.FlatAppearance.MouseOverBackColor=BrandDeep;button.FlatAppearance.MouseDownBackColor=BrandDeep;}
        }
        public static void Apply(Form form, string title, string subtitle, params Button[] primaryActions)
        {
            if (themed.TryGetValue(form, out _)) return;
            themed.Add(form, new object());
            form.SuspendLayout();
            try
            {
                // Reserve new space instead of stealing it from existing status,
                // settings and action rows. Keep all original event/keyboard wiring.
                int headerHeight = 84;
                var original = form.Controls.Cast<Control>().ToArray();
                var body = new Panel { Dock = DockStyle.Fill, BackColor = Canvas, Name = "CivilProBody" };
                foreach (var control in original) body.Controls.Add(control);
                var shell = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Margin = Padding.Empty, Padding = Padding.Empty, BackColor = Canvas, Name = "CivilProShell" };
                shell.RowStyles.Add(new RowStyle(SizeType.Absolute, headerHeight)); shell.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
                var header=new ProductHeader(title, subtitle) { Dock = DockStyle.Fill, Margin = Padding.Empty };
                var pin=new CheckBox{Name="CivilProPin",Text="Pin window",Appearance=Appearance.Button,AutoSize=false,Size=new Size(120,28),Anchor=AnchorStyles.Top|AnchorStyles.Right,TextAlign=ContentAlignment.MiddleCenter,FlatStyle=FlatStyle.Flat,BackColor=Brand,ForeColor=Color.White,Font=CreateFont(9F),Checked=form.TopMost,AccessibleDescription="Keep this floating window on top. Does not change modal drawing interaction."};
                pin.FlatAppearance.BorderColor=Color.White;pin.FlatAppearance.MouseOverBackColor=BrandDeep;pin.FlatAppearance.MouseDownBackColor=BrandDeep;header.Controls.Add(pin);
                header.Resize+=(_,__)=>pin.Location=new Point(Math.Max(0,header.Width-pin.Width-18),12);
                pin.CheckedChanged+=(_,__)=>{form.TopMost=pin.Checked;pin.Text=pin.Checked?"Pinned — unpin":"Pin window";};
                shell.Controls.Add(header, 0, 0);
                shell.Controls.Add(body, 0, 1); body.Margin = Padding.Empty;
                form.Controls.Add(shell); form.BackColor = Canvas; form.ForeColor = Ink;
                form.ClientSize = new Size(form.ClientSize.Width, form.ClientSize.Height + headerHeight);
                if (!form.MinimumSize.IsEmpty) form.MinimumSize = new Size(form.MinimumSize.Width, form.MinimumSize.Height + headerHeight);
                Style(body);
                foreach (var button in primaryActions.Where(b => b != null))
                {
                    button.BackColor = Accent; button.ForeColor = Color.White; button.FlatAppearance.BorderColor = Accent;
                    button.FlatAppearance.MouseOverBackColor = BrandDeep;
                    button.FlatAppearance.MouseDownBackColor = BrandDeep;
                    button.Font = new Font(button.Font, FontStyle.Bold);
                    Action refresh=()=>{button.BackColor=button.Enabled?Accent:Neutral;button.ForeColor=button.Enabled?Color.White:Ink;button.FlatAppearance.BorderColor=button.Enabled?Accent:Color.FromArgb(165,165,165);};
                    button.EnabledChanged+=(_,__)=>refresh();refresh();
                }
            }
            finally { form.ResumeLayout(true); }
        }
        private static void Style(Control control)
        {
            if(control.Font.FontFamily.Name!=FontFamilyName)control.Font=CreateFont(control.Font.SizeInPoints,control.Font.Style);
            control.ForeColor = Ink;
            if (control is Button button)
            {
                button.UseVisualStyleBackColor = false; button.FlatStyle = FlatStyle.Flat;
                button.FlatAppearance.BorderSize = 1; button.FlatAppearance.BorderColor = Color.FromArgb(165, 165, 165);
                button.BackColor = Color.White; button.FlatAppearance.MouseOverBackColor = Selection;
                button.FlatAppearance.MouseDownBackColor = Neutral;
                // Respect compact fixed-height cells (e.g. PDF page-setup rows).
                if (button.Dock == DockStyle.None && (button.Parent == null || button.Parent.ClientSize.Height >= 36)) button.Height = Math.Max(30, button.Height);
                button.Cursor = Cursors.Hand;
            }
            else if (control is TextBox textbox) { textbox.BackColor = textbox.ReadOnly ? Neutral : Color.White; if (textbox.BorderStyle != BorderStyle.None) textbox.BorderStyle = BorderStyle.FixedSingle; }
            else if (control is ListBox list) { list.BackColor = Color.White; list.BorderStyle = BorderStyle.FixedSingle; }
            else if (control is TreeView tree) { tree.BackColor = Color.White; tree.BorderStyle = BorderStyle.FixedSingle; tree.HideSelection = false; tree.LineColor = Color.FromArgb(142, 159, 179); }
            else if (control is ComboBox combo) { combo.BackColor = Color.White; }
            else if (control is GroupBox group) { group.BackColor = Color.White; group.ForeColor = Brand; }
            else if (control is DataGridView grid)
            {
                grid.EnableHeadersVisualStyles=false;grid.BackgroundColor=Color.White;grid.GridColor=Neutral;
                grid.ColumnHeadersDefaultCellStyle.BackColor=Brand;grid.ColumnHeadersDefaultCellStyle.ForeColor=Color.White;
                grid.ColumnHeadersDefaultCellStyle.Font=CreateFont(grid.Font.SizeInPoints,FontStyle.Bold);
                grid.DefaultCellStyle.Font=grid.Font;grid.DefaultCellStyle.ForeColor=Ink;
                grid.DefaultCellStyle.SelectionBackColor=Selection;grid.DefaultCellStyle.SelectionForeColor=Ink;
            }
            else if (control is TabControl tabs)
            {
                tabs.DrawMode = TabDrawMode.OwnerDrawFixed; tabs.Padding = new Point(12, 6);
                tabs.DrawItem += (_, e) =>
                {
                    bool selected = e.Index == tabs.SelectedIndex;
                    using (var brush = new SolidBrush(selected ? Accent : Neutral)) e.Graphics.FillRectangle(brush, e.Bounds);
                    TextRenderer.DrawText(e.Graphics, tabs.TabPages[e.Index].Text, tabs.Font, e.Bounds, selected ? Color.White : Ink, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
                };
            }
            else if (control is TabPage page) { page.UseVisualStyleBackColor = false; page.BackColor = Canvas; }
            else if (control is Panel || control is Label || control is CheckBox || control is RadioButton || control is PictureBox) control.BackColor = Color.Transparent;
            // These changes are visual only: checked state, validation, enabled
            // state, Accept/Cancel buttons and service callbacks stay untouched.
            foreach (Control child in control.Controls) Style(child);
        }
        private sealed class ProductHeader : Control
        {
            private readonly string title, subtitle;
            private readonly Font titleFont = CreateFont(17F, FontStyle.Bold);
            private readonly Font smallFont = CreateFont(8.5F);
            public ProductHeader(string title, string subtitle)
            {
                this.title = title; this.subtitle = subtitle; Name = "CivilProHeader"; AccessibleName = title + ". " + subtitle;
                AccessibleRole = AccessibleRole.StaticText; TabStop = false;
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            }
            protected override void OnPaint(PaintEventArgs e)
            {
                using (var fill = new SolidBrush(Brand)) e.Graphics.FillRectangle(fill, ClientRectangle);
                using (var accent = new SolidBrush(Highlight)) e.Graphics.FillRectangle(accent, 0, 0, 5, Height);
#if AUTOCAD_HOST
                TextRenderer.DrawText(e.Graphics, "CIVILPRO  /  AUTOCAD WORKFLOWS", smallFont, new Rectangle(20, 8, Width-40, 16), Color.White, TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
#else
                TextRenderer.DrawText(e.Graphics, "CIVILPRO  /  CIVIL 3D WORKFLOWS", smallFont, new Rectangle(20, 8, Width-40, 16), Color.White, TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
#endif
                TextRenderer.DrawText(e.Graphics, title, titleFont, new Rectangle(18, 26, Math.Max(0,Width-175), 32), Color.White, TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
                TextRenderer.DrawText(e.Graphics, subtitle, smallFont, new Rectangle(20, 62, Width-40, 18), Color.White, TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
                base.OnPaint(e);
            }
            protected override void Dispose(bool disposing) { if (disposing) { titleFont.Dispose(); smallFont.Dispose(); } base.Dispose(disposing); }
        }
    }
}
