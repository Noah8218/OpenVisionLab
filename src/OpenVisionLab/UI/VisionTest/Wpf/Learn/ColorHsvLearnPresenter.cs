using System;
using System.Globalization;

namespace OpenVisionLab
{
    internal readonly record struct ColorHsvLearnGuide(
        int Hue,
        int Value,
        int HueMin,
        int HueMax,
        int SaturationMinimum,
        int VisibleStep,
        bool HuePass,
        bool SaturationPass,
        bool ValuePass,
        bool MaskPass,
        string HueText,
        string ValueText,
        string FormulaText,
        string MeaningText,
        string Vec3bTypeText,
        string ScalarBoundsText,
        string AnimationStatusText)
    {
        internal const int SampleHue = 45;
        internal const int SampleSaturation = 221;
        internal const int SampleValue = 185;
    }

    /// <summary>
    /// Owns Color/HSV lesson state and text decisions. The Learn Window keeps
    /// only WPF timer and control projection responsibilities.
    /// </summary>
    internal sealed class ColorHsvLearnPresenter
    {
        internal const int AnimationStepCount = 4;
        private int animationStep = AnimationStepCount;

        internal int AnimationStep => animationStep;

        internal bool IsAnimationComplete => animationStep >= AnimationStepCount;

        internal void ResetAnimation() => animationStep = 0;

        internal void CompleteAnimation() => animationStep = AnimationStepCount;

        internal void AdvanceAnimation()
        {
            if (animationStep >= AnimationStepCount)
            {
                animationStep = 0;
            }

            animationStep++;
        }

        internal ColorHsvLearnGuide BuildGuide(double hueValue, double valueValue)
        {
            int hue = Clamp((int)Math.Round(hueValue), 0, 179);
            int value = Clamp((int)Math.Round(valueValue), 40, 255);
            int hueMin = Math.Max(0, hue - 10);
            int hueMax = Math.Min(179, hue + 10);
            const int saturationMinimum = 60;
            int visibleStep = Clamp(animationStep, 0, AnimationStepCount);
            bool huePass = ColorHsvLearnGuide.SampleHue >= hueMin && ColorHsvLearnGuide.SampleHue <= hueMax;
            bool saturationPass = ColorHsvLearnGuide.SampleSaturation >= saturationMinimum;
            bool valuePass = ColorHsvLearnGuide.SampleValue >= value;
            bool maskPass = huePass && saturationPass && valuePass;

            string hueText = hue.ToString(CultureInfo.InvariantCulture) + " / 179";
            string valueText = value.ToString(CultureInfo.InvariantCulture) + " / 255";
            string formulaText = "HSV mask: H="
                + hueMin.ToString(CultureInfo.InvariantCulture)
                + ".."
                + hueMax.ToString(CultureInfo.InvariantCulture)
                + ", S>="
                + saturationMinimum.ToString(CultureInfo.InvariantCulture)
                + ", V>="
                + value.ToString(CultureInfo.InvariantCulture)
                + OpenVisionLanguageService.T("Learn.ColorHsvLearnPresenter.Text01");
            string meaningText = value < 110
                ? OpenVisionLanguageService.T("Learn.ColorHsvLearnPresenter.Text02")
                : OpenVisionLanguageService.T("Learn.ColorHsvLearnPresenter.Text03");
            string vec3bTypeText = OpenVisionLanguageService.T("Learn.ColorHsvLearnPresenter.Text04");
            string scalarBoundsText = "lower = Scalar("
                + hueMin.ToString(CultureInfo.InvariantCulture)
                + ",60,"
                + value.ToString(CultureInfo.InvariantCulture)
                + ") | upper = Scalar("
                + hueMax.ToString(CultureInfo.InvariantCulture)
                + OpenVisionLanguageService.T("Learn.ColorHsvLearnPresenter.Text05");
            string animationStatusText = visibleStep switch
            {
                0 => OpenVisionLanguageService.T("Learn.ColorHsvLearnPresenter.Text06"),
                1 => OpenVisionLanguageService.T("Learn.ColorHsvLearnPresenter.Text07"),
                2 => OpenVisionLanguageService.T("Learn.ColorHsvLearnPresenter.Text08"),
                3 => OpenVisionLanguageService.T("Learn.ColorHsvLearnPresenter.Text09") + " "
                    + (huePass ? "OK" : "NG")
                    + ", S "
                    + (saturationPass ? "OK" : "NG")
                    + ", V "
                    + (valuePass ? "OK" : "NG")
                    + " -> "
                    + (maskPass ? "IN RANGE" : "OUT OF RANGE"),
                _ => "4 / 4 - Mask="
                    + (maskPass ? "255" : "0")
                    + OpenVisionLanguageService.T("Learn.ColorHsvLearnPresenter.Text10")
            };

            return new ColorHsvLearnGuide(
                hue,
                value,
                hueMin,
                hueMax,
                saturationMinimum,
                visibleStep,
                huePass,
                saturationPass,
                valuePass,
                maskPass,
                hueText,
                valueText,
                formulaText,
                meaningText,
                vec3bTypeText,
                scalarBoundsText,
                animationStatusText);
        }

        private static int Clamp(int value, int minimum, int maximum) => Math.Max(minimum, Math.Min(maximum, value));
    }
}
