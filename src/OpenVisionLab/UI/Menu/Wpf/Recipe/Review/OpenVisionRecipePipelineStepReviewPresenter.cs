using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace OpenVisionLab
{
    // Formats selected-step review, correction guidance, and branch/output comparison from supplied DTO state.
    internal static class OpenVisionRecipePipelineStepReviewPresenter
    {
        internal static string BuildOperatorContext(
            OpenVisionRecipePipelineStepPreview step,
            OpenVisionRecipePairSampleRunSummary pairResult,
            OpenVisionRecipeBatchSampleResultOption batchSample,
            OpenVisionRecipeBatchRunComparisonRow batchComparison)
        {
            if (step == null)
            {
                return OpenVisionLanguageService.T("Recipe.PipelineStepReview.BuildOperatorContext.SelectAStepToSee");
            }

            List<string> lines = new List<string>
            {
                (OpenVisionLanguageService.T("Recipe.PipelineStepReview.BuildOperatorContext.SelectedStep") + " ") + step.DisplayText,
                (OpenVisionLanguageService.T("Recipe.PipelineStepReview.BuildOperatorContext.Route") + " ") + step.InputLayer + " -> " + step.OutputLayer
            };

            if (pairResult?.CanOpenFailedStep == true)
            {
                lines.Add(
                    (OpenVisionLanguageService.T("Recipe.PipelineStepReview.BuildOperatorContext.GoodBadFailureLink") + " ")
                    + pairResult.Role
                    + " / "
                    + pairResult.SampleName
                    + " / "
                    + pairResult.ResultText);
            }
            else if (!string.IsNullOrWhiteSpace(batchSample?.FailedStep))
            {
                lines.Add(
                    (OpenVisionLanguageService.T("Recipe.PipelineStepReview.BuildOperatorContext.RunHistoryFailureLink") + " ")
                    + batchSample.DisplayText);
            }
            else if (!string.IsNullOrWhiteSpace(batchComparison?.FailedStep))
            {
                lines.Add(
                    (OpenVisionLanguageService.T("Recipe.PipelineStepReview.BuildOperatorContext.ComparisonFailureLink") + " ")
                    + batchComparison.DisplayText);
            }
            else
            {
                lines.Add(OpenVisionLanguageService.T("Recipe.PipelineStepReview.BuildOperatorContext.FailureLinkNone"));
            }

            lines.Add(OpenVisionLanguageService.T("Recipe.PipelineStepReview.BuildOperatorContext.NextViewOutputCompareInput"));

            return string.Join(Environment.NewLine, lines);
        }

        internal static string BuildFailureReviewText(
            OpenVisionRecipePipelineStepPreview step,
            OpenVisionRecipePairSampleRunSummary pairResult,
            OpenVisionRecipeBatchSampleResultOption batchSample)
        {
            if (step == null)
            {
                return OpenVisionLanguageService.T("Recipe.PipelineStepReview.BuildFailureReviewText.SelectAFailedStepFrom");
            }

            List<string> lines = new List<string>
            {
                (OpenVisionLanguageService.T("Recipe.PipelineStepReview.BuildOperatorContext.SelectedStep") + " ") + step.DisplayText,
                (OpenVisionLanguageService.T("Recipe.PipelineStepReview.BuildFailureReviewText.Compare") + " ") + step.InputLayer + " -> " + step.OutputLayer,
                OpenVisionLanguageService.T("Recipe.PipelineStepReview.BuildFailureReviewText.NextViewTheOutputLayer")
            };

            if (pairResult?.CanOpenFailedStep == true)
            {
                lines.Insert(
                    1,
                    (OpenVisionLanguageService.T("Recipe.PipelineStepReview.BuildFailureReviewText.RoleFailure") + " ")
                    + pairResult.Role
                    + " / "
                    + pairResult.SampleName);
            }
            else if (!string.IsNullOrWhiteSpace(batchSample?.FailedStep))
            {
                lines.Insert(
                    1,
                    (OpenVisionLanguageService.T("Recipe.PipelineStepReview.BuildFailureReviewText.HistoryFailure") + " ")
                    + batchSample.DisplayText);
            }

            return string.Join(Environment.NewLine, lines);
        }

        internal static string BuildCorrectedOutputReviewText(
            OpenVisionRecipePipelineStepPreview step,
            bool isStepEditDirty,
            object selectedStepEditObject,
            bool rerunValidationSet)
        {
            if (step == null)
            {
                return OpenVisionLanguageService.T("Recipe.PipelineStepReview.BuildCorrectedOutputReviewText.SelectAStepToSee");
            }

            if (isStepEditDirty)
            {
                if (rerunValidationSet)
                {
                    return OpenVisionLanguageService.T("Recipe.PipelineStepReview.BuildCorrectedOutputReviewText.EditedApplyToXMLThen");
                }

                return OpenVisionLanguageService.T("Recipe.PipelineStepReview.BuildCorrectedOutputReviewText.EditedApplyToXMLThen2");
            }

            if (selectedStepEditObject == null)
            {
                if (rerunValidationSet)
                {
                    return OpenVisionLanguageService.T("Recipe.PipelineStepReview.BuildCorrectedOutputReviewText.LoadParametersReviewInPropertyGrid");
                }

                return OpenVisionLanguageService.T("Recipe.PipelineStepReview.BuildCorrectedOutputReviewText.LoadParametersReviewInPropertyGrid2");
            }

            return OpenVisionLanguageService.T("Recipe.PipelineStepReview.BuildCorrectedOutputReviewText.ReviewingPropertyGridValuesApplyTo");
        }

        internal static string BuildCorrectedOutputAppliedText(
            OpenVisionRecipePipelineStepPreview step,
            string pipelineName,
            int selectedIndex,
            string validationMessage,
            bool rerunValidationSet)
        {
            string route = step == null
                ? "-"
                : step.InputLayer + " -> " + step.OutputLayer;

            if (rerunValidationSet)
            {
                return (OpenVisionLanguageService.T("Recipe.PipelineStepReview.BuildCorrectedOutputAppliedText.AppliedToXML") + " ")
                    + pipelineName
                    + " / Step "
                    + selectedIndex.ToString(CultureInfo.InvariantCulture)
                    + Environment.NewLine
                    + (OpenVisionLanguageService.T("Recipe.PipelineStepReview.BuildCorrectedOutputAppliedText.CheckRoute") + " ")
                    + route
                    + Environment.NewLine
                    + OpenVisionLanguageService.T("Recipe.PipelineStepReview.BuildCorrectedOutputAppliedText.NextViewTheCorrectedOutput")
                    + Environment.NewLine
                    + (OpenVisionLanguageService.T("Recipe.PipelineStepReview.BuildCorrectedOutputAppliedText.Validation") + " ")
                    + validationMessage;
            }

            return (OpenVisionLanguageService.T("Recipe.PipelineStepReview.BuildCorrectedOutputAppliedText.AppliedToXML") + " ")
                + pipelineName
                + " / Step "
                + selectedIndex.ToString(CultureInfo.InvariantCulture)
                + Environment.NewLine
                + (OpenVisionLanguageService.T("Recipe.PipelineStepReview.BuildCorrectedOutputAppliedText.CheckRoute") + " ")
                + route
                + Environment.NewLine
                + OpenVisionLanguageService.T("Recipe.PipelineStepReview.BuildCorrectedOutputAppliedText.NextViewTheCorrectedOutput2")
                + Environment.NewLine
                + (OpenVisionLanguageService.T("Recipe.PipelineStepReview.BuildCorrectedOutputAppliedText.Validation") + " ")
                + validationMessage;
        }

        internal static string BuildStepFlowReview(
            IReadOnlyList<OpenVisionRecipePipelineStepPreview> steps,
            OpenVisionRecipePipelineStepPreview selected,
            OpenVisionRecipePipelineStepPreview previous,
            OpenVisionRecipePipelineStepPreview next)
        {
            if (steps == null || steps.Count == 0)
            {
                return OpenVisionLanguageService.T("Recipe.PipelineStepReview.BuildStepFlowReview.TheSelectedPipelineHasNo");
            }

            if (selected == null)
            {
                return OpenVisionLanguageService.T("Recipe.PipelineStepReview.BuildStepFlowReview.SelectAStepToReview");
            }

            string position = selected.Index.ToString(CultureInfo.InvariantCulture)
                + "/"
                + steps.Count.ToString(CultureInfo.InvariantCulture);
            string flow = selected.InputLayer + " -> " + selected.OutputLayer;
            return (OpenVisionLanguageService.T("Recipe.PipelineStepReview.BuildStepFlowReview.CurrentStep") + " ")
                + position
                + " | "
                + selected.ToolType
                + " | "
                + flow
                + " | "
                + (OpenVisionLanguageService.T("Recipe.BatchRunComparisonRow.BuildReviewText.Previous") + " ")
                + (previous == null ? "-" : previous.OutputLayer)
                + " | "
                + (OpenVisionLanguageService.T("Recipe.SampleRunSummary.FromResult.Next") + " ")
                + (next == null ? "-" : next.InputLayer);
        }

        internal static string BuildBranchOutputComparisonText(
            IReadOnlyList<OpenVisionRecipePipelineStepPreview> steps,
            OpenVisionRecipePipelineStepPreview selected)
        {
            steps ??= Array.Empty<OpenVisionRecipePipelineStepPreview>();
            if (selected == null || steps.Count == 0)
            {
                return OpenVisionLanguageService.T("Recipe.PipelineStepReview.BuildBranchOutputComparisonText.SelectAStepToCompare");
            }

            int sameInputBranches = steps.Count(step =>
                step != null
                && step.Index != selected.Index
                && !HasDeclaredSourceReferences(selected)
                && !HasDeclaredSourceReferences(step)
                && string.Equals(step.InputLayer, selected.InputLayer, StringComparison.OrdinalIgnoreCase));
            int outputConsumers = steps.Count(step =>
                step != null
                && step.Index != selected.Index
                && ConsumesOutput(step, selected));
            int upstreamProducers = steps.Count(step =>
                step != null
                && step.Index != selected.Index
                && (string.Equals(step.OutputLayer, selected.InputLayer, StringComparison.OrdinalIgnoreCase)
                    || UsesDeclaredSourceReference(selected, step)));

            return string.Format(
                CultureInfo.CurrentCulture,
                OpenVisionLanguageService.T("Recipe.PipelineStepReview.BuildBranchOutputComparisonText.BranchOutputComparisonSameInput"),
                sameInputBranches,
                outputConsumers,
                upstreamProducers);
        }

        internal static IReadOnlyList<OpenVisionRecipeBranchOutputComparisonRow> BuildBranchOutputComparisonRows(
            IReadOnlyList<OpenVisionRecipePipelineStepPreview> steps,
            OpenVisionRecipePipelineStepPreview selected)
        {
            steps ??= Array.Empty<OpenVisionRecipePipelineStepPreview>();
            if (selected == null || steps.Count == 0)
            {
                return new[]
                {
                    new OpenVisionRecipeBranchOutputComparisonRow(
                        OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.SetLlmXmlDraftDependencyPlaceholder.Waiting"),
                        "-",
                        "-",
                        OpenVisionLanguageService.T("Recipe.PipelineStepReview.BuildBranchOutputComparisonRows.SelectAStep"))
                };
            }

            List<OpenVisionRecipeBranchOutputComparisonRow> rows = new List<OpenVisionRecipeBranchOutputComparisonRow>
            {
                CreateBranchOutputRow(
                    OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.Selected"),
                    selected,
                    OpenVisionLanguageService.T("Recipe.PipelineStepReview.BuildBranchOutputComparisonRows.CorrectionTargetOutput"))
            };

            foreach (OpenVisionRecipePipelineStepPreview producer in steps
                .Where(step => step != null
                    && step.Index != selected.Index
                    && string.Equals(step.OutputLayer, selected.InputLayer, StringComparison.OrdinalIgnoreCase))
                .OrderBy(step => step.Index))
            {
                rows.Add(CreateBranchOutputRow(
                    OpenVisionLanguageService.T("Recipe.PipelineStepReview.BuildBranchOutputComparisonRows.InputProducer"),
                    producer,
                    OpenVisionLanguageService.T("Recipe.PipelineStepReview.BuildBranchOutputComparisonRows.FeedsSelectedInput")));
            }

            foreach (OpenVisionRecipePipelineStepPreview producer in steps
                .Where(step => step != null
                    && step.Index != selected.Index
                    && UsesDeclaredSourceReference(selected, step)
                    && !string.Equals(step.OutputLayer, selected.InputLayer, StringComparison.OrdinalIgnoreCase))
                .OrderBy(step => step.Index))
            {
                rows.Add(CreateBranchOutputRelationRow(
                    OpenVisionLanguageService.T("Recipe.PipelineStepReview.BuildBranchOutputComparisonRows.OverlaySource"),
                    producer,
                    producer.OutputLayer + " -> " + selected.OutputLayer,
                    OpenVisionLanguageService.T("Recipe.PipelineStepReview.BuildBranchOutputComparisonRows.MergedIntoSelectedReview")));
            }

            foreach (OpenVisionRecipePipelineStepPreview consumer in steps
                .Where(step => step != null
                    && step.Index != selected.Index
                    && ConsumesOutput(step, selected))
                .OrderBy(step => step.Index))
            {
                if (UsesDeclaredSourceReference(consumer, selected))
                {
                    rows.Add(CreateBranchOutputRelationRow(
                        OpenVisionLanguageService.T("Recipe.PipelineStepReview.BuildBranchOutputComparisonRows.ReviewMerge"),
                        consumer,
                        selected.OutputLayer + " -> " + consumer.OutputLayer,
                        OpenVisionLanguageService.T("Recipe.PipelineStepReview.BuildBranchOutputComparisonRows.MergedIntoReviewOutput")));
                }
                else
                {
                    rows.Add(CreateBranchOutputRow(
                        OpenVisionLanguageService.T("Recipe.PipelineStepReview.BuildBranchOutputComparisonRows.OutputConsumer"),
                        consumer,
                    OpenVisionLanguageService.T("Recipe.PipelineStepReview.BuildBranchOutputComparisonRows.AffectedAfterSelectedOutput")));
                }
            }

            foreach (OpenVisionRecipePipelineStepPreview branch in steps
                .Where(step => step != null
                    && step.Index != selected.Index
                    && !HasDeclaredSourceReferences(selected)
                    && !HasDeclaredSourceReferences(step)
                    && string.Equals(step.InputLayer, selected.InputLayer, StringComparison.OrdinalIgnoreCase))
                .OrderBy(step => step.Index))
            {
                rows.Add(CreateBranchOutputRow(
                    OpenVisionLanguageService.T("Recipe.PipelineStepReview.BuildBranchOutputComparisonRows.SameInput"),
                    branch,
                    OpenVisionLanguageService.T("Recipe.PipelineStepReview.BuildBranchOutputComparisonRows.AlternativeOutputCandidate")));
            }

            if (rows.Count == 1)
            {
                rows.Add(new OpenVisionRecipeBranchOutputComparisonRow(
                    OpenVisionLanguageService.T("Recipe.PipelineStepReview.BuildBranchOutputComparisonRows.SinglePath"),
                    "-",
                    selected.OutputLayer,
                    OpenVisionLanguageService.T("Recipe.PipelineStepReview.BuildBranchOutputComparisonRows.NoBranchOrConsumerStep")));
            }

            return rows;
        }

        private static OpenVisionRecipeBranchOutputComparisonRow CreateBranchOutputRow(
            string status,
            OpenVisionRecipePipelineStepPreview step,
            string action)
        {
            return new OpenVisionRecipeBranchOutputComparisonRow(
                status,
                step == null ? "-" : step.Index.ToString(CultureInfo.InvariantCulture) + ". " + step.Name,
                step == null ? "-" : step.InputLayer + " -> " + step.OutputLayer,
                action);
        }

        private static OpenVisionRecipeBranchOutputComparisonRow CreateBranchOutputRelationRow(
            string status,
            OpenVisionRecipePipelineStepPreview step,
            string route,
            string action)
        {
            return new OpenVisionRecipeBranchOutputComparisonRow(
                status,
                step == null ? "-" : step.Index.ToString(CultureInfo.InvariantCulture) + ". " + step.Name,
                string.IsNullOrWhiteSpace(route) ? "-" : route,
                action);
        }

        private static bool HasDeclaredSourceReferences(OpenVisionRecipePipelineStepPreview step)
        {
            return (step?.SourceLayers?.Count ?? 0) > 0
                || (step?.SourceSteps?.Count ?? 0) > 0;
        }

        private static bool UsesDeclaredSourceReference(
            OpenVisionRecipePipelineStepPreview step,
            OpenVisionRecipePipelineStepPreview candidate)
        {
            return step != null
                && candidate != null
                && ((step.SourceLayers?.Any(source => string.Equals(
                        source,
                        candidate.OutputLayer,
                        StringComparison.OrdinalIgnoreCase)) ?? false)
                    || (step.SourceSteps?.Any(source => string.Equals(
                        source,
                        candidate.Name,
                        StringComparison.OrdinalIgnoreCase)) ?? false));
        }

        private static bool ConsumesOutput(
            OpenVisionRecipePipelineStepPreview consumer,
            OpenVisionRecipePipelineStepPreview producer)
        {
            return consumer != null
                && producer != null
                && !string.IsNullOrWhiteSpace(producer.OutputLayer)
                && (string.Equals(consumer.InputLayer, producer.OutputLayer, StringComparison.OrdinalIgnoreCase)
                    || UsesDeclaredSourceReference(consumer, producer));
        }

        internal static string BuildStepSlotText(OpenVisionRecipePipelineStepPreview step, string emptyText)
        {
            if (step == null)
            {
                return emptyText ?? string.Empty;
            }

            return step.Index.ToString(CultureInfo.InvariantCulture)
                + ". "
                + step.Name
                + " / "
                + step.ToolType
                + " | "
                + step.InputLayer
                + " -> "
                + step.OutputLayer;
        }
    }
}
