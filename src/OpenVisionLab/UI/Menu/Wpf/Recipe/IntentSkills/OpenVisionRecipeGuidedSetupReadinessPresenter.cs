using OpenVisionLab.Vision2D;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace OpenVisionLab
{
    // Formats read-only Guided Setup required-input and readiness state from current fields.
    internal static class OpenVisionRecipeGuidedSetupReadinessPresenter
    {
        internal static string BuildReadinessText(string template)
        {
            template = template ?? string.Empty;
            string setupLocation = OpenVisionLanguageService.T("Recipe.GuidedSetupReadiness.BuildReadinessText.EnterTheseValuesInThe");

            if (OpenVisionRecipeLlmIntent.IsLocatorRelativeBlobTemplate(template))
            {
                return OpenVisionLanguageService.T("Recipe.GuidedSetupReadiness.BuildReadinessText.RequiredInputsReviewedLocatorTemplate") + setupLocation;
            }

            if (OpenVisionRecipeLlmIntent.IsHybridRelativeRoiGapTemplate(template))
            {
                return OpenVisionLanguageService.T("Recipe.GuidedSetupReadiness.BuildReadinessText.RequiredInputsCroppedLocatorTemplate") + setupLocation;
            }

            if (IsPinArrayGapTemplate(template))
            {
                return OpenVisionLanguageService.T("Recipe.GuidedSetupReadiness.BuildReadinessText.RequiredInputsSourceImageReviewed") + setupLocation;
            }

            if (OpenVisionRecipeLlmIntent.IsDarkBandGapTemplate(template))
            {
                return OpenVisionLanguageService.T("Recipe.GuidedSetupReadiness.BuildReadinessText.RequiredInputOneOperatorReviewed") + setupLocation;
            }

            if (OpenVisionRecipeLlmIntent.IsLineDistanceTemplate(template))
            {
                return OpenVisionLanguageService.T("Recipe.GuidedSetupReadiness.BuildReadinessText.RequiredInputsROISamplesMin") + setupLocation;
            }

            if (OpenVisionRecipeLlmIntent.IsBlobTemplate(template))
            {
                return OpenVisionLanguageService.T("Recipe.GuidedSetupReadiness.BuildReadinessText.RequiredInputsROIThresholdExpected") + setupLocation;
            }

            if (OpenVisionRecipeLlmIntent.IsContourTemplate(template))
            {
                return OpenVisionLanguageService.T("Recipe.GuidedSetupReadiness.BuildReadinessText.RequiredInputsROIThresholdExpected2") + setupLocation;
            }

            if (OpenVisionRecipeLlmIntent.IsFeatureMatchingTemplate(template))
            {
                return OpenVisionLanguageService.T("Recipe.GuidedSetupReadiness.BuildReadinessText.RequiredInputsExistingFeatureTemplate") + setupLocation;
            }

            if (OpenVisionRecipeLlmIntent.IsMatchingTemplate(template))
            {
                return OpenVisionLanguageService.T("Recipe.GuidedSetupReadiness.BuildReadinessText.RequiredInputsExistingTemplatePath") + setupLocation;
            }

            if (OpenVisionRecipeLlmIntent.IsMeanTemplate(template))
            {
                return OpenVisionLanguageService.T("Recipe.GuidedSetupReadiness.BuildReadinessText.RequiredInputsOptionalROIBlank") + setupLocation;
            }

            if (OpenVisionRecipeLlmIntent.IsReferenceDifferenceTemplate(template))
            {
                return OpenVisionLanguageService.T("Recipe.GuidedSetupReadiness.BuildReadinessText.RequiredInputsExistingApprovedGood") + setupLocation;
            }

            if (OpenVisionRecipeLlmIntent.IsEdgeBasedTemplate(template))
            {
                return OpenVisionLanguageService.T("Recipe.GuidedSetupReadiness.BuildReadinessText.RequiredInputsExistingEdgeTemplate") + setupLocation;
            }

            return OpenVisionLanguageService.T("Recipe.GuidedSetupReadiness.BuildReadinessText.RequiredInputsReferenceTemplatePath") + setupLocation;
        }

        internal static OpenVisionRecipeGuidedSetupReadinessStatus Evaluate(OpenVisionRecipeGuidedSetupReadinessInput input)
        {
            input = input ?? new OpenVisionRecipeGuidedSetupReadinessInput();
            string template = input.Template ?? string.Empty;
            if (OpenVisionRecipeLlmIntent.IsLocatorRelativeBlobTemplate(template))
            {
                if (!OpenVisionRecipeLocatorRelativeBlobIntentSkill.TryCreatePlan(
                        input.ReferenceImagePath,
                        input.HybridSearchRoiText,
                        input.HybridRelativeRoiText,
                        input.HybridReferencePoseText,
                        input.HybridScoreMinimumText,
                        input.HybridScoreMarginText,
                        input.HybridAngleMinimumText,
                        input.HybridAngleMaximumText,
                        input.HybridScaleRatioMinimumText,
                        input.HybridScaleRatioMaximumText,
                        input.HybridMinimumValidPixelRatioText,
                        input.BlobCountThresholdText,
                        input.BlobCountMinAreaText,
                        input.BlobCountMaxAreaText,
                        string.Empty,
                        out OpenVisionRecipeLocatorRelativeBlobIntentSkill.Plan plan,
                        out string planMessage))
                {
                    return Status(false, "MISSING: " + planMessage);
                }

                bool minCountReady = OpenVisionRecipeBlobCountIntentSkill.TryParseNonNegativeInt(input.BlobCountMinCountText, out int minCount);
                bool maxCountReady = OpenVisionRecipeBlobCountIntentSkill.TryParseNonNegativeInt(input.BlobCountMaxCountText, out int maxCount);
                if (!minCountReady || !maxCountReady || minCount > maxCount)
                {
                    return Status(false, OpenVisionLanguageService.T("Recipe.GuidedSetupReadiness.Evaluate.MISSINGResultCountMinMaxMust"));
                }

                return Status(
                    true,
                    plan.IsMeasurementOnly
                        ? "LOCATION GATED / MEASURE READY / NOT JUDGED: evidence Candidate ID -> NormalizeImage -> fixed ROI Threshold + Blob / count range is review-only"
                        : "LOCATION GATED / MEASURE READY: evidence Candidate ID -> NormalizeImage -> fixed ROI Threshold + Blob / exact ResultCount gate");
            }

            if (OpenVisionRecipeLlmIntent.IsHybridRelativeRoiGapTemplate(template))
            {
                if (!OpenVisionRecipeHybridRelativeRoiIntentSkill.TryValidateInputs(
                        input.ReferenceImagePath,
                        input.HybridSearchRoiText,
                        input.HybridRelativeRoiText,
                        input.HybridReferencePoseText,
                        input.HybridScoreMinimumText,
                        input.HybridScoreMarginText,
                        input.HybridAngleMinimumText,
                        input.HybridAngleMaximumText,
                        input.HybridScaleRatioMinimumText,
                        input.HybridScaleRatioMaximumText,
                        input.HybridMinimumValidPixelRatioText,
                        out _,
                        out _,
                        out _,
                        out _,
                        out _,
                        out _,
                        out _,
                        out _,
                        out _,
                        out _,
                        out string message))
                {
                    return Status(false, "MISSING: " + message);
                }

                return Status(
                    true,
                    "LOCATION GATED / MEASURE READY / NOT JUDGED: Matching -> NormalizeImage -> relative-ROI LineDistance / px-only");
            }

            if (IsPinArrayGapTemplate(template))
            {
                return EvaluatePinArrayGap(input);
            }

            if (OpenVisionRecipeLlmIntent.IsDarkBandGapTemplate(template))
            {
                if (!OpenVisionRecipeDarkBandGapIntentSkill.TryParseCoarseRoi(
                        input.DarkBandGapRoiText,
                        out _,
                        out string message))
                {
                    return Status(false, "MISSING: " + message);
                }

                return Status(
                    true,
                    "MEASURE READY / NOT JUDGED: one coarse ROI / LineDistance Gap edge pair / px-only");
            }

            if (OpenVisionRecipeLlmIntent.IsLineDistanceTemplate(template))
            {
                List<string> missing = new List<string>();
                bool roiReady = OpenVisionRecipePinGapIntentSkill.TryParseRoiSamples(
                    input.PinGapRoiText,
                    out IReadOnlyList<OpenVisionRecipePinGapIntentSkill.RoiSample> roiSamples,
                    out _);
                bool minReady = OpenVisionRecipePinGapIntentSkill.TryParsePositiveDouble(input.PinGapDistanceMinText, out double minimum);
                bool maxReady = OpenVisionRecipePinGapIntentSkill.TryParsePositiveDouble(input.PinGapDistanceMaxText, out double maximum);
                bool rangeReady = OpenVisionRecipePinGapIntentSkill.TryParsePositiveDouble(input.PinGapRangeMaxText, out _);
                bool scaleReady = input.PinGapPixelOnly
                    || OpenVisionRecipePinGapIntentSkill.TryParsePositiveDouble(input.PinGapScaleText, out _);
                string unit = input.PinGapPixelOnly ? "px" : "mm";

                if (!roiReady) missing.Add(OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.PinGapIntentRoiLabelText.ROISamples"));
                if (!minReady) missing.Add((OpenVisionLanguageService.T("Recipe.GuidedSetupReadiness.Evaluate.Min") + " ") + unit);
                if (!maxReady) missing.Add((OpenVisionLanguageService.T("Recipe.GuidedSetupReadiness.Evaluate.Max") + " ") + unit);
                if (!rangeReady) missing.Add("Range " + unit);
                if (!scaleReady) missing.Add(OpenVisionLanguageService.T("Recipe.GuidedSetupReadiness.Evaluate.ValidMmPxOrBlank"));
                if (minReady && maxReady && minimum > maximum) missing.Add(OpenVisionLanguageService.T("Recipe.GuidedSetupReadiness.Evaluate.MinMax"));

                if (missing.Count > 0)
                {
                    return Status(false, (OpenVisionLanguageService.T("Recipe.GuidedSetupReadiness.Evaluate.MISSING") + " ") + string.Join(", ", missing));
                }

                string averageMetricName = input.PinGapPixelOnly
                    ? VisionPipelineKnownMetrics.DistancePxAvg
                    : VisionPipelineKnownMetrics.DistanceMmAvg;
                string rangeMetricName = input.PinGapPixelOnly
                    ? VisionPipelineKnownMetrics.DistancePxRange
                    : VisionPipelineKnownMetrics.DistanceMmRange;
                return Status(
                    true,
                    (OpenVisionLanguageService.T("Recipe.GuidedSetupReadiness.Evaluate.READY") + " ")
                        + (input.PinGapPixelOnly ? "PX-ONLY" : "MM-READY")
                        + " / "
                        + roiSamples.Count.ToString(CultureInfo.InvariantCulture)
                        + (OpenVisionLanguageService.T("Recipe.GuidedSetupReadiness.Evaluate.ROISamples") + " ")
                        + averageMetricName
                        + " + "
                        + rangeMetricName
                        + OpenVisionLanguageService.T("Recipe.GuidedSetupReadiness.Evaluate.Gates"));
            }

            if (OpenVisionRecipeLlmIntent.IsBlobTemplate(template))
            {
                List<string> missing = new List<string>();
                bool roiReady = OpenVisionRecipeBlobCountIntentSkill.TryParseRoi(
                    input.BlobCountRoiText,
                    out _,
                    out _,
                    out _,
                    out _,
                    out _);
                bool thresholdReady = OpenVisionRecipeBlobCountIntentSkill.TryParseByte(input.BlobCountThresholdText, out _);
                bool minCountReady = OpenVisionRecipeBlobCountIntentSkill.TryParseNonNegativeInt(input.BlobCountMinCountText, out int minCount);
                bool maxCountReady = OpenVisionRecipeBlobCountIntentSkill.TryParseNonNegativeInt(input.BlobCountMaxCountText, out int maxCount);
                bool minAreaReady = OpenVisionRecipeBlobCountIntentSkill.TryParsePositiveInt(input.BlobCountMinAreaText, out int minArea);
                bool maxAreaReady = OpenVisionRecipeBlobCountIntentSkill.TryParsePositiveInt(input.BlobCountMaxAreaText, out int maxArea);

                if (!roiReady) missing.Add("ROI");
                if (!thresholdReady) missing.Add("Threshold 0..255");
                if (!minCountReady) missing.Add(OpenVisionLanguageService.T("Recipe.GuidedSetupReadiness.Evaluate.MinCount"));
                if (!maxCountReady) missing.Add(OpenVisionLanguageService.T("Recipe.GuidedSetupReadiness.Evaluate.MaxCount"));
                if (!minAreaReady) missing.Add(OpenVisionLanguageService.T("PropertyGrid.Property.MIN_AREA.DisplayName"));
                if (!maxAreaReady) missing.Add(OpenVisionLanguageService.T("PropertyGrid.Property.MAX_AREA.DisplayName"));
                if (minCountReady && maxCountReady && minCount > maxCount) missing.Add(OpenVisionLanguageService.T("Recipe.GuidedSetupReadiness.Evaluate.MinCountMaxCount"));
                if (minAreaReady && maxAreaReady && minArea > maxArea) missing.Add(OpenVisionLanguageService.T("Recipe.GuidedSetupReadiness.Evaluate.MinAreaMaxArea"));

                if (missing.Count > 0)
                {
                    return Status(false, (OpenVisionLanguageService.T("Recipe.GuidedSetupReadiness.Evaluate.MISSING") + " ") + string.Join(", ", missing));
                }

                return Status(
                    true,
                    OpenVisionLanguageService.T("Recipe.GuidedSetupReadiness.Evaluate.READYROIThresholdResultCountArea"));
            }

            if (OpenVisionRecipeLlmIntent.IsContourTemplate(template))
            {
                List<string> missing = new List<string>();
                bool roiReady = OpenVisionRecipeContourCountIntentSkill.TryParseRoi(
                    input.ContourCountRoiText,
                    out _,
                    out _,
                    out _,
                    out _,
                    out _);
                bool thresholdReady = OpenVisionRecipeContourCountIntentSkill.TryParseByte(input.ContourCountThresholdText, out _);
                bool minCountReady = OpenVisionRecipeContourCountIntentSkill.TryParseNonNegativeInt(input.ContourCountMinCountText, out int minCount);
                bool maxCountReady = OpenVisionRecipeContourCountIntentSkill.TryParseNonNegativeInt(input.ContourCountMaxCountText, out int maxCount);
                bool minAreaReady = OpenVisionRecipeContourCountIntentSkill.TryParsePositiveInt(input.ContourCountMinAreaText, out int minArea);
                bool maxAreaReady = OpenVisionRecipeContourCountIntentSkill.TryParsePositiveInt(input.ContourCountMaxAreaText, out int maxArea);

                if (!roiReady) missing.Add("ROI");
                if (!thresholdReady) missing.Add("Threshold 0..255");
                if (!minCountReady) missing.Add(OpenVisionLanguageService.T("Recipe.GuidedSetupReadiness.Evaluate.MinCount"));
                if (!maxCountReady) missing.Add(OpenVisionLanguageService.T("Recipe.GuidedSetupReadiness.Evaluate.MaxCount"));
                if (!minAreaReady) missing.Add(OpenVisionLanguageService.T("PropertyGrid.Property.MIN_AREA.DisplayName"));
                if (!maxAreaReady) missing.Add(OpenVisionLanguageService.T("PropertyGrid.Property.MAX_AREA.DisplayName"));
                if (minCountReady && maxCountReady && minCount > maxCount) missing.Add(OpenVisionLanguageService.T("Recipe.GuidedSetupReadiness.Evaluate.MinCountMaxCount"));
                if (minAreaReady && maxAreaReady && minArea > maxArea) missing.Add(OpenVisionLanguageService.T("Recipe.GuidedSetupReadiness.Evaluate.MinAreaMaxArea"));

                if (missing.Count > 0)
                {
                    return Status(false, (OpenVisionLanguageService.T("Recipe.GuidedSetupReadiness.Evaluate.MISSING") + " ") + string.Join(", ", missing));
                }

                return Status(
                    true,
                    OpenVisionLanguageService.T("Recipe.GuidedSetupReadiness.Evaluate.READYROIThresholdResultCountAreaMax"));
            }

            if (OpenVisionRecipeLlmIntent.IsEdgeBasedTemplate(template))
            {
                List<string> missing = new List<string>();
                string templatePath = (input.ReferenceImagePath ?? string.Empty).Trim();
                bool templateReady = !string.IsNullOrWhiteSpace(templatePath) && File.Exists(templatePath);
                bool scoreReady = OpenVisionRecipeEdgeBasedMatchingIntentSkill.TryParseScore(input.EdgeBasedScoreMinText, out _);
                bool countReady = OpenVisionRecipeEdgeBasedMatchingIntentSkill.TryParsePositiveInt(input.EdgeBasedSearchCountText, out _);
                bool cannyLowReady = OpenVisionRecipeEdgeBasedMatchingIntentSkill.TryParseByte(input.EdgeBasedCannyLowText, out int cannyLow);
                bool cannyHighReady = OpenVisionRecipeEdgeBasedMatchingIntentSkill.TryParseByte(input.EdgeBasedCannyHighText, out int cannyHigh);
                bool acceptanceReady = OpenVisionRecipeEdgeBasedMatchingIntentSkill.TryParseAcceptanceScoreMinimum(input.EdgeBasedAcceptanceScoreMinText, out _);

                if (!templateReady) missing.Add(OpenVisionLanguageService.T("Recipe.GuidedSetupReadiness.Evaluate.ExistingEdgeTemplatePath"));
                if (!scoreReady) missing.Add("Min score 0..1");
                if (!countReady) missing.Add(OpenVisionLanguageService.T("Recipe.GuidedSetupReadiness.Evaluate.SearchCount"));
                if (!cannyLowReady) missing.Add("Canny low 0..255");
                if (!cannyHighReady) missing.Add("Canny high 0..255");
                if (cannyLowReady && cannyHighReady && cannyLow > cannyHigh) missing.Add("Canny low <= Canny high");
                if (!acceptanceReady) missing.Add("ScoreMax min > 0..100");

                if (missing.Count > 0)
                {
                    return Status(false, (OpenVisionLanguageService.T("Recipe.GuidedSetupReadiness.Evaluate.MISSING") + " ") + string.Join(", ", missing));
                }

                return Status(
                    true,
                    OpenVisionLanguageService.T("Recipe.GuidedSetupReadiness.Evaluate.READYEdgeTemplateFullImage"));
            }

            if (OpenVisionRecipeLlmIntent.IsFeatureMatchingTemplate(template))
            {
                List<string> missing = new List<string>();
                string templatePath = (input.ReferenceImagePath ?? string.Empty).Trim();
                bool templateReady = !string.IsNullOrWhiteSpace(templatePath) && File.Exists(templatePath);
                bool scoreReady = OpenVisionRecipeFeatureMatchingIntentSkill.TryParseScore(input.FeatureMatchingScoreMinText, out _);
                bool ransacReady = OpenVisionRecipeFeatureMatchingIntentSkill.TryParsePositiveDouble(input.FeatureMatchingRansacReprojThresholdText, out _);
                bool acceptanceReady = OpenVisionRecipeFeatureMatchingIntentSkill.TryParseAcceptanceScoreMinimum(input.FeatureMatchingAcceptanceScoreMinText, out _);

                if (!templateReady) missing.Add(OpenVisionLanguageService.T("Recipe.GuidedSetupReadiness.Evaluate.ExistingFeatureTemplatePath"));
                if (!scoreReady) missing.Add("Ratio min 0..1");
                if (!ransacReady) missing.Add("RANSAC px > 0");
                if (!acceptanceReady) missing.Add("ScoreMax min > 0..100");

                if (missing.Count > 0)
                {
                    return Status(false, (OpenVisionLanguageService.T("Recipe.GuidedSetupReadiness.Evaluate.MISSING") + " ") + string.Join(", ", missing));
                }

                return Status(
                    true,
                    OpenVisionLanguageService.T("Recipe.GuidedSetupReadiness.Evaluate.READYFeatureTemplateFullImage"));
            }

            if (OpenVisionRecipeLlmIntent.IsMatchingTemplate(template))
            {
                List<string> missing = new List<string>();
                string templatePath = (input.ReferenceImagePath ?? string.Empty).Trim();
                bool templateReady = !string.IsNullOrWhiteSpace(templatePath) && File.Exists(templatePath);
                bool roiReady = OpenVisionRecipeMatchingIntentSkill.TryParseRoi(
                    input.MatchingSearchRoiText,
                    out _,
                    out _,
                    out _,
                    out _,
                    out _);
                bool scoreReady = OpenVisionRecipeMatchingIntentSkill.TryParseScore(input.MatchingScoreMinText, out _);
                bool countReady = OpenVisionRecipeMatchingIntentSkill.TryParsePositiveInt(input.MatchingExpectedCountText, out _);

                if (!templateReady) missing.Add(OpenVisionLanguageService.T("Recipe.GuidedSetupReadiness.Evaluate.ExistingTemplatePath"));
                if (!roiReady) missing.Add("Search ROI x,y,w,h");
                if (!scoreReady) missing.Add("SCORE_MIN 0..1");
                if (!countReady) missing.Add(OpenVisionLanguageService.T("Recipe.GuidedSetupReadiness.Evaluate.ExpectedCount"));

                if (missing.Count > 0)
                {
                    return Status(false, (OpenVisionLanguageService.T("Recipe.GuidedSetupReadiness.Evaluate.MISSING") + " ") + string.Join(", ", missing));
                }

                return Status(
                    true,
                    OpenVisionLanguageService.T("Recipe.GuidedSetupReadiness.Evaluate.READYTemplateSearchROISCORE"));
            }

            if (OpenVisionRecipeLlmIntent.IsMeanTemplate(template))
            {
                List<string> missing = new List<string>();
                bool roiReady = OpenVisionRecipeMeanIntentSkill.TryParseOptionalRoi(
                    input.MeanRoiText,
                    out bool useRoi,
                    out _,
                    out _,
                    out _,
                    out _,
                    out _);
                bool typeReady = OpenVisionRecipeMeanIntentSkill.TryParseMeanType(input.MeanTypeText, out MeanType meanType);
                bool minimumReady = OpenVisionRecipeMeanIntentSkill.TryParseByte(input.MeanMinimumText, out int minimum);
                bool maximumReady = OpenVisionRecipeMeanIntentSkill.TryParseByte(input.MeanMaximumText, out int maximum);

                if (!roiReady) missing.Add(OpenVisionLanguageService.T("Recipe.GuidedSetupReadiness.Evaluate.ROIXYWH"));
                if (!typeReady) missing.Add(OpenVisionLanguageService.T("Recipe.GuidedSetupReadiness.Evaluate.MeanType"));
                if (!minimumReady) missing.Add(OpenVisionLanguageService.T("Recipe.GuidedSetupReadiness.Evaluate.MinGV"));
                if (!maximumReady) missing.Add(OpenVisionLanguageService.T("Recipe.GuidedSetupReadiness.Evaluate.MaxGV"));
                if (minimumReady && maximumReady && minimum > maximum) missing.Add(OpenVisionLanguageService.T("Recipe.GuidedSetupReadiness.Evaluate.MinGVMaxGV"));

                if (missing.Count > 0)
                {
                    return Status(false, (OpenVisionLanguageService.T("Recipe.GuidedSetupReadiness.Evaluate.MISSING") + " ") + string.Join(", ", missing));
                }

                return Status(
                    true,
                    (OpenVisionLanguageService.T("Recipe.GuidedSetupReadiness.Evaluate.READY") + " ")
                        + (useRoi ? "ROI" : OpenVisionLanguageService.T("PipelineReview.FixtureDesigner.FullImage"))
                        + " + "
                        + meanType
                        + " + MeanValueAvg "
                        + minimum.ToString(CultureInfo.InvariantCulture)
                        + ".."
                        + maximum.ToString(CultureInfo.InvariantCulture)
                        + OpenVisionLanguageService.T("Recipe.GuidedSetupReadiness.Evaluate.Gate"));
            }

            if (OpenVisionRecipeLlmIntent.IsReferenceDifferenceTemplate(template))
            {
                List<string> missing = new List<string>();
                bool referencesReady = OpenVisionRecipeReferenceDifferenceIntentSkill.TryCollectReferencePaths(
                    input.ReferenceImagePath,
                    input.ReferenceDifferencePath2,
                    input.ReferenceDifferencePath3,
                    input.ReferenceDifferencePath4,
                    out IReadOnlyList<string> referencePaths);
                bool thresholdReady = OpenVisionRecipeReferenceDifferenceIntentSkill.TryParseThreshold(
                    input.ReferenceDifferenceThresholdText,
                    out _);
                bool minimumAreaReady = OpenVisionRecipeReferenceDifferenceIntentSkill.TryParsePositiveArea(
                    input.ReferenceDifferenceMinimumAreaText,
                    out int minimumArea);
                bool maximumAreaReady = OpenVisionRecipeReferenceDifferenceIntentSkill.TryParsePositiveArea(
                    input.ReferenceDifferenceMaximumAreaText,
                    out int maximumArea);

                if (!referencesReady) missing.Add(OpenVisionLanguageService.T("Recipe.GuidedSetupReadiness.Evaluate.ExistingGoodReferences"));
                if (!thresholdReady) missing.Add(OpenVisionLanguageService.T("Recipe.GuidedSetupReadiness.Evaluate.DifferenceThreshold"));
                if (!minimumAreaReady) missing.Add(OpenVisionLanguageService.T("Recipe.GuidedSetupReadiness.Evaluate.MinDefectArea"));
                if (!maximumAreaReady) missing.Add(OpenVisionLanguageService.T("Recipe.GuidedSetupReadiness.Evaluate.MaxDefectArea"));
                if (minimumAreaReady && maximumAreaReady && minimumArea > maximumArea) missing.Add(OpenVisionLanguageService.T("Recipe.GuidedSetupReadiness.Evaluate.MinAreaMaxArea"));

                if (missing.Count > 0)
                {
                    return Status(false, (OpenVisionLanguageService.T("Recipe.GuidedSetupReadiness.Evaluate.MISSING") + " ") + string.Join(", ", missing));
                }

                return Status(
                    true,
                    (OpenVisionLanguageService.T("Recipe.GuidedSetupReadiness.Evaluate.READY2") + " ")
                        + referencePaths.Count.ToString(CultureInfo.InvariantCulture)
                        + OpenVisionLanguageService.T("Recipe.GuidedSetupReadiness.Evaluate.GoodReferencesRegistrationDifferenceRegions"));
            }

            if (OpenVisionRecipeLlmIntent.IsEdgeBasedTemplate(template) || !OpenVisionRecipeLlmIntent.IsMeanTemplate(template))
            {
                if (string.IsNullOrWhiteSpace(input.ReferenceImagePath) || !File.Exists(input.ReferenceImagePath))
                {
                    return Status(false, OpenVisionLanguageService.T("Recipe.GuidedSetupReadiness.Evaluate.MISSINGReferenceTemplateImage"));
                }

                return Status(true, OpenVisionLanguageService.T("Recipe.GuidedSetupReadiness.Evaluate.READYReferenceTemplateImage"));
            }

            return Status(
                true,
                OpenVisionLanguageService.T("Recipe.GuidedSetupReadiness.Evaluate.READYBuiltInDefaultsReview"));
        }

        private static OpenVisionRecipeGuidedSetupReadinessStatus EvaluatePinArrayGap(
            OpenVisionRecipeGuidedSetupReadinessInput input)
        {
            string polarity = (input.PinArrayGapPolarityText ?? string.Empty).Trim();
            if (polarity.Length > 0
                && !string.Equals(
                    polarity,
                    OpenVisionRecipePinArrayGapIntentSkill.SupportedPinPolarity,
                    StringComparison.OrdinalIgnoreCase))
            {
                return Status(
                    false,
                    "WAIT - unsupported: "
                        + OpenVisionLanguageService.T("Recipe.GuidedSetupReadiness.EvaluatePinArrayGap.V1DetectsDarkPinsOnly"));
            }

            string measurementDefinition = (input.PinArrayGapMeasurementText ?? string.Empty).Trim();
            if (measurementDefinition.Length > 0
                && !string.Equals(
                    measurementDefinition,
                    OpenVisionRecipePinArrayGapIntentSkill.SupportedMeasurementDefinition,
                    StringComparison.OrdinalIgnoreCase))
            {
                return Status(
                    false,
                    "WAIT - unsupported: "
                        + OpenVisionLanguageService.T("Recipe.GuidedSetupReadiness.EvaluatePinArrayGap.V1MeasuresAdjacentEdgeTo"));
            }

            List<string> missing = new List<string>();
            string sourceImagePath = (input.PinArrayGapSourceImagePath ?? string.Empty).Trim();
            bool sourceReady = sourceImagePath.Length > 0 && File.Exists(sourceImagePath);
            bool roiReady = OpenVisionRecipePinArrayGapIntentSkill.TryParseRowRois(
                input.PinArrayGapRoiText,
                out IReadOnlyList<OpenVisionRecipePinGapIntentSkill.RoiSample> rowRois,
                out _);
            bool thresholdReady = TryParseInvariantInt(input.PinArrayGapDarkThresholdText, out int darkThreshold)
                && darkThreshold >= 0
                && darkThreshold <= 255;
            bool coverageReady = TryParseInvariantDouble(input.PinArrayGapMinDarkCoverageRatioText, out double minimumCoverage)
                && IsFinite(minimumCoverage)
                && minimumCoverage > 0D
                && minimumCoverage <= 1D;
            bool minimumPinWidthReady = TryParseInvariantInt(input.PinArrayGapMinPinWidthText, out int minimumPinWidth)
                && minimumPinWidth > 0;
            bool maximumBreakWidthReady = TryParseInvariantInt(input.PinArrayGapMaxPinBreakWidthText, out int maximumBreakWidth)
                && maximumBreakWidth >= 0;
            bool minimumGapWidthReady = TryParseInvariantInt(input.PinArrayGapMinGapWidthText, out int minimumGapWidth)
                && minimumGapWidth > 0;
            string rangeText = (input.PinArrayGapRangeMaxText ?? string.Empty).Trim();
            bool measurementOnly = rangeText.Length == 0;
            bool rangeReady = measurementOnly
                || (TryParseInvariantDouble(rangeText, out double rangeMaximum)
                    && IsFinite(rangeMaximum)
                    && rangeMaximum > 0D);

            if (!sourceReady) missing.Add(OpenVisionLanguageService.T("Recipe.GuidedSetupReadiness.EvaluatePinArrayGap.ExistingSourceImage"));
            if (!roiReady) missing.Add(OpenVisionLanguageService.T("Recipe.GuidedSetupReadiness.EvaluatePinArrayGap.OneOrMoreSingleRow"));
            if (polarity.Length == 0) missing.Add(OpenVisionLanguageService.T("Recipe.GuidedSetupReadiness.EvaluatePinArrayGap.PinPolarity"));
            if (measurementDefinition.Length == 0) missing.Add(OpenVisionLanguageService.T("Recipe.GuidedSetupReadiness.EvaluatePinArrayGap.MeasurementDefinition"));
            if (!thresholdReady) missing.Add("DarkThreshold 0..255");
            if (!coverageReady) missing.Add("MinDarkCoverageRatio > 0..1");
            if (!minimumPinWidthReady) missing.Add("MinPinWidth > 0");
            if (!maximumBreakWidthReady) missing.Add("MaxPinBreakWidth >= 0");
            if (!minimumGapWidthReady) missing.Add("MinGapWidth > 0");
            if (!rangeReady) missing.Add(OpenVisionLanguageService.T("Recipe.GuidedSetupReadiness.EvaluatePinArrayGap.RangePxBlankOr"));

            if (missing.Count > 0)
            {
                return Status(false, "MISSING: " + string.Join(", ", missing));
            }

            string rowCount = rowRois.Count.ToString(CultureInfo.InvariantCulture);
            if (measurementOnly)
            {
                return Status(
                    true,
                    "MEASURE READY / NOT JUDGED: "
                        + rowCount
                        + OpenVisionLanguageService.T("Recipe.GuidedSetupReadiness.EvaluatePinArrayGap.SingleRowROISPinArrayGap"));
            }

            return Status(
                true,
                "JUDGED XML READY / VALIDATION PENDING: "
                    + rowCount
                    + (OpenVisionLanguageService.T("Recipe.GuidedSetupReadiness.EvaluatePinArrayGap.SingleRowROISPinArrayGap2") + " ")
                    + rangeText
                    + " px");
        }

        private static bool IsPinArrayGapTemplate(string template)
        {
            return string.Equals(
                (template ?? string.Empty).Trim(),
                OpenVisionGuidedSetupCatalog.PinArrayGapTemplate,
                StringComparison.OrdinalIgnoreCase);
        }

        private static bool TryParseInvariantInt(string text, out int value)
        {
            return int.TryParse(
                (text ?? string.Empty).Trim(),
                NumberStyles.Integer,
                CultureInfo.InvariantCulture,
                out value);
        }

        private static bool TryParseInvariantDouble(string text, out double value)
        {
            return double.TryParse(
                (text ?? string.Empty).Trim(),
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out value);
        }

        private static bool IsFinite(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }

        private static OpenVisionRecipeGuidedSetupReadinessStatus Status(bool isReady, string text)
        {
            return new OpenVisionRecipeGuidedSetupReadinessStatus(isReady, text);
        }
    }

    internal sealed class OpenVisionRecipeGuidedSetupReadinessInput
    {
        internal string Template { get; set; }

        internal string ReferenceImagePath { get; set; }

        internal string PinGapRoiText { get; set; }

        internal string DarkBandGapRoiText { get; set; }

        internal string HybridReferencePoseText { get; set; }

        internal string HybridRelativeRoiText { get; set; }

        internal string HybridSearchRoiText { get; set; }

        internal string HybridScoreMinimumText { get; set; }

        internal string HybridScoreMarginText { get; set; }

        internal string HybridAngleMinimumText { get; set; }

        internal string HybridAngleMaximumText { get; set; }

        internal string HybridScaleRatioMinimumText { get; set; }

        internal string HybridScaleRatioMaximumText { get; set; }

        internal string HybridMinimumValidPixelRatioText { get; set; }

        internal bool PinGapPixelOnly { get; set; }

        internal string PinGapDistanceMinText { get; set; }

        internal string PinGapDistanceMaxText { get; set; }

        internal string PinGapRangeMaxText { get; set; }

        internal string PinGapScaleText { get; set; }

        internal string PinArrayGapRoiText { get; set; }

        internal string PinArrayGapSourceImagePath { get; set; }

        internal string PinArrayGapPolarityText { get; set; }

        internal string PinArrayGapMeasurementText { get; set; }

        internal string PinArrayGapRangeMaxText { get; set; }

        internal string PinArrayGapDarkThresholdText { get; set; }

        internal string PinArrayGapMinDarkCoverageRatioText { get; set; }

        internal string PinArrayGapMinPinWidthText { get; set; }

        internal string PinArrayGapMaxPinBreakWidthText { get; set; }

        internal string PinArrayGapMinGapWidthText { get; set; }

        internal string BlobCountRoiText { get; set; }

        internal string BlobCountThresholdText { get; set; }

        internal string BlobCountMinCountText { get; set; }

        internal string BlobCountMaxCountText { get; set; }

        internal string BlobCountMinAreaText { get; set; }

        internal string BlobCountMaxAreaText { get; set; }

        internal string ContourCountRoiText { get; set; }

        internal string ContourCountThresholdText { get; set; }

        internal string ContourCountMinCountText { get; set; }

        internal string ContourCountMaxCountText { get; set; }

        internal string ContourCountMinAreaText { get; set; }

        internal string ContourCountMaxAreaText { get; set; }

        internal string MatchingSearchRoiText { get; set; }

        internal string MatchingScoreMinText { get; set; }

        internal string MatchingExpectedCountText { get; set; }

        internal string FeatureMatchingScoreMinText { get; set; }

        internal string FeatureMatchingRansacReprojThresholdText { get; set; }

        internal string FeatureMatchingAcceptanceScoreMinText { get; set; }

        internal string EdgeBasedScoreMinText { get; set; }

        internal string EdgeBasedSearchCountText { get; set; }

        internal string EdgeBasedCannyLowText { get; set; }

        internal string EdgeBasedCannyHighText { get; set; }

        internal string EdgeBasedAcceptanceScoreMinText { get; set; }

        internal string MeanRoiText { get; set; }

        internal string MeanTypeText { get; set; }

        internal string MeanMinimumText { get; set; }

        internal string MeanMaximumText { get; set; }

        internal string ReferenceDifferencePath2 { get; set; }

        internal string ReferenceDifferencePath3 { get; set; }

        internal string ReferenceDifferencePath4 { get; set; }

        internal string ReferenceDifferenceThresholdText { get; set; }

        internal string ReferenceDifferenceMinimumAreaText { get; set; }

        internal string ReferenceDifferenceMaximumAreaText { get; set; }
    }

    internal sealed class OpenVisionRecipeGuidedSetupReadinessStatus
    {
        internal OpenVisionRecipeGuidedSetupReadinessStatus(bool isReady, string text)
        {
            IsReady = isReady;
            Text = text ?? string.Empty;
        }

        internal bool IsReady { get; }

        internal string Text { get; }
    }
}
