using OpenVisionLab.Vision2D.Pipeline;
using OpenVisionLab.Vision._1._Tools.OpenCV;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using DrawingSize = System.Drawing.Size;
using System.Windows.Controls.WpfPropertyGrid;
using static OpenVisionLab.PropertyGridEditorFactory;
using static OpenVisionLab.VisionPipelineStepParameterSchema;

namespace OpenVisionLab
{
    internal static class VisionPipelinePinArrayGapPropertyAdapter
    {
        public static bool TryCreateProperty(
            VisionPipelineStep step,
            string name,
            out object property)
        {
            property = null;
            string toolType = NormalizeToolType(step?.ToolType);
            if (toolType != "pinarraygap" && toolType != "adjacentpingap")
            {
                return false;
            }

            property = AttachStepMetadata(
                new PinArrayGapProperty(step, name),
                name,
                step.InputLayer,
                step.OutputLayer);
            return true;
        }

        public static bool TryCreateStep(
            object property,
            string inputLayer,
            string outputLayer,
            out VisionPipelineStep step)
        {
            if (property is PinArrayGapProperty pinArrayGap)
            {
                step = pinArrayGap.GetValidationProblem() == null ? pinArrayGap.ToStep(inputLayer, outputLayer) : null;
                return true;
            }

            step = null;
            return false;
        }

        public static bool IsProperty(object property)
        {
            return property is PinArrayGapProperty;
        }

        private static T AttachStepMetadata<T>(
            T property,
            string name,
            string inputLayer,
            string outputLayer)
            where T : VisionPipelineStepPropertyMapper.IPipelineStepMetadata
        {
            property.PipelineStepName = string.IsNullOrWhiteSpace(name)
                ? property.PipelineStepName
                : name;
            property.InputLayer = string.IsNullOrWhiteSpace(inputLayer) ? "Main" : inputLayer;
            property.OutputLayer = string.IsNullOrWhiteSpace(outputLayer)
                ? "Pipeline_Output"
                : outputLayer;
            return property;
        }

        private static string NormalizeToolType(string toolType)
        {
            string value = (toolType ?? string.Empty).Trim();
            if (value.EndsWith("Tool", StringComparison.OrdinalIgnoreCase))
            {
                value = value.Substring(0, value.Length - 4);
            }

            return value.Replace(" ", string.Empty)
                .Replace("_", string.Empty)
                .ToLowerInvariant();
        }

        private static string GetValue(
            IDictionary<string, string> parameters,
            string key)
        {
            if (parameters == null || string.IsNullOrWhiteSpace(key))
            {
                return null;
            }

            foreach (KeyValuePair<string, string> item in parameters)
            {
                if (string.Equals(item.Key, key, StringComparison.OrdinalIgnoreCase))
                {
                    return item.Value;
                }
            }

            return null;
        }

        private static int GetInt(
            IDictionary<string, string> parameters,
            string key,
            int defaultValue)
        {
            return int.TryParse(
                GetValue(parameters, key),
                NumberStyles.Integer,
                CultureInfo.InvariantCulture,
                out int result)
                    ? result
                    : defaultValue;
        }

        private static double GetDouble(
            IDictionary<string, string> parameters,
            string key,
            double defaultValue)
        {
            return double.TryParse(
                GetValue(parameters, key),
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out double result)
                    ? result
                    : defaultValue;
        }

        private static bool GetBool(
            IDictionary<string, string> parameters,
            string key,
            bool defaultValue)
        {
            return bool.TryParse(GetValue(parameters, key), out bool result)
                ? result
                : defaultValue;
        }

        private static TEnum GetEnum<TEnum>(
            IDictionary<string, string> parameters,
            string key,
            TEnum defaultValue)
            where TEnum : struct
        {
            return Enum.TryParse(GetValue(parameters, key), true, out TEnum result)
                ? result
                : defaultValue;
        }

        internal static void SetDraftMode(object property, Func<string, DrawingSize?> getInputSize)
        {
            if (property is PinArrayGapProperty pinArrayGap) { pinArrayGap.GetInputSize = getInputSize; }
        }

        internal static string GetDraftSizeProblem(VisionPipelineStep step, DrawingSize? size) =>
            GetRoiProblem(GetValue(step.Parameters, "CvROI"), size);

        private static string GetRoiProblem(string roi, DrawingSize? size)
        {
            if (string.IsNullOrWhiteSpace(roi)) { return OpenVisionLanguageService.T("Workbench.PinArrayGap.RequiredRoi"); }
            if (!VisionPipelineValidator.TryParseRoi(roi, out int x, out int y, out int width, out int height)
                || x < 0 || y < 0 || width < 1 || height < 1)
            {
                return OpenVisionLanguageService.T("Workbench.PinArrayGap.InvalidRoi");
            }
            return size is DrawingSize image && ((long)x + width > image.Width || (long)y + height > image.Height)
                ? OpenVisionLanguageService.T("Workbench.PinArrayGap.RoiOutsideImage")
                : null;
        }

        private static void WriteEdit<T>(VisionPipelineStep step, string key, T value, T baseline)
        {
            if (EqualityComparer<T>.Default.Equals(value, baseline)) { return; }
            string authoredKey = step.Parameters.Keys.FirstOrDefault(candidate => string.Equals(candidate, key, StringComparison.OrdinalIgnoreCase));
            if (value is string text && text.Length == 0)
            {
                if (authoredKey != null) { step.Parameters.Remove(authoredKey); }
                return;
            }
            step.Parameters[authoredKey ?? key] = Convert.ToString(value, CultureInfo.InvariantCulture);
        }

        [CategoryOrder("Step", -1)]
        [CategoryOrder("Measurement", 0)]
        [CategoryOrder("ROI", 1)]
        [CategoryOrder("Pin Detection", 2)]
        [CategoryOrder("Acceptance", 20)]
        internal sealed class PinArrayGapProperty :
            VisionPipelineStepPropertyMapper.IPipelineStepMetadata, IVisionPipelineEditValidation
        {
            private readonly VisionPipelineStep original;
            private IDictionary<string, string> Baseline => original.Parameters;

            internal Func<string, DrawingSize?> GetInputSize { get; set; }

            public PinArrayGapProperty(VisionPipelineStep step, string name)
            {
                original = VisionPipelineStepEditService.CopyStep(step);
                NAME = string.IsNullOrWhiteSpace(name) ? "PinArrayGap" : name;
                MeasurementMode = GetEnum(
                    step?.Parameters,
                    "MeasurementMode",
                    PinArrayGapMeasurementMode.EdgeGap);
                MeasurementAxis = GetEnum(Baseline, PinArrayGapAxisParameter, PinArrayGapMeasurementAxis.Horizontal);
                ExpectedPinCount = GetValue(Baseline, PinArrayGapCountParameter) ?? string.Empty;
                MaxAdjacentPitchPx = GetValue(Baseline, PinArrayGapMaximumPitchParameter) ?? string.Empty;
                UseRoi = GetBool(Baseline, "USE_ROI", false);
                Roi = GetValue(Baseline, "CvROI") ?? string.Empty;
                Enabled = step.Enabled;
                DarkThreshold = GetInt(step?.Parameters, "DarkThreshold", 128);
                MinimumDarkCoverageRatio = GetDouble(
                    step?.Parameters,
                    "MinDarkCoverageRatio",
                    0.55D);
                MinimumPinWidth = GetInt(step?.Parameters, "MinPinWidth", 5);
                MaximumPinBreakWidth = GetInt(
                    step?.Parameters,
                    "MaxPinBreakWidth",
                    2);
                MinimumGapWidth = GetInt(step?.Parameters, "MinGapWidth", 3);
            }

            [PropertyOrder(-3)]
            [Category("Step")]
            [DisplayName("Step Name")]
            public string NAME { get; set; }

            [Browsable(false)]
            public string PipelineStepName
            {
                get => NAME;
                set => NAME = value;
            }

            [PropertyOrder(-2)]
            [Category("Step")]
            [DisplayName("Input Layer")]
            [TypeConverter(typeof(VisionPipelineStepPropertyMapper.PipelineLayerNameConverter))]
            public string InputLayer { get; set; } = "Main";

            [PropertyOrder(-1)]
            [Category("Step")]
            [DisplayName("Output Layer")]
            [TypeConverter(typeof(VisionPipelineStepPropertyMapper.PipelineLayerNameConverter))]
            public string OutputLayer { get; set; } = "PinArrayGap_Output";

            [PropertyOrder(0)]
            [Category("Step")]
            [DisplayName("Enabled")]
            public bool Enabled { get; set; } = true;

            [PropertyOrder(0)]
            [Category("Measurement")]
            [DisplayName("Measurement mode")]
            [Description("EdgeGap measures adjacent empty clearance. CenterPitch measures adjacent detected pin centers. Both modes are pixel-based in this editor.")]
            public PinArrayGapMeasurementMode MeasurementMode { get; set; } =
                PinArrayGapMeasurementMode.EdgeGap;

            [PropertyOrder(1)]
            [Category("Measurement")]
            [DisplayName("Array direction")]
            public PinArrayGapMeasurementAxis MeasurementAxis { get; set; }

            [PropertyOrder(2)]
            [Category("Measurement")]
            [DisplayName("Expected count")]
            public string ExpectedPinCount { get; set; }

            [PropertyOrder(3)]
            [Category("Measurement")]
            [DisplayName("Maximum pitch (px)")]
            public string MaxAdjacentPitchPx { get; set; }

            [PropertyOrder(0)]
            [Category("ROI")]
            [DisplayName("Use row ROI")]
            [Description("PinArrayGap requires one reviewed ROI containing exactly one dark pin row.")]
            public bool UseRoi { get; set; }

            [PropertyOrder(1)]
            [Category("ROI")]
            [DisplayName("Row ROI")]
            public string Roi { get; set; }

            [PropertyOrder(0)]
            [Category("Pin Detection")]
            [DisplayName("Dark threshold")]
            public int DarkThreshold { get; set; } = 128;

            [PropertyOrder(1)]
            [Category("Pin Detection")]
            [DisplayName("Minimum dark coverage ratio")]
            [Description("Minimum vertical dark-pixel coverage required for a column to belong to a pin.")]
            public double MinimumDarkCoverageRatio { get; set; } = 0.55D;

            [PropertyOrder(2)]
            [Category("Pin Detection")]
            [DisplayName("Minimum pin width")]
            public int MinimumPinWidth { get; set; } = 5;

            [PropertyOrder(3)]
            [Category("Pin Detection")]
            [DisplayName("Maximum pin break width")]
            [Description("Merge dark column runs separated by no more than this many pixels.")]
            public int MaximumPinBreakWidth { get; set; } = 2;

            [PropertyOrder(4)]
            [Category("Pin Detection")]
            [DisplayName("Minimum edge gap width")]
            [Description("Minimum empty clearance used by EdgeGap mode. CenterPitch does not use this filter.")]
            public int MinimumGapWidth { get; set; } = 3;

            [PropertyOrder(1)]
            [Category("Acceptance")]
            [DisplayName("Use Acceptance")]
            public bool UseAcceptance { get; set; }

            [PropertyOrder(2)]
            [Category("Acceptance")]
            [DisplayName("Expected Success")]
            public bool ExpectedSuccess { get; set; } = true;

            [PropertyOrder(3)]
            [Category("Acceptance")]
            [DisplayName("Max Elapsed (ms)")]
            public double MaxElapsedMilliseconds { get; set; }

            [PropertyOrder(4)]
            [Category("Acceptance")]
            [DisplayName("Required Message")]
            public string RequiredMessageText { get; set; } = string.Empty;

            [PropertyOrder(5)]
            [Category("Acceptance")]
            [DisplayName("Acceptance Metric")]
            [TypeConverter(typeof(VisionPipelineStepPropertyMapper.PipelineMetricNameConverter))]
            public string AcceptanceMetricName { get; set; } = string.Empty;

            [Browsable(false)]
            public bool UseAcceptanceMetricMinimum { get; set; }

            [PropertyOrder(7)]
            [Category("Acceptance")]
            [DisplayName("Metric range")]
            [PropertyEditor(typeof(WpgMetricRangeEditor))]
            [MetricRangeEditor(3, nameof(UseAcceptanceMetricMinimum), nameof(AcceptanceMetricMinimum), nameof(UseAcceptanceMetricMaximum), nameof(AcceptanceMetricMaximum))]
            public double AcceptanceMetricMinimum { get; set; }

            [Browsable(false)]
            public bool UseAcceptanceMetricMaximum { get; set; }

            [Browsable(false)]
            public double AcceptanceMetricMaximum { get; set; }

            public string GetValidationProblem()
            {
                bool draft = GetInputSize != null;
                string roi = Roi?.Trim() ?? string.Empty;
                if (draft && !UseRoi) { return OpenVisionLanguageService.T("Workbench.PinArrayGap.RequiredRoi"); }
                if (draft || UseRoi != GetBool(Baseline, "USE_ROI", false)
                    || !string.Equals(roi, GetValue(Baseline, "CvROI")?.Trim() ?? string.Empty, StringComparison.Ordinal))
                {
                    if ((UseRoi || roi.Length > 0) && GetRoiProblem(roi, GetInputSize?.Invoke(InputLayer)) is string roiProblem)
                    {
                        return roiProblem;
                    }
                }

                string count = ExpectedPinCount?.Trim() ?? string.Empty;
                if ((draft || (count.Length > 0 && count != GetValue(Baseline, PinArrayGapCountParameter)?.Trim()))
                    && !TryValidateValue(PinArrayGapCountParameter, count, out string countProblem, pinArrayGap: true))
                {
                    return countProblem;
                }

                return TryValidateValue(PinArrayGapMaximumPitchParameter, MaxAdjacentPitchPx, out string pitchProblem, pinArrayGap: true)
                    ? null : pitchProblem;
            }

            public VisionPipelineStep ToStep(string inputLayer, string outputLayer)
            {
                VisionPipelineStep step = VisionPipelineStepEditService.CopyStep(original);
                step.Name = string.IsNullOrWhiteSpace(NAME) ? original.Name : NAME;
                step.InputLayer = string.IsNullOrWhiteSpace(inputLayer) ? original.InputLayer : inputLayer;
                step.OutputLayer = string.IsNullOrWhiteSpace(outputLayer) ? original.OutputLayer : outputLayer;
                step.Enabled = Enabled;
                WriteEdit(step, "MeasurementMode", MeasurementMode, GetEnum(Baseline, "MeasurementMode", PinArrayGapMeasurementMode.EdgeGap));
                WriteEdit(step, PinArrayGapAxisParameter, MeasurementAxis, GetEnum(Baseline, PinArrayGapAxisParameter, PinArrayGapMeasurementAxis.Horizontal));
                WriteEdit(step, PinArrayGapCountParameter, ExpectedPinCount?.Trim() ?? string.Empty, GetValue(Baseline, PinArrayGapCountParameter)?.Trim() ?? string.Empty);
                WriteEdit(step, PinArrayGapMaximumPitchParameter, MaxAdjacentPitchPx?.Trim() ?? string.Empty,
                    GetValue(Baseline, PinArrayGapMaximumPitchParameter)?.Trim() ?? string.Empty);
                WriteEdit(step, "USE_ROI", UseRoi, GetBool(Baseline, "USE_ROI", false));
                WriteEdit(step, "CvROI", Roi?.Trim() ?? string.Empty, GetValue(Baseline, "CvROI")?.Trim() ?? string.Empty);
                WriteEdit(step, "DarkThreshold", DarkThreshold, GetInt(Baseline, "DarkThreshold", 128));
                WriteEdit(step, "MinDarkCoverageRatio", MinimumDarkCoverageRatio, GetDouble(Baseline, "MinDarkCoverageRatio", 0.55D));
                WriteEdit(step, "MinPinWidth", MinimumPinWidth, GetInt(Baseline, "MinPinWidth", 5));
                WriteEdit(step, "MaxPinBreakWidth", MaximumPinBreakWidth, GetInt(Baseline, "MaxPinBreakWidth", 2));
                WriteEdit(step, "MinGapWidth", MinimumGapWidth, GetInt(Baseline, "MinGapWidth", 3));
                return step;
            }
        }
    }
}
