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
    internal abstract class VisionPipelineImportedStepProperty : IPipelineStepMetadata, IVisionPipelineEditValidation
    {
        private readonly VisionPipelineStep original;

        protected VisionPipelineImportedStepProperty(VisionPipelineStep step)
        {
            original = VisionPipelineStepEditService.CopyStep(step);
            PipelineStepName = step.Name;
            Enabled = step.Enabled;
            InputLayer = step.InputLayer;
            OutputLayer = step.OutputLayer;
            UseAcceptance = step.UseAcceptance;
            ExpectedSuccess = step.ExpectedSuccess;
            MaxElapsedMilliseconds = step.MaxElapsedMilliseconds;
            RequiredMessageText = step.RequiredMessageText;
            AcceptanceMetricName = step.AcceptanceMetricName;
            UseAcceptanceMetricMinimum = step.UseAcceptanceMetricMinimum;
            AcceptanceMetricMinimum = step.AcceptanceMetricMinimum;
            UseAcceptanceMetricMaximum = step.UseAcceptanceMetricMaximum;
            AcceptanceMetricMaximum = step.AcceptanceMetricMaximum;
        }

        [PropertyOrder(-3), Category("Step"), DisplayName("Step Name")]
        public string PipelineStepName { get; set; }

        [PropertyOrder(-2), Category("Step"), DisplayName("Input Layer")]
        [TypeConverter(typeof(PipelineLayerNameConverter))]
        public string InputLayer { get; set; }

        [PropertyOrder(-1), Category("Step"), DisplayName("Output Layer")]
        [TypeConverter(typeof(PipelineLayerNameConverter))]
        public string OutputLayer { get; set; }

        [PropertyOrder(0), Category("Step"), DisplayName("Enabled")]
        public bool Enabled { get; set; }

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

        protected string EffectiveInputLayer => string.IsNullOrWhiteSpace(InputLayer) ? original.InputLayer : InputLayer;

        public VisionPipelineStep Capture()
        {
            var step = VisionPipelineStepEditService.CopyStep(original);
            step.Name = string.IsNullOrWhiteSpace(PipelineStepName) ? original.Name : PipelineStepName;
            step.InputLayer = EffectiveInputLayer;
            step.OutputLayer = string.IsNullOrWhiteSpace(OutputLayer) ? original.OutputLayer : OutputLayer;
            step.Enabled = Enabled;
            step.UseAcceptance = UseAcceptance;
            step.ExpectedSuccess = ExpectedSuccess;
            step.MaxElapsedMilliseconds = MaxElapsedMilliseconds;
            step.RequiredMessageText = RequiredMessageText;
            step.AcceptanceMetricName = AcceptanceMetricName;
            step.UseAcceptanceMetricMinimum = UseAcceptanceMetricMinimum;
            step.AcceptanceMetricMinimum = AcceptanceMetricMinimum;
            step.UseAcceptanceMetricMaximum = UseAcceptanceMetricMaximum;
            step.AcceptanceMetricMaximum = AcceptanceMetricMaximum;
            WriteEdits(step);
            return step;
        }

        protected abstract void WriteEdits(VisionPipelineStep step);

        protected string Read(string parameter)
        {
            string key = Find(parameter);
            return key == null ? null : original.Parameters[key];
        }

        protected int ReadRequiredInt(string parameter) =>
            int.TryParse(Read(parameter), NumberStyles.Integer, CultureInfo.InvariantCulture, out int value) ? value : -1;

        protected double ReadRequiredDouble(string parameter) =>
            double.TryParse(Read(parameter), NumberStyles.Float, CultureInfo.InvariantCulture, out double value) ? value : double.NaN;

        protected bool ReadBool(string parameter) => bool.TryParse(Read(parameter), out bool value) && value;

        protected void WriteChanged<T>(VisionPipelineStep step, string parameter, T before, T after, string alias = null)
        {
            if (Equals(before, after)) { return; }
            string key = Find(parameter) ?? Find(alias) ?? parameter;
            step.Parameters[key] = Convert.ToString(after, CultureInfo.InvariantCulture);
        }

        protected void WriteRoi(VisionPipelineStep step, string parameter, string before, string after)
        {
            if (string.IsNullOrWhiteSpace(after))
            {
                if (!string.Equals(before, after, StringComparison.Ordinal) && Find(parameter) is string key)
                    step.Parameters.Remove(key);
            }
            else
            {
                WriteChanged(step, parameter, before, after);
            }
        }

        private string Find(string parameter) => parameter == null ? null : original.Parameters.Keys.FirstOrDefault(
            key => string.Equals(key, parameter, StringComparison.OrdinalIgnoreCase));

        protected static string Translate(string key) => OpenVisionLanguageService.T(key);

        protected static bool IsRectangle(string text, bool requireArea)
        {
            if (string.IsNullOrWhiteSpace(text)) { return !requireArea; }
            string[] parts = text.Split(',');
            if (parts.Length != 4) { return false; }

            int[] values = new int[4];
            for (int i = 0; i < values.Length; i++)
            {
                if (!int.TryParse(parts[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out values[i]))
                    return false;
            }

            return !requireArea || (values[0] >= 0 && values[1] >= 0 && values[2] > 0 && values[3] > 0);
        }
    }
}
