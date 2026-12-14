using OpenVisionLab.Vision2D.Pipeline;
using System;
using System.Collections.Generic;
using System.Globalization;

namespace OpenVisionLab
{
    internal enum OpenVisionPipelineReviewResultStatusKind
    {
        NotRun,
        Draining,
        AlreadyRunning,
        NoSteps,
        ValidationErrors,
        Started,
        Superseded,
        Failed,
        Completed,
        ReferenceChanged,
        RunRequired
    }

    // Owns Pipeline Review run-level result/status text without owning document or view state.
    internal sealed class OpenVisionPipelineReviewResultStatusProjectionOwner
    {
        internal OpenVisionPipelineReviewResultStatusProjection Project(
            OpenVisionPipelineReviewResultStatusKind kind,
            int stepResultCount = 0,
            string errorMessage = null)
        {
            switch (kind)
            {
                case OpenVisionPipelineReviewResultStatusKind.Draining:
                    return StateOnly("PipelineReview.Execution.Draining");
                case OpenVisionPipelineReviewResultStatusKind.AlreadyRunning:
                    return StateOnly("PipelineReview.Execution.AlreadyRunning");
                case OpenVisionPipelineReviewResultStatusKind.NoSteps:
                    return StateOnly("PipelineReview.Execution.NoSteps");
                case OpenVisionPipelineReviewResultStatusKind.ValidationErrors:
                    return Result(
                        "PipelineReview.Execution.ValidationErrors",
                        "PipelineReview.ValidationError",
                        "PipelineReview.FixValidationErrors");
                case OpenVisionPipelineReviewResultStatusKind.Started:
                    return Result(
                        "PipelineReview.Execution.Started",
                        "PipelineReview.RunningSummary",
                        "PipelineReview.RunningDetail");
                case OpenVisionPipelineReviewResultStatusKind.Superseded:
                    return StateOnly("PipelineReview.Execution.NotRun");
                case OpenVisionPipelineReviewResultStatusKind.Failed:
                    string failureMessage = errorMessage ?? string.Empty;
                    return new OpenVisionPipelineReviewResultStatusProjection(
                        string.Format(CultureInfo.CurrentCulture, OpenVisionLanguageService.T("PipelineReview.Execution.FailedFormat"), failureMessage),
                        OpenVisionLanguageService.T("PipelineReview.RunFailed"),
                        failureMessage);
                case OpenVisionPipelineReviewResultStatusKind.Completed:
                    return StateOnly(
                        "PipelineReview.Execution.CompletedFormat",
                        stepResultCount);
                case OpenVisionPipelineReviewResultStatusKind.ReferenceChanged:
                    return Result(
                        "PipelineReview.Execution.ReferenceChanged",
                        "PipelineReview.FixtureTeach.RunRequired",
                        "PipelineReview.FixtureTeach.RunRequiredDetail");
                case OpenVisionPipelineReviewResultStatusKind.RunRequired:
                    return Result(
                        "PipelineReview.Execution.NotRun",
                        "PipelineReview.RunRequired",
                        "PipelineReview.RunRequiredDetail");
                default:
                    return StateOnly("PipelineReview.Execution.NotRun");
            }
        }

        internal string ProjectProgress(
            IReadOnlyList<VisionPipelineStep> steps,
            Func<VisionPipelineStep, VisionPipelineStepResultSummary> resolveSummary,
            bool isRunning,
            bool isStopping)
        {
            if (steps == null || steps.Count == 0)
            {
                return OpenVisionLanguageService.T("PipelineReview.Progress.NoSteps");
            }

            int okCount = 0;
            int ngCount = 0;
            int skippedCount = 0;
            foreach (VisionPipelineStep step in steps)
            {
                if (step?.Enabled == false)
                {
                    skippedCount++;
                    continue;
                }

                VisionPipelineStepResultSummary summary = resolveSummary?.Invoke(step);
                if (summary == null)
                {
                    continue;
                }

                if (!summary.Executed)
                {
                    continue;
                }

                if (string.Equals(
                    summary.ExecutionState,
                    VisionPipelineResultSummaryService.CancelledState,
                    StringComparison.Ordinal))
                {
                    continue;
                }

                if (summary.Success && !summary.IsAcceptanceNg)
                {
                    okCount++;
                }
                else
                {
                    ngCount++;
                }
            }

            int reviewableCount = 0;
            foreach (VisionPipelineStep step in steps)
            {
                if (step?.Enabled != false)
                {
                    reviewableCount++;
                }
            }

            int waitCount = Math.Max(0, reviewableCount - okCount - ngCount);
            if (okCount == 0 && ngCount == 0 && waitCount == reviewableCount && !isRunning)
            {
                return OpenVisionLanguageService.T("PipelineReview.Progress.NotRun");
            }

            string progress = string.Format(CultureInfo.CurrentCulture, OpenVisionLanguageService.T("PipelineReview.Progress.CountsFormat"), okCount, ngCount, waitCount);
            if (skippedCount > 0)
            {
                progress = string.Format(
                    CultureInfo.CurrentCulture,
                    "{0} / {1}",
                    progress,
                    string.Format(CultureInfo.CurrentCulture, OpenVisionLanguageService.T("PipelineReview.Progress.OffFormat"), skippedCount));
            }

            return isStopping
                ? string.Format(
                    CultureInfo.CurrentCulture,
                    "{0} / {1}",
                    OpenVisionLanguageService.T("PipelineReview.Progress.Draining"),
                    progress)
                : isRunning
                ? string.Format(
                    CultureInfo.CurrentCulture,
                    "{0} / {1}",
                    OpenVisionLanguageService.T("PipelineReview.Progress.Running"),
                    progress)
                : progress;
        }

        internal string ProjectRunningProgressText()
        {
            return OpenVisionLanguageService.T("PipelineReview.Progress.Running");
        }

        private static OpenVisionPipelineReviewResultStatusProjection StateOnly(
            string key,
            params object[] args)
        {
            return new OpenVisionPipelineReviewResultStatusProjection(
                string.Format(CultureInfo.CurrentCulture, OpenVisionLanguageService.T(key), args),
                string.Empty,
                string.Empty);
        }

        private static OpenVisionPipelineReviewResultStatusProjection Result(
            string stateKey,
            string summaryKey,
            string detailKey)
        {
            return new OpenVisionPipelineReviewResultStatusProjection(
                OpenVisionLanguageService.T(stateKey),
                OpenVisionLanguageService.T(summaryKey),
                OpenVisionLanguageService.T(detailKey));
        }
    }

    internal sealed class OpenVisionPipelineReviewResultStatusProjection
    {
        internal OpenVisionPipelineReviewResultStatusProjection(
            string executionStateText,
            string resultSummaryText,
            string resultDetailText)
        {
            ExecutionStateText = executionStateText ?? string.Empty;
            ResultSummaryText = resultSummaryText ?? string.Empty;
            ResultDetailText = resultDetailText ?? string.Empty;
        }

        internal string ExecutionStateText { get; }

        internal string ResultSummaryText { get; }

        internal string ResultDetailText { get; }
    }
}
