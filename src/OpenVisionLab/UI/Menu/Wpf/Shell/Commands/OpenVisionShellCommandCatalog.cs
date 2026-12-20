using MahApps.Metro.IconPacks;
using OpenVisionLab.Mvvm;
using OpenVisionLab.ViewModels;
using OpenVisionLab.Vision2D.Pipeline;
using OpenVisionLab.Core;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Windows.Media.Imaging;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using static OpenVisionLab.DEFINE;

namespace OpenVisionLab
{
    public sealed class OpenVisionShellPreviewViewModel : ObservableObject, IDisposable
    {
        private static readonly Brush ToolInputMissingBrush = new SolidColorBrush(Color.FromRgb(244, 197, 66));
        private static readonly Brush ToolConfigurableBrush = new SolidColorBrush(Color.FromRgb(105, 214, 154));
        private OpenVisionShellNavItem selectedItem;
        private OpenVisionLanguageOption selectedLanguageOption;
        private string selectedLayerResultName = "Main";
        private IReadOnlyList<string> layerOptions;
        private bool hasWorkspaceImage;
        private System.Drawing.Bitmap workspaceInputIdentity;
        private BitmapSource workspaceInputPreview;
        private BitmapSource workspaceInputThumbnail;
        private string workspaceInputName = string.Empty;
        private string workspaceInputSourcePath = string.Empty;
        private int workspaceInputWidth;
        private int workspaceInputHeight;
        private bool arithmeticRequiresInputLayerB;
        private bool hasArithmeticInputLayerB;
        private bool lineScaleNeedsReview = true;
        private double lineScaleMmPerPixel;
        private string toolSearchText = string.Empty;
        private readonly HashSet<VISION_MENU> templateReadyTools = new HashSet<VISION_MENU>();

        public OpenVisionShellPreviewViewModel(IReadOnlyList<OpenVisionShellNavGroup> navigationGroups)
        {
            LanguageOptions = OpenVisionLanguageService.GetLanguageOptions();
            selectedLanguageOption = ResolveLanguageOption(OpenVisionLanguageService.CurrentLanguage);
            NavigationGroups = navigationGroups ?? Array.Empty<OpenVisionShellNavGroup>();
            layerOptions = new[] { "Main" };
            ApplyToolReadiness();
            ApplyToolFilter();
            SelectToolCommand = new RelayCommand<object>(parameter => SelectTool(parameter as OpenVisionShellNavItem));
            SelectLayerResultCommand = new RelayCommand<object>(SelectLayerResult);
            ClearToolSearchCommand = new RelayCommand<object>(_ => ToolSearchText = string.Empty);
            OpenVisionLanguageService.LanguageChanged += OnLanguageChanged;

            // Startup is workspace-first: tool windows open only after the operator chooses a tool.
            ClearActiveTools();
        }


        public IReadOnlyList<OpenVisionShellNavGroup> NavigationGroups { get; private set; }
        public IReadOnlyList<OpenVisionShellNavGroup> WorkbenchToolGroups => OpenVisionShellCommandCatalog.CreateWorkbenchToolGroups(NavigationGroups);
        public IReadOnlyList<OpenVisionShellNavItem> QuickToolItems => new[] { VISION_MENU.Threshold, VISION_MENU.Filter, VISION_MENU.Blob, VISION_MENU.Matching, VISION_MENU.Line }
            .Select(menu => NavigationGroups.SelectMany(group => group.Items).FirstOrDefault(item => item.Menu == menu))
            .Where(item => item != null).ToList();
        public IReadOnlyList<OpenVisionLanguageOption> LanguageOptions { get; }
        public IReadOnlyList<string> LayerOptions => layerOptions;
        public BitmapSource WorkspaceInputPreview => workspaceInputPreview;
        public BitmapSource WorkspaceInputThumbnail => workspaceInputThumbnail;
        public string WorkspaceInputName => workspaceInputName;
        public string WorkspaceInputSourcePath => workspaceInputSourcePath;
        public string WorkspaceInputStatusName => HasWorkspaceInputImage ? workspaceInputName : OpenVisionLanguageService.T("Workbench.Viewer.NoImage");
        public string WorkspaceInputSizeText => HasWorkspaceInputImage ? $"{workspaceInputWidth}×{workspaceInputHeight}" : string.Empty;
        public bool HasWorkspaceInputImage => workspaceInputPreview != null;
        internal void UpdateWorkspaceInputImage(System.Drawing.Bitmap image, string sourcePath = null)
        {
            // Identity is borrowed only for comparison; ImageSpace owns its lifetime. The UI keeps a frozen copy.
            if (ReferenceEquals(workspaceInputIdentity, image)) { return; }
            BitmapSource preview = image == null ? null : OpenVisionBitmapImagePreviewFactory.Create(image);
            workspaceInputIdentity = image;
            workspaceInputPreview = preview;
            workspaceInputThumbnail = image == null ? null : OpenVisionBitmapImagePreviewFactory.Create(image, 160);
            workspaceInputSourcePath = sourcePath ?? string.Empty;
            workspaceInputWidth = image?.Width ?? 0;
            workspaceInputHeight = image?.Height ?? 0;
            workspaceInputName = image == null ? string.Empty : string.IsNullOrWhiteSpace(sourcePath) ? "Main" : Path.GetFileName(sourcePath);
            OnPropertyChanged(nameof(WorkspaceInputThumbnail));
            OnPropertyChanged(nameof(WorkspaceInputSourcePath));
            OnPropertyChanged(nameof(WorkspaceInputPreview));
            OnPropertyChanged(nameof(WorkspaceInputName));
            OnPropertyChanged(nameof(WorkspaceInputStatusName));
            OnPropertyChanged(nameof(WorkspaceInputSizeText));
            OnPropertyChanged(nameof(HasWorkspaceInputImage));
        }
        public ICommand SelectToolCommand { get; }
        public ICommand SelectLayerResultCommand { get; }
        public ICommand ClearToolSearchCommand { get; }
        public string ToolSearchText
        {
            get => toolSearchText;
            set
            {
                string next = value ?? string.Empty;
                if (string.Equals(toolSearchText, next, StringComparison.Ordinal))
                {
                    return;
                }

                toolSearchText = next;
                OnPropertyChanged(nameof(ToolSearchText));
                OnPropertyChanged(nameof(IsToolSearchActive));
                ApplyToolFilter();
            }
        }
        public bool IsToolSearchActive => !string.IsNullOrWhiteSpace(toolSearchText);
        public string ToolSearchHintText => OpenVisionLanguageService.T("Workbench.Tools.Search");
        public string ToolSearchClearToolTipText => OpenVisionLanguageService.T("Shell.ToolSearch.ClearToolTip");
        public string ToolSearchLearnToolTipText => OpenVisionLanguageService.T("Shell.ToolSearch.OpenLearnToolTip");
        public string ToolSearchSamplesToolTipText => OpenVisionLanguageService.T("Shell.ToolSearch.OpenSamplesToolTip");
        public string ToolSearchGuidedSetupToolTipText => OpenVisionLanguageService.T("Shell.ToolSearch.OpenGuidedSetupToolTip");
        public int VisibleToolCount => NavigationGroups.SelectMany(group => group.Items).Count(item => item.RequiresWorkspaceImage && item.IsVisible);
        public string VisibleToolCommandIds => string.Join(",", NavigationGroups
            .SelectMany(group => group.Items)
            .Where(item => item.RequiresWorkspaceImage && item.IsVisible)
            .Select(item => item.CommandId));
        public string ToolSearchSummaryText => VisibleToolCount == 0 ? OpenVisionLanguageService.T("Workbench.Tools.NoMatch") : string.Empty;
        public string SelectedLayerOption
        {
            get => selectedLayerResultName;
            set => SelectLayerResult(value);
        }
        public OpenVisionLanguageOption SelectedLanguageOption
        {
            get => selectedLanguageOption;
            set
            {
                if (value == null || selectedLanguageOption.Language == value.Language) { return; }
                selectedLanguageOption = value;
                OnPropertyChanged(nameof(SelectedLanguageOption));

                bool languageChanged = OpenVisionLanguageService.CurrentLanguage != value.Language;
                OpenVisionLanguageService.SetLanguage(value.Language);
                if (!languageChanged)
                {
                    RefreshLocalization();
                }
            }
        }

        public OpenVisionShellNavItem SelectedItem
        {
            get => selectedItem;
            private set
            {
                if (ReferenceEquals(selectedItem, value))
                {
                    // Re-clicking the selected tool should still let the host reopen a
                    // manually closed floating tool window.
                    OnPropertyChanged(nameof(SelectedItem));
                    return;
                }

                selectedItem = value;
                OnPropertyChanged(nameof(SelectedItem));
                OnPropertyChanged(nameof(SelectedToolPreviewTitle));
                OnPropertyChanged(nameof(SelectedInputPreviewText));
                OnPropertyChanged(nameof(SelectedOutputPreviewText));
                OnPropertyChanged(nameof(SelectedDirectRunText));
                OnPropertyChanged(nameof(SelectedRouteText));
                OnPropertyChanged(nameof(StatusText));
            }
        }

        public void SetLayerOptions(IEnumerable<string> layerNames, string selectedLayer)
        {
            IReadOnlyList<string> nextOptions = (layerNames ?? Array.Empty<string>())
                .Where(layer => !string.IsNullOrWhiteSpace(layer))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            if (nextOptions.Count == 0)
            {
                nextOptions = new[] { "Main" };
            }

            bool optionsChanged = !layerOptions.SequenceEqual(nextOptions, StringComparer.OrdinalIgnoreCase);
            layerOptions = nextOptions;
            if (optionsChanged)
            {
                OnPropertyChanged(nameof(LayerOptions));
            }

            string nextSelected = !string.IsNullOrWhiteSpace(selectedLayer)
                && nextOptions.Contains(selectedLayer, StringComparer.OrdinalIgnoreCase)
                    ? selectedLayer
                    : nextOptions[0];
            if (!string.Equals(selectedLayerResultName, nextSelected, StringComparison.OrdinalIgnoreCase))
            {
                selectedLayerResultName = nextSelected;
                RaiseLayerResultSelectionChanged();
            }
            else if (optionsChanged)
            {
                OnPropertyChanged(nameof(SelectedLayerOption));
            }
        }

        public void SetToolReadiness(
            bool workspaceImageReady,
            bool arithmeticInputLayerBRequired,
            bool arithmeticInputLayerBReady,
            VisionToolRepository repository)
        {
            hasWorkspaceImage = workspaceImageReady;
            arithmeticRequiresInputLayerB = arithmeticInputLayerBRequired;
            hasArithmeticInputLayerB = arithmeticInputLayerBReady;
            ResolveLineScale(repository, out lineScaleNeedsReview, out lineScaleMmPerPixel);
            templateReadyTools.Clear();

            MatchingProperty matching = repository?.Matchings.FirstOrDefault();
            if (matching != null
                && VisionToolPropertySummaryViewModel.CreateTemplateStatus(matching.PATTERN_PATH, matching.ImageTemplate).IsReady)
            {
                templateReadyTools.Add(VISION_MENU.Matching);
            }

            var edgeBasedMatching = repository?.EdgeBasedMatchings.FirstOrDefault();
            if (edgeBasedMatching != null
                && VisionToolPropertySummaryViewModel.CreateTemplateStatus(edgeBasedMatching.PATTERN_PATH, edgeBasedMatching.ImageTemplate).IsReady)
            {
                templateReadyTools.Add(VISION_MENU.EdgeBasedMatching);
            }

            var featureMatching = repository?.Features.FirstOrDefault();
            if (featureMatching != null
                && VisionToolPropertySummaryViewModel.CreateTemplateStatus(featureMatching.PATTERN_PATH, featureMatching.ImageTemplate).IsReady)
            {
                templateReadyTools.Add(VISION_MENU.FeatureMatching);
            }

            ApplyToolReadiness();
        }

        /// <summary>
        /// Recomputes the tool readiness state from the current workspace and
        /// repository. The host View forwards lifecycle notifications here so
        /// readiness policy stays with the state owner instead of code-behind.
        /// </summary>
        public void RefreshToolReadiness(IDisplayManager displayManager, VisionToolRepository repository)
        {
            if (displayManager == null)
            {
                throw new ArgumentNullException(nameof(displayManager));
            }

            using (var input = displayManager.ImageSpace?.AcquireImage("Main"))
            {
                UpdateWorkspaceInputImage(input?.Image);
            }

            ArithmeticToolSettings arithmeticSettings = OpenVisionNativeToolSettingsStore.LoadExisting(
                OpenVisionNativeToolSettingsStore.CreateConfigName("Arithmetic"),
                new ArithmeticToolSettings());
            bool arithmeticInputLayerBRequired = VisionPipelineArithmeticStep.RequiresInputLayerB(
                arithmeticSettings.UseOffsetMode
                    ? VisionPipelineArithmeticStep.ModeOffset
                    : VisionPipelineArithmeticStep.ModeOperation,
                arithmeticSettings.SelectedOperation,
                arithmeticSettings.UseConstantInput);

            SetToolReadiness(
                displayManager.GetLayerImage("Main") != null,
                arithmeticInputLayerBRequired,
                HasSecondaryWorkspaceImage(displayManager),
                repository);
        }

        private static bool HasSecondaryWorkspaceImage(IDisplayManager displayManager)
        {
            int imageCount = 0;
            for (int index = 0; index < displayManager.LayerCount; index++)
            {
                System.Drawing.Bitmap image = displayManager.GetLayerImage(index);
                if (image == null || DisplayManagerImageExtensions.IsPlaceholderBitmap(image))
                {
                    continue;
                }

                imageCount++;
                if (imageCount >= 2)
                {
                    return true;
                }
            }

            return false;
        }

        public string SelectedToolPreviewTitle => SelectedItem == null
            ? OpenVisionLanguageService.T("Shell.ToolPreview")
            : string.Format(CultureInfo.CurrentCulture, OpenVisionLanguageService.T("Shell.ToolPreviewFormat"), SelectedItem.Title);
        public string SelectedInputPreviewText => SelectedItem == null
            ? OpenVisionLanguageService.T("Pipeline.PreviewMode.Input")
            : string.Format(CultureInfo.CurrentCulture, OpenVisionLanguageService.T("Shell.InputPreviewFormat"), SelectedItem.Title);
        public string SelectedOutputPreviewText => SelectedItem == null
            ? OpenVisionLanguageService.T("Pipeline.PreviewMode.Output")
            : string.Format(CultureInfo.CurrentCulture, OpenVisionLanguageService.T("Shell.OutputPreviewFormat"), SelectedItem.Title);
        public string SelectedDirectRunText => SelectedItem == null
            ? OpenVisionLanguageService.T("Shell.NoToolSelected")
            : string.Format(CultureInfo.CurrentCulture, OpenVisionLanguageService.T("Shell.SelectedToolFormat"), SelectedItem.Title);
        public string SelectedRouteText => SelectedItem == null
            ? OpenVisionLanguageService.T("Shell.RouteNoTool")
            : string.Format(CultureInfo.CurrentCulture, OpenVisionLanguageService.T("Shell.RouteFormat"), SelectedItem.CommandId + "_Preview");
        public string SubtitleText => OpenVisionLanguageService.T("App.Subtitle");
        public string ImageProcessingText => OpenVisionLanguageService.T("Menu.ImageProcessing");
        public string AlgorithmText => OpenVisionLanguageService.T("Menu.Algorithm");
        public string LearnText => OpenVisionLanguageService.T("Menu.Learn");
        public string LearnToolTipText => OpenVisionLanguageService.T("Menu.Learn.ToolTip");
        public string GuideText => OpenVisionLanguageService.T("Menu.Guide");
        public string GuideToolTipText => OpenVisionLanguageService.T("Workbench.Menu.Guide") + " (F1)";
        public string WorkbenchText => OpenVisionLanguageService.T("Shell.Workbench");
        public string CameraText => OpenVisionLanguageService.T("Shell.Camera");
        public string LayerText => OpenVisionLanguageService.T("Main.Layer");
        public string LayerInputText => OpenVisionLanguageService.T("Main.LayerInput");
        public string SelectText => OpenVisionLanguageService.T("Shell.Select");
        public string AllText => OpenVisionLanguageService.T("Shell.All");
        public string StopText => OpenVisionLanguageService.T("Main.Stop");
        public string SettingsToolTipText => OpenVisionLanguageService.T("Menu.Settings.ToolTip");
        public string ExportToolTipText => OpenVisionLanguageService.T("Common.Export");
        public string MinimizeToolTipText => OpenVisionLanguageService.T("Common.Minimize");
        public string MaximizeToolTipText => OpenVisionLanguageService.T("Common.Maximize");
        public string CloseToolTipText => OpenVisionLanguageService.T("Common.Close");
        public string MainLayerText => OpenVisionLanguageService.T("Shell.MainLayer");
        public string SelectedCanvasLayerText => string.Format(CultureInfo.CurrentCulture, OpenVisionLanguageService.T("Shell.SelectedLayerCanvasFormat"), selectedLayerResultName);
        public string SelectedCanvasLayerStatusText => string.Format(CultureInfo.CurrentCulture, OpenVisionLanguageService.T("Shell.CanvasLayerStatusFormat"), selectedLayerResultName, ResolveLayerResultSize(selectedLayerResultName));
        public string ResultPreviewText => OpenVisionLanguageService.T("Shell.ResultPreview");
        public string DirectResultText => OpenVisionLanguageService.T("Shell.DirectResult");
        public string DirectBadgeReadyText => OpenVisionLanguageService.T("Shell.DirectBadgeReady");
        public string DirectStatusReadyDetailText => OpenVisionLanguageService.T("Shell.DirectStatusReadyDetail");
        public string DirectStatusNoToolText => OpenVisionLanguageService.T("Shell.DirectStatusSelectTool");
        public string DirectStatusPassedText => OpenVisionLanguageService.T("Shell.StatusPassed");
        public string DirectElapsedSampleText => OpenVisionLanguageService.T("Shell.ElapsedSample");
        public string LayersResultsText => OpenVisionLanguageService.T("Shell.LayersResults");
        public string SelectedLayerDetailText => OpenVisionLanguageService.T("Shell.SelectedLayerDetail");
        public string LayerResultMainText => string.Format(CultureInfo.CurrentCulture, OpenVisionLanguageService.T("Shell.LayerResultMainFormat"), OpenVisionLanguageService.T("PipelineBatch.Filter.Passed"));
        public string LayerResultNoneText => string.Format(CultureInfo.CurrentCulture, OpenVisionLanguageService.T("Shell.LayerResultNoneFormat"), OpenVisionLanguageService.T("Shell.LayerStateNone"));
        public string LayerResultDisplayText => string.Format(CultureInfo.CurrentCulture, OpenVisionLanguageService.T("Shell.LayerResultDisplayFormat"), OpenVisionLanguageService.T("Shell.LayerStateDisplay"));
        public bool IsMainLayerResultSelected => string.Equals(selectedLayerResultName, "Main", StringComparison.OrdinalIgnoreCase);
        public bool IsLpvLayerResultSelected => string.Equals(selectedLayerResultName, "NewPanel_LPV", StringComparison.OrdinalIgnoreCase);
        public bool IsSbALayerResultSelected => string.Equals(selectedLayerResultName, "NewPanel_sbA", StringComparison.OrdinalIgnoreCase);
        public string PipelineText => OpenVisionLanguageService.T("VisionMenu.Pipeline");
        public string PipelineFilterPassedText => FormatPipelineStep("01", "VisionMenu.Filter", "Filter", OpenVisionLanguageService.T("PipelineBatch.Filter.Passed"));
        public string PipelineMorphologyPassedText => FormatPipelineStep("02", "VisionMenu.Morphology", "Morphology", OpenVisionLanguageService.T("PipelineBatch.Filter.Passed"));
        public string PipelineContourNeedsPreviewText => FormatPipelineStep("03", "VisionMenu.Contour", "Contour", OpenVisionLanguageService.T("Pipeline.State.NeedsPreview"));
        public string RunLogText => OpenVisionLanguageService.T("Pipeline.RunLog");
        public string StatusText => SelectedItem == null
            ? OpenVisionLanguageService.T("Shell.ReadyFoundation")
            : string.Format(CultureInfo.CurrentCulture, OpenVisionLanguageService.T("Shell.ReadySelectedFormat"), SelectedItem.Title);

        public static OpenVisionShellPreviewViewModel CreatePreview()
        {
            OpenVisionLanguageService.Load();
            return new OpenVisionShellPreviewViewModel(OpenVisionShellCommandCatalog.CreateNavigationGroups());
        }

        public void Dispose()
        {
            workspaceInputIdentity = null;
            workspaceInputPreview = null;
            workspaceInputName = string.Empty;
            OpenVisionLanguageService.LanguageChanged -= OnLanguageChanged;
        }

        private void OnLanguageChanged(object sender, EventArgs e)
        {
            OpenVisionLanguageOption currentOption = ResolveLanguageOption(OpenVisionLanguageService.CurrentLanguage);
            if (selectedLanguageOption.Language != currentOption.Language)
            {
                selectedLanguageOption = currentOption;
                OnPropertyChanged(nameof(SelectedLanguageOption));
            }

            RefreshLocalization();
        }

        private void RefreshLocalization()
        {
            VISION_MENU? selectedMenu = SelectedItem?.Menu;
            NavigationGroups = OpenVisionShellCommandCatalog.CreateNavigationGroups();
            ApplyToolReadiness();
            ApplyToolFilter();
            OnPropertyChanged(nameof(NavigationGroups));
            OnPropertyChanged(nameof(QuickToolItems));
            RaiseLocalizedTextChanged();

            if (selectedMenu.HasValue)
            {
                OpenVisionShellNavItem nextItem = NavigationGroups
                    .SelectMany(group => group.Items)
                    .FirstOrDefault(item => item.Menu == selectedMenu.Value);
                RestoreSelectedToolForLocalization(nextItem);
                return;
            }

            ClearActiveTools();
        }

        private OpenVisionLanguageOption ResolveLanguageOption(OpenVisionLanguage language)
        {
            return LanguageOptions.FirstOrDefault(option => option.Language == language)
                ?? LanguageOptions.First();
        }

        private void SelectTool(OpenVisionShellNavItem item)
        {
            if (item == null) { return; }

            foreach (OpenVisionShellNavItem command in NavigationGroups.SelectMany(group => group.Items))
            {
                command.SetActive(ReferenceEquals(command, item));
            }

            SelectedItem = item;
        }

        private void RestoreSelectedToolForLocalization(OpenVisionShellNavItem item)
        {
            if (item == null)
            {
                ClearActiveTools();
                selectedItem = null;
                RaiseSelectedToolTextChanged();
                return;
            }

            foreach (OpenVisionShellNavItem command in NavigationGroups.SelectMany(group => group.Items))
            {
                command.SetActive(ReferenceEquals(command, item));
            }

            selectedItem = item;
            RaiseSelectedToolTextChanged();
        }

        private void RaiseSelectedToolTextChanged()
        {
            OnPropertyChanged(nameof(SelectedToolPreviewTitle));
            OnPropertyChanged(nameof(SelectedInputPreviewText));
            OnPropertyChanged(nameof(SelectedOutputPreviewText));
            OnPropertyChanged(nameof(SelectedDirectRunText));
            OnPropertyChanged(nameof(SelectedRouteText));
            OnPropertyChanged(nameof(StatusText));
        }

        private void ClearActiveTools()
        {
            foreach (OpenVisionShellNavItem command in NavigationGroups.SelectMany(group => group.Items))
            {
                command.SetActive(false);
            }
        }

        private void ApplyToolReadiness()
        {
            foreach (OpenVisionShellNavItem item in NavigationGroups.SelectMany(group => group.Items))
            {
                item.SetTemplateReady(templateReadyTools.Contains(item.Menu));
                if (!item.RequiresWorkspaceImage)
                {
                    continue;
                }

                if (!hasWorkspaceImage)
                {
                    item.SetReadiness(
                        OpenVisionLanguageService.T("Shell.ToolReadiness.InputMissingBadge"),
                        ToolInputMissingBrush,
                        OpenVisionLanguageService.T("Shell.ToolReadiness.InputMissingDescription"));
                    continue;
                }

                if (item.RequiresTemplate && !templateReadyTools.Contains(item.Menu))
                {
                    item.SetReadiness(
                        OpenVisionLanguageService.T("Shell.ToolReadiness.TemplateMissingBadge"),
                        ToolInputMissingBrush,
                        OpenVisionLanguageService.T("Shell.ToolReadiness.TemplateMissingDescription"));
                    continue;
                }

                if (item.Menu == VISION_MENU.Arithmetic
                    && arithmeticRequiresInputLayerB
                    && !hasArithmeticInputLayerB)
                {
                    item.SetReadiness(
                        OpenVisionLanguageService.T("Shell.ToolReadiness.InputBMissingBadge"),
                        ToolInputMissingBrush,
                        OpenVisionLanguageService.T("Shell.ToolReadiness.InputBMissingDescription"));
                    continue;
                }

                if (item.Menu == VISION_MENU.Line)
                {
                    if (lineScaleNeedsReview)
                    {
                        item.SetReadiness(
                            OpenVisionLanguageService.T("Shell.ToolReadiness.LineScaleReviewBadge"),
                            ToolInputMissingBrush,
                            OpenVisionLanguageService.T("Shell.ToolReadiness.LineScaleReviewDescription"));
                        continue;
                    }

                    if (lineScaleMmPerPixel <= 0D)
                    {
                        item.SetReadiness(
                            OpenVisionLanguageService.T("Shell.ToolReadiness.LineScalePixelOnlyBadge"),
                            ToolConfigurableBrush,
                            OpenVisionLanguageService.T("Shell.ToolReadiness.LineScalePixelOnlyDescription"));
                        continue;
                    }

                    string scaleText = lineScaleMmPerPixel.ToString("0.######", CultureInfo.InvariantCulture);
                    item.SetReadiness(
                        string.Format(CultureInfo.CurrentCulture, OpenVisionLanguageService.T("Shell.ToolReadiness.LineScaleConfiguredBadgeFormat"), scaleText),
                        ToolConfigurableBrush,
                        string.Format(CultureInfo.CurrentCulture, OpenVisionLanguageService.T("Shell.ToolReadiness.LineScaleConfiguredDescriptionFormat"), scaleText));
                    continue;
                }

                item.SetReadiness(
                    OpenVisionLanguageService.T("Shell.ToolReadiness.ConfigureBadge"),
                    ToolConfigurableBrush,
                    OpenVisionLanguageService.T("Shell.ToolReadiness.ConfigureDescription"));
            }
        }

        private void ApplyToolFilter()
        {
            foreach (OpenVisionShellNavGroup group in NavigationGroups)
            {
                bool hasVisibleItem = false;
                foreach (OpenVisionShellNavItem item in group.Items)
                {
                    bool isVisible = item.MatchesSearch(toolSearchText);
                    item.SetVisible(isVisible);
                    hasVisibleItem |= isVisible;
                }

                group.SetVisible(hasVisibleItem);
            }

            OnPropertyChanged(nameof(VisibleToolCount));
            OnPropertyChanged(nameof(VisibleToolCommandIds));
            OnPropertyChanged(nameof(ToolSearchSummaryText));
            OnPropertyChanged(nameof(WorkbenchToolGroups));
        }

        private static void ResolveLineScale(
            VisionToolRepository repository,
            out bool needsReview,
            out double millimetersPerPixel)
        {
            LineGaugeProperty left = repository?.Lines_L.FirstOrDefault();
            LineGaugeProperty right = repository?.Lines_R.FirstOrDefault();
            double leftScale = left?.PIXELPERMM ?? double.NaN;
            double rightScale = right?.PIXELPERMM ?? double.NaN;
            if (double.IsNaN(leftScale)
                || double.IsInfinity(leftScale)
                || leftScale < 0D
                || double.IsNaN(rightScale)
                || double.IsInfinity(rightScale)
                || rightScale < 0D)
            {
                needsReview = true;
                millimetersPerPixel = 0D;
                return;
            }

            double tolerance = Math.Max(
                1e-12D,
                Math.Max(Math.Abs(leftScale), Math.Abs(rightScale)) * 1e-6D);
            if (Math.Abs(leftScale - rightScale) > tolerance)
            {
                needsReview = true;
                millimetersPerPixel = 0D;
                return;
            }

            needsReview = false;
            millimetersPerPixel = (leftScale + rightScale) / 2D;
        }

        private void SelectLayerResult(object parameter)
        {
            string layerName = Convert.ToString(parameter, CultureInfo.InvariantCulture);
            if (string.IsNullOrWhiteSpace(layerName) || string.Equals(selectedLayerResultName, layerName, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            selectedLayerResultName = layerName;
            RaiseLayerResultSelectionChanged();
            OnPropertyChanged(nameof(StatusText));
        }

        private void RaiseLayerResultSelectionChanged()
        {
            OnPropertyChanged(nameof(SelectedCanvasLayerText));
            OnPropertyChanged(nameof(SelectedCanvasLayerStatusText));
            OnPropertyChanged(nameof(SelectedLayerOption));
            OnPropertyChanged(nameof(IsMainLayerResultSelected));
            OnPropertyChanged(nameof(IsLpvLayerResultSelected));
            OnPropertyChanged(nameof(IsSbALayerResultSelected));
        }


        private void RaiseLocalizedTextChanged()
        {
            OnPropertyChanged(nameof(WorkspaceInputStatusName));
            OnPropertyChanged(nameof(SubtitleText));
            OnPropertyChanged(nameof(ImageProcessingText));
            OnPropertyChanged(nameof(AlgorithmText));
            OnPropertyChanged(nameof(LearnText));
            OnPropertyChanged(nameof(LearnToolTipText));
            OnPropertyChanged(nameof(GuideText));
            OnPropertyChanged(nameof(GuideToolTipText));
            OnPropertyChanged(nameof(WorkbenchText));
            OnPropertyChanged(nameof(CameraText));
            OnPropertyChanged(nameof(LayerText));
            OnPropertyChanged(nameof(LayerInputText));
            OnPropertyChanged(nameof(SelectText));
            OnPropertyChanged(nameof(AllText));
            OnPropertyChanged(nameof(StopText));
            OnPropertyChanged(nameof(SettingsToolTipText));
            OnPropertyChanged(nameof(ExportToolTipText));
            OnPropertyChanged(nameof(MinimizeToolTipText));
            OnPropertyChanged(nameof(MaximizeToolTipText));
            OnPropertyChanged(nameof(CloseToolTipText));
            OnPropertyChanged(nameof(MainLayerText));
            OnPropertyChanged(nameof(SelectedCanvasLayerText));
            OnPropertyChanged(nameof(SelectedCanvasLayerStatusText));
            OnPropertyChanged(nameof(ResultPreviewText));
            OnPropertyChanged(nameof(DirectResultText));
            OnPropertyChanged(nameof(DirectBadgeReadyText));
            OnPropertyChanged(nameof(DirectStatusReadyDetailText));
            OnPropertyChanged(nameof(DirectStatusNoToolText));
            OnPropertyChanged(nameof(DirectStatusPassedText));
            OnPropertyChanged(nameof(DirectElapsedSampleText));
            OnPropertyChanged(nameof(LayersResultsText));
            OnPropertyChanged(nameof(SelectedLayerDetailText));
            OnPropertyChanged(nameof(LayerResultMainText));
            OnPropertyChanged(nameof(LayerResultNoneText));
            OnPropertyChanged(nameof(LayerResultDisplayText));
            OnPropertyChanged(nameof(PipelineText));
            OnPropertyChanged(nameof(PipelineFilterPassedText));
            OnPropertyChanged(nameof(PipelineMorphologyPassedText));
            OnPropertyChanged(nameof(PipelineContourNeedsPreviewText));
            OnPropertyChanged(nameof(RunLogText));
            OnPropertyChanged(nameof(SelectedToolPreviewTitle));
            OnPropertyChanged(nameof(SelectedInputPreviewText));
            OnPropertyChanged(nameof(SelectedOutputPreviewText));
            OnPropertyChanged(nameof(SelectedDirectRunText));
            OnPropertyChanged(nameof(SelectedRouteText));
            OnPropertyChanged(nameof(StatusText));
            OnPropertyChanged(nameof(ToolSearchHintText));
            OnPropertyChanged(nameof(ToolSearchClearToolTipText));
            OnPropertyChanged(nameof(ToolSearchLearnToolTipText));
            OnPropertyChanged(nameof(ToolSearchSamplesToolTipText));
            OnPropertyChanged(nameof(ToolSearchGuidedSetupToolTipText));
            OnPropertyChanged(nameof(ToolSearchSummaryText));
        }

        private static string T(string key, string fallback)
        {
            string value = OpenVisionLanguageService.T(key);
            return string.IsNullOrWhiteSpace(value) || string.Equals(value, key, StringComparison.Ordinal)
                ? fallback
                : value;
        }



        private static string FormatPipelineStep(string index, string toolKey, string fallbackToolName, string status)
        {
            return string.Format(
                CultureInfo.CurrentCulture,
                "{0} {1}  {2}",
                index,
                T(toolKey, fallbackToolName),
                status);
        }

        private static string ResolveLayerResultSize(string layerName)
        {
            if (string.Equals(layerName, "NewPanel_sbA", StringComparison.OrdinalIgnoreCase))
            {
                return "768x576";
            }

            if (string.Equals(layerName, "NewPanel_LPV", StringComparison.OrdinalIgnoreCase))
            {
                return "-";
            }

            return "512x512";
        }

    }

    public static class OpenVisionShellCommandCatalog
    {
        public static IReadOnlyList<OpenVisionShellNavGroup> CreateNavigationGroups()
        {
            return new[]
            {
                new OpenVisionShellNavGroup(
                    OpenVisionLanguageService.T("Menu.ImageProcessing"),
                    new[]
                    {
                        WpfTool(VISION_MENU.Threshold, PackIconMaterialKind.ImageFilterBlackWhite),
                        WpfTool(VISION_MENU.Filter, PackIconMaterialKind.Filter),
                        WpfTool(VISION_MENU.Morphology, PackIconMaterialKind.Shape),
                        WpfTool(VISION_MENU.Arithmetic, PackIconMaterialKind.CalculatorVariant),
                        WpfTool(VISION_MENU.EdgeDetection, PackIconMaterialKind.ImageFilterHdr),
                        WpfTool(VISION_MENU.RotateAndScale, PackIconMaterialKind.Rotate3dVariant),
                        WpfTool(VISION_MENU.AffineTransform, PackIconMaterialKind.AxisArrow),
                        WpfTool(VISION_MENU.LineFixture, PackIconMaterialKind.Target),
                        WpfTool(VISION_MENU.PointFixture, PackIconMaterialKind.LinkVariant),
                        WpfTool(VISION_MENU.Histogram, PackIconMaterialKind.ChartHistogram),
                        WpfTool(VISION_MENU.HSV, PackIconMaterialKind.Palette),
                        WpfTool(VISION_MENU.HsvRange, PackIconMaterialKind.Palette),
                        WpfTool(VISION_MENU.LabColorRange, PackIconMaterialKind.PaletteSwatch),
                        WpfTool(VISION_MENU.LocalSpotRange, PackIconMaterialKind.ContrastCircle),
                        WpfTool(VISION_MENU.Mean, PackIconMaterialKind.Brightness6),
                        WpfTool(VISION_MENU.MultiMatchMean, PackIconMaterialKind.Brightness6),
                        WpfTool(VISION_MENU.ReferenceDifference, PackIconMaterialKind.ImageMultipleOutline),
                        WpfTool(VISION_MENU.OverlayMerge, PackIconMaterialKind.LayersOutline),
                        WpfTool(VISION_MENU.GrayRegionStatistics, PackIconMaterialKind.ChartHistogram)
                    }),
                new OpenVisionShellNavGroup(
                    OpenVisionLanguageService.T("Menu.Algorithm"),
                    new[]
                    {
                        WpfTool(VISION_MENU.Blob, PackIconMaterialKind.VectorCircle),
                        WpfTool(VISION_MENU.Contour, PackIconMaterialKind.VectorSquare),
                        WpfTool(VISION_MENU.Line, PackIconMaterialKind.VectorLine),
                        WpfTool(VISION_MENU.PinArrayGap, PackIconMaterialKind.ArrowExpandHorizontal),
                        WpfTool(VISION_MENU.Matching, PackIconMaterialKind.CrosshairsGps),
                        WpfTool(VISION_MENU.EdgeBasedMatching, PackIconMaterialKind.ShapeOutline),
                        WpfTool(VISION_MENU.FeatureMatching, PackIconMaterialKind.ImageSearch),
                        WpfTool(VISION_MENU.Corner, PackIconMaterialKind.CropFree),
                        WpfTool(VISION_MENU.QrCode, PackIconMaterialKind.Qrcode),
                        WpfTool(VISION_MENU.CircleGauge, PackIconMaterialKind.VectorCircle),
                        WpfTool(VISION_MENU.RotatedCaliper, PackIconMaterialKind.VectorLine),
                        WpfTool(VISION_MENU.CaliperEdgePair, PackIconMaterialKind.SwapHorizontal),
                        WpfTool(VISION_MENU.CaliperPairTrack, PackIconMaterialKind.AxisArrow),
                        WpfTool(VISION_MENU.GeometryMeasure, PackIconMaterialKind.VectorRectangle),
                        PipelineTool(VISION_MENU.Pipeline, PackIconMaterialKind.ChartTimelineVariant)
                    })
            };
        }

        public static IReadOnlyList<OpenVisionShellNavGroup> CreateWorkbenchToolGroups(IReadOnlyList<OpenVisionShellNavGroup> navigationGroups)
        {
            Dictionary<VISION_MENU, OpenVisionShellNavItem> tools = navigationGroups.SelectMany(group => group.Items).ToDictionary(item => item.Menu);
            OpenVisionShellNavGroup Group(string key, params VISION_MENU[] menus)
            {
                OpenVisionShellNavGroup group = new OpenVisionShellNavGroup(OpenVisionLanguageService.T(key), menus.Select(menu => tools[menu]).ToList());
                group.SetVisible(group.Items.Any(item => item.IsVisible));
                return group;
            }

            return new[]
            {
                Group("Workbench.Tools.GroupPre", VISION_MENU.Threshold, VISION_MENU.Filter, VISION_MENU.Morphology, VISION_MENU.Arithmetic,
                    VISION_MENU.EdgeDetection, VISION_MENU.HSV, VISION_MENU.HsvRange, VISION_MENU.LabColorRange,
                    VISION_MENU.LocalSpotRange, VISION_MENU.Histogram),
                Group("Workbench.Tools.GroupLocate", VISION_MENU.Matching, VISION_MENU.EdgeBasedMatching, VISION_MENU.FeatureMatching,
                    VISION_MENU.RotateAndScale, VISION_MENU.AffineTransform, VISION_MENU.LineFixture, VISION_MENU.PointFixture),
                Group("Workbench.Tools.GroupInspect", VISION_MENU.Blob, VISION_MENU.Contour, VISION_MENU.Line, VISION_MENU.Mean,
                    VISION_MENU.ReferenceDifference, VISION_MENU.OverlayMerge, VISION_MENU.GrayRegionStatistics, VISION_MENU.Corner, VISION_MENU.QrCode, VISION_MENU.CircleGauge,
                    VISION_MENU.RotatedCaliper, VISION_MENU.CaliperEdgePair, VISION_MENU.CaliperPairTrack, VISION_MENU.GeometryMeasure),
                Group("Workbench.Tools.GroupLegacy", VISION_MENU.MultiMatchMean, VISION_MENU.PinArrayGap)
            };
        }

        private static OpenVisionShellNavItem WpfTool(
            VISION_MENU menu,
            PackIconMaterialKind iconKind,
            bool isActive = false)
        {
            return OpenVisionShellNavItem.Create(
                menu,
                DisplayName(menu),
                iconKind,
                OpenVisionLanguageService.T("Shell.Navigation.DirectBadge"),
                StatusBrushes.Tool,
                OpenVisionLanguageService.T("Shell.Navigation.DirectDescription"),
                isActive,
                requiresWorkspaceImage: true,
                requiresTemplate: menu == VISION_MENU.Matching
                    || menu == VISION_MENU.EdgeBasedMatching
                    || menu == VISION_MENU.FeatureMatching,
                searchTerms: SearchTerms(menu));
        }

        private static OpenVisionShellNavItem PendingAlgorithmTool(
            VISION_MENU menu,
            PackIconMaterialKind iconKind)
        {
            return OpenVisionShellNavItem.Create(
                menu,
                DisplayName(menu),
                iconKind,
                OpenVisionLanguageService.T("Shell.PendingTool.NavStatus"),
                StatusBrushes.Pending,
                OpenVisionLanguageService.T("Shell.PendingTool.NavDescription"),
                isActive: false,
                searchTerms: SearchTerms(menu));
        }

        private static OpenVisionShellNavItem PendingWpfTool(
            VISION_MENU menu,
            PackIconMaterialKind iconKind)
        {
            return OpenVisionShellNavItem.Create(
                menu,
                DisplayName(menu),
                iconKind,
                OpenVisionLanguageService.T("Shell.Navigation.PropertyBadge"),
                StatusBrushes.Pending,
                OpenVisionLanguageService.T("Shell.Navigation.PropertyDescription"),
                isActive: false,
                searchTerms: SearchTerms(menu));
        }

        private static OpenVisionShellNavItem PipelineTool(
            VISION_MENU menu,
            PackIconMaterialKind iconKind)
        {
            return OpenVisionShellNavItem.Create(
                menu,
                DisplayName(menu),
                iconKind,
                OpenVisionLanguageService.T("Shell.Navigation.PipelineBadge"),
                StatusBrushes.Pipeline,
                OpenVisionLanguageService.T("Shell.Navigation.PipelineDescription"),
                isActive: false,
                searchTerms: SearchTerms(menu));
        }

        private static string SearchTerms(VISION_MENU menu)
        {
            switch (menu)
            {
                case VISION_MENU.Threshold:
                    return "이진화 스레시홀드 임계값 흑백 밝기 grayscale gv binary binarize threshold maxvalue binaryinv";
                case VISION_MENU.Filter:
                    return "필터 블러 가우시안 미디언 양방향 샤프닝 잡음 blur gaussian median bilateral sharpen noise kernel sigma";
                case VISION_MENU.Morphology:
                    return "모폴로지 침식 팽창 열기 닫기 morphology erode dilate open close kernel iterations";
                case VISION_MENU.Arithmetic:
                    return "산술 논리 연산 합성 차이 arithmetic add subtract multiply divide bitwise and or xor not inputlayerb";
                case VISION_MENU.EdgeDetection:
                    return "에지 경계선 캐니 미분 edge canny sobel scharr laplacian hough gradient";
                case VISION_MENU.RotateAndScale:
                    return "회전 크기 변환 기하학 rotate scale geometry angle scalex scaley";
                case VISION_MENU.AffineTransform:
                    return "어파인 행렬 3점 좌표 보정 기하 변환 affine matrix three point transform shear translation warp";
                case VISION_MENU.Histogram:
                    return "히스토그램 명암비 밝기 평활화 histogram contrast brightness equalize clahe normalize";
                case VISION_MENU.HsvRange:
                    return OpenVisionLanguageService.T("Workbench.Search.HsvRange");
                case VISION_MENU.LabColorRange:
                    return OpenVisionLanguageService.T("Workbench.Search.LabColorRange");
                case VISION_MENU.LocalSpotRange:
                    return OpenVisionLanguageService.T("Workbench.Search.LocalSpotRange");
                case VISION_MENU.GrayRegionStatistics:
                    return OpenVisionLanguageService.T("Workbench.Search.GrayRegionStatistics");
                case VISION_MENU.Corner:
                case VISION_MENU.QrCode:
                case VISION_MENU.CircleGauge:
                case VISION_MENU.RotatedCaliper:
                case VISION_MENU.CaliperEdgePair:
                case VISION_MENU.CaliperPairTrack:
                case VISION_MENU.GeometryMeasure:
                case VISION_MENU.LineFixture:
                case VISION_MENU.PointFixture:
                case VISION_MENU.MultiMatchMean:
                case VISION_MENU.ReferenceDifference:
                case VISION_MENU.OverlayMerge:
                case VISION_MENU.PinArrayGap:
                    return OpenVisionLanguageService.T("Workbench.Search." + menu);
                case VISION_MENU.HSV:
                    return "색상 컬러 범위 마스크 hsv color mask hue saturation value huemin huemax";
                case VISION_MENU.Mean:
                    return "평균 밝기 표준편차 gv mean average brightness stddev meanvalueavg";
                case VISION_MENU.Blob:
                    return "블랍 레이블링 개수 면적 위치 결함 유무 blob labeling count area bounds presence defect resultcount areaavg boundswidth";
                case VISION_MENU.Contour:
                    return "외곽선 윤곽 형상 면적 둘레 contour outline shape perimeter area bounds resultcount areamax";
                case VISION_MENU.Line:
                    return "라인 핀 거리 교점 길이 간격 피치 측정 보정 line pin distance intersection gauge edge length gap pitch clearance measurement linedistance distancemmavg distancemmrange pixelpermm roi contrast";
                case VISION_MENU.Matching:
                    return "템플릿 매칭 패턴 위치 검출 점수 matching template pattern presence locate score scoremax resultcount";
                case VISION_MENU.EdgeBasedMatching:
                    return "에지 기반 매칭 윤곽 템플릿 점수 edge based matching outline shape template score canny";
                case VISION_MENU.FeatureMatching:
                    return "특징점 매칭 키포인트 기술자 호모그래피 feature sift keypoint descriptor homography matching ransac";
                case VISION_MENU.Pipeline:
                    return "파이프라인 흐름 레시피 스텝 레이어 리뷰 pipeline flow recipe step layer review result merge";
                default:
                    return string.Empty;
            }
        }

        internal static string DisplayName(VISION_MENU menu)
        {
            string name = menu.ToString();
            return T(DisplayNameKey(name), name);
        }

        internal static string DisplayNameKey(string name) => name switch
        {
            nameof(VISION_MENU.RotatedCaliper) => "Workbench.Tool.Caliper",
            nameof(VISION_MENU.CaliperEdgePair) => "Workbench.Tool.CaliperPair",
            nameof(VISION_MENU.Corner) or nameof(VISION_MENU.QrCode) or nameof(VISION_MENU.CircleGauge)
                or nameof(VISION_MENU.CaliperPairTrack) or nameof(VISION_MENU.GeometryMeasure)
                or nameof(VISION_MENU.LineFixture) or nameof(VISION_MENU.PointFixture) or nameof(VISION_MENU.MultiMatchMean)
                or nameof(VISION_MENU.ReferenceDifference) or nameof(VISION_MENU.OverlayMerge) or nameof(VISION_MENU.PinArrayGap) => "Workbench.Tool." + name,
            _ => "VisionMenu." + name
        };

        // 단계 종류(ToolType)를 맡는 툴 메뉴입니다. Line 메뉴 하나가 LineGauge·LineDistance·LineIntersection을,
        // RotateAndScale 메뉴가 RotateScale을 맡습니다(작업대 단계 카드의 OpenVisionWorkbenchPipelineViewModel.FindToolForStep과 같은 규칙).
        // 메뉴가 없는 종류(OverlayMerge, MultiMatchMean 등)는 false를 돌려줍니다.
        internal static bool TryGetToolMenu(string toolType, out VISION_MENU menu)
        {
            string type = VisionPipelineNormalizer.NormalizeToolType(toolType);
            menu = VISION_MENU.Pipeline;
            if (type is "linegauge" or "linedistance" or "lineintersection") { menu = VISION_MENU.Line; return true; }
            if (type == "rotatescale") { menu = VISION_MENU.RotateAndScale; return true; }
            foreach (VISION_MENU candidate in Enum.GetValues(typeof(VISION_MENU)))
            {
                if (candidate != VISION_MENU.Pipeline && VisionPipelineNormalizer.NormalizeToolType(candidate.ToString()) == type) { menu = candidate; return true; }
            }
            return false;
        }

        // 단계 종류의 표시 이름(현재 언어의 툴 이름)입니다. 메뉴가 없는 종류는 ToolType을 그대로 씁니다.
        internal static string ToolTypeDisplayName(string toolType) => TryGetToolMenu(toolType, out VISION_MENU menu) ? DisplayName(menu) : toolType ?? string.Empty;

        private static string T(string key, string fallback)
        {
            string value = OpenVisionLanguageService.T(key);
            return string.IsNullOrWhiteSpace(value) || string.Equals(value, key, StringComparison.Ordinal)
                ? fallback
                : value;
        }


        private static class StatusBrushes
        {
            public static readonly Brush Tool = new SolidColorBrush(Color.FromRgb(138, 215, 218));
            public static readonly Brush Pending = new SolidColorBrush(Color.FromRgb(244, 197, 66));
            public static readonly Brush Pipeline = new SolidColorBrush(Color.FromRgb(105, 214, 154));
        }
    }

    public sealed class OpenVisionShellNavGroup : ObservableObject
    {
        private bool isVisible = true;

        public OpenVisionShellNavGroup(string title, IReadOnlyList<OpenVisionShellNavItem> items)
        {
            Title = title ?? string.Empty;
            Items = items ?? Array.Empty<OpenVisionShellNavItem>();
        }

        public string Title { get; }
        public IReadOnlyList<OpenVisionShellNavItem> Items { get; }
        public int VisibleItemCount => Items.Count(item => item.IsVisible);
        public bool IsVisible
        {
            get => isVisible;
            private set => SetProperty(ref isVisible, value);
        }

        public void SetVisible(bool value)
        {
            IsVisible = value;
        }
    }

    public sealed class OpenVisionShellNavItem : ObservableObject
    {
        private static readonly Brush ActiveTextBrush = Brushes.White;
        private static readonly Brush InactiveTextBrush = new SolidColorBrush(Color.FromRgb(215, 236, 238));
        private bool isActive;
        private string statusLabel;
        private Brush statusBrush;
        private string description;
        private string toolTip;
        private readonly string searchText;
        private bool isVisible = true;
        private bool hasTemplate;

        private OpenVisionShellNavItem(
            VISION_MENU menu,
            string title,
            PackIconMaterialKind iconKind,
            string statusLabel,
            Brush statusBrush,
            string description,
            bool isActive,
            bool requiresWorkspaceImage,
            bool requiresTemplate,
            string searchTerms)
        {
            Menu = menu;
            CommandId = menu.ToString();
            Title = title ?? string.Empty;
            IconKind = iconKind;
            this.statusLabel = statusLabel ?? string.Empty;
            this.statusBrush = statusBrush ?? Brushes.Transparent;
            this.description = description ?? string.Empty;
            toolTip = string.IsNullOrWhiteSpace(this.description)
                ? Title
                : string.Format(System.Globalization.CultureInfo.CurrentCulture, "{0} - {1}", Title, this.description);
            RequiresWorkspaceImage = requiresWorkspaceImage;
            RequiresTemplate = requiresTemplate;
            HasGuidedSetup = OpenVisionGuidedSetupCatalog.TryResolveTemplate(menu, out _);
            OpenVisionLanguageService.TryGetEntry(OpenVisionShellCommandCatalog.DisplayNameKey(CommandId), out string korean, out string english);
            OpenVisionLanguageService.TryGetEntry("Workbench.Alias." + CommandId, out string previousName, out _);
            searchText = string.Join(" ", Title, CommandId, korean, english, previousName, searchTerms ?? string.Empty);
            IsActive = isActive;
        }


        private bool favorite;
        public bool IsFavorite
        {
            get => favorite;
            internal set => SetProperty(ref favorite, value);
        }

        public VISION_MENU Menu { get; }
        public string CommandId { get; }
        public string Title { get; }
        public PackIconMaterialKind IconKind { get; }
        public string StatusLabel => statusLabel;
        public Brush StatusBrush => statusBrush;
        public string Description => description;
        public string ToolTip => toolTip;
        public bool RequiresWorkspaceImage { get; }
        public bool RequiresTemplate { get; }
        public bool HasGuidedSetup { get; }
        public string WorkbenchNoticeText => RequiresTemplate && !hasTemplate ? OpenVisionLanguageService.T("Workbench.Tools.NeedTemplate")
            : Menu == VISION_MENU.Arithmetic ? OpenVisionLanguageService.T("Workbench.Tools.TwoInputs")
            : Menu == VISION_MENU.HSV ? OpenVisionLanguageService.T("Workbench.Tools.MaskOutput")
            : Menu == VISION_MENU.Histogram ? OpenVisionLanguageService.T("Workbench.Tools.NotAddable") : string.Empty;
        public bool HasWorkbenchNotice => !string.IsNullOrEmpty(WorkbenchNoticeText);
        public bool IsVisible
        {
            get => isVisible;
            private set => SetProperty(ref isVisible, value);
        }
        public bool IsActive
        {
            get => isActive;
            private set
            {
                if (isActive == value) { return; }
                isActive = value;
                OnPropertyChanged(nameof(IsActive));
                OnPropertyChanged(nameof(TextBrush));
                OnPropertyChanged(nameof(FontWeight));
            }
        }

        public Brush TextBrush => IsActive ? ActiveTextBrush : InactiveTextBrush;
        public FontWeight FontWeight => IsActive ? FontWeights.SemiBold : FontWeights.Normal;

        public static OpenVisionShellNavItem Create(
            VISION_MENU menu,
            string title,
            PackIconMaterialKind iconKind,
            string statusLabel,
            Brush statusBrush,
            string description,
            bool isActive,
            bool requiresWorkspaceImage = false,
            bool requiresTemplate = false,
            string searchTerms = "")
        {
            return new OpenVisionShellNavItem(menu, title, iconKind, statusLabel, statusBrush, description, isActive, requiresWorkspaceImage, requiresTemplate, searchTerms);
        }

        public void SetActive(bool value)
        {
            IsActive = value;
        }

        public bool MatchesSearch(string query)
        {
            string[] tokens = (query ?? string.Empty).Split(
                new[] { ' ', '\t', '\r', '\n', ',', '/', '|' },
                StringSplitOptions.RemoveEmptyEntries);
            return tokens.All(token => searchText.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0);
        }

        public void SetVisible(bool value)
        {
            IsVisible = value;
        }

        public void SetTemplateReady(bool value)
        {
            if (hasTemplate == value) { return; }
            hasTemplate = value;
            OnPropertyChanged(nameof(WorkbenchNoticeText));
            OnPropertyChanged(nameof(HasWorkbenchNotice));
        }

        public void SetReadiness(string label, Brush brush, string readinessDescription)
        {
            statusLabel = label ?? string.Empty;
            statusBrush = brush ?? Brushes.Transparent;
            description = readinessDescription ?? string.Empty;
            toolTip = string.IsNullOrWhiteSpace(description)
                ? Title
                : string.Format(CultureInfo.CurrentCulture, "{0} - {1}", Title, description);
            OnPropertyChanged(nameof(StatusLabel));
            OnPropertyChanged(nameof(StatusBrush));
            OnPropertyChanged(nameof(Description));
            OnPropertyChanged(nameof(ToolTip));
        }

    }
}
