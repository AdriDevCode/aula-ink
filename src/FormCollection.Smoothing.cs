using System;
using System.Collections.Generic;
using System.Drawing;
using Microsoft.Ink;

namespace gInk
{
    /// <summary>
    /// Smoothing of freehand ink drawn with the mouse or a finger. A digital pen is left untouched.
    /// It averages each point with its neighbours along the stroke (Gaussian by arc length), keeps
    /// the ends fixed and never averages across a sharp corner, so a rectangle, a check mark or a
    /// letter drawn by hand keeps its corners while the tremble of the mouse disappears.
    /// The live preview and the final stroke use the same function, so the line does not jump
    /// when the button is released. Shape tools (line, rectangle, ellipse...) are not affected.
    /// </summary>
    public partial class FormCollection
    {
        /// <summary>Smoothing radius, in logical pixels, for each MouseSmoothing level.</summary>
        private static readonly float[] SmoothingRadius = { 0f, 5f, 8f, 12f };
        private const int SmoothingPasses = 2;
        private const double CornerCosine = 0.5; // turns sharper than 60° are kept as corners

        private bool smoothCurrentStroke;
        private readonly Ink smoothingScratch = new Ink();

        /// <summary>True while a mouse or touch freehand stroke that will be smoothed is being drawn.</summary>
        internal bool SmoothingCurrentStroke => smoothCurrentStroke && Root.MouseSmoothing > 0 && Root.ToolSelected == Tools.Hand;

        private void BeginSmoothingDecision(InkCollectorCursorDownEventArgs e)
        {
            smoothCurrentStroke = false;
            try
            {
                smoothCurrentStroke = Root.MouseSmoothing > 0 && Root.ToolSelected == Tools.Hand && !Root.EraserMode &&
                                      !Root.LassoMode && !ZoomCapturing && e.Cursor.Tablet.DeviceKind != TabletDeviceKind.Pen;
            }
            catch
            {
                smoothCurrentStroke = false;
            }
        }

        private double SmoothingRadiusInk()
        {
            if (Root.FormDisplay?.gOneStrokeCanvus == null)
                return 0;
            float px = SmoothingRadius[Math.Max(0, Math.Min(SmoothingRadius.Length - 1, Root.MouseSmoothing))] * DeviceDpi / 96f;
            Point zero = Point.Empty, edge = new Point((int)Math.Round(px * 100), 0);
            IC.Renderer.PixelToInkSpace(Root.FormDisplay.gOneStrokeCanvus, ref zero);
            IC.Renderer.PixelToInkSpace(Root.FormDisplay.gOneStrokeCanvus, ref edge);
            return Math.Abs(edge.X - zero.X) / 100.0;
        }

        /// <summary>Applies the smoothing to a finished stroke (same points, other packet data untouched).</summary>
        internal void SmoothFinishedStroke(Stroke stroke)
        {
            if (!SmoothingCurrentStroke)
                return;
            smoothCurrentStroke = false;
            try
            {
                Point[] points = stroke.GetPoints();
                Point[] smooth = SmoothPoints(points, SmoothingRadiusInk());
                if (smooth != null)
                    stroke.SetPoints(smooth);
            }
            catch (Exception error)
            {
                Console.WriteLine("Smoothing: " + error.Message);
            }
        }

        /// <summary>
        /// Stroke to draw for the live preview: a smoothed copy in a scratch Ink, or the stroke
        /// itself when smoothing does not apply.
        /// </summary>
        internal Stroke PreviewStroke(Stroke stroke)
        {
            if (!SmoothingCurrentStroke || stroke == null || stroke.Deleted || stroke.PacketCount < 4)
                return stroke;
            try
            {
                Point[] smooth = SmoothPoints(stroke.GetPoints(), SmoothingRadiusInk());
                if (smooth == null)
                    return stroke;
                smoothingScratch.DeleteStrokes();
                Stroke copy = smoothingScratch.CreateStroke(smooth);
                copy.DrawingAttributes = stroke.DrawingAttributes;
                return copy;
            }
            catch
            {
                return stroke;
            }
        }

        /// <summary>
        /// Corner-preserving Gaussian smoothing by arc length. Returns null when there is nothing to do.
        /// Public for the tests.
        /// </summary>
        public static Point[] SmoothPoints(Point[] points, double radius)
        {
            int n = points?.Length ?? 0;
            if (n < 4 || radius < 1)
                return null;

            var arc = new double[n];
            for (int i = 1; i < n; i++)
                arc[i] = arc[i - 1] + Math.Sqrt(Sq(points[i].X - points[i - 1].X) + Sq(points[i].Y - points[i - 1].Y));
            if (arc[n - 1] < radius)
                return null; // a dot or a tiny tick: leave it as drawn

            // 1. Corners: the direction before and after the point turns sharply. It is measured over
            //    twice the radius so the small zig-zag of a trembling hand is not taken for a corner.
            double span = 2 * radius;
            var sharpness = new double[n];
            int back = 0, ahead = 0;
            for (int i = 1; i < n - 1; i++)
            {
                while (back + 1 < i && arc[i] - arc[back + 1] >= span) back++;
                if (ahead < i) ahead = i;
                while (ahead < n - 1 && arc[ahead] - arc[i] < span) ahead++;
                if (arc[i] - arc[back] < span * .6 || arc[ahead] - arc[i] < span * .6)
                    continue;
                double ax = points[i].X - points[back].X, ay = points[i].Y - points[back].Y;
                double bx = points[ahead].X - points[i].X, by = points[ahead].Y - points[i].Y;
                double la = Math.Sqrt(ax * ax + ay * ay), lb = Math.Sqrt(bx * bx + by * by);
                if (la <= 0 || lb <= 0)
                    continue;
                double cosine = (ax * bx + ay * by) / (la * lb);
                if (cosine < CornerCosine)
                    sharpness[i] = 1 - cosine;
            }
            var anchors = new List<int> { 0 };
            for (int i = 1; i < n - 1; i++)
            {
                if (sharpness[i] <= 0)
                    continue;
                // keep only the sharpest point of each corner
                bool best = true;
                for (int j = i - 1; j >= 1 && arc[i] - arc[j] < span && best; j--)
                    if (sharpness[j] > sharpness[i]) best = false;
                for (int j = i + 1; j < n - 1 && arc[j] - arc[i] < span && best; j++)
                    if (sharpness[j] >= sharpness[i]) best = false;
                if (best)
                    anchors.Add(i);
            }
            anchors.Add(n - 1);

            // 2. Smooth each run between anchors with a symmetric window (no shrinking at the ends).
            //    Two light passes remove the tremble better than one wide one and keep the shape.
            var source = new double[n, 2];
            for (int i = 0; i < n; i++) { source[i, 0] = points[i].X; source[i, 1] = points[i].Y; }
            double sigma = radius / 2;
            double twoSigma2 = 2 * sigma * sigma;
            for (int pass = 0; pass < SmoothingPasses; pass++)
            {
                var next = (double[,])source.Clone();
                for (int k = 0; k + 1 < anchors.Count; k++)
                {
                    int start = anchors[k], end = anchors[k + 1];
                    for (int i = start + 1; i < end; i++)
                    {
                        double half = Math.Min(2 * sigma, Math.Min(arc[i] - arc[start], arc[end] - arc[i]));
                        if (half <= 0)
                            continue;
                        double sx = 0, sy = 0, sw = 0;
                        for (int j = i; j >= start && arc[i] - arc[j] <= half; j--)
                        {
                            double w = Math.Exp(-Sq(arc[i] - arc[j]) / twoSigma2);
                            sx += source[j, 0] * w; sy += source[j, 1] * w; sw += w;
                        }
                        for (int j = i + 1; j <= end && arc[j] - arc[i] <= half; j++)
                        {
                            double w = Math.Exp(-Sq(arc[j] - arc[i]) / twoSigma2);
                            sx += source[j, 0] * w; sy += source[j, 1] * w; sw += w;
                        }
                        next[i, 0] = sx / sw;
                        next[i, 1] = sy / sw;
                    }
                }
                source = next;
            }

            var result = new Point[n];
            bool changed = false;
            for (int i = 0; i < n; i++)
            {
                result[i] = new Point((int)Math.Round(source[i, 0]), (int)Math.Round(source[i, 1]));
                changed |= result[i] != points[i];
            }
            return changed ? result : null;
        }

        private static double Sq(double value) => value * value;
    }
}
