using OpenVisionLab.Common;
using OpenVisionLab.Core;
using OpenVisionLab.Vision2D;
using OpenVisionLab.Vision2D.Pipeline;
using OpenVisionLab.Vision2D.Tool;
using OpenCvSharp;
using System;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.Threading;

namespace OpenVisionLab
{
    internal sealed class OpenVisionNativePreviewExecutionController
    {
        private readonly IDisplayManager displayManager;
        private readonly Func<string, Bitmap> acquireInputSnapshot;
        private readonly OpenVisionNativePreviewLayerPublisher previewLayerPublisher;

        public OpenVisionNativePreviewExecutionController(
            IDisplayManager displayManager,
            OpenVisionNativePreviewLayerPublisher previewLayerPublisher,
            Func<string, Bitmap> acquireInputSnapshot = null)
        {
            this.displayManager = displayManager ?? throw new ArgumentNullException(nameof(displayManager));
            this.previewLayerPublisher = previewLayerPublisher ?? throw new ArgumentNullException(nameof(previewLayerPublisher));
            this.acquireInputSnapshot = acquireInputSnapshot ?? (layerName => this.displayManager.GetLayerImageSnapshot(layerName));
        }

        public OpenVisionNativePreviewExecutionResult RunSingleInput(
            string inputLayer,
            string outputLayer,
            string activationLayer,
            bool normalizeSingleChannelInput,
            Func<Mat, VisionToolResult> executePreview)
        {
            if (!TryCaptureSingleInput(
                inputLayer,
                outputLayer,
                activationLayer,
                normalizeSingleChannelInput,
                out OpenVisionNativePreviewInputSnapshot snapshot,
                out OpenVisionNativePreviewExecutionResult captureFailure))
            {
                return captureFailure;
            }

            using (snapshot)
            {
                using OpenVisionNativePreviewComputation computation = ComputeSingleInput(
                    snapshot,
                    executePreview,
                    CancellationToken.None);
                return PublishComputedResult(outputLayer, activationLayer, computation, "Preview");
            }
        }

        public bool TryCaptureSingleInput(
            string inputLayer,
            string outputLayer,
            string activationLayer,
            bool normalizeSingleChannelInput,
            out OpenVisionNativePreviewInputSnapshot snapshot,
            out OpenVisionNativePreviewExecutionResult failure)
        {
            snapshot = null;
            if (LayersCollide(inputLayer, outputLayer))
            {
                failure = FailedStatus("Preview", "input and output layers must be different to preserve the source image");
                return false;
            }

            try
            {
                using Bitmap sourceBitmap = acquireInputSnapshot(inputLayer);
                if (sourceBitmap == null)
                {
                    failure = FailedStatus("Preview", "input image missing");
                    return false;
                }

                snapshot = new OpenVisionNativePreviewInputSnapshot(
                    new Bitmap(sourceBitmap),
                    outputLayer,
                    activationLayer,
                    normalizeSingleChannelInput);
                failure = null;
                return true;
            }
            catch (Exception ex)
            {
                failure = FailedStatus("Preview", ex.GetBaseException().Message);
                return false;
            }
        }

        public OpenVisionNativePreviewComputation ComputeSingleInput(
            OpenVisionNativePreviewInputSnapshot snapshot,
            Func<Mat, VisionToolResult> executePreview,
            CancellationToken cancellationToken,
            VisionPipelineStep resultStep = null)
        {
            if (snapshot == null)
            {
                return OpenVisionNativePreviewComputation.Failed("input snapshot missing");
            }

            Stopwatch stopwatch = Stopwatch.StartNew();
            VisionToolResult result = null;
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                using Mat source = BitmapImageConverter.ToMat(snapshot.SourceBitmap);
                if (snapshot.NormalizeSingleChannelInput)
                {
                    OpenCvHelper.SetImageChannel1(source);
                }

                cancellationToken.ThrowIfCancellationRequested();
                result = executePreview(source);
                stopwatch.Stop();
                cancellationToken.ThrowIfCancellationRequested();
                // 파이프라인 실행과 같은 규칙(안정 계약 "검출 결과와 판정 기준"): 대상을 찾지 못한 것(결과 0개, 에지 없음)은
                // 정상 실행이고, 툴 파라미터 게이트 미달은 툴은 실행됐지만 NG입니다.
                bool noDetection = VisionPipelineExecutionService.TreatNoDetectionAsEmptyResult(result, source);
                bool toolGateNg = !noDetection && VisionPipelineExecutionService.TreatToolGateNgAsRanResult(result, source);
                if (result == null || !result.Success || result.ResultImage == null || result.ResultImage.Empty())
                {
                    string message;
                    if (result == null)
                    {
                        message = "tool returned no result";
                    }
                    else if (!result.Success)
                    {
                        message = string.IsNullOrWhiteSpace(result.Message) ? "tool returned failure" : result.Message;
                    }
                    else if (result.ResultImage == null)
                    {
                        message = "tool returned no image";
                    }
                    else if (result.ResultImage.Empty())
                    {
                        message = string.Format(
                            CultureInfo.InvariantCulture,
                            "tool returned an empty image (source {0}x{1}/{2})",
                            source.Width,
                            source.Height,
                            source.Channels());
                    }
                    else
                    {
                        message = "tool returned an inconsistent result";
                    }
                    return OpenVisionNativePreviewComputation.Failed(message, CaptureSummary(resultStep, result, message));
                }

                VisionPipelineStepResultSummary summary = CaptureSummary(resultStep, result, noDetection: noDetection, toolGateNg: toolGateNg);
                Bitmap resultBitmap = BitmapImageConverter.ToBitmap(result.ResultImage);
                return OpenVisionNativePreviewComputation.Passed(resultBitmap, stopwatch.Elapsed, summary);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                stopwatch.Stop();
                return OpenVisionNativePreviewComputation.CanceledResult();
            }
            catch (Exception ex)
            {
                stopwatch.Stop();
                string message = ex.GetBaseException().Message;
                return OpenVisionNativePreviewComputation.Failed(message, CaptureSummary(resultStep, result, message));
            }
            finally
            {
                result?.Dispose();
            }
        }

        public OpenVisionNativePreviewExecutionResult PublishComputedResult(
            OpenVisionNativePreviewInputSnapshot snapshot,
            OpenVisionNativePreviewComputation computation)
        {
            return PublishComputedResult(
                snapshot?.OutputLayer,
                snapshot?.ActivationLayer,
                computation,
                "Preview");
        }

        public OpenVisionNativePreviewExecutionResult RunArithmetic(
            VisionPipelineStep step,
            string inputLayerA,
            string outputLayer,
            string activationLayer,
            bool useOffsetMode,
            VisionPipelineStep resultStep = null,
            Action started = null)
        {
            if (LayersCollide(inputLayerA, outputLayer)
                || (VisionPipelineArithmeticStep.RequiresInputLayerB(step)
                    && LayersCollide(VisionPipelineArithmeticStep.GetInputLayerB(step), outputLayer)))
            {
                return FailedStatus("Preview", "input and output layers must be different to preserve the source image");
            }

            using Bitmap sourceA = acquireInputSnapshot(inputLayerA);
            if (sourceA == null)
            {
                return FailedStatus("Preview", "input A image missing");
            }

            Stopwatch stopwatch = Stopwatch.StartNew();
            VisionToolResult result = null;
            try
            {
                using VisionPipelineContext context = new VisionPipelineContext();
                using Mat matA = BitmapImageConverter.ToMat(sourceA);

                if (VisionPipelineArithmeticStep.RequiresInputLayerB(step))
                {
                    string inputB = VisionPipelineArithmeticStep.GetInputLayerB(step);
                    using Bitmap sourceB = acquireInputSnapshot(inputB);
                    if (sourceB == null)
                    {
                        return FailedStatus("Preview", "input B image missing");
                    }

                    using Mat matB = BitmapImageConverter.ToMat(sourceB);
                    // Arithmetic execution reads InputB from this context before matB leaves scope.
                    context.SetLayer(inputB, matB);
                    started?.Invoke();
                    result = VisionPipelineArithmeticStep.Execute(step, matA, context);
                }
                else
                {
                    started?.Invoke();
                    result = VisionPipelineArithmeticStep.Execute(step, matA, context);
                }

                stopwatch.Stop();
                VisionPipelineStepResultSummary summary = CaptureSummary(resultStep, result);
                return PublishResult(outputLayer, activationLayer, result, stopwatch.Elapsed, useOffsetMode ? "Offset" : "Preview").WithSummary(summary);
            }
            catch (Exception ex)
            {
                stopwatch.Stop();
                return FailedStatus("Preview", ex.GetBaseException().Message);
            }
            finally
            {
                result?.Dispose();
            }
        }

        private OpenVisionNativePreviewExecutionResult PublishResult(
            string outputLayer,
            string activationLayer,
            VisionToolResult result,
            TimeSpan elapsed,
            string successLabel)
        {
            if (result == null || !result.Success || result.ResultImage == null || result.ResultImage.Empty())
            {
                string message = string.IsNullOrWhiteSpace(result?.Message)
                    ? "tool returned no result"
                    : result.Message;
                return FailedStatus("Preview", message);
            }

            using Bitmap resultBitmap = BitmapImageConverter.ToBitmap(result.ResultImage);
            return PublishResultBitmap(outputLayer, activationLayer, resultBitmap, elapsed, successLabel);
        }

        private OpenVisionNativePreviewExecutionResult PublishComputedResult(
            string outputLayer,
            string activationLayer,
            OpenVisionNativePreviewComputation computation,
            string successLabel)
        {
            if (computation == null)
            {
                return FailedStatus("Preview", "tool returned no result");
            }

            if (computation.Canceled)
            {
                return OpenVisionNativePreviewExecutionResult.CanceledResult(
                    string.Format(
                        CultureInfo.CurrentCulture,
                        "Preview CANCELED / {0} / operation canceled",
                        VisionToolVerificationText.InspectionJudgmentNotEvaluated));
            }

            if (!computation.Success || computation.ResultBitmap == null)
            {
                return FailedStatus("Preview", computation.Status);
            }

            // 툴은 실행됐지만 결과 요약이 NG(툴 게이트 미달, 판정 조건 미달)이거나 검출 없음이면 상태줄도 같은 결과를 보여 줍니다.
            // 이 값이 없으면 상태줄은 "미리보기 OK / 검사 판정 미평가"로 남아 결과 칩과 어긋납니다.
            string judgmentText = computation.Summary?.IsAcceptanceNg == true
                ? VisionToolVerificationText.InspectionJudgmentNg
                : computation.Summary?.IsNoDetection == true
                    ? VisionToolVerificationText.InspectionNoDetection
                    : null;
            return PublishResultBitmap(
                outputLayer,
                activationLayer,
                computation.ResultBitmap,
                computation.Elapsed,
                successLabel,
                judgmentText);
        }

        private OpenVisionNativePreviewExecutionResult PublishResultBitmap(
            string outputLayer,
            string activationLayer,
            Bitmap resultBitmap,
            TimeSpan elapsed,
            string successLabel,
            string judgmentText = null)
        {
            if (resultBitmap == null)
            {
                return FailedStatus("Preview", "tool returned no result");
            }

            // Publishing may create/focus the output layer; the publisher restores activationLayer afterward.
            previewLayerPublisher.PublishPreviewBitmap(outputLayer, activationLayer, resultBitmap, elapsed);
            string status = string.Format(
                CultureInfo.CurrentCulture,
                "{0} OK / {1} / {2} / {3}x{4}",
                string.IsNullOrWhiteSpace(successLabel) ? "Preview" : successLabel,
                string.IsNullOrWhiteSpace(judgmentText) ? VisionToolVerificationText.InspectionJudgmentNotEvaluated : judgmentText,
                outputLayer,
                resultBitmap.Width,
                resultBitmap.Height);
            return OpenVisionNativePreviewExecutionResult.Passed(status);
        }

        private static bool LayersCollide(string inputLayer, string outputLayer)
        {
            return !string.IsNullOrWhiteSpace(inputLayer)
                && !string.IsNullOrWhiteSpace(outputLayer)
                && string.Equals(inputLayer.Trim(), outputLayer.Trim(), StringComparison.OrdinalIgnoreCase);
        }

        internal static VisionPipelineStepResultSummary CaptureSummary(VisionPipelineStep step, VisionToolResult result, string failure = null, bool noDetection = false, bool toolGateNg = false)
        {
            if (step == null) { return null; }
            // 평균 밝기 단계는 파이프라인 실행처럼 평균 범위를 판정 기준으로 씁니다. 실행용 사본에만 적용합니다.
            if (VisionPipelineJudgment.UsesIntrinsicMeanAcceptance(step))
            {
                step = VisionPipelineStepEditService.CopyStep(step);
                VisionPipelineJudgment.ApplyIntrinsicMeanAcceptance(step);
            }
            // 판정은 파이프라인 실행과 같은 규칙으로 정합니다(툴 게이트 NG, 검출 없음 단계의 측정값 조건).
            VisionPipelineAcceptanceResult acceptance = result == null ? null : VisionPipelineExecutionService.ResolveAcceptance(step, result, noDetection, toolGateNg);
            VisionPipelineStepResultSummary summary = VisionPipelineResultSummaryService.CreateStepSummary(0, new VisionPipelineStepResult
            {
                Step = step,
                ToolResult = result,
                AcceptancePassed = acceptance?.Passed == true,
                AcceptanceMessage = acceptance?.Message ?? string.Empty
            });
            if (result == null || !string.IsNullOrEmpty(failure))
            {
                summary.Success = false;
                summary.IsToolError = true;
                summary.IsAcceptanceNg = false;
                summary.IsNoDetection = false;
                summary.Executed = result != null;
                summary.Message = failure ?? summary.Message;
            }
            return summary;
        }

        private static OpenVisionNativePreviewExecutionResult FailedStatus(string statusLabel, string detail)
        {
            string prefix = string.IsNullOrWhiteSpace(statusLabel) ? "Preview" : statusLabel.Trim();
            string message = string.IsNullOrWhiteSpace(detail) ? "tool execution failed" : detail.Trim();
            return OpenVisionNativePreviewExecutionResult.Failed(
                string.Format(
                    CultureInfo.CurrentCulture,
                    "{0} NG / {1} / {2}",
                    prefix,
                    VisionToolVerificationText.InspectionJudgmentNotEvaluated,
                    message));
        }
    }

    internal sealed class OpenVisionNativePreviewExecutionResult
    {
        private OpenVisionNativePreviewExecutionResult(bool success, bool canceled, string status, VisionPipelineStepResultSummary summary = null, bool isTeachingPreview = false)
        {
            Success = success;
            Canceled = canceled;
            Status = status ?? string.Empty;
            Summary = summary;
            IsTeachingPreview = isTeachingPreview;
        }

        public bool Success { get; }

        public bool Canceled { get; }

        public string Status { get; }

        public VisionPipelineStepResultSummary Summary { get; }

        public bool IsTeachingPreview { get; }

        internal OpenVisionNativePreviewExecutionResult WithSummary(VisionPipelineStepResultSummary summary, bool isTeachingPreview = false)
        {
            return new OpenVisionNativePreviewExecutionResult(Success, Canceled, Status, summary, IsTeachingPreview || isTeachingPreview);
        }

        public static OpenVisionNativePreviewExecutionResult Passed(string status)
        {
            return new OpenVisionNativePreviewExecutionResult(true, false, status);
        }

        public static OpenVisionNativePreviewExecutionResult Failed(string status)
        {
            return new OpenVisionNativePreviewExecutionResult(false, false, status);
        }

        public static OpenVisionNativePreviewExecutionResult CanceledResult(string status)
        {
            return new OpenVisionNativePreviewExecutionResult(false, true, status);
        }
    }

    internal sealed class OpenVisionNativePreviewInputSnapshot : IDisposable
    {
        public OpenVisionNativePreviewInputSnapshot(
            Bitmap sourceBitmap,
            string outputLayer,
            string activationLayer,
            bool normalizeSingleChannelInput)
        {
            SourceBitmap = sourceBitmap ?? throw new ArgumentNullException(nameof(sourceBitmap));
            OutputLayer = outputLayer;
            ActivationLayer = activationLayer;
            NormalizeSingleChannelInput = normalizeSingleChannelInput;
        }

        public Bitmap SourceBitmap { get; }

        public string OutputLayer { get; }

        public string ActivationLayer { get; }

        public bool NormalizeSingleChannelInput { get; }

        public void Dispose()
        {
            SourceBitmap.Dispose();
        }
    }

    internal sealed class OpenVisionNativePreviewComputation : IDisposable
    {
        private OpenVisionNativePreviewComputation(
            bool success,
            bool canceled,
            string status,
            Bitmap resultBitmap,
            TimeSpan elapsed,
            VisionPipelineStepResultSummary summary = null)
        {
            Success = success;
            Canceled = canceled;
            Status = status ?? string.Empty;
            ResultBitmap = resultBitmap;
            Elapsed = elapsed;
            Summary = summary;
        }

        public bool Success { get; }

        public bool Canceled { get; }

        public string Status { get; }

        public Bitmap ResultBitmap { get; private set; }

        public TimeSpan Elapsed { get; }

        public VisionPipelineStepResultSummary Summary { get; }

        public static OpenVisionNativePreviewComputation Passed(Bitmap resultBitmap, TimeSpan elapsed, VisionPipelineStepResultSummary summary = null)
        {
            return new OpenVisionNativePreviewComputation(true, false, string.Empty, resultBitmap, elapsed, summary);
        }

        public static OpenVisionNativePreviewComputation Failed(string status, VisionPipelineStepResultSummary summary = null)
        {
            return new OpenVisionNativePreviewComputation(false, false, status, null, TimeSpan.Zero, summary);
        }

        public static OpenVisionNativePreviewComputation CanceledResult()
        {
            return new OpenVisionNativePreviewComputation(false, true, "operation canceled", null, TimeSpan.Zero);
        }

        public void Dispose()
        {
            ResultBitmap?.Dispose();
            ResultBitmap = null;
        }
    }
}
