using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace gInk
{
    /// <summary>
    /// Keyboard shortcuts of the Aula Ink bar. While a tool is active the board has the keyboard,
    /// so single keys work (they are read on the board's 20 ms tick). Esc always leaves the tool
    /// and goes back to Cursor. Three Ctrl + Alt shortcuts are global, so they also work from
    /// PowerPoint while Cursor is on.
    /// </summary>
    internal static class ClassroomShortcuts
    {
        internal sealed class Binding
        {
            internal string Id, Label, Section;
            internal Keys Key;
            internal bool Ctrl, Shift;
            internal string Display;
        }

        internal const int GlobalCursor = 10, GlobalPen = 11, GlobalFocus = 12;

        /// <summary>Global shortcuts (RegisterHotKey). Ctrl + Alt letters that type nothing on Spanish keyboards.</summary>
        internal static readonly (int Id, Keys Key, string Display, string Label)[] Globals =
        {
            (GlobalCursor, Keys.C, "Ctrl + Alt + C", "Cursor ⇄ seguir dibujando"),
            (GlobalPen, Keys.L, "Ctrl + Alt + L", "Lápiz, desde cualquier programa"),
            (GlobalFocus, Keys.F, "Ctrl + Alt + F", "Poner o quitar el Foco"),
        };

        internal static readonly List<Binding> All = new List<Binding>();

        static ClassroomShortcuts()
        {
            Add("Herramientas", "pen", "Lápiz", Keys.L);
            Add("Herramientas", "highlight", "Resaltar", Keys.R);
            Add("Herramientas", "eraser", "Borrador", Keys.B);
            Add("Herramientas", "text", "Texto", Keys.T);
            Add("Herramientas", "move", "Mover", Keys.V);
            Add("Formas", "line", "Línea", Keys.L, shift: true);
            Add("Formas", "arrow", "Flecha", Keys.A, shift: true);
            Add("Formas", "rect", "Rectángulo", Keys.R, shift: true);
            Add("Formas", "ellipse", "Círculo / elipse", Keys.C, shift: true);
            Add("Formas", "poly", "Polilínea", Keys.P, shift: true);
            Add("Formas", "number", "Numerar", Keys.N, shift: true);
            for (int i = 0; i < 5; i++)
                Add("Color y grosor", "color" + i, "Color " + (i + 1), Keys.D1 + i, display: (i + 1).ToString());
            Add("Color y grosor", "colorCustom", "Otro color", Keys.C);
            Add("Color y grosor", "wider", "Más grueso", Keys.Oemplus, display: "+");
            Add("Color y grosor", "wider", "Más grueso", Keys.Add, display: null);
            Add("Color y grosor", "thinner", "Más fino", Keys.OemMinus, display: "−");
            Add("Color y grosor", "thinner", "Más fino", Keys.Subtract, display: null);
            Add("Fondo", "desktop", "Escritorio", Keys.E);
            Add("Fondo", "dark", "Pizarra oscura", Keys.O);
            Add("Fondo", "white", "Pizarra blanca", Keys.W);
            Add("Página", "undo", "Deshacer", Keys.Z, ctrl: true);
            Add("Página", "redo", "Rehacer", Keys.Y, ctrl: true);
            Add("Página", "redo", "Rehacer", Keys.Z, ctrl: true, shift: true, display: null);
            Add("Página", "deleteSelection", "Borrar lo seleccionado", Keys.Delete, display: "Supr");
            Add("Página", "clear", "Borrar toda la página", Keys.Delete, ctrl: true, display: "Ctrl + Supr");
            Add("Página", "pageNext", "Página siguiente", Keys.Right, ctrl: true, display: "Ctrl + →");
            Add("Página", "pagePrev", "Página anterior", Keys.Left, ctrl: true, display: "Ctrl + ←");
            Add("Página", "save", "Guardar trazos", Keys.S, ctrl: true);
            Add("Página", "open", "Abrir trazos", Keys.O, ctrl: true);
            Add("Página", "capture", "Capturar una región", Keys.K);
            Add("Ver y mover", "focus", "Foco rectangular (poner / quitar)", Keys.F);
            Add("Ver y mover", "focusCircle", "Foco circular", Keys.F, shift: true);
            Add("Ver y mover", "magnifier", "Lupa", Keys.M);
            Add("Ver y mover", "zoomArea", "Ampliar una zona", Keys.Z);
            Add("Ver y mover", "select", "Seleccionar y mover (lazo)", Keys.S);
            Add("Ver y mover", "moveStroke", "Mover un trazo", Keys.M, shift: true);
            Add("Ver y mover", "copyStroke", "Copiar un trazo", Keys.D, shift: true);
            Add("Ver y mover", "pan", "Desplazar la página", Keys.H);
            Add("Ver y mover", "editStroke", "Cambiar color o grosor de un trazo", Keys.E, shift: true);
            Add("Ver y mover", "images", "Imágenes y sellos", Keys.I);
            Add("Barra", "help", "Atajos de teclado", Keys.F1);
            Add("Barra", "orientation", "Barra horizontal / vertical", Keys.O, ctrl: true, shift: true);
            Add("Barra", "collapse", "Plegar o desplegar la barra", Keys.B, ctrl: true, shift: true);
            Add("Barra", "settings", "Configuración", Keys.Oemcomma, ctrl: true, display: "Ctrl + ,");
        }

        private static void Add(string section, string id, string label, Keys key, bool ctrl = false, bool shift = false, string display = "")
        {
            if (display == "")
                display = (ctrl ? "Ctrl + " : "") + (shift ? "Mayús + " : "") + KeyName(key);
            All.Add(new Binding { Section = section, Id = id, Label = label, Key = key, Ctrl = ctrl, Shift = shift, Display = display });
        }

        private static string KeyName(Keys key)
        {
            if (key >= Keys.D0 && key <= Keys.D9) return ((int)(key - Keys.D0)).ToString();
            switch (key)
            {
                case Keys.Delete: return "Supr";
                case Keys.Left: return "←";
                case Keys.Right: return "→";
                default: return key.ToString();
            }
        }

        /// <summary>Text shown in tooltips and menus, e.g. "L" or "Mayús + R".</summary>
        internal static string Of(string id)
        {
            var labels = All.Where(b => b.Id == id && b.Display != null).Select(b => b.Display).Distinct().ToArray();
            return labels.Length == 0 ? "" : string.Join(" / ", labels);
        }

        // ----- polling (board has the keyboard) -----

        private static readonly Dictionary<Keys, bool> down = new Dictionary<Keys, bool>();

        [DllImport("user32.dll")]
        private static extern short GetKeyState(int key);

        private static bool Pressed(Keys key) => (GetKeyState((int)key) & 0x8000) != 0;

        /// <summary>Reads the keyboard once and runs the shortcut of each key that has just been pressed.</summary>
        internal static void Poll(ClassroomToolbar bar)
        {
            bool ctrl = Pressed(Keys.ControlKey), shift = Pressed(Keys.ShiftKey), alt = Pressed(Keys.Menu);
            foreach (Keys key in All.Select(b => b.Key).Distinct())
            {
                bool now = Pressed(key);
                down.TryGetValue(key, out bool before);
                down[key] = now;
                if (!now || before || alt || bar == null)
                    continue;
                Binding match = All.FirstOrDefault(b => b.Key == key && b.Ctrl == ctrl && b.Shift == shift);
                if (match != null)
                    bar.RunShortcut(match.Id);
            }
        }

        /// <summary>Forget held keys (after a dialog), so a key still down does not fire again.</summary>
        internal static void Reset()
        {
            foreach (Keys key in All.Select(b => b.Key).Distinct())
                down[key] = Pressed(key);
        }
    }
}
