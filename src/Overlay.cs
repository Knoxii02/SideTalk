using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace SideTalk
{
    // The "Claude is listening" sign in the bottom right corner
    class Overlay : Form
    {
        [StructLayout(LayoutKind.Sequential)] struct XY { public int X, Y; public XY(int x, int y) { X = x; Y = y; } }
        [StructLayout(LayoutKind.Sequential, Pack = 1)] struct Blend { public byte Op, Flags, Alpha, Format; }
        [DllImport("user32.dll", SetLastError = true)] static extern bool UpdateLayeredWindow(IntPtr window, IntPtr screenDc, ref XY position, ref XY size, IntPtr sourceDc, ref XY source, int colorKey, ref Blend blend, int flags);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr window);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr window, IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr handle);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr handle);

        readonly Bitmap image;
        readonly int margin;

        public Overlay()
        {
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            float scale;
            using (Graphics screen = Graphics.FromHwnd(IntPtr.Zero)) scale = screen.DpiX / 96f;
            image = Draw(scale);
            margin = (int)(20 * scale);
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams p = base.CreateParams;
                // Transparent, lets clicks through, always on top, not in the taskbar, never takes the focus
                p.ExStyle |= 0x80000 | 0x20 | 0x8 | 0x80 | 0x8000000;
                return p;
            }
        }

        public void SetVisible(bool visible, Rectangle area)
        {
            if (!visible) { Hide(); return; }
            Place(area);
            if (!Visible) Show();
            SetWindowPos(Handle, (IntPtr)(-1), 0, 0, 0, 0, 0x1 | 0x2 | 0x10); // above other windows, without focus
        }

        void Place(Rectangle area)
        {
            var position = new XY(area.Right - image.Width - margin, area.Bottom - image.Height - margin);
            var size = new XY(image.Width, image.Height);
            var source = new XY(0, 0);
            var blend = new Blend { Alpha = 255, Format = 1 };
            IntPtr screenDc = GetDC(IntPtr.Zero), dc = CreateCompatibleDC(screenDc), bitmap = image.GetHbitmap(Color.FromArgb(0)), old = SelectObject(dc, bitmap);
            UpdateLayeredWindow(Handle, screenDc, ref position, ref size, dc, ref source, 0, ref blend, 2);
            SelectObject(dc, old);
            DeleteObject(bitmap);
            DeleteDC(dc);
            ReleaseDC(IntPtr.Zero, screenDc);
        }

        public static Bitmap Draw(float scale)
        {
            const int Width = 218, Height = 52;
            var bitmap = new Bitmap((int)(Width * scale), (int)(Height * scale), System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bitmap))
            using (var pill = new System.Drawing.Drawing2D.GraphicsPath())
            using (var background = new SolidBrush(Color.FromArgb(235, 32, 31, 30)))
            using (var ray = new Pen(Color.FromArgb(217, 119, 87), 3.2f))
            using (var white = new SolidBrush(Color.White))
            using (var font = new Font("Segoe UI Semibold", 15, GraphicsUnit.Pixel))
            using (var middle = new StringFormat { LineAlignment = StringAlignment.Center })
            {
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
                g.ScaleTransform(scale, scale);
                pill.AddArc(0, 0, Height - 1, Height - 1, 90, 180);
                pill.AddArc(Width - Height, 0, Height - 1, Height - 1, 270, 180);
                pill.CloseFigure();
                g.FillPath(background, pill);
                ray.StartCap = ray.EndCap = System.Drawing.Drawing2D.LineCap.Round;
                const int Rays = 11;
                for (int i = 0; i < Rays; i++)
                {
                    double angle = 2 * Math.PI * i / Rays - Math.PI / 2;
                    float x = (float)Math.Cos(angle), y = (float)Math.Sin(angle), length = i % 2 == 0 ? 14 : 12;
                    g.DrawLine(ray, 30 + 3 * x, 26 + 3 * y, 30 + length * x, 26 + length * y);
                }
                g.DrawString("Claude is listening", font, white, new RectangleF(54, 0, Width - 54, Height - 1), middle);
            }
            return bitmap;
        }
    }

    // One sign per screen, also when screens are added or removed
    class Overlays
    {
        readonly List<Overlay> signs = new List<Overlay>();
        public bool Visible { get; private set; }

        public void SetVisible(bool visible)
        {
            Visible = visible;
            Screen[] screens = Screen.AllScreens;
            while (visible && signs.Count < screens.Length) signs.Add(new Overlay());
            for (int i = 0; i < signs.Count; i++) signs[i].SetVisible(visible && i < screens.Length, i < screens.Length ? screens[i].WorkingArea : Rectangle.Empty);
        }

        [StructLayout(LayoutKind.Sequential)] struct Edges { public int Left, Top, Right, Bottom; }
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr window, out Edges edges);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr window);

        // Self test: how many screens really show a sign in the bottom right corner?
        public int CountScreens()
        {
            int count = 0;
            foreach (Screen screen in Screen.AllScreens)
            {
                foreach (Overlay sign in signs)
                {
                    Edges e;
                    if (!IsWindowVisible(sign.Handle) || !GetWindowRect(sign.Handle, out e)) continue;
                    Rectangle area = screen.WorkingArea, corner = new Rectangle(area.Left + area.Width / 2, area.Top + area.Height / 2, area.Width / 2, area.Height / 2);
                    if (corner.Contains(Rectangle.FromLTRB(e.Left, e.Top, e.Right, e.Bottom))) { count++; break; }
                }
            }
            return count;
        }
    }
}
