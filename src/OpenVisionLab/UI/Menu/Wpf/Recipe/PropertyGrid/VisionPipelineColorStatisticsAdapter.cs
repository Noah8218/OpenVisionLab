using OpenVisionLab.Vision2D.Pipeline;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Windows.Controls.WpfPropertyGrid;
using static OpenVisionLab.PropertyGridEditorFactory;
using static OpenVisionLab.VisionPipelineStepPropertyMapper;

namespace OpenVisionLab
{
    internal static class VisionPipelineColorStatisticsAdapter
    {
        public static bool TryCreate(VisionPipelineStep step, VisionPipelinePropertyContext context, out object property)
        {
            property = VisionPipelineNormalizer.NormalizeToolType(step?.ToolType) switch
            {
                "hsv" or "hsvmask" or "colorhsv" or "colormask" => new LegacyHsvProperty(step),
                "grayregionstatistics" => new GrayRegionStatisticsProperty(step, context),
                "labcolorrange" => new LabColorRangeProperty(step),
                "localspotrange" => new LocalSpotRangeProperty(step),
                _ => null
            };
            return property != null;
        }

        internal static void ApplyRangeDraftDefaults(VisionPipelineStep step)
        {
            switch (VisionPipelineNormalizer.NormalizeToolType(step.ToolType))
            {
                case "labcolorrange":
                    step.Parameters[nameof(RangeProperty.Minimum)] = "0";
                    step.Parameters[nameof(RangeProperty.Maximum)] = "10";
                    step.Parameters[nameof(LabColorRangeProperty.ReferenceR)] = "128";
                    step.Parameters[nameof(LabColorRangeProperty.ReferenceG)] = "128";
                    step.Parameters[nameof(LabColorRangeProperty.ReferenceB)] = "128";
                    step.Parameters[nameof(LabColorRangeProperty.ChannelOrder)] = nameof(LabColorRangeProperty.LabChannelOrder.Bgr);
                    break;
                case "localspotrange":
                    step.Parameters[nameof(RangeProperty.Minimum)] = "20";
                    step.Parameters[nameof(RangeProperty.Maximum)] = "255";
                    step.Parameters[nameof(LocalSpotRangeProperty.ExclusionRadiusPx)] = "1";
                    step.Parameters[nameof(LocalSpotRangeProperty.BackgroundRadiusPx)] = "6";
                    step.Parameters[nameof(LocalSpotRangeProperty.MinimumValidNeighbors)] = "160";
                    step.Parameters[VisionPipelineGrayMeasurement.ConvertColorToGray] = bool.TrueString;
                    break;
            }
        }

        internal static IEnumerable<string> GetMaskLayerChoices(object property) =>
            property is GrayRegionStatisticsProperty gray ? gray.GetMaskLayerChoices() : Array.Empty<string>();

        public sealed class MaskLayerConverter : StringConverter
        {
            public override bool GetStandardValuesSupported(ITypeDescriptorContext context) => true;

            public override bool GetStandardValuesExclusive(ITypeDescriptorContext context) => false;

            public override StandardValuesCollection GetStandardValues(ITypeDescriptorContext context) =>
                new StandardValuesCollection(GetMaskLayerChoices(context?.Instance).ToArray());
        }

        internal static VisionHsvRangeValues ReadLegacyHsvRange(VisionPipelineStep step) => new LegacyHsvProperty(step).RangeValues;

        internal static SimplePreprocessToolSettings CreateLegacyHsvSettings(VisionPipelineStep step)
        {
            VisionHsvRangeValues values = ReadLegacyHsvRange(step);
            return new SimplePreprocessToolSettings
            {
                Parameters =
                {
                    Slider("HueMin", values.HueMin), Slider("HueMax", values.HueMax),
                    Slider("SatMin", values.SaturationMin), Slider("SatMax", values.SaturationMax),
                    Slider("ValMin", values.ValueMin), Slider("ValMax", values.ValueMax)
                }
            };

            static ToolParameterValue Slider(string key, string value) => new ToolParameterValue { Key = key, Value = value };
        }

        internal static VisionPipelineStep CaptureLegacyHsvSettings(VisionPipelineStep step, Func<string, int, int> readSlider)
        {
            if (VisionPipelineNormalizer.NormalizeToolType(step?.ToolType) != "hsv") { return null; }

            var editor = new LegacyHsvProperty(step);
            VisionHsvRangeValues saved = editor.RangeValues;
            editor.RangeValues = new VisionHsvRangeValues(
                CaptureSlider("HueMin", saved.HueMin), CaptureSlider("HueMax", saved.HueMax),
                CaptureSlider("SatMin", saved.SaturationMin), CaptureSlider("SatMax", saved.SaturationMax),
                CaptureSlider("ValMin", saved.ValueMin), CaptureSlider("ValMax", saved.ValueMax));
            return editor.Capture();

            string CaptureSlider(string key, string fallback) =>
                readSlider(key, VisionHsvRangeValues.Parse(fallback)).ToString(CultureInfo.InvariantCulture);
        }

        [CategoryOrder("Step", -1), CategoryOrder("Range", 0)]
        private abstract class RangeProperty : VisionPipelineImportedStepProperty
        {
            protected RangeProperty(VisionPipelineStep step) : base(step)
            {
                Minimum = ReadRequiredDouble(nameof(Minimum));
                Maximum = ReadRequiredDouble(nameof(Maximum));
            }

            [PropertyOrder(0), Category("Range")]
            public double Minimum { get; set; }

            [PropertyOrder(1), Category("Range")]
            public double Maximum { get; set; }

            public override string GetValidationProblem() =>
                float.IsFinite((float)Minimum) && float.IsFinite((float)Maximum) && Minimum <= Maximum
                    ? null : Translate("PropertyGrid.Range.InvalidLimits");

            protected override void WriteEdits(VisionPipelineStep step)
            {
                WriteChanged(step, nameof(Minimum), ReadRequiredDouble(nameof(Minimum)), Minimum);
                WriteChanged(step, nameof(Maximum), ReadRequiredDouble(nameof(Maximum)), Maximum);
            }
        }

        [CategoryOrder("Reference", 1)]
        private sealed class LabColorRangeProperty : RangeProperty
        {
            internal LabColorRangeProperty(VisionPipelineStep step) : base(step)
            {
                ReferenceR = ReadRequiredInt(nameof(ReferenceR));
                ReferenceG = ReadRequiredInt(nameof(ReferenceG));
                ReferenceB = ReadRequiredInt(nameof(ReferenceB));
                ChannelOrder = ReadChannelOrder();
            }

            [PropertyOrder(0), Category("Reference")]
            public int ReferenceR { get; set; }

            [PropertyOrder(1), Category("Reference")]
            public int ReferenceG { get; set; }

            [PropertyOrder(2), Category("Reference")]
            public int ReferenceB { get; set; }

            [PropertyOrder(3), Category("Reference")]
            public LabChannelOrder ChannelOrder { get; set; }

            public override string GetValidationProblem()
            {
                string rangeProblem = base.GetValidationProblem();
                if (rangeProblem != null) { return rangeProblem; }
                if (Minimum < 0) { return Translate("PropertyGrid.LabColorRange.InvalidMinimum"); }
                if (ReferenceR is < 0 or > 255 || ReferenceG is < 0 or > 255 || ReferenceB is < 0 or > 255)
                    return Translate("PropertyGrid.LabColorRange.InvalidReference");
                return ChannelOrder is LabChannelOrder.Bgr or LabChannelOrder.Rgb
                    ? null : Translate("PropertyGrid.HsvRange.InvalidChannelOrder");
            }

            protected override void WriteEdits(VisionPipelineStep step)
            {
                base.WriteEdits(step);
                WriteChanged(step, nameof(ReferenceR), ReadRequiredInt(nameof(ReferenceR)), ReferenceR);
                WriteChanged(step, nameof(ReferenceG), ReadRequiredInt(nameof(ReferenceG)), ReferenceG);
                WriteChanged(step, nameof(ReferenceB), ReadRequiredInt(nameof(ReferenceB)), ReferenceB);
                WriteChanged(step, nameof(ChannelOrder), ReadChannelOrder(), ChannelOrder);
            }

            private LabChannelOrder ReadChannelOrder() => Read(nameof(ChannelOrder))?.Trim().ToUpperInvariant() switch
            {
                "BGR" => LabChannelOrder.Bgr,
                "RGB" => LabChannelOrder.Rgb,
                _ => (LabChannelOrder)(-1)
            };

            public enum LabChannelOrder { Bgr, Rgb }
        }

        [CategoryOrder("Measurement", 1)]
        private sealed class LocalSpotRangeProperty : RangeProperty
        {
            internal LocalSpotRangeProperty(VisionPipelineStep step) : base(step)
            {
                ExclusionRadiusPx = ReadRequiredInt(nameof(ExclusionRadiusPx));
                BackgroundRadiusPx = ReadRequiredInt(nameof(BackgroundRadiusPx));
                MinimumValidNeighbors = ReadRequiredInt(nameof(MinimumValidNeighbors));
                ConvertColorToGray = ReadBool(nameof(ConvertColorToGray));
            }

            [PropertyOrder(0), Category("Measurement")]
            public int ExclusionRadiusPx { get; set; }

            [PropertyOrder(1), Category("Measurement")]
            public int BackgroundRadiusPx { get; set; }

            [PropertyOrder(2), Category("Measurement")]
            public int MinimumValidNeighbors { get; set; }

            [PropertyOrder(3), Category("Measurement")]
            public bool ConvertColorToGray { get; set; }

            public override string GetValidationProblem()
            {
                string rangeProblem = base.GetValidationProblem();
                if (rangeProblem != null) { return rangeProblem; }
                if (ExclusionRadiusPx < 0 || BackgroundRadiusPx <= ExclusionRadiusPx)
                    return Translate("PropertyGrid.LocalSpotRange.InvalidRadii");
                if (MinimumValidNeighbors < 1) { return Translate("PropertyGrid.LocalSpotRange.InvalidNeighbors"); }
                string authoredConversion = Read(nameof(ConvertColorToGray));
                return !ConvertColorToGray && authoredConversion != null && !bool.TryParse(authoredConversion, out _)
                    ? Translate("PropertyGrid.LocalSpotRange.InvalidConversion") : null;
            }

            protected override void WriteEdits(VisionPipelineStep step)
            {
                base.WriteEdits(step);
                WriteChanged(step, nameof(ExclusionRadiusPx), ReadRequiredInt(nameof(ExclusionRadiusPx)), ExclusionRadiusPx);
                WriteChanged(step, nameof(BackgroundRadiusPx), ReadRequiredInt(nameof(BackgroundRadiusPx)), BackgroundRadiusPx);
                WriteChanged(step, nameof(MinimumValidNeighbors), ReadRequiredInt(nameof(MinimumValidNeighbors)), MinimumValidNeighbors);
                WriteChanged(step, nameof(ConvertColorToGray), ReadBool(nameof(ConvertColorToGray)), ConvertColorToGray);
            }
        }

        [CategoryOrder("Step", -1), CategoryOrder("HSV Color Range", 0), CategoryOrder("ROI", 1)]
        private sealed class LegacyHsvProperty : VisionPipelineImportedStepProperty
        {
            private readonly VisionHsvRangeValues initialRange;
            private readonly bool initialUseRoi;
            private readonly string initialRoi;

            public LegacyHsvProperty(VisionPipelineStep step) : base(step)
            {
                // The legacy tool clamps values and reads the canonical key before the underscore alias.
                RangeValues = initialRange = new VisionHsvRangeValues(
                    ReadEndpoint("HueMin", "HUE_MIN", 0, 179), ReadEndpoint("HueMax", "HUE_MAX", 179, 179),
                    ReadEndpoint("SaturationMin", "SATURATION_MIN", 0, 255), ReadEndpoint("SaturationMax", "SATURATION_MAX", 255, 255),
                    ReadEndpoint("ValueMin", "VALUE_MIN", 0, 255), ReadEndpoint("ValueMax", "VALUE_MAX", 255, 255));
                UseRoi = initialUseRoi = ReadBool("USE_ROI");
                Roi = initialRoi = Read("CvROI") ?? string.Empty;
            }

            [PropertyOrder(0), Category("HSV Color Range"), DisplayName("HSV range")]
            public VisionHsvRangeValues RangeValues { get; set; }

            [PropertyOrder(0), Category("ROI"), DisplayName("Use ROI")]
            public bool UseRoi { get; set; }

            [PropertyOrder(1), Category("ROI"), DisplayName("ROI coordinates")]
            [Description("Enter x, y, width and height in input pixels.")]
            public string Roi { get; set; }

            public override string GetValidationProblem()
            {
                if (RangeValues == null || Parse(RangeValues.HueMin) is < 0 or > 179 || Parse(RangeValues.HueMax) is < 0 or > 179)
                    return Translate("PropertyGrid.HsvRange.InvalidHue");
                if (!VisionHsvRangeValues.IsOrderedByteRange(Parse(RangeValues.SaturationMin), Parse(RangeValues.SaturationMax)))
                    return Translate("PropertyGrid.HsvRange.InvalidSaturation");
                if (!VisionHsvRangeValues.IsOrderedByteRange(Parse(RangeValues.ValueMin), Parse(RangeValues.ValueMax)))
                    return Translate("PropertyGrid.HsvRange.InvalidValue");
                return UseRoi && !IsRectangle(Roi, true) ? Translate("PropertyGrid.ColorStatistics.InvalidRoi") : null;
            }

            protected override void WriteEdits(VisionPipelineStep step)
            {
                WriteChanged(step, "HueMin", Parse(initialRange.HueMin), Parse(RangeValues.HueMin), "HUE_MIN");
                WriteChanged(step, "HueMax", Parse(initialRange.HueMax), Parse(RangeValues.HueMax), "HUE_MAX");
                WriteChanged(step, "SaturationMin", Parse(initialRange.SaturationMin), Parse(RangeValues.SaturationMin), "SATURATION_MIN");
                WriteChanged(step, "SaturationMax", Parse(initialRange.SaturationMax), Parse(RangeValues.SaturationMax), "SATURATION_MAX");
                WriteChanged(step, "ValueMin", Parse(initialRange.ValueMin), Parse(RangeValues.ValueMin), "VALUE_MIN");
                WriteChanged(step, "ValueMax", Parse(initialRange.ValueMax), Parse(RangeValues.ValueMax), "VALUE_MAX");
                WriteChanged(step, "USE_ROI", initialUseRoi, UseRoi);
                WriteRoi(step, "CvROI", initialRoi, Roi);
            }

            private string ReadEndpoint(string key, string alias, int fallback, int maximum)
            {
                if (!int.TryParse(Read(key), NumberStyles.Integer, CultureInfo.InvariantCulture, out int value)
                    && !int.TryParse(Read(alias), NumberStyles.Integer, CultureInfo.InvariantCulture, out value))
                    value = fallback;
                return Math.Clamp(value, 0, maximum).ToString(CultureInfo.InvariantCulture);
            }

            private static int Parse(string text) => VisionHsvRangeValues.Parse(text);
        }

        [CategoryOrder("Step", -1), CategoryOrder("Gray Statistics", 0), CategoryOrder("ROI", 1)]
        internal sealed class GrayRegionStatisticsProperty : VisionPipelineImportedStepProperty
        {
            private readonly int initialLow;
            private readonly int initialHigh;
            private readonly bool initialUseRoi;
            private readonly string initialRoi;
            private readonly bool initialConvert;
            private readonly string initialMaskLayer;

            public GrayRegionStatisticsProperty(VisionPipelineStep step, VisionPipelinePropertyContext context) : base(step)
            {
                Context = context;
                initialLow = LowClipThreshold = ReadLimit(nameof(LowClipThreshold), 0);
                initialHigh = HighClipThreshold = ReadLimit(nameof(HighClipThreshold), 255);
                initialUseRoi = UseRoi = ReadBool(nameof(UseRoi));
                initialRoi = Roi = Read(nameof(Roi)) ?? string.Empty;
                initialConvert = ConvertColorToGray = ReadBool(VisionPipelineGrayMeasurement.ConvertColorToGray);
                initialMaskLayer = MaskLayer = Read(VisionPipelineGrayMeasurement.MaskLayerParameter) ?? string.Empty;
            }

            internal VisionPipelinePropertyContext Context { get; set; }

            [PropertyOrder(0), Category("Gray Statistics"), DisplayName("Convert color to grayscale")]
            [Description("Convert an 8-bit BGR or BGRA input to grayscale before measuring.")]
            public bool ConvertColorToGray { get; set; }

            [PropertyOrder(1), Category("Gray Statistics"), DisplayName("Clipping limits")]
            [Description("Set the low and high gray values used to count clipped pixels.")]
            [PropertyEditor(typeof(WpgRangeEditor))]
            [RangeEditor(0, 255, 1, 0, nameof(LowClipThreshold), nameof(HighClipThreshold))]
            public int LowClipThreshold { get; set; }

            [PropertyOrder(2), Category("Gray Statistics"), DisplayName("High clipping limit")]
            public int HighClipThreshold { get; set; }

            [PropertyOrder(3), Category("Gray Statistics"), DisplayName("Mask layer")]
            [Description("Measure only pixels selected by an earlier mask from the same image. Leave blank to measure all pixels in the region.")]
            [TypeConverter(typeof(MaskLayerConverter))]
            public string MaskLayer { get; set; }

            [PropertyOrder(0), Category("ROI"), DisplayName("Use ROI")]
            public bool UseRoi { get; set; }

            [PropertyOrder(1), Category("ROI"), DisplayName("ROI coordinates")]
            [Description("Enter x, y, width and height in input pixels.")]
            public string Roi { get; set; }

            internal IEnumerable<string> GetMaskLayerChoices() => Context.GetCompatibleMaskLayers(EffectiveInputLayer);

            public override string GetValidationProblem()
            {
                if (LowClipThreshold < 0 || LowClipThreshold >= HighClipThreshold || HighClipThreshold > 255)
                    return Translate("PropertyGrid.ColorStatistics.InvalidClipLimits");
                if (!IsRectangle(Roi, UseRoi)) { return Translate("PropertyGrid.ColorStatistics.InvalidRoi"); }
                return string.IsNullOrWhiteSpace(MaskLayer) ? null : Context.GetMaskSourceError(Capture());
            }

            protected override void WriteEdits(VisionPipelineStep step)
            {
                WriteChanged(step, nameof(LowClipThreshold), initialLow, LowClipThreshold);
                WriteChanged(step, nameof(HighClipThreshold), initialHigh, HighClipThreshold);
                WriteChanged(step, nameof(UseRoi), initialUseRoi, UseRoi);
                WriteRoi(step, nameof(Roi), initialRoi, Roi);
                WriteChanged(step, VisionPipelineGrayMeasurement.ConvertColorToGray, initialConvert, ConvertColorToGray);
                WriteChanged(step, VisionPipelineGrayMeasurement.MaskLayerParameter, initialMaskLayer, MaskLayer ?? string.Empty);
            }

            private int ReadLimit(string name, int fallback)
            {
                string text = Read(name);
                return text == null ? fallback : VisionHsvRangeValues.Parse(text);
            }
        }
    }
}
