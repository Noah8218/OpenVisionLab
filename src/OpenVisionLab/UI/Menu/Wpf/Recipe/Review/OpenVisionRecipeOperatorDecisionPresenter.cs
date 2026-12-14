using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace OpenVisionLab
{
    internal sealed class OpenVisionRecipeOperatorDecisionRequest
    {
        internal OpenVisionRecipeOperatorDecisionRequest(
            OpenVisionRecipeManagerSummary summary,
            OpenVisionRecipeSampleRunSummary sample,
            OpenVisionRecipePairRunSummary pair,
            OpenVisionRecipeCatalogBenchmarkSummary catalog,
            IReadOnlyList<OpenVisionRecipeBatchRunComparisonRow> comparisonRows,
            string comparisonSummaryText,
            OpenVisionRecipeSampleMatrixRow selectedMatrix,
            OpenVisionRecipePairSampleRunSummary selectedRole,
            OpenVisionRecipeBatchSampleResultOption selectedBatchSample,
            OpenVisionRecipeBatchRunComparisonRow selectedBatchComparison,
            string selectedSampleExpectedText,
            OpenVisionRecipePipelineStepPreview evidenceStep,
            OpenVisionRecipePipelineStepPreview handoffStep)
        {
            Summary = summary;
            Sample = sample;
            Pair = pair;
            Catalog = catalog;
            ComparisonRows = comparisonRows;
            ComparisonSummaryText = comparisonSummaryText ?? string.Empty;
            SelectedMatrix = selectedMatrix;
            SelectedRole = selectedRole;
            SelectedBatchSample = selectedBatchSample;
            SelectedBatchComparison = selectedBatchComparison;
            SelectedSampleExpectedText = selectedSampleExpectedText ?? string.Empty;
            EvidenceStep = evidenceStep;
            HandoffStep = handoffStep;
        }

        internal OpenVisionRecipeManagerSummary Summary { get; }

        internal OpenVisionRecipeSampleRunSummary Sample { get; }

        internal OpenVisionRecipePairRunSummary Pair { get; }

        internal OpenVisionRecipeCatalogBenchmarkSummary Catalog { get; }

        internal IReadOnlyList<OpenVisionRecipeBatchRunComparisonRow> ComparisonRows { get; }

        internal string ComparisonSummaryText { get; }

        internal OpenVisionRecipeSampleMatrixRow SelectedMatrix { get; }

        internal OpenVisionRecipePairSampleRunSummary SelectedRole { get; }

        internal OpenVisionRecipeBatchSampleResultOption SelectedBatchSample { get; }

        internal OpenVisionRecipeBatchRunComparisonRow SelectedBatchComparison { get; }

        internal string SelectedSampleExpectedText { get; }

        internal OpenVisionRecipePipelineStepPreview EvidenceStep { get; }

        internal OpenVisionRecipePipelineStepPreview HandoffStep { get; }
    }

    internal sealed class OpenVisionRecipeOperatorDecisionPresentation
    {
        internal OpenVisionRecipeOperatorDecisionPresentation(
            string xmlCardText,
            string sampleCardText,
            string pairCardText,
            string summaryStatusText,
            string nextActionText,
            string evidenceText,
            IReadOnlyList<OpenVisionRecipeOperatorValidationRow> validationRows,
            IReadOnlyList<OpenVisionRecipeOperatorResultChannelRow> resultChannels,
            string handoffReportText)
        {
            XmlCardText = xmlCardText ?? string.Empty;
            SampleCardText = sampleCardText ?? string.Empty;
            PairCardText = pairCardText ?? string.Empty;
            SummaryStatusText = summaryStatusText ?? string.Empty;
            NextActionText = nextActionText ?? string.Empty;
            EvidenceText = evidenceText ?? string.Empty;
            ValidationRows = validationRows ?? Array.Empty<OpenVisionRecipeOperatorValidationRow>();
            ResultChannels = resultChannels ?? Array.Empty<OpenVisionRecipeOperatorResultChannelRow>();
            HandoffReportText = handoffReportText ?? string.Empty;
        }

        internal string XmlCardText { get; }

        internal string SampleCardText { get; }

        internal string PairCardText { get; }

        internal string SummaryStatusText { get; }

        internal string NextActionText { get; }

        internal string EvidenceText { get; }

        internal IReadOnlyList<OpenVisionRecipeOperatorValidationRow> ValidationRows { get; }

        internal IReadOnlyList<OpenVisionRecipeOperatorResultChannelRow> ResultChannels { get; }

        internal string HandoffReportText { get; }
    }

    // Derives operator-facing decision-board and handoff text without owning Host selection or commands.
    internal static class OpenVisionRecipeOperatorDecisionPresenter
    {
        internal static string ResolveEvidenceFailedStepName(
            OpenVisionRecipePairSampleRunSummary selectedRole,
            OpenVisionRecipeSampleMatrixRow selectedMatrix,
            OpenVisionRecipeBatchSampleResultOption selectedBatchSample,
            OpenVisionRecipeBatchRunComparisonRow selectedBatchComparison)
        {
            return FirstNonEmpty(
                selectedRole?.FailedStepText,
                selectedMatrix?.FailedStep,
                selectedBatchSample?.FailedStep,
                selectedBatchComparison?.FailedStep);
        }

        internal static OpenVisionRecipeOperatorDecisionPresentation Build(OpenVisionRecipeOperatorDecisionRequest request)
        {
            OpenVisionRecipeManagerSummary summary = request?.Summary ?? OpenVisionRecipeManagerSummary.Empty;
            OpenVisionRecipeSampleRunSummary sample = request?.Sample ?? OpenVisionRecipeSampleRunSummary.Empty;
            OpenVisionRecipePairRunSummary pair = request?.Pair ?? OpenVisionRecipePairRunSummary.Empty;
            OpenVisionRecipeCatalogBenchmarkSummary catalog = request?.Catalog ?? OpenVisionRecipeCatalogBenchmarkSummary.Empty;
            IReadOnlyList<OpenVisionRecipeBatchRunComparisonRow> comparisonRows =
                request?.ComparisonRows ?? Array.Empty<OpenVisionRecipeBatchRunComparisonRow>();
            IReadOnlyList<OpenVisionRecipeOperatorValidationRow> validationRows = BuildValidationRows(
                summary,
                sample,
                pair,
                catalog,
                comparisonRows,
                request?.ComparisonSummaryText ?? string.Empty);
            IReadOnlyList<OpenVisionRecipeOperatorResultChannelRow> resultChannels = BuildResultChannels(
                summary,
                sample,
                pair,
                comparisonRows,
                request?.SelectedRole,
                request?.SelectedBatchComparison,
                request?.SelectedBatchSample);
            string evidenceText = BuildEvidenceText(
                request?.SelectedMatrix,
                request?.SelectedRole,
                sample,
                request?.SelectedBatchSample,
                request?.SelectedSampleExpectedText,
                request?.EvidenceStep);
            string nextActionText = (OpenVisionLanguageService.T("Recipe.OperatorDecision.Build.NextAction") + " ")
                + OpenVisionRecipeRunReviewPresenter.BuildNextAction(summary, sample, pair);

            return new OpenVisionRecipeOperatorDecisionPresentation(
                BuildXmlCardText(summary),
                BuildSampleCardText(sample),
                BuildPairCardText(pair),
                BuildSummaryStatusText(resultChannels),
                nextActionText,
                evidenceText,
                validationRows,
                resultChannels,
                BuildHandoffReportText(
                    summary,
                    sample,
                    pair,
                    evidenceText,
                    validationRows,
                    resultChannels,
                    request?.SelectedRole,
                    request?.HandoffStep));
        }

        private static string BuildXmlCardText(OpenVisionRecipeManagerSummary summary)
        {
            string state = summary.XmlValid && summary.StepCount > 0
                ? OpenVisionLanguageService.T("Workbench.StatusBar.Ready")
                : OpenVisionLanguageService.T("Recipe.OperatorDecision.BuildXmlCardText.NeedsAction");
            return OpenVisionLanguageService.T("Recipe.OperatorDecision.BuildXmlCardText.XMLSteps")
                + Environment.NewLine
                + state
                + " | "
                + summary.XmlStatusDisplay
                + " | "
                + summary.StepCount.ToString(CultureInfo.InvariantCulture)
                + " Step";
        }

        private static string BuildSampleCardText(OpenVisionRecipeSampleRunSummary sample)
        {
            string state = !sample.HasResult
                ? OpenVisionLanguageService.T("Workbench.Status.NotRun")
                : (sample.Succeeded ? "OK" : "NG");
            return OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.GuidedSetupSelectedSampleLabelText.SelectedSample")
                + Environment.NewLine
                + state
                + " | "
                + sample.CompactText;
        }

        private static string BuildPairCardText(OpenVisionRecipePairRunSummary pair)
        {
            string state = !pair.HasResult
                ? OpenVisionLanguageService.T("Workbench.Status.NotRun")
                : (pair.Succeeded ? "OK" : "NG");
            return "Good/Bad"
                + Environment.NewLine
                + state
                + " | "
                + pair.CompactText;
        }

        private static string BuildSummaryStatusText(IReadOnlyList<OpenVisionRecipeOperatorResultChannelRow> resultChannels)
        {
            OpenVisionRecipeOperatorResultChannelRow status = resultChannels.FirstOrDefault(row =>
                row.ChannelText.IndexOf("Inspection.Status", StringComparison.OrdinalIgnoreCase) >= 0);
            OpenVisionRecipeOperatorResultChannelRow failedStep = resultChannels.FirstOrDefault(row =>
                row.ChannelText.IndexOf("Inspection.FailedStep", StringComparison.OrdinalIgnoreCase) >= 0);

            return (status?.ChannelText ?? "Inspection.Status")
                + ": "
                + (status?.ValueText ?? "WAIT")
                + " ("
                + (status?.SourceText ?? "-")
                + ") | "
                + (failedStep?.ChannelText ?? "Inspection.FailedStep")
                + ": "
                + (failedStep?.ValueText ?? "-");
        }

        private static string BuildEvidenceText(
            OpenVisionRecipeSampleMatrixRow selectedMatrix,
            OpenVisionRecipePairSampleRunSummary selectedRole,
            OpenVisionRecipeSampleRunSummary sample,
            OpenVisionRecipeBatchSampleResultOption selectedBatchSample,
            string selectedSampleExpectedText,
            OpenVisionRecipePipelineStepPreview evidenceStep)
        {
            string expected = FirstNonEmpty(selectedMatrix?.ExpectedText, selectedSampleExpectedText, "-");
            string actual = FirstNonEmpty(
                selectedRole?.MetricText,
                selectedMatrix?.MetricText,
                sample.DistanceMetricText,
                sample.CompactText,
                selectedBatchSample?.DetailText,
                "-");
            string family = ResolveParameterFamily(evidenceStep?.ToolType, actual);
            string evidenceRoute = evidenceStep == null ? "-" : evidenceStep.InputLayer + " -> " + evidenceStep.OutputLayer;

            return string.Format(
                System.Globalization.CultureInfo.CurrentCulture,
                OpenVisionLanguageService.T("Recipe.Operator.MetricReviewFormat"),
                ShortEvidence(expected),
                ShortEvidence(actual),
                family,
                ShortEvidence(evidenceRoute));
        }

        private static IReadOnlyList<OpenVisionRecipeOperatorValidationRow> BuildValidationRows(
            OpenVisionRecipeManagerSummary summary,
            OpenVisionRecipeSampleRunSummary sample,
            OpenVisionRecipePairRunSummary pair,
            OpenVisionRecipeCatalogBenchmarkSummary catalog,
            IReadOnlyList<OpenVisionRecipeBatchRunComparisonRow> comparisonRows,
            string comparisonSummaryText)
        {
            List<OpenVisionRecipeOperatorValidationRow> rows = new List<OpenVisionRecipeOperatorValidationRow>
            {
                OpenVisionRecipeOperatorValidationRow.Create(
                    OpenVisionLanguageService.T("Recipe.OperatorDecision.BuildXmlCardText.XMLSteps"),
                    summary.XmlValid && summary.StepCount > 0 ? "OK" : "NG",
                    summary.XmlStatusDisplay + " / " + summary.StepCount.ToString(CultureInfo.InvariantCulture) + " Step",
                    summary.XmlValid && summary.StepCount > 0
                        ? OpenVisionLanguageService.T("Recipe.OperatorDecision.BuildValidationRows.ProceedToSampleValidation")
                        : OpenVisionLanguageService.T("Recipe.OperatorDecision.BuildValidationRows.FixTheLLMXMLValidation")),
                OpenVisionRecipeOperatorValidationRow.Create(
                    OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.GuidedSetupSelectedSampleLabelText.SelectedSample"),
                    !sample.HasResult ? "WAIT" : (sample.Succeeded ? "OK" : "NG"),
                    sample.CompactText,
                    !sample.HasResult
                        ? OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.RunSelectedSampleCheckText.RunCheck")
                        : (sample.Succeeded
                            ? OpenVisionLanguageService.T("Recipe.OperatorDecision.BuildValidationRows.ProceedToGoodBadPair")
                            : OpenVisionLanguageService.T("Recipe.OperatorDecision.BuildValidationRows.ReviewFailedStepInputOutput"))),
                OpenVisionRecipeOperatorValidationRow.Create(
                    "Good/Bad",
                    !pair.HasResult ? "WAIT" : (pair.Succeeded ? "OK" : "NG"),
                    pair.CompactText,
                    !pair.HasResult
                        ? OpenVisionLanguageService.T("Recipe.OperatorDecision.BuildValidationRows.RunPairCheck")
                        : (pair.Succeeded
                            ? OpenVisionLanguageService.T("Recipe.OperatorDecision.BuildValidationRows.ExpandToCatalogOrRun")
                            : OpenVisionLanguageService.T("Recipe.OperatorDecision.BuildValidationRows.SelectTheNGRoleAnd"))),
                OpenVisionRecipeOperatorValidationRow.Create(
                    OpenVisionLanguageService.T("AiRecipe.Catalog"),
                    !catalog.HasResult ? "WAIT" : (catalog.Succeeded ? "OK" : "NG"),
                    catalog.CompactText,
                    !catalog.HasResult
                        ? OpenVisionLanguageService.T("Recipe.OperatorDecision.BuildValidationRows.RunCatalogBenchmark")
                        : (catalog.Succeeded
                            ? OpenVisionLanguageService.T("Recipe.OperatorDecision.BuildValidationRows.ReadyToKeepResult")
                            : OpenVisionLanguageService.T("Recipe.OperatorDecision.BuildValidationRows.ReviewFailingSamplesFirst")))
            };

            int comparable = comparisonRows.Count(row => row != null && row.IsComparable);
            int regression = comparisonRows.Count(row => row != null && row.IsRegression);
            string benchmarkState = comparable == 0 ? "WAIT" : (regression == 0 ? "OK" : "NG");
            rows.Add(OpenVisionRecipeOperatorValidationRow.Create(
                OpenVisionLanguageService.T("Recipe.OperatorDecision.BuildValidationRows.RegressionDiff"),
                benchmarkState,
                comparisonSummaryText,
                comparable == 0
                    ? OpenVisionLanguageService.T("Recipe.OperatorDecision.BuildValidationRows.CreateOrSelectABaseline")
                    : (regression == 0
                        ? OpenVisionLanguageService.T("Recipe.OperatorDecision.BuildValidationRows.NoRegressionTrackRemainingStill")
                        : OpenVisionLanguageService.T("Recipe.OperatorDecision.BuildValidationRows.StartWithREGRESSIONRows"))));

            return rows;
        }

        private static IReadOnlyList<OpenVisionRecipeOperatorResultChannelRow> BuildResultChannels(
            OpenVisionRecipeManagerSummary summary,
            OpenVisionRecipeSampleRunSummary sample,
            OpenVisionRecipePairRunSummary pair,
            IReadOnlyList<OpenVisionRecipeBatchRunComparisonRow> comparisonRows,
            OpenVisionRecipePairSampleRunSummary selectedRole,
            OpenVisionRecipeBatchRunComparisonRow selectedBatchComparison,
            OpenVisionRecipeBatchSampleResultOption selectedBatchSample)
        {
            string finalStatus;
            string finalSource;
            if (!summary.XmlValid || summary.StepCount <= 0)
            {
                finalStatus = "NG";
                finalSource = "XML/Step";
            }
            else if (pair.HasResult)
            {
                finalStatus = pair.Succeeded ? "OK" : "NG";
                finalSource = "Good/Bad";
            }
            else if (sample.HasResult)
            {
                finalStatus = sample.Succeeded ? "OK" : "NG";
                finalSource = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.GuidedSetupSelectedSampleLabelText.SelectedSample");
            }
            else
            {
                finalStatus = "WAIT";
                finalSource = "XML/Step";
            }

            string failedStep = selectedRole?.FailedStepText;
            if (string.IsNullOrWhiteSpace(failedStep))
            {
                failedStep = selectedBatchComparison?.FailedStep;
            }

            if (string.IsNullOrWhiteSpace(failedStep))
            {
                failedStep = selectedBatchSample?.FailedStep;
            }

            string evidence = pair.HasResult
                ? pair.CompactText
                : (sample.HasResult ? sample.CompactText : summary.XmlStatusDisplay);
            int comparable = comparisonRows.Count(row => row != null && row.IsComparable);
            int regression = comparisonRows.Count(row => row != null && row.IsRegression);
            string benchmark = comparable <= 0
                ? "WAIT"
                : (regression == 0 ? "OK" : "NG");

            return new[]
            {
                OpenVisionRecipeOperatorResultChannelRow.Create(
                    "Inspection.Status",
                    finalStatus,
                    finalSource,
                    OpenVisionLanguageService.T("Recipe.OperatorDecision.BuildResultChannels.FinalOKNGJudgement")),
                OpenVisionRecipeOperatorResultChannelRow.Create(
                    "Inspection.FailedStep",
                    string.IsNullOrWhiteSpace(failedStep) ? "-" : failedStep,
                    string.IsNullOrWhiteSpace(failedStep) ? OpenVisionLanguageService.T("Recipe.OperatorDecision.BuildResultChannels.NoFailure") : OpenVisionLanguageService.T("Recipe.OperatorDecision.BuildResultChannels.FailureTrace"),
                    OpenVisionLanguageService.T("Recipe.OperatorDecision.BuildResultChannels.FailureTriage")),
                OpenVisionRecipeOperatorResultChannelRow.Create(
                    "Inspection.Evidence",
                    evidence,
                    finalSource,
                    OpenVisionLanguageService.T("Recipe.OperatorDecision.BuildResultChannels.ReportLLMReviewEvidence")),
                OpenVisionRecipeOperatorResultChannelRow.Create(
                    "Inspection.Benchmark",
                    benchmark,
                    OpenVisionLanguageService.T("Recipe.OperatorDecision.BuildResultChannels.RunHistory"),
                    comparable <= 0
                        ? OpenVisionLanguageService.T("Recipe.OperatorDecision.BuildResultChannels.NeedsBaselineRun")
                        : OpenVisionLanguageService.T("Recipe.OperatorDecision.BuildResultChannels.RegressionDiffResult")),
                OpenVisionRecipeOperatorResultChannelRow.Create(
                    "Inspection.NextAction",
                    OpenVisionRecipeRunReviewPresenter.BuildNextAction(summary, sample, pair),
                    OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.OperatorReviewText.OperatorReview"),
                    OpenVisionLanguageService.T("Recipe.OperatorDecision.BuildResultChannels.NextActionInstruction"))
            };
        }

        private static string BuildHandoffReportText(
            OpenVisionRecipeManagerSummary summary,
            OpenVisionRecipeSampleRunSummary sample,
            OpenVisionRecipePairRunSummary pair,
            string evidenceText,
            IReadOnlyList<OpenVisionRecipeOperatorValidationRow> validationRows,
            IReadOnlyList<OpenVisionRecipeOperatorResultChannelRow> resultChannels,
            OpenVisionRecipePairSampleRunSummary selectedRole,
            OpenVisionRecipePipelineStepPreview handoffStep)
        {
            List<string> lines = new List<string>
            {
                OpenVisionLanguageService.T("Recipe.OperatorDecision.BuildHandoffReportText.OpenVisionLabOperatorReport"),
                (OpenVisionLanguageService.T("Recipe.OperatorDecision.BuildHandoffReportText.Recipe") + " ") + (string.IsNullOrWhiteSpace(summary.RecipeName) ? "-" : summary.RecipeName),
                (OpenVisionLanguageService.T("Recipe.SampleRunSummary.FormatSampleAndPipeline.Pipeline") + " ") + (string.IsNullOrWhiteSpace(summary.PreviewPipelineName) ? "-" : summary.PreviewPipelineName),
                (OpenVisionLanguageService.T("Recipe.OperatorDecision.BuildHandoffReportText.ActivePipeline") + " ") + (string.IsNullOrWhiteSpace(summary.ActivePipelineName) ? "-" : summary.ActivePipelineName),
                (OpenVisionLanguageService.T("Recipe.OperatorDecision.BuildHandoffReportText.XMLSteps") + " ") + summary.XmlStatusDisplay + " / " + summary.StepCount.ToString(CultureInfo.InvariantCulture),
                (OpenVisionLanguageService.T("Recipe.SampleRunSummary.FormatSampleAndPipeline.Sample") + " ") + sample.CompactText,
                "Good/Bad: " + pair.CompactText,
                "Metric evidence: " + evidenceText,
                (OpenVisionLanguageService.T("Recipe.OperatorDecision.Build.NextAction") + " ")
                    + OpenVisionRecipeRunReviewPresenter.BuildNextAction(summary, sample, pair)
            };

            lines.Add(OpenVisionLanguageService.T("Recipe.OperatorDecision.BuildHandoffReportText.ValidationChecklist"));
            foreach (OpenVisionRecipeOperatorValidationRow row in validationRows)
            {
                lines.Add("- " + row.ItemText + ": " + row.StateText + " | " + row.EvidenceText + " | " + row.NextActionText);
            }

            lines.Add(OpenVisionLanguageService.T("Recipe.OperatorDecision.BuildHandoffReportText.JudgementOutputs"));
            foreach (OpenVisionRecipeOperatorResultChannelRow row in resultChannels)
            {
                lines.Add("- " + row.ChannelText + ": " + row.ValueText + " | " + row.SourceText + " | " + row.UseText);
            }

            if (selectedRole != null)
            {
                lines.Add((OpenVisionLanguageService.T("Recipe.OperatorDecision.BuildHandoffReportText.SelectedRole") + " ")
                    + selectedRole.Role
                    + " / "
                    + selectedRole.ResultText
                    + " / "
                    + selectedRole.SampleName);
            }

            if (handoffStep != null)
            {
                lines.Add((OpenVisionLanguageService.T("Recipe.OperatorDecision.BuildHandoffReportText.ReviewStep") + " ") + handoffStep.DisplayText);
                lines.Add((OpenVisionLanguageService.T("Recipe.OperatorDecision.BuildHandoffReportText.Route") + " ") + handoffStep.InputLayer + " -> " + handoffStep.OutputLayer);
            }

            if (!string.IsNullOrWhiteSpace(summary.LlmXmlValidationReport))
            {
                lines.Add((OpenVisionLanguageService.T("Recipe.OperatorDecision.BuildHandoffReportText.LLMXML") + " ") + FirstReportLine(summary.LlmXmlValidationReport));
            }

            return string.Join(Environment.NewLine, lines);
        }

        private static string FirstReportLine(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return "-";
            }

            return text
                .Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries)
                .Select(line => line.Trim())
                .FirstOrDefault(line => line.Length > 0) ?? "-";
        }

        private static string FirstNonEmpty(params string[] values)
        {
            foreach (string value in values ?? Array.Empty<string>())
            {
                if (!string.IsNullOrWhiteSpace(value) && value.Trim() != "-")
                {
                    return value.Trim();
                }
            }

            return "-";
        }

        private static string ShortEvidence(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return "-";
            }

            string text = value.Replace("\r", " ").Replace("\n", " ").Trim();
            return text.Length <= 120 ? text : text.Substring(0, 117) + "...";
        }

        private static string ResolveParameterFamily(string toolType, string metricText)
        {
            string tool = toolType ?? string.Empty;
            string metric = metricText ?? string.Empty;
            if (tool.IndexOf("Line", StringComparison.OrdinalIgnoreCase) >= 0
                || metric.IndexOf("Distance", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return OpenVisionLanguageService.T("Recipe.Operator.Settings.Distance");
            }

            if (tool.IndexOf("Blob", StringComparison.OrdinalIgnoreCase) >= 0
                || tool.IndexOf("Contour", StringComparison.OrdinalIgnoreCase) >= 0
                || metric.IndexOf("Area", StringComparison.OrdinalIgnoreCase) >= 0
                || metric.IndexOf("ResultCount", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return OpenVisionLanguageService.T("Recipe.Operator.Settings.Area");
            }

            if (tool.IndexOf("Matching", StringComparison.OrdinalIgnoreCase) >= 0
                || metric.IndexOf("Score", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return OpenVisionLanguageService.T("Recipe.Operator.Settings.Template");
            }

            if (tool.IndexOf("Mean", StringComparison.OrdinalIgnoreCase) >= 0
                || metric.IndexOf("Mean", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return OpenVisionLanguageService.T("Recipe.Operator.Settings.Mean");
            }

            return string.IsNullOrWhiteSpace(tool) || tool.Trim() == "-"
                ? OpenVisionLanguageService.T("Recipe.Operator.Settings.Selected")
                : string.Format(System.Globalization.CultureInfo.CurrentCulture, OpenVisionLanguageService.T("Recipe.Operator.ToolParameters"), tool.Trim());
        }
    }
}
