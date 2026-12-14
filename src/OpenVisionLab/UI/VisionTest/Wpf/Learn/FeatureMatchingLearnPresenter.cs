using System.Globalization;

namespace OpenVisionLab
{
    internal sealed class FeatureMatchingLearnPresenter
    {
        private const int AnimationStepCount = 3;

        public int AnimationStep { get; private set; } = AnimationStepCount;
        public bool IsAnimationComplete => AnimationStep >= AnimationStepCount;
        public OpenVisionLearnMatchingSimulationModel.FeatureEvaluation Evaluation { get; private set; } =
            OpenVisionLearnMatchingSimulationModel.EvaluateFeatures(4);

        public string RequiredText => Evaluation.Required.ToString(CultureInfo.InvariantCulture);
        public string FormulaText => "GoodMatches="
            + Evaluation.GoodCount.ToString(CultureInfo.InvariantCulture)
            + ", Required=" + RequiredText + ", DescriptorScore>=0.65";
        public string MeaningText => Evaluation.Pass
            ? OpenVisionLanguageService.T("Learn.FeatureMatching.Text01")
            : OpenVisionLanguageService.T("Learn.FeatureMatching.Text02");

        public string AnimationStatusText => AnimationStep switch
        {
            0 => OpenVisionLanguageService.T("Learn.FeatureMatching.Text03"),
            1 => OpenVisionLanguageService.T("Learn.FeatureMatching.Text04"),
            2 => string.Format(CultureInfo.InvariantCulture, OpenVisionLanguageService.T("Learn.FeatureMatching.DescriptorStatus"), Evaluation.GoodCount),
            _ => string.Format(CultureInfo.InvariantCulture, OpenVisionLanguageService.T("Learn.FeatureMatching.VerdictStatus"),
                Evaluation.Pass ? "OK" : "NG", Evaluation.GoodCount, Evaluation.Pass ? " >= " : " < ", RequiredText)
        };

        public void Update(double requiredValue)
        {
            Evaluation = OpenVisionLearnMatchingSimulationModel.EvaluateFeatures(requiredValue);
        }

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
