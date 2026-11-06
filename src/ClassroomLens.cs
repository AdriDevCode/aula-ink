using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace gInk
{
    /// <summary>
    /// Aula Ink magnifier: a round lens next to the pointer that shows the area under it enlarged.
    /// It is a per-pixel-alpha layered window that never takes the focus and lets every click pass,
    /// so it works over PowerPoint (Cursor) and while drawing. It replaces ppInk's ZoomForm, whose
    /// picture boxes were laid out wrongly at high DPI (a white square with a strip of image).
    /// </summary>
    internal sealed class ClassroomLens : Form
    {
        private readonly Timer clock = new Timer { Interval = 15 };
        private Bitmap source;
        private Bitmap frame;
        private Point lastPointer = new Point(int.MinValue, int.MinValue);
        private int idleTicks;

        /// <summary>Magnification (×1.5 … ×6).</summary>
        internal float Zoom { get; private set; } = 2.5f;

        /// <summary>Lens diameter in logical pixels.</summary>
        internal int Diameter = 300;

        internal ClassroomLens()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            clock.Tick += (sender, args) => Step(false);
        }

        protected override bool ShowWithoutActivation => true;

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                // LAYERED | TRANSPARENT (clicks pass) | NOACTIVATE | TOOLWINDOW | TOPMOST
                cp.ExStyle |= 0x00080000 | 0x00000020 | 0x08000000 | 0x00000080 | 0x00000008;
                return cp;
            }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x0021) // WM_MOUSEACTIVATE
            {
                m.Result = (IntPtr)3; // MA_NOACTIVATE
                return;
            }
            if (m.Msg == 0x0084) // WM_NCHITTEST: let the mouse through
            {
                m.Result = (IntPtr)(-1); // HTTRANSPARENT
                return;
            }
            base.WndProc(ref m);
        }

        internal bool Active => Visible && clock.Enabled;

        internal void Start()
        {
            IntPtr handle = Handle;
            // The lens sits beside the pointer (offset 0.72 × diameter) and never overlaps the area
            // it enlarges for zooms ≥ ×1.5, so it is NOT excluded from captures: it must stay
            // visible when the class is shared on Zoom / Teams or recorded.
            lastPointer = new Point(int.MinValue, int.MinValue);
            Step(true);
            ShowWindow(handle, 4); // SW_SHOWNOACTIVATE
            SetWindowPos(handle, new IntPtr(-1), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010 | 0x0040);
            clock.Start();
        }

        internal void Stop()
        {
            clock.Stop();
            if (Visible)
                Hide();
        }

        internal void ChangeZoom(int steps)
        {
            Zoom = Math.Max(1.5f, Math.Min(6f, Zoom + steps * 0.5f));
            Step(true);
        }

        private static float ScaleAt(Point p)
        {
            try
            {
                IntPtr monitor = MonitorFromPoint(p, 2);
                if (GetDpiForMonitor(monitor, 0, out uint dpiX, out _) == 0 && dpiX > 0)
                    return dpiX / 96f;
            }
            catch { }
            return 1f;
        }

        private void Step(bool force)
        {
            Point pointer = Cursor.Position;
            bool moved = pointer != lastPointer;
            // When the pointer rests, refresh about 8 times a second (videos, slides that change).
            if (!force && !moved && ++idleTicks < 8)
                return;
            idleTicks = 0;
            lastPointer = pointer;

            float scale = ScaleAt(pointer);
            int diameter = Math.Max(120, (int)Math.Round(Diameter * scale));
            int margin = (int)Math.Round(8 * scale);
            int size = diameter + 2 * margin;
            int sourceSize = Math.Max(16, (int)Math.Round(diameter / Zoom));

            // What is under the pointer.
            if (source == null || source.Width != sourceSize)
            {
                source?.Dispose();
                source = new Bitmap(sourceSize, sourceSize, PixelFormat.Format32bppArgb);
            }
            using (var g = Graphics.FromImage(source))
            {
                g.Clear(Color.Black);
                try
                {
                    g.CopyFromScreen(pointer.X - sourceSize / 2, pointer.Y - sourceSize / 2, 0, 0, source.Size, CopyPixelOperation.SourceCopy);
                }
                catch { }
            }

            // Lens beside the pointer (down-right), flipped near the screen edges.
            Rectangle work = Screen.FromPoint(pointer).Bounds;
            int offset = (int)Math.Round(diameter * 0.72);
            int x = pointer.X + offset - size / 2, y = pointer.Y + offset - size / 2;
            if (x + size > work.Right) x = pointer.X - offset - size / 2;
            if (y + size > work.Bottom) y = pointer.Y - offset - size / 2;
            x = Math.Max(work.Left, Math.Min(work.Right - size, x));
            y = Math.Max(work.Top, Math.Min(work.Bottom - size, y));

            if (frame == null || frame.Width != size)
            {
                frame?.Dispose();
                frame = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            }
            using (var g = Graphics.FromImage(frame))
            {
                g.Clear(Color.Transparent);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                var lens = new Rectangle(margin, margin, diameter, diameter);
                // soft shadow
                using (var shadow = new SolidBrush(Color.FromArgb(70, 0, 0, 0)))
                    g.FillEllipse(shadow, Rectangle.Inflate(new Rectangle(lens.X + (int)(2 * scale), lens.Y + (int)(4 * scale), lens.Width, lens.Height), (int)(3 * scale), (int)(3 * scale)));
                using (var clip = new GraphicsPath())
                {
                    clip.AddEllipse(lens);
                    var state = g.Save();
                    g.SetClip(clip);
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.DrawImage(source, lens, new Rectangle(0, 0, sourceSize, sourceSize), GraphicsUnit.Pixel);
                    // crosshair: where the pointer is
                    using (var cross = new Pen(Color.FromArgb(160, 255, 255, 255), Math.Max(1f, scale)))
                    using (var crossDark = new Pen(Color.FromArgb(120, 0, 0, 0), Math.Max(1f, scale) + 2))
                    {
                        float cx = lens.X + lens.Width / 2f, cy = lens.Y + lens.Height / 2f, arm = 9 * scale, gap = 4 * scale;
                        foreach (var pen in new[] { crossDark, cross })
                        {
                            g.DrawLine(pen, cx - arm, cy, cx - gap, cy); g.DrawLine(pen, cx + gap, cy, cx + arm, cy);
                            g.DrawLine(pen, cx, cy - arm, cx, cy - gap); g.DrawLine(pen, cx, cy + gap, cx, cy + arm);
                        }
                    }
                    g.Restore(state);
                }
                using (var ring = new Pen(Color.FromArgb(255, 24, 32, 44), 4 * scale))
                    g.DrawEllipse(ring, lens);
                using (var ring = new Pen(Color.FromArgb(255, 235, 244, 253), 2 * scale))
                    g.DrawEllipse(ring, lens);
                // zoom badge
                string text = "×" + Zoom.ToString("0.#");
                using (var font = new Font("Segoe UI Semibold", 11 * scale, GraphicsUnit.Pixel))
                {
                    SizeF measured = g.MeasureString(text, font);
                    float badgeWidth = measured.Width + 10 * scale, badgeHeight = measured.Height + 2 * scale;
                    var badge = new RectangleF(lens.X + (lens.Width - badgeWidth) / 2f, lens.Bottom - badgeHeight - 14 * scale, badgeWidth, badgeHeight);
                    using (var path = ClassroomButton.Rounded(badge, badge.Height / 2))
                    using (var fill = new SolidBrush(Color.FromArgb(200, 24, 32, 44)))
                    using (var white = new SolidBrush(Color.White))
                    {
                        g.FillPath(fill, path);
                        g.DrawString(text, font, white, badge.X + 5 * scale, badge.Y + 1 * scale);
                    }
                }
            }
            Present(frame, new Point(x, y));
        }

        private void Present(Bitmap bitmap, Point location)
        {
            IntPtr screen = GetDC(IntPtr.Zero);
            IntPtr memory = CreateCompatibleDC(screen);
            IntPtr hBitmap = IntPtr.Zero, old = IntPtr.Zero;
            try
            {
                hBitmap = bitmap.GetHbitmap(Color.FromArgb(0));
                old = SelectObject(memory, hBitmap);
                var size = new Size(bitmap.Width, bitmap.Height);
                var origin = Point.Empty;
                var blend = new BlendFunction { BlendOp = 0, BlendFlags = 0, SourceConstantAlpha = 255, AlphaFormat = 1 };
                UpdateLayeredWindow(Handle, screen, ref location, ref size, memory, ref origin, 0, ref blend, 2);
            }
            finally
            {
                if (old != IntPtr.Zero) SelectObject(memory, old);
                if (hBitmap != IntPtr.Zero) DeleteObject(hBitmap);
                DeleteDC(memory);
                ReleaseDC(IntPtr.Zero, screen);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                clock.Dispose();
                source?.Dispose();
                frame?.Dispose();
            }
            base.Dispose(disposing);
        }

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        private struct BlendFunction
        {
            public byte BlendOp, BlendFlags, SourceConstantAlpha, AlphaFormat;
        }

        [DllImport("user32.dll")] private static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, ref Point pptDst, ref Size psize, IntPtr hdcSrc, ref Point pprSrc, int crKey, ref BlendFunction pblend, int dwFlags);
        [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr hwnd);
        [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr hwnd, IntPtr hdc);
        [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleDC(IntPtr hdc);
        [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr hdc);
        [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr hdc, IntPtr obj);
        [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr obj);
        [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr hwnd, int command);
        [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll")] private static extern IntPtr MonitorFromPoint(Point pt, uint flags);
        [DllImport("shcore.dll")] private static extern int GetDpiForMonitor(IntPtr monitor, int type, out uint dpiX, out uint dpiY);
    }
}
