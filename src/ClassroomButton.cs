using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace gInk
{
    internal sealed class ClassroomButton : Button
    {
        internal static readonly Color TextColor = Color.FromArgb(235, 244, 253);
        private readonly string glyph;
        private bool hovered;
        private bool pressed;
        private bool selected;
        internal bool Compact;
        internal bool InlineSwatch;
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
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.AllPaintingInWmPaint | ControlStyles.Opaque, true);
            BackColor = Color.FromArgb(28, 41, 56);
        }

        internal bool SelectedState
        {
            set
            {
                if (selected == value) return;
                selected = value;
                Invalidate();
            }
        }

        protected override void OnMouseEnter(EventArgs e) { hovered = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hovered = false; pressed = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { pressed = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { pressed = false; Invalidate(); base.OnMouseUp(e); }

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
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            int padding = Math.Max(4, Height / 6);
            if (selected || hovered || pressed)
            {
                using (var path = Rounded(new Rectangle(1, 1, Width - 3, Height - 3), padding + 2))
                using (var fill = new LinearGradientBrush(ClientRectangle,
                    pressed ? Color.FromArgb(83, 153, 194) : selected ? Color.FromArgb(72, 122, 155) : Color.FromArgb(68, 88, 109),
                    selected ? Color.FromArgb(36, 66, 94) : Color.FromArgb(38, 53, 73),
                    LinearGradientMode.Vertical))
                using (var edge = new Pen(selected ? Color.FromArgb(151, 211, 240) : Color.FromArgb(94, 123, 144)))
                {
                    g.FillPath(fill, path);
                    g.DrawPath(edge, path);
                }
            }

            int icon = (int)Math.Round(Height * .54);
            int iconX = Compact ? (Width - icon) / 2 : padding + 2;
            if (!Swatch.IsEmpty)
            {
                int size = Math.Min(Width - 3, Math.Max(10, Height / 2));
                int x = InlineSwatch ? iconX + (icon - size) / 2 : (Width - size) / 2;
                var circle = new Rectangle(x, (Height - size) / 2, size, size);
                using (var brush = new SolidBrush(Swatch))
                using (var edge = new Pen(Color.FromArgb(200, 224, 240), Math.Max(1, Height / 25f)))
                {
                    g.FillEllipse(brush, circle);
                    g.DrawEllipse(edge, circle);
                }
            }
            else if (!string.IsNullOrEmpty(glyph))
                DrawGlyph(g, glyph, new Rectangle(iconX, (Height - icon) / 2, icon, icon));

            if (!Compact && (Swatch.IsEmpty || InlineSwatch))
            {
                bool hasIcon = InlineSwatch || !string.IsNullOrEmpty(glyph);
                int textX = hasIcon ? iconX + icon + 3 : 0;
                var textBounds = new Rectangle(textX, 0, Width - textX - (hasIcon ? 2 : 0), Height);
                using (var brush = new SolidBrush(TextColor))
                using (var format = new StringFormat
                {
                    Alignment = hasIcon ? StringAlignment.Near : StringAlignment.Center,
                    LineAlignment = StringAlignment.Center,
                    FormatFlags = StringFormatFlags.NoWrap,
                    Trimming = StringTrimming.EllipsisCharacter
                })
                    g.DrawString(Text, Font, brush, textBounds, format);
            }

            if (Focused && ShowFocusCues)
                ControlPaint.DrawFocusRectangle(g, new Rectangle(3, 3, Width - 6, Height - 6), TextColor, BackColor);
        }

        internal static GraphicsPath Rounded(Rectangle rect, int radius)
        {
            int diameter = Math.Max(1, Math.Min(radius * 2, Math.Min(rect.Width, rect.Height)));
            var path = new GraphicsPath();
            path.AddArc(rect.Left, rect.Top, diameter, diameter, 180, 90);
            path.AddArc(rect.Right - diameter, rect.Top, diameter, diameter, 270, 90);
            path.AddArc(rect.Right - diameter, rect.Bottom - diameter, diameter, diameter, 0, 90);
            path.AddArc(rect.Left, rect.Bottom - diameter, diameter, diameter, 90, 90);
            path.CloseFigure();
            return path;
        }

        private static void DrawGlyph(Graphics g, string key, Rectangle bounds)
        {
            GraphicsState state = g.Save();
            g.TranslateTransform(bounds.X, bounds.Y);
            g.ScaleTransform(bounds.Width / 24f, bounds.Height / 24f);
            using (var p = new Pen(TextColor, 1.7f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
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
                        Line(g, p, 4, 14, 14, 4, 20, 10, 11, 20, 9, 20, 4, 15, 4, 14);
                        Line(g, p, 8, 10, 15, 16); Line(g, p, 10, 20, 21, 20);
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
                    case "more":
                        for (int i = 4; i <= 18; i += 7) g.DrawEllipse(p, i, 11, 2, 2);
                        break;
                    case "help":
                        g.DrawEllipse(p, 3, 3, 18, 18);
                        g.DrawArc(p, 9, 7, 6, 5, 180, 240);
                        Line(g, p, 12, 13, 12, 14); g.DrawEllipse(p, 11.7f, 16, .6f, .6f);
                        break;
                    case "grip":
                        for (int y = 7; y <= 15; y += 4)
                            for (int x = 8; x <= 14; x += 6) g.DrawEllipse(p, x, y, 1, 1);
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
                }
            }
            g.Restore(state);
        }

        private static void Line(Graphics g, Pen pen, params int[] coordinates)
        {
            var points = new Point[coordinates.Length / 2];
            for (int i = 0; i < points.Length; i++)
                points[i] = new Point(coordinates[i * 2], coordinates[i * 2 + 1]);
            g.DrawLines(pen, points);
        }
    }
}
