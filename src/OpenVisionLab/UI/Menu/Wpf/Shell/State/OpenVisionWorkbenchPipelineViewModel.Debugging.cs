using OpenVisionLab.Core;
using OpenVisionLab.Vision2D.Pipeline;
using OpenVisionLab.Vision2D.Tool;
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenVisionLab
{
    public sealed partial class OpenVisionWorkbenchPipelineViewModel
    {
        private const string ClearWatchMetric = "$clear";
        public sealed record WatchMetricChoice(string Key, string Label);

        public IReadOnlyList<WatchMetricChoice> WatchMetricChoices
        {
            get
            {
                if (selectedIndex < 0 || selectedIndex >= pipeline.Steps.Count) return Array.Empty<WatchMetricChoice>();
                var names = VisionPipelineKnownMetrics.GetMetricNamesForTool(pipeline.Steps[selectedIndex].ToolType);
                var current = IsResultPrevious(selectedIndex) ? null : GetResult(selectedIndex);
                return new[] { new WatchMetricChoice(ClearWatchMetric, this["Workbench.Flow.WatchMetric"]) }
                    .Concat(names.Concat(current?.Metrics.Keys ?? Enumerable.Empty<string>())
                        .Append(SelectedWatchMetric).Where(name => name != ClearWatchMetric && !string.IsNullOrWhiteSpace(name))
                        .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(name => name, StringComparer.CurrentCultureIgnoreCase)
                        .Select(name => new WatchMetricChoice(name, OpenVisionPipelineReviewResultPresenter.WorkbenchMetricName(name))))
                    .ToArray();
            }
        }

        public string SelectedWatchMetric
        {
            get => selectedIndex >= 0 && selectedIndex < stepIds.Count
                ? watchedMetrics.GetValueOrDefault(stepIds[selectedIndex], ClearWatchMetric) : ClearWatchMetric;
            set
            {
                if (raisingState || !CanEditSelected || value == null || SelectedWatchMetric == value) return;
                Guid id = stepIds[selectedIndex];
                if (value == ClearWatchMetric) watchedMetrics.Remove(id);
                else watchedMetrics[id] = value;
                RefreshRows();
            }
        }

        private string FormatWatchedMetric(int index)
        {
            if (!watchedMetrics.TryGetValue(stepIds[index], out string metric)) return string.Empty;
            var summary = IsResultPrevious(index) ? null : GetResult(index);
            string value = summary is { Executed: true, Skipped: false, IsToolError: false }
                && summary.Metrics.TryGetValue(metric, out double number) && double.IsFinite(number)
                ? OpenVisionPipelineReviewResultPresenter.WorkbenchMetricValue(metric, number)
                : "—";
            return OpenVisionPipelineReviewResultPresenter.WorkbenchMetricName(metric) + "  ·  " + value;
        }

        private void MarkParameterResultsStale(int from)
        {
            if (results.Count == 0 || from < 0 || from >= pipeline.Steps.Count || !VisionPipelineStepEditService.Validate(pipeline, SourceLayers()).Success)
            {
                MarkStale(from);
                return;
            }

            var plan = CopyWorkingPipeline();
            VisionPipelineNormalizer.NormalizeForRun(plan);
            var links = VisionPipelineStepLinks.Resolve(plan.Steps);
            // Reuse only completed, independent threshold results with a resolved image route.
            var affected = VisionPipelineRerunPlanner.Affected(links, from, index =>
                IsResultPrevious(index)
                || GetResult(index) is not { Executed: true, Skipped: false, Success: true }
                || !VisionPipelineStepLinks.Same(plan.Steps[index].ToolType, "Threshold"));

            foreach (int index in results.Keys.Where(index => index >= from && affected[index])) stale.Add(index);
            if (hasFinalResult) finalStale = true;
        }

        internal static bool BreakpointMatches(string reason, VisionPipelineStepResult row)
        {
            if (string.IsNullOrEmpty(reason) || row is not { Skipped: false, ToolResult.Success: true }
                || row.ToolResult.HasError || row.ToolResult.ResultStatus != VisionToolResultStatus.Passed) return false;
            var observation = VisionPipelineJudgment.Observation(row.ToolResult);
            return reason switch
            {
                "Ng" => observation == VisionPipelineObservation.Completed && !row.AcceptancePassed,
                "NoDetection" => observation == VisionPipelineObservation.NoDetection,
                "Unavailable" => observation == VisionPipelineObservation.Unmeasured
                    || (row.Step is { UseAcceptance: true } step && (step.UseAcceptanceMetricMinimum || step.UseAcceptanceMetricMaximum)
                        && !string.IsNullOrWhiteSpace(step.AcceptanceMetricName)
                        && (!row.ToolResult.Metrics.TryGetValue(step.AcceptanceMetricName, out double value) || !double.IsFinite(value))),
                _ => false
            };
        }
    }
}
