using System;
using System.Globalization;

namespace OpenVisionLab
{
    // Selects the next explicit Recipe Manager action from already-evaluated availability state.
    internal static class OpenVisionRecipeGuidedWorkflowPresenter
    {
        internal static string BuildSetupText(
            OpenVisionRecipeManagerSummary summary,
            OpenVisionRecipeSampleRunSummary sample,
            OpenVisionRecipePairRunSummary pair,
            bool hasSelectedSample)
        {
            summary = summary ?? OpenVisionRecipeManagerSummary.Empty;
            sample = sample ?? OpenVisionRecipeSampleRunSummary.Empty;
            pair = pair ?? OpenVisionRecipePairRunSummary.Empty;
            string sampleState = hasSelectedSample
                ? OpenVisionLanguageService.T("Recipe.GuidedWorkflow.BuildSetupText.SampleReady")
                : OpenVisionLanguageService.T("Recipe.GuidedWorkflow.BuildSetupText.SelectSample");
            string xmlState = summary.XmlValid
                ? OpenVisionLanguageService.T("Recipe.GuidedWorkflow.BuildSetupText.XMLOK")
                : OpenVisionLanguageService.T("Workbench.Llm.Validate");
            string stepState = summary.StepCount > 0
                ? (OpenVisionLanguageService.T("Recipe.GuidedWorkflow.BuildSetupText.Steps") + " ") + summary.StepCount.ToString(CultureInfo.InvariantCulture)
                : OpenVisionLanguageService.T("PipelineReview.Execution.NoSteps");
            string sampleRunState = sample.HasResult
                ? (sample.Succeeded ? OpenVisionLanguageService.T("Recipe.GuidedWorkflow.BuildSetupText.SampleOK") : OpenVisionLanguageService.T("Recipe.GuidedWorkflow.BuildSetupText.SampleNG"))
                : OpenVisionLanguageService.T("Recipe.GuidedWorkflow.BuildSetupText.RunSample");
            string pairRunState = pair.HasResult
                ? (pair.Succeeded ? OpenVisionLanguageService.T("Recipe.GuidedWorkflow.BuildSetupText.GoodBadOK") : OpenVisionLanguageService.T("Recipe.GuidedWorkflow.BuildSetupText.GoodBadNG"))
                : OpenVisionLanguageService.T("Recipe.GuidedWorkflow.BuildSetupText.RunGoodBad");
            string next = OpenVisionRecipeRunReviewPresenter.BuildNextAction(summary, sample, pair);
            return OpenVisionLanguageService.T("Menu.Guide")
                + ": 1 " + sampleState
                + " -> 2 " + xmlState
                + " -> 3 " + stepState
                + " -> 4 " + sampleRunState
                + " -> 5 " + pairRunState
                + " | " + (OpenVisionLanguageService.T("Recipe.SampleRunSummary.FromResult.Next") + " ") + next;
        }

        internal static OpenVisionRecipeGuidedWorkflowAction ResolveNextAction(OpenVisionRecipeGuidedWorkflowActionRequest request)
        {
            request = request ?? new OpenVisionRecipeGuidedWorkflowActionRequest();
            OpenVisionRecipeManagerSummary summary = request.Summary ?? OpenVisionRecipeManagerSummary.Empty;
            OpenVisionRecipeSampleRunSummary sample = request.Sample ?? OpenVisionRecipeSampleRunSummary.Empty;
            OpenVisionRecipePairRunSummary pair = request.Pair ?? OpenVisionRecipePairRunSummary.Empty;

            if (!summary.XmlValid && request.CanValidateLlmXmlDraft)
            {
                return OpenVisionRecipeGuidedWorkflowAction.ValidateLlmXmlDraft;
            }

            if (summary.StepCount <= 0 && request.CanDuplicatePipelineFromSample)
            {
                return OpenVisionRecipeGuidedWorkflowAction.DuplicatePipelineFromSample;
            }

            if (!string.Equals(summary.ActivePipelineName, summary.PreviewPipelineName, StringComparison.OrdinalIgnoreCase)
                && request.CanActivateSelectedPipeline)
            {
                return OpenVisionRecipeGuidedWorkflowAction.ActivateSelectedPipeline;
            }

            if (!sample.HasResult && request.CanRunSelectedSampleCheck)
            {
                return OpenVisionRecipeGuidedWorkflowAction.RunSelectedSampleCheck;
            }

            if (sample.HasResult && !sample.Succeeded && request.CanLoadSelectedStepParameters)
            {
                return OpenVisionRecipeGuidedWorkflowAction.LoadSelectedStepParameters;
            }

            if (!pair.HasResult && request.CanRunSelectedSamplePairCheck)
            {
                return OpenVisionRecipeGuidedWorkflowAction.RunSelectedSamplePairCheck;
            }

            if (pair.HasResult && !pair.Succeeded && request.CanOpenSelectedStepTool)
            {
                return OpenVisionRecipeGuidedWorkflowAction.OpenSelectedStepTool;
            }

            return OpenVisionRecipeGuidedWorkflowAction.None;
        }

        internal static string BuildNextActionText(OpenVisionRecipeGuidedWorkflowActionRequest request)
        {
            switch (ResolveNextAction(request))
            {
                case OpenVisionRecipeGuidedWorkflowAction.ValidateLlmXmlDraft:
                    return OpenVisionLanguageService.T("Workbench.Llm.Validate");
                case OpenVisionRecipeGuidedWorkflowAction.DuplicatePipelineFromSample:
                    return OpenVisionLanguageService.T("Recipe.GuidedWorkflow.BuildNextActionText.DuplicateSample");
                case OpenVisionRecipeGuidedWorkflowAction.ActivateSelectedPipeline:
                    return OpenVisionLanguageService.T("Recipe.GuidedWorkflow.BuildNextActionText.Activate");
                case OpenVisionRecipeGuidedWorkflowAction.RunSelectedSampleCheck:
                    return OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.RunSelectedSampleCheckText.RunCheck");
                case OpenVisionRecipeGuidedWorkflowAction.LoadSelectedStepParameters:
                    return OpenVisionLanguageService.T("Recipe.GuidedWorkflow.BuildNextActionText.LoadParams");
                case OpenVisionRecipeGuidedWorkflowAction.RunSelectedSamplePairCheck:
                    return OpenVisionLanguageService.T("Recipe.GuidedWorkflow.BuildSetupText.RunGoodBad");
                case OpenVisionRecipeGuidedWorkflowAction.OpenSelectedStepTool:
                    return OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.OpenSelectedStepToolText.OpenTool");
                default:
                    return OpenVisionLanguageService.T("Recipe.GuidedWorkflow.BuildNextActionText.Complete");
            }
        }
    }

    internal sealed class OpenVisionRecipeGuidedWorkflowActionRequest
    {
        internal OpenVisionRecipeManagerSummary Summary { get; set; }

        internal OpenVisionRecipeSampleRunSummary Sample { get; set; }

        internal OpenVisionRecipePairRunSummary Pair { get; set; }

        internal bool CanValidateLlmXmlDraft { get; set; }

        internal bool CanDuplicatePipelineFromSample { get; set; }

        internal bool CanActivateSelectedPipeline { get; set; }

        internal bool CanRunSelectedSampleCheck { get; set; }

        internal bool CanLoadSelectedStepParameters { get; set; }

        internal bool CanRunSelectedSamplePairCheck { get; set; }

        internal bool CanOpenSelectedStepTool { get; set; }
    }

    internal enum OpenVisionRecipeGuidedWorkflowAction
    {
        None,
        ValidateLlmXmlDraft,
        DuplicatePipelineFromSample,
        ActivateSelectedPipeline,
        RunSelectedSampleCheck,
        LoadSelectedStepParameters,
        RunSelectedSamplePairCheck,
        OpenSelectedStepTool
    }
}
