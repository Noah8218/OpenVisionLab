using OpenVisionLab.Core;
using OpenVisionLab.Vision2D.Pipeline;
using OpenVisionLab.Vision2D.Tool;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace OpenVisionLab
{
    internal sealed class OpenVisionRecipeRunEvidenceDrawing
    {
        internal OpenVisionRecipeRunEvidenceDrawing(
            VisionPipelineStepRunReport step,
            string parameterSummaryText,
            string runLogText,
            string drawingImagePath)
        {
            Index = step?.Index ?? 0;
            StepName = step?.Name ?? string.Empty;
            ToolType = step?.ToolType ?? string.Empty;
            StepStatus = step?.Status ?? string.Empty;
            AcceptanceEvaluated = step?.AcceptanceEvaluated == true;
            AcceptancePassed = step?.AcceptancePassed == true;
            AcceptanceMessage = step?.AcceptanceMessage ?? string.Empty;
            InputLayer = step?.InputLayer ?? string.Empty;
            OutputLayer = step?.OutputLayer ?? string.Empty;
            ParameterSummaryText = parameterSummaryText ?? string.Empty;
            RunLogText = runLogText ?? string.Empty;
            DrawingImagePath = drawingImagePath ?? string.Empty;
            MetricSummaryText = BuildMetricSummary(step?.Metrics);
        }

        public int Index { get; }

        public string StepName { get; }

        public string ToolType { get; }

        public string StepStatus { get; }

        public bool AcceptanceEvaluated { get; }

        public bool AcceptancePassed { get; }

        public string AcceptanceMessage { get; }

        public string InputLayer { get; }

        public string OutputLayer { get; }

        public string ParameterSummaryText { get; }

        public string RunLogText { get; }

        public string DrawingImagePath { get; }

        public string MetricSummaryText { get; }

        public string StepText => Index.ToString("00", CultureInfo.InvariantCulture)
            + " "
            + (string.IsNullOrWhiteSpace(StepName) ? "-" : StepName);

        public string DisplayText => StepText
            + " | "
            + (string.IsNullOrWhiteSpace(ToolType) ? "-" : ToolType)
            + " | "
            + (string.IsNullOrWhiteSpace(StepStatus) ? "-" : StepStatus);

        public string AcceptanceText => !AcceptanceEvaluated
            ? OpenVisionLanguageService.T("Recipe.RunEvidenceDrawing.AcceptanceText.NotEvaluatedNoAcceptanceCriteria")
            : string.IsNullOrWhiteSpace(AcceptanceMessage)
                ? OpenVisionLanguageService.T("Recipe.RunEvidenceDrawing.AcceptanceText.NoAcceptanceMessage")
                : (AcceptancePassed ? "PASS: " : "NG: ") + AcceptanceMessage.Trim();

        private static string BuildMetricSummary(IEnumerable<VisionPipelineMetricRunReport> metrics)
        {
            string text = string.Join(
                " | ",
                (metrics ?? Enumerable.Empty<VisionPipelineMetricRunReport>())
                    .Where(metric => metric != null && !string.IsNullOrWhiteSpace(metric.Name))
                    .OrderBy(metric => metric.Name, StringComparer.OrdinalIgnoreCase)
                    .Select(metric => metric.Name.Trim()
                        + "="
                        + metric.Value.ToString("0.###", CultureInfo.InvariantCulture)));
            return string.IsNullOrWhiteSpace(text) ? "-" : text;
        }
    }

    // Resolves persisted batch evidence only. It deliberately does not run the pipeline again.
    internal sealed class OpenVisionRecipeRunEvidence
    {
        private OpenVisionRecipeRunEvidence(
            string sampleName,
            string originalImagePath,
            string expectedText,
            string actualStatus,
            string judgmentText,
            bool success,
            bool isStoredSourceVerified,
            string sourceProvenanceText,
            string recipeName,
            string pipelineName,
            string runStartedAt,
            string runRecordId,
            IReadOnlyList<OpenVisionRecipeRunEvidenceDrawing> drawings,
            OpenVisionRecipeRunEvidenceDrawing defaultDrawing)
        {
            SampleName = sampleName ?? string.Empty;
            OriginalImagePath = originalImagePath ?? string.Empty;
            ExpectedText = expectedText ?? string.Empty;
            ActualStatus = actualStatus ?? string.Empty;
            JudgmentText = judgmentText ?? string.Empty;
            Success = success;
            IsStoredSourceVerified = isStoredSourceVerified;
            SourceProvenanceText = sourceProvenanceText ?? string.Empty;
            RecipeName = recipeName ?? string.Empty;
            PipelineName = pipelineName ?? string.Empty;
            RunStartedAt = runStartedAt ?? string.Empty;
            RunRecordId = runRecordId ?? string.Empty;
            Drawings = drawings ?? Array.Empty<OpenVisionRecipeRunEvidenceDrawing>();
            DefaultDrawing = defaultDrawing;
        }

        public string SampleName { get; }

        public string OriginalImagePath { get; }

        public string ExpectedText { get; }

        public string ActualStatus { get; }

        public string Status => ActualStatus;

        public string JudgmentText { get; }

        public bool Success { get; }

        public bool IsStoredSourceVerified { get; }

        public string SourceProvenanceText { get; }

        public string RecipeName { get; }

        public string PipelineName { get; }

        public string RunStartedAt { get; }

        public string RunRecordId { get; }

        public IReadOnlyList<OpenVisionRecipeRunEvidenceDrawing> Drawings { get; }

        public OpenVisionRecipeRunEvidenceDrawing DefaultDrawing { get; }

        // Kept for existing callers that copy the selected report folder.
        public string DrawingImagePath => DefaultDrawing?.DrawingImagePath ?? string.Empty;

        public string StepText => DefaultDrawing?.StepText ?? string.Empty;

        public string StatusText => BuildStatusText(DefaultDrawing);

        public string BuildStatusText(OpenVisionRecipeRunEvidenceDrawing drawing)
        {
            List<string> lines = new List<string>
            {
                (OpenVisionLanguageService.T("Recipe.SampleRunSummary.FormatSampleAndPipeline.Sample") + " ") + (string.IsNullOrWhiteSpace(SampleName) ? "-" : SampleName),
                (OpenVisionLanguageService.T("Recipe.RunEvidence.BuildStatusText.Judgment") + " ") + (string.IsNullOrWhiteSpace(JudgmentText) ? "-" : JudgmentText)
                    + " | "
                    + (OpenVisionLanguageService.T("Recipe.BatchSampleResultOption.Create.Expected") + " ") + (string.IsNullOrWhiteSpace(ExpectedText) ? "-" : ExpectedText)
                    + " | "
                    + (OpenVisionLanguageService.T("Recipe.BatchSampleResultOption.Create.Actual") + " ") + (string.IsNullOrWhiteSpace(ActualStatus) ? "-" : ActualStatus)
            };

            if (drawing != null)
            {
                lines.Add(
                    (OpenVisionLanguageService.T("Recipe.RunEvidence.BuildStatusText.SelectedStep") + " ")
                    + drawing.DisplayText
                    + " | "
                    + (OpenVisionLanguageService.T("Recipe.RunEvidence.BuildStatusText.Acceptance") + " ")
                    + drawing.AcceptanceText);
                lines.Add((OpenVisionLanguageService.T("Recipe.RunEvidence.BuildStatusText.Metrics") + " ") + drawing.MetricSummaryText);
            }

            lines.Add((OpenVisionLanguageService.T("Recipe.RunEvidence.BuildStatusText.SourceEvidence") + " ")
                + (string.IsNullOrWhiteSpace(SourceProvenanceText) ? "-" : SourceProvenanceText));
            lines.Add((OpenVisionLanguageService.T("Recipe.RunEvidence.BuildStatusText.RunRecord") + " ")
                + (string.IsNullOrWhiteSpace(RunRecordId) ? "-" : RunRecordId)
                + (string.IsNullOrWhiteSpace(RunStartedAt) ? string.Empty : " | " + RunStartedAt));
            lines.Add(OpenVisionLanguageService.T("Recipe.RunEvidence.BuildStatusText.ReadOnlyComparisonOfThe"));
            return string.Join(Environment.NewLine, lines);
        }

        public static bool TryCreate(
            OpenVisionRecipeBatchSampleResultOption selectedSample,
            out OpenVisionRecipeRunEvidence evidence,
            out string reason)
        {
            return TryCreate(selectedSample, string.Empty, string.Empty, out evidence, out reason);
        }

        public static bool TryCreate(
            OpenVisionRecipeBatchSampleResultOption selectedSample,
            string fallbackRecipeName,
            string fallbackPipelineName,
            out OpenVisionRecipeRunEvidence evidence,
            out string reason)
        {
            evidence = null;
            reason = string.Empty;

            if (selectedSample == null || string.IsNullOrWhiteSpace(selectedSample.SampleName))
            {
                reason = OpenVisionLanguageService.T("Recipe.RunEvidence.TryCreate.SelectABatchHistorySample");
                return false;
            }

            if (string.IsNullOrWhiteSpace(selectedSample.RunReportPath)
                || !File.Exists(selectedSample.RunReportPath))
            {
                reason = OpenVisionLanguageService.T("Recipe.RunEvidence.TryCreate.TheStoredRunReportIs");
                return false;
            }

            VisionPipelineRunReport report = VisionPipelineRunReportStorage.Load(selectedSample.RunReportPath);
            if (report?.Steps == null || report.Steps.Count == 0)
            {
                reason = OpenVisionLanguageService.T("Recipe.RunEvidence.TryCreate.TheStoredRunReportHas");
                return false;
            }

            string reportDirectory = Path.GetDirectoryName(selectedSample.RunReportPath) ?? string.Empty;
            string storedSourcePath = ResolveReportImagePath(reportDirectory, report.SourceImageFile);
            bool hasStoredSource = !string.IsNullOrWhiteSpace(storedSourcePath);
            bool isStoredSourceVerified = hasStoredSource
                && VisionPipelineRunReportStorage.IsFileSha256Match(
                    storedSourcePath,
                    report.SourceImageSha256);
            bool declaresStoredSource = !string.IsNullOrWhiteSpace(report.SourceImageFile)
                || !string.IsNullOrWhiteSpace(report.SourceImageSha256);
            if (declaresStoredSource && !isStoredSourceVerified)
            {
                reason = OpenVisionLanguageService.T("Recipe.RunEvidence.TryCreate.TheStoredRunTimeSource");
                return false;
            }

            string originalPath = isStoredSourceVerified
                ? storedSourcePath
                : FirstExistingPath(selectedSample.SampleImagePath, selectedSample.ReportPath);
            if (string.IsNullOrWhiteSpace(originalPath))
            {
                reason = OpenVisionLanguageService.T("Recipe.RunEvidence.TryCreate.TheSelectedSampleSOriginal");
                return false;
            }

            string sourceProvenanceText = isStoredSourceVerified
                ? OpenVisionLanguageService.T("Recipe.RunEvidence.TryCreate.RunTimeSourceSnapshotSHA")
                : OpenVisionLanguageService.T("Recipe.RunEvidence.TryCreate.LEGACYWARNINGNoRunTime");

            List<OpenVisionRecipeRunEvidenceDrawing> drawings = report.Steps
                .Where(step => step != null)
                .Select(step => new
                {
                    Step = step,
                    DrawingPath = FirstExistingPath(
                        ResolveReportImagePath(reportDirectory, step.OverlayImageFile),
                        ResolveReportImagePath(reportDirectory, step.ResultImageFile))
                })
                .Where(item => !string.IsNullOrWhiteSpace(item.DrawingPath))
                .Select(item => new OpenVisionRecipeRunEvidenceDrawing(
                    item.Step,
                    FormatParameters(item.Step.Parameters),
                    FormatRunLog(item.Step),
                    item.DrawingPath))
                .ToList();
            if (drawings.Count == 0)
            {
                reason = OpenVisionLanguageService.T("Recipe.RunEvidence.TryCreate.TheStoredRunReportHas2");
                return false;
            }

            OpenVisionRecipeRunEvidenceDrawing defaultDrawing = ResolveDefaultDrawing(drawings, selectedSample.FailedStep);
            string expectedText = selectedSample.HasExpectedOutcome
                ? (selectedSample.ExpectedSuccess ? "OK" : "NG")
                : "-";
            string actualStatus = selectedSample.Success ? "OK" : "NG";
            string judgmentText = selectedSample.HasExpectedOutcome
                ? OpenVisionRecipeBatchSampleResultOption.FormatJudgmentText(selectedSample.ExpectedSuccess, selectedSample.Success)
                : actualStatus;
            evidence = new OpenVisionRecipeRunEvidence(
                selectedSample.SampleName,
                originalPath,
                expectedText,
                actualStatus,
                judgmentText,
                selectedSample.Success,
                isStoredSourceVerified,
                sourceProvenanceText,
                string.IsNullOrWhiteSpace(report.RecipeName) ? fallbackRecipeName : report.RecipeName,
                string.IsNullOrWhiteSpace(report.PipelineName) ? fallbackPipelineName : report.PipelineName,
                report.StartedAt,
                Path.GetFileName(reportDirectory),
                drawings.AsReadOnly(),
                defaultDrawing);
            return true;
        }

        private static string FormatParameters(IEnumerable<VisionPipelineParameter> parameters)
        {
            string text = string.Join(
                Environment.NewLine,
                (parameters ?? Enumerable.Empty<VisionPipelineParameter>())
                    .Where(parameter => parameter != null && !string.IsNullOrWhiteSpace(parameter.Key))
                    .Select(parameter => parameter.Key.Trim() + " = " + (parameter.Value ?? string.Empty)));
            return string.IsNullOrWhiteSpace(text) ? "-" : text;
        }

        private static string FormatRunLog(VisionPipelineStepRunReport step)
        {
            return string.Join(
                Environment.NewLine,
                new[] { step?.Message, step?.ErrorName, step?.DiagnosticHint, step?.SuggestedFix }
                    .Where(value => !string.IsNullOrWhiteSpace(value))
                    .Select(value => value.Trim()));
        }

        private static OpenVisionRecipeRunEvidenceDrawing ResolveDefaultDrawing(
            IReadOnlyList<OpenVisionRecipeRunEvidenceDrawing> drawings,
            string failedStep)
        {
            if (!string.IsNullOrWhiteSpace(failedStep))
            {
                string indexToken = failedStep.TrimStart()
                    .Split(new[] { ' ', '\t', ':', '|' }, StringSplitOptions.RemoveEmptyEntries)
                    .FirstOrDefault();
                if (int.TryParse(indexToken, NumberStyles.Integer, CultureInfo.InvariantCulture, out int failedIndex))
                {
                    OpenVisionRecipeRunEvidenceDrawing indexed = drawings.FirstOrDefault(drawing => drawing.Index == failedIndex);
                    if (indexed != null)
                    {
                        return indexed;
                    }
                }
            }

            OpenVisionRecipeRunEvidenceDrawing failedStatus = drawings.FirstOrDefault(drawing =>
                    string.Equals(drawing.StepStatus, "NG", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(drawing.StepStatus, "TIMEOUT", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(drawing.StepStatus, "ERROR", StringComparison.OrdinalIgnoreCase));
            if (failedStatus != null)
            {
                return failedStatus;
            }

            if (!string.IsNullOrWhiteSpace(failedStep))
            {
                string normalizedFailedStep = failedStep.Trim();
                OpenVisionRecipeRunEvidenceDrawing exactName = drawings.FirstOrDefault(drawing =>
                    string.Equals(drawing.StepName, normalizedFailedStep, StringComparison.OrdinalIgnoreCase));
                if (exactName != null)
                {
                    return exactName;
                }

                OpenVisionRecipeRunEvidenceDrawing nameMatch = drawings
                    .Where(drawing => !string.IsNullOrWhiteSpace(drawing.StepName)
                        && failedStep.IndexOf(drawing.StepName, StringComparison.OrdinalIgnoreCase) >= 0)
                    .OrderByDescending(drawing => drawing.StepName.Length)
                    .FirstOrDefault();
                if (nameMatch != null)
                {
                    return nameMatch;
                }
            }

            return drawings.LastOrDefault();
        }

        private static string ResolveReportImagePath(string reportDirectory, string imageFile)
        {
            if (string.IsNullOrWhiteSpace(imageFile))
            {
                return string.Empty;
            }

            try
            {
                string path;
                if (Path.IsPathRooted(imageFile))
                {
                    // Absolute legacy evidence paths remain readable for compatibility;
                    // newly written run artifacts are relative and contained.
                    path = Path.GetFullPath(imageFile);
                }
                else
                {
                    if (string.IsNullOrWhiteSpace(reportDirectory))
                    {
                        return string.Empty;
                    }

                    path = RecipeWorkspaceService.GetContainedStoragePath(
                        reportDirectory,
                        imageFile,
                        "Run evidence image path");
                }

                return File.Exists(path) ? path : string.Empty;
            }
            catch (Exception exception) when (
                exception is ArgumentException
                || exception is IOException
                || exception is NotSupportedException)
            {
                return string.Empty;
            }
        }

        private static string FirstExistingPath(params string[] paths)
        {
            return paths?.FirstOrDefault(path => !string.IsNullOrWhiteSpace(path) && File.Exists(path)) ?? string.Empty;
        }
    }
}
