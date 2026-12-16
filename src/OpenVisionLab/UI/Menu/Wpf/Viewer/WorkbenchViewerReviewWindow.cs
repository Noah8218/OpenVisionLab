using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace OpenVisionLab
{
    internal sealed class WorkbenchViewerReviewWindow : Window
    {
        private WorkbenchViewerReviewWindow(string theme, string title)
        {
            Title = title;
            ShowInTaskbar = false;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Resources.MergedDictionaries.Add(new ResourceDictionary
            {
                Source = new Uri("/OpenVisionLab;component/UI/Wpf/OpenVisionLabWpfTheme.xaml", UriKind.Relative)
            });
            OpenVisionWorkbenchThemeBehavior.SetThemeName(this, theme == "Light" ? "Light" : "Dark");
            SetResourceReference(BackgroundProperty, "OpenVision.Workbench.PanelBrush");
            SetResourceReference(ForegroundProperty, "OpenVision.Workbench.TextBrush");
            SetResourceReference(FontFamilyProperty, "OpenVision.Workbench.FontFamily");
            FontSize = 13;
        }

        internal static WorkbenchViewerReviewWindow OverlayEditor(string theme, string step, WorkbenchViewerOverlayAppearance initial,
            Action<WorkbenchViewerOverlayAppearance> apply) => PersistentOverlayEditor(theme, step, initial,
                value => { apply(value); return string.Empty; });

        internal static WorkbenchViewerReviewWindow PersistentOverlayEditor(string theme, string step, WorkbenchViewerOverlayAppearance initial,
            Func<WorkbenchViewerOverlayAppearance, string> apply)
        {
            var window = new WorkbenchViewerReviewWindow(theme, T("Overlay")) { Width = 390, SizeToContent = SizeToContent.Height, ResizeMode = ResizeMode.NoResize };
            var panel = new StackPanel { Margin = new Thickness(14) };
            window.Content = panel;
            panel.Children.Add(Text(step, heading: true));
            Color?[] colors = { null, Colors.Orange, Colors.Cyan, Colors.Magenta, Colors.LimeGreen, Colors.White, Colors.Black };
            string[] names = { "Default", "Orange", "Cyan", "Magenta", "Green", "White", "Black" };
            var color = new ComboBox { Margin = new Thickness(0, 2, 0, 8),
                ItemsSource = names.Select((name, index) => new OverlayChoice<Color?>(T(name), colors[index])).ToArray(),
                SelectedIndex = Math.Max(0, Array.IndexOf(colors, initial?.Color)) };
            color.SetResourceReference(StyleProperty, "OpenVision.Workbench.LanguageComboBoxStyle");
            AutomationProperties.SetAutomationId(color, "WorkbenchViewerOverlayColor");
            Field(panel, T("Color"), color);

            var width = Number("Width", 1, 8, initial?.Width ?? 1.5, .5);
            var opacity = Number("Opacity", 10, 100, (initial?.Opacity ?? 1) * 100, 5);
            var order = Number("Order", -10, 10, initial?.Order ?? 0, 1);
            var status = Text(string.Empty);
            AutomationProperties.SetLiveSetting(status, AutomationLiveSetting.Polite);
            panel.Children.Add(status);
            var actions = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 10, 0, 0) };
            panel.Children.Add(actions);
            actions.Children.Add(ActionButton(T("Reset"), () => Save(null)));
            actions.Children.Add(ActionButton(T("Cancel"), window.Close, cancel: true));
            actions.Children.Add(ActionButton(T("Apply"), () =>
            {
                Save(new WorkbenchViewerOverlayAppearance(((OverlayChoice<Color?>)color.SelectedItem).Value,
                    ((OverlayChoice<double>)width.SelectedItem).Value, ((OverlayChoice<double>)opacity.SelectedItem).Value / 100,
                    (int)((OverlayChoice<double>)order.SelectedItem).Value));
            }, isDefault: true));
            return window;

            void Save(WorkbenchViewerOverlayAppearance appearance)
            {
                string error = apply(appearance);
                if (error.Length == 0) window.Close();
                else status.Text = error;
            }

            ComboBox Number(string label, double min, double max, double original, double interval)
            {
                double[] options = Enumerable.Range(0, (int)((max - min) / interval) + 1).Select(i => min + i * interval).ToArray();
                var field = new ComboBox { ItemsSource = options.Select(value =>
                        new OverlayChoice<double>(value.ToString("0.##", CultureInfo.CurrentCulture), value)).ToArray(),
                    SelectedIndex = (int)Math.Clamp(Math.Round((original - min) / interval), 0, options.Length - 1),
                    Margin = new Thickness(0, 2, 0, 6), MaxDropDownHeight = 240 };
                field.SetResourceReference(StyleProperty, "OpenVision.Workbench.LanguageComboBoxStyle");
                Field(panel, T(label), field);
                AutomationProperties.SetAutomationId(field, "WorkbenchViewerOverlay" + label);
                return field;
            }
        }

        private sealed record OverlayChoice<T>(string DisplayName, T Value);

        internal static WorkbenchViewerReviewWindow CaptureNotice(string theme)
        {
            var window = new WorkbenchViewerReviewWindow(theme, T("CaptureBefore")) { Width = 390, SizeToContent = SizeToContent.Height, ResizeMode = ResizeMode.NoResize };
            var panel = new StackPanel { Margin = new Thickness(14) };
            panel.Children.Add(Text(string.Format(CultureInfo.CurrentCulture, T("ResultSnapshotCaptured"), WorkbenchViewerResultSnapshot.Limit)));
            panel.Children.Add(ActionButton(T("Close"), window.Close, cancel: true, isDefault: true));
            window.Content = panel;
            return window;
        }

        internal static WorkbenchViewerReviewWindow Snapshots(string theme, IReadOnlyList<WorkbenchViewerResultSnapshot> snapshots,
            Func<WorkbenchViewerResultSnapshot, string> apply,
            Func<WorkbenchViewerResultSnapshot, (WorkbenchViewerResultEvidence Before, WorkbenchViewerResultEvidence After)?> compare,
            ControlTemplate scrollTemplate)
        {
            var window = new WorkbenchViewerReviewWindow(theme, T("ResultSnapshots")) { Width = 670, Height = 620, MinWidth = 440, MinHeight = 380 };
            var body = new DockPanel { Margin = new Thickness(14) };
            window.Content = body;
            var selected = new ComboBox { ItemsSource = snapshots,
                Margin = new Thickness(0, 4, 0, 8), MaxDropDownHeight = 250 };
            selected.SetResourceReference(StyleProperty, "OpenVision.Workbench.LanguageComboBoxStyle");
            AutomationProperties.SetAutomationId(selected, "WorkbenchViewerSavedResults");
            var picker = new StackPanel();
            Field(picker, T("SavedResult"), selected);
            DockPanel.SetDock(picker, Dock.Top);
            body.Children.Add(picker);
            var result = new StackPanel();
            var preview = new Image { MaxHeight = 155, HorizontalAlignment = HorizontalAlignment.Left };
            result.Children.Add(preview);
            var info = Text(string.Empty);
            var settings = Text(string.Empty);
            info.Margin = settings.Margin = new Thickness(0, 5, 0, 5);
            result.Children.Add(info);
            result.Children.Add(settings);
            var footer = new StackPanel();
            DockPanel.SetDock(footer, Dock.Bottom);
            body.Children.Add(footer);
            var status = Text("");
            AutomationProperties.SetLiveSetting(status, AutomationLiveSetting.Polite);
            footer.Children.Add(status);
            var actions = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right };
            footer.Children.Add(actions);
            var inspect = ActionButton(T("Compare"), () =>
            {
                if (selected.SelectedItem is not WorkbenchViewerResultSnapshot snapshot || compare(snapshot) is not { } output)
                {
                    status.Text = T("SnapshotCompareUnavailable");
                    return;
                }
                var comparison = Comparison(theme, output.Before, output.After, scrollTemplate);
                comparison.Owner = window;
                comparison.ShowDialog();
            });
            actions.Children.Add(inspect);
            var confirm = ActionButton(T("SnapshotConfirm"), () =>
            {
                if (selected.SelectedItem is not WorkbenchViewerResultSnapshot snapshot) return;
                string error = apply(snapshot);
                status.Text = error.Length == 0 ? T("SnapshotApplied") : error;
            });
            confirm.Click += (_, _) => confirm.Visibility = Visibility.Collapsed;
            AutomationProperties.SetAutomationId(confirm, "WorkbenchViewerConfirmResultSettings");
            confirm.Visibility = Visibility.Collapsed;
            var applyButton = ActionButton(T("SnapshotApply"), () =>
            {
                status.Text = T("SnapshotApplyConfirmation");
                confirm.Visibility = Visibility.Visible;
                confirm.Focus();
            });
            AutomationProperties.SetAutomationId(applyButton, "WorkbenchViewerApplyResultSettings");
            actions.Children.Add(applyButton);
            actions.Children.Add(confirm);
            actions.Children.Add(ActionButton(T("Close"), window.Close, cancel: true));
            var scroll = new ScrollViewer
            {
                Content = result, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                ClipToBounds = true, Margin = new Thickness(0, 0, 0, 10)
            };
            if (scrollTemplate != null) scroll.Template = scrollTemplate;
            body.Children.Add(scroll);
            selected.SelectionChanged += (_, _) =>
            {
                if (selected.SelectedItem is not WorkbenchViewerResultSnapshot snapshot) return;
                var evidence = snapshot.Evidence;
                preview.Source = evidence.Image;
                info.Text = evidence.Name + " · " + T("Input") + " " + evidence.Input + " · " + T("Detected") + " " + Detected(evidence);
                settings.Text = string.Join(Environment.NewLine, evidence.Parameters.OrderBy(item => item.Key)
                    .Select(item => item.Key + " = " + item.Value));
                confirm.Visibility = Visibility.Collapsed;
                status.Text = string.Empty;
            };
            selected.SelectedIndex = 0;
            return window;
        }

        internal static WorkbenchViewerReviewWindow Comparison(string theme, WorkbenchViewerResultEvidence before,
            WorkbenchViewerResultEvidence after, ControlTemplate scrollTemplate)
        {
            var window = new WorkbenchViewerReviewWindow(theme, T("Compare")) { Width = 860, Height = 630, MinWidth = 490, MinHeight = 350 };
            var content = new DockPanel { Margin = new Thickness(14) };
            window.Content = content;
            var close = ActionButton(T("Close"), window.Close, cancel: true);
            close.HorizontalAlignment = HorizontalAlignment.Right;
            DockPanel.SetDock(close, Dock.Bottom);
            content.Children.Add(close);
            var header = Text(after.Name, heading: true);
            DockPanel.SetDock(header, Dock.Top);
            content.Children.Add(header);
            var rows = new Grid { Margin = new Thickness(0, 4, 8, 8) };
            rows.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(155), MinWidth = 94 });
            rows.ColumnDefinitions.Add(new ColumnDefinition());
            rows.ColumnDefinitions.Add(new ColumnDefinition());
            var scroll = new ScrollViewer { Content = rows, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            if (scrollTemplate != null) { scroll.Template = scrollTemplate; }
            AutomationProperties.SetAutomationId(scroll, "WorkbenchViewerResultComparison");
            content.Children.Add(scroll);
            AddRow("", Text(T("Before"), heading: true), Text(T("After"), heading: true));
            AddRow(T("Input"), Text(before.Input), Text(after.Input));
            if (before.Image != null || after.Image != null)
                AddRow(string.Empty, new Image { Source = before.Image, MaxHeight = 155 }, new Image { Source = after.Image, MaxHeight = 155 });
            AddRow(T("Detected"), Text(Detected(before)), Text(Detected(after)));
            if (before.Candidates.HasValue || after.Candidates.HasValue)
                AddRow(T("AcceptedCandidates"), Text(Accepted(before)), Text(Accepted(after)));
            AddRow(T("Positions"), Text(Lines(before.Positions)), Text(Lines(after.Positions)));
            if (before.Measurements.Count != 0 || after.Measurements.Count != 0)
                AddRow(T("MeasuredItems"), Text(Lines(before.Measurements)), Text(Lines(after.Measurements)));
            var changes = before.Parameters.Keys.Union(after.Parameters.Keys, StringComparer.OrdinalIgnoreCase).OrderBy(k => k)
                .Where(k => !string.Equals(before.Parameters.GetValueOrDefault(k), after.Parameters.GetValueOrDefault(k), StringComparison.Ordinal))
                .ToArray();
            if (changes.Length > 0) { AddRow(T("ChangedParameters"), Text(""), Text("")); }
            foreach (string key in changes)
            {
                AddRow(key, Text(before.Parameters.GetValueOrDefault(key) ?? "—"), Text(after.Parameters.GetValueOrDefault(key) ?? "—"));
            }
            foreach (string key in before.Metrics.Keys.Union(after.Metrics.Keys, StringComparer.OrdinalIgnoreCase).OrderBy(k => k))
            {
                if (key == VisionPipelineKnownMetrics.ResultCount) continue;
                AddRow(OpenVisionPipelineReviewResultPresenter.WorkbenchMetricName(key), Text(Metric(before, key)), Text(Metric(after, key)));
            }
            return window;

            void AddRow(string caption, FrameworkElement old, FrameworkElement current)
            {
                int row = rows.RowDefinitions.Count;
                rows.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                FrameworkElement[] values = { Text(caption, heading: true), old, current };
                for (int col = 0; col < values.Length; col++)
                {
                    var border = new Border { Child = values[col], BorderThickness = new Thickness(0, 0, 0, 1),
                        Padding = new Thickness(5, 4, 5, 4) };
                    border.SetResourceReference(Border.BorderBrushProperty, "OpenVision.Workbench.LineBrush");
                    Grid.SetRow(border, row);
                    Grid.SetColumn(border, col);
                    rows.Children.Add(border);
                }
            }
        }

        private static string Metric(WorkbenchViewerResultEvidence run, string key) => run.Metrics.TryGetValue(key, out double value) && double.IsFinite(value)
            ? OpenVisionPipelineReviewResultPresenter.WorkbenchMetricValue(key, value) : "—";
        private static string Detected(WorkbenchViewerResultEvidence run) =>
            run.Metrics.TryGetValue(VisionPipelineKnownMetrics.ResultCount, out double value) && double.IsFinite(value)
                ? value.ToString("N0", CultureInfo.CurrentCulture) : "—";
        private static string Accepted(WorkbenchViewerResultEvidence run) => run.Accepted is int accepted && run.Candidates is int candidates
            ? string.Format(CultureInfo.CurrentCulture, "{0:N0} / {1:N0}", accepted, candidates) : "—";
        private static string Lines(IReadOnlyList<string> values) => values.Count == 0 ? "—" : string.Join(Environment.NewLine, values);

        private static TextBlock Text(string content, bool heading = false)
        {
            var text = new TextBlock { Text = content, TextWrapping = TextWrapping.Wrap, FontWeight = heading ? FontWeights.SemiBold : FontWeights.Normal };
            text.SetResourceReference(TextBlock.ForegroundProperty, "OpenVision.Workbench.TextBrush");
            return text;
        }

        private static Label Field(Panel panel, string label, Control input)
        {
            var caption = new Label { Content = label, Target = input, Padding = new Thickness(0, 2, 0, 0) };
            caption.SetResourceReference(ForegroundProperty, "OpenVision.Workbench.TextBrush");
            panel.Children.Add(caption);
            panel.Children.Add(input);
            return caption;
        }

        private static Button ActionButton(string label, Action action, bool cancel = false, bool isDefault = false)
        {
            var button = new Button { Content = label, IsCancel = cancel, IsDefault = isDefault,
                Margin = new Thickness(5, 3, 0, 0), Padding = new Thickness(10, 3, 10, 3) };
            button.SetResourceReference(StyleProperty, "OpenVision.Workbench.ButtonStyle");
            button.Click += (_, _) => action();
            return button;
        }

        private static string T(string key) => OpenVisionLanguageService.T("Workbench.Pane.Inspect." + key);
    }
}
