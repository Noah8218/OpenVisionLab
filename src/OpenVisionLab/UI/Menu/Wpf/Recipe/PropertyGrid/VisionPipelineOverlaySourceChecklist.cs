using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Threading;

namespace OpenVisionLab
{
    internal sealed class VisionPipelineOverlaySourceChecklist : UserControl
    {
        private const string TextPrefix = "Workbench.OverlayMerge.";
        private static readonly DependencyProperty ValueProperty = DependencyProperty.Register(
            nameof(Value), typeof(string), typeof(VisionPipelineOverlaySourceChecklist),
            new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault,
                (source, _) => ((VisionPipelineOverlaySourceChecklist)source).OnValueChanged()));
        private static readonly DependencyProperty ChoicesProperty = DependencyProperty.Register(
            nameof(Choices), typeof(ObservableCollection<string>), typeof(VisionPipelineOverlaySourceChecklist));

        private readonly StackPanel rows = new StackPanel();
        private bool publishing;
        private bool refreshPending;

        public VisionPipelineOverlaySourceChecklist()
        {
            Content = new ScrollViewer
            {
                Content = rows,
                MaxHeight = 156,
                Focusable = false,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto
            };
            ((ScrollViewer)Content).SetResourceReference(TemplateProperty, "ShellHost.MainImagesScrollViewerTemplate");
            AutomationProperties.SetAutomationId(this, "OverlaySourceChecklist");
            AutomationProperties.SetName(this, OpenVisionLanguageService.T(TextPrefix + "ChecklistName"));
            Loaded += (_, _) =>
            {
                if (Choices != null) { Choices.CollectionChanged += OnChoicesChanged; }
                RenderChoices();
            };
            Unloaded += (_, _) =>
            {
                if (Choices != null) { Choices.CollectionChanged -= OnChoicesChanged; }
            };
        }

        private string Value => (string)GetValue(ValueProperty);
        private ObservableCollection<string> Choices => (ObservableCollection<string>)GetValue(ChoicesProperty);

        internal static DataTemplate CreateTemplate(ObservableCollection<string> choices)
        {
            var root = new FrameworkElementFactory(typeof(VisionPipelineOverlaySourceChecklist));
            root.SetValue(ChoicesProperty, choices);
            root.SetBinding(ValueProperty, new Binding("StringValue") { Mode = BindingMode.TwoWay, UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged });
            return new DataTemplate { VisualTree = root };
        }

        private void OnValueChanged()
        {
            if (!publishing) { RenderChoices(); }
        }

        private void OnChoicesChanged(object sender, NotifyCollectionChangedEventArgs args)
        {
            if (refreshPending) { return; }
            refreshPending = true;
            Dispatcher.BeginInvoke(DispatcherPriority.DataBind, new Action(() =>
            {
                refreshPending = false;
                if (IsLoaded) { RenderChoices(); }
            }));
        }

        private string[] SelectedNames() => (Value ?? string.Empty).Split(';', StringSplitOptions.RemoveEmptyEntries);

        private void RenderChoices()
        {
            string[] selected = SelectedNames();
            var eligible = new HashSet<string>(Choices ?? Enumerable.Empty<string>(), StringComparer.OrdinalIgnoreCase);
            IEnumerable<string> labels = (Choices ?? Enumerable.Empty<string>()).Concat(selected.Where(name => !eligible.Contains(name)));
            rows.Children.Clear();
            foreach (string name in labels)
            {
                bool available = eligible.Contains(name);
                string label = available ? name
                    : string.Format(CultureInfo.CurrentCulture, OpenVisionLanguageService.T(TextPrefix + "UnavailableChoice"), name);
                var check = new CheckBox
                {
                    Tag = name,
                    IsChecked = selected.Contains(name, StringComparer.OrdinalIgnoreCase),
                    Margin = new Thickness(0, 2, 4, 2),
                    Content = new TextBlock { Text = label, TextWrapping = TextWrapping.Wrap }
                };
                check.SetResourceReference(StyleProperty, "ShellHost.MainResultCheckBoxStyle");
                AutomationProperties.SetAutomationId(check, "OverlaySource" + (rows.Children.Count + 1).ToString(CultureInfo.InvariantCulture));
                AutomationProperties.SetName(check, label);
                check.Checked += OnSelectionChanged;
                check.Unchecked += OnSelectionChanged;
                rows.Children.Add(check);
            }
        }

        private void OnSelectionChanged(object sender, RoutedEventArgs args)
        {
            if (sender is not CheckBox check) { return; }
            string value = string.Join(";", rows.Children.OfType<CheckBox>()
                .Where(item => item.IsChecked == true).Select(item => (string)item.Tag));
            publishing = true;
            try { SetCurrentValue(ValueProperty, value); }
            finally { publishing = false; }
            if (check.IsChecked == false && Choices?.Contains((string)check.Tag) != true) { RenderChoices(); }
        }
    }
}
