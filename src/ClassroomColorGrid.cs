using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace gInk
{
    /// <summary>Grid of round color swatches used inside the bar menus (Color, stroke editor).</summary>
    internal sealed class ClassroomColorGrid : Control
    {
        /// <summary>Clear classroom colors: neutrals, warm, cool and soft tones (8 per row).</summary>
        internal static readonly Color[] Palette =
        {
            Hex("#111827"), Hex("#4B5563"), Hex("#9CA3AF"), Hex("#FFFFFF"), Hex("#7C2D12"), Hex("#F97316"), Hex("#EAB308"), Hex("#FDE047"),
            Hex("#DC2626"), Hex("#F43F5E"), Hex("#EC4899"), Hex("#A855F7"), Hex("#6D28D9"), Hex("#1D4ED8"), Hex("#3B82F6"), Hex("#06B6D4"),
            Hex("#065F46"), Hex("#16A34A"), Hex("#84CC16"), Hex("#14B8A6"), Hex("#1E3A8A"), Hex("#9F1239"), Hex("#FDA4AF"), Hex("#BAE6FD")
        };

        private static Color Hex(string value) => ColorTranslator.FromHtml(value);

        private readonly Color[] colors;
        private readonly Color current;
        private readonly Action<Color> pick;
        private readonly int cell, columns;
        private int hover = -1;

        internal ClassroomColorGrid(Color[] colors, Color current, float scale, Action<Color> pick)
        {
            this.colors = colors;
            this.current = current;
            this.pick = pick;
            columns = Math.Min(8, Math.Max(1, colors.Length));
            cell = (int)Math.Round(30 * scale);
            int rows = (colors.Length + columns - 1) / columns;
            Size = new Size(columns * cell, rows * cell);
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
            BackColor = Color.FromArgb(26, 37, 52);
            Cursor = Cursors.Default;
            AccessibleName = "Colores";
        }

        private int IndexAt(Point p)
        {
            int c = p.X / cell, r = p.Y / cell;
            int i = r * columns + c;
            return c >= 0 && c < columns && i >= 0 && i < colors.Length ? i : -1;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int i = IndexAt(e.Location);
            if (i != hover) { hover = i; Invalidate(); }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            hover = -1;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            int i = IndexAt(e.Location);
            if (i >= 0 && e.Button == MouseButtons.Left)
                pick(colors[i]);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            for (int i = 0; i < colors.Length; i++)
            {
                int x = (i % columns) * cell, y = (i / columns) * cell;
                float d = cell * (i == hover ? .74f : .64f);
                var circle = new RectangleF(x + (cell - d) / 2f, y + (cell - d) / 2f, d, d);
                using (var fill = new SolidBrush(colors[i]))
                using (var edge = new Pen(Color.FromArgb(150, 200, 224, 240), Math.Max(1f, cell / 28f)))
                {
                    g.FillEllipse(fill, circle);
                    g.DrawEllipse(edge, circle);
                }
                if (colors[i].ToArgb() == current.ToArgb())
                    using (var ring = new Pen(ClassroomButton.Accent, Math.Max(2f, cell / 14f)))
                        g.DrawEllipse(ring, RectangleF.Inflate(circle, cell * .09f, cell * .09f));
            }
        }
    }
}
