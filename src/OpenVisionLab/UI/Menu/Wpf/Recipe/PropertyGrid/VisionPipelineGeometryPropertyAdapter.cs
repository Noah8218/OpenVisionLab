using OpenVisionLab.Vision2D.Pipeline;
using OpenCvSharp;
using DrawingSize = System.Drawing.Size;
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
    internal static class VisionPipelineGeometryPropertyAdapter
    {
        public static bool TryCreateProperty(
            VisionPipelineStep step,
            string name,
            VisionPipelinePropertyContext context,
            out object property)
        {
            property = null;
            switch (NormalizeToolType(step?.ToolType))
            {
                case "geometrymeasure":
                case "geometricmeasurement":
                    property = AttachStepMetadata(
                        new GeometryMeasureProperty(step, name, context),
                        name,
                        step.InputLayer,
                        step.OutputLayer);
                    return true;
                case "linefixture":
                case "dualedgefixture":
                    property = AttachStepMetadata(
                        new LineFixtureProperty(step, name, context),
                        name,
                        step.InputLayer,
                        step.OutputLayer);
                    return true;
                case "circlegauge":
                    property = AttachStepMetadata(
                        new CircleGaugeProperty(step, name),
                        name,
                        step.InputLayer,
                        step.OutputLayer);
                    return true;
                default:
                    return false;
            }
        }

        public static bool TryCreateStep(
            object property,
            string inputLayer,
            string outputLayer,
            out VisionPipelineStep step)
        {
            if (property is GeometryMeasureProperty geometryMeasure)
            {
                step = geometryMeasure.GetValidationProblem() == null
                    ? geometryMeasure.ToStep(inputLayer, outputLayer)
                    : null;
                return step != null;
            }

            if (property is CircleGaugeProperty circleGauge)
            {
                step = circleGauge.GetValidationProblem() == null ? circleGauge.ToStep(inputLayer, outputLayer) : null;
                return step != null;
            }

            if (property is LineFixtureProperty lineFixture)
            {
                step = lineFixture.GetValidationProblem() == null ? lineFixture.ToStep(inputLayer, outputLayer) : null;
                return step != null;
            }

            step = null;
            return false;
        }

        public static string ResolveMetricToolType(object property)
        {
            if (property is GeometryMeasureProperty)
            {
                return "GeometryMeasure";
            }

            if (property is LineFixtureProperty)
            {
                return "LineFixture";
            }

            return property is CircleGaugeProperty ? "CircleGauge" : string.Empty;
        }

        internal static IReadOnlyList<string> GetProfileMetricNames(object property)
        {
            if (property is not GeometryMeasureProperty measure) { return null; }
            if (measure.MeasurementMode != GeometryMeasurementMode.ResultStatistics)
                return VisionPipelineKnownMetrics.GetProfileMetricNames(measure.MeasurementMode);
            SplitGeometryReference(measure.SourceA, out _, out string field);
            return VisionPipelineResultSeries.StatisticKeys(field);
        }

        internal const string ProfileAcceptanceMetricProperty = nameof(GeometryMeasureProperty.ProfileAcceptanceMetric);

        internal static void SetCircleGaugeDraftInputSize(object property, Func<string, DrawingSize?> getInputSize)
        {
            if (property is CircleGaugeProperty circleGauge) { circleGauge.GetDraftInputSize = getInputSize; }
        }

        internal static void SetGeometryDraftContext(object property, VisionPipelinePropertyContext context)
        {
            if (property is GeometryMeasureProperty measure)
            {
                measure.IsDraft = true;
                measure.Context = context;
            }
            else if (property is LineFixtureProperty fixture)
            {
                fixture.SetDraftContext(context);
            }
        }

        internal static IEnumerable<string> GetSourceChoices(object property, bool sourceA)
        {
            if (property is GeometryMeasureProperty measure)
            {
                IEnumerable<string> choices = measure.Context.GetCompatibleGeometryFeatureReferences(measure.InputLayer, measure.MeasurementMode, sourceA,
                    draftName: measure.IsDraft ? measure.PipelineStepName ?? string.Empty : null);
                return VisionPipelinePairedProfile.IsMode(measure.MeasurementMode) || measure.MeasurementMode == GeometryMeasurementMode.ResultSet
                    ? choices.Where(item => !string.Equals(item, (sourceA ? measure.SourceB : measure.SourceA)?.Trim(), StringComparison.OrdinalIgnoreCase))
                    : choices;
            }
            if (property is LineFixtureProperty fixture)
            {
                IEnumerable<string> choices = fixture.Context.GetCompatibleGeometryFeatureReferences(
                    fixture.InputLayer, GeometryMeasurementMode.LineLineIntersection, sourceA, lineFixture: true,
                    draftName: fixture.IsDraft ? fixture.PipelineStepName ?? string.Empty : null);
                return fixture.IsDraft
                    ? choices.Where(item => !string.Equals(item, (sourceA ? fixture.SourceB : fixture.SourceA)?.Trim(), StringComparison.OrdinalIgnoreCase))
                    : choices;
            }
            return Array.Empty<string>();
        }

        internal static IEnumerable<string> GetPoseChoices(object property) => property is GeometryMeasureProperty measure
            ? measure.Context.GetLayoutPoseSources(measure.InputLayer) : Enumerable.Empty<string>();

        internal static (string Source, string Sites)? GetSites(object property)
        {
            if (property is not GeometryMeasureProperty { MeasurementMode: GeometryMeasurementMode.FeatureLayout } measure) { return null; }
            SplitGeometryReference(measure.PointList, out string name, out _);
            return (name, measure.LayoutSitesPx);
        }

        internal static void SetSites(object property, string sites)
        {
            if (property is GeometryMeasureProperty measure) { measure.LayoutSitesPx = sites; }
        }

        internal static bool UsesPointCollection(object property) =>
            property is GeometryMeasureProperty { UsesPointCollection: true };

        internal static bool IsMeasurementModeProperty(object property, string propertyName) =>
            property is GeometryMeasureProperty && propertyName == nameof(GeometryMeasureProperty.MeasurementMode);

        internal static IReadOnlyList<string> TypedSourceAProperties { get; } = new[]
        {
            nameof(GeometryMeasureProperty.ResultSeriesA),
            nameof(GeometryMeasureProperty.MeasurementA),
            nameof(GeometryMeasureProperty.PointList),
            nameof(GeometryMeasureProperty.ReferenceContour),
            nameof(GeometryMeasureProperty.OuterProfile)
        };

        internal static IReadOnlyList<string> TypedSourceBProperties { get; } = new[]
        {
            nameof(GeometryMeasureProperty.ResultSeriesB),
            nameof(GeometryMeasureProperty.MeasurementB),
            nameof(GeometryMeasureProperty.ObservedContour),
            nameof(GeometryMeasureProperty.InnerProfile)
        };

        internal static bool IsParameterVisible(object property, string propertyName)
        {
            if (property is not GeometryMeasureProperty measure)
            {
                return true;
            }

            if (propertyName == nameof(GeometryMeasureProperty.AcceptanceMetricMinimum)) { return false; }

            GeometryMeasurementMode mode = measure.MeasurementMode;
            GeometryMeasurementMode? settingsMode = GeometryMeasureProperty.GetSettingsMode(propertyName, mode);
            if (settingsMode.HasValue) { return settingsMode.Value == mode; }
            switch (propertyName)
            {
                case ProfileAcceptanceMetricProperty:
                    return GeometryMeasureProperty.HasDedicatedSourceRows(mode);
                case nameof(GeometryMeasureProperty.AcceptanceMetricName):
                    return !GeometryMeasureProperty.HasDedicatedSourceRows(mode);
                case nameof(GeometryMeasureProperty.ResultSeriesA):
                    return VisionPipelineResultSeries.IsMode(mode);
                case nameof(GeometryMeasureProperty.ResultSeriesB):
                    return mode == GeometryMeasurementMode.ResultSet;
                case nameof(GeometryMeasureProperty.MeasurementA):
                case nameof(GeometryMeasureProperty.MeasurementB):
                    return mode == GeometryMeasurementMode.ScalarCalculation;
                case nameof(GeometryMeasureProperty.PointList):
                    return mode is GeometryMeasurementMode.FeatureLayout or GeometryMeasurementMode.FitEllipse;
                case nameof(GeometryMeasureProperty.ReferenceContour):
                case nameof(GeometryMeasureProperty.ObservedContour):
                    return mode == GeometryMeasurementMode.ContourDeviation;
                case nameof(GeometryMeasureProperty.OuterProfile):
                case nameof(GeometryMeasureProperty.InnerProfile):
                    return mode == GeometryMeasurementMode.RadialProfile;
                case nameof(GeometryMeasureProperty.SourceA):
                    return !GeometryMeasureProperty.HasDedicatedSourceRows(mode);
                case nameof(GeometryMeasureProperty.SourceB):
                    return !measure.UsesPointCollection && !GeometryMeasureProperty.HasDedicatedSourceRows(mode);
            }

            if (propertyName is nameof(GeometryMeasureProperty.ArcStartDegrees) or nameof(GeometryMeasureProperty.ArcSweepDegrees))
            {
                return mode == GeometryMeasurementMode.PointArcProjection;
            }

            if (!(measure.UsesPointCollection || VisionPipelineResultSeries.IsMode(mode) || VisionPipelinePairedProfile.IsMode(mode) || mode == GeometryMeasurementMode.ScalarCalculation
                || VisionPipelineGeometryMeasureService.IsCircleIntersection(mode)
                || mode is GeometryMeasurementMode.PointLineProjection
                    or GeometryMeasurementMode.PointCircleProjection or GeometryMeasurementMode.PointArcProjection))
            {
                return true;
            }

            return propertyName is not (nameof(GeometryMeasureProperty.MaximumParallelAngleDeltaDeg)
                or nameof(GeometryMeasureProperty.MaximumExtensionAPx)
                or nameof(GeometryMeasureProperty.MaximumExtensionBPx)
                or nameof(GeometryMeasureProperty.RequireResultInImage)
                or nameof(GeometryMeasureProperty.UseResultRoi)
                or nameof(GeometryMeasureProperty.ResultRoi));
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

        public sealed class GeometryFeatureConverter : StringConverter
        {
            public override bool GetStandardValuesSupported(ITypeDescriptorContext context)
            {
                return true;
            }

            public override bool GetStandardValuesExclusive(ITypeDescriptorContext context)
            {
                return true;
            }

            public override StandardValuesCollection GetStandardValues(
                ITypeDescriptorContext context)
            {
                if (!(context?.Instance is GeometryMeasureProperty property))
                {
                    return new StandardValuesCollection(Array.Empty<string>());
                }

                string name = context.PropertyDescriptor?.Name;
                bool sourceA = name == nameof(GeometryMeasureProperty.SourceA) || TypedSourceAProperties.Contains(name);
                string[] values = GetSourceChoices(property, sourceA)
                    .Where(item => !string.IsNullOrWhiteSpace(item))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderBy(item => item, StringComparer.OrdinalIgnoreCase)
                    .ToArray();
                return new StandardValuesCollection(values);
            }
        }

        public sealed class LineFixtureFeatureConverter : StringConverter
        {
            public override bool GetStandardValuesSupported(ITypeDescriptorContext context)
            {
                return true;
            }

            public override bool GetStandardValuesExclusive(ITypeDescriptorContext context)
            {
                return true;
            }

            public override StandardValuesCollection GetStandardValues(
                ITypeDescriptorContext context)
            {
                if (!(context?.Instance is LineFixtureProperty property))
                {
                    return new StandardValuesCollection(Array.Empty<string>());
                }

                string[] values = GetSourceChoices(property, true)
                    .Where(item => !string.IsNullOrWhiteSpace(item))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderBy(item => item, StringComparer.OrdinalIgnoreCase)
                    .ToArray();
                return new StandardValuesCollection(values);
            }
        }

        private abstract class GeometryPropertyBase :
            VisionPipelineStepPropertyMapper.IPipelineStepMetadata
        {
            protected GeometryPropertyBase(VisionPipelineStep step, string name)
            {
                BaselineParameters = step?.Parameters == null
                    ? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                    : new Dictionary<string, string>(
                        step.Parameters,
                        StringComparer.OrdinalIgnoreCase);
                PipelineStepName = name;
            }

            protected Dictionary<string, string> BaselineParameters { get; }

            [Category("Step")]
            [DisplayName("Step Name")]
            [PropertyOrder(-3)]
            public string PipelineStepName { get; set; }

            [Category("Step")]
            [DisplayName("Input Layer")]
            [TypeConverter(typeof(VisionPipelineStepPropertyMapper.PipelineLayerNameConverter))]
            [PropertyOrder(-2)]
            public string InputLayer { get; set; } = "Main";

            [Category("Step")]
            [DisplayName("Output Layer")]
            [TypeConverter(typeof(VisionPipelineStepPropertyMapper.PipelineLayerNameConverter))]
            [PropertyOrder(-1)]
            public string OutputLayer { get; set; } = "Geometry_Output";

            [Category("Step")]
            [DisplayName("Enabled")]
            [PropertyOrder(0)]
            public bool Enabled { get; set; } = true;

            [Category("Acceptance")]
            [DisplayName("Use Acceptance")]
            [PropertyOrder(1)]
            public bool UseAcceptance { get; set; }

            [Category("Acceptance")]
            [DisplayName("Expected Success")]
            [PropertyOrder(2)]
            public bool ExpectedSuccess { get; set; } = true;

            [Category("Acceptance")]
            [DisplayName("Max Elapsed (ms)")]
            [PropertyOrder(3)]
            public double MaxElapsedMilliseconds { get; set; }

            [Category("Acceptance")]
            [DisplayName("Required Message")]
            [PropertyOrder(4)]
            public string RequiredMessageText { get; set; } = string.Empty;

            [Category("Acceptance")]
            [DisplayName("Acceptance Metric")]
            [TypeConverter(typeof(VisionPipelineStepPropertyMapper.PipelineMetricNameConverter))]
            [PropertyOrder(5)]
            public string AcceptanceMetricName { get; set; } = string.Empty;

            [Browsable(false)]
            public bool UseAcceptanceMetricMinimum { get; set; }

            [Category("Acceptance")]
            [DisplayName("Metric range")]
            [PropertyEditor(typeof(WpgMetricRangeEditor))]
            [MetricRangeEditor(3, nameof(UseAcceptanceMetricMinimum), nameof(AcceptanceMetricMinimum), nameof(UseAcceptanceMetricMaximum), nameof(AcceptanceMetricMaximum))]
            [PropertyOrder(7)]
            public double AcceptanceMetricMinimum { get; set; }

            [Browsable(false)]
            public bool UseAcceptanceMetricMaximum { get; set; }

            [Browsable(false)]
            public double AcceptanceMetricMaximum { get; set; }

            protected VisionPipelineStep CreateStep(
                string toolType,
                string inputLayer,
                string outputLayer)
            {
                VisionPipelineStep mapped = new VisionPipelineStep
                {
                    Name = string.IsNullOrWhiteSpace(PipelineStepName)
                        ? toolType
                        : PipelineStepName,
                    ToolType = toolType,
                    InputLayer = string.IsNullOrWhiteSpace(inputLayer)
                        ? "Main"
                        : inputLayer,
                    OutputLayer = string.IsNullOrWhiteSpace(outputLayer)
                        ? toolType + "_Output"
                        : outputLayer
                };
                foreach (KeyValuePair<string, string> item in BaselineParameters)
                {
                    mapped.Parameters[item.Key] = item.Value;
                }

                return mapped;
            }
        }

        [CategoryOrder("Step", -1)]
        [CategoryOrder("Sources", 0)]
        [CategoryOrder("Geometry Gates", 1)]
        [CategoryOrder("Acceptance", 20)]
        private sealed class GeometryMeasureProperty : GeometryPropertyBase, IVisionPipelineEditValidation
        {
            private readonly VisionPipelineStep original;
            private readonly string originalEditorName;
            private readonly Dictionary<string, string> originalEditorParameters;
            private GeometryMeasurementMode measurementMode;
            private bool arcWasSelected;

            public GeometryMeasureProperty(
                VisionPipelineStep step,
                string name,
                VisionPipelinePropertyContext context)
                : base(step, name)
            {
                original = VisionPipelineStepEditService.CopyStep(step);
                originalEditorName = name;
                Context = context ?? VisionPipelinePropertyContext.Empty;
                OutputLayer = string.IsNullOrWhiteSpace(step?.OutputLayer)
                    ? "GeometryMeasure_Output"
                    : step.OutputLayer;
                measurementMode = GetEnum(
                    step?.Parameters,
                    VisionPipelineGeometryMeasureService.ModeParameter,
                    GeometryMeasurementMode.PointPointDistance);
                arcWasSelected = measurementMode == GeometryMeasurementMode.PointArcProjection;
                ArcStartDegrees = ReadOptionalAngle(VisionPipelineGeometryMeasureService.ArcStartDegreesParameter);
                ArcSweepDegrees = ReadOptionalAngle(VisionPipelineGeometryMeasureService.ArcSweepDegreesParameter);
                SourceA = JoinGeometryReference(
                    GetString(
                        step?.Parameters,
                        VisionPipelineGeometryMeasureService.SourceStepAParameter,
                        string.Empty),
                    GetString(
                        step?.Parameters,
                        VisionPipelineGeometryMeasureService.SourceFeatureAParameter,
                        string.Empty));
                SourceB = JoinGeometryReference(
                    GetString(
                        step?.Parameters,
                        VisionPipelineGeometryMeasureService.SourceStepBParameter,
                        string.Empty),
                    GetString(
                        step?.Parameters,
                        VisionPipelineGeometryMeasureService.SourceFeatureBParameter,
                        string.Empty));
                MaximumParallelAngleDeltaDeg = GetDouble(
                    step?.Parameters,
                    VisionPipelineGeometryMeasureService.MaximumParallelAngleDeltaParameter,
                    2D);
                MaximumExtensionAPx = GetDouble(
                    step?.Parameters,
                    VisionPipelineGeometryMeasureService.MaximumExtensionAParameter,
                    100D);
                MaximumExtensionBPx = GetDouble(
                    step?.Parameters,
                    VisionPipelineGeometryMeasureService.MaximumExtensionBParameter,
                    100D);
                RequireResultInImage = GetBool(
                    step?.Parameters,
                    VisionPipelineGeometryMeasureService.RequireResultInImageParameter,
                    true);
                UseResultRoi = GetBool(step?.Parameters, "USE_ROI", false);
                ResultRoi = BaselineParameters.GetValueOrDefault("CvROI", string.Empty);
                RowOrigin = GetString(BaselineParameters, VisionPipelineFeatureRowService.OriginParameter, string.Empty);
                RowAxisDirection = GetString(BaselineParameters, VisionPipelineFeatureRowService.AxisDirectionParameter, string.Empty);
                RowHalfWidthPx = GetString(BaselineParameters, VisionPipelineFeatureRowService.HalfWidthParameter, string.Empty);
                RowSitesPx = GetString(BaselineParameters, VisionPipelineFeatureRowService.SitesParameter, string.Empty);
                RowTolerancePx = GetString(BaselineParameters, VisionPipelineFeatureRowService.ToleranceParameter, string.Empty);
                LayoutPoseStep = GetString(BaselineParameters, nameof(LayoutPoseStep), string.Empty);
                LayoutReferencePose = GetString(BaselineParameters, nameof(LayoutReferencePose), string.Empty);
                ContourTargetA = GetString(BaselineParameters, nameof(ContourTargetA), string.Empty);
                ContourTargetB = GetString(BaselineParameters, nameof(ContourTargetB), string.Empty);
                FilterMinimum = GetString(BaselineParameters, nameof(FilterMinimum), string.Empty);
                FilterMaximum = GetString(BaselineParameters, nameof(FilterMaximum), string.Empty);
                SortDirection = GetString(BaselineParameters, nameof(SortDirection), string.Empty);
                FirstRank = GetString(BaselineParameters, nameof(FirstRank), string.Empty);
                TakeCount = GetString(BaselineParameters, nameof(TakeCount), string.Empty);
                SetOperation = GetString(BaselineParameters, nameof(SetOperation), string.Empty);
                SetTolerancePx = GetString(BaselineParameters, nameof(SetTolerancePx), string.Empty);
                Calculation = GetString(BaselineParameters, nameof(Calculation), string.Empty);
                LocationA = GetString(BaselineParameters, nameof(LocationA), string.Empty);
                LocationB = GetString(BaselineParameters, nameof(LocationB), string.Empty);
                RequiredCount = GetString(BaselineParameters, nameof(RequiredCount), string.Empty);
                RequiredLocations = GetString(BaselineParameters, nameof(RequiredLocations), string.Empty);
                LayoutSitesPx = GetString(BaselineParameters, nameof(LayoutSitesPx), string.Empty);
                LayoutTolerancePx = GetString(BaselineParameters, nameof(LayoutTolerancePx), string.Empty);
                EllipseMinimumCoverageDeg = GetString(BaselineParameters, nameof(EllipseMinimumCoverageDeg), string.Empty);
                EllipseMaximumRmsPx = GetString(BaselineParameters, nameof(EllipseMaximumRmsPx), string.Empty);
                EllipseMinimumAxisGap = GetString(BaselineParameters, nameof(EllipseMinimumAxisGap), string.Empty);
                DeviationSpacingPx = GetString(BaselineParameters, nameof(DeviationSpacingPx), string.Empty);
                DeviationReachPx = GetString(BaselineParameters, nameof(DeviationReachPx), string.Empty);
                DeviationDepthPx = GetString(BaselineParameters, nameof(DeviationDepthPx), string.Empty);
                originalEditorParameters = CaptureEditorParameters();
            }

            [Browsable(false)]
            public VisionPipelinePropertyContext Context { get; internal set; }

            internal bool IsDraft { get; set; }

            private double? ReadOptionalAngle(string key)
            {
                double angle = GetDouble(BaselineParameters, key, double.NaN);
                return double.IsFinite(angle) ? angle : null;
            }

            [Category("Sources")]
            [DisplayName("Measurement mode")]
            [PropertyOrder(0)]
            public GeometryMeasurementMode MeasurementMode
            {
                get => measurementMode;
                set
                {
                    if (measurementMode == value) { return; }
                    measurementMode = value;
                    if (value == GeometryMeasurementMode.ScalarCalculation && string.IsNullOrWhiteSpace(Calculation)) { Calculation = "Difference"; }
                    if (value == GeometryMeasurementMode.ResultSort && string.IsNullOrWhiteSpace(SortDirection)) { SortDirection = "Ascending"; }
                    if (value == GeometryMeasurementMode.ResultSet)
                    {
                        if (string.IsNullOrWhiteSpace(SetOperation)) { SetOperation = "Common"; }
                        if (string.IsNullOrWhiteSpace(SetTolerancePx)) { SetTolerancePx = "0"; }
                    }
                    if (value != GeometryMeasurementMode.PointArcProjection) { return; }

                    arcWasSelected = true;
                    if (!ArcStartDegrees.HasValue && !BaselineParameters.ContainsKey(VisionPipelineGeometryMeasureService.ArcStartDegreesParameter))
                    {
                        ArcStartDegrees = 0D;
                    }
                    if (!ArcSweepDegrees.HasValue && !BaselineParameters.ContainsKey(VisionPipelineGeometryMeasureService.ArcSweepDegreesParameter))
                    {
                        ArcSweepDegrees = 90D;
                    }
                }
            }

            [Category("Sources")]
            [DisplayName("Source A")]
            [Description("Compatible typed feature from an earlier enabled Step.")]
            [TypeConverter(typeof(GeometryFeatureConverter))]
            [PropertyOrder(1)]
            public string SourceA { get; set; } = string.Empty;

            [Category("Sources")]
            [DisplayName("Source B")]
            [Description("Compatible typed feature from an earlier enabled Step.")]
            [TypeConverter(typeof(GeometryFeatureConverter))]
            [PropertyOrder(2)]
            public string SourceB { get; set; } = string.Empty;

            [Category("Sources"), PropertyOrder(1)]
            [TypeConverter(typeof(GeometryFeatureConverter))]
            public string ResultSeriesA { get => SourceA; set => SourceA = value; }

            [Category("Sources"), PropertyOrder(2)]
            [TypeConverter(typeof(GeometryFeatureConverter))]
            public string ResultSeriesB { get => SourceB; set => SourceB = value; }

            [Category("Sources"), PropertyOrder(3)]
            public string FilterMinimum { get; set; }

            [Category("Sources"), PropertyOrder(4)]
            public string FilterMaximum { get; set; }

            [Category("Sources"), PropertyOrder(3)]
            public string SortDirection { get; set; }

            [Category("Sources"), PropertyOrder(4)]
            public string FirstRank { get; set; }

            [Category("Sources"), PropertyOrder(5)]
            public string TakeCount { get; set; }

            [Category("Sources"), PropertyOrder(3)]
            public string SetOperation { get; set; }

            [Category("Sources"), PropertyOrder(4)]
            public string SetTolerancePx { get; set; }

            [Category("Sources"), DisplayName("Measurement A"), PropertyOrder(1)]
            [TypeConverter(typeof(GeometryFeatureConverter))]
            public string MeasurementA { get => SourceA; set => SourceA = value; }

            [Category("Sources"), DisplayName("Measurement B"), PropertyOrder(2)]
            [TypeConverter(typeof(GeometryFeatureConverter))]
            public string MeasurementB { get => SourceB; set => SourceB = value; }

            [Category("Sources"), DisplayName("Point collection"), PropertyOrder(1)]
            [TypeConverter(typeof(GeometryFeatureConverter))]
            public string PointList { get => SourceA; set => SourceA = value; }

            [Category("Sources"), DisplayName("Reference contour"), PropertyOrder(1)]
            [TypeConverter(typeof(GeometryFeatureConverter))]
            public string ReferenceContour { get => SourceA; set => SourceA = value; }

            [Category("Sources"), DisplayName("Observed contour"), PropertyOrder(2)]
            [TypeConverter(typeof(GeometryFeatureConverter))]
            public string ObservedContour { get => SourceB; set => SourceB = value; }

            [Category("Sources"), DisplayName("Outer stations"), PropertyOrder(1)]
            [TypeConverter(typeof(GeometryFeatureConverter))]
            public string OuterProfile { get => SourceA; set => SourceA = value; }

            [Category("Sources"), DisplayName("Inner stations"), PropertyOrder(2)]
            [TypeConverter(typeof(GeometryFeatureConverter))]
            public string InnerProfile { get => SourceB; set => SourceB = value; }

            [Category("Sources")]
            [DisplayName("Arc start angle (°)")]
            [Description("Enter a finite angle from +X. Positive angles turn clockwise toward +Y in the image.")]
            [PropertyOrder(3)]
            public double? ArcStartDegrees { get; set; }

            [Category("Sources")]
            [DisplayName("Arc sweep (°)")]
            [Description("Enter a nonzero sweep up to 360° in either direction. Positive values turn clockwise.")]
            [PropertyOrder(4)]
            public double? ArcSweepDegrees { get; set; }

            [Category("Sources")]
            [DisplayName("Axis origin (x, y)")]
            [PropertyOrder(3)]
            public string RowOrigin { get; set; }

            [Category("Sources")]
            [DisplayName("Axis direction (dx, dy)")]
            [PropertyOrder(4)]
            public string RowAxisDirection { get; set; }

            [Category("Sources")]
            [DisplayName("Row half-width (px)")]
            [PropertyOrder(5)]
            public string RowHalfWidthPx { get; set; }

            [Category("Sources")]
            [DisplayName("Nominal stations (px)")]
            [PropertyOrder(6)]
            public string RowSitesPx { get; set; }

            [Category("Sources")]
            [DisplayName("Station tolerance (px)")]
            [PropertyOrder(7)]
            public string RowTolerancePx { get; set; }

            [Category("Sources"), DisplayName("Nominal points (px)"), PropertyOrder(3)]
            [Description("Enter image coordinates as x,y;x,y;… in site order.")]
            public string LayoutSitesPx { get; set; }

            [Category("Sources"), DisplayName("Position tolerance (px)"), PropertyOrder(4)]
            public string LayoutTolerancePx { get; set; }

            [Category("Sources"), PropertyOrder(5)]
            public string LayoutPoseStep { get; set; }

            [Category("Sources"), PropertyOrder(6)]
            public string LayoutReferencePose { get; set; }

            [Category("Sources"), PropertyOrder(6)]
            public string ContourTargetA { get; set; }

            [Category("Sources"), PropertyOrder(7)]
            public string ContourTargetB { get; set; }

            [Category("Sources"), PropertyOrder(3)]
            public string Calculation { get; set; }

            [Category("Sources"), PropertyOrder(4)]
            public string LocationA { get; set; }

            [Category("Sources"), PropertyOrder(5)]
            public string LocationB { get; set; }

            [Category("Acceptance"), PropertyOrder(10)]
            public string RequiredCount { get; set; }

            [Category("Acceptance"), PropertyOrder(11)]
            public string RequiredLocations { get; set; }

            [Category("Sources"), DisplayName("Minimum coverage (°)"), PropertyOrder(3)]
            public string EllipseMinimumCoverageDeg { get; set; }

            [Category("Sources"), DisplayName("Max. RMS residual (px)"), PropertyOrder(4)]
            public string EllipseMaximumRmsPx { get; set; }

            [Category("Sources"), DisplayName("Min. relative axis gap"), PropertyOrder(5)]
            public string EllipseMinimumAxisGap { get; set; }

            [Category("Sources"), DisplayName("Station spacing (px)"), PropertyOrder(3)]
            public string DeviationSpacingPx { get; set; }

            [Category("Sources"), DisplayName("Search reach (px)"), PropertyOrder(4)]
            public string DeviationReachPx { get; set; }

            [Category("Sources"), DisplayName("Deviation threshold (px)"), PropertyOrder(5)]
            public string DeviationDepthPx { get; set; }

            internal static bool HasDedicatedSourceRows(GeometryMeasurementMode mode) =>
                mode is GeometryMeasurementMode.FeatureLayout or GeometryMeasurementMode.FitEllipse
                || mode == GeometryMeasurementMode.ScalarCalculation || VisionPipelineResultSeries.IsMode(mode) || VisionPipelinePairedProfile.IsMode(mode);

            internal static GeometryMeasurementMode? GetSettingsMode(string key, GeometryMeasurementMode mode) => key switch
            {
                nameof(RowOrigin) or nameof(RowAxisDirection) or nameof(RowHalfWidthPx) or nameof(RowSitesPx)
                    or nameof(RowTolerancePx) => GeometryMeasurementMode.FeatureRow,
                nameof(LayoutSitesPx) or nameof(LayoutTolerancePx) or nameof(LayoutPoseStep) or nameof(LayoutReferencePose) => GeometryMeasurementMode.FeatureLayout,
                nameof(ContourTargetA) when mode == GeometryMeasurementMode.FitEllipse => GeometryMeasurementMode.FitEllipse,
                nameof(ContourTargetA) or nameof(ContourTargetB) => GeometryMeasurementMode.ContourDeviation,
                nameof(FilterMinimum) or nameof(FilterMaximum) => GeometryMeasurementMode.ResultFilter,
                nameof(SortDirection) or nameof(FirstRank) or nameof(TakeCount) => GeometryMeasurementMode.ResultSort,
                nameof(SetOperation) or nameof(SetTolerancePx) => GeometryMeasurementMode.ResultSet,
                nameof(Calculation) or nameof(LocationA) or nameof(LocationB) => GeometryMeasurementMode.ScalarCalculation,
                nameof(RequiredCount) or nameof(RequiredLocations) => mode,
                nameof(EllipseMinimumCoverageDeg) or nameof(EllipseMaximumRmsPx)
                    or nameof(EllipseMinimumAxisGap) => GeometryMeasurementMode.FitEllipse,
                nameof(DeviationSpacingPx) or nameof(DeviationReachPx) or nameof(DeviationDepthPx) => GeometryMeasurementMode.ContourDeviation,
                _ => null
            };

            [Browsable(false)]
            public bool UsesPointCollection => VisionPipelineGeometryMeasureService.UsesPointCollection(MeasurementMode);

            [Category("Acceptance"), PropertyOrder(5), DisplayName("Acceptance Metric")]
            [TypeConverter(typeof(VisionPipelineStepPropertyMapper.PipelineMetricNameConverter))]
            public string ProfileAcceptanceMetric { get => AcceptanceMetricName; set => AcceptanceMetricName = value; }

            [Category("Acceptance"), PropertyOrder(6), DisplayName("Use lower limit")]
            public bool EnableMetricMinimum
            {
                get => UseAcceptanceMetricMinimum;
                set => UseAcceptanceMetricMinimum = value;
            }

            [Category("Acceptance"), PropertyOrder(7), DisplayName("Lower limit")]
            public double MetricMinimum
            {
                get => AcceptanceMetricMinimum;
                set => AcceptanceMetricMinimum = value;
            }

            [Category("Acceptance"), PropertyOrder(8), DisplayName("Use upper limit")]
            public bool EnableMetricMaximum
            {
                get => UseAcceptanceMetricMaximum;
                set => UseAcceptanceMetricMaximum = value;
            }

            [Category("Acceptance"), PropertyOrder(9), DisplayName("Upper limit")]
            public double MetricMaximum
            {
                get => AcceptanceMetricMaximum;
                set => AcceptanceMetricMaximum = value;
            }

            [Category("Geometry Gates")]
            [DisplayName("Maximum parallel delta (deg)")]
            [PropertyOrder(0)]
            public double MaximumParallelAngleDeltaDeg { get; set; } = 2D;

            [Category("Geometry Gates")]
            [DisplayName("Maximum extension A (px)")]
            [PropertyOrder(1)]
            public double MaximumExtensionAPx { get; set; } = 100D;

            [Category("Geometry Gates")]
            [DisplayName("Maximum extension B (px)")]
            [PropertyOrder(2)]
            public double MaximumExtensionBPx { get; set; } = 100D;

            [Category("Geometry Gates")]
            [DisplayName("Require result in image")]
            [PropertyOrder(3)]
            public bool RequireResultInImage { get; set; } = true;

            [Category("Geometry Gates")]
            [DisplayName("Use result ROI")]
            [PropertyOrder(4)]
            public bool UseResultRoi { get; set; }

            [Category("Geometry Gates")]
            [DisplayName("Result ROI")]
            [PropertyOrder(5)]
            public string ResultRoi { get; set; }

            public string GetValidationProblem()
            {
                if (UseAcceptance)
                {
                    var conditions = ToStep(InputLayer, OutputLayer);
                    conditions.UseAcceptance = true;
                    string issue = VisionPipelineAcceptanceComparison.GetSettingsError(conditions);
                    if (issue != null) { return issue; }
                }
                if (MeasurementMode == GeometryMeasurementMode.ScalarCalculation || VisionPipelineResultSeries.IsMode(MeasurementMode))
                {
                    return Context.GetGeometryDraftSourceProblem(ToStep(InputLayer, OutputLayer));
                }
                if (UsesPointCollection)
                {
                    VisionPipelineStep step = ToStep(InputLayer, OutputLayer);
                    string settingsError = MeasurementMode switch
                    {
                        GeometryMeasurementMode.FeatureRow => VisionPipelineFeatureRowService.GetSettingsError(step),
                        GeometryMeasurementMode.FeatureLayout => VisionPipelineFeatureLayoutService.GetSettingsError(step),
                        GeometryMeasurementMode.FitEllipse => VisionPipelineEllipseMeasureService.GetSettingsError(step),
                        _ => null
                    };
                    return settingsError ?? Context.GetPointCollectionSourceProblem(step);
                }
                if (VisionPipelinePairedProfile.IsMode(MeasurementMode))
                {
                    VisionPipelineStep step = ToStep(InputLayer, OutputLayer);
                    return VisionPipelinePairedProfile.GetSettingsError(step)
                        ?? Context.GetGeometryDraftSourceProblem(InputLayer, MeasurementMode, PipelineStepName, SourceA, SourceB);
                }

                string roi = ResultRoi?.Trim() ?? string.Empty;
                bool roiChanged = roi != originalEditorParameters["CvROI"]
                    || UseResultRoi && !GetBool(BaselineParameters, "USE_ROI", false);
                if ((IsDraft || roiChanged) && (UseResultRoi || roi.Length != 0)
                    && (!VisionPipelineValidator.TryParseRoi(roi, out int x, out int y, out int width, out int height)
                        || (UseResultRoi && (x < 0 || y < 0 || width <= 0 || height <= 0))))
                {
                    return OpenVisionLanguageService.T("PropertyGrid.ColorStatistics.InvalidRoi");
                }
                if (MeasurementMode == GeometryMeasurementMode.PointArcProjection
                    && !VisionPipelineGeometryMeasureService.TryGetArcAngles(CaptureArcParameters(), out _, out _, out string error))
                {
                    return error;
                }
                return IsDraft ? Context.GetGeometryDraftSourceProblem(InputLayer, MeasurementMode, PipelineStepName, SourceA, SourceB) : null;
            }

            public VisionPipelineStep ToStep(string inputLayer, string outputLayer)
            {
                VisionPipelineStep mapped = VisionPipelineStepEditService.CopyStep(original);
                if (!string.Equals(PipelineStepName, originalEditorName, StringComparison.Ordinal)
                    && !string.IsNullOrWhiteSpace(PipelineStepName))
                {
                    mapped.Name = PipelineStepName;
                }
                string originalInput = string.IsNullOrWhiteSpace(original.InputLayer) ? "Main" : original.InputLayer;
                string originalOutput = string.IsNullOrWhiteSpace(original.OutputLayer) ? "Pipeline_Output" : original.OutputLayer;
                if (!string.Equals(inputLayer, originalInput, StringComparison.Ordinal)) { mapped.InputLayer = inputLayer; }
                if (!string.Equals(outputLayer, originalOutput, StringComparison.Ordinal)) { mapped.OutputLayer = outputLayer; }
                foreach (KeyValuePair<string, string> parameter in CaptureEditorParameters())
                {
                    string key = mapped.Parameters.Keys.FirstOrDefault(item =>
                        string.Equals(item, parameter.Key, StringComparison.OrdinalIgnoreCase)) ?? parameter.Key;
                    GeometryMeasurementMode? settingsMode = GetSettingsMode(parameter.Key, MeasurementMode);
                    if (settingsMode.HasValue)
                    {
                        if (settingsMode.Value == MeasurementMode)
                        {
                            if (parameter.Value.Length == 0) { mapped.Parameters.Remove(key); }
                            else if (parameter.Value != originalEditorParameters[parameter.Key]) { mapped.Parameters[key] = parameter.Value; }
                        }
                        else if (settingsMode.Value != GeometryMeasurementMode.FeatureRow || HasDedicatedSourceRows(MeasurementMode))
                        {
                            mapped.Parameters.Remove(key);
                        }
                        continue;
                    }
                    if (UsesPointCollection || MeasurementMode is GeometryMeasurementMode.ResultFilter
                        or GeometryMeasurementMode.ResultSort or GeometryMeasurementMode.ResultStatistics)
                    {
                        if (parameter.Key is VisionPipelineGeometryMeasureService.SourceStepBParameter
                            or VisionPipelineGeometryMeasureService.SourceFeatureBParameter)
                        {
                            if (!VisionPipelineFeatureRowService.IsFeatureRow(original)
                                || VisionPipelineGeometryMeasureService.IsFit(MeasurementMode)
                                || HasDedicatedSourceRows(MeasurementMode)) { mapped.Parameters.Remove(key); }
                            continue;
                        }
                        if (parameter.Key is not (VisionPipelineGeometryMeasureService.ModeParameter
                                or VisionPipelineGeometryMeasureService.SourceStepAParameter
                                or VisionPipelineGeometryMeasureService.SourceFeatureAParameter))
                        {
                            if (HasDedicatedSourceRows(MeasurementMode)) { mapped.Parameters.Remove(key); }
                            continue;
                        }
                    }
                    else if ((VisionPipelinePairedProfile.IsMode(MeasurementMode)
                        || MeasurementMode is GeometryMeasurementMode.ScalarCalculation or GeometryMeasurementMode.ResultSet) && parameter.Key is not (
                        VisionPipelineGeometryMeasureService.ModeParameter or VisionPipelineGeometryMeasureService.SourceStepAParameter
                        or VisionPipelineGeometryMeasureService.SourceStepBParameter or VisionPipelineGeometryMeasureService.SourceFeatureAParameter
                        or VisionPipelineGeometryMeasureService.SourceFeatureBParameter))
                    {
                        mapped.Parameters.Remove(key);
                        continue;
                    }

                    if ((parameter.Key is VisionPipelineGeometryMeasureService.ArcStartDegreesParameter
                        or VisionPipelineGeometryMeasureService.ArcSweepDegreesParameter)
                        && MeasurementMode != GeometryMeasurementMode.PointArcProjection)
                    {
                        if (arcWasSelected) { mapped.Parameters.Remove(key); }
                        continue;
                    }

                    if (parameter.Value == originalEditorParameters[parameter.Key]) { continue; }
                    if (parameter.Value.Length == 0 && parameter.Key == "CvROI") { mapped.Parameters.Remove(key); }
                    else { mapped.Parameters[key] = parameter.Value; }
                }

                return mapped;
            }

            private Dictionary<string, string> CaptureEditorParameters()
            {
                SplitGeometryReference(SourceA, out string stepA, out string featureA);
                SplitGeometryReference(SourceB, out string stepB, out string featureB);
                var parameters = CaptureArcParameters();
                AddParameter(parameters, VisionPipelineGeometryMeasureService.ModeParameter, MeasurementMode);
                AddParameter(parameters, VisionPipelineGeometryMeasureService.SourceStepAParameter, stepA);
                AddParameter(parameters, VisionPipelineGeometryMeasureService.SourceFeatureAParameter, featureA);
                AddParameter(parameters, VisionPipelineGeometryMeasureService.SourceStepBParameter, stepB);
                AddParameter(parameters, VisionPipelineGeometryMeasureService.SourceFeatureBParameter, featureB);
                AddParameter(parameters, VisionPipelineGeometryMeasureService.MaximumParallelAngleDeltaParameter, MaximumParallelAngleDeltaDeg);
                AddParameter(parameters, VisionPipelineGeometryMeasureService.MaximumExtensionAParameter, MaximumExtensionAPx);
                AddParameter(parameters, VisionPipelineGeometryMeasureService.MaximumExtensionBParameter, MaximumExtensionBPx);
                AddParameter(parameters, VisionPipelineGeometryMeasureService.RequireResultInImageParameter, RequireResultInImage);
                AddParameter(parameters, "USE_ROI", UseResultRoi);
                AddParameter(parameters, "CvROI", ResultRoi?.Trim());
                AddParameter(parameters, VisionPipelineFeatureRowService.OriginParameter, RowOrigin?.Trim());
                AddParameter(parameters, VisionPipelineFeatureRowService.AxisDirectionParameter, RowAxisDirection?.Trim());
                AddParameter(parameters, VisionPipelineFeatureRowService.HalfWidthParameter, RowHalfWidthPx?.Trim());
                AddParameter(parameters, VisionPipelineFeatureRowService.SitesParameter, RowSitesPx?.Trim());
                AddParameter(parameters, VisionPipelineFeatureRowService.ToleranceParameter, RowTolerancePx?.Trim());
                AddParameter(parameters, nameof(LayoutPoseStep), LayoutPoseStep?.Trim());
                AddParameter(parameters, nameof(LayoutReferencePose), LayoutReferencePose?.Trim());
                AddParameter(parameters, nameof(ContourTargetA), ContourTargetA?.Trim());
                AddParameter(parameters, nameof(ContourTargetB), ContourTargetB?.Trim());
                AddParameter(parameters, nameof(FilterMinimum), FilterMinimum?.Trim());
                AddParameter(parameters, nameof(FilterMaximum), FilterMaximum?.Trim());
                AddParameter(parameters, nameof(SortDirection), SortDirection?.Trim());
                AddParameter(parameters, nameof(FirstRank), FirstRank?.Trim());
                AddParameter(parameters, nameof(TakeCount), TakeCount?.Trim());
                AddParameter(parameters, nameof(SetOperation), SetOperation?.Trim());
                AddParameter(parameters, nameof(SetTolerancePx), SetTolerancePx?.Trim());
                AddParameter(parameters, nameof(Calculation), Calculation?.Trim());
                AddParameter(parameters, nameof(LocationA), LocationA?.Trim());
                AddParameter(parameters, nameof(LocationB), LocationB?.Trim());
                AddParameter(parameters, nameof(RequiredCount), RequiredCount?.Trim());
                AddParameter(parameters, nameof(RequiredLocations), RequiredLocations?.Trim());
                AddParameter(parameters, nameof(LayoutSitesPx), LayoutSitesPx?.Trim());
                AddParameter(parameters, nameof(LayoutTolerancePx), LayoutTolerancePx?.Trim());
                AddParameter(parameters, nameof(EllipseMinimumCoverageDeg), EllipseMinimumCoverageDeg?.Trim());
                AddParameter(parameters, nameof(EllipseMaximumRmsPx), EllipseMaximumRmsPx?.Trim());
                AddParameter(parameters, nameof(EllipseMinimumAxisGap), EllipseMinimumAxisGap?.Trim());
                AddParameter(parameters, nameof(DeviationSpacingPx), DeviationSpacingPx?.Trim());
                AddParameter(parameters, nameof(DeviationReachPx), DeviationReachPx?.Trim());
                AddParameter(parameters, nameof(DeviationDepthPx), DeviationDepthPx?.Trim());
                return parameters;
            }

            private Dictionary<string, string> CaptureArcParameters()
            {
                var parameters = new Dictionary<string, string>();
                AddParameter(parameters, VisionPipelineGeometryMeasureService.ArcStartDegreesParameter, ArcStartDegrees);
                AddParameter(parameters, VisionPipelineGeometryMeasureService.ArcSweepDegreesParameter, ArcSweepDegrees);
                return parameters;
            }
        }

        [CategoryOrder("Step", -1)]
        [CategoryOrder("Datum Sources", 0)]
        [CategoryOrder("Fixture Reference", 1)]
        [CategoryOrder("Datum Gates", 2)]
        [CategoryOrder("Acceptance", 20)]
        private sealed class LineFixtureProperty : GeometryPropertyBase, IVisionPipelineEditValidation
        {
            private readonly VisionPipelineStep original;
            private readonly string originalEditorName;
            private readonly Dictionary<string, string> originalEditorParameters;

            public LineFixtureProperty(
                VisionPipelineStep step,
                string name,
                VisionPipelinePropertyContext context)
                : base(step, name)
            {
                original = VisionPipelineStepEditService.CopyStep(step);
                originalEditorName = name;
                Context = context ?? VisionPipelinePropertyContext.Empty;
                OutputLayer = string.IsNullOrWhiteSpace(step?.OutputLayer)
                    ? "LineFixture_Output"
                    : step.OutputLayer;
                SourceA = JoinGeometryReference(
                    GetString(step?.Parameters, VisionPipelineLineFixtureService.SourceStepAParameter, string.Empty),
                    GetString(step?.Parameters, VisionPipelineLineFixtureService.SourceFeatureAParameter, string.Empty));
                SourceB = JoinGeometryReference(
                    GetString(step?.Parameters, VisionPipelineLineFixtureService.SourceStepBParameter, string.Empty),
                    GetString(step?.Parameters, VisionPipelineLineFixtureService.SourceFeatureBParameter, string.Empty));
                FrameName = GetString(
                    step?.Parameters,
                    VisionPipelineFixtureFrameService.FrameNameParameter,
                    "DatumFrame");
                ReferenceX = GetDouble(
                    step?.Parameters,
                    VisionPipelineFixtureFrameService.ReferenceXParameter,
                    0D);
                ReferenceY = GetDouble(
                    step?.Parameters,
                    VisionPipelineFixtureFrameService.ReferenceYParameter,
                    0D);
                ReferenceAngleDeg = GetDouble(
                    step?.Parameters,
                    VisionPipelineFixtureFrameService.ReferenceAngleParameter,
                    0D);
                ReferenceImageWidth = GetInt(
                    step?.Parameters,
                    VisionPipelineFixtureFrameService.ReferenceImageWidthParameter,
                    0);
                ReferenceImageHeight = GetInt(
                    step?.Parameters,
                    VisionPipelineFixtureFrameService.ReferenceImageHeightParameter,
                    0);
                MaximumAngleDeltaDeg = GetDouble(
                    step?.Parameters,
                    VisionPipelineFixtureFrameService.MaximumAngleDeltaParameter,
                    10D);
                MinimumSupportA = GetInt(
                    step?.Parameters,
                    VisionPipelineLineFixtureService.MinimumSupportAParameter,
                    3);
                MinimumSupportB = GetInt(
                    step?.Parameters,
                    VisionPipelineLineFixtureService.MinimumSupportBParameter,
                    3);
                MaximumFitResidualAPx = GetDouble(
                    step?.Parameters,
                    VisionPipelineLineFixtureService.MaximumFitResidualAParameter,
                    2D);
                MaximumFitResidualBPx = GetDouble(
                    step?.Parameters,
                    VisionPipelineLineFixtureService.MaximumFitResidualBParameter,
                    2D);
                MinimumIncludedAngleDeg = GetDouble(
                    step?.Parameters,
                    VisionPipelineLineFixtureService.MinimumIncludedAngleParameter,
                    60D);
                MaximumIncludedAngleDeg = GetDouble(
                    step?.Parameters,
                    VisionPipelineLineFixtureService.MaximumIncludedAngleParameter,
                    90D);
                MaximumExtensionAPx = GetDouble(
                    step?.Parameters,
                    VisionPipelineLineFixtureService.MaximumExtensionAParameter,
                    100D);
                MaximumExtensionBPx = GetDouble(
                    step?.Parameters,
                    VisionPipelineLineFixtureService.MaximumExtensionBParameter,
                    100D);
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
                if (!BaselineParameters.ContainsKey(VisionPipelineFixtureFrameService.FrameNameParameter)) { FrameName = string.Empty; }
                if (!BaselineParameters.ContainsKey(VisionPipelineFixtureFrameService.ReferenceXParameter)) { ReferenceX = null; }
                if (!BaselineParameters.ContainsKey(VisionPipelineFixtureFrameService.ReferenceYParameter)) { ReferenceY = null; }
                if (!BaselineParameters.ContainsKey(VisionPipelineFixtureFrameService.ReferenceAngleParameter)) { ReferenceAngleDeg = null; }
                if (!BaselineParameters.ContainsKey(VisionPipelineFixtureFrameService.ReferenceImageWidthParameter)) { ReferenceImageWidth = null; }
                if (!BaselineParameters.ContainsKey(VisionPipelineFixtureFrameService.ReferenceImageHeightParameter)) { ReferenceImageHeight = null; }
            }

            [Category("Datum Sources")]
            [DisplayName("Datum A segment")]
            [Description("Choose the segment for the X axis from a line fit, line gauge, or straight caliper.")]
            [TypeConverter(typeof(LineFixtureFeatureConverter))]
            [PropertyOrder(0)]
            public string SourceA { get; set; } = string.Empty;

            [Category("Datum Sources")]
            [DisplayName("Datum B segment")]
            [Description("Choose a second segment to locate the origin. It must differ from segment A.")]
            [TypeConverter(typeof(LineFixtureFeatureConverter))]
            [PropertyOrder(1)]
            public string SourceB { get; set; } = string.Empty;

            [Category("Fixture Reference")]
            [DisplayName("Frame name")]
            [PropertyOrder(0)]
            public string FrameName { get; set; } = "DatumFrame";

            [Category("Fixture Reference")]
            [DisplayName("Reference origin X")]
            [PropertyOrder(1)]
            public double? ReferenceX { get; set; }

            [Category("Fixture Reference")]
            [DisplayName("Reference origin Y")]
            [PropertyOrder(2)]
            public double? ReferenceY { get; set; }

            [Category("Fixture Reference")]
            [DisplayName("Reference X-axis angle (deg)")]
            [PropertyOrder(3)]
            public double? ReferenceAngleDeg { get; set; }

            [Category("Fixture Reference")]
            [DisplayName("Reference image width")]
            [PropertyOrder(4)]
            public int? ReferenceImageWidth { get; set; }

            [Category("Fixture Reference")]
            [DisplayName("Reference image height")]
            [PropertyOrder(5)]
            public int? ReferenceImageHeight { get; set; }

            [Category("Fixture Reference")]
            [DisplayName("Maximum angle delta (deg)")]
            [PropertyOrder(6)]
            public double MaximumAngleDeltaDeg { get; set; } = 10D;

            [Category("Datum Gates")]
            [DisplayName("Minimum support A")]
            [PropertyOrder(0)]
            public int MinimumSupportA { get; set; } = 3;

            [Category("Datum Gates")]
            [DisplayName("Minimum support B")]
            [PropertyOrder(1)]
            public int MinimumSupportB { get; set; } = 3;

            [Category("Datum Gates")]
            [DisplayName("Maximum residual A (px)")]
            [PropertyOrder(2)]
            public double MaximumFitResidualAPx { get; set; } = 2D;

            [Category("Datum Gates")]
            [DisplayName("Maximum residual B (px)")]
            [PropertyOrder(3)]
            public double MaximumFitResidualBPx { get; set; } = 2D;

            [Category("Datum Gates")]
            [DisplayName("Minimum included angle (deg)")]
            [PropertyOrder(4)]
            public double MinimumIncludedAngleDeg { get; set; } = 60D;

            [Category("Datum Gates")]
            [DisplayName("Maximum included angle (deg)")]
            [PropertyOrder(5)]
            public double MaximumIncludedAngleDeg { get; set; } = 90D;

            [Category("Datum Gates")]
            [DisplayName("Maximum extension A (px)")]
            [PropertyOrder(6)]
            public double MaximumExtensionAPx { get; set; } = 100D;

            [Category("Datum Gates")]
            [DisplayName("Maximum extension B (px)")]
            [PropertyOrder(7)]
            public double MaximumExtensionBPx { get; set; } = 100D;

            public string GetValidationProblem()
            {
                if (!IsDraft) { return null; }
                string problem = Context.GetGeometryDraftSourceProblem(InputLayer, GeometryMeasurementMode.LineLineIntersection,
                    PipelineStepName, SourceA, SourceB, lineFixture: true) ?? Context.GetLineFixtureDraftFrameProblem(FrameName);
                if (problem != null) { return problem; }
                if (!IsFiniteReference(ReferenceX) || !IsFiniteReference(ReferenceY) || !IsFiniteReference(ReferenceAngleDeg))
                {
                    return OpenVisionLanguageService.T("Workbench.LineFixture.DraftReferenceRequired");
                }
                if (ReferenceImageWidth is < 0 || ReferenceImageHeight is < 0
                    || (ReferenceImageWidth is > 0) != (ReferenceImageHeight is > 0))
                {
                    return OpenVisionLanguageService.T("Workbench.LineFixture.DraftImageSize");
                }
                if (!IsNonnegative(MaximumAngleDeltaDeg)) { return OpenVisionLanguageService.T("Workbench.LineFixture.DraftAngleDelta"); }
                if (MinimumSupportA < 1 || MinimumSupportB < 1 || !IsNonnegative(MaximumFitResidualAPx) || !IsNonnegative(MaximumFitResidualBPx)
                    || !IsNonnegative(MaximumExtensionAPx) || !IsNonnegative(MaximumExtensionBPx)
                    || !double.IsFinite(MinimumIncludedAngleDeg) || !double.IsFinite(MaximumIncludedAngleDeg)
                    || MinimumIncludedAngleDeg <= 0 || MaximumIncludedAngleDeg < MinimumIncludedAngleDeg || MaximumIncludedAngleDeg > 90)
                {
                    return OpenVisionLanguageService.T("Workbench.LineFixture.DraftGates");
                }
                return null;
            }

            private static bool IsFiniteReference(double? value) => value is double number && double.IsFinite(number);

            private static bool IsNonnegative(double value) => double.IsFinite(value) && value >= 0;

            public VisionPipelineStep ToStep(string inputLayer, string outputLayer)
            {
                VisionPipelineStep mapped = VisionPipelineStepEditService.CopyStep(original);
                if (!string.Equals(PipelineStepName, originalEditorName, StringComparison.Ordinal)
                    && !string.IsNullOrWhiteSpace(PipelineStepName))
                {
                    mapped.Name = PipelineStepName;
                }
                string originalInput = string.IsNullOrWhiteSpace(original.InputLayer) ? "Main" : original.InputLayer;
                string originalOutput = string.IsNullOrWhiteSpace(original.OutputLayer) ? "Pipeline_Output" : original.OutputLayer;
                if (!string.Equals(inputLayer, originalInput, StringComparison.Ordinal)) { mapped.InputLayer = inputLayer; }
                if (!string.Equals(outputLayer, originalOutput, StringComparison.Ordinal)) { mapped.OutputLayer = outputLayer; }
                foreach (KeyValuePair<string, string> parameter in CaptureEditorParameters())
                {
                    if (!IsDraft && parameter.Value == originalEditorParameters[parameter.Key]) { continue; }
                    string key = mapped.Parameters.Keys.FirstOrDefault(item =>
                        string.Equals(item, parameter.Key, StringComparison.OrdinalIgnoreCase)) ?? parameter.Key;
                    mapped.Parameters[key] = parameter.Value;
                }
                return mapped;
            }

            private Dictionary<string, string> CaptureEditorParameters()
            {
                SplitGeometryReference(SourceA, out string stepA, out string featureA);
                SplitGeometryReference(SourceB, out string stepB, out string featureB);
                var parameters = new Dictionary<string, string>();
                AddParameter(parameters, VisionPipelineLineFixtureService.SourceStepAParameter, stepA);
                AddParameter(parameters, VisionPipelineLineFixtureService.SourceFeatureAParameter, featureA);
                AddParameter(parameters, VisionPipelineLineFixtureService.SourceStepBParameter, stepB);
                AddParameter(parameters, VisionPipelineLineFixtureService.SourceFeatureBParameter, featureB);
                AddParameter(parameters, VisionPipelineLineFixtureService.MinimumSupportAParameter, MinimumSupportA);
                AddParameter(parameters, VisionPipelineLineFixtureService.MinimumSupportBParameter, MinimumSupportB);
                AddParameter(parameters, VisionPipelineLineFixtureService.MaximumFitResidualAParameter, MaximumFitResidualAPx);
                AddParameter(parameters, VisionPipelineLineFixtureService.MaximumFitResidualBParameter, MaximumFitResidualBPx);
                AddParameter(parameters, VisionPipelineLineFixtureService.MinimumIncludedAngleParameter, MinimumIncludedAngleDeg);
                AddParameter(parameters, VisionPipelineLineFixtureService.MaximumIncludedAngleParameter, MaximumIncludedAngleDeg);
                AddParameter(parameters, VisionPipelineLineFixtureService.MaximumExtensionAParameter, MaximumExtensionAPx);
                AddParameter(parameters, VisionPipelineLineFixtureService.MaximumExtensionBParameter, MaximumExtensionBPx);
                AddParameter(parameters, VisionPipelineFixtureFrameService.PublishParameter, true);
                AddParameter(parameters, VisionPipelineFixtureFrameService.FrameNameParameter, FrameName?.Trim());
                AddParameter(parameters, VisionPipelineFixtureFrameService.ReferenceXParameter, ReferenceX);
                AddParameter(parameters, VisionPipelineFixtureFrameService.ReferenceYParameter, ReferenceY);
                AddParameter(parameters, VisionPipelineFixtureFrameService.ReferenceAngleParameter, ReferenceAngleDeg);
                AddParameter(parameters, VisionPipelineFixtureFrameService.ReferenceScaleParameter, 1D);
                AddParameter(parameters, VisionPipelineFixtureFrameService.MaximumAngleDeltaParameter, MaximumAngleDeltaDeg);
                AddParameter(parameters, VisionPipelineFixtureFrameService.MinimumScaleRatioParameter, 1D);
                AddParameter(parameters, VisionPipelineFixtureFrameService.MaximumScaleRatioParameter, 1D);
                if (!IsDraft || (ReferenceImageWidth is > 0 && ReferenceImageHeight is > 0))
                {
                    AddParameter(parameters, VisionPipelineFixtureFrameService.ReferenceImageWidthParameter, ReferenceImageWidth.GetValueOrDefault());
                    AddParameter(parameters, VisionPipelineFixtureFrameService.ReferenceImageHeightParameter, ReferenceImageHeight.GetValueOrDefault());
                }
                AddParameter(parameters, VisionPipelineNormalizer.AllowBranchInputParameter, true);
                return parameters;
            }
        }

        [CategoryOrder("Step", -1)]
        [CategoryOrder("Annular Sector", 0)]
        [CategoryOrder("Edge Fit", 1)]
        [CategoryOrder("Acceptance", 20)]
        private sealed class CircleGaugeProperty : GeometryPropertyBase, IVisionPipelineEditValidation
        {
            private readonly Dictionary<string, string> originalEditorParameters;

            internal Func<string, DrawingSize?> GetDraftInputSize { get; set; }

            public CircleGaugeProperty(VisionPipelineStep step, string name)
                : base(step, name)
            {
                OutputLayer = string.IsNullOrWhiteSpace(step?.OutputLayer)
                    ? "CircleGauge_Output"
                    : step.OutputLayer;
                UseRoi = GetBool(step?.Parameters, "USE_ROI", true);
                Roi = BaselineParameters.GetValueOrDefault("CvROI", string.Empty);
                CenterX = ReadCenter("CENTER_X");
                CenterY = ReadCenter("CENTER_Y");
                MinimumRadius = GetDouble(step?.Parameters, "RADIUS_MIN", 20D);
                MaximumRadius = GetDouble(step?.Parameters, "RADIUS_MAX", 60D);
                StartAngleDeg = GetDouble(step?.Parameters, "START_ANGLE_DEG", 0D);
                SweepAngleDeg = GetDouble(step?.Parameters, "SWEEP_ANGLE_DEG", 360D);
                ScanCount = GetInt(step?.Parameters, "SCAN_COUNT", 180);
                EdgePolarity = GetEnum(
                    step?.Parameters,
                    "EDGE_POLARITY",
                    CircleGaugeEdgePolarity.Either);
                MinimumContrast = GetDouble(step?.Parameters, "MIN_CONTRAST", 12D);
                MinimumSupportRatio = GetDouble(
                    step?.Parameters,
                    "MIN_SUPPORT_RATIO",
                    0.6D);
                MaximumFitResidualPx = GetDouble(
                    step?.Parameters,
                    "MAX_FIT_RESIDUAL_PX",
                    2D);
                originalEditorParameters = CaptureEditorParameters();
            }

            private double? ReadCenter(string key)
            {
                double value = GetDouble(BaselineParameters, key, double.NaN);
                return double.IsNaN(value) ? null : value;
            }

            [Category("Annular Sector")]
            [DisplayName("Use ROI")]
            [PropertyOrder(0)]
            public bool UseRoi { get; set; }

            [Category("Annular Sector")]
            [DisplayName("ROI")]
            [PropertyOrder(1)]
            public string Roi { get; set; }

            [Category("Annular Sector")]
            [DisplayName("Center X")]
            [PropertyOrder(2)]
            public double? CenterX { get; set; }

            [Category("Annular Sector")]
            [DisplayName("Center Y")]
            [PropertyOrder(3)]
            public double? CenterY { get; set; }

            [Category("Annular Sector")]
            [DisplayName("Minimum radius (px)")]
            [PropertyOrder(4)]
            public double MinimumRadius { get; set; }

            [Category("Annular Sector")]
            [DisplayName("Maximum radius (px)")]
            [PropertyOrder(5)]
            public double MaximumRadius { get; set; }

            [Category("Annular Sector")]
            [DisplayName("Start angle (deg)")]
            [PropertyOrder(6)]
            public double StartAngleDeg { get; set; }

            [Category("Annular Sector")]
            [DisplayName("Sweep angle (deg)")]
            [PropertyOrder(7)]
            public double SweepAngleDeg { get; set; }

            [Category("Annular Sector")]
            [DisplayName("Radial scan count")]
            [PropertyOrder(8)]
            public int ScanCount { get; set; }

            [Category("Edge Fit")]
            [DisplayName("Edge polarity")]
            [PropertyOrder(0)]
            public CircleGaugeEdgePolarity EdgePolarity { get; set; }

            [Category("Edge Fit")]
            [DisplayName("Minimum contrast")]
            [PropertyOrder(1)]
            public double MinimumContrast { get; set; }

            [Category("Edge Fit")]
            [DisplayName("Minimum support ratio")]
            [PropertyOrder(2)]
            public double MinimumSupportRatio { get; set; }

            [Category("Edge Fit")]
            [DisplayName("Maximum fit residual (px)")]
            [PropertyOrder(3)]
            public double MaximumFitResidualPx { get; set; }

            public string GetValidationProblem()
            {
                bool isDraft = GetDraftInputSize != null;
                if (!isDraft && (Roi?.Trim() ?? string.Empty) == originalEditorParameters["CvROI"]) { return null; }
                if (isDraft && !UseRoi) { return OpenVisionLanguageService.T("Workbench.Validate.Detail.18CircleRoi"); }
                if (!VisionPipelineValidator.TryParseRoi(Roi, out int x, out int y, out int width, out int height)
                    || x < 0 || y < 0 || width <= 0 || height <= 0)
                {
                    return OpenVisionLanguageService.T("PropertyGrid.ColorStatistics.InvalidRoi");
                }
                if (!isDraft) { return null; }

                long right = (long)x + width;
                long bottom = (long)y + height;
                if (right > int.MaxValue || bottom > int.MaxValue
                    || (GetDraftInputSize(InputLayer) is DrawingSize size && (right > size.Width || bottom > size.Height)))
                {
                    return OpenVisionLanguageService.T("Workbench.CircleGauge.RoiOutsideImage");
                }
                if (CenterX is not double centerX || CenterY is not double centerY || !double.IsFinite(centerX) || !double.IsFinite(centerY))
                {
                    return OpenVisionLanguageService.T("Workbench.CircleGauge.CenterRequired");
                }
                double roundedX = Math.Round(centerX);
                double roundedY = Math.Round(centerY);
                if (roundedX < x || roundedY < y || roundedX >= right || roundedY >= bottom)
                {
                    return OpenVisionLanguageService.T("Workbench.CircleGauge.CenterOutsideRoi");
                }
                if (!double.IsFinite(MinimumRadius) || !double.IsFinite(MaximumRadius) || MinimumRadius <= 0 || MaximumRadius <= MinimumRadius)
                {
                    return OpenVisionLanguageService.T("Workbench.CircleGauge.Radii");
                }
                if (!double.IsFinite(StartAngleDeg)) { return OpenVisionLanguageService.T("Workbench.CircleGauge.StartAngle"); }
                if (!double.IsFinite(SweepAngleDeg) || SweepAngleDeg <= 0 || SweepAngleDeg > 360)
                {
                    return OpenVisionLanguageService.T("Workbench.CircleGauge.Sweep");
                }
                if (ScanCount < 3) { return OpenVisionLanguageService.T("Workbench.CircleGauge.ScanCount"); }
                if (!double.IsFinite(MinimumSupportRatio) || MinimumSupportRatio <= 0 || MinimumSupportRatio > 1)
                {
                    return OpenVisionLanguageService.T("Workbench.CircleGauge.SupportRatio");
                }
                if (!double.IsFinite(MinimumContrast) || !double.IsFinite(MaximumFitResidualPx))
                {
                    return OpenVisionLanguageService.T("Workbench.CircleGauge.ContrastResidual");
                }

                VisionPipelineStep step = ToStep(InputLayer, OutputLayer);
                var pipeline = new VisionPipeline { Name = "CircleGauge", Steps = { step } };
                string error = VisionPipelineStepEditService.Validate(pipeline, new[] { step.InputLayer }).Errors.FirstOrDefault();
                return error == null ? null : OpenVisionPipelineReviewResultPresenter.FormatWorkbenchValidation(error, step, 0);
            }

            public VisionPipelineStep ToStep(string inputLayer, string outputLayer)
            {
                VisionPipelineStep mapped = CreateStep("CircleGauge", inputLayer, outputLayer);
                foreach (KeyValuePair<string, string> parameter in CaptureEditorParameters())
                {
                    if (GetDraftInputSize == null && parameter.Value == originalEditorParameters[parameter.Key]) { continue; }
                    string key = mapped.Parameters.Keys.FirstOrDefault(item =>
                        string.Equals(item, parameter.Key, StringComparison.OrdinalIgnoreCase)) ?? parameter.Key;
                    if ((parameter.Key is "CENTER_X" or "CENTER_Y") && parameter.Value.Length == 0)
                    {
                        mapped.Parameters.Remove(key);
                    }
                    else
                    {
                        mapped.Parameters[key] = parameter.Value;
                    }
                }
                return mapped;
            }

            private Dictionary<string, string> CaptureEditorParameters()
            {
                var parameters = new Dictionary<string, string>();
                AddParameter(parameters, "USE_ROI", UseRoi);
                AddParameter(parameters, "CvROI", Roi?.Trim());
                AddParameter(parameters, "CENTER_X", CenterX);
                AddParameter(parameters, "CENTER_Y", CenterY);
                AddParameter(parameters, "RADIUS_MIN", MinimumRadius);
                AddParameter(parameters, "RADIUS_MAX", MaximumRadius);
                AddParameter(parameters, "START_ANGLE_DEG", StartAngleDeg);
                AddParameter(parameters, "SWEEP_ANGLE_DEG", SweepAngleDeg);
                AddParameter(parameters, "SCAN_COUNT", ScanCount);
                AddParameter(parameters, "EDGE_POLARITY", EdgePolarity);
                AddParameter(parameters, "MIN_CONTRAST", MinimumContrast);
                AddParameter(parameters, "MIN_SUPPORT_RATIO", MinimumSupportRatio);
                AddParameter(parameters, "MAX_FIT_RESIDUAL_PX", MaximumFitResidualPx);
                return parameters;
            }
        }

        private static string JoinGeometryReference(string step, string feature)
        {
            return string.IsNullOrWhiteSpace(step)
                || string.IsNullOrWhiteSpace(feature)
                    ? string.Empty
                    : step.Trim() + "/" + feature.Trim();
        }

        private static void SplitGeometryReference(
            string reference,
            out string step,
            out string feature)
        {
            int slash = (reference ?? string.Empty).LastIndexOf('/');
            step = slash > 0
                ? reference.Substring(0, slash).Trim()
                : string.Empty;
            feature = slash > 0 && slash < reference.Length - 1
                ? reference.Substring(slash + 1).Trim()
                : string.Empty;
        }

        private static string FormatGeometryRect(Rect roi)
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "{0},{1},{2},{3}",
                roi.X,
                roi.Y,
                roi.Width,
                roi.Height);
        }
    }
}
