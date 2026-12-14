using System;
using System.Collections.Generic;
using System.Globalization;

namespace OpenVisionLab
{
    // Formats read-only Guided Setup intent feedback from current fields and saved sample summaries.
    internal static class OpenVisionRecipeIntentFeedbackPresenter
    {
        internal static string BuildPinGapLatestRunText(
            OpenVisionRecipeSampleRunSummary sample,
            bool pixelOnly,
            string minimumText,
            string maximumText,
            string rangeMaximumText)
        {
            sample = sample ?? OpenVisionRecipeSampleRunSummary.Empty;
            string averageMetric = pixelOnly
                ? VisionPipelineKnownMetrics.DistancePxAvg
                : VisionPipelineKnownMetrics.DistanceMmAvg;
            string rangeMetric = pixelOnly
                ? VisionPipelineKnownMetrics.DistancePxRange
                : VisionPipelineKnownMetrics.DistanceMmRange;
            string expectedMetrics = averageMetric + "/" + rangeMetric;
            if (!sample.HasResult)
            {
                return (OpenVisionLanguageService.T("Recipe.IntentFeedback.BuildPinGapLatestRunText.LatestSampleNoRunResult") + " ")
                    + (OpenVisionLanguageService.T("Recipe.IntentFeedback.BuildPinGapLatestRunText.ImportPinGapXMLAnd") + " ")
                    + expectedMetrics
                    + OpenVisionLanguageService.T("Recipe.IntentFeedback.BuildPinGapLatestRunText.Here");
            }

            string metrics = sample.DistanceMetricText;
            if (string.IsNullOrWhiteSpace(metrics))
            {
                return (OpenVisionLanguageService.T("Recipe.IntentFeedback.BuildPinGapLatestRunText.LatestSampleNo") + " ")
                    + expectedMetrics
                    + OpenVisionLanguageService.T("Recipe.IntentFeedback.BuildPinGapLatestRunText.YetImportPinGapXML");
            }

            return (OpenVisionLanguageService.T("Recipe.IntentFeedback.BuildPinGapLatestRunText.LatestSample") + " ")
                + metrics
                + " / "
                + ResolvePinGapMetricAdvice(
                    metrics,
                    pixelOnly,
                    averageMetric,
                    rangeMetric,
                    minimumText,
                    maximumText,
                    rangeMaximumText);
        }

        internal static string BuildPinGapCalibrationReviewText(
            bool pixelOnly,
            string minimumText,
            string maximumText,
            string rangeMaximumText,
            string scaleText)
        {
            if (!OpenVisionRecipePinGapIntentSkill.TryParsePositiveDouble(minimumText, out double minimum)
                || !OpenVisionRecipePinGapIntentSkill.TryParsePositiveDouble(maximumText, out double maximum)
                || !OpenVisionRecipePinGapIntentSkill.TryParsePositiveDouble(rangeMaximumText, out double rangeMaximum))
            {
                return OpenVisionLanguageService.T("Recipe.IntentFeedback.BuildPinGapCalibrationReviewText.MISSINGMinMaxDistanceAnd");
            }

            if (minimum > maximum)
            {
                return OpenVisionLanguageService.T("Recipe.IntentFeedback.BuildPinGapCalibrationReviewText.MISSINGMinCannotBeGreater");
            }

            if (pixelOnly)
            {
                string pixelSummary = "PX-ONLY: "
                    + VisionPipelineKnownMetrics.DistancePxAvg
                    + " "
                    + minimum.ToString("0.###", CultureInfo.InvariantCulture)
                    + ".."
                    + maximum.ToString("0.###", CultureInfo.InvariantCulture)
                    + " px, "
                    + VisionPipelineKnownMetrics.DistancePxRange
                    + " <= "
                    + rangeMaximum.ToString("0.###", CultureInfo.InvariantCulture)
                    + " px. ";
                return pixelSummary + OpenVisionLanguageService.T("Recipe.IntentFeedback.BuildPinGapCalibrationReviewText.NoPhysicalUnitClaimIs");
            }

            if (!OpenVisionRecipePinGapIntentSkill.TryParsePositiveDouble(scaleText, out double mmPerPixel))
            {
                return OpenVisionLanguageService.T("Recipe.IntentFeedback.BuildPinGapCalibrationReviewText.MISSINGMmPxMustBe");
            }

            double minimumPx = minimum / mmPerPixel;
            double maximumPx = maximum / mmPerPixel;
            double rangeMaximumPx = rangeMaximum / mmPerPixel;

            string calibratedSummary = "MM-READY: PIXELPERMM "
                + mmPerPixel.ToString("0.######", CultureInfo.InvariantCulture)
                + " mm/px. DistanceMmAvg "
                + minimum.ToString("0.###", CultureInfo.InvariantCulture)
                + ".."
                + maximum.ToString("0.###", CultureInfo.InvariantCulture)
                + " mm = "
                + minimumPx.ToString("0.#", CultureInfo.InvariantCulture)
                + ".."
                + maximumPx.ToString("0.#", CultureInfo.InvariantCulture)
                + " px. DistanceMmRange <= "
                + rangeMaximum.ToString("0.###", CultureInfo.InvariantCulture)
                + " mm = "
                + rangeMaximumPx.ToString("0.#", CultureInfo.InvariantCulture)
                + " px. ";
            return calibratedSummary + OpenVisionLanguageService.T("Recipe.IntentFeedback.BuildPinGapCalibrationReviewText.KeepARangeOutlierGate");
        }

        internal static string BuildBlobCountLatestRunText(
            OpenVisionRecipeSampleRunSummary sample,
            string minimumText,
            string maximumText)
        {
            sample = sample ?? OpenVisionRecipeSampleRunSummary.Empty;
            if (!sample.HasResult)
            {
                return OpenVisionLanguageService.T("Recipe.IntentFeedback.BuildBlobCountLatestRunText.LatestSampleNoRunResult");
            }

            string metrics = sample.DisplayText;
            if (!OpenVisionRecipeBlobCountIntentSkill.TryExtractMetricValue(metrics, VisionPipelineKnownMetrics.ResultCount, out double count))
            {
                return OpenVisionLanguageService.T("Recipe.IntentFeedback.BuildBlobCountLatestRunText.LatestSampleNoResultCountYet");
            }

            return OpenVisionLanguageService.T("Recipe.IntentFeedback.BuildBlobCountLatestRunText.LatestSampleResultCount")
                + count.ToString("0.###", CultureInfo.InvariantCulture)
                + " / "
                + ResolveBlobCountMetricAdvice(count, minimumText, maximumText);
        }

        internal static string BuildContourCountLatestRunText(
            OpenVisionRecipeSampleRunSummary sample,
            string minimumText,
            string maximumText,
            string maximumAreaText)
        {
            sample = sample ?? OpenVisionRecipeSampleRunSummary.Empty;
            if (!sample.HasResult)
            {
                return OpenVisionLanguageService.T("Recipe.IntentFeedback.BuildContourCountLatestRunText.LatestSampleNoRunResult");
            }

            string metrics = sample.DisplayText;
            bool hasCount = OpenVisionRecipeContourCountIntentSkill.TryExtractMetricValue(metrics, VisionPipelineKnownMetrics.ResultCount, out double count);
            bool hasAreaMax = OpenVisionRecipeContourCountIntentSkill.TryExtractMetricValue(metrics, VisionPipelineKnownMetrics.AreaMax, out double areaMax);
            if (!hasCount && !hasAreaMax)
            {
                return OpenVisionLanguageService.T("Recipe.IntentFeedback.BuildContourCountLatestRunText.LatestSampleNoResultCountAreaMax");
            }

            List<string> parts = new List<string>();
            if (hasCount)
            {
                parts.Add(VisionPipelineKnownMetrics.ResultCount + "=" + count.ToString("0.###", CultureInfo.InvariantCulture));
            }

            if (hasAreaMax)
            {
                parts.Add(VisionPipelineKnownMetrics.AreaMax + "=" + areaMax.ToString("0.###", CultureInfo.InvariantCulture));
            }

            return (OpenVisionLanguageService.T("Recipe.IntentFeedback.BuildContourCountLatestRunText.LatestSample") + " ")
                + string.Join(", ", parts)
                + " / "
                + ResolveContourCountMetricAdvice(count, hasCount, areaMax, hasAreaMax, minimumText, maximumText, maximumAreaText);
        }

        private static string ResolvePinGapMetricAdvice(
            string metrics,
            bool pixelOnly,
            string averageMetric,
            string rangeMetric,
            string minimumText,
            string maximumText,
            string rangeMaximumText)
        {
            bool hasAverage = OpenVisionRecipePinGapIntentSkill.TryExtractMetricValue(metrics, averageMetric, out double average);
            bool hasRange = OpenVisionRecipePinGapIntentSkill.TryExtractMetricValue(metrics, rangeMetric, out double range);

            if (hasRange
                && OpenVisionRecipePinGapIntentSkill.TryParsePositiveDouble(rangeMaximumText, out double rangeMax)
                && range > rangeMax)
            {
                return OpenVisionLanguageService.T("Recipe.IntentFeedback.ResolvePinGapMetricAdvice.DecisionRangeNGNarrowROI");
            }

            bool hasMinimum = OpenVisionRecipePinGapIntentSkill.TryParsePositiveDouble(minimumText, out double minimum);
            bool hasMaximum = OpenVisionRecipePinGapIntentSkill.TryParsePositiveDouble(maximumText, out double maximum);
            if (hasAverage
                && ((hasMinimum && average < minimum) || (hasMaximum && average > maximum)))
            {
                return OpenVisionLanguageService.T(pixelOnly
                    ? "Recipe.PinGap.AverageDecisionPixels"
                    : "Recipe.PinGap.AverageDecisionCalibrated");
            }

            if (hasAverage && !hasRange)
            {
                return OpenVisionLanguageService.T("Recipe.IntentFeedback.ResolvePinGapMetricAdvice.DecisionAvgOnlyRerunWith");
            }

            if (hasAverage || hasRange)
            {
                return OpenVisionLanguageService.T("Recipe.IntentFeedback.ResolvePinGapMetricAdvice.DecisionDistanceGatesAreOK");
            }

            return OpenVisionLanguageService.T("Recipe.IntentFeedback.ResolvePinGapMetricAdvice.DecisionNoDistanceMetricRerun");
        }

        private static string ResolveBlobCountMetricAdvice(double count, string minimumText, string maximumText)
        {
            bool hasMinimum = OpenVisionRecipeBlobCountIntentSkill.TryParseNonNegativeInt(minimumText, out int minimum);
            bool hasMaximum = OpenVisionRecipeBlobCountIntentSkill.TryParseNonNegativeInt(maximumText, out int maximum);
            if (hasMinimum && hasMaximum && minimum <= maximum && (count < minimum || count > maximum))
            {
                return OpenVisionLanguageService.T("Recipe.IntentFeedback.ResolveBlobCountMetricAdvice.DecisionCountNGTuneThreshold");
            }

            if (hasMinimum && hasMaximum && minimum > maximum)
            {
                return OpenVisionLanguageService.T("Recipe.IntentFeedback.ResolveBlobCountMetricAdvice.DecisionCountFieldRangeIs");
            }

            return OpenVisionLanguageService.T("Recipe.IntentFeedback.ResolveBlobCountMetricAdvice.DecisionResultCountGateIsOK");
        }

        private static string ResolveContourCountMetricAdvice(
            double count,
            bool hasCount,
            double areaMax,
            bool hasAreaMax,
            string minimumText,
            string maximumText,
            string maximumAreaText)
        {
            bool hasMinimum = OpenVisionRecipeContourCountIntentSkill.TryParseNonNegativeInt(minimumText, out int minimum);
            bool hasMaximum = OpenVisionRecipeContourCountIntentSkill.TryParseNonNegativeInt(maximumText, out int maximum);
            if (hasCount && hasMinimum && hasMaximum && minimum <= maximum && (count < minimum || count > maximum))
            {
                return OpenVisionLanguageService.T("Recipe.IntentFeedback.ResolveBlobCountMetricAdvice.DecisionCountNGTuneThreshold");
            }

            if (hasAreaMax
                && OpenVisionRecipeContourCountIntentSkill.TryParsePositiveInt(maximumAreaText, out int maxArea)
                && areaMax > maxArea)
            {
                return OpenVisionLanguageService.T("Recipe.IntentFeedback.ResolveContourCountMetricAdvice.DecisionAreaMaxNGReduceOversized");
            }

            if (hasMinimum && hasMaximum && minimum > maximum)
            {
                return OpenVisionLanguageService.T("Recipe.IntentFeedback.ResolveBlobCountMetricAdvice.DecisionCountFieldRangeIs");
            }

            return OpenVisionLanguageService.T("Recipe.IntentFeedback.ResolveContourCountMetricAdvice.DecisionContourGatesAreOK");
        }
    }
}
