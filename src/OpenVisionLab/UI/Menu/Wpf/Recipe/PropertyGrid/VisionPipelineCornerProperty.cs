using OpenVisionLab.Vision2D.Pipeline;
using System;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Windows.Controls.WpfPropertyGrid;
using static OpenVisionLab.VisionPipelineStepPropertyMapper;

namespace OpenVisionLab
{
    [CategoryOrder("Step", -1), CategoryOrder("Measurement", 0), CategoryOrder("ROI", 1)]
    internal sealed class VisionPipelineCornerProperty : VisionPipelineImportedRoiProperty
    {
        private const int DefaultMaxCorners = 1000;
        private const double DefaultQualityLevel = 0.1;
        private const double DefaultMinimumDistancePx = 5;

        internal VisionPipelineCornerProperty(VisionPipelineStep step) : base(step)
        {
            MaxCorners = GetInt(Original.Parameters, nameof(MaxCorners), DefaultMaxCorners);
            QualityLevel = GetDouble(Original.Parameters, nameof(QualityLevel), DefaultQualityLevel);
            MinimumDistancePx = GetDouble(Original.Parameters, nameof(MinimumDistancePx), DefaultMinimumDistancePx);
            USE_MULTI_ROI = GetBool(Original.Parameters, nameof(USE_MULTI_ROI), false);
            CvROIS = GetString(Original.Parameters, nameof(CvROIS), string.Empty);
        }

        [PropertyOrder(0), Category("Measurement")]
        public int MaxCorners { get; set; }
        [PropertyOrder(1), Category("Measurement")]
        public double QualityLevel { get; set; }
        [PropertyOrder(2), Category("Measurement")]
        public double MinimumDistancePx { get; set; }
        [PropertyOrder(2), Category("ROI")]
        public bool USE_MULTI_ROI { get; set; }
        [PropertyOrder(3), Category("ROI")]
        public string CvROIS { get; set; }

        public override string GetValidationProblem()
        {
            if (MaxCorners < 1) { return OpenVisionLanguageService.T("PropertyGrid.Corner.InvalidMaxCorners"); }
            if (!(QualityLevel > 0 && QualityLevel <= 1)) { return OpenVisionLanguageService.T("PropertyGrid.Corner.InvalidQuality"); }
            if (!double.IsFinite(MinimumDistancePx) || MinimumDistancePx < 0) { return OpenVisionLanguageService.T("PropertyGrid.Corner.InvalidDistance"); }
            if (!string.IsNullOrWhiteSpace(CvROI) && !IsRectangle(CvROI))
            {
                return OpenVisionLanguageService.T("PropertyGrid.Corner.InvalidRoi");
            }
            if ((USE_MULTI_ROI || !string.IsNullOrWhiteSpace(CvROIS)) &&
                (string.IsNullOrWhiteSpace(CvROIS) || !CvROIS.Split(';').All(IsRectangle)))
            {
                return OpenVisionLanguageService.T("PropertyGrid.Corner.InvalidMultiRoi");
            }
            return null;
        }

        protected override void WriteEdits(VisionPipelineStep step)
        {
            WriteEdit(step, nameof(MaxCorners), MaxCorners, GetInt(Original.Parameters, nameof(MaxCorners), DefaultMaxCorners));
            WriteEdit(step, nameof(QualityLevel), QualityLevel, GetDouble(Original.Parameters, nameof(QualityLevel), DefaultQualityLevel));
            WriteEdit(step, nameof(MinimumDistancePx), MinimumDistancePx, GetDouble(Original.Parameters, nameof(MinimumDistancePx), DefaultMinimumDistancePx));
            WriteEdit(step, nameof(USE_MULTI_ROI), USE_MULTI_ROI, GetBool(Original.Parameters, nameof(USE_MULTI_ROI), false));
            WriteEdit(step, nameof(CvROIS), CvROIS?.Trim() ?? string.Empty, GetString(Original.Parameters, nameof(CvROIS), string.Empty).Trim());
        }

        private static bool IsRectangle(string text)
        {
            string[] parts = text.Split(',');
            return parts.Length == 4 && parts.All(part => int.TryParse(part, NumberStyles.Integer, CultureInfo.InvariantCulture, out _));
        }

    }
}
