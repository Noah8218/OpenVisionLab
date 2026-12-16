using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace OpenVisionLab
{
    internal sealed class WorkbenchViewerPixelSignal
    {
        private readonly BitmapSource output, original;
        private readonly int split;
        private readonly byte[] pixel = new byte[4];

        internal WorkbenchViewerPixelSignal(BitmapSource output, BitmapSource original = null, int split = 0)
        {
            this.output = AsBgra(output);
            this.original = original == null ? null : AsBgra(original);
            this.split = split;
        }

        internal int Width => output.PixelWidth;
        internal int Height => output.PixelHeight;

        internal ViewerPixel At(int x, int y)
        {
            (x < split && original != null ? original : output).CopyPixels(new Int32Rect(x, y, 1, 1), pixel, 4, 0);
            return new ViewerPixel(pixel[2], pixel[1], pixel[0]);
        }

        internal (int[] Gray, int[] Edge) Profile(Point start, Point end)
        {
            int last = (int)Math.Max(Math.Abs(end.X - start.X), Math.Abs(end.Y - start.Y));
            int[] gray = new int[last + 1];
            int[] edges = new int[last + 1];
            for (int i = 0; i <= last; i++)
            {
                double t = last == 0 ? 0 : (double)i / last;
                int x = (int)Math.Round(start.X + (end.X - start.X) * t);
                int y = (int)Math.Round(start.Y + (end.Y - start.Y) * t);
                gray[i] = At(x, y).Gray;
                if (i > 0) { edges[i] = Math.Abs(gray[i] - gray[i - 1]); }
            }
            return (gray, edges);
        }

        internal int[] Histogram(Int32Rect roi)
        {
            int[] counts = new int[256];
            int stride = checked(roi.Width * 4);
            int rowsPerRead = Math.Clamp(256 * 1024 / stride, 1, roi.Height);
            byte[] buffer = new byte[rowsPerRead * stride];
            int left = original == null ? 0 : Math.Clamp(split - roi.X, 0, roi.Width);
            for (int y = roi.Y; y < roi.Y + roi.Height; y += rowsPerRead)
            {
                int rows = Math.Min(rowsPerRead, roi.Y + roi.Height - y);
                if (left > 0) { original.CopyPixels(new Int32Rect(roi.X, y, left, rows), buffer, stride, 0); }
                if (left < roi.Width)
                {
                    output.CopyPixels(new Int32Rect(roi.X + left, y, roi.Width - left, rows), buffer, stride, left * 4);
                }
                for (int i = 0; i < rows * stride; i += 4)
                {
                    counts[ViewerPixel.Intensity(buffer[i + 2], buffer[i + 1], buffer[i])]++;
                }
            }
            return counts;
        }

        private static BitmapSource AsBgra(BitmapSource source)
        {
            if (source.Format == PixelFormats.Bgra32) return source;
            var converted = new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0D);
            converted.Freeze();
            return converted;
        }
    }

    internal readonly record struct ViewerPixel(int Red, int Green, int Blue)
    {
        internal int Gray => Intensity(Red, Green, Blue);
        internal static int Intensity(int red, int green, int blue) => (299 * red + 587 * green + 114 * blue + 500) / 1000;

        internal (double Hue, double Saturation, double Value) Hsv
        {
            get
            {
                int highest = Math.Max(Red, Math.Max(Green, Blue));
                int lowest = Math.Min(Red, Math.Min(Green, Blue));
                int difference = highest - lowest;
                if (difference == 0) return (0, 0, highest * 100D / 255);
                double hue = highest == Red ? (Green - Blue) / (double)difference
                    : highest == Green ? (Blue - Red) / (double)difference + 2 : (Red - Green) / (double)difference + 4;
                return ((hue * 60 + 360) % 360, difference * 100D / highest, highest * 100D / 255);
            }
        }
    }
}
