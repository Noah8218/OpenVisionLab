using OpenCvSharp;
using OpenVisionLab.Vision2D.Pipeline;
using OpenVisionLab.Vision2D.Result;
using OpenVisionLab.Vision2D.Tool;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;

namespace OpenVisionLab
{
    internal static class VisionPipelinePointCollection
    {
        internal const string CentersFeature = "Centers";
        internal const string PointsFeature = "Points";
        internal const string VerticesFeature = "Vertices";

        private sealed record Ring(Point2d Center, Point2d[] Vertices);

        private static readonly ConditionalWeakTable<VisionToolResult, Ring[]> vertices = new();

        private static readonly ConditionalWeakTable<VisionToolResult, IReadOnlyList<KeyValuePair<string, Point2d>>> corners = new();

        internal static string GetFeatureName(VisionPipelineStep step) =>
            VisionPipelineMatchRepeat.IsEnabled(step) ? null :
            VisionPipelineResultSeries.SuppliesPoints(step) ? CentersFeature :
            VisionPipelineNormalizer.NormalizeToolType(step?.ToolType) switch
            {
                "blob" or "contour" or "matching" or "templatematching" or "edgebasedmatching" or "edgebasedtemplatematching"
                    or "edgetemplatematching" => CentersFeature,
                "corner" => PointsFeature,
                _ => null
            };

        internal static IEnumerable<string> GetFeatureNames(VisionPipelineStep step, GeometryMeasurementMode mode)
        {
            string feature = GetFeatureName(step);
            if (feature == null) { yield break; }
            yield return feature;
            if (mode is GeometryMeasurementMode.FitEllipse or GeometryMeasurementMode.FeatureLayout
                && VisionPipelineNormalizer.NormalizeToolType(step.ToolType) == "contour")
                yield return VerticesFeature;
        }

        internal static void CaptureVertices(VisionToolResult result, ContourTool tool)
        {
            // ContourTool has already lifted ROI vertices to full image coordinates. Do not merge contours.
            if (!result.Success || tool.results == null || tool.results.Count == 0) { return; }
            vertices.Add(result, tool.results.Select(contour =>
            {
                var points = contour.Contours;
                int count = points?.Length ?? 0;
                if (count > 1 && points[0].Equals(points[count - 1])) { count--; }
                return new Ring(contour.Center, count < 3 ? null : points.Take(count).Select(p => new Point2d(p.X, p.Y)).ToArray());
            }).ToArray());
        }

        private static bool TryTarget(string text, out Point2d point, out double limit)
        {
            point = default;
            limit = 0D;
            string[] fields = text.Split(',');
            bool Number(string value, out double number) =>
                double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out number) && double.IsFinite(number);
            if (fields.Length != 3 || !Number(fields[0], out double x) || !Number(fields[1], out double y)
                || !Number(fields[2], out limit) || limit < 0D) { return false; }
            point = new Point2d(x, y);
            return true;
        }

        internal static string GetTargetError(VisionPipelineStep step, string side)
        {
            string text = Read(step, "ContourTarget" + side);
            return text.Length == 0 || Same(Read(step, "SourceFeature" + side), VerticesFeature) && TryTarget(text, out _, out _)
                ? null : VisionPipelineGeometryMeasureService.Message("ContourTargetInvalid");
        }

        internal static bool TryVertices(VisionToolResult result, VisionPipelineStep consumer, string side, out Point2d[] value)
            => TryVertices(result, Read(consumer, "ContourTarget" + side), out value);

        private static bool TryVertices(VisionToolResult result, string text, out Point2d[] value)
        {
            value = null;
            if (!vertices.TryGetValue(result, out var rings)) { return false; }
            if (text.Length == 0)
            {
                if (rings.Length == 1) { value = rings[0].Vertices; }
                return value != null;
            }

            if (!TryTarget(text, out Point2d target, out double limit)) { return false; }
            var nearest = rings.Select(ring => (Ring: ring, Distance: double.Hypot(ring.Center.X - target.X, ring.Center.Y - target.Y)))
                .Where(item => item.Distance <= limit).OrderBy(item => item.Distance).Take(2).ToArray();
            if (nearest.Length == 0 || nearest.Length > 1 && nearest[0].Distance == nearest[1].Distance) { return false; }
            value = nearest[0].Ring.Vertices;
            return value != null;
        }

        internal static bool SupportsSource(VisionPipelineStep step) => GetFeatureName(step) != null;

        internal static void CaptureCorners(VisionToolResult result, IReadOnlyList<CornerResult> points) =>
            corners.Add(result, points.Select((point, index) => Entry(index, point.Center)).ToArray());

        internal static bool IsValidSource(VisionPipelineStep consumer, IReadOnlyList<VisionPipelineStep> earlierEnabled)
        {
            string name = Read(consumer, VisionPipelineGeometryMeasureService.SourceStepAParameter);
            var matches = earlierEnabled.Where(step => step?.Enabled == true && Same(step.Name, name)).Take(2).ToArray();
            return name.Length != 0 && matches.Length == 1 && IsCompatible(consumer, matches[0])
                && VisionPipelineLineFixtureService.FindSourceFrameOverwrite(matches[0], earlierEnabled, consumer.InputLayer) == null;
        }

        internal static bool TryResolve(VisionPipelineStep consumer, VisionPipelineRunResult run, VisionPipelineSourceFrameId frame,
            out IReadOnlyList<KeyValuePair<string, Point2d>> points)
        {
            points = Array.Empty<KeyValuePair<string, Point2d>>();
            return VisionPipelineGeometryMeasureService.TryGetMode(consumer, out var mode)
                && TryResolve(consumer, run, frame, Read(consumer, VisionPipelineGeometryMeasureService.SourceStepAParameter),
                    Read(consumer, VisionPipelineGeometryMeasureService.SourceFeatureAParameter), Read(consumer, "ContourTargetA"), out points, mode);
        }

        internal static bool TryResolve(VisionPipelineStep consumer, VisionPipelineRunResult run, VisionPipelineSourceFrameId frame,
            string name, string feature, string contourTarget, out IReadOnlyList<KeyValuePair<string, Point2d>> points,
            GeometryMeasurementMode mode = GeometryMeasurementMode.FeatureLayout)
        {
            points = Array.Empty<KeyValuePair<string, Point2d>>();
            var matches = run?.StepResults.Where(item => item?.Step?.Enabled == true && Same(item.Step.Name, name)).Take(2).ToArray();
            if (name.Length == 0 || matches?.Length != 1 || matches[0].Step.InputDisplayOnly || matches[0].Step.OutputDisplayOnly
                || !Same(matches[0].Step.InputLayer, consumer.InputLayer)
                || !GetFeatureNames(matches[0].Step, mode).Any(key => Same(key, feature)) || matches[0].Skipped || matches[0].ToolResult?.Success != true || !matches[0].AcceptancePassed
                || !VisionPipelineGeometryFeatureStore.UsesFrame(matches[0].ToolResult, frame))
            {
                return false;
            }

            return TryRead(matches[0].Step, matches[0].ToolResult, feature, contourTarget, out points);
        }

        internal static bool TryRead(VisionPipelineStep producer, VisionToolResult source, string feature, string contourTarget,
            out IReadOnlyList<KeyValuePair<string, Point2d>> points)
        {
            points = Array.Empty<KeyValuePair<string, Point2d>>();
            if (Same(feature, VerticesFeature))
            {
                if (!TryVertices(source, contourTarget, out var ring)) { return false; }
                points = ring.Select((point, index) => Entry(index, point)).ToArray();
            }
            else if (!Same(feature, GetFeatureName(producer))) { return false; }
            else if (VisionPipelineResultSeries.SuppliesPoints(producer))
            {
                points = VisionPipelineResultSeries.Points(source).ToArray();
            }
            else if (Same(feature, PointsFeature))
            {
                if (!corners.TryGetValue(source, out points)) { return false; }
            }
            else
            {
                points = VisionPipelineObjectResultStore.Get(source).Where(item => item.Accepted)
                    .Select(item => new KeyValuePair<string, Point2d>(item.CandidateId, new Point2d(item.CenterX, item.CenterY)))
                    .Concat(VisionPipelineMatchResultStore.Get(source).Select(match => Entry(match.NativeIndex,
                        new Point2d(match.CenterX, match.CenterY))))
                    .ToArray();
            }

            var ids = new HashSet<string>(StringComparer.Ordinal);
            return points.All(point => !string.IsNullOrWhiteSpace(point.Key) && ids.Add(point.Key)
                && double.IsFinite(point.Value.X) && double.IsFinite(point.Value.Y));
        }

        private static bool IsCompatible(VisionPipelineStep consumer, VisionPipelineStep producer) =>
            !producer.OutputDisplayOnly && !producer.InputDisplayOnly && Same(producer.InputLayer, consumer.InputLayer)
            && VisionPipelineGeometryMeasureService.TryGetMode(consumer, out var mode)
            && GetFeatureNames(producer, mode).Any(name => Same(name, Read(consumer, VisionPipelineGeometryMeasureService.SourceFeatureAParameter)));

        private static KeyValuePair<string, Point2d> Entry(int index, Point2d point) =>
            new KeyValuePair<string, Point2d>(index.ToString(CultureInfo.InvariantCulture), point);

        private static string Read(VisionPipelineStep step, string key) =>
            step.Parameters.FirstOrDefault(parameter => Same(parameter.Key, key)).Value?.Trim() ?? string.Empty;

        private static bool Same(string first, string second) => string.Equals(first, second, StringComparison.OrdinalIgnoreCase);
    }
}
