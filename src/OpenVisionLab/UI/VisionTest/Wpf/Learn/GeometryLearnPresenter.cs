using System;
using System.Globalization;
using static OpenVisionLab.DEFINE;

namespace OpenVisionLab
{
    internal enum GeometryLearnRole
    {
        Default,
        Candidate,
        Pass,
        Warning
    }

    /// <summary>Owns Geometry Transform lesson state and text; the View owns WPF controls and timer lifetime.</summary>
    internal sealed class GeometryLearnPresenter
    {
        internal const int AnimationStepCount = 3;
        internal const double SourceWidth = 768D;
        internal const double SourceHeight = 576D;

        internal double Angle { get; private set; } = 15D;
        internal double Scale { get; private set; } = 100D;
        internal int AnimationStep { get; private set; } = AnimationStepCount;
        internal bool IsAnimationComplete => AnimationStep >= AnimationStepCount;
        internal bool IsRotationApplied => AnimationStep >= 1;
        internal bool IsScaleApplied => AnimationStep >= 2;
        internal int OutputWidth => (int)Math.Round(SourceWidth * Scale / 100D);
        internal int OutputHeight => (int)Math.Round(SourceHeight * Scale / 100D);
        internal GeometryLearnRole SourceRole => AnimationStep == 0 ? GeometryLearnRole.Candidate : GeometryLearnRole.Default;
        internal GeometryLearnRole TargetRole => AnimationStep switch
        {
            1 => GeometryLearnRole.Candidate,
            2 => GeometryLearnRole.Pass,
            3 => GeometryLearnRole.Warning,
            _ => GeometryLearnRole.Default
        };

        internal string AngleText => Angle.ToString("0", CultureInfo.InvariantCulture) + " deg";
        internal string ScaleText => Scale.ToString("0", CultureInfo.InvariantCulture) + "%";
        internal string FormulaText => "RotateScale: Angle="
            + Angle.ToString("0", CultureInfo.InvariantCulture)
            + " deg, Scale="
            + Scale.ToString("0", CultureInfo.InvariantCulture)
            + "%, OutputSize~"
            + OutputWidth.ToString(CultureInfo.InvariantCulture)
            + "x"
            + OutputHeight.ToString(CultureInfo.InvariantCulture);
        internal string MeaningText => OpenVisionLanguageService.T("Learn.GeometryLearnPresenter.Text01");
        internal string AnimationStatusText => AnimationStep switch
        {
            0 => OpenVisionLanguageService.T("Learn.GeometryLearnPresenter.Text02"),
            1 => OpenVisionLanguageService.T("Learn.GeometryLearnPresenter.Text03") + " " + Angle.ToString("0", CultureInfo.InvariantCulture) + OpenVisionLanguageService.T("Learn.GeometryLearnPresenter.Text04"),
            2 => OpenVisionLanguageService.T("Learn.Geometry.Animation.Scale") + " "
                + Scale.ToString("0", CultureInfo.InvariantCulture)
                + OpenVisionLanguageService.T("Learn.GeometryLearnPresenter.Text05") + " "
                + OutputWidth.ToString(CultureInfo.InvariantCulture)
                + "x"
                + OutputHeight.ToString(CultureInfo.InvariantCulture),
            _ => OpenVisionLanguageService.T("Learn.GeometryLearnPresenter.Text06")
        };

        internal string ToolLocationTitle { get; private set; } = OpenVisionLanguageService.T("Learn.GeometryLearnPresenter.Text07");
        internal string ToolLocationDetail { get; private set; } = OpenVisionLanguageService.T("Learn.GeometryLearnPresenter.Text08");

        internal void UpdateSettings(double angle, double scale)
        {
            Angle = angle;
            Scale = scale;
            AnimationStep = AnimationStepCount;
        }

        internal void ResetAnimation() => AnimationStep = 0;

        internal void AdvanceAnimation() => AnimationStep = IsAnimationComplete ? 1 : AnimationStep + 1;

        internal void UpdateToolLocation(VISION_MENU menu)
        {
            ToolLocationTitle = menu switch
            {
                VISION_MENU.RotateAndScale => OpenVisionLanguageService.T("Learn.GeometryLearnPresenter.Text09"),
                VISION_MENU.AffineTransform => OpenVisionLanguageService.T("Learn.GeometryLearnPresenter.Text10"),
                _ => ToolLocationTitle
            };
            ToolLocationDetail = menu switch
            {
                VISION_MENU.RotateAndScale => OpenVisionLanguageService.T("Learn.GeometryLearnPresenter.Text11"),
                VISION_MENU.AffineTransform => OpenVisionLanguageService.T("Learn.GeometryLearnPresenter.Text12"),
                _ => ToolLocationDetail
            };
        }
    }
}
