using OpenVisionLab.Vision2D.Pipeline;
using System;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Windows.Controls.WpfPropertyGrid;
using static OpenVisionLab.PropertyGridEditorFactory;
using static OpenVisionLab.VisionPipelineStepPropertyMapper;

namespace OpenVisionLab
{
    internal abstract class VisionPipelineImportedRoiProperty : IPipelineStepMetadata, IVisionPipelineEditValidation
    {
        protected VisionPipelineStep Original { get; }

        protected VisionPipelineImportedRoiProperty(VisionPipelineStep step)
        {
            Original = VisionPipelineStepEditService.CopyStep(step);
            PipelineStepName = step.Name;
            InputLayer = step.InputLayer;
            OutputLayer = step.OutputLayer;
            Enabled = step.Enabled;
            USE_ROI = GetBool(Original.Parameters, nameof(USE_ROI), false);
            CvROI = GetString(Original.Parameters, nameof(CvROI), string.Empty);
        }

        [PropertyOrder(-3), Category("Step")]
        public string PipelineStepName { get; set; }
        [PropertyOrder(-2), Category("Step"), TypeConverter(typeof(PipelineLayerNameConverter))]
        public string InputLayer { get; set; }
        [PropertyOrder(-1), Category("Step"), TypeConverter(typeof(PipelineLayerNameConverter))]
        public string OutputLayer { get; set; }
        [PropertyOrder(0), Category("Step")]
        public bool Enabled { get; set; }
        [PropertyOrder(0), Category("ROI")]
        public bool USE_ROI { get; set; }
        [PropertyOrder(1), Category("ROI")]
        public string CvROI { get; set; }

        [Browsable(false)] public bool UseAcceptance { get; set; }
        [Browsable(false)] public bool ExpectedSuccess { get; set; }
        [Browsable(false)] public double MaxElapsedMilliseconds { get; set; }
        [Browsable(false)] public string RequiredMessageText { get; set; }
        [Browsable(false)] public string AcceptanceMetricName { get; set; }
        [Browsable(false)] public bool UseAcceptanceMetricMinimum { get; set; }
        [Browsable(false)] public double AcceptanceMetricMinimum { get; set; }
        [Browsable(false)] public bool UseAcceptanceMetricMaximum { get; set; }
        [Browsable(false)] public double AcceptanceMetricMaximum { get; set; }

        public abstract string GetValidationProblem();

        internal VisionPipelineStep Capture()
        {
            VisionPipelineStep step = VisionPipelineStepEditService.CopyStep(Original);
            step.Name = string.IsNullOrWhiteSpace(PipelineStepName) ? Original.Name : PipelineStepName;
            step.InputLayer = string.IsNullOrWhiteSpace(InputLayer) ? Original.InputLayer : InputLayer;
            step.OutputLayer = string.IsNullOrWhiteSpace(OutputLayer) ? Original.OutputLayer : OutputLayer;
            step.Enabled = Enabled;
            WriteEdits(step);
            WriteEdit(step, nameof(USE_ROI), USE_ROI, GetBool(Original.Parameters, nameof(USE_ROI), false));
            WriteEdit(step, nameof(CvROI), CvROI?.Trim() ?? string.Empty, GetString(Original.Parameters, nameof(CvROI), string.Empty).Trim());
            return step;
        }

        protected abstract void WriteEdits(VisionPipelineStep step);

        protected static void WriteEdit<T>(VisionPipelineStep step, string key, T value, T baseline)
        {
            if (Equals(value, baseline)) { return; }
            string authoredKey = step.Parameters.Keys.FirstOrDefault(candidate => string.Equals(candidate, key, StringComparison.OrdinalIgnoreCase));
            if (value is string text && text.Length == 0)
            {
                if (authoredKey != null) { step.Parameters.Remove(authoredKey); }
                return;
            }
            step.Parameters[authoredKey ?? key] = Convert.ToString(value, CultureInfo.InvariantCulture);
        }
    }
}
