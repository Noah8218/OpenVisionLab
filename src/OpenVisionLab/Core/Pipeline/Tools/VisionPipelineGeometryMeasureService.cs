using OpenVisionLab.Vision2D.Pipeline;
using OpenVisionLab.Vision2D.Result;
using OpenVisionLab.Vision2D.Tool;
using OpenCvSharp;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Threading;

namespace OpenVisionLab
{
    public enum GeometryMeasurementMode
    {
        PointPointDistance,
        PointLineDistance,
        SegmentSegmentDistance,
        LineLineDistance,
        LineLineAngle,
        LineLineIntersection,
        CircleSegmentClearance,
        LineCircleIntersection,
        CircleCircleIntersection,
        PointLineProjection,
        PointCircleProjection,
        PointArcProjection,
        FeatureRow,
        FitLine,
        FitCircle,
        FeatureLayout,
        FitEllipse,
        ContourDeviation,
        RadialProfile,
        ScalarCalculation,
        ResultFilter,
        ResultSort,
        ResultSet,
        ResultStatistics
    }

    internal static class VisionPipelineGeometryMeasureService
    {
        public const string ModeParameter = "MeasurementMode";
        public const string SourceStepAParameter = "SourceStepA";
        public const string SourceFeatureAParameter = "SourceFeatureA";
        public const string SourceStepBParameter = "SourceStepB";
        public const string SourceFeatureBParameter = "SourceFeatureB";
        public const string MaximumParallelAngleDeltaParameter = "MAX_PARALLEL_ANGLE_DELTA_DEG";
        public const string MaximumExtensionAParameter = "MAX_EXTENSION_A_PX";
        public const string MaximumExtensionBParameter = "MAX_EXTENSION_B_PX";
        public const string RequireResultInImageParameter = "REQUIRE_RESULT_IN_IMAGE";
        public const string ArcStartDegreesParameter = "ArcStartDegrees";
        public const string ArcSweepDegreesParameter = "ArcSweepDegrees";

        public static bool IsGeometryMeasure(string toolType)
        {
            string normalized = Normalize(toolType);
            return normalized == "geometrymeasure" || normalized == "geometricmeasurement";
        }

        internal static VisionPipelineGeometryKind GetRequiredSourceKind(GeometryMeasurementMode mode, bool sourceA) => mode switch
        {
            GeometryMeasurementMode.PointPointDistance => VisionPipelineGeometryKind.Point,
            GeometryMeasurementMode.PointLineDistance or GeometryMeasurementMode.PointLineProjection =>
                sourceA ? VisionPipelineGeometryKind.Point : VisionPipelineGeometryKind.Segment,
            GeometryMeasurementMode.CircleSegmentClearance =>
                sourceA ? VisionPipelineGeometryKind.Circle : VisionPipelineGeometryKind.Segment,
            GeometryMeasurementMode.LineCircleIntersection =>
                sourceA ? VisionPipelineGeometryKind.Segment : VisionPipelineGeometryKind.Circle,
            GeometryMeasurementMode.CircleCircleIntersection => VisionPipelineGeometryKind.Circle,
            GeometryMeasurementMode.PointCircleProjection or GeometryMeasurementMode.PointArcProjection =>
                sourceA ? VisionPipelineGeometryKind.Point : VisionPipelineGeometryKind.Circle,
            _ => VisionPipelineGeometryKind.Segment
        };

        internal static bool IsCircleIntersection(GeometryMeasurementMode mode) =>
            mode is GeometryMeasurementMode.LineCircleIntersection or GeometryMeasurementMode.CircleCircleIntersection;

        internal static bool IsFit(GeometryMeasurementMode mode) =>
            mode is GeometryMeasurementMode.FitLine or GeometryMeasurementMode.FitCircle or GeometryMeasurementMode.FitEllipse;

        internal static bool UsesPointCollection(GeometryMeasurementMode mode) =>
            mode is GeometryMeasurementMode.FeatureRow or GeometryMeasurementMode.FeatureLayout || IsFit(mode);

        internal static bool UsesPointCollection(VisionPipelineStep step) => IsGeometryMeasure(step?.ToolType)
            && TryGetMode(step, out GeometryMeasurementMode mode) && UsesPointCollection(mode);

        internal static bool UsesSingleSource(VisionPipelineStep step) => IsGeometryMeasure(step?.ToolType)
            && TryGetMode(step, out var mode) && (UsesPointCollection(mode)
                || mode is GeometryMeasurementMode.ResultFilter or GeometryMeasurementMode.ResultSort or GeometryMeasurementMode.ResultStatistics);

        internal static bool TryGetMode(VisionPipelineStep step, out GeometryMeasurementMode mode) =>
            Enum.TryParse(step?.Parameters.FirstOrDefault(parameter =>
                string.Equals(parameter.Key, ModeParameter, StringComparison.OrdinalIgnoreCase)).Value, true, out mode)
            && Enum.IsDefined(mode);

        internal static string GetPointCollectionSourceError(VisionPipelineStep step, IReadOnlyList<VisionPipelineStep> earlierEnabled) =>
            VisionPipelinePointCollection.IsValidSource(step, earlierEnabled) ? null : PointCollectionSourceMessage(step);

        internal static string PointCollectionSourceMessage(VisionPipelineStep step) => VisionPipelineFeatureRowService.IsFeatureRow(step)
            ? OpenVisionLanguageService.T("Workbench.FeatureRow.InvalidSource") : Message("PointListSource");

        internal static bool UsesObservedGeometry(GeometryMeasurementMode mode) =>
            IsCircleIntersection(mode)
            || mode is GeometryMeasurementMode.PointLineProjection or GeometryMeasurementMode.PointCircleProjection
                or GeometryMeasurementMode.PointArcProjection;

        internal static bool TryGetArcAngles(
            IDictionary<string, string> parameters, out double startDegrees, out double sweepDegrees, out string error)
        {
            startDegrees = GetDouble(parameters, ArcStartDegreesParameter, double.NaN);
            sweepDegrees = GetDouble(parameters, ArcSweepDegreesParameter, double.NaN);
            if (!IsFinite(startDegrees))
            {
                error = Message("ArcStartInvalid");
                return false;
            }

            if (!IsFinite(sweepDegrees) || sweepDegrees == 0D || Math.Abs(sweepDegrees) > 360D)
            {
                error = Message("ArcSweepInvalid");
                return false;
            }

            error = string.Empty;
            return true;
        }

        public static VisionToolResult Execute(
            VisionPipelineStep step,
            Mat input,
            VisionPipelineRunResult runResult) => Execute(step, input, runResult, null, default);

        internal static VisionToolResult Execute(
            VisionPipelineStep step,
            Mat input,
            VisionPipelineRunResult runResult,
            VisionPipelinePlanarMeasurementRun planarRun,
            VisionPipelineSourceFrameId inputFrame,
            CancellationToken token = default)
        {
            Stopwatch stopwatch = Stopwatch.StartNew();
            if (step == null || input == null || input.Empty())
            {
                return VisionToolResult.Failed(
                    VisionToolErrorCode.InputImageInvalid,
                    "GeometryMeasure input image is empty.",
                    stopwatch.Elapsed);
            }

            bool hasMode = TryGetMode(step, out GeometryMeasurementMode mode);
            if (hasMode && VisionPipelineResultSeries.IsMode(mode))
            {
                return VisionPipelineResultSeries.Execute(step, input, runResult, inputFrame, mode, token);
            }
            if (hasMode && mode == GeometryMeasurementMode.ScalarCalculation)
            {
                return VisionPipelineScalarCalculation.Execute(step, input, runResult);
            }
            if (hasMode && mode == GeometryMeasurementMode.FeatureLayout)
            {
                return VisionPipelineFeatureLayoutService.Execute(step, input, runResult, inputFrame, token);
            }
            if (hasMode && mode == GeometryMeasurementMode.FitEllipse)
            {
                return VisionPipelineEllipseMeasureService.Execute(step, input, runResult, inputFrame, token);
            }
            if (hasMode && VisionPipelinePairedProfile.IsMode(mode))
            {
                return VisionPipelinePairedProfile.Execute(step, input, runResult, inputFrame, token);
            }
            if (hasMode && IsFit(mode)) { return ExecuteFit(step, input, runResult, inputFrame, mode, stopwatch, token); }

            Mat resultImage = CreateColor(input);
            Dictionary<string, double> metrics = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase)
            {
                [VisionPipelineKnownMetrics.ResultCount] = 0D
            };
            List<VisionToolOverlay> overlays = new List<VisionToolOverlay>();

            if (!hasMode)
            {
                return Fail(resultImage, stopwatch, $"GeometryMeasure '{ModeParameter}' is missing or invalid.", metrics, overlays);
            }

            bool arcMode = mode == GeometryMeasurementMode.PointArcProjection;
            (double StartDegrees, double SweepDegrees) arc = default;
            if (arcMode && !TryGetArcAngles(step.Parameters, out arc.StartDegrees, out arc.SweepDegrees, out string arcError))
            {
                return Fail(resultImage, stopwatch, arcError, metrics, overlays, includeReasonInImage: false);
            }

            bool sourceAResolved = TryResolve(step, input, runResult, inputFrame, SourceStepAParameter, SourceFeatureAParameter,
                out VisionPipelineGeometryFeatureResult a, out VisionToolResult sourceA, out string sourceAError);
            bool sourceBResolved = TryResolve(step, input, runResult, inputFrame, SourceStepBParameter, SourceFeatureBParameter,
                out VisionPipelineGeometryFeatureResult b, out VisionToolResult sourceB, out string sourceBError);
            if (!sourceAResolved || !sourceBResolved)
            {
                string reason = string.IsNullOrWhiteSpace(sourceAError) ? sourceBError : sourceAError;
                if ((!sourceAResolved && sourceA is VisionPipelineFeatureRowService.Result or VisionPipelineFeatureLayoutService.Result)
                    || (!sourceBResolved && sourceB is VisionPipelineFeatureRowService.Result or VisionPipelineFeatureLayoutService.Result))
                {
                    return Ng(resultImage, stopwatch, reason, metrics, overlays, includeReasonInImage: false);
                }
                return Fail(resultImage, stopwatch, reason, metrics, overlays);
            }

            bool observedMode = UsesObservedGeometry(mode);
            if (observedMode && inputFrame.RunId != Guid.Empty
                && (!VisionPipelineGeometryFeatureStore.UsesFrame(sourceA, inputFrame)
                    || !VisionPipelineGeometryFeatureStore.UsesFrame(sourceB, inputFrame)))
            {
                return Fail(resultImage, stopwatch, Message("WrongFrame"), metrics, overlays, includeReasonInImage: false);
            }

            DrawFeature(resultImage, a, new Scalar(0, 255, 255), "A");
            DrawFeature(resultImage, b, new Scalar(255, 255, 0), "B");
            if (arcMode && b.Kind == VisionPipelineGeometryKind.Circle)
            {
                DrawArc(resultImage, b, arc.StartDegrees, arc.SweepDegrees);
            }
            AddFeatureOverlay(overlays, a, "Source A");
            AddFeatureOverlay(overlays, b, "Source B");

            if (!TryMeasure(step, input, mode, a, b, arc, out Measurement measurement, out string error, out bool notMeasured))
            {
                if (notMeasured)
                {
                    // 기존 모드에서 게이트로 거절한 중간 값도 검토할 수 있도록 남깁니다.
                    foreach (KeyValuePair<string, double> metric in measurement.Metrics)
                    {
                        metrics[metric.Key] = metric.Value;
                    }

                    return Ng(resultImage, stopwatch, error, metrics, overlays, includeReasonInImage: !observedMode);
                }

                return Fail(resultImage, stopwatch, error, metrics, overlays);
            }

            if (measurement.HasConstruction)
            {
                Cv2.Line(resultImage, ToPoint(measurement.Start), ToPoint(measurement.End), new Scalar(255, 0, 255), 2, LineTypes.AntiAlias);
                Cv2.DrawMarker(resultImage, ToPoint(measurement.Start), new Scalar(0, 255, 0), MarkerTypes.Cross, 15, 2);
                Cv2.DrawMarker(resultImage, ToPoint(measurement.End), new Scalar(0, 255, 0), MarkerTypes.Cross, 15, 2);
                overlays.Add(new VisionToolOverlay
                {
                    Kind = VisionToolOverlayKind.Line,
                    Label = "Geometry construction",
                    Start = ToPointF(measurement.Start),
                    End = ToPointF(measurement.End),
                    Center = ToPointF(new Point2d(
                        (measurement.Start.X + measurement.End.X) / 2D,
                        (measurement.Start.Y + measurement.End.Y) / 2D))
                });
            }

            if (observedMode && measurement.HasConstruction)
            {
                overlays.Add(new VisionToolOverlay
                {
                    Kind = VisionToolOverlayKind.Point,
                    Label = Message("ProjectionFoot"),
                    Center = ToPointF(measurement.End)
                });
            }

            foreach ((string name, Point2d point) in measurement.Intersections)
            {
                Scalar color = new Scalar(0, 255, 0);
                Cv2.DrawMarker(resultImage, ToPoint(point), color, MarkerTypes.Cross, 21, 3);
                if (observedMode)
                {
                    Cv2.PutText(resultImage, name.Substring(name.Length - 1), ToPoint(point) + new OpenCvSharp.Point(8, -8),
                        HersheyFonts.HersheySimplex, 0.5D, color, 1, LineTypes.AntiAlias);
                }
                overlays.Add(new VisionToolOverlay
                {
                    Kind = VisionToolOverlayKind.Point,
                    Label = observedMode ? Message(name) : name,
                    Center = ToPointF(point)
                });
            }

            foreach (KeyValuePair<string, double> metric in measurement.Metrics)
            {
                metrics[metric.Key] = metric.Value;
            }
            int resultCount = Math.Max(1, measurement.Intersections.Count);
            metrics[VisionPipelineKnownMetrics.ResultCount] = resultCount;

            string primary = measurement.PrimaryMetricName;
            double primaryValue = metrics.TryGetValue(primary, out double value) ? value : 0D;
            string unit = primary.IndexOf("Angle", StringComparison.OrdinalIgnoreCase) >= 0 ? "deg" : "px";
            string text;
            if (mode == GeometryMeasurementMode.LineLineIntersection)
            {
                text = $"PASS Intersection X={metrics[VisionPipelineKnownMetrics.IntersectionX]:0.###} Y={metrics[VisionPipelineKnownMetrics.IntersectionY]:0.###} extA={metrics[VisionPipelineKnownMetrics.GeometryExtensionAPx]:0.###} extB={metrics[VisionPipelineKnownMetrics.GeometryExtensionBPx]:0.###}px";
            }
            else if (observedMode)
            {
                bool intersectionMode = IsCircleIntersection(mode);
                string annotation = intersectionMode ? "# " + resultCount.ToString(CultureInfo.InvariantCulture)
                    : primaryValue.ToString("0.###", CultureInfo.InvariantCulture) + " px";
                DrawStatus(resultImage, annotation, true);
                text = intersectionMode ? Message("IntersectionCount", resultCount) : Message("ProjectedDistance", primaryValue);
            }
            else
            {
                text = $"PASS {mode}: {primaryValue.ToString("0.###", CultureInfo.InvariantCulture)} {unit}";
            }
            if (!observedMode) DrawStatus(resultImage, text, true);

            VisionToolResult result = VisionToolResult.Passed(resultImage, stopwatch.Elapsed, metrics, overlays);
            result.Message = planarRun == null ? text : text + " "
                + planarRun.PublishDistance(step, mode, inputFrame, a, b, sourceA, sourceB, result);
            VisionPipelineGeometryFeatureStore.Set(result, CreateOutputs(step, input, measurement));
            return result;
        }

        private static VisionToolResult ExecuteFit(VisionPipelineStep step, Mat input, VisionPipelineRunResult run,
            VisionPipelineSourceFrameId frame, GeometryMeasurementMode mode, Stopwatch timer, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            if (!VisionPipelinePointCollection.TryResolve(step, run, frame, out var collection))
            {
                return VisionPipelineJudgment.Ng(PointCollectionSourceMessage(step), timer.Elapsed, input.Clone());
            }

            Point2d[] points = collection.Select(item => item.Value).ToArray();
            VisionPipelineGeometryFeatureResult fit = mode == GeometryMeasurementMode.FitLine
                ? FitLine(step, input, points) : FitCircle(step, input, points, token);
            token.ThrowIfCancellationRequested();
            if (fit == null || !TryValidateFeatureGeometry(fit, input.Width, input.Height, out _))
            {
                return VisionPipelineJudgment.Ng(Message(mode == GeometryMeasurementMode.FitLine ? "FitLineInvalid" : "FitCircleInvalid"),
                    timer.Elapsed, input.Clone());
            }

            Mat image = CreateColor(input);
            DrawFeature(image, fit, new Scalar(0, 255, 0), fit.FeatureName);
            var overlays = new List<VisionToolOverlay>();
            AddFeatureOverlay(overlays, fit, fit.FeatureName);
            var metrics = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase)
            {
                [VisionPipelineKnownMetrics.ResultCount] = 1D
            };
            VisionToolResult result = VisionToolResult.Passed(image, timer.Elapsed, metrics, overlays);
            result.Message = Message("Mode." + mode);
            if (fit.Kind == VisionPipelineGeometryKind.Circle)
            {
                result.Metrics[VisionPipelineKnownMetrics.CircleCenterX] = fit.CenterX;
                result.Metrics[VisionPipelineKnownMetrics.CircleCenterY] = fit.CenterY;
                result.Metrics[VisionPipelineKnownMetrics.CircleRadiusPx] = fit.RadiusPx;
                result.Metrics[VisionPipelineKnownMetrics.CircleDiameterPx] = 2D * fit.RadiusPx;
                result.Metrics[VisionPipelineKnownMetrics.CircleSupportCount] = fit.SupportCount;
                result.Metrics[VisionPipelineKnownMetrics.CircleFitResidualPx] = fit.FitResidualPx;
                VisionPipelineGeometryFeatureStore.Set(result, new[] { fit, VisionPipelineGeometryFeatureCaptureService.CreateCenter(fit) });
            }
            else
            {
                VisionPipelineGeometryFeatureStore.Set(result, new[] { fit });
            }
            return result;
        }

        private static VisionPipelineGeometryFeatureResult FitLine(VisionPipelineStep step, Mat input, Point2d[] points)
        {
            OrthogonalLineFit fit = OrthogonalLineFit.Evaluate(points);
            if (fit.Status != OrthogonalLineFitStatus.Fitted
                || !VisionPipelineGeometryFeatureCaptureService.TryGetSupportedEndpoints(fit.Line, out Point2d start, out Point2d end))
            {
                return null;
            }

            double residual = Math.Sqrt(fit.Points.Average(point =>
            {
                double distance = point.SignedResidualPixels.GetValueOrDefault();
                return distance * distance;
            }));
            return double.IsFinite(residual)
                ? VisionPipelineGeometryFeatureCaptureService.CreateSegment(step, input, start, end, points.Length, 1D, residual)
                : null;
        }

        private static VisionPipelineGeometryFeatureResult FitCircle(VisionPipelineStep step, Mat input, Point2d[] points,
            CancellationToken token)
        {
            if (points.Length < 3) { return null; }
            ConcentricCircleFit fit = ConcentricCircleFit.Evaluate(new[] { (IReadOnlyList<Point2d>)points }, cancellationToken: token);
            if (fit.Status != "Fitted" || fit.Center is not Point2d center || fit.Rings[0].Radius is not double radius
                || radius <= 0D || radius > int.MaxValue || fit.Rings[0].RmsResidual is not double residual)
            {
                return null;
            }

            return VisionPipelineGeometryFeatureCaptureService.CreateCircle(step, input, center, radius, points.Length, 1D, residual);
        }

        private static bool TryResolve(
            VisionPipelineStep consumer,
            Mat input,
            VisionPipelineRunResult runResult,
            VisionPipelineSourceFrameId inputFrame,
            string stepKey,
            string featureKey,
            out VisionPipelineGeometryFeatureResult feature,
            out VisionToolResult producer,
            out string error)
        {
            feature = null;
            producer = null;
            string sourceStep = GetString(consumer.Parameters, stepKey);
            string featureName = GetString(consumer.Parameters, featureKey);
            if (string.IsNullOrWhiteSpace(sourceStep) || string.IsNullOrWhiteSpace(featureName))
            {
                error = $"GeometryMeasure requires {stepKey} and {featureKey}.";
                return false;
            }

            List<VisionPipelineStepResult> matches = (runResult?.StepResults ?? new List<VisionPipelineStepResult>())
                .Where(item => item?.Step?.Enabled == true
                    && string.Equals(item.Step.Name, sourceStep, StringComparison.OrdinalIgnoreCase))
                .ToList();
            if (matches.Count != 1)
            {
                error = matches.Count == 0
                    ? $"Geometry source Step '{sourceStep}' is not an earlier enabled Step in this run."
                    : $"Geometry source Step '{sourceStep}' is ambiguous ({matches.Count} earlier Steps).";
                return false;
            }

            VisionPipelineStepResult source = matches[0];
            if (source.Skipped || source.ToolResult?.Success != true || !source.AcceptancePassed)
            {
                error = $"Geometry source Step '{sourceStep}' did not pass its execution and acceptance gates.";
                return false;
            }

            if (inputFrame.RunId != Guid.Empty && VisionPipelineGeometryFeatureCatalog.RequiresCurrentFrame(source.Step, featureName)
                && !VisionPipelineGeometryFeatureStore.UsesFrame(source.ToolResult, inputFrame))
            {
                error = Message("WrongFrame");
                return false;
            }

            List<VisionPipelineGeometryFeatureResult> featureMatches = VisionPipelineGeometryFeatureStore.Get(source.ToolResult)
                .Where(item => string.Equals(item.FeatureName, featureName, StringComparison.OrdinalIgnoreCase))
                .ToList();
            if (featureMatches.Count != 1)
            {
                if (source.ToolResult is VisionPipelineFeatureLayoutService.Result layout
                    && layout.Layout.Sites.Values.FirstOrDefault(site =>
                        string.Equals(site.Id, featureName, StringComparison.OrdinalIgnoreCase)) is FeatureLayoutSite siteResult)
                {
                    producer = layout;
                    error = Message("LayoutSiteUnavailable", featureName, siteResult.Status);
                    return false;
                }
                if (source.ToolResult is VisionPipelineFeatureRowService.Result row
                    && featureName.StartsWith("Site", StringComparison.OrdinalIgnoreCase)
                    && int.TryParse(featureName.Substring(4), out int site) && site > 0 && site <= row.Row.Sites.Count)
                {
                    producer = row;
                    error = string.Format(CultureInfo.CurrentCulture, OpenVisionLanguageService.T("Workbench.FeatureRow.Unavailable"),
                        featureName, row.Row.Sites[site - 1].Status);
                    return false;
                }
                error = featureMatches.Count == 0
                    ? $"Geometry feature '{sourceStep}/{featureName}' was not produced in this run."
                    : $"Geometry feature '{sourceStep}/{featureName}' is ambiguous.";
                return false;
            }

            feature = featureMatches[0];
            if (!string.Equals(feature.CoordinateLayer, consumer.InputLayer, StringComparison.OrdinalIgnoreCase)
                || feature.ImageWidth != input.Width
                || feature.ImageHeight != input.Height)
            {
                error = $"Geometry feature '{sourceStep}/{featureName}' uses coordinate frame '{feature.CoordinateLayer}' {feature.ImageWidth}x{feature.ImageHeight}, but GeometryMeasure input is '{consumer.InputLayer}' {input.Width}x{input.Height}.";
                feature = null;
                return false;
            }

            if (!TryValidateFeatureGeometry(feature, input.Width, input.Height, out string geometryError))
            {
                error = $"Geometry feature '{sourceStep}/{featureName}' is invalid: {geometryError}";
                feature = null;
                return false;
            }

            producer = source.ToolResult;
            error = string.Empty;
            return true;
        }

        private static bool TryValidateFeatureGeometry(
            VisionPipelineGeometryFeatureResult feature,
            int imageWidth,
            int imageHeight,
            out string error)
        {
            bool IsInside(double x, double y) =>
                IsFinite(x) && IsFinite(y)
                && x >= 0D && y >= 0D
                && x < imageWidth && y < imageHeight;

            if (feature == null)
            {
                error = "the feature row is missing.";
                return false;
            }

            switch (feature.Kind)
            {
                case VisionPipelineGeometryKind.Point:
                    if (!IsInside(feature.CenterX, feature.CenterY))
                    {
                        error = "point coordinates must be finite and inside the recorded image.";
                        return false;
                    }
                    break;
                case VisionPipelineGeometryKind.Segment:
                    if (!IsInside(feature.X1, feature.Y1) || !IsInside(feature.X2, feature.Y2))
                    {
                        error = "segment endpoints must be finite and inside the recorded image.";
                        return false;
                    }
                    if (Distance(new Point2d(feature.X1, feature.Y1), new Point2d(feature.X2, feature.Y2)) <= 1e-9)
                    {
                        error = "segment length must be greater than zero.";
                        return false;
                    }
                    break;
                case VisionPipelineGeometryKind.Circle:
                    if (!IsInside(feature.CenterX, feature.CenterY)
                        || !IsFinite(feature.RadiusPx)
                        || feature.RadiusPx <= 0D)
                    {
                        error = "circle center must be finite and inside the recorded image, and radius must be positive.";
                        return false;
                    }
                    break;
                default:
                    error = $"unsupported feature kind '{feature.Kind}'.";
                    return false;
            }

            error = string.Empty;
            return true;
        }

        private static bool TryMeasure(
            VisionPipelineStep step,
            Mat input,
            GeometryMeasurementMode mode,
            VisionPipelineGeometryFeatureResult a,
            VisionPipelineGeometryFeatureResult b,
            (double StartDegrees, double SweepDegrees) arc,
            out Measurement measurement,
            out string error,
            out bool notMeasured)
        {
            // notMeasured=true는 측정 게이트 미달이나 새 모드에서 반환할 교차점 또는 투영점이 없는 NG입니다.
            measurement = new Measurement();
            error = string.Empty;
            notMeasured = false;
            if (!RequireKinds(a, b, GetRequiredSourceKind(mode, true), GetRequiredSourceKind(mode, false), out error)) return false;
            Point2d aPoint = PointOf(a);
            Point2d bPoint = PointOf(b);
            Point2d aStart = new Point2d(a.X1, a.Y1);
            Point2d aEnd = new Point2d(a.X2, a.Y2);
            Point2d bStart = new Point2d(b.X1, b.Y1);
            Point2d bEnd = new Point2d(b.X2, b.Y2);

            switch (mode)
            {
                case GeometryMeasurementMode.PointPointDistance:
                    measurement.SetDistance(aPoint, bPoint, Distance(aPoint, bPoint));
                    break;
                case GeometryMeasurementMode.PointLineDistance:
                    Point2d pointProjection = ProjectInfinite(aPoint, bStart, bEnd);
                    measurement.SetDistance(aPoint, pointProjection, Distance(aPoint, pointProjection));
                    break;
                case GeometryMeasurementMode.SegmentSegmentDistance:
                    ClosestSegmentPoints(aStart, aEnd, bStart, bEnd, out Point2d closestA, out Point2d closestB);
                    measurement.SetDistance(closestA, closestB, Distance(closestA, closestB));
                    break;
                case GeometryMeasurementMode.LineLineDistance:
                    double parallelDelta = UndirectedAngleDelta(aStart, aEnd, bStart, bEnd);
                    double maximumDelta = GetDouble(step.Parameters, MaximumParallelAngleDeltaParameter, 2D);
                    if (parallelDelta > maximumDelta)
                    {
                        measurement.Metrics[VisionPipelineKnownMetrics.GeometryParallelDeltaDeg] = parallelDelta;
                        error = $"LineLineDistance requires near-parallel segments. Angle delta {parallelDelta:0.###} deg exceeds {maximumDelta:0.###} deg.";
                        notMeasured = true;
                        return false;
                    }
                    Point2d aMid = Midpoint(aStart, aEnd);
                    Point2d lineProjection = ProjectInfinite(aMid, bStart, bEnd);
                    measurement.SetDistance(aMid, lineProjection, Distance(aMid, lineProjection));
                    measurement.Metrics[VisionPipelineKnownMetrics.GeometryParallelDeltaDeg] = parallelDelta;
                    break;
                case GeometryMeasurementMode.LineLineAngle:
                    measurement.PrimaryMetricName = VisionPipelineKnownMetrics.GeometryAngleDeg;
                    measurement.Metrics[measurement.PrimaryMetricName] = UndirectedAngleDelta(aStart, aEnd, bStart, bEnd);
                    measurement.HasConstruction = false;
                    break;
                case GeometryMeasurementMode.LineLineIntersection:
                    if (!TryIntersectInfinite(aStart, aEnd, bStart, bEnd, out Point2d intersection))
                    {
                        // 평행선은 교점이 없어 결과를 만들 수 없는 오류입니다.
                        error = "LineLineIntersection requires non-parallel source segments.";
                        return false;
                    }
                    double extensionA = ExtensionDistance(intersection, aStart, aEnd);
                    double extensionB = ExtensionDistance(intersection, bStart, bEnd);
                    double maximumExtensionA = GetDouble(step.Parameters, MaximumExtensionAParameter, 100D);
                    double maximumExtensionB = GetDouble(step.Parameters, MaximumExtensionBParameter, 100D);
                    // 아래 게이트에서 NG가 되면 운영자가 교점 위치와 연장 거리를 볼 수 있도록 먼저 기록합니다.
                    measurement.Metrics[VisionPipelineKnownMetrics.IntersectionX] = intersection.X;
                    measurement.Metrics[VisionPipelineKnownMetrics.IntersectionY] = intersection.Y;
                    measurement.Metrics[VisionPipelineKnownMetrics.GeometryExtensionAPx] = extensionA;
                    measurement.Metrics[VisionPipelineKnownMetrics.GeometryExtensionBPx] = extensionB;
                    if (extensionA > maximumExtensionA || extensionB > maximumExtensionB)
                    {
                        error = $"LineLineIntersection extension is out of bounds. A={extensionA:0.###}/{maximumExtensionA:0.###}px, B={extensionB:0.###}/{maximumExtensionB:0.###}px.";
                        notMeasured = true;
                        return false;
                    }
                    if (GetBool(step.Parameters, RequireResultInImageParameter, true)
                        && (intersection.X < 0D || intersection.Y < 0D || intersection.X >= input.Width || intersection.Y >= input.Height))
                    {
                        error = $"LineLineIntersection ({intersection.X:0.###}, {intersection.Y:0.###}) is outside the current image.";
                        notMeasured = true;
                        return false;
                    }
                    if (GetBool(step.Parameters, "USE_ROI", false))
                    {
                        // 결과 ROI 자체가 잘못된 경우는 설정 값 오류라 NG가 아닌 오류로 남깁니다.
                        if (!TryGetRect(step.Parameters, "CvROI", out Rect resultRoi))
                        {
                            error = "LineLineIntersection requires a valid CvROI when USE_ROI=true.";
                            return false;
                        }
                        if (!resultRoi.Contains(ToPoint(intersection)))
                        {
                            error = $"LineLineIntersection ({intersection.X:0.###}, {intersection.Y:0.###}) is outside the reviewed result ROI.";
                            notMeasured = true;
                            return false;
                        }
                    }
                    measurement.Intersections.Add(("Intersection", intersection));
                    measurement.PrimaryMetricName = VisionPipelineKnownMetrics.IntersectionX;
                    measurement.Metrics[VisionPipelineKnownMetrics.IntersectionX] = intersection.X;
                    measurement.Metrics[VisionPipelineKnownMetrics.IntersectionY] = intersection.Y;
                    measurement.Metrics[VisionPipelineKnownMetrics.GeometryExtensionAPx] = extensionA;
                    measurement.Metrics[VisionPipelineKnownMetrics.GeometryExtensionBPx] = extensionB;
                    measurement.HasConstruction = false;
                    break;
                case GeometryMeasurementMode.CircleSegmentClearance:
                    Point2d nearest = ProjectFinite(aPoint, bStart, bEnd);
                    double centerDistance = Distance(aPoint, nearest);
                    if (centerDistance <= 1e-9)
                    {
                        // 중심이 선분 위에 있으면 간격의 방향을 정할 수 없어 결과를 만들 수 없는 오류입니다.
                        error = "CircleSegmentClearance is undefined because the circle center lies on the segment.";
                        return false;
                    }
                    Point2d radial = new Point2d(
                        aPoint.X + (nearest.X - aPoint.X) * a.RadiusPx / centerDistance,
                        aPoint.Y + (nearest.Y - aPoint.Y) * a.RadiusPx / centerDistance);
                    measurement.Start = radial;
                    measurement.End = nearest;
                    measurement.HasConstruction = true;
                    measurement.PrimaryMetricName = VisionPipelineKnownMetrics.GeometrySignedClearancePx;
                    measurement.Metrics[measurement.PrimaryMetricName] = centerDistance - a.RadiusPx;
                    break;
                case GeometryMeasurementMode.LineCircleIntersection:
                    IReadOnlyList<LineCircleIntersection2D> lineHits = ObservedLine2D.FromSegment(aStart, aEnd)?.IntersectCircle(bPoint, b.RadiusPx);
                    Point2d[] observedHits = lineHits?.Where(hit => !hit.OutsideObservedSegment).Select(hit => hit.Point).ToArray();
                    if (lineHits?.Count > 0 && observedHits.Length == 0)
                    {
                        error = Message("IntersectionOutsideSegment");
                        notMeasured = true;
                        return false;
                    }
                    notMeasured = !TrySetIntersections(observedHits, input, measurement, out error);
                    return !notMeasured;
                case GeometryMeasurementMode.CircleCircleIntersection:
                    CircleIntersection2D circleHits = CircleIntersection2D.Intersect(aPoint, a.RadiusPx, bPoint, b.RadiusPx);
                    if (circleHits.Kind == CircleIntersectionKind.Coincident)
                    {
                        error = Message("CoincidentCircles");
                        notMeasured = true;
                        return false;
                    }
                    notMeasured = !TrySetIntersections(circleHits.Points, input, measurement, out error);
                    return !notMeasured;
                case GeometryMeasurementMode.PointLineProjection:
                    LineProjection2D? lineFoot = ObservedLine2D.FromSegment(bStart, bEnd)?.Project(aPoint);
                    if (lineFoot?.OutsideObservedSegment == true)
                    {
                        error = Message("ProjectionOutsideSegment");
                        notMeasured = true;
                        return false;
                    }
                    notMeasured = !TrySetProjection(aPoint, lineFoot?.Foot, Math.Abs(lineFoot?.SignedDistance ?? double.NaN), input, measurement, out error);
                    return !notMeasured;
                case GeometryMeasurementMode.PointCircleProjection:
                case GeometryMeasurementMode.PointArcProjection:
                    bool arcMode = mode == GeometryMeasurementMode.PointArcProjection;
                    CircleProjection2D circleFoot = arcMode
                        ? CircleProjection2D.OnArc(aPoint, bPoint, b.RadiusPx, arc.StartDegrees, arc.SweepDegrees)
                        : CircleProjection2D.OnCircle(aPoint, bPoint, b.RadiusPx);
                    if (circleFoot.Kind == CircleProjectionKind.AtCenter)
                    {
                        error = Message("ProjectionAtCenter");
                        notMeasured = true;
                        return false;
                    }
                    if (arcMode && (circleFoot.Kind == CircleProjectionKind.EquidistantEndpoints
                        || ((circleFoot.Kind is CircleProjectionKind.ClampedStart or CircleProjectionKind.ClampedEnd)
                            && AreClampedArcEndpointsIndistinguishable(aPoint, bPoint, b.RadiusPx, arc, circleFoot))))
                    {
                        error = Message("EquidistantArcEndpoints");
                        notMeasured = true;
                        return false;
                    }
                    notMeasured = !TrySetProjection(aPoint, circleFoot.Points.Count == 1 ? circleFoot.Points[0] : (Point2d?)null,
                        circleFoot.Distance ?? double.NaN, input, measurement, out error);
                    if (arcMode && !notMeasured)
                    {
                        measurement.Metrics[VisionPipelineKnownMetrics.ArcEndpoint] = circleFoot.Kind switch
                        {
                            CircleProjectionKind.Start or CircleProjectionKind.ClampedStart => 1D,
                            CircleProjectionKind.End or CircleProjectionKind.ClampedEnd => 2D,
                            _ => 0D
                        };
                    }
                    return !notMeasured;
                default:
                    error = $"Unsupported GeometryMeasure mode '{mode}'.";
                    return false;
            }

            return measurement.Metrics.Values.All(IsFinite);
        }

        private static bool AreClampedArcEndpointsIndistinguishable(
            Point2d point, Point2d center, double radius, (double StartDegrees, double SweepDegrees) arc, CircleProjection2D projection)
        {
            // Ignore fitted-circle roundoff when it is the only difference between the endpoint distances.
            const double distanceTolerancePx = 1e-9;
            double otherAngle = Math.IEEERemainder(arc.StartDegrees, 360D);
            if (projection.Kind == CircleProjectionKind.ClampedStart) otherAngle += arc.SweepDegrees;
            double radians = Math.IEEERemainder(otherAngle, 360D) * (Math.PI / 180D);
            (double sin, double cos) = Math.SinCos(radians);
            Point2d sourceOffset = new Point2d(point.X - center.X, point.Y - center.Y);
            Point2d otherOffset = new Point2d(radius * cos, radius * sin);
            double otherDistance = Distance(sourceOffset, otherOffset);
            return Math.Abs(projection.Distance.GetValueOrDefault(double.NaN) - otherDistance) <= distanceTolerancePx;
        }

        private static bool TrySetIntersections(IReadOnlyList<Point2d> candidates, Mat input, Measurement measurement, out string error)
        {
            if (candidates == null || candidates.Count == 0)
            {
                error = Message("NoIntersection");
                return false;
            }

            Point2d[] points = candidates.Where(point => IsInImage(point, input))
                .OrderBy(point => point.X).ThenBy(point => point.Y).ToArray();
            if (points.Length == 0)
            {
                error = Message("IntersectionsOutsideImage");
                return false;
            }

            measurement.PrimaryMetricName = VisionPipelineKnownMetrics.ResultCount;
            measurement.Intersections.Add(("Intersection1", points[0]));
            measurement.Metrics[VisionPipelineKnownMetrics.Intersection1X] = points[0].X;
            measurement.Metrics[VisionPipelineKnownMetrics.Intersection1Y] = points[0].Y;
            if (points.Length == 2)
            {
                measurement.Intersections.Add(("Intersection2", points[1]));
                measurement.Metrics[VisionPipelineKnownMetrics.Intersection2X] = points[1].X;
                measurement.Metrics[VisionPipelineKnownMetrics.Intersection2Y] = points[1].Y;
            }

            error = string.Empty;
            return true;
        }

        private static bool TrySetProjection(Point2d point, Point2d? foot, double distance, Mat input, Measurement measurement, out string error)
        {
            if (!foot.HasValue || !IsFinite(distance))
            {
                error = Message("NoProjection");
                return false;
            }

            if (!IsInImage(foot.Value, input))
            {
                error = Message("ProjectionOutsideImage");
                return false;
            }

            measurement.SetDistance(point, foot.Value, distance);
            measurement.Metrics[VisionPipelineKnownMetrics.ProjectionX] = foot.Value.X;
            measurement.Metrics[VisionPipelineKnownMetrics.ProjectionY] = foot.Value.Y;
            error = string.Empty;
            return true;
        }

        private static bool IsInImage(Point2d point, Mat image) =>
            point.X >= 0D && point.Y >= 0D && point.X < image.Width && point.Y < image.Height;

        private static IEnumerable<VisionPipelineGeometryFeatureResult> CreateOutputs(
            VisionPipelineStep step,
            Mat input,
            Measurement measurement)
        {
            List<VisionPipelineGeometryFeatureResult> outputs = new List<VisionPipelineGeometryFeatureResult>();
            foreach ((string name, Point2d point) in measurement.Intersections)
            {
                outputs.Add(CreatePoint(step, input, name, point));
            }
            if (measurement.HasConstruction)
            {
                outputs.Add(CreatePoint(step, input, "MeasureStart", measurement.Start));
                outputs.Add(CreatePoint(step, input, "MeasureEnd", measurement.End));
            }
            return outputs;
        }

        internal static VisionPipelineGeometryFeatureResult CreatePoint(VisionPipelineStep step, Mat input, string name, Point2d point)
        {
            return new VisionPipelineGeometryFeatureResult
            {
                SourceStep = step.Name ?? string.Empty,
                FeatureName = name,
                Kind = VisionPipelineGeometryKind.Point,
                CoordinateLayer = step.InputLayer ?? string.Empty,
                ImageWidth = input.Width,
                ImageHeight = input.Height,
                X1 = point.X,
                Y1 = point.Y,
                CenterX = point.X,
                CenterY = point.Y,
                SupportCount = 1,
                SupportRatio = 1D
            };
        }

        private static bool RequireKinds(
            VisionPipelineGeometryFeatureResult a,
            VisionPipelineGeometryFeatureResult b,
            VisionPipelineGeometryKind requiredA,
            VisionPipelineGeometryKind requiredB,
            out string error)
        {
            if (a.Kind == requiredA && b.Kind == requiredB)
            {
                error = string.Empty;
                return true;
            }
            error = $"GeometryMeasure kind mismatch. A requires {requiredA} but received {a.Kind}; B requires {requiredB} but received {b.Kind}.";
            return false;
        }

        private static VisionToolResult Fail(
            Mat image,
            Stopwatch stopwatch,
            string message,
            IDictionary<string, double> metrics,
            IEnumerable<VisionToolOverlay> overlays,
            bool includeReasonInImage = true)
        {
            DrawStatus(image, includeReasonInImage ? "REJECT: " + message : "REJECT", false);
            stopwatch.Stop();
            VisionToolResult result = new VisionToolResult
            {
                Success = false,
                Message = message ?? string.Empty,
                ResultImage = image,
                Elapsed = stopwatch.Elapsed,
                ErrorCode = VisionToolErrorCode.InvalidParameter,
                ResultStatus = VisionToolResultStatus.InvalidParameter
            };
            foreach (KeyValuePair<string, double> metric in metrics ?? new Dictionary<string, double>()) result.Metrics[metric.Key] = metric.Value;
            result.Overlays.AddRange(overlays ?? Enumerable.Empty<VisionToolOverlay>());
            return result;
        }

        // 운영자 게이트 미달 결과입니다. 입력 형상을 그려 둔 image는 Fail과 같이 돌려준 결과가 해제합니다.
        private static VisionToolResult Ng(
            Mat image,
            Stopwatch stopwatch,
            string message,
            IDictionary<string, double> metrics,
            IEnumerable<VisionToolOverlay> overlays,
            bool includeReasonInImage = true)
        {
            DrawStatus(image, includeReasonInImage ? "REJECT: " + message : "REJECT", false);
            stopwatch.Stop();
            VisionToolResult result = VisionPipelineJudgment.Ng(message, stopwatch.Elapsed, image);
            foreach (KeyValuePair<string, double> metric in metrics ?? new Dictionary<string, double>()) result.Metrics[metric.Key] = metric.Value;
            result.Overlays.AddRange(overlays ?? Enumerable.Empty<VisionToolOverlay>());
            return result;
        }

        internal static Mat CreateColor(Mat source)
        {
            if (source.Channels() == 1)
            {
                Mat color = new Mat();
                Cv2.CvtColor(source, color, ColorConversionCodes.GRAY2BGR);
                return color;
            }
            return source.Clone();
        }

        private static void DrawFeature(Mat image, VisionPipelineGeometryFeatureResult feature, Scalar color, string label)
        {
            switch (feature.Kind)
            {
                case VisionPipelineGeometryKind.Point:
                    Cv2.DrawMarker(image, ToPoint(PointOf(feature)), color, MarkerTypes.Cross, 15, 2);
                    break;
                case VisionPipelineGeometryKind.Segment:
                    Cv2.Line(image, ToPoint(new Point2d(feature.X1, feature.Y1)), ToPoint(new Point2d(feature.X2, feature.Y2)), color, 2, LineTypes.AntiAlias);
                    break;
                case VisionPipelineGeometryKind.Circle:
                    Cv2.Circle(image, ToPoint(PointOf(feature)), (int)Math.Round(feature.RadiusPx), color, 2, LineTypes.AntiAlias);
                    break;
            }
            Cv2.PutText(image, label, ToPoint(PointOf(feature)), HersheyFonts.HersheySimplex, 0.5, color, 1, LineTypes.AntiAlias);
        }

        private static void DrawArc(Mat image, VisionPipelineGeometryFeatureResult circle, double startDegrees, double sweepDegrees)
        {
            int radius = (int)Math.Round(circle.RadiusPx);
            double start = Math.Abs(sweepDegrees) == 360D ? 0D : Math.IEEERemainder(startDegrees, 360D);
            Cv2.Ellipse(image, ToPoint(PointOf(circle)), new OpenCvSharp.Size(radius, radius), 0D, start, start + sweepDegrees,
                new Scalar(0, 140, 255), 3, LineTypes.AntiAlias);
        }

        private static void AddFeatureOverlay(List<VisionToolOverlay> overlays, VisionPipelineGeometryFeatureResult feature, string label)
        {
            if (feature.Kind == VisionPipelineGeometryKind.Segment)
            {
                overlays.Add(new VisionToolOverlay
                {
                    Kind = VisionToolOverlayKind.Line,
                    Label = label,
                    Start = new PointF((float)feature.X1, (float)feature.Y1),
                    End = new PointF((float)feature.X2, (float)feature.Y2),
                    Center = new PointF((float)feature.CenterX, (float)feature.CenterY)
                });
            }
            else
            {
                overlays.Add(new VisionToolOverlay
                {
                    Kind = VisionToolOverlayKind.Point,
                    Label = label,
                    Center = new PointF((float)feature.CenterX, (float)feature.CenterY)
                });
            }
        }

        private static void DrawStatus(Mat image, string text, bool pass)
        {
            if (image == null || image.Empty()) return;
            string bounded = text?.Length > 120 ? text.Substring(0, 120) : text ?? string.Empty;
            double scale = FitStatusScale(bounded, image.Width);
            Cv2.PutText(image, bounded, new OpenCvSharp.Point(12, Math.Max(20, Math.Min(image.Height - 10, 28))), HersheyFonts.HersheySimplex, scale, pass ? new Scalar(0, 220, 0) : new Scalar(0, 0, 255), 2, LineTypes.AntiAlias);
        }

        private static double FitStatusScale(string text, int imageWidth)
        {
            const double preferred = 0.55D;
            OpenCvSharp.Size size = Cv2.GetTextSize(text ?? string.Empty, HersheyFonts.HersheySimplex, preferred, 2, out _);
            return size.Width <= Math.Max(1, imageWidth - 24)
                ? preferred
                : Math.Max(0.28D, preferred * (imageWidth - 24D) / Math.Max(1D, size.Width));
        }

        private static Point2d PointOf(VisionPipelineGeometryFeatureResult feature) => new Point2d(feature.CenterX, feature.CenterY);
        private static Point2d Midpoint(Point2d a, Point2d b) => new Point2d((a.X + b.X) / 2D, (a.Y + b.Y) / 2D);
        private static double Distance(Point2d a, Point2d b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));

        private static Point2d ProjectInfinite(Point2d p, Point2d a, Point2d b)
        {
            double dx = b.X - a.X;
            double dy = b.Y - a.Y;
            double denominator = dx * dx + dy * dy;
            if (denominator <= 1e-12) return a;
            double t = ((p.X - a.X) * dx + (p.Y - a.Y) * dy) / denominator;
            return new Point2d(a.X + t * dx, a.Y + t * dy);
        }

        private static Point2d ProjectFinite(Point2d p, Point2d a, Point2d b)
        {
            double dx = b.X - a.X;
            double dy = b.Y - a.Y;
            double denominator = dx * dx + dy * dy;
            if (denominator <= 1e-12) return a;
            double t = Math.Max(0D, Math.Min(1D, ((p.X - a.X) * dx + (p.Y - a.Y) * dy) / denominator));
            return new Point2d(a.X + t * dx, a.Y + t * dy);
        }

        private static void ClosestSegmentPoints(Point2d a1, Point2d a2, Point2d b1, Point2d b2, out Point2d pa, out Point2d pb)
        {
            if (TryIntersectSegments(a1, a2, b1, b2, out Point2d intersection))
            {
                pa = pb = intersection;
                return;
            }
            var pairs = new[]
            {
                Tuple.Create(a1, ProjectFinite(a1, b1, b2)),
                Tuple.Create(a2, ProjectFinite(a2, b1, b2)),
                Tuple.Create(ProjectFinite(b1, a1, a2), b1),
                Tuple.Create(ProjectFinite(b2, a1, a2), b2)
            };
            Tuple<Point2d, Point2d> best = pairs.OrderBy(pair => Distance(pair.Item1, pair.Item2)).First();
            pa = best.Item1;
            pb = best.Item2;
        }

        private static bool TryIntersectSegments(Point2d a1, Point2d a2, Point2d b1, Point2d b2, out Point2d point)
        {
            if (!TryIntersectInfinite(a1, a2, b1, b2, out point)) return false;
            return ContainsProjection(point, a1, a2) && ContainsProjection(point, b1, b2);
        }

        private static bool TryIntersectInfinite(Point2d a1, Point2d a2, Point2d b1, Point2d b2, out Point2d point)
        {
            double dax = a2.X - a1.X;
            double day = a2.Y - a1.Y;
            double dbx = b2.X - b1.X;
            double dby = b2.Y - b1.Y;
            double denominator = dax * dby - day * dbx;
            if (Math.Abs(denominator) <= 1e-9)
            {
                point = default;
                return false;
            }
            double t = ((b1.X - a1.X) * dby - (b1.Y - a1.Y) * dbx) / denominator;
            point = new Point2d(a1.X + t * dax, a1.Y + t * day);
            return IsFinite(point.X) && IsFinite(point.Y);
        }

        private static bool ContainsProjection(Point2d p, Point2d a, Point2d b)
        {
            double dx = b.X - a.X;
            double dy = b.Y - a.Y;
            double denominator = dx * dx + dy * dy;
            if (denominator <= 1e-12) return Distance(p, a) <= 1e-6;
            double t = ((p.X - a.X) * dx + (p.Y - a.Y) * dy) / denominator;
            return t >= -1e-9 && t <= 1D + 1e-9;
        }

        private static double ExtensionDistance(Point2d p, Point2d a, Point2d b)
        {
            return ContainsProjection(p, a, b) ? 0D : Math.Min(Distance(p, a), Distance(p, b));
        }

        private static double UndirectedAngleDelta(Point2d a1, Point2d a2, Point2d b1, Point2d b2)
        {
            double angleA = Math.Atan2(a2.Y - a1.Y, a2.X - a1.X) * 180D / Math.PI;
            double angleB = Math.Atan2(b2.Y - b1.Y, b2.X - b1.X) * 180D / Math.PI;
            double delta = Math.Abs(angleA - angleB) % 180D;
            return delta > 90D ? 180D - delta : delta;
        }

        private static bool TryGetRect(IDictionary<string, string> parameters, string key, out Rect roi)
        {
            roi = default;
            string[] parts = GetString(parameters, key).Split(',');
            if (parts.Length != 4) return false;
            int[] values = new int[4];
            for (int i = 0; i < 4; i++)
            {
                if (!int.TryParse(parts[i].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out values[i])) return false;
            }
            roi = new Rect(values[0], values[1], values[2], values[3]);
            return roi.Width > 0 && roi.Height > 0;
        }

        internal static string Message(string key, params object[] values) =>
            string.Format(CultureInfo.CurrentCulture, OpenVisionLanguageService.T("Workbench.GeometryMeasure." + key), values);

        internal static string GetString(IDictionary<string, string> parameters, string key) => parameters != null && parameters.TryGetValue(key, out string value) ? value?.Trim() ?? string.Empty : string.Empty;
        internal static double GetDouble(IDictionary<string, string> parameters, string key, double fallback) => double.TryParse(GetString(parameters, key), NumberStyles.Float, CultureInfo.InvariantCulture, out double value) ? value : fallback;
        private static bool GetBool(IDictionary<string, string> parameters, string key, bool fallback) => bool.TryParse(GetString(parameters, key), out bool value) ? value : fallback;
        private static string Normalize(string value) => (value ?? string.Empty).Replace("_", string.Empty).Replace(" ", string.Empty).Trim().ToLowerInvariant();
        private static bool IsFinite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);
        private static OpenCvSharp.Point ToPoint(Point2d value) => new OpenCvSharp.Point((int)Math.Round(value.X), (int)Math.Round(value.Y));
        internal static PointF ToPointF(Point2d value) => new PointF((float)value.X, (float)value.Y);

        private sealed class Measurement
        {
            public string PrimaryMetricName { get; set; } = VisionPipelineKnownMetrics.GeometryDistancePx;
            public Dictionary<string, double> Metrics { get; } = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
            public Point2d Start { get; set; }
            public Point2d End { get; set; }
            public bool HasConstruction { get; set; }
            public List<(string Name, Point2d Point)> Intersections { get; } = new List<(string Name, Point2d Point)>();

            public void SetDistance(Point2d start, Point2d end, double value)
            {
                Start = start;
                End = end;
                HasConstruction = true;
                PrimaryMetricName = VisionPipelineKnownMetrics.GeometryDistancePx;
                Metrics[PrimaryMetricName] = value;
            }
        }
    }
}
