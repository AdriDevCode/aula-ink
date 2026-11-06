using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace gInk
{
    public sealed class ClassroomToolbar : Form
    {
        private const double GlassOpacity = .94;
        private readonly Root root;
        private readonly ToolTip tips;
        private readonly ClassroomButton[] modes;
        private readonly ClassroomButton[] swatches;
        private readonly ClassroomButton[] actions;
        private readonly ClassroomButton grip;
        private readonly ClassroomButton hide;
        private readonly ClassroomButton width;
        private readonly ClassroomButton colorPicker;
        private readonly ClassroomButton restore;
        private readonly ClassroomButton orientation;
        private readonly Timer refresh;
        private readonly Timer fade;
        private readonly Timer reveal;
        private readonly Dictionary<string, Bitmap> menuImages = new Dictionary<string, Bitmap>();
        private ContextMenuStrip popup;
        private ClassroomToast toast;
        private float toastScale;
        private bool dragging;
        private bool positionChosen;
        private bool collapsed;
        private bool vertical;
        private bool hiddenByShortcut;
        private bool eraserHintShown;
        private int modalDepth;
        private DateTime quietUntil = DateTime.MinValue;
        private Point dragOrigin;
        private Point windowOrigin;
        private Rectangle topBar;
        private Rectangle bottomBar;
        private float scale = 1;
        private Font barFont;
        private readonly Font menuFont = new Font("Segoe UI", 9.5f);
        private readonly Font menuHeaderFont = new Font("Segoe UI Semibold", 8.5f);
        private static readonly int[] Widths = { 2, 4, 6, 9, 13 };
        private static readonly (string Name, int Size)[] EraserSizes = { ("Pequeño", 14), ("Mediano", 28), ("Grande", 56), ("Muy grande", 100) };
        // Cursor, Lápiz, Resaltar, Borrador, Formas, Texto, Deshacer, Rehacer, Borrar todo, Más, Ayuda
        private static readonly int[] CompactActions = { 34, 62, 34, 34, 34, 34, 34, 34, 34, 34, 34 };
        private static readonly int[] ModeWidths = { 89, 74, 70 };
        private static readonly int[] ShapeTools =
        {
            Tools.Line, Tools.Poly, Tools.Rect, Tools.Oval, Tools.StartArrow, Tools.EndArrow, Tools.NumberTag
        };

        private const int ActCursor = 0, ActPen = 1, ActHighlight = 2, ActEraser = 3, ActShapes = 4, ActText = 5,
            ActUndo = 6, ActRedo = 7, ActClear = 8, ActMore = 9, ActHelp = 10;

        private FormCollection Canvas => root.FormCollection;

        /// <summary>True while a menu or dialog of the bar is open: its keys are not board shortcuts.</summary>
        internal bool BlocksHotkeys => modalDepth > 0 || (popup != null && !popup.IsDisposed && popup.Visible) || DateTime.Now < quietUntil;

        internal ClassroomToolbar(Root root)
        {
            this.root = root;
            Name = "ClassroomToolbar";
            Text = "Aula Ink";
            AccessibleName = "Barra Aula Ink";
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            DoubleBuffered = true;
            AutoScaleMode = AutoScaleMode.None;
            StartPosition = FormStartPosition.Manual;
            BackColor = Color.FromArgb(26, 37, 52);
            Opacity = GlassOpacity;
            Icon = root.trayIcon.Icon;
            tips = new ToolTip { InitialDelay = 420, ReshowDelay = 120, AutoPopDelay = 8000, ShowAlways = true };

            modes = new[]
            {
                Button("Escritorio", "screen", "Dibuja sobre PowerPoint, un PDF o el navegador.", () => Canvas.SetClassroomSurface(ClassroomSurface.Desktop)),
                Button("Oscura", "moon", "Abre la pizarra oscura y adapta los colores.", () => Canvas.SetClassroomSurface(ClassroomSurface.Dark)),
                Button("Blanca", "sun", "Abre la pizarra blanca y adapta los colores.", () => Canvas.SetClassroomSurface(ClassroomSurface.White))
            };
            string[] colors = { "Tinta principal", "Azul", "Rojo", "Verde", "Ámbar" };
            swatches = colors.Select((name, index) => Button(name, "", "Usar " + name.ToLowerInvariant() + ".", () => PickColor(index))).ToArray();
            colorPicker = Button("Color", "", "Abre el selector de color personalizado.", ShowColorPicker);
            colorPicker.InlineSwatch = true;
            width = Button("Grosor", "", "Ajusta el ancho del trazo.", ShowWidths);
            width.HasMenu = true;

            grip = Button("Mover barra", "grip", "Arrastra para mover la barra.", null);
            grip.Compact = true;
            grip.Cursor = Cursors.SizeAll;
            grip.TabStop = false;
            grip.MouseDown += (sender, args) =>
            {
                if (args.Button != MouseButtons.Left) return;
                dragging = true;
                dragOrigin = Cursor.Position;
                windowOrigin = Location;
                grip.Capture = true;
                toast?.Dismiss();
            };
            grip.MouseMove += (sender, args) =>
            {
                if (!dragging) return;
                Point cursor = Cursor.Position;
                Location = new Point(windowOrigin.X + cursor.X - dragOrigin.X, windowOrigin.Y + cursor.Y - dragOrigin.Y);
            };
            grip.MouseUp += (sender, args) =>
            {
                if (!dragging) return;
                dragging = false;
                grip.Capture = false;
                positionChosen = true;
                LayoutBar();
            };
            grip.MouseCaptureChanged += (sender, args) => { if (!grip.Capture) dragging = false; };

            actions = new[]
            {
                Button("Cursor", "cursor", "Vuelve al escritorio y deja pasar los clics a la aplicación de debajo. Tócalo otra vez para seguir dibujando.", CanvasAction(c => c.ToggleClassroomPointer())),
                Button("Lápiz", "pen", "Dibuja a mano alzada con ratón o lápiz digital.", () => Canvas.RestoreClassroomPen(false)),
                Button("Resaltar", "highlight", "Marca texto con tinta ancha y translúcida.", () => Canvas.RestoreClassroomPen(true)),
                Button("Borrador", "eraser", "Arrastra el círculo sobre la tinta para borrarla. Toca otra vez Borrador (o clic derecho) para el tamaño, el modo y borrar toda la página.", EraserClicked),
                Button("Formas", "shapes", "Línea, flecha, rectángulo, elipse, polilínea y numeración. Arrastra con el botón derecho para dibujar desde el centro.", ShowShapes),
                Button("Texto", "text", "Haz clic donde quieras escribir, escribe y pulsa Enter.", () => Canvas.SelectClassroomTool(Tools.txtLeftAligned)),
                Button("Deshacer", "undo", "Revierte el último cambio de la página" + Shortcut(root.Hotkey_Undo) + ".", CanvasAction(c => c.ClassroomUndo())),
                Button("Rehacer", "redo", "Recupera lo que deshiciste" + Shortcut(root.Hotkey_Redo) + ".", CanvasAction(c => c.ClassroomRedo())),
                Button("Borrar todo", "trash", "Vacía la página de una vez. Deshacer la recupera.", ClearPage),
                Button("Más", "more", "Páginas, capturas, archivos, ajustes y herramientas avanzadas.", ShowMore),
                Button("Ayuda", "help", "Consulta qué hace cada herramienta y sus atajos.", ShowHelp)
            };
            actions[ActEraser].HasMenu = true;
            actions[ActShapes].HasMenu = true;
            actions[ActEraser].MouseUp += (sender, args) =>
            {
                if (args.Button == MouseButtons.Right && !Canvas.IC.CollectingInk)
                    ShowEraserMenu();
            };
            hide = Button("Minimizar barra", "hide", "Pliega las herramientas y deja la pizarra a la vista.", () => SetCollapsed(true));
            hide.Compact = true;
            restore = Button("Aula Ink", "restore", "Maximiza la barra y recupera las herramientas.", () => SetCollapsed(false));
            restore.AccessibleName = "Maximizar barra";
            orientation = Button("Cambiar orientación", "orientation", "Alterna entre barra horizontal y vertical.", () =>
            {
                vertical = !vertical;
                toast?.Dismiss();
                LayoutBar();
                Reveal(.7);
            });
            orientation.Compact = true;

            fade = new Timer { Interval = 15 };
            fade.Tick += (sender, args) =>
            {
                if (popup == null || popup.IsDisposed || !popup.Visible) { fade.Stop(); return; }
                popup.Opacity = Math.Min(1, popup.Opacity + .16);
                if (popup.Opacity >= 1) fade.Stop();
            };
            reveal = new Timer { Interval = 15 };
            reveal.Tick += (sender, args) =>
            {
                Opacity = Math.Min(GlassOpacity, Opacity + .06);
                if (Opacity >= GlassOpacity) reveal.Stop();
            };
            refresh = new Timer { Interval = 80 };
            refresh.Tick += (sender, args) =>
            {
                if (!Canvas.Visible || root.LegacyToolbar || root.AlwaysHideToolbar || hiddenByShortcut) { Hide(); return; }
                if (root.Snapping > 0 || root.UponTakingSnap)
                {
                    CloseMenu();
                    if (Visible) Hide();
                    return;
                }
                if (!Visible) ShowForCanvas();
                RefreshState();
                // Safety net: the bar must never keep the input while a drawing tool is active.
                if (Form.ActiveForm == this && (popup == null || popup.IsDisposed || !popup.Visible))
                    HandInputToBoard();
            };
            VisibleChanged += (sender, args) =>
            {
                if (Visible) return;
                CloseMenu();
                toast?.Dismiss();
            };
        }

        protected override bool ShowWithoutActivation => true;
        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                // WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE: clicking the bar must never take the focus.
                // When it did, the first press on the board after any button (color, Borrador,
                // Formas...) only re-activated the board and was lost, which felt like a delay.
                // It also keeps PowerPoint's keyboard focus while Cursor is on.
                cp.ExStyle |= 0x80 | 0x08000000;
                return cp;
            }
        }

        protected override void WndProc(ref Message m)
        {
            const int WM_MOUSEACTIVATE = 0x0021, MA_NOACTIVATE = 3;
            if (m.Msg == WM_MOUSEACTIVATE)
            {
                m.Result = (IntPtr)MA_NOACTIVATE;
                return;
            }
            base.WndProc(ref m);
        }

        /// <summary>
        /// After a bar action that leaves a drawing tool active, the board must own the input so the
        /// very next press draws or erases. In Cursor mode nothing is touched (PowerPoint keeps it).
        /// </summary>
        private void HandInputToBoard()
        {
            if (root.PointerMode || modalDepth > 0 || Canvas == null || !Canvas.Visible || Canvas.IsDisposed)
                return;
            if (Form.ActiveForm != Canvas)
                Canvas.Activate();
        }

        private static string Shortcut(Hotkey key) => key != null && key.Key != 0 ? " (" + key + ")" : "";

        private static bool Motion
        {
            get
            {
                try { return System.Windows.SystemParameters.ClientAreaAnimation; }
                catch { return true; }
            }
        }

        /// <summary>Soft fade back to the glass opacity after the bar changes shape.</summary>
        private void Reveal(double from)
        {
            if (!Motion) { Opacity = GlassOpacity; return; }
            Opacity = Math.Min(Opacity, from);
            reveal.Start();
        }

        internal void ShowForCanvas()
        {
            refresh.Start();
            if (hiddenByShortcut || root.AlwaysHideToolbar || root.Snapping > 0 || root.UponTakingSnap || !Canvas.Visible)
                return;
            LayoutBar();
            if (!Visible)
                Show(Canvas);
            RefreshState();
        }

        internal void Suspend()
        {
            refresh.Stop();
            reveal.Stop();
            Opacity = GlassOpacity;
            Hide();
        }

        internal void Reveal()
        {
            hiddenByShortcut = false;
            ShowForCanvas();
        }

        public void ToggleVisibility()
        {
            if (root.LegacyToolbar || root.AlwaysHideToolbar) return;
            hiddenByShortcut = !hiddenByShortcut;
            if (hiddenByShortcut)
                Suspend();
            else
                ShowForCanvas();
        }

        private void SetCollapsed(bool collapse)
        {
            collapsed = collapse;
            CloseMenu();
            toast?.Dismiss();
            LayoutBar();
            Reveal(.6);
        }

        protected override void OnDpiChanged(DpiChangedEventArgs e)
        {
            e.Cancel = true;
            base.OnDpiChanged(e);
            if (!dragging && IsHandleCreated && Visible)
                BeginInvoke(new Action(LayoutBar));
        }

        private void LayoutBar()
        {
            var display = positionChosen ? Screen.FromRectangle(Bounds) : Screen.FromPoint(Cursor.Position);
            Rectangle work = display.WorkingArea;
            if (!IsHandleCreated)
                Location = new Point(work.Left + work.Width / 2, work.Top + work.Height / 2);
            uint dpi = GetDpiForWindow(Handle);
            float dpiScale = (dpi > 0 ? (int)dpi : DeviceDpi) / 96f;
            if (barFont == null || scale != dpiScale)
            {
                scale = dpiScale;
                Font previousFont = barFont;
                barFont = new Font("Segoe UI", Px(12.5f), FontStyle.Regular, GraphicsUnit.Pixel);
                Font = barFont;
                previousFont?.Dispose();
                ClearMenuImages();
            }
            Point anchor = positionChosen ? new Point(Right, Bottom) :
                new Point(work.Right - Px(16), work.Bottom - Px(16));
            bool narrow = work.Width < Px(518);
            SuspendLayout();
            foreach (var button in modes.Concat(swatches).Concat(actions))
                button.Visible = !collapsed;
            width.Visible = !collapsed;
            colorPicker.Visible = !collapsed;
            hide.Visible = !collapsed;
            orientation.Visible = !collapsed;
            restore.Visible = collapsed;
            int height = Px(38);
            if (collapsed)
            {
                Size = new Size(Px(135), height);
                topBar = Rectangle.Empty;
                bottomBar = new Rectangle(0, 0, Width, Height - 1);
                grip.SetBounds(Px(4), Px(3), Px(26), Px(33));
                restore.SetBounds(Px(33), Px(3), Px(97), Px(33));
                ApplyBounds(anchor);
            }
            else if (vertical)
                LayoutVertical(anchor, work.Height);
            else
                LayoutHorizontal(anchor, height, narrow);
            ResumeLayout(false);
        }

        private void LayoutHorizontal(Point anchor, int height, bool narrow)
        {
            int topHeight = Px(34);
            int y = topHeight + Px(5);
            int inset = Px(5);
            int gap = Px(2);
            int shortButton = Px(24);
            int swatchWidth = Px(25);
            int colorWidth = Px(narrow ? 33 : 65);
            int widthButton = Px(44);
            int[] modeSizes = ModeWidths.Select(w => Px(narrow ? 34 : w)).ToArray();
            int[] actionSizes = CompactActions.Select(w => Px(narrow ? 32 : w)).ToArray();
            int topWidth = 2 * inset + modeSizes.Sum() + swatches.Length * swatchWidth +
                colorWidth + widthButton + gap * (modes.Length + 2);
            int bottomWidth = 2 * inset + actionSizes.Sum() + 3 * shortButton + gap * (actions.Length + 2);
            Size = new Size(Math.Max(bottomWidth, topWidth), y + height);
            topBar = new Rectangle(Width - topWidth, 0, topWidth, topHeight - 1);
            bottomBar = new Rectangle(Width - bottomWidth, y, bottomWidth, height - 1);

            int x = topBar.Left + inset;
            for (int i = 0; i < modes.Length; i++)
            {
                modes[i].Compact = narrow;
                modes[i].SetBounds(x, Px(3), modeSizes[i], Px(28));
                x += modeSizes[i] + gap;
            }
            foreach (var swatch in swatches)
            {
                swatch.SetBounds(x, Px(3), swatchWidth, Px(28));
                x += swatchWidth;
            }
            colorPicker.Compact = narrow;
            colorPicker.SetBounds(x + gap, Px(3), colorWidth, Px(28));
            width.SetBounds(colorPicker.Right + gap, Px(3), widthButton, Px(28));

            x = bottomBar.Left + inset;
            grip.SetBounds(x, y + Px(3), shortButton, Px(31));
            x += shortButton + gap;
            for (int i = 0; i < actions.Length; i++)
            {
                actions[i].Compact = narrow || CompactActions[i] == 34;
                actions[i].SetBounds(x, y + Px(3), actionSizes[i], Px(31));
                x += actionSizes[i] + gap;
            }
            orientation.SetBounds(x, y + Px(3), shortButton, Px(31));
            hide.SetBounds(orientation.Right + gap, y + Px(3), shortButton, Px(31));
            ApplyBounds(anchor);
        }

        private void LayoutVertical(Point anchor, int availableHeight)
        {
            // grip + 3 boards + 11 actions + color + width + orientation + minimize, plus the swatches
            int row = Math.Max(Px(22), Math.Min(Px(30), (availableHeight - Px(120)) / 19));
            int y = Px(4);
            int contentWidth = Px(34);
            grip.SetBounds(Px(4), y, contentWidth, row);
            y += row + Px(1);
            foreach (var button in modes.Concat(actions))
            {
                button.Compact = true;
                button.SetBounds(Px(4), y, contentWidth, row);
                y += row;
                if (button == modes[2] || button == actions[ActText] || button == actions[ActClear])
                    y += Px(3);
            }
            for (int i = 0; i < swatches.Length; i++)
                swatches[i].SetBounds(Px(4 + i % 2 * 17), y + Px(19 * (i / 2)), Px(17), Px(19));
            y += Px(58);
            colorPicker.Compact = true;
            colorPicker.SetBounds(Px(4), y, contentWidth, row);
            y += row;
            width.SetBounds(Px(4), y, contentWidth, row);
            y += row;
            orientation.SetBounds(Px(4), y, contentWidth, row);
            y += row;
            hide.SetBounds(Px(4), y, contentWidth, row);
            y += row + Px(4);
            Size = new Size(Px(42), y);
            topBar = Rectangle.Empty;
            bottomBar = new Rectangle(0, 0, Width, Height - 1);
            ApplyBounds(anchor);
        }

        private void ApplyBounds(Point anchor)
        {
            using (var main = ClassroomButton.Rounded(bottomBar, Px(13)))
            {
                var region = new Region(main);
                if (!topBar.IsEmpty)
                    using (var upper = ClassroomButton.Rounded(topBar, Px(12)))
                        region.Union(upper);
                Region previous = Region;
                Region = region;
                previous?.Dispose();
            }
            Location = new Point(anchor.X - Width, anchor.Y - Height);
            KeepOnScreen();
            Invalidate(true);
        }

        private void KeepOnScreen()
        {
            Rectangle work = Screen.FromRectangle(Bounds).WorkingArea;
            Location = new Point(
                Math.Max(work.Left, Math.Min(Left, work.Right - Width)),
                Math.Max(work.Top, Math.Min(Top, work.Bottom - Height)));
        }

        private int Px(float logical) => (int)Math.Round(logical * scale);

        [DllImport("user32.dll")]
        private static extern uint GetDpiForWindow(IntPtr window);

        private static LinearGradientBrush GlassFill(Rectangle bounds)
        {
            var brush = new LinearGradientBrush(bounds, Color.Empty, Color.Empty, LinearGradientMode.Vertical);
            brush.InterpolationColors = new ColorBlend
            {
                Colors = new[] { Color.FromArgb(52, 74, 91), Color.FromArgb(38, 53, 70),
                    Color.FromArgb(27, 42, 59), Color.FromArgb(19, 29, 44) },
                Positions = new[] { 0f, .29f, .47f, 1f }
            };
            return brush;
        }

        internal void PaintButtonBackground(Graphics graphics, Control control)
        {
            Rectangle panel = !topBar.IsEmpty && topBar.Contains(control.Bounds) ? topBar : bottomBar;
            if (panel.IsEmpty)
            {
                graphics.Clear(BackColor);
                return;
            }
            panel.Offset(-control.Left, -control.Top);
            using (var glass = GlassFill(panel))
                graphics.FillRectangle(glass, control.ClientRectangle);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            foreach (var rect in new[] { topBar, bottomBar })
            {
                if (rect.Width <= 1) continue;
                Rectangle border = new Rectangle(rect.X, rect.Y, rect.Width - 1, rect.Height - 1);
                using (var path = ClassroomButton.Rounded(border, Px(12)))
                using (var glass = GlassFill(rect))
                using (var edgeColor = new LinearGradientBrush(rect, Color.FromArgb(146, 190, 208),
                    Color.FromArgb(62, 94, 119), LinearGradientMode.Vertical))
                using (var edge = new Pen(edgeColor, Math.Max(1, scale * .75f)))
                {
                    e.Graphics.FillPath(glass, path);
                    e.Graphics.DrawPath(edge, path);
                }
            }
            if (!collapsed && !vertical && !bottomBar.IsEmpty)
            {
                // Hairlines that group the bottom row: tools · history · page.
                using (var divider = new Pen(Color.FromArgb(70, 146, 190, 208), Math.Max(1, scale * .75f)))
                    foreach (int index in new[] { ActUndo, ActMore })
                    {
                        int x = actions[index].Left - Px(1.5f);
                        e.Graphics.DrawLine(divider, x, bottomBar.Top + Px(10), x, bottomBar.Bottom - Px(10));
                    }
            }
        }

        private Action CanvasAction(Action<FormCollection> action) => () => action(Canvas);

        private ClassroomButton Button(string name, string glyph, string explanation, Action action)
        {
            var button = new ClassroomButton(name, glyph) { AccessibleDescription = explanation };
            tips.SetToolTip(button, name + " · " + explanation);
            if (action != null)
                button.Click += (sender, args) =>
                {
                    if (Canvas.IC.CollectingInk) return;
                    action();
                    RefreshState();
                    if (popup == null || popup.IsDisposed || !popup.Visible)
                        HandInputToBoard();
                };
            Controls.Add(button);
            return button;
        }

        private void PickColor(int slot) => Canvas.UseClassroomPen(slot, Canvas.ClassroomHighlighter);

        internal void RefreshState()
        {
            if (!Visible || Canvas?.IC == null) return;
            modes[0].SelectedState = Canvas.ClassroomMode == ClassroomSurface.Desktop;
            modes[1].SelectedState = Canvas.ClassroomMode == ClassroomSurface.Dark;
            modes[2].SelectedState = Canvas.ClassroomMode == ClassroomSurface.White;
            bool highlighter = Canvas.ClassroomHighlighter;
            bool customColor = root.CurrentPen >= 0 && Canvas.HasClassroomCustomColor(highlighter);
            int selectedSlot = root.CurrentPen >= 0 && !customColor ? Canvas.ClassroomSlot : -1;
            Color inkColor = Canvas.IC.DefaultDrawingAttributes.Color;
            if (colorPicker.Swatch != inkColor)
            {
                colorPicker.Swatch = inkColor;
                colorPicker.Invalidate();
            }
            colorPicker.SelectedState = customColor;
            string firstColor = highlighter ? "Resaltador claro" :
                Canvas.ClassroomMode == ClassroomSurface.Desktop ? "Negro" :
                Canvas.ClassroomMode == ClassroomSurface.Dark ? "Blanco" : "Tinta oscura";
            if (swatches[0].AccessibleName != firstColor)
            {
                swatches[0].AccessibleName = firstColor;
                tips.SetToolTip(swatches[0], firstColor + " · Tinta principal de este fondo.");
            }
            for (int i = 0; i < swatches.Length; i++)
            {
                var color = ClassroomPalette.InkColor(Canvas.ClassroomMode, i, highlighter);
                if (color != swatches[i].Swatch) { swatches[i].Swatch = color; swatches[i].Invalidate(); }
                swatches[i].SelectedState = i == selectedSlot;
            }
            actions[ActCursor].SelectedState = root.PointerMode;
            actions[ActPen].SelectedState = root.CurrentPen >= 0 && root.ToolSelected == Tools.Hand && !highlighter;
            actions[ActHighlight].SelectedState = highlighter;
            actions[ActEraser].SelectedState = root.EraserMode;
            actions[ActShapes].SelectedState = root.CurrentPen >= 0 && Array.IndexOf(ShapeTools, root.ToolSelected) >= 0;
            actions[ActText].SelectedState = root.CurrentPen >= 0 && (root.ToolSelected == Tools.txtLeftAligned || root.ToolSelected == Tools.txtRightAligned);
            actions[ActUndo].Dimmed = root.UndoDepth <= 0;
            actions[ActRedo].Dimmed = root.RedoDepth <= 0;
            actions[ActClear].Dimmed = Canvas.IC.Ink.Strokes.Count == 0;
            string widthLabel = Canvas.ClassroomWidth + " px";
            if (width.Text != widthLabel)
            {
                width.Text = widthLabel;
                width.AccessibleName = "Grosor del lápiz, " + widthLabel;
                width.Invalidate();
            }
        }

        // ----- Notices -----

        internal void Toast(string text, string detail = null, string actionLabel = null, Action action = null)
        {
            if (!Visible || IsDisposed) return;
            if (toast == null || toast.IsDisposed || toastScale != scale)
            {
                toast?.Dispose();
                toast = new ClassroomToast(scale);
                toastScale = scale;
            }
            toast.Show(this, vertical && !collapsed, text, detail, actionLabel, action);
        }

        // ----- Actions -----

        private void EraserClicked()
        {
            if (root.EraserMode)
            {
                ShowEraserMenu();
                return;
            }
            Canvas.SelectClassroomEraser();
            if (!eraserHintShown)
            {
                eraserHintShown = true;
                Toast("Borrador listo: arrastra sobre la tinta",
                    "Toca otra vez Borrador para el tamaño o para borrar toda la página.");
            }
        }

        private void ClearPage()
        {
            if (Canvas.IC.CollectingInk) return;
            if (!Canvas.ClassroomClear())
            {
                Toast("La página ya está vacía");
                return;
            }
            int mark = root.UndoP;
            RefreshState();
            Toast("Página borrada", "Si fue sin querer, recupérala.", "Deshacer", () =>
            {
                // Only while nothing else changed: otherwise Deshacer would undo something newer.
                if (root.UndoP == mark && Canvas.Visible && !Canvas.IC.CollectingInk)
                {
                    Canvas.ClassroomUndo();
                    RefreshState();
                }
            });
        }

        private void StartFocus(FocusShape shape)
        {
            bool had = Canvas.FocusKind != FocusShape.None;
            Canvas.StartClassroomFocus(shape);
            FocusHint(!had);
        }

        private void FocusHint(bool drawFirst)
        {
            if (drawFirst)
                Toast("Dibuja el área que quieres mostrar", "Arrastra con el ratón. Lo demás se tapa.");
            else
                Toast("Mueve o ajusta el foco", "Arrastra dentro para moverlo y desde los bordes para cambiar su tamaño.");
        }

        /// <summary>Called by the canvas when a new Foco area has been drawn.</summary>
        internal void FocusReady() =>
            Toast("Foco listo", "Arrástralo para moverlo. Lápiz o Cursor siguen funcionando. Esc lo quita.");

        private void GoToPage(bool next)
        {
            int before = Canvas.PageIndex;
            Canvas.ClassroomPage(next);
            if (Canvas.PageIndex != before)
                Toast("Página " + (Canvas.PageIndex + 1), Canvas.IC.Ink.Strokes.Count == 0 ? "En blanco. La anterior quedó guardada." : null);
        }

        /// <summary>Runs a dialog of the bar so its keys never reach the board shortcuts.</summary>
        private void RunModal(Action action)
        {
            modalDepth++;
            try { action(); }
            finally
            {
                modalDepth--;
                quietUntil = DateTime.Now.AddMilliseconds(400);
            }
        }

        private void ShowColorPicker()
        {
            RunModal(() =>
            {
                using (var dialog = new ColorDialog
                {
                    Color = Canvas.IC.DefaultDrawingAttributes.Color,
                    FullOpen = true,
                    AnyColor = true,
                    SolidColorOnly = true
                })
                    if (dialog.ShowDialog(this) == DialogResult.OK)
                        Canvas.UseClassroomCustomColor(dialog.Color);
            });
        }

        private void ShowWidths()
        {
            OpenMenu(width, menu =>
            {
                Header(menu, "Grosor del trazo");
                foreach (int value in Widths)
                    Entry(menu, value + " px", () => Canvas.SetClassroomWidth(value), LineImage(value)).Checked = value == Canvas.ClassroomWidth;
                menu.Items.Add(new ToolStripSeparator());
                Header(menu, "Suavizado con ratón");
                string[] levels = { "Sin suavizar", "Suave", "Normal", "Fuerte" };
                for (int level = 0; level < levels.Length; level++)
                {
                    int value = level;
                    Entry(menu, levels[level], () => root.MouseSmoothing = value, WaveImage(level)).Checked = root.MouseSmoothing == level;
                }
            });
        }

        private void ShowShapes()
        {
            OpenMenu(actions[ActShapes], menu =>
            {
                int tool = root.CurrentPen >= 0 ? root.ToolSelected : -99;
                Header(menu, "Formas");
                Shape(menu, "Línea", "line", Tools.Line, tool == Tools.Line);
                Shape(menu, "Flecha", "arrow", Tools.EndArrow, tool == Tools.EndArrow || tool == Tools.StartArrow);
                Shape(menu, "Rectángulo", "rect", Tools.Rect, tool == Tools.Rect);
                Shape(menu, "Elipse", "ellipse", Tools.Oval, tool == Tools.Oval);
                Shape(menu, "Polilínea", "poly", Tools.Poly, tool == Tools.Poly);
                Shape(menu, "Numerar", "number", Tools.NumberTag, tool == Tools.NumberTag);
            });
        }

        private void Shape(ToolStrip menu, string label, string glyph, int tool, bool active) =>
            Entry(menu, label, () => Canvas.SelectClassroomTool(tool), GlyphImage(glyph)).Checked = active;

        private void ShowEraserMenu()
        {
            OpenMenu(actions[ActEraser], menu =>
            {
                bool whole = root.EraserWholeStroke;
                Header(menu, "Cómo borra");
                Entry(menu, "Parte del trazo (como una goma)", () => Canvas.SetClassroomEraser(root.EraserSize, false), GlyphImage("eraser")).Checked = !whole;
                Entry(menu, "Trazo completo al tocarlo", () => Canvas.SetClassroomEraser(root.EraserSize, true), GlyphImage("pen")).Checked = whole;
                menu.Items.Add(new ToolStripSeparator());
                Header(menu, "Tamaño");
                foreach (var size in EraserSizes)
                {
                    int value = size.Size;
                    Entry(menu, size.Name, () => Canvas.SetClassroomEraser(value, root.EraserWholeStroke), DotImage(value)).Checked = root.EraserSize == value;
                }
                menu.Items.Add(new ToolStripSeparator());
                var clear = Entry(menu, "Borrar toda la página", ClearPage, GlyphImage("trash", ClassroomButton.Danger));
                clear.ForeColor = ClassroomButton.Danger;
                clear.Enabled = Canvas.IC.Ink.Strokes.Count > 0;
            });
        }

        private void ShowMore()
        {
            OpenMenu(actions[ActMore], menu =>
            {
                // Foco: show only one area of the screen.
                bool focusOn = Canvas.FocusKind != FocusShape.None;
                var focus = Entry(menu, focusOn ? "Foco · activo" : "Foco: mostrar solo una zona", null, GlyphImage("focus"));
                Entry(focus.DropDown, "Rectángulo", () => StartFocus(FocusShape.Rectangle), GlyphImage("rect")).Checked = Canvas.FocusKind == FocusShape.Rectangle;
                Entry(focus.DropDown, "Círculo", () => StartFocus(FocusShape.Ellipse), GlyphImage("ellipse")).Checked = Canvas.FocusKind == FocusShape.Ellipse;
                if (focusOn)
                {
                    focus.DropDown.Items.Add(new ToolStripSeparator());
                    Entry(focus.DropDown, "Mover o cambiar tamaño", () => { Canvas.AdjustClassroomFocus(); FocusHint(false); }, GlyphImage("move"));
                    Entry(focus.DropDown, "Quitar foco", () => { Canvas.RemoveClassroomFocus(); Toast("Foco quitado"); }, GlyphImage("exit"));
                }
                menu.Items.Add(new ToolStripSeparator());
                var pages = Entry(menu, "Páginas · estás en la " + (Canvas.PageIndex + 1), null, GlyphImage("page"));
                Entry(pages.DropDown, "Página anterior", () => GoToPage(false)).Enabled = Canvas.PageIndex > 0;
                Entry(pages.DropDown, "Página siguiente / nueva", () => GoToPage(true));
                var clear = Entry(menu, "Borrar toda la página", ClearPage, GlyphImage("trash", ClassroomButton.Danger));
                clear.ForeColor = ClassroomButton.Danger;
                clear.Enabled = Canvas.IC.Ink.Strokes.Count > 0;
                menu.Items.Add(new ToolStripSeparator());
                Entry(menu, "Capturar una región", CanvasAction(c => c.ClassroomCapture()), GlyphImage("camera"));
                Entry(menu, "Guardar trazos…", () => RunModal(() => Canvas.ClassroomFiles(true)), GlyphImage("save"));
                Entry(menu, "Abrir trazos…", () => RunModal(() => Canvas.ClassroomFiles(false)), GlyphImage("open"));
                var extras = Entry(menu, "Herramientas avanzadas", null, GlyphImage("shapes"));
                var x = extras.DropDown;
                Header(x, "Mover y editar trazos");
                Entry(x, "Seleccionar y mover (lazo)", () =>
                {
                    Canvas.ClassroomSelect();
                    Toast("Rodea los trazos que quieres mover", "Luego arrástralos. También puedes hacer clic en un trazo.");
                }, GlyphImage("select")).Checked = root.LassoMode;
                Entry(x, "Mover un trazo", () =>
                {
                    Canvas.UseClassroomEditTool(Tools.Move);
                    Toast("Arrastra un trazo para moverlo", "Lápiz vuelve a escribir.");
                }, GlyphImage("move")).Checked = root.CurrentPen >= 0 && root.ToolSelected == Tools.Move;
                Entry(x, "Copiar un trazo", () =>
                {
                    Canvas.UseClassroomEditTool(Tools.Copy);
                    Toast("Arrastra un trazo para dejar una copia", "Lápiz vuelve a escribir.");
                }, GlyphImage("copy")).Checked = root.CurrentPen >= 0 && root.ToolSelected == Tools.Copy;
                Entry(x, "Desplazar toda la página", () =>
                {
                    Canvas.ClassroomPanPage();
                    Toast("Arrastra para desplazar todos los trazos", "Lápiz vuelve a escribir.");
                }, GlyphImage("move")).Checked = root.PanMode;
                Entry(x, "Cambiar color o grosor de un trazo", () =>
                {
                    Canvas.SelectClassroomTool(Tools.Edit);
                    Toast("Haz clic en el trazo que quieres cambiar", "En un texto, se abre para editarlo.");
                }, GlyphImage("pen")).Checked = root.CurrentPen >= 0 && root.ToolSelected == Tools.Edit;
                x.Items.Add(new ToolStripSeparator());
                Header(x, "Ver mejor");
                Entry(x, "Lupa que sigue al ratón", () =>
                {
                    Canvas.ClassroomMagnifier();
                    if (Canvas.LensVisible)
                        Toast("Lupa activa", "Ctrl + rueda cambia el aumento. Esc o volver a elegirla la quita.");
                }, GlyphImage("magnifier")).Checked = Canvas.LensVisible;
                Entry(x, "Ampliar una zona", () =>
                {
                    Canvas.ClassroomZoomArea();
                    Toast("Arrastra un rectángulo para ampliarlo", "Esc o «Salir del zoom» vuelve a la vista normal.");
                }, GlyphImage("zoomarea")).Checked = Canvas.ZoomCapturing || Canvas.ZoomCaptured;
                if (Canvas.ZoomActive)
                    Entry(x, "Salir del zoom", () => Canvas.ClassroomStopZoom(), GlyphImage("exit"));
                x.Items.Add(new ToolStripSeparator());
                Entry(x, "Imágenes y sellos…", () => RunModal(() => Canvas.ClassroomImages()), GlyphImage("image"));
                if (Canvas.VideoAvailable)
                    Entry(x, "Grabación", () => RunModal(() => Canvas.ClassroomVideo()), GlyphImage("camera"));
                Entry(x, "Abrir barra original de ppInk", () => root.UseLegacyToolbar(true), GlyphImage("orientation"));
                menu.Items.Add(new ToolStripSeparator());
                Entry(menu, "Configuración y atajos…", root.OpenClassroomOptions, GlyphImage("settings"));
                Entry(menu, "Volver al escritorio y ocultar pizarra", root.StopInk, GlyphImage("screen"));
                Entry(menu, "Salir de Aula Ink", root.ExitClassroom, GlyphImage("exit"));
            });
        }

        private void ShowHelp()
        {
            OpenMenu(actions[ActHelp], menu =>
            {
                AddHelp(menu, "Elige el fondo", "Escritorio, Oscura y Blanca conservan tus trazos.");
                AddHelp(menu, "Escribe y resalta", "Elige un color y el grosor en la fila superior.");
                AddHelp(menu, "Borrador", "Arrastra el círculo sobre la tinta. Tócalo otra vez para el tamaño y el modo.");
                AddHelp(menu, "Borrar todo", "La papelera vacía la página; Deshacer la recupera.");
                AddHelp(menu, "Texto", "Haz clic, escribe y pulsa Enter. Mayús+Enter añade una línea.");
                AddHelp(menu, "Vuelve a tu presentación", "Cursor deja pasar los clics. Lápiz vuelve a dibujar.");
                AddHelp(menu, "Foco (en Más)", "Muestra solo un rectángulo o círculo y tapa lo demás. Arrástralo para moverlo; Esc lo quita.");
                AddHelp(menu, "Deshacer" + Shortcut(root.Hotkey_Undo) + " · Rehacer" + Shortcut(root.Hotkey_Redo), "Recorren los cambios de la página actual.");
                AddHelp(menu, "Ocultar o mostrar" + Shortcut(root.Hotkey_Global), "Usa el mismo atajo para ocultar y volver a mostrar la barra.");
                menu.Items.Add(new ToolStripSeparator());
                Entry(menu, "Ver configuración de atajos…", root.OpenClassroomOptions, GlyphImage("settings"));
            });
        }

        private void AddHelp(ToolStrip menu, string heading, string description)
        {
            menu.Items.Add(new ToolStripLabel(heading) { ForeColor = Color.FromArgb(154, 211, 248), Font = menuHeaderFont, Margin = new Padding(6, 6, 8, 0) });
            menu.Items.Add(new ToolStripLabel(description) { ForeColor = ClassroomButton.TextColor, Margin = new Padding(6, 0, 8, 3) });
        }

        private void Header(ToolStrip menu, string text) =>
            menu.Items.Add(new ToolStripLabel(text.ToUpperInvariant())
            {
                ForeColor = Color.FromArgb(140, 178, 204), Font = menuHeaderFont, Margin = new Padding(4, 6, 8, 2)
            });

        private ToolStripMenuItem Entry(ToolStrip menu, string label, Action action = null, Image image = null)
        {
            var item = new ToolStripMenuItem(label) { ForeColor = ClassroomButton.TextColor, Image = image, Padding = new Padding(0, Px(2), 0, Px(2)) };
            if (action != null)
                item.Click += (sender, args) =>
                {
                    // Let WinForms finish closing the menu before opening a modal tool.
                    BeginInvoke(new Action(() =>
                    {
                        if (!Canvas.Visible || Canvas.IC.CollectingInk) return;
                        action();
                        RefreshState();
                        HandInputToBoard();
                    }));
                };
            else
            {
                item.DropDown.BackColor = BackColor;
                item.DropDown.Font = menuFont;
                item.DropDown.Renderer = new MenuRenderer();
                item.DropDown.ImageScalingSize = new Size(Px(18), Px(18));
                if (item.DropDown is ToolStripDropDownMenu submenu)
                    submenu.ShowImageMargin = true;
            }
            menu.Items.Add(item);
            return item;
        }

        // ----- Menu images (cached per DPI) -----

        private Bitmap CachedImage(string key, Action<Graphics, int> draw)
        {
            if (menuImages.TryGetValue(key, out Bitmap cached))
                return cached;
            int size = Px(18);
            var bitmap = new Bitmap(size, size);
            using (var g = Graphics.FromImage(bitmap))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                draw(g, size);
            }
            menuImages[key] = bitmap;
            return bitmap;
        }

        private Bitmap GlyphImage(string glyph, Color? color = null) =>
            CachedImage("g:" + glyph + (color?.ToArgb().ToString() ?? ""), (g, size) =>
                ClassroomButton.DrawGlyph(g, glyph, new Rectangle(0, 0, size, size), color ?? ClassroomButton.TextColor));

        private Bitmap LineImage(int thickness) =>
            CachedImage("l:" + thickness, (g, size) =>
            {
                float w = Math.Max(1.2f, Math.Min(size * .7f, thickness * scale));
                using (var pen = new Pen(ClassroomButton.TextColor, w) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    g.DrawLine(pen, w / 2 + 1, size / 2f, size - w / 2 - 1, size / 2f);
            });

        /// <summary>A wavy line that gets calmer with each smoothing level.</summary>
        private Bitmap WaveImage(int level) =>
            CachedImage("w:" + level, (g, size) =>
            {
                float amplitude = size * (.22f - level * .065f), mid = size / 2f;
                var points = new PointF[13];
                for (int i = 0; i < points.Length; i++)
                {
                    float x = 1.5f + (size - 3f) * i / (points.Length - 1);
                    float jitter = level == 0 ? (i % 2 == 0 ? 1 : -1) * amplitude : (float)Math.Sin(i * .9) * amplitude;
                    points[i] = new PointF(x, mid + jitter);
                }
                using (var pen = new Pen(ClassroomButton.TextColor, Math.Max(1.2f, scale)) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round })
                    g.DrawLines(pen, points);
            });

        private Bitmap DotImage(int eraserSize) =>
            CachedImage("d:" + eraserSize, (g, size) =>
            {
                float d = Math.Max(4, Math.Min(size - 2, 3 + (size - 5) * (float)Math.Sqrt(eraserSize / 100.0)));
                using (var pen = new Pen(ClassroomButton.TextColor, Math.Max(1.2f, scale)))
                    g.DrawEllipse(pen, (size - d) / 2f, (size - d) / 2f, d, d);
            });

        private void ClearMenuImages()
        {
            CloseMenu();
            foreach (var image in menuImages.Values)
                image.Dispose();
            menuImages.Clear();
        }

        private Control menuOwner;
        private Control dismissedOwner;
        private DateTime dismissedAt;

        private void OpenMenu(Control button, Action<ContextMenuStrip> populate)
        {
            // The button works as a switch: a second click on it closes its menu. Pressing the
            // button first closes the menu (a click outside it), then the same click would reopen
            // it; remember that dismissal for a moment and stop there.
            if (popup != null && !popup.IsDisposed && popup.Visible && menuOwner == button)
            {
                CloseMenu();
                return;
            }
            if (dismissedOwner == button && (DateTime.Now - dismissedAt).TotalMilliseconds < 500)
            {
                dismissedOwner = null;
                return;
            }
            dismissedOwner = null;
            CloseMenu();
            toast?.Dismiss();
            menuOwner = button;
            popup = new ContextMenuStrip
            {
                ShowImageMargin = true, BackColor = BackColor, ForeColor = ClassroomButton.TextColor,
                Font = menuFont, ImageScalingSize = new Size(Px(18), Px(18)),
                Renderer = new MenuRenderer()
            };
            popup.Closed += (sender, args) =>
            {
                quietUntil = DateTime.Now.AddMilliseconds(350);
                // Closing a menu re-activates the bar window: hand the input back to the board,
                // otherwise the next press on it only re-activates it and is lost.
                BeginInvoke(new Action(HandInputToBoard));
                if (args.CloseReason == ToolStripDropDownCloseReason.AppClicked && !button.IsDisposed &&
                    button.ClientRectangle.Contains(button.PointToClient(Cursor.Position)))
                {
                    dismissedOwner = button;
                    dismissedAt = DateTime.Now;
                }
            };
            populate(popup);
            if (SystemInformation.IsMenuAnimationEnabled && Motion)
                popup.Opacity = .55;
            if (vertical)
            {
                Rectangle work = Screen.FromControl(button).WorkingArea;
                bool nearRight = Left + Width / 2 > work.Left + work.Width / 2;
                popup.Show(button, new Point(nearRight ? -3 : button.Width + 3, 0),
                    nearRight ? ToolStripDropDownDirection.Left : ToolStripDropDownDirection.Right);
            }
            else
                popup.Show(button, new Point(0, -4), ToolStripDropDownDirection.AboveRight);
            if (popup.Opacity < 1) fade.Start();
        }

        private void CloseMenu()
        {
            if (popup == null) return;
            fade.Stop();
            var closing = popup;
            popup = null;
            closing.Dispose();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                CloseMenu();
                toast?.Dispose();
                fade.Dispose();
                reveal.Dispose();
                refresh.Dispose();
                tips.Dispose();
                barFont?.Dispose();
                menuFont.Dispose();
                menuHeaderFont.Dispose();
                foreach (var image in menuImages.Values)
                    image.Dispose();
                menuImages.Clear();
            }
            base.Dispose(disposing);
        }

        private sealed class MenuRenderer : ToolStripProfessionalRenderer
        {
            internal MenuRenderer() : base(new MenuColors()) { RoundedEdges = true; }

            protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
            {
                // Submenu arrows were drawn in the system text color: invisible on the dark menu.
                e.ArrowColor = e.Item != null && !e.Item.Enabled ? Color.FromArgb(110, 130, 150) : ClassroomButton.TextColor;
                base.OnRenderArrow(e);
            }
        }

        private sealed class MenuColors : ProfessionalColorTable
        {
            public override Color ToolStripDropDownBackground => Color.FromArgb(26, 37, 52);
            public override Color ImageMarginGradientBegin => ToolStripDropDownBackground;
            public override Color ImageMarginGradientMiddle => ToolStripDropDownBackground;
            public override Color ImageMarginGradientEnd => ToolStripDropDownBackground;
            public override Color MenuBorder => Color.FromArgb(92, 121, 143);
            public override Color MenuItemBorder => Color.FromArgb(99, 153, 190);
            public override Color MenuItemSelected => Color.FromArgb(53, 82, 105);
            public override Color MenuItemSelectedGradientBegin => MenuItemSelected;
            public override Color MenuItemSelectedGradientEnd => MenuItemSelected;
            public override Color CheckBackground => Color.FromArgb(48, 96, 128);
            public override Color CheckSelectedBackground => Color.FromArgb(66, 124, 160);
            public override Color CheckPressedBackground => Color.FromArgb(66, 124, 160);
            public override Color ButtonSelectedBorder => Color.FromArgb(120, 200, 245);
            public override Color SeparatorDark => Color.FromArgb(69, 94, 116);
            public override Color SeparatorLight => ToolStripDropDownBackground;
        }
    }
}
