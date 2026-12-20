using OpenCvSharp;
using OpenVisionLab.Vision2D.Pipeline;
using OpenVisionLab.Vision2D.Result;
using OpenVisionLab.Vision2D.Tool;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace OpenVisionLab
{
    internal sealed class VisionPipelineStepResultSummary
    {
        public int Index { get; set; }
        public string Name { get; set; } = string.Empty;
        public string ToolType { get; set; } = string.Empty;
        public string InputLayer { get; set; } = string.Empty;
        public string OutputLayer { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public bool Success { get; set; }
        public bool Skipped { get; set; }
        public bool Executed { get; set; } = true;
        public string ExecutionState { get; set; } = string.Empty;
        public bool HasResultImage { get; set; }
        public int ResultImageWidth { get; set; }
        public int ResultImageHeight { get; set; }
        [System.Xml.Serialization.XmlIgnore, System.Text.Json.Serialization.JsonIgnore]
        public double? OutputMean { get; set; }
        [System.Xml.Serialization.XmlIgnore, System.Text.Json.Serialization.JsonIgnore]
        public double? OutputMinimum { get; set; }
        [System.Xml.Serialization.XmlIgnore, System.Text.Json.Serialization.JsonIgnore]
        public double? OutputMaximum { get; set; }
        [System.Xml.Serialization.XmlIgnore, System.Text.Json.Serialization.JsonIgnore]
        public IReadOnlyList<VisionPipelineMatchResultEvidence> MatchResults { get; set; } = Array.Empty<VisionPipelineMatchResultEvidence>();
        public int OverlayCount { get; set; }
        [System.Xml.Serialization.XmlIgnore, System.Text.Json.Serialization.JsonIgnore]
        public IReadOnlyList<VisionToolOverlay> Overlays { get; set; } = Array.Empty<VisionToolOverlay>();
        public int MetricCount { get; set; }
        public int ParameterCount { get; set; }
        public IReadOnlyDictionary<string, string> Parameters { get; set; } = new ReadOnlyDictionary<string, string>(new Dictionary<string, string>());
        public double ElapsedMilliseconds { get; set; }
        public string Message { get; set; } = string.Empty;
        public int ErrorCode { get; set; }
        public string ErrorName { get; set; } = string.Empty;
        public string ResultStatus { get; set; } = string.Empty;
        public bool IsToolError { get; set; }
        public bool IsAcceptanceNg { get; set; }
        // 판정 조건이 없는 단계가 정상 실행됐지만 찾은 대상이 0개(ResultCount=0)입니다. 화면에는 "완료" 대신 "검출 없음"으로 표시합니다.
        // 판정 조건이 있으면 그 조건이 OK/NG를 정하므로 false입니다(안정 계약 "검출 결과와 판정 기준").
        [System.Xml.Serialization.XmlIgnore, System.Text.Json.Serialization.JsonIgnore]
        public bool IsNoDetection { get; set; }
        public string AcceptanceMessage { get; set; } = string.Empty;
        public string MetricsText { get; set; } = string.Empty;
        public string DiagnosticHint { get; set; } = string.Empty;
        public string SuggestedFix { get; set; } = string.Empty;
        public Dictionary<string, double> Metrics { get; set; } = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        public IReadOnlyList<VisionPipelineObjectResult> ObjectResults { get; set; } = Array.Empty<VisionPipelineObjectResult>();
        public int ObjectResultCount => ObjectResults?.Count ?? 0;
        public IReadOnlyList<VisionPipelineInstanceResult> InstanceResults { get; set; } = Array.Empty<VisionPipelineInstanceResult>();
        public int InstanceResultCount => InstanceResults?.Count ?? 0;
        public IReadOnlyList<VisionPipelineGeometryFeatureResult> GeometryFeatures { get; set; } = Array.Empty<VisionPipelineGeometryFeatureResult>();
        public int GeometryFeatureCount => GeometryFeatures?.Count ?? 0;
        public VisionPipelineCircleEvidence CircleEvidence { get; set; }
        public EdgeBasedMatchingDiagnosticEvidence EdgeBasedMatchingDiagnostics { get; set; }
        [System.Xml.Serialization.XmlIgnore, System.Text.Json.Serialization.JsonIgnore]
        public IReadOnlyList<MatchingPose> EdgeMatchingPoses { get; set; } = Array.Empty<MatchingPose>();
        [System.Xml.Serialization.XmlIgnore, System.Text.Json.Serialization.JsonIgnore]
        public IReadOnlyList<LineGaugeObservation> LineGaugeSubpixelObservations { get; set; } = Array.Empty<LineGaugeObservation>();
        [System.Xml.Serialization.XmlIgnore, System.Text.Json.Serialization.JsonIgnore]
        internal FeatureRowInspection FeatureRow { get; set; }
        internal IReadOnlyList<VisionPipelineCaliperPairStation> CaliperPairsByStation { get; set; } = Array.Empty<VisionPipelineCaliperPairStation>();
        internal IReadOnlyDictionary<string, IReadOnlyList<KeyValuePair<string, Point2d>>> PlacementPoints { get; set; }
        internal IReadOnlyList<VisionPipelineMeasurementItem> MeasurementItems { get; set; } = Array.Empty<VisionPipelineMeasurementItem>();
        internal VisionPipelineCaliperPairTrackEvidence CaliperPairTrack { get; set; }
        [System.Xml.Serialization.XmlIgnore, System.Text.Json.Serialization.JsonIgnore]
        public IReadOnlyList<VisionPipelineContourRefinementChain> ContourRefinementChains { get; internal set; }
            = Array.Empty<VisionPipelineContourRefinementChain>();

        internal VisionPipelineStepResultSummary CopyForMainRetention(bool judged)
        {
            VisionPipelineStepResultSummary copy = (VisionPipelineStepResultSummary)MemberwiseClone();
            copy.Metrics = new Dictionary<string, double>(Metrics, StringComparer.OrdinalIgnoreCase);
            copy.Parameters = new ReadOnlyDictionary<string, string>(Parameters.ToDictionary(item => item.Key, item => item.Value, StringComparer.OrdinalIgnoreCase));
            copy.Overlays = judged ? Overlays.Select(VisionPipelineOverlayMergeService.CloneOverlay).Where(item => item != null).ToArray() : Array.Empty<VisionToolOverlay>();
            copy.ObjectResults = judged ? ObjectResults.ToArray() : Array.Empty<VisionPipelineObjectResult>();
            copy.MatchResults = judged ? MatchResults.ToArray() : Array.Empty<VisionPipelineMatchResultEvidence>();
            copy.PlacementPoints = judged ? PlacementPoints : null;
            copy.EdgeMatchingPoses = judged ? EdgeMatchingPoses : Array.Empty<MatchingPose>();
            copy.CaliperPairTrack = judged ? CaliperPairTrack : null;
            copy.ContourRefinementChains = judged ? ContourRefinementChains : Array.Empty<VisionPipelineContourRefinementChain>();
            if (!judged) { copy.HasResultImage = false; copy.OutputMean = null; copy.OutputMinimum = null; copy.OutputMaximum = null; }
            return copy;
        }

        public string ResultImageSizeText => HasResultImage
            ? $"{ResultImageWidth} x {ResultImageHeight}"
            : string.Empty;
    }

    internal static class VisionPipelineResultSummaryService
    {
        internal const string ExecutedState = "Executed";
        internal const string DisabledState = "Disabled";
        internal const string BypassedState = "Bypassed";
        internal const string NotRunAfterFailureState = "NotRunAfterFailure";
        internal const string CancelledState = "Cancelled";

        public static List<VisionPipelineStepResultSummary> CreateStepSummaries(VisionPipelineRunResult runResult)
        {
            List<VisionPipelineStepResult> results = runResult?.StepResults ?? new List<VisionPipelineStepResult>();
            return results
                .Select((result, index) => CreateStepSummary(index + 1, result))
                .ToList();
        }

        public static List<VisionPipelineStepResultSummary> CreateStepSummaries(
            VisionPipeline pipeline,
            VisionPipelineRunResult runResult)
        {
            if (pipeline?.Steps == null || pipeline.Steps.Count == 0)
            {
                return CreateStepSummaries(runResult);
            }

            List<VisionPipelineStepResult> results = runResult?.StepResults ?? new List<VisionPipelineStepResult>();
            List<VisionPipelineStepResultSummary> summaries = new List<VisionPipelineStepResultSummary>(pipeline.Steps.Count);
            int resultIndex = 0;
            bool cancellationSeen = false;
            for (int stepIndex = 0; stepIndex < pipeline.Steps.Count; stepIndex++)
            {
                VisionPipelineStep step = pipeline.Steps[stepIndex];
                VisionPipelineStepResult stepResult = resultIndex < results.Count
                    && ReferenceEquals(results[resultIndex]?.Step, step)
                    ? results[resultIndex++]
                    : resultIndex == stepIndex && resultIndex < results.Count
                        ? results[resultIndex++]
                        : null;

                if (stepResult != null)
                {
                    VisionPipelineStepResultSummary summary = CreateStepSummary(stepIndex + 1, stepResult);
                    summaries.Add(summary);
                    if (summary.Executed && !summary.Success)
                    {
                        cancellationSeen = stepResult.ToolResult?.ErrorCode == VisionToolErrorCode.StepCanceled;
                    }

                    continue;
                }

                if (step?.Enabled != true)
                {
                    summaries.Add(CreateUnexecutedSummary(
                        stepIndex + 1,
                        step,
                        DisabledState));
                    continue;
                }

                summaries.Add(CreateUnexecutedSummary(
                    stepIndex + 1,
                    step,
                    cancellationSeen
                        ? CancelledState
                        : NotRunAfterFailureState));
            }

            while (resultIndex < results.Count)
            {
                summaries.Add(CreateStepSummary(summaries.Count + 1, results[resultIndex++]));
            }

            return summaries;
        }

        public static VisionPipelineStepResultSummary CreateStepSummary(int index, VisionPipelineStepResult stepResult)
        {
            if (VisionPipelineJudgment.IsNotRunAfterNg(stepResult))
            {
                return CreateUnexecutedSummary(index, stepResult.Step, NotRunAfterFailureState, stepResult.AcceptanceMessage);
            }

            VisionPipelineStep step = stepResult?.Step;
            VisionToolResult toolResult = stepResult?.ToolResult;
            string resolvedMessage = ResolveMessage(stepResult);
            VisionPipelineStepResultSummary summary = new VisionPipelineStepResultSummary
            {
                Index = index,
                Name = step?.Name ?? string.Empty,
                ToolType = step?.ToolType ?? string.Empty,
                InputLayer = step?.InputLayer ?? string.Empty,
                OutputLayer = step?.OutputLayer ?? string.Empty,
                Status = ResolveStatus(stepResult),
                Success = IsPassed(stepResult),
                Skipped = stepResult?.Skipped == true,
                Executed = stepResult?.Skipped != true,
                ExecutionState = stepResult?.Skipped == true
                    ? step?.Enabled == true ? BypassedState : DisabledState
                    : stepResult?.ToolResult?.ErrorCode == VisionToolErrorCode.StepCanceled
                        ? CancelledState
                        : ExecutedState,
                HasResultImage = toolResult?.ResultImage != null && !toolResult.ResultImage.Empty(),
                ResultImageWidth = toolResult?.ResultImage != null && !toolResult.ResultImage.Empty() ? toolResult.ResultImage.Width : 0,
                ResultImageHeight = toolResult?.ResultImage != null && !toolResult.ResultImage.Empty() ? toolResult.ResultImage.Height : 0,
                OverlayCount = toolResult?.Overlays?.Count ?? 0,
                Overlays = toolResult?.Overlays?.Select(VisionPipelineOverlayMergeService.CloneOverlay).ToArray() ?? Array.Empty<VisionToolOverlay>(),
                MetricCount = toolResult?.Metrics?.Count ?? 0,
                ParameterCount = step?.Parameters?.Count ?? 0,
                Parameters = new ReadOnlyDictionary<string, string>(step?.Parameters?.ToDictionary(parameter => parameter.Key, parameter => parameter.Value, StringComparer.OrdinalIgnoreCase)
                    ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)),
                ElapsedMilliseconds = toolResult?.Elapsed.TotalMilliseconds ?? 0d,
                Message = resolvedMessage,
                ErrorCode = toolResult?.ErrorCodeValue ?? 0,
                ErrorName = toolResult?.ErrorName ?? VisionToolErrorCode.None.ToString(),
                ResultStatus = toolResult?.ResultStatusName ?? string.Empty,
                IsToolError = toolResult != null && !toolResult.Success,
                IsAcceptanceNg = toolResult != null && toolResult.Success && stepResult?.AcceptancePassed == false,
                IsNoDetection = stepResult?.Skipped != true
                    && toolResult != null
                    && toolResult.Success
                    && stepResult.AcceptancePassed
                    && step?.UseAcceptance != true
                    && HasZeroMetric(toolResult, VisionPipelineKnownMetrics.ResultCount),
                AcceptanceMessage = stepResult?.AcceptanceMessage ?? string.Empty,
                MetricsText = VisionPipelineKnownMetrics.FormatMetrics(toolResult?.Metrics),
                DiagnosticHint = VisionPipelineStepDiagnosticService.ResolveDiagnosticHint(stepResult, resolvedMessage),
                SuggestedFix = VisionPipelineStepDiagnosticService.ResolveSuggestedFix(stepResult, resolvedMessage),
                Metrics = VisionPipelineKnownMetrics.OrderMetrics(toolResult?.Metrics)
                    .ToDictionary(metric => metric.Key, metric => metric.Value, StringComparer.OrdinalIgnoreCase),
                ObjectResults = VisionPipelineObjectResultStore.Get(toolResult).ToList(),
                InstanceResults = VisionPipelineInstanceResultStore.Get(toolResult).Select(item => item.Clone()).ToList(),
                MatchResults = VisionPipelineMatchResultStore.Get(toolResult).Select(item => item.Clone()).ToList(),
                GeometryFeatures = VisionPipelineGeometryFeatureStore.Get(toolResult).Select(item => item.Clone()).ToList(),
                CircleEvidence = VisionPipelineCircleEvidenceStore.Get(toolResult),
                EdgeBasedMatchingDiagnostics = toolResult?.EdgeBasedMatchingDiagnostics?.Clone(),
                EdgeMatchingPoses = toolResult?.EdgeBasedMatchingDiagnostics != null && toolResult.Matches.Count > 0
                    ? Array.AsReadOnly(toolResult.Matches.ToArray())
                    : Array.Empty<MatchingPose>(),
                LineGaugeSubpixelObservations = toolResult?.LineGauges.Any(item => item.SubpixelEvidence != null) == true
                    ? toolResult.LineGauges
                    : Array.Empty<LineGaugeObservation>(),
                MeasurementItems = VisionPipelineMeasurementItems.Get(toolResult),
                CaliperPairsByStation = VisionPipelineCaliperProfilePairsTool.GetEvidence(toolResult),
                FeatureRow = (toolResult as VisionPipelineFeatureRowService.Result)?.Row,
                CaliperPairTrack = VisionPipelineCaliperPairTrackTool.GetEvidence(toolResult),
                ContourRefinementChains = VisionPipelineContourRefinement.GetEvidence(toolResult)
            };
            if (toolResult?.Success == true && stepResult.AcceptancePassed && VisionPipelinePointCollection.SupportsSource(step))
            {
                var points = new Dictionary<string, IReadOnlyList<KeyValuePair<string, Point2d>>>(StringComparer.OrdinalIgnoreCase);
                foreach (string feature in VisionPipelinePointCollection.GetFeatureNames(step, GeometryMeasurementMode.FeatureLayout))
                {
                    // Retain one candidate over the repeat limit so an oversized collection stays blocked in preview.
                    if (VisionPipelinePointCollection.TryRead(step, toolResult, feature, "", out var values))
                    {
                        points.Add(feature, Array.AsReadOnly(values.Take(65).ToArray()));
                    }
                }
                summary.PlacementPoints = new ReadOnlyDictionary<string, IReadOnlyList<KeyValuePair<string, Point2d>>>(points);
            }
            if (summary.HasResultImage && toolResult.ResultImage.Channels() is 1 or 3 or 4)
            {
                using Mat gray = new Mat();
                try
                {
                    if (toolResult.ResultImage.Channels() != 1) { Cv2.CvtColor(toolResult.ResultImage, gray, toolResult.ResultImage.Channels() == 4 ? ColorConversionCodes.BGRA2GRAY : ColorConversionCodes.BGR2GRAY); }
                    Mat pixels = toolResult.ResultImage.Channels() == 1 ? toolResult.ResultImage : gray;
                    Cv2.MinMaxLoc(pixels, out double minimum, out double maximum);
                    double mean = Cv2.Mean(pixels).Val0;
                    if (double.IsFinite(mean) && double.IsFinite(minimum) && double.IsFinite(maximum))
                    {
                        summary.OutputMean = mean; summary.OutputMinimum = minimum; summary.OutputMaximum = maximum;
                    }
                }
                catch (OpenCVException) { /* Optional display statistics are unavailable for unsupported result depths. */ }
            }
            return summary;
        }

        private static VisionPipelineStepResultSummary CreateUnexecutedSummary(
            int index,
            VisionPipelineStep step,
            string executionState,
            string message = null)
        {
            bool disabled = string.Equals(executionState, DisabledState, StringComparison.Ordinal);
            bool cancelled = string.Equals(executionState, CancelledState, StringComparison.Ordinal);
            return new VisionPipelineStepResultSummary
            {
                Index = index,
                Name = step?.Name ?? string.Empty,
                ToolType = step?.ToolType ?? string.Empty,
                InputLayer = step?.InputLayer ?? string.Empty,
                OutputLayer = step?.OutputLayer ?? string.Empty,
                Status = disabled ? "SKIP" : cancelled ? "CANCEL" : "NOT RUN",
                Success = disabled,
                Skipped = disabled,
                Executed = false,
                ExecutionState = executionState,
                Message = !string.IsNullOrWhiteSpace(message) ? message : disabled
                    ? "Step is disabled."
                    : cancelled
                        ? "Step was not run because pipeline execution was canceled."
                        : "Step was not run after an earlier step failed."
            };
        }

        public static VisionPipelineStepResult FindFirstFailedStep(VisionPipelineRunResult runResult)
        {
            return runResult?.StepResults.FirstOrDefault(result => !IsPassed(result));
        }

        public static bool IsPassed(VisionPipelineStepResult stepResult)
        {
            if (stepResult == null)
            {
                return false;
            }

            if (stepResult.Skipped)
            {
                return true;
            }

            return stepResult.ToolResult != null
                && stepResult.ToolResult.Success
                && stepResult.AcceptancePassed;
        }

        public static string ResolveStatus(VisionPipelineStepResult stepResult)
        {
            if (stepResult == null)
            {
                return "NG";
            }

            if (stepResult.Skipped)
            {
                return VisionPipelineJudgment.IsNotRunAfterNg(stepResult) ? "NOT RUN" : "SKIP";
            }

            if (stepResult.ToolResult == null)
            {
                return "NG";
            }

            if (!stepResult.ToolResult.Success)
            {
                switch (stepResult.ToolResult.ErrorCode)
                {
                    case VisionToolErrorCode.StepTimeout:
                        return "TIMEOUT";
                    case VisionToolErrorCode.StepCanceled:
                        return "CANCEL";
                    default:
                        return "ERROR";
                }
            }

            return stepResult.AcceptancePassed ? "OK" : "NG";
        }

        public static string ResolveMessage(VisionPipelineStepResult stepResult)
        {
            if (stepResult == null)
            {
                return string.Empty;
            }

            string toolMessage = stepResult.ToolResult?.Message ?? string.Empty;
            string acceptanceMessage = stepResult.AcceptanceMessage ?? string.Empty;
            string noDetectionMessage = ResolveNoDetectionMessage(stepResult);

            if (stepResult.ToolResult != null && !stepResult.ToolResult.Success)
            {
                return string.IsNullOrWhiteSpace(toolMessage) ? acceptanceMessage : toolMessage;
            }

            if (stepResult.ToolResult != null
                && stepResult.ToolResult.Success
                && stepResult.AcceptancePassed == false)
            {
                // 실행 서비스가 툴 게이트 NG·앞 단계 결과 없음 NG·검출 없음 단계의 측정값 조건 NG를 내릴 때는 판정 사유로 툴 메시지를 그대로 넣습니다.
                // 이때 판정 조건 설정으로 사유를 다시 만들면 "Distance was not produced"처럼 실제 원인(에지 없음)이 가려집니다.
                if (!string.IsNullOrWhiteSpace(toolMessage)
                    && string.Equals(acceptanceMessage, toolMessage, StringComparison.Ordinal))
                {
                    return toolMessage;
                }

                string friendlyMessage = ResolveAcceptanceFailureMessage(stepResult, acceptanceMessage);
                return string.IsNullOrWhiteSpace(friendlyMessage) ? toolMessage : friendlyMessage;
            }

            if (!string.IsNullOrWhiteSpace(toolMessage))
            {
                return toolMessage;
            }

            if (!string.IsNullOrWhiteSpace(noDetectionMessage))
            {
                return noDetectionMessage;
            }

            return acceptanceMessage;
        }

        private static string ResolveAcceptanceFailureMessage(VisionPipelineStepResult stepResult, string fallbackMessage)
        {
            VisionPipelineStep step = stepResult?.Step;
            VisionToolResult toolResult = stepResult?.ToolResult;
            if (step == null)
            {
                return fallbackMessage ?? string.Empty;
            }

            List<string> parts = new List<string>();
            bool actualSuccess = toolResult != null && toolResult.Success;
            if (actualSuccess != step.ExpectedSuccess)
            {
                parts.Add($"Expected success {step.ExpectedSuccess}, actual {actualSuccess}");
            }

            if (step.MaxElapsedMilliseconds > 0
                && toolResult != null
                && toolResult.Elapsed.TotalMilliseconds > step.MaxElapsedMilliseconds)
            {
                parts.Add($"Elapsed {toolResult.Elapsed.TotalMilliseconds:0.0} ms exceeds {step.MaxElapsedMilliseconds:0.0} ms");
            }

            if (!string.IsNullOrWhiteSpace(step.RequiredMessageText))
            {
                string toolMessage = toolResult?.Message ?? string.Empty;
                if (toolMessage.IndexOf(step.RequiredMessageText, StringComparison.OrdinalIgnoreCase) < 0)
                {
                    parts.Add($"Message missing '{step.RequiredMessageText}'");
                }
            }

            if (!string.IsNullOrWhiteSpace(step.AcceptanceMetricName)
                && (step.UseAcceptanceMetricMinimum || step.UseAcceptanceMetricMaximum))
            {
                string displayName = VisionPipelineKnownMetrics.GetDisplayName(step.AcceptanceMetricName);
                if (toolResult == null || !toolResult.Metrics.TryGetValue(step.AcceptanceMetricName, out double metricValue))
                {
                    parts.Add(VisionPipelineStepLinks.Format("NotProduced", displayName));
                }
                else
                {
                    if (step.UseAcceptanceMetricMinimum && metricValue < step.AcceptanceMetricMinimum)
                    {
                        parts.Add(VisionPipelineStepLinks.Format("Below", displayName, metricValue, step.AcceptanceMetricMinimum));
                    }

                    if (step.UseAcceptanceMetricMaximum && metricValue > step.AcceptanceMetricMaximum)
                    {
                        parts.Add(VisionPipelineStepLinks.Format("Above", displayName, metricValue, step.AcceptanceMetricMaximum));
                    }
                }
            }

            string noDetectionMessage = ResolveNoDetectionMessage(stepResult);
            if (!string.IsNullOrWhiteSpace(noDetectionMessage))
            {
                parts.Add(noDetectionMessage);
            }

            return parts.Count == 0
                ? fallbackMessage ?? string.Empty
                : string.Join("; ", parts.Distinct());
        }

        private static string ResolveNoDetectionMessage(VisionPipelineStepResult stepResult)
        {
            VisionPipelineStep step = stepResult?.Step;
            VisionToolResult toolResult = stepResult?.ToolResult;
            if (step == null || toolResult?.Metrics == null)
            {
                return string.Empty;
            }

            // A repeated line measurement publishes per-position values, not a single EdgePointCount.
            if (VisionPipelineMatchRepeat.IsEnabled(step)) return string.Empty;
            switch (NormalizeToolType(step.ToolType))
            {
                case "blob":
                    if (!HasZeroMetric(toolResult, VisionPipelineKnownMetrics.ResultCount))
                    {
                        return string.Empty;
                    }

                    return "No blob was detected. Check threshold polarity, morphology, ROI, area filters, and bounding width/height filters.";
                case "contour":
                    if (!HasZeroMetric(toolResult, VisionPipelineKnownMetrics.ResultCount))
                    {
                        return string.Empty;
                    }

                    return "No contour was detected. Check threshold polarity, morphology, ROI, area filters, bounding width/height filters, and retrieval mode.";
                case "edgebasedmatching":
                case "edgebasedtemplatematching":
                case "edgetemplatematching":
                    if (toolResult.ErrorCode == VisionToolErrorCode.MatchingAmbiguous)
                    {
                        return string.IsNullOrWhiteSpace(toolResult.Message)
                            ? "Edge based template matching rejected multiple plausible unique-match candidates."
                            : toolResult.Message;
                    }

                    if (!HasZeroMetric(toolResult, VisionPipelineKnownMetrics.ResultCount))
                    {
                        return string.Empty;
                    }

                    return "No edge based template match was detected. Check template edge contrast, ROI, Canny thresholds, search step, and score threshold.";                case "feature":
                case "featurematching":
                case "sift":
                    if (!HasZeroMetric(toolResult, VisionPipelineKnownMetrics.ResultCount))
                    {
                        return string.Empty;
                    }

                    return "No feature match was detected. Check template features, ROI, preprocessing, SCORE_MIN, and RANSAC settings.";
                case "line":
                case "linegauge":
                case "linedistance":
                case "linedistancegauge":
                    if (!HasZeroMetric(toolResult, VisionPipelineKnownMetrics.ResultCount)
                        && HasPositiveMetric(toolResult, VisionPipelineKnownMetrics.EdgePointCount))
                    {
                        return string.Empty;
                    }

                    return "No line edge was detected. Check ROI, projection direction, polarity, contrast, sampling step, and preprocessing.";
                case "matching":
                case "templatematching":
                    if (!HasZeroMetric(toolResult, VisionPipelineKnownMetrics.ResultCount))
                    {
                        return string.Empty;
                    }

                    return "No template match was detected. Check template image, ROI, preprocessing, score threshold, and angle/scale search settings.";
                default:
                    return string.Empty;
            }
        }

        private static bool HasZeroMetric(VisionToolResult toolResult, string metricName)
        {
            return toolResult?.Metrics != null
                && toolResult.Metrics.TryGetValue(metricName, out double value)
                && Math.Abs(value) <= 0.000001;
        }

        private static bool HasPositiveMetric(VisionToolResult toolResult, string metricName)
        {
            return toolResult?.Metrics != null
                && toolResult.Metrics.TryGetValue(metricName, out double value)
                && value > 0.000001;
        }

        private static string NormalizeToolType(string toolType)
        {
            string value = (toolType ?? string.Empty).Trim();
            if (value.EndsWith("Tool", StringComparison.OrdinalIgnoreCase))
            {
                value = value.Substring(0, value.Length - 4);
            }

            return value.Replace(" ", string.Empty).Replace("_", string.Empty).ToLowerInvariant();
        }
    }
}
