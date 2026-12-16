using OpenVisionLab.Vision2D.Pipeline;
using OpenVisionLab.Vision2D.Tool;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace OpenVisionLab
{
    internal static class VisionPipelineAcceptanceComparison
    {
        internal const string Minimum = "RequiredCount";
        internal const string Locations = "RequiredLocations";

        internal static bool HasRequirements(VisionPipelineStep step) => step?.UseAcceptance == true
            && (Read(step, Minimum).Length > 0 || Read(step, Locations).Length > 0);

        internal static string GetSettingsError(VisionPipelineStep step)
        {
            if (!HasRequirements(step)) { return null; }
            string count = Read(step, Minimum);
            string ids = Read(step, Locations);
            if (count.Length > 0 && !int.TryParse(count, NumberStyles.None, CultureInfo.InvariantCulture, out _)
                || ids.Length > 0 && ids.Split(',').Any(string.IsNullOrWhiteSpace))
            {
                return Text("RequirementsInvalid");
            }
            return null;
        }

        internal static VisionPipelineAcceptanceResult Combine(VisionPipelineStep step, VisionToolResult result, VisionPipelineAcceptanceResult original)
        {
            if (!HasRequirements(step) || result?.Success != true) { return original; }
            string error = GetSettingsError(step);
            if (error != null) { return new VisionPipelineAcceptanceResult { Passed = false, Message = error }; }

            var details = new List<string>();
            bool passed = original.Passed;
            void Check(bool ok, string description)
            {
                details.Add((ok ? "OK " : "NG ") + description);
                passed &= ok;
            }

            if (step.UseAcceptanceMetricMinimum || step.UseAcceptanceMetricMaximum)
            {
                bool available = result.Metrics.TryGetValue(step.AcceptanceMetricName ?? string.Empty, out double actual) && double.IsFinite(actual);
                string lower = step.UseAcceptanceMetricMinimum ? step.AcceptanceMetricMinimum.ToString("G", CultureInfo.CurrentCulture) : "−∞";
                string upper = step.UseAcceptanceMetricMaximum ? step.AcceptanceMetricMaximum.ToString("G", CultureInfo.CurrentCulture) : "∞";
                string observed = available ? actual.ToString("G8", CultureInfo.CurrentCulture) : Text("Missing");
                Check(available && (!step.UseAcceptanceMetricMinimum || actual >= step.AcceptanceMetricMinimum)
                    && (!step.UseAcceptanceMetricMaximum || actual <= step.AcceptanceMetricMaximum),
                    $"{step.AcceptanceMetricName} {observed} [{lower}, {upper}]");
            }
            if (!original.Passed && (details.Count == 0 || !details[0].StartsWith("NG ", StringComparison.Ordinal)
                || step.MaxElapsedMilliseconds > 0 || !string.IsNullOrEmpty(step.RequiredMessageText) || !step.ExpectedSuccess))
            {
                details.Add(original.Message);
            }

            bool repeated = VisionPipelineMatchRepeat.IsEnabled(step);
            if (int.TryParse(Read(step, Minimum), out int minimum))
            {
                string metric = repeated ? VisionPipelineMatchRepeat.ValidCountMetric : VisionPipelineKnownMetrics.ResultCount;
                bool present = result.Metrics.TryGetValue(metric, out double count) && double.IsFinite(count);
                string actual = present ? count.ToString("G", CultureInfo.CurrentCulture) : Text("Missing");
                Check(present && count >= minimum, $"{Text("RequiredCount")} {minimum} ({actual})");
            }

            var items = VisionPipelineMeasurementItems.Get(result);
            foreach (string id in Read(step, Locations).Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
            {
                bool measured = items.Any(item => (repeated ? item.SiteId == id || item.SourceId == id : item.Id == id)
                    && item.Value is double value && double.IsFinite(value) && item.State is not ("Extra" or "Outside" or "Unassigned"));
                Check(measured, $"{id}" + (measured ? string.Empty : " " + Text("Missing")));
            }

            return new VisionPipelineAcceptanceResult { Passed = passed, Message = string.Join(" · ", details) };
        }

        internal static string Preview(VisionPipelineStep executedStep, VisionPipelineStepResultSummary stored, VisionPipelineStep draft)
        {
            if (executedStep == null || stored == null || draft == null || !draft.UseAcceptance || !stored.Executed
                || stored.Skipped || stored.IsToolError || stored.Metrics.Count == 0 || !SameDetection(executedStep, draft)
                || stored.Name != executedStep.Name || stored.ToolType != executedStep.ToolType)
            {
                return Text("PreviewRerun");
            }

            // Never pass the recorded dictionary to the evaluator. In particular, zero-count handling can add entries.
            using var copy = new VisionToolResult
            {
                Success = true,
                Elapsed = TimeSpan.FromMilliseconds(stored.ElapsedMilliseconds),
                Message = stored.Message
            };
            foreach (var pair in stored.Metrics) { copy.Metrics.Add(pair.Key, pair.Value); }
            VisionPipelineMeasurementItems.Set(copy, stored.MeasurementItems);
            var original = VisionPipelineExecutionService.EvaluateAcceptance(executedStep, copy);
            // A tool gate cannot be overturned by editing a numeric limit.
            if (stored.IsAcceptanceNg == original.Passed || stored.IsAcceptanceNg && stored.AcceptanceMessage != original.Message)
            {
                return Text("PreviewRerun");
            }
            var preview = VisionPipelineExecutionService.EvaluateAcceptance(draft, copy);
            string verdict = string.Format(CultureInfo.CurrentCulture, Text("PreviewResult"), original.Passed ? "OK" : "NG", preview.Passed ? "OK" : "NG");
            string key = draft.AcceptanceMetricName ?? string.Empty;
            string label = VisionPipelineKnownMetrics.GetDisplayName(key);
            string detail = preview.Message;
            if (!string.IsNullOrEmpty(key))
            {
                detail = detail.Replace(key, label, StringComparison.Ordinal);
                if (preview.Passed && !HasRequirements(draft) && copy.Metrics.TryGetValue(key, out double value))
                {
                    detail = $"{label} {value:0.###}";
                }
            }
            return string.IsNullOrWhiteSpace(detail) ? verdict : verdict + " · " + detail;
        }

        internal static bool SameDetection(VisionPipelineStep original, VisionPipelineStep draft)
        {
            static IEnumerable<KeyValuePair<string, string>> Parameters(VisionPipelineStep step) =>
                step.Parameters.Where(pair => pair.Key is not (Minimum or Locations)).OrderBy(pair => pair.Key, StringComparer.Ordinal);
            return original.Name == draft.Name && original.ToolType == draft.ToolType && original.Enabled == draft.Enabled
                && original.InputLayer == draft.InputLayer && original.OutputLayer == draft.OutputLayer
                && original.InputDisplayOnly == draft.InputDisplayOnly && original.OutputDisplayOnly == draft.OutputDisplayOnly
                && Parameters(original).SequenceEqual(Parameters(draft));
        }

        private static string Read(VisionPipelineStep step, string name) => VisionPipelineGeometryMeasureService.GetString(step.Parameters, name);
        private static string Text(string key) => OpenVisionLanguageService.T("Workbench.Acc." + key);
    }
}
