using OpenVisionLab.Vision2D.Pipeline;
using OpenVisionLab.Vision2D.Property;
using OpenCvSharp;
using OpenVisionLab.Vision._1._Tools.OpenCV;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Windows.Controls.WpfPropertyGrid;
using static OpenVisionLab.PropertyGridEditorFactory;
using static OpenVisionLab.VisionPipelineStepPropertyMapper;

namespace OpenVisionLab
{
    internal static class VisionPipelineObjectInspectionPropertyAdapter
    {
        public static bool TryCreateProperty(
            VisionPipelineStep step,
            string name,
            out object property)
        {
            property = null;
            switch (NormalizeToolType(step?.ToolType))
            {
                case "blob":
                    property = CreateBlobProperty(step, name);
                    return true;
                case "contour":
                    property = CreateContourProperty(step, name);
                    return true;
                default:
                    return false;
            }
        }

        private static PipelineContourProperty CreateContourProperty(VisionPipelineStep step, string name)
        {
            var parameters = step.Parameters;
            double searchWidth = GetDouble(parameters, nameof(PipelineContourProperty.RefineSearchHalfWidthPx), double.NaN);
            return AttachStepMetadata(
                ApplyCommonOpenCvProperty(new PipelineContourProperty(name, step)
                {
                    USE_APPROXPOLYDP = GetBool(parameters, nameof(ContourProperty.USE_APPROXPOLYDP), false),
                    USE_DRAW_IMAGE = GetBool(parameters, nameof(ContourProperty.USE_DRAW_IMAGE), false),
                    DrawMode = GetEnum(parameters, nameof(ContourProperty.DrawMode), ContourDrawMode.Outline),
                    ApproximationModes = GetEnum(parameters, nameof(ContourProperty.ApproximationModes), ContourApproximationModes.ApproxSimple),
                    DetectMode = GetEnum(parameters, nameof(ContourProperty.DetectMode), RetrievalModes.External),
                    EPSILON = GetDouble(parameters, nameof(ContourProperty.EPSILON), 0.01),
                    MIN_AREA = GetInt(parameters, nameof(ContourProperty.MIN_AREA), 200),
                    MAX_AREA = GetInt(parameters, nameof(ContourProperty.MAX_AREA), 1000000),
                    MIN_WIDTH = GetInt(parameters, nameof(ContourProperty.MIN_WIDTH), 0),
                    MAX_WIDTH = GetInt(parameters, nameof(ContourProperty.MAX_WIDTH), 1000000),
                    MIN_HEIGHT = GetInt(parameters, nameof(ContourProperty.MIN_HEIGHT), 0),
                    MAX_HEIGHT = GetInt(parameters, nameof(ContourProperty.MAX_HEIGHT), 1000000),
                    DrawThickness = GetInt(parameters, nameof(ContourProperty.DrawThickness), 2),
                    ClrGridHtml = GetString(parameters, nameof(ContourProperty.ClrGridHtml), "#ff0000"),
                    RefineSourceLayer = GetString(parameters, nameof(PipelineContourProperty.RefineSourceLayer), string.Empty),
                    RefineSearchHalfWidthPx = double.IsNaN(searchWidth) ? null : searchWidth,
                    RefineConvertColorToGray = GetBool(parameters, nameof(PipelineContourProperty.RefineConvertColorToGray), false)
                }, parameters),
                name, step.InputLayer, step.OutputLayer);
        }

        private static PipelineBlobProperty CreateBlobProperty(VisionPipelineStep step, string name)
        {
            var parameters = step.Parameters;
            double minimumFill = GetDouble(parameters, nameof(PipelineBlobProperty.MinimumFillFraction), 0);
            double maximumFill = GetDouble(parameters, nameof(PipelineBlobProperty.MaximumFillFraction), 1);
            double minimumEccentricity = GetDouble(parameters, nameof(PipelineBlobProperty.MinimumEccentricity), 0);
            double maximumEccentricity = GetDouble(parameters, nameof(PipelineBlobProperty.MaximumEccentricity), 1);
            // Historical XML may retain inactive bounds outside the slider's domain or precision.
            PipelineBlobProperty blob = CanRenderShapeRange(minimumFill, maximumFill)
                && CanRenderShapeRange(minimumEccentricity, maximumEccentricity)
                    ? new PipelineBlobRangeProperty(name, parameters)
                    : new PipelineBlobProperty(name, parameters);

            blob.MIN_AREA = GetInt(parameters, nameof(BlobProperty.MIN_AREA), 200);
            blob.MAX_AREA = GetInt(parameters, nameof(BlobProperty.MAX_AREA), 1000000);
            blob.MIN_WIDTH = GetInt(parameters, nameof(BlobProperty.MIN_WIDTH), 0);
            blob.MAX_WIDTH = GetInt(parameters, nameof(BlobProperty.MAX_WIDTH), 1000000);
            blob.MIN_HEIGHT = GetInt(parameters, nameof(BlobProperty.MIN_HEIGHT), 0);
            blob.MAX_HEIGHT = GetInt(parameters, nameof(BlobProperty.MAX_HEIGHT), 1000000);
            blob.FillFractionGateEnabled = GetBool(parameters, nameof(PipelineBlobProperty.FillFractionGateEnabled), false);
            blob.MinimumFillFraction = minimumFill;
            blob.MaximumFillFraction = maximumFill;
            blob.EccentricityGateEnabled = GetBool(parameters, nameof(PipelineBlobProperty.EccentricityGateEnabled), false);
            blob.MinimumEccentricity = minimumEccentricity;
            blob.MaximumEccentricity = maximumEccentricity;
            blob.USE_FIXTURE_FRAME = GetBool(parameters, VisionPipelineFixtureFrameService.ConsumeParameter, false);
            blob.FIXTURE_FRAME_NAME = GetString(parameters, VisionPipelineFixtureFrameService.FrameNameParameter, string.Empty);
            blob.ALLOW_BRANCH_INPUT = VisionPipelineNormalizer.IsBranchInputAllowed(step);
            return AttachStepMetadata(ApplyCommonOpenCvProperty(blob, parameters), name, step.InputLayer, step.OutputLayer);
        }

        private static bool CanRenderShapeRange(double lower, double upper) =>
            lower >= 0D && upper <= 1D && lower <= upper
            && lower == Math.Round(lower, PipelineBlobRangeProperty.Precision)
            && upper == Math.Round(upper, PipelineBlobRangeProperty.Precision);

        public static bool TryCreateStep(
            object property,
            string inputLayer,
            string outputLayer,
            out VisionPipelineStep step)
        {
            if (property is PipelineBlobProperty blob)
            {
                step = VisionPipelineStepBuilder.FromProperty(
                    blob,
                    inputLayer,
                    outputLayer);
                blob.ApplyFixtureParameters(step.Parameters);
                blob.ApplyOutputAcceptedMask(step.Parameters);
                step.Parameters[nameof(blob.FillFractionGateEnabled)] = blob.FillFractionGateEnabled.ToString(CultureInfo.InvariantCulture);
                step.Parameters[nameof(blob.MinimumFillFraction)] = blob.MinimumFillFraction.ToString(CultureInfo.InvariantCulture);
                step.Parameters[nameof(blob.MaximumFillFraction)] = blob.MaximumFillFraction.ToString(CultureInfo.InvariantCulture);
                step.Parameters[nameof(blob.EccentricityGateEnabled)] = blob.EccentricityGateEnabled.ToString(CultureInfo.InvariantCulture);
                step.Parameters[nameof(blob.MinimumEccentricity)] = blob.MinimumEccentricity.ToString(CultureInfo.InvariantCulture);
                step.Parameters[nameof(blob.MaximumEccentricity)] = blob.MaximumEccentricity.ToString(CultureInfo.InvariantCulture);
                return true;
            }

            step = null;
            return false;
        }

        public static string ResolveMetricToolType(object property)
        {
            if (property is PipelineBlobProperty)
            {
                return "Blob";
            }

            return property is PipelineContourProperty ? "Contour" : string.Empty;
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

        [CategoryOrder("Step", -1)]
        [CategoryOrder("Blob Parameter", 0)]
        [CategoryOrder("Fixture", 5)]
        [CategoryOrder("ROI", 10)]
        [CategoryOrder("Threshold", 20)]
        [CategoryOrder("Parameter", 30)]
        [CategoryOrder("Acceptance", 40)]
        private class PipelineBlobProperty : BlobProperty, IPipelineStepMetadata
        {
            private readonly KeyValuePair<string, string> originalMaskParameter;
            private readonly bool originalMaskEnabled;

            public PipelineBlobProperty(string name, IDictionary<string, string> parameters)
                : base(name)
            {
                const string key = VisionPipelineStepParameterSchema.BlobOutputAcceptedMaskParameter;
                originalMaskParameter = parameters.TryGetValue(key, out string value)
                    ? new KeyValuePair<string, string>(key, value)
                    : parameters.FirstOrDefault(pair => string.Equals(pair.Key, key, StringComparison.OrdinalIgnoreCase));
                originalMaskEnabled = bool.TryParse(originalMaskParameter.Value, out bool enabled) && enabled;
                OutputAcceptedMask = originalMaskEnabled;
            }

            [Browsable(false)]
            public string PipelineStepName
            {
                get => NAME;
                set => NAME = value;
            }

            [PropertyOrder(7)]
            [Category("Blob Parameter")]
            [DisplayName("Filter by fill fraction")]
            [Description("Filter by the fraction of the bounding box occupied by the Blob. Limits include both endpoints and must be between 0 and 1.")]
            public bool FillFractionGateEnabled { get; set; }

            [PropertyOrder(8)]
            [Category("Blob Parameter")]
            [DisplayName("Min fill fraction")]
            public double MinimumFillFraction { get; set; }

            [PropertyOrder(9)]
            [Category("Blob Parameter")]
            [DisplayName("Max fill fraction")]
            public double MaximumFillFraction { get; set; } = 1;

            [PropertyOrder(10)]
            [Category("Blob Parameter")]
            [DisplayName("Filter by eccentricity")]
            [Description("Filter by elongation. Values nearer 1 are more elongated. Limits include both endpoints and must be between 0 and 1.")]
            public bool EccentricityGateEnabled { get; set; }

            [PropertyOrder(11)]
            [Category("Blob Parameter")]
            [DisplayName("Min eccentricity")]
            public double MinimumEccentricity { get; set; }

            [PropertyOrder(12)]
            [Category("Blob Parameter")]
            [DisplayName("Max eccentricity")]
            public double MaximumEccentricity { get; set; } = 1;

            [PropertyOrder(13)]
            [Category("Blob Parameter")]
            [DisplayName("Accepted mask output")]
            [Description("Write a binary mask containing only pixels belonging to accepted blobs to the output layer.")]
            public bool OutputAcceptedMask { get; set; }

            public void ApplyOutputAcceptedMask(IDictionary<string, string> parameters)
            {
                string key = originalMaskParameter.Key ?? VisionPipelineStepParameterSchema.BlobOutputAcceptedMaskParameter;
                if (OutputAcceptedMask != originalMaskEnabled)
                {
                    parameters[key] = OutputAcceptedMask.ToString(CultureInfo.InvariantCulture);
                }
                else if (originalMaskParameter.Key != null)
                {
                    parameters[key] = originalMaskParameter.Value;
                }
            }

            [PropertyOrder(0)]
            [Category("Fixture")]
            [DisplayName("Use Fixture Frame")]
            [Description("Move this step's single CvROI by a previously published Matching fixture frame. Preview/Run remains explicit.")]
            public bool USE_FIXTURE_FRAME { get; set; }

            [PropertyOrder(1)]
            [Category("Fixture")]
            [DisplayName("Fixture Frame Name")]
            [Description("Name of the earlier Matching fixture frame. The producer and consumer names must match.")]
            public string FIXTURE_FRAME_NAME { get; set; } = string.Empty;

            [PropertyOrder(2)]
            [Category("Fixture")]
            [DisplayName("Allow Branch Input")]
            [Description("Explicitly allow this step to read the same source layer as the Matching fixture producer.")]
            public bool ALLOW_BRANCH_INPUT { get; set; }

            public void ApplyFixtureParameters(IDictionary<string, string> parameters)
            {
                if (parameters == null)
                {
                    return;
                }

                if (USE_FIXTURE_FRAME)
                {
                    parameters[VisionPipelineFixtureFrameService.ConsumeParameter] = Convert.ToString(true, CultureInfo.InvariantCulture);
                    parameters[VisionPipelineFixtureFrameService.FrameNameParameter] = FIXTURE_FRAME_NAME?.Trim() ?? string.Empty;
                }

                if (ALLOW_BRANCH_INPUT)
                {
                    parameters[VisionPipelineNormalizer.AllowBranchInputParameter] = Convert.ToString(true, CultureInfo.InvariantCulture);
                }
            }

            [PropertyOrder(-2)]
            [Category("Step")]
            [DisplayName("Input Layer")]
            [Description("Layer image used as this step input. Linked steps normally use the previous step output.")]
            [TypeConverter(typeof(PipelineLayerNameConverter))]
            public string InputLayer { get; set; } = "Main";

            [PropertyOrder(-1)]
            [Category("Step")]
            [DisplayName("Output Layer")]
            [Description("Layer name that stores this step result. Use a unique name when the result must be reviewed later.")]
            [TypeConverter(typeof(PipelineLayerNameConverter))]
            public string OutputLayer { get; set; } = "Pipeline_Output";

            [PropertyOrder(0)]
            [Category("Step")]
            [DisplayName("Enabled")]
            public bool Enabled { get; set; } = true;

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
            [TypeConverter(typeof(PipelineMetricNameConverter))]
            public string AcceptanceMetricName { get; set; } = string.Empty;

            [PropertyOrder(6)]
            [Browsable(false)]
            [Category("Acceptance")]
            [DisplayName("Use Metric Min")]
            public bool UseAcceptanceMetricMinimum { get; set; }

            [PropertyOrder(7)]
            [PropertyEditor(typeof(WpgMetricRangeEditor))]
            [MetricRangeEditor(3, nameof(UseAcceptanceMetricMinimum), nameof(AcceptanceMetricMinimum), nameof(UseAcceptanceMetricMaximum), nameof(AcceptanceMetricMaximum))]
            [Category("Acceptance")]
            [DisplayName("Metric range")]
            public double AcceptanceMetricMinimum { get; set; }

            [PropertyOrder(8)]
            [Browsable(false)]
            [Category("Acceptance")]
            [DisplayName("Use Metric Max")]
            public bool UseAcceptanceMetricMaximum { get; set; }

            [PropertyOrder(9)]
            [Browsable(false)]
            [Category("Acceptance")]
            [DisplayName("Metric Max")]
            public double AcceptanceMetricMaximum { get; set; }
        }

        private sealed class PipelineBlobRangeProperty : PipelineBlobProperty
        {
            public const int Precision = 6;

            public PipelineBlobRangeProperty(string name, IDictionary<string, string> parameters)
                : base(name, parameters) { }

            [PropertyOrder(8)]
            [Category("Blob Parameter")]
            [DisplayName("Fill fraction range")]
            [PropertyEditor(typeof(WpgRangeEditor))]
            [RangeEditor(0, 1, 0.001, Precision, nameof(MinimumFillFraction), nameof(MaximumFillFraction))]
            public new double MinimumFillFraction { get => base.MinimumFillFraction; set => base.MinimumFillFraction = value; }

            [PropertyOrder(9)]
            [Category("Blob Parameter")]
            [DisplayName("Max fill fraction")]
            public new double MaximumFillFraction { get => base.MaximumFillFraction; set => base.MaximumFillFraction = value; }

            [PropertyOrder(11)]
            [Category("Blob Parameter")]
            [DisplayName("Eccentricity range")]
            [PropertyEditor(typeof(WpgRangeEditor))]
            [RangeEditor(0, 1, 0.001, Precision, nameof(MinimumEccentricity), nameof(MaximumEccentricity))]
            public new double MinimumEccentricity { get => base.MinimumEccentricity; set => base.MinimumEccentricity = value; }

            [PropertyOrder(12)]
            [Category("Blob Parameter")]
            [DisplayName("Max eccentricity")]
            public new double MaximumEccentricity { get => base.MaximumEccentricity; set => base.MaximumEccentricity = value; }
        }

        [CategoryOrder("Step", -1)]
        [CategoryOrder("Contour", 0)]
        [CategoryOrder("ROI", 10)]
        [CategoryOrder("Threshold", 20)]
        [CategoryOrder("Parameter", 30)]
        [CategoryOrder("Acceptance", 40)]
        internal sealed class PipelineContourProperty : ContourProperty, IPipelineStepMetadata, IVisionPipelineEditValidation
        {
            private readonly VisionPipelineStep source;

            public PipelineContourProperty(string name, VisionPipelineStep source)
                : base(name)
            {
                this.source = source;
            }

            [PropertyOrder(90)]
            [Category("Contour")]
            [DisplayName("Subpixel source layer")]
            [Description("Image layer used to refine contour points, such as Main. Clear the layer name to turn refinement off.")]
            public string RefineSourceLayer { get; set; } = string.Empty;

            [PropertyOrder(91)]
            [Category("Contour")]
            [DisplayName("Search half-width (px)")]
            [Description("Required for subpixel refinement. Enter 1 to 32 pixels for the search on each side of a contour point.")]
            public double? RefineSearchHalfWidthPx { get; set; }

            [PropertyOrder(92)]
            [Category("Contour")]
            [DisplayName("Convert source to grayscale")]
            [Description("Enable when the subpixel source layer is a color image.")]
            public bool RefineConvertColorToGray { get; set; }

            [Browsable(false)]
            public string PipelineStepName
            {
                get => NAME;
                set => NAME = value;
            }

            [PropertyOrder(-2)]
            [Category("Step")]
            [DisplayName("Input Layer")]
            [Description("Layer image used as this step input. Linked steps normally use the previous step output.")]
            [TypeConverter(typeof(PipelineLayerNameConverter))]
            public string InputLayer { get; set; } = "Main";

            [PropertyOrder(-1)]
            [Category("Step")]
            [DisplayName("Output Layer")]
            [Description("Layer name that stores this step result. Use a unique name when the result must be reviewed later.")]
            [TypeConverter(typeof(PipelineLayerNameConverter))]
            public string OutputLayer { get; set; } = "Pipeline_Output";

            [PropertyOrder(0)]
            [Category("Step")]
            [DisplayName("Enabled")]
            public bool Enabled { get; set; } = true;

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
            [TypeConverter(typeof(PipelineMetricNameConverter))]
            public string AcceptanceMetricName { get; set; } = string.Empty;

            [PropertyOrder(6)]
            [Browsable(false)]
            [Category("Acceptance")]
            [DisplayName("Use Metric Min")]
            public bool UseAcceptanceMetricMinimum { get; set; }

            [PropertyOrder(7)]
            [PropertyEditor(typeof(WpgMetricRangeEditor))]
            [MetricRangeEditor(3, nameof(UseAcceptanceMetricMinimum), nameof(AcceptanceMetricMinimum), nameof(UseAcceptanceMetricMaximum), nameof(AcceptanceMetricMaximum))]
            [Category("Acceptance")]
            [DisplayName("Metric range")]
            public double AcceptanceMetricMinimum { get; set; }

            [PropertyOrder(8)]
            [Browsable(false)]
            [Category("Acceptance")]
            [DisplayName("Use Metric Max")]
            public bool UseAcceptanceMetricMaximum { get; set; }

            [PropertyOrder(9)]
            [Browsable(false)]
            [Category("Acceptance")]
            [DisplayName("Metric Max")]
            public double AcceptanceMetricMaximum { get; set; }

            public string GetValidationProblem() => string.IsNullOrWhiteSpace(RefineSourceLayer)
                ? null
                : VisionPipelineContourRefinement.GetSettingsError(Capture(source, InputLayer, OutputLayer));

            internal VisionPipelineStep Capture(VisionPipelineStep original, string inputLayer, string outputLayer)
            {
                VisionPipelineStep edited = VisionPipelineStepBuilder.FromProperty(this, inputLayer, outputLayer);
                PipelineContourProperty baseline = null;
                if (NormalizeToolType(original.ToolType) == "contour")
                {
                    baseline = CreateContourProperty(original, GetString(original.Parameters, "Name", original.Name));
                    VisionPipelineStep originalValues = VisionPipelineStepBuilder.FromProperty(
                        baseline, baseline.InputLayer, baseline.OutputLayer);
                    var changes = edited.Parameters.Where(parameter =>
                        !originalValues.Parameters.TryGetValue(parameter.Key, out string previous) || previous != parameter.Value).ToArray();

                    // Preserve the imported ToolType, untouched spelling and omitted defaults.
                    edited.ToolType = original.ToolType;
                    edited.InputDisplayOnly = original.InputDisplayOnly;
                    if (edited.Name == originalValues.Name) { edited.Name = original.Name; }
                    if (edited.InputLayer == originalValues.InputLayer) { edited.InputLayer = original.InputLayer; }
                    if (edited.OutputLayer == originalValues.OutputLayer) { edited.OutputLayer = original.OutputLayer; }
                    edited.Parameters.Clear();
                    foreach (var parameter in original.Parameters)
                    {
                        edited.Parameters[parameter.Key] = parameter.Value;
                    }
                    foreach (var change in changes)
                    {
                        WriteParameter(edited.Parameters, change.Key, change.Value);
                    }
                }

                if (string.IsNullOrWhiteSpace(RefineSourceLayer))
                {
                    WriteParameter(edited.Parameters, nameof(RefineSourceLayer), null);
                    WriteParameter(edited.Parameters, nameof(RefineSearchHalfWidthPx), null);
                    WriteParameter(edited.Parameters, nameof(RefineConvertColorToGray), null);
                    return edited;
                }

                if (RefineSourceLayer != baseline?.RefineSourceLayer)
                {
                    WriteParameter(edited.Parameters, nameof(RefineSourceLayer), RefineSourceLayer.Trim());
                }
                if (RefineSearchHalfWidthPx != baseline?.RefineSearchHalfWidthPx)
                {
                    WriteParameter(edited.Parameters, nameof(RefineSearchHalfWidthPx), RefineSearchHalfWidthPx?.ToString(CultureInfo.InvariantCulture));
                }
                if (RefineConvertColorToGray != (baseline?.RefineConvertColorToGray ?? false))
                {
                    WriteParameter(edited.Parameters, nameof(RefineConvertColorToGray), RefineConvertColorToGray.ToString(CultureInfo.InvariantCulture));
                }
                return edited;
            }

            private static void WriteParameter(IDictionary<string, string> parameters, string name, string value)
            {
                string authoredName = parameters.Keys.FirstOrDefault(key => string.Equals(key, name, StringComparison.OrdinalIgnoreCase));
                if (value != null) { parameters[authoredName ?? name] = value; }
                else if (authoredName != null) { parameters.Remove(authoredName); }
            }
        }
    }
}
