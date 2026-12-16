using OpenCvSharp;
using OpenVisionLab.Vision2D.Pipeline;
using OpenVisionLab.Vision2D.Result;
using OpenVisionLab.Vision2D.Tool;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Threading;
using static OpenVisionLab.VisionPipelineGeometryMeasureService;

namespace OpenVisionLab
{
    internal static class VisionPipelineFeatureLayoutService
    {
        internal const string SitesParameter = "LayoutSitesPx";
        internal const string ToleranceParameter = "LayoutTolerancePx";

        internal const string PoseStepParameter = "LayoutPoseStep";
        internal const string ReferencePoseParameter = "LayoutReferencePose";

        internal sealed class Result : VisionToolResult
        {
            internal FeatureLayoutInspection Layout { get; init; }
        }

        private sealed record Settings(Dictionary<string, Point2d> Sites, double Tolerance, double[] Reference);

        internal static bool SupportsPose(VisionPipelineStep source) =>
            VisionPipelineNormalizer.NormalizeToolType(source.ToolType)
                is "matching" or "templatematching" or "edgebasedmatching" or "edgebasedtemplatematching" or "edgetemplatematching";

        internal static string GetPoseError(VisionPipelineStep step, IReadOnlyList<VisionPipelineStep> earlier)
        {
            string name = GetString(step.Parameters, PoseStepParameter);
            if (name.Length == 0) { return null; }
            var sources = earlier.Where(item => item?.Enabled == true && string.Equals(item.Name, name, StringComparison.OrdinalIgnoreCase)).Take(2).ToArray();
            if (sources.Length != 1 || !SupportsPose(sources[0]) || sources[0].InputDisplayOnly || sources[0].OutputDisplayOnly
                || !string.Equals(sources[0].InputLayer, step.InputLayer, StringComparison.OrdinalIgnoreCase)
                || VisionPipelineLineFixtureService.FindSourceFrameOverwrite(sources[0], earlier, step.InputLayer) != null)
            {
                return Message("LayoutPoseUnavailable");
            }
            return null;
        }

        internal static string GetSettingsError(VisionPipelineStep step) => Parse(step, out _);

        internal static IEnumerable<string> SiteNames(VisionPipelineStep step) =>
            Parse(step, out var settings) == null ? settings.Sites.Keys : Enumerable.Empty<string>();

        internal static VisionToolResult Execute(VisionPipelineStep step, Mat input, VisionPipelineRunResult run,
            VisionPipelineSourceFrameId frame, CancellationToken token)
        {
            var timer = Stopwatch.StartNew();
            string issue = Parse(step, out var settings);
            if (issue != null) { return VisionToolResult.Failed(VisionToolErrorCode.InvalidParameter, issue, timer.Elapsed); }
            token.ThrowIfCancellationRequested();
            if (!VisionPipelinePointCollection.TryResolve(step, run, frame, out var observationList))
            {
                return VisionPipelineJudgment.Ng(PointCollectionSourceMessage(step), timer.Elapsed);
            }

            var observations = observationList.ToDictionary(observation => observation.Key, observation => observation.Value, StringComparer.Ordinal);
            MatchingCoordinateTransform[] poses = null;
            if (settings.Reference is double[] reference)
            {
                string name = GetString(step.Parameters, PoseStepParameter);
                if (!VisionPipelineMultiMatchMeanService.TryResolveSource(step, input, run, name, out var matches, out _)
                    || matches.Count != 1 || !VisionPipelineGeometryFeatureStore.UsesFrame(run.StepResults.Single(item =>
                        item.Step.Enabled && string.Equals(item.Step.Name, name, StringComparison.OrdinalIgnoreCase)).ToolResult, frame))
                {
                    return VisionPipelineJudgment.Ng(Message("LayoutPoseUnavailable"), timer.Elapsed, input.Clone());
                }

                var match = matches[0];
                double angle = Math.IEEERemainder(match.Angle, 360D) - Math.IEEERemainder(reference[2], 360D);
                double scale = match.Scale / reference[3];
                if (!double.IsFinite(angle) || !double.IsFinite(scale) || scale <= 0D || !double.IsFinite(1D / scale)
                    || !double.IsFinite(match.CenterX) || !double.IsFinite(match.CenterY))
                {
                    return VisionPipelineJudgment.Ng(Message("LayoutPoseUnavailable"), timer.Elapsed, input.Clone());
                }

                // Let the SDK map only the nominal sites. Observations already use the current image frame.
                poses = new[] { new MatchingCoordinateTransform(new(reference[0], reference[1]), new(match.CenterX, match.CenterY), angle, scale) };
            }
            var layout = FeatureLayoutInspection.Measure(settings.Sites, observations, settings.Tolerance, poses, token);
            token.ThrowIfCancellationRequested();
            var result = new Result
            {
                Success = true,
                ResultStatus = VisionToolResultStatus.Passed,
                Message = Message("Mode.FeatureLayout"),
                Layout = layout
            };
            var items = new List<VisionPipelineMeasurementItem>();
            var points = new List<VisionPipelineGeometryFeatureResult>();
            foreach (string siteId in settings.Sites.Keys)
            {
                FeatureLayoutSite site = layout.Sites[siteId];
                string state = site.Status.ToString();
                string reason = site.ObservedPoint.HasValue ? string.Empty : state;
                string source = site.ObservationId ?? string.Empty;
                items.Add(new(site.Id, source, state, "PositionX", "px", site.ObservedPoint?.X, reason) { ExpectedPosition = site.ExpectedImagePoint });
                items.Add(new(site.Id, source, state, "PositionY", "px", site.ObservedPoint?.Y, reason) { ExpectedPosition = site.ExpectedImagePoint });
                items.Add(new(site.Id, source, state, "ErrorX", "px", site.ImageErrorPx?.X, reason) { ExpectedPosition = site.ExpectedImagePoint });
                items.Add(new(site.Id, source, state, "ErrorY", "px", site.ImageErrorPx?.Y, reason) { ExpectedPosition = site.ExpectedImagePoint });
                double? residual = site.ImageErrorPx is Point2d error ? double.Hypot(error.X, error.Y) : null;
                items.Add(new(site.Id, source, state, "Residual", "px", residual, reason) { ExpectedPosition = site.ExpectedImagePoint });
                if (site.ObservedPoint is Point2d observed)
                {
                    points.Add(CreatePoint(step, input, siteId, observed));
                    AddPointOverlay(result, siteId, observed);
                }
                else
                {
                    foreach (string candidate in site.CandidateIds)
                    {
                        items.Add(new(site.Id, candidate, state, "Candidate", string.Empty, null, reason));
                        AddPointOverlay(result, candidate, observations[candidate]);
                    }
                }
            }
            foreach (string extraId in layout.UnmatchedObservationIds)
            {
                Point2d extra = observations[extraId];
                items.Add(new(extraId, extraId, "Extra", "PositionX", "px", extra.X, "NoAssignment"));
                items.Add(new(extraId, extraId, "Extra", "PositionY", "px", extra.Y, "NoAssignment"));
                AddPointOverlay(result, extraId, extra);
            }

            result.Metrics[VisionPipelineKnownMetrics.ResultCount] = points.Count;
            result.Metrics["Layout.PresentCount"] = points.Count;
            result.Metrics["Layout.MissingCount"] = layout.Sites.Values.Count(site => site.Status == FeatureRowSiteStatus.Missing);
            result.Metrics["Layout.AmbiguousCount"] = layout.Sites.Values.Count(site => site.Status == FeatureRowSiteStatus.Ambiguous);
            result.Metrics["Layout.DuplicateCount"] = layout.Sites.Values.Count(site => site.Status == FeatureRowSiteStatus.Duplicate);
            result.Metrics["Layout.ExtraCount"] = layout.UnmatchedObservationIds.Count;
            VisionPipelineMeasurementItems.Set(result, items);
            VisionPipelineGeometryFeatureStore.Set(result, points);
            if (points.Count == 0) { VisionPipelineJudgment.MarkNg(result, Message("LayoutNoSitesMeasured")); }
            result.ResultImage = input.Clone();
            result.Elapsed = timer.Elapsed;
            return result;
        }

        private static string Parse(VisionPipelineStep step, out Settings settings)
        {
            settings = null;
            string[] tokens = GetString(step.Parameters, SitesParameter).Split(';');
            var sites = new Dictionary<string, Point2d>(tokens.Length, StringComparer.Ordinal);
            for (int index = 0; index < tokens.Length; index++)
            {
                string[] coordinates = tokens[index].Split(',');
                if (coordinates.Length != 2 || !TryReadCoordinate(coordinates[0], out double x)
                    || !TryReadCoordinate(coordinates[1], out double y))
                {
                    return Message("LayoutSitesInvalid");
                }
                sites.Add(FormattableString.Invariant($"Site{index + 1}"), new Point2d(x, y));
            }

            double tolerance = GetDouble(step.Parameters, ToleranceParameter, double.NaN);
            if (!double.IsFinite(tolerance) || tolerance < 0D) { return Message("LayoutToleranceInvalid"); }
            double[] reference = null;
            string pose = GetString(step.Parameters, ReferencePoseParameter);
            if (GetString(step.Parameters, PoseStepParameter).Length > 0 || pose.Length > 0)
            {
                string[] parts = pose.Split(',');
                reference = new double[4];
                if (GetString(step.Parameters, PoseStepParameter).Length == 0 || parts.Length != 4
                    || !TryReadCoordinate(parts[0], out reference[0]) || !TryReadCoordinate(parts[1], out reference[1])
                    || !TryReadCoordinate(parts[2], out reference[2]) || !TryReadCoordinate(parts[3], out reference[3]) || reference[3] <= 0D)
                {
                    return Message("LayoutPoseInvalid");
                }
            }
            settings = new Settings(sites, tolerance, reference);
            return null;
        }

        private static bool TryReadCoordinate(string text, out double coordinate) =>
            double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out coordinate) && double.IsFinite(coordinate);

        private static void AddPointOverlay(VisionToolResult result, string label, Point2d point) =>
            result.Overlays.Add(new VisionToolOverlay { Kind = VisionToolOverlayKind.Point, Center = ToPointF(point), Label = label });
    }
}
