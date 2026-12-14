using OpenVisionLab.Vision2D.Result;
using OpenVisionLab.Vision2D.Tool;
using OpenVisionLab.Contracts;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace OpenVisionLab
{
    internal readonly struct LineToolResultExplanation
    {
        private LineToolResultExplanation(
            bool isSuccess,
            string decision,
            string reason,
            string resultNextAction,
            string guideNextAction)
        {
            IsSuccess = isSuccess;
            Decision = decision ?? string.Empty;
            Reason = reason ?? string.Empty;
            ResultNextAction = resultNextAction ?? string.Empty;
            GuideNextAction = guideNextAction ?? string.Empty;
        }

        public bool IsSuccess { get; }
        public string Decision { get; }
        public string Reason { get; }
        public string ResultNextAction { get; }
        public string GuideNextAction { get; }

        public static LineToolResultExplanation CreateLineResult(
            IEnumerable<LineGaugeResult> results,
            LineToolPurpose purpose)
        {
            List<LineGaugeResult> lines = results?.Where(item => item != null).ToList() ?? new List<LineGaugeResult>();
            int edgePointCount = lines.Sum(item => item.EdgePointCount);
            bool isSuccess = lines.Count > 0 && edgePointCount > 0;
            string reason = isSuccess
                ? CreateLineSuccessReason(lines, edgePointCount, purpose)
                : CreateLineFailureReason(purpose);

            return Create(isSuccess, reason);
        }

        public static LineToolResultExplanation CreateDistanceResult(VisionToolResult result)
        {
            bool isSuccess = result?.Success == true;
            string reason;
            if (!isSuccess || result.Metrics == null)
            {
                reason = Combine(
                    VisionToolVerificationText.LineDistanceFailureReason,
                    OpenVisionLanguageService.T("VisionTool.LineReview.DistanceFailureCause"));
                return Create(false, reason);
            }

            result.Metrics.TryGetValue(VisionPipelineKnownMetrics.DistanceCount, out double count);
            result.Metrics.TryGetValue(VisionPipelineKnownMetrics.DistancePxAvg, out double distancePx);
            result.Metrics.TryGetValue(VisionPipelineKnownMetrics.DistanceMmAvg, out double distanceMm);
            string distanceText = distanceMm > 0D
                ? string.Format(
                    CultureInfo.CurrentCulture,
                    OpenVisionLanguageService.T("VisionTool.LineReview.DistanceSuccessWithMmFormat"),
                    distancePx,
                    distanceMm,
                    count)
                : VisionToolVerificationText.CreateLineDistanceReason(distancePx, count);
            return Create(
                true,
                Combine(
                    distanceText,
                    OpenVisionLanguageService.T("VisionTool.LineReview.DistanceSuccessHint")));
        }

        public static LineToolResultExplanation CreateIntersectionResult(bool crosses)
        {
            string reason = crosses
                ? Combine(
                    VisionToolVerificationText.LineIntersectionSuccessReason,
                    OpenVisionLanguageService.T("VisionTool.LineReview.IntersectionSuccessHint"))
                : Combine(
                    VisionToolVerificationText.LineIntersectionFailureReason,
                    OpenVisionLanguageService.T("VisionTool.LineReview.IntersectionFailureCause"));
            return Create(crosses, reason);
        }

        private static LineToolResultExplanation Create(bool isSuccess, string reason)
        {
            return new LineToolResultExplanation(
                isSuccess,
                isSuccess ? VisionToolVerificationText.PreviewOk : VisionToolVerificationText.PreviewNg,
                reason,
                isSuccess ? VisionToolVerificationText.CheckResultThenAddPipeline : VisionToolVerificationText.AdjustRoiContrastScan,
                isSuccess ? VisionToolVerificationText.AddToPipeline : VisionToolVerificationText.AdjustRoiContrastScan);
        }

        private static string CreateLineSuccessReason(
            List<LineGaugeResult> lines,
            int edgePointCount,
            LineToolPurpose purpose)
        {
            LineGaugeResult best = lines
                .OrderByDescending(item => item.EdgePointCount)
                .ThenByDescending(item => item.FitLine?.Distance() ?? 0D)
                .FirstOrDefault();
            double length = best?.FitLine?.Distance() ?? 0D;
            string metricText = string.Format(
                CultureInfo.CurrentCulture,
                OpenVisionLanguageService.T("VisionTool.LineReview.EdgeSuccessFormat"),
                lines.Count,
                edgePointCount,
                length);
            return Combine(metricText, CreatePurposeHint(purpose));
        }

        private static string CreateLineFailureReason(LineToolPurpose purpose)
        {
            string detail = purpose == LineToolPurpose.Measure
                ? OpenVisionLanguageService.T("VisionTool.LineReview.MeasureFailureCause")
                : purpose == LineToolPurpose.Intersection
                    ? OpenVisionLanguageService.T("VisionTool.LineReview.IntersectionFailureCause")
                    : OpenVisionLanguageService.T("VisionTool.LineReview.EdgeFailureCause");
            return Combine(VisionToolVerificationText.LineEdgeFailureReason, detail);
        }

        private static string CreatePurposeHint(LineToolPurpose purpose)
        {
            if (purpose == LineToolPurpose.Measure)
            {
                return OpenVisionLanguageService.T("VisionTool.LineReview.MeasureSuccessHint");
            }

            if (purpose == LineToolPurpose.Intersection)
            {
                return OpenVisionLanguageService.T("VisionTool.LineReview.IntersectionLineSuccessHint");
            }

            return OpenVisionLanguageService.T("VisionTool.LineReview.EdgeSuccessHint");
        }

        private static string Combine(string reason, string detail)
        {
            if (string.IsNullOrWhiteSpace(detail))
            {
                return reason ?? string.Empty;
            }

            if (string.IsNullOrWhiteSpace(reason))
            {
                return detail;
            }

            return reason + " / " + detail;
        }

        private static string T(string key, string fallbackText)
        {
            return VisionToolVerificationText.T(key, fallbackText);
        }
    }
}
