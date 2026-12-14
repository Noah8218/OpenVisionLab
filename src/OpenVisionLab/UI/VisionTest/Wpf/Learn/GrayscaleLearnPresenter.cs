using System;
using System.Collections.Generic;
using System.Globalization;

namespace OpenVisionLab
{
    internal enum GrayscaleLearnCellRole { Default, Neutral, Candidate, Pass, Warning, Gray }

    internal readonly record struct GrayscaleLearnCell(string Text, int Gray, GrayscaleLearnCellRole BackgroundRole, GrayscaleLearnCellRole BorderRole);

    /// <summary>Owns grayscale lesson state and presentation; the existing simulation model owns all pixel calculations.</summary>
    internal sealed class GrayscaleLearnPresenter
    {
        internal const int BrightnessAnimationStepCount = 3;
        internal const int ArithmeticAnimationStepCount = 3;
        internal const int FilterAnimationStepCount = 3;
        private OpenVisionLearnBasicGrayscaleSimulationModel.ThresholdEvaluation thresholdEvaluation = OpenVisionLearnBasicGrayscaleSimulationModel.EvaluateThreshold(127, false, 255);
        private OpenVisionLearnBasicGrayscaleSimulationModel.BrightnessEvaluation brightnessEvaluation = OpenVisionLearnBasicGrayscaleSimulationModel.EvaluateBrightness(35);
        private OpenVisionLearnBasicGrayscaleSimulationModel.ArithmeticEvaluation arithmeticEvaluation = OpenVisionLearnBasicGrayscaleSimulationModel.EvaluateArithmetic("AbsDiff");
        private OpenVisionLearnBasicGrayscaleSimulationModel.FilterEvaluation filterEvaluation = OpenVisionLearnBasicGrayscaleSimulationModel.EvaluateFilter("Mean blur");
        private bool thresholdInverted;
        private bool thresholdAnimationForward = true;
        private string arithmeticMode = "AbsDiff";
        private string filterMode = "Mean blur";

        internal IReadOnlyList<int> ThresholdSamples => OpenVisionLearnBasicGrayscaleSimulationModel.ThresholdSamples;
        internal IReadOnlyList<int> BrightnessSamples => OpenVisionLearnBasicGrayscaleSimulationModel.BrightnessSamples;
        internal IReadOnlyList<int> ArithmeticInputA => OpenVisionLearnBasicGrayscaleSimulationModel.ArithmeticInputA;
        internal IReadOnlyList<int> ArithmeticInputB => OpenVisionLearnBasicGrayscaleSimulationModel.ArithmeticInputB;
        internal IReadOnlyList<int> FilterSamples => OpenVisionLearnBasicGrayscaleSimulationModel.FilterSamples;
        internal IReadOnlyList<int> BrightnessHistogramBins => brightnessEvaluation.HistogramBins;
        internal int MaximumValue { get; private set; } = 255;
        internal int BrightnessAnimationStep { get; private set; } = BrightnessAnimationStepCount;
        internal int ArithmeticAnimationStep { get; private set; } = ArithmeticAnimationStepCount;
        internal int FilterAnimationStep { get; private set; } = FilterAnimationStepCount;
        internal bool IsBrightnessAnimationComplete => BrightnessAnimationStep >= BrightnessAnimationStepCount;
        internal bool IsArithmeticAnimationComplete => ArithmeticAnimationStep >= ArithmeticAnimationStepCount;
        internal bool IsFilterAnimationComplete => FilterAnimationStep >= FilterAnimationStepCount;
        internal bool ShowBrightnessHistogram => BrightnessAnimationStep >= 3;
        internal GrayscaleLearnCellRole BrightnessInputBorderRole => BrightnessAnimationStep == 1 ? GrayscaleLearnCellRole.Candidate : GrayscaleLearnCellRole.Default;
        internal GrayscaleLearnCellRole ArithmeticInputBorderRole => ArithmeticAnimationStep == 1 || ArithmeticAnimationStep == 2 ? GrayscaleLearnCellRole.Candidate : GrayscaleLearnCellRole.Default;

        internal string MaximumValueText => "MaxValue = " + MaximumValue.ToString(CultureInfo.InvariantCulture);
        internal string ThresholdValueText => "Threshold = " + thresholdEvaluation.Threshold.ToString(CultureInfo.InvariantCulture);
        internal string ThresholdFormulaText => thresholdInverted
            ? "BinaryInv: GV >= threshold -> 0, GV < threshold -> MaxValue"
            : "Binary: GV >= threshold -> MaxValue, GV < threshold -> 0";
        internal string BrightnessOffsetText => "Offset = " + FormatSigned(brightnessEvaluation.Offset) + " GV";
        internal string BrightnessFormulaText => "Result GV = clamp(Source GV " + FormatSigned(brightnessEvaluation.Offset) + ", 0, 255)";

        internal string BrightnessAnimationStatusText
        {
            get
            {
                string direction = brightnessEvaluation.ResultAverage > brightnessEvaluation.SourceAverage ? OpenVisionLanguageService.T("Learn.GrayscaleLearnPresenter.Text01")
                    : brightnessEvaluation.ResultAverage < brightnessEvaluation.SourceAverage ? OpenVisionLanguageService.T("Learn.GrayscaleLearnPresenter.Text02") : OpenVisionLanguageService.T("Learn.GrayscaleLearnPresenter.Text03");
                return BrightnessAnimationStep switch
                {
                    0 => OpenVisionLanguageService.T("Learn.GrayscaleLearnPresenter.Text04"),
                    1 => OpenVisionLanguageService.T("Learn.GrayscaleLearnPresenter.Text05"),
                    2 => "2 / 3 - Brightness: GV " + FormatSigned(brightnessEvaluation.Offset) + OpenVisionLanguageService.T("Learn.GrayscaleLearnPresenter.Text06"),
                    _ => OpenVisionLanguageService.T("Learn.GrayscaleLearnPresenter.Text07") + " " + brightnessEvaluation.SourceAverage.ToString(CultureInfo.InvariantCulture)
                        + " -> " + brightnessEvaluation.ResultAverage.ToString(CultureInfo.InvariantCulture)
                        + OpenVisionLanguageService.T("Learn.GrayscaleLearnPresenter.Text08") + " " + direction + OpenVisionLanguageService.T("Learn.GrayscaleLearnPresenter.Text09")
                };
            }
        }

        internal string ArithmeticFormulaText => arithmeticMode + ": A/B -> Output";
        internal string ArithmeticMeaningText => arithmeticMode switch
        {
            "Add" => OpenVisionLanguageService.T("Learn.GrayscaleLearnPresenter.Text10"),
            "Subtract" => OpenVisionLanguageService.T("Learn.GrayscaleLearnPresenter.Text11"),
            "Bitwise AND" => OpenVisionLanguageService.T("Learn.GrayscaleLearnPresenter.Text12"),
            "Bitwise OR" => OpenVisionLanguageService.T("Learn.GrayscaleLearnPresenter.Text13"),
            _ => OpenVisionLanguageService.T("Learn.GrayscaleLearnPresenter.Text14")
        };

        internal string ArithmeticAnimationStatusText
        {
            get
            {
                string firstResult = arithmeticEvaluation.Results[0].ToString(CultureInfo.InvariantCulture);
                string firstExpression = arithmeticMode switch
                {
                    "Add" => "clamp(20 + 10) = " + firstResult,
                    "Subtract" => "clamp(20 - 10) = " + firstResult,
                    "Bitwise AND" => "20 & 10 = " + firstResult,
                    "Bitwise OR" => "20 | 10 = " + firstResult,
                    _ => "|20 - 10| = " + firstResult
                };
                return ArithmeticAnimationStep switch
                {
                    0 => OpenVisionLanguageService.T("Learn.GrayscaleLearnPresenter.Text15"),
                    1 => OpenVisionLanguageService.T("Learn.GrayscaleLearnPresenter.Text16"),
                    2 => "2 / 3 - " + arithmeticMode + OpenVisionLanguageService.T("Learn.GrayscaleLearnPresenter.Text17") + " " + firstExpression,
                    _ => OpenVisionLanguageService.T("Learn.GrayscaleLearnPresenter.Text18")
                };
            }
        }

        internal string FilterFormulaText => filterMode switch
        {
            "Median" => "Center = median(3x3 values) = " + filterEvaluation.Result.ToString(CultureInfo.InvariantCulture),
            "Sharpen" => "Center = clamp(center x 5 - up - left - right - down) = " + filterEvaluation.Result.ToString(CultureInfo.InvariantCulture),
            _ => "Center = average(3x3 values) = " + filterEvaluation.Result.ToString(CultureInfo.InvariantCulture)
        };

        internal string FilterMeaningText => filterMode switch
        {
            "Median" => OpenVisionLanguageService.T("Learn.GrayscaleLearnPresenter.Text19"),
            "Sharpen" => OpenVisionLanguageService.T("Learn.GrayscaleLearnPresenter.Text20"),
            _ => OpenVisionLanguageService.T("Learn.GrayscaleLearnPresenter.Text21")
        };

        internal string FilterAnimationStatusText
        {
            get
            {
                string calculation = filterMode switch
                {
                    "Median" => string.Format(CultureInfo.InvariantCulture, OpenVisionLanguageService.T("Learn.Grayscale.Filter.Animation.Sort"), string.Join(", ", filterEvaluation.SortedValues)),
                    "Sharpen" => "220 x 5 - 58 - 60 - 65 - 62",
                    _ => string.Format(CultureInfo.InvariantCulture, OpenVisionLanguageService.T("Learn.Grayscale.Filter.Animation.Mean"), filterEvaluation.Sum)
                };
                string outputMeaning = filterMode switch
                {
                    "Median" => OpenVisionLanguageService.T("Learn.GrayscaleLearnPresenter.Text22") + " " + filterEvaluation.Result.ToString(CultureInfo.InvariantCulture) + OpenVisionLanguageService.T("Learn.GrayscaleLearnPresenter.Text23"),
                    "Sharpen" => OpenVisionLanguageService.T("Learn.GrayscaleLearnPresenter.Text24") + " " + filterEvaluation.Result.ToString(CultureInfo.InvariantCulture) + OpenVisionLanguageService.T("Learn.GrayscaleLearnPresenter.Text25"),
                    _ => OpenVisionLanguageService.T("Learn.GrayscaleLearnPresenter.Text26") + " " + filterEvaluation.Result.ToString(CultureInfo.InvariantCulture) + OpenVisionLanguageService.T("Learn.GrayscaleLearnPresenter.Text27")
                };
                return FilterAnimationStep switch
                {
                    0 => OpenVisionLanguageService.T("Learn.GrayscaleLearnPresenter.Text28"),
                    1 => OpenVisionLanguageService.T("Learn.GrayscaleLearnPresenter.Text29"),
                    2 => string.Format(CultureInfo.InvariantCulture, OpenVisionLanguageService.T("Learn.Grayscale.Filter.Animation.Calculate"), calculation),
                    _ => string.Format(CultureInfo.InvariantCulture, OpenVisionLanguageService.T("Learn.Grayscale.Filter.Animation.Output"), outputMeaning)
                };
            }
        }

        internal void ConfigureMaximumValue(double maximumValue) => MaximumValue = NormalizeThresholdValue(maximumValue);

        // Refreshes keep the animation stage. The View completes a stage only for the original loaded-control change events.
        internal void UpdateThreshold(double value, bool invert)
        {
            thresholdInverted = invert;
            thresholdEvaluation = OpenVisionLearnBasicGrayscaleSimulationModel.EvaluateThreshold(value, invert, MaximumValue);
        }

        internal void UpdateBrightness(double offset) => brightnessEvaluation = OpenVisionLearnBasicGrayscaleSimulationModel.EvaluateBrightness(offset);

        internal void UpdateArithmetic(string mode)
        {
            arithmeticMode = mode;
            arithmeticEvaluation = OpenVisionLearnBasicGrayscaleSimulationModel.EvaluateArithmetic(mode);
        }

        internal void UpdateFilter(string mode)
        {
            filterMode = mode;
            filterEvaluation = OpenVisionLearnBasicGrayscaleSimulationModel.EvaluateFilter(mode);
        }

        internal void ResetBrightnessAnimation() => BrightnessAnimationStep = 0;
        internal void ResetArithmeticAnimation() => ArithmeticAnimationStep = 0;
        internal void ResetFilterAnimation() => FilterAnimationStep = 0;
        internal void CompleteBrightnessAnimation() => BrightnessAnimationStep = BrightnessAnimationStepCount;
        internal void CompleteArithmeticAnimation() => ArithmeticAnimationStep = ArithmeticAnimationStepCount;
        internal void CompleteFilterAnimation() => FilterAnimationStep = FilterAnimationStepCount;
        internal void AdvanceBrightnessAnimation() => BrightnessAnimationStep = IsBrightnessAnimationComplete ? 1 : BrightnessAnimationStep + 1;
        internal void AdvanceArithmeticAnimation() => ArithmeticAnimationStep = IsArithmeticAnimationComplete ? 1 : ArithmeticAnimationStep + 1;
        internal void AdvanceFilterAnimation() => FilterAnimationStep = IsFilterAnimationComplete ? 1 : FilterAnimationStep + 1;

        internal double NextThresholdAnimationValue(double current)
        {
            double next = current + (thresholdAnimationForward ? 5D : -5D);
            if (next >= 230D)
            {
                next = 230D;
                thresholdAnimationForward = false;
            }
            else if (next <= 25D)
            {
                next = 25D;
                thresholdAnimationForward = true;
            }

            return next;
        }

        internal GrayscaleLearnCell GetThresholdOutputCell(int index)
        {
            int result = thresholdEvaluation.Results[index];
            return new GrayscaleLearnCell(ThresholdSamples[index].ToString(CultureInfo.InvariantCulture) + " -> " + result.ToString(CultureInfo.InvariantCulture),
                result, GrayscaleLearnCellRole.Gray, GrayscaleLearnCellRole.Default);
        }

        internal GrayscaleLearnCell GetBrightnessOutputCell(int index)
        {
            int result = brightnessEvaluation.Results[index];
            bool visible = BrightnessAnimationStep >= 2;
            return new GrayscaleLearnCell(visible ? BrightnessSamples[index].ToString(CultureInfo.InvariantCulture) + " -> " + result.ToString(CultureInfo.InvariantCulture) : "-",
                result, visible ? GrayscaleLearnCellRole.Gray : GrayscaleLearnCellRole.Neutral,
                visible ? (BrightnessAnimationStep >= 3 ? GrayscaleLearnCellRole.Pass : GrayscaleLearnCellRole.Candidate) : GrayscaleLearnCellRole.Default);
        }

        internal string GetBrightnessHistogramLabel(int index)
        {
            int low = index * 32;
            int high = index == 7 ? 255 : low + 31;
            return low.ToString(CultureInfo.InvariantCulture) + "-" + high.ToString(CultureInfo.InvariantCulture) + Environment.NewLine
                + (ShowBrightnessHistogram ? brightnessEvaluation.HistogramBins[index].ToString(CultureInfo.InvariantCulture) : "-");
        }

        internal GrayscaleLearnCell GetArithmeticOutputCell(int index)
        {
            int result = arithmeticEvaluation.Results[index];
            bool visible = ArithmeticAnimationStep >= 2;
            return new GrayscaleLearnCell(visible ? result.ToString(CultureInfo.InvariantCulture) : "-",
                result, visible ? GrayscaleLearnCellRole.Gray : GrayscaleLearnCellRole.Neutral,
                visible ? (ArithmeticAnimationStep >= 3 ? GrayscaleLearnCellRole.Pass : GrayscaleLearnCellRole.Candidate) : GrayscaleLearnCellRole.Default);
        }

        internal GrayscaleLearnCellRole GetFilterInputBorderRole(int index) => FilterAnimationStep == 2 && index == 4 ? GrayscaleLearnCellRole.Warning
            : FilterAnimationStep == 1 ? GrayscaleLearnCellRole.Candidate : GrayscaleLearnCellRole.Default;

        internal GrayscaleLearnCell GetFilterOutputCell(int index)
        {
            bool isCenter = index == 4;
            bool calculating = FilterAnimationStep == 2;
            bool complete = FilterAnimationStep >= 3;
            int result = isCenter ? filterEvaluation.Result : FilterSamples[index];
            return new GrayscaleLearnCell(complete ? result.ToString(CultureInfo.InvariantCulture) : calculating && isCenter ? "..." : "-",
                result, complete ? GrayscaleLearnCellRole.Gray : calculating && isCenter ? GrayscaleLearnCellRole.Candidate : GrayscaleLearnCellRole.Neutral,
                isCenter && FilterAnimationStep >= 2 ? (complete ? GrayscaleLearnCellRole.Pass : GrayscaleLearnCellRole.Candidate) : GrayscaleLearnCellRole.Default);
        }

        internal static int NormalizeThresholdValue(double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
                return 0;
            return Math.Max(0, Math.Min(255, (int)Math.Round(value)));
        }

        private static string FormatSigned(int value) => value >= 0 ? "+" + value.ToString(CultureInfo.InvariantCulture) : value.ToString(CultureInfo.InvariantCulture);

        internal static string MeanOpenedTitle => OpenVisionLanguageService.T("Learn.GrayscaleLearnPresenter.Text30");
        internal static string HistogramOpenedTitle => OpenVisionLanguageService.T("Learn.GrayscaleLearnPresenter.Text31");
        internal static string BrightnessOpenedDetail => OpenVisionLanguageService.T("Learn.GrayscaleLearnPresenter.Text32");
        internal static string ArithmeticOpenedTitle => OpenVisionLanguageService.T("Learn.GrayscaleLearnPresenter.Text33");
        internal static string ArithmeticOpenedDetail => OpenVisionLanguageService.T("Learn.GrayscaleLearnPresenter.Text34");
        internal static string FilteringOpenedTitle => OpenVisionLanguageService.T("Learn.GrayscaleLearnPresenter.Text35");
        internal static string FilteringOpenedDetail => OpenVisionLanguageService.T("Learn.GrayscaleLearnPresenter.Text36");
    }
}
