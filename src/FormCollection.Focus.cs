using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using Microsoft.Ink;

namespace gInk
{
    internal enum FocusShape { None, Rectangle, Ellipse }

    /// <summary>
    /// Foco: shows only one rectangular or round area of the screen and covers the rest. The area
    /// is drawn with the mouse, then it can be dragged to another place or resized from its edges.
    /// It stays on while drawing (Lápiz, Formas...) and also in Cursor, so the class can follow one
    /// part of a slide. Esc or «Quitar foco» removes it.
    /// The cover is painted by FormDisplay on top of the ink (full frames and live previews).
    /// </summary>
    public partial class FormCollection
    {
        internal FocusShape FocusKind = FocusShape.None;
        internal Rectangle FocusHole;            // FormDisplay client pixels
        internal bool FocusAdjusting;            // the mouse edits the area instead of drawing
        private FocusShape focusNextShape = FocusShape.Rectangle;
        private int focusDrag;                   // 0 none, 1 new area, 2 move, 3 resize
        private int focusEdges;                  // resize edges: 1 left, 2 top, 4 right, 8 bottom
        private Point focusAnchor;
        private Rectangle focusStart;
        private long focusLastFrame;

        private static readonly Color FocusCover = Color.FromArgb(250, 10, 14, 20);

        private int FocusPx(float logical) => (int)Math.Round(logical * DeviceDpi / 96f);

        /// <summary>Starts (or restarts) adjusting the focus with the given shape.</summary>
        internal void StartClassroomFocus(FocusShape shape)
        {
            if (IC.CollectingInk)
                return;
            if (Root.PointerMode || Root.CurrentPen < 0 || Root.EraserMode || Root.LassoMode || Root.PanMode)
                RestoreClassroomPen(false);
            focusNextShape = shape;
            if (FocusKind != FocusShape.None)
                FocusKind = shape; // change the shape of the current area, same place
            FocusAdjusting = true;
            IC.Cursor = System.Windows.Forms.Cursors.Cross;
            RedrawFocus(true);
        }

        /// <summary>Back to moving / resizing the current area.</summary>
        internal void AdjustClassroomFocus()
        {
            if (FocusKind == FocusShape.None)
                return;
            StartClassroomFocus(FocusKind);
        }

        internal void RemoveClassroomFocus()
        {
            bool wasAdjusting = FocusAdjusting;
            FocusKind = FocusShape.None;
            FocusAdjusting = false;
            focusDrag = 0;
            if (wasAdjusting && !Root.PointerMode && Root.CurrentPen >= 0)
                RefreshClassroomCursor();
            Root.UponAllDrawingUpdate = true;
        }

        /// <summary>Any other tool ends the adjusting; the cover stays.</summary>
        private void LeaveFocusAdjusting()
        {
            if (!FocusAdjusting)
                return;
            FocusAdjusting = false;
            focusDrag = 0;
            Root.UponAllDrawingUpdate = true; // hide the adjusting frame
        }

        // ----- mouse -----

        /// <summary>
        /// First or last packet of the collected stroke, in board pixels. The ink packets are exact;
        /// the cursor position read in the events can already be one move ahead (fast drags).
        /// </summary>
        internal Point StrokePixel(Stroke stroke, bool last)
        {
            try
            {
                int count = stroke.PacketCount;
                if (count > 0 && Root.FormDisplay?.gOneStrokeCanvus != null)
                {
                    Point p = stroke.GetPoint(last ? count - 1 : 0);
                    IC.Renderer.InkSpaceToPixel(Root.FormDisplay.gOneStrokeCanvus, ref p);
                    return p;
                }
            }
            catch { }
            return Root.FormDisplay.PointToClient(System.Windows.Forms.Cursor.Position);
        }

        private int FocusHit(Point p, out int edges)
        {
            edges = 0;
            if (FocusKind == FocusShape.None || FocusHole.Width <= 0)
                return 1;
            int grip = FocusPx(12); // generous: the edge is easy to catch with a mouse or a finger
            Rectangle outer = Rectangle.Inflate(FocusHole, grip, grip);
            if (!outer.Contains(p))
                return 1;
            if (Math.Abs(p.X - FocusHole.Left) <= grip) edges |= 1;
            if (Math.Abs(p.Y - FocusHole.Top) <= grip) edges |= 2;
            if (Math.Abs(p.X - FocusHole.Right) <= grip) edges |= 4;
            if (Math.Abs(p.Y - FocusHole.Bottom) <= grip) edges |= 8;
            if (edges != 0)
                return 3;
            return FocusHole.Contains(p) ? 2 : 1;
        }

        internal void FocusHover(Point p)
        {
            int hit = FocusHit(p, out int edges);
            System.Windows.Forms.Cursor cursor =
                hit == 2 ? System.Windows.Forms.Cursors.SizeAll :
                hit == 3 ? ((edges == 3 || edges == 12) ? System.Windows.Forms.Cursors.SizeNWSE :
                            (edges == 6 || edges == 9) ? System.Windows.Forms.Cursors.SizeNESW :
                            (edges & 5) != 0 ? System.Windows.Forms.Cursors.SizeWE : System.Windows.Forms.Cursors.SizeNS) :
                System.Windows.Forms.Cursors.Cross;
            if (IC.Cursor != cursor)
            {
                System.Windows.Forms.Cursor previous = IC.Cursor;
                IC.Cursor = cursor;
                if (Equals(previous?.Tag, 2))
                    previous.Dispose();
            }
        }

        internal void BeginFocusDrag(Point p)
        {
            focusDrag = FocusHit(p, out focusEdges);
            focusAnchor = p;
            focusStart = FocusHole;
            if (focusDrag == 1)
            {
                FocusKind = focusNextShape;
                FocusHole = new Rectangle(p, Size.Empty);
            }
        }

        /// <summary>Corrects the press point with the first packet of the stroke (see IC_Stroke).</summary>
        internal void SetFocusAnchor(Point start)
        {
            if (focusDrag != 0)
                focusAnchor = start;
        }

        internal void ContinueFocusDrag(Point p)
        {
            if (focusDrag == 0)
                return;
            int dx = p.X - focusAnchor.X, dy = p.Y - focusAnchor.Y;
            int minimum = FocusPx(24);
            switch (focusDrag)
            {
                case 1:
                    FocusHole = Rectangle.FromLTRB(Math.Min(focusAnchor.X, p.X), Math.Min(focusAnchor.Y, p.Y),
                                                   Math.Max(focusAnchor.X, p.X), Math.Max(focusAnchor.Y, p.Y));
                    break;
                case 2:
                    FocusHole = new Rectangle(focusStart.X + dx, focusStart.Y + dy, focusStart.Width, focusStart.Height);
                    break;
                case 3:
                    int left = focusStart.Left, top = focusStart.Top, right = focusStart.Right, bottom = focusStart.Bottom;
                    if ((focusEdges & 1) != 0) left = Math.Min(right - minimum, left + dx);
                    if ((focusEdges & 2) != 0) top = Math.Min(bottom - minimum, top + dy);
                    if ((focusEdges & 4) != 0) right = Math.Max(left + minimum, right + dx);
                    if ((focusEdges & 8) != 0) bottom = Math.Max(top + minimum, bottom + dy);
                    FocusHole = Rectangle.FromLTRB(left, top, right, bottom);
                    break;
            }
            RedrawFocus(false);
        }

        internal void EndFocusDrag()
        {
            if (focusDrag == 0)
                return;
            bool created = focusDrag == 1;
            if (created && (FocusHole.Width < FocusPx(16) || FocusHole.Height < FocusPx(16)))
            {
                // A click, not a drag: keep the previous area (or nothing yet).
                created = false;
                if (focusStart.Width > 0)
                    FocusHole = focusStart;
                else
                    FocusKind = FocusShape.None;
            }
            focusDrag = 0;
            Root.UponAllDrawingUpdate = true;
            if (created && FocusKind != FocusShape.None)
                Root.ClassroomBar?.FocusReady();
        }

        /// <summary>
        /// Only the cover changes while dragging: recompose the last frame (no stroke redraw),
        /// at most about 90 times a second.
        /// </summary>
        private void RedrawFocus(bool full)
        {
            if (full || Root.FormDisplay == null)
            {
                Root.UponAllDrawingUpdate = true;
                return;
            }
            long now = System.Diagnostics.Stopwatch.GetTimestamp();
            if (now - focusLastFrame < System.Diagnostics.Stopwatch.Frequency / 90)
            {
                Root.UponAllDrawingUpdate = true;
                return;
            }
            focusLastFrame = now;
            Root.FormDisplay.UpdateFormDisplay(true);
        }

        // ----- painting -----

        /// <summary>Covers everything outside the area. Called by FormDisplay on every composed frame.</summary>
        internal void PaintClassroomFocus(Graphics g, Rectangle bounds)
        {
            if (FocusKind == FocusShape.None)
                return;
            Rectangle hole = FocusHole;
            bool drawingNew = FocusAdjusting && focusDrag == 1;
            if (hole.Width < 2 || hole.Height < 2)
            {
                if (!drawingNew)
                    return;
                hole = new Rectangle(hole.Location, new Size(Math.Max(2, hole.Width), Math.Max(2, hole.Height)));
            }
            var previousMode = g.SmoothingMode;
            var previousComposition = g.CompositingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.CompositingMode = CompositingMode.SourceOver;
            using (var path = new GraphicsPath(FillMode.Alternate))
            using (var cover = new SolidBrush(FocusCover))
            {
                path.AddRectangle(bounds);
                if (FocusKind == FocusShape.Ellipse)
                    path.AddEllipse(hole);
                else
                    path.AddRectangle(hole);
                g.FillPath(cover, path);
            }
            if (!FocusAdjusting)
            {
                // A soft outline keeps the edge readable even on the dark board.
                using (var outline = new Pen(Color.FromArgb(80, 255, 255, 255), Math.Max(1.2f, FocusPx(1.2f))))
                {
                    if (FocusKind == FocusShape.Ellipse)
                        g.DrawEllipse(outline, hole);
                    else
                        g.DrawRectangle(outline, hole);
                }
            }
            else
            {
                // Frame and handles only while adjusting, so the class sees a clean area.
                using (var line = new Pen(Color.FromArgb(230, 120, 200, 245), Math.Max(1.5f, FocusPx(1.5f))) { DashStyle = DashStyle.Dash })
                {
                    if (FocusKind == FocusShape.Ellipse)
                    {
                        g.DrawEllipse(line, hole);
                        using (var faint = new Pen(Color.FromArgb(110, 120, 200, 245), 1f) { DashStyle = DashStyle.Dot })
                            g.DrawRectangle(faint, hole);
                    }
                    else
                        g.DrawRectangle(line, hole);
                }
                int s = FocusPx(8);
                using (var fill = new SolidBrush(Color.White))
                using (var edge = new Pen(Color.FromArgb(255, 40, 110, 160), 1f))
                {
                    foreach (var c in new[]
                    {
                        new Point(hole.Left, hole.Top), new Point(hole.Right, hole.Top), new Point(hole.Left, hole.Bottom), new Point(hole.Right, hole.Bottom),
                        new Point(hole.Left + hole.Width / 2, hole.Top), new Point(hole.Left + hole.Width / 2, hole.Bottom),
                        new Point(hole.Left, hole.Top + hole.Height / 2), new Point(hole.Right, hole.Top + hole.Height / 2)
                    })
                    {
                        var handle = new Rectangle(c.X - s / 2, c.Y - s / 2, s, s);
                        g.FillRectangle(fill, handle);
                        g.DrawRectangle(edge, handle);
                    }
                }
            }
            g.SmoothingMode = previousMode;
            g.CompositingMode = previousComposition;
        }

        /// <summary>The live previews repaint a dirty rectangle: put the cover back inside it.</summary>
        internal void PaintClassroomFocus(Graphics g, Rectangle bounds, Rectangle dirty)
        {
            if (FocusKind == FocusShape.None)
                return;
            var state = g.Save();
            g.SetClip(dirty);
            PaintClassroomFocus(g, bounds);
            g.Restore(state);
        }
    }
}
