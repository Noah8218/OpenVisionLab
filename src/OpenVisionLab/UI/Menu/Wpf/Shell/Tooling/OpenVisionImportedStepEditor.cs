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
        private readonly bool isGeometryDraft;
        private readonly bool isPointFixtureDraft;
        private readonly bool isMultiMatchMean;
        private readonly bool isMultiMatchDraft;
        private readonly bool isOverlayMerge;
        private readonly bool isOverlayDraft;
        private readonly int stepIndex;
        private readonly ObservableCollection<string> sourceAChoices = new ObservableCollection<string>();
        private readonly ObservableCollection<string> sourceBChoices = new ObservableCollection<string>();
        private readonly ObservableCollection<string> profileMetricChoices = new ObservableCollection<string>();
        private readonly ObservableCollection<string> poseChoices = new();
        private readonly OpenVisionLayoutSitesEditor layoutEditor;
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
            if (isDraft && !SupportsDraftTool(normalized))
            {
                throw new ArgumentException("Unsupported draft tool.", nameof(draftToolType));
            }

            isCaliper = VisionPipelineCaliperPropertyAdapter.Supports(normalized);
            isGeometry = IsMappedGeometry(normalized);
            isGeometryDraft = isDraft && isGeometry;
            isPointFixtureDraft = isDraft && VisionPipelinePointFixtureService.IsPointFixture(normalized);
            isMultiMatchMean = VisionPipelineMultiMatchMeanService.IsMultiMatchMean(normalized);
            isMultiMatchDraft = isDraft && isMultiMatchMean;
            isOverlayMerge = VisionPipelineOverlayMergeService.IsMergeTool(normalized);
            isOverlayDraft = isDraft && isOverlayMerge;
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
                    "circlegauge" => "Workbench.Tool.CircleGauge",
                    "geometrymeasure" or "geometricmeasurement" => "Workbench.Tool.GeometryMeasure",
                    "linefixture" or "dualedgefixture" => "Workbench.Tool.LineFixture",
                    "labcolorrange" => "VisionMenu.LabColorRange",
                    "localspotrange" => "VisionMenu.LocalSpotRange",
                    "caliperpairtrack" => "Workbench.Tool.CaliperPairTrack",
                    "pointfixture" => "Workbench.Tool.PointFixture",
                    "multimatchmean" or "multifixturemean" => "Workbench.Tool.MultiMatchMean",
                    "referencedifference" => "Workbench.Tool.ReferenceDifference",
                    "overlaymerge" or "resultmerge" or "mergeresult" => "Workbench.Tool.OverlayMerge",
                    "pinarraygap" or "adjacentpingap" => "Workbench.Tool.PinArrayGap",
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
                    OutputDisplayOnly = isOverlayDraft,
                    Enabled = true
                };
                VisionPipelineColorStatisticsAdapter.ApplyRangeDraftDefaults(source);
                if (normalized == "pinarraygap")
                {
                    source.Parameters["USE_ROI"] = bool.TrueString;
                    source.Parameters["MeasurementMode"] = nameof(PinArrayGapMeasurementMode.EdgeGap);
                    source.Parameters[VisionPipelineStepParameterSchema.PinArrayGapAxisParameter] = nameof(PinArrayGapMeasurementAxis.Horizontal);
                }
                if (normalized == "referencedifference")
                {
                    source.Parameters[VisionPipelineStepParameterSchema.ReferenceDifferenceOutputDifferenceParameter] = bool.TrueString;
                }
                if (isGeometryDraft && normalized == "geometrymeasure")
                {
                    source.Parameters[VisionPipelineGeometryMeasureService.ModeParameter] = nameof(GeometryMeasurementMode.PointPointDistance);
                    if (owner.DraftSource is { Tool: "GeometryMeasure", Reference: not null } route)
                    {
                        int split = route.Reference.LastIndexOf('/');
                        source.InputLayer = route.Layer;
                        source.Parameters[VisionPipelineGeometryMeasureService.ModeParameter] = route.Field;
                        source.Parameters[VisionPipelineGeometryMeasureService.SourceStepAParameter] = route.Reference[..split];
                        source.Parameters[VisionPipelineGeometryMeasureService.SourceFeatureAParameter] = route.Reference[(split + 1)..];
                    }
                }
                if (isPointFixtureDraft)
                {
                    source.Parameters[VisionPipelinePointFixtureService.EstimateScaleParameter] = bool.FalseString;
                    source.Parameters[VisionPipelineFixtureFrameService.PublishParameter] = bool.TrueString;
                }
                if (isMultiMatchDraft)
                {
                    source.UseAcceptance = true;
                    source.ExpectedSuccess = true;
                    source.AcceptanceMetricName = VisionPipelineMultiMatchMeanService.InstanceAggregatePassedMetric;
                    source.UseAcceptanceMetricMinimum = true;
                    source.AcceptanceMetricMinimum = 1;
                    source.UseAcceptanceMetricMaximum = true;
                    source.AcceptanceMetricMaximum = 1;
                }
            }

            var host = new Border();
            FrameworkElement content = normalized == "rotatedcaliper" ? CreateCaliperRepeatPanel(host, owner, theme) : host;
            View = new Border();
            if (isDraft || !isCaliper)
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
                if (VisionPipelineGeometryMeasureService.IsGeometryMeasure(tool))
                {
                    layoutEditor = new OpenVisionLayoutSitesEditor(owner, sites =>
                    {
                        VisionPipelineGeometryPropertyAdapter.SetSites(parameters, sites);
                        grid.RefreshSelectedObject();
                        owner.ParametersChanged(token);
                    });
                    footer.Children.Add(CreateSiteActions());
                    if (!isDraft)
                    {
                        var preview = new Button { Command = owner.PreviewAcceptanceCommand, HorizontalAlignment = HorizontalAlignment.Left };
                        preview.SetResourceReference(FrameworkElement.StyleProperty, "OpenVision.Workbench.ButtonStyle");
                        preview.SetBinding(ContentControl.ContentProperty, new Binding("[Workbench.Acc.Preview]") { Source = owner });
                        preview.SetBinding(UIElement.VisibilityProperty, new Binding(nameof(owner.UseAcceptance))
                            { Source = owner, Converter = new BooleanToVisibilityConverter() });
                        AutomationProperties.SetAutomationId(preview, "WorkbenchAcceptancePreview");
                        footer.Children.Add(preview);
                        var comparison = new TextBlock { TextWrapping = TextWrapping.Wrap };
                        comparison.SetBinding(TextBlock.TextProperty, new Binding(nameof(owner.AcceptancePreview)) { Source = owner });
                        footer.Children.Add(comparison);
                    }
                }
                var teaching = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 4) };
                AutomationProperties.SetAutomationId(teaching, "WorkbenchTeachingSummary");
                teaching.SetResourceReference(TextBlock.ForegroundProperty, "OpenVision.Workbench.SecondaryTextBrush");
                teaching.SetBinding(TextBlock.TextProperty, new Binding(nameof(owner.TeachingSummary)) { Source = owner });
                var teachingStyle = new Style(typeof(TextBlock));
                var hideEmptyTeaching = new Trigger { Property = TextBlock.TextProperty, Value = string.Empty };
                hideEmptyTeaching.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Collapsed));
                teachingStyle.Triggers.Add(hideEmptyTeaching);
                teaching.Style = teachingStyle;
                footer.Children.Add(teaching);
                footer.Children.Add(error);
                footer.Children.Add(action);
                DockPanel.SetDock(footer, Dock.Bottom);
                dock.Children.Add(footer);
                dock.Children.Add(content);
                content = dock;
            }
            View.Child = content;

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
                Icon = isCaliper ? (isPair ? PackIconMaterialKind.SwapHorizontal : PackIconMaterialKind.VectorLine)
                    : isHsv ? PackIconMaterialKind.Palette : normalized switch
                {
                    "labcolorrange" => PackIconMaterialKind.PaletteSwatch,
                    "localspotrange" => PackIconMaterialKind.ContrastCircle,
                    "corner" => PackIconMaterialKind.CropFree,
                    "qrcode" => PackIconMaterialKind.Qrcode,
                    "circlegauge" => PackIconMaterialKind.VectorCircle,
                    "caliperpairtrack" => PackIconMaterialKind.AxisArrow,
                    "geometrymeasure" or "geometricmeasurement" => PackIconMaterialKind.VectorRectangle,
                    "linefixture" or "dualedgefixture" => PackIconMaterialKind.Target,
                    "pointfixture" => PackIconMaterialKind.LinkVariant,
                    "multimatchmean" or "multifixturemean" => PackIconMaterialKind.Brightness6,
                    "referencedifference" => PackIconMaterialKind.ImageMultipleOutline,
                    "overlaymerge" or "resultmerge" or "mergeresult" => PackIconMaterialKind.LayersOutline,
                    "pinarraygap" or "adjacentpingap" => PackIconMaterialKind.ArrowExpandHorizontal,
                    _ => PackIconMaterialKind.Tools
                },
                ApplyStep = Load,
                LoadParameters = isDraft ? _ => CreateDraftParameters() : null,
                RestoreParameters = isDraft ? value => parameters = value : null,
                CaptureParameters = isDraft ? () => parameters : null,
                CreateDefaults = isDraft ? CreateDraftParameters : null,
                ApplyDraftRoute = isDraft ? ApplyDraftRoute : null,
                InitializeTestRoute = isOverlayDraft ? step => step.OutputDisplayOnly = true : null,
                SupportsPipeline = isDraft,
                TemplateReady = () => true,
                CreateStep = Capture,
                GetParameterProblem = isCaliper && !isDraft ? null : GetParameterProblem,
                MergeCapturedStep = isCaliper && !isDraft ? null : MergeCapturedStep,
                CommitPendingEdits = () => grid?.Grid.TryCommitPendingEdit() != false,
                // Imported steps run through the existing run-to-step command with their upstream layers.
                IsRunning = () => false
            }, index);
            grid = VisionToolPropertyGridHost.Attach(host, parameters, (_, _) => owner.ParametersChanged(token));
            grid.SetCompactDensity(true);
            if (parameters is VisionPipelineCaliperPropertyAdapter caliper)
            {
                ConfigureCaliperPolarityEditors(grid.Grid, caliper);
                grid.RefreshSelectedObject();
            }
            else if (parameters is CaliperPairTrackProperty)
            {
                ConfigurePairTrackPolarityEditor(grid.Grid, () => owner.ParametersChanged(token));
                grid.RefreshSelectedObject();
            }
            if (VisionPipelinePinArrayGapPropertyAdapter.IsProperty(parameters))
            {
                ConfigurePinArrayGapEditors(grid.Grid, () => owner.ParametersChanged(token));
                grid.RefreshSelectedObject();
            }
            if (VisionPipelineReferenceDifferencePropertyAdapter.IsProperty(parameters))
            {
                ConfigureReferenceIntermediateEditor(grid.Grid, parameters.GetType());
                grid.RefreshSelectedObject();
            }
            if (isHsv && parameters != null)
            {
                grid.Grid.SetFullWidthEditor(nameof(VisionPipelineHsvRangeProperty.RangeValues), VisionPipelineHsvRangeEditor.CreateTemplate());
            }
            if (parameters is VisionPipelinePointFixtureTableProperty)
            {
                grid.Grid.SetFullWidthEditor(
                    nameof(VisionPipelinePointFixtureTableProperty.PointPairs),
                    VisionPipelinePointFixtureTableEditor.CreateTemplate(owner, GetPointSourceChoices));
                if (isPointFixtureDraft) { owner.RefreshRoute = RefreshSourceChoices; }
            }
            if (isGeometry && parameters != null)
            {
                Action refresh = isGeometryDraft ? RefreshSourceChoices : null;
                bool isGeometryMeasure = VisionPipelineGeometryMeasureService.IsGeometryMeasure(tool);
                grid.Grid.SetInlineEditor(parameters.GetType(), "SourceA", CreateSourceTemplate(sourceAChoices, "GeometrySourceA", refresh,
                    readOnly: isGeometryDraft, pointCollectionReadOnly: isGeometryMeasure));
                grid.Grid.SetInlineEditor(parameters.GetType(), "SourceB", CreateSourceTemplate(sourceBChoices, "GeometrySourceB", refresh, readOnly: isGeometryDraft));
                if (isGeometryDraft) { owner.RefreshRoute = RefreshSourceChoices; }
                if (isGeometryMeasure)
                {
                    grid.Grid.SetInlineEditor(parameters.GetType(), "MeasurementMode", CreateGeometryModeTemplate());
                    grid.Grid.SetInlineEditor(parameters.GetType(), "LayoutPoseStep", CreateSourceTemplate(poseChoices, "GeometryPoseStep", RefreshSourceChoices, readOnly: true));
                    grid.Grid.SetInlineEditor(parameters.GetType(), "Calculation", CreateOperationTemplate("Calculation", VisionPipelineScalarCalculation.Operations));
                    grid.Grid.SetInlineEditor(parameters.GetType(), "SortDirection", CreateOperationTemplate("SortDirection", VisionPipelineResultSeries.Orders));
                    grid.Grid.SetInlineEditor(parameters.GetType(), "SetOperation", CreateOperationTemplate("SetOperation", VisionPipelineResultSeries.Operations));
                    DataTemplate sourceA = CreateSourceTemplate(sourceAChoices, "GeometrySourceA", RefreshSourceChoices, readOnly: true);
                    DataTemplate sourceB = CreateSourceTemplate(sourceBChoices, "GeometrySourceB", RefreshSourceChoices, readOnly: true);
                    foreach (string propertyName in VisionPipelineGeometryPropertyAdapter.TypedSourceAProperties)
                    {
                        grid.Grid.SetInlineEditor(parameters.GetType(), propertyName, sourceA);
                    }
                    foreach (string propertyName in VisionPipelineGeometryPropertyAdapter.TypedSourceBProperties)
                    {
                        grid.Grid.SetInlineEditor(parameters.GetType(), propertyName, sourceB);
                    }
                    grid.Grid.SetInlineEditor(parameters.GetType(), VisionPipelineGeometryPropertyAdapter.ProfileAcceptanceMetricProperty,
                        CreateSourceTemplate(profileMetricChoices, "GeometryAcceptanceMetric", RefreshSourceChoices, readOnly: true));
                }
                if (isGeometryDraft || isGeometryMeasure) { grid.RefreshSelectedObject(); }
            }
            if (isMultiMatchMean && parameters != null)
            {
                Action refresh = isMultiMatchDraft ? RefreshSourceChoices : null;
                grid.Grid.SetInlineEditor(parameters.GetType(), "SourceStep",
                    CreateSourceTemplate(sourceAChoices, "MultiMatchMeanSource", refresh, readOnly: isMultiMatchDraft));
                if (isMultiMatchDraft)
                {
                    owner.RefreshRoute = RefreshSourceChoices;
                    grid.RefreshSelectedObject();
                }
            }
            if (VisionPipelineOverlayMergePropertyAdapter.UsesChecklist(parameters))
            {
                owner.RefreshRoute = RefreshSourceChoices;
                RefreshSourceChoices();
                grid.Grid.SetFullWidthEditor("SourceSteps", VisionPipelineOverlaySourceChecklist.CreateTemplate(sourceAChoices));
            }
            if (parameters is VisionPipelineColorStatisticsAdapter.GrayRegionStatisticsProperty)
            {
                owner.RefreshRoute = RefreshSourceChoices;
                grid.Grid.SetInlineEditor(parameters.GetType(), nameof(VisionPipelineColorStatisticsAdapter.GrayRegionStatisticsProperty.MaskLayer),
                    CreateSourceTemplate(sourceAChoices, "GrayStatisticsMaskLayer", RefreshSourceChoices));
            }
        }

        private static ScrollViewer CreateCaliperRepeatPanel(Border host, OpenVisionWorkbenchToolViewModel owner, OpenVisionWorkbenchViewModel theme)
        {
            var fields = new StackPanel();
            fields.Resources.MergedDictionaries.Add(new SharedResourceDictionary
            {
                Source = new Uri("/OpenVisionLab;component/UI/VisionTest/Wpf/Tooling/Presentation/VisionToolWpfTheme.xaml", UriKind.Relative)
            });
            if (theme != null)
            {
                fields.SetBinding(OpenVisionWorkbenchThemeBehavior.ThemeNameProperty, new Binding(nameof(theme.ThemeName)) { Source = theme });
            }
            fields.Children.Add(host);

            var converter = new BooleanToVisibilityConverter();
            var repeat = new ContentControl { Content = owner.RepeatMatches, Margin = new Thickness(0, 6, 0, 6) };
            repeat.SetResourceReference(ContentControl.ContentTemplateProperty, "VisionTool.WorkbenchRepeatMatchTemplate");
            repeat.SetBinding(UIElement.VisibilityProperty,
                new Binding(nameof(OpenVisionWorkbenchMatchRepeatEditor.Available)) { Source = owner.RepeatMatches, Converter = converter });
            AutomationProperties.SetAutomationId(repeat, "WorkbenchMatchRepeat");
            fields.Children.Add(repeat);

            var acceptance = new ContentControl { Content = owner, Margin = new Thickness(0, 0, 0, 6) };
            acceptance.SetResourceReference(ContentControl.ContentTemplateProperty, "VisionTool.WorkbenchAcceptanceTemplate");
            acceptance.SetBinding(UIElement.VisibilityProperty,
                new Binding(nameof(OpenVisionWorkbenchMatchRepeatEditor.Enabled)) { Source = owner.RepeatMatches, Converter = converter });
            AutomationProperties.SetAutomationId(acceptance, "WorkbenchToolAcceptance");
            fields.Children.Add(acceptance);

            return new ScrollViewer
            {
                Content = fields,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto
            };
        }

        internal Border View { get; }

        internal static bool SupportsDraftTool(string normalizedType) =>
            normalizedType is "hsvrange" or "grayregionstatistics" or "labcolorrange" or "localspotrange" or "corner" or "qrcode" or "circlegauge"
                or "rotatedcaliper" or "caliperedgepair" or "caliperpairtrack" or "geometrymeasure" or "linefixture" or "pointfixture" or "multimatchmean"
                or "referencedifference" or "overlaymerge" or "pinarraygap";

        internal static bool SupportsMappedStep(string tool)
        {
            string type = VisionPipelineNormalizer.NormalizeToolType(tool);
            return SupportsDraftTool(type)
                || IsMappedGeometry(type)
                || VisionPipelinePointFixtureService.IsPointFixture(type)
                || VisionPipelineMultiMatchMeanService.IsMultiMatchMean(type)
                || VisionPipelineOverlayMergeService.IsMergeTool(type)
                || type is "hsv" or "hsvmask" or "colorhsv" or "colormask"
                    or "adjacentpingap"
                    or "curvebandprofile" or "darkbandcurve" or "outercornerintersection" or "brightobjectcorner";
        }

        private static bool IsMappedGeometry(string type) =>
            type is "linefixture" or "dualedgefixture" or "geometrymeasure" or "geometricmeasurement";

        private object CreateDraftParameters()
        {
            if (isCaliper) { return VisionPipelineCaliperPropertyAdapter.Create(source, isDraft: true); }
            VisionPipelinePropertyContext context = owner.GetPropertyContext(stepIndex);
            if (isPointFixtureDraft)
            {
                var table = new VisionPipelinePointFixtureTableProperty(source, context);
                table.SetDraftContext(context);
                return table;
            }
            object draft = VisionPipelineStepPropertyMapper.CreateProperty(source, context);
            VisionPipelineGeometryPropertyAdapter.SetCircleGaugeDraftInputSize(draft, owner.GetDraftInputImageSize);
            VisionPipelinePinArrayGapPropertyAdapter.SetDraftMode(draft, owner.GetDraftInputImageSize);
            VisionPipelineReferenceDifferencePropertyAdapter.SetDraftMode(draft);
            VisionPipelineOverlayMergePropertyAdapter.SetChecklistContext(draft, context, isOverlayDraft);
            return draft;
        }

        private void ApplyDraftRoute(VisionPipelineStep step)
        {
            if (parameters is VisionPipelineCaliperPropertyAdapter caliper)
            {
                caliper.PipelineStepName = step.Name;
                caliper.InputLayer = step.InputLayer;
                caliper.OutputLayer = step.OutputLayer;
            }
            else
            {
                var metadata = (VisionPipelineStepPropertyMapper.IPipelineStepMetadata)parameters;
                metadata.PipelineStepName = step.Name;
                metadata.InputLayer = step.InputLayer;
                metadata.OutputLayer = step.OutputLayer;
            }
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
            if (parameters is VisionPipelineCaliperPropertyAdapter caliper)
            {
                VisionPipelineStep caliperStep = caliper.Capture();
                if (isDraft)
                {
                    caliperStep.InputLayer = caliperStep.InputLayer?.Trim();
                    caliperStep.OutputLayer = caliperStep.OutputLayer?.Trim();
                }
                return caliperStep;
            }
            RefreshSourceChoices();
            VisionPipelineStep captured = VisionPipelineStepEditService.CopyStep(source);
            if (!VisionPipelineStepPropertyMapper.ApplyProperty(captured, parameters))
            {
                sourceDraft = null;
                sourceError = null;
                return null;
            }
            captured.ToolType = source.ToolType;
            if (!string.Equals(captured.OutputLayer, source.OutputLayer, StringComparison.Ordinal))
            {
                captured.OutputLayer = captured.OutputLayer?.Trim();
            }
            if (isDraft) { captured.InputLayer = captured.InputLayer?.Trim(); }
            if ((isGeometry && !isGeometryDraft) || (isMultiMatchMean && !isMultiMatchDraft))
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
            if (isDraft && parameters is VisionPipelineCaliperPropertyAdapter caliper)
            {
                string outputError = owner.ValidateImportedOutput(caliper.OutputLayer, stepIndex);
                if (!string.IsNullOrEmpty(outputError)) { return outputError; }
                if (string.IsNullOrWhiteSpace(caliper.InputLayer)) { return OpenVisionLanguageService.T("VisionTest.SelectInputLayer"); }
                return caliper.GetDraftProblem();
            }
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
                if (isGeometryDraft)
                {
                    VisionPipelineGeometryPropertyAdapter.SetGeometryDraftContext(parameters, owner.GetPropertyContext(stepIndex));
                }
                Fill(sourceAChoices, VisionPipelineGeometryPropertyAdapter.GetSourceChoices(parameters, true));
                Fill(sourceBChoices, VisionPipelineGeometryPropertyAdapter.GetSourceChoices(parameters, false));
                layoutEditor?.Refresh(VisionPipelineGeometryPropertyAdapter.GetSites(parameters));
                Fill(poseChoices, VisionPipelineGeometryPropertyAdapter.GetPoseChoices(parameters));
                Fill(profileMetricChoices, VisionPipelineGeometryPropertyAdapter.GetProfileMetricNames(parameters) ?? Array.Empty<string>());
            }
            else if (isPointFixtureDraft && parameters is VisionPipelinePointFixtureTableProperty table)
            {
                table.SetDraftContext(owner.GetPropertyContext(stepIndex));
            }
            else if (isMultiMatchMean)
            {
                if (isMultiMatchDraft)
                {
                    VisionPipelineMultiMatchMeanPropertyAdapter.SetDraftContext(parameters, owner.GetPropertyContext(stepIndex));
                }
                Fill(sourceAChoices, VisionPipelineMultiMatchMeanPropertyAdapter.GetSourceChoices(parameters));
            }
            else if (isOverlayMerge && VisionPipelineOverlayMergePropertyAdapter.UsesChecklist(parameters))
            {
                VisionPipelineOverlayMergePropertyAdapter.SetChecklistContext(parameters, owner.GetPropertyContext(stepIndex), isOverlayDraft);
                Fill(sourceAChoices, VisionPipelineOverlayMergePropertyAdapter.GetSourceChoices(parameters));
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

        private DataTemplate CreateSourceTemplate(IEnumerable<string> choices, string automationId, Action refreshChoices = null,
            bool readOnly = false, bool pointCollectionReadOnly = false)
        {
            var combo = new FrameworkElementFactory(typeof(ImportedGeometrySourceComboBox), "SourceEditor");
            combo.SetResourceReference(FrameworkElement.StyleProperty, "OpenVision.ControlComboBoxStyle");
            combo.SetValue(ComboBox.IsEditableProperty, true);
            if (readOnly)
            {
                combo.SetValue(ComboBox.IsReadOnlyProperty, true);
                combo.SetValue(ComboBox.IsSynchronizedWithCurrentItemProperty, false);
            }
            combo.SetValue(ComboBox.StaysOpenOnEditProperty, true);
            combo.SetValue(ItemsControl.IsTextSearchEnabledProperty, false);
            combo.SetValue(ItemsControl.ItemsSourceProperty, choices);
            combo.SetValue(AutomationProperties.AutomationIdProperty, automationId);
            combo.SetBinding(AutomationProperties.NameProperty, new Binding("ParentProperty.DisplayName"));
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
            DataTemplate template = CreateThemedComboTemplate(combo);
            if (pointCollectionReadOnly && !readOnly)
            {
                var pointCollectionMode = new DataTrigger
                {
                    Binding = new Binding(nameof(WpgGrid.SelectedObject) + ".UsesPointCollection")
                    {
                        RelativeSource = new RelativeSource(RelativeSourceMode.FindAncestor, typeof(WpgGrid), 1)
                    },
                    Value = true
                };
                pointCollectionMode.Setters.Add(new Setter(ComboBox.IsReadOnlyProperty, true, "SourceEditor"));
                pointCollectionMode.Setters.Add(new Setter(ComboBox.IsSynchronizedWithCurrentItemProperty, false, "SourceEditor"));
                template.Triggers.Add(pointCollectionMode);
            }
            return template;
        }

        private StackPanel CreateSiteActions()
        {
            var panel = new StackPanel { DataContext = layoutEditor };
            panel.SetBinding(UIElement.VisibilityProperty, new Binding(nameof(layoutEditor.Visible)) { Converter = new BooleanToVisibilityConverter() });
            var list = new ComboBox { IsSynchronizedWithCurrentItem = false };
            list.SetResourceReference(FrameworkElement.StyleProperty, "OpenVision.Workbench.LanguageComboBoxStyle");
            var label = new FrameworkElementFactory(typeof(TextBlock));
            label.SetBinding(TextBlock.TextProperty, new Binding());
            label.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);
            list.ItemTemplate = new DataTemplate { VisualTree = label };
            list.SetBinding(FrameworkElement.ToolTipProperty, new Binding(nameof(list.SelectedItem)) { Source = list });
            list.SetBinding(ItemsControl.ItemsSourceProperty, new Binding(nameof(layoutEditor.Entries)));
            list.SetBinding(ComboBox.SelectedIndexProperty, new Binding(nameof(layoutEditor.SelectedIndex)) { Mode = BindingMode.TwoWay });
            list.SetBinding(AutomationProperties.NameProperty, new Binding("[PropertyGrid.Type.GeometryMeasureProperty.LayoutSitesPx.DisplayName]") { Source = owner });
            AutomationProperties.SetAutomationId(list, "GeometrySiteOrder");
            panel.Children.Add(list);
            var actions = new WrapPanel();
            foreach (string op in new[] { "AddPoint", "MoveUp", "MoveDown", "RemovePoint" })
            {
                var button = new Button { Command = layoutEditor.EditCommand, CommandParameter = op, Margin = new Thickness(0, 3, 4, 3) };
                button.SetResourceReference(FrameworkElement.StyleProperty, "OpenVision.Workbench.ButtonStyle");
                button.SetBinding(ContentControl.ContentProperty, new Binding("[Workbench.GeometryMeasure." + op + "]") { Source = owner });
                AutomationProperties.SetAutomationId(button, "Geometry" + op);
                actions.Children.Add(button);
            }
            panel.Children.Add(actions);
            var error = new TextBlock { TextWrapping = TextWrapping.Wrap };
            error.SetBinding(TextBlock.TextProperty, new Binding(nameof(layoutEditor.Error)));
            panel.Children.Add(error);
            return panel;
        }

        private DataTemplate CreateOperationTemplate(string name, string[] operations)
        {
            var combo = new FrameworkElementFactory(typeof(ComboBox), "SourceEditor");
            combo.SetResourceReference(FrameworkElement.StyleProperty, "OpenVision.ControlComboBoxStyle");
            var text = new FrameworkElementFactory(typeof(TextBlock), "Operation");
            var template = new DataTemplate { VisualTree = text };
            foreach (string key in operations)
            {
                var selected = new DataTrigger { Binding = new Binding(), Value = key };
                selected.Setters.Add(new Setter(TextBlock.TextProperty, new Binding("[Workbench.GeometryMeasure." + key + "]") { Source = owner }, "Operation"));
                template.Triggers.Add(selected);
            }
            combo.SetValue(ItemsControl.ItemTemplateProperty, template);
            combo.SetValue(ItemsControl.ItemsSourceProperty, operations);
            combo.SetValue(ComboBox.IsSynchronizedWithCurrentItemProperty, false);
            combo.SetValue(AutomationProperties.AutomationIdProperty, "Geometry" + name);
            combo.SetBinding(AutomationProperties.NameProperty, new Binding("ParentProperty.DisplayName"));
            combo.SetBinding(ComboBox.SelectedItemProperty, new Binding(nameof(WpgGrid.SelectedObject) + "." + name)
            {
                RelativeSource = new RelativeSource(RelativeSourceMode.FindAncestor, typeof(WpgGrid), 1),
                Mode = BindingMode.TwoWay, UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged, NotifyOnSourceUpdated = true
            });
            combo.AddHandler(Binding.SourceUpdatedEvent, new EventHandler<DataTransferEventArgs>((_, args) =>
            {
                if (args.Property == ComboBox.SelectedItemProperty) { owner.ParametersChanged(token); }
            }));
            return CreateThemedComboTemplate(combo);
        }

        private DataTemplate CreateGeometryModeTemplate()
        {
            var label = new FrameworkElementFactory(typeof(TextBlock));
            label.SetBinding(TextBlock.TextProperty, new Binding { Converter = new GeometryModeLabelConverter() });
            var combo = new FrameworkElementFactory(typeof(ComboBox), "SourceEditor");
            combo.SetResourceReference(FrameworkElement.StyleProperty, "OpenVision.ControlComboBoxStyle");
            combo.SetValue(ItemsControl.ItemsSourceProperty, Enum.GetValues<GeometryMeasurementMode>());
            combo.SetValue(ItemsControl.ItemTemplateProperty, new DataTemplate { VisualTree = label });
            combo.SetValue(AutomationProperties.AutomationIdProperty, "GeometryMeasurementMode");
            var mode = new Binding(isGeometryDraft ? nameof(WpgGrid.SelectedObject) + ".MeasurementMode" : "Value")
            {
                Mode = BindingMode.TwoWay,
                UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged
            };
            if (isGeometryDraft)
            {
                combo.SetValue(ComboBox.IsSynchronizedWithCurrentItemProperty, false);
                mode.RelativeSource = new RelativeSource(RelativeSourceMode.FindAncestor, typeof(WpgGrid), 1);
                mode.NotifyOnSourceUpdated = true;
                combo.AddHandler(Binding.SourceUpdatedEvent, new EventHandler<DataTransferEventArgs>((_, args) =>
                {
                    if (args.Property != ComboBox.SelectedItemProperty) { return; }
                    owner.ParametersChanged(token);
                    grid.Binder.ApplyVisibilityRules(grid.Grid, refreshOnChange: true);
                }));
            }
            combo.SetBinding(ComboBox.SelectedItemProperty, mode);
            return CreateThemedComboTemplate(combo);
        }

        internal static void ConfigureCaliperPolarityEditors(WpgGrid grid, VisionPipelineCaliperPropertyAdapter caliper)
        {
            foreach (string property in caliper.PolarityProperties)
            {
                var combo = new FrameworkElementFactory(typeof(ComboBox), "SourceEditor");
                combo.SetResourceReference(FrameworkElement.StyleProperty, "OpenVision.ControlComboBoxStyle");
                combo.SetValue(ComboBox.IsSynchronizedWithCurrentItemProperty, false);
                combo.SetValue(AutomationProperties.AutomationIdProperty, property);
                combo.SetBinding(AutomationProperties.NameProperty, new Binding("ParentProperty.DisplayName"));
                combo.SetBinding(ItemsControl.ItemsSourceProperty, new Binding { Converter = new CaliperPolarityOptionsConverter(property) });
                combo.SetBinding(ComboBox.SelectedItemProperty, new Binding("StringValue")
                {
                    Mode = BindingMode.TwoWay,
                    UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged
                });
                grid.SetInlineEditor(caliper.GetType(), property, CreateThemedComboTemplate(combo));
            }
        }

        private static void ConfigureReferenceIntermediateEditor(WpgGrid grid, Type propertyType)
        {
            const string property = VisionPipelineReferenceDifferencePropertyAdapter.IntermediateModeProperty;
            var combo = new FrameworkElementFactory(typeof(ComboBox), "SourceEditor");
            combo.SetResourceReference(FrameworkElement.StyleProperty, "OpenVision.ControlComboBoxStyle");
            combo.SetValue(ComboBox.IsSynchronizedWithCurrentItemProperty, false);
            combo.SetValue(AutomationProperties.AutomationIdProperty, property);
            combo.SetBinding(AutomationProperties.NameProperty, new Binding("ParentProperty.DisplayName"));
            combo.SetBinding(ItemsControl.ItemsSourceProperty, new Binding { Converter = new ReferenceIntermediateOptionsConverter() });
            combo.SetBinding(ComboBox.SelectedItemProperty, new Binding("StringValue")
            {
                Mode = BindingMode.TwoWay,
                UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged
            });
            grid.SetInlineEditor(propertyType, property, CreateThemedComboTemplate(combo));
        }

        private sealed class ReferenceIntermediateOptionsConverter : IValueConverter
        {
            public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
                VisionPipelineReferenceDifferencePropertyAdapter.GetIntermediateModes();

            public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => Binding.DoNothing;
        }

        internal static void ConfigurePairTrackPolarityEditor(WpgGrid grid, Action polarityChanged)
        {
            const string property = nameof(CaliperPairTrackProperty.StartPolarity);
            var combo = new FrameworkElementFactory(typeof(ComboBox), "SourceEditor");
            combo.SetResourceReference(FrameworkElement.StyleProperty, "OpenVision.ControlComboBoxStyle");
            combo.SetValue(ComboBox.IsSynchronizedWithCurrentItemProperty, false);
            combo.SetValue(AutomationProperties.AutomationIdProperty, property);
            combo.SetBinding(AutomationProperties.NameProperty, new Binding("ParentProperty.DisplayName"));
            combo.SetValue(ItemsControl.ItemsSourceProperty, Enum.GetValues<CaliperPairTrackProperty.StartEdgePolarity>());
            combo.SetBinding(ComboBox.SelectedItemProperty, new Binding(nameof(WpgGrid.SelectedObject) + "." + property)
            {
                RelativeSource = new RelativeSource(RelativeSourceMode.FindAncestor, typeof(WpgGrid), 1),
                Converter = new PairTrackPolaritySelectionConverter(),
                Mode = BindingMode.TwoWay,
                UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged,
                NotifyOnSourceUpdated = true
            });
            combo.AddHandler(Binding.SourceUpdatedEvent, new EventHandler<DataTransferEventArgs>((_, args) =>
            {
                if (args.Property == ComboBox.SelectedItemProperty) { polarityChanged(); }
            }));
            grid.SetInlineEditor(typeof(CaliperPairTrackProperty), property, CreateThemedComboTemplate(combo));
        }

        internal static void ConfigurePinArrayGapEditors(WpgGrid grid, Action settingsChanged)
        {
            Type propertyType = typeof(VisionPipelinePinArrayGapPropertyAdapter.PinArrayGapProperty);
            foreach (string property in new[] { "MeasurementAxis", "MeasurementMode" })
            {
                var combo = new FrameworkElementFactory(typeof(ComboBox), "SourceEditor");
                combo.SetResourceReference(FrameworkElement.StyleProperty, "OpenVision.ControlComboBoxStyle");
                combo.SetValue(ComboBox.IsSynchronizedWithCurrentItemProperty, false);
                combo.SetValue(AutomationProperties.AutomationIdProperty, property);
                combo.SetBinding(AutomationProperties.NameProperty, new Binding("ParentProperty.DisplayName"));
                combo.SetValue(ItemsControl.DisplayMemberPathProperty, nameof(SpacingOption.Label));
                combo.SetValue(ComboBox.SelectedValuePathProperty, nameof(SpacingOption.Value));
                combo.SetBinding(ItemsControl.ItemsSourceProperty, new Binding { Converter = new SpacingOptionsConverter(property) });
                combo.SetBinding(ComboBox.SelectedValueProperty, new Binding(nameof(WpgGrid.SelectedObject) + "." + property)
                {
                    RelativeSource = new RelativeSource(RelativeSourceMode.FindAncestor, typeof(WpgGrid), 1),
                    Mode = BindingMode.TwoWay,
                    UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged,
                    NotifyOnSourceUpdated = true
                });
                combo.AddHandler(Binding.SourceUpdatedEvent, new EventHandler<DataTransferEventArgs>((_, args) =>
                {
                    if (args.Property == ComboBox.SelectedValueProperty) { settingsChanged(); }
                }));
                grid.SetInlineEditor(propertyType, property, CreateThemedComboTemplate(combo));
            }
        }

        private sealed record SpacingOption(Enum Value, string Label);

        private sealed class SpacingOptionsConverter(string property) : IValueConverter
        {
            public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
            {
                IEnumerable<Enum> options = property == "MeasurementAxis"
                    ? Enum.GetValues<PinArrayGapMeasurementAxis>().Cast<Enum>()
                    : Enum.GetValues<PinArrayGapMeasurementMode>().Cast<Enum>();
                return options.Select(option => new SpacingOption(option,
                    OpenVisionLanguageService.T("Workbench.PinArrayGap." + option))).ToArray();
            }

            public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => Binding.DoNothing;
        }

        private sealed class PairTrackPolaritySelectionConverter : IValueConverter
        {
            public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value;

            public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
                value is CaliperPairTrackProperty.StartEdgePolarity ? value : Binding.DoNothing;
        }

        private sealed class CaliperPolarityOptionsConverter(string property) : IValueConverter
        {
            public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
                VisionPipelineCaliperPropertyAdapter.GetPolarityOptions(property);

            public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => Binding.DoNothing;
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
            if (updatingItems || string.Equals(SourceValue, value, StringComparison.Ordinal)
                || (IsReadOnly && !Items.Contains(value))) { return; }
            SetCurrentValue(SourceValueProperty, value);
            GetBindingExpression(SourceValueProperty)?.UpdateSource();
        }
    }
}
