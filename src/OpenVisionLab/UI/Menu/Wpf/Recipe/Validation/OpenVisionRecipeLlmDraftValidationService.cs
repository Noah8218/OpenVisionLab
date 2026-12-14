using OpenVisionLab.Vision2D;
using OpenVisionLab.Vision2D.Pipeline;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace OpenVisionLab
{
    internal sealed class OpenVisionRecipePinArrayGapIntentValidationContext
    {
        internal OpenVisionRecipePinArrayGapIntentValidationContext(
            string rowRoiText,
            string polarityText,
            string measurementText,
            string rangeMaximumText,
            string darkThresholdText,
            string minimumDarkCoverageRatioText,
            string minimumPinWidthText,
            string maximumPinBreakWidthText,
            string minimumGapWidthText,
            int sourceWidth,
            int sourceHeight)
        {
            RowRoiText = rowRoiText ?? string.Empty;
            PolarityText = polarityText ?? string.Empty;
            MeasurementText = measurementText ?? string.Empty;
            RangeMaximumText = rangeMaximumText ?? string.Empty;
            DarkThresholdText = darkThresholdText ?? string.Empty;
            MinimumDarkCoverageRatioText = minimumDarkCoverageRatioText ?? string.Empty;
            MinimumPinWidthText = minimumPinWidthText ?? string.Empty;
            MaximumPinBreakWidthText = maximumPinBreakWidthText ?? string.Empty;
            MinimumGapWidthText = minimumGapWidthText ?? string.Empty;
            SourceWidth = sourceWidth;
            SourceHeight = sourceHeight;
        }

        internal string RowRoiText { get; }

        internal string PolarityText { get; }

        internal string MeasurementText { get; }

        internal string RangeMaximumText { get; }

        internal string DarkThresholdText { get; }

        internal string MinimumDarkCoverageRatioText { get; }

        internal string MinimumPinWidthText { get; }

        internal string MaximumPinBreakWidthText { get; }

        internal string MinimumGapWidthText { get; }

        internal int SourceWidth { get; }

        internal int SourceHeight { get; }
    }

    internal sealed class OpenVisionRecipeDarkBandGapIntentValidationContext
    {
        internal OpenVisionRecipeDarkBandGapIntentValidationContext(string coarseRoiText)
        {
            CoarseRoiText = coarseRoiText ?? string.Empty;
        }

        internal string CoarseRoiText { get; }
    }

    internal sealed class OpenVisionRecipeHybridRelativeRoiIntentValidationContext
    {
        internal OpenVisionRecipeHybridRelativeRoiIntentValidationContext(
            string locatorTemplatePath,
            string searchRoiText,
            string measurementRoiText,
            string referencePoseText,
            string scoreMinimumText,
            string scoreMarginText,
            string angleMinimumText,
            string angleMaximumText,
            string scaleRatioMinimumText,
            string scaleRatioMaximumText,
            string minimumValidPixelRatioText)
        {
            LocatorTemplatePath = locatorTemplatePath ?? string.Empty;
            SearchRoiText = searchRoiText ?? string.Empty;
            MeasurementRoiText = measurementRoiText ?? string.Empty;
            ReferencePoseText = referencePoseText ?? string.Empty;
            ScoreMinimumText = scoreMinimumText ?? string.Empty;
            ScoreMarginText = scoreMarginText ?? string.Empty;
            AngleMinimumText = angleMinimumText ?? string.Empty;
            AngleMaximumText = angleMaximumText ?? string.Empty;
            ScaleRatioMinimumText = scaleRatioMinimumText ?? string.Empty;
            ScaleRatioMaximumText = scaleRatioMaximumText ?? string.Empty;
            MinimumValidPixelRatioText = minimumValidPixelRatioText ?? string.Empty;
        }

        internal string LocatorTemplatePath { get; }

        internal string SearchRoiText { get; }

        internal string MeasurementRoiText { get; }

        internal string ReferencePoseText { get; }

        internal string ScoreMinimumText { get; }

        internal string ScoreMarginText { get; }

        internal string AngleMinimumText { get; }

        internal string AngleMaximumText { get; }

        internal string ScaleRatioMinimumText { get; }

        internal string ScaleRatioMaximumText { get; }

        internal string MinimumValidPixelRatioText { get; }
    }

    internal sealed class OpenVisionRecipeLocatorRelativeBlobIntentValidationContext
    {
        internal OpenVisionRecipeLocatorRelativeBlobIntentValidationContext(
            string locatorTemplatePath,
            string searchRoiText,
            string inspectionRoiText,
            string referencePoseText,
            string scoreMinimumText,
            string scoreMarginText,
            string angleMinimumText,
            string angleMaximumText,
            string scaleRatioMinimumText,
            string scaleRatioMaximumText,
            string minimumValidPixelRatioText,
            string thresholdText,
            string minimumAreaText,
            string maximumAreaText,
            string expectedCountText)
        {
            LocatorTemplatePath = locatorTemplatePath ?? string.Empty;
            SearchRoiText = searchRoiText ?? string.Empty;
            InspectionRoiText = inspectionRoiText ?? string.Empty;
            ReferencePoseText = referencePoseText ?? string.Empty;
            ScoreMinimumText = scoreMinimumText ?? string.Empty;
            ScoreMarginText = scoreMarginText ?? string.Empty;
            AngleMinimumText = angleMinimumText ?? string.Empty;
            AngleMaximumText = angleMaximumText ?? string.Empty;
            ScaleRatioMinimumText = scaleRatioMinimumText ?? string.Empty;
            ScaleRatioMaximumText = scaleRatioMaximumText ?? string.Empty;
            MinimumValidPixelRatioText = minimumValidPixelRatioText ?? string.Empty;
            ThresholdText = thresholdText ?? string.Empty;
            MinimumAreaText = minimumAreaText ?? string.Empty;
            MaximumAreaText = maximumAreaText ?? string.Empty;
            ExpectedCountText = expectedCountText ?? string.Empty;
        }

        internal string LocatorTemplatePath { get; }
        internal string SearchRoiText { get; }
        internal string InspectionRoiText { get; }
        internal string ReferencePoseText { get; }
        internal string ScoreMinimumText { get; }
        internal string ScoreMarginText { get; }
        internal string AngleMinimumText { get; }
        internal string AngleMaximumText { get; }
        internal string ScaleRatioMinimumText { get; }
        internal string ScaleRatioMaximumText { get; }
        internal string MinimumValidPixelRatioText { get; }
        internal string ThresholdText { get; }
        internal string MinimumAreaText { get; }
        internal string MaximumAreaText { get; }
        internal string ExpectedCountText { get; }
    }

    internal sealed class OpenVisionRecipeLlmDraftValidationRequest
    {
        internal OpenVisionRecipeLlmDraftValidationRequest(
            string xmlText,
            string recipeName,
            string selectedTemplate,
            string referenceImagePath,
            bool applyIntentContract,
            OpenVisionRecipeReviewBundleInspection reviewBundleInspection,
            bool copyDependencies,
            OpenVisionRecipePinArrayGapIntentValidationContext pinArrayGapIntentContext,
            OpenVisionRecipeDarkBandGapIntentValidationContext darkBandGapIntentContext,
            OpenVisionRecipeHybridRelativeRoiIntentValidationContext hybridRelativeRoiIntentContext,
            OpenVisionRecipeLocatorRelativeBlobIntentValidationContext locatorRelativeBlobIntentContext = null)
        {
            XmlText = xmlText ?? string.Empty;
            RecipeName = recipeName ?? string.Empty;
            SelectedTemplate = selectedTemplate ?? string.Empty;
            ReferenceImagePath = referenceImagePath ?? string.Empty;
            ApplyIntentContract = applyIntentContract;
            ReviewBundleInspection = reviewBundleInspection;
            CopyDependencies = copyDependencies;
            PinArrayGapIntentContext = pinArrayGapIntentContext;
            DarkBandGapIntentContext = darkBandGapIntentContext;
            HybridRelativeRoiIntentContext = hybridRelativeRoiIntentContext;
            LocatorRelativeBlobIntentContext = locatorRelativeBlobIntentContext;
        }

        internal string XmlText { get; }

        internal string RecipeName { get; }

        internal string SelectedTemplate { get; }

        internal string ReferenceImagePath { get; }

        internal bool ApplyIntentContract { get; }

        internal OpenVisionRecipeReviewBundleInspection ReviewBundleInspection { get; }

        internal bool CopyDependencies { get; }

        internal OpenVisionRecipePinArrayGapIntentValidationContext PinArrayGapIntentContext { get; }

        internal OpenVisionRecipeDarkBandGapIntentValidationContext DarkBandGapIntentContext { get; }

        internal OpenVisionRecipeHybridRelativeRoiIntentValidationContext HybridRelativeRoiIntentContext { get; }

        internal OpenVisionRecipeLocatorRelativeBlobIntentValidationContext LocatorRelativeBlobIntentContext { get; }
    }

    internal sealed class OpenVisionRecipeLlmDraftValidationResult
    {
        internal OpenVisionRecipeLlmDraftValidationResult(
            bool success,
            VisionPipeline pipeline,
            string validationReport,
            string dependencyReport,
            IReadOnlyList<OpenVisionRecipeDependencyReviewRow> dependencyRows)
        {
            Success = success;
            Pipeline = pipeline;
            ValidationReport = validationReport ?? string.Empty;
            DependencyReport = dependencyReport ?? string.Empty;
            DependencyRows = dependencyRows ?? Array.Empty<OpenVisionRecipeDependencyReviewRow>();
        }

        internal bool Success { get; }

        internal VisionPipeline Pipeline { get; }

        internal string ValidationReport { get; }

        internal string DependencyReport { get; }

        internal IReadOnlyList<OpenVisionRecipeDependencyReviewRow> DependencyRows { get; }
    }

    internal static class OpenVisionRecipeLlmDraftValidationService
    {
        internal static OpenVisionRecipeLlmDraftValidationResult Validate(OpenVisionRecipeLlmDraftValidationRequest request)
        {
            List<string> validationLines = new List<string>
            {
                OpenVisionLanguageService.T("Recipe.LlmDraftValidation.Validate.LLMDraftValidationWAIT")
            };
            string xmlText = request?.XmlText ?? string.Empty;
            if (string.IsNullOrWhiteSpace(xmlText))
            {
                validationLines[0] = OpenVisionLanguageService.T("Recipe.LlmDraftValidationRules.TryValidateXmlSyntax.LLMDraftValidationNG");
                validationLines.Add(OpenVisionLanguageService.T("Recipe.LlmDraftValidation.Validate.XMLTextIsEmpty"));
                validationLines.Add(OpenVisionLanguageService.T("Recipe.LlmDraftValidation.Validate.NextPasteOrLoadA"));
                return Failure(
                    validationLines,
                    OpenVisionLanguageService.T("Recipe.LlmDraftValidation.Validate.DependencyScanSkipped"),
                    OpenVisionLanguageService.T("Recipe.LlmDraftValidation.Validate.PasteOrLoadAVisionPipeline"));
            }

            if (!OpenVisionRecipeLlmDraftValidationRules.TryValidateXmlSyntax(xmlText, validationLines))
            {
                return Failure(
                    validationLines,
                    OpenVisionLanguageService.T("Recipe.LlmDraftValidation.Validate.DependencyScanSkipped"),
                    OpenVisionLanguageService.T("Recipe.LlmDraftValidation.Validate.FixXMLSyntaxThenValidate"));
            }

            if (!SerializeHelper.TryLoadFromXmlText(xmlText, out VisionPipeline pipeline, out string deserializeMessage) || pipeline == null)
            {
                validationLines[0] = OpenVisionLanguageService.T("Recipe.LlmDraftValidationRules.TryValidateXmlSyntax.LLMDraftValidationNG");
                validationLines.Add((OpenVisionLanguageService.T("Recipe.LlmDraftValidation.Validate.OpenVisionPipelineDeserializeNG") + " ") + deserializeMessage);
                validationLines.Add(OpenVisionLanguageService.T("Recipe.LlmDraftValidation.Validate.NextAskTheLLMTo"));
                return Failure(
                    validationLines,
                    OpenVisionLanguageService.T("Recipe.LlmDraftValidation.Validate.DependencyScanSkipped"),
                    OpenVisionLanguageService.T("Recipe.LlmDraftValidation.Validate.FixTheOpenVisionLabVisionPipelineXML"));
            }

            validationLines.Add(OpenVisionLanguageService.T("Recipe.LlmDraftValidation.Validate.OpenVisionPipelineDeserializeOK"));
            validationLines.Add((OpenVisionLanguageService.T("Recipe.SampleRunSummary.FormatSampleAndPipeline.Pipeline") + " ") + (string.IsNullOrWhiteSpace(pipeline.Name) ? "-" : pipeline.Name));
            validationLines.Add((OpenVisionLanguageService.T("Recipe.LlmDraftValidation.Validate.Steps") + " ") + (pipeline.Steps?.Count ?? 0).ToString(CultureInfo.InvariantCulture));
            VisionPipelineValidationResult validation = VisionPipelineValidator.Validate(pipeline, new[] { "Main" });
            validationLines.Add(string.Format(
                CultureInfo.CurrentCulture,
                OpenVisionLanguageService.T("Recipe.LlmDraftValidation.Validate.SchemaRoutingErrorsWarnings"),
                validation.Success ? "OK" : "NG",
                validation.Errors.Count,
                validation.Warnings.Count));

            foreach (string error in validation.Errors.Take(4))
            {
                validationLines.Add((OpenVisionLanguageService.T("Recipe.LlmDraftValidation.Validate.Error") + " ") + error);
            }

            foreach (string warning in validation.Warnings.Take(4))
            {
                validationLines.Add((OpenVisionLanguageService.T("Recipe.LlmDraftValidation.Validate.Warning") + " ") + warning);
            }

            if (!validation.Success)
            {
                validationLines.Add(OpenVisionLanguageService.T("Recipe.LlmDraftValidation.Validate.NextFixTheListedRoute"));
            }

            bool intentContractReady;
            if (request?.ApplyIntentContract == true)
            {
                intentContractReady = OpenVisionRecipeLlmDraftValidationRules.AppendIntentContractValidation(
                    pipeline,
                    request.SelectedTemplate,
                    request.PinArrayGapIntentContext,
                    request.DarkBandGapIntentContext,
                    request.HybridRelativeRoiIntentContext,
                    request.LocatorRelativeBlobIntentContext,
                    validationLines);
            }
            else
            {
                validationLines.Add(OpenVisionLanguageService.T("Recipe.LlmDraftValidation.Validate.ReviewBundleIntentContractThe"));
                intentContractReady = true;
            }

            bool resultChannelsReady = OpenVisionRecipeLlmDraftValidationRules.AppendResultChannelValidation(pipeline, xmlText, validationLines);

            string referenceImagePath = request?.ReferenceImagePath ?? string.Empty;
            if (!string.IsNullOrWhiteSpace(referenceImagePath))
            {
                validationLines.Add(File.Exists(referenceImagePath)
                    ? (OpenVisionLanguageService.T("Recipe.LlmDraftValidation.Validate.ReferenceImageOK") + " ") + referenceImagePath
                    : (OpenVisionLanguageService.T("Recipe.LlmDraftValidation.Validate.ReferenceImageMissing") + " ") + referenceImagePath);
                if (!File.Exists(referenceImagePath))
                {
                    validationLines.Add(OpenVisionLanguageService.T("Recipe.LlmDraftValidation.Validate.NextChooseAnExistingReference"));
                }
            }

            OpenVisionRecipeDependencyReviewResult dependencyReview = OpenVisionRecipeDependencyReviewService.Review(
                pipeline,
                request?.RecipeName ?? string.Empty,
                request?.CopyDependencies == true,
                request?.ReviewBundleInspection);
            if (dependencyReview.BlockingDependencyCount > 0)
            {
                validationLines.Add(string.Format(
                    CultureInfo.CurrentCulture,
                    OpenVisionLanguageService.T("Recipe.LlmDraftValidation.Validate.ErrorLLMXMLDependencyPath"),
                    dependencyReview.BlockingDependencyCount));
                validationLines.Add(OpenVisionLanguageService.T("Recipe.LlmDraftValidation.Validate.NextReviewMissingChangedFiles"));
            }

            bool success = validation.Success
                && dependencyReview.BlockingDependencyCount == 0
                && resultChannelsReady
                && intentContractReady;
            validationLines[0] = success
                ? OpenVisionLanguageService.T("Recipe.LlmDraftValidation.Validate.LLMDraftValidationOK")
                : OpenVisionLanguageService.T("Recipe.LlmDraftValidationRules.TryValidateXmlSyntax.LLMDraftValidationNG");
            return new OpenVisionRecipeLlmDraftValidationResult(
                success,
                pipeline,
                string.Join(Environment.NewLine, validationLines),
                dependencyReview.Report,
                dependencyReview.Rows);
        }

        private static OpenVisionRecipeLlmDraftValidationResult Failure(
            IReadOnlyList<string> validationLines,
            string dependencyReport,
            string dependencyAction)
        {
            return new OpenVisionRecipeLlmDraftValidationResult(
                false,
                null,
                string.Join(Environment.NewLine, validationLines ?? Array.Empty<string>()),
                dependencyReport,
                new[]
                {
                    new OpenVisionRecipeDependencyReviewRow(
                        OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.SetLlmXmlDraftDependencyPlaceholder.Waiting"),
                        "-",
                        "-",
                        "-",
                        dependencyAction)
                });
        }
    }
}
