using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace OpenVisionLab
{
    internal static class VisionToolWpfStatusPresenter
    {
        public static void Apply(TextBlock textBlock, string status)
        {
            if (textBlock == null)
            {
                return;
            }

            string rawText = status ?? string.Empty;
            string displayText = LocalizeStatusText(rawText);
            textBlock.Text = displayText;
            textBlock.Foreground = ResolveBrush(textBlock, rawText, displayText);
            textBlock.FontWeight = string.IsNullOrWhiteSpace(rawText) ? FontWeights.Normal : FontWeights.SemiBold;
        }

        private static string LocalizeStatusText(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return string.Empty;
            }

            text = ReplaceLeadingStatus(text, "Preview OK", "VisionTool.Status.PreviewOk");
            text = ReplaceLeadingStatus(text, "Preview NG", "VisionTool.Status.PreviewNg");
            text = ReplaceLeadingStatus(text, "Offset OK", "VisionTool.Status.OffsetOk");
            text = ReplaceLeadingStatus(text, "Pipeline added", "VisionTool.Status.PipelineAdded");
            text = ReplaceLeadingStatus(text, "Output layer ready", "VisionTool.Status.OutputLayerReady");
            text = ReplaceLeadingStatus(text, "Pipeline add unavailable", "VisionTool.Status.PipelineAddUnavailable");
            return text;
        }

        private static string ReplaceLeadingStatus(string text, string prefix, string localizationKey)
        {
            if (!text.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                return text;
            }

            string localizedPrefix = OpenVisionLanguageService.T(localizationKey);
            if (string.IsNullOrWhiteSpace(localizedPrefix) || string.Equals(localizedPrefix, localizationKey, StringComparison.Ordinal))
            {
                localizedPrefix = prefix;
            }

            return localizedPrefix + text.Substring(prefix.Length);
        }

        private static Brush ResolveBrush(FrameworkElement element, string rawText, string displayText)
        {
            string raw = rawText ?? string.Empty;
            string combined = raw + " " + (displayText ?? string.Empty);
            if (string.IsNullOrWhiteSpace(combined))
            {
                return FindBrush(element, "VisionTool.SecondaryTextBrush");
            }

            if (StartsWithAny(raw, "Preview NG", "Pipeline add unavailable")
                || ContainsAny(combined, " error", "failed", " fail ", "unavailable"))
            {
                return FindBrush(element, "VisionTool.StatusErrorBrush");
            }

            // 툴은 실행됐지만 판정이 NG인 상태줄("미리보기 OK / 검사 판정 NG / …")은 성공색이 아니라 경고색으로 보여 줍니다.
            if (raw.IndexOf(VisionToolVerificationText.InspectionJudgmentNg, StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return FindBrush(element, "VisionTool.StatusWarningBrush");
            }

            // 검출 없음은 정상 실행이지만 OK 판정은 아니므로 성공색 대신 기본 글자색으로 보여 줍니다.
            if (raw.IndexOf(VisionToolVerificationText.InspectionNoDetection, StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return FindBrush(element, "VisionTool.SecondaryTextBrush");
            }

            if (StartsWithAny(raw, "Preview OK", "Offset OK", "Pipeline added", "Output layer ready")
                || ContainsAny(combined, "ok", "passed", "success", "ready", "added"))
            {
                return FindBrush(element, "VisionTool.StatusSuccessBrush");
            }

            if (ContainsAny(combined, "warn", "check", "review"))
            {
                return FindBrush(element, "VisionTool.StatusWarningBrush");
            }

            return FindBrush(element, "VisionTool.SecondaryTextBrush");
        }

        private static bool StartsWithAny(string text, params string[] prefixes)
        {
            foreach (string prefix in prefixes)
            {
                if (text.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool ContainsAny(string text, params string[] tokens)
        {
            foreach (string token in tokens)
            {
                if (text.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }

            return false;
        }

        private static Brush FindBrush(FrameworkElement element, string resourceKey)
        {
            return element.TryFindResource(resourceKey) as Brush ?? Brushes.DimGray;
        }
    }
}
