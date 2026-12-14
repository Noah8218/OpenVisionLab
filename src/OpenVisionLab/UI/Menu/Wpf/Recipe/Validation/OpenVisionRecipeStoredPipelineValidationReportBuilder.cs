using OpenVisionLab.Vision2D.Pipeline;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace OpenVisionLab
{
    // Formats validation evidence for an already-loaded stored pipeline; storage and execution stay outside this builder.
    internal static class OpenVisionRecipeStoredPipelineValidationReportBuilder
    {
        internal static string Build(OpenVisionRecipeStoredPipelineValidationReportRequest request)
        {
            request = request ?? new OpenVisionRecipeStoredPipelineValidationReportRequest();
            string pipelinePath = request.PipelinePath ?? string.Empty;
            bool xmlOk = request.XmlOk;
            VisionPipeline activePipeline = request.Pipeline;
            string xmlMessage = request.XmlMessage ?? string.Empty;
            List<string> lines = new List<string>
            {
                (OpenVisionLanguageService.T("Recipe.StoredPipelineValidationReportBuilder.Build.LLMXMLValidation") + " ") + (xmlOk ? "OK" : "NG"),
                (OpenVisionLanguageService.T("Recipe.StoredPipelineValidationReportBuilder.Build.XMLLoad") + " ") + (xmlOk ? "OK" : xmlMessage),
                OpenVisionLanguageService.T("Recipe.StoredPipelineValidationReportBuilder.Build.AssumedSourceLayerMain")
            };

            if (!xmlOk || activePipeline == null)
            {
                lines.Add(OpenVisionLanguageService.T("Recipe.StoredPipelineValidationReportBuilder.Build.ActionAskTheLLMTo"));
                return string.Join(Environment.NewLine, lines);
            }

            string filePipelineName = Path.GetFileNameWithoutExtension(pipelinePath) ?? string.Empty;
            lines.Add(string.Format(
                CultureInfo.CurrentCulture,
                OpenVisionLanguageService.T("Recipe.StoredPipelineValidationReportBuilder.Build.PipelineSteps"),
                string.IsNullOrWhiteSpace(activePipeline.Name) ? "-" : activePipeline.Name,
                activePipeline.Steps.Count));

            if (!string.Equals(filePipelineName, activePipeline.Name ?? string.Empty, StringComparison.OrdinalIgnoreCase))
            {
                lines.Add(string.Format(
                    CultureInfo.CurrentCulture,
                    OpenVisionLanguageService.T("Recipe.StoredPipelineValidationReportBuilder.Build.WarningXMLNameDiffersFrom"),
                    activePipeline.Name ?? string.Empty,
                    filePipelineName));
            }

            VisionPipelineValidationResult validation = VisionPipelineValidator.Validate(activePipeline, new[] { "Main" });
            lines.Add(string.Format(
                CultureInfo.CurrentCulture,
                OpenVisionLanguageService.T("Recipe.LlmDraftValidation.Validate.SchemaRoutingErrorsWarnings"),
                validation.Success ? "OK" : "NG",
                validation.Errors.Count,
                validation.Warnings.Count));

            foreach (string error in validation.Errors.Take(4))
            {
                lines.Add((OpenVisionLanguageService.T("Recipe.LlmDraftValidation.Validate.Error") + " ") + error);
            }

            if (validation.Errors.Count > 4)
            {
                lines.Add(OpenVisionLanguageService.T("Recipe.StoredPipelineValidationReportBuilder.Build.Error") + (validation.Errors.Count - 4).ToString(CultureInfo.InvariantCulture) + OpenVisionLanguageService.T("Recipe.StoredPipelineValidationReportBuilder.Build.More"));
            }

            foreach (string warning in validation.Warnings.Take(4))
            {
                lines.Add((OpenVisionLanguageService.T("Recipe.LlmDraftValidation.Validate.Warning") + " ") + warning);
            }

            if (validation.Warnings.Count > 4)
            {
                lines.Add(OpenVisionLanguageService.T("Recipe.StoredPipelineValidationReportBuilder.Build.Warning") + (validation.Warnings.Count - 4).ToString(CultureInfo.InvariantCulture) + OpenVisionLanguageService.T("Recipe.StoredPipelineValidationReportBuilder.Build.More"));
            }

            return string.Join(Environment.NewLine, lines);
        }
    }

    internal sealed class OpenVisionRecipeStoredPipelineValidationReportRequest
    {
        internal string PipelinePath { get; set; }

        internal bool XmlOk { get; set; }

        internal VisionPipeline Pipeline { get; set; }

        internal string XmlMessage { get; set; }
    }
}
