using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using Microsoft.Ink;

namespace gInk
{
    public partial class FormCollection
    {
        public ClassroomSurface ClassroomMode => Root.Surface;
        private int classroomWidth = 4;
        private int classroomSlot = 0;
        private int highlightSlot = 4;
        private Color pencilCustomColor;
        private Color highlightCustomColor;
        private int pointerReturnTool = Tools.Hand;
        private int pointerReturnFill = Filling.Empty;
        private bool pointerReturnHighlighter;
        private bool pointerReturnEraser;

        public void SetClassroomSurface(ClassroomSurface surface)
        {
            if (IC.CollectingInk || Root.Snapping > 0)
                return;

            Root.Surface = surface;
            if (surface != ClassroomSurface.Desktop && Root.PointerMode)
                RestoreClassroomPen(false);
            if (Root.CurrentPen >= 0)
            {
                ClassroomPalette.RefreshColor(IC.DefaultDrawingAttributes, surface);
                // The pen tip shows the ink color: white ink on the dark board needs a white tip.
                if (!Root.PointerMode)
                    RefreshClassroomCursor();
            }
            Root.UponAllDrawingUpdate = true;
            Root.ClassroomBar?.RefreshState();
        }

        /// <summary>Picks a palette color. Shapes and text keep their tool: only the color changes.</summary>
        public void UseClassroomPen(int slot, bool highlighter) =>
            ApplyClassroomPen(slot, highlighter, Color.Empty, KeepsTool(highlighter));

        internal void UseClassroomCustomColor(Color color) =>
            ApplyClassroomPen(ClassroomSlot, ClassroomHighlighter, color, KeepsTool(ClassroomHighlighter));

        internal void RestoreClassroomPen(bool highlighter) =>
            ApplyClassroomPen(highlighter ? highlightSlot : classroomSlot, highlighter,
                highlighter ? highlightCustomColor : pencilCustomColor, false);

        private bool KeepsTool(bool highlighter) =>
            !highlighter && Root.CurrentPen >= 0 && !Root.EraserMode && !Root.PointerMode && Root.ToolSelected != Tools.Hand;

        private void ApplyClassroomPen(int slot, bool highlighter, Color customColor, bool keepTool)
        {
            if (IC.CollectingInk)
                return;
            LeaveFocusAdjusting();

            // Leaving Cursor from the Aula Ink bar: the tool saved by ppInk's pointer button must not
            // come back on the next tick and replace the tool the teacher just chose.
            if (Root.PointerMode)
            {
                SavedTool = Tools.Invalid;
                SavedFilled = Filling.Empty;
            }

            int pen = LastPenSelected;
            if (pen < 0 || !Root.PenEnabled[pen])
                pen = Array.FindIndex(Root.PenEnabled, enabled => enabled);
            if (pen < 0)
                pen = 0;

            int tool = Root.ToolSelected, fill = Root.FilledSelected;
            // Already writing with this pen: only the ink changes. Skipping SelectPen/SelectTool avoids
            // reloading the hidden ppInk buttons and a full-screen redraw (about 40 ms measured at
            // 2560 × 1600), which delayed the first stroke after a color click.
            bool quick = Root.CurrentPen == pen && !Root.PointerMode && !Root.EraserMode && !Root.LassoMode &&
                         !Root.PanMode && !Root.ColorPickerMode && StrokesSelection.Count == 0 && InprogressSelection == null &&
                         (keepTool || (tool == Tools.Hand && fill == Filling.Empty));
            if (!quick)
                SelectPen(pen);
            var attributes = IC.DefaultDrawingAttributes;
            foreach (var id in new[] { Root.FADING_PEN, Root.DASHED_LINE_GUID })
                if (attributes.ExtendedProperties.Contains(id))
                    attributes.ExtendedProperties.Remove(id);
            attributes.Transparency = highlighter ? ClassroomPalette.HighlightTransparency : (byte)0;
            attributes.Width = Root.PixelToHiMetric(highlighter ? classroomWidth * 3 : classroomWidth);
            if (customColor.IsEmpty)
                ClassroomPalette.SetColor(attributes, ClassroomMode, slot, highlighter);
            else
                ClassroomPalette.SetCustomColor(attributes, customColor);

            if (highlighter)
            {
                highlightSlot = slot;
                highlightCustomColor = customColor;
            }
            else
            {
                classroomSlot = slot;
                pencilCustomColor = customColor;
            }
            if (keepTool || quick)
            {
                Root.ToolSelected = tool;
                Root.FilledSelected = fill;
                RefreshClassroomCursor();
            }
            else
            {
                SetPenTipCursor();
                SelectTool(Tools.Hand, Filling.Empty);
            }
        }

        internal int ClassroomWidth => classroomWidth;
        internal bool ClassroomHighlighter => Root.CurrentPen >= 0 && Root.ToolSelected == Tools.Hand &&
            IC.DefaultDrawingAttributes.Transparency == ClassroomPalette.HighlightTransparency;
        internal int ClassroomSlot => ClassroomHighlighter ? highlightSlot : classroomSlot;
        internal bool HasClassroomCustomColor(bool highlighter) => !(highlighter ? highlightCustomColor : pencilCustomColor).IsEmpty;

        internal void SetClassroomWidth(int width)
        {
            classroomWidth = width;
            if (Root.CurrentPen >= 0 && !IC.CollectingInk)
            {
                IC.DefaultDrawingAttributes.Width = Root.PixelToHiMetric(ClassroomHighlighter ? width * 3 : width);
                RefreshClassroomCursor();
            }
        }

        private static bool IsTextTool(int tool) => tool == Tools.txtLeftAligned || tool == Tools.txtRightAligned;
        private static bool IsArrowTool(int tool) => tool == Tools.StartArrow || tool == Tools.EndArrow;

        internal void SelectClassroomTool(int tool, int fill = Filling.Empty)
        {
            if (IC.CollectingInk)
                return;
            if (Root.CurrentPen < 0 || ClassroomHighlighter)
                RestoreClassroomPen(false);
            if (tool == Tools.Edit)
            {
                // ppInk would open its old pen dialog on a selection; Aula Ink edits by clicking a stroke.
                StrokesSelection.Clear();
                InprogressSelection = null;
            }
            // ppInk cycles some tools on a second click (text alignment, arrow heads, line → polyline).
            // In Aula Ink choosing the active tool again simply keeps it.
            int current = Root.ToolSelected;
            if (Root.CurrentPen >= 0 && !Root.EraserMode && Root.FilledSelected == fill &&
                (current == tool || (IsTextTool(tool) && IsTextTool(current)) || (IsArrowTool(tool) && IsArrowTool(current))))
                return;
            SelectTool(tool, fill);
            RefreshClassroomCursor();
        }

        /// <summary>Pen tip for freehand, round eraser, or the precise cross for shapes and text.</summary>
        internal void RefreshClassroomCursor()
        {
            if (Root.EraserMode)
                SetEraserCursor();
            else if (Root.ToolSelected == Tools.Hand)
                SetPenTipCursor();
            else
            {
                // System pointers (user's scheme, right size at any DPI): a text caret for Texto,
                // the precision cross for shapes, numbering and editing.
                System.Windows.Forms.Cursor previous = IC.Cursor;
                IC.Cursor = IsTextTool(Root.ToolSelected) ? TextCursor : CrossCursor;
                if (Equals(previous?.Tag, 2) && previous != IC.Cursor)
                    previous.Dispose();
            }
        }

        private static readonly System.Windows.Forms.Cursor TextCursor = new System.Windows.Forms.Cursor(System.Windows.Forms.Cursors.IBeam.Handle);
        private static readonly System.Windows.Forms.Cursor CrossCursor = new System.Windows.Forms.Cursor(System.Windows.Forms.Cursors.Cross.Handle);

        internal void ToggleClassroomPointer()
        {
            if (IC.CollectingInk)
                return;
            if (Root.PointerMode)
            {
                RestoreClassroomPen(pointerReturnHighlighter);
                if (pointerReturnEraser)
                    SelectClassroomEraser();
                else if (!pointerReturnHighlighter && pointerReturnTool != Tools.Hand && pointerReturnTool >= 0)
                    SelectTool(pointerReturnTool, pointerReturnFill);
            }
            else
            {
                pointerReturnHighlighter = ClassroomHighlighter;
                pointerReturnEraser = Root.EraserMode;
                pointerReturnTool = Root.ToolSelected;
                pointerReturnFill = Root.FilledSelected;
                SetClassroomSurface(ClassroomSurface.Desktop);
                btPointer_Click(null, EventArgs.Empty);
                SavedTool = Tools.Invalid;
                SavedFilled = Filling.Empty;
            }
        }

        // ----- Eraser -----

        internal void SelectClassroomEraser()
        {
            if (IC.CollectingInk)
                return;
            if (Root.PointerMode)
            {
                SavedTool = Tools.Invalid;
                SavedFilled = Filling.Empty;
            }
            SelectPen(-1);
            SetEraserCursor();
        }

        internal void SetClassroomEraser(int size, bool wholeStroke)
        {
            Root.EraserSize = Math.Max(8, Math.Min(160, size));
            Root.EraserWholeStroke = wholeStroke;
            if (!Root.EraserMode)
                SelectClassroomEraser();
            else
                SetEraserCursor();
        }

        // ----- Board actions -----

        internal void ClassroomUndo()
        {
            if (IC.CollectingInk)
                return;
            btUndo_Click(null, EventArgs.Empty);
            AfterHistoryChange();
        }

        internal void ClassroomRedo()
        {
            if (IC.CollectingInk)
                return;
            if (!Root.InkVisible)
                Root.SetInkVisible(true);
            Root.RedoInk();
            AfterHistoryChange();
        }

        private void AfterHistoryChange()
        {
            // Undo can bring back or remove the in-progress polyline.
            PolyLineLastX = Int32.MinValue; PolyLineLastY = Int32.MinValue; PolyLineInProgress = null;
            StrokesSelection.Clear();
            InprogressSelection = null;
        }

        internal void ClassroomCapture()
        {
            if (IC.CollectingInk || Root.Snapping > 0)
                return;
            Root.ClassroomBar?.Hide();
            StartSnapshot(true);
        }

        internal int VisibleStrokeCount
        {
            get
            {
                int count = 0;
                foreach (Stroke stroke in IC.Ink.Strokes)
                    if (!stroke.ExtendedProperties.Contains(Root.ISHIDDEN_GUID) &&
                        !stroke.ExtendedProperties.Contains(Root.ISBACKGROUND_GUID) &&
                        !stroke.ExtendedProperties.Contains(Root.ISDELETION_GUID))
                        count++;
                return count;
            }
        }

        /// <summary>Clears the page at once. It stays in the history, so Deshacer brings it back.</summary>
        internal bool ClassroomClear()
        {
            if (IC.CollectingInk || VisibleStrokeCount == 0)
                return false;
            EndEraseGesture();
            btClear_Click(null, EventArgs.Empty);
            Root.TagNumbering = 1;
            AfterHistoryChange();
            return true;
        }

        internal void ClassroomFiles(bool save)
        {
            if (IC.CollectingInk)
                return;
            // The existing command opens its file picker on a long click.
            MouseTimeDown = DateTime.MinValue;
            try
            {
                if (save)
                    btSave_Click(btSave, EventArgs.Empty);
                else
                {
                    btLoad_Click(btLoad, EventArgs.Empty);
                    Root.RecountTags();
                }
            }
            catch (Exception error)
            {
                Program.WriteErrorLog("Aula Ink files: " + error);
                MessageBox.Show(Root.ClassroomBar, (save ? "No se pudieron guardar los trazos.\n\n" : "No se pudo abrir ese archivo de trazos.\n\n") + error.Message,
                    "Aula Ink", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally
            {
                TextEdited = true; // Esc used to close the file dialog must not close the board
            }
        }

        internal void ClassroomPage(bool next)
        {
            if (IC.CollectingInk)
                return;
            EndEraseGesture();
            int before = PageIndex;
            if (next)
                btPageNext_Click(null, EventArgs.Empty);
            else
                btPagePrev_Click(null, EventArgs.Empty);
            if (PageIndex != before)
            {
                ResetUndoHistory();
                Root.RecountTags();
                AfterHistoryChange();
            }
        }

        /// <summary>Each page starts its own history, so Deshacer never mixes two pages.</summary>
        internal void ResetUndoHistory()
        {
            for (int i = 0; i < Root.UndoStrokes.Length; i++)
                Root.UndoStrokes[i] = null;
            Root.UndoStrokes[0] = IC.Ink.Clone();
            Root.UndoP = 0;
            Root.UndoDepth = 0;
            Root.RedoDepth = 0;
        }

        internal void AutoSaveClassroom()
        {
            try
            {
                if (IC == null || VisibleStrokeCount == 0 || !Root.AutoSaveStrokesAtExit)
                    return;
                string folder = Path.GetFullPath(Environment.ExpandEnvironmentVariables(Root.SaveStrokesPath));
                Directory.CreateDirectory(folder);
                SaveStrokes(folder + "AutoSave.strokes.txt");
            }
            catch (Exception error)
            {
                Program.WriteErrorLog("Aula Ink autosave: " + error);
            }
        }

        // ----- Esc -----

        /// <summary>
        /// Esc: first closes what is floating (magnifier, zoomed area, Foco adjusting), otherwise
        /// leaves the current tool and goes back to Cursor. It never closes the board.
        /// </summary>
        internal void ClassroomEscape()
        {
            if (IC.CollectingInk)
                return;
            if (ZoomActive)
            {
                ClassroomStopZoom();
                return;
            }
            if (FocusAdjusting)
            {
                LeaveFocusAdjusting();
                RefreshClassroomCursor();
                return;
            }
            if (Root.PointerMode)
                return;
            StrokesSelection.Clear();
            InprogressSelection = null;
            lassoThenMove = false;
            ToggleClassroomPointer();
            Root.ClassroomBar?.RefreshState();
            Root.ClassroomBar?.Toast("Cursor", "Los clics pasan a la presentación. L o Ctrl + Alt + L vuelve a dibujar.");
        }

        /// <summary>Strokes currently selected with the lasso (also the one being drawn).</summary>
        internal Stroke[] ClassroomSelection()
        {
            var list = new System.Collections.Generic.List<Stroke>();
            foreach (Stroke s in StrokesSelection)
                if (!s.Deleted) list.Add(s);
            if (InprogressSelection != null)
                foreach (Stroke s in InprogressSelection)
                    if (!s.Deleted && !list.Contains(s)) list.Add(s);
            return list.ToArray();
        }

        internal void DeleteClassroomSelection()
        {
            var selected = ClassroomSelection();
            if (selected.Length == 0)
                return;
            foreach (var s in selected)
                DeleteErasedStroke(s);
            StrokesSelection.Clear();
            InprogressSelection = null;
            CommitClassroomEdit();
        }

        internal void DeleteStrokeFromBar(Stroke stroke)
        {
            if (stroke != null && !stroke.Deleted)
                DeleteErasedStroke(stroke);
        }

        /// <summary>A change made outside a stroke gesture (editor, delete): one undo step and a redraw.</summary>
        internal void CommitClassroomEdit()
        {
            SaveUndoStrokes();
            Root.UponAllDrawingUpdate = true;
        }

        // ----- Text -----

        /// <summary>Opens the Aula Ink text editor on a text stroke (new or existing).</summary>
        internal DialogResult EditClassroomText(Stroke stroke, bool isNew)
        {
            Point anchor = stroke.GetPoint(0);
            IC.Renderer.InkSpaceToPixel(Root.FormDisplay.gOneStrokeCanvus, ref anchor);
            anchor = Root.FormDisplay.PointToScreen(anchor);
            AllowInteractions(true);
            DialogResult result;
            try
            {
                using (var editor = new ClassroomTextEditor(Root, stroke, isNew, anchor))
                    result = editor.ShowDialog();
            }
            finally
            {
                TextEdited = true; // Esc used in the editor is not a board shortcut
                AllowInteractions(false);
                RefreshClassroomCursor();
                Root.UponAllDrawingUpdate = true;
            }
            return result;
        }

        // ----- Advanced tools -----

        private bool lassoThenMove;

        /// <summary>
        /// Selección: the teacher circles strokes with the lasso, then the selection can be dragged
        /// right away (the Move tool takes over). Borrador deletes it, Lápiz ends.
        /// </summary>
        internal void ClassroomSelect()
        {
            if (IC.CollectingInk)
                return;
            LeaveFocusAdjusting();
            if (Root.PointerMode)
            {
                SavedTool = Tools.Invalid;
                SavedFilled = Filling.Empty;
            }
            StrokesSelection.Clear();
            InprogressSelection = null;
            SelectPen(-4);
            lassoThenMove = true;
        }

        /// <summary>Called after a lasso or a click in lasso mode (queued, once the stroke is done).</summary>
        internal void FinishClassroomLasso()
        {
            if (!lassoThenMove || !Root.LassoMode || IC.CollectingInk || Root.LegacyToolbar)
                return;
            int count = (InprogressSelection?.Count ?? 0) + StrokesSelection.Count;
            if (count == 0)
                return; // nothing circled yet: stay in lasso
            lassoThenMove = false;
            UseClassroomEditTool(Tools.Move, keepSelection: true);
            int selected = StrokesSelection.Count;
            Root.ClassroomBar?.Toast(selected == 1 ? "1 trazo seleccionado" : selected + " trazos seleccionados",
                "Arrástralo para moverlo. Borrador lo elimina. Lápiz termina.");
        }

        /// <summary>Move, Copy or Edit with the classroom ink kept (ppInk's SelectPen resets it).</summary>
        internal void UseClassroomEditTool(int tool, bool keepSelection = false)
        {
            if (IC.CollectingInk)
                return;
            LeaveFocusAdjusting();
            if (!keepSelection)
            {
                // «Mover / Copiar un trazo» acts on the stroke under the mouse, not on an old selection.
                StrokesSelection.Clear();
                InprogressSelection = null;
            }
            if (tool != Tools.Move)
                lassoThenMove = false;
            if (Root.PointerMode)
            {
                SavedTool = Tools.Invalid;
                SavedFilled = Filling.Empty;
            }
            var keep = IC.DefaultDrawingAttributes.Clone();
            int pen = LastPenSelected;
            if (pen < 0 || !Root.PenEnabled[pen])
                pen = Math.Max(0, Array.FindIndex(Root.PenEnabled, enabled => enabled));
            SelectPen(pen);          // keeps the selection; leaves lasso, eraser and Cursor
            IC.DefaultDrawingAttributes = keep;
            SelectTool(tool, Filling.Empty);
            if (tool == Tools.Move || tool == Tools.Copy)
                IC.Cursor = System.Windows.Forms.Cursors.SizeAll;
            Root.UponAllDrawingUpdate = true;
        }

        internal void ClassroomPanPage()
        {
            if (IC.CollectingInk)
                return;
            LeaveFocusAdjusting();
            lassoThenMove = false;
            if (Root.PointerMode)
            {
                SavedTool = Tools.Invalid;
                SavedFilled = Filling.Empty;
            }
            SelectPen(-3);
            IC.Cursor = System.Windows.Forms.Cursors.SizeAll;
        }

        private ClassroomLens lens;

        internal bool LensVisible => lens != null && !lens.IsDisposed && lens.Active;

        internal float LensZoom => lens?.Zoom ?? 2.5f;

        internal bool ZoomActive => LensVisible || ZoomForm.Visible || ZoomCapturing || ZoomCaptured || SpotLightMode;

        /// <summary>Lupa: a round lens that follows the mouse. A second call turns it off.</summary>
        internal void ClassroomMagnifier()
        {
            if (IC.CollectingInk)
                return;
            bool wasOn = LensVisible;
            StopAllZooms();
            if (!wasOn)
            {
                if (lens == null || lens.IsDisposed)
                    lens = new ClassroomLens();
                lens.Start();
            }
        }

        /// <summary>Ctrl + wheel over the board changes the magnification.</summary>
        internal bool ChangeLensZoom(int steps)
        {
            if (!LensVisible)
                return false;
            lens.ChangeZoom(steps);
            return true;
        }

        internal void HideClassroomLens() => lens?.Stop();

        /// <summary>Ampliar una zona: drag a rectangle and it fills the screen until «Salir del zoom».</summary>
        internal void ClassroomZoomArea()
        {
            if (IC.CollectingInk)
                return;
            StopAllZooms();
            if (Root.PointerMode || Root.CurrentPen < 0 || Root.LassoMode || Root.PanMode)
                RestoreClassroomPen(false);
            LeaveFocusAdjusting();
            StartZoomCapt();
        }

        internal void ClassroomStopZoom()
        {
            StopAllZooms();
            if (Root.CurrentPen >= 0 && !Root.PointerMode)
                RefreshClassroomCursor();
            Root.UponAllDrawingUpdate = true;
        }

        internal void ClassroomZoom() => btZoom_click(btZoom, EventArgs.Empty);

        internal void ClassroomImages()
        {
            if (IC.CollectingInk)
                return;
            LeaveFocusAdjusting();
            lassoThenMove = false;
            if (Root.PointerMode)
            {
                SavedTool = Tools.Invalid;
                SavedFilled = Filling.Empty;
            }
            var keep = IC.DefaultDrawingAttributes.Clone();
            MouseTimeDown = DateTime.MinValue;
            ClassroomTheme.Apply(ClipartsDlg, true);
            ClipartsDlg.Text = "Imágenes y sellos";
            btTool_Click(btClipArt, EventArgs.Empty);
            IC.DefaultDrawingAttributes = keep; // the stamp tool must not reset the classroom ink
            TextEdited = true;
        }

        internal bool VideoAvailable => Root.VideoRecordMode != VideoRecordMode.NoVideo;

        internal void ClassroomVideo() => btVideo_Click(null, EventArgs.Empty);
    }
}
