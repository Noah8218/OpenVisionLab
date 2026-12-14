using OpenVisionLab.Contracts;
using System;
using System.Globalization;
using System.Windows.Media;

namespace OpenVisionLab
{
    internal sealed class VisionToolMatchingVerificationGuidePresenter
    {
        private readonly VisionToolVerificationGuideView guideView;

        public VisionToolMatchingVerificationGuidePresenter(VisionToolVerificationGuideView guideView)
        {
            this.guideView = guideView;
        }

        public void ShowTeachingState(
            VisionToolTemplateStatus templateStatus,
            VisionToolMatchingResultReviewCriteria criteria)
        {
            if (guideView == null)
            {
                return;
            }

            VisionToolTemplateStatus resolvedStatus = templateStatus ?? new VisionToolTemplateStatus(string.Empty, false);
            string headerText = CreateHeader(criteria);
            string stateText = resolvedStatus.IsReady
                ? CreateReadyState(criteria)
                : CreateNotReadyState(criteria);
            string criteriaText = CreateCriteriaText(criteria);
            string nextActionText = resolvedStatus.IsReady
                ? CreateReadyNextAction(criteria)
                : CreateNotReadyNextAction(criteria);

            ApplyText(headerText, stateText, criteriaText, FormatNextAction(nextActionText));
            guideView.StateBrush = ResolveBrush(resolvedStatus.IsReady);
        }

        public void ShowResult(
            bool isSuccess,
            VisionToolMatchingResultReviewCriteria criteria,
            string decision,
            string reason,
            string nextAction)
        {
            if (guideView == null)
            {
                return;
            }

            string headerText = CreateHeader(criteria);
            string stateText = string.Format(
                CultureInfo.CurrentCulture,
                OpenVisionLanguageService.T("VisionTool.MatchingGuide.DecisionStateFormat"),
                string.IsNullOrWhiteSpace(decision) ? (isSuccess ? VisionToolVerificationText.PreviewOk : VisionToolVerificationText.PreviewNg) : decision);
            string criteriaText = CreateCriteriaText(criteria);
            string nextActionText = string.IsNullOrWhiteSpace(nextAction)
                ? CreateDefaultNextAction(isSuccess, criteria)
                : nextAction;

            ApplyText(headerText, stateText, criteriaText, FormatNextAction(nextActionText));
            guideView.StateBrush = ResolveBrush(isSuccess);
        }

        private void ApplyText(string headerText, string stateText, string criteriaText, string nextActionText)
        {
            guideView.HeaderText = headerText;
            if (guideView.IsCompactMode)
            {
                guideView.StateText = string.Format(
                    CultureInfo.CurrentCulture,
                    OpenVisionLanguageService.T("VisionTool.MatchingGuide.CompactStateFormat"),
                    headerText,
                    stateText);
                guideView.CriteriaText = criteriaText + " / " + nextActionText;
                guideView.NextActionText = string.Empty;
                return;
            }

            guideView.StateText = stateText;
            guideView.CriteriaText = criteriaText;
            guideView.NextActionText = nextActionText;
        }

        private static string CreateHeader(VisionToolMatchingResultReviewCriteria criteria)
        {
            if (criteria.IsEdgeBasedMatching)
            {
                return OpenVisionLanguageService.T("VisionTool.MatchingGuide.EdgeHeader");
            }

            if (criteria.IsFeatureMatching)
            {
                return OpenVisionLanguageService.T("VisionTool.MatchingGuide.FeatureHeader");
            }

            return OpenVisionLanguageService.T("VisionTool.MatchingGuide.Header");
        }

        private static string CreateReadyState(VisionToolMatchingResultReviewCriteria criteria)
        {
            if (criteria.IsEdgeBasedMatching)
            {
                return OpenVisionLanguageService.T("VisionTool.MatchingGuide.EdgeReadyState");
            }

            if (criteria.IsFeatureMatching)
            {
                return OpenVisionLanguageService.T("VisionTool.MatchingGuide.FeatureReadyState");
            }

            return OpenVisionLanguageService.T("VisionTool.MatchingGuide.ReadyState");
        }

        private static string CreateNotReadyState(VisionToolMatchingResultReviewCriteria criteria)
        {
            if (criteria.IsEdgeBasedMatching)
            {
                return OpenVisionLanguageService.T("VisionTool.MatchingGuide.EdgeNotReadyState");
            }

            if (criteria.IsFeatureMatching)
            {
                return OpenVisionLanguageService.T("VisionTool.MatchingGuide.FeatureNotReadyState");
            }

            return OpenVisionLanguageService.T("VisionTool.MatchingGuide.NotReadyState");
        }

        private static string CreateCriteriaText(VisionToolMatchingResultReviewCriteria criteria)
        {
            string criteriaSummary = criteria.CreateSummary();
            if (string.IsNullOrWhiteSpace(criteriaSummary))
            {
                if (criteria.IsEdgeBasedMatching)
                {
                    return OpenVisionLanguageService.T("VisionTool.MatchingGuide.EdgeCriteriaFallback");
                }

                if (criteria.IsFeatureMatching)
                {
                    return OpenVisionLanguageService.T("VisionTool.MatchingGuide.FeatureCriteriaFallback");
                }

                return OpenVisionLanguageService.T("VisionTool.MatchingGuide.CriteriaFallback");
            }

            return string.Format(
                CultureInfo.CurrentCulture,
                OpenVisionLanguageService.T("VisionTool.MatchingGuide.CriteriaFormat"),
                criteriaSummary);
        }

        private static string CreateReadyNextAction(VisionToolMatchingResultReviewCriteria criteria)
        {
            if (criteria.IsEdgeBasedMatching)
            {
                return OpenVisionLanguageService.T("VisionTool.MatchingGuide.EdgeReadyNext");
            }

            if (criteria.IsFeatureMatching)
            {
                return OpenVisionLanguageService.T("VisionTool.MatchingGuide.FeatureReadyNext");
            }

            return OpenVisionLanguageService.T("VisionTool.MatchingGuide.ReadyNext");
        }

        private static string CreateNotReadyNextAction(VisionToolMatchingResultReviewCriteria criteria)
        {
            return criteria.IsFeatureMatching
                ? OpenVisionLanguageService.T("VisionTool.MatchingGuide.FeatureNotReadyNext")
                : OpenVisionLanguageService.T("VisionTool.MatchingGuide.NotReadyNext");
        }

        private static string FormatNextAction(string nextAction)
        {
            return string.Format(
                CultureInfo.CurrentCulture,
                OpenVisionLanguageService.T("VisionTool.MatchingGuide.NextActionFormat"),
                string.IsNullOrWhiteSpace(nextAction) ? "-" : nextAction);
        }

        private static string CreateDefaultNextAction(
            bool isSuccess,
            VisionToolMatchingResultReviewCriteria criteria)
        {
            if (isSuccess)
            {
                if (criteria.IsEdgeBasedMatching)
                {
                    return OpenVisionLanguageService.T("VisionTool.MatchingGuide.EdgeSuccessNext");
                }

                if (criteria.IsFeatureMatching)
                {
                    return OpenVisionLanguageService.T("VisionTool.MatchingGuide.FeatureSuccessNext");
                }

                return OpenVisionLanguageService.T("VisionTool.MatchingGuide.SuccessNext");
            }

            if (criteria.IsEdgeBasedMatching)
            {
                return OpenVisionLanguageService.T("VisionTool.MatchingGuide.EdgeFailureNext");
            }

            if (criteria.IsFeatureMatching)
            {
                return OpenVisionLanguageService.T("VisionTool.MatchingGuide.FeatureFailureNext");
            }

            return OpenVisionLanguageService.T("VisionTool.MatchingGuide.FailureNext");
        }

        private Brush ResolveBrush(bool isSuccess)
        {
            return VisionToolResultReviewPresenter.ResolveStatusBrush(guideView, isSuccess);
        }

        private static string T(string key, string fallbackText)
        {
            return VisionToolVerificationText.T(key, fallbackText);
        }
    }
}
