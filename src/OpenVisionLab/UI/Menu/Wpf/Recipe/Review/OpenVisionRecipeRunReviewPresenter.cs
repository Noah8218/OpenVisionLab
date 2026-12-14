using System;
using System.Collections.Generic;
using System.Globalization;

namespace OpenVisionLab
{
    // Keeps operator-facing review text and next-action policy independent of Host state and commands.
    internal static class OpenVisionRecipeRunReviewPresenter
    {
        internal static string BuildOperatorRunReviewText(
            OpenVisionRecipeManagerSummary summary,
            OpenVisionRecipeSampleRunSummary sample,
            OpenVisionRecipePairRunSummary pair)
        {
            summary = summary ?? OpenVisionRecipeManagerSummary.Empty;
            sample = sample ?? OpenVisionRecipeSampleRunSummary.Empty;
            pair = pair ?? OpenVisionRecipePairRunSummary.Empty;
            return string.Join(
                Environment.NewLine,
                (OpenVisionLanguageService.T("Recipe.RunReview.BuildOperatorRunReviewText.XMLSteps") + " ") + summary.XmlStatusDisplay + " / " + summary.StepCount.ToString(CultureInfo.InvariantCulture),
                (OpenVisionLanguageService.T("Recipe.SampleRunSummary.FormatSampleAndPipeline.Sample") + " ") + sample.CompactText,
                (OpenVisionLanguageService.T("Recipe.RunReview.BuildOperatorRunReviewText.Pair") + " ") + pair.CompactText,
                (OpenVisionLanguageService.T("Recipe.SampleRunSummary.FromResult.Next") + " ") + BuildNextAction(summary, sample, pair));
        }

        internal static string BuildSelectedPairRoleSuffix(OpenVisionRecipePairSampleRunSummary selectedRole)
        {
            if (selectedRole == null)
            {
                return string.Empty;
            }

            return Environment.NewLine
                + (OpenVisionLanguageService.T("Recipe.RunReview.BuildSelectedPairRoleSuffix.RoleReview") + " ") + selectedRole.Role + " / " + selectedRole.ResultText
                + Environment.NewLine
                + (OpenVisionLanguageService.T("Recipe.RunReview.BuildSelectedPairRoleSuffix.RoleNext") + " ") + selectedRole.NextActionText;
        }

        internal static string BuildSelectedBatchRunReviewText(
            OpenVisionRecipeBatchRunOption run,
            OpenVisionRecipeBatchSampleResultOption sample,
            OpenVisionRecipePipelineStepPreview linkedStep)
        {
            if (run == null || string.IsNullOrWhiteSpace(run.SummaryPath))
            {
                return OpenVisionLanguageService.T("Recipe.RunReview.BuildSelectedBatchRunReviewText.SelectASavedPairCheck");
            }

            List<string> lines = new List<string>
            {
                (OpenVisionLanguageService.T("Recipe.RunReview.BuildSelectedBatchRunReviewText.Run") + " ") + run.DisplayText,
                (OpenVisionLanguageService.T("Recipe.SampleRunSummary.FormatSampleAndPipeline.Sample") + " ") + (sample?.DisplayText ?? "-"),
                (OpenVisionLanguageService.T("Recipe.RunReview.BuildSelectedBatchRunReviewText.Result") + " ") + (sample?.DetailText ?? "-")
            };

            if (sample?.IsInReviewQueue == true)
            {
                lines.Add(sample.ReviewReasonsToolTipText);
            }

            if (!string.IsNullOrWhiteSpace(sample?.FailedStep))
            {
                lines.Add(OpenVisionLanguageService.T("Recipe.RunReview.BuildSelectedBatchRunReviewText.NextFailedStepIsSelected"));
                lines.Add((OpenVisionLanguageService.T("Recipe.RunReview.BuildSelectedBatchRunReviewText.LinkedStep") + " ") + (linkedStep?.DisplayText ?? sample.FailedStep.Trim()));
            }
            else if (sample?.Success == true)
            {
                lines.Add(OpenVisionLanguageService.T("Recipe.RunReview.BuildSelectedBatchRunReviewText.NextThisSamplePassedSelect"));
            }

            lines.Add((OpenVisionLanguageService.T("Recipe.BatchRunOption.Create.Summary") + " ") + run.DetailText);
            return string.Join(Environment.NewLine, lines);
        }

        internal static string BuildNextAction(
            OpenVisionRecipeManagerSummary summary,
            OpenVisionRecipeSampleRunSummary sample,
            OpenVisionRecipePairRunSummary pair)
        {
            if (summary == null || !summary.XmlValid)
            {
                return OpenVisionLanguageService.T("Recipe.RunReview.BuildNextAction.FixTheLLMXMLValidation");
            }

            if (summary.StepCount <= 0)
            {
                return OpenVisionLanguageService.T("Recipe.RunReview.BuildNextAction.AddPipelineStepsOrDuplicate");
            }

            if (!string.Equals(summary.ActivePipelineName, summary.PreviewPipelineName, StringComparison.OrdinalIgnoreCase))
            {
                return OpenVisionLanguageService.T("Recipe.RunReview.BuildNextAction.ActivateTheReviewedPipelineOr");
            }

            if (sample == null || !sample.HasResult)
            {
                return OpenVisionLanguageService.T("Recipe.RunReview.BuildNextAction.RunCheckToInspectThe");
            }

            if (!sample.Succeeded)
            {
                return OpenVisionLanguageService.T("Recipe.RunReview.BuildNextAction.TuneTheFailedSampleStep");
            }

            if (pair == null || !pair.HasResult)
            {
                return OpenVisionLanguageService.T("Recipe.RunReview.BuildNextAction.RunGoodBadPairCheck");
            }

            if (!pair.Succeeded)
            {
                return OpenVisionLanguageService.T("Recipe.RunReview.BuildNextAction.TuneTheActivePipelineUntil");
            }

            return OpenVisionLanguageService.T("Recipe.RunReview.BuildNextAction.ReviewCompleteXMLSampleCheck");
        }
    }
}
