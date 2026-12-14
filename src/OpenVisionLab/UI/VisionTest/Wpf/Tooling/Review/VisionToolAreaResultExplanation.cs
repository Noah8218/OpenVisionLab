using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace OpenVisionLab
{
    internal readonly struct VisionToolAreaResultExplanation
    {
        private VisionToolAreaResultExplanation(
            bool isSuccess,
            string decision,
            string reason,
            string nextAction)
        {
            IsSuccess = isSuccess;
            Decision = decision ?? string.Empty;
            Reason = reason ?? string.Empty;
            NextAction = nextAction ?? string.Empty;
        }

        public bool IsSuccess { get; }
        public string Decision { get; }
        public string Reason { get; }
        public string NextAction { get; }

        public static VisionToolAreaResultExplanation Create<TResult>(
            string toolName,
            IReadOnlyCollection<TResult> results,
            Func<TResult, double> getArea,
            Func<TResult, double> getBoxWidth,
            Func<TResult, double> getBoxHeight)
            where TResult : class
        {
            List<TResult> items = results?.Where(item => item != null).ToList() ?? new List<TResult>();
            bool isSuccess = items.Count > 0;
            string decision = isSuccess ? VisionToolVerificationText.PreviewOk : VisionToolVerificationText.PreviewNg;
            string reason = isSuccess
                ? CreateSuccessReason(toolName, items, getArea, getBoxWidth, getBoxHeight)
                : CreateFailureReason(toolName);
            string nextAction = isSuccess
                ? VisionToolVerificationText.CheckResultThenAddPipeline
                : VisionToolVerificationText.AdjustAreaThreshold;

            return new VisionToolAreaResultExplanation(isSuccess, decision, reason, nextAction);
        }

        private static string CreateSuccessReason<TResult>(
            string toolName,
            IReadOnlyCollection<TResult> items,
            Func<TResult, double> getArea,
            Func<TResult, double> getBoxWidth,
            Func<TResult, double> getBoxHeight)
            where TResult : class
        {
            TResult best = items.OrderByDescending(item => SafeValue(getArea, item)).First();
            double maxArea = SafeValue(getArea, best);
            List<string> parts = new List<string>
            {
                VisionToolVerificationText.CreateAreaSuccessReason(items.Count, maxArea)
            };

            if (getBoxWidth != null && getBoxHeight != null)
            {
                string boxFormat = OpenVisionLanguageService.T("VisionTool.AreaReview.BoxFormat");
                parts.Add(string.Format(
                    CultureInfo.CurrentCulture,
                    boxFormat,
                    SafeValue(getBoxWidth, best),
                    SafeValue(getBoxHeight, best)));
            }

            parts.Add(CreateSuccessHint(toolName));
            if (items.Count > 1)
            {
                parts.Add(OpenVisionLanguageService.T("VisionTool.AreaReview.MultipleCandidateRisk"));
            }

            return string.Join(" / ", parts.Where(item => !string.IsNullOrWhiteSpace(item)));
        }

        private static string CreateFailureReason(string toolName)
        {
            string reason = VisionToolVerificationText.AreaFailureReason;
            string detail = IsContour(toolName)
                ? OpenVisionLanguageService.T("VisionTool.AreaReview.ContourFailureCause")
                : IsBlob(toolName)
                    ? OpenVisionLanguageService.T("VisionTool.AreaReview.BlobFailureCause")
                    : OpenVisionLanguageService.T("VisionTool.AreaReview.FailureCause");
            return reason + " / " + detail;
        }

        private static string CreateSuccessHint(string toolName)
        {
            if (IsContour(toolName))
            {
                return OpenVisionLanguageService.T("VisionTool.AreaReview.ContourSuccessHint");
            }

            if (IsBlob(toolName))
            {
                return OpenVisionLanguageService.T("VisionTool.AreaReview.BlobSuccessHint");
            }

            return OpenVisionLanguageService.T("VisionTool.AreaReview.SuccessHint");
        }

        private static double SafeValue<TResult>(Func<TResult, double> getter, TResult item)
            where TResult : class
        {
            if (getter == null || item == null)
            {
                return 0D;
            }

            double value = getter(item);
            return double.IsNaN(value) || double.IsInfinity(value) ? 0D : value;
        }

        private static bool IsBlob(string toolName)
        {
            return (toolName ?? string.Empty).IndexOf("Blob", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool IsContour(string toolName)
        {
            return (toolName ?? string.Empty).IndexOf("Contour", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static string T(string key, string fallbackText)
        {
            return VisionToolVerificationText.T(key, fallbackText);
        }
    }
}
