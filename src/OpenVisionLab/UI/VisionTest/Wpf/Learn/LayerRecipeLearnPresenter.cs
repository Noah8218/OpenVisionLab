using System;
using System.Collections.Generic;
using System.Globalization;

namespace OpenVisionLab
{
    /// <summary>Owns the fixed teaching routes and frame state, without executing a real Recipe.</summary>
    internal sealed class LayerRecipeLearnPresenter
    {
        private const int AnimationStepCount = 4;

        internal IReadOnlyList<string> Layers { get; } = new[] { "Main", "Pin_Binary", "Pin_Gap", "Pin_Review" };
        internal IReadOnlyList<(string Input, string Tool, string Output)> Steps { get; } = new[]
        {
            ("Main", "Threshold", "Pin_Binary"),
            ("Pin_Binary", "LineDistance", "Pin_Gap"),
            ("Main + Pin_Gap", "Overlay", "Pin_Review"),
            ("Pin_Gap", "Accept", "Inspection")
        };

        internal int SelectedStep { get; private set; } = 2;
        internal int AnimationStep { get; private set; } = 2;
        internal bool IsAnimationComplete => AnimationStep >= AnimationStepCount;
        internal string SelectedStepText => AnimationStep.ToString(CultureInfo.InvariantCulture) + " / 4";
        internal string FormulaText
        {
            get
            {
                (string Input, string Tool, string Output) step = Steps[SelectedStep - 1];
                return "Step " + SelectedStep.ToString(CultureInfo.InvariantCulture)
                    + ": Input=" + step.Input + " -> Tool=" + step.Tool + " -> Output=" + step.Output;
            }
        }

        internal string MeaningText => SelectedStep switch
        {
            1 => OpenVisionLanguageService.T("Learn.LayerRecipeLearnPresenter.Text01"),
            2 => OpenVisionLanguageService.T("Learn.LayerRecipeLearnPresenter.Text02"),
            3 => OpenVisionLanguageService.T("Learn.LayerRecipeLearnPresenter.Text03"),
            _ => OpenVisionLanguageService.T("Learn.LayerRecipeLearnPresenter.Text04")
        };

        internal string AnimationStatusText => AnimationStep switch
        {
            0 => OpenVisionLanguageService.T("Learn.LayerRecipeLearnPresenter.Text05"),
            1 => "1 / 4 - Main -> Threshold -> Pin_Binary",
            2 => "2 / 4 - Pin_Binary -> LineDistance -> Pin_Gap",
            3 => "3 / 4 - Main + Pin_Gap -> Overlay -> Pin_Review",
            _ => OpenVisionLanguageService.T("Learn.LayerRecipeLearnPresenter.Text06")
        };

        internal void SelectStep(double value)
        {
            SelectedStep = Math.Max(1, Math.Min(4, (int)Math.Round(value)));
            AnimationStep = SelectedStep;
        }

        internal void ResetAnimation()
        {
            // Reset clears highlights while the slider and its route explanation retain their selection.
            AnimationStep = 0;
        }

        internal void AdvanceAnimation()
        {
            SelectStep(IsAnimationComplete ? 1 : AnimationStep + 1);
        }

        internal bool IsSelectedFlowCell(int index)
        {
            return AnimationStep > 0 && index / 4 == SelectedStep - 1;
        }

        internal bool IsRouteLayer(int index)
        {
            (string Input, string Tool, string Output) step = Steps[SelectedStep - 1];
            return AnimationStep > 0 && (Layers[index] == step.Input
                || Layers[index] == step.Output || step.Input.Contains(Layers[index], StringComparison.Ordinal));
        }
    }
}
