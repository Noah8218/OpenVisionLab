using OpenVisionLab.Core;
using OpenVisionLab.Vision2D;
using OpenVisionLab.Vision2D.Blob;
using OpenVisionLab.Vision2D.Property;
using OpenVisionLab.Vision2D.Result;
using OpenVisionLab.Vision2D.Tool;
using OpenCvSharp;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace OpenVisionLab
{
    internal static class VisionPipelineStepParameterSchema
    {
        internal const string BlobOutputAcceptedMaskParameter = "OutputAcceptedMask";
        internal const string ReferenceDifferenceOutputDifferenceParameter = "OutputDifference";
        internal const string PinArrayGapAxisParameter = "MeasurementAxis";
        internal const string PinArrayGapCountParameter = "ExpectedPinCount";
        internal const string PinArrayGapMaximumPitchParameter = "MaxAdjacentPitchPx";
        internal const string EdgeOverlapPrefix = nameof(EdgeBasedTemplateMatchingTool.MultiRoiInstanceOverlap) + ".";

        internal static readonly IReadOnlyList<string> EdgeOverlapParameters = Array.AsReadOnly(new[]
        {
            EdgeOverlapPrefix + nameof(EdgeInstanceOverlap.SupportRadiusPx),
            EdgeOverlapPrefix + nameof(EdgeInstanceOverlap.MinimumSharedFraction),
            EdgeOverlapPrefix + nameof(EdgeInstanceOverlap.MaximumAngleDifferenceDegrees),
            EdgeOverlapPrefix + nameof(EdgeInstanceOverlap.MinimumAlignedCosine),
            EdgeOverlapPrefix + nameof(EdgeInstanceOverlap.MinimumMagnitude)
        });

        private static readonly Dictionary<string, Type> BlobShapeParameters = new Dictionary<string, Type>(StringComparer.OrdinalIgnoreCase)
        {
            [nameof(BlobToolProperty.FillFractionGateEnabled)] = typeof(bool),
            [nameof(BlobToolProperty.MinimumFillFraction)] = typeof(double),
            [nameof(BlobToolProperty.MaximumFillFraction)] = typeof(double),
            [nameof(BlobToolProperty.EccentricityGateEnabled)] = typeof(bool),
            [nameof(BlobToolProperty.MinimumEccentricity)] = typeof(double),
            [nameof(BlobToolProperty.MaximumEccentricity)] = typeof(double)
        };

        private static readonly Dictionary<string, Type> ParameterTypes = new Dictionary<string, Type>(StringComparer.OrdinalIgnoreCase)
        {
            [BlobOutputAcceptedMaskParameter] = typeof(bool),
            [ReferenceDifferenceOutputDifferenceParameter] = typeof(bool),
            ["Mode"] = typeof(ThresholdToolMode),
            ["ThresholdType"] = typeof(ThresholdTypes),
            ["AdaptiveThresholdType"] = typeof(ThresholdTypes),
            ["THRESHOLD_TYPES"] = typeof(ThresholdTypes),
            ["ADAPTIVE_THRESHOLD_TYPES"] = typeof(ThresholdTypes),
            ["AdaptiveType"] = typeof(AdaptiveThresholdTypes),
            ["ADAPTIVE_THRESHOLD_ALGORITHM"] = typeof(AdaptiveThresholdTypes),
            ["Shape"] = typeof(MorphShapes),
            [VisionPipelineCaliperEdgePairTool.SectionCenterParameter] = typeof(Point2d),
            [VisionPipelineCaliperEdgePairTool.SectionDirectionParameter] = typeof(Point2d),
            [VisionPipelineCaliperEdgePairTool.MaximumParallelAngleParameter] = typeof(double),
            [VisionPipelineCaliperEdgePairTool.MaximumSupportDistanceParameter] = typeof(double),
            [VisionPipelineCaliperEdgePairTool.EquivalentIntersectionParameter] = typeof(double),
            ["Operator"] = typeof(MorphTypes),
            ["FilterType"] = typeof(FilterToolType),
            ["BorderType"] = typeof(BorderTypes),
            ["Interpolation"] = typeof(InterpolationFlags),
            ["EdgeType"] = typeof(EdgeDetectionToolType),
            ["DrawMode"] = typeof(ContourDrawMode),
            ["ApproximationModes"] = typeof(ContourApproximationModes),
            ["DetectMode"] = typeof(RetrievalModes),
            ["PRJ_PORALITY"] = typeof(FormulaUtil.PROJECTION_POLARITY),
            ["PRJ_POLARITY"] = typeof(FormulaUtil.PROJECTION_POLARITY),
            ["PRJ_DIR"] = typeof(FormulaUtil.PROJECTION_DIR),
            ["VER_PRJ_DIR"] = typeof(FormulaUtil.PROJECTION_DIR),
            ["LeftPRJ_PORALITY"] = typeof(FormulaUtil.PROJECTION_POLARITY),
            ["LeftPRJ_DIR"] = typeof(FormulaUtil.PROJECTION_DIR),
            ["LeftVER_PRJ_DIR"] = typeof(FormulaUtil.PROJECTION_DIR),
            ["RightPRJ_PORALITY"] = typeof(FormulaUtil.PROJECTION_POLARITY),
            ["RightPRJ_DIR"] = typeof(FormulaUtil.PROJECTION_DIR),
            ["RightVER_PRJ_DIR"] = typeof(FormulaUtil.PROJECTION_DIR),
            ["AVERAGE_FILTER_TYPE"] = typeof(LineGaugeProperty.AVERAGE_FILTER_TYPES),
            [nameof(LineGaugeToolProperty.UseSubpixelMeasurement)] = typeof(bool),
            [nameof(LineGaugeToolProperty.UseSubpixelPeakMeasurement)] = typeof(bool),
            [nameof(LineGaugeToolProperty.SubpixelProfileRadius)] = typeof(int),
            [nameof(EdgeBasedTemplateMatchingTool.UsePoseRefinement)] = typeof(bool),
            ["MATCH_MODE"] = typeof(TemplateMatchModes),
            ["CONTOUR_RETRIEVAL_MODE"] = typeof(RetrievalModes),
            ["CONTOUR_APPROXIMATION_MODE"] = typeof(ContourApproximationModes),
            ["MEAN_TYPES"] = typeof(MeanType),
            ["MeasurementMode"] = typeof(PinArrayGapMeasurementMode),
            ["EDGE_POLARITY"] = typeof(CircleGaugeEdgePolarity),
            [VisionPipelineOverlayMergeService.RenderPresetParameter] = typeof(VisionPipelineOverlayRenderPreset),
            [VisionPipelineOverlayMergeService.LabelModeParameter] = typeof(VisionPipelineOverlayLabelMode),
            [VisionPipelineFixtureFrameService.ApplyModeParameter] = typeof(VisionPipelineFixtureApplyMode)
        };

        private static readonly HashSet<string> IntegerParameters = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "MIN_AREA",
            "MAX_AREA",
            "MIN_WIDTH",
            "MAX_WIDTH",
            "MIN_HEIGHT",
            "MAX_HEIGHT",
            "DrawThickness",
            "POINT_RANGE",
            "LeftPOINT_RANGE",
            "RightPOINT_RANGE",
            "EXTEND_FIT_LINE_VALUE",
            "LeftEXTEND_FIT_LINE_VALUE",
            "RightEXTEND_FIT_LINE_VALUE",
            "NUM_MATCH",
            "FIND_ANGLE_MAX",
            "FIND_ANGLE_MIN",
            "COARSE_ANGLE_TOP_K",
            "CANNY_HIGH",
            "CANNY_LOW",
            "CANNY_APERTURE_SIZE",
            "SEARCH_STEP",
            "HYBRID_VERIFY_TOP_N",
            "MAX_TEMPLATE_POINTS",
            nameof(EdgeBasedTemplateMatchingTool.TeachingGridSize),
            nameof(EdgeBasedTemplateMatchingTool.MinimumOccupiedTeachingCells),
            nameof(EdgeBasedTemplateMatchingTool.TimeBudgetMilliseconds),
            "MEAN_MAX",
            "MEAN_MIN",
            "RangeMin",
            "RangeMax",
            "BlockSize",
            "Weight",
            "KernelWidth",
            "KernelHeight",
            "Iterations",
            "MedianKernelSize",
            "Diameter",
            "SigmaColor",
            "SigmaSpace",
            "CannyThresholdLow",
            "CannyThresholdHigh",
            "CannyApertureSize",
            "SobelDegreeX",
            "SobelDegreeY",
            "SobelKernelSize",
            "ScharrDegreeX",
            "ScharrDegreeY",
            "LaplacianKernelSize",
            "MaxPoints",
            VisionPipelineOverlayMergeService.LineWidthParameter,
            VisionPipelineOverlayMergeService.PointSizeParameter,
            VisionPipelineOverlayMergeService.LabelMarginParameter,
            "HueMin",
            "HueMax",
            "SaturationMin",
            "SaturationMax",
            "ValueMin",
            "ValueMax",
            VisionPipelineArithmeticStep.ParameterGray,
            VisionPipelineArithmeticStep.ParameterB,
            VisionPipelineArithmeticStep.ParameterG,
            VisionPipelineArithmeticStep.ParameterR,
            VisionPipelineArithmeticStep.ParameterOffsetX,
            VisionPipelineArithmeticStep.ParameterOffsetY,
            "DifferenceThreshold",
            "MinimumDefectArea",
            "MaximumDefectArea",
            "MorphologyKernel",
            "IgnoreBorder",
            "OrbFeatures",
            "MinimumInliers",
            "DarkThreshold",
            "ForegroundThreshold",
            "MinPinWidth",
            "MaxPinBreakWidth",
            "MinGapWidth",
            "MinComponentArea",
            "MinComponentHeight",
            "SCAN_COUNT",
            VisionPipelineFixtureFrameService.ReferenceImageWidthParameter,
            VisionPipelineFixtureFrameService.ReferenceImageHeightParameter,
            VisionPipelineLineFixtureService.MinimumSupportAParameter,
            VisionPipelineLineFixtureService.MinimumSupportBParameter,
            VisionPipelineMultiMatchMeanService.ReferenceImageWidthParameter,
            VisionPipelineMultiMatchMeanService.ReferenceImageHeightParameter,
            VisionPipelineMultiMatchMeanService.MinimumInstancesParameter,
            VisionPipelineMultiMatchMeanService.MaximumInstancesParameter,
            VisionPipelineMultiMatchMeanService.MinimumPassCountParameter,
            nameof(AffineTransformToolProperty.OutputWidth),
            nameof(AffineTransformToolProperty.OutputHeight)
        };

        private static readonly HashSet<string> DoubleParameters = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "PIXELPERMM",
            "THRESHOLD",
            "ADAPTIVE_THRESHOLD",
            "EPSILON",
            "CONTRAST",
            "THICKNESS",
            "SAMPLING_STEP",
            "MANUAL_ANGLE_VALUE",
            "LeftPIXELPERMM",
            "LeftCONTRAST",
            "LeftTHICKNESS",
            "LeftSAMPLING_STEP",
            "LeftMANUAL_ANGLE_VALUE",
            "RightPIXELPERMM",
            "RightCONTRAST",
            "RightTHICKNESS",
            "RightSAMPLING_STEP",
            "RightMANUAL_ANGLE_VALUE",
            "SCORE_MIN",
            "UNIQUE_MATCH_MIN_SCORE_MARGIN",
            "MAGNIFIATION",
            "FIND_ANGLE",
            "COARSE_ANGLE_STEP",
            "FIND_SCALE_MIN",
            "FIND_SCALE_MAX",
            "FIND_SCALE_STEP",
            VisionPipelineFixtureFrameService.ReferenceXParameter,
            VisionPipelineFixtureFrameService.ReferenceYParameter,
            VisionPipelineFixtureFrameService.ReferenceAngleParameter,
            VisionPipelineFixtureFrameService.ReferenceScaleParameter,
            VisionPipelineFixtureFrameService.MaximumAngleDeltaParameter,
            VisionPipelineFixtureFrameService.MinimumScaleRatioParameter,
            VisionPipelineFixtureFrameService.MaximumScaleRatioParameter,
            VisionPipelineFixtureFrameService.MinimumValidPixelRatioParameter,
            VisionPipelineFixtureFrameService.RuntimeReferenceXParameter,
            VisionPipelineFixtureFrameService.RuntimeReferenceYParameter,
            VisionPipelineFixtureFrameService.RuntimeCurrentXParameter,
            VisionPipelineFixtureFrameService.RuntimeCurrentYParameter,
            VisionPipelineFixtureFrameService.RuntimeAngleDeltaParameter,
            VisionPipelineFixtureFrameService.RuntimeScaleRatioParameter,
            "RANSAC_REPROJ_THRESHOLD",
            "GREEDINESS",
            "HYBRID_VERIFY_IMAGE_WEIGHT",
            "MIN_GRADIENT_MAGNITUDE",
            "AVERAGE_Diff",
            "Threshold",
            "MaxValue",
            "Angle",
            "ScaleXPercent",
            "ScaleYPercent",
            "MatchRatio",
            "RansacThreshold",
            "MinDarkCoverageRatio",
            "MinComponentHeightRatio",
            "EdgeFitEndPercent",
            VisionPipelineGapEdgePairTool.MinimumGapParameter,
            VisionPipelineGapEdgePairTool.MaximumGapParameter,
            VisionPipelineGapEdgePairTool.MaximumAngleParameter,
            VisionPipelineGapEdgePairTool.MaximumParallelDeltaParameter,
            VisionPipelineGapEdgePairTool.MinimumSupportRatioParameter,
            VisionPipelineGapEdgePairTool.MinimumDarkContrastParameter,
            VisionPipelineGapEdgePairTool.MinimumDarkCoverageParameter,
            VisionPipelineGapEdgePairTool.MinimumScoreMarginParameter,
            "CENTER_X",
            "CENTER_Y",
            "RADIUS_MIN",
            "RADIUS_MAX",
            "START_ANGLE_DEG",
            "SWEEP_ANGLE_DEG",
            "MIN_CONTRAST",
            "MIN_SUPPORT_RATIO",
            "MAX_FIT_RESIDUAL_PX",
            VisionPipelineGeometryMeasureService.MaximumParallelAngleDeltaParameter,
            VisionPipelineGeometryMeasureService.MaximumExtensionAParameter,
            VisionPipelineGeometryMeasureService.MaximumExtensionBParameter,
            VisionPipelineLineFixtureService.MaximumFitResidualAParameter,
            VisionPipelineLineFixtureService.MaximumFitResidualBParameter,
            VisionPipelineLineFixtureService.MinimumIncludedAngleParameter,
            VisionPipelineLineFixtureService.MaximumIncludedAngleParameter,
            VisionPipelineMultiMatchMeanService.ReferenceXParameter,
            VisionPipelineMultiMatchMeanService.ReferenceYParameter,
            VisionPipelineMultiMatchMeanService.ReferenceAngleParameter,
            VisionPipelineMultiMatchMeanService.ReferenceScaleParameter,
            VisionPipelineMultiMatchMeanService.RowToleranceParameter,
            VisionPipelineMultiMatchMeanService.MaximumOverlapParameter,
            VisionPipelineMultiMatchMeanService.MinimumMeanParameter,
            VisionPipelineMultiMatchMeanService.MaximumMeanParameter,
            VisionPipelineMultiMatchMeanService.MaximumAngleDeltaParameter,
            VisionPipelineMultiMatchMeanService.MinimumScaleRatioParameter,
            VisionPipelineMultiMatchMeanService.MaximumScaleRatioParameter,
            VisionPipelineMultiMatchMeanService.MinimumValidPixelRatioParameter,
            nameof(AffineTransformToolProperty.SourcePoint1X),
            nameof(AffineTransformToolProperty.SourcePoint1Y),
            nameof(AffineTransformToolProperty.SourcePoint2X),
            nameof(AffineTransformToolProperty.SourcePoint2Y),
            nameof(AffineTransformToolProperty.SourcePoint3X),
            nameof(AffineTransformToolProperty.SourcePoint3Y),
            nameof(AffineTransformToolProperty.DestinationPoint1X),
            nameof(AffineTransformToolProperty.DestinationPoint1Y),
            nameof(AffineTransformToolProperty.DestinationPoint2X),
            nameof(AffineTransformToolProperty.DestinationPoint2Y),
            nameof(AffineTransformToolProperty.DestinationPoint3X),
            nameof(AffineTransformToolProperty.DestinationPoint3Y),
            nameof(AffineTransformToolProperty.BorderValue),
            nameof(AffineTransformToolProperty.MinimumSourceTriangleArea),
            nameof(AffineTransformToolProperty.MinimumDestinationTriangleArea),
            nameof(AffineTransformToolProperty.MinimumValidPixelRatio)
        };

        public static bool TryGetParameterType(string key, out Type type)
        {
            if (ParameterTypes.TryGetValue(key ?? string.Empty, out type)
                || BlobShapeParameters.TryGetValue(key ?? string.Empty, out type))
            {
                return true;
            }

            if (IntegerParameters.Contains(key ?? string.Empty))
            {
                type = typeof(int);
                return true;
            }

            if (DoubleParameters.Contains(key ?? string.Empty) || IsEdgeOverlapParameter(key))
            {
                type = typeof(double);
                return true;
            }

            if (IsBooleanParameter(key))
            {
                type = typeof(bool);
                return true;
            }

            type = typeof(string);
            return false;
        }

        internal static bool IsBlobShapeParameter(string key) => BlobShapeParameters.ContainsKey(key);

        internal static bool IsBlobOutputMaskEnabled(IDictionary<string, string> parameters) =>
            bool.TryParse(parameters.FirstOrDefault(parameter =>
                string.Equals(parameter.Key, BlobOutputAcceptedMaskParameter, StringComparison.OrdinalIgnoreCase)).Value,
                out bool outputMask) && outputMask;

        internal static bool IsEdgeMatchingSdkParameter(string key) =>
            IsEdgeOverlapKey(key)
            || string.Equals(key, nameof(EdgeBasedTemplateMatchingTool.TeachingGridSize), StringComparison.OrdinalIgnoreCase)
            || string.Equals(key, nameof(EdgeBasedTemplateMatchingTool.MinimumOccupiedTeachingCells), StringComparison.OrdinalIgnoreCase)
            || string.Equals(key, nameof(EdgeBasedTemplateMatchingTool.UsePoseRefinement), StringComparison.OrdinalIgnoreCase)
            || IsEdgeTimeBudgetParameter(key);

        private static bool IsEdgeOverlapKey(string key) =>
            key?.StartsWith(EdgeOverlapPrefix, StringComparison.OrdinalIgnoreCase) == true
            || string.Equals(key, nameof(EdgeBasedTemplateMatchingTool.MultiRoiInstanceOverlap), StringComparison.OrdinalIgnoreCase);

        private static bool IsEdgeOverlapParameter(string key) =>
            EdgeOverlapParameters.Contains(key, StringComparer.OrdinalIgnoreCase);

        private static bool IsEdgeTimeBudgetParameter(string key) =>
            string.Equals(key, nameof(EdgeBasedTemplateMatchingTool.TimeBudgetMilliseconds), StringComparison.OrdinalIgnoreCase);

        internal static bool TryValidateBlobShapeKey(string key, out string message)
        {
            message = string.Empty;
            if (IsBlobShapeParameter(key))
            {
                return true;
            }

            string family = key.Replace("_", "").Replace("-", "").Replace(" ", "");
            if (!family.Contains("FillFraction", StringComparison.OrdinalIgnoreCase)
                && !family.Contains("Eccentricity", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            message = $"Unsupported Blob shape parameter '{key}'. Supported names are {string.Join(", ", BlobShapeParameters.Keys)}.";
            return false;
        }

        internal static bool TryReadPinArrayGapOption<T>(string value, out T option) where T : struct, Enum
        {
            return Enum.TryParse(value, ignoreCase: true, out option)
                && Enum.IsDefined(option) && !value.Contains(',');
        }

        internal static bool TryReadPinArrayGapMaximumPitch(string value, out double? maximumPitch)
        {
            maximumPitch = null;
            if (string.IsNullOrWhiteSpace(value)) { return true; }
            if (!double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double pitch)
                || !double.IsFinite(pitch) || pitch <= 0)
            {
                return false;
            }

            maximumPitch = pitch;
            return true;
        }

        public static bool TryValidateValue(string key, string value, out string message, bool pinArrayGap = false)
        {
            message = string.Empty;
            if (pinArrayGap)
            {
                if (string.Equals(key, PinArrayGapCountParameter, StringComparison.OrdinalIgnoreCase))
                {
                    if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int count) && count >= 2)
                    {
                        return true;
                    }
                    message = OpenVisionLanguageService.T("Workbench.PinArrayGap.InvalidExpectedPinCount");
                    return false;
                }
                if (string.Equals(key, PinArrayGapMaximumPitchParameter, StringComparison.OrdinalIgnoreCase))
                {
                    if (TryReadPinArrayGapMaximumPitch(value, out _)) { return true; }
                    message = OpenVisionLanguageService.T("Workbench.PinArrayGap.InvalidMaximumPitch");
                    return false;
                }
                if (string.Equals(key, PinArrayGapAxisParameter, StringComparison.OrdinalIgnoreCase))
                {
                    if (TryReadPinArrayGapOption(value, out PinArrayGapMeasurementAxis _)) { return true; }
                    message = OpenVisionLanguageService.T("Workbench.PinArrayGap.InvalidAxis");
                    return false;
                }
            }
            if (IsEdgeOverlapKey(key) && !IsEdgeOverlapParameter(key))
            {
                message = $"Unsupported edge matching parameter '{key}'. Supported names are {string.Join(", ", EdgeOverlapParameters)}.";
                return false;
            }

            if (string.IsNullOrWhiteSpace(value) && (IsEdgeOverlapParameter(key) || IsEdgeTimeBudgetParameter(key)))
            {
                return true;
            }

            if (string.Equals(key, "MeasurementMode", StringComparison.OrdinalIgnoreCase))
            {
                string candidate = value ?? string.Empty;
                if (Enum.TryParse(candidate, true, out PinArrayGapMeasurementMode _)
                    || Enum.TryParse(candidate, true, out GeometryMeasurementMode _))
                {
                    return true;
                }

                message = $"'{key}' expects a PinArrayGap or GeometryMeasure mode.";
                return false;
            }

            if (!TryGetParameterType(key, out Type type))
            {
                return true;
            }

            string text = value ?? string.Empty;
            if (type == typeof(string))
            {
                return true;
            }

            if (type == typeof(Point2d))
            {
                if (VisionPipelineCaliperEdgePairTool.TryReadPoint(text, out _))
                {
                    return true;
                }

                message = $"'{key}' expects two invariant finite numbers separated by a comma.";
                return false;
            }

            if (type == typeof(bool))
            {
                if (bool.TryParse(text, out _))
                {
                    return true;
                }

                message = string.Equals(key, ReferenceDifferenceOutputDifferenceParameter, StringComparison.OrdinalIgnoreCase)
                    ? OpenVisionLanguageService.T("Workbench.Validate.Detail.ReferenceDifferenceOutputBoolean")
                    : $"'{key}' expects True or False.";
                return false;
            }

            if (type == typeof(int))
            {
                if (!int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int number))
                {
                    message = $"'{key}' expects an integer value.";
                    return false;
                }

                if (string.Equals(key, nameof(LineGaugeToolProperty.SubpixelProfileRadius), StringComparison.OrdinalIgnoreCase)
                    && (number < 2 || number > 32))
                {
                    message = $"'{key}' expects a value between 2 and 32.";
                    return false;
                }

                return true;
            }

            if (type == typeof(double))
            {
                bool requiresFinite = IsBlobShapeParameter(key) || IsEdgeOverlapParameter(key);
                if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double number)
                    && (!requiresFinite || double.IsFinite(number)))
                {
                    return true;
                }

                message = requiresFinite ? $"'{key}' expects a finite number." : $"'{key}' expects a numeric value.";
                return false;
            }

            if (type.IsEnum)
            {
                try
                {
                    Enum.Parse(type, text, ignoreCase: true);
                    return true;
                }
                catch
                {
                    message = $"'{key}' expects one of {string.Join(", ", Enum.GetNames(type))}.";
                    return false;
                }
            }

            return true;
        }

        private static bool IsBooleanParameter(string key)
        {
            return !string.IsNullOrWhiteSpace(key)
                && (key.StartsWith("USE_", StringComparison.OrdinalIgnoreCase)
                    || key.StartsWith("SHOW_", StringComparison.OrdinalIgnoreCase)
                    || key.StartsWith("LeftUSE_", StringComparison.OrdinalIgnoreCase)
                    || key.StartsWith("LeftSHOW_", StringComparison.OrdinalIgnoreCase)
                    || key.StartsWith("RightUSE_", StringComparison.OrdinalIgnoreCase)
                    || key.StartsWith("RightSHOW_", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(key, "Invert", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(key, "BurnIn", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(key, "DrawLabels", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(key, VisionPipelineOverlayMergeService.LabelBackgroundParameter, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(key, "AllowEmpty", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(key, "IgnoreLeftBorderTouching", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(key, VisionPipelineArithmeticStep.ParameterUseConstantInput, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(key, VisionPipelineArithmeticStep.ParameterUseColorConstant, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(key, "UseL2Gradient", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(key, VisionPipelineMultiMatchMeanService.RequireAllParameter, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(key, VisionPipelineGeometryMeasureService.RequireResultInImageParameter, StringComparison.OrdinalIgnoreCase));
        }
    }
}
