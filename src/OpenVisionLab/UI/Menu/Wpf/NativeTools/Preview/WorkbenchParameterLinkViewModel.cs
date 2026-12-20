using OpenVisionLab.Core.Integration;
using OpenVisionLab.Mvvm;
using OpenVisionLab.Vision2D.Pipeline;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Input;
using Links = OpenVisionLab.VisionPipelineParameterLinks;

namespace OpenVisionLab
{
    public sealed class WorkbenchParameterLinkViewModel : ObservableObject
    {
        public sealed record Option(string Key, string Title);
        public sealed record MetricOption(string Step, string Metric, string Title);

        private readonly Func<VisionPipelineStep, bool> apply;
        private VisionPipelineStep step;
        private IReadOnlyList<VisionPipelineStep> earlier = Array.Empty<VisionPipelineStep>();
        private VisionPipelineParameterLink saved;
        private string target = string.Empty;
        private string sourceStep = string.Empty;
        private string sourceMetric = string.Empty;
        private string operation = "Copy";
        private string operandStep = string.Empty;
        private string operandMetric = string.Empty;
        private string constant = string.Empty;
        private bool useMetricOperand;
        private string rounding = string.Empty;
        private string feedback = string.Empty;
        private bool draftEdited;

        internal WorkbenchParameterLinkViewModel(Func<VisionPipelineStep, bool> apply)
        {
            this.apply = apply;
            ApplyCommand = new RelayCommand(Apply, () => CanEdit && CreateDraft(out _) is { } link && link != saved);
            RemoveCommand = new RelayCommand(Remove, () => CanEdit && saved != null);
        }

        public string this[string key] => Links.Text(key);
        public bool Available => step != null && (Links.Configured(step) || Targets.Count > 0 && Sources.Count > 0);
        public bool CanEdit { get; private set; }
        public IReadOnlyList<Option> Targets { get; private set; } = Array.Empty<Option>();
        public IReadOnlyList<MetricOption> Sources { get; private set; } = Array.Empty<MetricOption>();
        public IReadOnlyList<Option> Operations => Links.Operations.Select(key => new Option(key, this[key])).ToArray();
        public IReadOnlyList<Option> RoundingModes => Links.RoundingModes.Select(key =>
            new Option(key, this[key.Length == 0 ? "RejectFraction" : key])).ToArray();
        public bool HasIntegerTarget => Links.IsInteger(target);
        public string Rounding
        {
            get => rounding;
            set
            {
                if (value == null || rounding == value) return;
                rounding = value;
                UpdateDraft();
            }
        }

        public bool NeedsOperand => Links.NeedsOperand(operation);
        public bool UseConstant => NeedsOperand && !useMetricOperand;
        public bool UseMetric => NeedsOperand && useMetricOperand;
        public IReadOnlyList<MetricOption> Operands => Sources.Where(option => Links.Compatible(operation, sourceMetric, option.Metric)).ToArray();
        public string Feedback => feedback;
        public string Summary => step == null ? string.Empty : string.Join(Environment.NewLine,
            Links.ConfiguredTargets(step).Select(target =>
            {
                var link = Links.ReadLink(step, target);
                string right = link.OperandStep.Length > 0
                    ? " · " + link.OperandStep + " / " + MetricName(link.OperandMetric)
                    : link.Constant.Length > 0 ? " · " + link.Constant : string.Empty;
                return $"{ParameterName(target)} ← {link.SourceStep} / {MetricName(link.Metric)} · {this[link.Operation]}{right}"
                    + (link.Rounding.Length == 0 ? string.Empty : " · " + this[link.Rounding]);
            }));
        public string Expression
        {
            get
            {
                if (step == null || target.Length == 0) return string.Empty;

                string unit = !draftEdited && saved != null ? saved.Unit : Links.TargetUnit(step, target);
                string destination = ParameterName(target);
                if (unit.Length > 0 && unit != TwoDIntegrationMetricUnits.Unknown) destination += " (" + unit + ")";

                string left = SelectedSource?.Title ?? "?";
                string right = UseMetric ? SelectedOperand?.Title ?? "?"
                    : UseConstant ? FormatConstantOperand() : string.Empty;
                string expression = operation switch
                {
                    "Copy" => left,
                    "Add" => $"{left} + {right}",
                    "Subtract" => $"{left} − {right}",
                    "Multiply" => $"{left} × {right}",
                    "Divide" or "Ratio" => $"{left} ÷ {right}",
                    "Absolute" => $"|{left}|",
                    "Difference" => $"|{left} − {right}|",
                    _ => "?"
                };

                string conversion = rounding.Length == 0 ? this["RejectFraction"] : this[rounding];
                return $"{destination} = {expression}" + (HasIntegerTarget ? " · " + conversion : string.Empty);
            }
        }
        public ICommand ApplyCommand { get; }
        public ICommand RemoveCommand { get; }

        public string Target
        {
            get => target;
            set
            {
                if (value == null || target == value || !Targets.Any(option => option.Key == value)) return;
                SelectTarget(value);
                Update();
            }
        }

        public MetricOption SelectedSource
        {
            get => Find(Sources, sourceStep, sourceMetric);
            set
            {
                if (value == null || SelectedSource == value) return;
                sourceStep = value.Step;
                sourceMetric = value.Metric;
                UpdateDraft();
            }
        }

        public string Operation
        {
            get => operation;
            set
            {
                if (value == null || operation == value) return;
                operation = value;
                UpdateDraft();
            }
        }

        public bool UseMetricOperand
        {
            get => useMetricOperand;
            set
            {
                if (useMetricOperand == value) return;
                useMetricOperand = value;
                UpdateDraft();
            }
        }

        public MetricOption SelectedOperand
        {
            get => Find(Operands, operandStep, operandMetric);
            set
            {
                if (value == null || SelectedOperand == value) return;
                operandStep = value.Step;
                operandMetric = value.Metric;
                UpdateDraft();
            }
        }

        public string Constant
        {
            get => constant;
            set
            {
                if (constant == value) return;
                constant = value ?? string.Empty;
                UpdateDraft(nameof(Constant));
            }
        }

        private VisionPipelineParameterLink CreateDraft(out string error)
        {
            error = null;
            if (step == null || target.Length == 0) return null;

            string normalizedConstant = string.Empty;
            if (UseConstant)
            {
                if (!TryReadConstant(out double value))
                {
                    if (sourceStep.Length > 0 || constant.Length > 0) error = this["InvalidConstant"];
                    return null;
                }
                normalizedConstant = value.ToString("R", CultureInfo.InvariantCulture);
            }

            if (SelectedSource == null || UseMetric && SelectedOperand == null)
            {
                if (sourceStep.Length > 0) error = string.Format(CultureInfo.CurrentCulture, this["Invalid"], target);
                return null;
            }

            return new(target, sourceStep, sourceMetric, operation, normalizedConstant,
                UseMetric ? operandStep : string.Empty, UseMetric ? operandMetric : string.Empty, Links.TargetUnit(step, target), rounding);
        }

        private bool TryReadConstant(out double value) =>
            double.TryParse(constant, NumberStyles.Float, CultureInfo.CurrentCulture, out value) && double.IsFinite(value);

        private string FormatConstantOperand()
        {
            if (!TryReadConstant(out double value)) return "?";

            string operand = value.ToString("R", CultureInfo.CurrentCulture);
            string unit = VisionPipelineScalarCalculation.MeasurementUnit(sourceMetric);
            return operation is "Multiply" or "Divide" || unit is TwoDIntegrationMetricUnits.Unknown or TwoDIntegrationMetricUnits.Unitless
                ? operand : operand + " (" + unit + ")";
        }

        internal void Reload(VisionPipelineStep current, IReadOnlyList<VisionPipelineStep> previous, bool canEdit)
        {
            bool sameStep = current != null && step != null && current.Name == step.Name && current.ToolType == step.ToolType;
            step = current;
            earlier = previous;
            CanEdit = canEdit && current != null;
            string[] stored = current == null ? Array.Empty<string>() : Links.ConfiguredTargets(current);
            Targets = current == null ? Array.Empty<Option>() : Links.Targets(current).Concat(stored).Distinct(StringComparer.OrdinalIgnoreCase)
                .Select(key =>
                {
                    string unit = Links.TargetUnit(current, key);
                    return new Option(key, ParameterName(key) + (unit == TwoDIntegrationMetricUnits.Unknown ? string.Empty : " (" + unit + ")"));
                }).ToArray();
            Sources = current == null ? Array.Empty<MetricOption>() : previous
                .Where(source => source?.Enabled == true && !string.IsNullOrWhiteSpace(source.Name))
                .GroupBy(source => source.Name.Trim(), StringComparer.OrdinalIgnoreCase)
                .Where(group => group.Count() == 1 && !group.First().InputDisplayOnly && !group.First().OutputDisplayOnly)
                .SelectMany(group => Links.Metrics(group.First()).Distinct(StringComparer.OrdinalIgnoreCase)
                    .Select(key => new MetricOption(group.Key, key, group.Key + " / " + MetricName(key))))
                .ToArray();

            if (!sameStep || !Targets.Any(option => option.Key == target))
                SelectTarget(stored.FirstOrDefault() ?? Targets.FirstOrDefault()?.Key ?? string.Empty);
            else if (saved != GetSaved(target)) SelectTarget(target);
            Update();
        }

        private VisionPipelineParameterLink GetSaved(string key) => step != null && Links.ConfiguredTargets(step).Contains(key, StringComparer.OrdinalIgnoreCase)
            ? Links.ReadLink(step, key) : null;

        private void SelectTarget(string key)
        {
            target = key;
            draftEdited = false;
            saved = GetSaved(key);
            sourceStep = saved?.SourceStep ?? string.Empty;
            sourceMetric = saved?.Metric ?? string.Empty;
            operation = saved?.Operation ?? "Copy";
            operandStep = saved?.OperandStep ?? string.Empty;
            operandMetric = saved?.OperandMetric ?? string.Empty;
            useMetricOperand = operandStep.Length > 0;
            rounding = saved?.Rounding ?? string.Empty;
            constant = Links.Number(saved?.Constant, out double value) ? value.ToString("R", CultureInfo.CurrentCulture)
                : saved?.Constant ?? string.Empty;
        }

        private void Apply()
        {
            if (!CanEdit || CreateDraft(out _) is not { } link || link == saved) return;
            string error = ValidateDraft(link, out var copy);
            if (error == null && apply(copy)) Reload(copy, earlier, CanEdit);
            else ShowFeedback(error ?? this["EditRejected"]);
        }

        private void Remove()
        {
            if (!CanEdit || saved == null) return;
            var copy = VisionPipelineStepEditService.CopyStep(step);
            Links.Remove(copy, target);
            if (apply(copy)) Reload(copy, earlier, CanEdit);
            else ShowFeedback(this["EditRejected"]);
        }

        private string ValidateDraft(VisionPipelineParameterLink link, out VisionPipelineStep copy)
        {
            copy = VisionPipelineStepEditService.CopyStep(step);
            Links.Set(copy, link);
            return Links.Validate(copy, earlier);
        }

        private void UpdateDraft(string propertyName = "")
        {
            draftEdited = true;
            Update(propertyName);
        }

        private void Update(string propertyName = "")
        {
            if (draftEdited)
            {
                var link = CreateDraft(out string error);
                feedback = (link == null ? error : ValidateDraft(link, out _)) ?? string.Empty;
            }
            else
            {
                feedback = Links.Validate(step, earlier) ?? string.Empty;
            }
            OnPropertyChanged(propertyName);
            if (propertyName.Length > 0)
            {
                OnPropertyChanged(nameof(Feedback));
                OnPropertyChanged(nameof(Expression));
            }
            CommandManager.InvalidateRequerySuggested();
        }

        private void ShowFeedback(string message)
        {
            feedback = message;
            OnPropertyChanged(nameof(Feedback));
        }

        private static MetricOption Find(IEnumerable<MetricOption> options, string step, string metric) =>
            options.FirstOrDefault(option => VisionPipelineStepLinks.Same(option.Step, step) && VisionPipelineStepLinks.Same(option.Metric, metric));

        private static string ParameterName(string key)
        {
            if (key.Length == 0) return Links.Text("Target");
            string id = key.Equals("Threshold", StringComparison.OrdinalIgnoreCase)
                ? "PropertyGrid.Type.ThresholdToolProperty.Threshold.DisplayName" : "PropertyGrid.Property." + key + ".DisplayName";
            string name = OpenVisionLanguageService.T(id);
            return name == id || string.IsNullOrWhiteSpace(name) ? key : name;
        }

        private static string MetricName(string key)
        {
            string label = OpenVisionPipelineReviewResultPresenter.WorkbenchMetricName(key);
            string unit = VisionPipelineScalarCalculation.MeasurementUnit(key);
            return unit == TwoDIntegrationMetricUnits.Unknown || label.Contains("(" + unit + ")", StringComparison.Ordinal)
                ? label : label + " (" + unit + ")";
        }
    }
}
