using OpenCvSharp;
using OpenVisionLab.Vision2D;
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

namespace OpenVisionLab
{
    internal static class VisionPipelineFeatureRowService
    {
        internal const string OriginParameter = "RowOrigin";
        internal const string AxisDirectionParameter = "RowAxisDirection";
        internal const string HalfWidthParameter = "RowHalfWidthPx";
        internal const string SitesParameter = "RowSitesPx";
        internal const string ToleranceParameter = "RowTolerancePx";

        internal sealed class Result : VisionToolResult
        {
            internal FeatureRowInspection Row { get; init; }
        }

        private sealed record Settings(Point2d Origin, Point2d Axis, double HalfWidth, double[] Sites, double Tolerance);

        internal static bool IsFeatureRow(VisionPipelineStep step) =>
            VisionPipelineGeometryMeasureService.IsGeometryMeasure(step?.ToolType)
            && VisionPipelineGeometryMeasureService.TryGetMode(step, out GeometryMeasurementMode mode)
            && mode == GeometryMeasurementMode.FeatureRow;

        internal static string GetSettingsError(VisionPipelineStep step) => Parse(step, out _);

        internal static IEnumerable<string> SiteNames(VisionPipelineStep step)
        {
            if (Parse(step, out Settings value) != null) { yield break; }
            for (int i = 0; i < value.Sites.Length; i++) { yield return SiteName(i); }
        }

        private static string Read(VisionPipelineStep step, string key) =>
            step.Parameters.FirstOrDefault(p => Same(p.Key, key)).Value?.Trim() ?? string.Empty;
        private static bool Same(string x, string y) => string.Equals(x, y, StringComparison.OrdinalIgnoreCase);
        private static string Text(string key) => OpenVisionLanguageService.T("Workbench.FeatureRow." + key);
        private static string SiteName(int index) => "Site" + (index + 1).ToString(CultureInfo.InvariantCulture);

        private static bool Number(string value, out double number) =>
            double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out number) && double.IsFinite(number);

        private static bool Pair(string text, out Point2d point)
        {
            point = default;
            string[] parts = text.Split(',');
            if (parts.Length != 2 || !Number(parts[0], out double x) || !Number(parts[1], out double y)) { return false; }
            point = new Point2d(x, y);
            return true;
        }

        private static string Parse(VisionPipelineStep step, out Settings settings)
        {
            settings = null;
            if (!Pair(Read(step, OriginParameter), out var origin) || !Pair(Read(step, AxisDirectionParameter), out var axis)
                || (axis.X == 0 && axis.Y == 0)) { return Text("InvalidAxis"); }
            if (!Number(Read(step, HalfWidthParameter), out double width) || width < 0) { return Text("InvalidWidth"); }
            string sites = Read(step, SitesParameter);
            string limit = Read(step, ToleranceParameter);
            double tolerance = 0;
            string[] tokens = sites.Length == 0 ? Array.Empty<string>() : sites.Split(';');
            if (tokens.Length == 0 ? limit.Length > 0 : !Number(limit, out tolerance) || tolerance < 0)
            {
                return Text("InvalidSites");
            }
            var positions = new double[tokens.Length];
            for (int i = 0; i < tokens.Length; i++)
            {
                if (!Number(tokens[i], out positions[i]) || (i > 0 && positions[i] <= positions[i - 1])) { return Text("InvalidSites"); }
            }
            settings = new Settings(origin, axis, width, positions, tolerance);
            return null;
        }

        internal static VisionToolResult Execute(VisionPipelineStep step, Mat input, VisionPipelineRunResult run,
            VisionPipelineSourceFrameId frame, CancellationToken token)
        {
            var timer = Stopwatch.StartNew();
            string issue = Parse(step, out var settings);
            if (issue != null) { return VisionToolResult.Failed(VisionToolErrorCode.InvalidParameter, issue, timer.Elapsed); }
            if (!VisionPipelinePointCollection.TryResolve(step, run, frame, out var centers))
            {
                return VisionPipelineJudgment.Ng(Text("InvalidSource"), timer.Elapsed);
            }

            FeatureRowInspection row;
            try
            {
                row = FeatureRowInspection.Measure(centers, settings.Origin, settings.Axis, settings.HalfWidth,
                    settings.Sites, settings.Tolerance, token);
            }
            catch (ArgumentException)
            {
                return VisionPipelineJudgment.Ng(Text("InvalidSource"), timer.Elapsed);
            }

            var inside = row.Observations.Where(o => o.InRow).ToArray();
            var points = new List<VisionPipelineGeometryFeatureResult>();
            var result = new Result
            {
                Success = true, ResultStatus = VisionToolResultStatus.Passed, Row = row,
                ResultImage = input.Clone(), Elapsed = timer.Elapsed
            };
            var values = result.Metrics;
            values[VisionPipelineKnownMetrics.ResultCount] = inside.Length;
            values["Row.OutsideCount"] = row.Observations.Count - inside.Length;
            values["Row.UnassignedCount"] = row.Sites.Count == 0 ? 0 : inside.Count(o => !o.FirstEligibleSite.HasValue);
            values["Row.MissingCount"] = row.Sites.Count(s => s.Status == FeatureRowSiteStatus.Missing);
            values["Row.AmbiguousCount"] = row.Sites.Count(s => s.Status == FeatureRowSiteStatus.Ambiguous);
            values["Row.DuplicateCount"] = row.Sites.Count(s => s.Status == FeatureRowSiteStatus.Duplicate);

            // Adjacent observations and adjacent nominal sites are different relations.
            var ordered = row.Sites.Count == 0 ? inside : new FeatureRowObservation[row.Sites.Count];
            foreach (var observation in inside)
            {
                if (observation.FirstEligibleSite is int index && row.Sites[index].Status == FeatureRowSiteStatus.Present)
                {
                    ordered[index] = observation;
                    points.Add(VisionPipelineGeometryMeasureService.CreatePoint(step, input, SiteName(index), observation.Center));
                }
                result.Overlays.Add(new VisionToolOverlay
                {
                    Kind = VisionToolOverlayKind.Point,
                    Center = new PointF((float)observation.Center.X, (float)observation.Center.Y),
                    Label = observation.Id
                });
            }
            var items = VisionPipelineMeasurementItems.DescribeRow(row, ordered).ToArray();
            VisionPipelineMeasurementItems.Set(result, items);
            var distances = items.Where(item => item.Metric == "Pitch" && item.Value.HasValue)
                .Select(item => item.Value.Value).ToList();
            for (int i = 1; i < ordered.Length; i++)
            {
                var a = ordered[i - 1];
                var b = ordered[i];
                if (a == null || b == null) { continue; }
                double pitch = b.StationPx - a.StationPx;
                if (!double.IsFinite(pitch)) { continue; }
                result.Overlays.Add(new VisionToolOverlay
                {
                    Kind = VisionToolOverlayKind.Line,
                    Start = new PointF((float)a.Center.X, (float)a.Center.Y),
                    End = new PointF((float)b.Center.X, (float)b.Center.Y),
                    Center = new PointF((float)(a.Center.X + b.Center.X) / 2, (float)(a.Center.Y + b.Center.Y) / 2),
                    Label = FormattableString.Invariant($"{pitch:0.###} px")
                });
            }
            values["Row.InvalidIntervalCount"] = Math.Max(0, ordered.Length - 1) - distances.Count;
            values[VisionPipelineKnownMetrics.PitchCount] = distances.Count;
            if (distances.Count != 0)
            {
                values[VisionPipelineKnownMetrics.PitchPxMin] = distances.Min();
                values[VisionPipelineKnownMetrics.PitchPxMax] = distances.Max();
                values[VisionPipelineKnownMetrics.PitchPxAvg] = distances.Average();
                values[VisionPipelineKnownMetrics.PitchPxRange] = distances.Max() - distances.Min();
            }
            VisionPipelineGeometryFeatureStore.Set(result, points);
            if (inside.Length == 0) { VisionPipelineJudgment.MarkNg(result, Text("NoCenters")); }
            result.Elapsed = timer.Elapsed;
            return result;
        }
    }
}
