using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace OpenVisionLab
{
    /// <summary>Owns the fixed acceptance lesson and its stage results, independently of controls and timers.</summary>
    internal sealed class MetricsAcceptanceLearnPresenter
    {
        internal const int AnimationStepCount = 3;
        private const double AverageMin = 0.45D;
        private const double AverageMax = 0.60D;
        private const double RangeMax = 0.10D;
        private const double ValueMax = 0.65D;

        internal IReadOnlyList<double> Samples { get; } = new[] { 0.50D, 0.51D, 0.49D, 0.82D, 0.50D };
        internal int AnimationStep { get; private set; } = AnimationStepCount;
        internal bool IsAnimationComplete => AnimationStep >= AnimationStepCount;
        internal bool ShowsSampleDecision => AnimationStep == AnimationStepCount;
        internal double Average => Samples.Average();
        internal double Range => Samples.Max() - Samples.Min();
        internal double Maximum => Samples.Max();
        private bool AverageOk => Average >= AverageMin && Average <= AverageMax;
        private bool OutlierGateOk => Range <= RangeMax && Maximum <= ValueMax;

        internal string FormulaText => AnimationStep switch
        {
            0 => "Avg 0.45..0.60 | Range <= 0.10 | Max <= 0.65",
            1 => OpenVisionLanguageService.T("Learn.MetricsAcceptanceLearnPresenter.Text01"),
            2 => "DistanceMmAvg=" + Average.ToString("0.00", CultureInfo.InvariantCulture) + " -> " + (AverageOk ? "OK" : "NG"),
            _ => "Range=" + Range.ToString("0.00", CultureInfo.InvariantCulture)
                + " / Max=" + Maximum.ToString("0.00", CultureInfo.InvariantCulture)
                + " -> " + (OutlierGateOk ? "OK" : "NG")
        };

        internal string AnimationStatusText => AnimationStep switch
        {
            0 => OpenVisionLanguageService.T("Learn.MetricsAcceptanceLearnPresenter.Text02"),
            1 => OpenVisionLanguageService.T("Learn.MetricsAcceptanceLearnPresenter.Text03"),
            2 => OpenVisionLanguageService.T("Learn.MetricsAcceptanceLearnPresenter.Text04") + " " + (AverageOk ? "OK" : "NG") + OpenVisionLanguageService.T("Learn.MetricsAcceptanceLearnPresenter.Text05"),
            _ => OpenVisionLanguageService.T("Learn.MetricsAcceptanceLearnPresenter.Text06") + " " + (OutlierGateOk ? "OK" : "NG")
                + OpenVisionLanguageService.T("Learn.MetricsAcceptanceLearnPresenter.Text07")
        };

        internal string GetSampleText(int index)
        {
            return AnimationStep == 0 ? "-" : Samples[index].ToString("0.00", CultureInfo.InvariantCulture);
        }

        internal bool IsOutlier(int index)
        {
            return Samples[index] > ValueMax;
        }

        internal void ResetAnimation()
        {
            AnimationStep = 0;
        }

        internal void AdvanceAnimation()
        {
            AnimationStep = IsAnimationComplete ? 1 : AnimationStep + 1;
        }
    }
}
