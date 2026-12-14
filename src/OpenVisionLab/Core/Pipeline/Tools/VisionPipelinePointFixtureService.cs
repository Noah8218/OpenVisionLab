using OpenCvSharp;
using OpenVisionLab.Vision2D.Pipeline;
using OpenVisionLab.Vision2D.Result;
using OpenVisionLab.Vision2D.Tool;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Threading;
using Point = OpenCvSharp.Point;

namespace OpenVisionLab
{
    internal static class VisionPipelinePointFixtureService
    {
        public const string SourcePointsParameter = "SourcePoints";
        public const string ReferencePointsParameter = "ReferencePoints";
        public const string EstimateScaleParameter = "EstimateScale";
        public const string MaximumRmsPxParameter = "MaximumRmsPx";

        internal sealed class Result : VisionToolResult
        {
            public MatchingPointFit Fit { get; set; }
        }

        public static bool IsPointFixture(string toolType) =>
            VisionPipelineNormalizer.NormalizeToolType(toolType) == "pointfixture";

        internal static string GetParameterError(IDictionary<string, string> parameters) => ReadParameters(parameters, out _);

        internal static IEnumerable<string> GetSourceStepNames(IDictionary<string, string> parameters) =>
            GetValue(parameters, SourcePointsParameter).Split(';').Select(source => source.Split('/')[0].Trim());

        internal static string GetDefinitionError(VisionPipelineStep consumer, IReadOnlyList<VisionPipelineStep> earlierEnabledSteps)
        {
            string error = ReadParameters(consumer.Parameters, out var settings);
            if (error != null)
            {
                return error;
            }

            foreach ((string step, string feature) in settings.Sources)
            {
                string identity = $"{step}/{feature}";
                VisionPipelineStep[] matches = (earlierEnabledSteps ?? Array.Empty<VisionPipelineStep>())
                    .Where(source => string.Equals(source.Name, step, StringComparison.OrdinalIgnoreCase)).ToArray();
                if (matches.Length != 1)
                {
                    return Message(matches.Length == 0 ? "EarlierStep" : "AmbiguousStep", identity);
                }

                VisionPipelineStep source = matches[0];
                if (!VisionPipelineGeometryFeatureCatalog.GetDeclaredFeatures(source).Any(item =>
                    item.Kind == VisionPipelineGeometryKind.Point
                    && string.Equals(item.FeatureName, feature, StringComparison.OrdinalIgnoreCase)))
                {
                    return Message("PointKind", identity);
                }

                if (!string.Equals(source.InputLayer, consumer.InputLayer, StringComparison.OrdinalIgnoreCase))
                {
                    return Message("WrongLayer", identity, source.InputLayer, consumer.InputLayer);
                }

                VisionPipelineStep writer = VisionPipelineLineFixtureService.FindSourceFrameOverwrite(source, earlierEnabledSteps, consumer.InputLayer);
                if (writer != null)
                {
                    return Message("Overwritten", identity, consumer.InputLayer, writer.Name);
                }
            }

            return null;
        }

        internal static VisionToolResult Execute(VisionPipelineStep step, Mat input, VisionPipelineRunResult run,
            VisionPipelineSourceFrameId inputFrame, CancellationToken cancellationToken)
        {
            Stopwatch stopwatch = Stopwatch.StartNew();
            string error = ReadParameters(step.Parameters, out var settings);
            if (error != null)
            {
                return VisionToolResult.Failed(VisionToolErrorCode.InvalidParameter, error, stopwatch.Elapsed);
            }

            Point2d[] observed = new Point2d[settings.Sources.Length];
            HashSet<(double X, double Y)> distinctObserved = new HashSet<(double X, double Y)>();
            for (int index = 0; index < observed.Length; index++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                (string sourceStep, string sourceFeature) = settings.Sources[index];
                string identity = $"{sourceStep}/{sourceFeature}";
                VisionPipelineStepResult[] sources = run.StepResults.Where(item => item?.Step?.Enabled == true
                    && string.Equals(item.Step.Name, sourceStep, StringComparison.OrdinalIgnoreCase)).ToArray();
                if (sources.Length != 1 || sources[0].Skipped || !sources[0].AcceptancePassed || sources[0].ToolResult?.Success != true)
                {
                    return VisionToolResult.Failed(VisionToolErrorCode.InvalidParameter, Message("SourceUnavailable", identity), stopwatch.Elapsed);
                }

                VisionToolResult source = sources[0].ToolResult;
                VisionPipelineGeometryFeatureResult[] matches = VisionPipelineGeometryFeatureStore.Get(source).Where(item =>
                    string.Equals(item.SourceStep, sourceStep, StringComparison.OrdinalIgnoreCase)
                    && string.Equals(item.FeatureName, sourceFeature, StringComparison.OrdinalIgnoreCase)).ToArray();
                if (matches.Length != 1 || matches[0].Kind != VisionPipelineGeometryKind.Point)
                {
                    return VisionToolResult.Failed(VisionToolErrorCode.InvalidParameter, Message("PointUnavailable", identity), stopwatch.Elapsed);
                }

                VisionPipelineGeometryFeatureResult point = matches[0];
                if (!VisionPipelineGeometryFeatureStore.UsesFrame(source, inputFrame)
                    || !string.Equals(point.CoordinateLayer, step.InputLayer, StringComparison.OrdinalIgnoreCase)
                    || point.ImageWidth != input.Width || point.ImageHeight != input.Height)
                {
                    return VisionToolResult.Failed(VisionToolErrorCode.InvalidParameter, Message("WrongFrame", identity), stopwatch.Elapsed);
                }

                if (!double.IsFinite(point.CenterX) || !double.IsFinite(point.CenterY))
                {
                    return VisionToolResult.Failed(VisionToolErrorCode.InvalidParameter, Message("InvalidObserved", identity), stopwatch.Elapsed);
                }

                observed[index] = new Point2d(point.CenterX, point.CenterY);
                distinctObserved.Add((point.CenterX, point.CenterY));
            }

            MatchingPointFit fit = distinctObserved.Count == observed.Length
                ? MatchingPointFit.Evaluate(settings.References, observed, settings.EstimateScale, cancellationToken) : null;
            Result result = new Result { Success = true, Fit = fit };
            result.Metrics[VisionPipelineKnownMetrics.PointFitPairCount] = observed.Length;
            result.Metrics[VisionPipelineKnownMetrics.ResultCount] = 0D;
            if (fit == null)
            {
                VisionPipelineJudgment.MarkNg(result, Message("DuplicateObserved"));
            }
            else if (!fit.Success)
            {
                VisionPipelineJudgment.MarkNg(result, Message(fit.Status));
            }
            else
            {
                double rms = fit.RmsPx.Value;
                result.Metrics[VisionPipelineKnownMetrics.PointFitRmsPx] = rms;
                result.Metrics[VisionPipelineKnownMetrics.PointFitMaxResidualPx] = fit.ResidualsPx.Max();
                result.Metrics[VisionPipelineKnownMetrics.PointFitAngleDegrees] = fit.Transform.AngleDegrees;
                result.Metrics[VisionPipelineKnownMetrics.PointFitScale] = fit.Transform.Scale;
                if (rms > settings.MaximumRmsPx)
                {
                    VisionPipelineJudgment.MarkNg(result, Message("RmsLimit", rms, settings.MaximumRmsPx));
                }
                else
                {
                    result.Message = Message("FitComplete", rms);
                    result.Metrics[VisionPipelineKnownMetrics.ResultCount] = 1D;
                }
            }

            bool grayscale = input.Channels() == 1;
            Mat drawing = grayscale ? new Mat() : input.Clone();
            try
            {
                if (grayscale)
                {
                    Cv2.CvtColor(input, drawing, ColorConversionCodes.GRAY2BGR);
                }

                for (int index = 0; index < observed.Length; index++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    string label = (index + 1).ToString(CultureInfo.InvariantCulture);
                    DrawPoint(drawing, result, observed[index], label);
                    if (fit?.Success == true)
                    {
                        Point2d prediction = fit.Transform.TransformPoint(settings.References[index]);
                        DrawResidual(drawing, result, observed[index], prediction);
                    }
                }
            }
            catch
            {
                drawing.Dispose();
                throw;
            }

            result.ResultImage = drawing;
            result.Elapsed = stopwatch.Elapsed;
            return result;
        }

        private static string ReadParameters(IDictionary<string, string> parameters,
            out ((string Step, string Feature)[] Sources, Point2d[] References, bool EstimateScale, double MaximumRmsPx) settings)
        {
            settings = default;
            string[] sources = GetValue(parameters, SourcePointsParameter).Split(';');
            if (sources.Length is < 2 or > 128)
            {
                return Message("SourceFormat");
            }

            var parsedSources = new (string Step, string Feature)[sources.Length];
            HashSet<string> distinctSources = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int index = 0; index < sources.Length; index++)
            {
                string[] parts = sources[index].Split('/', StringSplitOptions.TrimEntries);
                if (parts.Length != 2 || parts.Any(string.IsNullOrWhiteSpace))
                {
                    return Message("SourceFormat");
                }

                if (!distinctSources.Add($"{parts[0]}/{parts[1]}"))
                {
                    return Message("DuplicateSource", $"{parts[0]}/{parts[1]}");
                }

                parsedSources[index] = (parts[0], parts[1]);
            }

            string[] references = GetValue(parameters, ReferencePointsParameter).Split(';');
            if (references.Length != sources.Length)
            {
                return Message("ReferenceFormat");
            }

            Point2d[] parsedReferences = new Point2d[references.Length];
            HashSet<(double X, double Y)> distinctReferences = new HashSet<(double X, double Y)>();
            for (int index = 0; index < references.Length; index++)
            {
                string[] coordinates = references[index].Split(',');
                if (coordinates.Length != 2 || !TryGetFiniteDouble(coordinates[0], out double x)
                    || !TryGetFiniteDouble(coordinates[1], out double y))
                {
                    return Message("ReferenceFormat");
                }

                if (!distinctReferences.Add((x, y)))
                {
                    return Message("DuplicateReference", index + 1);
                }

                parsedReferences[index] = new Point2d(x, y);
            }

            if (!bool.TryParse(GetValue(parameters, EstimateScaleParameter), out bool estimateScale))
            {
                return Message("EstimateScaleBoolean");
            }

            if (!TryGetFiniteDouble(GetValue(parameters, MaximumRmsPxParameter), out double maximumRmsPx) || maximumRmsPx < 0D)
            {
                return Message("MaximumRms");
            }

            string publish = GetValue(parameters, VisionPipelineFixtureFrameService.PublishParameter);
            if (publish.Length != 0)
            {
                if (!bool.TryParse(publish, out bool publishFrame))
                {
                    return Message("PublishBoolean");
                }

                if (publishFrame && GetValue(parameters, VisionPipelineFixtureFrameService.FrameNameParameter).Length == 0)
                {
                    return Message("FrameNameRequired");
                }
            }

            settings = (parsedSources, parsedReferences, estimateScale, maximumRmsPx);
            return null;
        }

        private static string GetValue(IDictionary<string, string> parameters, string key) =>
            parameters?.FirstOrDefault(parameter => string.Equals(parameter.Key, key, StringComparison.OrdinalIgnoreCase))
                .Value?.Trim() ?? string.Empty;

        private static bool TryGetFiniteDouble(string value, out double number) =>
            double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out number) && double.IsFinite(number);

        private static string Message(string key, params object[] args) => string.Format(CultureInfo.CurrentCulture,
            OpenVisionLanguageService.T("Workbench.PointFixture." + key), args);

        private static void DrawPoint(Mat drawing, Result result, Point2d observed, string label)
        {
            Point center = ToDrawingPoint(observed);
            Scalar color = new Scalar(0, 255, 255);
            Cv2.DrawMarker(drawing, center, color, MarkerTypes.Cross, 11, 2);
            Cv2.PutText(drawing, label, new Point(center.X + 6, center.Y - 6), HersheyFonts.HersheySimplex, 0.4D, color, 1, LineTypes.AntiAlias);
            result.Overlays.Add(new VisionToolOverlay
            {
                Kind = VisionToolOverlayKind.Point, Label = label, Center = ToOverlayPoint(observed)
            });
        }

        private static void DrawResidual(Mat drawing, Result result, Point2d observed, Point2d prediction)
        {
            Point predicted = ToDrawingPoint(prediction);
            Scalar color = new Scalar(255, 128, 64);
            Cv2.Line(drawing, ToDrawingPoint(observed), predicted, color, 1, LineTypes.AntiAlias);
            Cv2.Circle(drawing, predicted, 3, color, 1, LineTypes.AntiAlias);
            result.Overlays.Add(new VisionToolOverlay
            {
                Kind = VisionToolOverlayKind.Line, Start = ToOverlayPoint(observed), End = ToOverlayPoint(prediction)
            });
        }

        // OpenCV drawing uses 32-bit integer coordinates and report overlays use floats.
        // Limit display coordinates only. The fitted transform and residuals retain full precision.
        private static Point ToDrawingPoint(Point2d point) => new Point(
            (int)Math.Round(LimitDrawingCoordinate(point.X)), (int)Math.Round(LimitDrawingCoordinate(point.Y)));

        private static PointF ToOverlayPoint(Point2d point) => new PointF(
            (float)LimitDrawingCoordinate(point.X), (float)LimitDrawingCoordinate(point.Y));

        private static double LimitDrawingCoordinate(double value) => Math.Clamp(value, -1_000_000D, 1_000_000D);
    }
}
