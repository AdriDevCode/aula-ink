using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace gInk
{
    public sealed class ClassroomToolbar : Form
    {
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
        private ContextMenuStrip popup;
        private bool dragging;
        private bool positionChosen;
        private bool collapsed;
        private bool vertical;
        private bool hiddenByShortcut;
        private Point dragOrigin;
        private Point windowOrigin;
        private Rectangle topBar;
        private Rectangle bottomBar;
        private float scale = 1;
        private Font barFont;
        private readonly Font menuFont = new Font("Segoe UI", 9.5f);
        private static readonly int[] Widths = { 2, 4, 6, 9, 13 };
        private static readonly int[] CompactActions = { 34, 62, 34, 75, 34, 34, 34, 62, 34 };
        private static readonly int[] ModeWidths = { 89, 74, 70 };
        private static readonly int[] ShapeTools =
        {
            Tools.Line, Tools.Poly, Tools.Rect, Tools.Oval, Tools.StartArrow, Tools.EndArrow, Tools.NumberTag
        };

        private FormCollection Canvas => root.FormCollection;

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
            Opacity = .94;
            Icon = root.trayIcon.Icon;
            tips = new ToolTip { InitialDelay = 480, ReshowDelay = 130, AutoPopDelay = 7000, ShowAlways = true };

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
                Button("Cursor", "cursor", "Vuelve al escritorio y deja pasar los clics a la aplicación de debajo.", CanvasAction(c => c.ToggleClassroomPointer())),
                Button("Lápiz", "pen", "Dibuja a mano alzada con ratón o lápiz digital.", () => Canvas.RestoreClassroomPen(false)),
                Button("Resaltar", "highlight", "Marca texto con tinta ancha y translúcida.", () => Canvas.RestoreClassroomPen(true)),
                Button("Borrar", "eraser", "Toca o recorre un trazo para quitarlo.", () => Canvas.SelectPen(-1)),
                Button("Formas", "shapes", "Línea, flecha, rectángulo, elipse y numeración.", ShowShapes),
                Button("Texto", "text", "Haz clic en la pizarra para insertar texto.", () => Canvas.SelectClassroomTool(Tools.txtLeftAligned)),
                Button("Deshacer", "undo", "Revierte la última edición de la página.", CanvasAction(c => c.ClassroomUndo())),
                Button("Más", "more", "Páginas, capturas, archivos, ajustes y herramientas avanzadas.", ShowMore),
                Button("Ayuda", "help", "Consulta qué hace cada herramienta y sus atajos.", ShowHelp)
            };
            actions[3].Name = "Borrador";
            hide = Button("Minimizar barra", "hide", "Pliega las herramientas y deja la pizarra a la vista.", () => SetCollapsed(true));
            hide.Compact = true;
            restore = Button("Aula Ink", "restore", "Maximiza la barra y recupera las herramientas.", () => SetCollapsed(false));
            restore.AccessibleName = "Maximizar barra";
            orientation = Button("Cambiar orientación", "orientation", "Alterna entre barra horizontal y vertical.", () =>
            {
                vertical = !vertical;
                LayoutBar();
            });
            orientation.Compact = true;

            fade = new Timer { Interval = 16 };
            fade.Tick += (sender, args) =>
            {
                if (popup == null || !popup.Visible) { fade.Stop(); return; }
                popup.Opacity = Math.Min(1, popup.Opacity + .14);
                if (popup.Opacity >= 1) fade.Stop();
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
            };
            VisibleChanged += (sender, args) => { if (!Visible) CloseMenu(); };
        }

        protected override bool ShowWithoutActivation => true;
        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x80; // WS_EX_TOOLWINDOW
                return cp;
            }
        }

        internal void ShowForCanvas()
        {
            refresh.Start();
            if (hiddenByShortcut || root.AlwaysHideToolbar || root.Snapping > 0 || root.UponTakingSnap || !Canvas.Visible)
                return;
            LayoutBar();
            if (!Visible) Show(Canvas);
            RefreshState();
        }

        internal void Suspend()
        {
            refresh.Stop();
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
            LayoutBar();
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
            }
            Point anchor = positionChosen ? new Point(Right, Bottom) :
                new Point(work.Right - Px(16), work.Bottom - Px(16));
            bool narrow = work.Width < Px(518);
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
                return;
            }
            if (vertical)
            {
                LayoutVertical(anchor, work.Height);
                return;
            }

            LayoutHorizontal(anchor, height, narrow);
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
            int row = Math.Max(Px(23), Math.Min(Px(30), (availableHeight - Px(111)) / 17));
            int y = Px(4);
            int contentWidth = Px(34);
            grip.SetBounds(Px(4), y, contentWidth, row);
            y += row + Px(1);
            foreach (var button in modes.Concat(actions))
            {
                button.Compact = true;
                button.SetBounds(Px(4), y, contentWidth, row);
                y += row;
                if (button == modes[2] || button == actions[6])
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
                Region = region;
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
        }

        private Action CanvasAction(Action<FormCollection> action) => () => action(Canvas);

        private ClassroomButton Button(string name, string glyph, string explanation, Action action)
        {
            var button = new ClassroomButton(name, glyph) { AccessibleDescription = explanation };
            tips.SetToolTip(button, name + " · " + explanation);
            if (action != null)
                button.Click += (sender, args) => { if (!Canvas.IC.CollectingInk) { action(); RefreshState(); } };
            Controls.Add(button);
            return button;
        }

        private void PickColor(int slot) => Canvas.UseClassroomPen(slot, Canvas.ClassroomHighlighter);

        internal void RefreshState()
        {
            if (!Visible || Canvas.IC == null) return;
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
            actions[0].SelectedState = root.PointerMode;
            actions[1].SelectedState = root.CurrentPen >= 0 && root.ToolSelected == Tools.Hand && !highlighter;
            actions[2].SelectedState = highlighter;
            actions[3].SelectedState = root.EraserMode;
            actions[4].SelectedState = root.CurrentPen >= 0 && Array.IndexOf(ShapeTools, root.ToolSelected) >= 0;
            actions[5].SelectedState = root.CurrentPen >= 0 && (root.ToolSelected == Tools.txtLeftAligned || root.ToolSelected == Tools.txtRightAligned);
            string widthLabel = Canvas.ClassroomWidth + " px";
            if (width.Text != widthLabel)
            {
                width.Text = widthLabel;
                width.AccessibleName = "Grosor del lápiz, " + widthLabel;
                width.Invalidate();
            }
        }

        private void ShowColorPicker()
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
        }

        private void ShowWidths()
        {
            OpenMenu(width, menu =>
            {
                foreach (int value in Widths)
                    Entry(menu, value + " px", () => Canvas.SetClassroomWidth(value)).Checked = value == Canvas.ClassroomWidth;
            });
        }

        private void ShowShapes()
        {
            OpenMenu(actions[4], menu =>
            {
                Entry(menu, "Línea", () => Canvas.SelectClassroomTool(Tools.Line));
                Entry(menu, "Flecha", () => Canvas.SelectClassroomTool(Tools.EndArrow));
                Entry(menu, "Rectángulo", () => Canvas.SelectClassroomTool(Tools.Rect));
                Entry(menu, "Elipse", () => Canvas.SelectClassroomTool(Tools.Oval));
                Entry(menu, "Polilínea", () => Canvas.SelectClassroomTool(Tools.Poly));
                Entry(menu, "Numerar", () => Canvas.SelectClassroomTool(Tools.NumberTag));
            });
        }

        private void ShowMore()
        {
            OpenMenu(actions[7], menu =>
            {
                var pages = Entry(menu, "Páginas · " + (Canvas.PageIndex + 1));
                Entry(pages.DropDown, "Página anterior", () => Canvas.ClassroomPage(false)).Enabled = Canvas.PageIndex > 0;
                Entry(pages.DropDown, "Página siguiente / nueva", () => Canvas.ClassroomPage(true));
                Entry(menu, "Rehacer", root.RedoInk).Enabled = root.RedoDepth > 0;
                Entry(menu, "Borrar pizarra", CanvasAction(c => c.ClassroomClear()));
                menu.Items.Add(new ToolStripSeparator());
                Entry(menu, "Capturar una región", CanvasAction(c => c.ClassroomCapture()));
                Entry(menu, "Guardar trazos…", () => Canvas.ClassroomFiles(true));
                Entry(menu, "Abrir trazos…", () => Canvas.ClassroomFiles(false));
                var extras = Entry(menu, "Herramientas avanzadas");
                Entry(extras.DropDown, "Seleccionar con lazo", () => Canvas.SelectPen(-4));
                Entry(extras.DropDown, "Desplazar trazos", () => Canvas.SelectPen(-3));
                Entry(extras.DropDown, "Editar un trazo", () => Canvas.SelectClassroomTool(Tools.Edit));
                Entry(extras.DropDown, "Imágenes y sellos", CanvasAction(c => c.ClassroomImages()));
                Entry(extras.DropDown, "Zoom", CanvasAction(c => c.ClassroomZoom()));
                Entry(extras.DropDown, "Grabación", CanvasAction(c => c.ClassroomVideo()));
                Entry(extras.DropDown, "Abrir barra original de ppInk", () => root.UseLegacyToolbar(true));
                menu.Items.Add(new ToolStripSeparator());
                Entry(menu, "Configuración y atajos…", root.OpenClassroomOptions);
                Entry(menu, "Volver al escritorio y ocultar pizarra", root.StopInk);
                Entry(menu, "Salir de Aula Ink", root.ExitClassroom);
            });
        }

        private void ShowHelp()
        {
            OpenMenu(actions[8], menu =>
            {
                AddHelp(menu, "Elige el fondo", "Escritorio, Oscura y Blanca conservan tus trazos.");
                AddHelp(menu, "Escribe y resalta", "Elige un color y el grosor en la fila superior.");
                AddHelp(menu, "Vuelve a tu presentación", "Cursor deja pasar los clics. Lápiz vuelve a dibujar.");
                AddHelp(menu, "Deshacer · " + root.Hotkey_Undo, "Deshacer revierte cambios en los trazos.");
                AddHelp(menu, "Ocultar o mostrar · " + root.Hotkey_Global, "Usa el mismo atajo para ocultar y volver a mostrar la barra.");
                menu.Items.Add(new ToolStripSeparator());
                Entry(menu, "Ver configuración de atajos…", root.OpenClassroomOptions);
            });
        }

        private static void AddHelp(ToolStrip menu, string heading, string description)
        {
            menu.Items.Add(new ToolStripLabel(heading) { ForeColor = Color.FromArgb(154, 211, 248), Margin = new Padding(6, 5, 8, 0) });
            menu.Items.Add(new ToolStripLabel(description) { ForeColor = ClassroomButton.TextColor, Margin = new Padding(6, 0, 8, 4) });
        }

        private ToolStripMenuItem Entry(ToolStrip menu, string label, Action action = null)
        {
            var item = new ToolStripMenuItem(label) { ForeColor = ClassroomButton.TextColor };
            if (action != null)
                item.Click += (sender, args) =>
                {
                    // Let WinForms finish closing the menu before opening a modal tool.
                    BeginInvoke(new Action(() => { if (Canvas.Visible && !Canvas.IC.CollectingInk) { action(); RefreshState(); } }));
                };
            else
            {
                item.DropDown.BackColor = BackColor;
                item.DropDown.Renderer = new ToolStripProfessionalRenderer(new MenuColors());
            }
            menu.Items.Add(item);
            return item;
        }

        private void OpenMenu(Control button, Action<ContextMenuStrip> populate)
        {
            CloseMenu();
            popup = new ContextMenuStrip
            {
                ShowImageMargin = false, BackColor = BackColor, ForeColor = ClassroomButton.TextColor,
                Font = menuFont,
                Renderer = new ToolStripProfessionalRenderer(new MenuColors())
            };
            populate(popup);
            if (SystemInformation.IsMenuAnimationEnabled)
                popup.Opacity = .65;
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
                fade.Dispose();
                refresh.Dispose();
                tips.Dispose();
                barFont?.Dispose();
                menuFont.Dispose();
            }
            base.Dispose(disposing);
        }

        private sealed class MenuColors : ProfessionalColorTable
        {
            public override Color ToolStripDropDownBackground => Color.FromArgb(26, 37, 52);
            public override Color MenuBorder => Color.FromArgb(92, 121, 143);
            public override Color MenuItemBorder => Color.FromArgb(99, 153, 190);
            public override Color MenuItemSelected => Color.FromArgb(53, 82, 105);
            public override Color MenuItemSelectedGradientBegin => MenuItemSelected;
            public override Color MenuItemSelectedGradientEnd => MenuItemSelected;
            public override Color SeparatorDark => Color.FromArgb(69, 94, 116);
            public override Color SeparatorLight => ToolStripDropDownBackground;
        }
    }
}
