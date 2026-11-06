using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Ink;

namespace gInk
{
    public partial class FormDisplay
    {
        private Rectangle previousPreview;
        private int lastPreviewStroke = -1;
        private int lastPreviewPackets;
        private int previewQueued;
        private long nextPreviewAt;
        private long previewInterval;
        private readonly Action previewCallback;

        private void SetFreehandCadence(int displayRefreshRate)
        {
            int target = displayRefreshRate > 1 ? Math.Min(120, displayRefreshRate) : 60;
            previewInterval = Stopwatch.Frequency / target;
        }

        private void ResetFreehandPreview()
        {
            previousPreview = Rectangle.Empty;
            lastPreviewStroke = -1;
            lastPreviewPackets = 0;
            nextPreviewAt = 0;
            ResetShapePreview();
        }

        /// <summary>Requests a partial preview of the shape being dragged (line, rectangle, ellipse, arrow).
        /// Shares the coalesced callback and cadence of the freehand preview.</summary>
        internal void QueueShapePreview()
        {
            QueueFreehandPreview();
        }

        internal void QueueFreehandPreview()
        {
            if (!IsHandleCreated || IsDisposed || Interlocked.CompareExchange(ref previewQueued, 1, 0) != 0)
                return;
            try
            {
                BeginInvoke(previewCallback);
            }
            catch (InvalidOperationException)
            {
                Interlocked.Exchange(ref previewQueued, 0);
            }
        }

        private void ProcessQueuedPreview()
        {
            Interlocked.Exchange(ref previewQueued, 0);
            if (Visible)
                TryRenderLivePreview();
        }

        /// <summary>Partial preview of whatever is being drawn. Returns true when the fast path is
        /// responsible for the frame (rendered, throttled or unchanged); false means "use the full redraw".</summary>
        private bool TryRenderLivePreview()
        {
            return Root.ToolSelected == Tools.Hand ? TryRenderFreehandPreview() : TryRenderShapePreview();
        }

        private bool LivePreviewAvailable(FormCollection canvas)
        {
            return canvas != null && canvas.Visible && !Root.LegacyToolbar && !Root.DirectX &&
                !Root.UponAllDrawingUpdate && Root.InkVisible && Root.Snapping == 0 &&
                !Root.LassoMode && !Root.EraserMode && !canvas.FocusAdjusting &&
                !canvas.ZoomCapturing && !canvas.SpotLightMode && !canvas.SpotLightTemp && !MemoSpotLight &&
                canvas.IC != null && canvas.IC.CollectingInk && gOutCanvus != null &&
                OutcanvusDc != IntPtr.Zero && canvusDc != IntPtr.Zero;
        }

        private bool TryRenderFreehandPreview()
        {
            var canvas = Root.FormCollection;
            if (Root.ToolSelected != Tools.Hand || !LivePreviewAvailable(canvas))
                return false;

            var strokes = canvas.IC.Ink.Strokes;
            if (strokes.Count > 0)
                TryPresentFreehandStroke(strokes[strokes.Count - 1]);
            return true;
        }

        private bool TryPresentFreehandStroke(Stroke stroke)
        {
            long now = Stopwatch.GetTimestamp();
            if (now < nextPreviewAt || stroke.Deleted)
                return false;
            int packets = stroke.PacketCount;
            if (packets == 0 || (stroke.Id == lastPreviewStroke && packets == lastPreviewPackets))
                return false;

            RenderFreehandFrame(stroke);
            lastPreviewStroke = stroke.Id;
            lastPreviewPackets = packets;
            nextPreviewAt = now - nextPreviewAt >= previewInterval ? now + previewInterval : nextPreviewAt + previewInterval;
            return true;
        }

        private bool RenderFreehandFrame(Stroke stroke)
        {
            Rectangle inkBounds = stroke.GetBoundingBox();
            Point first = inkBounds.Location;
            Point last = new Point(inkBounds.Right, inkBounds.Bottom);
            var renderer = Root.FormCollection.IC.Renderer;
            renderer.InkSpaceToPixel(gOneStrokeCanvus, ref first);
            renderer.InkSpaceToPixel(gOneStrokeCanvus, ref last);
            var current = Rectangle.FromLTRB(Math.Min(first.X, last.X), Math.Min(first.Y, last.Y),
                Math.Max(first.X, last.X) + 1, Math.Max(first.Y, last.Y) + 1);
            current.Inflate(5, 5);

            Rectangle dirty = previousPreview.IsEmpty ? current : Rectangle.Union(previousPreview, current);
            previousPreview = current;
            dirty.Intersect(new Rectangle(0, 0, Width, Height));
            if (dirty.Width == 0 || dirty.Height == 0)
                return false;

            BitBlt(OutcanvusDc, dirty.X, dirty.Y, dirty.Width, dirty.Height,
                canvusDc, dirty.X, dirty.Y, 0x00CC0020);
            // Mouse and touch ink is shown already smoothed, exactly as it will stay.
            DrawOneStroke(gOutCanvus, Root.FormCollection.PreviewStroke(stroke), Root.FormCollection.IC.DefaultDrawingAttributes);
            Root.FormCollection.PaintClassroomFocus(gOutCanvus, new Rectangle(0, 0, Width, Height), dirty);

            bool partial = PresentDirtyRegion(dirty);
            if (!partial)
                UpdateFormDisplay(true, true);
            return partial;
        }

        // ---------------------------------------------------------------- shapes (line, rect, ellipse, arrow)

        internal enum ShapeKind { None, Line, Rect, Ellipse, Arrow }

        /// <summary>Resolved geometry. Rect: two corners. Ellipse: center (X0,Y0) and a corner (X1,Y1).
        /// Arrow: head at (X0,Y0), tail at (X1,Y1).</summary>
        internal struct ShapeGeometry : IEquatable<ShapeGeometry>
        {
            public ShapeKind Kind;
            public int X0, Y0, X1, Y1;

            public static ShapeGeometry Create(ShapeKind kind, int x0, int y0, int x1, int y1)
            {
                return new ShapeGeometry { Kind = kind, X0 = x0, Y0 = y0, X1 = x1, Y1 = y1 };
            }

            public bool Equals(ShapeGeometry o)
            {
                return Kind == o.Kind && X0 == o.X0 && Y0 == o.Y0 && X1 == o.X1 && Y1 == o.Y1;
            }
        }

        private Rectangle previousShapePreview;
        private ShapeGeometry lastShape;
        private float lastShapeWidth;
        private long nextShapePreviewAt;

        private void ResetShapePreview()
        {
            previousShapePreview = Rectangle.Empty;
            lastShape = default(ShapeGeometry);
            lastShapeWidth = 0;
            nextShapePreviewAt = 0;
        }

        /// <summary>Same mapping as DrawCustomOnGraphic and IC_Stroke (right button = from the center,
        /// StartArrow xor right button = reversed arrow).</summary>
        internal static bool ResolveShape(int tool, bool rightButton, int x0, int y0, int x, int y, out ShapeGeometry shape)
        {
            shape = default(ShapeGeometry);
            if (x0 == int.MinValue || y0 == int.MinValue || x == int.MinValue || y == int.MinValue)
                return false;
            switch (tool)
            {
                case Tools.Line:
                case Tools.Poly:
                    shape = ShapeGeometry.Create(ShapeKind.Line, x0, y0, x, y);
                    return true;
                case Tools.Rect:
                case Tools.ClipArt:
                case Tools.PatternLine:
                    shape = rightButton ? ShapeGeometry.Create(ShapeKind.Rect, 2 * x0 - x, 2 * y0 - y, x, y)
                                        : ShapeGeometry.Create(ShapeKind.Rect, x0, y0, x, y);
                    return true;
                case Tools.Oval:
                    shape = rightButton ? ShapeGeometry.Create(ShapeKind.Ellipse, x0, y0, x, y)
                                        : ShapeGeometry.Create(ShapeKind.Ellipse, (x0 + x) / 2, (y0 + y) / 2, x, y);
                    return true;
                case Tools.StartArrow:
                case Tools.EndArrow:
                    shape = ((tool == Tools.StartArrow) ^ rightButton) ? ShapeGeometry.Create(ShapeKind.Arrow, x, y, x0, y0)
                                                                       : ShapeGeometry.Create(ShapeKind.Arrow, x0, y0, x, y);
                    return true;
            }
            return false;
        }

        internal static Pen CreateShapePen(Color color, float width, DashStyle style)
        {
            var pen = new Pen(color, Math.Max(1f, width));
            pen.DashStyle = style == DashStyle.Custom ? DashStyle.Solid : style;
            if (pen.DashStyle == DashStyle.Solid)
            {
                // the ink renderer draws with a round (ball) tip: same ends and corners in the preview
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;
            }
            return pen;
        }

        internal static void DrawShapeGeometry(Graphics g, ShapeGeometry s, Pen p, double arrowLength, double arrowAngle)
        {
            switch (s.Kind)
            {
                case ShapeKind.Line:
                    g.DrawLine(p, s.X0, s.Y0, s.X1, s.Y1);
                    break;
                case ShapeKind.Rect:
                    g.DrawRectangle(p, Math.Min(s.X0, s.X1), Math.Min(s.Y0, s.Y1), Math.Abs(s.X1 - s.X0), Math.Abs(s.Y1 - s.Y0));
                    break;
                case ShapeKind.Ellipse:
                    {
                        int dX = Math.Abs(s.X1 - s.X0), dY = Math.Abs(s.Y1 - s.Y0);
                        if (dX > 0 && dY > 0)
                            g.DrawEllipse(p, s.X0 - dX, s.Y0 - dY, 2 * dX, 2 * dY);
                        else
                            g.DrawLine(p, s.X0 - dX, s.Y0 - dY, s.X0 + dX, s.Y0 + dY);
                        break;
                    }
                case ShapeKind.Arrow:
                    {
                        PointF head = new PointF(s.X0, s.Y0);
                        PointF a, b;
                        ArrowHead(s, arrowLength, arrowAngle, out a, out b);
                        g.DrawLine(p, head, a);
                        g.DrawLine(p, head, b);
                        g.DrawLine(p, s.X0, s.Y0, s.X1, s.Y1);
                        break;
                    }
            }
        }

        private static void ArrowHead(ShapeGeometry s, double length, double angle, out PointF a, out PointF b)
        {
            double theta = Math.Atan2(s.Y1 - s.Y0, s.X1 - s.X0);
            a = new PointF((float)(s.X0 + Math.Cos(theta + angle) * length), (float)(s.Y0 + Math.Sin(theta + angle) * length));
            b = new PointF((float)(s.X0 + Math.Cos(theta - angle) * length), (float)(s.Y0 + Math.Sin(theta - angle) * length));
        }

        /// <summary>Pixels touched by DrawShapeGeometry (pen, round caps, miters and antialiasing included).</summary>
        internal static Rectangle ShapeBounds(ShapeGeometry s, float penWidth, double arrowLength, double arrowAngle)
        {
            if (s.Kind == ShapeKind.None)
                return Rectangle.Empty;
            float l = Math.Min(s.X0, s.X1), t = Math.Min(s.Y0, s.Y1), r = Math.Max(s.X0, s.X1), btm = Math.Max(s.Y0, s.Y1);
            if (s.Kind == ShapeKind.Ellipse)
            {
                int dX = Math.Abs(s.X1 - s.X0), dY = Math.Abs(s.Y1 - s.Y0);
                l = s.X0 - dX; r = s.X0 + dX; t = s.Y0 - dY; btm = s.Y0 + dY;
            }
            else if (s.Kind == ShapeKind.Arrow)
            {
                PointF a, b;
                ArrowHead(s, arrowLength, arrowAngle, out a, out b);
                l = Math.Min(l, Math.Min(a.X, b.X)); r = Math.Max(r, Math.Max(a.X, b.X));
                t = Math.Min(t, Math.Min(a.Y, b.Y)); btm = Math.Max(btm, Math.Max(a.Y, b.Y));
            }
            int margin = (int)Math.Ceiling(Math.Max(1f, penWidth) * 0.75f) + 3;
            return Rectangle.FromLTRB((int)Math.Floor(l) - margin, (int)Math.Floor(t) - margin,
                                      (int)Math.Ceiling(r) + margin + 1, (int)Math.Ceiling(btm) + margin + 1);
        }

        private DashStyle PreviewDashStyle(DrawingAttributes da)
        {
            try
            {
                DashStyle ds = Root.LineStyleFromString(Root.LineStyleToString(da.ExtendedProperties));
                return ds == DashStyle.Custom ? DashStyle.Solid : ds;
            }
            catch
            {
                return DashStyle.Solid;
            }
        }

        /// <summary>Pen width of the preview, matching the final stroke: solid strokes are drawn by the ink
        /// renderer at the device DPI (PerMonitorV2), dashed ones with HiMetricToPixel (see DrawOneStroke).</summary>
        private float PreviewPenWidth(DrawingAttributes da, DashStyle style)
        {
            if (style != DashStyle.Solid)
                return Root.HiMetricToPixel(da.Width);
            return (float)(da.Width * InkToPixelScale());
        }

        private double InkToPixelScale()
        {
            const double Fallback = 0.037795280352161; // 96 dpi, same constant as Root.HiMetricToPixel
            var renderer = Root.FormCollection?.IC?.Renderer;
            if (renderer == null || gOneStrokeCanvus == null)
                return Fallback;
            try
            {
                Point origin = Point.Empty, unit = new Point(100000, 0);
                renderer.InkSpaceToPixel(gOneStrokeCanvus, ref origin);
                renderer.InkSpaceToPixel(gOneStrokeCanvus, ref unit);
                double scale = Math.Sqrt((double)(unit.X - origin.X) * (unit.X - origin.X) + (double)(unit.Y - origin.Y) * (unit.Y - origin.Y)) / 100000.0;
                return scale > 0 ? scale : Fallback;
            }
            catch
            {
                return Fallback;
            }
        }

        private bool TryGetCurrentShape(FormCollection canvas, out ShapeGeometry shape)
        {
            shape = default(ShapeGeometry);
            int tool = Root.ToolSelected;
            if (tool == Tools.PatternLine && canvas.PatternLineSteps != 0)
                return false; // image previews keep the full redraw
            bool right = canvas.CurrentMouseButton == MouseButtons.Right || (int)canvas.CurrentMouseButton == 2;
            return ResolveShape(tool, right, Root.CursorX0, Root.CursorY0, Root.CursorX, Root.CursorY, out shape);
        }

        /// <summary>Called after a full frame drew the current shape: its pixels must be erased by the next partial frame.</summary>
        private void RememberFullFrameShape()
        {
            var canvas = Root.FormCollection;
            if (canvas == null || canvas.IC == null || canvas.ZoomCapturing || Root.ToolSelected == Tools.Hand)
                return;
            ShapeGeometry shape;
            if (!TryGetCurrentShape(canvas, out shape))
                return;
            var da = canvas.IC.DefaultDrawingAttributes;
            float width = PreviewPenWidth(da, PreviewDashStyle(da));
            previousShapePreview = ShapeBounds(shape, width, canvas.ArrowVarLen(), Root.ArrowAngle);
            lastShape = shape;
            lastShapeWidth = width;
        }

        private bool TryRenderShapePreview()
        {
            var canvas = Root.FormCollection;
            if (Root.ToolSelected == Tools.Hand || !LivePreviewAvailable(canvas))
                return false;
            ShapeGeometry shape;
            if (!TryGetCurrentShape(canvas, out shape))
                return false; // unsupported tool or sentinels: full redraw as before

            var da = canvas.IC.DefaultDrawingAttributes;
            DashStyle style = PreviewDashStyle(da);
            float width = PreviewPenWidth(da, style);
            if (shape.Equals(lastShape) && width == lastShapeWidth && !previousShapePreview.IsEmpty)
                return true; // nothing changed

            long now = Stopwatch.GetTimestamp();
            if (now < nextShapePreviewAt)
                return true; // coalesced: the next event or timer1 brings the latest position

            double arrowLength = canvas.ArrowVarLen();
            Rectangle current = ShapeBounds(shape, width, arrowLength, Root.ArrowAngle);
            Rectangle dirty = previousShapePreview.IsEmpty ? current : Rectangle.Union(previousShapePreview, current);
            dirty.Intersect(new Rectangle(0, 0, Width, Height));
            previousShapePreview = current;
            lastShape = shape;
            lastShapeWidth = width;
            nextShapePreviewAt = now - nextShapePreviewAt >= previewInterval ? now + previewInterval : nextShapePreviewAt + previewInterval;
            if (dirty.Width <= 0 || dirty.Height <= 0)
                return true;

            // restore the committed canvas under the old and new shape, then draw the new one
            BitBlt(OutcanvusDc, dirty.X, dirty.Y, dirty.Width, dirty.Height, canvusDc, dirty.X, dirty.Y, 0x00CC0020);
            SmoothingMode previousSmoothing = gOutCanvus.SmoothingMode;
            try
            {
                gOutCanvus.SmoothingMode = SmoothingMode.AntiAlias;
                using (Pen pen = CreateShapePen(Color.FromArgb(255 - da.Transparency, da.Color), width, style))
                    DrawShapeGeometry(gOutCanvus, shape, pen, arrowLength, Root.ArrowAngle);
            }
            finally
            {
                gOutCanvus.SmoothingMode = previousSmoothing;
            }
            canvas.PaintClassroomFocus(gOutCanvus, new Rectangle(0, 0, Width, Height), dirty);
            gOutCanvus.Flush();

            if (!PresentDirtyRegion(dirty))
                UpdateFormDisplay(true, true);
            return true;
        }

        private unsafe bool PresentDirtyRegion(Rectangle region)
        {
            Point position = Location;
            Point source = Point.Empty;
            Size size = Size;
            var blend = new BLENDFUNCTION(AC_SRC_OVER, 0, 255, AC_SRC_ALPHA);
            var dirty = new NativeRect { Left = region.Left, Top = region.Top, Right = region.Right, Bottom = region.Bottom };
            var info = new LayeredWindowUpdate
            {
                SizeInBytes = (uint)sizeof(LayeredWindowUpdate),
                Position = &position,
                WindowSize = &size,
                SourceDc = OutcanvusDc,
                SourcePosition = &source,
                Blend = &blend,
                Flags = ULW_ALPHA,
                Dirty = &dirty
            };
            return UpdateLayeredWindowIndirect(Handle, ref info);
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct NativeRect { public int Left, Top, Right, Bottom; }

        [StructLayout(LayoutKind.Sequential)]
        private unsafe struct LayeredWindowUpdate
        {
            public uint SizeInBytes;
            public IntPtr DestinationDc;
            public Point* Position;
            public Size* WindowSize;
            public IntPtr SourceDc;
            public Point* SourcePosition;
            public uint ColorKey;
            public BLENDFUNCTION* Blend;
            public uint Flags;
            public NativeRect* Dirty;
        }

        [DllImport("user32.dll", ExactSpelling = true, SetLastError = true)]
        private static extern bool UpdateLayeredWindowIndirect(IntPtr window, ref LayeredWindowUpdate info);
    }
}
