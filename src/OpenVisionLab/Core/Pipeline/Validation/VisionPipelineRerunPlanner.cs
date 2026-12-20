using OpenVisionLab.Vision2D.Pipeline;
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenVisionLab
{
    internal static class VisionPipelineRerunPlanner
    {
        internal sealed record PlannedStep(int OriginalIndex, VisionPipelineStep Definition);
        internal sealed record Plan(IReadOnlyList<int> AffectedIndices, IReadOnlyList<PlannedStep> Steps);

        // Compute the static dependency closure for a parameter edit in a fixed Workbench recipe.
        internal static bool TryCreate(VisionPipeline pipeline, int changedIndex, IEnumerable<string> sourceLayers,
            out Plan plan, out string reason)
        {
            plan = null;
            if (!TryResolve(pipeline, changedIndex, sourceLayers, out var effective, out _, out reason)) return false;

            int[][] links = VisionPipelineStepLinks.Resolve(effective.Steps);
            bool[] affected = Affected(links, changedIndex);
            int[] affectedIndices = Enumerable.Range(changedIndex, links.Length - changedIndex)
                .Where(index => affected[index]).ToArray();
            var required = new SortedSet<int>();
            foreach (int index in affectedIndices)
                required.UnionWith(VisionPipelineStepLinks.Dependencies(links, index));

            plan = new Plan(affectedIndices, required.Select(index => new PlannedStep(index, effective.Steps[index])).ToArray());
            return true;
        }

        internal static bool TryCreateForSelection(VisionPipeline pipeline, int selectedIndex, IEnumerable<string> sourceLayers,
            out VisionPipeline subset, out int[] originalIndices, out string reason)
        {
            subset = null;
            originalIndices = null;
            if (!TryResolve(pipeline, selectedIndex, sourceLayers, out var effective, out var inputs, out reason)) return false;

            int[][] links = VisionPipelineStepLinks.Resolve(effective.Steps);
            int[] required = VisionPipelineStepLinks.Dependencies(links, selectedIndex).ToArray();
            if (required.Length != effective.Steps.Count(step => step.Enabled)
                && effective.Steps.Any(step => step.Enabled && VisionPipelineFixtureFrameService.IsMeasurementConsumer(step)))
            {
                reason = "Measurement frame publication depends on the full recipe.";
                return false;
            }

            VisionPipelineStep[] definitions = required.Select(index => effective.Steps[index]).ToArray();
            effective.Steps.Clear();
            effective.Steps.AddRange(definitions);
            if (VisionPipelineNormalizer.NormalizeForRun(effective).Count != 0)
            {
                reason = "Removing unrelated steps changes the effective run route or preprocessing.";
                return false;
            }

            var validation = VisionPipelineValidator.Validate(effective, inputs);
            if (!validation.Success)
            {
                reason = validation.FormatErrors();
                return false;
            }

            subset = effective;
            originalIndices = required;
            return true;
        }

        private static bool TryResolve(VisionPipeline pipeline, int changedIndex, IEnumerable<string> sourceLayers,
            out VisionPipeline effective, out string[] inputs, out string reason)
        {
            effective = null;
            inputs = null;
            if (pipeline == null || changedIndex < 0 || changedIndex >= pipeline.Steps.Count
                || pipeline.Steps[changedIndex]?.Enabled != true || pipeline.Steps.Any(step => step == null))
            {
                reason = "An enabled step in a complete recipe is required.";
                return false;
            }

            var layers = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string source in sourceLayers ?? Array.Empty<string>())
            {
                if (string.IsNullOrWhiteSpace(source) || source != source.Trim() || !layers.Add(source))
                {
                    reason = "The external input layers are ambiguous.";
                    return false;
                }
            }
            if (!layers.Contains(VisionRecipeRunner.DefaultInputLayer))
            {
                reason = "The Workbench source image layer is missing.";
                return false;
            }

            inputs = layers.ToArray();
            effective = VisionPipelineStepEditService.Copy(pipeline);
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var step in effective.Steps.Where(step => step.Enabled))
            {
                if (!names.Add(step.Name?.Trim()) || !layers.Add(step.OutputLayer?.Trim()))
                {
                    reason = "Step names and layer writers must be unique.";
                    return false;
                }

                // Overlay selection and conditional skip propagation can use different filters.
                if (VisionPipelineOverlayMergeService.IsMergeTool(step.ToolType))
                {
                    reason = "Overlay Merge requires a full run.";
                    return false;
                }

                VisionPipelineJudgment.ApplyIntrinsicMeanAcceptance(step);
            }

            // Normalize the full recipe while all potential implicit route producers are present.
            VisionPipelineNormalizer.NormalizeForRun(effective);
            var validation = VisionPipelineValidator.Validate(effective, inputs);
            if (!validation.Success)
            {
                reason = validation.FormatErrors();
                return false;
            }

            reason = string.Empty;
            return true;
        }

        internal static bool[] Affected(int[][] links, int from, Func<int, bool> alsoAffected = null)
        {
            var affected = new bool[links.Length];
            affected[from] = true;
            for (int index = from + 1; index < links.Length; index++)
                affected[index] = alsoAffected?.Invoke(index) == true || links[index].Any(upstream => affected[upstream]);
            return affected;
        }
    }
}
