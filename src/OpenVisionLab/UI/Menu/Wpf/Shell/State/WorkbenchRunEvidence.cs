using OpenVisionLab.Vision2D.Pipeline;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using static OpenVisionLab.VisionPipelineStepLinks;

namespace OpenVisionLab
{
    // The runner's pass flag includes acceptance. Do not infer detection from that flag.
    internal static class WorkbenchRunEvidence
    {
        private static string Number(double value) => value.ToString("G9", CultureInfo.CurrentCulture);

        internal static bool IsZero(VisionPipelineStepResultSummary row) =>
            row is { Executed: true, Skipped: false, IsToolError: false } &&
            row.Metrics.TryGetValue("ResultCount", out double count) && count == 0;

        private static string Decision(VisionPipelineStep step, VisionPipelineStepResultSummary row)
        {
            if (row.IsAcceptanceNg) return "NG";
            if (row.IsToolError || !row.Success || !OpenVisionWorkbenchPipelineViewModel.IsJudged(step))
                return OpenVisionLanguageService.T("Workbench.Status.NoVerdict");
            return "OK";
        }

        internal static string Run(VisionPipelineStep step, VisionPipelineStepResultSummary row, bool previous)
        {
            if (!step.Enabled) return OpenVisionLanguageService.T("Workbench.Status.Disabled");
            if (previous) return OpenVisionLanguageService.T("Workbench.Status.Previous");
            if (row?.ExecutionState == VisionPipelineResultSummaryService.CancelledState)
                return OpenVisionLanguageService.T("Workbench.Status.Cancelled");
            if (row?.ExecutionState == VisionPipelineResultSummaryService.NotRunAfterFailureState)
                return OpenVisionLanguageService.T("Workbench.Status.NotRun");
            if (row?.Skipped == true) return row.ExecutionState == VisionPipelineResultSummaryService.BypassedState
                ? Text("Bypassed") : OpenVisionLanguageService.T("Workbench.Status.Disabled");
            if (row?.Executed != true) return OpenVisionLanguageService.T("Workbench.Status.NotRun");
            return row.IsToolError || !row.Success && !row.IsAcceptanceNg ? Text("Failed") : Text("Executed");
        }

        internal static string Summary(VisionPipelineStep step, VisionPipelineStepResultSummary row, bool previous)
        {
            string status = Run(step, row, previous);
            if (previous || row?.Executed != true || row.Skipped || row.IsToolError || !step.Enabled)
                return status;
            var parts = new List<string> { status };
            if (row.Metrics.TryGetValue("ResultCount", out var count) && double.IsFinite(count))
                parts.Add(Format(VisionPipelineGeometryMeasureService.IsGeometryMeasure(step.ToolType) ? "MeasuredCount" : "Count", count));
            int rejected = row.ObjectResults.Count(x => !x.Accepted);
            if (rejected > 0) parts.Add(Format("RejectedCount", rejected));
            if (row.Metrics.TryGetValue("Stats.MissingCount", out double missing) && missing > 0)
                parts.Add(Format("UnavailableCount", missing));
            string decision = Decision(step, row);
            parts.Add(decision is "OK" or "NG" ? Format("Decision", decision) : decision);
            if (step.UseAcceptance && !string.IsNullOrWhiteSpace(step.AcceptanceMetricName))
            {
                string metric = step.AcceptanceMetricName;
                if (!Same(metric, "ResultCount"))
                    parts.Add(row.Metrics.TryGetValue(metric, out var value) && double.IsFinite(value)
                        ? OpenVisionPipelineReviewResultPresenter.WorkbenchMetricValue(metric, value)
                        : metric + " · " + Text("Unavailable"));
                if (step.UseAcceptanceMetricMinimum) parts.Add(Format("Minimum", Number(step.AcceptanceMetricMinimum)));
                if (step.UseAcceptanceMetricMaximum) parts.Add(Format("Maximum", Number(step.AcceptanceMetricMaximum)));
            }
            return string.Join(" · ", parts);
        }

        private static string ItemText(string code)
        {
            if (string.IsNullOrWhiteSpace(code)) return string.Empty;
            string key = "Workbench.MeasurementText." + code;
            string value = OpenVisionLanguageService.T(key);
            return value == key ? code : value;
        }

        internal static string Details(IList<VisionPipelineStep> steps, int index, int[][] links, Func<int, VisionPipelineStepResultSummary> current)
        {
            var lines = new List<string>();
            foreach (int i in Dependencies(links, index))
            {
                var row = current(i);
                var step = steps[i];
                lines.Add($"{i + 1:00}  {step.Name}  ·  {Summary(step, row, false)}");
                if (VisionPipelineRunCondition.Configured(step))
                    lines.Add(Format("OnDecision", Read(step, VisionPipelineRunCondition.Source), Read(step, VisionPipelineRunCondition.Decision)));
                if (row == null) continue;
                if (row.IsAcceptanceNg || row.IsToolError || row.Skipped || !row.Executed)
                {
                    string hint = IsZero(row) && MatchingEvidence(row).Length > 0 ? Text("EmptyMatch")
                        : !string.IsNullOrWhiteSpace(row.DiagnosticHint) ? row.DiagnosticHint : row.Message;
                    if (hint?.StartsWith("Result Count ", StringComparison.Ordinal) == true)
                        hint = OpenVisionLanguageService.T("PipelineReview.Metric.ResultCount") + hint["Result Count".Length..];
                    if (!string.IsNullOrWhiteSpace(hint)) lines.Add(hint);
                }
                if (!row.Executed || row.Skipped) continue;
                foreach (var entry in row.MeasurementItems.Where(x => !x.Value.HasValue || !string.IsNullOrWhiteSpace(x.Reason)).Take(8))
                {
                    string value = entry.Value.HasValue && double.IsFinite(entry.Value.Value)
                        ? Number(entry.Value.Value) + " " + entry.Unit : Text("Unavailable");
                    lines.Add(string.Join(" · ", new[] { entry.SiteId, entry.Id, entry.SourceId, ItemText(entry.State),
                        ItemText(entry.Reason), value }.Where(x => !string.IsNullOrWhiteSpace(x)).Distinct()));
                }
                foreach (var obj in row.ObjectResults.Where(item => !item.Accepted).Take(8))
                {
                    string reason = ItemText(obj.RejectReasonCode);
                    if (obj.RejectReasonCode == "AreaBelowMinimum") reason += $" ({Number(obj.Area)} < {obj.AppliedMinimumArea} px²)";
                    if (obj.RejectReasonCode == "AreaAboveMaximum") reason += $" ({Number(obj.Area)} > {obj.AppliedMaximumArea} px²)";
                    lines.Add($"{obj.CandidateId}  ({Number(obj.CenterX)}, {Number(obj.CenterY)})  ·  {reason}");
                }
                if (row.MeasurementItems.Count(x => !x.Value.HasValue || !string.IsNullOrWhiteSpace(x.Reason)) > 8 ||
                    row.ObjectResults.Count(x => !x.Accepted) > 8) lines.Add(Text("SeeTable"));
            }
            return string.Join(Environment.NewLine, lines);
        }
    }

}
