using System;
using System.Drawing;
using System.Windows.Forms;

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

        public void SetClassroomSurface(ClassroomSurface surface)
        {
            if (IC.CollectingInk || Root.Snapping > 0)
                return;

            Root.Surface = surface;
            if (surface != ClassroomSurface.Desktop && Root.PointerMode)
                RestoreClassroomPen(false);
            if (Root.CurrentPen >= 0)
                ClassroomPalette.RefreshColor(IC.DefaultDrawingAttributes, surface);
            Root.UponAllDrawingUpdate = true;
            Root.ClassroomBar?.RefreshState();
        }

        public void UseClassroomPen(int slot, bool highlighter) => ApplyClassroomPen(slot, highlighter, Color.Empty);

        internal void UseClassroomCustomColor(Color color) =>
            ApplyClassroomPen(ClassroomSlot, ClassroomHighlighter, color);

        internal void RestoreClassroomPen(bool highlighter) =>
            ApplyClassroomPen(highlighter ? highlightSlot : classroomSlot, highlighter,
                highlighter ? highlightCustomColor : pencilCustomColor);

        private void ApplyClassroomPen(int slot, bool highlighter, Color customColor)
        {
            if (IC.CollectingInk)
                return;

            int pen = LastPenSelected;
            if (pen < 0 || !Root.PenEnabled[pen])
                pen = Array.FindIndex(Root.PenEnabled, enabled => enabled);
            if (pen < 0)
                pen = 0;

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
            SetPenTipCursor();
            SelectTool(Tools.Hand, Filling.Empty);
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
                SetPenTipCursor();
            }
        }

        internal void SelectClassroomTool(int tool, int fill = Filling.Empty)
        {
            if (IC.CollectingInk)
                return;
            if (Root.CurrentPen < 0 || ClassroomHighlighter)
                RestoreClassroomPen(false);
            SelectTool(tool, fill);
        }

        internal void ToggleClassroomPointer()
        {
            if (IC.CollectingInk)
                return;
            if (Root.PointerMode)
                RestoreClassroomPen(false);
            else
            {
                SetClassroomSurface(ClassroomSurface.Desktop);
                btPointer_Click(null, EventArgs.Empty);
            }
        }

        internal void ClassroomUndo() => btUndo_Click(null, EventArgs.Empty);

        internal void ClassroomCapture()
        {
            if (IC.CollectingInk || Root.Snapping > 0)
                return;
            Root.ClassroomBar?.Hide();
            StartSnapshot(true);
        }

        internal void ClassroomClear()
        {
            if (IC.CollectingInk)
                return;
            if (IC.Ink.Strokes.Count > 0 &&
                MessageBox.Show(Root.ClassroomBar, "¿Borrar todos los trazos de esta página? Puedes deshacer la acción.",
                    "Aula Ink", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes)
                btClear_Click(null, EventArgs.Empty);
        }

        internal void ClassroomFiles(bool save)
        {
            if (IC.CollectingInk)
                return;
            // The existing command opens its file picker on a long click.
            MouseTimeDown = DateTime.MinValue;
            if (save)
                btSave_Click(btSave, EventArgs.Empty);
            else
                btLoad_Click(btLoad, EventArgs.Empty);
        }

        internal void ClassroomPage(bool next)
        {
            if (IC.CollectingInk)
                return;
            System.IO.Directory.CreateDirectory(Root.SaveStrokesPath);
            if (next)
                btPageNext_Click(null, EventArgs.Empty);
            else
                btPagePrev_Click(null, EventArgs.Empty);
        }

        internal void ClassroomZoom() => btZoom_click(btZoom, EventArgs.Empty);
        internal void ClassroomImages()
        {
            MouseTimeDown = DateTime.MinValue;
            btTool_Click(btClipArt, EventArgs.Empty);
        }

        internal void ClassroomVideo() => btVideo_Click(null, EventArgs.Empty);
    }
}
