using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;

namespace SideTalk
{
    // The app icon: a microphone that talks to one side only. Drawn in code, so it is sharp in every size.
    static class Logo
    {
        public static readonly Color Dark = Color.FromArgb(36, 35, 33), Orange = Color.FromArgb(217, 119, 87), White = Color.FromArgb(245, 244, 240);

        public static Bitmap Draw(int size, Color microphone, Color waves)
        {
            var bitmap = new Bitmap(size, size, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bitmap))
            using (var background = new SolidBrush(Dark))
            using (var fill = new SolidBrush(microphone))
            using (var stand = new Pen(microphone, 7) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            using (var wave = new Pen(waves, 7) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            using (var tile = new GraphicsPath())
            using (var capsule = new GraphicsPath())
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.ScaleTransform(size / 100f, size / 100f);
                AddRounded(tile, new RectangleF(2, 2, 96, 96), 22);
                g.FillPath(background, tile);

                // Small sizes show the microphone alone, centered and larger
                bool small = size < 40;
                if (small) { g.TranslateTransform(-11, -8); g.ScaleTransform(1.22f, 1.16f); stand.Width = 8; }
                else g.TranslateTransform(-5, 0);
                float x = small ? 50 : 40;
                AddRounded(capsule, new RectangleF(x - 12, 18, 24, 40), 12);
                g.FillPath(fill, capsule);
                g.DrawArc(stand, x - 22, 26, 44, 44, 15, 150);
                g.DrawLine(stand, x, 70, x, 80);
                g.DrawLine(stand, x - 11, 81, x + 11, 81);
                if (small) return bitmap;
                g.DrawArc(wave, 45, 23, 30, 30, -42, 84);
                g.DrawArc(wave, 38, 11, 54, 54, -42, 84);
            }
            return bitmap;
        }

        static void AddRounded(GraphicsPath path, RectangleF r, float radius)
        {
            float d = radius * 2;
            path.AddArc(r.Left, r.Top, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Top, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
        }

        public static Icon TrayIcon(Color microphone)
        {
            using (Bitmap bitmap = Draw(32, microphone, microphone)) return Icon.FromHandle(bitmap.GetHicon());
        }

        // Writes the .ico file that build.cmd puts into the exe
        public static void SaveIcon(string path)
        {
            int[] sizes = { 16, 20, 24, 32, 40, 48, 64, 128, 256 };
            var images = new List<byte[]>();
            foreach (int size in sizes)
                using (Bitmap bitmap = Draw(size, White, Orange))
                using (var memory = new MemoryStream())
                {
                    bitmap.Save(memory, System.Drawing.Imaging.ImageFormat.Png);
                    images.Add(memory.ToArray());
                }
            using (var writer = new BinaryWriter(File.Create(path)))
            {
                writer.Write((short)0);
                writer.Write((short)1);
                writer.Write((short)sizes.Length);
                int offset = 6 + 16 * sizes.Length;
                for (int i = 0; i < sizes.Length; i++)
                {
                    writer.Write((byte)(sizes[i] % 256)); // 0 means 256
                    writer.Write((byte)(sizes[i] % 256));
                    writer.Write((short)0);
                    writer.Write((short)1);
                    writer.Write((short)32);
                    writer.Write(images[i].Length);
                    writer.Write(offset);
                    offset += images[i].Length;
                }
                foreach (byte[] image in images) writer.Write(image);
            }
        }
    }
}
