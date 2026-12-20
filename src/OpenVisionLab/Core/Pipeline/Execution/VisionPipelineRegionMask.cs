using OpenCvSharp;
using OpenVisionLab.Vision2D.Pipeline;
using OpenVisionLab.Vision2D.Tool;
using PointF = System.Drawing.PointF;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using static OpenVisionLab.VisionPipelineStepLinks;

namespace OpenVisionLab
{
    internal static class VisionPipelineRegionMask
    {
        internal const string Regions = "ROI_MASK_REGIONS";
        internal const string Operation = "ROI_MASK_OPERATION";
        internal static readonly string[] Operations = { "Union", "Intersection", "Difference" };
        internal static bool IsKey(string key) => Same(key, Regions) || Same(key, Operation);
        internal static bool Configured(VisionPipelineStep step) => step?.Parameters.Keys.Any(IsKey) == true;
        internal static bool Supports(VisionPipelineStep step) => Same(step?.ToolType, "GrayRegionStatistics");

        internal static string ValidateSettings(VisionPipelineStep step)
        {
            if (!Configured(step)) return null;
            return Supports(step) && step.Parameters.Keys.Count(IsKey) == 2
                && TryRead(Read(step, Regions), Read(step, Operation), out _)
                ? null : OpenVisionLanguageService.T("Workbench.Region.BadGeometry");
        }

        internal static bool TryRead(string text, string operation, out List<Point2d[]> polygons)
        {
            polygons = new();
            var lines = text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (!Operations.Contains(operation, StringComparer.OrdinalIgnoreCase) || lines.Length is < 1 or > 16) return false;
            foreach (string line in lines)
            {
                var entries = line.Split(';');
                Point2d[] corners;
                if (entries.Length == 1)
                {
                    if (!TryNumbers(line, 5, out var values) || values[2] <= 0 || values[3] <= 0) return false;
                    double halfWidth = values[2] / 2;
                    double halfHeight = values[3] / 2;
                    double angle = (values[4] % 360) * Math.PI / 180;
                    // Cardinal rotations must land exactly on the existing pixel boundaries.
                    (double sin, double cos) = Math.SinCos(angle);
                    if (Math.Abs(sin) < 1e-15) sin = 0;
                    if (Math.Abs(cos) < 1e-15) cos = 0;
                    Point2d Rotate(double x, double y) =>
                        new(values[0] + halfWidth + x * cos - y * sin, values[1] + halfHeight + x * sin + y * cos);
                    corners = new[] { Rotate(-halfWidth, -halfHeight), Rotate(halfWidth, -halfHeight),
                        Rotate(halfWidth, halfHeight), Rotate(-halfWidth, halfHeight) };
                }
                else
                {
                    if (entries.Length is < 3 or > 128) return false;
                    corners = new Point2d[entries.Length];
                    for (int i = 0; i < entries.Length; i++)
                    {
                        if (!TryNumbers(entries[i], 2, out var xy)) return false;
                        corners[i] = new Point2d(xy[0], xy[1]);
                    }
                    if (!IsSimplePolygon(corners)) return false;
                }
                polygons.Add(corners);
            }
            return true;
        }

        internal static void AddOverlays(ICollection<VisionToolOverlay> overlays, IReadOnlyList<Point2d[]> polygons)
        {
            foreach (Point2d[] polygon in polygons)
            {
                for (int i = 0; i < polygon.Length; i++)
                {
                    Point2d start = polygon[i], end = polygon[(i + 1) % polygon.Length];
                    overlays.Add(new VisionToolOverlay
                    {
                        Kind = VisionToolOverlayKind.Line,
                        Start = new PointF((float)start.X, (float)start.Y),
                        End = new PointF((float)end.X, (float)end.Y)
                    });
                }
            }
        }

        internal static Rect Bounds(Point2d[] corners)
        {
            int left = (int)Math.Floor(corners.Min(p => p.X));
            int top = (int)Math.Floor(corners.Min(p => p.Y));
            int right = (int)Math.Ceiling(corners.Max(p => p.X));
            int bottom = (int)Math.Ceiling(corners.Max(p => p.Y));
            return new Rect(left, top, right - left, bottom - top);
        }

        internal static bool Fits(Point2d[] corners, Size image) =>
            corners.All(p => p.X >= 0 && p.Y >= 0 && p.X <= image.Width && p.Y <= image.Height);

        internal static Mat Rasterize(IReadOnlyList<Point2d[]> polygons, string operation, Size image, CancellationToken token)
        {
            // Rasterize in source coordinates. A pixel is selected when its center is inside
            // the polygon, with half-open intervals at opposing edges.
            Mat mask = new Mat(image, MatType.CV_8UC1, Scalar.Black);
            try
            {
                Paint(mask, polygons[0], token);
                if (polygons.Count == 1) return mask;
                using Mat operand = new Mat(image, MatType.CV_8UC1, Scalar.Black);
                foreach (Point2d[] polygon in polygons.Skip(1))
                {
                    token.ThrowIfCancellationRequested();
                    operand.SetTo(Scalar.Black);
                    Paint(operand, polygon, token);
                    if (Same(operation, "Union")) Cv2.BitwiseOr(mask, operand, mask);
                    else if (Same(operation, "Intersection")) Cv2.BitwiseAnd(mask, operand, mask);
                    else
                    {
                        Cv2.BitwiseNot(operand, operand);
                        Cv2.BitwiseAnd(mask, operand, mask);
                    }
                }
                return mask;
            }
            catch
            {
                mask.Dispose();
                throw;
            }
        }

        private static unsafe void Paint(Mat mask, Point2d[] corners, CancellationToken token)
        {
            Rect bounds = Bounds(corners);
            double[] intersections = new double[corners.Length];
            for (int y = bounds.Y; y < bounds.Y + bounds.Height; y++)
            {
                token.ThrowIfCancellationRequested();
                double scanY = y + 0.5;
                int count = 0;
                for (int i = 0; i < corners.Length; i++)
                {
                    Point2d a = corners[i], b = corners[(i + 1) % corners.Length];
                    if ((a.Y > scanY) != (b.Y > scanY))
                        intersections[count++] = a.X + (b.X - a.X) * (scanY - a.Y) / (b.Y - a.Y);
                }
                Array.Sort(intersections, 0, count);
                byte* row = (byte*)mask.Ptr(y);
                for (int i = 0; i + 1 < count; i += 2)
                {
                    int start = (int)Math.Ceiling(intersections[i] - 0.5);
                    int end = (int)Math.Ceiling(intersections[i + 1] - 0.5);
                    new Span<byte>(row + start, end - start).Fill(255);
                }
            }
        }

        private static bool TryNumbers(string text, int count, out double[] values)
        {
            string[] fields = text.Split(',');
            values = new double[count];
            if (fields.Length != count) return false;
            for (int i = 0; i < count; i++)
                if (!VisionPipelineFeatureRoi.Number(fields[i], out values[i])) return false;
            return true;
        }

        private static bool IsSimplePolygon(Point2d[] points)
        {
            if (points.Distinct().Count() != points.Length) return false;
            double area = 0;
            for (int i = 0; i < points.Length; i++)
            {
                Point2d a = points[i], b = points[(i + 1) % points.Length], previous = points[(i + points.Length - 1) % points.Length];
                if (Cross(previous, a, b) == 0
                    && (previous.X - a.X) * (b.X - a.X) + (previous.Y - a.Y) * (b.Y - a.Y) > 0) return false;
                area += a.X * b.Y - a.Y * b.X;
                for (int j = i + 2; j < points.Length; j++)
                {
                    if (i == 0 && j == points.Length - 1) continue;
                    Point2d c = points[j], d = points[(j + 1) % points.Length];
                    if (Intersects(a, b, c, d)) return false;
                }
            }
            return area != 0;
        }

        private static bool Intersects(Point2d a, Point2d b, Point2d c, Point2d d)
        {
            static bool Overlaps(double a, double b, double c, double d) =>
                Math.Max(Math.Min(a, b), Math.Min(c, d)) <= Math.Min(Math.Max(a, b), Math.Max(c, d));
            return Overlaps(a.X, b.X, c.X, d.X) && Overlaps(a.Y, b.Y, c.Y, d.Y)
                && Math.Sign(Cross(a, b, c)) * Math.Sign(Cross(a, b, d)) <= 0
                && Math.Sign(Cross(c, d, a)) * Math.Sign(Cross(c, d, b)) <= 0;
        }

        private static double Cross(Point2d a, Point2d b, Point2d c) =>
            (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
    }
}
