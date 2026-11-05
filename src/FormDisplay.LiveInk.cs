using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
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
                TryRenderFreehandPreview();
        }

        private bool TryRenderFreehandPreview()
        {
            var canvas = Root.FormCollection;
            if (canvas == null || !canvas.Visible || Root.LegacyToolbar || Root.DirectX ||
                Root.UponAllDrawingUpdate || !Root.InkVisible || Root.Snapping != 0 ||
                Root.ToolSelected != Tools.Hand || Root.LassoMode || Root.EraserMode ||
                canvas.ZoomCapturing || canvas.SpotLightMode || canvas.SpotLightTemp || MemoSpotLight ||
                !canvas.IC.CollectingInk || gOutCanvus == null)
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
            DrawOneStroke(gOutCanvus, stroke, Root.FormCollection.IC.DefaultDrawingAttributes);

            bool partial = PresentDirtyRegion(dirty);
            if (!partial)
                UpdateFormDisplay(true, true);
            return partial;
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
