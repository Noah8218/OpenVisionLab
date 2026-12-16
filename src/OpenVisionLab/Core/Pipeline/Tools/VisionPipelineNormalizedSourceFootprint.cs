using OpenCvSharp;
using OpenVisionLab.Vision2D.Result;
using System;

namespace OpenVisionLab
{
    // A direct NormalizeImage output maps pixel centers back into the source through WarpAffine's inverse.
    internal sealed class VisionPipelineNormalizedSourceFootprint
    {
        private const double CoordinateTolerance = 1e-8;

        private readonly double xx;
        private readonly double xy;
        private readonly double xOffset;
        private readonly double yx;
        private readonly double yy;
        private readonly double yOffset;
        private readonly double minimumX;
        private readonly double maximumX;
        private readonly double minimumY;
        private readonly double maximumY;

        private VisionPipelineNormalizedSourceFootprint(Mat inverse, int width, int height, int margin)
        {
            xx = Read(inverse, 0, 0);
            xy = Read(inverse, 0, 1);
            xOffset = Read(inverse, 0, 2);
            yx = Read(inverse, 1, 0);
            yy = Read(inverse, 1, 1);
            yOffset = Read(inverse, 1, 2);
            // Cubic and Lanczos read beyond the nearest pixel pair at fractional positions.
            // At exact integer sampling their other taps have zero weight.
            minimumX = IsWhole(xx) && IsWhole(xy) && IsWhole(xOffset) ? 0d : margin;
            minimumY = IsWhole(yx) && IsWhole(yy) && IsWhole(yOffset) ? 0d : margin;
            maximumX = width - 1d - minimumX;
            maximumY = height - 1d - minimumY;
        }

        internal static VisionPipelineNormalizedSourceFootprint Create(
            Mat warpMatrix, int sourceWidth, int sourceHeight, InterpolationFlags interpolation)
        {
            using Mat inverse = new Mat();
            Cv2.InvertAffineTransform(warpMatrix, inverse);
            return new VisionPipelineNormalizedSourceFootprint(inverse, sourceWidth, sourceHeight, GetInterpolationMargin(interpolation));
        }

        internal bool Contains(Rect region)
        {
            double right = (long)region.X + region.Width - 1;
            double bottom = (long)region.Y + region.Height - 1;
            // Each affine coordinate attains its minimum and maximum at an extreme pixel center.
            return Contains(region.X, region.Y) && Contains(region.X, bottom)
                && Contains(right, region.Y) && Contains(right, bottom);
        }

        internal static bool TryContains(
            AffineTransformResult transform, Size outputSize, Rect region, out bool contained)
        {
            contained = false;
            if (transform == null || transform.OutputImageSize != outputSize
                || transform.Interpolation is not (InterpolationFlags.Nearest or InterpolationFlags.Linear
                    or InterpolationFlags.Cubic or InterpolationFlags.Lanczos4))
            {
                return false;
            }

            int margin = GetInterpolationMargin(transform.Interpolation);
            double marginX = margin;
            double marginY = margin;
            if (margin > 0)
            {
                if (!transform.TryMapToSource(new Point2d(0, 0), out Point2d origin)
                    || !transform.TryMapToSource(new Point2d(1, 0), out Point2d xUnit)
                    || !transform.TryMapToSource(new Point2d(0, 1), out Point2d yUnit))
                {
                    return false;
                }

                marginX = IsWhole(origin.X) && IsWhole(xUnit.X - origin.X) && IsWhole(yUnit.X - origin.X) ? 0d : margin;
                marginY = IsWhole(origin.Y) && IsWhole(xUnit.Y - origin.Y) && IsWhole(yUnit.Y - origin.Y) ? 0d : margin;
            }

            // Bound interpolation support using pixel centers. The affine extrema of an ROI
            // are at its corners. Do not depend on WarpAffine rounding a border tap to zero.
            double right = (long)region.X + region.Width - 1;
            double bottom = (long)region.Y + region.Height - 1;
            if (!transform.TryMapToSource(new Point2d(region.X, region.Y), out Point2d topLeft)
                || !transform.TryMapToSource(new Point2d(right, region.Y), out Point2d topRight)
                || !transform.TryMapToSource(new Point2d(region.X, bottom), out Point2d bottomLeft)
                || !transform.TryMapToSource(new Point2d(right, bottom), out Point2d bottomRight))
            {
                return false;
            }

            Size sourceSize = transform.SourceImageSize;
            bool IsSupported(Point2d point) =>
                point.X >= marginX - CoordinateTolerance && point.X <= sourceSize.Width - 1d - marginX + CoordinateTolerance
                && point.Y >= marginY - CoordinateTolerance && point.Y <= sourceSize.Height - 1d - marginY + CoordinateTolerance;
            contained = IsSupported(topLeft) && IsSupported(topRight) && IsSupported(bottomLeft) && IsSupported(bottomRight);
            return true;
        }

        internal Point2d Map(double x, double y) => new(xx * x + xy * y + xOffset, yx * x + yy * y + yOffset);

        private bool Contains(double x, double y)
        {
            Point2d mapped = Map(x, y);
            double sourceX = mapped.X, sourceY = mapped.Y;
            return sourceX >= minimumX - CoordinateTolerance && sourceX <= maximumX + CoordinateTolerance
                && sourceY >= minimumY - CoordinateTolerance && sourceY <= maximumY + CoordinateTolerance;
        }

        private static bool IsWhole(double value) => Math.Abs(value - Math.Round(value)) <= CoordinateTolerance;

        private static int GetInterpolationMargin(InterpolationFlags interpolation) => interpolation switch
        {
            InterpolationFlags.Cubic => 1,
            InterpolationFlags.Lanczos4 => 3,
            _ => 0
        };

        private static double Read(Mat matrix, int row, int column)
        {
            double value = matrix.At<double>(row, column);
            return double.IsFinite(value) ? value : throw new InvalidOperationException("NormalizeImage inverse transform is not finite.");
        }
    }
}
