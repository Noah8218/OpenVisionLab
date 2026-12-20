using OpenVisionLab.Vision2D.Pipeline;
using OpenVisionLab.Vision2D.Result;
using OpenVisionLab.Vision2D.Tool;
using OpenCvSharp;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace OpenVisionLab
{
    public sealed class VisionRecipeRunner
    {
        public const string DefaultInputLayer = "Main";
        public const int DefaultStepTimeoutMilliseconds = 60000;

        public async Task<VisionRecipeRunResult> RunAsync(
            string recipeXmlPath,
            Mat sourceImage,
            CancellationToken cancellationToken = default(CancellationToken))
        {
            return await RunAsync(recipeXmlPath, sourceImage, DefaultInputLayer, DefaultStepTimeoutMilliseconds, cancellationToken).ConfigureAwait(false);
        }

        public async Task<VisionRecipeRunResult> RunAsync(
            string recipeXmlPath,
            Mat sourceImage,
            string inputLayerName,
            int stepTimeoutMilliseconds,
            CancellationToken cancellationToken = default(CancellationToken))
        {
            if (string.IsNullOrWhiteSpace(recipeXmlPath))
            {
                throw new ArgumentException("Recipe XML path is required.", nameof(recipeXmlPath));
            }

            if (!File.Exists(recipeXmlPath))
            {
                throw new FileNotFoundException("Recipe XML file was not found.", recipeXmlPath);
            }

            if (sourceImage == null || sourceImage.Empty())
            {
                throw new ArgumentException("Source image is required.", nameof(sourceImage));
            }

            if (stepTimeoutMilliseconds <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(stepTimeoutMilliseconds), "Step timeout must be greater than 0.");
            }

            byte[] originalXmlBytes = File.ReadAllBytes(recipeXmlPath);
            if (!SerializeHelper.TryLoadFromXmlBytes(
                    originalXmlBytes,
                    out VisionPipeline pipeline,
                    out Exception loadException)
                || pipeline == null)
            {
                if (loadException is VisionPipelineXmlSchemaException schemaException)
                {
                    throw schemaException;
                }

                throw new InvalidOperationException($"Recipe XML could not be loaded: {recipeXmlPath}");
            }

            return await RunAsync(
                pipeline,
                sourceImage,
                inputLayerName,
                stepTimeoutMilliseconds,
                cancellationToken,
                null,
                originalXmlBytes, recipeXmlPath: recipeXmlPath).ConfigureAwait(false);
        }

        public async Task<VisionRecipeRunResult> RunAsync(
            VisionPipeline pipeline,
            Mat sourceImage,
            CancellationToken cancellationToken = default(CancellationToken))
        {
            return await RunAsync(pipeline, sourceImage, DefaultInputLayer, DefaultStepTimeoutMilliseconds, cancellationToken).ConfigureAwait(false);
        }

        public async Task<VisionRecipeRunResult> RunAsync(
            VisionPipeline pipeline,
            Mat sourceImage,
            string inputLayerName,
            int stepTimeoutMilliseconds,
            CancellationToken cancellationToken = default(CancellationToken))
        {
            return await RunAsync(
                pipeline,
                sourceImage,
                inputLayerName,
                stepTimeoutMilliseconds,
                cancellationToken,
                null,
                null).ConfigureAwait(false);
        }

        internal Task<VisionRecipeRunResult> RunAsync(VisionPipeline pipeline, Mat sourceImage, string inputLayerName,
            int stepTimeoutMilliseconds, CancellationToken cancellationToken, IReadOnlyDictionary<string, Mat> additionalSources,
            bool pipelineIsNormalized = false, Action<VisionRecipeRunResult> onFailure = null)
        {
            return RunAsync(pipeline, sourceImage, inputLayerName, stepTimeoutMilliseconds, cancellationToken, null, null,
                additionalSources, pipelineIsNormalized: pipelineIsNormalized, onFailure: onFailure);
        }

        internal Task<VisionRecipeRunResult> RunPlanarMeasurementAsync(
            VisionPipeline pipeline, Mat sourceImage, string sourceLayer,
            VisionPlanarMeasurementBinding planarBinding, CancellationToken cancellationToken = default)
        {
            if (planarBinding == null) { throw new ArgumentNullException(nameof(planarBinding)); }

            return RunAsync(pipeline, sourceImage, sourceLayer, DefaultStepTimeoutMilliseconds, cancellationToken,
                null, null, planarBinding: planarBinding);
        }

        private async Task<VisionRecipeRunResult> RunAsync(
            VisionPipeline pipeline,
            Mat sourceImage,
            string inputLayerName,
            int stepTimeoutMilliseconds,
            CancellationToken cancellationToken,
            string originalXmlText,
            byte[] originalXmlBytes, IReadOnlyDictionary<string, Mat> additionalSources = null,
            VisionPlanarMeasurementBinding planarBinding = null, bool pipelineIsNormalized = false,
            string recipeXmlPath = null, Action<VisionRecipeRunResult> onFailure = null)
        {
            if (pipeline == null)
            {
                throw new ArgumentNullException(nameof(pipeline));
            }

            if (sourceImage == null || sourceImage.Empty())
            {
                throw new ArgumentException("Source image is required.", nameof(sourceImage));
            }

            if (stepTimeoutMilliseconds <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(stepTimeoutMilliseconds), "Step timeout must be greater than 0.");
            }

            string sourceLayer = string.IsNullOrWhiteSpace(inputLayerName) ? DefaultInputLayer : inputLayerName;
            VisionPipelineExecutionPlan executionPlan = VisionPipelineExecutionPlan.Create(
                pipeline,
                originalXmlText,
                originalXmlBytes,
                pipelineIsNormalized,
                recipeXmlPath);
            VisionPipelineValidationResult validation = VisionPipelineValidator.Validate(
                executionPlan.EffectivePipeline,
                new[] { sourceLayer }.Concat(additionalSources?.Keys ?? Enumerable.Empty<string>()),
                sourceLayer);
            if (planarBinding != null
                && VisionPipelinePlanarMeasurementRun.FindTargetError(executionPlan.EffectivePipeline, planarBinding) is string targetError)
            {
                validation.Errors.Add(targetError);
            }
            if (!validation.Success)
            {
                throw new VisionPipelineValidationException(validation);
            }

            List<string> normalizationMessages = executionPlan.NormalizationChanges
                .Select(change => change.Message)
                .Where(message => !string.IsNullOrWhiteSpace(message))
                .Distinct(StringComparer.Ordinal)
                .ToList();

            using (VisionPipelineContext context = new VisionPipelineContext())
            {
                context.SetLayer(sourceLayer, sourceImage);
                foreach (var source in additionalSources ?? new Dictionary<string, Mat>())
                {
                    if (string.IsNullOrWhiteSpace(source.Key) || string.Equals(source.Key, DefaultInputLayer, StringComparison.OrdinalIgnoreCase) || string.Equals(source.Key, sourceLayer, StringComparison.OrdinalIgnoreCase) || source.Value == null || source.Value.Empty()) { throw new ArgumentException("Invalid additional input snapshot: " + source.Key); }
                    context.SetLayer(source.Key, source.Value);
                }
                VisionPipelinePlanarMeasurementRun planarRun = null;
                if (planarBinding != null)
                {
                    using Mat nativeSnapshot = context.GetLayer(sourceLayer);
                    planarRun = new VisionPipelinePlanarMeasurementRun(planarBinding, sourceLayer, nativeSnapshot);
                }

                VisionPipelineRunResult runResult = null;
                try
                {
                    runResult = await VisionPipelineExecutionService.RunPreparedAsync(
                        executionPlan.EffectivePipeline,
                        context,
                        stepTimeoutMilliseconds,
                        cancellationToken,
                        null,
                        executionPlan.NormalizationChanges,
                        planarRun,
                        sourceLayer).ConfigureAwait(false);

                    VisionRecipeRunResult created = CreateResult(executionPlan, context, runResult, normalizationMessages, planarRun);
                    created.ValidationWarnings = validation.Warnings.ToList();
                    if (!created.Success && onFailure != null)
                    {
                        try { onFailure(created); }
                        catch { created.Dispose(); throw; }
                    }
                    return created;
                }
                finally
                {
                    DisposeStepResultImages(runResult);
                }
            }
        }

        private static VisionRecipeRunResult CreateResult(
            VisionPipelineExecutionPlan executionPlan,
            VisionPipelineContext context,
            VisionPipelineRunResult runResult,
            IEnumerable<string> normalizationMessages,
            VisionPipelinePlanarMeasurementRun planarRun)
        {
            List<VisionRecipeStepRunSummary> steps = CreateStepSummaries(
                executionPlan?.EffectivePipeline,
                runResult,
                planarRun);
            VisionRecipeStepRunSummary lastOutputStep = steps
                .LastOrDefault(step => step.HasResultImage && !string.IsNullOrWhiteSpace(step.OutputLayer));

            string finalLayer = lastOutputStep?.OutputLayer ?? string.Empty;
            Mat resultImage = null;
            if (!string.IsNullOrWhiteSpace(finalLayer))
            {
                resultImage = context.GetLayer(finalLayer);
            }

            if (resultImage == null || resultImage.Empty())
            {
                resultImage?.Dispose();
                resultImage = CloneLastStepImage(runResult);
            }

            return new VisionRecipeRunResult
            {
                PipelineName = executionPlan?.EffectivePipeline?.Name ?? string.Empty,
                Success = runResult?.Success == true,
                Message = ResolveRunMessage(runResult),
                FinalLayer = finalLayer,
                FinalStepName = lastOutputStep?.Name ?? string.Empty,
                FinalToolType = lastOutputStep?.ToolType ?? string.Empty,
                ResultImage = resultImage,
                ResultImageWidth = resultImage != null && !resultImage.Empty() ? resultImage.Width : 0,
                ResultImageHeight = resultImage != null && !resultImage.Empty() ? resultImage.Height : 0,
                TotalMilliseconds = steps.Sum(step => step.ElapsedMilliseconds),
                Steps = steps,
                NormalizationMessages = (normalizationMessages ?? Enumerable.Empty<string>()).ToList(),
                PipelineRunResult = runResult,
                ExecutionProvenance = executionPlan?.Provenance,
                EffectivePipeline = executionPlan?.EffectivePipeline,
                OriginalPipelineXmlBytes = executionPlan?.OriginalPipelineXmlBytes,
                EffectivePipelineXmlBytes = executionPlan?.EffectivePipelineXmlBytes
            };
        }

        private static List<VisionRecipeStepRunSummary> CreateStepSummaries(
            VisionPipeline pipeline,
            VisionPipelineRunResult runResult,
            VisionPipelinePlanarMeasurementRun planarRun)
        {
            List<VisionPipelineStepResult> stepResults = runResult?.StepResults ?? new List<VisionPipelineStepResult>();
            List<VisionRecipeStepRunSummary> summaries = new List<VisionRecipeStepRunSummary>();
            IReadOnlyList<VisionPipelineStepResultSummary> resultSummaries =
                VisionPipelineResultSummaryService.CreateStepSummaries(pipeline, runResult);
            for (int i = 0; i < resultSummaries.Count; i++)
            {
                VisionPipelineStepResultSummary resultSummary = resultSummaries[i];
                VisionPipelineStepResult stepResult = i < stepResults.Count
                    && ReferenceEquals(stepResults[i]?.Step, pipeline?.Steps?.ElementAtOrDefault(i))
                    ? stepResults[i]
                    : stepResults.FirstOrDefault(result => ReferenceEquals(result?.Step, pipeline?.Steps?.ElementAtOrDefault(i)));
                VisionPipelineStep step = pipeline?.Steps?.ElementAtOrDefault(i) ?? stepResult?.Step;
                string resolvedMessage = resultSummary.Message;
                List<VisionRecipeOverlaySummary> overlays = CreateOverlaySummaries(stepResult?.ToolResult?.Overlays);
                Dictionary<string, double> metrics = VisionPipelineMetricEnrichmentService.CreateEnrichedMetrics(
                    stepResult?.ToolResult?.Metrics,
                    stepResult?.ToolResult?.Overlays,
                    planarRun?.AppliesTo(step) == true ? VisionPipelinePlanarMeasurementRun.WithoutScalarScale(step) : step);
                summaries.Add(new VisionRecipeStepRunSummary
                {
                    Index = i + 1,
                    Name = step?.Name ?? string.Empty,
                    ToolType = step?.ToolType ?? string.Empty,
                    Enabled = step?.Enabled == true,
                    InputLayer = step?.InputLayer ?? string.Empty,
                    OutputLayer = step?.OutputLayer ?? string.Empty,
                    Status = resultSummary.Status,
                    ToolSuccess = resultSummary.IsToolError == false && stepResult?.ToolResult?.Success == true,
                    Success = resultSummary.Success,
                    IsNoDetection = resultSummary.IsNoDetection,
                    Skipped = resultSummary.Skipped,
                    Executed = resultSummary.Executed,
                    ExecutionState = resultSummary.ExecutionState,
                    // 판정 조건이 없어도 툴 게이트 NG·앞 단계 결과 없음 NG는 시퀀스가 판정을 내린 것이므로 평가됨으로 기록합니다
                    // (안정 계약 "검출 결과와 판정 기준"). 이 값이 false면 여러 장 테스트가 NG 단계를 OK로 셉니다.
                    AcceptanceEvaluated = resultSummary.Executed && (step?.UseAcceptance == true || resultSummary.IsAcceptanceNg),
                    AcceptancePassed = stepResult?.AcceptancePassed == true,
                    AcceptanceMessage = stepResult?.AcceptanceMessage ?? resultSummary.AcceptanceMessage,
                    ElapsedMilliseconds = resultSummary.ElapsedMilliseconds,
                    Message = resolvedMessage,
                    ErrorCode = resultSummary.ErrorCode,
                    ErrorName = resultSummary.ErrorName,
                    ResultStatus = resultSummary.ResultStatus,
                    DiagnosticHint = resultSummary.DiagnosticHint,
                    SuggestedFix = resultSummary.SuggestedFix,
                    HasResultImage = stepResult?.ToolResult?.ResultImage != null
                        && !stepResult.ToolResult.ResultImage.Empty(),
                    ResultImageWidth = stepResult?.ToolResult?.ResultImage != null
                        && !stepResult.ToolResult.ResultImage.Empty()
                            ? stepResult.ToolResult.ResultImage.Width
                            : 0,
                    ResultImageHeight = stepResult?.ToolResult?.ResultImage != null
                        && !stepResult.ToolResult.ResultImage.Empty()
                            ? stepResult.ToolResult.ResultImage.Height
                            : 0,
                    ResultImageChannelCount = stepResult?.ToolResult?.ResultImage != null
                        && !stepResult.ToolResult.ResultImage.Empty()
                            ? stepResult.ToolResult.ResultImage.Channels()
                            : 0,
                    OverlayCount = resultSummary.OverlayCount,
                    MetricCount = metrics.Count,
                    ParameterCount = step?.Parameters?.Count ?? 0,
                    Parameters = new Dictionary<string, string>(
                        step?.Parameters ?? new Dictionary<string, string>(),
                        StringComparer.OrdinalIgnoreCase),
                    Metrics = metrics,
                    MetricsText = VisionPipelineKnownMetrics.FormatMetrics(metrics),
                    Overlays = overlays,
                    ObjectResults = VisionPipelineObjectResultStore.Get(stepResult?.ToolResult).ToList(),
                    InstanceResults = VisionPipelineInstanceResultStore.Get(stepResult?.ToolResult)
                        .Select(item => item.Clone())
                        .ToList(),
                    MatchResults = Array.AsReadOnly(VisionPipelineMatchResultStore.Get(stepResult?.ToolResult)
                        .Select(item => item.Clone())
                        .ToArray()),
                    QrCodeReading = stepResult?.ToolResult?.QrCodeReading,
                    QrCodeReadingCode = VisionPipelineQrObservation.GetReadingCode(stepResult?.ToolResult),
                    GeometryFeatures = VisionPipelineGeometryFeatureStore.Get(stepResult?.ToolResult).Select(item => item.Clone()).ToList(),
                    MeasurementItems = resultSummary.MeasurementItems,
                    CaliperPairsByStation = resultSummary.CaliperPairsByStation,
                    FeatureRow = resultSummary.FeatureRow,
                    PointFit = (stepResult?.ToolResult as VisionPipelinePointFixtureService.Result)?.Fit,
                    LineGaugeSubpixelObservations = resultSummary.LineGaugeSubpixelObservations,
                    ContourRefinementChains = resultSummary.ContourRefinementChains,
                    CaliperTrackStations = resultSummary.CaliperPairTrack?.Stations ?? Array.Empty<CaliperProfilePairs>(),
                    CaliperTrackSamples = resultSummary.CaliperPairTrack?.Samples ?? Array.Empty<CaliperTrackSample>()
                });
            }

            if (summaries.Count > 0 && pipeline?.Steps.Count == summaries.Count)
            {
                int[][] links = VisionPipelineStepLinks.Resolve(pipeline.Steps);
                for (int i = 0; i < summaries.Count; i++)
                {
                    var row = summaries[i];
                    row.InputTrace = VisionPipelineStepLinks.Trace(pipeline.Steps, links, i, n => resultSummaries[n]);
                    row.MatchingEvidence = VisionPipelineStepLinks.MatchingEvidence(resultSummaries[i]);
                    if (row.Executed && !row.Success && VisionPipelineStepLinks.Dependencies(links, i).Any(n =>
                        resultSummaries[n].IsNoDetection && !string.IsNullOrEmpty(VisionPipelineStepLinks.MatchingEvidence(resultSummaries[n]))))
                        row.SuggestedFix = VisionPipelineStepLinks.Text("Missing");
                }
            }
            return summaries;
        }

        private static List<VisionRecipeOverlaySummary> CreateOverlaySummaries(IEnumerable<VisionToolOverlay> overlays)
        {
            return (overlays ?? Enumerable.Empty<VisionToolOverlay>())
                .Where(overlay => overlay != null)
                .Select(overlay => new VisionRecipeOverlaySummary
                {
                    Kind = overlay.Kind.ToString(),
                    Label = overlay.Label ?? string.Empty,
                    BoundsX = overlay.Bounds.X,
                    BoundsY = overlay.Bounds.Y,
                    BoundsWidth = overlay.Bounds.Width,
                    BoundsHeight = overlay.Bounds.Height,
                    CenterX = overlay.Center.X,
                    CenterY = overlay.Center.Y,
                    StartX = overlay.Start.X,
                    StartY = overlay.Start.Y,
                    EndX = overlay.End.X,
                    EndY = overlay.End.Y,
                    Angle = overlay.Angle,
                    PointCount = overlay.Points?.Count ?? 0,
                    Points = (overlay.Points ?? new List<System.Drawing.PointF>())
                        .Select(point => new VisionRecipeOverlayPointSummary
                        {
                            X = point.X,
                            Y = point.Y
                        })
                        .ToList()
                })
                .ToList();
        }

        private static string ResolveRunMessage(VisionPipelineRunResult runResult)
        {
            VisionPipelineStepResult failedStep = VisionPipelineResultSummaryService.FindFirstFailedStep(runResult);
            if (failedStep == null)
            {
                return runResult?.StepResults.Count > 0
                    ? "Recipe run completed."
                    : "Recipe run produced no step result.";
            }

            string stepName = failedStep.Step?.Name ?? "Step";
            string message = VisionPipelineResultSummaryService.ResolveMessage(failedStep);
            return string.IsNullOrWhiteSpace(message)
                ? $"{stepName} failed."
                : $"{stepName} failed. {message}";
        }

        private static Mat CloneLastStepImage(VisionPipelineRunResult runResult)
        {
            VisionPipelineStepResult stepResult = runResult?.StepResults
                .LastOrDefault(result => result?.ToolResult?.ResultImage != null
                    && !result.ToolResult.ResultImage.Empty());
            return stepResult?.ToolResult?.ResultImage?.Clone();
        }

        private static void DisposeStepResultImages(VisionPipelineRunResult runResult)
        {
            foreach (VisionPipelineStepResult stepResult in runResult?.StepResults ?? Enumerable.Empty<VisionPipelineStepResult>())
            {
                stepResult?.ToolResult?.ResultImage?.Dispose();
            }
        }
    }

    public sealed class VisionRecipeRunResult : IDisposable
    {
        internal const string NoDetectionActionSummaryKey = "Recipe.Runner.ActionSummary.NoDetection";

        public string SchemaVersion { get; set; } = "1.2";
        public string PipelineName { get; set; } = string.Empty;
        public bool Success { get; set; }
        public string Message { get; set; } = string.Empty;
        public string FinalLayer { get; set; } = string.Empty;
        public string FinalStepName { get; set; } = string.Empty;
        public string FinalToolType { get; set; } = string.Empty;
        public Mat ResultImage { get; set; }
        public int ResultImageWidth { get; set; }
        public int ResultImageHeight { get; set; }
        public double TotalMilliseconds { get; set; }
        public List<VisionRecipeStepRunSummary> Steps { get; set; } = new List<VisionRecipeStepRunSummary>();
        public List<string> NormalizationMessages { get; set; } = new List<string>();
        internal VisionPipelineRunResult PipelineRunResult { get; set; }
        internal VisionPipelineExecutionProvenance ExecutionProvenance { get; set; }
        internal VisionPipeline EffectivePipeline { get; set; }
        internal byte[] OriginalPipelineXmlBytes { get; set; }
        internal byte[] EffectivePipelineXmlBytes { get; set; }
        public int StepCount => Steps?.Count ?? 0;
        public int PassedStepCount => Steps?.Count(step => step.Executed && step.Success) ?? 0;
        public int FailedStepCount => Steps?.Count(step => step.Executed && !step.Success) ?? 0;
        public int SkippedStepCount => Steps?.Count(step => step.Skipped) ?? 0;
        public VisionRecipeStepRunSummary FirstFailedStep => Steps?.FirstOrDefault(step => step.Executed && !step.Success);
        public bool HasFailedStep => FirstFailedStep != null;
        public VisionRecipeStepRunSummary FinalStepSummary => Steps?.LastOrDefault(step => step.Executed);
        public int FirstFailedStepIndex => FirstFailedStep?.Index ?? 0;
        public string FirstFailedStepName => FirstFailedStep?.Name ?? string.Empty;
        public int FirstFailedErrorCode => FirstFailedStep?.ErrorCode ?? 0;
        public string FirstFailedErrorName => FirstFailedStep?.ErrorName ?? string.Empty;
        public string FirstFailedResultStatus => FirstFailedStep?.ResultStatus ?? string.Empty;
        public string FirstFailedDiagnosticHint => FirstFailedStep?.DiagnosticHint ?? string.Empty;
        public string FirstFailedSuggestedFix => FirstFailedStep?.SuggestedFix ?? string.Empty;
        public string FirstFailedSummaryText
        {
            get
            {
                if (!HasFailedStep)
                {
                    return "None";
                }

                string stepText = string.IsNullOrWhiteSpace(FirstFailedStepName)
                    ? FirstFailedStepIndex.ToString()
                    : $"{FirstFailedStepIndex}:{FirstFailedStepName}";
                string errorText = FirstFailedErrorCode == 0 && string.IsNullOrWhiteSpace(FirstFailedErrorName)
                    ? "Error=-"
                    : $"Error={FirstFailedErrorCode}:{FirstFailedErrorName}";
                string statusText = $"Execution={FirstFailedResultStatus} | Decision={FirstFailedStep.Status}";
                string hintText = string.IsNullOrWhiteSpace(FirstFailedDiagnosticHint)
                    ? string.Empty
                    : $" | Hint={FirstFailedDiagnosticHint}";
                string fixText = string.IsNullOrWhiteSpace(FirstFailedSuggestedFix)
                    ? string.Empty
                    : $" | Fix={FirstFailedSuggestedFix}";

                return $"{stepText} | {errorText} | {statusText}{hintText}{fixText} | Inputs={FirstFailedStep.InputTrace}";
            }
        }
        public int FinalMetricCount => FinalStepSummary?.MetricCount ?? 0;
        public int FinalOverlayCount => FinalStepSummary?.OverlayCount ?? 0;
        public string FinalMetricsText => FinalStepSummary?.MetricsText ?? string.Empty;
        public bool HasFinalResultImage => ResultImage != null && !ResultImage.Empty();
        // 툴이 실행에 실패한 단계(ERROR·TIMEOUT·CANCEL)가 하나라도 있으면 판정 실패(NG)와 구분해 ERROR로 표시한다.
        // 골든 비교 정합 실패나 ROI 누락처럼 검사 대상의 불량과 무관한 실패가 N장 통계의 NG에 섞이지 않게 하기 위함이다.
        // Success와 러너 종료 코드(OK=0, 그 외=1)는 바꾸지 않는다.
        public bool HasToolError => Steps?.Any(step => step.Executed && !step.ToolSuccess) == true;
        public string OutcomeText => Success ? "OK" : HasToolError ? "ERROR" : "NG";
        // 검증을 통과했지만 확인이 필요한 사항(예: 여러 단계가 같은 출력 이름을 쓴다)입니다. 실행은 막지 않습니다.
        public List<string> ValidationWarnings { get; set; } = new List<string>();
        public string NormalizationText => NormalizationMessages == null || NormalizationMessages.Count == 0
            ? string.Empty
            : string.Join(" | ", NormalizationMessages);
        public string ResultImageSizeText => ResultImageWidth > 0 && ResultImageHeight > 0
            ? $"{ResultImageWidth} x {ResultImageHeight}"
            : string.Empty;
        public string SummaryText
        {
            get
            {
                string finalText = string.IsNullOrWhiteSpace(FinalLayer)
                    ? "Final=-"
                    : $"Final={FinalLayer}";
                string metricText = string.IsNullOrWhiteSpace(FinalMetricsText)
                    ? $"Metrics={FinalMetricCount}"
                    : FinalMetricsText;
                string failureText = FirstFailedStepIndex > 0
                    ? $" | Failed={FirstFailedStepIndex}:{FirstFailedStepName} {FirstFailedErrorCode}:{FirstFailedErrorName}"
                    : string.Empty;
                return $"{OutcomeText} | {finalText} | Steps={PassedStepCount}/{StepCount} | {metricText} | Overlays={FinalOverlayCount}{failureText}";
            }
        }
        public string ActionSummaryText
        {
            get
            {
                if (Success)
                {
                    if (FinalStepSummary?.IsNoDetection == true)
                    {
                        return OpenVisionLanguageService.T(NoDetectionActionSummaryKey);
                    }

                    string finalText = string.IsNullOrWhiteSpace(FinalLayer)
                        ? "final result"
                        : $"final layer '{FinalLayer}'";
                    return $"Preview OK. Review {finalText}, metrics, and overlays.";
                }

                if (HasFailedStep)
                {
                    string stepText = string.IsNullOrWhiteSpace(FirstFailedStepName)
                        ? $"step {FirstFailedStepIndex:00}"
                        : $"step {FirstFailedStepIndex:00} '{FirstFailedStepName}'";
                    string fixText = !string.IsNullOrWhiteSpace(FirstFailedSuggestedFix)
                        ? FirstFailedSuggestedFix
                        : !string.IsNullOrWhiteSpace(FirstFailedDiagnosticHint)
                            ? FirstFailedDiagnosticHint
                            : Message;
                    return string.IsNullOrWhiteSpace(fixText)
                        ? $"Preview NG. Fix {stepText}."
                        : $"Preview NG. Fix {stepText}: {fixText}";
                }

                return string.IsNullOrWhiteSpace(Message)
                    ? "Preview NG. Check pipeline validation and run log."
                    : $"Preview NG. {Message}";
            }
        }
        public string StepSummaryText => Steps == null || Steps.Count == 0
            ? string.Empty
            : string.Join(" | ", Steps.Select(FormatStepSummary));

        private static string FormatStepSummary(VisionRecipeStepRunSummary step)
        {
            if (step == null)
            {
                return string.Empty;
            }

            string status = string.IsNullOrWhiteSpace(step.Status) ? "-" : step.Status;
            string name = string.IsNullOrWhiteSpace(step.Name) ? "Step" : step.Name;
            string tool = string.IsNullOrWhiteSpace(step.ToolType) ? "-" : step.ToolType;
            string input = string.IsNullOrWhiteSpace(step.InputLayer) ? "-" : step.InputLayer;
            string output = string.IsNullOrWhiteSpace(step.OutputLayer) ? "-" : step.OutputLayer;
            string error = step.ErrorCode == 0 ? string.Empty : $" Error={step.ErrorCode}:{step.ErrorName}";
            return $"{step.Index:00} {status} {name} [{tool}] {input}->{output}{error}";
        }

        public void Dispose()
        {
            ResultImage?.Dispose();
            ResultImage = null;
            PipelineRunResult = null;
        }
    }

    public sealed class VisionRecipeStepRunSummary
    {
        public int Index { get; set; }
        public string Name { get; set; } = string.Empty;
        public string ToolType { get; set; } = string.Empty;
        public bool Enabled { get; set; }
        public string InputLayer { get; set; } = string.Empty;
        public string OutputLayer { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public bool ToolSuccess { get; set; }
        public bool Success { get; set; }
        public bool IsNoDetection { get; set; }
        public bool Skipped { get; set; }
        public bool Executed { get; set; } = true;
        public string ExecutionState { get; set; } = string.Empty;
        public bool AcceptanceEvaluated { get; set; }
        public bool AcceptancePassed { get; set; }
        public string AcceptanceMessage { get; set; } = string.Empty;
        public double ElapsedMilliseconds { get; set; }
        public string Message { get; set; } = string.Empty;
        public int ErrorCode { get; set; }
        public string ErrorName { get; set; } = string.Empty;
        public string ResultStatus { get; set; } = string.Empty;
        public string DiagnosticHint { get; set; } = string.Empty;
        public string SuggestedFix { get; set; } = string.Empty;
        public string InputTrace { get; internal set; } = string.Empty;
        public string MatchingEvidence { get; internal set; } = string.Empty;
        public bool HasError => ErrorCode != 0;
        public bool HasResultImage { get; set; }
        public int ResultImageWidth { get; set; }
        public int ResultImageHeight { get; set; }
        public int ResultImageChannelCount { get; set; }
        public int OverlayCount { get; set; }
        public int MetricCount { get; set; }
        public int ParameterCount { get; set; }
        public Dictionary<string, string> Parameters { get; set; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, double> Metrics { get; set; } = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        public string MetricsText { get; set; } = string.Empty;
        public List<VisionRecipeOverlaySummary> Overlays { get; set; } = new List<VisionRecipeOverlaySummary>();
        public List<VisionPipelineObjectResult> ObjectResults { get; set; } = new List<VisionPipelineObjectResult>();
        public List<VisionPipelineInstanceResult> InstanceResults { get; set; } = new List<VisionPipelineInstanceResult>();
        [System.Xml.Serialization.XmlIgnore]
        [System.Text.Json.Serialization.JsonIgnore]
        public IReadOnlyList<VisionPipelineMatchResultEvidence> MatchResults { get; internal set; } = Array.Empty<VisionPipelineMatchResultEvidence>();
        [System.Xml.Serialization.XmlIgnore, System.Text.Json.Serialization.JsonIgnore]
        public QrCodeReadingEvidence QrCodeReading { get; internal set; }
        [System.Xml.Serialization.XmlIgnore, System.Text.Json.Serialization.JsonIgnore]
        public VisionToolErrorCode? QrCodeReadingCode { get; internal set; }
        public List<VisionPipelineGeometryFeatureResult> GeometryFeatures { get; set; } = new List<VisionPipelineGeometryFeatureResult>();
        [System.Xml.Serialization.XmlIgnore, System.Text.Json.Serialization.JsonIgnore]
        public MatchingPointFit PointFit { get; internal set; }
        public IReadOnlyList<VisionPipelineMeasurementItem> MeasurementItems { get; internal set; } = Array.Empty<VisionPipelineMeasurementItem>();
        public FeatureRowInspection FeatureRow { get; internal set; }
        public IReadOnlyList<VisionPipelineCaliperPairStation> CaliperPairsByStation { get; internal set; } = Array.Empty<VisionPipelineCaliperPairStation>();
        [System.Xml.Serialization.XmlIgnore, System.Text.Json.Serialization.JsonIgnore]
        public IReadOnlyList<LineGaugeObservation> LineGaugeSubpixelObservations { get; internal set; } = Array.Empty<LineGaugeObservation>();
        [System.Xml.Serialization.XmlIgnore, System.Text.Json.Serialization.JsonIgnore]
        public IReadOnlyList<CaliperProfilePairs> CaliperTrackStations { get; internal set; } = Array.Empty<CaliperProfilePairs>();
        [System.Xml.Serialization.XmlIgnore, System.Text.Json.Serialization.JsonIgnore]
        public IReadOnlyList<CaliperTrackSample> CaliperTrackSamples { get; internal set; } = Array.Empty<CaliperTrackSample>();
        [System.Xml.Serialization.XmlIgnore, System.Text.Json.Serialization.JsonIgnore]
        public IReadOnlyList<VisionPipelineContourRefinementChain> ContourRefinementChains { get; internal set; }
            = Array.Empty<VisionPipelineContourRefinementChain>();
        public string ResultImageSizeText => ResultImageWidth > 0 && ResultImageHeight > 0
            ? $"{ResultImageWidth} x {ResultImageHeight}"
            : string.Empty;
    }

    public sealed class VisionRecipeOverlaySummary
    {
        public string Kind { get; set; } = string.Empty;
        public string Label { get; set; } = string.Empty;
        public float BoundsX { get; set; }
        public float BoundsY { get; set; }
        public float BoundsWidth { get; set; }
        public float BoundsHeight { get; set; }
        public float CenterX { get; set; }
        public float CenterY { get; set; }
        public float StartX { get; set; }
        public float StartY { get; set; }
        public float EndX { get; set; }
        public float EndY { get; set; }
        public double Angle { get; set; }
        public int PointCount { get; set; }
        public List<VisionRecipeOverlayPointSummary> Points { get; set; } = new List<VisionRecipeOverlayPointSummary>();
    }

    public sealed class VisionRecipeOverlayPointSummary
    {
        public float X { get; set; }
        public float Y { get; set; }
    }
}
