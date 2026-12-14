using MahApps.Metro.IconPacks;
using OpenVisionLab.Vision2D.Pipeline;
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
using WpgGrid = System.Windows.Controls.WpfPropertyGrid.PropertyGrid;
using WpgTheme = System.Windows.Controls.WpfPropertyGrid.PropertyGridThemeVariant;

namespace OpenVisionLab
{
    internal sealed class OpenVisionImportedStepEditor : IDisposable
    {
        private readonly OpenVisionWorkbenchToolViewModel owner;
        private readonly VisionToolPropertyGridHost grid;
        private readonly long token;
        private readonly bool isDraft;
        private readonly bool isCaliper;
        private readonly bool isGeometry;
        private readonly bool isMultiMatchMean;
        private readonly int stepIndex;
        private readonly ObservableCollection<string> sourceAChoices = new ObservableCollection<string>();
        private readonly ObservableCollection<string> sourceBChoices = new ObservableCollection<string>();
        private VisionPipelineStep source;
        private VisionPipelineStep sourceDraft;
        private string sourceError;
        private VisionPipelinePropertyContext propertyContext;
        private object parameters;

        internal OpenVisionImportedStepEditor(OpenVisionWorkbenchToolViewModel owner, OpenVisionRecipeContext context, int index,
            OpenVisionWorkbenchViewModel theme, string draftToolType = null)
        {
            this.owner = owner;
            stepIndex = index;
            isDraft = index < 0;
            string tool = isDraft ? draftToolType : owner.GetStepToolType(index);
            string normalized = VisionPipelineNormalizer.NormalizeToolType(tool);
            if (isDraft && normalized is not ("hsvrange" or "grayregionstatistics" or "labcolorrange" or "localspotrange"))
            {
                throw new ArgumentException("Unsupported draft tool.", nameof(draftToolType));
            }

            isCaliper = VisionPipelineCaliperPropertyAdapter.Supports(normalized);
            isGeometry = IsMappedGeometry(normalized);
            isMultiMatchMean = VisionPipelineMultiMatchMeanService.IsMultiMatchMean(normalized);
            bool isPair = normalized == "caliperedgepair";
            bool isHsv = normalized is "hsvrange" or "hsv" or "hsvmask" or "colorhsv" or "colormask";
            string nameKey = isCaliper ? (isPair ? "Workbench.Tool.CaliperPair" : "Workbench.Tool.Caliper")
                : normalized switch
                {
                    "hsvrange" => "VisionMenu.HsvRange",
                    "grayregionstatistics" => "VisionMenu.GrayRegionStatistics",
                    "hsv" or "hsvmask" or "colorhsv" or "colormask" => "VisionMenu.HSV",
                    "corner" => "Workbench.Tool.Corner",
                    "qrcode" => "Workbench.Tool.QrCode",
                    "labcolorrange" => "VisionMenu.LabColorRange",
                    "localspotrange" => "VisionMenu.LocalSpotRange",
                    "caliperpairtrack" => "Workbench.Tool.CaliperPairTrack",
                    "pointfixture" => "Workbench.Tool.PointFixture",
                    _ => null
                };
            string englishName = OpenVisionLanguageService.TryGetEntry(nameKey, out _, out string english)
                && !string.IsNullOrWhiteSpace(english) ? english : tool;
            if (isDraft)
            {
                source = new VisionPipelineStep
                {
                    ToolType = tool,
                    Name = OpenVisionLanguageService.T(nameKey),
                    InputLayer = VisionRecipeRunner.DefaultInputLayer,
                    Enabled = true
                };
                VisionPipelineColorStatisticsAdapter.ApplyRangeDraftDefaults(source);
            }

            var host = new Border();
            View = host;
            if (!isCaliper)
            {
                var dock = new DockPanel();
                var footer = new StackPanel { Margin = new Thickness(8, 6, 8, 8) };
                var error = new TextBlock { TextWrapping = TextWrapping.Wrap };
                error.SetBinding(TextBlock.TextProperty, new Binding(nameof(owner.ToolParameterError)) { Source = owner });
                var errorStyle = new Style(typeof(TextBlock));
                errorStyle.Setters.Add(new Setter(TextBlock.ForegroundProperty, new DynamicResourceExtension("OpenVision.Workbench.NgBrush")));
                var hideEmptyError = new DataTrigger { Binding = new Binding(nameof(owner.ToolParameterError)) { Source = owner }, Value = string.Empty };
                hideEmptyError.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Collapsed));
                errorStyle.Triggers.Add(hideEmptyError);
                error.Style = errorStyle;
                var action = new Button
                {
                    Command = isDraft ? owner.AddAfterCommand : owner.RunToCommand,
                    HorizontalAlignment = HorizontalAlignment.Right
                };
                action.SetResourceReference(FrameworkElement.StyleProperty, "OpenVision.Workbench.ButtonStyle");
                action.SetBinding(ContentControl.ContentProperty, new Binding(isDraft ? nameof(owner.AddAfterText) : "[Workbench.Command.RunToStep]") { Source = owner });
                if (isDraft) { AutomationProperties.SetAutomationId(action, "WorkbenchMappedToolAdd"); }
                footer.Children.Add(error);
                footer.Children.Add(action);
                DockPanel.SetDock(footer, Dock.Bottom);
                dock.Children.Add(footer);
                dock.Children.Add(host);
                View = new Border { Child = dock };
            }

            View.SetBinding(UIElement.IsEnabledProperty, new Binding(nameof(owner.CanEditParameters)) { Source = owner });
            if (theme != null)
            {
                View.SetBinding(OpenVisionWorkbenchThemeBehavior.ThemeNameProperty, new Binding(nameof(theme.ThemeName)) { Source = theme });
            }

            token = owner.Activate(context, new OpenVisionWorkbenchToolViewModel.EditorBinding
            {
                ToolName = tool,
                DisplayName = () => nameKey == null ? tool : OpenVisionLanguageService.T(nameKey),
                EnglishName = englishName,
                Icon = isCaliper ? PackIconMaterialKind.Ruler : isHsv ? PackIconMaterialKind.Palette : normalized switch
                {
                    "labcolorrange" => PackIconMaterialKind.PaletteSwatch,
                    "localspotrange" => PackIconMaterialKind.ContrastCircle,
                    _ => PackIconMaterialKind.Tools
                },
                ApplyStep = Load,
                LoadParameters = isDraft ? _ => CreateDraftParameters() : null,
                RestoreParameters = isDraft ? value => parameters = value : null,
                CaptureParameters = isDraft ? () => parameters : null,
                CreateDefaults = isDraft ? CreateDraftParameters : null,
                ApplyDraftRoute = isDraft ? ApplyDraftRoute : null,
                SupportsPipeline = isDraft,
                TemplateReady = () => true,
                CreateStep = Capture,
                GetParameterProblem = isCaliper ? null : GetParameterProblem,
                MergeCapturedStep = isCaliper ? null : MergeCapturedStep,
                CommitPendingEdits = () => grid?.Grid.TryCommitPendingEdit() != false,
                // Imported steps run through the existing run-to-step command with their upstream layers.
                IsRunning = () => false
            }, index);
            grid = VisionToolPropertyGridHost.Attach(host, parameters, (_, _) => owner.ParametersChanged(token));
            grid.SetCompactDensity(true);
            if (isHsv && parameters != null)
            {
                grid.Grid.SetFullWidthEditor(nameof(VisionPipelineHsvRangeProperty.RangeValues), VisionPipelineHsvRangeEditor.CreateTemplate());
            }
            if (parameters is VisionPipelinePointFixtureTableProperty)
            {
                grid.Grid.SetFullWidthEditor(
                    nameof(VisionPipelinePointFixtureTableProperty.PointPairs),
                    VisionPipelinePointFixtureTableEditor.CreateTemplate(owner, GetPointSourceChoices));
            }
            if (isGeometry && parameters != null)
            {
                grid.Grid.SetInlineEditor(parameters.GetType(), "SourceA", CreateSourceTemplate(sourceAChoices, "GeometrySourceA"));
                grid.Grid.SetInlineEditor(parameters.GetType(), "SourceB", CreateSourceTemplate(sourceBChoices, "GeometrySourceB"));
                if (VisionPipelineGeometryMeasureService.IsGeometryMeasure(tool))
                {
                    grid.Grid.SetInlineEditor(parameters.GetType(), "MeasurementMode", CreateGeometryModeTemplate());
                }
            }
            if (isMultiMatchMean && parameters != null)
            {
                grid.Grid.SetInlineEditor(parameters.GetType(), "SourceStep", CreateSourceTemplate(sourceAChoices, "MultiMatchMeanSource"));
            }
            if (parameters is VisionPipelineColorStatisticsAdapter.GrayRegionStatisticsProperty)
            {
                owner.RefreshRoute = RefreshSourceChoices;
                grid.Grid.SetInlineEditor(parameters.GetType(), nameof(VisionPipelineColorStatisticsAdapter.GrayRegionStatisticsProperty.MaskLayer),
                    CreateSourceTemplate(sourceAChoices, "GrayStatisticsMaskLayer", RefreshSourceChoices));
            }
        }

        internal Border View { get; }

        internal static bool SupportsMappedStep(string tool)
        {
            string type = VisionPipelineNormalizer.NormalizeToolType(tool);
            return IsMappedGeometry(type)
                || VisionPipelinePointFixtureService.IsPointFixture(type)
                || VisionPipelineMultiMatchMeanService.IsMultiMatchMean(type)
                || VisionPipelineOverlayMergeService.IsMergeTool(type)
                || type is "hsvrange" or "hsv" or "hsvmask" or "colorhsv" or "colormask" or "grayregionstatistics"
                    or "labcolorrange" or "localspotrange" or "caliperpairtrack"
                    or "circlegauge" or "referencedifference" or "pinarraygap" or "adjacentpingap" or "corner" or "qrcode"
                    or "curvebandprofile" or "darkbandcurve" or "outercornerintersection" or "brightobjectcorner";
        }

        private static bool IsMappedGeometry(string type) =>
            type is "linefixture" or "dualedgefixture" or "geometrymeasure" or "geometricmeasurement";

        private object CreateDraftParameters() => VisionPipelineStepPropertyMapper.CreateProperty(source, owner.GetPropertyContext(stepIndex));

        private void ApplyDraftRoute(VisionPipelineStep step)
        {
            var metadata = (VisionPipelineStepPropertyMapper.IPipelineStepMetadata)parameters;
            metadata.PipelineStepName = step.Name;
            metadata.InputLayer = step.InputLayer;
            metadata.OutputLayer = step.OutputLayer;
            RefreshSourceChoices();
            grid?.SelectObject(parameters);
        }

        private void Load(VisionPipelineStep step)
        {
            source = step;
            sourceDraft = null;
            sourceError = null;
            propertyContext = isGeometry || isMultiMatchMean || VisionPipelinePointFixtureService.IsPointFixture(step.ToolType)
                ? owner.GetPropertyContext(stepIndex) : VisionPipelinePropertyContext.Empty;
            parameters = isCaliper ? VisionPipelineCaliperPropertyAdapter.Create(step)
                : VisionPipelinePointFixtureService.IsPointFixture(step.ToolType)
                    ? new VisionPipelinePointFixtureTableProperty(step, propertyContext)
                    : VisionPipelineStepPropertyMapper.CreateProperty(step, propertyContext);
            RefreshSourceChoices();
            grid?.SelectObject(parameters);
        }

        private IEnumerable<string> GetPointSourceChoices() =>
            parameters is VisionPipelinePointFixtureTableProperty table ? table.GetPointSourceChoices() : Array.Empty<string>();

        private VisionPipelineStep Capture()
        {
            if (parameters is VisionPipelineCaliperPropertyAdapter caliper) { return caliper.Capture(); }
            RefreshSourceChoices();
            VisionPipelineStep captured = VisionPipelineStepEditService.CopyStep(source);
            if (!VisionPipelineStepPropertyMapper.ApplyProperty(captured, parameters))
            {
                sourceDraft = null;
                sourceError = null;
                return null;
            }
            captured.ToolType = source.ToolType;
            if (VisionPipelineReferenceDifferencePropertyAdapter.IsProperty(parameters))
            {
                VisionPipelineReferenceDifferencePropertyAdapter.PreserveImportedReferencePaths(source, captured);
            }
            if (!string.Equals(captured.OutputLayer, source.OutputLayer, StringComparison.Ordinal))
            {
                captured.OutputLayer = captured.OutputLayer?.Trim();
            }
            if (isDraft) { captured.InputLayer = captured.InputLayer?.Trim(); }
            if (isGeometry || isMultiMatchMean)
            {
                sourceDraft = captured;
                sourceError = propertyContext.GetImportedSourceError(captured);
            }
            else if (VisionPipelineMeasurementRangeTool.IsRangeTool(captured))
            {
                sourceDraft = captured;
                bool validateInput = isDraft || !string.Equals(captured.InputLayer, source.InputLayer, StringComparison.OrdinalIgnoreCase);
                sourceError = validateInput
                    ? VisionPipelineMeasurementRangeTool.GetSourceError(captured, VisionRecipeRunner.DefaultInputLayer, inputWasWritten: false)
                    : null;
            }
            return captured;
        }

        private string GetParameterProblem()
        {
            if (parameters is VisionPipelineStepPropertyMapper.IPipelineStepMetadata metadata
                && (isDraft || !string.Equals(metadata.OutputLayer, owner.OutputLayer, StringComparison.Ordinal)))
            {
                string outputError = owner.ValidateImportedOutput(metadata.OutputLayer, stepIndex);
                if (!string.IsNullOrEmpty(outputError)) { return outputError; }
                if (isDraft && string.IsNullOrWhiteSpace(metadata.InputLayer))
                {
                    return OpenVisionLanguageService.T("VisionTest.SelectInputLayer");
                }
            }
            if (sourceError != null)
            {
                return OpenVisionPipelineReviewResultPresenter.FormatWorkbenchValidation(sourceError, sourceDraft, stepIndex);
            }
            return (parameters as IVisionPipelineEditValidation)?.GetValidationProblem();
        }

        private void RefreshSourceChoices()
        {
            if (isGeometry)
            {
                Fill(sourceAChoices, VisionPipelineGeometryPropertyAdapter.GetSourceChoices(parameters, true));
                Fill(sourceBChoices, VisionPipelineGeometryPropertyAdapter.GetSourceChoices(parameters, false));
            }
            else if (isMultiMatchMean)
            {
                Fill(sourceAChoices, VisionPipelineMultiMatchMeanPropertyAdapter.GetSourceChoices(parameters));
            }
            else if (parameters is VisionPipelineColorStatisticsAdapter.GrayRegionStatisticsProperty gray)
            {
                gray.Context = owner.GetPropertyContext(stepIndex);
                Fill(sourceAChoices, gray.GetMaskLayerChoices());
            }
        }

        private static void Fill(ObservableCollection<string> target, IEnumerable<string> source)
        {
            string[] choices = source.ToArray();
            if (target.SequenceEqual(choices)) { return; }
            target.Clear();
            foreach (string value in choices) { target.Add(value); }
        }

        private DataTemplate CreateSourceTemplate(IEnumerable<string> choices, string automationId, Action refreshChoices = null)
        {
            var combo = new FrameworkElementFactory(typeof(ImportedGeometrySourceComboBox), "SourceEditor");
            combo.SetResourceReference(FrameworkElement.StyleProperty, "OpenVision.ControlComboBoxStyle");
            combo.SetValue(ComboBox.IsEditableProperty, true);
            combo.SetValue(ComboBox.StaysOpenOnEditProperty, true);
            combo.SetValue(ItemsControl.IsTextSearchEnabledProperty, false);
            combo.SetValue(ItemsControl.ItemsSourceProperty, choices);
            combo.SetValue(AutomationProperties.AutomationIdProperty, automationId);
            if (refreshChoices != null) { combo.SetValue(ImportedGeometrySourceComboBox.RefreshChoicesProperty, refreshChoices); }
            combo.SetBinding(ImportedGeometrySourceComboBox.SourceValueProperty, new Binding("StringValue")
            {
                Mode = BindingMode.TwoWay,
                UpdateSourceTrigger = UpdateSourceTrigger.Explicit,
                NotifyOnSourceUpdated = true
            });
            combo.AddHandler(Binding.SourceUpdatedEvent, new EventHandler<DataTransferEventArgs>((_, eventArgs) =>
            {
                if (eventArgs.Property == ImportedGeometrySourceComboBox.SourceValueProperty) { owner.ParametersChanged(token); }
            }));
            return CreateThemedComboTemplate(combo);
        }

        private static DataTemplate CreateGeometryModeTemplate()
        {
            var label = new FrameworkElementFactory(typeof(TextBlock));
            label.SetBinding(TextBlock.TextProperty, new Binding { Converter = new GeometryModeLabelConverter() });
            var combo = new FrameworkElementFactory(typeof(ComboBox), "SourceEditor");
            combo.SetResourceReference(FrameworkElement.StyleProperty, "OpenVision.ControlComboBoxStyle");
            combo.SetValue(ItemsControl.ItemsSourceProperty, Enum.GetValues<GeometryMeasurementMode>());
            combo.SetValue(ItemsControl.ItemTemplateProperty, new DataTemplate { VisualTree = label });
            combo.SetValue(AutomationProperties.AutomationIdProperty, "GeometryMeasurementMode");
            combo.SetBinding(ComboBox.SelectedItemProperty, new Binding("Value")
            {
                Mode = BindingMode.TwoWay,
                UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged
            });
            return CreateThemedComboTemplate(combo);
        }

        private static DataTemplate CreateThemedComboTemplate(FrameworkElementFactory combo)
        {
            var template = new DataTemplate { VisualTree = combo };
            var darkTheme = new DataTrigger
            {
                Binding = new Binding(nameof(WpgGrid.ThemeVariant))
                {
                    RelativeSource = new RelativeSource(RelativeSourceMode.FindAncestor, typeof(WpgGrid), 1)
                },
                Value = WpgTheme.Dark
            };
            darkTheme.Setters.Add(new Setter(FrameworkElement.StyleProperty,
                new DynamicResourceExtension("OpenVision.ControlComboBoxDarkStyle"), "SourceEditor"));
            template.Triggers.Add(darkTheme);
            return template;
        }

        private sealed class GeometryModeLabelConverter : IValueConverter
        {
            public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
                value is GeometryMeasurementMode mode ? OpenVisionLanguageService.T("Workbench.GeometryMeasure.Mode." + mode) : string.Empty;

            public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => Binding.DoNothing;
        }

        private static void MergeCapturedStep(VisionPipelineStep current, VisionPipelineStep previous, VisionPipelineStep captured)
        {
            // These adapters carry the original XML, so a removed key was an edit returned to an omitted default.
            foreach (string key in previous.Parameters.Keys)
            {
                if (!captured.Parameters.Keys.Contains(key, StringComparer.OrdinalIgnoreCase))
                {
                    string existing = FindParameterKey(current.Parameters, key);
                    if (existing != null) { current.Parameters.Remove(existing); }
                }
            }
            foreach (KeyValuePair<string, string> parameter in captured.Parameters)
            {
                if (!previous.Parameters.TryGetValue(parameter.Key, out string value) || value != parameter.Value)
                {
                    string key = FindParameterKey(current.Parameters, parameter.Key) ?? parameter.Key;
                    current.Parameters[key] = parameter.Value;
                }
            }
            current.Name = PreferEdit(current.Name, previous.Name, captured.Name);
            current.InputLayer = PreferEdit(current.InputLayer, previous.InputLayer, captured.InputLayer);
            current.OutputLayer = PreferEdit(current.OutputLayer, previous.OutputLayer, captured.OutputLayer);
            current.Enabled = PreferEdit(current.Enabled, previous.Enabled, captured.Enabled);
            current.UseAcceptance = PreferEdit(current.UseAcceptance, previous.UseAcceptance, captured.UseAcceptance);
            current.ExpectedSuccess = PreferEdit(current.ExpectedSuccess, previous.ExpectedSuccess, captured.ExpectedSuccess);
            current.MaxElapsedMilliseconds = PreferEdit(current.MaxElapsedMilliseconds, previous.MaxElapsedMilliseconds, captured.MaxElapsedMilliseconds);
            current.RequiredMessageText = PreferEdit(current.RequiredMessageText, previous.RequiredMessageText, captured.RequiredMessageText);
            current.AcceptanceMetricName = PreferEdit(current.AcceptanceMetricName, previous.AcceptanceMetricName, captured.AcceptanceMetricName);
            current.UseAcceptanceMetricMinimum = PreferEdit(current.UseAcceptanceMetricMinimum, previous.UseAcceptanceMetricMinimum, captured.UseAcceptanceMetricMinimum);
            current.AcceptanceMetricMinimum = PreferEdit(current.AcceptanceMetricMinimum, previous.AcceptanceMetricMinimum, captured.AcceptanceMetricMinimum);
            current.UseAcceptanceMetricMaximum = PreferEdit(current.UseAcceptanceMetricMaximum, previous.UseAcceptanceMetricMaximum, captured.UseAcceptanceMetricMaximum);
            current.AcceptanceMetricMaximum = PreferEdit(current.AcceptanceMetricMaximum, previous.AcceptanceMetricMaximum, captured.AcceptanceMetricMaximum);
        }

        private static T PreferEdit<T>(T current, T previous, T captured) =>
            EqualityComparer<T>.Default.Equals(previous, captured) ? current : captured;

        private static string FindParameterKey(IDictionary<string, string> parameters, string name) =>
            parameters.Keys.FirstOrDefault(key => string.Equals(key, name, StringComparison.OrdinalIgnoreCase));

        public void Dispose()
        {
            if (isDraft && owner.IsActive(token)) { owner.CommitPendingEdits(); }
            owner.Deactivate(token);
            grid.Dispose();
            View.Child = null;
        }
    }

    internal sealed class ImportedGeometrySourceComboBox : ComboBox
    {
        internal static readonly DependencyProperty SourceValueProperty = DependencyProperty.Register(
            nameof(SourceValue), typeof(string), typeof(ImportedGeometrySourceComboBox),
            new PropertyMetadata(string.Empty, OnSourceValueChanged));
        internal static readonly DependencyProperty RefreshChoicesProperty = DependencyProperty.Register(
            nameof(RefreshChoices), typeof(Action), typeof(ImportedGeometrySourceComboBox));

        private TextBox input;
        private bool updatingItems;

        public string SourceValue => (string)GetValue(SourceValueProperty);
        public Action RefreshChoices => (Action)GetValue(RefreshChoicesProperty);

        public override void OnApplyTemplate()
        {
            if (input != null) { input.TextChanged -= OnEditorTextChanged; }
            base.OnApplyTemplate();
            input = GetTemplateChild("PART_EditableTextBox") as TextBox;
            if (input != null) { input.TextChanged += OnEditorTextChanged; }
        }

        protected override void OnItemsChanged(NotifyCollectionChangedEventArgs e)
        {
            bool wasUpdatingItems = updatingItems;
            updatingItems = true;
            try
            {
                // WPF may clear the editable text when a candidate is removed.
                base.OnItemsChanged(e);
                SetCurrentValue(TextProperty, SourceValue ?? string.Empty);
            }
            finally { updatingItems = wasUpdatingItems; }
        }

        protected override void OnSelectionChanged(SelectionChangedEventArgs e)
        {
            base.OnSelectionChanged(e);
            if (SelectedItem is string selected) { WriteSource(selected); }
        }

        protected override void OnDropDownOpened(EventArgs e)
        {
            RefreshChoices?.Invoke();
            base.OnDropDownOpened(e);
        }

        private static void OnSourceValueChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
        {
            var combo = (ImportedGeometrySourceComboBox)sender;
            combo.SetCurrentValue(TextProperty, e.NewValue as string ?? string.Empty);
        }

        private void OnEditorTextChanged(object sender, TextChangedEventArgs e) => WriteSource(input.Text);

        private void WriteSource(string value)
        {
            if (updatingItems || string.Equals(SourceValue, value, StringComparison.Ordinal)) { return; }
            SetCurrentValue(SourceValueProperty, value);
            GetBindingExpression(SourceValueProperty)?.UpdateSource();
        }
    }
}
