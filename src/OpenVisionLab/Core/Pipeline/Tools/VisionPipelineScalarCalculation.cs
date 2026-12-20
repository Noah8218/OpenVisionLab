using OpenCvSharp;
using OpenVisionLab.Core.Integration;
using OpenVisionLab.Vision2D.Pipeline;
using OpenVisionLab.Vision2D.Tool;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using static OpenVisionLab.VisionPipelineGeometryMeasureService;

namespace OpenVisionLab
{
    internal static class VisionPipelineScalarCalculation
    {
        private sealed record Operand(double Value, string Unit, string Location, string Site);
        internal static readonly string[] Operations = { "Difference", "AbsoluteDifference", "Ratio", "Sum", "Mean" };

        internal static bool IsCalculation(VisionPipelineStep step) =>
            IsGeometryMeasure(step?.ToolType) && TryGetMode(step, out var mode) && mode == GeometryMeasurementMode.ScalarCalculation;

        internal static IEnumerable<string> Keys(VisionPipelineStep step)
        {
            if (VisionPipelineMatchRepeat.IsEnabled(step))
            {
                return VisionPipelineMatchRepeat.GetAggregateMetricKeys(step).Concat(VisionPipelineMatchRepeat.GetSelectedMeasurementKeys(step));
            }

            if (IsGeometryMeasure(step.ToolType) && TryGetMode(step, out var mode))
            {
                if (mode == GeometryMeasurementMode.ResultStatistics)
                    return VisionPipelineResultSeries.StatisticKeys(GetString(step.Parameters, SourceFeatureAParameter));
                string[] items = mode switch
                {
                    GeometryMeasurementMode.FeatureLayout => new[] { "PositionX", "PositionY", "ErrorX", "ErrorY", "Residual" },
                    GeometryMeasurementMode.FeatureRow => new[] { "Position", "Pitch" },
                    GeometryMeasurementMode.ContourDeviation => new[] { "SignedDeviation" },
                    GeometryMeasurementMode.RadialProfile => new[] { "RadialThickness" },
                    _ => Array.Empty<string>()
                };
                var keys = VisionPipelineKnownMetrics.GetProfileMetricNames(mode);
                if (keys != null) { return keys.Concat(items); }
                if (items.Length > 0) { return AggregateKeys(step).Concat(items); }
            }

            return AggregateKeys(step);
        }

        private static IEnumerable<string> AggregateKeys(VisionPipelineStep step) =>
            VisionPipelineKnownMetrics.GetMetricNamesForTool(step.ToolType).Where(key => OutputKey(TwoDIntegrationMetricUnits.Resolve(key)) != null);

        // These metrics predate the typed links. Preserve their published legacy metadata.
        internal static string MeasurementUnit(string metric) => metric?.ToUpperInvariant() switch
        {
            "MEANVALUEMIN" or "MEANVALUEMAX" or "MEANVALUEAVG" => "GV",
            _ => TwoDIntegrationMetricUnits.Resolve(metric)
        };

        private static string OutputKey(string unit) => unit switch
        {
            "px" => "Calculation.Px",
            "mm" => "Calculation.Mm",
            "px²" => "Calculation.Px2",
            "deg" => "Calculation.Deg",
            "count" => "Calculation.Count",
            "GV" => "Calculation.GV",
            "unitless" => "Calculation.Ratio",
            _ => null
        };

        internal static string GetSourceError(VisionPipelineStep step, IReadOnlyList<VisionPipelineStep> earlier)
        {
            if (!Operations.Contains(GetString(step.Parameters, "Calculation"))) { return Message("InvalidOperand"); }
            foreach (string side in new[] { "A", "B" })
            {
                string name = GetString(step.Parameters, "SourceStep" + side);
                var sources = earlier.Where(row => row?.Enabled == true && Same(row.Name, name)).Take(2).ToArray();
                if (name.Length == 0 || sources.Length != 1 || !Same(sources[0].InputLayer, step.InputLayer)
                    || sources[0].InputDisplayOnly || sources[0].OutputDisplayOnly
                    || !Keys(sources[0]).Contains(GetString(step.Parameters, "SourceFeature" + side), StringComparer.OrdinalIgnoreCase)
                    || VisionPipelineLineFixtureService.FindSourceFrameOverwrite(sources[0], earlier, step.InputLayer) != null)
                {
                    return Message("InvalidOperand");
                }
            }
            return null;
        }

        internal static VisionToolResult Execute(VisionPipelineStep step, Mat input, VisionPipelineRunResult run)
        {
            var clock = Stopwatch.StartNew();
            VisionToolResult Missing(string reason) => VisionPipelineJudgment.Unmeasured(Message(reason), clock.Elapsed, input.Clone());
            if (GetSourceError(step, run.StepResults.Select(row => row.Step).ToArray()) != null) { return Missing("InvalidOperand"); }

            string operation = GetString(step.Parameters, "Calculation");
            bool typedUnits = operation is "Sum" or "Mean";

            Operand Resolve(string side)
            {
                string name = GetString(step.Parameters, "SourceStep" + side);
                string key = GetString(step.Parameters, "SourceFeature" + side);
                string location = GetString(step.Parameters, "Location" + side);
                var row = run.StepResults.Single(item => item.Step.Enabled && Same(item.Step.Name, name));
                if (row.Skipped || !row.AcceptancePassed || row.ToolResult?.Success != true
                    || row.ToolResult.HasError || row.ToolResult.ResultStatus != VisionToolResultStatus.Passed
                    || VisionPipelineJudgment.Observation(row.ToolResult) == VisionPipelineObservation.Unmeasured) { return null; }
                if (location.Length == 0)
                {
                    if (!row.ToolResult.Metrics.TryGetValue(key, out double value) || !double.IsFinite(value)) { return null; }
                    var inherited = IsCalculation(row.Step) ? VisionPipelineMeasurementItems.Get(row.ToolResult).SingleOrDefault() : null;
                    string identity = string.IsNullOrEmpty(inherited?.SourceId) ? null : inherited.SourceId;
                    return new Operand(value, typedUnits ? MeasurementUnit(key) : TwoDIntegrationMetricUnits.Resolve(key), identity, inherited?.SiteId);
                }

                bool repeat = VisionPipelineMatchRepeat.IsEnabled(row.Step);
                var matching = VisionPipelineMeasurementItems.Get(row.ToolResult).Where(item => Same(item.Metric, key)
                    && (repeat ? item.SourceId == location || item.SiteId == location : item.Id == location)).Take(2).ToArray();
                if (matching.Length != 1 || matching[0].Value is not double measured || !double.IsFinite(measured)) { return null; }
                var selected = matching[0];
                string id = repeat ? "match:" + selected.SourceId : row.Step.Name + "/" + selected.Id;
                return new Operand(measured, selected.Unit, id, selected.SiteId);
            }

            var a = Resolve("A");
            var b = Resolve("B");
            if (a == null || b == null || a.Location != b.Location
                || !string.IsNullOrEmpty(a.Site) && !string.IsNullOrEmpty(b.Site) && a.Site != b.Site) { return Missing("NoOperand"); }
            if (a.Unit != b.Unit || OutputKey(a.Unit) == null) { return Missing("UnitMismatch"); }
            if (operation == "Ratio" && b.Value == 0D) { return Missing("ZeroDivision"); }
            double value = operation switch
            {
                "Difference" => a.Value - b.Value,
                "AbsoluteDifference" => Math.Abs(a.Value - b.Value),
                "Sum" => a.Value + b.Value,
                "Mean" => Math.Sign(a.Value) == Math.Sign(b.Value) && Math.Abs(a.Value) > double.MaxValue - Math.Abs(b.Value)
                    ? a.Value / 2D + b.Value / 2D : (a.Value + b.Value) / 2D,
                _ => a.Value / b.Value
            };
            if (!double.IsFinite(value)) { return Missing("NoOperand"); }
            string unit = operation == "Ratio" ? "unitless" : a.Unit;
            string key = OutputKey(unit);
            var result = VisionToolResult.Passed(input.Clone(), clock.Elapsed,
                new Dictionary<string, double> { [VisionPipelineKnownMetrics.ResultCount] = 1, [key] = value });
            result.Message = Message(operation);
            VisionPipelineMeasurementItems.Set(result, new[]
            {
                new VisionPipelineMeasurementItem(a.Location ?? "1", a.Location ?? string.Empty, "Measured", key, unit, value, string.Empty)
                {
                    SiteId = string.IsNullOrEmpty(a.Site) ? b.Site : a.Site
                }
            });
            return result;
        }

        private static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
    }
}
