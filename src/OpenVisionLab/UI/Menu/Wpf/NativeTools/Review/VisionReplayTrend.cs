using System;
using System.Linq;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace OpenVisionLab
{
    internal sealed class VisionReplayTrend : FrameworkElement
    {
        public static readonly DependencyProperty SeriesProperty = DependencyProperty.Register(nameof(Series),
            typeof(VisionReplayDistribution), typeof(VisionReplayTrend),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

        public VisionReplayDistribution Series
        {
            get => (VisionReplayDistribution)GetValue(SeriesProperty);
            set => SetValue(SeriesProperty, value);
        }

        protected override void OnRender(DrawingContext dc)
        {
            var series = Series;
            if (series == null || ActualWidth <= 10 || ActualHeight <= 10) return;
            var values = series.Points.Select(p => p.Value).Append(series.Low).Append(series.High).OfType<double>().ToArray();
            if (values.Length == 0) return;
            double min = values.Min(), max = values.Max();
            if (!double.IsFinite(max - min)) return;
            double Y(double value) => min == max ? (ActualHeight - 16) / 2 : 6 + (ActualHeight - 28) * ((max - value) / (max - min));
            Brush BrushFor(string name) => (Brush)FindResource("OpenVision.Workbench." + name + "Brush");
            var accent = BrushFor("Accent");
            var limit = new Pen(BrushFor("SecondaryText"), 1) { DashStyle = DashStyles.Dash };
            var line = new Pen(accent, 1.5);
            var outside = BrushFor("Ng");
            foreach (double bound in new[] { series.Low, series.High }.OfType<double>())
                dc.DrawLine(limit, new Point(0, Y(bound)), new Point(ActualWidth, Y(bound)));
            Point? previous = null;
            int interval = Math.Max(1, (int)Math.Ceiling(series.Points.Length * 54d / ActualWidth));
            var type = new Typeface(SystemFonts.MessageFontFamily, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
            foreach (var item in series.Points)
            {
                double x = series.Points.Length == 1 ? ActualWidth / 2 : 6 + (ActualWidth - 12) * item.Index / (series.Points.Length - 1);
                if (item.Index % interval == 0)
                {
                    var label = new FormattedText((item.Index + 1).ToString(CultureInfo.CurrentCulture),
                        CultureInfo.CurrentCulture, FlowDirection.LeftToRight, type, 11, limit.Brush, VisualTreeHelper.GetDpi(this).PixelsPerDip);
                    dc.DrawText(label, new Point(Math.Clamp(x - label.Width / 2, 0, Math.Max(0, ActualWidth - label.Width)), ActualHeight - 16));
                }
                if (item.Value is not double value) { previous = null; continue; }
                var point = new Point(x, Y(value));
                if (previous is Point start) dc.DrawLine(line, start, point);
                dc.DrawEllipse(item.Outside ? outside : accent, null, point, 3.5, 3.5);
                previous = point;
            }
        }
    }
}
