using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace gInk
{
    /// <summary>
    /// Short notice next to the Aula Ink bar ("Página borrada · Deshacer"). It never takes the
    /// focus, slides in, stays while the pointer is over it and fades out on its own.
    /// </summary>
    internal sealed class ClassroomToast : Form
    {
        private const double FullOpacity = .96;
        private readonly Timer clock = new Timer { Interval = 15 };
        private readonly Font titleFont;
        private readonly Font actionFont;
        private string message = "";
        private string detail = "";
        private string actionText;
        private Action action;
        private Rectangle actionBounds;
        private bool actionHover;
        private DateTime shownAt;
        private int holdMs;
        private Point target;
        private int phase; // 0 hidden, 1 entering, 2 holding, 3 leaving
        private float scale = 1;

        internal ClassroomToast(float scale)
        {
            this.scale = scale;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            DoubleBuffered = true;
            BackColor = Color.FromArgb(26, 37, 52);
            Opacity = 0;
            titleFont = new Font("Segoe UI Semibold", Px(13), FontStyle.Regular, GraphicsUnit.Pixel);
            actionFont = new Font("Segoe UI Semibold", Px(12.5f), FontStyle.Regular, GraphicsUnit.Pixel);
            Font = new Font("Segoe UI", Px(12), FontStyle.Regular, GraphicsUnit.Pixel);
            clock.Tick += (sender, args) => Step();
            Cursor = Cursors.Default;
        }

        protected override bool ShowWithoutActivation => true;

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x80 | 0x08000000 | 0x8; // WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE | WS_EX_TOPMOST
                return cp;
            }
        }

        private int Px(float logical) => (int)Math.Round(logical * scale);

        private static bool Motion
        {
            get
            {
                try { return System.Windows.SystemParameters.ClientAreaAnimation; }
                catch { return true; }
            }
        }

        /// <summary>Shows the notice anchored to <paramref name="bar"/>, replacing any notice on screen.</summary>
        internal void Show(Form bar, bool vertical, string text, string secondLine = null, string actionLabel = null, Action onAction = null)
        {
            message = text;
            detail = secondLine ?? "";
            actionText = actionLabel;
            action = onAction;
            holdMs = onAction != null ? 6000 : 2600 + Math.Min(2400, detail.Length * 30);
            actionHover = false;

            using (var g = CreateGraphics())
            {
                int textWidth = (int)Math.Ceiling(Math.Max(g.MeasureString(message, titleFont).Width,
                    detail.Length > 0 ? g.MeasureString(detail, Font).Width : 0));
                int actionWidth = actionText != null ? (int)Math.Ceiling(g.MeasureString(actionText, actionFont).Width) + Px(22) : 0;
                int width = Math.Min(Px(460), Px(30) + textWidth + (actionWidth > 0 ? actionWidth + Px(12) : 0) + Px(14));
                int height = detail.Length > 0 ? Px(54) : Px(38);
                Size = new Size(width, height);
                actionBounds = actionWidth > 0
                    ? new Rectangle(width - actionWidth - Px(8), (height - Px(28)) / 2, actionWidth, Px(28))
                    : Rectangle.Empty;
            }
            using (var path = ClassroomButton.Rounded(new Rectangle(0, 0, Width, Height), Px(12)))
            {
                Region previous = Region;
                Region = new Region(path);
                previous?.Dispose();
            }

            Rectangle work = Screen.FromControl(bar).WorkingArea;
            int gap = Px(8);
            if (vertical)
            {
                bool roomLeft = bar.Left - Width - gap >= work.Left;
                target = new Point(roomLeft ? bar.Left - Width - gap : bar.Right + gap,
                    Math.Max(work.Top, Math.Min(work.Bottom - Height, bar.Top + Px(8))));
            }
            else
            {
                bool roomAbove = bar.Top - Height - gap >= work.Top;
                target = new Point(Math.Max(work.Left, Math.Min(work.Right - Width, bar.Right - Width)),
                    roomAbove ? bar.Top - Height - gap : bar.Bottom + gap);
            }

            shownAt = DateTime.Now;
            if (Motion)
            {
                Location = new Point(target.X, target.Y + (vertical ? 0 : Px(10)));
                if (phase == 0 || phase == 3) Opacity = 0;
                phase = 1;
            }
            else
            {
                Location = target;
                Opacity = FullOpacity;
                phase = 2;
            }
            if (!Visible)
            {
                // Form.Show() activated the notice the first time, even with ShowWithoutActivation:
                // the board lost the input and the next press was ignored. Show it natively instead.
                if (Owner != bar)
                    Owner = bar;
                IntPtr handle = Handle;
                ShowWindow(handle, 4); // SW_SHOWNOACTIVATE
                SetWindowPos(handle, new IntPtr(-1), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010 | 0x0040); // TOPMOST, NOSIZE|NOMOVE|NOACTIVATE|SHOWWINDOW
            }
            Invalidate();
            clock.Start();
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x0021) // WM_MOUSEACTIVATE: clicking the notice (Deshacer) must not take the focus either
            {
                m.Result = (IntPtr)3; // MA_NOACTIVATE
                return;
            }
            base.WndProc(ref m);
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr handle, int command);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr handle, IntPtr after, int x, int y, int width, int height, uint flags);

        internal void Dismiss()
        {
            if (phase == 0) return;
            if (!Motion)
            {
                Finish();
                return;
            }
            phase = 3;
            clock.Start();
        }

        private void Finish()
        {
            phase = 0;
            clock.Stop();
            Opacity = 0;
            Hide();
        }

        private void Step()
        {
            switch (phase)
            {
                case 1:
                    Opacity = Math.Min(FullOpacity, Opacity + .16);
                    Location = new Point(target.X + (Left - target.X) * 2 / 3, target.Y + (Top - target.Y) * 2 / 3);
                    if (Opacity >= FullOpacity && Math.Abs(Top - target.Y) <= 1)
                    {
                        Location = target;
                        phase = 2;
                        shownAt = DateTime.Now;
                    }
                    break;
                case 2:
                    bool hovered = Bounds.Contains(Cursor.Position);
                    if (hovered)
                        shownAt = DateTime.Now; // reading it: keep it
                    if (actionHover != (hovered && actionBounds.Contains(PointToClient(Cursor.Position))))
                    {
                        actionHover = !actionHover;
                        Invalidate();
                    }
                    if ((DateTime.Now - shownAt).TotalMilliseconds > holdMs)
                        phase = 3;
                    break;
                case 3:
                    Opacity = Math.Max(0, Opacity - .09);
                    if (Opacity <= 0)
                        Finish();
                    break;
                default:
                    clock.Stop();
                    break;
            }
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (action != null && actionBounds.Contains(e.Location))
            {
                Action run = action;
                action = null;
                Dismiss();
                run();
            }
            else
                Dismiss();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            var bounds = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var path = ClassroomButton.Rounded(bounds, Px(12)))
            using (var fill = new LinearGradientBrush(bounds, Color.FromArgb(48, 68, 86), Color.FromArgb(22, 33, 48), LinearGradientMode.Vertical))
            using (var edge = new Pen(Color.FromArgb(120, 170, 196), Math.Max(1, scale * .75f)))
            {
                g.FillPath(fill, path);
                g.DrawPath(edge, path);
            }
            float dot = Px(7);
            using (var accent = new SolidBrush(ClassroomButton.Accent))
                g.FillEllipse(accent, Px(12), (Height - dot) / 2f, dot, dot);

            int textLeft = Px(27);
            int textRight = actionBounds.IsEmpty ? Width - Px(12) : actionBounds.Left - Px(8);
            using (var white = new SolidBrush(ClassroomButton.TextColor))
            using (var soft = new SolidBrush(Color.FromArgb(185, 205, 222)))
            using (var format = new StringFormat { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
            {
                if (detail.Length == 0)
                    g.DrawString(message, titleFont, white, new RectangleF(textLeft, 0, textRight - textLeft, Height), format);
                else
                {
                    g.DrawString(message, titleFont, white, new RectangleF(textLeft, Px(6), textRight - textLeft, Px(22)), format);
                    g.DrawString(detail, Font, soft, new RectangleF(textLeft, Px(27), textRight - textLeft, Px(20)), format);
                }
            }

            if (!actionBounds.IsEmpty)
            {
                using (var path = ClassroomButton.Rounded(actionBounds, Px(8)))
                using (var fill = new SolidBrush(actionHover ? Color.FromArgb(92, 165, 206) : Color.FromArgb(62, 118, 152)))
                using (var text = new SolidBrush(Color.White))
                using (var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                {
                    g.FillPath(fill, path);
                    g.DrawString(actionText, actionFont, text, actionBounds, format);
                }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                clock.Dispose();
                titleFont.Dispose();
                actionFont.Dispose();
                Font?.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
