using System.Windows;
using System.Windows.Media;

namespace OpenVisionLab
{
    internal sealed class VisionHueTrack : FrameworkElement
    {
        public static readonly DependencyProperty TrackBackgroundProperty = DependencyProperty.Register(
            "TrackBackground", typeof(Brush), typeof(VisionHueTrack),
            new FrameworkPropertyMetadata(Brushes.Transparent, FrameworkPropertyMetadataOptions.AffectsRender));

        public static readonly DependencyProperty MarkBrushProperty = DependencyProperty.Register(
            "MarkBrush", typeof(Brush), typeof(VisionHueTrack),
            new FrameworkPropertyMetadata(Brushes.Transparent, FrameworkPropertyMetadataOptions.AffectsRender));

        private static readonly Brush Spectrum = MakeSpectrum();
        private int minimum;
        private int maximum = 179;

        public void SetRange(int minimum, int maximum)
        {
            this.minimum = minimum;
            this.maximum = maximum;
            InvalidateVisual();
        }

        protected override void OnRender(DrawingContext drawingContext)
        {
            if (ActualWidth < 6) { return; }

            var track = new Rect(2, 3, ActualWidth - 4, 6);
            var background = (Brush)GetValue(TrackBackgroundProperty);
            var marker = (Brush)GetValue(MarkBrushProperty);
            drawingContext.DrawRoundedRectangle(Spectrum, null, track, 2, 2);
            if (minimum is < 0 or > 179 || maximum is < 0 or > 179)
            {
                Shade(track.Left, track.Right);
                return;
            }

            // OpenCV degrees are integer and inclusive. A wrapped range selects both ends of the track.
            double start = track.Left + (track.Width * minimum / 180);
            double end = track.Left + (track.Width * (maximum + 1) / 180);
            if (minimum <= maximum)
            {
                Shade(track.Left, start);
                Shade(end, track.Right);
            }
            else
            {
                Shade(end, start);
            }

            drawingContext.DrawRoundedRectangle(marker, new Pen(background, 1), new Rect(start - 2, 1, 4, 10), 1, 1);
            drawingContext.DrawRoundedRectangle(marker, new Pen(background, 1), new Rect(end - 2, 1, 4, 10), 1, 1);

            void Shade(double left, double right)
            {
                if (right <= left) { return; }
                drawingContext.PushOpacity(0.72);
                drawingContext.DrawRectangle(background, null, new Rect(left, track.Top, right - left, track.Height));
                drawingContext.Pop();
            }
        }

        private static Brush MakeSpectrum()
        {
            // These colors represent the hue signal, while markers and contrast follow the workbench palette.
            Color[] samples = { Colors.Red, Colors.Yellow, Colors.Lime, Colors.Cyan, Colors.Blue, Colors.Magenta, Colors.Red };
            var brush = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) };
            for (int i = 0; i < samples.Length; i++)
                brush.GradientStops.Add(new GradientStop(samples[i], (double)i / (samples.Length - 1)));
            brush.Freeze();
            return brush;
        }
    }
}
