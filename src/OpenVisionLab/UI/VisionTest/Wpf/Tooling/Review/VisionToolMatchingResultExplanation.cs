using OpenVisionLab.Vision2D.Result;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace OpenVisionLab
{
    internal readonly struct VisionToolMatchingResultExplanation
    {
        private VisionToolMatchingResultExplanation(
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

        public static VisionToolMatchingResultExplanation Create(
            IReadOnlyCollection<MatchingResult> matches,
            MatchingResult best,
            bool scorePassed,
            bool countPassed,
            VisionToolMatchingResultReviewCriteria criteria)
        {
            int count = matches?.Count ?? 0;
            bool isSuccess = scorePassed && countPassed;
            string decision = isSuccess ? VisionToolVerificationText.PreviewOk : VisionToolVerificationText.PreviewNg;
            string reason = isSuccess
                ? CreateSuccessReason(count, best, criteria)
                : CreateFailureReason(count, best.Score, scorePassed, countPassed, criteria);
            string nextAction = isSuccess
                ? CreateSuccessNextAction(criteria)
                : CreateFailureNextAction(criteria);

            return new VisionToolMatchingResultExplanation(isSuccess, decision, reason, nextAction);
        }

        public static VisionToolMatchingResultExplanation CreateEmpty(VisionToolMatchingResultReviewCriteria criteria)
        {
            string reason = criteria.IsEdgeBasedMatching
                ? OpenVisionLanguageService.T("VisionTool.MatchingReview.EdgeNoCandidateReason")
                : criteria.IsFeatureMatching
                    ? OpenVisionLanguageService.T("VisionTool.MatchingReview.FeatureNoCandidateReason")
                    : OpenVisionLanguageService.T("VisionTool.MatchingReview.NoCandidateReason");

            string detail = criteria.IsEdgeBasedMatching
                ? OpenVisionLanguageService.T("VisionTool.MatchingReview.EdgeNoCandidateCause")
                : criteria.IsFeatureMatching
                    ? OpenVisionLanguageService.T("VisionTool.MatchingReview.FeatureNoCandidateCause")
                    : OpenVisionLanguageService.T("VisionTool.MatchingReview.NoCandidateCause");

            return new VisionToolMatchingResultExplanation(
                false,
                VisionToolVerificationText.PreviewNg,
                CombineReason(reason, detail),
                CreateFailureNextAction(criteria));
        }

        private static string CreateSuccessReason(
            int count,
            MatchingResult best,
            VisionToolMatchingResultReviewCriteria criteria)
        {
            List<string> parts = new List<string>();

            if (criteria.MinimumScore.HasValue)
            {
                string format = criteria.IsEdgeBasedMatching
                    ? OpenVisionLanguageService.T("VisionTool.MatchingReview.EdgeScorePassFormat")
                    : criteria.IsFeatureMatching
                        ? OpenVisionLanguageService.T("VisionTool.MatchingReview.FeatureScorePassFormat")
                        : OpenVisionLanguageService.T("VisionTool.MatchingReview.ScorePassFormat");
                parts.Add(string.Format(CultureInfo.CurrentCulture, format, best.Score, criteria.MinimumScore.Value));
            }
            else
            {
                parts.Add(criteria.IsFeatureMatching
                    ? OpenVisionLanguageService.T("VisionTool.MatchingReview.FeatureSuccessReason")
                    : criteria.IsEdgeBasedMatching
                        ? OpenVisionLanguageService.T("VisionTool.MatchingReview.EdgeSuccessReason")
                        : OpenVisionLanguageService.T("VisionTool.MatchingReview.SuccessReason"));
            }

            if (criteria.RequestedCount.HasValue)
            {
                string countFormat = OpenVisionLanguageService.T("VisionTool.MatchingReview.CountPassFormat");
                parts.Add(string.Format(CultureInfo.CurrentCulture, countFormat, count, criteria.RequestedCount.Value));
            }

            if (criteria.UsesAngleSearch)
            {
                string angleFormat = OpenVisionLanguageService.T("VisionTool.MatchingReview.AngleResultFormat");
                parts.Add(string.Format(CultureInfo.CurrentCulture, angleFormat, best.Angle));
            }

            if (criteria.UsesScaleSearch && best.Scale > 0D)
            {
                string scaleFormat = OpenVisionLanguageService.T("VisionTool.MatchingReview.ScaleResultFormat");
                parts.Add(string.Format(CultureInfo.CurrentCulture, scaleFormat, best.Scale));
            }

            if (criteria.RequestedCount.HasValue && count > 1)
            {
                parts.Add(OpenVisionLanguageService.T("VisionTool.MatchingReview.MultipleCandidateRisk"));
            }

            if (criteria.UsesPyramidProposal)
            {
                parts.Add(OpenVisionLanguageService.T("VisionTool.MatchingReview.PyramidReviewHint"));
            }

            return string.Join(" / ", parts.Where(item => !string.IsNullOrWhiteSpace(item)));
        }

        private static string CreateFailureReason(
            int count,
            double score,
            bool scorePassed,
            bool countPassed,
            VisionToolMatchingResultReviewCriteria criteria)
        {
            if (!scorePassed && criteria.MinimumScore.HasValue)
            {
                string format = criteria.IsEdgeBasedMatching
                    ? OpenVisionLanguageService.T("VisionTool.MatchingReview.EdgeScoreFailReasonFormat")
                    : OpenVisionLanguageService.T("VisionTool.MatchingReview.ScoreFailReasonFormat");
                string detail = criteria.IsEdgeBasedMatching
                    ? OpenVisionLanguageService.T("VisionTool.MatchingReview.EdgeScoreFailCause")
                    : OpenVisionLanguageService.T("VisionTool.MatchingReview.ScoreFailCause");
                return CombineReason(string.Format(CultureInfo.CurrentCulture, format, score, criteria.MinimumScore.Value), detail);
            }

            if (!countPassed && criteria.RequestedCount.HasValue)
            {
                string format = criteria.IsEdgeBasedMatching
                    ? OpenVisionLanguageService.T("VisionTool.MatchingReview.EdgeCountFailReasonFormat")
                    : OpenVisionLanguageService.T("VisionTool.MatchingReview.CountFailReasonFormat");
                string detail = criteria.IsEdgeBasedMatching
                    ? OpenVisionLanguageService.T("VisionTool.MatchingReview.EdgeCountFailCause")
                    : OpenVisionLanguageService.T("VisionTool.MatchingReview.CountFailCause");
                return CombineReason(string.Format(CultureInfo.CurrentCulture, format, count, criteria.RequestedCount.Value), detail);
            }

            return criteria.IsFeatureMatching
                ? OpenVisionLanguageService.T("VisionTool.MatchingReview.FeatureFailureReason")
                : criteria.IsEdgeBasedMatching
                    ? OpenVisionLanguageService.T("VisionTool.MatchingReview.EdgeFailureReason")
                    : OpenVisionLanguageService.T("VisionTool.MatchingReview.FailureReason");
        }

        private static string CreateSuccessNextAction(VisionToolMatchingResultReviewCriteria criteria)
        {
            if (criteria.IsEdgeBasedMatching)
            {
                return OpenVisionLanguageService.T("VisionTool.MatchingReview.EdgeSuccessNext");
            }

            if (criteria.IsFeatureMatching)
            {
                return OpenVisionLanguageService.T("VisionTool.MatchingReview.FeatureSuccessNext");
            }

            return OpenVisionLanguageService.T("VisionTool.MatchingReview.SuccessNext");
        }

        private static string CreateFailureNextAction(VisionToolMatchingResultReviewCriteria criteria)
        {
            if (criteria.IsEdgeBasedMatching)
            {
                return OpenVisionLanguageService.T("VisionTool.MatchingReview.EdgeFailureNext");
            }

            if (criteria.IsFeatureMatching)
            {
                return OpenVisionLanguageService.T("VisionTool.MatchingReview.FeatureFailureNext");
            }

            return OpenVisionLanguageService.T("VisionTool.MatchingReview.FailureNext");
        }

        private static string CombineReason(string reason, string detail)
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
