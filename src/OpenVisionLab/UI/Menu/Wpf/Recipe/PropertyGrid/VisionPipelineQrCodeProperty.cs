using OpenVisionLab.Vision2D.Pipeline;
using System.ComponentModel;
using System.Globalization;
using System.Windows.Controls.WpfPropertyGrid;
using static OpenVisionLab.VisionPipelineStepPropertyMapper;

namespace OpenVisionLab
{
    [CategoryOrder("Step", -1), CategoryOrder("Measurement", 0), CategoryOrder("ROI", 1)]
    internal sealed class VisionPipelineQrCodeProperty : VisionPipelineImportedRoiProperty
    {
        private const int DefaultExpectedCodeCount = 1;

        internal VisionPipelineQrCodeProperty(VisionPipelineStep step) : base(step)
        {
            ExpectedCodeCount = GetInt(Original.Parameters, nameof(ExpectedCodeCount), DefaultExpectedCodeCount);
        }

        [PropertyOrder(0), Category("Measurement")]
        public int ExpectedCodeCount { get; set; }

        public override string GetValidationProblem()
        {
            if (ExpectedCodeCount < 1) { return OpenVisionLanguageService.T("PropertyGrid.QrCode.InvalidCount"); }
            if (string.IsNullOrWhiteSpace(CvROI))
            {
                return USE_ROI ? OpenVisionLanguageService.T("PropertyGrid.QrCode.InvalidRoi") : null;
            }

            string[] parts = CvROI.Split(',');
            if (parts.Length != 4
                || !int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int x)
                || !int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int y)
                || !int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out int width)
                || !int.TryParse(parts[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out int height)
                || (USE_ROI && (x < 0 || y < 0 || width < 1 || height < 1)))
            {
                return OpenVisionLanguageService.T("PropertyGrid.QrCode.InvalidRoi");
            }
            return null;
        }

        protected override void WriteEdits(VisionPipelineStep step) =>
            WriteEdit(step, nameof(ExpectedCodeCount), ExpectedCodeCount,
                GetInt(Original.Parameters, nameof(ExpectedCodeCount), DefaultExpectedCodeCount));
    }
}
