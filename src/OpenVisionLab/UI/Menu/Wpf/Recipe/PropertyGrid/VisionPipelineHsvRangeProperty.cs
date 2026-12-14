using OpenVisionLab.Vision2D;
using OpenVisionLab.Vision2D.Pipeline;
using OpenVisionLab.Vision2D.Property;
using System;
using System.ComponentModel;
using System.Globalization;
using System.Windows.Controls.WpfPropertyGrid;
using static OpenVisionLab.VisionPipelineStepPropertyMapper;

namespace OpenVisionLab
{
    [CategoryOrder("Step", -1)]
    [CategoryOrder("HSV Color Range", 0)]
    [CategoryOrder("Acceptance", 20)]
    internal sealed class VisionPipelineHsvRangeProperty : IPipelineStepMetadata, IVisionPipelineEditValidation
    {
        private readonly VisionPipelineStep original;
        private readonly HsvRangeToolProperty initial;

        public VisionPipelineHsvRangeProperty(VisionPipelineStep step)
        {
            original = VisionPipelineStepEditService.CopyStep(step);
            initial = new HsvRangeToolProperty
            {
                ChannelOrder = GetEnum(step.Parameters, nameof(ChannelOrder), ImageChannelOrder.Bgr),
                HueMin = GetInt(step.Parameters, nameof(HueMin), 0),
                HueMax = GetInt(step.Parameters, nameof(HueMax), 179),
                SaturationMin = GetInt(step.Parameters, nameof(SaturationMin), 0),
                SaturationMax = GetInt(step.Parameters, nameof(SaturationMax), 255),
                ValueMin = GetInt(step.Parameters, nameof(ValueMin), 0),
                ValueMax = GetInt(step.Parameters, nameof(ValueMax), 255)
            };
            ChannelOrder = (HsvChannelOrder)initial.ChannelOrder;
            RangeValues = new VisionHsvRangeValues(
                Format(initial.HueMin), Format(initial.HueMax),
                Format(initial.SaturationMin), Format(initial.SaturationMax),
                Format(initial.ValueMin), Format(initial.ValueMax));
            PipelineStepName = step.Name;
            InputLayer = step.InputLayer;
            OutputLayer = step.OutputLayer;
        }

        [PropertyOrder(-3)]
        [Category("Step")]
        [DisplayName("Step Name")]
        public string PipelineStepName { get; set; }

        [PropertyOrder(-2)]
        [Category("Step")]
        [DisplayName("Input Layer")]
        [TypeConverter(typeof(PipelineLayerNameConverter))]
        public string InputLayer { get; set; }

        [PropertyOrder(-1)]
        [Category("Step")]
        [DisplayName("Output Layer")]
        [TypeConverter(typeof(PipelineLayerNameConverter))]
        public string OutputLayer { get; set; }

        [PropertyOrder(0)]
        [Category("Step")]
        [DisplayName("Channel order")]
        [Description("Choose the order of the three channels in the input image.")]
        public HsvChannelOrder ChannelOrder { get; set; }

        [PropertyOrder(1)]
        [Category("HSV Color Range")]
        [DisplayName("HSV range")]
        public VisionHsvRangeValues RangeValues { get; set; }

        [Browsable(false)]
        public int HueMin
        {
            get => VisionHsvRangeValues.Parse(RangeValues.HueMin);
            set => RangeValues = RangeValues with { HueMin = Format(value) };
        }

        [Browsable(false)]
        public int HueMax
        {
            get => VisionHsvRangeValues.Parse(RangeValues.HueMax);
            set => RangeValues = RangeValues with { HueMax = Format(value) };
        }

        [Browsable(false)]
        public int SaturationMin
        {
            get => VisionHsvRangeValues.Parse(RangeValues.SaturationMin);
            set => RangeValues = RangeValues with { SaturationMin = Format(value) };
        }

        [Browsable(false)]
        public int SaturationMax
        {
            get => VisionHsvRangeValues.Parse(RangeValues.SaturationMax);
            set => RangeValues = RangeValues with { SaturationMax = Format(value) };
        }

        [Browsable(false)]
        public int ValueMin
        {
            get => VisionHsvRangeValues.Parse(RangeValues.ValueMin);
            set => RangeValues = RangeValues with { ValueMin = Format(value) };
        }

        [Browsable(false)]
        public int ValueMax
        {
            get => VisionHsvRangeValues.Parse(RangeValues.ValueMax);
            set => RangeValues = RangeValues with { ValueMax = Format(value) };
        }

        // The standard step mapper carries these values through unchanged.
        [Browsable(false)]
        public bool Enabled { get; set; }
        [Browsable(false)]
        public bool UseAcceptance { get; set; }
        [Browsable(false)]
        public bool ExpectedSuccess { get; set; }
        [Browsable(false)]
        public double MaxElapsedMilliseconds { get; set; }
        [Browsable(false)]
        public string RequiredMessageText { get; set; }
        [Browsable(false)]
        public string AcceptanceMetricName { get; set; }
        [Browsable(false)]
        public bool UseAcceptanceMetricMinimum { get; set; }
        [Browsable(false)]
        public double AcceptanceMetricMinimum { get; set; }
        [Browsable(false)]
        public bool UseAcceptanceMetricMaximum { get; set; }
        [Browsable(false)]
        public double AcceptanceMetricMaximum { get; set; }

        public string GetValidationProblem()
        {
            if (ChannelOrder is not (HsvChannelOrder.Bgr or HsvChannelOrder.Rgb))
                return OpenVisionLanguageService.T("PropertyGrid.HsvRange.InvalidChannelOrder");
            if (HueMin is < 0 or > 179 || HueMax is < 0 or > 179)
                return OpenVisionLanguageService.T("PropertyGrid.HsvRange.InvalidHue");
            if (!VisionHsvRangeValues.IsOrderedByteRange(SaturationMin, SaturationMax))
                return OpenVisionLanguageService.T("PropertyGrid.HsvRange.InvalidSaturation");
            if (!VisionHsvRangeValues.IsOrderedByteRange(ValueMin, ValueMax))
                return OpenVisionLanguageService.T("PropertyGrid.HsvRange.InvalidValue");
            return null;
        }

        public VisionPipelineStep Capture(string inputLayer, string outputLayer)
        {
            if (GetValidationProblem() != null) { return null; }

            var step = VisionPipelineStepEditService.CopyStep(original);
            step.Name = string.IsNullOrWhiteSpace(PipelineStepName) ? original.Name : PipelineStepName;
            step.InputLayer = inputLayer;
            step.OutputLayer = outputLayer;

            // Keep unedited XML values, omitted defaults and unknown parameters byte-for-byte at the value level.
            if ((ImageChannelOrder)ChannelOrder != initial.ChannelOrder)
                step.Parameters[nameof(ChannelOrder)] = ((ImageChannelOrder)ChannelOrder).ToString();
            WriteChanged(nameof(HueMin), HueMin, initial.HueMin);
            WriteChanged(nameof(HueMax), HueMax, initial.HueMax);
            WriteChanged(nameof(SaturationMin), SaturationMin, initial.SaturationMin);
            WriteChanged(nameof(SaturationMax), SaturationMax, initial.SaturationMax);
            WriteChanged(nameof(ValueMin), ValueMin, initial.ValueMin);
            WriteChanged(nameof(ValueMax), ValueMax, initial.ValueMax);
            return step;

            void WriteChanged(string key, int value, int initialValue)
            {
                if (value != initialValue)
                    step.Parameters[key] = value.ToString(CultureInfo.InvariantCulture);
            }
        }

        private static string Format(int value) => value.ToString(CultureInfo.InvariantCulture);

        public enum HsvChannelOrder
        {
            Bgr = (int)ImageChannelOrder.Bgr,
            Rgb = (int)ImageChannelOrder.Rgb
        }
    }
    internal sealed record VisionHsvRangeValues(
        string HueMin, string HueMax, string SaturationMin, string SaturationMax, string ValueMin, string ValueMax)
    {
        internal static int Parse(string value) => int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed)
            ? parsed
            : int.MinValue;

        internal static bool IsOrderedByteRange(int minimum, int maximum) =>
            minimum >= 0 && minimum <= maximum && maximum <= 255;
    }
}
