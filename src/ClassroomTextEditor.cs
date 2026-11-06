using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using Microsoft.Ink;

namespace gInk
{
    /// <summary>
    /// Aula Ink text editor: a dark floating panel next to the text, with live preview on the board.
    /// Size, bold, italic, color, background and frame are one click away. Enter inserts,
    /// Shift+Enter adds a line, Esc cancels. Replaces ppInk's FormInput in the classroom bar.
    /// </summary>
    internal sealed class ClassroomTextEditor : Form
    {
        internal static readonly Color Panel = Color.FromArgb(26, 37, 52);
        private static readonly Color Field = Color.FromArgb(15, 23, 34);
        private const string DefaultFont = "Segoe UI Semibold";

        private readonly Root root;
        private Stroke stroke;
        private readonly bool isNew;
        private readonly float scale;
        private readonly TextBox box;
        private readonly Label sizeLabel;
        private readonly Label hint;
        private readonly ClassroomButton bold, italic, frame, bgNone, bgLight, bgDark;
        private readonly ClassroomButton[] colors;
        private readonly ClassroomButton smaller, bigger, cancel, insert, remove;
        private readonly ToolTip tips = new ToolTip { InitialDelay = 350 };
        private readonly Font uiFont, boxFont, boldFont, italicFont;

        // values restored by Cancelar
        private readonly string savedText, savedFont;
        private readonly double savedSize;
        private readonly FontStyle savedStyle;
        private readonly DrawingAttributes savedAttributes;
        private readonly bool savedFrame, savedWhite, savedBlack;

        private string fontName;
        private double fontSize;
        private FontStyle style;
        private int background; // 0 none, 1 light, 2 dark
        private bool framed;

        internal ClassroomTextEditor(Root root, Stroke stroke, bool isNew, Point anchor)
        {
            this.root = root;
            this.stroke = stroke;
            this.isNew = isNew;
            scale = DeviceDpiFor(anchor) / 96f;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            TopMost = true;
            KeyPreview = true;
            BackColor = Panel;
            AutoScaleMode = AutoScaleMode.None;
            DoubleBuffered = true;
            Text = "Texto · Aula Ink";
            uiFont = new Font("Segoe UI", Px(12.5f), FontStyle.Regular, GraphicsUnit.Pixel);
            boxFont = new Font("Segoe UI", Px(17), FontStyle.Regular, GraphicsUnit.Pixel);
            boldFont = new Font("Segoe UI", Px(14), FontStyle.Bold, GraphicsUnit.Pixel);
            italicFont = new Font("Georgia", Px(14), FontStyle.Italic, GraphicsUnit.Pixel);
            Font = uiFont;

            var ext = stroke.ExtendedProperties;
            savedText = (string)ext[Root.TEXT_GUID].Data;
            savedFont = (string)ext[Root.TEXTFONT_GUID].Data;
            savedSize = (double)ext[Root.TEXTFONTSIZE_GUID].Data;
            savedStyle = (FontStyle)(int)ext[Root.TEXTFONTSTYLE_GUID].Data;
            savedAttributes = stroke.DrawingAttributes.Clone();
            savedFrame = ext.Contains(Root.ISSTROKE_GUID);
            savedWhite = ext.Contains(Root.ISFILLEDWHITE_GUID);
            savedBlack = ext.Contains(Root.ISFILLEDBLACK_GUID);

            fontName = savedFont;
            fontSize = savedSize;
            style = savedStyle;
            framed = savedFrame;
            background = savedWhite ? 1 : savedBlack ? 2 : 0;
            if (isNew)
            {
                // A clean, legible default for the board instead of ppInk's boxed Comic Sans.
                fontName = DefaultFont;
                if (root.ClassroomTextSize > 0) fontSize = root.ClassroomTextSize;
                style = root.ClassroomTextStyle;
                background = root.ClassroomTextBackground;
                framed = root.ClassroomTextFrame;
            }

            box = new TextBox
            {
                Multiline = true, AcceptsReturn = true, AcceptsTab = false, WordWrap = true,
                ScrollBars = ScrollBars.None, BorderStyle = BorderStyle.None,
                BackColor = Field, ForeColor = ClassroomButton.TextColor, Font = boxFont,
                Text = isNew ? "" : savedText.Replace("\r\n", "\n").Replace("\n", "\r\n")
            };
            box.TextChanged += (s, e) => Apply();
            box.KeyDown += BoxKeyDown;
            Controls.Add(box);

            smaller = Button("A−", "Letra más pequeña (Ctrl + −)", () => ChangeSize(-1));
            sizeLabel = new Label { ForeColor = ClassroomButton.TextColor, BackColor = Panel, TextAlign = ContentAlignment.MiddleCenter, Font = uiFont };
            Controls.Add(sizeLabel);
            bigger = Button("A+", "Letra más grande (Ctrl + +)", () => ChangeSize(1));
            bold = Button("N", "Negrita (Ctrl + N)", () => Toggle(FontStyle.Bold));
            bold.Font = boldFont;
            italic = Button("K", "Cursiva (Ctrl + K)", () => Toggle(FontStyle.Italic));
            italic.Font = italicFont;

            colors = new ClassroomButton[5];
            for (int i = 0; i < colors.Length; i++)
            {
                int slot = i;
                colors[i] = Button("", "Color " + (i + 1), () => SetColor(ClassroomPalette.InkColor(root.Surface, slot)));
                colors[i].Swatch = ClassroomPalette.InkColor(root.Surface, i);
            }
            bgNone = Button("Sin fondo", "El texto va directo sobre la pizarra", () => SetBackground(0));
            bgLight = Button("Claro", "Fondo claro detrás del texto", () => SetBackground(1));
            bgDark = Button("Oscuro", "Fondo oscuro detrás del texto", () => SetBackground(2));
            frame = Button("Recuadro", "Línea alrededor del texto", () => { framed = !framed; Apply(); });

            hint = new Label
            {
                ForeColor = Color.FromArgb(150, 178, 204), BackColor = Panel, Font = new Font("Segoe UI", Px(11.5f), FontStyle.Regular, GraphicsUnit.Pixel),
                Text = "Enter inserta  ·  Mayús + Enter nueva línea  ·  Esc cancela", AutoEllipsis = true
            };
            Controls.Add(hint);
            remove = Button("Eliminar", "Quita este texto de la pizarra", () => { DialogResult = DialogResult.Abort; Close(); });
            remove.Visible = !isNew;
            cancel = Button("Cancelar", "Esc", () => { DialogResult = DialogResult.Cancel; Close(); });
            insert = Button(isNew ? "Insertar" : "Listo", "Enter", Commit);
            insert.SelectedState = true;

            LayoutEditor();
            Place(anchor);
            Apply();
        }

        private static float DeviceDpiFor(Point p)
        {
            try
            {
                IntPtr monitor = MonitorFromPoint(p, 2);
                if (GetDpiForMonitor(monitor, 0, out uint x, out _) == 0 && x > 0) return x;
            }
            catch { }
            return 96f;
        }

        private int Px(float logical) => (int)Math.Round(logical * scale);

        private ClassroomButton Button(string text, string tip, Action action)
        {
            var b = new ClassroomButton(text, "") { BackColor = Panel, Font = uiFont };
            b.Click += (s, e) => { action(); box.Focus(); };
            tips.SetToolTip(b, tip);
            Controls.Add(b);
            return b;
        }

        private void LayoutEditor()
        {
            int pad = Px(14), gap = Px(6), row = Px(32);
            int width = Px(560);
            int x = pad, y = pad;
            box.SetBounds(x + Px(10), y + Px(8), width - 2 * pad - Px(20), Px(84));
            y += Px(100) + gap;

            smaller.SetBounds(x, y, Px(40), row); x += Px(40);
            sizeLabel.SetBounds(x, y, Px(38), row); x += Px(38);
            bigger.SetBounds(x, y, Px(40), row); x += Px(40) + Px(10);
            bold.SetBounds(x, y, Px(34), row); x += Px(34) + Px(2);
            italic.SetBounds(x, y, Px(34), row); x += Px(34) + Px(12);
            foreach (var c in colors) { c.SetBounds(x, y, Px(28), row); x += Px(28); }

            x = pad; y += row + gap;
            bgNone.SetBounds(x, y, Px(86), row); x += Px(86) + Px(2);
            bgLight.SetBounds(x, y, Px(62), row); x += Px(62) + Px(2);
            bgDark.SetBounds(x, y, Px(70), row); x += Px(70) + Px(10);
            frame.SetBounds(x, y, Px(90), row);

            y += row + Px(10);
            int buttons = Px(96);
            insert.SetBounds(width - pad - buttons, y, buttons, Px(34));
            cancel.SetBounds(insert.Left - gap - buttons, y, buttons, Px(34));
            remove.SetBounds(cancel.Left - gap - Px(86), y, Px(86), Px(34));
            hint.SetBounds(pad, y, (remove.Visible ? remove.Left : cancel.Left) - pad - gap, Px(34));
            hint.TextAlign = ContentAlignment.MiddleLeft;
            y += Px(34) + pad;
            ClientSize = new Size(width, y);
            using (var path = ClassroomButton.Rounded(new Rectangle(0, 0, Width, Height), Px(14)))
                Region = new Region(path);
        }

        /// <summary>Above the text if there is room, otherwise below it; always on the same screen.</summary>
        private void Place(Point anchor)
        {
            Rectangle work = Screen.FromPoint(anchor).WorkingArea;
            int gap = Px(14);
            int x = anchor.X - Px(10);
            int y = anchor.Y - Height - gap;
            if (y < work.Top)
                y = anchor.Y + (int)(fontSize * scale * 1.8) + gap;
            Location = new Point(Math.Max(work.Left, Math.Min(work.Right - Width, x)),
                                 Math.Max(work.Top, Math.Min(work.Bottom - Height, y)));
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Activate();
            box.Focus();
            box.SelectionStart = box.TextLength;
            if (!isNew) box.SelectAll();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var bounds = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var path = ClassroomButton.Rounded(bounds, Px(14)))
            using (var edge = new Pen(Color.FromArgb(120, 170, 196), Math.Max(1, scale)))
                g.DrawPath(edge, path);
            var field = new Rectangle(box.Left - Px(10), box.Top - Px(8), box.Width + Px(20), box.Height + Px(16));
            using (var path = ClassroomButton.Rounded(field, Px(10)))
            using (var fill = new SolidBrush(Field))
            using (var edge = new Pen(ContainsFocus ? ClassroomButton.Accent : Color.FromArgb(70, 100, 125), Math.Max(1, scale * 1.2f)))
            {
                g.FillPath(fill, path);
                g.DrawPath(edge, path);
            }
        }

        private void BoxKeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter && !e.Shift && !e.Control && !e.Alt)
            {
                e.SuppressKeyPress = true;
                Commit();
            }
            else if (e.KeyCode == Keys.Escape)
            {
                e.SuppressKeyPress = true;
                DialogResult = DialogResult.Cancel;
                Close();
            }
            else if (e.Control && (e.KeyCode == Keys.N || e.KeyCode == Keys.B)) { e.SuppressKeyPress = true; Toggle(FontStyle.Bold); }
            else if (e.Control && (e.KeyCode == Keys.K || e.KeyCode == Keys.I)) { e.SuppressKeyPress = true; Toggle(FontStyle.Italic); }
            else if (e.Control && (e.KeyCode == Keys.Oemplus || e.KeyCode == Keys.Add)) { e.SuppressKeyPress = true; ChangeSize(1); }
            else if (e.Control && (e.KeyCode == Keys.OemMinus || e.KeyCode == Keys.Subtract)) { e.SuppressKeyPress = true; ChangeSize(-1); }
            else if (e.Control && e.KeyCode == Keys.A) { e.SuppressKeyPress = true; box.SelectAll(); }
        }

        private void Commit()
        {
            if (box.Text.Trim().Length == 0)
            {
                // Nothing written: a new text is simply not created; an edited one is removed.
                DialogResult = isNew ? DialogResult.Cancel : DialogResult.Abort;
                Close();
                return;
            }
            Apply();
            root.ClassroomTextSize = fontSize;
            root.ClassroomTextStyle = style;
            root.ClassroomTextBackground = background;
            root.ClassroomTextFrame = framed;
            DialogResult = DialogResult.OK;
            Close();
        }

        private void ChangeSize(int steps)
        {
            double next = steps > 0 ? fontSize * 1.2 : fontSize / 1.2;
            fontSize = Math.Max(8, Math.Min(240, Math.Round(next)));
            Apply();
        }

        private void Toggle(FontStyle flag)
        {
            style ^= flag;
            Apply();
        }

        private void SetBackground(int value)
        {
            background = value;
            Apply();
        }

        private void SetColor(Color color)
        {
            var attributes = stroke.DrawingAttributes.Clone();
            attributes.Color = color;
            stroke.DrawingAttributes = attributes;
            Apply();
        }

        private static void Set(ExtendedProperties properties, Guid id, object value)
        {
            if (properties.Contains(id)) properties.Remove(id);
            properties.Add(id, value);
        }

        private static void Flag(ExtendedProperties properties, Guid id, bool on)
        {
            if (on) Set(properties, id, true);
            else if (properties.Contains(id)) properties.Remove(id);
        }

        /// <summary>Writes the current choices into the stroke and redraws the board (live preview).</summary>
        private void Apply()
        {
            var ext = stroke.ExtendedProperties;
            string text = box.Text.Length == 0 ? " " : box.Text;
            Set(ext, Root.TEXT_GUID, text);
            Set(ext, Root.TEXTFONT_GUID, fontName);
            Set(ext, Root.TEXTFONTSIZE_GUID, fontSize);
            Set(ext, Root.TEXTFONTSTYLE_GUID, (int)style);
            Flag(ext, Root.ISFILLEDWHITE_GUID, background == 1);
            Flag(ext, Root.ISFILLEDBLACK_GUID, background == 2);
            Flag(ext, Root.ISSTROKE_GUID, framed);
            Redraw();
            RefreshControls();
        }

        private void Redraw()
        {
            if (!stroke.ExtendedProperties.Contains(Root.ISTAG_GUID))
                root.FormCollection.ComputeTextBoxSize(ref stroke);
            root.FormDisplay.ClearCanvus();
            root.FormDisplay.DrawStrokes();
            root.FormDisplay.UpdateFormDisplay(true);
        }

        private void RefreshControls()
        {
            sizeLabel.Text = ((int)Math.Round(fontSize)).ToString();
            bold.SelectedState = (style & FontStyle.Bold) != 0;
            italic.SelectedState = (style & FontStyle.Italic) != 0;
            bgNone.SelectedState = background == 0;
            bgLight.SelectedState = background == 1;
            bgDark.SelectedState = background == 2;
            frame.SelectedState = framed;
            int argb = stroke.DrawingAttributes.Color.ToArgb();
            foreach (var c in colors)
                c.SelectedState = c.Swatch.ToArgb() == argb;
            Invalidate();
        }

        /// <summary>Puts the stroke back exactly as it was (Cancelar on an existing text).</summary>
        internal void Restore()
        {
            var ext = stroke.ExtendedProperties;
            Set(ext, Root.TEXT_GUID, savedText);
            Set(ext, Root.TEXTFONT_GUID, savedFont);
            Set(ext, Root.TEXTFONTSIZE_GUID, savedSize);
            Set(ext, Root.TEXTFONTSTYLE_GUID, (int)savedStyle);
            Flag(ext, Root.ISFILLEDWHITE_GUID, savedWhite);
            Flag(ext, Root.ISFILLEDBLACK_GUID, savedBlack);
            Flag(ext, Root.ISSTROKE_GUID, savedFrame);
            stroke.DrawingAttributes = savedAttributes;
            Redraw();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            if (DialogResult == DialogResult.Cancel && !isNew)
                Restore();
            base.OnFormClosed(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                tips.Dispose();
                boxFont.Dispose();
                boldFont.Dispose();
                italicFont.Dispose();
                hint.Font?.Dispose();
                uiFont.Dispose();
            }
            base.Dispose(disposing);
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern IntPtr MonitorFromPoint(Point pt, uint flags);
        [System.Runtime.InteropServices.DllImport("shcore.dll")]
        private static extern int GetDpiForMonitor(IntPtr monitor, int type, out uint dpiX, out uint dpiY);
    }
}
