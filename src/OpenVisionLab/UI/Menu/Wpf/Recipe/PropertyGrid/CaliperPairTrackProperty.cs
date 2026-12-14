using OpenVisionLab.Vision2D.Pipeline;
using System;
using System.ComponentModel;
using System.Windows.Controls.WpfPropertyGrid;
using static OpenVisionLab.PropertyGridEditorFactory;

namespace OpenVisionLab
{
    [CategoryOrder("Step", -1), CategoryOrder("Scan Line", 0), CategoryOrder("Pair Tracking", 1)]
    internal sealed class CaliperPairTrackProperty : VisionPipelineImportedStepProperty
    {
        private const string ErrorPrefix = "PropertyGrid.CaliperPairTrack.";

        private bool convertColorToGray;
        private bool conversionEdited;

        internal CaliperPairTrackProperty(VisionPipelineStep step) : base(step)
        {
            CenterX = ReadRequiredDouble(nameof(CenterX));
            CenterY = ReadRequiredDouble(nameof(CenterY));
            AngleDegrees = ReadRequiredDouble(nameof(AngleDegrees));
            StationCount = ReadRequiredInt(nameof(StationCount));
            StationPitch = ReadRequiredDouble(nameof(StationPitch));
            ScanLength = ReadRequiredDouble(nameof(ScanLength));
            ScanSampleCount = ReadRequiredInt(nameof(ScanSampleCount));
            MinimumContrast = ReadRequiredDouble(nameof(MinimumContrast));
            convertColorToGray = ReadBool(nameof(ConvertColorToGray));
            StartPolarity = ReadStartPolarity();
            StartCenterPx = ReadRequiredDouble(nameof(StartCenterPx));
            MaximumStartDistancePx = ReadRequiredDouble(nameof(MaximumStartDistancePx));
            MaximumShiftPx = ReadRequiredDouble(nameof(MaximumShiftPx));
            MaximumWidthChangePx = ReadRequiredDouble(nameof(MaximumWidthChangePx));
            AmbiguityPx = ReadRequiredDouble(nameof(AmbiguityPx));
        }

        [PropertyOrder(0), Category("Scan Line")]
        public double CenterX { get; set; }

        [PropertyOrder(1), Category("Scan Line")]
        public double CenterY { get; set; }

        [PropertyOrder(2), Category("Scan Line")]
        public double AngleDegrees { get; set; }

        [PropertyOrder(3), Category("Scan Line")]
        public int StationCount { get; set; }

        [PropertyOrder(4), Category("Scan Line")]
        public double StationPitch { get; set; }

        [PropertyOrder(5), Category("Scan Line")]
        public double ScanLength { get; set; }

        [PropertyOrder(6), Category("Scan Line")]
        public int ScanSampleCount { get; set; }

        [PropertyOrder(7), Category("Scan Line")]
        public double MinimumContrast { get; set; }

        [PropertyOrder(8), Category("Scan Line")]
        public bool ConvertColorToGray
        {
            get => convertColorToGray;
            set
            {
                convertColorToGray = value;
                conversionEdited = true;
            }
        }

        [PropertyOrder(0), Category("Pair Tracking")]
        [Description("Brightness change at the first edge along the scan.")]
        public StartEdgePolarity StartPolarity { get; set; }

        [PropertyOrder(1), Category("Pair Tracking")]
        [Description("Signed offset from the scan center to the initial pair midpoint.")]
        public double StartCenterPx { get; set; }

        [PropertyOrder(2), Category("Pair Tracking")]
        public double MaximumStartDistancePx { get; set; }

        [PropertyOrder(3), Category("Pair Tracking")]
        public double MaximumShiftPx { get; set; }

        [PropertyOrder(4), Category("Pair Tracking")]
        public double MaximumWidthChangePx { get; set; }

        [PropertyOrder(5), Category("Pair Tracking")]
        [Description("Minimum cost difference needed to distinguish competing tracks.")]
        public double AmbiguityPx { get; set; }

        public override string GetValidationProblem()
        {
            if (!double.IsFinite(CenterX) || !double.IsFinite(CenterY) || !double.IsFinite(AngleDegrees))
                return Translate(ErrorPrefix + "InvalidPose");
            if (StationCount is < 2 or > 512) { return Translate(ErrorPrefix + "InvalidStationCount"); }
            if (!IsPositive(StationPitch) || !IsPositive(ScanLength) || !IsPositive(MinimumContrast))
                return Translate(ErrorPrefix + "InvalidScan");
            if (ScanSampleCount is < 5 or > 1025) { return Translate(ErrorPrefix + "InvalidScanSampleCount"); }
            if (StartPolarity is not (StartEdgePolarity.Rising or StartEdgePolarity.Falling))
                return Translate(ErrorPrefix + "InvalidPolarity");
            if (!double.IsFinite(StartCenterPx)) { return Translate(ErrorPrefix + "InvalidStartCenter"); }
            if (!IsNonnegative(MaximumStartDistancePx) || !IsNonnegative(MaximumShiftPx)
                || !IsNonnegative(MaximumWidthChangePx) || !IsNonnegative(AmbiguityPx))
                return Translate(ErrorPrefix + "InvalidLimits");

            return !conversionEdited && Read(nameof(ConvertColorToGray)) is string authoredConversion && !bool.TryParse(authoredConversion, out _)
                ? Translate(ErrorPrefix + "InvalidConversion") : null;
        }

        protected override void WriteEdits(VisionPipelineStep step)
        {
            WriteChanged(step, nameof(CenterX), ReadRequiredDouble(nameof(CenterX)), CenterX);
            WriteChanged(step, nameof(CenterY), ReadRequiredDouble(nameof(CenterY)), CenterY);
            WriteChanged(step, nameof(AngleDegrees), ReadRequiredDouble(nameof(AngleDegrees)), AngleDegrees);
            WriteChanged(step, nameof(StationCount), ReadRequiredInt(nameof(StationCount)), StationCount);
            WriteChanged(step, nameof(StationPitch), ReadRequiredDouble(nameof(StationPitch)), StationPitch);
            WriteChanged(step, nameof(ScanLength), ReadRequiredDouble(nameof(ScanLength)), ScanLength);
            WriteChanged(step, nameof(ScanSampleCount), ReadRequiredInt(nameof(ScanSampleCount)), ScanSampleCount);
            WriteChanged(step, nameof(MinimumContrast), ReadRequiredDouble(nameof(MinimumContrast)), MinimumContrast);
            WriteChanged(step, nameof(StartPolarity), ReadStartPolarity(), StartPolarity);
            WriteChanged(step, nameof(StartCenterPx), ReadRequiredDouble(nameof(StartCenterPx)), StartCenterPx);
            WriteChanged(step, nameof(MaximumStartDistancePx), ReadRequiredDouble(nameof(MaximumStartDistancePx)), MaximumStartDistancePx);
            WriteChanged(step, nameof(MaximumShiftPx), ReadRequiredDouble(nameof(MaximumShiftPx)), MaximumShiftPx);
            WriteChanged(step, nameof(MaximumWidthChangePx), ReadRequiredDouble(nameof(MaximumWidthChangePx)), MaximumWidthChangePx);
            WriteChanged(step, nameof(AmbiguityPx), ReadRequiredDouble(nameof(AmbiguityPx)), AmbiguityPx);
            string conversion = Read(nameof(ConvertColorToGray));
            bool? originalConversion = conversion == null ? false : bool.TryParse(conversion, out bool parsed) ? parsed : (bool?)null;
            WriteChanged<bool?>(step, nameof(ConvertColorToGray), originalConversion, ConvertColorToGray);
        }

        private StartEdgePolarity ReadStartPolarity() => Read(nameof(StartPolarity))?.Trim().ToUpperInvariant() switch
        {
            "RISING" => StartEdgePolarity.Rising,
            "FALLING" => StartEdgePolarity.Falling,
            _ => (StartEdgePolarity)(-1)
        };

        private static bool IsPositive(double value) => double.IsFinite(value) && value > 0;

        private static bool IsNonnegative(double value) => double.IsFinite(value) && value >= 0;

        public enum StartEdgePolarity { Rising, Falling }
    }
}
