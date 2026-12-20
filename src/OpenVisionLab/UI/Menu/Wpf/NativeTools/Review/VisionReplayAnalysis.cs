using OpenVisionLab.Core.Integration;
using OpenVisionLab.Vision2D.Pipeline;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;

namespace OpenVisionLab
{
    internal sealed record VisionReplayTiming(string Tool, int Count, double Total, double Mean, double P95, double Share)
    {
        public double BarFraction { get; init; }
        public string DisplayValue { get; init; }
        public string Runs => string.Format(VisionReplayAnalysis.Text("TimingRuns"), Count);
        public string Detail => string.Format(VisionReplayAnalysis.Text("TimeDetail"), Count, Total, Share, Mean, P95);
    }

    internal sealed record VisionReplayPoint(string Image, double? Value, bool Outside, double Position)
    {
        internal int Index { get; init; }
        public string ImageLabel => $"{Index + 1} · {Image}";
        public double? MarginToLimit { get; init; }
        public string DistanceText => MarginToLimit is double delta ? string.Format(VisionReplayAnalysis.Text("ToLimit"), delta) : "";
        public double Offset => Position * 320;
        public string Display => Value == null ? VisionReplayAnalysis.Text("Missing")
            : Value.Value.ToString("G") + (Outside ? "  ·  " + VisionReplayAnalysis.Text("Outside") : "");
    }

    internal sealed record VisionReplayDistribution(string Summary, VisionReplayPoint[] Points)
    {
        public double? Low { get; init; }
        public double? High { get; init; }
        public bool HasBounds => Low != null || High != null;
    }

    // Every projection is read-only. Match step positions as well as names so a skipped tool cannot shift later values.
    internal static class VisionReplayAnalysis
    {
        private sealed record Definition(int Index, Dictionary<string, string> Fields);

        internal static string Text(string key) => OpenVisionLanguageService.T("VisionTool.Replay." + key);

        internal static VisionReplayTiming[] Timings(VisionPipeline pipeline, VisionReplayResult[] runs)
        {
            var rows = new List<VisionReplayTiming>();
            double sum = 0;
            for (int i = 0; i < pipeline.Steps.Count; i++)
            {
                var step = pipeline.Steps[i];
                if (!step.Enabled) { continue; }
                var stats = VisionPipelineBatchRunSummaryStorage.CalculateStatistics(runs.Select(run =>
                    new VisionPipelineBatchSampleRunResult { TotalMilliseconds = At(run, i, step)?.Milliseconds ?? 0 }));
                if (stats.TimingCount == 0) { continue; }
                double total = stats.TimingCount * stats.AverageMilliseconds;
                sum += total;
                string label = step.Name?.StartsWith($"{i + 1:00} ", StringComparison.Ordinal) == true
                    ? step.Name : $"{i + 1:00} · {step.Name}";
                rows.Add(new VisionReplayTiming($"{label} ({step.ToolType})", stats.TimingCount, total,
                    stats.AverageMilliseconds, stats.P95Milliseconds, 0));
            }
            return rows.OrderByDescending(row => row.P95).Select(row => row with { Share = row.Total / sum }).ToArray();
        }

        internal static VisionReplayTiming[] RankTimings(VisionReplayTiming[] rows, int mode)
        {
            if (rows.Length == 0) return rows;
            double Metric(VisionReplayTiming row) => mode switch { 1 => row.Share, 2 => row.Mean, _ => row.P95 };
            double maximum = mode == 1 ? 1 : rows.Max(Metric);
            return rows.OrderByDescending(Metric).Select(row => row with
            {
                BarFraction = maximum > 0 ? Metric(row) / maximum : 0,
                DisplayValue = mode == 1 ? row.Share.ToString("P1")
                    : string.Format(Text("TimingMilliseconds"), Metric(row))
            }).ToArray();
        }

        internal static VisionReplayStep At(VisionReplayResult run, int index, VisionPipelineStep step)
        {
            var value = run?.Steps.ElementAtOrDefault(index);
            return value?.Name == step.Name ? value : null;
        }

        internal static string MetricName(string key)
        {
            string name = OpenVisionPipelineReviewResultPresenter.WorkbenchMetricName(key);
            string unit = TwoDIntegrationMetricUnits.Resolve(key);
            return unit is "unknown" or "count" or "unitless" or "score" or "fraction" ? name : $"{name} ({unit})";
        }

        internal static VisionReplayDistribution Distribution(VisionPipelineStep step, string key,
            (string Image, VisionReplayStep Data)[] rows)
        {
            bool gated = step.UseAcceptance && string.Equals(step.AcceptanceMetricName, key, StringComparison.OrdinalIgnoreCase);
            double? lower = gated && step.UseAcceptanceMetricMinimum ? step.AcceptanceMetricMinimum : null;
            double? upper = gated && step.UseAcceptanceMetricMaximum ? step.AcceptanceMetricMaximum : null;
            var values = rows.Select(row => row.Data != null && row.Data.Metrics.TryGetValue(key, out double value) && double.IsFinite(value)
                ? (double?)value : null).ToArray();
            var measured = values.OfType<double>().ToArray();
            double min = measured.Length == 0 ? 0 : measured.Min();
            double max = measured.Length == 0 ? 0 : measured.Max();
            double? Distance(double? value)
            {
                if (!value.HasValue || (lower == null && upper == null)) return null;
                return Math.Min(Math.Abs(value.Value - (lower ?? double.NegativeInfinity)), Math.Abs(value.Value - (upper ?? double.PositiveInfinity)));
            }
            var points = rows.Select((row, i) => new VisionReplayPoint(row.Image, values[i], values[i] < lower || values[i] > upper,
                values[i] == null || max == min ? 0.5 : (values[i].Value - min) / (max - min)) { Index = i, MarginToLimit = Distance(values[i]) }).ToArray();
            string bounds = lower == null && upper == null ? Text("NoBounds")
                : string.Format(Text("Bounds"), lower?.ToString("G") ?? "−∞", upper?.ToString("G") ?? "∞", points.Count(p => p.Outside));
            string range = measured.Length == 0 ? "—" : $"{min:G} … {max:G}";
            return new VisionReplayDistribution(string.Format(Text("Spread"), measured.Length, rows.Length, range, bounds), points) { Low = lower, High = upper };
        }

        internal static string Changes(VisionPipeline first, VisionPipeline second)
        {
            if (first == null || second == null) { return Text("NeedBoth"); }
            var changes = new List<string>();
            var a = Steps(first);
            var b = Steps(second);
            foreach (var key in a.Keys.Union(b.Keys))
            {
                a.TryGetValue(key, out var left);
                b.TryGetValue(key, out var right);
                var lines = new List<string>();
                if (left == null || right == null)
                {
                    lines.Add(left == null ? Text("Added") : Text("Removed"));
                }
                else
                {
                    if (left.Index != right.Index) { lines.Add($"# {left.Index} → {right.Index}"); }
                    foreach (string name in left.Fields.Keys.Union(right.Fields.Keys))
                    {
                        left.Fields.TryGetValue(name, out string before);
                        right.Fields.TryGetValue(name, out string after);
                        if (before == after) { continue; }
                        lines.Add($"{name}   {before ?? "—"} → {after ?? "—"}");
                    }
                }
                if (lines.Count > 0)
                {
                    var definition = right ?? left;
                    changes.Add($"#{definition.Index} · {key.Name} · {definition.Fields["ToolType"]}\n" + string.Join("\n", lines));
                }
            }
            return changes.Count == 0 ? Text("Same") : string.Join("\n\n", changes);

            static Dictionary<(string Name, int Occurrence), Definition> Steps(VisionPipeline pipeline)
            {
                var result = new Dictionary<(string, int), Definition>();
                var xml = XElement.Parse(System.Text.Encoding.UTF8.GetString(VisionPipelineExecutionPlan.SerializePipeline(pipeline)));
                int index = 0;
                foreach (var step in xml.Element("Steps").Elements("Step"))
                {
                    string name = (string)step.Element("Name") ?? "";
                    int occurrence = 1;
                    while (result.ContainsKey((name, occurrence))) { occurrence++; }
                    var fields = step.Elements().Where(item => item.Name != "Parameters")
                        .ToDictionary(item => item.Name.LocalName, item => item.HasElements ? item.ToString(SaveOptions.DisableFormatting) : item.Value);
                    foreach (var parameter in pipeline.Steps[index].Parameters)
                    {
                        string category = parameter.Key.Contains("ROI", StringComparison.OrdinalIgnoreCase) ? "ROI" : Text("Parameter");
                        fields[category + " · " + parameter.Key] = parameter.Value;
                    }
                    result.Add((name, occurrence), new Definition(++index, fields));
                }
                return result;
            }
        }
    }
}
