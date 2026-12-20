using System;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace OpenVisionLab
{
    public sealed class WorkbenchViewerPlot : FrameworkElement
    {
        public static readonly DependencyProperty AxisBrushProperty = PlotBrush(nameof(AxisBrush));
        public static readonly DependencyProperty PrimaryBrushProperty = PlotBrush(nameof(PrimaryBrush));
        public static readonly DependencyProperty SecondaryBrushProperty = PlotBrush(nameof(SecondaryBrush));
        public static readonly DependencyProperty RangeBrushProperty = PlotBrush(nameof(RangeBrush));
        public Brush AxisBrush { get => (Brush)GetValue(AxisBrushProperty); set => SetValue(AxisBrushProperty, value); }
        public Brush PrimaryBrush { get => (Brush)GetValue(PrimaryBrushProperty); set => SetValue(PrimaryBrushProperty, value); }
        public Brush SecondaryBrush { get => (Brush)GetValue(SecondaryBrushProperty); set => SetValue(SecondaryBrushProperty, value); }
        public Brush RangeBrush { get => (Brush)GetValue(RangeBrushProperty); set => SetValue(RangeBrushProperty, value); }

        private int[] primary, edge;
        private int minimum, maximum, peakSample;

        internal void Plot(int[] values, int[] edgeStrength = null, int minimum = 0, int maximum = 255, int peakSample = -1)
        {
            primary = values;
            edge = edgeStrength;
            this.minimum = minimum;
            this.maximum = maximum;
            this.peakSample = peakSample;
            InvalidateVisual();
        }

        protected override void OnRender(DrawingContext drawing)
        {
            if (primary == null || ActualWidth <= 4 || ActualHeight <= 4) return;
            double width = ActualWidth - 4;
            double height = ActualHeight - 4;
            drawing.PushTransform(new TranslateTransform(2, 2));
            drawing.DrawRectangle(null, new Pen(AxisBrush, 1), new Rect(0, 0, width, height));
            if (edge == null)
            {
                int peak = Math.Max(1, primary.Max());
                double bin = width / 256;
                if (maximum >= minimum)
                    drawing.DrawRectangle(RangeBrush, null, new Rect(minimum * bin, 0, (maximum - minimum + 1) * bin, height));
                for (int i = 0; i < primary.Length; i++)
                {
                    double bar = primary[i] * height / peak;
                    drawing.DrawRectangle(PrimaryBrush, null, new Rect(i * bin, height - bar, bin, bar));
                }
                if (maximum >= minimum)
                {
                    var marker = new Pen(SecondaryBrush, 1);
                    drawing.DrawLine(marker, new Point(minimum * bin, 0), new Point(minimum * bin, height));
                    drawing.DrawLine(marker, new Point((maximum + 1) * bin, 0), new Point((maximum + 1) * bin, height));
                }
            }
            else
            {
                DrawSeries(primary, PrimaryBrush);
                DrawSeries(edge, SecondaryBrush);
                if (peakSample > 0 && peakSample < edge.Length)
                {
                    double position = (peakSample - .5) * width / (edge.Length - 1);
                    drawing.DrawLine(new Pen(SecondaryBrush, 1) { DashStyle = DashStyles.Dash }, new Point(position, 0), new Point(position, height));
                }
            }
            drawing.Pop();

            void DrawSeries(int[] values, Brush brush)
            {
                if (values.Length < 2) return;
                var trace = new StreamGeometry();
                using (var path = trace.Open())
                {
                    path.BeginFigure(new Point(0, height * (1 - values[0] / 255D)), false, false);
                    for (int i = 1; i < values.Length; i++)
                    {
                        path.LineTo(new Point(i * width / (values.Length - 1), height * (1 - values[i] / 255D)), true, false);
                    }
                }
                trace.Freeze();
                drawing.DrawGeometry(null, new Pen(brush, 1), trace);
            }
        }

        private static DependencyProperty PlotBrush(string name) => DependencyProperty.Register(name, typeof(Brush),
            typeof(WorkbenchViewerPlot), new FrameworkPropertyMetadata(Brushes.Transparent, FrameworkPropertyMetadataOptions.AffectsRender));
    }
}
