using OpenVisionLab.Vision2D.Pipeline;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace OpenVisionLab
{
    // Formats read-only LLM draft and pipeline-variant comparison evidence from supplied pipelines.
    internal static class OpenVisionRecipePipelineComparisonPresenter
    {
        internal static string BuildDraftImportReview(VisionPipeline activePipeline, VisionPipeline draftPipeline)
        {
            if (draftPipeline == null)
            {
                return OpenVisionLanguageService.T("Recipe.PipelineComparison.BuildDraftImportReview.DraftImportReviewNGPipeline");
            }

            List<string> lines = new List<string>
            {
                OpenVisionLanguageService.T("Recipe.PipelineComparison.BuildDraftImportReview.DraftImportReviewREADY"),
                OpenVisionLanguageService.T("Recipe.PipelineComparison.BuildDraftImportReview.ImportActionSaveAsA"),
                (OpenVisionLanguageService.T("Recipe.PipelineComparison.BuildDraftImportReview.CurrentActive") + " ") + FormatPipelineHeader(activePipeline),
                (OpenVisionLanguageService.T("Recipe.PipelineComparison.BuildDraftImportReview.Draft") + " ") + FormatPipelineHeader(draftPipeline),
                (OpenVisionLanguageService.T("Recipe.PipelineComparison.BuildDraftImportReview.StepCountDelta") + " ") + FormatSignedNumber((draftPipeline.Steps?.Count ?? 0) - (activePipeline.Steps?.Count ?? 0)),
                (OpenVisionLanguageService.T("Recipe.PipelineComparison.BuildDraftImportReview.DraftDependencyPaths") + " ") + CountDependencyParameters(draftPipeline).ToString(CultureInfo.InvariantCulture)
            };

            int activeCount = activePipeline?.Steps?.Count ?? 0;
            int draftCount = draftPipeline?.Steps?.Count ?? 0;
            int compareCount = Math.Min(Math.Max(activeCount, draftCount), 6);
            for (int index = 0; index < compareCount; index++)
            {
                VisionPipelineStep activeStep = index < activeCount ? activePipeline.Steps[index] : null;
                VisionPipelineStep draftStep = index < draftCount ? draftPipeline.Steps[index] : null;
                lines.Add((OpenVisionLanguageService.T("Recipe.PipelineComparison.BuildDraftImportReview.Step") + " ") + (index + 1).ToString(CultureInfo.InvariantCulture) + ": " + FormatStepDiff(activeStep, draftStep));
            }

            if (Math.Max(activeCount, draftCount) > compareCount)
            {
                lines.Add((OpenVisionLanguageService.T("Recipe.PipelineComparison.BuildDraftImportReview.MoreStepsOmittedFromReview") + " ")
                    + (Math.Max(activeCount, draftCount) - compareCount).ToString(CultureInfo.InvariantCulture));
            }

            return string.Join(Environment.NewLine, lines);
        }

        internal static string BuildDraftDiffReview(VisionPipeline activePipeline, VisionPipeline draftPipeline)
        {
            if (draftPipeline == null)
            {
                return OpenVisionLanguageService.T("Recipe.PipelineComparison.BuildDraftDiffReview.LLMXMLDiffReviewNG");
            }

            return BuildPipelineDiffReport(
                activePipeline,
                draftPipeline,
                OpenVisionLanguageService.T("Recipe.PipelineComparison.BuildDraftDiffReview.LLMXMLDiffReviewREADY"),
                (OpenVisionLanguageService.T("Recipe.PipelineComparison.BuildDraftDiffReview.Baseline") + " "),
                (OpenVisionLanguageService.T("Recipe.PipelineComparison.BuildDraftImportReview.Draft") + " "));
        }

        internal static string BuildVariantComparison(
            VisionPipeline activePipeline,
            VisionPipeline selectedPipeline,
            bool hasSelectedPipeline,
            bool selectedIsActive)
        {
            if (!hasSelectedPipeline)
            {
                return OpenVisionLanguageService.T("Recipe.PipelineComparison.BuildVariantComparison.SelectAPipelineVariantTo");
            }

            if (selectedIsActive)
            {
                return string.Join(
                    Environment.NewLine,
                    OpenVisionLanguageService.T("Recipe.PipelineComparison.BuildVariantComparison.VariantComparisonTheActivePipeline"),
                    (OpenVisionLanguageService.T("Recipe.PipelineComparison.BuildVariantComparison.ActiveSelected") + " ") + FormatPipelineHeader(activePipeline),
                    OpenVisionLanguageService.T("Recipe.PipelineComparison.BuildVariantComparison.SelectionAloneDoesNotRun"));
            }

            return BuildPipelineDiffReport(
                    activePipeline,
                    selectedPipeline,
                    OpenVisionLanguageService.T("Recipe.PipelineComparison.BuildVariantComparison.VariantComparisonREADY"),
                    (OpenVisionLanguageService.T("Recipe.PipelineComparison.BuildVariantComparison.ActiveBaseline") + " "),
                    (OpenVisionLanguageService.T("Recipe.PipelineComparison.BuildVariantComparison.SelectedVariant") + " "))
                + Environment.NewLine
                + OpenVisionLanguageService.T("Recipe.PipelineComparison.BuildVariantComparison.ThisReviewIsReadOnly");
        }

        private static string BuildPipelineDiffReport(
            VisionPipeline baselinePipeline,
            VisionPipeline candidatePipeline,
            string title,
            string baselineLabel,
            string candidateLabel)
        {
            IReadOnlyList<VisionPipelineStep> baselineSteps = baselinePipeline?.Steps != null
                ? (IReadOnlyList<VisionPipelineStep>)baselinePipeline.Steps
                : Array.Empty<VisionPipelineStep>();
            IReadOnlyList<VisionPipelineStep> candidateSteps = candidatePipeline?.Steps != null
                ? (IReadOnlyList<VisionPipelineStep>)candidatePipeline.Steps
                : Array.Empty<VisionPipelineStep>();

            List<string> added = new List<string>();
            List<string> removed = new List<string>();
            List<string> changed = new List<string>();
            int compareCount = Math.Max(baselineSteps.Count, candidateSteps.Count);
            for (int index = 0; index < compareCount; index++)
            {
                VisionPipelineStep baselineStep = index < baselineSteps.Count ? baselineSteps[index] : null;
                VisionPipelineStep candidateStep = index < candidateSteps.Count ? candidateSteps[index] : null;
                string label = (index + 1).ToString(CultureInfo.InvariantCulture);
                if (baselineStep == null && candidateStep != null)
                {
                    added.Add(label + ". " + FormatStepBrief(candidateStep));
                    continue;
                }

                if (baselineStep != null && candidateStep == null)
                {
                    removed.Add(label + ". " + FormatStepBrief(baselineStep));
                    continue;
                }

                string stepDiff = FormatDetailedStepDiff(baselineStep, candidateStep);
                if (!string.IsNullOrWhiteSpace(stepDiff))
                {
                    changed.Add(label + ". " + stepDiff);
                }
            }

            List<string> lines = new List<string>
            {
                title,
                baselineLabel + FormatPipelineHeader(baselinePipeline),
                candidateLabel + FormatPipelineHeader(candidatePipeline),
                (OpenVisionLanguageService.T("Recipe.PipelineComparison.BuildDraftImportReview.StepCountDelta") + " ") + FormatSignedNumber(candidateSteps.Count - baselineSteps.Count),
                (OpenVisionLanguageService.T("Recipe.PipelineComparison.BuildPipelineDiffReport.DependencyPathDelta") + " ") + FormatSignedNumber(CountDependencyParameters(candidatePipeline) - CountDependencyParameters(baselinePipeline)),
                string.Format(
                    CultureInfo.CurrentCulture,
                    OpenVisionLanguageService.T("Recipe.PipelineComparison.BuildPipelineDiffReport.ChangeSummaryAddedRemovedChanged"),
                    added.Count,
                    removed.Count,
                    changed.Count)
            };

            AddLimitedDiffLines(lines, OpenVisionLanguageService.T("Recipe.PipelineComparison.BuildPipelineDiffReport.AddedSteps"), added);
            AddLimitedDiffLines(lines, OpenVisionLanguageService.T("Recipe.PipelineComparison.BuildPipelineDiffReport.RemovedSteps"), removed);
            AddLimitedDiffLines(lines, OpenVisionLanguageService.T("Recipe.PipelineComparison.BuildPipelineDiffReport.ChangedSteps"), changed);
            if (added.Count == 0 && removed.Count == 0 && changed.Count == 0)
            {
                lines.Add(OpenVisionLanguageService.T("Recipe.PipelineComparison.BuildPipelineDiffReport.NoStepStructureOrParameter"));
            }

            return string.Join(Environment.NewLine, lines);
        }

        private static void AddLimitedDiffLines(ICollection<string> lines, string title, IReadOnlyList<string> items)
        {
            if (items == null || items.Count == 0)
            {
                return;
            }

            lines.Add(title + ":");
            foreach (string item in items.Take(4))
            {
                lines.Add("  - " + item);
            }

            if (items.Count > 4)
            {
                lines.Add("  - ... +" + (items.Count - 4).ToString(CultureInfo.InvariantCulture));
            }
        }

        internal static string FormatDetailedStepDiff(VisionPipelineStep activeStep, VisionPipelineStep draftStep, bool showUnchanged = false)
        {
            if (activeStep == null || draftStep == null)
            {
                return showUnchanged ? FormatStepDiff(activeStep, draftStep) : string.Empty;
            }

            List<string> parts = new List<string>();
            string structureDiff = FormatStepDiff(activeStep, draftStep);
            if (!structureDiff.StartsWith(OpenVisionLanguageService.T("Recipe.PipelineComparison.FormatDetailedStepDiff.NoStructuralChange"), StringComparison.Ordinal))
            {
                parts.Add(structureDiff);
            }

            string parameterDiff = FormatParameterDiff(activeStep.Parameters, draftStep.Parameters);
            if (!string.IsNullOrWhiteSpace(parameterDiff))
            {
                parts.Add(parameterDiff);
            }

            return showUnchanged && parts.Count == 0 ? FormatStepDiff(activeStep, draftStep) : string.Join("; ", parts);
        }

        private static string FormatParameterDiff(IDictionary<string, string> activeParameters, IDictionary<string, string> draftParameters)
        {
            IDictionary<string, string> active = activeParameters ?? new Dictionary<string, string>();
            IDictionary<string, string> draft = draftParameters ?? new Dictionary<string, string>();
            List<string> changedKeys = active.Keys
                .Concat(draft.Keys)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(item => item, StringComparer.OrdinalIgnoreCase)
                .Where(key =>
                {
                    active.TryGetValue(key, out string activeValue);
                    draft.TryGetValue(key, out string draftValue);
                    return !string.Equals(activeValue ?? string.Empty, draftValue ?? string.Empty, StringComparison.Ordinal);
                })
                .ToList();

            if (changedKeys.Count == 0)
            {
                return string.Empty;
            }

            List<string> details = changedKeys.Take(4)
                .Select(key =>
                {
                    active.TryGetValue(key, out string activeValue);
                    draft.TryGetValue(key, out string draftValue);
                    return key + " " + FormatValue(activeValue) + " -> " + FormatValue(draftValue);
                })
                .ToList();
            if (changedKeys.Count > details.Count)
            {
                details.Add("... +" + (changedKeys.Count - details.Count).ToString(CultureInfo.InvariantCulture));
            }

            return (OpenVisionLanguageService.T("Recipe.PipelineComparison.FormatParameterDiff.ParameterChanges") + " ") + string.Join(", ", details);
        }

        private static string FormatPipelineHeader(VisionPipeline pipeline)
        {
            if (pipeline == null)
            {
                return "- / 0 " + OpenVisionLanguageService.T("Recipe.PipelineComparison.FormatPipelineHeader.StepS");
            }

            return (string.IsNullOrWhiteSpace(pipeline.Name) ? "-" : pipeline.Name)
                + " / "
                + (pipeline.Steps?.Count ?? 0).ToString(CultureInfo.InvariantCulture)
                + " "
                + OpenVisionLanguageService.T("Recipe.PipelineComparison.FormatPipelineHeader.StepS");
        }

        private static string FormatSignedNumber(int value)
        {
            return value > 0
                ? "+" + value.ToString(CultureInfo.InvariantCulture)
                : value.ToString(CultureInfo.InvariantCulture);
        }

        private static string FormatStepDiff(VisionPipelineStep activeStep, VisionPipelineStep draftStep)
        {
            if (activeStep == null && draftStep == null)
            {
                return "-";
            }

            if (activeStep == null)
            {
                return OpenVisionLanguageService.T("Recipe.PipelineComparison.FormatStepDiff.New") + " -> " + FormatStepBrief(draftStep);
            }

            if (draftStep == null)
            {
                return OpenVisionLanguageService.T("Recipe.PipelineComparison.FormatStepDiff.RemovedFromDraft") + " -> " + FormatStepBrief(activeStep);
            }

            List<string> changes = new List<string>();
            if (!string.Equals(activeStep.ToolType, draftStep.ToolType, StringComparison.OrdinalIgnoreCase))
            {
                changes.Add((OpenVisionLanguageService.T("Recipe.PipelineComparison.FormatStepDiff.Tool") + " ") + FormatValue(activeStep.ToolType) + " -> " + FormatValue(draftStep.ToolType));
            }

            string activeRoute = FormatRoute(activeStep);
            string draftRoute = FormatRoute(draftStep);
            if (!string.Equals(activeRoute, draftRoute, StringComparison.OrdinalIgnoreCase))
            {
                changes.Add((OpenVisionLanguageService.T("Recipe.PipelineComparison.FormatStepDiff.Route") + " ") + activeRoute + " -> " + draftRoute);
            }

            if (!string.Equals(activeStep.Name, draftStep.Name, StringComparison.OrdinalIgnoreCase))
            {
                changes.Add((OpenVisionLanguageService.T("Recipe.PipelineComparison.FormatStepDiff.Name") + " ") + FormatValue(activeStep.Name) + " -> " + FormatValue(draftStep.Name));
            }

            return changes.Count == 0
                ? OpenVisionLanguageService.T("Recipe.PipelineComparison.FormatDetailedStepDiff.NoStructuralChange") + " -> " + FormatStepBrief(draftStep)
                : string.Join("; ", changes);
        }

        private static string FormatStepBrief(VisionPipelineStep step)
        {
            if (step == null)
            {
                return "-";
            }

            return FormatValue(step.Name) + " / " + FormatValue(step.ToolType) + " / " + FormatRoute(step);
        }

        private static string FormatRoute(VisionPipelineStep step)
        {
            if (step == null)
            {
                return "-";
            }

            return FormatValue(step.InputLayer) + " -> " + FormatValue(step.OutputLayer);
        }

        private static string FormatValue(string value)
        {
            return string.IsNullOrWhiteSpace(value) ? "-" : value.Trim();
        }

        private static int CountDependencyParameters(VisionPipeline pipeline)
        {
            if (pipeline?.Steps == null)
            {
                return 0;
            }

            int count = 0;
            foreach (VisionPipelineStep step in pipeline.Steps)
            {
                if (step?.Parameters == null)
                {
                    continue;
                }

                foreach (KeyValuePair<string, string> parameter in step.Parameters)
                {
                    if (OpenVisionRecipeDependencyReviewService.LooksLikeDependencyPath(parameter.Key, parameter.Value))
                    {
                        count++;
                    }
                }
            }

            return count;
        }

    }
}
