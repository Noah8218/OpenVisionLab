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
        private string feedback = string.Empty;

        internal WorkbenchParameterLinkViewModel(Func<VisionPipelineStep, bool> apply)
        {
            this.apply = apply;
            ApplyCommand = new RelayCommand(Apply, () => CanEdit && Draft != null && Draft != saved);
            RemoveCommand = new RelayCommand(Remove, () => CanEdit && saved != null);
        }

        public string this[string key] => Links.Text(key);
        public bool Available => step != null && (Links.Configured(step) || Targets.Count > 0 && Sources.Count > 0);
        public bool CanEdit { get; private set; }
        public IReadOnlyList<Option> Targets { get; private set; } = Array.Empty<Option>();
        public IReadOnlyList<MetricOption> Sources { get; private set; } = Array.Empty<MetricOption>();
        public IReadOnlyList<Option> Operations => Links.Operations.Select(key => new Option(key, this[key])).ToArray();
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
                return $"{ParameterName(target)} ← {link.SourceStep} / {MetricName(link.Metric)} · {this[link.Operation]}{right}";
            }));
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
                Update();
            }
        }

        public string Operation
        {
            get => operation;
            set
            {
                if (value == null || operation == value) return;
                operation = value;
                Update();
            }
        }

        public bool UseMetricOperand
        {
            get => useMetricOperand;
            set
            {
                if (useMetricOperand == value) return;
                useMetricOperand = value;
                Update();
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
                Update();
            }
        }

        public string Constant
        {
            get => constant;
            set
            {
                if (constant == value) return;
                constant = value ?? string.Empty;
                feedback = constant.Length > 0 && (!double.TryParse(constant, NumberStyles.Float, CultureInfo.CurrentCulture, out double number)
                    || !double.IsFinite(number)) ? this["InvalidConstant"] : string.Empty;
                OnPropertyChanged(nameof(Feedback));
                CommandManager.InvalidateRequerySuggested();
            }
        }

        private VisionPipelineParameterLink Draft
        {
            get
            {
                if (SelectedSource == null || target.Length == 0) return null;
                if (!NeedsOperand) return new(target, sourceStep, sourceMetric, operation);
                if (UseMetric) return SelectedOperand == null ? null
                    : new(target, sourceStep, sourceMetric, operation, "", operandStep, operandMetric);
                if (!double.TryParse(Constant, NumberStyles.Float, CultureInfo.CurrentCulture, out double value)
                    || !double.IsFinite(value)) return null;
                return new(target, sourceStep, sourceMetric, operation, value.ToString("R", CultureInfo.InvariantCulture));
            }
        }

        internal void Reload(VisionPipelineStep current, IReadOnlyList<VisionPipelineStep> previous, bool canEdit)
        {
            bool sameStep = current != null && step != null && current.Name == step.Name && current.ToolType == step.ToolType;
            step = current;
            earlier = previous;
            CanEdit = canEdit && current != null;
            string[] stored = current == null ? Array.Empty<string>() : Links.ConfiguredTargets(current);
            Targets = current == null ? Array.Empty<Option>() : Links.Targets(current).Concat(stored).Distinct(StringComparer.OrdinalIgnoreCase)
                .Select(key => new Option(key, ParameterName(key))).ToArray();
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
            saved = GetSaved(key);
            sourceStep = saved?.SourceStep ?? string.Empty;
            sourceMetric = saved?.Metric ?? string.Empty;
            operation = saved?.Operation ?? "Copy";
            operandStep = saved?.OperandStep ?? string.Empty;
            operandMetric = saved?.OperandMetric ?? string.Empty;
            useMetricOperand = operandStep.Length > 0;
            constant = Links.Number(saved?.Constant, out double value) ? value.ToString("R", CultureInfo.CurrentCulture)
                : saved?.Constant ?? string.Empty;
        }

        private void Apply()
        {
            VisionPipelineParameterLink link = Draft;
            if (!CanEdit || link == null) return;
            var copy = VisionPipelineStepEditService.CopyStep(step);
            Links.Set(copy, link);
            string error = Links.Validate(copy, earlier);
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

        private void Update()
        {
            feedback = step != null && Links.Configured(step) ? Links.Validate(step, earlier) ?? string.Empty : string.Empty;
            OnPropertyChanged(string.Empty);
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
            string unit = TwoDIntegrationMetricUnits.Resolve(key);
            return unit == TwoDIntegrationMetricUnits.Unknown || label.Contains("(" + unit + ")", StringComparison.Ordinal)
                ? label : label + " (" + unit + ")";
        }
    }
}
