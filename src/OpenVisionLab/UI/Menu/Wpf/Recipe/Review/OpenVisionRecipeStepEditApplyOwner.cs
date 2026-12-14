using OpenVisionLab.Vision2D.Pipeline;
using System;

namespace OpenVisionLab
{
    // Owns the persisted Step Edit transaction without owning WPF state or Shell presentation.
    internal sealed class OpenVisionRecipeStepEditApplyOwner
    {
        private readonly Action<string, VisionPipeline> savePipeline;
        private readonly Func<string, VisionPipeline, OpenVisionRecipeRoundTripValidationResult> validateRoundTrip;
        private bool failNextSaveForTest;
        private bool failNextRoundTripValidationForTest;

        internal OpenVisionRecipeStepEditApplyOwner(
            Func<string, VisionPipeline, OpenVisionRecipeRoundTripValidationResult> validateRoundTrip = null,
            Action<string, VisionPipeline> savePipeline = null)
        {
            this.savePipeline = savePipeline ?? VisionPipelineStorage.Save;
            this.validateRoundTrip = validateRoundTrip ?? ValidateRoundTrip;
        }

        internal OpenVisionRecipeStepEditApplyResult Apply(
            string recipeName,
            string pipelineName,
            VisionPipeline pipeline,
            VisionPipelineStep step,
            object editObject,
            bool applyProperty = true)
        {
            string pipelinePath = RecipeWorkspaceService.GetVisionPipelinePath(recipeName, pipelineName);
            if (!VisionPipelineStorage.TryLoadFromFile(
                pipelinePath,
                out VisionPipeline originalPipeline,
                out string originalLoadMessage))
            {
                return OpenVisionRecipeStepEditApplyResult.Failure(
                    (OpenVisionLanguageService.T("Recipe.StepEditApply.Apply.ApplyWasStoppedBecauseThe") + " ")
                    + originalLoadMessage);
            }

            if (applyProperty && editObject is IVisionPipelineEditValidation inputValidation
                && inputValidation.GetValidationProblem() is string validationProblem)
            {
                return OpenVisionRecipeStepEditApplyResult.Failure(validationProblem);
            }

            if (applyProperty)
            {
                int stepIndex = pipeline.Steps.IndexOf(step);
                VisionPipelineStep draft = VisionPipelineStepEditService.CopyStep(step);
                if (stepIndex < 0 || !VisionPipelineStepPropertyMapper.ApplyProperty(draft, editObject))
                {
                    return OpenVisionRecipeStepEditApplyResult.Failure(
                        OpenVisionLanguageService.T("Recipe.StepEditApply.Apply.ThisStepPropertySetCannot"));
                }

                VisionPipelineStepEditResult replacement = VisionPipelineStepEditService.Replace(pipeline, stepIndex, draft);
                if (replacement.Error.Length > 0) { return OpenVisionRecipeStepEditApplyResult.Failure(replacement.Error); }
                pipeline = replacement.Pipeline;
            }

            if (!applyProperty || editObject is VisionPipelineCaliperPropertyAdapter)
            {
                string problem = VisionPipelineCaliperPropertyAdapter.ValidateForSave(pipeline, originalPipeline);
                if (!string.IsNullOrEmpty(problem))
                {
                    return OpenVisionRecipeStepEditApplyResult.Failure(
                        (OpenVisionLanguageService.T("Recipe.StepEditApply.Apply.CheckTheCaliperSettings") + " ") + problem);
                }
            }

            try
            {
                pipeline.Name = pipelineName;
                if (failNextSaveForTest)
                {
                    failNextSaveForTest = false;
                    throw new InvalidOperationException(
                        "Forced XML save failure for current-build smoke.");
                }

                savePipeline(recipeName, pipeline);
            }
            catch (Exception ex)
            {
                string saveFailure = (OpenVisionLanguageService.T("Recipe.StepEditApply.Apply.XMLSaveFailed") + " ")
                    + ex.GetBaseException().Message;
                TryRestorePipelineAfterFailedApply(
                    recipeName,
                    originalPipeline,
                    out string restoreMessage);
                return OpenVisionRecipeStepEditApplyResult.Failure(
                    saveFailure + Environment.NewLine + restoreMessage);
            }

            OpenVisionRecipeRoundTripValidationResult validation = failNextRoundTripValidationForTest
                ? ConsumeForcedRoundTripValidationFailure()
                : validateRoundTrip(recipeName, pipeline)
                    ?? new OpenVisionRecipeRoundTripValidationResult
                    {
                        Succeeded = false,
                        Message = OpenVisionLanguageService.T("Recipe.StepEditApply.Apply.NoRoundTripValidationResult")
                    };
            string validationMessage = validation.Message ?? string.Empty;
            if (validation.Succeeded)
            {
                return OpenVisionRecipeStepEditApplyResult.Success(validationMessage);
            }

            bool restored = TryRestorePipelineAfterFailedApply(
                recipeName,
                originalPipeline,
                out string validationRestoreMessage);
            return OpenVisionRecipeStepEditApplyResult.RoundTripFailure(
                (OpenVisionLanguageService.T("Recipe.StepEditApply.Apply.TransitionWasStoppedBecauseXML") + " ")
                + validationMessage
                + Environment.NewLine
                + validationRestoreMessage,
                restored);
        }

        internal void FailNextSaveForTest()
        {
            failNextSaveForTest = true;
        }

        internal void FailNextRoundTripValidationForTest()
        {
            failNextRoundTripValidationForTest = true;
        }

        private OpenVisionRecipeRoundTripValidationResult ConsumeForcedRoundTripValidationFailure()
        {
            failNextRoundTripValidationForTest = false;
            return new OpenVisionRecipeRoundTripValidationResult
            {
                Succeeded = false,
                Message = "Forced round-trip validation failure for current-build smoke."
            };
        }

        private static OpenVisionRecipeRoundTripValidationResult ValidateRoundTrip(
            string recipeName,
            VisionPipeline pipeline)
        {
            bool succeeded = VisionPipelineStorage.TryValidateRoundTrip(
                recipeName,
                pipeline,
                out string message);
            return new OpenVisionRecipeRoundTripValidationResult
            {
                Succeeded = succeeded,
                Message = message
            };
        }

        private static bool TryRestorePipelineAfterFailedApply(
            string recipeName,
            VisionPipeline originalPipeline,
            out string message)
        {
            try
            {
                VisionPipelineStorage.Save(recipeName, originalPipeline);
                if (VisionPipelineStorage.TryValidateRoundTrip(
                    recipeName,
                    originalPipeline,
                    out string validationMessage))
                {
                    message = (OpenVisionLanguageService.T("Recipe.StepEditApply.TryRestorePipelineAfterFailedApply.ThePreviousSavedStateWas") + " ")
                        + validationMessage;
                    return true;
                }

                message = (OpenVisionLanguageService.T("Recipe.StepEditApply.TryRestorePipelineAfterFailedApply.ThePreviousXMLWasSaved") + " ")
                    + validationMessage;
                return false;
            }
            catch (Exception ex)
            {
                message = (OpenVisionLanguageService.T("Recipe.StepEditApply.TryRestorePipelineAfterFailedApply.FailedToRestoreThePrevious") + " ")
                    + ex.GetBaseException().Message;
                return false;
            }
        }
    }

    internal sealed class OpenVisionRecipeStepEditApplyResult
    {
        private OpenVisionRecipeStepEditApplyResult(
            bool succeeded,
            string message,
            string validationMessage,
            bool isRoundTripValidationFailure,
            bool restoreSucceeded)
        {
            Succeeded = succeeded;
            Message = message ?? string.Empty;
            ValidationMessage = validationMessage ?? string.Empty;
            IsRoundTripValidationFailure = isRoundTripValidationFailure;
            RestoreSucceeded = restoreSucceeded;
        }

        internal bool Succeeded { get; }

        internal string Message { get; }

        internal string ValidationMessage { get; }

        internal bool IsRoundTripValidationFailure { get; }

        internal bool RestoreSucceeded { get; }

        internal static OpenVisionRecipeStepEditApplyResult Success(string validationMessage)
        {
            return new OpenVisionRecipeStepEditApplyResult(
                true,
                string.Empty,
                validationMessage,
                false,
                false);
        }

        internal static OpenVisionRecipeStepEditApplyResult Failure(string message)
        {
            return new OpenVisionRecipeStepEditApplyResult(
                false,
                message,
                string.Empty,
                false,
                false);
        }

        internal static OpenVisionRecipeStepEditApplyResult RoundTripFailure(
            string message,
            bool restoreSucceeded)
        {
            return new OpenVisionRecipeStepEditApplyResult(
                false,
                message,
                string.Empty,
                true,
                restoreSucceeded);
        }
    }
}
