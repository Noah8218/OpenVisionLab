using OpenVisionLab.Vision2D.Pipeline;
using OpenVisionLab.Vision2D.Property;
using OpenVisionLab.Vision2D.Result;
using OpenVisionLab.Vision2D.Tool;
using OpenCvSharp;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace OpenVisionLab
{
    internal enum VisionPipelineFixtureApplyMode
    {
        TranslationRoi,
        NormalizeImage
    }

    internal readonly record struct VisionPipelineSourceFrameId(Guid RunId, string Layer, int WriteStep)
    {
        internal bool Matches(VisionPipelineSourceFrameId other) =>
            RunId == other.RunId && WriteStep == other.WriteStep && string.Equals(Layer, other.Layer, StringComparison.OrdinalIgnoreCase);
    }

    internal sealed class VisionPipelineFixtureFrame
    {
        public string Name { get; set; } = string.Empty;
        public string SourceLayer { get; set; } = string.Empty;
        internal VisionPipelineSourceFrameId? MeasurementSource { get; set; }
        public double ReferenceX { get; set; }
        public double ReferenceY { get; set; }
        public double ReferenceAngle { get; set; }
        public double ReferenceScale { get; set; } = 1d;
        public double CurrentX { get; set; }
        public double CurrentY { get; set; }
        public double CurrentAngle { get; set; }
        public double CurrentScale { get; set; } = 1d;
        public double MaximumAngleDelta { get; set; }
        public double MinimumScaleRatio { get; set; }
        public double MaximumScaleRatio { get; set; } = double.MaxValue;
        public int ReferenceImageWidth { get; set; }
        public int ReferenceImageHeight { get; set; }
        public double OffsetX => CurrentX - ReferenceX;
        public double OffsetY => CurrentY - ReferenceY;
        public double AngleDelta => VisionPipelineFixtureFrameService.NormalizeAngle(CurrentAngle - ReferenceAngle);
        public double ScaleRatio => CurrentScale / ReferenceScale;
    }

    internal sealed class VisionPipelineFixtureApplication
    {
        public bool Success { get; set; }
        public bool Applied { get; set; }
        public string Message { get; set; } = string.Empty;
        public VisionToolErrorCode ErrorCode { get; set; } = VisionToolErrorCode.None;
        public VisionPipelineStep RuntimeStep { get; set; }
        public VisionPipelineFixtureFrame Frame { get; set; }
        public Rect EffectiveRoi { get; set; }
        public bool HasEffectiveRoi { get; set; }
        internal Point2d? MeasurementScanCenter { get; set; }
        internal double MeasurementScanAngle { get; set; }
    }

    internal static class VisionPipelineFixtureFrameService
    {
        public const string PublishParameter = "USE_AS_FIXTURE_FRAME";
        public const string ConsumeParameter = "USE_FIXTURE_FRAME";
        public const string FrameNameParameter = "FIXTURE_FRAME_NAME";
        public const string ReferenceXParameter = "FIXTURE_REFERENCE_X";
        public const string ReferenceYParameter = "FIXTURE_REFERENCE_Y";
        public const string ReferenceAngleParameter = "FIXTURE_REFERENCE_ANGLE";
        public const string ReferenceScaleParameter = "FIXTURE_REFERENCE_SCALE";
        public const string MaximumAngleDeltaParameter = "FIXTURE_MAX_ANGLE_DELTA";
        public const string MinimumScaleRatioParameter = "FIXTURE_MIN_SCALE_RATIO";
        public const string MaximumScaleRatioParameter = "FIXTURE_MAX_SCALE_RATIO";
        public const string ReferenceImageWidthParameter = "FIXTURE_REFERENCE_IMAGE_WIDTH";
        public const string ReferenceImageHeightParameter = "FIXTURE_REFERENCE_IMAGE_HEIGHT";
        public const string ApplyModeParameter = "FIXTURE_APPLY_MODE";
        public const string MinimumValidPixelRatioParameter = "FIXTURE_MIN_VALID_PIXEL_RATIO";
        public const string RuntimeReferenceXParameter = "FIXTURE_RUNTIME_REFERENCE_X";
        public const string RuntimeReferenceYParameter = "FIXTURE_RUNTIME_REFERENCE_Y";
        public const string RuntimeCurrentXParameter = "FIXTURE_RUNTIME_CURRENT_X";
        public const string RuntimeCurrentYParameter = "FIXTURE_RUNTIME_CURRENT_Y";
        public const string RuntimeAngleDeltaParameter = "FIXTURE_RUNTIME_ANGLE_DELTA";
        public const string RuntimeScaleRatioParameter = "FIXTURE_RUNTIME_SCALE_RATIO";

        private const double DefaultMaximumAngleDelta = 2d;
        internal const double DefaultMinimumValidPixelRatio = 0.25d;

        public static bool IsProducer(VisionPipelineStep step)
        {
            return GetBool(step?.Parameters, PublishParameter, false);
        }

        public static bool IsConsumer(VisionPipelineStep step)
        {
            return GetBool(step?.Parameters, ConsumeParameter, false);
        }

        internal static bool IsMeasurementConsumer(VisionPipelineStep step) =>
            IsConsumer(step) && VisionPipelineNormalizer.NormalizeToolType(step.ToolType) is "rotatedcaliper" or "caliperedgepair";

        internal static bool PublishesTypedEdgeFrame(VisionPipelineStep step) =>
            IsProducer(step) && IsEdgeMatchingProducer(VisionPipelineNormalizer.NormalizeToolType(step.ToolType));

        private static bool IsEdgeMatchingProducer(string toolType) =>
            toolType is "edgebasedmatching" or "edgebasedtemplatematching" or "edgetemplatematching";

        internal static string GetFrameName(VisionPipelineStep step) => GetString(step?.Parameters, FrameNameParameter);

        public static bool IsNormalizeImageConsumer(VisionPipelineStep step)
        {
            return IsConsumer(step) && IsNormalizeImageParameters(step?.Parameters);
        }

        public static bool IsNormalizeImageParameters(IDictionary<string, string> parameters)
        {
            return Enum.TryParse(
                    GetString(parameters, ApplyModeParameter),
                    true,
                    out VisionPipelineFixtureApplyMode mode)
                && mode == VisionPipelineFixtureApplyMode.NormalizeImage;
        }

        public static VisionPipelineFixtureApplication PrepareRuntimeStep(
            VisionPipelineStep step,
            IReadOnlyDictionary<string, VisionPipelineFixtureFrame> frames,
            VisionPipelineSourceFrameId? inputFrame = null)
        {
            if (!IsConsumer(step))
            {
                return new VisionPipelineFixtureApplication
                {
                    Success = true,
                    RuntimeStep = step
                };
            }

            string frameName = GetString(step.Parameters, FrameNameParameter);
            if (string.IsNullOrWhiteSpace(frameName)
                || frames == null
                || !frames.TryGetValue(frameName, out VisionPipelineFixtureFrame frame))
            {
                return Failure(
                    VisionToolErrorCode.InvalidParameter,
                    $"Fixture frame '{frameName}' is not available before step '{step?.Name ?? "Step"}'.");
            }

            if (!string.Equals(step.InputLayer, frame.SourceLayer, StringComparison.OrdinalIgnoreCase))
            {
                return Failure(
                    VisionToolErrorCode.InvalidParameter,
                    $"Step '{step.Name}' reads layer '{step.InputLayer}', but fixture frame '{frame.Name}' was located on '{frame.SourceLayer}'. Fixture consumers must branch from the same unannotated source layer.");
            }

            if (IsMeasurementConsumer(step))
            {
                return PrepareMeasurementRuntimeStep(step, frame, inputFrame);
            }

            if (frame.MeasurementSource is VisionPipelineSourceFrameId typedSource
                && (inputFrame is not VisionPipelineSourceFrameId current || !typedSource.Matches(current)))
            {
                return Failure(
                    VisionToolErrorCode.InvalidParameter,
                    $"Fixture frame '{frame.Name}' no longer matches the same-run source layer '{step.InputLayer}'.");
            }

            if (IsNormalizeImageConsumer(step))
            {
                return PrepareNormalizeImageRuntimeStep(step, frame);
            }

            if (GetBool(step.Parameters, "USE_MULTI_ROI", false)
                || GetBool(step.Parameters, "USE_MASKING", false))
            {
                return Failure(
                    VisionToolErrorCode.InvalidParameter,
                    $"Step '{step.Name}' uses multi-ROI or masking. Translation-only fixture v1 supports one CvROI only.");
            }

            if (Math.Abs(frame.AngleDelta) > frame.MaximumAngleDelta)
            {
                return Failure(
                    VisionToolErrorCode.InvalidParameter,
                    $"Fixture frame '{frame.Name}' angle delta {frame.AngleDelta:0.###} deg exceeds the translation-only limit {frame.MaximumAngleDelta:0.###} deg.");
            }

            if (!GetBool(step.Parameters, "USE_ROI", false)
                || !TryParseRect(GetString(step.Parameters, "CvROI"), out Rect sourceRoi))
            {
                return Failure(
                    VisionToolErrorCode.InvalidRoi,
                    $"Step '{step.Name}' must enable one CvROI before using fixture frame '{frame.Name}'.");
            }

            if (!IsFinite(frame.OffsetX)
                || !IsFinite(frame.OffsetY)
                || frame.OffsetX < int.MinValue
                || frame.OffsetX > int.MaxValue
                || frame.OffsetY < int.MinValue
                || frame.OffsetY > int.MaxValue)
            {
                return Failure(
                    VisionToolErrorCode.InvalidParameter,
                    $"Fixture frame '{frame.Name}' produced an invalid translation offset.");
            }

            int offsetX = RoundToInt(frame.OffsetX);
            int offsetY = RoundToInt(frame.OffsetY);
            Rect effectiveRoi = new Rect(
                sourceRoi.X + offsetX,
                sourceRoi.Y + offsetY,
                sourceRoi.Width,
                sourceRoi.Height);
            VisionPipelineStep runtimeStep = CloneStep(step);
            runtimeStep.Parameters["CvROI"] = FormatRect(effectiveRoi);

            return new VisionPipelineFixtureApplication
            {
                Success = true,
                Applied = true,
                RuntimeStep = runtimeStep,
                Frame = frame,
                EffectiveRoi = effectiveRoi,
                HasEffectiveRoi = true,
                Message = $"Fixture '{frame.Name}' moved ROI by ({offsetX},{offsetY}) px."
            };
        }

        internal static VisionPipelineFixtureApplication PrepareMeasurementRuntimeStep(
            VisionPipelineStep step,
            VisionPipelineFixtureFrame frame,
            VisionPipelineSourceFrameId? inputFrame)
        {
            if (frame.MeasurementSource is not VisionPipelineSourceFrameId source
                || inputFrame is not VisionPipelineSourceFrameId current
                || !source.Matches(current))
            {
                return Failure(VisionToolErrorCode.InvalidParameter,
                    $"Fixture frame '{frame.Name}' no longer matches the same-run source layer '{step.InputLayer}'.");
            }

            try
            {
                MatchingCoordinateTransform transform = new MatchingCoordinateTransform(
                    new Point2d(frame.ReferenceX, frame.ReferenceY),
                    new Point2d(frame.CurrentX, frame.CurrentY), frame.AngleDelta, 1d);
                VisionPipelineStep runtimeStep = CloneStep(step);
                runtimeStep.Artifacts.AddRange(step.Artifacts);
                if (VisionPipelineNormalizer.NormalizeToolType(step.ToolType) == "caliperedgepair")
                {
                    var pair = new VisionPipelineCaliperEdgePairTool(step);
                    pair.ApplyFixture(runtimeStep, transform);
                    return new VisionPipelineFixtureApplication { Success = true, Applied = true, Frame = frame, RuntimeStep = runtimeStep };
                }

                using RotatedCaliperTool caliper = (RotatedCaliperTool)VisionPipelineGrayMeasurement.CreateTool(step);
                RotatedCaliperToolProperty settings = caliper.property;
                Point2d center = transform.TransformPoint(new Point2d(settings.CenterX, settings.CenterY));
                double angle = TransformMeasurementAngle(settings.AngleDegrees, transform);
                SetMeasurementCoordinate(runtimeStep.Parameters, nameof(settings.CenterX), center.X);
                SetMeasurementCoordinate(runtimeStep.Parameters, nameof(settings.CenterY), center.Y);
                SetMeasurementCoordinate(runtimeStep.Parameters, nameof(settings.AngleDegrees), angle);
                return new VisionPipelineFixtureApplication
                {
                    Success = true,
                    Applied = true,
                    Frame = frame,
                    RuntimeStep = runtimeStep,
                    MeasurementScanCenter = center,
                    MeasurementScanAngle = angle
                };
            }
            catch (Exception ex) when (ex is ArgumentException or OverflowException)
            {
                return Failure(VisionToolErrorCode.InvalidParameter, ex.Message);
            }
        }

        // The SDK's image-coordinate transform rotates (cos(t), sin(t)) to (cos(t-a), sin(t-a)).
        internal static double TransformMeasurementAngle(double angle, MatchingCoordinateTransform transform) =>
            NormalizeAngle(Math.IEEERemainder(angle, 360d) - transform.AngleDegrees);

        private static void SetMeasurementCoordinate(IDictionary<string, string> parameters, string key, double value)
        {
            string existing = parameters.Keys.FirstOrDefault(name => string.Equals(name, key, StringComparison.OrdinalIgnoreCase));
            SetDouble(parameters, existing ?? key, value);
        }

        private static VisionPipelineFixtureApplication PrepareNormalizeImageRuntimeStep(
            VisionPipelineStep step,
            VisionPipelineFixtureFrame frame)
        {
            string toolType = VisionPipelineNormalizer.NormalizeToolType(step.ToolType);
            if (toolType != "rotatescale" && toolType != "rotateandscale")
            {
                return Failure(
                    VisionToolErrorCode.InvalidParameter,
                    $"Step '{step.Name}' must use RotateScale when {ApplyModeParameter}=NormalizeImage.");
            }

            if (GetBool(step.Parameters, "USE_ROI", false)
                || GetBool(step.Parameters, "USE_MULTI_ROI", false)
                || GetBool(step.Parameters, "USE_MASKING", false))
            {
                return Failure(
                    VisionToolErrorCode.InvalidParameter,
                    $"Step '{step.Name}' must normalize the complete source image without ROI or masks.");
            }

            if (!IsFinite(frame.AngleDelta)
                || Math.Abs(frame.AngleDelta) > frame.MaximumAngleDelta)
            {
                return Failure(
                    VisionToolErrorCode.InvalidParameter,
                    $"Fixture frame '{frame.Name}' angle delta {frame.AngleDelta:0.###} deg exceeds the normalization limit {frame.MaximumAngleDelta:0.###} deg.");
            }

            if (!IsFinite(frame.ScaleRatio) || frame.ScaleRatio <= 0d)
            {
                return Failure(
                    VisionToolErrorCode.InvalidParameter,
                    $"Fixture frame '{frame.Name}' produced an invalid scale ratio.");
            }

            if (frame.ScaleRatio < frame.MinimumScaleRatio || frame.ScaleRatio > frame.MaximumScaleRatio)
            {
                return Failure(
                    VisionToolErrorCode.InvalidParameter,
                    $"Fixture frame '{frame.Name}' scale ratio {frame.ScaleRatio:0.###} is outside the configured range {frame.MinimumScaleRatio:0.###}..{frame.MaximumScaleRatio:0.###}.");
            }

            if (frame.ReferenceImageWidth <= 0 || frame.ReferenceImageHeight <= 0)
            {
                return Failure(
                    VisionToolErrorCode.InvalidParameter,
                    $"Fixture frame '{frame.Name}' requires taught {ReferenceImageWidthParameter} and {ReferenceImageHeightParameter} before NormalizeImage can run.");
            }

            double minimumValidPixelRatio = GetDouble(
                step.Parameters,
                MinimumValidPixelRatioParameter,
                DefaultMinimumValidPixelRatio);
            if (!IsFinite(minimumValidPixelRatio)
                || minimumValidPixelRatio <= 0d
                || minimumValidPixelRatio > 1d)
            {
                return Failure(
                    VisionToolErrorCode.InvalidParameter,
                    $"Step '{step.Name}' requires 0 < {MinimumValidPixelRatioParameter} <= 1.");
            }

            VisionPipelineStep runtimeStep = CloneStep(step);
            SetDouble(runtimeStep.Parameters, RuntimeReferenceXParameter, frame.ReferenceX);
            SetDouble(runtimeStep.Parameters, RuntimeReferenceYParameter, frame.ReferenceY);
            SetDouble(runtimeStep.Parameters, RuntimeCurrentXParameter, frame.CurrentX);
            SetDouble(runtimeStep.Parameters, RuntimeCurrentYParameter, frame.CurrentY);
            SetDouble(runtimeStep.Parameters, RuntimeAngleDeltaParameter, frame.AngleDelta);
            SetDouble(runtimeStep.Parameters, RuntimeScaleRatioParameter, frame.ScaleRatio);
            runtimeStep.Parameters[ReferenceImageWidthParameter] = frame.ReferenceImageWidth.ToString(CultureInfo.InvariantCulture);
            runtimeStep.Parameters[ReferenceImageHeightParameter] = frame.ReferenceImageHeight.ToString(CultureInfo.InvariantCulture);

            return new VisionPipelineFixtureApplication
            {
                Success = true,
                Applied = true,
                RuntimeStep = runtimeStep,
                Frame = frame,
                Message = $"Fixture '{frame.Name}' prepared inverse similarity normalization ({frame.AngleDelta:0.###} deg, scale {frame.ScaleRatio:0.###})."
            };
        }

        public static bool TryCreatePublishedFrame(
            VisionPipelineStep step,
            VisionToolResult result,
            out VisionPipelineFixtureFrame frame,
            out string message,
            VisionPipelineSourceFrameId? measurementSource = null,
            bool publishMetrics = true)
        {
            frame = null;
            message = string.Empty;
            if (!IsProducer(step))
            {
                return true;
            }

            string toolType = VisionPipelineNormalizer.NormalizeToolType(step.ToolType);
            bool edgeMatchingProducer = IsEdgeMatchingProducer(toolType);
            bool matchingProducer = toolType is "matching" or "templatematching" || edgeMatchingProducer;
            bool lineFixtureProducer = VisionPipelineLineFixtureService.IsLineFixture(toolType);
            bool pointFixtureProducer = VisionPipelinePointFixtureService.IsPointFixture(toolType);
            if (!matchingProducer && !lineFixtureProducer && !pointFixtureProducer)
            {
                message = $"Fixture producer '{step.Name}' must use Matching, EdgeBasedMatching, LineFixture or PointFixture.";
                return false;
            }

            if (matchingProducer && GetInt(step.Parameters, "NUM_MATCH", 0) != 1)
            {
                message = $"Fixture producer '{step.Name}' requires NUM_MATCH=1 so the reference pose is unambiguous.";
                return false;
            }

            if (edgeMatchingProducer && !TryValidateEdgeProducer(step, out message))
            {
                return false;
            }

            MatchingCoordinateTransform pointTransform = (result as VisionPipelinePointFixtureService.Result)?.Fit?.Transform;
            double referenceX;
            double referenceY;
            double referenceAngle;
            double referenceScale = 1d;
            if (pointFixtureProducer)
            {
                if (pointTransform == null || result.Metrics[VisionPipelineKnownMetrics.ResultCount] != 1d)
                {
                    message = OpenVisionLanguageService.T("Workbench.PointFixture.NoPublishPose");
                    return false;
                }

                referenceX = pointTransform.ReferenceCenter.X;
                referenceY = pointTransform.ReferenceCenter.Y;
                referenceAngle = 0d;
            }
            else if (!TryGetRequiredDouble(step, ReferenceXParameter, out referenceX, out message)
                || !TryGetRequiredDouble(step, ReferenceYParameter, out referenceY, out message)
                || !TryGetRequiredDouble(step, ReferenceAngleParameter, out referenceAngle, out message))
            {
                return false;
            }
            else
            {
                referenceScale = GetDouble(step.Parameters, ReferenceScaleParameter, 1d);
                if (!IsFinite(referenceScale) || referenceScale <= 0d)
                {
                    message = $"Fixture producer '{step.Name}' requires {ReferenceScaleParameter} > 0.";
                    return false;
                }
            }

            int referenceImageWidth = GetInt(step.Parameters, ReferenceImageWidthParameter, 0);
            int referenceImageHeight = GetInt(step.Parameters, ReferenceImageHeightParameter, 0);
            if ((referenceImageWidth > 0) != (referenceImageHeight > 0))
            {
                message = $"Fixture producer '{step.Name}' requires both {ReferenceImageWidthParameter} and {ReferenceImageHeightParameter}.";
                return false;
            }

            string maximumAngleText = GetString(step.Parameters, MaximumAngleDeltaParameter);
            double maximumAngleDelta = DefaultMaximumAngleDelta;
            if ((!string.IsNullOrWhiteSpace(maximumAngleText)
                    && !double.TryParse(maximumAngleText, NumberStyles.Float, CultureInfo.InvariantCulture, out maximumAngleDelta))
                || !IsFinite(maximumAngleDelta)
                || maximumAngleDelta < 0d)
            {
                message = $"Fixture producer '{step.Name}' requires {MaximumAngleDeltaParameter} >= 0.";
                return false;
            }

            if (!TryGetScaleRatioLimits(
                    step,
                    out double minimumScaleRatio,
                    out double maximumScaleRatio,
                    out message))
            {
                return false;
            }

            double currentX;
            double currentY;
            double currentAngle;
            double currentScale;
            if (edgeMatchingProducer && measurementSource == null)
            {
                message = $"Fixture producer '{step.Name}' requires typed edge match evidence on the same-run source layer.";
                return false;
            }

            if (measurementSource is VisionPipelineSourceFrameId source)
            {
                if (!matchingProducer || source.WriteStep != 0 || SameLayer(step.InputLayer, step.OutputLayer)
                    || (edgeMatchingProducer && !SameLayer(step.InputLayer, source.Layer))
                    || referenceScale != 1d || GetBool(step.Parameters, "USE_FIND_SCALE", false))
                {
                    message = $"Measurement fixture producer '{step.Name}' requires a unit-scale Matching pose on an unmodified source layer and a separate output.";
                    return false;
                }

                IReadOnlyList<VisionPipelineMatchResultEvidence> matches = VisionPipelineMatchResultStore.Get(result);
                if (matches.Count != 1 || matches[0].Scale != 1d
                    || !SameLayer(matches[0].CoordinateLayer, source.Layer)
                    || !string.Equals(matches[0].SourceStep, step.Name, StringComparison.Ordinal))
                {
                    message = $"Fixture producer '{step.Name}' returned no single unit-scale match on its source layer.";
                    return false;
                }

                VisionPipelineMatchResultEvidence match = matches[0];
                currentX = match.CenterX;
                currentY = match.CenterY;
                currentAngle = match.Angle;
                currentScale = match.Scale;
                referenceAngle = Math.IEEERemainder(referenceAngle, 360d);
            }
            else if (pointFixtureProducer)
            {
                currentX = pointTransform.MatchedCenter.X;
                currentY = pointTransform.MatchedCenter.Y;
                currentAngle = pointTransform.AngleDegrees;
                currentScale = pointTransform.Scale;
            }
            else if (lineFixtureProducer)
            {
                if (!TryGetMetric(result, VisionPipelineKnownMetrics.FixtureCenterX, out currentX)
                    || !TryGetMetric(result, VisionPipelineKnownMetrics.FixtureCenterY, out currentY)
                    || !TryGetMetric(result, VisionPipelineKnownMetrics.FixtureAngle, out currentAngle))
                {
                    message = $"Fixture producer '{step.Name}' returned no valid line-intersection pose metrics.";
                    return false;
                }

                currentScale = TryGetMetric(result, VisionPipelineKnownMetrics.FixtureScale, out double metricScale)
                    ? metricScale
                    : 1d;
            }
            else
            {
                VisionToolOverlay overlay = (result?.Overlays ?? new List<VisionToolOverlay>())
                    .FirstOrDefault(item => item != null
                        && item.Kind == VisionToolOverlayKind.Rectangle
                        && item.Bounds.Width > 0
                        && item.Bounds.Height > 0)
                    ?? (result?.Overlays ?? new List<VisionToolOverlay>())
                        .FirstOrDefault(item => item != null && item.Bounds.Width > 0 && item.Bounds.Height > 0);
                if (overlay == null)
                {
                    message = $"Fixture producer '{step.Name}' returned no rectangle pose overlay.";
                    return false;
                }

                currentX = overlay.Center.X;
                currentY = overlay.Center.Y;
                if ((!IsFinite(currentX) || !IsFinite(currentY))
                    || (Math.Abs(currentX) < double.Epsilon
                        && Math.Abs(currentY) < double.Epsilon
                        && (Math.Abs(overlay.Bounds.X) > double.Epsilon || Math.Abs(overlay.Bounds.Y) > double.Epsilon)))
                {
                    currentX = overlay.Bounds.X + overlay.Bounds.Width / 2d;
                    currentY = overlay.Bounds.Y + overlay.Bounds.Height / 2d;
                }

                currentAngle = overlay.Angle;
                if (!TryResolveMatchingScale(step, overlay, out currentScale, out message))
                {
                    return false;
                }
            }

            if (!IsFinite(currentX)
                || !IsFinite(currentY)
                || !IsFinite(currentAngle)
                || !IsFinite(currentScale)
                || currentScale <= 0d)
            {
                message = $"Fixture producer '{step.Name}' returned an invalid pose.";
                return false;
            }

            frame = new VisionPipelineFixtureFrame
            {
                Name = GetString(step.Parameters, FrameNameParameter),
                SourceLayer = step.InputLayer ?? string.Empty,
                MeasurementSource = measurementSource,
                ReferenceX = referenceX,
                ReferenceY = referenceY,
                ReferenceAngle = referenceAngle,
                ReferenceScale = referenceScale,
                CurrentX = currentX,
                CurrentY = currentY,
                CurrentAngle = currentAngle,
                CurrentScale = currentScale,
                MaximumAngleDelta = maximumAngleDelta,
                MinimumScaleRatio = minimumScaleRatio,
                MaximumScaleRatio = maximumScaleRatio,
                ReferenceImageWidth = referenceImageWidth,
                ReferenceImageHeight = referenceImageHeight
            };

            if (string.IsNullOrWhiteSpace(frame.Name))
            {
                message = $"Fixture producer '{step.Name}' requires {FrameNameParameter}.";
                frame = null;
                return false;
            }

            if (Math.Abs(frame.AngleDelta) > frame.MaximumAngleDelta)
            {
                message = $"Fixture frame '{frame.Name}' angle delta {frame.AngleDelta:0.###} deg exceeds the configured limit {frame.MaximumAngleDelta:0.###} deg.";
                frame = null;
                return false;
            }


            if (frame.ScaleRatio < frame.MinimumScaleRatio || frame.ScaleRatio > frame.MaximumScaleRatio)
            {
                message = $"Fixture frame '{frame.Name}' scale ratio {frame.ScaleRatio:0.###} is outside the configured range {frame.MinimumScaleRatio:0.###}..{frame.MaximumScaleRatio:0.###}.";
                frame = null;
                return false;
            }

            if (publishMetrics)
            {
                AddFrameMetrics(result.Metrics, frame);
            }
            return true;
        }

        public static void AddApplicationMetrics(VisionToolResult result, VisionPipelineFixtureApplication application)
        {
            if (result?.Metrics == null || application?.Applied != true || application.Frame == null)
            {
                return;
            }

            AddFrameMetrics(result.Metrics, application.Frame);
            if (application.MeasurementScanCenter is Point2d center)
            {
                result.Metrics[VisionPipelineKnownMetrics.CaliperScanCenterXPx] = center.X;
                result.Metrics[VisionPipelineKnownMetrics.CaliperScanCenterYPx] = center.Y;
                result.Metrics[VisionPipelineKnownMetrics.CaliperScanAngleDegrees] = application.MeasurementScanAngle;
            }
            if (application.HasEffectiveRoi)
            {
                result.Metrics[VisionPipelineKnownMetrics.FixtureEffectiveRoiX] = application.EffectiveRoi.X;
                result.Metrics[VisionPipelineKnownMetrics.FixtureEffectiveRoiY] = application.EffectiveRoi.Y;
            }
        }

        public static void ValidatePipelineDefinition(
            VisionPipeline pipeline,
            ICollection<string> errors,
            ICollection<string> warnings)
        {
            if (pipeline?.Steps == null)
            {
                return;
            }

            Dictionary<string, VisionPipelineStep> producers = new Dictionary<string, VisionPipelineStep>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < pipeline.Steps.Count; i++)
            {
                VisionPipelineStep step = pipeline.Steps[i];
                if (step == null || !step.Enabled)
                {
                    continue;
                }

                string label = $"Step {i + 1} '{step.Name}'";
                bool producer = IsProducer(step);
                bool consumer = IsConsumer(step);
                string frameName = GetString(step.Parameters, FrameNameParameter);

                if (producer)
                {
                    string toolType = VisionPipelineNormalizer.NormalizeToolType(step.ToolType);
                    bool edgeMatchingProducer = IsEdgeMatchingProducer(toolType);
                    bool matchingProducer = toolType is "matching" or "templatematching" || edgeMatchingProducer;
                    bool lineFixtureProducer = VisionPipelineLineFixtureService.IsLineFixture(toolType);
                    bool pointFixtureProducer = VisionPipelinePointFixtureService.IsPointFixture(toolType);
                    if (!matchingProducer && !lineFixtureProducer && !pointFixtureProducer)
                    {
                        errors?.Add($"{label}: {PublishParameter} supports Matching, EdgeBasedMatching, LineFixture or PointFixture.");
                    }

                    if (string.IsNullOrWhiteSpace(frameName))
                    {
                        errors?.Add($"{label}: {FrameNameParameter} is required for a fixture producer.");
                    }
                    else if (producers.ContainsKey(frameName))
                    {
                        errors?.Add($"{label}: fixture frame '{frameName}' is already published by an earlier step.");
                    }
                    else
                    {
                        producers[frameName] = step;
                    }

                    if (matchingProducer && GetInt(step.Parameters, "NUM_MATCH", 0) != 1)
                    {
                        errors?.Add($"{label}: fixture producers require NUM_MATCH=1.");
                    }

                    if (edgeMatchingProducer && !TryValidateEdgeProducer(step, out string edgeMessage))
                    {
                        errors?.Add($"{label}: {edgeMessage}");
                    }

                    if (!pointFixtureProducer)
                    {
                        ValidateRequiredDouble(step, label, ReferenceXParameter, errors);
                        ValidateRequiredDouble(step, label, ReferenceYParameter, errors);
                        ValidateRequiredDouble(step, label, ReferenceAngleParameter, errors);
                        double referenceScale = GetDouble(step.Parameters, ReferenceScaleParameter, 1d);
                        if (!IsFinite(referenceScale) || referenceScale <= 0d)
                        {
                            errors?.Add($"{label}: {ReferenceScaleParameter} must be greater than zero.");
                        }
                    }
                    double maximumAngle = GetDouble(step.Parameters, MaximumAngleDeltaParameter, DefaultMaximumAngleDelta);
                    if (!IsFinite(maximumAngle) || maximumAngle < 0d)
                    {
                        errors?.Add($"{label}: {MaximumAngleDeltaParameter} must be zero or greater.");
                    }


                    if (!TryGetScaleRatioLimits(step, out _, out _, out string scaleLimitMessage))
                    {
                        errors?.Add($"{label}: {scaleLimitMessage}");
                    }

                    int referenceImageWidth = GetInt(step.Parameters, ReferenceImageWidthParameter, 0);
                    int referenceImageHeight = GetInt(step.Parameters, ReferenceImageHeightParameter, 0);
                    if ((referenceImageWidth > 0) != (referenceImageHeight > 0))
                    {
                        errors?.Add($"{label}: set both {ReferenceImageWidthParameter} and {ReferenceImageHeightParameter}, or leave both unset for translation-only v1.");
                    }
                }

                if (!consumer)
                {
                    continue;
                }

                if (producer)
                {
                    errors?.Add($"{label}: one step cannot publish and consume a fixture frame.");
                }

                if (string.IsNullOrWhiteSpace(frameName) || !producers.TryGetValue(frameName, out VisionPipelineStep fixtureStep))
                {
                    errors?.Add($"{label}: fixture frame '{frameName}' must be published by an earlier enabled fixture producer.");
                    continue;
                }

                if (IsMeasurementConsumer(step))
                {
                    ValidateMeasurementFixture(step, fixtureStep, label, errors);
                    continue;
                }

                bool normalizeImage = IsNormalizeImageConsumer(step);
                if (normalizeImage)
                {
                    string consumerToolType = VisionPipelineNormalizer.NormalizeToolType(step.ToolType);
                    if (consumerToolType != "rotatescale" && consumerToolType != "rotateandscale")
                    {
                        errors?.Add($"{label}: {ApplyModeParameter}=NormalizeImage requires RotateScale.");
                    }

                    if (GetBool(step.Parameters, "USE_ROI", false)
                        || GetBool(step.Parameters, "USE_MULTI_ROI", false)
                        || GetBool(step.Parameters, "USE_MASKING", false))
                    {
                        errors?.Add($"{label}: NormalizeImage works on the complete source image and does not accept ROI or masks.");
                    }

                    int referenceImageWidth = GetInt(fixtureStep.Parameters, ReferenceImageWidthParameter, 0);
                    int referenceImageHeight = GetInt(fixtureStep.Parameters, ReferenceImageHeightParameter, 0);
                    if (referenceImageWidth <= 0 || referenceImageHeight <= 0)
                    {
                        errors?.Add($"{label}: producer '{fixtureStep.Name}' requires taught reference image width and height before NormalizeImage can run.");
                    }

                    double minimumValidPixelRatio = GetDouble(
                        step.Parameters,
                        MinimumValidPixelRatioParameter,
                        DefaultMinimumValidPixelRatio);
                    if (!IsFinite(minimumValidPixelRatio)
                        || minimumValidPixelRatio <= 0d
                        || minimumValidPixelRatio > 1d)
                    {
                        errors?.Add($"{label}: {MinimumValidPixelRatioParameter} must be greater than zero and no more than one.");
                    }
                }
                else
                {
                    if (!GetBool(step.Parameters, "USE_ROI", false)
                        || !TryParseRect(GetString(step.Parameters, "CvROI"), out _))
                    {
                        errors?.Add($"{label}: one enabled CvROI is required when {ConsumeParameter}=true.");
                    }

                    if (GetBool(step.Parameters, "USE_MULTI_ROI", false)
                        || GetBool(step.Parameters, "USE_MASKING", false))
                    {
                        errors?.Add($"{label}: translation-only fixture v1 supports one CvROI and does not transform multi-ROI or masks.");
                    }
                }

                if (!string.Equals(step.InputLayer, fixtureStep.InputLayer, StringComparison.OrdinalIgnoreCase))
                {
                    errors?.Add($"{label}: input layer '{step.InputLayer}' must match fixture source layer '{fixtureStep.InputLayer}'.");
                }

                if (!VisionPipelineNormalizer.IsBranchInputAllowed(step))
                {
                    warnings?.Add($"{label}: set {VisionPipelineNormalizer.AllowBranchInputParameter}=true to make the intentional fixture branch explicit.");
                }
            }
        }

        private static bool TryValidateEdgeProducer(VisionPipelineStep step, out string message)
        {
            if (!GetBool(step.Parameters, "USE_UNIQUE_MATCH_VALIDATION", false)
                || GetBool(step.Parameters, "USE_FIND_SCALE", false)
                || GetDouble(step.Parameters, ReferenceScaleParameter, 1d) != 1d
                || SameLayer(step.InputLayer, step.OutputLayer)
                || string.IsNullOrWhiteSpace(step.OutputLayer))
            {
                message = $"EdgeBasedMatching fixture '{step.Name}' requires USE_UNIQUE_MATCH_VALIDATION=true, USE_FIND_SCALE=false, "
                    + $"{ReferenceScaleParameter}=1 and a separate output layer.";
                return false;
            }

            message = string.Empty;
            return true;
        }

        private static void ValidateMeasurementFixture(VisionPipelineStep step, VisionPipelineStep producer, string label, ICollection<string> errors)
        {
            string toolType = VisionPipelineNormalizer.NormalizeToolType(producer.ToolType);
            if ((toolType is not ("matching" or "templatematching") && !IsEdgeMatchingProducer(toolType))
                || GetInt(producer.Parameters, "NUM_MATCH", 0) != 1)
            {
                errors?.Add($"{label}: a measurement fixture requires one earlier Matching or EdgeBasedMatching producer with NUM_MATCH=1.");
            }

            if (!SameLayer(step.InputLayer, producer.InputLayer)
                || SameLayer(producer.InputLayer, producer.OutputLayer)
                || SameLayer(step.InputLayer, step.OutputLayer)
                || SameLayer(producer.OutputLayer, step.OutputLayer))
            {
                errors?.Add($"{label}: matching and measurement must read the same source and write different non-source output layers.");
            }

            if (!VisionPipelineNormalizer.IsBranchInputAllowed(step))
            {
                errors?.Add($"{label}: a measurement fixture requires {VisionPipelineNormalizer.AllowBranchInputParameter}=true.");
            }

            if (GetDouble(producer.Parameters, ReferenceScaleParameter, 1d) != 1d
                || GetBool(producer.Parameters, "USE_FIND_SCALE", false))
            {
                errors?.Add($"{label}: a measurement fixture requires {ReferenceScaleParameter}=1 and USE_FIND_SCALE=false.");
            }

            if (step.Parameters.Keys.Any(key => string.Equals(key, ApplyModeParameter, StringComparison.OrdinalIgnoreCase)))
            {
                errors?.Add($"{label}: {ApplyModeParameter} is not supported for a measurement fixture.");
            }

            if (step.Parameters.Keys.Concat(producer.Parameters.Keys)
                .Any(key => key.StartsWith("FIXTURE_RUNTIME_", StringComparison.OrdinalIgnoreCase)))
            {
                errors?.Add($"{label}: FIXTURE_RUNTIME_* values are generated during execution and cannot be supplied in XML.");
            }
        }

        private static bool SameLayer(string left, string right) =>
            string.Equals(left, right, StringComparison.OrdinalIgnoreCase);

        internal static double NormalizeAngle(double angle)
        {
            while (angle > 180d)
            {
                angle -= 360d;
            }

            while (angle <= -180d)
            {
                angle += 360d;
            }

            return angle;
        }

        private static void AddFrameMetrics(IDictionary<string, double> metrics, VisionPipelineFixtureFrame frame)
        {
            if (metrics == null || frame == null)
            {
                return;
            }

            metrics[VisionPipelineKnownMetrics.FixtureCenterX] = frame.CurrentX;
            metrics[VisionPipelineKnownMetrics.FixtureCenterY] = frame.CurrentY;
            metrics[VisionPipelineKnownMetrics.FixtureAngle] = frame.CurrentAngle;
            metrics[VisionPipelineKnownMetrics.FixtureScale] = frame.CurrentScale;
            metrics[VisionPipelineKnownMetrics.FixtureOffsetX] = frame.OffsetX;
            metrics[VisionPipelineKnownMetrics.FixtureOffsetY] = frame.OffsetY;
            metrics[VisionPipelineKnownMetrics.FixtureAngleDelta] = frame.AngleDelta;
            metrics[VisionPipelineKnownMetrics.FixtureScaleRatio] = frame.ScaleRatio;
            if (frame.ReferenceImageWidth > 0 && frame.ReferenceImageHeight > 0)
            {
                metrics[VisionPipelineKnownMetrics.FixtureReferenceImageWidth] = frame.ReferenceImageWidth;
                metrics[VisionPipelineKnownMetrics.FixtureReferenceImageHeight] = frame.ReferenceImageHeight;
            }
        }

        private static void SetDouble(IDictionary<string, string> parameters, string key, double value)
        {
            parameters[key] = value.ToString("R", CultureInfo.InvariantCulture);
        }

        private static bool TryGetMetric(VisionToolResult result, string name, out double value)
        {
            value = 0d;
            if (result?.Metrics == null
                || string.IsNullOrWhiteSpace(name)
                || !result.Metrics.TryGetValue(name, out value))
            {
                return false;
            }

            return IsFinite(value);
        }

        private static bool TryResolveMatchingScale(
            VisionPipelineStep step,
            VisionToolOverlay overlay,
            out double scale,
            out string message)
        {
            scale = 1d;
            message = string.Empty;
            if (!GetBool(step.Parameters, "USE_FIND_SCALE", false))
            {
                return true;
            }

            double scaleMinimum = GetDouble(step.Parameters, "FIND_SCALE_MIN", 0.9d);
            double scaleMaximum = GetDouble(step.Parameters, "FIND_SCALE_MAX", 1.1d);
            double scaleStep = GetDouble(step.Parameters, "FIND_SCALE_STEP", 0.05d);
            if (!IsFinite(scaleMinimum)
                || !IsFinite(scaleMaximum)
                || !IsFinite(scaleStep)
                || scaleMinimum <= 0d
                || scaleMaximum < scaleMinimum
                || scaleStep <= 0d)
            {
                message = $"Fixture producer '{step.Name}' has an invalid Matching scale-search range.";
                return false;
            }

            string templatePath = GetString(step.Parameters, "PATTERN_PATH");
            if (string.IsNullOrWhiteSpace(templatePath))
            {
                templatePath = GetString(step.Parameters, "TemplatePath");
            }

            templatePath = VisionPipelineAppToolFactory.ResolveTemplatePath(templatePath);

            if (string.IsNullOrWhiteSpace(templatePath) || !File.Exists(templatePath))
            {
                message = $"Fixture producer '{step.Name}' cannot derive scale because its template path is unavailable.";
                return false;
            }

            using Mat template = Cv2.ImRead(templatePath, ImreadModes.Unchanged);
            if (template.Empty() || template.Width <= 0 || template.Height <= 0)
            {
                message = $"Fixture producer '{step.Name}' cannot derive scale from its template image.";
                return false;
            }

            double widthScale = overlay.Bounds.Width / template.Width;
            double heightScale = overlay.Bounds.Height / template.Height;
            double measuredScale = (widthScale + heightScale) / 2d;
            if (!IsFinite(measuredScale) || measuredScale <= 0d || Math.Abs(widthScale - heightScale) > 0.05d)
            {
                message = $"Fixture producer '{step.Name}' returned inconsistent uniform-scale geometry.";
                return false;
            }

            double candidateIndex = Math.Round((measuredScale - scaleMinimum) / scaleStep, MidpointRounding.AwayFromZero);
            double snappedScale = scaleMinimum + candidateIndex * scaleStep;
            snappedScale = Math.Max(scaleMinimum, Math.Min(scaleMaximum, snappedScale));
            if (Math.Abs(snappedScale - measuredScale) > Math.Max(0.03d, scaleStep))
            {
                message = $"Fixture producer '{step.Name}' scale geometry does not match its configured search grid.";
                return false;
            }

            scale = snappedScale;
            return true;
        }

        private static bool TryGetScaleRatioLimits(
            VisionPipelineStep step,
            out double minimum,
            out double maximum,
            out string message)
        {
            minimum = 0d;
            maximum = double.MaxValue;
            message = string.Empty;
            string minimumText = GetString(step?.Parameters, MinimumScaleRatioParameter);
            string maximumText = GetString(step?.Parameters, MaximumScaleRatioParameter);
            bool hasMinimum = !string.IsNullOrWhiteSpace(minimumText);
            bool hasMaximum = !string.IsNullOrWhiteSpace(maximumText);
            if (!hasMinimum && !hasMaximum)
            {
                return true;
            }

            if (!hasMinimum || !hasMaximum
                || !double.TryParse(minimumText, NumberStyles.Float, CultureInfo.InvariantCulture, out minimum)
                || !double.TryParse(maximumText, NumberStyles.Float, CultureInfo.InvariantCulture, out maximum)
                || !IsFinite(minimum)
                || !IsFinite(maximum)
                || minimum <= 0d
                || maximum < minimum)
            {
                message = $"set both {MinimumScaleRatioParameter} and {MaximumScaleRatioParameter} with 0 < minimum <= maximum.";
                return false;
            }

            return true;
        }

        private static VisionPipelineFixtureApplication Failure(VisionToolErrorCode errorCode, string message)
        {
            return new VisionPipelineFixtureApplication
            {
                Success = false,
                ErrorCode = errorCode,
                Message = message ?? string.Empty
            };
        }

        private static VisionPipelineStep CloneStep(VisionPipelineStep source)
        {
            VisionPipelineStep clone = new VisionPipelineStep
            {
                Name = source.Name,
                ToolType = source.ToolType,
                Enabled = source.Enabled,
                InputLayer = source.InputLayer,
                OutputLayer = source.OutputLayer,
                UseAcceptance = source.UseAcceptance,
                ExpectedSuccess = source.ExpectedSuccess,
                MaxElapsedMilliseconds = source.MaxElapsedMilliseconds,
                RequiredMessageText = source.RequiredMessageText,
                AcceptanceMetricName = source.AcceptanceMetricName,
                UseAcceptanceMetricMinimum = source.UseAcceptanceMetricMinimum,
                AcceptanceMetricMinimum = source.AcceptanceMetricMinimum,
                UseAcceptanceMetricMaximum = source.UseAcceptanceMetricMaximum,
                AcceptanceMetricMaximum = source.AcceptanceMetricMaximum
            };

            foreach (KeyValuePair<string, string> parameter in source.Parameters)
            {
                clone.Parameters[parameter.Key] = parameter.Value;
            }

            return clone;
        }

        private static bool TryGetRequiredDouble(
            VisionPipelineStep step,
            string key,
            out double value,
            out string message)
        {
            string text = GetString(step?.Parameters, key);
            if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && IsFinite(value))
            {
                message = string.Empty;
                return true;
            }

            message = $"Fixture producer '{step?.Name ?? "Step"}' requires numeric {key}.";
            return false;
        }

        private static void ValidateRequiredDouble(
            VisionPipelineStep step,
            string label,
            string key,
            ICollection<string> errors)
        {
            if (!TryGetRequiredDouble(step, key, out _, out _))
            {
                errors?.Add($"{label}: numeric {key} is required.");
            }
        }

        private static bool TryParseRect(string value, out Rect rect)
        {
            rect = default;
            string[] parts = (value ?? string.Empty).Split(',');
            if (parts.Length != 4
                || !int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int x)
                || !int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int y)
                || !int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out int width)
                || !int.TryParse(parts[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out int height))
            {
                return false;
            }

            rect = new Rect(x, y, width, height);
            return width > 0 && height > 0;
        }

        private static string FormatRect(Rect rect)
        {
            return string.Join(",", new[]
            {
                rect.X.ToString(CultureInfo.InvariantCulture),
                rect.Y.ToString(CultureInfo.InvariantCulture),
                rect.Width.ToString(CultureInfo.InvariantCulture),
                rect.Height.ToString(CultureInfo.InvariantCulture)
            });
        }

        private static int RoundToInt(double value)
        {
            return checked((int)Math.Round(value, MidpointRounding.AwayFromZero));
        }

        private static bool GetBool(IDictionary<string, string> parameters, string key, bool defaultValue)
        {
            string text = GetString(parameters, key);
            return bool.TryParse(text, out bool value) ? value : defaultValue;
        }

        private static int GetInt(IDictionary<string, string> parameters, string key, int defaultValue)
        {
            string text = GetString(parameters, key);
            return int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int value)
                ? value
                : defaultValue;
        }

        private static double GetDouble(IDictionary<string, string> parameters, string key, double defaultValue)
        {
            string text = GetString(parameters, key);
            return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double value)
                ? value
                : defaultValue;
        }

        private static string GetString(IDictionary<string, string> parameters, string key)
        {
            if (parameters == null || string.IsNullOrWhiteSpace(key))
            {
                return string.Empty;
            }

            foreach (KeyValuePair<string, string> parameter in parameters)
            {
                if (string.Equals(parameter.Key, key, StringComparison.OrdinalIgnoreCase))
                {
                    return parameter.Value?.Trim() ?? string.Empty;
                }
            }

            return string.Empty;
        }

        private static bool IsFinite(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }
    }
}
