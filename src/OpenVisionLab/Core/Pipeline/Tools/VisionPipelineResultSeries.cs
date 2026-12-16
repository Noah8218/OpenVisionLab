using OpenCvSharp;
using OpenVisionLab.Vision2D.Pipeline;
using OpenVisionLab.Vision2D.Result;
using OpenVisionLab.Vision2D.Tool;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using static OpenVisionLab.VisionPipelineGeometryMeasureService;

namespace OpenVisionLab
{
    internal static class VisionPipelineResultSeries
    {
        internal static readonly string[] Orders = { "Ascending", "Descending" };
        internal static readonly string[] Operations = { "Common", "Exclude", "Duplicates" };
        internal static readonly string[] Statistics = { "Min", "Max", "Mean", "Median", "StdDev", "Range" };
        internal static readonly (string Suffix, string Unit)[] Units =
        {
            ("Px", "px"), ("Px2", "px²"), ("Deg", "deg"), ("Score", "score"), ("Count", "count"), ("GV", "GV")
        };

        private static readonly string[] Coordinates = { "CenterX", "CenterY", "DistancePx", "Ordinal" };
        private static readonly string[] Sizes = { "BoundsWidthPx", "BoundsHeightPx", "AngleDeg" };
        private static readonly ConditionalWeakTable<VisionToolResult, Row[]> lines = new();

        private sealed record Row(string Id, Point2d? Point, int Ordinal, double? Angle = null,
            double? Width = null, double? Height = null, double? Area = null, double? Score = null,
            double? Length = null, VisionPipelineMeasurementItem Item = null)
        {
            public VisionPipelineMeasurementItem Measure(string key)
            {
                if (Point is not Point2d p) { return Item; }
                double? value = key switch
                {
                    "CenterX" => p.X,
                    "CenterY" => p.Y,
                    "DistancePx" => double.Hypot(p.X, p.Y),
                    "AngleDeg" => Angle,
                    "BoundsWidthPx" => Width,
                    "BoundsHeightPx" => Height,
                    "AreaPx2" => Area,
                    "LengthPx" => Length,
                    "Score" => Score,
                    "Ordinal" => Ordinal,
                    _ => null
                };
                string unit = key switch
                {
                    "AreaPx2" => "px²", "AngleDeg" => "deg", "Score" => "score", "Ordinal" => "count", _ => "px"
                };
                return new(Id, Id, "Measured", key, unit, value, string.Empty);
            }
        }

        private sealed class Selection : VisionToolResult
        {
            internal Row[] Rows { get; init; }
        }

        internal static bool IsMode(GeometryMeasurementMode mode) => mode is GeometryMeasurementMode.ResultFilter
            or GeometryMeasurementMode.ResultSort or GeometryMeasurementMode.ResultSet or GeometryMeasurementMode.ResultStatistics;

        internal static bool IsSeries(VisionPipelineStep step) =>
            IsGeometryMeasure(step?.ToolType) && TryGetMode(step, out var mode) && IsMode(mode);

        internal static bool SuppliesPoints(VisionPipelineStep step) => IsSeries(step)
            && TryGetMode(step, out var mode) && mode != GeometryMeasurementMode.ResultStatistics
            && (mode == GeometryMeasurementMode.ResultSet || GetString(step.Parameters, SourceFeatureAParameter)
                is "AreaPx2" or "AngleDeg" or "CenterX" or "CenterY" or "LengthPx" or "DistancePx"
                    or "BoundsWidthPx" or "BoundsHeightPx" or "Score" or "Ordinal");

        internal static bool HasMeasurements(VisionPipelineStep step) => step != null &&
            (VisionPipelineMatchRepeat.IsEnabled(step) || IsSeries(step) || Fields(step).Any());

        internal static void CaptureLines(VisionToolResult result, IEnumerable<LineGaugeResult> gauges)
        {
            var rows = new List<Row>();
            foreach (var gauge in gauges)
            {
                var line = gauge?.FitLine;
                if (line == null) { continue; }
                double dx = line.End.X - line.Start.X, dy = line.End.Y - line.Start.Y;
                double length = double.Hypot(dx, dy);
                if (!double.IsFinite(length) || length <= 0) { continue; }
                var center = new Point2d(line.Start.X + dx / 2, line.Start.Y + dy / 2);
                rows.Add(new(gauge.Index.ToString(CultureInfo.InvariantCulture), center, rows.Count + 1,
                    Math.Atan2(dy, dx) * 180 / Math.PI, Length: length));
            }
            lines.Add(result, rows.ToArray());
        }

        internal static IEnumerable<KeyValuePair<string, Point2d>> Points(VisionToolResult source) =>
            source is Selection selection ? selection.Rows.Where(row => row.Point.HasValue)
                .Select(row => new KeyValuePair<string, Point2d>(row.Id, row.Point.Value))
                : Array.Empty<KeyValuePair<string, Point2d>>();

        internal static IReadOnlyList<string> StatisticKeys(string field)
        {
            string suffix = field switch
            {
                "AreaPx2" or VisionPipelineKnownMetrics.AreaMax => "Px2",
                "AngleDeg" => "Deg",
                "Score" => "Score",
                "Ordinal" or VisionPipelineKnownMetrics.ResultCount or VisionPipelineKnownMetrics.CaliperObservedPointCount => "Count",
                VisionPipelineKnownMetrics.MeanValueAvg => "GV",
                _ => "Px"
            };
            return Statistics.Select(stat => "Stats." + stat + suffix).Prepend("Stats.MissingCount")
                .Prepend(VisionPipelineKnownMetrics.ResultCount).ToArray();
        }

        private static IEnumerable<string> Fields(VisionPipelineStep step)
        {
            if (VisionPipelineMatchRepeat.IsEnabled(step)) { return new[] { GetString(step.Parameters, "RepeatMetric") }; }
            if (VisionPipelineFeatureLayoutService.SupportsPose(step)) { return Coordinates.Concat(Sizes).Append("Score"); }
            if (VisionPipelineCaliperProfilePairsTool.IsEnabled(step)) { return new[] { "Width", "Pitch", "Gap" }; }
            if (IsGeometryMeasure(step.ToolType) && TryGetMode(step, out var mode))
            {
                return mode switch
                {
                    GeometryMeasurementMode.FeatureLayout => new[] { "PositionX", "PositionY", "ErrorX", "ErrorY", "Residual" },
                    GeometryMeasurementMode.FeatureRow => new[] { "Position", "Pitch" },
                    GeometryMeasurementMode.RadialProfile => new[] { "RadialThickness" },
                    GeometryMeasurementMode.ContourDeviation => new[] { "SignedDeviation" },
                    _ => Array.Empty<string>()
                };
            }

            return VisionPipelineNormalizer.NormalizeToolType(step.ToolType) switch
            {
                "blob" or "contour" => Coordinates.Concat(Sizes).Append("AreaPx2"),
                "line" or "linegauge" => Coordinates.Concat(new[] { "LengthPx", "AngleDeg" }),
                "caliperpairtrack" or "curvebandprofile" or "darkbandcurve" => new[] { "Width" },
                _ => Array.Empty<string>()
            };
        }

        internal static IEnumerable<string> Keys(VisionPipelineStep source, GeometryMeasurementMode mode,
            IReadOnlyList<VisionPipelineStep> earlier)
        {
            // A selection retains the original rows, including fields not used as the sort or filter key.
            for (int depth = 0; IsSeries(source); depth++)
            {
                if (depth >= earlier.Count || !TryGetMode(source, out var prior) || prior == GeometryMeasurementMode.ResultStatistics)
                    return Array.Empty<string>();
                if (!SuppliesPoints(source))
                {
                    return mode == GeometryMeasurementMode.ResultSet ? Array.Empty<string>()
                        : new[] { GetString(source.Parameters, SourceFeatureAParameter) };
                }
                string name = GetString(source.Parameters, SourceStepAParameter);
                source = earlier.FirstOrDefault(row => Same(row.Name, name));
                if (source == null) { return Array.Empty<string>(); }
            }
            var fields = Fields(source);
            return mode == GeometryMeasurementMode.ResultSet
                ? fields.Contains("CenterX") ? new[] { "Centers" } : Array.Empty<string>()
                : fields;
        }

        internal static string Validate(VisionPipelineStep step, IReadOnlyList<VisionPipelineStep> earlier)
        {
            if (!TryGetMode(step, out var mode)) { return Message("InvalidSeries"); }
            string Read(string key) => GetString(step.Parameters, key);
            bool Source(string side)
            {
                string name = Read("SourceStep" + side);
                var sources = earlier.Where(row => row?.Enabled == true && Same(row.Name, name)).Take(2).ToArray();
                return name.Length > 0 && sources.Length == 1 && Same(sources[0].InputLayer, step.InputLayer)
                    && !sources[0].OutputDisplayOnly && !sources[0].InputDisplayOnly
                    && VisionPipelineLineFixtureService.FindSourceFrameOverwrite(sources[0], earlier, step.InputLayer) == null
                    && Keys(sources[0], mode, earlier).Contains(Read("SourceFeature" + side));
            }
            if (!Source("A") || mode == GeometryMeasurementMode.ResultSet &&
                (!Source("B") || Same(Read(SourceStepAParameter), Read(SourceStepBParameter)))) { return Message("InvalidSeries"); }
            if (mode == GeometryMeasurementMode.ResultFilter)
            {
                double low = GetDouble(step.Parameters, "FilterMinimum", double.NaN);
                double high = GetDouble(step.Parameters, "FilterMaximum", double.NaN);
                if (Read("FilterMinimum").Length == 0 && Read("FilterMaximum").Length == 0
                    || Read("FilterMinimum").Length > 0 && !double.IsFinite(low)
                    || Read("FilterMaximum").Length > 0 && !double.IsFinite(high) || low > high) { return Message("InvalidFilter"); }
            }
            if (mode == GeometryMeasurementMode.ResultSort)
            {
                bool Positive(string key) => Read(key).Length == 0 || PositiveInteger(Read(key)) > 0;
                if (!Orders.Contains(Read("SortDirection")) || !Positive("FirstRank") || !Positive("TakeCount"))
                    return Message("InvalidSort");
            }
            if (mode == GeometryMeasurementMode.ResultSet)
            {
                double tolerance = GetDouble(step.Parameters, "SetTolerancePx", double.NaN);
                if (!Operations.Contains(Read("SetOperation")) || !double.IsFinite(tolerance) || tolerance < 0)
                    return Message("InvalidSet");
            }
            return null;
        }

        private static int PositiveInteger(string text) =>
            int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out int value) ? value : 0;

        private static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

        private static Row[] Rows(VisionToolResult source, string key)
        {
            if (source is Selection selection && selection.Rows.Any(row => row.Point.HasValue))
            {
                return selection.Rows;
            }
            if (lines.TryGetValue(source, out var gauges)) { return gauges; }
            var objects = VisionPipelineObjectResultStore.Get(source);
            if (objects.Count > 0)
            {
                return objects.Where(item => item.Accepted).Select((item, i) => new Row(item.CandidateId,
                    new(item.CenterX, item.CenterY), i + 1, item.Angle, item.BoundsWidth, item.BoundsHeight, item.Area)).ToArray();
            }
            var matches = VisionPipelineMatchResultStore.Get(source);
            if (matches.Count > 0)
            {
                return matches.Select((item, i) => new Row(item.NativeIndex.ToString(CultureInfo.InvariantCulture),
                    new(item.CenterX, item.CenterY), i + 1, item.Angle, item.BoundsWidth, item.BoundsHeight, Score: item.Score)).ToArray();
            }
            return VisionPipelineMeasurementItems.Get(source)
                .Where(item => Same(item.Metric, key) && item.State is not ("Extra" or "Outside" or "Unassigned"))
                .Select((item, i) => new Row(item.Id, null, i + 1, Item: item)).ToArray();
        }

        internal static VisionToolResult Execute(VisionPipelineStep step, Mat input, VisionPipelineRunResult run,
            VisionPipelineSourceFrameId frame, GeometryMeasurementMode mode, CancellationToken token)
        {
            var clock = Stopwatch.StartNew();
            VisionToolResult Missing(string reason) => VisionPipelineJudgment.Ng(reason, clock.Elapsed, input.Clone());
            string problem = Validate(step, run.StepResults.Select(row => row.Step).ToArray());
            if (problem != null) { return Missing(problem); }
            string Read(string key) => GetString(step.Parameters, key);
            Row[] Resolve(string side)
            {
                var source = run.StepResults.Single(row => row.Step.Enabled && Same(row.Step.Name, Read("SourceStep" + side)));
                if (source.Skipped || !source.AcceptancePassed || source.ToolResult?.Success != true
                    || !VisionPipelineGeometryFeatureStore.UsesFrame(source.ToolResult, frame)) { return null; }
                var rows = Rows(source.ToolResult, Read("SourceFeature" + side));
                var ids = new HashSet<string>(StringComparer.Ordinal);
                return rows.All(row => !string.IsNullOrWhiteSpace(row.Id) && ids.Add(row.Id) &&
                    (row.Point is not Point2d p || double.IsFinite(p.X) && double.IsFinite(p.Y))) ? rows : null;
            }

            var source = Resolve("A");
            if (source == null) { return Missing(Message("SeriesUnavailable")); }
            string key = Read(SourceFeatureAParameter);
            if (mode == GeometryMeasurementMode.ResultSet)
            {
                var other = Resolve("B");
                if (other == null || source.Concat(other).Any(row => !row.Point.HasValue)) { return Missing(Message("SeriesUnavailable")); }
                source = Compare(source, other, GetDouble(step.Parameters, "SetTolerancePx", 0), Read("SetOperation"), token);
                key = "Ordinal";
            }

            var rows = source.Select(row => row with { Item = row.Measure(key) }).ToArray();
            if (rows.Any(row => row.Item == null || row.Item.Unit != rows[0].Item.Unit)) { return Missing(Message("UnitMismatch")); }
            var usable = rows.Where(row => row.Item.Value is double value && double.IsFinite(value));
            if (mode == GeometryMeasurementMode.ResultFilter)
            {
                double lower = GetDouble(step.Parameters, "FilterMinimum", double.NegativeInfinity);
                double upper = GetDouble(step.Parameters, "FilterMaximum", double.PositiveInfinity);
                usable = usable.Where(row => row.Item.Value >= lower && row.Item.Value <= upper);
            }
            else if (mode == GeometryMeasurementMode.ResultSort)
            {
                // Stable ties retain the producer order. Ranks are one-based and never replace IDs.
                usable = Read("SortDirection") == "Ascending" ? usable.OrderBy(row => row.Item.Value)
                    : usable.OrderByDescending(row => row.Item.Value);
                if (Read("FirstRank").Length > 0) { usable = usable.Skip(PositiveInteger(Read("FirstRank")) - 1); }
                if (Read("TakeCount").Length > 0) { usable = usable.Take(PositiveInteger(Read("TakeCount"))); }
            }
            var selected = usable.ToArray();
            var result = new Selection
            {
                Success = true, ResultStatus = VisionToolResultStatus.Passed, Message = Message("Mode." + mode), Rows = selected
            };
            result.Metrics[VisionPipelineKnownMetrics.ResultCount] = selected.Length;
            // Preserve missing measurements in the report and in subsequent same-field selections.
            var unavailable = rows.Where(row => !row.Item.Value.HasValue || !double.IsFinite(row.Item.Value.Value))
                .Select(row => row.Item.Value.HasValue ? row.Item with { State = "Unavailable", Value = null, Reason = "NonFinite" } : row.Item).ToArray();
            if (mode == GeometryMeasurementMode.ResultStatistics)
            {
                result.Metrics["Stats.MissingCount"] = unavailable.Length;
                if (selected.Length == 0) { VisionPipelineJudgment.MarkNg(result, Message("SeriesUnavailable")); }
                else if (!AddStatistics(result, selected)) { return Missing(Message("SeriesUnavailable")); }
            }
            else if (rows.Length > 0 && unavailable.Length == rows.Length)
            {
                VisionPipelineJudgment.MarkNg(result, Message("SeriesUnavailable"));
            }
            foreach (var row in selected)
            {
                token.ThrowIfCancellationRequested();
                if (row.Point is Point2d point)
                {
                    result.Overlays.Add(new VisionToolOverlay { Kind = VisionToolOverlayKind.Point, Center = ToPointF(point), Label = row.Id });
                }
            }
            VisionPipelineMeasurementItems.Set(result, selected.Select(row => row.Item).Concat(unavailable));
            result.ResultImage = input.Clone();
            result.Elapsed = clock.Elapsed;
            return result;
        }

        private static Row[] Compare(Row[] a, Row[] b, double tolerance, string operation, CancellationToken token)
        {
            // Count both directions. The O(A × B) scan stores no pair matrix and never picks a nearest tie.
            var counts = new int[a.Length];
            var reverse = new int[b.Length];
            var partner = new int[a.Length];
            for (int i = 0; i < a.Length; i++)
            {
                token.ThrowIfCancellationRequested();
                Point2d p = a[i].Point.Value;
                for (int j = 0; j < b.Length; j++)
                {
                    Point2d q = b[j].Point.Value;
                    if (Math.Abs(p.X - q.X) > tolerance || double.Hypot(p.X - q.X, p.Y - q.Y) > tolerance) { continue; }
                    counts[i]++;
                    reverse[j]++;
                    partner[i] = j;
                }
            }
            return a.Where((row, i) => operation switch
            {
                "Common" => counts[i] == 1 && reverse[partner[i]] == 1,
                "Exclude" => counts[i] == 0,
                _ => counts[i] > 1 || counts[i] == 1 && reverse[partner[i]] > 1
            }).ToArray();
        }

        private static bool AddStatistics(VisionToolResult result, Row[] rows)
        {
            string unit = rows[0].Item.Unit;
            string suffix = Units.FirstOrDefault(pair => pair.Unit == unit).Suffix;
            if (suffix == null) { return false; }
            double[] values = rows.Select(row => row.Item.Value.Value).OrderBy(value => value).ToArray();
            double mean = values.Average();
            int mid = values.Length / 2;
            double median = values.Length % 2 == 1 ? values[mid] : values[mid - 1] / 2 + values[mid] / 2;
            double deviation = Math.Sqrt(values.Average(value => (value - mean) * (value - mean)));
            double[] measures = { values[0], values[^1], mean, median, deviation, values[^1] - values[0] };
            if (!measures.All(double.IsFinite)) { return false; }
            for (int i = 0; i < Statistics.Length; i++) { result.Metrics["Stats." + Statistics[i] + suffix] = measures[i]; }
            return true;
        }
    }
}
