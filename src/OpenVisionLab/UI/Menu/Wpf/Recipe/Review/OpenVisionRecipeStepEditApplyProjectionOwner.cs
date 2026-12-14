namespace OpenVisionLab
{
    // Owns Step Edit apply-result text projection without owning mutable UI state.
    internal sealed class OpenVisionRecipeStepEditApplyProjectionOwner
    {
        internal OpenVisionRecipeStepEditApplyProjection ProjectFailure(
            OpenVisionRecipeStepEditApplyResult applyResult)
        {
            string shellStatus = string.Empty;
            if (applyResult.IsRoundTripValidationFailure)
            {
                shellStatus = applyResult.RestoreSucceeded
                    ? OpenVisionLanguageService.T("Recipe.StepEditApplyProjection.ProjectFailure.StepXMLApplyFailedPrevious")
                    : OpenVisionLanguageService.T("Recipe.StepEditApplyProjection.ProjectFailure.StepXMLApplyFailedReview");
            }

            return OpenVisionRecipeStepEditApplyProjection.Failure(
                applyResult.Message,
                shellStatus);
        }

        internal OpenVisionRecipeStepEditApplyProjection ProjectSuccess(
            string pipelineName,
            int selectedIndex,
            OpenVisionRecipePipelineStepPreview selectedStep,
            string validationMessage,
            bool rerunValidationSet)
        {
            string status = (OpenVisionLanguageService.T("Recipe.PipelineStepReview.BuildCorrectedOutputAppliedText.AppliedToXML") + " ")
                + pipelineName
                + " / Step "
                + selectedIndex.ToString(System.Globalization.CultureInfo.InvariantCulture)
                + " / "
                + validationMessage;
            string correctedOutputReview =
                OpenVisionRecipePipelineStepReviewPresenter.BuildCorrectedOutputAppliedText(
                    selectedStep,
                    pipelineName,
                    selectedIndex,
                    validationMessage,
                    rerunValidationSet);
            return OpenVisionRecipeStepEditApplyProjection.Success(
                status,
                OpenVisionLanguageService.T("Recipe.StepEditApplyProjection.ProjectSuccess.StepXMLApplyComplete"),
                correctedOutputReview);
        }
    }

    internal sealed class OpenVisionRecipeStepEditApplyProjection
    {
        private OpenVisionRecipeStepEditApplyProjection(
            bool succeeded,
            string selectedStepEditStatusText,
            string shellStatusText,
            string correctedOutputReviewText)
        {
            Succeeded = succeeded;
            SelectedStepEditStatusText = selectedStepEditStatusText ?? string.Empty;
            ShellStatusText = shellStatusText ?? string.Empty;
            CorrectedOutputReviewText = correctedOutputReviewText ?? string.Empty;
        }

        internal bool Succeeded { get; }

        internal string SelectedStepEditStatusText { get; }

        internal string ShellStatusText { get; }

        internal string CorrectedOutputReviewText { get; }

        internal static OpenVisionRecipeStepEditApplyProjection Failure(
            string selectedStepEditStatusText,
            string shellStatusText)
        {
            return new OpenVisionRecipeStepEditApplyProjection(
                false,
                selectedStepEditStatusText,
                shellStatusText,
                string.Empty);
        }

        internal static OpenVisionRecipeStepEditApplyProjection Success(
            string selectedStepEditStatusText,
            string shellStatusText,
            string correctedOutputReviewText)
        {
            return new OpenVisionRecipeStepEditApplyProjection(
                true,
                selectedStepEditStatusText,
                shellStatusText,
                correctedOutputReviewText);
        }
    }
}
