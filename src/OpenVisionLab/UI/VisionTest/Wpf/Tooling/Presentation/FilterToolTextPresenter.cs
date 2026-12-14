using System;
using System.Windows.Controls;

namespace OpenVisionLab
{
    internal sealed class FilterToolTextPresenter
    {
        private readonly GroupBox filterOptionsGroup;
        private readonly GroupBox kernelGroup;
        private readonly TextBlock filterTypeLabel;
        private readonly TextBlock borderTypeLabel;
        private readonly TextBlock kernelWidthLabel;
        private readonly TextBlock kernelHeightLabel;
        private readonly TextBlock medianKernelLabel;
        private readonly TextBlock diameterLabel;
        private readonly TextBlock sigmaColorLabel;
        private readonly TextBlock sigmaSpaceLabel;

        public FilterToolTextPresenter(
            GroupBox filterOptionsGroup,
            GroupBox kernelGroup,
            TextBlock filterTypeLabel,
            TextBlock borderTypeLabel,
            TextBlock kernelWidthLabel,
            TextBlock kernelHeightLabel,
            TextBlock medianKernelLabel,
            TextBlock diameterLabel,
            TextBlock sigmaColorLabel,
            TextBlock sigmaSpaceLabel)
        {
            this.filterOptionsGroup = filterOptionsGroup ?? throw new ArgumentNullException(nameof(filterOptionsGroup));
            this.kernelGroup = kernelGroup ?? throw new ArgumentNullException(nameof(kernelGroup));
            this.filterTypeLabel = filterTypeLabel ?? throw new ArgumentNullException(nameof(filterTypeLabel));
            this.borderTypeLabel = borderTypeLabel ?? throw new ArgumentNullException(nameof(borderTypeLabel));
            this.kernelWidthLabel = kernelWidthLabel ?? throw new ArgumentNullException(nameof(kernelWidthLabel));
            this.kernelHeightLabel = kernelHeightLabel ?? throw new ArgumentNullException(nameof(kernelHeightLabel));
            this.medianKernelLabel = medianKernelLabel ?? throw new ArgumentNullException(nameof(medianKernelLabel));
            this.diameterLabel = diameterLabel ?? throw new ArgumentNullException(nameof(diameterLabel));
            this.sigmaColorLabel = sigmaColorLabel ?? throw new ArgumentNullException(nameof(sigmaColorLabel));
            this.sigmaSpaceLabel = sigmaSpaceLabel ?? throw new ArgumentNullException(nameof(sigmaSpaceLabel));
        }

        public void ApplyLocalization()
        {
            filterOptionsGroup.Header = OpenVisionLanguageService.T("Arithmetic.Operation");
            kernelGroup.Header = OpenVisionLanguageService.T("PropertyGrid.Category.Kernel");
            filterTypeLabel.Text = OpenVisionLanguageService.T("PropertyGrid.Property.FilterType.DisplayName");
            borderTypeLabel.Text = OpenVisionLanguageService.T("PropertyGrid.Property.BorderType.DisplayName");
            kernelWidthLabel.Text = OpenVisionLanguageService.T("VisionTool.Kernel.Width");
            kernelHeightLabel.Text = OpenVisionLanguageService.T("VisionTool.Kernel.Height");
            medianKernelLabel.Text = OpenVisionLanguageService.T("PropertyGrid.Property.MedianKernelSize.DisplayName");
            diameterLabel.Text = OpenVisionLanguageService.T("PropertyGrid.Property.Diameter.DisplayName");
            sigmaColorLabel.Text = OpenVisionLanguageService.T("PropertyGrid.Property.SigmaColor.DisplayName");
            sigmaSpaceLabel.Text = OpenVisionLanguageService.T("PropertyGrid.Property.SigmaSpace.DisplayName");
        }

        private static string ResolveText(string localizationKey, string fallbackText)
        {
            string value = OpenVisionLanguageService.T(localizationKey);
            return string.IsNullOrWhiteSpace(value) || string.Equals(value, localizationKey, StringComparison.Ordinal)
                ? fallbackText ?? string.Empty
                : value;
        }
    }
}
