using System;
using System.Globalization;

namespace OpenVisionLab
{
    internal static class VisionToolVerificationText
    {
        public static string PreviewOk => OpenVisionLanguageService.T("VisionTool.Status.PreviewOk");

        public static string PreviewNg => OpenVisionLanguageService.T("VisionTool.Status.PreviewNg");

        public static string InspectionJudgmentNotEvaluated =>
            OpenVisionLanguageService.T("VisionTool.Status.InspectionJudgmentNotEvaluated");

        public static string InspectionJudgmentNg =>
            OpenVisionLanguageService.T("VisionTool.Status.InspectionJudgmentNg");

        public static string InspectionNoDetection =>
            OpenVisionLanguageService.T("VisionTool.Status.InspectionNoDetection");

        public static string PreviewNotRun => OpenVisionLanguageService.T("VisionTool.Verification.PreviewNotRun");

        public static string RunPreview => OpenVisionLanguageService.T("VisionTool.Verification.RunPreview");

        public static string AddToPipeline => OpenVisionLanguageService.T("VisionTool.Verification.AddToPipeline");

        public static string CheckResultThenAddPipeline =>
            OpenVisionLanguageService.T("VisionTool.Verification.CheckResultThenAddPipeline");

        public static string AdjustAreaThreshold =>
            OpenVisionLanguageService.T("VisionTool.Verification.AdjustAreaThreshold");

        public static string AdjustRoiContrastScan =>
            OpenVisionLanguageService.T("VisionTool.Verification.AdjustRoiContrastScan");

        public static string ResultNotRun => OpenVisionLanguageService.T("VisionTool.Review.ResultNotRun");

        public static string DecisionLabel => OpenVisionLanguageService.T("VisionTool.Review.Label.Decision");

        public static string CriteriaLabel => OpenVisionLanguageService.T("VisionTool.Review.Label.Criteria");

        public static string CountLabel => OpenVisionLanguageService.T("VisionTool.Review.Label.Count");

        public static string StateLabel => OpenVisionLanguageService.T("VisionTool.Review.Label.State");

        public static string MaxAreaLabel => OpenVisionLanguageService.T("VisionTool.Review.Label.MaxArea");

        public static string CenterLabel => OpenVisionLanguageService.T("VisionTool.Review.Label.Center");

        public static string BoxLabel => OpenVisionLanguageService.T("VisionTool.Review.Label.Box");

        public static string ScoreLabel => OpenVisionLanguageService.T("VisionTool.Review.Label.Score");

        public static string AngleLabel => OpenVisionLanguageService.T("VisionTool.Review.Label.Angle");

        public static string ScaleLabel => OpenVisionLanguageService.T("VisionTool.Review.Label.Scale");

        public static string TactLabel => OpenVisionLanguageService.T("VisionTool.Review.Label.Tact");

        public static string DistanceLabel => OpenVisionLanguageService.T("VisionTool.Review.Label.Distance");

        public static string LengthLabel => OpenVisionLanguageService.T("VisionTool.Review.Label.Length");

        public static string LinesLabel => OpenVisionLanguageService.T("VisionTool.Review.Label.Lines");

        public static string EdgeLabel => OpenVisionLanguageService.T("VisionTool.Review.Label.Edge");

        public static string PointLabel => OpenVisionLanguageService.T("VisionTool.Review.Label.Point");

        public static string CrossLabel => OpenVisionLanguageService.T("VisionTool.Review.Label.Cross");

        public static string MmLabel => OpenVisionLanguageService.T("VisionTool.Review.Label.Mm");

        public static string NoResult => OpenVisionLanguageService.T("VisionTool.Review.NoResult");

        public static string NoMatch => OpenVisionLanguageService.T("VisionTool.Review.NoMatch");

        public static string NoEdge => OpenVisionLanguageService.T("VisionTool.Review.NoEdge");

        public static string NeedPair => OpenVisionLanguageService.T("VisionTool.Review.NeedPair");

        public static string CrossYes => OpenVisionLanguageService.T("VisionTool.Review.CrossYes");

        public static string CrossNo => OpenVisionLanguageService.T("VisionTool.Review.CrossNo");

        public static string FullImage => OpenVisionLanguageService.T("VisionTool.Review.FullImage");

        public static string FullImageRoiFallback =>
            OpenVisionLanguageService.T("VisionTool.Review.FullImageRoiFallback");

        public static string OriginalImage => OpenVisionLanguageService.T("VisionTool.Review.OriginalImage");

        public static string RoiOn => OpenVisionLanguageService.T("VisionTool.Review.RoiOn");

        public static string MultiRoi => OpenVisionLanguageService.T("VisionTool.Review.MultiRoi");

        public static string ThresholdOff => OpenVisionLanguageService.T("VisionTool.Review.ThresholdOff");

        public static string MaskOn => OpenVisionLanguageService.T("VisionTool.Review.MaskOn");

        public static string MaskOff => OpenVisionLanguageService.T("VisionTool.Review.MaskOff");

        public static string AngleOn => OpenVisionLanguageService.T("VisionTool.Review.AngleOn");

        public static string AngleOff => OpenVisionLanguageService.T("VisionTool.Review.AngleOff");

        public static string ScaleOn => OpenVisionLanguageService.T("VisionTool.Review.ScaleOn");

        public static string ScaleOff => OpenVisionLanguageService.T("VisionTool.Review.ScaleOff");

        public static string PyramidOn => OpenVisionLanguageService.T("VisionTool.Review.PyramidOn");

        public static string LinePurposeLabel => OpenVisionLanguageService.T("VisionTool.Line.PurposeLabel");

        public static string LineSettingLabel => OpenVisionLanguageService.T("VisionTool.Line.SettingLabel");

        public static string LinePurposeEdge => OpenVisionLanguageService.T("VisionTool.Line.Purpose.Edge");

        public static string LinePurposeMeasure => OpenVisionLanguageService.T("VisionTool.Line.Purpose.Measure");

        public static string LinePurposeIntersection => OpenVisionLanguageService.T("VisionTool.Line.Purpose.Intersection");

        public static string LineA => OpenVisionLanguageService.T("VisionTool.Line.LineA");

        public static string LineB => OpenVisionLanguageService.T("VisionTool.Line.LineB");

        public static string EditSelectedLineRoiTooltip => OpenVisionLanguageService.T("VisionTool.Line.EditSelectedRoiToolTip");

        public static string FormatTeachingState(string toolName)
        {
            return string.Format(
                CultureInfo.CurrentCulture,
                OpenVisionLanguageService.T("VisionTool.Verification.TeachingStateFormat"),
                SafeText(toolName, "Tool"));
        }

        public static string FormatResultState(string toolName, string decision)
        {
            return string.Format(
                CultureInfo.CurrentCulture,
                OpenVisionLanguageService.T("VisionTool.Verification.ResultStateFormat"),
                SafeText(toolName, "Tool"),
                SafeText(decision, "-"));
        }

        public static string FormatVerificationHeader(string toolName)
        {
            return string.Format(
                CultureInfo.CurrentCulture,
                OpenVisionLanguageService.T("VisionTool.Verification.HeaderFormat"),
                SafeText(toolName, "Tool"));
        }

        public static string FormatNextAction(string nextAction)
        {
            return string.Format(
                CultureInfo.CurrentCulture,
                OpenVisionLanguageService.T("VisionTool.Verification.NextActionFormat"),
                SafeText(nextAction, "-"));
        }

        public static string FormatCompactGuide(
            string header,
            string state,
            string criteria,
            string nextAction)
        {
            return string.Format(
                CultureInfo.CurrentCulture,
                OpenVisionLanguageService.T("VisionTool.Verification.CompactGuideFormat"),
                SafeText(header, "-"),
                SafeText(state, "-"),
                SafeText(criteria, "-"),
                FormatNextAction(nextAction));
        }

        public static string FormatResultGuidance(
            string decision,
            string criteria,
            string reason,
            string nextAction)
        {
            return string.Format(
                CultureInfo.CurrentCulture,
                OpenVisionLanguageService.T("VisionTool.Verification.ResultGuidanceFormat"),
                SafeText(decision, "-"),
                SafeText(criteria, "-"),
                SafeText(reason, "-"),
                SafeText(nextAction, "-"));
        }

        public static string CreateAreaSuccessReason(int count, double maxArea)
        {
            return string.Format(
                CultureInfo.CurrentCulture,
                OpenVisionLanguageService.T("VisionTool.Verification.AreaSuccessReasonFormat"),
                count,
                maxArea);
        }

        public static string FormatAreaCriteria(int minArea, int maxArea, string thresholdText, string roiText, string suffix)
        {
            return string.Format(
                CultureInfo.CurrentCulture,
                OpenVisionLanguageService.T("VisionTool.Verification.AreaCriteriaFormat"),
                minArea,
                maxArea,
                SafeText(thresholdText, "-"),
                SafeText(roiText, "-"),
                SafeText(suffix, "-"));
        }

        public static string FormatThreshold(double threshold)
        {
            return string.Format(
                CultureInfo.CurrentCulture,
                OpenVisionLanguageService.T("VisionTool.Verification.ThresholdFormat"),
                threshold);
        }

        public static string FormatAdaptiveThreshold(double threshold)
        {
            return string.Format(
                CultureInfo.CurrentCulture,
                OpenVisionLanguageService.T("VisionTool.Verification.AdaptiveThresholdFormat"),
                threshold);
        }

        public static string FormatTemplateReadyStatus(string detail)
        {
            return string.Format(
                CultureInfo.CurrentCulture,
                OpenVisionLanguageService.T("VisionTool.TemplateStatus.ReadyFormat"),
                SafeText(detail, "-"));
        }

        public static string FormatTemplateMissingStatus(string path)
        {
            return string.Format(
                CultureInfo.CurrentCulture,
                OpenVisionLanguageService.T("VisionTool.TemplateStatus.MissingFormat"),
                SafeText(path, "-"));
        }

        public static string TemplateNotSelectedStatus =>
            OpenVisionLanguageService.T("VisionTool.TemplateStatus.NotSelected");

        public static string AreaFailureReason =>
            OpenVisionLanguageService.T("VisionTool.Verification.AreaFailureReason");

        public static string FormatAreaSummary(
            string title,
            int count,
            double maxArea,
            double centerX,
            double centerY,
            double boxWidth,
            double boxHeight)
        {
            return string.Format(
                CultureInfo.CurrentCulture,
                OpenVisionLanguageService.T("VisionTool.Review.AreaSummaryFormat"),
                SafeText(title, "Area result"),
                count,
                maxArea,
                centerX,
                centerY,
                boxWidth,
                boxHeight);
        }

        public static string FormatAreaEmptySummary(string title, string emptyState)
        {
            return string.Format(
                CultureInfo.CurrentCulture,
                OpenVisionLanguageService.T("VisionTool.Review.AreaEmptySummaryFormat"),
                SafeText(title, "Area result"),
                SafeText(emptyState, NoResult));
        }

        public static string CreateLineEdgeReason(int lineCount, int edgePointCount)
        {
            return string.Format(
                CultureInfo.CurrentCulture,
                OpenVisionLanguageService.T("VisionTool.Verification.LineEdgeReasonFormat"),
                lineCount,
                edgePointCount);
        }

        public static string LineEdgeFailureReason =>
            OpenVisionLanguageService.T("VisionTool.Verification.LineEdgeFailureReason");

        public static string CreateLineDistanceReason(double distancePx, double count)
        {
            return string.Format(
                CultureInfo.CurrentCulture,
                OpenVisionLanguageService.T("VisionTool.Verification.LineDistanceReasonFormat"),
                distancePx,
                count);
        }

        public static string LineDistanceFailureReason =>
            OpenVisionLanguageService.T("VisionTool.Verification.LineDistanceFailureReason");

        public static string LineIntersectionSuccessReason =>
            OpenVisionLanguageService.T("VisionTool.Verification.LineIntersectionSuccessReason");

        public static string LineIntersectionFailureReason =>
            OpenVisionLanguageService.T("VisionTool.Verification.LineIntersectionFailureReason");

        public static string PreviewNotRunCurrentParameters =>
            OpenVisionLanguageService.T("VisionTool.Verification.PreviewNotRunCurrentParameters");

        public static string PreviewNotRunCurrentRoute =>
            OpenVisionLanguageService.T("VisionTool.Verification.PreviewNotRunCurrentRoute");

        public static string FormatMatchCountCriteria(int count)
        {
            return string.Format(
                CultureInfo.CurrentCulture,
                OpenVisionLanguageService.T("VisionTool.Review.MatchCountCriteriaFormat"),
                count);
        }

        public static string FormatCannyCriteria(string rangeText)
        {
            return string.Format(
                CultureInfo.CurrentCulture,
                OpenVisionLanguageService.T("VisionTool.Review.CannyCriteriaFormat"),
                SafeText(rangeText, "-"));
        }

        public static string FormatSearchCriteria(string searchText)
        {
            return string.Format(
                CultureInfo.CurrentCulture,
                OpenVisionLanguageService.T("VisionTool.Review.SearchCriteriaFormat"),
                SafeText(searchText, "-"));
        }

        public static string FormatPointsCriteria(int points)
        {
            return string.Format(
                CultureInfo.CurrentCulture,
                OpenVisionLanguageService.T("VisionTool.Review.PointsCriteriaFormat"),
                points);
        }

        public static string FormatFeatureRatioCriteria(double ratio)
        {
            return string.Format(
                CultureInfo.CurrentCulture,
                OpenVisionLanguageService.T("VisionTool.Review.FeatureRatioCriteriaFormat"),
                ratio);
        }

        public static string FormatRansacCriteria(double threshold)
        {
            return string.Format(
                CultureInfo.CurrentCulture,
                OpenVisionLanguageService.T("VisionTool.Review.RansacCriteriaFormat"),
                threshold);
        }

        public static string FormatMatchingSummary(
            string title,
            int count,
            double score,
            double centerX,
            double centerY,
            double boxWidth,
            double boxHeight,
            double angle,
            string scaleSuffix,
            string tactSuffix)
        {
            return string.Format(
                CultureInfo.CurrentCulture,
                OpenVisionLanguageService.T("VisionTool.Review.MatchingSummaryFormat"),
                SafeText(title, "Match"),
                count,
                score,
                centerX,
                centerY,
                boxWidth,
                boxHeight,
                angle,
                scaleSuffix ?? string.Empty,
                tactSuffix ?? string.Empty);
        }

        public static string FormatMatchingEmptySummary(string title)
        {
            return string.Format(
                CultureInfo.CurrentCulture,
                OpenVisionLanguageService.T("VisionTool.Review.MatchingEmptySummaryFormat"),
                SafeText(title, "Match"));
        }

        public static string FormatLineCriteria(string purpose, string lineName, double contrast, double samplingStep, string roiText)
        {
            return string.Format(
                CultureInfo.CurrentCulture,
                OpenVisionLanguageService.T("VisionTool.Verification.LineCriteriaFormat"),
                SafeText(purpose, "Line"),
                SafeText(lineName, "Line"),
                contrast,
                samplingStep,
                SafeText(roiText, "-"));
        }

        public static string CreateLinePurposeText(string purposeName)
        {
            if (string.Equals(purposeName, "Measure", StringComparison.OrdinalIgnoreCase))
            {
                return LinePurposeMeasure;
            }

            if (string.Equals(purposeName, "Intersection", StringComparison.OrdinalIgnoreCase))
            {
                return LinePurposeIntersection;
            }

            return LinePurposeEdge;
        }

        public static string CreateLinePurposeHint(string purposeName)
        {
            if (string.Equals(purposeName, "Measure", StringComparison.OrdinalIgnoreCase))
            {
                return OpenVisionLanguageService.T("VisionTool.Line.Purpose.MeasureHint");
            }

            if (string.Equals(purposeName, "Intersection", StringComparison.OrdinalIgnoreCase))
            {
                return OpenVisionLanguageService.T("VisionTool.Line.Purpose.IntersectionHint");
            }

            return OpenVisionLanguageService.T("VisionTool.Line.Purpose.EdgeHint");
        }

        public static string FormatLineEdgeEmptySummary()
        {
            return OpenVisionLanguageService.T("VisionTool.Review.LineEdgeEmptySummary");
        }

        public static string FormatLineDistanceEmptySummary()
        {
            return OpenVisionLanguageService.T("VisionTool.Review.LineDistanceEmptySummary");
        }

        public static string FormatLineDistanceSummary(double distancePx, double? distanceMm, double count)
        {
            if (distanceMm.HasValue)
            {
                return string.Format(
                    CultureInfo.CurrentCulture,
                    OpenVisionLanguageService.T("VisionTool.Review.LineDistanceSummaryWithMmFormat"),
                    distancePx,
                    distanceMm.Value,
                    count);
            }

            return string.Format(
                CultureInfo.CurrentCulture,
                OpenVisionLanguageService.T("VisionTool.Review.LineDistanceSummaryFormat"),
                distancePx,
                count);
        }

        public static string FormatLineIntersectionSummary(double x, double y, double edgeCount, bool crosses)
        {
            return string.Format(
                CultureInfo.CurrentCulture,
                OpenVisionLanguageService.T("VisionTool.Review.LineIntersectionSummaryFormat"),
                x,
                y,
                crosses ? CrossYes : CrossNo,
                edgeCount);
        }

        public static string FormatLineIntersectionNoCrossSummary(double edgeCount)
        {
            return string.Format(
                CultureInfo.CurrentCulture,
                OpenVisionLanguageService.T("VisionTool.Review.LineIntersectionNoCrossSummaryFormat"),
                edgeCount);
        }

        public static string FormatLineMeasureSummary(double length, double lengthMm, double angle)
        {
            return string.Format(
                CultureInfo.CurrentCulture,
                OpenVisionLanguageService.T("VisionTool.Review.LineMeasureSummaryFormat"),
                length,
                lengthMm,
                angle);
        }

        public static string FormatLineEdgeSummary(int lineCount, int edgePointCount, double length)
        {
            return string.Format(
                CultureInfo.CurrentCulture,
                OpenVisionLanguageService.T("VisionTool.Review.LineEdgeSummaryFormat"),
                lineCount,
                edgePointCount,
                length);
        }

        public static string FormatLineNeedPairSummary(int edgePointCount)
        {
            return string.Format(
                CultureInfo.CurrentCulture,
                OpenVisionLanguageService.T("VisionTool.Review.LineNeedPairSummaryFormat"),
                edgePointCount);
        }

        public static string T(string key, string fallbackText)
        {
            string value = OpenVisionLanguageService.T(key);
            return string.IsNullOrWhiteSpace(value) || string.Equals(value, key, StringComparison.Ordinal)
                ? fallbackText
                : value;
        }

        private static string SafeText(string text, string fallback)
        {
            return string.IsNullOrWhiteSpace(text) ? fallback : text.Trim();
        }
    }
}
