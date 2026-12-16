using OpenVisionLab.Vision2D.Pipeline;
using DrawingSize = System.Drawing.Size;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Windows.Controls.WpfPropertyGrid;
using static OpenVisionLab.PropertyGridEditorFactory;

namespace OpenVisionLab
{
    internal static class VisionPipelineMultiMatchMeanPropertyAdapter
    {
        public static bool TryCreateProperty(
            VisionPipelineStep step,
            string name,
            VisionPipelinePropertyContext context,
            out object property)
        {
            property = null;
            if (!VisionPipelineMultiMatchMeanService.IsMultiMatchMean(
                    step?.ToolType))
            {
                return false;
            }

            property = new MultiMatchMeanProperty(
                step,
                name,
                context ?? VisionPipelinePropertyContext.Empty);
            return true;
        }

        public static bool TryCreateStep(
            object property,
            string inputLayer,
            string outputLayer,
            out VisionPipelineStep step)
        {
            if (property is MultiMatchMeanProperty multiMatch)
            {
                step = multiMatch.GetValidationProblem() == null ? multiMatch.ToStep(inputLayer, outputLayer) : null;
                return step != null;
            }

            step = null;
            return false;
        }

        public static bool IsProperty(object property)
        {
            return property is MultiMatchMeanProperty;
        }

        internal static IEnumerable<string> GetSourceChoices(object property) =>
            property is MultiMatchMeanProperty multiMatch
                ? multiMatch.Context.GetCompatibleMultiMatchSourceSteps(multiMatch.InputLayer, multiMatch.IsDraft ? multiMatch.PipelineStepName ?? string.Empty : null)
                : Array.Empty<string>();

        internal static void SetDraftContext(object property, VisionPipelinePropertyContext context)
        {
            if (property is MultiMatchMeanProperty multiMatch) { multiMatch.SetDraftContext(context); }
        }

        internal static string GetDraftSizeProblem(VisionPipelineStep step, DrawingSize? inputSize) =>
            inputSize is DrawingSize size
                && (GetInt(step.Parameters, VisionPipelineMultiMatchMeanService.ReferenceImageWidthParameter, 0) != size.Width
                    || GetInt(step.Parameters, VisionPipelineMultiMatchMeanService.ReferenceImageHeightParameter, 0) != size.Height)
                ? OpenVisionLanguageService.T("Workbench.MultiMatchMean.DraftInputSize") : null;

        internal static bool IsParameterVisible(object property, string name)
        {
            if (property is not MultiMatchMeanProperty multiMatch) { return true; }
            if (!multiMatch.IsDraft) { return name != nameof(MultiMatchMeanProperty.DraftAcceptance); }
            return name is not (nameof(MultiMatchMeanProperty.UseAcceptance) or nameof(MultiMatchMeanProperty.ExpectedSuccess)
                or nameof(MultiMatchMeanProperty.AcceptanceMetricName) or nameof(MultiMatchMeanProperty.UseAcceptanceMetricMinimum)
                or nameof(MultiMatchMeanProperty.AcceptanceMetricMinimum) or nameof(MultiMatchMeanProperty.UseAcceptanceMetricMaximum)
                or nameof(MultiMatchMeanProperty.AcceptanceMetricMaximum));
        }

        public sealed class MultiMatchSourceConverter : StringConverter
        {
            public override bool GetStandardValuesSupported(
                ITypeDescriptorContext context)
            {
                return true;
            }

            public override bool GetStandardValuesExclusive(
                ITypeDescriptorContext context)
            {
                return false;
            }

            public override StandardValuesCollection GetStandardValues(
                ITypeDescriptorContext context)
            {
                return new StandardValuesCollection(GetSourceChoices(context?.Instance).ToArray());
            }
        }

        [CategoryOrder("Step", -1)]
        [CategoryOrder("Source instances", 0)]
        [CategoryOrder("Reference frame", 1)]
        [CategoryOrder("Relative Mean ROI", 2)]
        [CategoryOrder("Instance contract", 3)]
        [CategoryOrder("Pose gates", 4)]
        [CategoryOrder("Acceptance", 20)]
        private sealed class MultiMatchMeanProperty :
            VisionPipelineStepPropertyMapper.IPipelineStepMetadata, IVisionPipelineEditValidation
        {
            private readonly VisionPipelineStep original;
            private readonly string originalEditorName;
            private readonly Dictionary<string, string> baselineParameters;
            private readonly Dictionary<string, string> originalEditorParameters;

            public MultiMatchMeanProperty(
                VisionPipelineStep step,
                string name,
                VisionPipelinePropertyContext context)
            {
                Context = context;
                original = VisionPipelineStepEditService.CopyStep(step);
                baselineParameters = new Dictionary<string, string>(
                    step?.Parameters ?? new Dictionary<string, string>(),
                    StringComparer.OrdinalIgnoreCase);
                PipelineStepName = string.IsNullOrWhiteSpace(name)
                    ? "MultiMatchMean"
                    : name;
                originalEditorName = PipelineStepName;
                InputLayer = string.IsNullOrWhiteSpace(step?.InputLayer)
                    ? "Main"
                    : step.InputLayer;
                OutputLayer = string.IsNullOrWhiteSpace(step?.OutputLayer)
                    ? "MultiMatchMean_Output"
                    : step.OutputLayer;
                SourceStep = GetString(
                    step?.Parameters,
                    VisionPipelineMultiMatchMeanService.SourceStepParameter,
                    string.Empty);
                ReferenceX = GetDouble(
                    step?.Parameters,
                    VisionPipelineMultiMatchMeanService.ReferenceXParameter,
                    0D);
                ReferenceY = GetDouble(
                    step?.Parameters,
                    VisionPipelineMultiMatchMeanService.ReferenceYParameter,
                    0D);
                ReferenceAngleDeg = GetDouble(
                    step?.Parameters,
                    VisionPipelineMultiMatchMeanService.ReferenceAngleParameter,
                    0D);
                ReferenceScale = GetDouble(
                    step?.Parameters,
                    VisionPipelineMultiMatchMeanService.ReferenceScaleParameter,
                    1D);
                ReferenceImageWidth = GetInt(
                    step?.Parameters,
                    VisionPipelineMultiMatchMeanService.ReferenceImageWidthParameter,
                    0);
                ReferenceImageHeight = GetInt(
                    step?.Parameters,
                    VisionPipelineMultiMatchMeanService.ReferenceImageHeightParameter,
                    0);
                RelativeRoi = baselineParameters.GetValueOrDefault(VisionPipelineMultiMatchMeanService.RelativeRoiParameter, string.Empty);
                MinimumInstances = GetInt(
                    step?.Parameters,
                    VisionPipelineMultiMatchMeanService.MinimumInstancesParameter,
                    1);
                MaximumInstances = GetInt(
                    step?.Parameters,
                    VisionPipelineMultiMatchMeanService.MaximumInstancesParameter,
                    8);
                RowTolerancePx = GetDouble(
                    step?.Parameters,
                    VisionPipelineMultiMatchMeanService.RowToleranceParameter,
                    20D);
                MaximumOverlapRatio = GetDouble(
                    step?.Parameters,
                    VisionPipelineMultiMatchMeanService.MaximumOverlapParameter,
                    0.20D);
                MinimumMean = GetDouble(
                    step?.Parameters,
                    VisionPipelineMultiMatchMeanService.MinimumMeanParameter,
                    0D);
                MaximumMean = GetDouble(
                    step?.Parameters,
                    VisionPipelineMultiMatchMeanService.MaximumMeanParameter,
                    255D);
                RequireAll = GetBool(
                    step?.Parameters,
                    VisionPipelineMultiMatchMeanService.RequireAllParameter,
                    true);
                MinimumPassCount = GetInt(
                    step?.Parameters,
                    VisionPipelineMultiMatchMeanService.MinimumPassCountParameter,
                    1);
                MaximumAngleDeltaDeg = GetDouble(
                    step?.Parameters,
                    VisionPipelineMultiMatchMeanService.MaximumAngleDeltaParameter,
                    10D);
                MinimumScaleRatio = GetDouble(
                    step?.Parameters,
                    VisionPipelineMultiMatchMeanService.MinimumScaleRatioParameter,
                    0.8D);
                MaximumScaleRatio = GetDouble(
                    step?.Parameters,
                    VisionPipelineMultiMatchMeanService.MaximumScaleRatioParameter,
                    1.2D);
                MinimumValidPixelRatio = GetDouble(
                    step?.Parameters,
                    VisionPipelineMultiMatchMeanService.MinimumValidPixelRatioParameter,
                    0.5D);
                originalEditorParameters = CaptureEditorParameters();
            }

            [Browsable(false)]
            public VisionPipelinePropertyContext Context { get; private set; }

            internal bool IsDraft { get; private set; }

            internal void SetDraftContext(VisionPipelinePropertyContext context)
            {
                Context = context;
                if (IsDraft) { return; }
                IsDraft = true;
                if (!baselineParameters.ContainsKey(VisionPipelineMultiMatchMeanService.ReferenceXParameter)) { ReferenceX = null; }
                if (!baselineParameters.ContainsKey(VisionPipelineMultiMatchMeanService.ReferenceYParameter)) { ReferenceY = null; }
                if (!baselineParameters.ContainsKey(VisionPipelineMultiMatchMeanService.ReferenceAngleParameter)) { ReferenceAngleDeg = null; }
                if (!baselineParameters.ContainsKey(VisionPipelineMultiMatchMeanService.ReferenceImageWidthParameter)) { ReferenceImageWidth = null; }
                if (!baselineParameters.ContainsKey(VisionPipelineMultiMatchMeanService.ReferenceImageHeightParameter)) { ReferenceImageHeight = null; }
            }

            [PropertyOrder(-3)]
            [Category("Step")]
            [DisplayName("Step Name")]
            public string PipelineStepName { get; set; }

            [PropertyOrder(-2)]
            [Category("Step")]
            [DisplayName("Input Layer")]
            [TypeConverter(typeof(VisionPipelineStepPropertyMapper.PipelineLayerNameConverter))]
            public string InputLayer { get; set; } = "Main";

            [PropertyOrder(-1)]
            [Category("Step")]
            [DisplayName("Output Layer")]
            [TypeConverter(typeof(VisionPipelineStepPropertyMapper.PipelineLayerNameConverter))]
            public string OutputLayer { get; set; } = "MultiMatchMean_Output";

            [Category("Step")]
            [DisplayName("Enabled")]
            public bool Enabled { get; set; } = true;

            [Category("Source instances")]
            [DisplayName("Matching source Step")]
            [Description("Exact earlier Matching/EdgeBasedMatching Step with NUM_MATCH >= 2 on the same input layer.")]
            [TypeConverter(typeof(MultiMatchSourceConverter))]
            public string SourceStep { get; set; } = string.Empty;

            [Category("Reference frame")]
            [DisplayName("Reference center X")]
            public double? ReferenceX { get; set; }

            [Category("Reference frame")]
            [DisplayName("Reference center Y")]
            public double? ReferenceY { get; set; }

            [Category("Reference frame")]
            [DisplayName("Reference angle (deg)")]
            public double? ReferenceAngleDeg { get; set; }

            [Category("Reference frame")]
            [DisplayName("Reference scale")]
            public double ReferenceScale { get; set; } = 1D;

            [Category("Reference frame")]
            [DisplayName("Reference image width")]
            public int? ReferenceImageWidth { get; set; }

            [Category("Reference frame")]
            [DisplayName("Reference image height")]
            public int? ReferenceImageHeight { get; set; }

            [Category("Relative Mean ROI")]
            [DisplayName("Reference ROI")]
            [Description("Fixed ROI in the taught reference image. Every accepted match is normalized before this same ROI is measured.")]
            public string RelativeRoi { get; set; }

            [Category("Relative Mean ROI")]
            [DisplayName("Minimum mean")]
            public double MinimumMean { get; set; }

            [Category("Relative Mean ROI")]
            [DisplayName("Maximum mean")]
            public double MaximumMean { get; set; } = 255D;

            [Category("Instance contract")]
            [DisplayName("Minimum instances")]
            public int MinimumInstances { get; set; } = 1;

            [Category("Instance contract")]
            [DisplayName("Maximum instances")]
            public int MaximumInstances { get; set; } = 8;

            [Category("Instance contract")]
            [DisplayName("Row tolerance (px)")]
            [Description("Centers within this vertical tolerance form one row, then receive stable left-to-right IDs.")]
            public double RowTolerancePx { get; set; } = 20D;

            [Category("Instance contract")]
            [DisplayName("Maximum overlap ratio")]
            public double MaximumOverlapRatio { get; set; } = 0.20D;

            [Category("Instance contract")]
            [DisplayName("Require all")]
            public bool RequireAll { get; set; } = true;

            [Category("Instance contract")]
            [DisplayName("Minimum pass count")]
            [Description("Used when Require all is false.")]
            public int MinimumPassCount { get; set; } = 1;

            [Category("Pose gates")]
            [DisplayName("Maximum angle delta (deg)")]
            public double MaximumAngleDeltaDeg { get; set; } = 10D;

            [Category("Pose gates")]
            [DisplayName("Minimum scale ratio")]
            public double MinimumScaleRatio { get; set; } = 0.8D;

            [Category("Pose gates")]
            [DisplayName("Maximum scale ratio")]
            public double MaximumScaleRatio { get; set; } = 1.2D;

            [Category("Pose gates")]
            [DisplayName("Minimum valid pixel ratio")]
            public double MinimumValidPixelRatio { get; set; } = 0.5D;

            [Category("Acceptance")]
            [DisplayName("Use Acceptance")]
            public bool UseAcceptance { get; set; } = true;

            [Category("Acceptance")]
            [DisplayName("Expected Success")]
            public bool ExpectedSuccess { get; set; } = true;

            [Category("Acceptance")]
            [DisplayName("Maximum Time (ms)")]
            public double MaxElapsedMilliseconds { get; set; }

            [Category("Acceptance")]
            [DisplayName("Required Message")]
            public string RequiredMessageText { get; set; } = string.Empty;

            [Category("Acceptance")]
            [DisplayName("Acceptance Metric")]
            [TypeConverter(typeof(VisionPipelineStepPropertyMapper.PipelineMetricNameConverter))]
            public string AcceptanceMetricName { get; set; }
                = VisionPipelineMultiMatchMeanService.InstanceAggregatePassedMetric;

            [Category("Acceptance")]
            [DisplayName("Use Metric Minimum")]
            public bool UseAcceptanceMetricMinimum { get; set; } = true;

            [Category("Acceptance")]
            [DisplayName("Metric Minimum")]
            public double AcceptanceMetricMinimum { get; set; } = 1D;

            [Category("Acceptance")]
            [DisplayName("Use Metric Maximum")]
            public bool UseAcceptanceMetricMaximum { get; set; } = true;

            [Category("Acceptance")]
            [DisplayName("Metric Maximum")]
            public double AcceptanceMetricMaximum { get; set; } = 1D;

            [Category("Acceptance")]
            [DisplayName("Acceptance criterion")]
            public string DraftAcceptance => OpenVisionLanguageService.T("Workbench.MultiMatchMean.DraftAcceptance");

            public string GetValidationProblem()
            {
                string roi = RelativeRoi?.Trim() ?? string.Empty;
                bool roiChanged = roi != originalEditorParameters[VisionPipelineMultiMatchMeanService.RelativeRoiParameter];
                if (!IsDraft && !roiChanged) { return null; }

                if (IsDraft)
                {
                    string sourceProblem = Context.GetMultiMatchDraftSourceProblem(InputLayer, PipelineStepName, SourceStep);
                    if (sourceProblem != null) { return sourceProblem; }
                    if (!IsFinite(ReferenceX) || !IsFinite(ReferenceY) || !IsFinite(ReferenceAngleDeg)
                        || !double.IsFinite(ReferenceScale) || ReferenceScale <= 0)
                    {
                        return OpenVisionLanguageService.T("Workbench.MultiMatchMean.DraftReferencePose");
                    }
                    if (ReferenceImageWidth is not > 0 || ReferenceImageHeight is not > 0)
                    {
                        return OpenVisionLanguageService.T("Workbench.MultiMatchMean.DraftReferenceSize");
                    }
                }

                if (!VisionPipelineValidator.TryParseRoi(roi, out int x, out int y, out int width, out int height)
                    || x < 0 || y < 0 || width <= 0 || height <= 0)
                {
                    return OpenVisionLanguageService.T("PropertyGrid.ColorStatistics.InvalidRoi");
                }
                if (!IsDraft) { return null; }
                if ((long)x + width > ReferenceImageWidth || (long)y + height > ReferenceImageHeight)
                {
                    return OpenVisionLanguageService.T("Workbench.MultiMatchMean.DraftRoiBounds");
                }

                if (!UseAcceptance || !ExpectedSuccess || !UseAcceptanceMetricMinimum || !UseAcceptanceMetricMaximum
                    || AcceptanceMetricMinimum != 1D || AcceptanceMetricMaximum != 1D
                    || !string.Equals(AcceptanceMetricName, VisionPipelineMultiMatchMeanService.InstanceAggregatePassedMetric, StringComparison.Ordinal))
                {
                    return OpenVisionLanguageService.T("Workbench.Validate.Detail.17MultiMatchGate");
                }
                if (MinimumInstances < 1 || MaximumInstances < MinimumInstances || MaximumInstances > 64
                    || MinimumPassCount < 1 || MinimumPassCount > MaximumInstances)
                {
                    return OpenVisionLanguageService.T("Workbench.MultiMatchMean.DraftCounting");
                }
                if (!double.IsFinite(MinimumMean) || !double.IsFinite(MaximumMean)
                    || MinimumMean < 0 || MaximumMean > 255 || MinimumMean > MaximumMean)
                {
                    return OpenVisionLanguageService.T("Workbench.MultiMatchMean.DraftMeanLimits");
                }
                if (!double.IsFinite(RowTolerancePx) || RowTolerancePx < 0 || !double.IsFinite(MaximumOverlapRatio) || MaximumOverlapRatio is < 0 or > 1
                    || !double.IsFinite(MaximumAngleDeltaDeg) || MaximumAngleDeltaDeg < 0
                    || !double.IsFinite(MinimumScaleRatio) || MinimumScaleRatio <= 0
                    || !double.IsFinite(MaximumScaleRatio) || MaximumScaleRatio < MinimumScaleRatio
                    || !double.IsFinite(MinimumValidPixelRatio) || MinimumValidPixelRatio is <= 0 or > 1)
                {
                    return OpenVisionLanguageService.T("Workbench.MultiMatchMean.DraftPoseLimits");
                }
                return null;
            }

            private static bool IsFinite(double? value) => value is double number && double.IsFinite(number);

            public VisionPipelineStep ToStep(string inputLayer, string outputLayer)
            {
                VisionPipelineStep step = VisionPipelineStepEditService.CopyStep(original);
                if (!string.Equals(PipelineStepName, originalEditorName, StringComparison.Ordinal)
                    && !string.IsNullOrWhiteSpace(PipelineStepName))
                {
                    step.Name = PipelineStepName;
                }
                string originalInput = string.IsNullOrWhiteSpace(original.InputLayer) ? "Main" : original.InputLayer;
                string originalOutput = string.IsNullOrWhiteSpace(original.OutputLayer) ? "MultiMatchMean_Output" : original.OutputLayer;
                if (!string.Equals(inputLayer, originalInput, StringComparison.Ordinal)) { step.InputLayer = inputLayer; }
                if (!string.Equals(outputLayer, originalOutput, StringComparison.Ordinal)) { step.OutputLayer = outputLayer; }
                foreach (KeyValuePair<string, string> parameter in CaptureEditorParameters())
                {
                    if (!IsDraft && parameter.Value == originalEditorParameters[parameter.Key]) { continue; }
                    string key = step.Parameters.Keys.FirstOrDefault(item => string.Equals(item, parameter.Key, StringComparison.OrdinalIgnoreCase)) ?? parameter.Key;
                    step.Parameters[key] = parameter.Value;
                }
                return step;
            }

            private Dictionary<string, string> CaptureEditorParameters()
            {
                var parameters = new Dictionary<string, string>();
                AddParameter(parameters, VisionPipelineMultiMatchMeanService.SourceStepParameter, SourceStep);
                AddParameter(parameters, VisionPipelineMultiMatchMeanService.ReferenceXParameter, ReferenceX);
                AddParameter(parameters, VisionPipelineMultiMatchMeanService.ReferenceYParameter, ReferenceY);
                AddParameter(parameters, VisionPipelineMultiMatchMeanService.ReferenceAngleParameter, ReferenceAngleDeg);
                AddParameter(parameters, VisionPipelineMultiMatchMeanService.ReferenceScaleParameter, ReferenceScale);
                AddParameter(parameters, VisionPipelineMultiMatchMeanService.ReferenceImageWidthParameter, ReferenceImageWidth);
                AddParameter(parameters, VisionPipelineMultiMatchMeanService.ReferenceImageHeightParameter, ReferenceImageHeight);
                AddParameter(parameters, VisionPipelineMultiMatchMeanService.RelativeRoiParameter, RelativeRoi?.Trim());
                AddParameter(parameters, VisionPipelineMultiMatchMeanService.MinimumInstancesParameter, MinimumInstances);
                AddParameter(parameters, VisionPipelineMultiMatchMeanService.MaximumInstancesParameter, MaximumInstances);
                AddParameter(parameters, VisionPipelineMultiMatchMeanService.RowToleranceParameter, RowTolerancePx);
                AddParameter(parameters, VisionPipelineMultiMatchMeanService.MaximumOverlapParameter, MaximumOverlapRatio);
                AddParameter(parameters, VisionPipelineMultiMatchMeanService.MinimumMeanParameter, MinimumMean);
                AddParameter(parameters, VisionPipelineMultiMatchMeanService.MaximumMeanParameter, MaximumMean);
                AddParameter(parameters, VisionPipelineMultiMatchMeanService.RequireAllParameter, RequireAll);
                AddParameter(parameters, VisionPipelineMultiMatchMeanService.MinimumPassCountParameter, MinimumPassCount);
                AddParameter(parameters, VisionPipelineMultiMatchMeanService.MaximumAngleDeltaParameter, MaximumAngleDeltaDeg);
                AddParameter(parameters, VisionPipelineMultiMatchMeanService.MinimumScaleRatioParameter, MinimumScaleRatio);
                AddParameter(parameters, VisionPipelineMultiMatchMeanService.MaximumScaleRatioParameter, MaximumScaleRatio);
                AddParameter(parameters, VisionPipelineMultiMatchMeanService.MinimumValidPixelRatioParameter, MinimumValidPixelRatio);
                return parameters;
            }
        }

        private static string GetString(
            IDictionary<string, string> parameters,
            string key,
            string fallback)
        {
            string value = parameters?.FirstOrDefault(pair => string.Equals(pair.Key, key, StringComparison.OrdinalIgnoreCase)).Value;
            return string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();
        }

        private static int GetInt(
            IDictionary<string, string> parameters,
            string key,
            int fallback)
        {
            return int.TryParse(
                GetString(parameters, key, string.Empty),
                NumberStyles.Integer,
                CultureInfo.InvariantCulture,
                out int value)
                    ? value
                    : fallback;
        }

        private static double GetDouble(
            IDictionary<string, string> parameters,
            string key,
            double fallback)
        {
            return double.TryParse(
                GetString(parameters, key, string.Empty),
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out double value)
                    ? value
                    : fallback;
        }

        private static bool GetBool(
            IDictionary<string, string> parameters,
            string key,
            bool fallback)
        {
            return bool.TryParse(
                GetString(parameters, key, string.Empty),
                out bool value)
                    ? value
                    : fallback;
        }

        private static void AddParameter(IDictionary<string, string> parameters, string key, object value) =>
            parameters[key] = Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty;
    }
}
