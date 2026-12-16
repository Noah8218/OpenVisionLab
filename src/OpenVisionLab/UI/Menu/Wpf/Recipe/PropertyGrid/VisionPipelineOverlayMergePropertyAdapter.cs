using OpenVisionLab.Vision2D.Pipeline;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows.Controls.WpfPropertyGrid;
using static OpenVisionLab.PropertyGridEditorFactory;

namespace OpenVisionLab
{
    internal static class VisionPipelineOverlayMergePropertyAdapter
    {
        public static bool TryCreateProperty(
            VisionPipelineStep step,
            string name,
            out object property)
        {
            property = null;
            if (!VisionPipelineOverlayMergeService.IsMergeTool(step?.ToolType))
            {
                return false;
            }

            property = new OverlayMergeProperty(step, name);
            return true;
        }

        public static bool TryCreateStep(
            object property,
            string inputLayer,
            string outputLayer,
            out VisionPipelineStep step)
        {
            if (property is OverlayMergeProperty overlayMerge)
            {
                step = overlayMerge.GetValidationProblem() == null ? overlayMerge.ToStep(inputLayer, outputLayer) : null;
                return step != null;
            }

            step = null;
            return false;
        }

        public static bool IsProperty(object property)
        {
            return property is OverlayMergeProperty;
        }

        internal static bool UsesChecklist(object property) => property is OverlayMergeProperty { UsesChecklist: true };

        internal static bool IsParameterVisible(object property, string name) =>
            property is not OverlayMergeProperty { IsDraft: true } || name != nameof(OverlayMergeProperty.SourceLayers);

        internal static void SetChecklistContext(object property, VisionPipelinePropertyContext context, bool isDraft)
        {
            if (property is OverlayMergeProperty overlayMerge)
            {
                overlayMerge.Context = context;
                overlayMerge.IsDraft = isDraft;
            }
        }

        internal static IEnumerable<string> GetSourceChoices(object property) =>
            property is OverlayMergeProperty { UsesChecklist: true } overlayMerge
                ? overlayMerge.Context.GetCompatibleOverlayDraftSourceSteps(overlayMerge.InputLayer, overlayMerge.PipelineStepName)
                : Array.Empty<string>();

        public static bool TryResetRenderingDefaults(object property)
        {
            if (!(property is OverlayMergeProperty overlayMerge))
            {
                return false;
            }

            overlayMerge.ResetRenderingDefaults();
            return true;
        }

        [CategoryOrder("Step", -1)]
        [CategoryOrder("Overlay sources", 0)]
        [CategoryOrder("Display only", 1)]
        [CategoryOrder("Output", 2)]
        [CategoryOrder("Acceptance", 20)]
        private sealed class OverlayMergeProperty :
            VisionPipelineStepPropertyMapper.IPipelineStepMetadata,
            INotifyPropertyChanged, IVisionPipelineEditValidation
        {
            private readonly VisionPipelineStep original;
            private readonly string originalEditorName;
            private readonly Dictionary<string, string> originalSettings;
            private readonly bool savedChecklist;
            private bool renderingDefaultsReset;
            private VisionPipelineOverlayRenderPreset renderPreset;
            private VisionPipelineOverlayLabelMode labelMode;
            private int lineWidth;
            private int pointSize;
            private bool labelBackground;
            private int labelMargin;

            public OverlayMergeProperty(VisionPipelineStep step, string name)
            {
                original = VisionPipelineStepEditService.CopyStep(step);
                PipelineStepName = string.IsNullOrWhiteSpace(name)
                    ? "OverlayMerge"
                    : name;
                originalEditorName = PipelineStepName;
                InputLayer = string.IsNullOrWhiteSpace(step?.InputLayer)
                    ? "Main"
                    : step.InputLayer;
                OutputLayer = string.IsNullOrWhiteSpace(step?.OutputLayer)
                    ? "OverlayMerge_Output"
                    : step.OutputLayer;
                SourceLayers = GetString(step?.Parameters, "SourceLayers", string.Empty);
                SourceSteps = GetString(step?.Parameters, "SourceSteps", string.Empty);
                BurnIn = GetBool(step?.Parameters, "BurnIn", true);
                AllowEmpty = GetBool(step?.Parameters, "AllowEmpty", false);
                MaxPoints = GetInt(step?.Parameters, "MaxPoints", 300);

                bool legacyDrawLabels = GetBool(step?.Parameters, "DrawLabels", false);
                renderPreset = GetEnum(
                    step?.Parameters,
                    VisionPipelineOverlayMergeService.RenderPresetParameter,
                    VisionPipelineOverlayRenderPreset.LegacyDefault);
                labelMode = GetEnum(
                    step?.Parameters,
                    VisionPipelineOverlayMergeService.LabelModeParameter,
                    legacyDrawLabels
                        ? VisionPipelineOverlayLabelMode.Name
                        : VisionPipelineOverlayLabelMode.None);
                lineWidth = GetInt(
                    step?.Parameters,
                    VisionPipelineOverlayMergeService.LineWidthParameter,
                    VisionPipelineOverlayMergeService.DefaultLineWidth);
                pointSize = GetInt(
                    step?.Parameters,
                    VisionPipelineOverlayMergeService.PointSizeParameter,
                    VisionPipelineOverlayMergeService.DefaultPointSize);
                labelBackground = GetBool(
                    step?.Parameters,
                    VisionPipelineOverlayMergeService.LabelBackgroundParameter,
                    false);
                labelMargin = GetInt(
                    step?.Parameters,
                    VisionPipelineOverlayMergeService.LabelMarginParameter,
                    VisionPipelineOverlayMergeService.DefaultLabelMargin);
                originalSettings = CaptureSettings();
                savedChecklist = step.OutputDisplayOnly && string.IsNullOrWhiteSpace(SourceLayers)
                    && VisionPipelinePropertyContext.TryGetOverlayChecklistSources(SourceSteps, out _);
            }

            internal VisionPipelinePropertyContext Context { get; set; } = VisionPipelinePropertyContext.Empty;
            internal bool IsDraft { get; set; }
            internal bool UsesChecklist => IsDraft || savedChecklist;

            public event PropertyChangedEventHandler PropertyChanged;

            [PropertyOrder(-3)]
            [Category("Step")]
            [DisplayName("Step Name")]
            public string PipelineStepName { get; set; }

            [PropertyOrder(-2)]
            [Category("Step")]
            [DisplayName("Input Layer")]
            [TypeConverter(typeof(VisionPipelineStepPropertyMapper.PipelineLayerNameConverter))]
            public string InputLayer { get; set; } = "Main";

            [PropertyOrder(-1)]
            [Category("Step")]
            [DisplayName("Output Layer")]
            [TypeConverter(typeof(VisionPipelineStepPropertyMapper.PipelineLayerNameConverter))]
            public string OutputLayer { get; set; } = "OverlayMerge_Output";

            [Category("Step")]
            [DisplayName("Enabled")]
            public bool Enabled { get; set; } = true;

            [Category("Overlay sources")]
            [DisplayName("Source Layers")]
            [Description("Optional comma/semicolon-separated prior output layers. Leave empty only when every prior overlay belongs in this review image.")]
            public string SourceLayers { get; set; } = string.Empty;

            [Category("Overlay sources")]
            [DisplayName("Source Steps")]
            [Description("Optional comma/semicolon-separated prior Step names. This selection is saved with the recipe.")]
            public string SourceSteps { get; set; } = string.Empty;

            [Category("Display only")]
            [DisplayName("Rendering Preset")]
            [Description("Project-owned bounded palette. LegacyDefault preserves existing recipe colors.")]
            public VisionPipelineOverlayRenderPreset RenderPreset
            {
                get => renderPreset;
                set => SetField(ref renderPreset, value);
            }

            [Category("Display only")]
            [DisplayName("Label Mode")]
            [Description("NameWithCoordinates appends image X/Y coordinates. Labels do not affect metrics or acceptance.")]
            public VisionPipelineOverlayLabelMode LabelMode
            {
                get => labelMode;
                set => SetField(ref labelMode, value);
            }

            [Category("Display only")]
            [DisplayName("Line Width")]
            [Description("Display-only line width in image pixels (1..8).")]
            public int LineWidth
            {
                get => lineWidth;
                set => SetField(ref lineWidth, value);
            }

            [Category("Display only")]
            [DisplayName("Point Marker Size")]
            [Description("Display-only point/cross marker size in image pixels (1..12).")]
            public int PointSize
            {
                get => pointSize;
                set => SetField(ref pointSize, value);
            }

            [Category("Display only")]
            [DisplayName("Label Background")]
            [Description("Draw a black backing rectangle behind labels for readability.")]
            public bool LabelBackground
            {
                get => labelBackground;
                set => SetField(ref labelBackground, value);
            }

            [Category("Display only")]
            [DisplayName("Label Margin")]
            [Description("Background margin in image pixels (0..12).")]
            public int LabelMargin
            {
                get => labelMargin;
                set => SetField(ref labelMargin, value);
            }

            [Category("Display only")]
            [DisplayName("Maximum Points")]
            [Description("Maximum number of points drawn for a Points overlay. Zero hides point clouds without changing result metrics.")]
            public int MaxPoints { get; set; } = 300;

            [Category("Output")]
            [DisplayName("Burn Into Image")]
            [Description("Burn selected overlays into the output image. Preview/Run remains an explicit action.")]
            public bool BurnIn { get; set; } = true;

            [Category("Output")]
            [DisplayName("Allow Empty")]
            public bool AllowEmpty { get; set; }

            [Category("Acceptance")]
            [DisplayName("Use Acceptance")]
            public bool UseAcceptance { get; set; }

            [Category("Acceptance")]
            [DisplayName("Expected Success")]
            public bool ExpectedSuccess { get; set; } = true;

            [Category("Acceptance")]
            [DisplayName("Maximum Time (ms)")]
            public double MaxElapsedMilliseconds { get; set; }

            [Category("Acceptance")]
            [DisplayName("Required Message")]
            public string RequiredMessageText { get; set; } = string.Empty;

            [Category("Acceptance")]
            [DisplayName("Acceptance Metric")]
            [TypeConverter(typeof(VisionPipelineStepPropertyMapper.PipelineMetricNameConverter))]
            public string AcceptanceMetricName { get; set; } = string.Empty;

            [Category("Acceptance")]
            [DisplayName("Use Metric Minimum")]
            public bool UseAcceptanceMetricMinimum { get; set; }

            [Category("Acceptance")]
            [DisplayName("Metric Minimum")]
            public double AcceptanceMetricMinimum { get; set; }

            [Category("Acceptance")]
            [DisplayName("Use Metric Maximum")]
            public bool UseAcceptanceMetricMaximum { get; set; }

            [Category("Acceptance")]
            [DisplayName("Metric Maximum")]
            public double AcceptanceMetricMaximum { get; set; }

            public string GetValidationProblem()
            {
                if (!UsesChecklist || (!IsDraft && SourceSteps == originalSettings["SourceSteps"]
                    && InputLayer == original.InputLayer && PipelineStepName == originalEditorName))
                {
                    return null;
                }
                return Context.GetOverlayDraftSourceProblem(InputLayer, PipelineStepName, SourceSteps);
            }

            public VisionPipelineStep ToStep(string inputLayer, string outputLayer)
            {
                VisionPipelineStep step = VisionPipelineStepEditService.CopyStep(original);
                if (!string.Equals(PipelineStepName, originalEditorName, StringComparison.Ordinal)
                    && !string.IsNullOrWhiteSpace(PipelineStepName))
                {
                    step.Name = PipelineStepName;
                }
                string originalInput = string.IsNullOrWhiteSpace(original.InputLayer) ? "Main" : original.InputLayer;
                string originalOutput = string.IsNullOrWhiteSpace(original.OutputLayer) ? "OverlayMerge_Output" : original.OutputLayer;
                if (!string.Equals(inputLayer, originalInput, StringComparison.Ordinal)) { step.InputLayer = inputLayer; }
                if (!string.Equals(outputLayer, originalOutput, StringComparison.Ordinal)) { step.OutputLayer = outputLayer; }
                if (IsDraft) { step.OutputDisplayOnly = true; }

                foreach (KeyValuePair<string, string> setting in CaptureSettings())
                {
                    if (IsDraft || setting.Value != originalSettings[setting.Key] || (renderingDefaultsReset && IsRenderSetting(setting.Key)))
                    {
                        if (IsDraft && setting.Key == "SourceLayers") { continue; }
                        string key = step.Parameters.Keys.FirstOrDefault(item =>
                            string.Equals(item, setting.Key, StringComparison.OrdinalIgnoreCase)) ?? setting.Key;
                        step.Parameters[key] = setting.Value;
                    }
                }
                return step;
            }

            private Dictionary<string, string> CaptureSettings()
            {
                var values = new Dictionary<string, string>();
                values["SourceLayers"] = Convert.ToString(SourceLayers, CultureInfo.InvariantCulture) ?? string.Empty;
                values["SourceSteps"] = Convert.ToString(SourceSteps, CultureInfo.InvariantCulture) ?? string.Empty;
                values["BurnIn"] = Convert.ToString(BurnIn, CultureInfo.InvariantCulture) ?? string.Empty;
                values["AllowEmpty"] = Convert.ToString(AllowEmpty, CultureInfo.InvariantCulture) ?? string.Empty;
                values["MaxPoints"] = Convert.ToString(MaxPoints, CultureInfo.InvariantCulture) ?? string.Empty;
                values[VisionPipelineOverlayMergeService.RenderPresetParameter] = Convert.ToString(RenderPreset, CultureInfo.InvariantCulture) ?? string.Empty;
                values[VisionPipelineOverlayMergeService.LabelModeParameter] = Convert.ToString(LabelMode, CultureInfo.InvariantCulture) ?? string.Empty;
                values[VisionPipelineOverlayMergeService.LineWidthParameter] = Convert.ToString(LineWidth, CultureInfo.InvariantCulture) ?? string.Empty;
                values[VisionPipelineOverlayMergeService.PointSizeParameter] = Convert.ToString(PointSize, CultureInfo.InvariantCulture) ?? string.Empty;
                values[VisionPipelineOverlayMergeService.LabelBackgroundParameter] = Convert.ToString(LabelBackground, CultureInfo.InvariantCulture) ?? string.Empty;
                values[VisionPipelineOverlayMergeService.LabelMarginParameter] = Convert.ToString(LabelMargin, CultureInfo.InvariantCulture) ?? string.Empty;
                values["DrawLabels"] = Convert.ToString(LabelMode != VisionPipelineOverlayLabelMode.None, CultureInfo.InvariantCulture) ?? string.Empty;
                return values;
            }

            private static bool IsRenderSetting(string key) =>
                key is VisionPipelineOverlayMergeService.RenderPresetParameter or VisionPipelineOverlayMergeService.LabelModeParameter
                    or VisionPipelineOverlayMergeService.LineWidthParameter or VisionPipelineOverlayMergeService.PointSizeParameter
                    or VisionPipelineOverlayMergeService.LabelBackgroundParameter or VisionPipelineOverlayMergeService.LabelMarginParameter
                    or "DrawLabels";

            public void ResetRenderingDefaults()
            {
                renderingDefaultsReset = true;
                RenderPreset = VisionPipelineOverlayRenderPreset.LegacyDefault;
                LabelMode = VisionPipelineOverlayLabelMode.None;
                LineWidth = VisionPipelineOverlayMergeService.DefaultLineWidth;
                PointSize = VisionPipelineOverlayMergeService.DefaultPointSize;
                LabelBackground = false;
                LabelMargin = VisionPipelineOverlayMergeService.DefaultLabelMargin;
            }

            private bool SetField<T>(
                ref T field,
                T value,
                [CallerMemberName] string propertyName = null)
            {
                if (Equals(field, value))
                {
                    return false;
                }

                field = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
                return true;
            }
        }

        private static string GetString(
            IDictionary<string, string> parameters,
            string key,
            string defaultValue)
        {
            return TryGetValue(parameters, key, out string value)
                ? value ?? string.Empty
                : defaultValue;
        }

        private static bool GetBool(
            IDictionary<string, string> parameters,
            string key,
            bool defaultValue)
        {
            return TryGetValue(parameters, key, out string value)
                && bool.TryParse(value, out bool result)
                    ? result
                    : defaultValue;
        }

        private static int GetInt(
            IDictionary<string, string> parameters,
            string key,
            int defaultValue)
        {
            return TryGetValue(parameters, key, out string value)
                && int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int result)
                    ? result
                    : defaultValue;
        }

        private static T GetEnum<T>(
            IDictionary<string, string> parameters,
            string key,
            T defaultValue)
            where T : struct
        {
            return TryGetValue(parameters, key, out string value)
                && Enum.TryParse(value, true, out T result)
                && Enum.IsDefined(typeof(T), result)
                    ? result
                    : defaultValue;
        }

        private static bool TryGetValue(
            IDictionary<string, string> parameters,
            string key,
            out string value)
        {
            value = null;
            if (parameters == null)
            {
                return false;
            }

            foreach (KeyValuePair<string, string> item in parameters)
            {
                if (string.Equals(item.Key, key, StringComparison.OrdinalIgnoreCase))
                {
                    value = item.Value;
                    return true;
                }
            }

            return false;
        }

    }
}
