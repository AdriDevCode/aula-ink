using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using Microsoft.Ink;

namespace gInk
{
    /// <summary>
    /// Aula Ink eraser. It replaces the point hit of InkOverlay's Delete mode with a round
    /// eraser that follows the whole drag: the partial mode cuts freehand ink like a real
    /// rubber, and the whole-stroke mode removes any object the circle touches. Text, images,
    /// arrows and filled shapes are always removed whole, because cutting them would break them.
    /// </summary>
    public partial class FormCollection
    {
        private static readonly Guid[] WholeOnlyProperties =
        {
            Root.TEXT_GUID, Root.IMAGE_GUID, Root.ISTAG_GUID, Root.ARROWSTART_GUID, Root.ARROWEND_GUID,
            Root.LISTOFPOINTS_GUID, Root.ANIMATIONFRAMEIMG_GUID, Root.ISFILLEDCOLOR_GUID,
            Root.ISFILLEDWHITE_GUID, Root.ISFILLEDBLACK_GUID, Root.ISFILLEDOUTSIDE_GUID
        };

        private static readonly Guid[] NeverErased =
        {
            Root.ISHIDDEN_GUID, Root.ISBACKGROUND_GUID, Root.ISLASSO_GUID, Root.ISDELETION_GUID
        };

        private bool eraseGesture;
        private bool eraseChanged;
        private Point eraseLast;
        private IntPtr eraserCursorHandle = IntPtr.Zero;

        /// <summary>Eraser diameter in screen pixels at the current DPI.</summary>
        private int EraserDiameterPx => Math.Max(4, (int)Math.Round(Root.EraserSize * DeviceDpi / 96f));

        internal void BeginEraseGesture(Point pixel)
        {
            eraseGesture = true;
            eraseChanged = false;
            eraseLast = pixel;
            EraseAlong(pixel, pixel);
        }

        internal void ContinueEraseGesture(Point pixel)
        {
            if (!eraseGesture)
            {
                BeginEraseGesture(pixel);
                return;
            }
            if (pixel == eraseLast)
                return;
            EraseAlong(eraseLast, pixel);
            eraseLast = pixel;
        }

        /// <summary>Erases along every packet of the collected eraser stroke (exact path of the pen or mouse).</summary>
        internal void EraseStrokePath(Stroke path)
        {
            if (!eraseGesture || Root.FormDisplay?.gOneStrokeCanvus == null)
                return;
            try
            {
                Point[] points = path.GetPoints();
                if (points.Length == 0)
                    return;
                IC.Renderer.InkSpaceToPixel(Root.FormDisplay.gOneStrokeCanvus, ref points);
                Point previous = points[0];
                EraseAlong(previous, previous);
                foreach (Point point in points)
                {
                    if (Math.Abs(point.X - previous.X) + Math.Abs(point.Y - previous.Y) < 3)
                        continue;
                    EraseAlong(previous, point);
                    previous = point;
                }
                EraseAlong(previous, points[points.Length - 1]);
            }
            catch (Exception error)
            {
                Console.WriteLine("Eraser path: " + error.Message);
            }
        }

        internal void EndEraseGesture()
        {
            if (!eraseGesture)
                return;
            eraseGesture = false;
            if (eraseChanged)
            {
                eraseChanged = false;
                SaveUndoStrokes();
                Root.UponAllDrawingUpdate = true;
            }
        }

        /// <summary>Erases everything under the circle swept from <paramref name="from"/> to <paramref name="to"/> (pixels).</summary>
        internal bool EraseAlong(Point from, Point to)
        {
            if (Root.FormDisplay?.gOneStrokeCanvus == null)
                return false;
            Point a = from, b = to, zero = Point.Empty, edge = new Point(EraserDiameterPx / 2, 0);
            IC.Renderer.PixelToInkSpace(Root.FormDisplay.gOneStrokeCanvus, ref a);
            IC.Renderer.PixelToInkSpace(Root.FormDisplay.gOneStrokeCanvus, ref b);
            IC.Renderer.PixelToInkSpace(Root.FormDisplay.gOneStrokeCanvus, ref zero);
            IC.Renderer.PixelToInkSpace(Root.FormDisplay.gOneStrokeCanvus, ref edge);
            float radius = Math.Max(1f, Math.Abs(edge.X - zero.X));
            bool changed = EraseInkSpace(a, b, radius, Root.EraserWholeStroke);
            if (changed)
            {
                eraseChanged = true;
                Root.UponAllDrawingUpdate = true;
            }
            return changed;
        }

        private bool EraseInkSpace(Point a, Point b, float radius, bool wholeStrokes)
        {
            var sweep = Rectangle.FromLTRB(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Max(a.X, b.X), Math.Max(a.Y, b.Y));
            sweep.Inflate((int)Math.Ceiling(radius) + 1, (int)Math.Ceiling(radius) + 1);
            var candidates = new List<Stroke>();
            foreach (Stroke stroke in IC.Ink.Strokes)
                candidates.Add(stroke);

            bool changed = false;
            foreach (Stroke stroke in candidates)
            {
                try
                {
                    if (stroke.Deleted || HasAny(stroke, NeverErased))
                        continue;
                    float halfWidth = stroke.DrawingAttributes.Width / 2f;
                    Rectangle box = stroke.GetBoundingBox();
                    box.Inflate((int)Math.Ceiling(halfWidth), (int)Math.Ceiling(halfWidth));
                    if (!box.IntersectsWith(sweep))
                        continue;

                    bool boxed = stroke.ExtendedProperties.Contains(Root.TEXT_GUID) || stroke.ExtendedProperties.Contains(Root.IMAGE_GUID) ||
                                 stroke.ExtendedProperties.Contains(Root.ISFILLEDCOLOR_GUID) || stroke.ExtendedProperties.Contains(Root.ISFILLEDWHITE_GUID) ||
                                 stroke.ExtendedProperties.Contains(Root.ISFILLEDBLACK_GUID);
                    if (boxed)
                    {
                        if (SegmentTouchesRectangle(a, b, radius, stroke.GetBoundingBox()))
                        {
                            DeleteErasedStroke(stroke);
                            changed = true;
                        }
                        continue;
                    }

                    float reach = radius + halfWidth;
                    Point[] points = stroke.GetPoints();
                    if (!PolylineTouches(points, a, b, reach))
                        continue;
                    if (wholeStrokes || HasAny(stroke, WholeOnlyProperties) || points.Length < 2)
                        DeleteErasedStroke(stroke);
                    else
                        CutStroke(stroke, a, b, radius + halfWidth * .5f, Math.Max(radius / 2f, 8f));
                    changed = true;
                }
                catch (Exception error)
                {
                    // A stroke deleted by another path while we iterate: ignore it.
                    Console.WriteLine("Eraser: " + error.Message);
                }
            }
            if (changed)
                RemoveDeletedFromSelection();
            return changed;
        }

        private static bool HasAny(Stroke stroke, Guid[] properties)
        {
            foreach (Guid id in properties)
                if (stroke.ExtendedProperties.Contains(id))
                    return true;
            return false;
        }

        private void DeleteErasedStroke(Stroke stroke)
        {
            try
            {
                if (stroke.ExtendedProperties.Contains(Root.ANIMATIONFRAMEIMG_GUID))
                    Animations.Remove((int)stroke.ExtendedProperties[Root.ANIMATIONFRAMEIMG_GUID].Data);
            }
            catch { }
            FadingList.Remove(stroke);
            IC.Ink.DeleteStroke(stroke);
        }

        private void RemoveDeletedFromSelection()
        {
            for (int i = StrokesSelection.Count - 1; i >= 0; i--)
            {
                try
                {
                    if (StrokesSelection[i].Deleted)
                        StrokesSelection.Remove(StrokesSelection[i]);
                }
                catch { }
            }
        }

        /// <summary>
        /// Splits a freehand stroke, keeping the parts outside the eraser capsule. Segments near
        /// the eraser are resampled so a long straight segment is cut where the circle passes,
        /// and every packet value (pressure included) is interpolated.
        /// </summary>
        private void CutStroke(Stroke stroke, Point a, Point b, float reach, float step)
        {
            Guid[] description = stroke.PacketDescription;
            int size = description.Length;
            int xIndex = Array.IndexOf(description, PacketProperty.X);
            int yIndex = Array.IndexOf(description, PacketProperty.Y);
            int[] data = stroke.GetPacketData();
            int count = size == 0 ? 0 : data.Length / size;
            if (xIndex < 0 || yIndex < 0 || count < 2)
            {
                DeleteErasedStroke(stroke);
                return;
            }

            var runs = new List<List<int[]>>();
            List<int[]> run = null;
            Action<int[]> keep = packet =>
            {
                bool inside = DistanceToSegment(packet[xIndex], packet[yIndex], a, b) <= reach;
                if (inside)
                {
                    run = null;
                    return;
                }
                if (run == null)
                {
                    run = new List<int[]>();
                    runs.Add(run);
                }
                run.Add(packet);
            };

            int[] previous = Packet(data, 0, size);
            keep(previous);
            for (int i = 1; i < count; i++)
            {
                int[] current = Packet(data, i, size);
                double length = Math.Sqrt(Square(current[xIndex] - previous[xIndex]) + Square(current[yIndex] - previous[yIndex]));
                if (length > step && SegmentDistance(new Point(previous[xIndex], previous[yIndex]), new Point(current[xIndex], current[yIndex]), a, b) <= reach + step)
                {
                    int pieces = Math.Min(400, (int)Math.Ceiling(length / step));
                    for (int k = 1; k < pieces; k++)
                    {
                        double t = (double)k / pieces;
                        var mid = new int[size];
                        for (int p = 0; p < size; p++)
                            mid[p] = (int)Math.Round(previous[p] + (current[p] - previous[p]) * t);
                        keep(mid);
                    }
                }
                keep(current);
                previous = current;
            }

            var properties = new TabletPropertyDescriptionCollection();
            foreach (Guid property in description)
                properties.Add(new TabletPropertyDescription(property, stroke.GetPacketDescriptionPropertyMetrics(property)));

            foreach (var piece in runs)
            {
                if (piece.Count < 2)
                    continue;
                var packets = new int[piece.Count * size];
                for (int i = 0; i < piece.Count; i++)
                    Array.Copy(piece[i], 0, packets, i * size, size);
                Stroke part = IC.Ink.CreateStroke(packets, properties);
                part.DrawingAttributes = stroke.DrawingAttributes.Clone();
                foreach (ExtendedProperty property in stroke.ExtendedProperties)
                    part.ExtendedProperties.Add(property.Id, property.Data);
                if (part.ExtendedProperties.Contains(Root.FADING_PEN))
                    FadingList.Add(part);
            }
            DeleteErasedStroke(stroke);
        }

        private static int[] Packet(int[] data, int index, int size)
        {
            var packet = new int[size];
            Array.Copy(data, index * size, packet, 0, size);
            return packet;
        }

        private static double Square(double value) => value * value;

        private static bool PolylineTouches(Point[] points, Point a, Point b, float reach)
        {
            if (points.Length == 1)
                return DistanceToSegment(points[0].X, points[0].Y, a, b) <= reach;
            for (int i = 1; i < points.Length; i++)
                if (SegmentDistance(points[i - 1], points[i], a, b) <= reach)
                    return true;
            return false;
        }

        private static bool SegmentTouchesRectangle(Point a, Point b, float radius, Rectangle rect)
        {
            var grown = RectangleF.Inflate(rect, radius, radius);
            if (grown.Contains(a) || grown.Contains(b))
                return true;
            PointF[] corners =
            {
                new PointF(grown.Left, grown.Top), new PointF(grown.Right, grown.Top),
                new PointF(grown.Right, grown.Bottom), new PointF(grown.Left, grown.Bottom)
            };
            for (int i = 0; i < 4; i++)
                if (SegmentsCross(a, b, corners[i], corners[(i + 1) % 4]))
                    return true;
            return false;
        }

        internal static double DistanceToSegment(double x, double y, Point a, Point b)
        {
            double dx = b.X - a.X, dy = b.Y - a.Y;
            double lengthSquared = dx * dx + dy * dy;
            double t = lengthSquared <= 0 ? 0 : Math.Max(0, Math.Min(1, ((x - a.X) * dx + (y - a.Y) * dy) / lengthSquared));
            return Math.Sqrt(Square(x - (a.X + t * dx)) + Square(y - (a.Y + t * dy)));
        }

        internal static double SegmentDistance(Point p1, Point p2, Point q1, Point q2)
        {
            if (SegmentsCross(p1, p2, q1, q2))
                return 0;
            return Math.Min(Math.Min(DistanceToSegment(p1.X, p1.Y, q1, q2), DistanceToSegment(p2.X, p2.Y, q1, q2)),
                            Math.Min(DistanceToSegment(q1.X, q1.Y, p1, p2), DistanceToSegment(q2.X, q2.Y, p1, p2)));
        }

        private static bool SegmentsCross(PointF p1, PointF p2, PointF q1, PointF q2)
        {
            double d1 = Cross(q1, q2, p1), d2 = Cross(q1, q2, p2), d3 = Cross(p1, p2, q1), d4 = Cross(p1, p2, q2);
            return ((d1 > 0 && d2 < 0) || (d1 < 0 && d2 > 0)) && ((d3 > 0 && d4 < 0) || (d3 < 0 && d4 > 0));
        }

        private static double Cross(PointF a, PointF b, PointF c) => (double)(b.X - a.X) * (c.Y - a.Y) - (double)(b.Y - a.Y) * (c.X - a.X);

        /// <summary>Round cursor that shows exactly what the eraser covers, visible on dark and light boards.</summary>
        internal void SetEraserCursor()
        {
            int diameter = Math.Min(250, EraserDiameterPx);
            int size = diameter + 6;
            using (var bitmap = new Bitmap(size, size, PixelFormat.Format32bppArgb))
            {
                using (var g = Graphics.FromImage(bitmap))
                {
                    // Only opaque pixels: Windows cursors render translucency inconsistently.
                    // A dark ring outside a white ring reads on the white board, the dark board and slides.
                    g.SmoothingMode = SmoothingMode.None;
                    var outer = new Rectangle(1, 1, diameter + 3, diameter + 3);
                    var inner = new Rectangle(3, 3, diameter - 1, diameter - 1);
                    using (var dark = new Pen(Color.FromArgb(255, 24, 32, 44), 2f))
                        g.DrawEllipse(dark, outer);
                    using (var light = new Pen(Color.White, 2f))
                        g.DrawEllipse(light, inner);
                    int c = size / 2;
                    using (var dot = new SolidBrush(Color.FromArgb(255, 24, 32, 44)))
                        g.FillRectangle(dot, c - 1, c - 1, 2, 2);
                }
                SetOwnedCursor(bitmap, ref eraserCursorHandle);
            }
        }

        /// <summary>
        /// Shows <paramref name="bitmap"/> as the board cursor (hot spot in the center) and frees the
        /// previous cursor kept in <paramref name="slot"/>. Built with CreateIconIndirect: no resizing,
        /// and the colors are kept (WinForms' Cursor(Stream) turned the white pen tip black).
        /// </summary>
        private void SetOwnedCursor(Bitmap bitmap, ref IntPtr slot)
        {
            IntPtr handle = CreateRawCursor(bitmap, bitmap.Width / 2, bitmap.Height / 2);
            if (handle == IntPtr.Zero)
            {
                IC.Cursor = System.Windows.Forms.Cursors.Cross;
                return;
            }
            System.Windows.Forms.Cursor previous = IC.Cursor;
            IC.Cursor = new System.Windows.Forms.Cursor(handle);
            if (Equals(previous?.Tag, 2))
                previous.Dispose();
            if (slot != IntPtr.Zero)
                DestroyIcon(slot);
            slot = handle;
        }

        /// <summary>
        /// Builds a cursor of any size from a 32-bit DIB with straight alpha. GetHbitmap would
        /// flatten the translucent pixels, and WinForms' Cursor(Stream) may resize the image.
        /// </summary>
        private static IntPtr CreateRawCursor(Bitmap bitmap, int hotX, int hotY)
        {
            IntPtr color = IntPtr.Zero, mask = IntPtr.Zero;
            try
            {
                int width = bitmap.Width, height = bitmap.Height;
                var header = new BitmapInfoHeader
                {
                    biSize = Marshal.SizeOf(typeof(BitmapInfoHeader)), biWidth = width, biHeight = -height,
                    biPlanes = 1, biBitCount = 32, biCompression = 0
                };
                color = CreateDIBSection(IntPtr.Zero, ref header, 0, out IntPtr bits, IntPtr.Zero, 0);
                if (color == IntPtr.Zero)
                    return IntPtr.Zero;
                BitmapData data = bitmap.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                try
                {
                    var row = new byte[width * 4];
                    for (int y = 0; y < height; y++)
                    {
                        Marshal.Copy(IntPtr.Add(data.Scan0, y * data.Stride), row, 0, row.Length);
                        Marshal.Copy(row, 0, IntPtr.Add(bits, y * width * 4), row.Length);
                    }
                }
                finally { bitmap.UnlockBits(data); }
                // The AND mask is ignored when the color bitmap carries alpha; keep it empty (all zero).
                mask = CreateBitmap(width, height, 1, 1, new byte[((width + 15) / 16) * 2 * height]);
                var info = new IconInfo { fIcon = false, xHotspot = hotX, yHotspot = hotY, hbmMask = mask, hbmColor = color };
                return CreateIconIndirect(ref info);
            }
            catch
            {
                return IntPtr.Zero;
            }
            finally
            {
                if (color != IntPtr.Zero) DeleteObject(color);
                if (mask != IntPtr.Zero) DeleteObject(mask);
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct IconInfo
        {
            public bool fIcon;
            public int xHotspot;
            public int yHotspot;
            public IntPtr hbmMask;
            public IntPtr hbmColor;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct BitmapInfoHeader
        {
            public int biSize;
            public int biWidth;
            public int biHeight;
            public short biPlanes;
            public short biBitCount;
            public int biCompression;
            public int biSizeImage;
            public int biXPelsPerMeter;
            public int biYPelsPerMeter;
            public int biClrUsed;
            public int biClrImportant;
        }

        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateDIBSection(IntPtr hdc, ref BitmapInfoHeader header, uint usage, out IntPtr bits, IntPtr section, uint offset);

        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateBitmap(int width, int height, uint planes, uint bitsPerPixel, byte[] bits);

        [DllImport("user32.dll")]
        private static extern IntPtr CreateIconIndirect(ref IconInfo icon);

        [DllImport("user32.dll")]
        private static extern bool DestroyIcon(IntPtr handle);

        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr handle);
    }
}
