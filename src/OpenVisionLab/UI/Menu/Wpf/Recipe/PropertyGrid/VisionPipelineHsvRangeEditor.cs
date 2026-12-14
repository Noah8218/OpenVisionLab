using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;

namespace OpenVisionLab
{
    // Binds the composite view to the same PropertyItemValue used by the scalar grid editors.
    internal sealed class VisionPipelineHsvRangeEditor : UserControl
    {
        private const string TextBrush = "OpenVision.Workbench.TextBrush";
        private const string SecondaryTextBrush = "OpenVision.Workbench.SecondaryTextBrush";
        private const string FieldBorderBrush = "OpenVision.Workbench.FieldBorderBrush";
        private const string ErrorBrush = "OpenVision.Workbench.NgBrush";
        private const string PanelBrush = "OpenVision.Workbench.PanelBrush";

        public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(
            nameof(Value), typeof(VisionHsvRangeValues), typeof(VisionPipelineHsvRangeEditor),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault,
                (source, change) => ((VisionPipelineHsvRangeEditor)source).Restore((VisionHsvRangeValues)change.NewValue)));

        private readonly TextBox hueMin;
        private readonly TextBox hueMax;
        private readonly TextBox saturationMin;
        private readonly TextBox saturationMax;
        private readonly TextBox valueMin;
        private readonly TextBox valueMax;
        private readonly VisionHueTrack hueTrack;
        private bool restoring;

        public VisionPipelineHsvRangeEditor()
        {
            var body = new StackPanel { Margin = new Thickness(12, 12, 12, 10) };
            var fields = new Grid();
            fields.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.65, GridUnitType.Star) });
            fields.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            fields.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            fields.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            for (int row = 0; row < 4; row++)
                fields.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            Add(fields, ColumnHeading("PropertyGrid.HsvRange.Minimum"), 0, 1);
            Add(fields, ColumnHeading("PropertyGrid.HsvRange.Maximum"), 0, 3);

            hueTrack = new VisionHueTrack { Height = 12, Margin = new Thickness(0, 4, 7, 1) };
            hueTrack.SetResourceReference(VisionHueTrack.TrackBackgroundProperty, PanelBrush);
            hueTrack.SetResourceReference(VisionHueTrack.MarkBrushProperty, TextBrush);
            (hueMin, hueMax) = AddRange(fields, 1, "H", "Hue", "0–179", hueTrack);
            (saturationMin, saturationMax) = AddRange(fields, 2, "S", "Saturation", "0–255");
            (valueMin, valueMax) = AddRange(fields, 3, "V", "Value", "0–255");
            body.Children.Add(fields);

            var note = Label("PropertyGrid.HsvRange.WrapHelp", SecondaryTextBrush);
            note.TextWrapping = TextWrapping.Wrap;
            note.Margin = new Thickness(0, 8, 0, 0);
            body.Children.Add(note);
            Content = body;
        }

        public VisionHsvRangeValues Value
        {
            get => (VisionHsvRangeValues)GetValue(ValueProperty);
            set => SetValue(ValueProperty, value);
        }

        internal static DataTemplate CreateTemplate()
        {
            var root = new FrameworkElementFactory(typeof(VisionPipelineHsvRangeEditor));
            root.SetBinding(ValueProperty, new Binding("Value")
            {
                Mode = BindingMode.TwoWay,
                UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged
            });
            return new DataTemplate { VisualTree = root };
        }

        private (TextBox Minimum, TextBox Maximum) AddRange(Grid grid, int row, string letter, string channel, string limits, UIElement track = null)
        {
            var caption = new StackPanel { Margin = new Thickness(0, 4, 6, 4), VerticalAlignment = VerticalAlignment.Center };
            var title = Label("PropertyGrid.HsvRange." + channel, TextBrush);
            title.Text = letter + "  " + title.Text;
            title.FontWeight = FontWeights.SemiBold;
            caption.Children.Add(title);
            var limitText = new TextBlock { Text = limits, FontSize = 11 };
            limitText.SetResourceReference(TextBlock.ForegroundProperty, SecondaryTextBrush);
            caption.Children.Add(limitText);
            if (track != null) { caption.Children.Add(track); }
            Add(grid, caption, row, 0);

            var minimum = Field(channel + "Min");
            var maximum = Field(channel + "Max");
            Add(grid, minimum, row, 1);
            var divider = new TextBlock
            {
                Text = "–", Margin = new Thickness(5, 0, 5, 0), VerticalAlignment = VerticalAlignment.Center
            };
            divider.SetResourceReference(TextBlock.ForegroundProperty, SecondaryTextBrush);
            Add(grid, divider, row, 2);
            Add(grid, maximum, row, 3);
            return (minimum, maximum);
        }

        private TextBox Field(string name)
        {
            var textBox = new TextBox
            {
                Margin = new Thickness(0, 4, 0, 4),
                HorizontalContentAlignment = HorizontalAlignment.Right,
                TextAlignment = TextAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
                VerticalContentAlignment = VerticalAlignment.Center
            };
            textBox.SetResourceReference(StyleProperty, "OpenVision.ControlTextBoxStyle");
            textBox.SetResourceReference(BackgroundProperty, PanelBrush);
            textBox.SetResourceReference(ForegroundProperty, TextBrush);
            textBox.SetResourceReference(TextBox.CaretBrushProperty, TextBrush);
            textBox.SetResourceReference(BorderBrushProperty, FieldBorderBrush);
            AutomationProperties.SetAutomationId(textBox, "Hsv" + name);
            AutomationProperties.SetName(textBox,
                OpenVisionLanguageService.T("PropertyGrid.Type.VisionPipelineHsvRangeProperty." + name + ".DisplayName"));
            textBox.TextChanged += OnEditorTextChanged;
            return textBox;
        }

        private void Restore(VisionHsvRangeValues values)
        {
            if (values == null || restoring) { return; }

            restoring = true;
            try
            {
                hueMin.Text = values.HueMin;
                hueMax.Text = values.HueMax;
                saturationMin.Text = values.SaturationMin;
                saturationMax.Text = values.SaturationMax;
                valueMin.Text = values.ValueMin;
                valueMax.Text = values.ValueMax;
                UpdateDisplay(values);
            }
            finally
            {
                restoring = false;
            }
        }

        private void OnEditorTextChanged(object sender, TextChangedEventArgs e)
        {
            if (restoring || Value == null) { return; }

            var values = new VisionHsvRangeValues(
                hueMin.Text, hueMax.Text, saturationMin.Text, saturationMax.Text, valueMin.Text, valueMax.Text);
            if (values == Value) { return; }

            restoring = true;
            try
            {
                SetCurrentValue(ValueProperty, values);
                UpdateDisplay(values);
            }
            finally
            {
                restoring = false;
            }
        }

        private void UpdateDisplay(VisionHsvRangeValues values)
        {
            int firstHue = VisionHsvRangeValues.Parse(values.HueMin);
            int lastHue = VisionHsvRangeValues.Parse(values.HueMax);
            bool validMinimumHue = firstHue is >= 0 and <= 179;
            bool validMaximumHue = lastHue is >= 0 and <= 179;
            ShowValidation(hueMin, validMinimumHue);
            ShowValidation(hueMax, validMaximumHue);
            hueTrack.SetRange(firstHue, lastHue);

            ShowValidation(
                saturationMin, saturationMax,
                VisionHsvRangeValues.IsOrderedByteRange(
                    VisionHsvRangeValues.Parse(values.SaturationMin), VisionHsvRangeValues.Parse(values.SaturationMax)));
            ShowValidation(
                valueMin, valueMax,
                VisionHsvRangeValues.IsOrderedByteRange(
                    VisionHsvRangeValues.Parse(values.ValueMin), VisionHsvRangeValues.Parse(values.ValueMax)));
        }

        private static void ShowValidation(TextBox field, bool valid) =>
            field.SetResourceReference(BorderBrushProperty, valid ? FieldBorderBrush : ErrorBrush);

        private static void ShowValidation(TextBox minimum, TextBox maximum, bool valid)
        {
            ShowValidation(minimum, valid);
            ShowValidation(maximum, valid);
        }

        private static TextBlock Label(string key, string brush)
        {
            var label = new TextBlock { Text = OpenVisionLanguageService.T(key) };
            label.SetResourceReference(TextBlock.ForegroundProperty, brush);
            return label;
        }

        private static TextBlock ColumnHeading(string key)
        {
            var heading = Label(key, SecondaryTextBrush);
            heading.TextAlignment = TextAlignment.Center;
            return heading;
        }

        private static void Add(Grid grid, UIElement element, int row, int column)
        {
            Grid.SetRow(element, row);
            Grid.SetColumn(element, column);
            grid.Children.Add(element);
        }
    }
}
