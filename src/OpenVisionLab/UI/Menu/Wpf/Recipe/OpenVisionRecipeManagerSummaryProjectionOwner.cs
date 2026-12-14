using OpenVisionLab.Vision2D.Pipeline;
using System;
using System.Collections.Generic;
using System.Globalization;

namespace OpenVisionLab
{
    // Owns Recipe Manager summary and library text projection from explicit snapshots.
    internal sealed class OpenVisionRecipeManagerSummaryProjectionOwner
    {
        internal OpenVisionRecipeManagerSummary Project(
            OpenVisionRecipeManagerSummaryProjectionRequest request)
        {
            request = request ?? new OpenVisionRecipeManagerSummaryProjectionRequest();
            int stepCount = request.Pipeline?.Steps?.Count ?? 0;
            string llmValidationReport = OpenVisionRecipeStoredPipelineValidationReportBuilder.Build(
                new OpenVisionRecipeStoredPipelineValidationReportRequest
                {
                    PipelinePath = request.PipelinePath,
                    XmlOk = request.XmlValid,
                    Pipeline = request.Pipeline,
                    XmlMessage = request.XmlMessage
                });
            IReadOnlyList<OpenVisionRecipePipelineStepPreview> previewSteps =
                BuildPipelinePreviewSteps(request.Pipeline, request.LayerCardProvider);
            string updatedText = request.LastWriteTime.HasValue
                ? request.LastWriteTime.Value.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.CurrentCulture)
                : "-";
            string detail = string.Join(
                Environment.NewLine,
                string.Format(
                    CultureInfo.CurrentCulture,
                    OpenVisionLanguageService.T("Recipe.ManagerSummaryProjection.Project.ActivePipeline"),
                    request.ActivePipelineName),
                string.Format(
                    CultureInfo.CurrentCulture,
                    OpenVisionLanguageService.T("Recipe.ManagerSummaryProjection.Project.Pipelines"),
                    request.PipelineCount),
                string.Format(
                    CultureInfo.CurrentCulture,
                    OpenVisionLanguageService.T("Recipe.ManagerSummaryProjection.Project.Steps"),
                    stepCount),
                string.Format(
                    CultureInfo.CurrentCulture,
                    OpenVisionLanguageService.T("Recipe.ManagerSummaryProjection.Project.XML"),
                    request.XmlValid ? "OK" : "NG - " + request.XmlMessage),
                string.Format(
                    CultureInfo.CurrentCulture,
                    OpenVisionLanguageService.T("Recipe.ManagerSummaryProjection.Project.Updated"),
                    updatedText),
                string.Format(
                    CultureInfo.CurrentCulture,
                    OpenVisionLanguageService.T("PipelineSamples.SavedPath"),
                    request.PipelinePath));

            detail = string.Format(
                    CultureInfo.CurrentCulture,
                    OpenVisionLanguageService.T("Recipe.ManagerSummaryProjection.Project.SelectedPipeline"),
                    request.PreviewPipelineName)
                + Environment.NewLine
                + detail;

            return new OpenVisionRecipeManagerSummary(
                request.RecipeName,
                request.ActivePipelineName,
                request.PreviewPipelineName,
                request.PipelineCount,
                stepCount,
                request.XmlValid,
                detail,
                llmValidationReport,
                previewSteps);
        }

        internal string ProjectLibrarySummary(
            string libraryText,
            int total,
            int visible)
        {
            if (total <= 0)
            {
                return libraryText ?? string.Empty;
            }

            return visible == total
                ? string.Format(CultureInfo.CurrentCulture, "{0} ({1})", libraryText, total)
                : string.Format(CultureInfo.CurrentCulture, "{0} ({1}/{2})", libraryText, visible, total);
        }

        private static IReadOnlyList<OpenVisionRecipePipelineStepPreview> BuildPipelinePreviewSteps(
            VisionPipeline pipeline,
            Func<string, OpenVisionRecipeLayerCard> layerCardProvider)
        {
            if (pipeline?.Steps == null || pipeline.Steps.Count == 0)
            {
                return Array.Empty<OpenVisionRecipePipelineStepPreview>();
            }

            List<OpenVisionRecipePipelineStepPreview> steps = new List<OpenVisionRecipePipelineStepPreview>();
            for (int i = 0; i < pipeline.Steps.Count; i++)
            {
                steps.Add(new OpenVisionRecipePipelineStepPreview(
                    i + 1,
                    pipeline.Steps[i],
                    layerCardProvider));
            }

            return steps;
        }
    }

    internal sealed class OpenVisionRecipeManagerSummaryProjectionRequest
    {
        internal string RecipeName { get; set; }

        internal string ActivePipelineName { get; set; }

        internal string PreviewPipelineName { get; set; }

        internal int PipelineCount { get; set; }

        internal DateTime? LastWriteTime { get; set; }

        internal bool XmlValid { get; set; }

        internal string XmlMessage { get; set; }

        internal string PipelinePath { get; set; }

        internal VisionPipeline Pipeline { get; set; }

        internal Func<string, OpenVisionRecipeLayerCard> LayerCardProvider { get; set; }
    }
}
