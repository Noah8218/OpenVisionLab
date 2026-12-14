using OpenVisionLab.Vision2D.Tool;
using System;
using System.Collections.Generic;
using System.Globalization;

namespace OpenVisionLab
{
    internal static class AffineTransformResultReviewPresenter
    {
        public static void Show(
            VisionToolResult result,
            Action<string, bool, IEnumerable<VisionToolResultReviewItem>, string> showResultReview)
        {
            if (showResultReview == null)
            {
                return;
            }

            bool isSuccess = result?.Success == true;
            IReadOnlyDictionary<string, double> metrics = result?.Metrics;
            double validRatio = Metric(metrics, VisionPipelineKnownMetrics.AffineValidPixelRatio);
            string summary = string.Format(
                CultureInfo.CurrentCulture,
                OpenVisionLanguageService.T("VisionTool.Affine.ResultSummaryFormat"),
                isSuccess ? VisionToolVerificationText.PreviewOk : VisionToolVerificationText.PreviewNg,
                validRatio * 100D);

            List<VisionToolResultReviewItem> items = new List<VisionToolResultReviewItem>
            {
                VisionToolResultReviewPresenter.Item(
                    OpenVisionLanguageService.T("VisionTool.Affine.MatrixLabel"),
                    FormatMatrix(metrics)),
                VisionToolResultReviewPresenter.Item(
                    OpenVisionLanguageService.T("VisionTool.Affine.ValidPixelLabel"),
                    string.Format(CultureInfo.CurrentCulture, "{0:0.0}%", validRatio * 100D)),
                VisionToolResultReviewPresenter.Item(
                    OpenVisionLanguageService.T("VisionTool.Affine.DeterminantLabel"),
                    Metric(metrics, VisionPipelineKnownMetrics.AffineDeterminant).ToString("0.####", CultureInfo.CurrentCulture)),
                VisionToolResultReviewPresenter.Item(
                    OpenVisionLanguageService.T("VisionTool.Affine.SourceAreaLabel"),
                    Metric(metrics, VisionPipelineKnownMetrics.AffineSourceTriangleArea).ToString("0.### px²", CultureInfo.CurrentCulture)),
                VisionToolResultReviewPresenter.Item(
                    OpenVisionLanguageService.T("VisionTool.Affine.DestinationAreaLabel"),
                    Metric(metrics, VisionPipelineKnownMetrics.AffineDestinationTriangleArea).ToString("0.### px²", CultureInfo.CurrentCulture))
            };

            string guidance = isSuccess
                ? OpenVisionLanguageService.T("VisionTool.Affine.SuccessGuidance")
                : string.Format(
                    CultureInfo.CurrentCulture,
                    OpenVisionLanguageService.T("VisionTool.Affine.FailureGuidanceFormat"),
                    result == null
                        ? string.Empty
                        : string.Format(
                            CultureInfo.CurrentCulture,
                            "{0}: {1}",
                            result.ErrorName,
                            result.Message));

            showResultReview(summary, isSuccess, items, guidance);
        }

        private static string FormatMatrix(IReadOnlyDictionary<string, double> metrics)
        {
            return string.Format(
                CultureInfo.CurrentCulture,
                "[{0:0.###} {1:0.###} {2:0.###}; {3:0.###} {4:0.###} {5:0.###}]",
                Metric(metrics, VisionPipelineKnownMetrics.AffineM11),
                Metric(metrics, VisionPipelineKnownMetrics.AffineM12),
                Metric(metrics, VisionPipelineKnownMetrics.AffineM13),
                Metric(metrics, VisionPipelineKnownMetrics.AffineM21),
                Metric(metrics, VisionPipelineKnownMetrics.AffineM22),
                Metric(metrics, VisionPipelineKnownMetrics.AffineM23));
        }

        private static double Metric(IReadOnlyDictionary<string, double> metrics, string name)
        {
            return metrics != null && metrics.TryGetValue(name, out double value) && double.IsFinite(value)
                ? value
                : 0D;
        }

        private static string T(string key, string fallback)
        {
            string translated = OpenVisionLanguageService.T(key);
            return string.IsNullOrWhiteSpace(translated) || string.Equals(translated, key, StringComparison.Ordinal)
                ? fallback
                : translated;
        }
    }
}
