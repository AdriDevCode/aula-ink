using System;
using System.Drawing;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace gInk
{
    /// <summary>
    /// Restyles ppInk's original dialogs (Imágenes y sellos, Configuración) so they match Aula Ink:
    /// Segoe UI, flat buttons with an accent default button, flat fields, and a dark or light look.
    /// Layout and behavior are untouched.
    /// </summary>
    internal static class ClassroomTheme
    {
        private static readonly ConditionalWeakTable<Form, object> Done = new ConditionalWeakTable<Form, object>();

        private sealed class Palette
        {
            internal Color Back, Field, Text, Muted, Border, Button, ButtonHover, Accent, AccentText;
        }

        private static readonly Palette Dark = new Palette
        {
            Back = Color.FromArgb(26, 37, 52), Field = Color.FromArgb(15, 23, 34), Text = Color.FromArgb(235, 244, 253),
            Muted = Color.FromArgb(160, 185, 205), Border = Color.FromArgb(70, 100, 125), Button = Color.FromArgb(40, 56, 74),
            ButtonHover = Color.FromArgb(53, 82, 105), Accent = Color.FromArgb(62, 118, 152), AccentText = Color.White
        };

        private static readonly Palette Light = new Palette
        {
            Back = Color.FromArgb(248, 250, 252), Field = Color.White, Text = Color.FromArgb(24, 32, 44),
            Muted = Color.FromArgb(90, 104, 120), Border = Color.FromArgb(203, 213, 225), Button = Color.White,
            ButtonHover = Color.FromArgb(232, 240, 248), Accent = Color.FromArgb(37, 99, 160), AccentText = Color.White
        };

        internal static void Apply(Form form, bool dark)
        {
            if (form == null || form.IsDisposed || Done.TryGetValue(form, out _))
                return;
            Done.Add(form, null);
            var p = dark ? Dark : Light;
            form.SuspendLayout();
            form.BackColor = p.Back;
            form.ForeColor = p.Text;
            Restyle(form, form, p, dark);
            form.ResumeLayout(true);
            if (form.IsHandleCreated) DarkTitle(form, dark);
            else form.HandleCreated += (s, e) => DarkTitle(form, dark);
        }

        private static void Restyle(Form form, Control parent, Palette p, bool dark)
        {
            foreach (Control c in parent.Controls)
            {
                ModernFont(c);
                switch (c)
                {
                    case Button b:
                        b.FlatStyle = FlatStyle.Flat;
                        bool primary = form.AcceptButton == b;
                        b.BackColor = primary ? p.Accent : p.Button;
                        b.ForeColor = primary ? p.AccentText : p.Text;
                        b.FlatAppearance.BorderColor = primary ? p.Accent : p.Border;
                        b.FlatAppearance.MouseOverBackColor = primary ? ControlPaint.Light(p.Accent, .2f) : p.ButtonHover;
                        b.FlatAppearance.BorderSize = 1;
                        b.Cursor = Cursors.Default;
                        break;
                    case TextBox t:
                        t.BorderStyle = BorderStyle.FixedSingle;
                        t.BackColor = p.Field;
                        t.ForeColor = p.Text;
                        break;
                    case ComboBox cb:
                        cb.FlatStyle = FlatStyle.Flat;
                        cb.BackColor = p.Field;
                        cb.ForeColor = p.Text;
                        break;
                    case NumericUpDown n:
                        n.BorderStyle = BorderStyle.FixedSingle;
                        n.BackColor = p.Field;
                        n.ForeColor = p.Text;
                        break;
                    case CheckBox ch:
                        if (dark) ch.FlatStyle = FlatStyle.Flat;
                        ch.ForeColor = ch.Enabled ? p.Text : p.Muted;
                        break;
                    case RadioButton r:
                        if (dark) r.FlatStyle = FlatStyle.Flat;
                        r.ForeColor = p.Text;
                        break;
                    case ListView lv:
                        lv.BackColor = p.Field;
                        lv.ForeColor = p.Text;
                        lv.BorderStyle = BorderStyle.FixedSingle;
                        break;
                    case TabPage tp:
                        tp.BackColor = p.Back;
                        tp.ForeColor = p.Text;
                        break;
                    case GroupBox gb:
                        gb.ForeColor = p.Muted;
                        gb.BackColor = p.Back;
                        break;
                    case Label l:
                        l.ForeColor = p.Text;
                        if (l.BackColor != Color.Transparent) l.BackColor = p.Back;
                        break;
                    case Panel pn:
                        pn.BackColor = p.Back;
                        break;
                }
                if (c.HasChildren)
                    Restyle(form, c, p, dark);
            }
        }

        /// <summary>The old dialogs use Microsoft Sans Serif: switch to Segoe UI at the same size.</summary>
        private static void ModernFont(Control c)
        {
            Font f = c.Font;
            if (f != null && (f.Name == "Microsoft Sans Serif" || f.Name == "Tahoma"))
                c.Font = new Font("Segoe UI", f.Size, f.Style, f.Unit);
        }

        private static void DarkTitle(Form form, bool dark)
        {
            try
            {
                int on = dark ? 1 : 0;
                DwmSetWindowAttribute(form.Handle, 20, ref on, sizeof(int)); // DWMWA_USE_IMMERSIVE_DARK_MODE
            }
            catch { }
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
    }
}
