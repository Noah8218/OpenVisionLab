using OpenVisionLab.Vision2D.Pipeline;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace OpenVisionLab
{
    // Owns the persisted Pipeline read and validation evidence policy used by the Shell.
    // It returns display-ready text without depending on WPF state or controls.
    internal sealed class OpenVisionRecipeValidationEvidenceOwner
    {
        internal OpenVisionRecipeValidationEvidence Build(
            string recipeName,
            string pipelineName,
            bool hasSelectedPipeline)
        {
            if (!hasSelectedPipeline)
            {
                return OpenVisionRecipeValidationEvidence.Failure(
                    OpenVisionLanguageService.T("Recipe.ValidationEvidence.Build.SelectAPipelineToReview"));
            }

            string path = RecipeWorkspaceService.GetVisionPipelinePath(recipeName, pipelineName);
            if (!VisionPipelineStorage.TryLoadFromFile(
                    path,
                    out VisionPipeline pipeline,
                    out string loadError)
                || pipeline == null)
            {
                return OpenVisionRecipeValidationEvidence.Failure(
                    (OpenVisionLanguageService.T("Recipe.ValidationEvidence.Build.PipelineXMLCouldNotBe") + " ")
                    + loadError);
            }

            List<VisionPipelineStep> acceptanceSteps = GetEnabledAcceptanceSteps(pipeline);
            string acceptanceText = BuildAcceptanceText(acceptanceSteps);
            string calibrationText = BuildCalibrationText(acceptanceSteps);
            return OpenVisionRecipeValidationEvidence.Success(acceptanceText, calibrationText);
        }

        private static string BuildAcceptanceText(IReadOnlyList<VisionPipelineStep> acceptanceSteps)
        {
            if (acceptanceSteps == null || acceptanceSteps.Count == 0)
            {
                return OpenVisionLanguageService.T("Recipe.ValidationEvidence.BuildAcceptanceText.NoMetricGateComparePipeline");
            }

            List<string> gates = acceptanceSteps
                .Select(FormatValidationSetAcceptanceGate)
                .Where(text => !string.IsNullOrWhiteSpace(text))
                .ToList();
            string visible = string.Join(" | ", gates.Take(2));
            int remaining = Math.Max(0, gates.Count - 2);
            return (OpenVisionLanguageService.T("Recipe.ValidationEvidence.BuildAcceptanceText.ActiveGate") + " ")
                + visible
                + (remaining > 0
                    ? " +" + remaining.ToString(CultureInfo.InvariantCulture)
                    : string.Empty);
        }

        private static string BuildCalibrationText(IReadOnlyList<VisionPipelineStep> acceptanceSteps)
        {
            List<VisionPipelineStep> millimeterSteps = (acceptanceSteps ?? Array.Empty<VisionPipelineStep>())
                .Where(step => (step.AcceptanceMetricName ?? string.Empty)
                    .IndexOf("Mm", StringComparison.OrdinalIgnoreCase) >= 0)
                .ToList();
            if (millimeterSteps.Count == 0)
            {
                return OpenVisionLanguageService.T("Recipe.ValidationEvidence.BuildCalibrationText.NotRequiredTheActiveAcceptance");
            }

            List<double> scales = new List<double>();
            bool missingScale = false;
            foreach (VisionPipelineStep step in millimeterSteps)
            {
                string value = step.Parameters?
                    .Where(parameter => string.Equals(parameter.Key, "PIXELPERMM", StringComparison.OrdinalIgnoreCase))
                    .Select(parameter => parameter.Value)
                    .FirstOrDefault();
                if (!TryParsePositiveDouble(value, out double scale))
                {
                    missingScale = true;
                    continue;
                }

                scales.Add(scale);
            }

            if (missingScale)
            {
                return OpenVisionLanguageService.T("Recipe.ValidationEvidence.BuildCalibrationText.RequiredAnMmGateHas");
            }

            string scaleText = string.Join(
                ", ",
                scales
                    .Distinct()
                    .OrderBy(value => value)
                    .Select(value => value.ToString("0.######", CultureInfo.InvariantCulture)));
            return (OpenVisionLanguageService.T("Recipe.ValidationEvidence.BuildCalibrationText.AppliedPIXELPERMM") + " ")
                + scaleText
                + OpenVisionLanguageService.T("Recipe.ValidationEvidence.BuildCalibrationText.MmPxConfirmThisScale");
        }

        private static List<VisionPipelineStep> GetEnabledAcceptanceSteps(VisionPipeline pipeline)
        {
            return pipeline?.Steps?
                .Where(step => step != null && step.Enabled && step.UseAcceptance)
                .ToList()
                ?? new List<VisionPipelineStep>();
        }

        private static string FormatValidationSetAcceptanceGate(VisionPipelineStep step)
        {
            string metric = step?.AcceptanceMetricName?.Trim() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(metric))
            {
                return step?.ExpectedSuccess == false
                    ? OpenVisionLanguageService.T("Recipe.ValidationEvidence.FormatValidationSetAcceptanceGate.StepStatusNG")
                    : OpenVisionLanguageService.T("Recipe.ValidationEvidence.FormatValidationSetAcceptanceGate.StepStatusOK");
            }

            if (step.UseAcceptanceMetricMinimum && step.UseAcceptanceMetricMaximum)
            {
                return metric + " "
                    + step.AcceptanceMetricMinimum.ToString("0.######", CultureInfo.InvariantCulture)
                    + ".."
                    + step.AcceptanceMetricMaximum.ToString("0.######", CultureInfo.InvariantCulture);
            }

            if (step.UseAcceptanceMetricMinimum)
            {
                return metric + " >= "
                    + step.AcceptanceMetricMinimum.ToString("0.######", CultureInfo.InvariantCulture);
            }

            if (step.UseAcceptanceMetricMaximum)
            {
                return metric + " <= "
                    + step.AcceptanceMetricMaximum.ToString("0.######", CultureInfo.InvariantCulture);
            }

            return metric;
        }

        private static bool TryParsePositiveDouble(string value, out double result)
        {
            return (double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out result)
                    || double.TryParse(value, NumberStyles.Float, CultureInfo.CurrentCulture, out result))
                && result > 0D;
        }
    }

    internal sealed class OpenVisionRecipeValidationEvidence
    {
        private OpenVisionRecipeValidationEvidence(
            bool succeeded,
            string errorText,
            string acceptanceText,
            string calibrationText)
        {
            Succeeded = succeeded;
            ErrorText = errorText ?? string.Empty;
            AcceptanceText = acceptanceText ?? string.Empty;
            CalibrationText = calibrationText ?? string.Empty;
        }

        internal bool Succeeded { get; }

        internal string ErrorText { get; }

        internal string AcceptanceText { get; }

        internal string CalibrationText { get; }

        internal static OpenVisionRecipeValidationEvidence Failure(string errorText)
        {
            return new OpenVisionRecipeValidationEvidence(false, errorText, errorText, errorText);
        }

        internal static OpenVisionRecipeValidationEvidence Success(
            string acceptanceText,
            string calibrationText)
        {
            return new OpenVisionRecipeValidationEvidence(
                true,
                string.Empty,
                acceptanceText,
                calibrationText);
        }
    }
}
