using OpenCvSharp;
using System;
using System.Globalization;
using System.Linq;
using Point = System.Windows.Point;
using Vector = System.Windows.Vector;

namespace OpenVisionLab
{
    internal sealed record WorkbenchMaskShape(Point[] Points, bool IsRectangle)
    {
        internal string Serialize()
        {
            static string Numbers(params double[] values) => string.Join(",", values.Select(value => value.ToString("R", CultureInfo.InvariantCulture)));
            if (!IsRectangle) return string.Join(";", Points.Select(point => Numbers(point.X, point.Y)));

            Vector width = Points[1] - Points[0], height = Points[3] - Points[0];
            Point center = Points[0] + (width + height) / 2;
            return Numbers(center.X - width.Length / 2, center.Y - height.Length / 2, width.Length, height.Length,
                Math.Atan2(width.Y, width.X) * 180 / Math.PI);
        }

        internal static WorkbenchMaskShape[] Read(string text, string operation)
        {
            if (string.IsNullOrWhiteSpace(text)) return Array.Empty<WorkbenchMaskShape>();
            if (!VisionPipelineRegionMask.TryRead(text, operation, out var polygons)) return null;
            string[] lines = text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            return polygons.Select((polygon, index) => new WorkbenchMaskShape(
                polygon.Select(point => new Point(point.X, point.Y)).ToArray(), !lines[index].Contains(';'))).ToArray();
        }

        internal static WorkbenchMaskShape Rectangle(Point a, Point b) => new(new[]
        {
            new Point(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y)), new Point(Math.Max(a.X, b.X), Math.Min(a.Y, b.Y)),
            new Point(Math.Max(a.X, b.X), Math.Max(a.Y, b.Y)), new Point(Math.Min(a.X, b.X), Math.Max(a.Y, b.Y))
        }, true);

        internal Point Center => new(Points.Average(point => point.X), Points.Average(point => point.Y));

        internal WorkbenchMaskShape Move(Vector delta) => this with { Points = Points.Select(point => point + delta).ToArray() };

        internal WorkbenchMaskShape Rotate(Point from, Point to)
        {
            Point center = Center;
            Vector start = from - center, end = to - center;
            if (end.LengthSquared <= 1e-10) return this;
            double angle = Math.Atan2(end.Y, end.X) - Math.Atan2(start.Y, start.X);
            (double sin, double cos) = Math.SinCos(angle);
            return this with { Points = Points.Select(point =>
            {
                Vector delta = point - center;
                return center + new Vector(delta.X * cos - delta.Y * sin, delta.X * sin + delta.Y * cos);
            }).ToArray() };
        }

        internal WorkbenchMaskShape Resize(int index, Point target)
        {
            Point[] points = (Point[])Points.Clone();
            if (IsRectangle)
            {
                int opposite = (index + 2) % 4, next = (index + 1) % 4, previous = (index + 3) % 4;
                Vector axisA = points[next] - points[opposite], axisB = points[previous] - points[opposite];
                axisA.Normalize();
                axisB.Normalize();
                Vector offset = target - points[opposite];
                double lengthA = Vector.Multiply(offset, axisA), lengthB = Vector.Multiply(offset, axisB);
                if (lengthA <= 0 || lengthB <= 0) return null;
                points[next] = points[opposite] + lengthA * axisA;
                points[previous] = points[opposite] + lengthB * axisB;
                target = points[opposite] + lengthA * axisA + lengthB * axisB;
            }
            points[index] = target;
            return this with { Points = points };
        }

        internal bool Fits(Size size) =>
            VisionPipelineRegionMask.Fits(Points.Select(point => new Point2d(point.X, point.Y)).ToArray(), size);
    }
}
