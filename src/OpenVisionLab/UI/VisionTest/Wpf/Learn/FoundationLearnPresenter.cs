using static OpenVisionLab.DEFINE;

namespace OpenVisionLab
{
    internal enum FoundationLearnRole { Default, Candidate, Pass, Warning }

    /// <summary>Owns the fixed Point/ROI and Mat-channel lesson stages; the View owns drawings and timer lifetime.</summary>
    internal sealed class FoundationLearnPresenter
    {
        internal const int FoundationCellCount = 48;
        internal const int FoundationAnimationStepCount = 5;
        internal const int MatChannelAnimationStepCount = 4;

        internal int FoundationAnimationStep { get; private set; } = FoundationAnimationStepCount;
        internal int MatChannelAnimationStep { get; private set; } = MatChannelAnimationStepCount;
        internal bool IsFoundationAnimationComplete => FoundationAnimationStep >= FoundationAnimationStepCount;
        internal bool IsMatChannelAnimationComplete => MatChannelAnimationStep >= MatChannelAnimationStepCount;
        internal int FoundationSelectedCellCount => FoundationAnimationStep >= 3 && FoundationAnimationStep <= 4 ? 12 : 0;
        internal bool IsFoundationPointVisible => FoundationAnimationStep >= 1 && FoundationAnimationStep <= 4;
        internal bool IsFoundationRectVisible => FoundationAnimationStep >= 2 && FoundationAnimationStep <= 4;
        internal bool IsFoundationRotatedRectVisible => FoundationAnimationStep >= 5;
        internal FoundationLearnRole FoundationPointRole => FoundationAnimationStep >= 4 ? FoundationLearnRole.Pass
            : FoundationAnimationStep == 1 ? FoundationLearnRole.Warning : FoundationLearnRole.Candidate;
        internal FoundationLearnRole FoundationRectRole => FoundationAnimationStep >= 4 ? FoundationLearnRole.Pass : FoundationLearnRole.Candidate;
        internal bool AreMatSplitChannelsRevealed => MatChannelAnimationStep >= 2;
        internal bool IsMatGrayChannelRevealed => MatChannelAnimationStep >= 3;
        internal bool IsMatTypeGuideRevealed => MatChannelAnimationStep >= 4;
        internal FoundationLearnRole MatBgrBorderRole => MatChannelAnimationStep == 1 ? FoundationLearnRole.Warning : FoundationLearnRole.Default;
        internal FoundationLearnRole MatSplitBorderRole => MatChannelAnimationStep == 2 ? FoundationLearnRole.Candidate : FoundationLearnRole.Default;
        internal FoundationLearnRole MatGrayBorderRole => MatChannelAnimationStep >= 3 ? FoundationLearnRole.Pass : FoundationLearnRole.Default;

        internal string FoundationAnimationStatusText => FoundationAnimationStep switch
        {
            0 => OpenVisionLanguageService.T("Learn.FoundationLearnPresenter.Text01"),
            1 => OpenVisionLanguageService.T("Learn.FoundationLearnPresenter.Text02"),
            2 => OpenVisionLanguageService.T("Learn.FoundationLearnPresenter.Text03"),
            3 => OpenVisionLanguageService.T("Learn.FoundationLearnPresenter.Text04"),
            4 => OpenVisionLanguageService.T("Learn.FoundationLearnPresenter.Text05"),
            _ => OpenVisionLanguageService.T("Learn.FoundationLearnPresenter.Text06")
        };

        internal string MatChannelAnimationStatusText => MatChannelAnimationStep switch
        {
            0 => OpenVisionLanguageService.T("Learn.FoundationLearnPresenter.Text07"),
            1 => OpenVisionLanguageService.T("Learn.FoundationLearnPresenter.Text08"),
            2 => OpenVisionLanguageService.T("Learn.FoundationLearnPresenter.Text09"),
            3 => OpenVisionLanguageService.T("Learn.FoundationLearnPresenter.Text10"),
            _ => OpenVisionLanguageService.T("Learn.FoundationLearnPresenter.Text11")
        };

        internal string ToolLocationTitle { get; private set; } = OpenVisionLanguageService.T("Learn.FoundationLearnPresenter.Text12");
        internal string ToolLocationDetail { get; private set; } = OpenVisionLanguageService.T("Learn.FoundationLearnPresenter.Text13");

        internal void ResetFoundationAnimation() => FoundationAnimationStep = 0;
        internal void ResetMatChannelAnimation() => MatChannelAnimationStep = 0;
        internal void AdvanceFoundationAnimation() => FoundationAnimationStep = IsFoundationAnimationComplete ? 1 : FoundationAnimationStep + 1;
        internal void AdvanceMatChannelAnimation() => MatChannelAnimationStep = IsMatChannelAnimationComplete ? 1 : MatChannelAnimationStep + 1;

        internal FoundationLearnRole GetFoundationCellRole(int index)
        {
            int x = index % 8;
            int y = index / 8;
            bool inRoi = x >= 2 && x < 6 && y >= 1 && y < 4;
            return FoundationSelectedCellCount > 0 && inRoi
                ? FoundationAnimationStep >= 4 ? FoundationLearnRole.Pass : FoundationLearnRole.Candidate
                : FoundationAnimationStep == 1 && x == 2 && y == 1 ? FoundationLearnRole.Warning : FoundationLearnRole.Default;
        }

        internal void UpdateToolLocation(VISION_MENU menu)
        {
            ToolLocationTitle = menu switch
            {
                VISION_MENU.Blob => OpenVisionLanguageService.T("Learn.FoundationLearnPresenter.Text14"),
                VISION_MENU.Filter => OpenVisionLanguageService.T("Learn.FoundationLearnPresenter.Text15"),
                VISION_MENU.RotateAndScale => OpenVisionLanguageService.T("Learn.FoundationLearnPresenter.Text16"),
                VISION_MENU.AffineTransform => OpenVisionLanguageService.T("Learn.FoundationLearnPresenter.Text17"),
                _ => OpenVisionLanguageService.T("Learn.FoundationLearnPresenter.Text18") + " " + menu + OpenVisionLanguageService.T("Learn.FoundationLearnPresenter.Text19")
            };
            ToolLocationDetail = menu switch
            {
                VISION_MENU.RotateAndScale => OpenVisionLanguageService.T("Learn.FoundationLearnPresenter.Text20"),
                VISION_MENU.AffineTransform => OpenVisionLanguageService.T("Learn.FoundationLearnPresenter.Text21"),
                _ => OpenVisionLanguageService.T("Learn.FoundationLearnPresenter.Text22")
            };
        }
    }
}
