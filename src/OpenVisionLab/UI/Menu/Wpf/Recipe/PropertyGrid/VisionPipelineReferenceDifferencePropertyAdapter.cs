using OpenVisionLab.Vision2D.Pipeline;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.IO;
using System.Windows.Controls.WpfPropertyGrid;
using static OpenVisionLab.PropertyGridEditorFactory;

namespace OpenVisionLab
{
    internal static class VisionPipelineReferenceDifferencePropertyAdapter
    {
        private const string OutputDifferenceKey = VisionPipelineStepParameterSchema.ReferenceDifferenceOutputDifferenceParameter;
        private const string IntermediateKey = "ReferenceIntermediate";
        public static bool TryCreateProperty(
            VisionPipelineStep step,
            string name,
            out object property)
        {
            property = null;
            if (step == null
                || !string.Equals(
                    NormalizeToolType(step.ToolType),
                    "referencedifference",
                    StringComparison.Ordinal))
            {
                return false;
            }

            var editor = AttachStepMetadata(
                new ReferenceDifferenceProperty
                {
                    ReferencePath1 = GetString(step.Parameters, "ReferencePath1", GetReferencePath(step.Parameters, 0)),
                    ReferencePath2 = GetString(step.Parameters, "ReferencePath2", GetReferencePath(step.Parameters, 1)),
                    ReferencePath3 = GetString(step.Parameters, "ReferencePath3", GetReferencePath(step.Parameters, 2)),
                    ReferencePath4 = GetString(step.Parameters, "ReferencePath4", GetReferencePath(step.Parameters, 3)),
                    DifferenceThreshold = GetInt(step.Parameters, "DifferenceThreshold", 35),
                    MinimumDefectArea = GetInt(step.Parameters, "MinimumDefectArea", 80),
                    MaximumDefectArea = GetInt(step.Parameters, "MaximumDefectArea", 20000),
                    MorphologyKernel = GetInt(step.Parameters, "MorphologyKernel", 3),
                    IgnoreBorder = GetInt(step.Parameters, "IgnoreBorder", 8),
                    OrbFeatures = GetInt(step.Parameters, "OrbFeatures", 1600),
                    MatchRatio = GetDouble(step.Parameters, "MatchRatio", 0.75),
                    MinimumInliers = GetInt(step.Parameters, "MinimumInliers", 12),
                    RansacThreshold = GetDouble(step.Parameters, "RansacThreshold", 3.0),
                    ReferenceIntermediateValue = GetValue(step.Parameters, IntermediateKey),
                    OutputDifference = bool.TryParse(GetValue(step.Parameters, OutputDifferenceKey), out bool outputDifference) && outputDifference
                },
                name,
                step.InputLayer,
                step.OutputLayer);
            editor.SetBaseline(step);
            property = editor;
            return true;
        }

        public static bool TryCreateStep(
            object property,
            string inputLayer,
            string outputLayer,
            out VisionPipelineStep step)
        {
            if (property is ReferenceDifferenceProperty referenceDifference && referenceDifference.GetValidationProblem() == null)
            {
                step = referenceDifference.ToStep(inputLayer, outputLayer);
                return true;
            }
            step = null;
            return false;
        }

        public static bool IsProperty(object property) => property is ReferenceDifferenceProperty;

        internal const string IntermediateModeProperty = nameof(ReferenceDifferenceProperty.ReferenceIntermediateMode);

        internal static string[] GetIntermediateModes() => Enum.GetValues<ReferenceIntermediate>().Select(IntermediateLabel).ToArray();

        internal static bool IsIntermediateModeProperty(object property, string name) =>
            property is ReferenceDifferenceProperty && name == IntermediateModeProperty;

        internal static bool IsParameterVisible(object property, string name) =>
            property is not ReferenceDifferenceProperty editor || editor.UsesComparisonOutput || name is not (
                nameof(ReferenceDifferenceProperty.OutputDifference) or nameof(ReferenceDifferenceProperty.DifferenceThreshold)
                or nameof(ReferenceDifferenceProperty.MinimumDefectArea) or nameof(ReferenceDifferenceProperty.MaximumDefectArea)
                or nameof(ReferenceDifferenceProperty.MorphologyKernel));

        private static string IntermediateLabel(ReferenceIntermediate mode) =>
            OpenVisionLanguageService.T("Workbench.ReferenceDifference.Intermediate." + mode);

        internal static void SetDraftMode(object property)
        {
            if (property is ReferenceDifferenceProperty referenceDifference) { referenceDifference.IsDraft = true; }
        }

        private static T AttachStepMetadata<T>(
            T property,
            string name,
            string inputLayer,
            string outputLayer)
            where T : VisionPipelineStepPropertyMapper.IPipelineStepMetadata
        {
            property.PipelineStepName = string.IsNullOrWhiteSpace(name)
                ? property.PipelineStepName
                : name;
            property.InputLayer = string.IsNullOrWhiteSpace(inputLayer) ? "Main" : inputLayer;
            property.OutputLayer = string.IsNullOrWhiteSpace(outputLayer)
                ? "Pipeline_Output"
                : outputLayer;
            return property;
        }

        private static string NormalizeToolType(string toolType)
        {
            string value = (toolType ?? string.Empty).Trim();
            if (value.EndsWith("Tool", StringComparison.OrdinalIgnoreCase))
            {
                value = value.Substring(0, value.Length - 4);
            }

            return value.Replace(" ", string.Empty)
                .Replace("_", string.Empty)
                .ToLowerInvariant();
        }

        private static string GetReferencePath(
            IDictionary<string, string> parameters,
            int index)
        {
            string[] paths = GetString(parameters, "ReferencePaths", string.Empty)
                .Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
            return index >= 0 && index < paths.Length ? paths[index].Trim() : string.Empty;
        }

        private static string GetString(
            IDictionary<string, string> parameters,
            string key,
            string defaultValue)
        {
            string value = GetValue(parameters, key);
            return string.IsNullOrWhiteSpace(value) ? defaultValue : value;
        }

        private static int GetInt(
            IDictionary<string, string> parameters,
            string key,
            int defaultValue)
        {
            return int.TryParse(
                GetValue(parameters, key),
                NumberStyles.Integer,
                CultureInfo.InvariantCulture,
                out int result)
                    ? result
                    : defaultValue;
        }

        private static double GetDouble(
            IDictionary<string, string> parameters,
            string key,
            double defaultValue)
        {
            return double.TryParse(
                GetValue(parameters, key),
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out double result)
                    ? result
                    : defaultValue;
        }

        private static string GetValue(
            IDictionary<string, string> parameters,
            string key)
        {
            if (parameters == null || string.IsNullOrWhiteSpace(key))
            {
                return null;
            }

            foreach (KeyValuePair<string, string> item in parameters)
            {
                if (string.Equals(item.Key, key, StringComparison.OrdinalIgnoreCase))
                {
                    return item.Value;
                }
            }

            return null;
        }

        private static void AddParameter(
            IDictionary<string, string> parameters,
            string key,
            object value)
        {
            parameters[key] =
                Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty;
        }

        [CategoryOrder("Step", -1)]
        [CategoryOrder("Reference", 0)]
        [CategoryOrder("Output", 1)]
        [CategoryOrder("Defect", 2)]
        [CategoryOrder("Registration", 3)]
        [CategoryOrder("Acceptance", 20)]
        private sealed class ReferenceDifferenceProperty :
            VisionPipelineStepPropertyMapper.IPipelineStepMetadata, IVisionPipelineEditValidation
        {
            private VisionPipelineStep original;
            private string originalEditorName;
            private Dictionary<string, string> originalSettings;
            private string[] originalPaths;

            internal bool IsDraft { get; set; }
            internal string ReferenceIntermediateValue { get; set; }
            internal bool UsesComparisonOutput => VisionPipelineReferenceDifferenceTool.TryReadOutput(ReferenceIntermediateValue, out var output)
                && output == ReferenceIntermediate.None;

            internal void SetBaseline(VisionPipelineStep step)
            {
                original = VisionPipelineStepEditService.CopyStep(step);
                originalEditorName = PipelineStepName;
                originalSettings = CaptureSettings();
                originalPaths = GetPaths();
            }

            public string GetValidationProblem()
            {
                if (!IsDraft) { return null; }
                if (!VisionPipelineReferenceDifferenceTool.TryReadOutput(ReferenceIntermediateValue, out _))
                {
                    return OpenVisionLanguageService.T("Workbench.ReferenceDifference.InvalidIntermediate");
                }
                if (string.IsNullOrWhiteSpace(ReferencePath1))
                {
                    return OpenVisionLanguageService.T("Workbench.ReferenceDifference.DraftRequiredReference");
                }
                string[] paths = GetPaths();
                for (int index = 0; index < paths.Length; index++)
                {
                    if (!string.IsNullOrWhiteSpace(paths[index]) && !File.Exists(paths[index].Trim()))
                    {
                        return string.Format(CultureInfo.CurrentCulture,
                            OpenVisionLanguageService.T("Workbench.ReferenceDifference.DraftMissingReference"), index + 1);
                    }
                }
                if (UsesComparisonOutput && (DifferenceThreshold is < 0 or > 255 || MinimumDefectArea <= 0 || MaximumDefectArea < MinimumDefectArea))
                {
                    return OpenVisionLanguageService.T("Workbench.ReferenceDifference.DraftDefectLimits");
                }
                if ((UsesComparisonOutput && (MorphologyKernel is < 1 or > 31 || MorphologyKernel % 2 == 0)) || IgnoreBorder is < 0 or > 64)
                {
                    return OpenVisionLanguageService.T("Workbench.ReferenceDifference.DraftKernelBorder");
                }
                if (OrbFeatures < 300 || !double.IsFinite(MatchRatio) || MatchRatio is < 0.4 or > 0.95
                    || MinimumInliers < 6 || !double.IsFinite(RansacThreshold) || RansacThreshold < 0.5)
                {
                    return OpenVisionLanguageService.T("Workbench.ReferenceDifference.DraftRegistration");
                }
                return null;
            }

            internal VisionPipelineStep ToStep(string inputLayer, string outputLayer)
            {
                VisionPipelineStep step = VisionPipelineStepEditService.CopyStep(original);
                if (!string.Equals(PipelineStepName, originalEditorName, StringComparison.Ordinal)
                    && !string.IsNullOrWhiteSpace(PipelineStepName))
                {
                    step.Name = PipelineStepName;
                }
                string originalInput = string.IsNullOrWhiteSpace(original.InputLayer) ? "Main" : original.InputLayer;
                string originalOutput = string.IsNullOrWhiteSpace(original.OutputLayer) ? "Pipeline_Output" : original.OutputLayer;
                if (!string.Equals(inputLayer, originalInput, StringComparison.Ordinal)) { step.InputLayer = inputLayer; }
                if (!string.Equals(outputLayer, originalOutput, StringComparison.Ordinal)) { step.OutputLayer = outputLayer; }

                foreach (KeyValuePair<string, string> setting in CaptureSettings())
                {
                    if (IsDraft || setting.Value != originalSettings[setting.Key])
                    {
                        step.Parameters[FindKey(step.Parameters, setting.Key) ?? setting.Key] = setting.Value;
                    }
                }

                string intermediateKey = FindKey(step.Parameters, IntermediateKey);
                if (!string.Equals(ReferenceIntermediateValue, GetValue(original.Parameters, IntermediateKey), StringComparison.Ordinal))
                {
                    if (ReferenceIntermediateValue == null)
                    {
                        if (intermediateKey != null) { step.Parameters.Remove(intermediateKey); }
                    }
                    else
                    {
                        step.Parameters[intermediateKey ?? IntermediateKey] = ReferenceIntermediateValue;
                    }
                }

                WritePaths(step);
                return step;
            }

            private string[] GetPaths() => new[] { ReferencePath1, ReferencePath2, ReferencePath3, ReferencePath4 };

            private void WritePaths(VisionPipelineStep step)
            {
                string legacyKey = FindKey(original.Parameters, "ReferencePaths");
                string[] parts = legacyKey == null ? Array.Empty<string>() : (original.Parameters[legacyKey] ?? string.Empty).Split(';');
                int[] slots = Enumerable.Range(0, parts.Length).Where(index => parts[index].Length != 0).ToArray();
                string[] paths = GetPaths();
                for (int index = 0; index < paths.Length; index++)
                {
                    if (!IsDraft && string.Equals(paths[index], originalPaths[index], StringComparison.Ordinal)) { continue; }

                    string key = "ReferencePath" + (index + 1).ToString(CultureInfo.InvariantCulture);
                    string value = paths[index]?.Trim() ?? string.Empty;
                    string existingKey = FindKey(original.Parameters, key);
                    if (index < slots.Length && string.IsNullOrWhiteSpace(GetValue(original.Parameters, key)))
                    {
                        // Keep a legacy slot in its original list unless a literal semicolon requires an indexed field.
                        bool needsIndexedPath = value.Contains(';');
                        parts[slots[index]] = needsIndexedPath ? string.Empty : value;
                        if (!needsIndexedPath) { continue; }
                    }
                    if (existingKey != null || value.Length > 0) { step.Parameters[existingKey ?? key] = value; }
                }
                if (legacyKey != null) { step.Parameters[legacyKey] = string.Join(";", parts); }
            }

            private static string FindKey(IDictionary<string, string> parameters, string key) =>
                parameters.Keys.FirstOrDefault(candidate => string.Equals(candidate, key, StringComparison.OrdinalIgnoreCase));

            private Dictionary<string, string> CaptureSettings()
            {
                var parameters = new Dictionary<string, string>();
                AddParameter(parameters, "DifferenceThreshold", DifferenceThreshold);
                AddParameter(parameters, "MinimumDefectArea", MinimumDefectArea);
                AddParameter(parameters, "MaximumDefectArea", MaximumDefectArea);
                AddParameter(parameters, "MorphologyKernel", MorphologyKernel);
                AddParameter(parameters, "IgnoreBorder", IgnoreBorder);
                AddParameter(parameters, "OrbFeatures", OrbFeatures);
                AddParameter(parameters, "MatchRatio", MatchRatio);
                AddParameter(parameters, "MinimumInliers", MinimumInliers);
                AddParameter(parameters, "RansacThreshold", RansacThreshold);
                AddParameter(parameters, OutputDifferenceKey, OutputDifference);
                return parameters;
            }
            [PropertyOrder(-3)]
            [Category("Step")]
            [DisplayName("Step Name")]
            public string NAME { get; set; } = "ReferenceDifference";

            [Browsable(false)]
            public string PipelineStepName
            {
                get => NAME;
                set => NAME = value;
            }

            [PropertyOrder(-2)]
            [Category("Step")]
            [DisplayName("Input Layer")]
            [TypeConverter(typeof(VisionPipelineStepPropertyMapper.PipelineLayerNameConverter))]
            public string InputLayer { get; set; } = "Main";

            [PropertyOrder(-1)]
            [Category("Step")]
            [DisplayName("Output Layer")]
            [TypeConverter(typeof(VisionPipelineStepPropertyMapper.PipelineLayerNameConverter))]
            public string OutputLayer { get; set; } = "ReferenceDifference_Output";

            [PropertyOrder(0)]
            [Category("Step")]
            [DisplayName("Enabled")]
            public bool Enabled { get; set; } = true;

            [PropertyOrder(0)]
            [Category("Reference")]
            [DisplayName("Reference Path 1")]
            [PropertyEditor(typeof(WpgReferenceImagePathEditor))]
            [Description("Required approved Good reference image. Preview/Run remains an explicit user action.")]
            public string ReferencePath1 { get; set; } = string.Empty;

            [PropertyOrder(1)]
            [Category("Reference")]
            [DisplayName("Reference Path 2")]
            [PropertyEditor(typeof(WpgReferenceImagePathEditor))]
            public string ReferencePath2 { get; set; } = string.Empty;

            [PropertyOrder(2)]
            [Category("Reference")]
            [DisplayName("Reference Path 3")]
            [PropertyEditor(typeof(WpgReferenceImagePathEditor))]
            public string ReferencePath3 { get; set; } = string.Empty;

            [PropertyOrder(3)]
            [Category("Reference")]
            [DisplayName("Reference Path 4")]
            [PropertyEditor(typeof(WpgReferenceImagePathEditor))]
            public string ReferencePath4 { get; set; } = string.Empty;

            [PropertyOrder(4)]
            [Category("Reference")]
            [DisplayName("Output difference image")]
            public bool OutputDifference { get; set; }

            [PropertyOrder(0)]
            [Category("Output")]
            [DisplayName("Reference output")]
            public string ReferenceIntermediateMode
            {
                get => VisionPipelineReferenceDifferenceTool.TryReadOutput(ReferenceIntermediateValue, out var mode)
                    ? IntermediateLabel(mode) : ReferenceIntermediateValue;
                set
                {
                    foreach (var mode in Enum.GetValues<ReferenceIntermediate>())
                    {
                        if (!string.Equals(value, IntermediateLabel(mode), StringComparison.Ordinal)
                            && !string.Equals(value, mode.ToString(), StringComparison.OrdinalIgnoreCase)) { continue; }
                        if (!VisionPipelineReferenceDifferenceTool.TryReadOutput(ReferenceIntermediateValue, out var previous) || previous != mode)
                        {
                            ReferenceIntermediateValue = mode == ReferenceIntermediate.None ? null : mode.ToString();
                        }
                        return;
                    }
                }
            }

            [PropertyOrder(0)]
            [Category("Defect")]
            [DisplayName("Difference Threshold")]
            public int DifferenceThreshold { get; set; } = 35;

            [PropertyOrder(1)]
            [Category("Defect")]
            [DisplayName("Minimum Defect Area")]
            public int MinimumDefectArea { get; set; } = 80;

            [PropertyOrder(2)]
            [Category("Defect")]
            [DisplayName("Maximum Defect Area")]
            public int MaximumDefectArea { get; set; } = 20000;

            [PropertyOrder(3)]
            [Category("Defect")]
            [DisplayName("Morphology Kernel")]
            public int MorphologyKernel { get; set; } = 3;

            [PropertyOrder(-1)]
            [Category("Registration")]
            [DisplayName("Ignore Border")]
            public int IgnoreBorder { get; set; } = 8;

            [PropertyOrder(0)]
            [Category("Registration")]
            [DisplayName("ORB Features")]
            public int OrbFeatures { get; set; } = 1600;

            [PropertyOrder(1)]
            [Category("Registration")]
            [DisplayName("Match Ratio")]
            public double MatchRatio { get; set; } = 0.75;

            [PropertyOrder(2)]
            [Category("Registration")]
            [DisplayName("Minimum Inliers")]
            public int MinimumInliers { get; set; } = 12;

            [PropertyOrder(3)]
            [Category("Registration")]
            [DisplayName("RANSAC Threshold")]
            public double RansacThreshold { get; set; } = 3.0;

            [PropertyOrder(1)]
            [Category("Acceptance")]
            [DisplayName("Use Acceptance")]
            public bool UseAcceptance { get; set; }

            [PropertyOrder(2)]
            [Category("Acceptance")]
            [DisplayName("Expected Success")]
            public bool ExpectedSuccess { get; set; } = true;

            [PropertyOrder(3)]
            [Category("Acceptance")]
            [DisplayName("Max Elapsed (ms)")]
            public double MaxElapsedMilliseconds { get; set; }

            [PropertyOrder(4)]
            [Category("Acceptance")]
            [DisplayName("Required Message")]
            public string RequiredMessageText { get; set; } = string.Empty;

            [PropertyOrder(5)]
            [Category("Acceptance")]
            [DisplayName("Acceptance Metric")]
            [TypeConverter(typeof(VisionPipelineStepPropertyMapper.PipelineMetricNameConverter))]
            public string AcceptanceMetricName { get; set; } = string.Empty;

            [PropertyOrder(6)]
            [Browsable(false)]
            public bool UseAcceptanceMetricMinimum { get; set; }

            [PropertyOrder(7)]
            [Category("Acceptance")]
            [DisplayName("Metric range")]
            [PropertyEditor(typeof(WpgMetricRangeEditor))]
            [MetricRangeEditor(3, nameof(UseAcceptanceMetricMinimum), nameof(AcceptanceMetricMinimum), nameof(UseAcceptanceMetricMaximum), nameof(AcceptanceMetricMaximum))]
            public double AcceptanceMetricMinimum { get; set; }

            [PropertyOrder(8)]
            [Browsable(false)]
            public bool UseAcceptanceMetricMaximum { get; set; }

            [PropertyOrder(9)]
            [Browsable(false)]
            public double AcceptanceMetricMaximum { get; set; }
        }
    }
}
