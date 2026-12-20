using OpenVisionLab.Vision2D.Pipeline;
using OpenVisionLab.Vision2D.Tool;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using static OpenVisionLab.VisionPipelineStepLinks;

namespace OpenVisionLab
{
    internal static class VisionPipelineRunCondition
    {
        internal const string Source = "RunWhenStep";
        internal const string Decision = "RunWhenDecision";
        internal const string Mode = "RunWhenMode";
        private const string Prefix = "RunWhen.";
        internal static readonly string[] Decisions = { "OK", "NG", "NoDetection", "Unmeasured" };

        internal sealed record Clause(string Step, string Outcome);

        internal static bool IsKey(string key) => Same(key, Source) || Same(key, Decision) || Same(key, Mode)
            || key.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase);
        internal static bool IsSourceKey(string key) => Same(key, Source)
            || IsKey(key) && key.EndsWith(".Step", StringComparison.OrdinalIgnoreCase);
        internal static bool Configured(VisionPipelineStep step) => step?.Parameters.Keys.Any(IsKey) == true;
        private static bool Typed(VisionPipelineStep step) => step.Parameters.Keys.Any(key => Same(key, Mode)
            || key.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase));

        internal static string Operator(VisionPipelineStep step) => Read(step, Mode) == "OR" ? "OR" : "AND";
        internal static string OutcomeText(string outcome) => outcome is "OK" or "NG" ? outcome : Text("Condition." + outcome);
        internal static string Describe(VisionPipelineStep step)
        {
            var clauses = Clauses(step);
            return clauses.Length == 0 ? Text("Always") : string.Join(" " + Operator(step) + " ",
                clauses.Select(clause => clause.Step + " · " + OutcomeText(clause.Outcome)));
        }

        internal static Clause[] Clauses(VisionPipelineStep step)
        {
            if (!Configured(step)) return Array.Empty<Clause>();
            if (!Typed(step)) return new[] { new Clause(Read(step, Source), Read(step, Decision)) };
            return Enumerable.Range(1, Math.Max(0, (step.Parameters.Keys.Count(IsKey) - 1) / 2))
                .Select(i => new Clause(Read(step, Field(i, "Step")), Read(step, Field(i, "Decision")))).ToArray();
        }

        internal static void Set(VisionPipelineStep step, string mode, IEnumerable<Clause> clauses)
        {
            foreach (string key in step.Parameters.Keys.Where(IsKey).ToArray()) step.Parameters.Remove(key);
            int i = 0;
            foreach (var clause in clauses)
            {
                step.Parameters[Field(++i, "Step")] = clause.Step;
                step.Parameters[Field(i, "Decision")] = clause.Outcome;
            }
            if (i != 0) step.Parameters[Mode] = mode;
        }

        private static string Field(int index, string key) => Prefix + index.ToString(CultureInfo.InvariantCulture) + "." + key;

        internal static VisionPipelineStep ToolSettings(VisionPipelineStep step)
        {
            bool HostKey(string key) => IsKey(key) || VisionPipelineFeatureRoi.IsDisplay(key) || Same(key, VisionPipelinePart.GroupKey)
                || VisionPipelineParameterLinks.IsKey(key);
            if (step?.Parameters.Keys.Any(HostKey) != true) return step;
            var clean = VisionPipelineStepEditService.CopyStep(step);
            foreach (string key in clean.Parameters.Keys.Where(HostKey).ToArray()) clean.Parameters.Remove(key);
            return clean;
        }

        internal static void Validate(VisionPipelineStep step, IEnumerable<VisionPipelineStep> previous,
            VisionPipelineValidationResult validation, string label)
        {
            if (!Configured(step)) return;
            bool typed = Typed(step);
            int keyCount = step.Parameters.Keys.Count(IsKey);
            var clauses = Clauses(step);
            var enabled = previous.Where(s => s?.Enabled == true).ToArray();
            bool Valid(Clause clause)
            {
                var sources = enabled.Where(s => Same(s.Name, clause.Step)).Take(2).ToArray();
                return clause.Step.Length != 0 && sources.Length == 1
                    && (clause.Outcome is "OK" or "NG" ? sources[0].UseAcceptance
                        : typed && clause.Outcome is "NoDetection" or "Unmeasured");
            }

            if (clauses.Length == 0 || !clauses.All(Valid)
                || clauses.Select(clause => (clause.Step.ToUpperInvariant(), clause.Outcome)).Distinct().Count() != clauses.Length
                || (typed ? Read(step, Mode) is not ("AND" or "OR") || keyCount != 1 + 2 * clauses.Length : keyCount != 2))
                validation.Errors.Add($"{label} '{step.Name}': {Text("ConditionError")}");
        }

        internal static bool Matches(VisionPipelineStep step, IList<VisionPipelineStepResult> previous)
        {
            if (!Configured(step)) return true;
            bool typed = Typed(step);
            bool Match(Clause clause)
            {
                var row = previous.LastOrDefault(r => r.Step?.Enabled == true && Same(r.Step.Name, clause.Step));
                var result = row?.ToolResult;
                if (row == null || row.Skipped || result?.Success != true) return false;
                if (!typed) return row.Step.UseAcceptance && clause.Outcome == (row.AcceptancePassed ? "OK" : "NG");
                if (result.HasError || result.ResultStatus != VisionToolResultStatus.Passed) return false;
                var status = VisionPipelineJudgment.Observation(result);
                return clause.Outcome switch
                {
                    "NoDetection" => status == VisionPipelineObservation.NoDetection,
                    "Unmeasured" => status == VisionPipelineObservation.Unmeasured,
                    _ => status == VisionPipelineObservation.Completed && row.Step.UseAcceptance
                        && clause.Outcome == (row.AcceptancePassed ? "OK" : "NG")
                };
            }

            var clauses = Clauses(step);
            return clauses.Length != 0 && (Operator(step) == "OR" ? clauses.Any(Match) : clauses.All(Match));
        }
    }
}
