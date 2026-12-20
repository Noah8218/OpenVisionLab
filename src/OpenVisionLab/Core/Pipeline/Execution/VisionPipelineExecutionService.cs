using OpenVisionLab.Vision2D.Pipeline;
using OpenVisionLab.Vision2D.Property;
using OpenVisionLab.Vision2D.Result;
using OpenVisionLab.Vision2D.Tool;
using OpenVisionLab.Logging;
using OpenCvSharp;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace OpenVisionLab
{
    internal sealed class VisionPipelineStepExecutionUpdate
    {
        public VisionPipelineStep Step { get; set; }
        public string Status { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        public VisionPipelineStepResult StepResult { get; set; }
    }

    internal enum VisionPipelineStepCompletionStatus
    {
        Completed,
        TimedOut,
        Canceled
    }

    internal sealed class VisionPipelineStepCompletion
    {
        public VisionPipelineStepCompletion(
            VisionPipelineStepCompletionStatus status,
            bool workerDrained,
            Exception drainException = null)
        {
            Status = status;
            WorkerDrained = workerDrained;
            DrainException = drainException;
        }

        public VisionPipelineStepCompletionStatus Status { get; }

        public bool WorkerDrained { get; }

        public Exception DrainException { get; }

        public bool CompletedWithinDeadline => Status == VisionPipelineStepCompletionStatus.Completed;
    }

    internal static class VisionPipelineExecutionService
    {
        private sealed class StepRuntimeValidationResult
        {
            public VisionToolErrorCode ErrorCode { get; set; } = VisionToolErrorCode.None;
            public string Message { get; set; } = string.Empty;
            public bool HasError => ErrorCode != VisionToolErrorCode.None;
        }

        private readonly record struct TransformedSourceCoverage(
            VisionPipelineSourceFrameId Frame, string Producer,
            VisionPipelineNormalizedSourceFootprint Normalized, AffineTransformResult Affine)
        {
            public bool TryContains(Size outputSize, Rect region, out bool contained)
            {
                if (Normalized == null)
                {
                    return VisionPipelineNormalizedSourceFootprint.TryContains(Affine, outputSize, region, out contained);
                }

                contained = Normalized.Contains(region);
                return true;
            }
        }

        public static async Task<VisionPipelineRunResult> RunAsync(
            VisionPipeline pipeline,
            VisionPipelineContext context,
            int stepTimeoutMilliseconds,
            CancellationToken cancellationToken,
            Action<VisionPipelineStepExecutionUpdate> stepUpdate = null)
        {
            VisionPipelineExecutionPlan executionPlan = VisionPipelineExecutionPlan.Create(pipeline);
            return await RunPreparedAsync(
                executionPlan.EffectivePipeline,
                context,
                stepTimeoutMilliseconds,
                cancellationToken,
                stepUpdate,
                executionPlan.NormalizationChanges).ConfigureAwait(false);
        }

        internal static async Task<VisionPipelineRunResult> RunPreparedAsync(
            VisionPipeline pipeline,
            VisionPipelineContext context,
            int stepTimeoutMilliseconds,
            CancellationToken cancellationToken,
            Action<VisionPipelineStepExecutionUpdate> stepUpdate = null,
            IReadOnlyList<VisionPipelineNormalizationChange> normalizationChanges = null,
            VisionPipelinePlanarMeasurementRun planarRun = null,
            string primarySourceLayer = VisionRecipeRunner.DefaultInputLayer,
            Func<int, CancellationToken, Task> beforeNext = null,
            Func<int, VisionPipelineStepResult, CancellationToken, Task> afterStep = null)
        {
            if (pipeline == null) { throw new ArgumentNullException(nameof(pipeline)); }
            if (context == null) { throw new ArgumentNullException(nameof(context)); }

            // Review and direct prepared runs do not necessarily pass through VisionRecipeRunner.
            string roleError = VisionPipelineValidator.FindDisplayOnlyInputError(pipeline);
            if (roleError != null)
            {
                var validation = new VisionPipelineValidationResult();
                validation.Errors.Add(roleError);
                throw new VisionPipelineValidationException(validation);
            }

            VisionPipelineRunResult runResult = new VisionPipelineRunResult();
            try
            {
                await RunPreparedStepsAsync(
                    pipeline, context, runResult, stepTimeoutMilliseconds,
                    cancellationToken, stepUpdate, normalizationChanges, planarRun, primarySourceLayer, beforeNext, afterStep).ConfigureAwait(false);
                return runResult;
            }
            catch
            {
                foreach (VisionPipelineStepResult stepResult in runResult.StepResults)
                {
                    stepResult?.ToolResult?.Dispose();
                }

                throw;
            }
        }

        private static async Task RunPreparedStepsAsync(
            VisionPipeline pipeline,
            VisionPipelineContext context,
            VisionPipelineRunResult runResult,
            int stepTimeoutMilliseconds,
            CancellationToken cancellationToken,
            Action<VisionPipelineStepExecutionUpdate> stepUpdate,
            IReadOnlyList<VisionPipelineNormalizationChange> normalizationChanges,
            VisionPipelinePlanarMeasurementRun planarRun,
            string primarySourceLayer,
            Func<int, CancellationToken, Task> beforeNext,
            Func<int, VisionPipelineStepResult, CancellationToken, Task> afterStep)
        {
            Dictionary<string, VisionPipelineFixtureFrame> fixtureFrames = new Dictionary<string, VisionPipelineFixtureFrame>(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, VisionPipelineFixtureFrame> measurementFrames = new Dictionary<string, VisionPipelineFixtureFrame>(StringComparer.OrdinalIgnoreCase);
            HashSet<string> measurementFrameNames = new HashSet<string>(pipeline.Steps
                .Where(step => step?.Enabled == true && VisionPipelineFixtureFrameService.IsMeasurementConsumer(step))
                .Select(VisionPipelineFixtureFrameService.GetFrameName), StringComparer.OrdinalIgnoreCase);
            HashSet<string> legacyFrameNames = new HashSet<string>(pipeline.Steps
                .Where(step => step?.Enabled == true && VisionPipelineFixtureFrameService.IsConsumer(step)
                    && !VisionPipelineFixtureFrameService.IsMeasurementConsumer(step))
                .Select(VisionPipelineFixtureFrameService.GetFrameName), StringComparer.OrdinalIgnoreCase);
            Guid sourceRunId = Guid.NewGuid();
            Dictionary<string, int> sourceLayerWrites = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, VisionPipelineSourceFrameId> maskSourceFrames = new Dictionary<string, VisionPipelineSourceFrameId>(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, TransformedSourceCoverage> transformedSources
                = new Dictionary<string, TransformedSourceCoverage>(StringComparer.OrdinalIgnoreCase);
            // 이번 실행에서 검출 0개였던 단계의 이름·출력 레이어·기준 좌표 이름 → 단계 이름. 뒤 단계가 이 결과를 받아 써야 하는데
            // 받을 것이 없어 실패하면 오류가 아니라 NG로 기록합니다(안정 계약 "검출 결과와 판정 기준").
            Dictionary<string, string> noDetectionReferences = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            // NG 단계(판정 조건·툴 게이트·앞 단계 검출 없음)는 실행을 멈추지 않습니다. NG 단계는 출력 레이어와 기준 좌표를 내보내지 않고,
            // 그 레이어·이름·기준 좌표를 받아 써야 하는 뒤 단계만 미실행으로 둡니다. 나머지 단계는 계속 실행해 한 번에 모든 검사 결과를 보여 줍니다.
            // 오류(실행할 수 없음, 알고리즘 실패, 중지·시간 초과)는 그 자리에서 실행을 멈춥니다(안정 계약 "검출 결과와 판정 기준").
            // 값은 처음 NG가 난 단계 이름입니다. 미실행 단계의 레이어·이름도 같은 이름으로 기록해 그 뒤 단계까지 이어서 막습니다.
            Dictionary<string, string> ngLayers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, string> ngNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (VisionPipelineNormalizationChange change in normalizationChanges ?? Array.Empty<VisionPipelineNormalizationChange>())
            {
                stepUpdate?.Invoke(new VisionPipelineStepExecutionUpdate
                {
                    Step = change.Step,
                    Status = "AUTO FIX",
                    Message = change.Message
                });
            }

            void RecordCancellation(VisionPipelineStep step)
            {
                StepRuntimeValidationResult cancellation = new StepRuntimeValidationResult
                {
                    ErrorCode = VisionToolErrorCode.StepCanceled,
                    Message = $"Pipeline step '{step?.Name ?? "Step"}' was canceled before execution."
                };
                VisionPipelineStepResult canceledStepResult = CreateFailedStepResult(
                    step,
                    cancellation,
                    TimeSpan.Zero,
                    new OperationCanceledException(cancellationToken));
                runResult.StepResults.Add(canceledStepResult);
                NotifyStepResult(stepUpdate, step, canceledStepResult);
            }

            // Preserve existing conditional skip decisions. OverlayMerge selects available sources when it executes.
            int[][] dataLinks = pipeline.Steps.Any(VisionPipelineRunCondition.Configured)
                ? VisionPipelineStepLinks.Resolve(pipeline.Steps, includeConditions: false, useLegacyOverlayMergeSkipLinks: true)
                : null;
            for (int stepIndex = 0; stepIndex < pipeline.Steps.Count; stepIndex++)
            {
                if (afterStep != null && stepIndex > 0 && !cancellationToken.IsCancellationRequested)
                    await afterStep(stepIndex - 1, runResult.StepResults[^1], cancellationToken).ConfigureAwait(false);

                VisionPipelineStep step = pipeline.Steps[stepIndex];
                if (cancellationToken.IsCancellationRequested)
                {
                    RecordCancellation(step);
                    break;
                }

                if (step == null || !step.Enabled)
                {
                    VisionPipelineStepResult skippedResult = new VisionPipelineStepResult
                    {
                        Step = step,
                        Skipped = true,
                        AcceptancePassed = true,
                        AcceptanceMessage = "Step is disabled."
                    };
                    runResult.StepResults.Add(skippedResult);
                    stepUpdate?.Invoke(new VisionPipelineStepExecutionUpdate
                    {
                        Step = step,
                        Status = "SKIP",
                        Message = "Step is disabled.",
                        StepResult = skippedResult
                    });
                    continue;
                }

                if (dataLinks != null && (!VisionPipelineRunCondition.Matches(step, runResult.StepResults)
                    || dataLinks[stepIndex].Any(i => runResult.StepResults[i].Skipped)))
                {
                    string reason = VisionPipelineStepLinks.Text("ConditionSkipped");
                    var skipped = new VisionPipelineStepResult { Step = step, Skipped = true, AcceptanceMessage = reason };
                    runResult.StepResults.Add(skipped);
                    stepUpdate?.Invoke(new VisionPipelineStepExecutionUpdate { Step = step, Status = "SKIP", Message = reason, StepResult = skipped });
                    continue;
                }

                string blockingNgStep = FindNgDependency(step, ngLayers, ngNames);
                if (blockingNgStep != null)
                {
                    VisionPipelineStepResult notRunResult = VisionPipelineJudgment.NotRunAfterNg(step, blockingNgStep);
                    runResult.StepResults.Add(notRunResult);
                    RememberNg(step, blockingNgStep, ngLayers, ngNames);
                    NotifyStepResult(stepUpdate, step, notRunResult);
                    continue;
                }

                if (beforeNext != null)
                {
                    await beforeNext(stepIndex, cancellationToken).ConfigureAwait(false);
                    if (cancellationToken.IsCancellationRequested)
                    {
                        RecordCancellation(step);
                        break;
                    }
                }

                Stopwatch stepStopwatch = Stopwatch.StartNew();
                sourceLayerWrites.TryGetValue(step.InputLayer ?? string.Empty, out int sourceWriteStep);
                string refineSourceLayer = VisionPipelineContourRefinement.GetSourceLayer(step);
                string linkError = VisionPipelineParameterLinks.Prepare(step, runResult.StepResults, out VisionPipelineStep linkedStep);
                StepRuntimeValidationResult configurationValidation = linkError != null
                    ? new StepRuntimeValidationResult { ErrorCode = VisionToolErrorCode.InvalidParameter, Message = linkError }
                    : ValidateStepConfiguration(linkedStep, primarySourceLayer, sourceWriteStep != 0,
                        refineSourceLayer != null && sourceLayerWrites.ContainsKey(refineSourceLayer));
                if (configurationValidation.HasError)
                {
                    stepStopwatch.Stop();
                    VisionPipelineStepResult failedStepResult = CreateFailedStepResult(step, configurationValidation, stepStopwatch.Elapsed);
                    runResult.StepResults.Add(failedStepResult);
                    stepUpdate?.Invoke(new VisionPipelineStepExecutionUpdate
                    {
                        Step = step,
                        Status = VisionPipelineResultSummaryService.ResolveStatus(failedStepResult),
                        Message = configurationValidation.Message,
                        StepResult = failedStepResult
                    });
                    break;
                }

                stepUpdate?.Invoke(new VisionPipelineStepExecutionUpdate
                {
                    Step = step,
                    Status = "RUN",
                    Message = $"{step.InputLayer} -> {step.OutputLayer}"
                });

                using Mat input = context.GetLayer(step.InputLayer);
                VisionPipelineSourceFrameId inputFrame = new VisionPipelineSourceFrameId(sourceRunId, step.InputLayer, sourceWriteStep);
                bool consumesMeasurementFrame = VisionPipelineFixtureFrameService.IsMeasurementConsumer(step);
                VisionPipelineFixtureApplication fixtureApplication = VisionPipelineFeatureRoi.Configured(linkedStep)
                    ? VisionPipelineFeatureRoi.Prepare(linkedStep, runResult, inputFrame)
                    : VisionPipelineFixtureFrameService.PrepareRuntimeStep(linkedStep, consumesMeasurementFrame ? measurementFrames : fixtureFrames, inputFrame);
                if (!fixtureApplication.Success)
                {
                    stepStopwatch.Stop();
                    if (TryCreateMissingDetectionResult(step, noDetectionReferences, input, stepStopwatch.Elapsed, out VisionPipelineStepResult missingFrameResult))
                    {
                        runResult.StepResults.Add(missingFrameResult);
                        NotifyStepResult(stepUpdate, step, missingFrameResult);
                        RememberNg(step, null, ngLayers, ngNames);
                        continue;
                    }

                    StepRuntimeValidationResult fixtureValidation = new StepRuntimeValidationResult
                    {
                        ErrorCode = fixtureApplication.ErrorCode,
                        Message = fixtureApplication.Message
                    };
                    VisionPipelineStepResult failedStepResult = CreateFailedStepResult(step, fixtureValidation, stepStopwatch.Elapsed);
                    runResult.StepResults.Add(failedStepResult);
                    stepUpdate?.Invoke(new VisionPipelineStepExecutionUpdate
                    {
                        Step = step,
                        Status = VisionPipelineResultSummaryService.ResolveStatus(failedStepResult),
                        Message = fixtureValidation.Message,
                        StepResult = failedStepResult
                    });

                    break;
                }

                VisionPipelineStep runtimeStep = fixtureApplication.RuntimeStep ?? linkedStep;
                TransformedSourceCoverage sourceCoverage =
                    transformedSources.TryGetValue(step.InputLayer ?? string.Empty, out TransformedSourceCoverage transformed)
                    && transformed.Frame.Matches(inputFrame)
                        ? transformed
                        : default;
                StepRuntimeValidationResult inputValidation = ValidateStepInput(runtimeStep, input, sourceCoverage);
                if (inputValidation.HasError)
                {
                    stepStopwatch.Stop();
                    VisionPipelineStepResult failedStepResult = CreateFailedStepResult(step, inputValidation, stepStopwatch.Elapsed);
                    runResult.StepResults.Add(failedStepResult);
                    stepUpdate?.Invoke(new VisionPipelineStepExecutionUpdate
                    {
                        Step = step,
                        Status = VisionPipelineResultSummaryService.ResolveStatus(failedStepResult),
                        Message = inputValidation.Message,
                        StepResult = failedStepResult
                    });

                    break;
                }

                VisionPipelineOutputAllocationPreflightResult outputAllocationValidation =
                    VisionPipelineOutputAllocationGuard.Validate(runtimeStep, input);
                if (!outputAllocationValidation.Success)
                {
                    stepStopwatch.Stop();
                    StepRuntimeValidationResult outputAllocationFailure = new StepRuntimeValidationResult
                    {
                        ErrorCode = outputAllocationValidation.ErrorCode,
                        Message = outputAllocationValidation.Message
                    };
                    VisionPipelineStepResult failedStepResult = CreateFailedStepResult(
                        step,
                        outputAllocationFailure,
                        stepStopwatch.Elapsed);
                    runResult.StepResults.Add(failedStepResult);
                    stepUpdate?.Invoke(new VisionPipelineStepExecutionUpdate
                    {
                        Step = step,
                        Status = VisionPipelineResultSummaryService.ResolveStatus(failedStepResult),
                        Message = outputAllocationFailure.Message,
                        StepResult = failedStepResult
                    });

                    break;
                }

                VisionPipelineAffinePointBindingApplication affinePointApplication =
                    VisionPipelineAffinePointBindingService.PrepareRuntimeStep(
                        runtimeStep,
                        input,
                        runResult);
                if (!affinePointApplication.Success)
                {
                    stepStopwatch.Stop();
                    if (TryCreateMissingDetectionResult(step, noDetectionReferences, input, stepStopwatch.Elapsed, out VisionPipelineStepResult missingPointResult))
                    {
                        runResult.StepResults.Add(missingPointResult);
                        NotifyStepResult(stepUpdate, step, missingPointResult);
                        RememberNg(step, null, ngLayers, ngNames);
                        continue;
                    }

                    StepRuntimeValidationResult affinePointValidation = new StepRuntimeValidationResult
                    {
                        ErrorCode = affinePointApplication.ErrorCode,
                        Message = affinePointApplication.Message
                    };
                    VisionPipelineStepResult failedStepResult = CreateFailedStepResult(
                        step,
                        affinePointValidation,
                        stepStopwatch.Elapsed);
                    runResult.StepResults.Add(failedStepResult);
                    stepUpdate?.Invoke(new VisionPipelineStepExecutionUpdate
                    {
                        Step = step,
                        Status = VisionPipelineResultSummaryService.ResolveStatus(failedStepResult),
                        Message = affinePointValidation.Message,
                        StepResult = failedStepResult
                    });

                    break;
                }

                runtimeStep = affinePointApplication.RuntimeStep ?? runtimeStep;
                string maskLayer = VisionPipelineGrayMeasurement.GetMaskLayer(runtimeStep);
                bool matchingMask = maskLayer != null && inputFrame.WriteStep == 0
                    && maskSourceFrames.TryGetValue(maskLayer, out VisionPipelineSourceFrameId maskFrame)
                    && maskFrame.Matches(inputFrame);
                using Mat selectionMask = matchingMask ? context.GetLayer(maskLayer) : null;
                bool matchingRefineSource = refineSourceLayer != null
                    && maskSourceFrames.TryGetValue(step.InputLayer, out VisionPipelineSourceFrameId contourMaskFrame)
                    && contourMaskFrame.Matches(new VisionPipelineSourceFrameId(sourceRunId, refineSourceLayer, 0));
                using Mat refineSource = matchingRefineSource ? context.GetLayer(refineSourceLayer) : null;
                // 단계마다 실행 토큰에 연결한 토큰을 만들어 툴에 넘깁니다. 시간 초과는 실행 토큰을 취소하지 않으므로
                // 이 단계 토큰만 따로 취소해야 실행 중인 SDK 툴이 다음 확인 지점에서 멈춥니다.
                // Task.Run에는 토큰을 넘기지 않습니다. 넘기면 작업이 시작되기 전에 취소된 경우 ExecuteStep이 돌지 않아
                // 취소 결과 대신 TaskCanceledException이 남고, 결과 해제 경로도 달라집니다.
                using CancellationTokenSource stepCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                CancellationToken stepToken = stepCancellation.Token;
                // using 선언은 역순으로 해제되므로 마감 감시를 먼저 풀고 그다음 토큰 원본을 해제합니다.
                using StepDeadline stepDeadline = StepDeadline.Start(stepCancellation, stepTimeoutMilliseconds);
                bool planarTarget = planarRun?.AppliesTo(runtimeStep) == true;
                VisionToolResult RunOperation() =>
                    VisionPipelineMatchRepeat.IsEnabled(runtimeStep)
                        ? VisionPipelineMatchRepeat.Execute(runtimeStep, input, runResult, inputFrame, stepToken,
                            (operation, image) => ExecuteStep(operation, image, stepToken, cancellationToken, stepTimeoutMilliseconds,
                                null, null, null, null, runResult, inputFrame))
                    : VisionPipelineOverlayMergeService.IsMergeTool(runtimeStep.ToolType)
                        ? VisionPipelineOverlayMergeService.Execute(runtimeStep, input, runResult)
                        : VisionPipelineMultiMatchMeanService.IsMultiMatchMean(runtimeStep.ToolType)
                            ? VisionPipelineMultiMatchMeanService.Execute(runtimeStep, input, runResult)
                        : VisionPipelineLineFixtureService.IsLineFixture(runtimeStep.ToolType)
                            ? VisionPipelineLineFixtureService.Execute(runtimeStep, input, runResult)
                        : VisionPipelineFeatureRowService.IsFeatureRow(runtimeStep)
                            ? VisionPipelineFeatureRowService.Execute(runtimeStep, input, runResult, inputFrame, stepToken)
                        : VisionPipelineGeometryMeasureService.IsGeometryMeasure(runtimeStep.ToolType)
                            ? VisionPipelineGeometryMeasureService.Execute(
                                runtimeStep, input, runResult, planarTarget ? planarRun : null, inputFrame, stepToken)
                        : VisionPipelineArithmeticStep.IsArithmetic(runtimeStep)
                            ? VisionPipelineArithmeticStep.Execute(runtimeStep, input, context)
                            : ExecuteStep(runtimeStep, input, stepToken, cancellationToken, stepTimeoutMilliseconds,
                                maskLayer, selectionMask, refineSourceLayer, refineSource, runResult, inputFrame);

                Task<VisionToolResult> runTask = Task.Run(() =>
                {
                    try { return RunOperation(); }
                    finally { stepDeadline?.RecordCompletion(cancellationToken); }
                });
                VisionPipelineStepCompletion completion = await WaitForStepCoreAsync(
                    runTask,
                    stepTimeoutMilliseconds,
                    cancellationToken,
                    stepCancellation,
                    stepDeadline).ConfigureAwait(false);

                VisionToolResult toolResult;
                if (!completion.CompletedWithinDeadline)
                {
                    stepStopwatch.Stop();
                    toolResult = CreateInterruptedResult(
                        completion.Status == VisionPipelineStepCompletionStatus.Canceled,
                        stepTimeoutMilliseconds,
                        stepStopwatch.Elapsed);
                }
                else
                {
                    toolResult = await runTask.ConfigureAwait(false);
                }

                // 중단된 단계는 툴이 끝까지 실행되지 않았으므로 검출 없음·툴 게이트 NG·앞 단계 검출 없음으로 바꾸지 않습니다.
                // 작업 종료 시점의 판정과 툴이 직접 반환한 중단 코드를 모두 확인합니다.
                bool interrupted = !completion.CompletedWithinDeadline || IsInterruptedResult(toolResult);
                bool noDetection = !interrupted && TreatNoDetectionAsEmptyResult(toolResult, input);
                bool toolGateNg = !interrupted && !noDetection && TreatToolGateNgAsRanResult(toolResult, maskLayer == null ? input : null);
                if (noDetection) { RememberNoDetection(step, noDetectionReferences); }
                else if (!interrupted && toolResult != null && !toolResult.Success
                    && TryCreateMissingDetectionResult(step, noDetectionReferences, input, stepStopwatch.Elapsed, out VisionPipelineStepResult missingSourceResult))
                {
                    // 앞 단계의 검출 결과(선분, 매칭 인스턴스 등)를 받아 계산하는 단계가 받을 것이 없어 실패한 경우입니다.
                    toolResult.ResultImage?.Dispose();
                    runResult.StepResults.Add(missingSourceResult);
                    NotifyStepResult(stepUpdate, step, missingSourceResult);
                    RememberNg(step, null, ngLayers, ngNames);
                    continue;
                }

                VisionPipelineMetricEnrichmentService.Enrich(toolResult,
                    planarTarget ? VisionPipelinePlanarMeasurementRun.WithoutScalarScale(runtimeStep) : runtimeStep);
                VisionPipelineFixtureFrameService.AddApplicationMetrics(toolResult, fixtureApplication);
                if (toolResult.Success && fixtureApplication.HasEffectiveRoi && VisionPipelineFeatureRoi.IsArea(step)
                    && VisionPipelineFeatureRoi.Configured(step))
                {
                    toolResult.Metrics["ROI.WidthPx"] = fixtureApplication.EffectiveRoi.Width;
                    toolResult.Metrics["ROI.HeightPx"] = fixtureApplication.EffectiveRoi.Height;
                }
                VisionPipelineAffinePointBindingService.AddApplicationMetrics(toolResult, affinePointApplication);
                VisionPipelineFixtureFrame pendingFixtureFrame = null;
                VisionPipelineFixtureFrame pendingMeasurementFrame = null;
                string frameName = VisionPipelineFixtureFrameService.GetFrameName(step);
                bool publishesMeasurementFrame = measurementFrameNames.Contains(frameName);
                bool publishesLegacyFrame = !publishesMeasurementFrame || legacyFrameNames.Contains(frameName);
                VisionPipelineSourceFrameId? typedLegacySource = VisionPipelineFixtureFrameService.PublishesTypedEdgeFrame(step)
                    ? inputFrame
                    : null;
                string fixturePublishMessage = string.Empty;
                // 검출 0개인 기준 좌표 생성 단계는 정상 실행이지만 좌표를 만들지 않습니다. 그 좌표를 쓰는 뒤 단계가 NG가 됩니다.
                if (toolResult.Success && !noDetection && !toolGateNg
                    && ((publishesLegacyFrame && !VisionPipelineFixtureFrameService.TryCreatePublishedFrame(
                        step, toolResult, out pendingFixtureFrame, out fixturePublishMessage, typedLegacySource))
                        || (publishesMeasurementFrame && !VisionPipelineFixtureFrameService.TryCreatePublishedFrame(
                            step, toolResult, out pendingMeasurementFrame, out fixturePublishMessage,
                            inputFrame, publishMetrics: !publishesLegacyFrame))))
                {
                    toolResult.ResultImage?.Dispose();
                    toolResult.ResultImage = null;
                    toolResult.Success = false;
                    toolResult.ErrorCode = VisionToolErrorCode.InvalidParameter;
                    toolResult.ResultStatus = VisionToolResultStatus.InvalidParameter;
                    toolResult.Message = fixturePublishMessage;
                }

                if ((pendingFixtureFrame != null && fixtureFrames.ContainsKey(pendingFixtureFrame.Name))
                    || (pendingMeasurementFrame != null && measurementFrames.ContainsKey(pendingMeasurementFrame.Name)))
                {
                    toolResult.ResultImage?.Dispose();
                    toolResult.ResultImage = null;
                    toolResult.Success = false;
                    toolResult.ErrorCode = VisionToolErrorCode.InvalidParameter;
                    toolResult.ResultStatus = VisionToolResultStatus.InvalidParameter;
                    toolResult.Message = $"Fixture frame '{frameName}' was already published by an earlier step.";
                    pendingFixtureFrame = null;
                    pendingMeasurementFrame = null;
                }

                VisionPipelineAcceptanceResult acceptance = ResolveAcceptance(step, toolResult, noDetection, toolGateNg);
                if (planarTarget && !acceptance.Passed
                    && string.Equals(step.AcceptanceMetricName, VisionPipelineKnownMetrics.GeometryDistanceMm, StringComparison.OrdinalIgnoreCase)
                    && planarRun.GetRefusal(toolResult) is string planarRefusal)
                {
                    acceptance.Message = $"{acceptance.Message}. {planarRefusal}";
                    toolResult.Message = acceptance.Message;
                }

                VisionPipelineStepResult stepResult = new VisionPipelineStepResult
                {
                    Step = step,
                    ToolResult = toolResult,
                    AcceptancePassed = acceptance.Passed,
                    AcceptanceMessage = acceptance.Message
                };

                if (!toolResult.Success)
                {
                    runResult.StepResults.Add(stepResult);
                    NotifyStepResult(stepUpdate, step, stepResult);
                    break;
                }

                if (!acceptance.Passed)
                {
                    // NG 결과 이미지는 이 단계 결과로만 남기고 출력 레이어와 기준 좌표로는 내보내지 않습니다.
                    runResult.StepResults.Add(stepResult);
                    NotifyStepResult(stepUpdate, step, stepResult);
                    RememberNg(step, null, ngLayers, ngNames);
                    continue;
                }

                try
                {
                    context.SetLayer(step.OutputLayer, toolResult.ResultImage);
                    sourceLayerWrites[step.OutputLayer] = stepIndex + 1;
                    bool inputIsMask = maskSourceFrames.TryGetValue(step.InputLayer ?? string.Empty, out VisionPipelineSourceFrameId upstreamMaskFrame);
                    if (!noDetection && VisionPipelineGrayMeasurement.ProducesMask(runtimeStep, inputIsMask)
                        && VisionPipelineGrayMeasurement.IsValidMask(toolResult.ResultImage, input))
                    {
                        maskSourceFrames[step.OutputLayer] = inputIsMask ? upstreamMaskFrame : inputFrame;
                    }
                    else
                    {
                        maskSourceFrames.Remove(step.OutputLayer);
                    }

                    if (toolResult is VisionPipelineNormalizeImageTool.NormalizedResult normalizedResult)
                    {
                        transformedSources[step.OutputLayer] = new TransformedSourceCoverage(
                            new VisionPipelineSourceFrameId(sourceRunId, step.OutputLayer, stepIndex + 1),
                            "NormalizeImage", normalizedResult.Footprint, null);
                    }
                    else if (VisionPipelineNormalizer.NormalizeToolType(step.ToolType) is "affinetransform" or "affine" or "affinematrix")
                    {
                        transformedSources[step.OutputLayer] = new TransformedSourceCoverage(
                            new VisionPipelineSourceFrameId(sourceRunId, step.OutputLayer, stepIndex + 1),
                            "AffineTransform", null, toolResult.AffineTransform);
                    }
                    else if (sourceCoverage.Producer != null && toolResult.ResultImage.Size() == input.Size()
                        && VisionPipelineNormalizer.NormalizeToolType(runtimeStep.ToolType) is
                            "threshold" or "hsvrange" or "hsv" or "hsvmask" or "colorhsv" or "colormask" or "labcolorrange")
                    {
                        // A pointwise mask keeps the original registration footprint, including its invalid padding.
                        transformedSources[step.OutputLayer] = sourceCoverage with
                        {
                            Frame = new VisionPipelineSourceFrameId(sourceRunId, step.OutputLayer, stepIndex + 1)
                        };
                    }
                    else
                    {
                        transformedSources.Remove(step.OutputLayer);
                    }

                    if (pendingFixtureFrame != null)
                    {
                        if (VisionPipelineLineFixtureService.IsLineFixture(step.ToolType)
                            || VisionPipelinePointFixtureService.IsPointFixture(step.ToolType))
                        {
                            pendingFixtureFrame.MeasurementSource = inputFrame;
                        }

                        fixtureFrames[pendingFixtureFrame.Name] = pendingFixtureFrame;
                    }

                    if (pendingMeasurementFrame != null)
                    {
                        measurementFrames[pendingMeasurementFrame.Name] = pendingMeasurementFrame;
                    }

                    // 정상 단계가 같은 이름의 레이어를 다시 만들었으면 그 뒤 단계는 새 레이어를 쓰므로 막지 않습니다.
                    if (!string.IsNullOrWhiteSpace(step.OutputLayer)) { ngLayers.Remove(step.OutputLayer.Trim()); }
                }
                catch (Exception ex)
                {
                    stepStopwatch.Stop();
                    toolResult.ResultImage?.Dispose();
                    StepRuntimeValidationResult outputWriteFailure = new StepRuntimeValidationResult
                    {
                        ErrorCode = VisionToolErrorCode.InvalidParameter,
                        Message = $"Output layer '{step.OutputLayer}' could not be written. {ex.GetBaseException().Message}"
                    };
                    VisionPipelineStepResult failedStepResult = CreateFailedStepResult(step, outputWriteFailure, stepStopwatch.Elapsed, ex);
                    runResult.StepResults.Add(failedStepResult);
                    stepUpdate?.Invoke(new VisionPipelineStepExecutionUpdate
                    {
                        Step = step,
                        Status = VisionPipelineResultSummaryService.ResolveStatus(failedStepResult),
                        Message = outputWriteFailure.Message,
                        StepResult = failedStepResult
                    });
                    break;
                }

                VisionPipelineGeometryFeatureStore.RecordFrame(toolResult, inputFrame, VisionPipelinePointCollection.SupportsSource(step) || VisionPipelineResultSeries.HasMeasurements(step));
                planarRun?.RecordAcceptedSource(toolResult, inputFrame);
                runResult.StepResults.Add(stepResult);
                NotifyStepResult(stepUpdate, step, stepResult);
            }

            if (afterStep != null && runResult.StepResults.Count == pipeline.Steps.Count && !cancellationToken.IsCancellationRequested)
                await afterStep(pipeline.Steps.Count - 1, runResult.StepResults[^1], cancellationToken).ConfigureAwait(false);
        }

        // 안정 계약 "검출 결과와 판정 기준": 알고리즘은 판정하지 않고, 정상 실행의 OK·NG·검출 없음은 시퀀스가 정합니다.
        // 찾을 대상이 없는 것(Blob·Contour·매칭·Feature 결과 0개, Line·코너가 에지를 찾지 못함)은 실패가 아니라 결과 0개인 정상 실행입니다.
        // 에지 점은 찾았지만 직선을 맞추지 못한 LineGaugeFitFailed는 알고리즘이 결과를 만들지 못한 것이라 오류로 남깁니다.
        // FeatureHomographyFailed는 대상이 없을 때도 나올 수 있어 지금은 검출 없음으로 둡니다(감사 문서 남은 항목).
        private static readonly HashSet<VisionToolErrorCode> NoDetectionErrorCodes = new HashSet<VisionToolErrorCode>
        {
            VisionToolErrorCode.BlobNoResult,
            VisionToolErrorCode.ContourNoResult,
            VisionToolErrorCode.MatchingNoResult,
            VisionToolErrorCode.FeatureNoKeypoints,
            VisionToolErrorCode.FeatureNotEnoughMatches,
            VisionToolErrorCode.FeatureHomographyFailed,
            VisionToolErrorCode.FeatureNoResult,
            VisionToolErrorCode.LineGaugeEdgeNotFound,
            VisionToolErrorCode.CornerNoResult,
            VisionToolErrorCode.QrCodeNotDetected,
            VisionToolErrorCode.CaliperNoEdge
        };

        // 검출 0개 결과를 정상 결과로 바꿉니다. 출력 이미지가 없으면 입력 이미지를 복사해 뒤 단계가 이어서 실행되게 하고,
        // ResultCount=0을 기록합니다. 툴 메시지는 "찾지 못했습니다" 안내 문구로 쓰이도록 남깁니다.
        // 앱이 구현한 툴이 VisionPipelineJudgment.NoDetection으로 돌려준 결과(CircleGauge 에지 점 부족 등)도 같게 처리합니다.
        // 판정 조건이 있으면 그 조건이 OK/NG를 정하고, 없으면 단계 상태가 "검출 없음"이 됩니다.
        // 파이프라인 실행과 툴 실행(F8)이 같은 규칙을 쓰도록 이 메서드를 함께 씁니다.
        internal static bool TreatNoDetectionAsEmptyResult(VisionToolResult result, Mat input)
        {
            bool marked = VisionPipelineJudgment.TryTakeNoDetection(result);
            if (!marked && (result == null || result.Success || !NoDetectionErrorCodes.Contains(result.ErrorCode)))
            {
                return false;
            }

            MarkToolRan(result, input);
            VisionPipelineJudgment.SetObservation(result, VisionPipelineObservation.NoDetection);
            result.Metrics[VisionPipelineKnownMetrics.ResultCount] = 0D;
            return true;
        }

        // 앱이 구현한 툴이 VisionPipelineJudgment.Ng로 돌려준 결과(운영자가 툴 파라미터로 정한 게이트 미달)를
        // "툴은 실행됐지만 NG"로 바꿉니다. 호출한 쪽이 판정을 NG로 기록해야 합니다.
        internal static bool TreatToolGateNgAsRanResult(VisionToolResult result, Mat input)
        {
            if (!VisionPipelineJudgment.TryTakeNg(result))
            {
                return false;
            }

            MarkToolRan(result, input);
            return true;
        }

        // 단계의 판정을 정합니다. 툴 게이트 NG는 판정 조건이 없어도 NG이고 사유는 툴 메시지입니다.
        // 검출 없음 단계에 측정값 판정 조건(예: Distance 범위)이 있으면 값이 없어 NG가 되며, 이때도 사유는
        // "Distance was not produced" 대신 무엇을 찾지 못했는지 알려 주는 툴 메시지를 씁니다. 개수 조건은 0개로 평가합니다.
        internal static VisionPipelineAcceptanceResult ResolveAcceptance(VisionPipelineStep step, VisionToolResult toolResult, bool noDetection, bool toolGateNg)
        {
            if (toolGateNg && toolResult != null)
            {
                return new VisionPipelineAcceptanceResult { Passed = false, Message = toolResult.Message ?? string.Empty };
            }

            // 개수 조건은 0개로 평가합니다. 검출 없음이면 툴이 에지 점 수(EdgeCount) 같은 개수 지표를 아예 내지 않을 수 있으므로,
            // 판정 항목이 개수(이름이 Count로 끝남)인데 값이 없으면 0으로 기록한 뒤 평가합니다. "0개 이하" 기준이면 OK가 됩니다.
            if (noDetection
                && toolResult?.Metrics != null
                && step?.UseAcceptance == true
                && !string.IsNullOrWhiteSpace(step.AcceptanceMetricName)
                && step.AcceptanceMetricName.EndsWith("Count", StringComparison.OrdinalIgnoreCase)
                && !toolResult.Metrics.ContainsKey(step.AcceptanceMetricName))
            {
                toolResult.Metrics[step.AcceptanceMetricName] = 0D;
            }

            VisionPipelineAcceptanceResult acceptance = EvaluateAcceptance(step, toolResult);
            if (noDetection
                && acceptance != null
                && !acceptance.Passed
                && !string.IsNullOrWhiteSpace(toolResult?.Message)
                && !VisionPipelineAcceptanceComparison.HasRequirements(step)
                && step?.UseAcceptance == true
                && (step.UseAcceptanceMetricMinimum || step.UseAcceptanceMetricMaximum)
                && !string.IsNullOrWhiteSpace(step.AcceptanceMetricName)
                && toolResult.Metrics?.ContainsKey(step.AcceptanceMetricName) != true)
            {
                acceptance = new VisionPipelineAcceptanceResult { Passed = false, Message = toolResult.Message };
            }

            return acceptance;
        }

        private static void MarkToolRan(VisionToolResult result, Mat input)
        {
            result.Success = true;
            result.ErrorCode = VisionToolErrorCode.None;
            result.ResultStatus = VisionToolResultStatus.Passed;
            result.Exception = null;
            if ((result.ResultImage == null || result.ResultImage.Empty()) && input != null && !input.Empty())
            {
                result.ResultImage?.Dispose();
                result.ResultImage = input.Clone();
            }
        }

        private static void RememberNoDetection(VisionPipelineStep step, IDictionary<string, string> references)
        {
            string name = step?.Name?.Trim() ?? string.Empty;
            foreach (string reference in new[]
            {
                name,
                step?.OutputLayer?.Trim() ?? string.Empty,
                step?.Parameters != null && step.Parameters.TryGetValue(VisionPipelineFixtureFrameService.FrameNameParameter, out string frameName) ? frameName?.Trim() ?? string.Empty : string.Empty
            })
            {
                if (!string.IsNullOrEmpty(reference)) { references[reference] = name; }
            }
        }

        // 뒤 단계가 검출 0개였던 앞 단계를 파라미터(앞 단계 이름, "단계/Feature", 기준 좌표 이름 등)로 참조하면 그 앞 단계 이름을 돌려줍니다.
        // 이미지만 이어 받는 InputLayer는 보지 않습니다. 검출 0개 단계도 입력 이미지를 출력으로 넘기므로 이미지 단계는 그대로 실행됩니다.
        private static string FindNoDetectionDependency(VisionPipelineStep step, IReadOnlyDictionary<string, string> references)
        {
            if (step?.Parameters == null || references.Count == 0)
            {
                return null;
            }

            if (VisionPipelinePointFixtureService.IsPointFixture(step.ToolType))
            {
                return FindPointFixtureDependency(step, references);
            }

            foreach (KeyValuePair<string, string> parameter in step.Parameters)
            {
                if (string.Equals(parameter.Key, VisionPipelineContourRefinement.SourceLayerParameter, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                foreach (string token in (parameter.Value ?? string.Empty).Split(new[] { ',', ';', '/', '|' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    if (references.TryGetValue(token.Trim(), out string source)) { return source; }
                }
            }

            return null;
        }

        private static void RememberNg(
            VisionPipelineStep step,
            string rootStepName,
            IDictionary<string, string> layers,
            IDictionary<string, string> names)
        {
            string name = step?.Name?.Trim() ?? string.Empty;
            string root = string.IsNullOrWhiteSpace(rootStepName) ? name : rootStepName;
            string output = step?.OutputLayer?.Trim();
            if (!string.IsNullOrEmpty(output)) { layers[output] = root; }
            if (!string.IsNullOrEmpty(name)) { names[name] = root; }
            if (VisionPipelinePointFixtureService.IsPointFixture(step?.ToolType))
            {
                string publishedFrame = VisionPipelineFixtureFrameService.GetFrameName(step);
                if (VisionPipelineFixtureFrameService.IsProducer(step) && !string.IsNullOrEmpty(publishedFrame))
                {
                    names[publishedFrame] = root;
                }
                return;
            }

            if (step?.Parameters != null
                && step.Parameters.TryGetValue(VisionPipelineFixtureFrameService.FrameNameParameter, out string frameName)
                && !string.IsNullOrWhiteSpace(frameName))
            {
                names[frameName.Trim()] = root;
            }
        }

        // 뒤 단계가 NG 단계의 출력 이미지나 결과를 받아 쓰면 처음 NG가 난 단계 이름을 돌려줍니다.
        // - 이미지: InputLayer, 또는 키에 Layer가 들어간 파라미터(InputLayerB, SourceLayers)의 레이어 이름
        // - 결과: 키에 Step·Source·Feature·Frame이 들어간 파라미터(SourceStepA, SOURCE_STEP, SOURCE_POINT_1_FEATURE의 "단계/특징",
        //   FIXTURE_FRAME_NAME)의 단계 이름·기준 좌표 이름
        // 키를 가리는 이유는 ThresholdType=Binary, MEAN_TYPES=Mean처럼 레이어·단계 이름과 같은 일반 값 때문에 무관한 단계를 막지 않기 위해서입니다.
        // 오버레이 합치기는 NG 단계의 그림도 모아 보여 주는 단계라 입력 레이어만 봅니다.
        private static string FindNgDependency(
            VisionPipelineStep step,
            IReadOnlyDictionary<string, string> layers,
            IReadOnlyDictionary<string, string> names)
        {
            if (step == null || (layers.Count == 0 && names.Count == 0))
            {
                return null;
            }

            if (!string.IsNullOrWhiteSpace(step.InputLayer) && layers.TryGetValue(step.InputLayer.Trim(), out string inputSource))
            {
                return inputSource;
            }

            string maskLayer = VisionPipelineGrayMeasurement.GetMaskLayer(step);
            if (maskLayer != null && layers.TryGetValue(maskLayer, out string maskSource))
            {
                return maskSource;
            }

            string refineSourceLayer = VisionPipelineContourRefinement.GetSourceLayer(step);
            if (refineSourceLayer != null && layers.TryGetValue(refineSourceLayer, out string refineSource))
            {
                return refineSource;
            }

            if (step.Parameters == null || VisionPipelineOverlayMergeService.IsMergeTool(step.ToolType))
            {
                return null;
            }

            if (VisionPipelinePointFixtureService.IsPointFixture(step.ToolType))
            {
                return FindPointFixtureDependency(step, names);
            }

            foreach (KeyValuePair<string, string> parameter in step.Parameters)
            {
                string key = parameter.Key ?? string.Empty;
                // A condition reads the decision, not the failed step's image or geometry.
                if (VisionPipelineRunCondition.IsKey(key) || VisionPipelineFeatureRoi.IsDisplay(key) || key == VisionPipelineFeatureRoi.Feature) continue;
                if (VisionPipelineParameterLinks.IsKey(key))
                {
                    if (VisionPipelineParameterLinks.IsSourceKey(key) && names.TryGetValue(parameter.Value?.Trim() ?? string.Empty, out string source))
                        return source;
                    continue;
                }
                if (string.Equals(key, VisionPipelineContourRefinement.SourceLayerParameter, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                bool layerReference = key.IndexOf("Layer", StringComparison.OrdinalIgnoreCase) >= 0;
                bool resultReference = key.IndexOf("Step", StringComparison.OrdinalIgnoreCase) >= 0
                    || key.IndexOf("Source", StringComparison.OrdinalIgnoreCase) >= 0
                    || key.IndexOf("Feature", StringComparison.OrdinalIgnoreCase) >= 0
                    || key.IndexOf("Frame", StringComparison.OrdinalIgnoreCase) >= 0;
                if (!layerReference && !resultReference)
                {
                    continue;
                }

                foreach (string token in (parameter.Value ?? string.Empty).Split(new[] { ',', ';', '/', '|' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    string value = token.Trim();
                    if (layerReference && layers.TryGetValue(value, out string layerSource)) { return layerSource; }
                    if (resultReference && names.TryGetValue(value, out string resultSource)) { return resultSource; }
                }
            }

            return null;
        }

        private static string FindPointFixtureDependency(VisionPipelineStep step, IReadOnlyDictionary<string, string> references)
        {
            foreach (string sourceStep in VisionPipelinePointFixtureService.GetSourceStepNames(step.Parameters))
            {
                if (references.TryGetValue(sourceStep, out string root)) { return root; }
            }

            return null;
        }

        private static bool TryCreateMissingDetectionResult(
            VisionPipelineStep step,
            IReadOnlyDictionary<string, string> references,
            Mat input,
            TimeSpan elapsed,
            out VisionPipelineStepResult result)
        {
            result = null;
            string source = FindNoDetectionDependency(step, references);
            if (source == null)
            {
                return false;
            }

            string message = $"No detection from earlier step '{source}'. This step needs that result.";
            VisionToolResult toolResult = new VisionToolResult
            {
                Success = true,
                Message = message,
                Elapsed = elapsed,
                ErrorCode = VisionToolErrorCode.None,
                ResultStatus = VisionToolResultStatus.Passed,
                ResultImage = input != null && !input.Empty() ? input.Clone() : null
            };
            VisionPipelineJudgment.SetObservation(toolResult, VisionPipelineObservation.Unmeasured);
            result = new VisionPipelineStepResult
            {
                Step = step,
                ToolResult = toolResult,
                AcceptancePassed = false,
                AcceptanceMessage = message
            };
            return true;
        }

        private static VisionToolResult ExecuteStep(
            VisionPipelineStep step,
            Mat input,
            CancellationToken stepToken,
            CancellationToken runToken,
            int stepTimeoutMilliseconds,
            string maskLayer,
            Mat selectionMask,
            string refineSourceLayer,
            Mat refineSource,
            VisionPipelineRunResult runResult,
            VisionPipelineSourceFrameId inputFrame)
        {
            Stopwatch stopwatch = Stopwatch.StartNew();

            try
            {
                if (VisionPipelinePointFixtureService.IsPointFixture(step.ToolType))
                {
                    return VisionPipelinePointFixtureService.Execute(step, input, runResult, inputFrame, stepToken);
                }

                if (maskLayer != null)
                {
                    if (selectionMask == null)
                    {
                        string message = string.Format(CultureInfo.CurrentCulture,
                            OpenVisionLanguageService.T("Workbench.MaskStatistics.SourceMismatch"), maskLayer, step.InputLayer);
                        return VisionToolResult.Failed(VisionToolErrorCode.InputLayerMissing, message, stopwatch.Elapsed);
                    }

                    if (!VisionPipelineGrayMeasurement.IsValidMask(selectionMask, input))
                    {
                        string message = string.Format(CultureInfo.CurrentCulture,
                            OpenVisionLanguageService.T("Workbench.MaskStatistics.InvalidImage"), maskLayer);
                        return VisionToolResult.Failed(VisionToolErrorCode.InputImageInvalid, message, stopwatch.Elapsed);
                    }
                }

                Mat refineGray = null;
                if (refineSourceLayer != null)
                {
                    stepToken.ThrowIfCancellationRequested();
                    if (refineSource == null || refineSource.Empty())
                    {
                        return VisionToolResult.Failed(VisionToolErrorCode.InputLayerMissing,
                            VisionPipelineContourRefinement.SourceMismatch(step.InputLayer, refineSourceLayer), stopwatch.Elapsed);
                    }

                    if (!VisionPipelineContourRefinement.IsCompatibleMask(input, refineSource))
                    {
                        return VisionToolResult.Failed(VisionToolErrorCode.InputImageInvalid,
                            VisionPipelineContourRefinement.InvalidMask(step.InputLayer, refineSourceLayer), stopwatch.Elapsed);
                    }

                    stepToken.ThrowIfCancellationRequested();
                    if (!VisionPipelineContourRefinement.TryPrepareGraySource(step, refineSource, out refineGray))
                    {
                        return VisionToolResult.Failed(VisionToolErrorCode.InputImageInvalid,
                            VisionPipelineContourRefinement.InvalidSource(refineSourceLayer), stopwatch.Elapsed);
                    }
                }
                using Mat refineGrayLifetime = refineGray;

                IVisionTool tool = VisionPipelineAppToolFactory.Create(step);
                if (tool == null)
                {
                    stopwatch.Stop();
                    return VisionToolResult.Failed(
                        VisionToolErrorCode.ToolFactoryFailed,
                        $"Vision tool factory returned null for step '{step?.Name}'.",
                        stopwatch.Elapsed);
                }

                using IDisposable toolLifetime = tool as IDisposable;
                Mat convertedInput = null;
                if (tool is GrayRegionStatisticsTool or RotatedCaliperTool or VisionPipelineCaliperEdgePairTool or VisionPipelineCaliperProfilePairsTool
                    && !VisionPipelineGrayMeasurement.TryPrepareInput(step, input, out convertedInput, out string inputError))
                {
                    return VisionToolResult.Failed(VisionToolErrorCode.InputImageInvalid, inputError, stopwatch.Elapsed);
                }

                using Mat convertedInputLifetime = convertedInput;
                Mat toolInput = convertedInput ?? input;
                List<Point2d[]> maskPolygons = null;
                string operation = VisionPipelineStepLinks.Read(step, VisionPipelineRegionMask.Operation);
                using Mat roiMask = VisionPipelineRegionMask.Configured(step)
                    && VisionPipelineRegionMask.TryRead(VisionPipelineStepLinks.Read(step, VisionPipelineRegionMask.Regions), operation, out maskPolygons)
                    ? VisionPipelineRegionMask.Rasterize(maskPolygons, operation, toolInput.Size(), stepToken) : null;
                if (roiMask != null && selectionMask != null) Cv2.BitwiseAnd(roiMask, selectionMask, roiMask);
                VisionToolResult result = roiMask != null || maskLayer != null
                    ? VisionPipelineGrayMeasurement.ExecuteMasked((GrayRegionStatisticsTool)tool, toolInput, roiMask ?? selectionMask,
                        maskLayer ?? OpenVisionLanguageService.T("Workbench.Region.Mask"), stepToken)
                    : tool is ICancellableVisionTool cancellableTool
                        ? cancellableTool.Execute(toolInput, stepToken)
                        : tool.Execute(toolInput);
                if (stepToken.IsCancellationRequested)
                {
                    // 취소 요청 뒤에 돌아온 결과는 중간 상태일 수 있습니다. 툴 내부 결과 목록도 읽지 않고 이미지를 해제합니다.
                    stopwatch.Stop();
                    result?.Dispose();
                    return CreateInterruptedResult(runToken.IsCancellationRequested, stepTimeoutMilliseconds, stopwatch.Elapsed);
                }

                if (result == null)
                {
                    stopwatch.Stop();
                    return VisionToolResult.Failed(
                        VisionToolErrorCode.ToolExecutionException,
                        $"Vision tool '{step?.ToolType ?? "-"}' returned no result.",
                        stopwatch.Elapsed);
                }

                if (roiMask != null && result.Success) VisionPipelineRegionMask.AddOverlays(result.Overlays, maskPolygons);

                if (tool is QrCodeTool && result.QrCodeReading != null)
                {
                    VisionPipelineQrObservation.Capture(result);
                }
                // 툴 게이트 NG·검출 없음 결과는 도구가 만든 관측만 유지합니다.
                if (VisionPipelineJudgment.IsMarked(result))
                {
                    return result;
                }

                try
                {
                    if (tool is CornerTool)
                    {
                        // Corner rectangles and zero-valued area/angle fields mark points, not measured shapes.
                        result.Metrics.Remove(VisionPipelineKnownMetrics.AreaMin);
                        result.Metrics.Remove(VisionPipelineKnownMetrics.AreaMax);
                        result.Metrics.Remove(VisionPipelineKnownMetrics.AreaAvg);
                        result.Metrics.Remove(VisionPipelineKnownMetrics.AngleMin);
                        result.Metrics.Remove(VisionPipelineKnownMetrics.AngleMax);
                        result.Metrics.Remove(VisionPipelineKnownMetrics.AngleAvg);
                        foreach (VisionToolOverlay overlay in result.Overlays)
                        {
                            if (overlay.Kind == VisionToolOverlayKind.Rectangle) { overlay.Kind = VisionToolOverlayKind.Point; }
                        }
                    }
                    VisionPipelineObjectResultCaptureService.Capture(step, input, tool, result);
                    if (tool is ContourTool outline) VisionPipelinePointCollection.CaptureVertices(result, outline);
                    VisionPipelineMatchResultCaptureService.Capture(step, input, tool, result);
                    VisionPipelineGeometryFeatureCaptureService.Capture(step, input, tool, result);
                    VisionPipelineGrayMeasurement.CaptureEvidence(tool, result);
                    if (refineSourceLayer != null && tool is ContourTool contour
                        && (result.Success || result.ErrorCode == VisionToolErrorCode.ContourNoResult))
                    {
                        TreatNoDetectionAsEmptyResult(result, input);
                        string refineError = VisionPipelineContourRefinement.Capture(
                            step, refineGray ?? refineSource, contour, result, stepToken);
                        if (refineError != null)
                        {
                            result.Dispose();
                            return VisionToolResult.Failed(VisionToolErrorCode.InvalidParameter, refineError, stopwatch.Elapsed);
                        }

                        result.Elapsed = stopwatch.Elapsed;
                    }
                }
                catch
                {
                    result.Dispose();
                    throw;
                }

                return result;
            }
            catch (OperationCanceledException ex) when (stepToken.IsCancellationRequested)
            {
                // SDK 툴은 취소를 OperationCanceledException으로 알립니다. 아래 catch-all로 보내면
                // ToolExecutionException으로 분류되므로, 실행 취소면 StepCanceled, 단계 시간 초과면 StepTimeout으로 남깁니다.
                stopwatch.Stop();
                return CreateInterruptedResult(runToken.IsCancellationRequested, stepTimeoutMilliseconds, stopwatch.Elapsed, ex);
            }
            catch (Exception ex)
            {
                stopwatch.Stop();
                return VisionToolResult.Failed(
                    ResolveServiceErrorCode(ex),
                    ex.GetBaseException().Message,
                    stopwatch.Elapsed,
                    ex);
            }
        }

        // 실행 취소와 단계 시간 초과 결과를 한곳에서 만들어, 대기 경로와 툴 실행 경로가 같은 코드·문구를 남기게 합니다.
        private static VisionToolResult CreateInterruptedResult(
            bool runCanceled,
            int stepTimeoutMilliseconds,
            TimeSpan elapsed,
            Exception exception = null)
        {
            return VisionToolResult.Failed(
                runCanceled ? VisionToolErrorCode.StepCanceled : VisionToolErrorCode.StepTimeout,
                runCanceled
                    ? "Step canceled before completion."
                    : $"Step timeout after {stepTimeoutMilliseconds / 1000} seconds.",
                elapsed,
                exception);
        }

        private static bool IsInterruptedResult(VisionToolResult result)
        {
            return result != null
                && !result.Success
                && (result.ErrorCode == VisionToolErrorCode.StepCanceled
                    || result.ErrorCode == VisionToolErrorCode.StepTimeout);
        }

        private static VisionToolErrorCode ResolveServiceErrorCode(Exception exception)
        {
            Exception baseException = exception?.GetBaseException() ?? exception;
            if (baseException is NotSupportedException)
            {
                return VisionToolErrorCode.ToolFactoryFailed;
            }

            if (baseException is ArgumentException
                || baseException is FormatException
                || baseException is InvalidCastException)
            {
                return VisionToolErrorCode.InvalidParameter;
            }

            string message = baseException?.Message ?? string.Empty;
            if (message.IndexOf("factory", StringComparison.OrdinalIgnoreCase) >= 0
                || message.IndexOf("Unsupported vision tool", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return VisionToolErrorCode.ToolFactoryFailed;
            }

            return VisionToolErrorCode.ToolExecutionException;
        }

        private static VisionPipelineStepResult CreateFailedStepResult(
            VisionPipelineStep step,
            StepRuntimeValidationResult validation,
            TimeSpan elapsed,
            Exception exception = null)
        {
            VisionToolResult failedResult = VisionToolResult.Failed(
                validation?.ErrorCode ?? VisionToolErrorCode.Unknown,
                validation?.Message ?? string.Empty,
                elapsed,
                exception);
            VisionPipelineAcceptanceResult failedAcceptance = EvaluateAcceptance(step, failedResult);
            return new VisionPipelineStepResult
            {
                Step = step,
                ToolResult = failedResult,
                AcceptancePassed = failedAcceptance.Passed,
                AcceptanceMessage = failedAcceptance.Message
            };
        }

        internal static VisionPipelineAcceptanceResult EvaluateAcceptance(
            VisionPipelineStep step,
            VisionToolResult toolResult)
        {
            if (toolResult?.ErrorCode == VisionToolErrorCode.StepCanceled)
            {
                return new VisionPipelineAcceptanceResult
                {
                    Passed = false,
                    Message = toolResult.Message ?? "Pipeline step was canceled."
                };
            }

            if (step?.UseAcceptance == true)
            {
                if (!IsFinite(step.MaxElapsedMilliseconds))
                {
                    return CreateAcceptanceFailure("MaxElapsedMilliseconds must be finite.");
                }

                if (step.UseAcceptanceMetricMinimum && !IsFinite(step.AcceptanceMetricMinimum))
                {
                    return CreateAcceptanceFailure("Acceptance metric minimum must be finite.");
                }

                if (step.UseAcceptanceMetricMaximum && !IsFinite(step.AcceptanceMetricMaximum))
                {
                    return CreateAcceptanceFailure("Acceptance metric maximum must be finite.");
                }

                if ((step.UseAcceptanceMetricMinimum || step.UseAcceptanceMetricMaximum)
                    && !string.IsNullOrWhiteSpace(step.AcceptanceMetricName)
                    && toolResult?.Metrics != null
                    && toolResult.Metrics.TryGetValue(step.AcceptanceMetricName, out double metricValue)
                    && !IsFinite(metricValue))
                {
                    return CreateAcceptanceFailure($"Metric '{step.AcceptanceMetricName}' must be finite.");
                }
            }

            return VisionPipelineAcceptanceComparison.Combine(step, toolResult, VisionPipelineAcceptanceEvaluator.Evaluate(step, toolResult));
        }

        private static VisionPipelineAcceptanceResult CreateAcceptanceFailure(string message)
        {
            return new VisionPipelineAcceptanceResult
            {
                Passed = false,
                Message = message
            };
        }

        private static bool IsFinite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);

        private static void NotifyStepResult(
            Action<VisionPipelineStepExecutionUpdate> stepUpdate,
            VisionPipelineStep step,
            VisionPipelineStepResult stepResult)
        {
            if (stepUpdate == null)
            {
                return;
            }

            VisionToolResult toolResult = stepResult?.ToolResult;
            VisionPipelineAcceptanceResult acceptance = new VisionPipelineAcceptanceResult
            {
                Passed = stepResult?.AcceptancePassed == true,
                Message = stepResult?.AcceptanceMessage ?? string.Empty
            };
            string resultMessage = string.IsNullOrWhiteSpace(toolResult?.Message)
                ? acceptance.Message
                : toolResult.Message;

            stepUpdate(new VisionPipelineStepExecutionUpdate
            {
                Step = step,
                Status = VisionPipelineResultSummaryService.ResolveStatus(stepResult),
                Message = resultMessage,
                StepResult = stepResult
            });
        }

        internal static Task<VisionPipelineStepCompletion> WaitForStepCompletionStatusAsync(
            Task<VisionToolResult> runTask,
            int timeoutMilliseconds,
            CancellationToken cancellationToken,
            CancellationTokenSource stepCancellation = null) =>
            WaitForStepCoreAsync(runTask, timeoutMilliseconds, cancellationToken, stepCancellation, null);

        private static async Task<VisionPipelineStepCompletion> WaitForStepCoreAsync(
            Task<VisionToolResult> runTask,
            int timeoutMilliseconds,
            CancellationToken cancellationToken,
            CancellationTokenSource stepCancellation,
            StepDeadline deadline)
        {
            if (runTask == null)
            {
                throw new ArgumentNullException(nameof(runTask));
            }

            VisionPipelineStepCompletionStatus status;
            if (deadline != null)
            {
                // The watchdog owns cancellation. Always drain; the worker records when it actually finished.
                // The caller observes normal faults when it awaits the typed task. Late faults are logged below.
                await ((Task)runTask).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
                status = deadline.Completion ?? deadline.StatusAtExit(cancellationToken);
            }
            else
            {
                if (runTask.IsCompleted)
                    return new VisionPipelineStepCompletion(VisionPipelineStepCompletionStatus.Completed, workerDrained: true);

                // Standalone callers have no watchdog and still need a finite timeout.
                using var waitCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                Task delayTask = Task.Delay(timeoutMilliseconds, waitCancellation.Token);
                if (ReferenceEquals(await Task.WhenAny(runTask, delayTask).ConfigureAwait(false), runTask))
                {
                    waitCancellation.Cancel();
                    return new VisionPipelineStepCompletion(VisionPipelineStepCompletionStatus.Completed, workerDrained: true);
                }
                status = cancellationToken.IsCancellationRequested
                    ? VisionPipelineStepCompletionStatus.Canceled : VisionPipelineStepCompletionStatus.TimedOut;
            }

            if (status == VisionPipelineStepCompletionStatus.Completed)
                return new VisionPipelineStepCompletion(status, workerDrained: true);

            // 작업 스레드가 입력 Mat과 툴을 쓰고 있으므로 끝날 때까지 기다리는 계약은 유지합니다.
            // 기다리기 전에 단계 토큰을 취소해야 취소를 지원하는 툴이 다음 확인 지점에서 멈추고, 대기가 툴 전체 실행 시간만큼 길어지지 않습니다.
            // 이미 실행 중인 OpenCV 네이티브 호출 하나는 중간에 끊을 수 없어 그 호출이 끝날 때까지는 기다립니다.
            CancelStep(stepCancellation);
            Exception drainException = null;
            try
            {
                VisionToolResult lateResult = await runTask.ConfigureAwait(false);
                lateResult?.ResultImage?.Dispose();
            }
            catch (Exception ex)
            {
                drainException = ex;
                OVLog.Write(
                    LogCategory.Vision,
                    LogLevel.Warning,
                    "A timed-out pipeline step failed while its resources were being drained.",
                    ex.GetBaseException().Message);
            }

            return new VisionPipelineStepCompletion(status, workerDrained: true, drainException: drainException);
        }

        private static void CancelStep(CancellationTokenSource stepCancellation)
        {
            if (stepCancellation == null)
            {
                return;
            }

            try
            {
                stepCancellation.Cancel();
            }
            catch (ObjectDisposedException)
            {
                // 단계가 이미 끝나 토큰 원본이 해제된 경우입니다. 멈출 작업이 없으므로 무시합니다.
            }
            catch (AggregateException ex)
            {
                // 툴이 등록한 취소 콜백의 예외입니다. 작업 종료 대기는 계속해야 하므로 기록만 남깁니다.
                OVLog.Write(
                    LogCategory.Vision,
                    LogLevel.Warning,
                    "A pipeline step cancellation callback failed.",
                    ex.GetBaseException().Message);
            }
        }

        // 단계 시간 초과를 스레드 풀 밖의 전용 스레드에서 잽니다.
        // SDK Matching 등은 Parallel.ForEach로 스레드 풀 스레드를 모두 쓰므로, 그동안 Task.Delay와 타이머 콜백이 실행되지 못해
        // 시간 초과가 툴이 스스로 끝날 때까지 감지되지 않았습니다(2048x2048 Matching에서 500 ms 제한이 약 11.6 s 뒤에 감지됨).
        // 전용 스레드가 마감 시각에 단계 토큰을 취소하면 취소를 지원하는 툴이 다음 확인 지점에서 멈추고, 단계 작업이 끝나면서
        // StepTimeout 결과가 돌아옵니다. 실행 토큰(중지)은 취소하는 스레드에서 바로 전달되므로 이 감시가 필요 없습니다.
        // 감시 스레드는 처음 쓸 때 하나만 만들고 프로세스가 끝날 때까지 대기합니다(백그라운드 스레드).
        private sealed class StepDeadline : IDisposable
        {
            private static readonly object Sync = new object();
            private static readonly List<StepDeadline> Pending = new List<StepDeadline>();
            private static readonly AutoResetEvent Changed = new AutoResetEvent(false);
            private static Thread watchdog;
            private static long nextWakeTimestamp = long.MaxValue;

            private readonly CancellationTokenSource source;
            private readonly long deadlineTimestamp;

            private StepDeadline(CancellationTokenSource source, long deadlineTimestamp)
            {
                this.source = source;
                this.deadlineTimestamp = deadlineTimestamp;
            }

            public VisionPipelineStepCompletionStatus? Completion { get; private set; }

            public void RecordCompletion(CancellationToken caller) => Completion = StatusAtExit(caller);

            public VisionPipelineStepCompletionStatus StatusAtExit(CancellationToken caller)
            {
                bool expired = Stopwatch.GetTimestamp() >= deadlineTimestamp;
                if (caller.IsCancellationRequested) return VisionPipelineStepCompletionStatus.Canceled;
                return expired
                    ? VisionPipelineStepCompletionStatus.TimedOut : VisionPipelineStepCompletionStatus.Completed;
            }

            public static StepDeadline Start(CancellationTokenSource source, int timeoutMilliseconds)
            {
                if (source == null || timeoutMilliseconds <= 0)
                {
                    return null;
                }

                long deadline = Stopwatch.GetTimestamp()
                    + (long)(timeoutMilliseconds * (double)Stopwatch.Frequency / 1000D);
                StepDeadline entry = new StepDeadline(source, deadline);
                lock (Sync)
                {
                    Pending.Add(entry);
                    if (watchdog == null)
                    {
                        watchdog = new Thread(Run)
                        {
                            IsBackground = true,
                            Name = "OpenVisionLab pipeline step deadline"
                        };
                        watchdog.UnsafeStart();
                    }

                    // 완료된 단계의 예약 시각에는 일찍 깰 수 있지만, 더 빠른 마감은 즉시 알려야 합니다.
                    if (deadline < nextWakeTimestamp)
                    {
                        nextWakeTimestamp = deadline;
                        Changed.Set();
                    }
                }

                return entry;
            }

            // 단계가 끝나면 마감 감시에서 뺍니다. 감시 스레드가 이미 꺼낸 항목은 해제된 토큰 원본을 취소하려 할 수 있으나
            // CancelStep이 ObjectDisposedException을 무시하고, 끝난 단계의 토큰은 더 읽는 곳이 없습니다.
            public void Dispose()
            {
                lock (Sync)
                {
                    Pending.Remove(this);
                }
            }

            private static void Run()
            {
                while (true)
                {
                    List<CancellationTokenSource> due = null;
                    int waitMilliseconds = Timeout.Infinite;
                    lock (Sync)
                    {
                        long now = Stopwatch.GetTimestamp();
                        nextWakeTimestamp = long.MaxValue;
                        for (int index = Pending.Count - 1; index >= 0; index--)
                        {
                            StepDeadline entry = Pending[index];
                            if (entry.deadlineTimestamp <= now)
                            {
                                (due ??= new List<CancellationTokenSource>()).Add(entry.source);
                                Pending.RemoveAt(index);
                                continue;
                            }

                            nextWakeTimestamp = Math.Min(nextWakeTimestamp, entry.deadlineTimestamp);
                        }

                        if (nextWakeTimestamp != long.MaxValue)
                        {
                            long remaining = (nextWakeTimestamp - now) * 1000L / Stopwatch.Frequency + 1L;
                            waitMilliseconds = (int)Math.Min(remaining, int.MaxValue);
                        }
                    }

                    if (due == null)
                    {
                        Changed.WaitOne(waitMilliseconds);
                        continue;
                    }

                    foreach (CancellationTokenSource source in due)
                    {
                        CancelStep(source);
                    }
                }
            }
        }

        internal static async Task<bool> WaitForStepCompletionAsync(
            Task<VisionToolResult> runTask,
            int timeoutMilliseconds,
            CancellationToken cancellationToken)
        {
            VisionPipelineStepCompletion completion = await WaitForStepCompletionStatusAsync(
                runTask,
                timeoutMilliseconds,
                cancellationToken).ConfigureAwait(false);
            return completion.CompletedWithinDeadline;
        }

        private static StepRuntimeValidationResult ValidateStepConfiguration(
            VisionPipelineStep step, string primarySourceLayer, bool inputWasWritten, bool refineSourceWasWritten)
        {
            if (step == null)
            {
                return new StepRuntimeValidationResult
                {
                    ErrorCode = VisionToolErrorCode.InvalidParameter,
                    Message = "Pipeline step is missing."
                };
            }

            if (string.IsNullOrWhiteSpace(step.InputLayer))
            {
                return new StepRuntimeValidationResult
                {
                    ErrorCode = VisionToolErrorCode.InputLayerMissing,
                    Message = $"{step.Name ?? "Step"} input layer is required."
                };
            }

            if (string.IsNullOrWhiteSpace(step.OutputLayer))
            {
                return new StepRuntimeValidationResult
                {
                    ErrorCode = VisionToolErrorCode.InvalidParameter,
                    Message = $"{step.Name} output layer is required."
                };
            }

            if (string.IsNullOrWhiteSpace(step.ToolType))
            {
                return new StepRuntimeValidationResult
                {
                    ErrorCode = VisionToolErrorCode.ToolFactoryFailed,
                    Message = $"{step.Name ?? "Step"} tool type is required."
                };
            }

            string sourceError = VisionPipelineMeasurementRangeTool.GetSourceError(step, primarySourceLayer, inputWasWritten)
                ?? VisionPipelineContourRefinement.GetSettingsError(step)
                ?? VisionPipelineContourRefinement.GetSourceError(step, primarySourceLayer, refineSourceWasWritten);
            if (sourceError != null)
            {
                return new StepRuntimeValidationResult
                {
                    ErrorCode = VisionToolErrorCode.InvalidParameter,
                    Message = sourceError
                };
            }

            return new StepRuntimeValidationResult();
        }

        private static StepRuntimeValidationResult ValidateStepInput(
            VisionPipelineStep step, Mat input, TransformedSourceCoverage sourceCoverage)
        {
            if (input == null || input.Empty())
            {
                return new StepRuntimeValidationResult
                {
                    ErrorCode = VisionToolErrorCode.InputLayerMissing,
                    Message = $"Input layer '{step?.InputLayer ?? "-"}' has no image."
                };
            }

            if (VisionPipelineRegionMask.Configured(step))
            {
                string error = VisionPipelineRegionMask.ValidateSettings(step);
                if (error != null) return InvalidRoi(step, error);

                VisionPipelineRegionMask.TryRead(VisionPipelineStepLinks.Read(step, VisionPipelineRegionMask.Regions),
                    VisionPipelineStepLinks.Read(step, VisionPipelineRegionMask.Operation), out var polygons);
                Size imageSize = input.Size();
                foreach (Point2d[] polygon in polygons)
                {
                    if (!VisionPipelineRegionMask.Fits(polygon, imageSize))
                        return InvalidRoi(step, OpenVisionLanguageService.T("Workbench.Region.Outside"));
                    if (sourceCoverage.Producer != null && (!sourceCoverage.TryContains(imageSize, VisionPipelineRegionMask.Bounds(polygon), out bool covered) || !covered))
                        return InvalidRoi(step, OpenVisionLanguageService.T("Workbench.Region.SourceCoverage"));
                }
            }

            IDictionary<string, string> parameters = step?.Parameters;
            bool corner = VisionPipelineNormalizer.NormalizeToolType(step?.ToolType) == "corner";
            bool grayStatisticsRoi = sourceCoverage.Producer != null
                && VisionPipelineNormalizer.NormalizeToolType(step?.ToolType) == "grayregionstatistics";
            string roiFlag = grayStatisticsRoi ? nameof(GrayRegionStatisticsToolProperty.UseRoi) : "USE_ROI";
            bool useRoi = GetBool(parameters, roiFlag, false);
            bool useMultiRoi = !grayStatisticsRoi && GetBool(parameters, "USE_MULTI_ROI", false);
            if (!useRoi && (!useMultiRoi || (!corner && sourceCoverage.Producer == null)))
            {
                return new StepRuntimeValidationResult();
            }

            int imageWidth = input.Width;
            int imageHeight = input.Height;
            string parameterName = grayStatisticsRoi ? nameof(GrayRegionStatisticsToolProperty.Roi) : useMultiRoi ? "CvROIS" : "CvROI";
            string value = GetValue(parameters, parameterName);
            if (corner && !useMultiRoi && string.IsNullOrWhiteSpace(value)) { value = "0,0,0,0"; }
            if (string.IsNullOrWhiteSpace(value))
            {
                string enabledParameter = useRoi ? roiFlag : "USE_MULTI_ROI";
                return InvalidRoi(step, $"{parameterName} is required when {enabledParameter}=true.");
            }

            string[] entries = useMultiRoi
                ? value.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries)
                : new[] { value };
            if (entries.Length == 0)
            {
                return InvalidRoi(step, $"{parameterName} must contain at least one ROI.");
            }

            for (int index = 0; index < entries.Length; index++)
            {
                string entryLabel = useMultiRoi ? $"ROI #{index + 1}" : "ROI";
                if (!TryParseRect(entries[index], out Rect roi))
                {
                    return InvalidRoi(
                        step,
                        $"{entryLabel} is malformed. Expected x,y,width,height.");
                }

                // The SDK interprets an empty Corner rectangle as the whole image.
                if (corner && (roi.Width == 0 || roi.Height == 0)) { roi = new Rect(0, 0, imageWidth, imageHeight); }
                string message = ValidateRoi(roi, imageWidth, imageHeight, entryLabel);
                if (!string.IsNullOrWhiteSpace(message))
                {
                    return InvalidRoi(step, message);
                }

                if (sourceCoverage.Producer != null)
                {
                    if (!sourceCoverage.TryContains(input.Size(), roi, out bool contained))
                    {
                        return InvalidRoi(step, $"{entryLabel} could not be validated because the source coverage of {sourceCoverage.Producer} is unavailable.");
                    }

                    if (!contained)
                    {
                        return InvalidRoi(step, $"{entryLabel} includes pixels outside the valid source coverage of {sourceCoverage.Producer}. "
                            + $"ROI=({roi.X},{roi.Y},{roi.Width},{roi.Height}).");
                    }
                }
            }

            return new StepRuntimeValidationResult();
        }

        private static StepRuntimeValidationResult InvalidRoi(VisionPipelineStep step, string message)
        {
            return new StepRuntimeValidationResult
            {
                ErrorCode = VisionPipelineNormalizer.NormalizeToolType(step?.ToolType) == "corner"
                    ? VisionToolErrorCode.CornerRoiInvalid : VisionToolErrorCode.InvalidRoi,
                Message = $"{step?.Name ?? "Step"} {message}"
            };
        }

        private static string ValidateRoi(Rect roi, int imageWidth, int imageHeight, string label)
        {
            if (roi.Width <= 0 || roi.Height <= 0)
            {
                return $"{label} has an invalid size. ROI=({roi.X},{roi.Y},{roi.Width},{roi.Height}), Image={imageWidth}x{imageHeight}.";
            }

            long right = (long)roi.X + roi.Width;
            long bottom = (long)roi.Y + roi.Height;
            if (roi.X < 0 || roi.Y < 0 || right > imageWidth || bottom > imageHeight)
            {
                return $"{label} is outside the input image. ROI=({roi.X},{roi.Y},{roi.Width},{roi.Height}), Image={imageWidth}x{imageHeight}.";
            }

            return null;
        }

        private static bool GetBool(IDictionary<string, string> parameters, string key, bool defaultValue)
        {
            string value = GetValue(parameters, key);
            return bool.TryParse(value, out bool result) ? result : defaultValue;
        }

        private static bool TryParseRect(string value, out Rect rect)
        {
            rect = default;
            if (string.IsNullOrWhiteSpace(value))
            {
                return false;
            }

            string[] parts = value.Split(',');
            if (parts.Length != 4)
            {
                return false;
            }

            if (!int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int x)
                || !int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int y)
                || !int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out int width)
                || !int.TryParse(parts[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out int height))
            {
                return false;
            }

            rect = new Rect(x, y, width, height);
            return true;
        }

        private static string GetValue(IDictionary<string, string> parameters, string key)
        {
            if (parameters == null || string.IsNullOrWhiteSpace(key))
            {
                return null;
            }

            foreach (KeyValuePair<string, string> item in parameters)
            {
                if (string.Equals(item.Key, key, StringComparison.OrdinalIgnoreCase))
                {
                    return item.Value;
                }
            }

            return null;
        }
    }
}
