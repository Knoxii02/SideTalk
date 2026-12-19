using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace SideTalk
{
    // Colors, fonts, menu and small windows
    static class Style
    {
        public static readonly Color Back = Color.FromArgb(36, 35, 33), Hover = Color.FromArgb(58, 56, 52), Line = Color.FromArgb(64, 62, 58);
        public static readonly Color Text = Color.FromArgb(245, 244, 240), Dim = Color.FromArgb(160, 157, 150), Accent = Color.FromArgb(217, 119, 87);
        static readonly float scale = ScreenScale();
        public static readonly Font Normal = new Font("Segoe UI", 14 * scale, GraphicsUnit.Pixel), Small = new Font("Segoe UI", 13 * scale, GraphicsUnit.Pixel);
        public static readonly Font Title = new Font("Segoe UI Semibold", 17 * scale, GraphicsUnit.Pixel), Icons = IconFont(16), BigIcons = IconFont(30);
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);

        static float ScreenScale() { using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) return g.DpiX / 96f; }
        public static int Px(int value) { return (int)Math.Round(value * scale); }

        // Icon font of Windows 11, on Windows 10 the older one
        static Font IconFont(int size)
        {
            var font = new Font("Segoe Fluent Icons", size * scale, GraphicsUnit.Pixel);
            return font.Name == "Segoe Fluent Icons" ? font : new Font("Segoe MDL2 Assets", size * scale, GraphicsUnit.Pixel);
        }

        public static void RoundCorners(IntPtr window)
        {
            int round = 2;
            DwmSetWindowAttribute(window, 33, ref round, 4);
        }

        public static System.Drawing.Drawing2D.GraphicsPath Rounded(Rectangle r, int radius)
        {
            var path = new System.Drawing.Drawing2D.GraphicsPath();
            int d = radius * 2;
            path.AddArc(r.Left, r.Top, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Top, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    // One entry: icon, text and on the right a switch, a short value or an arrow
    class MenuEntry : ToolStripMenuItem
    {
        public const int Wide = 310;
        public readonly string Glyph, Detail;
        public Func<bool> Toggle;

        public MenuEntry(string glyph, string text, string detail, Action click) : base(text)
        {
            Glyph = glyph;
            Detail = detail;
            AutoSize = false;
            Size = new Size(Style.Px(Wide), Style.Px(38));
            Margin = Padding.Empty;
            if (click != null) Click += delegate { click(); };
        }
    }

    class MenuRenderer : ToolStripRenderer
    {
        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e) { e.Graphics.Clear(Style.Back); }
        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e) { }
        protected override void OnRenderImageMargin(ToolStripRenderEventArgs e) { }
        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e) { }
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e) { }
        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e) { }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            using (var pen = new Pen(Style.Line)) e.Graphics.DrawLine(pen, Style.Px(12), e.Item.Height / 2, e.Item.Width - Style.Px(12), e.Item.Height / 2);
        }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            var entry = e.Item as MenuEntry;
            if (entry == null) return;
            Graphics g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            Color back = entry.Selected ? Style.Hover : Style.Back;
            if (entry.Selected)
                using (var path = Style.Rounded(new Rectangle(Style.Px(5), Style.Px(2), entry.Width - Style.Px(10), entry.Height - Style.Px(4)), Style.Px(6)))
                using (var brush = new SolidBrush(back)) g.FillPath(brush, path);

            const TextFormatFlags Middle = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;
            int height = entry.Height, right = entry.Width - Style.Px(16);
            TextRenderer.DrawText(g, entry.Glyph, Style.Icons, new Rectangle(Style.Px(12), 0, Style.Px(28), height), Style.Dim, back, Middle | TextFormatFlags.HorizontalCenter);
            int textRight = right;
            if (entry.Toggle != null)
            {
                DrawToggle(g, new Rectangle(right - Style.Px(34), (height - Style.Px(18)) / 2, Style.Px(34), Style.Px(18)), entry.Toggle());
                textRight = right - Style.Px(40);
            }
            else
            {
                int valueRight = right;
                if (entry.HasDropDownItems)
                {
                    TextRenderer.DrawText(g, "\uE76C", ArrowFont, new Rectangle(right - Style.Px(14), 0, Style.Px(20), height), Style.Dim, back, TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPadding);
                    valueRight = right - Style.Px(16);
                }
                if (entry.Detail != null) TextRenderer.DrawText(g, entry.Detail, Style.Small, new Rectangle(Style.Px(140), 0, valueRight - Style.Px(140), height), Style.Dim, back, Middle | TextFormatFlags.Right);
                if (entry.Detail != null) textRight = Style.Px(140);
            }
            TextRenderer.DrawText(g, entry.Text, Style.Normal, new Rectangle(Style.Px(46), 0, textRight - Style.Px(46), height), Style.Text, back, Middle);
        }

        static readonly Font ArrowFont = new Font(Style.Icons.FontFamily, Style.Px(10), GraphicsUnit.Pixel);

        static void DrawToggle(Graphics g, Rectangle r, bool on)
        {
            using (var path = Style.Rounded(new Rectangle(r.X, r.Y, r.Width - 1, r.Height - 1), r.Height / 2 - 1))
            using (var fill = new SolidBrush(on ? Style.Accent : Style.Line)) g.FillPath(fill, path);
            int knob = r.Height - Style.Px(6);
            using (var white = new SolidBrush(on ? Color.White : Style.Dim)) g.FillEllipse(white, on ? r.Right - knob - Style.Px(4) : r.X + Style.Px(3), r.Y + (r.Height - knob) / 2, knob, knob);
        }
    }

    class TrayMenu : ContextMenuStrip
    {
        bool keepOpen;

        public TrayMenu()
        {
            Prepare(this);
            // Clicking a switch keeps the menu open
            Closing += delegate(object sender, ToolStripDropDownClosingEventArgs e)
            {
                if (keepOpen && e.CloseReason == ToolStripDropDownCloseReason.ItemClicked) e.Cancel = true;
                keepOpen = false;
            };
        }

        static void Prepare(ToolStripDropDownMenu menu)
        {
            menu.Renderer = new MenuRenderer();
            menu.BackColor = Style.Back;
            menu.ShowImageMargin = menu.ShowCheckMargin = false;
            menu.Padding = new Padding(0, Style.Px(5), 0, Style.Px(5));
            menu.DropShadowEnabled = true;
            menu.MinimumSize = new Size(Style.Px(MenuEntry.Wide), 0); // otherwise the width depends on the text
            menu.HandleCreated += delegate { Style.RoundCorners(menu.Handle); };
        }

        public MenuEntry Add(string glyph, string text, string detail, Action click)
        {
            var entry = new MenuEntry(glyph, text, detail, click);
            Items.Add(entry);
            return entry;
        }

        public void AddToggle(string glyph, string text, Func<bool> state, Action click)
        {
            MenuEntry entry = Add(glyph, text, null, null);
            entry.Toggle = state;
            entry.MouseDown += delegate { keepOpen = true; };
            entry.Click += delegate { click(); Invalidate(); };
        }

        public void AddLine()
        {
            Items.Add(new ToolStripSeparator { AutoSize = false, Size = new Size(Style.Px(MenuEntry.Wide), Style.Px(9)), Margin = Padding.Empty });
        }

        public void AddChoice(MenuEntry parent, string text, bool current, Action click)
        {
            if (!parent.HasDropDownItems) Prepare((ToolStripDropDownMenu)parent.DropDown);
            parent.DropDownItems.Add(new MenuEntry(current ? "\uE73E" : "", text, null, click));
        }
    }

    // "Press a key": small window to change the hotkey
    class KeyWindow : Form
    {
        public KeyWindow()
        {
            Text = "SideTalk";
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(Style.Px(300), Style.Px(150));
            BackColor = Style.Back;
            ShowInTaskbar = false;
            TopMost = true;
            DoubleBuffered = true;
            HandleCreated += delegate { Style.RoundCorners(Handle); };
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            const TextFormatFlags Center = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter;
            TextRenderer.DrawText(e.Graphics, "\uE765", Style.BigIcons, new Rectangle(0, Style.Px(18), Width, Style.Px(44)), Style.Accent, Style.Back, Center);
            TextRenderer.DrawText(e.Graphics, "Press a key", Style.Title, new Rectangle(0, Style.Px(66), Width, Style.Px(30)), Style.Text, Style.Back, Center);
            TextRenderer.DrawText(e.Graphics, "Esc to cancel", Style.Small, new Rectangle(0, Style.Px(98), Width, Style.Px(26)), Style.Dim, Style.Back, Center);
        }
    }

    // A short message with one button that opens a page or a Windows setting
    class MessageWindow : KeyWindow
    {
        readonly string title, text;

        public MessageWindow(string title, string text, string button, string link)
        {
            this.title = title;
            this.text = text;
            ClientSize = new Size(Style.Px(380), Style.Px(250));
            var open = new Button
            {
                Text = button, Font = Style.Normal, FlatStyle = FlatStyle.Flat, BackColor = Style.Accent, ForeColor = Color.White,
                Bounds = new Rectangle(Style.Px(100), Style.Px(192), Style.Px(180), Style.Px(36)), Cursor = Cursors.Hand,
            };
            open.FlatAppearance.BorderSize = 0;
            open.Click += delegate { System.Diagnostics.Process.Start(link); Close(); };
            Controls.Add(open);
            KeyPreview = true;
            KeyDown += delegate(object sender, KeyEventArgs e) { if (e.KeyCode == Keys.Escape) Close(); };
            Click += delegate { Close(); };
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            const TextFormatFlags Center = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter;
            TextRenderer.DrawText(e.Graphics, title, Style.Title, new Rectangle(0, Style.Px(22), Width, Style.Px(30)), Style.Text, Style.Back, Center);
            TextRenderer.DrawText(e.Graphics, text, Style.Small, new Rectangle(0, Style.Px(62), Width, Style.Px(116)), Style.Dim, Style.Back, Center);
        }
    }
}
