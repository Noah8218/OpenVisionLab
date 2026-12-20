using OpenCvSharp;
using OpenVisionLab.Vision2D.Pipeline;
using OpenVisionLab.Vision2D.Tool;
using System;
using System.Globalization;
using System.Runtime.CompilerServices;

namespace OpenVisionLab
{
    internal enum VisionPipelineObservation { Completed, NoDetection, Unmeasured }

    // 안정 계약 "검출 결과와 판정 기준": 알고리즘은 판정하지 않습니다. 정상 실행의 OK·NG·검출 없음은 시퀀스(판정 조건, 툴 게이트,
    // 앞 단계 결과를 쓰는 뒤 단계)가 정합니다. 앱이 구현한 툴은 SDK의 VisionToolErrorCode에 해당 값이 없어서 정상 결과에
    // 표시 지표를 붙여 보내고, 실행 서비스와 툴 실행(F8)이 그 지표를 떼어 내며 단계를 기록합니다.
    // - NoDetection: 찾을 대상(에지 점 등)이 없습니다. 결과 0개인 정상 실행이며 TreatNoDetectionAsEmptyResult가 처리합니다.
    // - Ng: 운영자가 툴 파라미터로 정한 게이트(지지점 수, 잔차, 각도 등)를 넘지 못했습니다. TreatToolGateNgAsRanResult가 NG로 기록합니다.
    // 실행 자체를 못 하거나(입력 없음, 설정 값 오류) 알고리즘이 결과를 만들지 못한 경우(맞춤 실패, 평행선 교점)는
    // VisionToolResult.Failed로 오류를 돌려줍니다.
    internal static class VisionPipelineJudgment
    {
        private sealed record ObservationState(VisionPipelineObservation Status);
        private static readonly ConditionalWeakTable<VisionToolResult, ObservationState> Observations = new();

        internal static VisionPipelineObservation Observation(VisionToolResult result) =>
            result != null && Observations.TryGetValue(result, out var state) ? state.Status : VisionPipelineObservation.Completed;

        internal static void SetObservation(VisionToolResult result, VisionPipelineObservation status) =>
            Observations.AddOrUpdate(result, new ObservationState(status));

        internal static VisionToolResult Unmeasured(string message, TimeSpan elapsed, Mat resultImage = null)
        {
            var result = Ng(message, elapsed, resultImage);
            SetObservation(result, VisionPipelineObservation.Unmeasured);
            return result;
        }

        private const string NgMetric = "__JudgmentNg";
        private const string NoDetectionMetric = "__JudgmentNoDetection";

        internal static VisionToolResult Ng(string message, TimeSpan elapsed, Mat resultImage = null) =>
            CreateMarked(NgMetric, message, elapsed, resultImage);

        internal static VisionToolResult NoDetection(string message, TimeSpan elapsed, Mat resultImage = null) =>
            CreateMarked(NoDetectionMetric, message, elapsed, resultImage);

        internal static void MarkNg(VisionToolResult result, string message)
        {
            result.Message = message;
            result.Metrics[NgMetric] = 1D;
        }

        internal static bool IsNg(VisionToolResult result) => HasMarker(result, NgMetric);

        internal static bool IsNoDetection(VisionToolResult result) => HasMarker(result, NoDetectionMetric);

        // NG·검출 없음 표시가 붙은 결과에는 수집할 검출 결과(객체, 매칭 인스턴스, 형상)가 없습니다.
        internal static bool IsMarked(VisionToolResult result) => HasMarker(result, NgMetric) || HasMarker(result, NoDetectionMetric);

        // 표시가 있으면 지표를 떼어 내고 true를 돌려줍니다. 표시 지표가 결과 표나 판정 조건에 섞이지 않게 하려는 것입니다.
        internal static bool TryTakeNg(VisionToolResult result) => TryTake(result, NgMetric);

        internal static bool TryTakeNoDetection(VisionToolResult result) => TryTake(result, NoDetectionMetric);

        // 평균 밝기 툴은 자기 파라미터의 평균 범위(MEAN_MIN~MEAN_MAX)가 판정 기준입니다. 판정 조건을 따로 켜지 않은 평균 밝기 단계라면
        // 이 범위를 MeanValueAvg 판정 조건으로 적용합니다. 파이프라인 실행(F5), 툴 실행(F8), 여러 장 테스트가 같은 판정을 내도록
        // 세 경로가 이 메서드를 쓰며, 실행용 사본에만 적용하고 레시피에 저장된 단계는 바꾸지 않습니다.
        internal static bool UsesIntrinsicMeanAcceptance(VisionPipelineStep step) =>
            step != null && step.Enabled && !step.UseAcceptance && string.Equals(step.ToolType, "Mean", StringComparison.OrdinalIgnoreCase)
            && !VisionPipelineMatchRepeat.IsEnabled(step);

        internal static void ApplyIntrinsicMeanAcceptance(VisionPipelineStep step)
        {
            if (!UsesIntrinsicMeanAcceptance(step))
            {
                return;
            }

            step.UseAcceptance = true;
            step.ExpectedSuccess = true;
            step.MaxElapsedMilliseconds = 0D;
            step.RequiredMessageText = string.Empty;
            step.AcceptanceMetricName = "MeanValueAvg";
            step.UseAcceptanceMetricMinimum = true;
            step.AcceptanceMetricMinimum = ReadMeanLimit(step, "MEAN_MIN", 100);
            step.UseAcceptanceMetricMaximum = true;
            step.AcceptanceMetricMaximum = ReadMeanLimit(step, "MEAN_MAX", 240);
        }

        // NG 단계(판정 조건·툴 게이트·앞 단계 검출 없음)의 출력이나 결과를 받아 써야 해서 실행하지 않은 뒤 단계의 결과입니다.
        // SDK 결과 형식에는 따로 표시할 곳이 없어 Skipped와 AcceptancePassed=false 조합으로 나타냅니다. 앱이 만드는 다른 Skipped 결과는
        // 비활성 단계뿐이고 항상 AcceptancePassed=true입니다. 결과 요약은 이 결과를 미실행(NotRunAfterFailure)으로 보여 주고,
        // Skipped이므로 통과 계산과 결과 이미지 수집에서는 빠집니다. 실행 전체의 NG는 앞의 NG 단계가 정합니다.
        internal static VisionPipelineStepResult NotRunAfterNg(VisionPipelineStep step, string ngStepName) => new VisionPipelineStepResult
        {
            Step = step,
            Skipped = true,
            AcceptancePassed = false,
            AcceptanceMessage = $"Step was not run because earlier step '{ngStepName}' was NG and this step needs its result."
        };

        internal static bool IsNotRunAfterNg(VisionPipelineStepResult result) =>
            result != null && result.Skipped && !result.AcceptancePassed;

        private static int ReadMeanLimit(VisionPipelineStep step, string key, int fallback) =>
            step.Parameters != null
            && step.Parameters.TryGetValue(key, out string text)
            && int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int value)
                ? value
                : fallback;

        private static VisionToolResult CreateMarked(string marker, string message, TimeSpan elapsed, Mat resultImage)
        {
            VisionToolResult result = new VisionToolResult
            {
                Success = true,
                Message = message ?? string.Empty,
                Elapsed = elapsed,
                ErrorCode = VisionToolErrorCode.None,
                ResultStatus = VisionToolResultStatus.Passed,
                ResultImage = resultImage
            };
            result.Metrics[marker] = 1D;
            return result;
        }

        private static bool HasMarker(VisionToolResult result, string marker) =>
            result?.Metrics != null && result.Metrics.TryGetValue(marker, out double value) && value > 0D;

        private static bool TryTake(VisionToolResult result, string marker)
        {
            if (result?.Metrics == null || !result.Metrics.TryGetValue(marker, out double value))
            {
                return false;
            }

            result.Metrics.Remove(marker);
            return value > 0D;
        }
    }
}