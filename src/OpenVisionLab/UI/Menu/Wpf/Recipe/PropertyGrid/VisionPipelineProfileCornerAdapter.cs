using OpenCvSharp;
using OpenVisionLab.Vision2D.Pipeline;
using System;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Windows.Controls.WpfPropertyGrid;
using static OpenVisionLab.PropertyGridEditorFactory;
using static OpenVisionLab.VisionPipelineStepPropertyMapper;

namespace OpenVisionLab
{
    internal static class VisionPipelineProfileCornerAdapter
    {
        internal static bool TryCreate(VisionPipelineStep step, out object property)
        {
            property = VisionPipelineNormalizer.NormalizeToolType(step?.ToolType) switch
            {
                "curvebandprofile" or "darkbandcurve" => new CurveBandProfileProperty(step),
                "outercornerintersection" or "brightobjectcorner" => new OuterCornerIntersectionProperty(step),
                _ => null
            };
            return property != null;
        }

        internal static bool TrySave(object property, out VisionPipelineStep step)
        {
            step = property is ProfileCornerProperty editor && editor.GetValidationProblem() == null
                ? editor.Capture()
                : null;
            return step != null;
        }

        [CategoryOrder("Step", -1)]
        [CategoryOrder("ROI", 0)]
        [CategoryOrder("Threshold", 10)]
        [CategoryOrder("Measurement", 20)]
        [CategoryOrder("Acceptance", 30)]
        private abstract class ProfileCornerProperty : IPipelineStepMetadata, IVisionPipelineEditValidation
        {
            private readonly int defaultComponentArea;
            protected VisionPipelineStep Original { get; }

            protected ProfileCornerProperty(VisionPipelineStep step, int defaultComponentArea)
            {
                Original = VisionPipelineStepEditService.CopyStep(step);
                this.defaultComponentArea = defaultComponentArea;
                MinComponentArea = GetInt(Original.Parameters, nameof(MinComponentArea), defaultComponentArea);
                PipelineStepName = step.Name;
                InputLayer = step.InputLayer;
                OutputLayer = step.OutputLayer;
                Enabled = step.Enabled;
                UseAcceptance = step.UseAcceptance;
                ExpectedSuccess = step.ExpectedSuccess;
                MaxElapsedMilliseconds = step.MaxElapsedMilliseconds;
                RequiredMessageText = step.RequiredMessageText;
                AcceptanceMetricName = step.AcceptanceMetricName;
                UseAcceptanceMetricMinimum = step.UseAcceptanceMetricMinimum;
                AcceptanceMetricMinimum = step.AcceptanceMetricMinimum;
                UseAcceptanceMetricMaximum = step.UseAcceptanceMetricMaximum;
                AcceptanceMetricMaximum = step.AcceptanceMetricMaximum;
            }

            [PropertyOrder(-3)]
            [Category("Step")]
            [DisplayName("Step Name")]
            public string PipelineStepName { get; set; }

            [PropertyOrder(-2)]
            [Category("Step")]
            [DisplayName("Input Layer")]
            [TypeConverter(typeof(PipelineLayerNameConverter))]
            public string InputLayer { get; set; }

            [PropertyOrder(-1)]
            [Category("Step")]
            [DisplayName("Output Layer")]
            [TypeConverter(typeof(PipelineLayerNameConverter))]
            public string OutputLayer { get; set; }

            [PropertyOrder(0)]
            [Category("Step")]
            [DisplayName("Enabled")]
            public bool Enabled { get; set; }

            [PropertyOrder(1)]
            [Category("Threshold")]
            [DisplayName("Minimum component area (px²)")]
            public int MinComponentArea { get; set; }

            [PropertyOrder(1)]
            [Category("Acceptance")]
            [DisplayName("Use Acceptance")]
            public bool UseAcceptance { get; set; }

            [PropertyOrder(2)]
            [Category("Acceptance")]
            [DisplayName("Expected Success")]
            public bool ExpectedSuccess { get; set; }

            [PropertyOrder(3)]
            [Category("Acceptance")]
            [DisplayName("Max Elapsed (ms)")]
            public double MaxElapsedMilliseconds { get; set; }

            [PropertyOrder(4)]
            [Category("Acceptance")]
            [DisplayName("Required Message")]
            public string RequiredMessageText { get; set; }

            [PropertyOrder(5)]
            [Category("Acceptance")]
            [DisplayName("Acceptance Metric")]
            [TypeConverter(typeof(PipelineMetricNameConverter))]
            public string AcceptanceMetricName { get; set; }

            [Browsable(false)]
            public bool UseAcceptanceMetricMinimum { get; set; }

            [PropertyOrder(7)]
            [Category("Acceptance")]
            [DisplayName("Metric range")]
            [PropertyEditor(typeof(WpgMetricRangeEditor))]
            [MetricRangeEditor(3, nameof(UseAcceptanceMetricMinimum), nameof(AcceptanceMetricMinimum),
                nameof(UseAcceptanceMetricMaximum), nameof(AcceptanceMetricMaximum))]
            public double AcceptanceMetricMinimum { get; set; }

            [Browsable(false)]
            public bool UseAcceptanceMetricMaximum { get; set; }

            [Browsable(false)]
            public double AcceptanceMetricMaximum { get; set; }

            public virtual string GetValidationProblem() => MinComponentArea < 1
                ? OpenVisionLanguageService.T("PropertyGrid.ProfileCorner.InvalidArea")
                : null;

            internal VisionPipelineStep Capture()
            {
                var step = VisionPipelineStepEditService.CopyStep(Original);
                step.Name = PipelineStepName;
                step.InputLayer = InputLayer;
                step.OutputLayer = OutputLayer;
                step.Enabled = Enabled;
                step.UseAcceptance = UseAcceptance;
                step.ExpectedSuccess = ExpectedSuccess;
                step.MaxElapsedMilliseconds = MaxElapsedMilliseconds;
                step.RequiredMessageText = RequiredMessageText;
                step.AcceptanceMetricName = AcceptanceMetricName;
                step.UseAcceptanceMetricMinimum = UseAcceptanceMetricMinimum;
                step.AcceptanceMetricMinimum = AcceptanceMetricMinimum;
                step.UseAcceptanceMetricMaximum = UseAcceptanceMetricMaximum;
                step.AcceptanceMetricMaximum = AcceptanceMetricMaximum;

                SaveInt(step, nameof(MinComponentArea), MinComponentArea, defaultComponentArea);
                SaveToolParameters(step);
                return step;
            }

            protected abstract void SaveToolParameters(VisionPipelineStep step);

            protected void SaveInt(VisionPipelineStep step, string key, int value, int fallback) =>
                SaveChanged(step, key, value, GetInt(Original.Parameters, key, fallback));

            protected void SaveDouble(VisionPipelineStep step, string key, double value, double fallback) =>
                SaveChanged(step, key, value, GetDouble(Original.Parameters, key, fallback));

            protected void SaveBool(VisionPipelineStep step, string key, bool value, bool fallback) =>
                SaveChanged(step, key, value, GetBool(Original.Parameters, key, fallback));

            protected void SaveChanged<T>(VisionPipelineStep step, string key, T value, T baseline)
                where T : IEquatable<T>
            {
                if (!value.Equals(baseline))
                    SaveOriginalKey(step, key, Convert.ToString(value, CultureInfo.InvariantCulture));
            }

            protected void SaveOriginalKey(VisionPipelineStep step, string key, string value)
            {
                string originalKey = Original.Parameters.Keys.FirstOrDefault(
                    candidate => string.Equals(candidate, key, StringComparison.OrdinalIgnoreCase));
                step.Parameters[originalKey ?? key] = value;
            }

            protected static bool IsUnitInterval(double value) => value >= 0 && value <= 1;
        }

        private sealed class CurveBandProfileProperty : ProfileCornerProperty
        {
            private const int DefaultDarkThreshold = 128;
            private const int DefaultMinComponentHeight = 1;
            private const double DefaultMinComponentHeightRatio = 0.60;

            internal CurveBandProfileProperty(VisionPipelineStep step) : base(step, 300)
            {
                USE_ROI = GetBool(step.Parameters, nameof(USE_ROI), false);
                CvROI = ReadRoi(step);
                DarkThreshold = GetInt(step.Parameters, nameof(DarkThreshold), DefaultDarkThreshold);
                MinComponentHeight = GetInt(step.Parameters, nameof(MinComponentHeight), DefaultMinComponentHeight);
                MinComponentHeightRatio = GetDouble(step.Parameters, nameof(MinComponentHeightRatio), DefaultMinComponentHeightRatio);
                IgnoreLeftBorderTouching = GetBool(step.Parameters, nameof(IgnoreLeftBorderTouching), true);
                PIXELPERMM = GetDouble(step.Parameters, nameof(PIXELPERMM), 0);
            }

            [PropertyOrder(0)]
            [Category("ROI")]
            [DisplayName("Use ROI")]
            public bool USE_ROI { get; set; }

            [PropertyOrder(1)]
            [Category("ROI")]
            [DisplayName("Band ROI")]
            [Description("Select one image region containing the full dark band.")]
            [PropertyEditor(typeof(WpgROIEditor))]
            public Rect CvROI { get; set; }

            [PropertyOrder(0)]
            [Category("Threshold")]
            [DisplayName("Dark threshold")]
            [Description("Pixels at or below this gray level are considered part of a dark component.")]
            public int DarkThreshold { get; set; }

            [PropertyOrder(2)]
            [Category("Threshold")]
            [DisplayName("Minimum component height (px)")]
            public int MinComponentHeight { get; set; }

            [PropertyOrder(3)]
            [Category("Threshold")]
            [DisplayName("Minimum ROI height fraction")]
            [Description("Minimum fraction of the inspection region that the component must span vertically.")]
            public double MinComponentHeightRatio { get; set; }

            [PropertyOrder(4)]
            [Category("Threshold")]
            [DisplayName("Ignore components touching the left border")]
            public bool IgnoreLeftBorderTouching { get; set; }

            [PropertyOrder(0)]
            [Category("Measurement")]
            [DisplayName("Resolution (mm/px)")]
            [Description("Optional legacy linear scale for length output. Zero leaves lengths in pixels.")]
            public double PIXELPERMM { get; set; }

            public override string GetValidationProblem()
            {
                if (!USE_ROI || CvROI.X < 0 || CvROI.Y < 0 || CvROI.Width <= 0 || CvROI.Height <= 0 ||
                    (long)CvROI.X + CvROI.Width > int.MaxValue || (long)CvROI.Y + CvROI.Height > int.MaxValue)
                    return OpenVisionLanguageService.T("PropertyGrid.ProfileCorner.InvalidRoi");
                if (DarkThreshold is < 0 or > 255)
                    return OpenVisionLanguageService.T("PropertyGrid.ProfileCorner.InvalidThreshold");
                if (MinComponentHeight < 1 || !IsUnitInterval(MinComponentHeightRatio))
                    return OpenVisionLanguageService.T("PropertyGrid.ProfileCorner.InvalidHeight");
                if (!double.IsFinite(PIXELPERMM) || PIXELPERMM < 0)
                    return OpenVisionLanguageService.T("PropertyGrid.ProfileCorner.InvalidScale");
                return base.GetValidationProblem();
            }

            protected override void SaveToolParameters(VisionPipelineStep step)
            {
                SaveBool(step, nameof(USE_ROI), USE_ROI, false);
                if (CvROI != ReadRoi(Original))
                    SaveOriginalKey(step, nameof(CvROI), FormattableString.Invariant($"{CvROI.X},{CvROI.Y},{CvROI.Width},{CvROI.Height}"));
                SaveInt(step, nameof(DarkThreshold), DarkThreshold, DefaultDarkThreshold);
                SaveInt(step, nameof(MinComponentHeight), MinComponentHeight, DefaultMinComponentHeight);
                SaveDouble(step, nameof(MinComponentHeightRatio), MinComponentHeightRatio, DefaultMinComponentHeightRatio);
                SaveBool(step, nameof(IgnoreLeftBorderTouching), IgnoreLeftBorderTouching, true);
                SaveDouble(step, nameof(PIXELPERMM), PIXELPERMM, 0);
            }

            private static Rect ReadRoi(VisionPipelineStep step)
            {
                string[] parts = GetString(step.Parameters, nameof(CvROI), string.Empty)
                    .Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length == 4
                    && int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int x)
                    && int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int y)
                    && int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out int width)
                    && int.TryParse(parts[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out int height))
                    return new Rect(x, y, width, height);
                return default;
            }
        }

        private sealed class OuterCornerIntersectionProperty : ProfileCornerProperty
        {
            private const int DefaultForegroundThreshold = 45;
            private const double DefaultEdgeFitEndPercent = 0.80;
            private const int DefaultSampleStep = 4;

            internal OuterCornerIntersectionProperty(VisionPipelineStep step) : base(step, 10000)
            {
                ForegroundThreshold = GetInt(step.Parameters, nameof(ForegroundThreshold), DefaultForegroundThreshold);
                EdgeFitEndPercent = GetDouble(step.Parameters, nameof(EdgeFitEndPercent), DefaultEdgeFitEndPercent);
                SampleStep = GetInt(step.Parameters, nameof(SampleStep), DefaultSampleStep);
            }

            [PropertyOrder(0)]
            [Category("Threshold")]
            [DisplayName("Bright foreground threshold")]
            [Description("Pixels above this gray level contribute to the bright component search.")]
            public int ForegroundThreshold { get; set; }

            [PropertyOrder(0)]
            [Category("Measurement")]
            [DisplayName("Edge fit end fraction")]
            [Description("End fraction for sampling each edge during the fallback fit. The tool uses the effective interval 0.55 to 0.95.")]
            public double EdgeFitEndPercent { get; set; }

            [PropertyOrder(1)]
            [Category("Measurement")]
            [DisplayName("Edge sample spacing (px)")]
            [Description("Pixel spacing between edge samples during the fallback fit.")]
            public int SampleStep { get; set; }

            public override string GetValidationProblem()
            {
                if (ForegroundThreshold is < 0 or > 255)
                    return OpenVisionLanguageService.T("PropertyGrid.ProfileCorner.InvalidThreshold");
                if (!IsUnitInterval(EdgeFitEndPercent))
                    return OpenVisionLanguageService.T("PropertyGrid.ProfileCorner.InvalidFitFraction");
                if (SampleStep < 1)
                    return OpenVisionLanguageService.T("PropertyGrid.ProfileCorner.InvalidSampleStep");
                return base.GetValidationProblem();
            }

            protected override void SaveToolParameters(VisionPipelineStep step)
            {
                SaveInt(step, nameof(ForegroundThreshold), ForegroundThreshold, DefaultForegroundThreshold);
                SaveDouble(step, nameof(EdgeFitEndPercent), EdgeFitEndPercent, DefaultEdgeFitEndPercent);
                SaveInt(step, nameof(SampleStep), SampleStep, DefaultSampleStep);
            }
        }
    }
}
