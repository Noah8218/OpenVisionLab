using System.Globalization;

namespace OpenVisionLab
{
    internal sealed class MatchingLearnPresenter
    {
        private const int AnimationStepCount = 3;

        public double Threshold { get; private set; } = 0.85;
        public bool IsEdgeBasedMatching { get; private set; }
        public int AnimationStep { get; private set; } = AnimationStepCount;
        public bool IsAnimationComplete => AnimationStep >= AnimationStepCount;
        public OpenVisionLearnMatchingSimulationModel.TemplateEvaluation Evaluation { get; private set; } =
            OpenVisionLearnMatchingSimulationModel.EvaluateTemplate(0.85);

        public string ThresholdText => Threshold.ToString("0.00", CultureInfo.InvariantCulture);
        public string TemplateMark => IsEdgeBasedMatching ? "E" : "T";
        public string SearchMark => IsEdgeBasedMatching ? "E" : "1";

        public string ConceptTitle => IsEdgeBasedMatching
            ? OpenVisionLanguageService.T("Learn.MatchingLearnPresenter.Text01")
            : OpenVisionLanguageService.T("Learn.MatchingLearnPresenter.Text02");

        public string ConceptDescription => IsEdgeBasedMatching
            ? OpenVisionLanguageService.T("Learn.MatchingLearnPresenter.Text03")
            : OpenVisionLanguageService.T("Learn.MatchingLearnPresenter.Text04");

        public string ThresholdDescription => IsEdgeBasedMatching
            ? OpenVisionLanguageService.T("Learn.MatchingLearnPresenter.Text05")
            : OpenVisionLanguageService.T("Learn.MatchingLearnPresenter.Text06");

        public string SearchTitle => IsEdgeBasedMatching ? OpenVisionLanguageService.T("Learn.MatchingLearnPresenter.Text07") : OpenVisionLanguageService.T("Learn.MatchingLearnPresenter.Text08");
        public string SearchSubtitle => IsEdgeBasedMatching
            ? OpenVisionLanguageService.T("Learn.MatchingLearnPresenter.Text09")
            : OpenVisionLanguageService.T("Learn.MatchingLearnPresenter.Text10");
        public string ScoreTitle => IsEdgeBasedMatching ? OpenVisionLanguageService.T("Learn.MatchingLearnPresenter.Text11") : OpenVisionLanguageService.T("Learn.MatchingLearnPresenter.Text12");
        public string PlayToolTip => IsEdgeBasedMatching
            ? OpenVisionLanguageService.T("Learn.MatchingLearnPresenter.Text13")
            : OpenVisionLanguageService.T("Learn.MatchingLearnPresenter.Text14");

        public string FormulaText => (IsEdgeBasedMatching ? "EdgeScoreMax=" : "BestScore=")
            + Evaluation.BestScore.ToString("0.00", CultureInfo.InvariantCulture)
            + ", Threshold=" + ThresholdText + ", Result=" + (Evaluation.Pass ? "OK" : "NG");

        public string MeaningText => IsEdgeBasedMatching
            ? Evaluation.Pass
                ? OpenVisionLanguageService.T("Learn.MatchingLearnPresenter.Text15")
                : OpenVisionLanguageService.T("Learn.MatchingLearnPresenter.Text16")
            : Evaluation.Pass
                ? OpenVisionLanguageService.T("Learn.MatchingLearnPresenter.Text17")
                : OpenVisionLanguageService.T("Learn.MatchingLearnPresenter.Text18");

        public string AnimationStatusText => AnimationStep switch
        {
            0 => IsEdgeBasedMatching
                ? OpenVisionLanguageService.T("Learn.MatchingLearnPresenter.Text19")
                : OpenVisionLanguageService.T("Learn.MatchingLearnPresenter.Text20"),
            1 => IsEdgeBasedMatching
                ? OpenVisionLanguageService.T("Learn.MatchingLearnPresenter.Text21")
                : OpenVisionLanguageService.T("Learn.MatchingLearnPresenter.Text22"),
            2 => (IsEdgeBasedMatching ? "2 / 3 - EdgeScoreMax: " : "2 / 3 - BestScore: ")
                + Evaluation.BestScore.ToString("0.00", CultureInfo.InvariantCulture),
            _ => (IsEdgeBasedMatching ? OpenVisionLanguageService.T("Learn.MatchingLearnPresenter.Text23") + " " : OpenVisionLanguageService.T("Learn.MatchingLearnPresenter.Text24") + " ")
                + (Evaluation.Pass ? "OK" : "NG") + ", "
                + (IsEdgeBasedMatching ? "EdgeScoreMax " : "BestScore ")
                + Evaluation.BestScore.ToString("0.00", CultureInfo.InvariantCulture)
                + (Evaluation.Pass ? " >= " : " < ") + ThresholdText
        };

        public void Update(double threshold, bool isEdgeBasedMatching)
        {
            Threshold = threshold;
            IsEdgeBasedMatching = isEdgeBasedMatching;
            Evaluation = OpenVisionLearnMatchingSimulationModel.EvaluateTemplate(threshold);
        }

        public bool IsCandidateAccepted(int index) => Evaluation.Scores[index] >= Threshold;

        public void ResetAnimation() => AnimationStep = 0;

        public void ShowResult() => AnimationStep = AnimationStepCount;

        public void AdvanceAnimation()
        {
            if (IsAnimationComplete)
            {
                AnimationStep = 0;
            }

            AnimationStep++;
        }
    }
}
