using OpenVisionLab.Mvvm;
using OpenVisionLab.ViewModels;
using OpenVisionLab.Vision2D.Pipeline;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Input;

namespace OpenVisionLab
{
    public sealed partial class WorkbenchPartsViewModel
    {
        public sealed record SettingsChoice(int Index, string Title);

        public sealed record SettingDifference(string Key, string Caption, string Current, string Proposed)
        {
            public bool Selected { get; set; }
        }

        private SettingsChoice settingsSource;
        private int settingsIndex = -1;
        private long settingsRevision = -1;
        private string settingsMessage = string.Empty;
        private string bulkLower = string.Empty;
        private string bulkUpper = string.Empty;
        private string bulkMetric;
        private string bulkMessage = string.Empty;
        private int[] bulkSelection = Array.Empty<int>();

        public IReadOnlyList<SettingsChoice> SettingsSources { get; private set; } = Array.Empty<SettingsChoice>();
        public IReadOnlyList<SettingDifference> SettingsDifferences { get; private set; } = Array.Empty<SettingDifference>();
        public SettingsChoice SettingsSource
        {
            get => settingsSource;
            set
            {
                if (!SetProperty(ref settingsSource, value)) return;
                SettingsMessage = string.Empty;
                CompareSettings();
            }
        }

        public string SettingsTarget => owner.SelectedRow?.Name ?? string.Empty;
        public string SettingsMessage { get => settingsMessage; private set => SetProperty(ref settingsMessage, value); }
        public string BulkLower { get => bulkLower; set => SetProperty(ref bulkLower, value); }
        public string BulkUpper { get => bulkUpper; set => SetProperty(ref bulkUpper, value); }
        public string BulkMetric => bulkMetric == null ? this["Workbench.Edit.BoundsSelect"]
            : VisionPipelineKnownMetrics.GetDisplayName(bulkMetric);
        public string BulkMessage { get => bulkMessage; private set => SetProperty(ref bulkMessage, value); }
        public bool CanEnterBulkBounds => bulkMetric != null && owner.CanEdit && !owner.IsRenaming;
        public ICommand ApplySettingsCommand { get; private set; }
        public ICommand ApplyBoundsCommand { get; private set; }

        private void ConfigureSettingsCommands()
        {
            ApplySettingsCommand = new RelayCommand(() =>
            {
                if (!SettingsSources.Contains(SettingsSource)) return;
                var values = SettingsDifferences.Where(item => item.Selected).ToDictionary(item => item.Key, item => item.Proposed);
                if (values.Count == 0) return;
                string result = owner.ApplyComparedSettings(settingsIndex, settingsRevision, values);
                SettingsMessage = result.Length == 0 ? this["Workbench.Edit.SettingsApplied"] : result;
            }, () => owner.CanEdit && !owner.IsRenaming && SettingsDifferences.Any(item => item.Selected));
            ApplyBoundsCommand = new RelayCommand(() =>
            {
                string result = owner.ApplyCommonBounds(bulkSelection, bulkMetric, BulkLower, BulkUpper);
                BulkMessage = result.Length == 0 ? this["Workbench.Edit.BatchApplied"] : result;
            }, () => CanEnterBulkBounds && (!string.IsNullOrWhiteSpace(BulkLower) || !string.IsNullOrWhiteSpace(BulkUpper)));
        }

        private void RefreshSettings()
        {
            var indices = Selected;
            if (!bulkSelection.SequenceEqual(indices))
            {
                bulkSelection = indices;
                BulkLower = BulkUpper = BulkMessage = string.Empty;
            }
            string oldMetric = bulkMetric;
            bulkMetric = owner.CommonAcceptanceMetric(indices);
            if (bulkMetric != oldMetric) BulkLower = BulkUpper = BulkMessage = string.Empty;
            if (settingsIndex == owner.SelectedStepIndex && settingsRevision == owner.RecipeRevision) return;
            settingsIndex = owner.SelectedStepIndex;
            settingsRevision = owner.RecipeRevision;
            settingsSource = null;
            SettingsMessage = string.Empty;
            var target = owner.GetStep(settingsIndex);
            var choices = new List<SettingsChoice>();
            if (target != null)
            {
                if (Defaults(target) != null) choices.Add(new(-1, this["Workbench.Edit.SettingsDefaults"]));
                choices.AddRange(owner.Rows.Where(row => row.Index != settingsIndex
                    && Compatible(target, owner.GetStep(row.Index)))
                    .Select(row => new SettingsChoice(row.Index, $"{row.Index + 1:00}  {row.Name}")));
            }
            SettingsSources = choices;
            CompareSettings();
        }

        private void CompareSettings()
        {
            var target = owner.GetStep(settingsIndex);
            var source = target == null || SettingsSource == null ? null : SettingsSource.Index == -1
                ? Defaults(target) : owner.GetStep(SettingsSource.Index);
            SettingsDifferences = source == null || target == null ? Array.Empty<SettingDifference>() : target.Parameters
                .Where(item => VisionPipelineStepParameterSchema.TryGetParameterType(item.Key, out Type type)
                    && (type.IsEnum || type == typeof(bool) || type == typeof(int) || type == typeof(double))
                    && !VisionPipelineRunCondition.IsKey(item.Key) && !VisionPipelineFeatureRoi.IsKey(item.Key)
                    && !VisionPipelineParameterLinks.IsKey(item.Key) && !VisionPipelineNormalizer.IsBranchInputParameter(item.Key)
                    && !VisionPipelineParameterLinks.ConfiguredTargets(target).Any(key => VisionPipelineStepLinks.Same(key, item.Key))
                    && !VisionPipelineParameterLinks.ConfiguredTargets(source).Any(key => VisionPipelineStepLinks.Same(key, item.Key)))
                .Select(item => new SettingDifference(item.Key, SettingLabel(target.ToolType, item.Key), item.Value, VisionPipelineStepLinks.Read(source, item.Key)))
                .Where(item => item.Caption != null && item.Proposed.Length > 0 && item.Current != item.Proposed)
                .OrderBy(item => item.Caption).ToArray();
            if (source != null && SettingsDifferences.Count == 0) SettingsMessage = this["Workbench.Edit.NoChanges"];
            OnPropertyChanged(nameof(SettingsDifferences));
            CommandManager.InvalidateRequerySuggested();
        }

        internal static string SettingLabel(string tool, string key)
        {
            string type = VisionPipelineNormalizer.NormalizeToolType(tool) switch
            {
                "threshold" => "ThresholdToolProperty",
                "filter" => "FilterToolProperty",
                "morphology" => "MorphologyToolProperty",
                _ => null
            };
            string lookup = $"PropertyGrid.Type.{type}.{key}.DisplayName";
            string caption = OpenVisionLanguageService.T(lookup);
            if (type != null && caption != lookup) return caption;
            lookup = $"PropertyGrid.Property.{key}.DisplayName";
            caption = OpenVisionLanguageService.T(lookup);
            return caption == lookup ? null : caption;
        }

        private static bool Compatible(VisionPipelineStep target, VisionPipelineStep source)
        {
            if (source == null || VisionPipelineNormalizer.NormalizeToolType(target.ToolType) != VisionPipelineNormalizer.NormalizeToolType(source.ToolType))
                return false;
            // Values with the same key can represent different settings across tool modes.
            foreach (string key in new[] { "Mode", "FilterType", "MeasurementMode", "ArithmeticMode" })
                if (!VisionPipelineStepLinks.Same(VisionPipelineStepLinks.Read(target, key), VisionPipelineStepLinks.Read(source, key)))
                    return false;
            return true;
        }

        private static VisionPipelineStep Defaults(VisionPipelineStep target)
        {
            switch (VisionPipelineNormalizer.NormalizeToolType(target.ToolType))
            {
                case "threshold":
                    var threshold = new ThresholdToolViewModel();
                    threshold.ApplySettings(new ThresholdToolSettings { Mode = VisionPipelineStepPropertyMapper.CreateThresholdSettings(target).Mode });
                    return VisionPipelineStepBuilder.FromThresholdProperty(threshold.CreateProperty(), target.Name, target.InputLayer, target.OutputLayer);
                case "filter":
                    var filter = new FilterToolViewModel();
                    filter.ApplySettings(new FilterToolSettings { FilterType = VisionPipelineStepPropertyMapper.CreateFilterSettings(target).FilterType });
                    return VisionPipelineStepBuilder.FromFilterProperty(filter.CreateProperty(), target.Name, target.InputLayer, target.OutputLayer);
                case "morphology":
                    var morphology = new MorphologyToolViewModel();
                    morphology.ApplySettings(new MorphologyToolSettings());
                    return VisionPipelineStepBuilder.FromMorphologyProperty(morphology.CreateProperty(), target.Name, target.InputLayer, target.OutputLayer);
                default:
                    return null;
            }
        }
    }

    public sealed partial class OpenVisionWorkbenchPipelineViewModel
    {
        internal string CommonAcceptanceMetric(int[] selection) =>
            VisionPipelineStepEditService.CommonAcceptanceMetric(pipeline, selection);

        internal string ApplyComparedSettings(int index, long revision, IReadOnlyDictionary<string, string> values)
        {
            if (!CanEdit || IsRenaming || index != selectedIndex || revision != recipeRevision
                || !TryCommitPendingToolEdits() || revision != recipeRevision || index != selectedIndex)
                return this["Workbench.Edit.SettingsReviewAgain"];

            var draft = CopyWorkingPipeline();
            var target = draft.Steps[index];
            foreach (var pair in values)
            {
                string key = ParameterKey(target, pair.Key);
                if (key == null || VisionPipelineParameterLinks.ConfiguredTargets(target).Any(item => VisionPipelineStepLinks.Same(item, key))
                    || !VisionPipelineStepParameterSchema.TryValidateValue(key, pair.Value, out _,
                        pinArrayGap: VisionPipelineNormalizer.NormalizeToolType(target.ToolType) == "pinarraygap"))
                    return this["Workbench.Edit.SettingsInvalid"];
                if (VisionPipelineNormalizer.NormalizeToolType(target.ToolType) == "threshold" && VisionPipelineStepLinks.Same(key, "Threshold")
                    && double.TryParse(pair.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double threshold)
                    && threshold != ThresholdToolViewModel.NormalizeBasicThreshold(threshold))
                    return this["Workbench.Edit.BatchThresholdRange"];
                target.Parameters[key] = pair.Value;
            }

            var settings = new VisionPipelineValidationResult();
            VisionPipelineValidator.ValidateParameters(settings, target.Name, VisionPipelineRunCondition.ToolSettings(target));
            return settings.Success ? ApplyValidatedEdit(draft, index) : this["Workbench.Edit.SettingsInvalid"];
        }

        internal string ApplyCommonBounds(int[] selection, string metric, string lower, string upper)
        {
            if (!CanEdit || IsRenaming || !TryCommitPendingToolEdits()) return this["Workbench.Edit.SettingsReviewAgain"];
            if (!VisionPipelineStepLinks.Same(CommonAcceptanceMetric(selection), metric) || string.IsNullOrWhiteSpace(metric))
                return this["Workbench.Edit.BoundsSelect"];

            var draft = CopyWorkingPipeline();
            bool setLower = !string.IsNullOrWhiteSpace(lower);
            bool setUpper = !string.IsNullOrWhiteSpace(upper);
            if (!setLower && !setUpper) return this["Workbench.Edit.NoChanges"];

            double minimum = 0, maximum = 0;
            bool count = OpenVisionPipelineReviewResultPresenter.WorkbenchMetricFormat(metric).Unit == "count";
            bool Valid(double value) => double.IsFinite(value) && (!count || value >= 0 && value == Math.Truncate(value));
            if ((setLower && (!double.TryParse(lower, NumberStyles.Float, CultureInfo.CurrentCulture, out minimum) || !Valid(minimum)))
                || (setUpper && (!double.TryParse(upper, NumberStyles.Float, CultureInfo.CurrentCulture, out maximum) || !Valid(maximum))))
                return this["Workbench.Edit.BoundsNumber"];

            bool changed = false;
            foreach (int index in selection)
            {
                var step = draft.Steps[index];
                if (setLower)
                {
                    changed |= !step.UseAcceptanceMetricMinimum || step.AcceptanceMetricMinimum != minimum;
                    step.UseAcceptanceMetricMinimum = true;
                    step.AcceptanceMetricMinimum = minimum;
                }
                if (setUpper)
                {
                    changed |= !step.UseAcceptanceMetricMaximum || step.AcceptanceMetricMaximum != maximum;
                    step.UseAcceptanceMetricMaximum = true;
                    step.AcceptanceMetricMaximum = maximum;
                }
                if (step.UseAcceptanceMetricMinimum && step.UseAcceptanceMetricMaximum
                    && (!Valid(step.AcceptanceMetricMinimum) || !Valid(step.AcceptanceMetricMaximum)
                        || step.AcceptanceMetricMinimum > step.AcceptanceMetricMaximum))
                    return string.Format(CultureInfo.CurrentCulture, this["Workbench.Edit.BoundsOrder"], step.Name);
            }
            return changed ? ApplyValidatedEdit(draft, selection.Min()) : this["Workbench.Edit.NoChanges"];
        }

        private string ApplyValidatedEdit(VisionPipeline draft, int affectedIndex)
        {
            var validation = VisionPipelineStepEditService.Validate(draft, SourceLayers());
            if (!validation.Success) return this["Workbench.Edit.SettingsInvalid"];
            Edit(new VisionPipelineStepEditResult(draft, validation, affectedIndex, selectedIndex));
            return string.Empty;
        }
    }
}
