using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace gInk
{
    internal sealed class ClassroomButton : Button
    {
        internal static readonly Color TextColor = Color.FromArgb(235, 244, 253);
        internal static readonly Color Accent = Color.FromArgb(120, 200, 245);
        internal static readonly Color Danger = Color.FromArgb(255, 138, 128);

        // One shared 60 Hz timer animates every button that is changing state.
        private static readonly HashSet<ClassroomButton> Animating = new HashSet<ClassroomButton>();
        private static Timer animator;

        private readonly string glyph;
        private bool hovered;
        private bool pressed;
        private bool selected;
        private bool dimmed;
        private float hoverT, selectT, pressT;
        internal bool Compact;
        internal bool InlineSwatch;
        /// <summary>Draws a small corner chevron: this button also opens options.</summary>
        internal bool HasMenu;
        internal Color Swatch = Color.Empty;

        internal ClassroomButton(string text, string glyph)
        {
            Name = text;
            Text = text;
            AccessibleName = text;
            this.glyph = glyph;
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            ForeColor = TextColor;
            // Keep the user's own pointer. WinForms' Cursors.Hand is a built-in white hand that
            // ignores the Windows pointer scheme (for example a black pointer).
            Cursor = Cursors.Default;
            SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.AllPaintingInWmPaint | ControlStyles.Opaque, true);
            // Never take the keyboard focus: focusing a button activates the bar window, and the
            // next press on the board was then spent re-activating the board.
            SetStyle(ControlStyles.Selectable, false);
            TabStop = false;
            BackColor = Color.FromArgb(28, 41, 56);
        }

        /// <summary>Button.PerformClick ignores buttons that cannot be selected; keep it working (tests, accessibility).</summary>
        public new void PerformClick()
        {
            if (Enabled && Visible)
                OnClick(EventArgs.Empty);
        }

        internal bool SelectedState
        {
            set
            {
                if (selected == value) return;
                selected = value;
                Animate();
            }
        }

        /// <summary>Shows the action as unavailable (for example Rehacer with nothing to redo).</summary>
        internal bool Dimmed
        {
            set
            {
                if (dimmed == value) return;
                dimmed = value;
                Invalidate();
            }
        }

        private static bool Motion
        {
            get
            {
                try { return System.Windows.SystemParameters.ClientAreaAnimation; }
                catch { return true; }
            }
        }

        private void Animate()
        {
            if (!Motion || !IsHandleCreated || !Visible)
            {
                hoverT = hovered ? 1 : 0;
                selectT = selected ? 1 : 0;
                pressT = pressed ? 1 : 0;
                Invalidate();
                return;
            }
            Animating.Add(this);
            if (animator == null)
            {
                animator = new Timer { Interval = 15 };
                animator.Tick += (sender, args) => StepAll();
            }
            animator.Start();
        }

        private static void StepAll()
        {
            var done = new List<ClassroomButton>();
            foreach (var button in Animating)
                if (button.IsDisposed || !button.Step())
                    done.Add(button);
            foreach (var button in done)
                Animating.Remove(button);
            if (Animating.Count == 0)
                animator.Stop();
        }

        /// <summary>Ease-out approach to the target; returns false when settled.</summary>
        private bool Step()
        {
            bool moving = Approach(ref hoverT, hovered ? 1 : 0, .34f) |
                          Approach(ref selectT, selected ? 1 : 0, .26f) |
                          Approach(ref pressT, pressed ? 1 : 0, .5f);
            Invalidate();
            return moving;
        }

        private static bool Approach(ref float value, float target, float rate)
        {
            float delta = target - value;
            if (Math.Abs(delta) < .015f)
            {
                value = target;
                return false;
            }
            value += delta * rate;
            return true;
        }

        protected override void OnMouseEnter(EventArgs e) { hovered = true; Animate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hovered = false; pressed = false; Animate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { pressed = true; pressT = 1; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { pressed = false; Animate(); base.OnMouseUp(e); }

        protected override void Dispose(bool disposing)
        {
            Animating.Remove(this);
            base.Dispose(disposing);
        }

        private static Color Mix(Color a, Color b, float t)
        {
            t = Math.Max(0, Math.Min(1, t));
            return Color.FromArgb(
                (int)(a.A + (b.A - a.A) * t), (int)(a.R + (b.R - a.R) * t),
                (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            // Paint the same glass as the parent in local coordinates. WinForms
            // transparency would repaint the parent and could leave stale pixels.
            if (Parent is ClassroomToolbar toolbar)
                toolbar.PaintButtonBackground(g, this);
            else
                g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            int padding = Math.Max(4, Height / 6);
            bool swatchOnly = !Swatch.IsEmpty && !InlineSwatch;

            float plate = Math.Max(hoverT * .85f, selectT);
            if (plate > .01f && !swatchOnly)
            {
                // Hover lifts a soft plate; selection deepens it into the accent blue.
                Color top = Mix(Color.FromArgb(0, 68, 88, 109), Color.FromArgb(150, 72, 98, 122), plate);
                Color bottom = Mix(Color.FromArgb(0, 38, 53, 73), Color.FromArgb(150, 38, 53, 73), plate);
                top = Mix(top, Color.FromArgb(235, 66, 124, 160), selectT);
                bottom = Mix(bottom, Color.FromArgb(235, 33, 66, 96), selectT);
                top = Mix(top, Color.FromArgb(255, 92, 165, 206), pressT * .8f);
                // Pressed: the plate shrinks a little, a tactile "click".
                float inset = 1 + pressT * 1.5f;
                var plateRect = RectangleF.FromLTRB(inset, inset, Width - 1 - inset, Height - 1 - inset);
                using (var path = Rounded(plateRect, padding + 2))
                using (var fill = new LinearGradientBrush(ClientRectangle, top, bottom, LinearGradientMode.Vertical))
                using (var edge = new Pen(Mix(Color.FromArgb((int)(120 * plate), 104, 133, 156), Color.FromArgb(230, 151, 211, 240), selectT)))
                {
                    g.FillPath(fill, path);
                    g.DrawPath(edge, path);
                }
            }
            if (selectT > .02f && !swatchOnly && Height > Width * .6f)
            {
                // Accent bar under the active tool grows from the center.
                float bar = (Width - 2 * padding - 4) * selectT * .6f;
                float barY = Height - Math.Max(3f, Height / 11f) - 1;
                using (var accent = new Pen(Color.FromArgb((int)(255 * selectT), Accent), Math.Max(2f, Height / 15f)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    g.DrawLine(accent, Width / 2f - bar / 2f, barY, Width / 2f + bar / 2f, barY);
            }

            int icon = (int)Math.Round(Height * .54);
            int iconX = Compact ? (Width - icon) / 2 : padding + 2;
            int iconY = (Height - icon) / 2 + (int)Math.Round(pressT); // pressed: the icon sinks 1 px
            Color ink = dimmed ? Color.FromArgb(105, TextColor) : TextColor;
            if (!Swatch.IsEmpty)
            {
                float size = Math.Min(Width - 5, Math.Max(10, Height / 2f));
                if (swatchOnly)
                    size *= 1 + .12f * hoverT - .1f * pressT;
                float x = InlineSwatch ? iconX + (icon - size) / 2f : (Width - size) / 2f;
                var circle = new RectangleF(x, (Height - size) / 2f, size, size);
                if (swatchOnly && selectT > .01f)
                {
                    var ring = RectangleF.Inflate(circle, 2.5f + selectT, 2.5f + selectT);
                    using (var halo = new Pen(Color.FromArgb((int)(255 * selectT), Accent), Math.Max(1.6f, Height / 16f)))
                        g.DrawEllipse(halo, ring);
                }
                using (var brush = new SolidBrush(Swatch))
                using (var edge = new Pen(Color.FromArgb(200, 224, 240), Math.Max(1, Height / 25f)))
                {
                    g.FillEllipse(brush, circle);
                    g.DrawEllipse(edge, circle);
                }
            }
            else if (!string.IsNullOrEmpty(glyph))
                DrawGlyph(g, glyph, new Rectangle(iconX, iconY, icon, icon), ink);

            if (!Compact && (Swatch.IsEmpty || InlineSwatch))
            {
                bool hasIcon = InlineSwatch || !string.IsNullOrEmpty(glyph);
                int textX = hasIcon ? iconX + icon + 3 : 0;
                var textBounds = new Rectangle(textX, 0, Width - textX - (hasIcon ? 2 : 0) - (HasMenu ? 5 : 0), Height);
                using (var brush = new SolidBrush(ink))
                using (var format = new StringFormat
                {
                    Alignment = hasIcon ? StringAlignment.Near : StringAlignment.Center,
                    LineAlignment = StringAlignment.Center,
                    FormatFlags = StringFormatFlags.NoWrap,
                    Trimming = StringTrimming.EllipsisCharacter
                })
                    g.DrawString(Text, Font, brush, textBounds, format);
            }

            if (HasMenu)
            {
                // Tiny corner chevron: "this button has more options".
                float s = Math.Max(3f, Height / 10f);
                float cx = Width - padding + 1, cy = Height - padding + 1;
                using (var chevron = new Pen(Color.FromArgb(190, TextColor), Math.Max(1.2f, Height / 26f)) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                    g.DrawLines(chevron, new[] { new PointF(cx - s, cy - s / 2), new PointF(cx - s / 2, cy), new PointF(cx, cy - s / 2) });
            }

            if (Focused && ShowFocusCues)
                ControlPaint.DrawFocusRectangle(g, new Rectangle(3, 3, Width - 6, Height - 6), TextColor, BackColor);
        }

        internal static GraphicsPath Rounded(Rectangle rect, int radius) => Rounded((RectangleF)rect, radius);

        internal static GraphicsPath Rounded(RectangleF rect, float radius)
        {
            float diameter = Math.Max(1, Math.Min(radius * 2, Math.Min(rect.Width, rect.Height)));
            var path = new GraphicsPath();
            path.AddArc(rect.Left, rect.Top, diameter, diameter, 180, 90);
            path.AddArc(rect.Right - diameter, rect.Top, diameter, diameter, 270, 90);
            path.AddArc(rect.Right - diameter, rect.Bottom - diameter, diameter, diameter, 0, 90);
            path.AddArc(rect.Left, rect.Bottom - diameter, diameter, diameter, 90, 90);
            path.CloseFigure();
            return path;
        }

        /// <summary>Line icons on a 24 × 24 grid, shared by the bar and its menus.</summary>
        internal static void DrawGlyph(Graphics g, string key, Rectangle bounds, Color color)
        {
            GraphicsState state = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TranslateTransform(bounds.X, bounds.Y);
            g.ScaleTransform(bounds.Width / 24f, bounds.Height / 24f);
            using (var p = new Pen(color, 1.7f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            using (var solid = new SolidBrush(color))
            {
                switch (key)
                {
                    case "screen":
                        g.DrawRectangle(p, 3, 4, 18, 13);
                        Line(g, p, 12, 17, 12, 21); Line(g, p, 8, 21, 16, 21);
                        break;
                    case "moon":
                        g.DrawArc(p, 4, 4, 16, 16, 30, 248);
                        g.DrawArc(p, 10, 2, 13, 13, 51, 138);
                        break;
                    case "sun":
                        g.DrawEllipse(p, 8, 8, 8, 8);
                        for (int i = 0; i < 8; i++)
                        {
                            double angle = i * Math.PI / 4;
                            g.DrawLine(p, 12 + 7 * (float)Math.Cos(angle), 12 + 7 * (float)Math.Sin(angle),
                                12 + 10 * (float)Math.Cos(angle), 12 + 10 * (float)Math.Sin(angle));
                        }
                        break;
                    case "cursor":
                        Line(g, p, 5, 3, 20, 13, 12, 14, 8, 21, 5, 3);
                        break;
                    case "pen":
                        Line(g, p, 4, 20, 5, 15, 16, 4, 20, 8, 9, 19, 4, 20);
                        Line(g, p, 13, 7, 17, 11);
                        break;
                    case "highlight":
                        Line(g, p, 6, 15, 16, 4, 20, 8, 10, 19, 6, 15); Line(g, p, 4, 21, 20, 21);
                        break;
                    case "eraser":
                        // Rubber block tilted, with its softer tip and the line it leaves clean.
                        Line(g, p, 3, 15, 13, 5, 21, 13, 13, 21, 9, 21, 3, 15);
                        Line(g, p, 7.5f, 10.5f, 15.5f, 18.5f);
                        Line(g, p, 15, 21, 21, 21);
                        break;
                    case "trash":
                        Line(g, p, 4, 6, 20, 6);
                        Line(g, p, 9, 6, 9, 3.5f, 15, 3.5f, 15, 6);
                        Line(g, p, 6, 6, 7, 20.5f, 17, 20.5f, 18, 6);
                        Line(g, p, 10, 10, 10, 17); Line(g, p, 14, 10, 14, 17);
                        break;
                    case "shapes":
                        g.DrawRectangle(p, 3, 3, 9, 9);
                        g.DrawEllipse(p, 12, 12, 9, 9);
                        Line(g, p, 4, 20, 9, 15);
                        break;
                    case "text":
                        Line(g, p, 4, 8, 4, 5, 20, 5, 20, 8);
                        Line(g, p, 12, 5, 12, 20); Line(g, p, 8, 20, 16, 20);
                        break;
                    case "undo":
                        Line(g, p, 9, 5, 4, 10, 9, 15); Line(g, p, 4, 10, 15, 10);
                        g.DrawArc(p, 10, 10, 10, 10, 270, 180);
                        break;
                    case "redo":
                        Line(g, p, 15, 5, 20, 10, 15, 15); Line(g, p, 20, 10, 9, 10);
                        g.DrawArc(p, 4, 10, 10, 10, 90, 180);
                        break;
                    case "more":
                        for (int i = 4; i <= 18; i += 7) g.FillEllipse(solid, i - .4f, 10.6f, 2.8f, 2.8f);
                        break;
                    case "help":
                        g.DrawEllipse(p, 3, 3, 18, 18);
                        g.DrawArc(p, 9, 7, 6, 5, 180, 240);
                        Line(g, p, 12, 13, 12, 14); g.FillEllipse(solid, 11, 16, 2, 2);
                        break;
                    case "grip":
                        for (int y = 7; y <= 15; y += 4)
                            for (int x = 8; x <= 14; x += 6) g.FillEllipse(solid, x - .4f, y - .4f, 2.2f, 2.2f);
                        break;
                    case "hide":
                        Line(g, p, 6, 12, 18, 12);
                        break;
                    case "orientation":
                        g.DrawRectangle(p, 3, 5, 18, 14);
                        Line(g, p, 9, 5, 9, 19);
                        Line(g, p, 12, 12, 18, 12); Line(g, p, 16, 10, 18, 12, 16, 14);
                        break;
                    case "restore":
                        g.DrawRectangle(p, 5, 5, 14, 14);
                        break;
                    case "line":
                        Line(g, p, 4, 19, 20, 5);
                        break;
                    case "arrow":
                        Line(g, p, 4, 19, 19, 5); Line(g, p, 11, 5, 19, 5, 19, 13);
                        break;
                    case "rect":
                        g.DrawRectangle(p, 3.5f, 6, 17, 12);
                        break;
                    case "ellipse":
                        g.DrawEllipse(p, 3, 6, 18, 12);
                        break;
                    case "poly":
                        Line(g, p, 3, 18, 8, 7, 14, 15, 21, 5);
                        break;
                    case "number":
                        g.DrawEllipse(p, 3, 3, 18, 18);
                        Line(g, p, 10, 9, 12.5f, 7, 12.5f, 17); Line(g, p, 10, 17, 15, 17);
                        break;
                    case "focus":
                        // a lit circle inside a dark frame
                        using (var dim = new SolidBrush(Color.FromArgb(90, color)))
                        {
                            var frame = new System.Drawing.Drawing2D.GraphicsPath(System.Drawing.Drawing2D.FillMode.Alternate);
                            frame.AddRectangle(new RectangleF(3, 4, 18, 16));
                            frame.AddEllipse(8, 7, 9, 9);
                            g.FillPath(dim, frame);
                            frame.Dispose();
                        }
                        g.DrawRectangle(p, 3, 4, 18, 16);
                        g.DrawEllipse(p, 8, 7, 9, 9);
                        break;
                    case "select":
                        using (var dash = new Pen(color, 1.6f) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dash })
                            g.DrawEllipse(dash, 3, 4, 15, 12);
                        Line(g, p, 13, 13, 21, 21); Line(g, p, 21, 16, 21, 21, 16, 21);
                        break;
                    case "move":
                        Line(g, p, 12, 3, 12, 21); Line(g, p, 3, 12, 21, 12);
                        Line(g, p, 9, 6, 12, 3, 15, 6); Line(g, p, 9, 18, 12, 21, 15, 18);
                        Line(g, p, 6, 9, 3, 12, 6, 15); Line(g, p, 18, 9, 21, 12, 18, 15);
                        break;
                    case "copy":
                        g.DrawRectangle(p, 3, 3, 12, 12); g.DrawRectangle(p, 9, 9, 12, 12);
                        break;
                    case "magnifier":
                        g.DrawEllipse(p, 3, 3, 13, 13); Line(g, p, 14.5f, 14.5f, 21, 21);
                        break;
                    case "zoomarea":
                        Line(g, p, 3, 8, 3, 3, 8, 3); Line(g, p, 16, 3, 21, 3, 21, 8);
                        Line(g, p, 21, 16, 21, 21, 16, 21); Line(g, p, 8, 21, 3, 21, 3, 16);
                        g.DrawEllipse(p, 7, 7, 8, 8); Line(g, p, 13.5f, 13.5f, 17, 17);
                        break;
                    case "image":
                        g.DrawRectangle(p, 3, 5, 18, 14); Line(g, p, 3, 17, 9, 11, 13, 15, 16, 12, 21, 17);
                        g.DrawEllipse(p, 14, 7, 3, 3);
                        break;
                    case "page":
                        Line(g, p, 6, 3, 14, 3, 19, 8, 19, 21, 6, 21, 6, 3); Line(g, p, 14, 3, 14, 8, 19, 8);
                        break;
                    case "camera":
                        g.DrawRectangle(p, 3, 7, 18, 13); Line(g, p, 8, 7, 9.5f, 4, 14.5f, 4, 16, 7);
                        g.DrawEllipse(p, 8.5f, 9.5f, 7, 7);
                        break;
                    case "save":
                        Line(g, p, 4, 4, 17, 4, 20, 7, 20, 20, 4, 20, 4, 4); Line(g, p, 8, 4, 8, 9, 15, 9, 15, 4);
                        g.DrawRectangle(p, 8, 13, 8, 7);
                        break;
                    case "open":
                        Line(g, p, 3, 19, 3, 5, 9, 5, 11, 7.5f, 19, 7.5f, 19, 10);
                        Line(g, p, 3, 19, 6.5f, 11, 22, 11, 18.5f, 19, 3, 19);
                        break;
                    case "settings":
                        g.DrawEllipse(p, 9, 9, 6, 6);
                        for (int i = 0; i < 8; i++)
                        {
                            double angle = i * Math.PI / 4;
                            g.DrawLine(p, 12 + 6.2f * (float)Math.Cos(angle), 12 + 6.2f * (float)Math.Sin(angle),
                                12 + 9 * (float)Math.Cos(angle), 12 + 9 * (float)Math.Sin(angle));
                        }
                        break;
                    case "exit":
                        Line(g, p, 14, 4, 5, 4, 5, 20, 14, 20); Line(g, p, 10, 12, 21, 12); Line(g, p, 17, 8, 21, 12, 17, 16);
                        break;
                }
            }
            g.Restore(state);
        }

        private static void Line(Graphics g, Pen pen, params float[] coordinates)
        {
            var points = new PointF[coordinates.Length / 2];
            for (int i = 0; i < points.Length; i++)
                points[i] = new PointF(coordinates[i * 2], coordinates[i * 2 + 1]);
            g.DrawLines(pen, points);
        }
    }
}
