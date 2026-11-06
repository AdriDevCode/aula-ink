using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace gInk
{
    /// <summary>Full keyboard cheat sheet (F1 or Ayuda › Atajos de teclado). Any key or click closes it.</summary>
    internal sealed class ClassroomShortcutSheet : Form
    {
        private readonly float s;
        private readonly Font title, section, label, key;
        private readonly List<(string Section, List<(string Label, string Keys)> Items)> columns = new List<(string, List<(string, string)>)>();

        internal ClassroomShortcutSheet(Screen screen, float scale)
        {
            s = scale;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            KeyPreview = true;
            DoubleBuffered = true;
            BackColor = Color.FromArgb(22, 32, 46);
            Text = "Atajos de teclado · Aula Ink";
            title = new Font("Segoe UI Semibold", 20 * s, FontStyle.Regular, GraphicsUnit.Pixel);
            section = new Font("Segoe UI Semibold", 12 * s, FontStyle.Regular, GraphicsUnit.Pixel);
            label = new Font("Segoe UI", 13.5f * s, FontStyle.Regular, GraphicsUnit.Pixel);
            key = new Font("Segoe UI Semibold", 12 * s, FontStyle.Regular, GraphicsUnit.Pixel);

            var first = new List<(string, string)>
            {
                ("Dejar la herramienta y volver al Cursor", "Esc"),
            };
            foreach (var g in ClassroomShortcuts.Globals)
                first.Add((g.Label, g.Display));
            first.Add(("Mostrar u ocultar la barra", "Ctrl + Alt + G"));
            columns.Add(("Siempre", first));
            foreach (var group in ClassroomShortcuts.All.Where(b => b.Display != null).GroupBy(b => b.Section))
                columns.Add((group.Key, group.GroupBy(b => b.Id).Select(b => (b.First().Label, string.Join(" / ", b.Select(x => x.Display).Distinct()))).ToList()));

            Rectangle work = screen.WorkingArea;
            Size = new Size(Math.Min(work.Width - (int)(40 * s), (int)(1180 * s)), Math.Min(work.Height - (int)(40 * s), (int)(720 * s)));
            Location = new Point(work.Left + (work.Width - Width) / 2, work.Top + (work.Height - Height) / 2);
            using (var path = ClassroomButton.Rounded(new Rectangle(0, 0, Width, Height), (int)(18 * s)))
                Region = new Region(path);
            Opacity = .97;
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            e.Handled = true;
            Close();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            Close();
        }

        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            if (!IsDisposed) BeginInvoke(new Action(Close));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            using (var edge = new Pen(Color.FromArgb(120, 170, 196), Math.Max(1, s)))
            using (var path = ClassroomButton.Rounded(new Rectangle(0, 0, Width - 1, Height - 1), (int)(18 * s)))
                g.DrawPath(edge, path);
            using (var white = new SolidBrush(ClassroomButton.TextColor))
            using (var soft = new SolidBrush(Color.FromArgb(150, 185, 210)))
            using (var accent = new SolidBrush(Color.FromArgb(154, 211, 248)))
            using (var chip = new SolidBrush(Color.FromArgb(44, 62, 82)))
            using (var chipEdge = new Pen(Color.FromArgb(88, 120, 146), Math.Max(1, s)))
            {
                float pad = 28 * s;
                g.DrawString("Atajos de teclado", title, white, pad, pad - 6 * s);
                g.DrawString("Las letras funcionan mientras usas una herramienta. Pulsa cualquier tecla o haz clic para cerrar.", label, soft, pad, pad + 26 * s);
                int count = 3;
                float columnWidth = (Width - 2 * pad - (count - 1) * 24 * s) / count;
                float[] y = Enumerable.Repeat(pad + 70 * s, count).ToArray();
                float rowHeight = 27 * s;
                foreach (var col in columns)
                {
                    int c = Array.IndexOf(y, y.Min());
                    float x = pad + c * (columnWidth + 24 * s);
                    g.DrawString(col.Section.ToUpperInvariant(), section, accent, x, y[c]);
                    y[c] += 24 * s;
                    foreach (var item in col.Items)
                    {
                        // key chips on the right
                        float right = x + columnWidth;
                        string[] parts = item.Keys.Split(new[] { " / " }, StringSplitOptions.None);
                        for (int p = parts.Length - 1; p >= 0; p--)
                        {
                            SizeF m = g.MeasureString(parts[p], key);
                            var box = new RectangleF(right - m.Width - 12 * s, y[c] + 1 * s, m.Width + 12 * s, rowHeight - 6 * s);
                            using (var path = ClassroomButton.Rounded(box, 6 * s))
                            {
                                g.FillPath(chip, path);
                                g.DrawPath(chipEdge, path);
                            }
                            g.DrawString(parts[p], key, white, box.X + 6 * s, box.Y + (box.Height - m.Height) / 2f);
                            right = box.X - 6 * s;
                        }
                        using (var format = new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
                            g.DrawString(item.Label, label, white, new RectangleF(x, y[c] + 2 * s, right - x - 6 * s, rowHeight), format);
                        y[c] += rowHeight;
                    }
                    y[c] += 14 * s;
                }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                title.Dispose(); section.Dispose(); label.Dispose(); key.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
