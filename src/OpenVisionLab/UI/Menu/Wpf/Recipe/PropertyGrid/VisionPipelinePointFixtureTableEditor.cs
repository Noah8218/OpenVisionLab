using MahApps.Metro.IconPacks;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Threading;
using WpgTheme = System.Windows.Controls.WpfPropertyGrid.PropertyGridThemeVariant;

namespace OpenVisionLab
{
    internal sealed class VisionPipelinePointFixtureTableEditor : UserControl
    {
        private const string Catalog = "PropertyGrid.PointFixture.";
        private const string Brush = "OpenVision.Workbench.";
        private const double RowHeight = 34;
        private const int VisibleRows = 5;

        public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(
            nameof(Value), typeof(VisionPointFixtureRows), typeof(VisionPipelinePointFixtureTableEditor),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault,
                (source, _) => ((VisionPipelinePointFixtureTableEditor)source).Restore()));

        private static readonly DependencyProperty TextSourceProperty = DependencyProperty.Register(
            nameof(TextSource), typeof(OpenVisionWorkbenchToolViewModel), typeof(VisionPipelinePointFixtureTableEditor));
        private static readonly DependencyProperty SourceChoicesProperty = DependencyProperty.Register(
            nameof(SourceChoices), typeof(Func<IEnumerable<string>>), typeof(VisionPipelinePointFixtureTableEditor));
        private static readonly DependencyProperty SourceReadOnlyProperty = DependencyProperty.Register(
            nameof(SourceReadOnly), typeof(bool), typeof(VisionPipelinePointFixtureTableEditor),
            new PropertyMetadata(false, (source, _) => ((VisionPipelinePointFixtureTableEditor)source).ApplySourceSelectionMode()));
        private static readonly DependencyProperty ThemeVariantProperty = DependencyProperty.Register(
            nameof(ThemeVariant), typeof(WpgTheme), typeof(VisionPipelinePointFixtureTableEditor),
            new PropertyMetadata(WpgTheme.Default, (source, _) => ((VisionPipelinePointFixtureTableEditor)source).ApplyFieldStyles()));
        private static readonly DataTemplate SourceItemTemplate = CreateSourceItemTemplate();

        private readonly StackPanel rowPanel = new StackPanel();
        private readonly List<RowControls> rowControls = new List<RowControls>();
        private readonly TextBlock count;
        private readonly Button add;
        private readonly Button moveUp;
        private readonly Button moveDown;
        private readonly Button delete;
        private int selectedRow;
        private bool publishing;

        public VisionPipelinePointFixtureTableEditor()
        {
            var scroller = new ScrollViewer
            {
                Content = rowPanel,
                Focusable = false,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                MaxHeight = RowHeight * VisibleRows
            };
            scroller.SetResourceReference(TemplateProperty, "ShellHost.MainImagesScrollViewerTemplate");
            AutomationProperties.SetAutomationId(scroller, "PointFixtureRows");
            scroller.SetBinding(AutomationProperties.NameProperty, TextBinding("Pairs"));

            var headings = new Border { Child = CreateHeader(), HorizontalAlignment = HorizontalAlignment.Left };
            headings.SetResourceReference(BackgroundProperty, Brush + "PanelAltBrush");
            headings.SetBinding(WidthProperty, new Binding(nameof(scroller.ViewportWidth)) { Source = scroller });

            var table = new StackPanel();
            table.Children.Add(headings);
            table.Children.Add(scroller);
            var frame = new Border { Child = table, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(4) };
            frame.SetResourceReference(BorderBrushProperty, Brush + "LineBrush");

            var actions = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
            add = AddAction(actions, "Add", "PointFixtureAddRow", PackIconMaterialKind.Plus, AddRow);
            moveUp = AddAction(actions, "MoveUp", "PointFixtureMoveRowUp", PackIconMaterialKind.ArrowUp, () => MoveRow(-1));
            moveDown = AddAction(actions, "MoveDown", "PointFixtureMoveRowDown", PackIconMaterialKind.ArrowDown, () => MoveRow(1));
            delete = AddAction(actions, "Delete", "PointFixtureDeleteRow", PackIconMaterialKind.DeleteOutline, DeleteRow);

            count = new TextBlock { Margin = new Thickness(0, 2, 0, 0), FontSize = 11 };
            count.SetResourceReference(TextBlock.ForegroundProperty, Brush + "SecondaryTextBrush");
            var body = new StackPanel { Margin = new Thickness(0, 2, 0, 4) };
            body.Children.Add(frame);
            body.Children.Add(actions);
            body.Children.Add(count);
            Content = body;

            SetResourceReference(ThemeVariantProperty, "OpenVision.Workbench.PropertyGridTheme");
            AutomationProperties.SetAutomationId(this, "PointFixtureTable");
            SetBinding(AutomationProperties.NameProperty, TextBinding("Pairs"));
        }

        public VisionPointFixtureRows Value
        {
            get => (VisionPointFixtureRows)GetValue(ValueProperty);
            set => SetValue(ValueProperty, value);
        }

        public OpenVisionWorkbenchToolViewModel TextSource => (OpenVisionWorkbenchToolViewModel)GetValue(TextSourceProperty);
        private Func<IEnumerable<string>> SourceChoices => (Func<IEnumerable<string>>)GetValue(SourceChoicesProperty);
        private bool SourceReadOnly => (bool)GetValue(SourceReadOnlyProperty);
        private WpgTheme ThemeVariant => (WpgTheme)GetValue(ThemeVariantProperty);

        internal static DataTemplate CreateTemplate(OpenVisionWorkbenchToolViewModel textSource, Func<IEnumerable<string>> sourceChoices)
        {
            var root = new FrameworkElementFactory(typeof(VisionPipelinePointFixtureTableEditor));
            root.SetValue(TextSourceProperty, textSource);
            root.SetValue(SourceChoicesProperty, sourceChoices);
            root.SetBinding(SourceReadOnlyProperty, new Binding(nameof(OpenVisionWorkbenchToolViewModel.IsNewTest)) { Source = textSource });
            root.SetBinding(ValueProperty, new Binding("Value") { Mode = BindingMode.TwoWay, UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged });
            return new DataTemplate { VisualTree = root };
        }

        private Grid CreateHeader()
        {
            Grid header = CreateColumns();
            header.Margin = new Thickness(3, 0, 0, 0);
            header.MinHeight = 27;
            var index = new TextBlock { HorizontalAlignment = HorizontalAlignment.Center };
            ConfigureHeading(index);
            index.SetBinding(TextBlock.TextProperty, TextBinding("Index"));
            AddCell(header, index, 0);
            AddColumnHeading(header, "Source", 1);
            AddColumnHeading(header, "ReferenceX", 2);
            AddColumnHeading(header, "ReferenceY", 3);
            return header;
        }

        private void AddColumnHeading(Grid header, string key, int column)
        {
            var label = new TextBlock { Margin = new Thickness(3, 3, 5, 3), TextWrapping = TextWrapping.Wrap };
            ConfigureHeading(label);
            label.SetBinding(TextBlock.TextProperty, TextBinding(key));
            AddCell(header, label, column);
        }

        private static void ConfigureHeading(TextBlock label)
        {
            label.VerticalAlignment = VerticalAlignment.Center;
            label.FontWeight = FontWeights.SemiBold;
            label.SetResourceReference(TextBlock.ForegroundProperty, Brush + "SecondaryTextBrush");
        }

        private void Restore()
        {
            if (!publishing)
            {
                selectedRow = 0;
                RenderRows();
            }
        }

        private void RenderRows()
        {
            rowPanel.Children.Clear();
            rowControls.Clear();
            if (Value != null)
            {
                IReadOnlyList<VisionPointFixtureRow> rows = Value.Rows;
                string[] choices = GetChoices();
                for (int index = 0; index < Math.Max(rows.Count, VisionPointFixtureRows.MinimumRows); index++)
                    AddRowControls(index < rows.Count ? rows[index] : new VisionPointFixtureRow(null, null, null), index, choices);
            }
            SelectRow(selectedRow);
            Binding countBinding = TextBinding("Count");
            countBinding.Converter = PairCountConverter.Instance;
            countBinding.ConverterParameter = rowControls.Count;
            count.SetBinding(TextBlock.TextProperty, countBinding);
        }

        private void AddRowControls(VisionPointFixtureRow row, int index, string[] choices)
        {
            string rowNumber = (index + 1).ToString(CultureInfo.InvariantCulture);
            Grid fields = CreateColumns();
            var number = new TextBlock
            {
                Text = rowNumber,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            AddCell(fields, number, 0);
            var source = new ImportedGeometrySourceComboBox
            {
                ItemsSource = choices,
                ItemTemplate = SourceItemTemplate,
                IsEditable = true,
                IsSynchronizedWithCurrentItem = SourceReadOnly ? false : null,
                StaysOpenOnEdit = true,
                IsTextSearchEnabled = false,
                MinWidth = 0,
                Height = 26,
                Margin = new Thickness(3, 0, 5, 0)
            };
            source.SetBinding(ComboBox.IsReadOnlyProperty, new Binding
            {
                Source = this,
                Path = new PropertyPath("(0)", SourceReadOnlyProperty)
            });
            void RefreshChoices()
            {
                string[] next = GetChoices();
                if (!((IEnumerable<string>)source.ItemsSource).SequenceEqual(next)) { source.ItemsSource = next; }
            }
            source.SetValue(ImportedGeometrySourceComboBox.RefreshChoicesProperty, new Action(RefreshChoices));
            source.IsKeyboardFocusWithinChanged += (_, _) => { if (source.IsKeyboardFocusWithin) { RefreshChoices(); } };
            var sourceText = new SourceText(row.Source, text => ChangeRow(index, current => current with { Source = text }));
            source.SetBinding(ImportedGeometrySourceComboBox.SourceValueProperty,
                new Binding(nameof(SourceText.Text)) { Source = sourceText, Mode = BindingMode.TwoWay, UpdateSourceTrigger = UpdateSourceTrigger.Explicit });
            source.SetBinding(ToolTipProperty, new Binding(nameof(ImportedGeometrySourceComboBox.SourceValue)) { Source = source });
            SetFieldName(source, "Source", rowNumber);
            AddCell(fields, source, 1);
            TextBox x = CoordinateField(row.X, "ReferenceX", rowNumber, text => ChangeRow(index, current => current with { X = text }));
            TextBox y = CoordinateField(row.Y, "ReferenceY", rowNumber, text => ChangeRow(index, current => current with { Y = text }));
            AddCell(fields, x, 2);
            AddCell(fields, y, 3);

            var frame = new Border { Child = fields, MinHeight = RowHeight, BorderThickness = new Thickness(3, 0, 0, 0) };
            frame.IsKeyboardFocusWithinChanged += (_, _) => { if (frame.IsKeyboardFocusWithin) { SelectRow(index); } };
            frame.PreviewMouseLeftButtonDown += (_, _) => SelectRow(index);
            var controls = new RowControls(frame, number, source, x, y);
            rowControls.Add(controls);
            ApplyFieldStyle(controls);
            rowPanel.Children.Add(frame);
        }

        private TextBox CoordinateField(string text, string key, string rowNumber, Action<string> change)
        {
            var field = new TextBox
            {
                Text = text ?? string.Empty,
                MinHeight = 26,
                Padding = new Thickness(5, 2, 5, 2),
                TextAlignment = TextAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(3, 0, 5, 0)
            };
            SetFieldName(field, key, rowNumber);
            field.SetBinding(ToolTipProperty, new Binding(nameof(TextBox.Text)) { Source = field });
            field.TextChanged += (_, _) =>
            {
                SetCoordinateBorder(field);
                change(field.Text);
            };
            SetCoordinateBorder(field);
            return field;
        }

        private static void SetCoordinateBorder(TextBox field)
        {
            bool isNumber = double.TryParse(field.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out double value) && double.IsFinite(value);
            field.SetResourceReference(BorderBrushProperty, Brush + (isNumber ? "FieldBorderBrush" : "NgBrush"));
        }

        private void SetFieldName(FrameworkElement field, string key, string rowNumber)
        {
            AutomationProperties.SetAutomationId(field, "PointFixture" + key + rowNumber);
            Binding label = TextBinding(key);
            label.StringFormat = "{0} " + rowNumber;
            field.SetBinding(AutomationProperties.NameProperty, label);
        }

        private static Grid CreateColumns()
        {
            var fields = new Grid();
            fields.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(34) });
            fields.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.8, GridUnitType.Star) });
            fields.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            fields.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            return fields;
        }

        private static void AddCell(Grid grid, UIElement cell, int column)
        {
            Grid.SetColumn(cell, column);
            grid.Children.Add(cell);
        }

        private static DataTemplate CreateSourceItemTemplate()
        {
            var text = new FrameworkElementFactory(typeof(TextBlock));
            text.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);
            text.SetBinding(TextBlock.TextProperty, new Binding());
            text.SetBinding(ToolTipProperty, new Binding());
            return new DataTemplate { VisualTree = text };
        }

        private Binding TextBinding(string key) => new Binding(nameof(TextSource) + "[" + Catalog + key + "]") { Source = this };

        private Button AddAction(WrapPanel panel, string key, string id, PackIconMaterialKind kind, Action action)
        {
            var button = new Button
            {
                IsEnabled = false,
                MinWidth = 0,
                MinHeight = 26,
                Padding = new Thickness(8, 3, 8, 3),
                Margin = new Thickness(0, 0, 5, 3)
            };
            var icon = new PackIconMaterial { Kind = kind, Width = 12, Height = 12, Margin = new Thickness(0, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center };
            icon.SetBinding(ForegroundProperty, new Binding(nameof(button.Foreground)) { Source = button });
            var label = new TextBlock { VerticalAlignment = VerticalAlignment.Center };
            label.SetBinding(TextBlock.TextProperty, TextBinding(key));
            var content = new StackPanel { Orientation = Orientation.Horizontal };
            content.Children.Add(icon);
            content.Children.Add(label);
            button.Content = content;
            button.SetResourceReference(StyleProperty, Brush + "ButtonStyle");
            AutomationProperties.SetAutomationId(button, id);
            button.SetBinding(AutomationProperties.NameProperty, TextBinding(key + "Help"));
            button.SetBinding(ToolTipProperty, TextBinding(key + "Help"));
            button.Click += (_, _) => action();
            panel.Children.Add(button);
            return button;
        }

        private string[] GetChoices() => SourceChoices?.Invoke().ToArray() ?? Array.Empty<string>();

        private void ApplySourceSelectionMode()
        {
            foreach (RowControls row in rowControls) { row.Source.IsSynchronizedWithCurrentItem = SourceReadOnly ? false : null; }
        }

        private void ApplyFieldStyles()
        {
            foreach (RowControls controls in rowControls) { ApplyFieldStyle(controls); }
        }

        private void ApplyFieldStyle(RowControls controls)
        {
            bool dark = ThemeVariant == WpgTheme.Dark;
            controls.Source.SetResourceReference(StyleProperty, dark ? "OpenVision.ControlComboBoxDarkStyle" : "OpenVision.ControlComboBoxStyle");
            string textStyle = dark ? "OpenVision.ControlTextBoxDarkStyle" : "OpenVision.ControlTextBoxStyle";
            controls.X.SetResourceReference(StyleProperty, textStyle);
            controls.Y.SetResourceReference(StyleProperty, textStyle);
        }

        private void SelectRow(int index)
        {
            selectedRow = index;
            for (int current = 0; current < rowControls.Count; current++)
            {
                RowControls controls = rowControls[current];
                bool selected = current == index;
                controls.Frame.SetResourceReference(BackgroundProperty, Brush + (selected ? "AccentSoftBrush" : "PanelBrush"));
                if (selected) { controls.Frame.SetResourceReference(BorderBrushProperty, Brush + "AccentBrush"); }
                else { controls.Frame.BorderBrush = Brushes.Transparent; }
                controls.Number.FontWeight = selected ? FontWeights.Bold : FontWeights.Normal;
                controls.Number.SetResourceReference(TextBlock.ForegroundProperty, Brush + (selected ? "TextBrush" : "SecondaryTextBrush"));
            }
            add.IsEnabled = Value != null && rowControls.Count < VisionPointFixtureRows.MaximumRows;
            moveUp.IsEnabled = Value != null && index > 0;
            moveDown.IsEnabled = Value != null && index < rowControls.Count - 1;
            delete.IsEnabled = Value != null && rowControls.Count > VisionPointFixtureRows.MinimumRows;
        }

        private List<VisionPointFixtureRow> GetDisplayedRows()
        {
            var rows = new List<VisionPointFixtureRow>(Value.Rows);
            while (rows.Count < rowControls.Count) { rows.Add(new VisionPointFixtureRow(null, null, null)); }
            return rows;
        }

        private void ChangeRow(int index, Func<VisionPointFixtureRow, VisionPointFixtureRow> edit)
        {
            List<VisionPointFixtureRow> rows = GetDisplayedRows();
            VisionPointFixtureRow updated = edit(rows[index]);
            if (updated == rows[index]) { return; }
            rows[index] = updated;
            Publish(rows);
        }

        private void AddRow()
        {
            if (!add.IsEnabled) { return; }
            List<VisionPointFixtureRow> rows = GetDisplayedRows();
            rows.Add(new VisionPointFixtureRow(string.Empty, string.Empty, string.Empty));
            PublishRows(rows, rows.Count - 1, focusSource: true);
        }

        private void MoveRow(int offset)
        {
            int target = selectedRow + offset;
            if (Value == null || target < 0 || target >= rowControls.Count) { return; }
            List<VisionPointFixtureRow> rows = GetDisplayedRows();
            (rows[selectedRow], rows[target]) = (rows[target], rows[selectedRow]);
            PublishRows(rows, target);
        }

        private void DeleteRow()
        {
            if (!delete.IsEnabled) { return; }
            List<VisionPointFixtureRow> rows = GetDisplayedRows();
            rows.RemoveAt(selectedRow);
            PublishRows(rows, Math.Min(selectedRow, rows.Count - 1));
        }

        private void PublishRows(List<VisionPointFixtureRow> rows, int index, bool focusSource = false)
        {
            selectedRow = index;
            Publish(rows);
            RenderRows();
            RowControls selected = rowControls[index];
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() =>
            {
                if (!selected.Frame.IsLoaded || selectedRow != index) { return; }
                selected.Frame.BringIntoView();
                if (focusSource) { selected.Source.Focus(); }
            }));
        }

        private void Publish(IEnumerable<VisionPointFixtureRow> rows)
        {
            publishing = true;
            try { SetCurrentValue(ValueProperty, new VisionPointFixtureRows(rows)); }
            finally { publishing = false; }
        }

        private sealed record RowControls(Border Frame, TextBlock Number, ImportedGeometrySourceComboBox Source, TextBox X, TextBox Y);

        private sealed class SourceText
        {
            private readonly Action<string> changed;
            private string text;

            internal SourceText(string text, Action<string> changed)
            {
                this.text = text ?? string.Empty;
                this.changed = changed;
            }

            public string Text
            {
                get => text;
                set
                {
                    if (text == value) { return; }
                    text = value;
                    changed(value);
                }
            }
        }

        private sealed class PairCountConverter : IValueConverter
        {
            internal static readonly PairCountConverter Instance = new PairCountConverter();

            public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
                value is string format ? string.Format(culture, format, parameter, VisionPointFixtureRows.MinimumRows, VisionPointFixtureRows.MaximumRows) : string.Empty;

            public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => Binding.DoNothing;
        }
    }
}
