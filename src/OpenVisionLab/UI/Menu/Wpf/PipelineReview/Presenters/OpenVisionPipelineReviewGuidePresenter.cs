using OpenVisionLab.Vision2D.Pipeline;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace OpenVisionLab
{
    public sealed class OpenVisionPipelineReviewGuideState
    {
        public OpenVisionPipelineReviewGuideState(
            string stageText,
            string currentStepText,
            string nextActionText,
            string resultDecisionText,
            string detailText = null,
            string pairReviewText = null,
            string checklistText = null,
            string parameterFocusText = null,
            string triageFailureText = null,
            string triageAdjustmentText = null,
            string triageRerunText = null)
        {
            StageText = stageText ?? string.Empty;
            CurrentStepText = currentStepText ?? string.Empty;
            NextActionText = nextActionText ?? string.Empty;
            ResultDecisionText = resultDecisionText ?? string.Empty;
            DetailText = detailText ?? string.Empty;
            PairReviewText = pairReviewText ?? string.Empty;
            ChecklistText = checklistText ?? string.Empty;
            ParameterFocusText = parameterFocusText ?? string.Empty;
            TriageFailureText = triageFailureText ?? string.Empty;
            TriageAdjustmentText = triageAdjustmentText ?? string.Empty;
            TriageRerunText = triageRerunText ?? string.Empty;
        }

        public string StageText { get; }

        public string CurrentStepText { get; }

        public string NextActionText { get; }

        public string ResultDecisionText { get; }

        public string DetailText { get; }

        public string PairReviewText { get; }

        public string ChecklistText { get; }

        public string ParameterFocusText { get; }

        public string TriageFailureText { get; }

        public string TriageAdjustmentText { get; }

        public string TriageRerunText { get; }
    }

    internal static class OpenVisionPipelineReviewGuidePresenter
    {
        public static OpenVisionPipelineReviewGuideState CreateEmpty(string pipelineName)
        {
            string name = SafeText(pipelineName, OpenVisionLanguageService.T("Pipeline.Title"));
            return new OpenVisionPipelineReviewGuideState(
                OpenVisionLanguageService.T("PipelineReview.Guide.EmptyStage"),
                string.Format(CultureInfo.CurrentCulture, OpenVisionLanguageService.T("PipelineReview.Guide.EmptyCurrentFormat"), name),
                OpenVisionLanguageService.T("PipelineReview.Guide.EmptyNext"),
                OpenVisionLanguageService.T("PipelineReview.Guide.EmptyDecision"),
                OpenVisionLanguageService.T("PipelineReview.Guide.EmptyDetail"),
                string.Empty,
                ResolveChecklistText());
        }

        public static OpenVisionPipelineReviewGuideState CreateRunning(
            int displayIndex,
            int stepCount,
            VisionPipelineStep step)
        {
            return new OpenVisionPipelineReviewGuideState(
                FormatStage(displayIndex, stepCount),
                FormatCurrentStep(displayIndex, step),
                OpenVisionLanguageService.T("PipelineReview.Guide.RunningNext"),
                OpenVisionLanguageService.T("PipelineReview.Guide.RunningDecision"),
                OpenVisionLanguageService.T("PipelineReview.Guide.RunningDetail"),
                string.Empty,
                ResolveChecklistText());
        }

        public static OpenVisionPipelineReviewGuideState CreateSelected(
            int displayIndex,
            int stepCount,
            VisionPipelineStep step,
            string statusText,
            bool hasInputImage,
            bool hasOutputImage,
            VisionPipelineStepResultSummary summary,
            VisionPipelineValidationResult validationResult,
            string expectedInputLayer = null,
            bool isBranch = false,
            bool inputWillBeProduced = false,
            OpenVisionWorkspaceSamplePairDecisionGuide samplePairGuide = null)
        {
            return new OpenVisionPipelineReviewGuideState(
                FormatStage(displayIndex, stepCount),
                FormatCurrentStep(displayIndex, step),
                ResolveNextActionText(displayIndex, stepCount, step, hasInputImage, hasOutputImage, summary, validationResult, inputWillBeProduced),
                ResolveResultDecisionText(statusText, summary, validationResult),
                ResolveDetailText(displayIndex, stepCount, step, hasInputImage, hasOutputImage, summary, validationResult, expectedInputLayer, isBranch, inputWillBeProduced),
                ResolvePairReviewText(samplePairGuide),
                ResolveChecklistText(samplePairGuide),
                ResolveParameterFocusText(step, summary),
                ResolveTriageFailureText(step, summary, validationResult),
                ResolveTriageAdjustmentText(step, summary, validationResult),
                ResolveTriageRerunText(step, summary, validationResult, samplePairGuide));
        }

        public static OpenVisionPipelineReviewGuideState CreateValidationError(
            int displayIndex,
            int stepCount,
            VisionPipelineStep step)
        {
            return new OpenVisionPipelineReviewGuideState(
                FormatStage(displayIndex, stepCount),
                FormatCurrentStep(displayIndex, step),
                OpenVisionLanguageService.T("PipelineReview.Guide.ValidationNext"),
                OpenVisionLanguageService.T("PipelineReview.Guide.ValidationDecision"),
                OpenVisionLanguageService.T("PipelineReview.Guide.ValidationDetail"),
                string.Empty,
                ResolveChecklistText());
        }

        private static string ResolveChecklistText(OpenVisionWorkspaceSamplePairDecisionGuide samplePairGuide = null)
        {
            if (samplePairGuide?.HasGuide == true)
            {
                string checklistText = SafeText(samplePairGuide.ChecklistText, string.Empty);
                if (!string.IsNullOrWhiteSpace(checklistText))
                {
                    return checklistText;
                }

                string nextActionText = SafeText(samplePairGuide.NextActionText, string.Empty);
                if (!string.IsNullOrWhiteSpace(nextActionText))
                {
                    return nextActionText;
                }

                string metricText = SafeText(samplePairGuide.MetricText, string.Empty);
                if (!string.IsNullOrWhiteSpace(metricText))
                {
                    return metricText;
                }
            }

            return OpenVisionLanguageService.T("PipelineReview.Guide.ChecklistText");
        }

        private static string ResolvePairReviewText(OpenVisionWorkspaceSamplePairDecisionGuide samplePairGuide)
        {
            return samplePairGuide?.HasGuide == true
                ? SafeText(samplePairGuide.PairReviewText, string.Empty)
                : string.Empty;
        }

        private static string FormatStage(int displayIndex, int stepCount)
        {
            int normalizedIndex = Math.Max(0, displayIndex);
            int normalizedCount = Math.Max(0, stepCount);
            return normalizedCount <= 0
                ? OpenVisionLanguageService.T("PipelineReview.Guide.EmptyStage")
                : string.Format(CultureInfo.CurrentCulture, OpenVisionLanguageService.T("PipelineReview.Guide.StageFormat"), normalizedIndex, normalizedCount);
        }

        private static string FormatCurrentStep(int displayIndex, VisionPipelineStep step)
        {
            if (step == null)
            {
                return "-";
            }

            string name = SafeText(step.Name, SafeText(step.ToolType, "Tool"));
            string ordinal = Math.Max(0, displayIndex).ToString("00", CultureInfo.CurrentCulture);
            if (name.StartsWith(ordinal + " ", StringComparison.OrdinalIgnoreCase))
            {
                name = name.Substring(ordinal.Length).TrimStart();
            }

            string route = string.Format(CultureInfo.CurrentCulture, OpenVisionLanguageService.T("PipelineReview.Guide.RouteFormat"), SafeText(step.InputLayer, "-"), SafeText(step.OutputLayer, "-"));
            return string.Format(CultureInfo.CurrentCulture, "{0:00} {1} / {2}", Math.Max(0, displayIndex), name, route);
        }

        private static string ResolveNextActionText(
            int displayIndex,
            int stepCount,
            VisionPipelineStep step,
            bool hasInputImage,
            bool hasOutputImage,
            VisionPipelineStepResultSummary summary,
            VisionPipelineValidationResult validationResult,
            bool inputWillBeProduced)
        {
            if (validationResult?.Errors.Count > 0)
            {
                return OpenVisionLanguageService.T("PipelineReview.Guide.ValidationNext");
            }

            if (step?.Enabled == false)
            {
                return OpenVisionLanguageService.T("PipelineReview.Guide.DisabledNext");
            }

            if (!hasInputImage && !inputWillBeProduced)
            {
                return OpenVisionLanguageService.T("PipelineReview.Guide.InputMissingNext");
            }

            if (summary == null)
            {
                if (!hasInputImage && inputWillBeProduced)
                {
                    return OpenVisionLanguageService.T("PipelineReview.Guide.InputPendingNext");
                }

                return hasOutputImage
                    ? OpenVisionLanguageService.T("PipelineReview.Guide.ReadyNext")
                    : OpenVisionLanguageService.T("PipelineReview.Guide.BeforeRunNext");
            }

            if (string.Equals(
                summary.ExecutionState,
                VisionPipelineResultSummaryService.NotRunAfterFailureState,
                StringComparison.Ordinal))
            {
                return OpenVisionLanguageService.T("PipelineReview.Guide.NotRunAfterFailureNext");
            }

            if (string.Equals(
                summary.ExecutionState,
                VisionPipelineResultSummaryService.CancelledState,
                StringComparison.Ordinal))
            {
                return OpenVisionLanguageService.T("PipelineReview.Guide.CancelledNext");
            }

            if (!summary.Success || summary.IsAcceptanceNg)
            {
                return ResolveNgNextActionText(step, summary);
            }

            return displayIndex >= stepCount
                ? OpenVisionLanguageService.T("PipelineReview.Guide.OkFinalNext")
                : OpenVisionLanguageService.T("PipelineReview.Guide.OkNext");
        }

        private static string ResolveResultDecisionText(
            string statusText,
            VisionPipelineStepResultSummary summary,
            VisionPipelineValidationResult validationResult)
        {
            if (validationResult?.Errors.Count > 0)
            {
                return OpenVisionLanguageService.T("PipelineReview.Guide.ValidationDecision");
            }

            if (summary == null)
            {
                return OpenVisionLanguageService.T("PipelineReview.Guide.NoRunDecision");
            }

            if (string.Equals(
                summary.ExecutionState,
                VisionPipelineResultSummaryService.NotRunAfterFailureState,
                StringComparison.Ordinal))
            {
                return OpenVisionLanguageService.T("PipelineReview.Guide.NotRunAfterFailureDecision");
            }

            if (string.Equals(
                summary.ExecutionState,
                VisionPipelineResultSummaryService.CancelledState,
                StringComparison.Ordinal))
            {
                return OpenVisionLanguageService.T("PipelineReview.Guide.CancelledDecision");
            }

            string status = SafeText(statusText, summary.Success ? "OK" : "NG");
            if (summary.Success && !summary.IsAcceptanceNg)
            {
                return string.Format(CultureInfo.CurrentCulture, OpenVisionLanguageService.T("PipelineReview.Guide.OkDecisionFormat"), status);
            }

            return string.Format(CultureInfo.CurrentCulture, OpenVisionLanguageService.T("PipelineReview.Guide.NgDecisionFormat"), status);
        }

        private static string ResolveDetailText(
            int displayIndex,
            int stepCount,
            VisionPipelineStep step,
            bool hasInputImage,
            bool hasOutputImage,
            VisionPipelineStepResultSummary summary,
            VisionPipelineValidationResult validationResult,
            string expectedInputLayer,
            bool isBranch,
            bool inputWillBeProduced)
        {
            List<string> parts = new List<string>();
            if (validationResult?.Errors.Count > 0)
            {
                return OpenVisionLanguageService.T("PipelineReview.Guide.ValidationDetail");
            }

            if (step?.Enabled == false)
            {
                return OpenVisionLanguageService.T("PipelineReview.Guide.DisabledDetail");
            }

            if (isBranch)
            {
                parts.Add(string.Format(CultureInfo.CurrentCulture, OpenVisionLanguageService.T("PipelineReview.Guide.BranchDetailFormat"), SafeText(step?.InputLayer, "-"), SafeText(expectedInputLayer, "-")));
            }

            if (!hasInputImage && !inputWillBeProduced)
            {
                parts.Add(OpenVisionLanguageService.T("PipelineReview.Guide.InputMissingDetail"));
                return string.Join(" / ", parts);
            }

            if (!hasInputImage && inputWillBeProduced)
            {
                parts.Add(OpenVisionLanguageService.T("PipelineReview.Guide.InputPendingDetail"));
            }

            if (summary == null)
            {
                parts.Add(hasOutputImage
                    ? OpenVisionLanguageService.T("PipelineReview.Guide.ReadyDetail")
                    : OpenVisionLanguageService.T("PipelineReview.Guide.BeforeRunDetail"));
                return string.Join(" / ", parts);
            }

            if (string.Equals(
                summary.ExecutionState,
                VisionPipelineResultSummaryService.NotRunAfterFailureState,
                StringComparison.Ordinal))
            {
                parts.Add(OpenVisionLanguageService.T("PipelineReview.Guide.NotRunAfterFailureDetail"));
                return string.Join(" / ", parts);
            }

            if (string.Equals(
                summary.ExecutionState,
                VisionPipelineResultSummaryService.CancelledState,
                StringComparison.Ordinal))
            {
                parts.Add(OpenVisionLanguageService.T("PipelineReview.Guide.CancelledDetail"));
                return string.Join(" / ", parts);
            }

            if (!summary.Success || summary.IsAcceptanceNg)
            {
                string reason = ResolveNgReasonText(step, summary);
                parts.Add(string.Format(CultureInfo.CurrentCulture, OpenVisionLanguageService.T("PipelineReview.Guide.FailedDetailFormat"), Truncate(reason, 120)));
                string fix = ResolveNgFixText(step, summary);
                if (!string.IsNullOrWhiteSpace(fix)
                    && !string.Equals(reason, fix, StringComparison.Ordinal))
                {
                    parts.Add(OpenVisionLanguageService.T("PipelineReview.Guide.FixDetailPrefix") + ": " + Truncate(fix, 160));
                }

                string location = ResolveNgParameterLocationText(step);
                if (!string.IsNullOrWhiteSpace(location))
                {
                    parts.Add(OpenVisionLanguageService.T("PipelineReview.Guide.ParameterLocationPrefix") + ": " + Truncate(location, 140));
                }

                return string.Join(" / ", parts);
            }

            if (displayIndex < stepCount)
            {
                parts.Add(string.Format(CultureInfo.CurrentCulture, OpenVisionLanguageService.T("PipelineReview.Guide.OkContinueDetailFormat"), displayIndex + 1, stepCount));
            }
            else
            {
                parts.Add(OpenVisionLanguageService.T("PipelineReview.Guide.OkFinalDetail"));
            }

            return string.Join(" / ", parts);
        }

        private static string ResolveNgReasonText(VisionPipelineStep step, VisionPipelineStepResultSummary summary)
        {
            string acceptanceMetricReason = FormatAcceptanceMetricNgReason(step, summary);
            if (!string.IsNullOrWhiteSpace(acceptanceMetricReason))
            {
                return acceptanceMetricReason;
            }

            return FirstText(
                summary?.SuggestedFix,
                summary?.DiagnosticHint,
                summary?.AcceptanceMessage,
                summary?.Message,
                OpenVisionLanguageService.T("PipelineReview.Guide.NgDetail"));
        }

        private static string ResolveNgFixText(VisionPipelineStep step, VisionPipelineStepResultSummary summary)
        {
            string toolType = SafeText(step?.ToolType, SafeText(step?.Name, string.Empty));
            if (toolType.IndexOf("Threshold", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return OpenVisionLanguageService.T("PipelineReview.Guide.ThresholdFix");
            }

            if (toolType.IndexOf("Blob", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return OpenVisionLanguageService.T("PipelineReview.Guide.BlobFix");
            }

            if (toolType.IndexOf("Contour", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return OpenVisionLanguageService.T("PipelineReview.Guide.ContourFix");
            }

            if (toolType.IndexOf("Line", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return OpenVisionLanguageService.T("PipelineReview.Guide.LineFix");
            }

            if (toolType.IndexOf("Mean", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return OpenVisionLanguageService.T("PipelineReview.Guide.MeanFix");
            }

            if (toolType.IndexOf("Matching", StringComparison.OrdinalIgnoreCase) >= 0
                || toolType.IndexOf("Feature", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return OpenVisionLanguageService.T("PipelineReview.Guide.MatchingFix");
            }

            return OpenVisionLanguageService.T("PipelineReview.Guide.GenericFix");
        }

        private static string ResolveNgNextActionText(VisionPipelineStep step, VisionPipelineStepResultSummary summary)
        {
            string baseText = OpenVisionLanguageService.T("PipelineReview.Guide.NgNext");
            string focusText = ResolveNgNextActionFocusText(step, summary);
            return string.IsNullOrWhiteSpace(focusText)
                ? baseText
                : string.Format(CultureInfo.CurrentCulture, "{0} / {1}", focusText, baseText);
        }

        private static string ResolveNgNextActionFocusText(VisionPipelineStep step, VisionPipelineStepResultSummary summary)
        {
            if (summary?.IsAcceptanceNg == true && !string.IsNullOrWhiteSpace(step?.AcceptanceMetricName))
            {
                return string.Format(
                    CultureInfo.CurrentCulture,
                    OpenVisionLanguageService.T("PipelineReview.Guide.ResolveNgNextActionFocusText.CheckLimit"),
                    ResolveMetricDisplayName(step.AcceptanceMetricName));
            }

            string toolType = SafeText(step?.ToolType, SafeText(step?.Name, string.Empty));
            if (toolType.IndexOf("Threshold", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return OpenVisionLanguageService.T("PipelineReview.Guide.ResolveNgNextActionFocusText.CheckThresholdROI");
            }

            if (toolType.IndexOf("Blob", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return OpenVisionLanguageService.T("PipelineReview.Guide.ResolveNgNextActionFocusText.CheckBlobPolarityAreaROI");
            }

            if (toolType.IndexOf("Contour", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return OpenVisionLanguageService.T("PipelineReview.Guide.ResolveNgNextActionFocusText.CheckContourPolarityAreaROI");
            }

            if (toolType.IndexOf("Line", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return OpenVisionLanguageService.T("PipelineReview.Guide.ResolveNgNextActionFocusText.CheckLineROIPolarityDirection");
            }

            if (toolType.IndexOf("Mean", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return OpenVisionLanguageService.T("PipelineReview.Guide.ResolveNgNextActionFocusText.CheckMeanROIBrightnessLimit");
            }

            if (toolType.IndexOf("Matching", StringComparison.OrdinalIgnoreCase) >= 0
                || toolType.IndexOf("Feature", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return OpenVisionLanguageService.T("PipelineReview.Guide.ResolveNgNextActionFocusText.CheckTemplateScoreSearchRange");
            }

            return string.Empty;
        }

        private static string ResolveParameterFocusText(VisionPipelineStep step, VisionPipelineStepResultSummary summary)
        {
            if (step == null || summary == null || (summary.Success && !summary.IsAcceptanceNg))
            {
                return string.Empty;
            }

            string location = ResolveNgParameterLocationText(step);
            return string.IsNullOrWhiteSpace(location)
                ? string.Empty
                : OpenVisionLanguageService.T("PipelineReview.Guide.ParameterLocationPrefix") + ": " + Truncate(location, 140);
        }

        private static string ResolveTriageFailureText(
            VisionPipelineStep step,
            VisionPipelineStepResultSummary summary,
            VisionPipelineValidationResult validationResult)
        {
            if (!ShouldShowOperatorTriage(step, summary, validationResult))
            {
                return string.Empty;
            }

            return string.Format(CultureInfo.CurrentCulture, OpenVisionLanguageService.T("PipelineReview.Guide.FailedDetailFormat"), Truncate(ResolveNgReasonText(step, summary), 120));
        }

        private static string ResolveTriageAdjustmentText(
            VisionPipelineStep step,
            VisionPipelineStepResultSummary summary,
            VisionPipelineValidationResult validationResult)
        {
            if (!ShouldShowOperatorTriage(step, summary, validationResult))
            {
                return string.Empty;
            }

            string fix = ResolveNgFixText(step, summary);
            return string.IsNullOrWhiteSpace(fix)
                ? ResolveParameterFocusText(step, summary)
                : OpenVisionLanguageService.T("PipelineReview.Guide.FixDetailPrefix") + ": " + Truncate(fix, 150);
        }

        private static string ResolveTriageRerunText(
            VisionPipelineStep step,
            VisionPipelineStepResultSummary summary,
            VisionPipelineValidationResult validationResult,
            OpenVisionWorkspaceSamplePairDecisionGuide samplePairGuide)
        {
            if (!ShouldShowOperatorTriage(step, summary, validationResult))
            {
                return string.Empty;
            }

            return samplePairGuide?.HasGuide == true
                ? OpenVisionLanguageService.T("PipelineReview.Guide.TriageRerunPair")
                : OpenVisionLanguageService.T("PipelineReview.Guide.NgNext");
        }

        private static bool ShouldShowOperatorTriage(
            VisionPipelineStep step,
            VisionPipelineStepResultSummary summary,
            VisionPipelineValidationResult validationResult)
        {
            return (validationResult?.Errors.Count ?? 0) <= 0
                && step?.Enabled != false
                && summary != null
                && (!summary.Success || summary.IsAcceptanceNg);
        }

        private static string ResolveNgParameterLocationText(VisionPipelineStep step)
        {
            string toolType = SafeText(step?.ToolType, SafeText(step?.Name, string.Empty));
            if (toolType.IndexOf("Threshold", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return OpenVisionLanguageService.T("PipelineReview.Guide.ThresholdParameterLocation");
            }

            if (toolType.IndexOf("Blob", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return OpenVisionLanguageService.T("PipelineReview.Guide.BlobParameterLocation");
            }

            if (toolType.IndexOf("Contour", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return OpenVisionLanguageService.T("PipelineReview.Guide.ContourParameterLocation");
            }

            if (toolType.IndexOf("Line", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return OpenVisionLanguageService.T("PipelineReview.Guide.LineParameterLocation");
            }

            if (toolType.IndexOf("Mean", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return OpenVisionLanguageService.T("PipelineReview.Guide.MeanParameterLocation");
            }

            if (toolType.IndexOf("Matching", StringComparison.OrdinalIgnoreCase) >= 0
                || toolType.IndexOf("Feature", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return OpenVisionLanguageService.T("PipelineReview.Guide.MatchingParameterLocation");
            }

            return OpenVisionLanguageService.T("PipelineReview.Guide.GenericParameterLocation");
        }

        internal static string FormatAcceptanceMetricNgReason(VisionPipelineStep step, VisionPipelineStepResultSummary summary)
        {
            if (step == null
                || summary?.IsAcceptanceNg != true
                || summary.Metrics == null
                || string.IsNullOrWhiteSpace(step.AcceptanceMetricName)
                || !summary.Metrics.TryGetValue(step.AcceptanceMetricName, out double value))
            {
                return string.Empty;
            }

            string target = FormatAcceptanceTargetText(step);
            if (string.IsNullOrWhiteSpace(target))
            {
                return string.Empty;
            }

            string baseText = string.Format(CultureInfo.CurrentCulture, OpenVisionLanguageService.T("PipelineReview.Guide.AcceptanceMetricNgDetailFormat"), ResolveMetricDisplayName(step.AcceptanceMetricName), FormatMetricValue(value), target);

            string gapText = FormatAcceptanceMetricGapText(step, value);
            return string.IsNullOrWhiteSpace(gapText)
                ? baseText
                : baseText.TrimEnd('.') + " / " + gapText + ".";
        }

        private static string FormatAcceptanceTargetText(VisionPipelineStep step)
        {
            if (step == null)
            {
                return string.Empty;
            }

            bool hasMinimum = step.UseAcceptanceMetricMinimum;
            bool hasMaximum = step.UseAcceptanceMetricMaximum;
            if (hasMinimum && hasMaximum)
            {
                if (Math.Abs(step.AcceptanceMetricMinimum - step.AcceptanceMetricMaximum) < 0.000001)
                {
                    return "= " + FormatMetricValue(step.AcceptanceMetricMinimum);
                }

                return FormatMetricValue(step.AcceptanceMetricMinimum) + " - " + FormatMetricValue(step.AcceptanceMetricMaximum);
            }

            if (hasMinimum)
            {
                return ">= " + FormatMetricValue(step.AcceptanceMetricMinimum);
            }

            return hasMaximum
                ? "<= " + FormatMetricValue(step.AcceptanceMetricMaximum)
                : string.Empty;
        }

        private static string FormatAcceptanceMetricGapText(VisionPipelineStep step, double value)
        {
            if (step == null)
            {
                return string.Empty;
            }

            if (step.UseAcceptanceMetricMinimum && value < step.AcceptanceMetricMinimum)
            {
                return string.Format(
                    CultureInfo.CurrentCulture,
                    OpenVisionLanguageService.T("PipelineReview.Guide.FormatAcceptanceMetricGapText.BelowTargetBy"),
                    FormatMetricValue(step.AcceptanceMetricMinimum - value));
            }

            if (step.UseAcceptanceMetricMaximum && value > step.AcceptanceMetricMaximum)
            {
                return string.Format(
                    CultureInfo.CurrentCulture,
                    OpenVisionLanguageService.T("PipelineReview.Guide.FormatAcceptanceMetricGapText.AboveTargetBy"),
                    FormatMetricValue(value - step.AcceptanceMetricMaximum));
            }

            return string.Empty;
        }

        private static string ResolveMetricDisplayName(string metricName)
        {
            string name = SafeText(metricName, string.Empty);
            return string.IsNullOrWhiteSpace(name)
                ? "-"
                : T("PipelineReview.Metric." + name, VisionPipelineKnownMetrics.GetDisplayName(name));
        }

        private static string FormatMetricValue(double value)
        {
            return value.ToString("0.###", CultureInfo.CurrentCulture);
        }

        private static string FirstText(params string[] values)
        {
            foreach (string value in values)
            {
                if (!string.IsNullOrWhiteSpace(value))
                {
                    return value.Trim();
                }
            }

            return string.Empty;
        }

        private static string Truncate(string value, int maxLength)
        {
            string text = SafeText(value, string.Empty);
            return text.Length <= maxLength ? text : text.Substring(0, Math.Max(0, maxLength - 3)) + "...";
        }

        private static string SafeText(string value, string fallback)
        {
            return string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();
        }

        private static string T(string key, string fallbackText)
        {
            string value = OpenVisionLanguageService.T(key);
            return string.IsNullOrWhiteSpace(value) || string.Equals(value, key, StringComparison.Ordinal)
                ? fallbackText ?? string.Empty
                : value;
        }
    }
}
