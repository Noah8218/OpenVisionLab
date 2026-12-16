using OpenVisionLab.Vision2D.Pipeline;
using System;
using System.Collections.Generic;
using System.Linq;
using static OpenVisionLab.VisionPipelineStepLinks;

namespace OpenVisionLab
{
    // A route belongs to the recipe. The underlying algorithm must not see these keys.
    internal static class VisionPipelineRunCondition
    {
        internal const string Source = "RunWhenStep";
        internal const string Decision = "RunWhenDecision";
        internal static bool IsKey(string key) => Same(key, Source) || Same(key, Decision);
        internal static bool Configured(VisionPipelineStep step) => step?.Parameters.Keys.Any(IsKey) == true;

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
            string name = Read(step, Source);
            var sources = previous.Where(s => s?.Enabled == true && Same(s.Name, name)).ToArray();
            if (name.Length == 0 || sources.Length != 1 || !sources[0].UseAcceptance ||
                step.Parameters.Keys.Count(IsKey) != 2 || Read(step, Decision) is not ("OK" or "NG"))
                validation.Errors.Add($"{label} '{step.Name}': {Text("ConditionError")}");
        }

        internal static bool Matches(VisionPipelineStep step, IList<VisionPipelineStepResult> previous)
        {
            if (!Configured(step)) return true;
            string source = Read(step, Source);
            var result = previous.LastOrDefault(r => r.Step?.Enabled == true && Same(r.Step.Name, source));
            if (result == null || result.Skipped || result.ToolResult?.Success != true || !result.Step.UseAcceptance) return false;
            return Read(step, Decision) == (result.AcceptancePassed ? "OK" : "NG");
        }
    }
}
