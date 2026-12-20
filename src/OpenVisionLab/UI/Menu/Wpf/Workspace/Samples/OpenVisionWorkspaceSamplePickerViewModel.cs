using OpenVisionLab.Mvvm;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;

namespace OpenVisionLab
{
    internal sealed class OpenVisionWorkspaceSamplePickerViewModel : ObservableObject
    {
        #region Fields

        private readonly List<VisionPipelineSampleCatalogItem> samples;
        private readonly bool imageOnly;
        private readonly IReadOnlyList<OpenVisionWorkspaceSampleCatalogSourceOption> catalogSourceOptions;
        private readonly ICollectionView samplesView;
        private readonly RelayCommand openLearnDocumentCommand;
        private readonly RelayCommand openLearnAndSelectCommand;
        private readonly RelayCommand acceptSelectionCommand;
        private readonly RelayCommand selectCounterpartSampleCommand;
        private IReadOnlyList<OpenVisionWorkspaceSampleFocusOption> sampleFocusOptions;
        private IReadOnlyList<OpenVisionWorkspaceSampleLearnPathOption> learnPathOptions;
        private VisionPipelineSampleCatalogItem selectedSample;
        private OpenVisionWorkspaceSampleCatalogSourceOption selectedCatalogSourceOption;
        private OpenVisionWorkspaceSampleFocusOption selectedSampleFocusOption;
        private OpenVisionWorkspaceSampleLearnPathOption selectedLearnPathOption;
        private string searchText = string.Empty;
        private string imageSelectionRole = "one";

        #endregion

        #region Constructors

        public OpenVisionWorkspaceSamplePickerViewModel(IEnumerable<VisionPipelineSampleCatalogItem> samples)
            : this(samples, null)
        {
        }

        public OpenVisionWorkspaceSamplePickerViewModel(IEnumerable<VisionPipelineSampleCatalogItem> samples, string preferredLearnPathId)
            : this(samples, preferredLearnPathId, false)
        {
        }

        public OpenVisionWorkspaceSamplePickerViewModel(IEnumerable<VisionPipelineSampleCatalogItem> samples, string preferredLearnPathId, bool imageOnly)
        {
            this.imageOnly = imageOnly;
            this.samples = (samples ?? Enumerable.Empty<VisionPipelineSampleCatalogItem>())
                .Where(item => item != null
                    && item.CanOpen
                    && item.CatalogSourceKind != VisionPipelineSampleCatalogSourceKind.LocalLegacy)
                .ToList();
            catalogSourceOptions = OpenVisionWorkspaceSampleCatalogSourceOption.Create(this.samples);
            openLearnDocumentCommand = new RelayCommand(OpenLearnDocument, () => HasLearnDocument);
            openLearnAndSelectCommand = new RelayCommand(OpenLearnAndSelect, () => CanOpenLearnAndSample);
            acceptSelectionCommand = new RelayCommand(AcceptSelection, () => CanSelect);
            selectCounterpartSampleCommand = new RelayCommand(SelectCounterpartSample, CanSelectCounterpartSample);
            selectedCatalogSourceOption = ResolveInitialCatalogSourceOption(preferredLearnPathId);
            RebuildSampleFocusOptions(preferredFocusId: null);
            RebuildLearnPathOptions(preferredLearnPathId);

            samplesView = CollectionViewSource.GetDefaultView(this.samples);
            samplesView.Filter = MatchesSampleFilter;
            selectedSample = FirstVisibleSample();
        }

        #endregion

        #region Events

        internal event EventHandler SelectionAccepted;

        #endregion

        #region Properties

        public bool IsImageOnly => imageOnly;
        public Visibility ImageWorkflowVisibility => imageOnly ? Visibility.Visible : Visibility.Collapsed;
        public string ImageSelectionRole
        {
            get => imageSelectionRole;
            set { if (value is "one" or "set" or "nolabel" && SetProperty(ref imageSelectionRole, value)) { RaiseImageSelection(); } }
        }
        public bool SelectOne { get => ImageSelectionRole == "one"; set { if (value) { ImageSelectionRole = "one"; } } }
        public bool SelectSet { get => ImageSelectionRole == "set"; set { if (value) { ImageSelectionRole = "set"; } } }
        public bool SelectUnlabeled { get => ImageSelectionRole == "nolabel"; set { if (value) { ImageSelectionRole = "nolabel"; } } }
        public IReadOnlyList<VisionPipelineSampleCatalogItem> SelectedImageSamples => SelectedSample == null ? Array.Empty<VisionPipelineSampleCatalogItem>()
            : ImageSelectionRole == "one" || string.IsNullOrWhiteSpace(SelectedSample.PairGroup) ? new[] { SelectedSample }
            : samples.Where(item => item.CatalogSourceKind == SelectedSample.CatalogSourceKind && string.Equals(item.PairGroup, SelectedSample.PairGroup, StringComparison.OrdinalIgnoreCase)).GroupBy(item => item.ImageFullPath, StringComparer.OrdinalIgnoreCase).Select(group => group.First()).ToArray();
        public bool UseCatalogLabels => ImageSelectionRole == "set";
        public string ImageSetText => OpenVisionLanguageService.T("Workspace.SamplePicker.ImageSet");
        public string ImageOneText => OpenVisionLanguageService.T("Workspace.SamplePicker.ImageOne");
        public string ImageUnlabeledText => OpenVisionLanguageService.T("Workspace.SamplePicker.ImageUnlabeled");
        public string ImageSelectionNotice => OpenVisionLanguageService.T("Workbench.Samples.SelectionNotice");
        public string ImageRoleSummary => string.Format(CultureInfo.CurrentCulture, OpenVisionLanguageService.T(UseCatalogLabels ? "Workbench.Samples.RoleWithLabelsFormat" : "Workbench.Samples.RoleWithoutLabelsFormat"), SelectedImageSamples.Count);

        public ICollectionView SamplesView => samplesView;

        public ICommand OpenLearnDocumentCommand => openLearnDocumentCommand;

        public ICommand OpenLearnAndSelectCommand => openLearnAndSelectCommand;

        public ICommand AcceptSelectionCommand => acceptSelectionCommand;

        public ICommand SelectCounterpartSampleCommand => selectCounterpartSampleCommand;

        public IReadOnlyList<OpenVisionWorkspaceSampleCatalogSourceOption> CatalogSourceOptions => catalogSourceOptions;

        public IReadOnlyList<OpenVisionWorkspaceSampleFocusOption> SampleFocusOptions => sampleFocusOptions;

        public IReadOnlyList<OpenVisionWorkspaceSampleLearnPathOption> LearnPathOptions => learnPathOptions;

        public string DialogTitleText => imageOnly ? OpenVisionLanguageService.T("Workbench.Samples.Title") : OpenVisionLanguageService.T("Workspace.SamplePicker.CatalogTitle");

        public string HeaderText => imageOnly ? OpenVisionLanguageService.T("Workbench.Samples.Title") : OpenVisionLanguageService.T("Workspace.SamplePicker.Header");

        public string IntroText => imageOnly ? OpenVisionLanguageService.T("Workbench.Samples.Intro") : OpenVisionLanguageService.T("Workspace.SamplePicker.Introduction");

        public string SearchLabelText => OpenVisionLanguageService.T("Localization.Search");

        public string CatalogSourceLabelText => OpenVisionLanguageService.T("PipelineSamples.CatalogSource");

        public string ActiveRouteSummaryText => string.Format(
            CultureInfo.CurrentCulture,
            OpenVisionLanguageService.T("Workspace.SamplePicker.ActiveRouteFormat"),
            SelectedCatalogSourceOption?.DisplayName ?? "-",
            SelectedSampleFocusOption?.DisplayName ?? "-",
            SelectedLearnPathOption?.DisplayName ?? "-");

        public string ActiveCatalogSourceText => SelectedCatalogSourceOption == null
            ? OpenVisionLanguageService.T("PipelineSamples.CatalogSourceEmpty")
            : SelectedCatalogSourceOption.Description;

        public string SampleFocusLabelText => OpenVisionLanguageService.T("Workspace.SamplePicker.FocusLabel");

        public string ActiveSampleFocusText => SelectedSampleFocusOption == null
            ? OpenVisionLanguageService.T("Workspace.SamplePicker.AllFocusDescription")
            : SelectedSampleFocusOption.Description;

        public string LearnPathLabelText => OpenVisionLanguageService.T("Workspace.SamplePicker.LearnPathLabel");

        public string ActiveLearnPathText => SelectedLearnPathOption == null
            ? OpenVisionLanguageService.T("Workspace.SamplePicker.AllPathDescription")
            : string.Format(
                CultureInfo.CurrentCulture,
                OpenVisionLanguageService.T("Workspace.SamplePicker.SelectedPathFormat"),
                SelectedLearnPathOption.DisplayName,
                SelectedLearnPathOption.SampleCountText,
                SelectedLearnPathOption.Description);

        public string SearchHintText => OpenVisionLanguageService.T("Workspace.SamplePicker.SearchHint");

        public string ListTitleText => OpenVisionLanguageService.T("Workspace.SamplePicker.ListTitle");

        public string DetailTitleText => OpenVisionLanguageService.T("Workspace.SamplePicker.DetailTitle");

        public string BenchmarkLabelText => OpenVisionLanguageService.T("Workspace.SamplePicker.Benchmark");

        public string PairComparisonLabelText => OpenVisionLanguageService.T("Workspace.SamplePicker.PairComparison");

        public string PairDecisionLabelText => OpenVisionLanguageService.T("Workspace.SamplePicker.PairDecision");

        public string SelectCounterpartSampleButtonText
        {
            get
            {
                if (SelectedSample != null && string.Equals(SelectedSample.PairRole?.Trim(), "Good", StringComparison.OrdinalIgnoreCase))
                {
                    return OpenVisionLanguageService.T("Workspace.SamplePicker.SelectNg");
                }

                if (SelectedSample != null
                    && (SelectedSample.ExpectsFailure
                        || string.Equals(SelectedSample.PairRole?.Trim(), "Bad", StringComparison.OrdinalIgnoreCase)))
                {
                    return OpenVisionLanguageService.T("Workspace.SamplePicker.SelectOk");
                }

                return OpenVisionLanguageService.T("Workspace.SamplePicker.SelectOpposite");
            }
        }

        public string LearnModeLabelText => OpenVisionLanguageService.T("Workspace.SamplePicker.LearnMode");

        public string RecommendedStartLabelText => OpenVisionLanguageService.T("Workspace.SamplePicker.RecommendedStart");

        public string ResultExplanationLabelText => OpenVisionLanguageService.T("Workspace.SamplePicker.ResultMeaning");

        public string FailureCauseLabelText => OpenVisionLanguageService.T("Workspace.SamplePicker.FailureCauses");

        public string GoalLabelText => OpenVisionLanguageService.T("Workspace.SamplePicker.Goal");

        public string FlowLabelText => OpenVisionLanguageService.T("Workspace.SamplePicker.ToolFlow");

        public string ExpectedLabelText => OpenVisionLanguageService.T("Workspace.SamplePicker.Expected");

        public string CheckLabelText => OpenVisionLanguageService.T("Workspace.SamplePicker.CheckPoint");

        public string FixLabelText => OpenVisionLanguageService.T("Workspace.SamplePicker.IfNg");

        public string PairLabelText => OpenVisionLanguageService.T("Workspace.SamplePicker.Pair");

        public string PipelineLabelText => OpenVisionLanguageService.T("Workspace.SamplePicker.Pipeline");

        public string ImageLabelText => OpenVisionLanguageService.T("Workspace.SamplePicker.InputImage");

        public string OpenButtonText => imageOnly ? OpenVisionLanguageService.T("Workbench.Samples.AddImage") : OpenVisionLanguageService.T("Workspace.SamplePicker.OpenSample");

        public string OpenLearnAndSampleButtonText => OpenVisionLanguageService.T("Workspace.SamplePicker.OpenLearnAndSample");

        public string CancelButtonText => OpenVisionLanguageService.T("Common.Cancel");

        public string ManualPreviewNoticeText => OpenVisionLanguageService.T("Workspace.SamplePicker.OpenSampleHelp");

        public Visibility LearnWorkflowVisibility => imageOnly ? Visibility.Collapsed : Visibility.Visible;

        public string PracticeWorkflowLabelText => OpenVisionLanguageService.T("Workspace.SamplePicker.PracticeWorkflow");

        public string PracticeWorkflowText => OpenVisionLanguageService.T("Workspace.SamplePicker.PracticeHelp");

        public string LearnDocumentLabelText => OpenVisionLanguageService.T("Workspace.SamplePicker.LearnDocument");

        public string LearnDocumentTitleText =>
            OpenVisionWorkspaceLearnDocumentService.ResolveDocumentTitle(SelectedSample, SelectedLearnPathOption);

        public string LearnDocumentDescriptionText => HasLearnDocument
            ? string.Format(
                CultureInfo.CurrentCulture,
                OpenVisionLanguageService.T("Workspace.SamplePicker.LearnDocumentHelpFormat"),
                LearnDocumentTitleText)
            : OpenVisionLanguageService.T("Workspace.SamplePicker.LearnDocumentMissing");

        public string OpenLearnDocumentButtonText => OpenVisionLanguageService.T("Workspace.SamplePicker.OpenLearnDocument");

        public bool HasLearnDocument =>
            OpenVisionWorkspaceLearnDocumentService.TryResolveDocumentPath(SelectedSample, SelectedLearnPathOption, out _);

        public bool CanOpenLearnAndSample => !imageOnly && CanSelect && HasLearnDocument;

        public string SearchText
        {
            get => searchText;
            set
            {
                if (!SetProperty(ref searchText, value ?? string.Empty))
                {
                    return;
                }

                RefreshSampleFilter();
            }
        }

        public OpenVisionWorkspaceSampleCatalogSourceOption SelectedCatalogSourceOption
        {
            get => selectedCatalogSourceOption;
            set
            {
                OpenVisionWorkspaceSampleCatalogSourceOption next = value ?? catalogSourceOptions.FirstOrDefault();
                if (!SetProperty(ref selectedCatalogSourceOption, next))
                {
                    return;
                }

                string previousLearnPathId = selectedLearnPathOption?.Id;
                string previousFocusId = selectedSampleFocusOption?.Id;
                RebuildSampleFocusOptions(previousFocusId);
                RebuildLearnPathOptions(previousLearnPathId);
                RefreshSampleFilter();
                OnPropertyChanged(nameof(ActiveCatalogSourceText));
                OnPropertyChanged(nameof(ActiveRouteSummaryText));
            }
        }

        public OpenVisionWorkspaceSampleFocusOption SelectedSampleFocusOption
        {
            get => selectedSampleFocusOption;
            set
            {
                OpenVisionWorkspaceSampleFocusOption next = value ?? sampleFocusOptions.FirstOrDefault();
                if (!SetProperty(ref selectedSampleFocusOption, next))
                {
                    return;
                }

                string previousLearnPathId = selectedLearnPathOption?.Id;
                RebuildLearnPathOptions(previousLearnPathId);
                RefreshSampleFilter();
                OnPropertyChanged(nameof(ActiveSampleFocusText));
                OnPropertyChanged(nameof(ActiveRouteSummaryText));
            }
        }

        public OpenVisionWorkspaceSampleLearnPathOption SelectedLearnPathOption
        {
            get => selectedLearnPathOption;
            set
            {
                if (!SetProperty(ref selectedLearnPathOption, value ?? learnPathOptions.FirstOrDefault()))
                {
                    return;
                }

                RefreshSampleFilter();
                OnPropertyChanged(nameof(ActiveLearnPathText));
                OnPropertyChanged(nameof(ActiveRouteSummaryText));
                NotifyLearnDocumentChanged();
            }
        }

        public VisionPipelineSampleCatalogItem SelectedSample
        {
            get => selectedSample;
            set
            {
                if (!SetProperty(ref selectedSample, value))
                {
                    return;
                }

                RaiseImageSelection();
                OnPropertyChanged(nameof(CanSelect));
                OnPropertyChanged(nameof(CanOpenLearnAndSample));
                OnPropertyChanged(nameof(SelectedImageSource));
                OnPropertyChanged(nameof(SelectionSummaryText));
                OnPropertyChanged(nameof(SelectedPipelineText));
                OnPropertyChanged(nameof(SelectedImageText));
                OnPropertyChanged(nameof(BenchmarkOutcomeText));
                OnPropertyChanged(nameof(BenchmarkSummaryText));
                OnPropertyChanged(nameof(BenchmarkPairText));
                OnPropertyChanged(nameof(HasPairComparison));
                OnPropertyChanged(nameof(PairComparisonVisibility));
                OnPropertyChanged(nameof(PairComparisonSummaryText));
                OnPropertyChanged(nameof(PairComparisonDetailText));
                OnPropertyChanged(nameof(PairDecisionVisibility));
                OnPropertyChanged(nameof(PairDecisionSummaryText));
                OnPropertyChanged(nameof(PairDecisionMetricText));
                OnPropertyChanged(nameof(PairDecisionChecklistText));
                OnPropertyChanged(nameof(PairDecisionNextActionText));
                OnPropertyChanged(nameof(PairDecisionQuickActionText));
                OnPropertyChanged(nameof(PairDecisionQuickWorkflowText));
                OnPropertyChanged(nameof(PairDecisionWorkflowText));
                OnPropertyChanged(nameof(ExploratoryGuideVisibility));
                OnPropertyChanged(nameof(ExploratoryGuideText));
                OnPropertyChanged(nameof(SelectCounterpartSampleButtonText));
                OnPropertyChanged(nameof(LearnModeText));
                OnPropertyChanged(nameof(RecommendedStartText));
                OnPropertyChanged(nameof(ResultExplanationText));
                OnPropertyChanged(nameof(FailureCauseText));
                selectCounterpartSampleCommand.RaiseCanExecuteChanged();
                acceptSelectionCommand.RaiseCanExecuteChanged();
                NotifyLearnDocumentChanged();
            }
        }

        public bool HasSamples => samples.Count > 0;

        public bool CanSelect => SelectedSample?.CanOpen == true;

        public int VisibleSampleCount => samplesView?.Cast<object>().Count() ?? 0;

        public ImageSource SelectedImageSource => LoadImageSource(SelectedSample?.ImageFullPath);

        public string ResultCountText
        {
            get
            {
                int visibleCount = VisibleSampleCount;
                int sourceCount = GetFocusFilteredSamples().Count;
                return string.Format(
                    CultureInfo.CurrentCulture,
                    OpenVisionLanguageService.T("Workspace.SamplePicker.VisibleCountFormat"),
                    visibleCount,
                    sourceCount);
            }
        }

        public string SelectionSummaryText
        {
            get
            {
                if (SelectedSample == null)
                {
                    return OpenVisionLanguageService.T("Workspace.SamplePicker.NoSelection");
                }

                string sizeError = OpenVisionWorkspaceImageAdmission.GetPixelLimitError(SelectedSample.ImageFullPath);
                if (sizeError != null) { return sizeError; }

                string category = string.IsNullOrWhiteSpace(SelectedSample.Category) ? "-" : SelectedSample.Category.Trim();
                return SelectedSample.SampleName
                    + " / "
                    + SelectedSample.CatalogSourceDisplayName
                    + " / "
                    + category
                    + " / "
                    + SelectedSample.Width
                    + "x"
                    + SelectedSample.Height;
            }
        }

        public string SelectedPipelineText =>
            SelectedSample == null || string.IsNullOrWhiteSpace(SelectedSample.BaselinePipeline)
                ? "-"
                : SelectedSample.BaselinePipeline;

        public string SelectedImageText =>
            SelectedSample == null || string.IsNullOrWhiteSpace(SelectedSample.ImagePath)
                ? "-"
                : SelectedSample.ImagePath;

        public string BenchmarkOutcomeText
        {
            get
            {
                if (SelectedSample == null)
                {
                    return "-";
                }

                if (IsExploreSample(SelectedSample))
                {
                    return OpenVisionLanguageService.T("Workspace.SamplePicker.Explore");
                }

                if (SelectedSample.ExpectsFailure
                    || string.Equals(SelectedSample.PairRole?.Trim(), "Bad", StringComparison.OrdinalIgnoreCase))
                {
                    return OpenVisionLanguageService.T("Workspace.SamplePicker.NgReference");
                }

                if (string.Equals(SelectedSample.PairRole?.Trim(), "Good", StringComparison.OrdinalIgnoreCase))
                {
                    return OpenVisionLanguageService.T("Workspace.SamplePicker.OkReference");
                }

                return OpenVisionLanguageService.T("Workspace.SamplePicker.OkCriteria");
            }
        }

        public string BenchmarkSummaryText
        {
            get
            {
                if (SelectedSample == null)
                {
                    return "-";
                }

                string expected = SelectedSample.ExpectedText;
                if (!string.IsNullOrWhiteSpace(expected) && expected != "-")
                {
                    if (IsExploreSample(SelectedSample))
                    {
                        return string.Format(
                            CultureInfo.CurrentCulture,
                            OpenVisionLanguageService.T("Workspace.SamplePicker.ReferenceMetricFormat"),
                            expected);
                    }

                    return string.Format(
                        CultureInfo.CurrentCulture,
                        OpenVisionLanguageService.T("Workspace.SamplePicker.CriteriaFormat"),
                        expected);
                }

                string reason = SelectedSample.ExpectedReasonText;
                if (!string.IsNullOrWhiteSpace(reason) && reason != "-")
                {
                    return reason;
                }

                return OpenVisionLanguageService.T("Workspace.SamplePicker.VerifyResults");
            }
        }

        public string BenchmarkPairText
        {
            get
            {
                if (SelectedSample == null)
                {
                    return "-";
                }

                return SelectedSample.HasPair
                    ? SelectedSample.PairText
                    : OpenVisionLanguageService.T("Workspace.SamplePicker.SingleSample");
            }
        }

        public bool HasPairComparison => ResolvePairSamples().Count > 1;

        public Visibility PairComparisonVisibility => HasPairComparison ? Visibility.Visible : Visibility.Collapsed;

        public string PairComparisonSummaryText
        {
            get
            {
                List<VisionPipelineSampleCatalogItem> pairSamples = ResolvePairSamples();
                if (pairSamples.Count <= 1)
                {
                    return OpenVisionLanguageService.T("Workspace.SamplePicker.NoPair");
                }

                int okCount = pairSamples.Count(IsOkReference);
                int ngCount = pairSamples.Count(IsNgReference);
                return string.Format(
                    CultureInfo.CurrentCulture,
                    OpenVisionLanguageService.T("Workspace.SamplePicker.PairCountsFormat"),
                    okCount,
                    ngCount,
                    pairSamples.Count);
            }
        }

        public string PairComparisonDetailText
        {
            get
            {
                List<VisionPipelineSampleCatalogItem> counterparts = ResolveCounterpartSamples();
                if (counterparts.Count == 0)
                {
                    return OpenVisionLanguageService.T("Workspace.SamplePicker.NoOpposite");
                }

                IEnumerable<string> summaries = counterparts.Take(3).Select(FormatPairReference);
                string detail = string.Join(", ", summaries);
                if (counterparts.Count > 3)
                {
                    detail += string.Format(
                        CultureInfo.CurrentCulture,
                        OpenVisionLanguageService.T("Workspace.SamplePicker.MoreReferencesFormat"),
                        counterparts.Count - 3);
                }

                return detail;
            }
        }

        public Visibility PairDecisionVisibility => PairDecisionGuide.HasGuide ? Visibility.Visible : Visibility.Collapsed;

        public string PairDecisionSummaryText => PairDecisionGuide.SummaryText;

        public string PairDecisionMetricText => PairDecisionGuide.MetricText;

        public string PairDecisionChecklistText => PairDecisionGuide.ChecklistText;

        public string PairDecisionNextActionText => PairDecisionGuide.NextActionText;

        public string PairDecisionQuickActionText
        {
            get
            {
                if (SelectedSample == null)
                {
                    return "-";
                }

                string metricText = ResolveQuickDecisionMetricText();
                if (IsOkReference(SelectedSample))
                {
                    return string.Format(
                        CultureInfo.CurrentCulture,
                        OpenVisionLanguageService.T("Workspace.SamplePicker.NextOpenNgFormat"),
                        metricText);
                }

                if (IsNgReference(SelectedSample))
                {
                    return string.Format(
                        CultureInfo.CurrentCulture,
                        OpenVisionLanguageService.T("Workspace.SamplePicker.NextVerifyOkFormat"),
                        metricText);
                }

                return string.Format(
                    CultureInfo.CurrentCulture,
                    OpenVisionLanguageService.T("Workspace.SamplePicker.NextCompareBothFormat"),
                    metricText);
            }
        }

        public string PairDecisionQuickWorkflowText
        {
            get
            {
                if (SelectedSample == null)
                {
                    return "-";
                }

                if (IsOkReference(SelectedSample))
                {
                    return OpenVisionLanguageService.T("Workspace.SamplePicker.ReviewOk");
                }

                if (IsNgReference(SelectedSample))
                {
                    return OpenVisionLanguageService.T("Workspace.SamplePicker.ReviewNg");
                }

                return OpenVisionLanguageService.T("Workspace.SamplePicker.ReviewBoth");
            }
        }

        public string PairDecisionWorkflowText => PairDecisionGuide.WorkflowText;

        public Visibility ExploratoryGuideVisibility => IsExploreSample(SelectedSample) ? Visibility.Visible : Visibility.Collapsed;

        public string ExploratoryGuideText => IsExploreSample(SelectedSample)
            ? OpenVisionLanguageService.T("Workspace.SamplePicker.ExploreHelp")
            : string.Empty;

        public string LearnModeText
        {
            get
            {
                if (SelectedSample == null)
                {
                    return "-";
                }

                string flow = SelectedSample.ToolFlowText ?? string.Empty;
                string category = SelectedSample.Category ?? string.Empty;
                if (ContainsAny(flow, category, "EdgeBased"))
                {
                    return OpenVisionLanguageService.T("Workspace.SamplePicker.LearnEdgeMatching");
                }

                if (ContainsAny(flow, category, "Feature"))
                {
                    return OpenVisionLanguageService.T("Workspace.SamplePicker.LearnFeatureMatching");
                }

                if (ContainsAny(flow, category, "Matching"))
                {
                    return OpenVisionLanguageService.T("Workspace.SamplePicker.LearnMatching");
                }

                if (ContainsAny(flow, category, "Filter", "EdgeDetection"))
                {
                    return OpenVisionLanguageService.T("Workspace.SamplePicker.LearnFilter");
                }

                if (ContainsAny(flow, category, "Morphology"))
                {
                    return OpenVisionLanguageService.T("Workspace.SamplePicker.LearnMorphology");
                }

                if (ContainsAny(flow, category, "Threshold"))
                {
                    return OpenVisionLanguageService.T("Workspace.SamplePicker.LearnThreshold");
                }

                if (ContainsAny(flow, category, "Blob"))
                {
                    return OpenVisionLanguageService.T("Workspace.SamplePicker.LearnBlob");
                }

                if (ContainsAny(flow, category, "LineDistance", "LineGauge", "Distance", "Measure"))
                {
                    return OpenVisionLanguageService.T("Workspace.SamplePicker.LearnLine");
                }

                if (ContainsAny(flow, category, "Contour"))
                {
                    return OpenVisionLanguageService.T("Workspace.SamplePicker.LearnContour");
                }

                if (ContainsAny(flow, category, "Mean"))
                {
                    return OpenVisionLanguageService.T("Workspace.SamplePicker.LearnMean");
                }

                return OpenVisionLanguageService.T("Workspace.SamplePicker.LearnDefault");
            }
        }

        public string RecommendedStartText
        {
            get
            {
                if (SelectedSample == null)
                {
                    return "-";
                }

                string flow = SelectedSample.ToolFlowText ?? string.Empty;
                string category = SelectedSample.Category ?? string.Empty;
                string startMode = SelectedSample.ExpectsFailure || string.Equals(SelectedSample.PairRole?.Trim(), "Bad", StringComparison.OrdinalIgnoreCase)
                    ? OpenVisionLanguageService.T("Workspace.SamplePicker.StartNg")
                    : OpenVisionLanguageService.T("Workspace.SamplePicker.StartBasic");

                if (ContainsAny(flow, category, "EdgeBased"))
                {
                    return startMode + " " + OpenVisionLanguageService.T("Workspace.SamplePicker.StartEdgeMatching");
                }

                if (ContainsAny(flow, category, "Feature"))
                {
                    return startMode + " " + OpenVisionLanguageService.T("Workspace.SamplePicker.StartFeatureMatching");
                }

                if (ContainsAny(flow, category, "Matching"))
                {
                    return startMode + " " + OpenVisionLanguageService.T("Workspace.SamplePicker.StartMatching");
                }

                if (ContainsAny(flow, category, "Blob", "Contour"))
                {
                    return startMode + " " + OpenVisionLanguageService.T("Workspace.SamplePicker.StartBlobOrContour");
                }

                if (ContainsAny(flow, category, "Threshold", "Filter", "Morphology", "EdgeDetection"))
                {
                    return startMode + " " + OpenVisionLanguageService.T("Workspace.SamplePicker.StartPreprocess");
                }

                if (ContainsAny(flow, category, "LineDistance", "LineGauge", "Distance", "Measure"))
                {
                    return startMode + " " + OpenVisionLanguageService.T("Workspace.SamplePicker.StartLine");
                }

                return startMode;
            }
        }

        public string ResultExplanationText
        {
            get
            {
                if (SelectedSample == null)
                {
                    return "-";
                }

                IReadOnlyList<VisionPipelineSampleExpectedMetric> metrics = SelectedSample.ExpectedMetrics;
                if (metrics.Count == 0)
                {
                    return OpenVisionLanguageService.T("Workspace.SamplePicker.CompareActualMetrics");
                }

                return string.Join(" ", metrics.Take(4).Select(FormatMetricExplanation));
            }
        }

        public string FailureCauseText
        {
            get
            {
                if (SelectedSample == null)
                {
                    return "-";
                }

                string flow = SelectedSample.ToolFlowText ?? string.Empty;
                string category = SelectedSample.Category ?? string.Empty;
                if (ContainsAny(flow, category, "EdgeBased"))
                {
                    return OpenVisionLanguageService.T("Workspace.SamplePicker.FailureEdgeMatching");
                }

                if (ContainsAny(flow, category, "Feature"))
                {
                    return OpenVisionLanguageService.T("Workspace.SamplePicker.FailureFeatureMatching");
                }

                if (ContainsAny(flow, category, "Matching"))
                {
                    return OpenVisionLanguageService.T("Workspace.SamplePicker.FailureMatching");
                }

                if (ContainsAny(flow, category, "Blob", "Contour"))
                {
                    return OpenVisionLanguageService.T("Workspace.SamplePicker.FailureBlobOrContour");
                }

                if (ContainsAny(flow, category, "LineDistance", "LineGauge", "Distance", "Measure"))
                {
                    return OpenVisionLanguageService.T("Workspace.SamplePicker.FailureLine");
                }

                string fixGuide = SelectedSample.FixGuideText;
                if (!string.IsNullOrWhiteSpace(fixGuide) && fixGuide != "-")
                {
                    return fixGuide;
                }

                return OpenVisionLanguageService.T("Workspace.SamplePicker.FailureDefault");
            }
        }

        #endregion

        #region Catalog Selection and Filtering

        private VisionPipelineSampleCatalogItem FirstVisibleSample()
        {
            return samplesView.Cast<VisionPipelineSampleCatalogItem>().FirstOrDefault();
        }

        private void RefreshSampleFilter()
        {
            samplesView.Refresh();
            if (SelectedSample == null || !MatchesSampleFilter(SelectedSample))
            {
                SelectedSample = FirstVisibleSample();
            }

            OnPropertyChanged(nameof(ResultCountText));
            OnPropertyChanged(nameof(VisibleSampleCount));
            selectCounterpartSampleCommand.RaiseCanExecuteChanged();
        }

        private void RebuildLearnPathOptions(string preferredLearnPathId)
        {
            List<VisionPipelineSampleCatalogItem> sourceSamples = GetFocusFilteredSamples();
            learnPathOptions = OpenVisionWorkspaceSampleLearnPathOption.Create(sourceSamples);
            selectedLearnPathOption = ResolveLearnPathOption(preferredLearnPathId);
            OnPropertyChanged(nameof(LearnPathOptions));
            OnPropertyChanged(nameof(SelectedLearnPathOption));
            OnPropertyChanged(nameof(ActiveLearnPathText));
            OnPropertyChanged(nameof(ActiveRouteSummaryText));
            NotifyLearnDocumentChanged();
        }

        private void RebuildSampleFocusOptions(string preferredFocusId)
        {
            List<VisionPipelineSampleCatalogItem> sourceSamples = GetSourceFilteredSamples();
            sampleFocusOptions = OpenVisionWorkspaceSampleFocusOption.Create(sourceSamples);
            selectedSampleFocusOption = ResolveSampleFocusOption(preferredFocusId);
            OnPropertyChanged(nameof(SampleFocusOptions));
            OnPropertyChanged(nameof(SelectedSampleFocusOption));
            OnPropertyChanged(nameof(ActiveSampleFocusText));
            OnPropertyChanged(nameof(ActiveRouteSummaryText));
        }

        private void NotifyLearnDocumentChanged()
        {
            OnPropertyChanged(nameof(HasLearnDocument));
            OnPropertyChanged(nameof(CanOpenLearnAndSample));
            OnPropertyChanged(nameof(LearnDocumentTitleText));
            OnPropertyChanged(nameof(LearnDocumentDescriptionText));
            openLearnDocumentCommand.RaiseCanExecuteChanged();
            openLearnAndSelectCommand.RaiseCanExecuteChanged();
        }

        #endregion

        #region Commands

        public void OpenLearnDocumentForSelection()
        {
            if (!HasLearnDocument)
            {
                return;
            }

            OpenLearnDocument();
        }

        private void OpenLearnAndSelect()
        {
            if (!CanOpenLearnAndSample)
            {
                return;
            }

            OpenLearnDocumentForSelection();
            SelectionAccepted?.Invoke(this, EventArgs.Empty);
        }

        private void RaiseImageSelection()
        {
            OnPropertyChanged(nameof(SelectOne)); OnPropertyChanged(nameof(SelectSet)); OnPropertyChanged(nameof(SelectUnlabeled));
            OnPropertyChanged(nameof(SelectedImageSamples)); OnPropertyChanged(nameof(UseCatalogLabels)); OnPropertyChanged(nameof(ImageRoleSummary));
        }

        private void AcceptSelection()
        {
            if (!CanSelect)
            {
                return;
            }

            SelectionAccepted?.Invoke(this, EventArgs.Empty);
        }

        private void OpenLearnDocument()
        {
            OpenVisionWorkspaceLearnDocumentService.OpenDocument(SelectedSample, SelectedLearnPathOption);
        }

        private bool CanSelectCounterpartSample()
        {
            return ResolveVisibleCounterpartSample() != null;
        }

        private void SelectCounterpartSample()
        {
            VisionPipelineSampleCatalogItem counterpart = ResolveVisibleCounterpartSample();
            if (counterpart == null)
            {
                return;
            }

            SelectedSample = counterpart;
            samplesView.MoveCurrentTo(counterpart);
        }

        #endregion

        #region Pair Selection and Filtering

        private OpenVisionWorkspaceSampleLearnPathOption ResolveLearnPathOption(string preferredLearnPathId)
        {
            if (!string.IsNullOrWhiteSpace(preferredLearnPathId))
            {
                OpenVisionWorkspaceSampleLearnPathOption match = learnPathOptions
                    .FirstOrDefault(option => string.Equals(option.Id, preferredLearnPathId, StringComparison.OrdinalIgnoreCase));
                if (match != null)
                {
                    return match;
                }
            }

            return learnPathOptions.FirstOrDefault();
        }

        private OpenVisionWorkspaceSampleCatalogSourceOption ResolveInitialCatalogSourceOption(string preferredLearnPathId)
        {
            if (!string.IsNullOrWhiteSpace(preferredLearnPathId)
                && !string.Equals(preferredLearnPathId, "all", StringComparison.OrdinalIgnoreCase))
            {
                OpenVisionWorkspaceSampleCatalogSourceOption matchingSource = catalogSourceOptions
                    .FirstOrDefault(option => samples.Any(sample =>
                        option.Matches(sample)
                        && OpenVisionWorkspaceSampleLearnPathClassifier.Matches(preferredLearnPathId, sample)));
                if (matchingSource != null)
                {
                    return matchingSource;
                }
            }

            return catalogSourceOptions
                .FirstOrDefault(option => option.SourceKind == VisionPipelineSampleCatalogSourceKind.Public)
                ?? catalogSourceOptions.FirstOrDefault();
        }

        private OpenVisionWorkspaceSampleFocusOption ResolveSampleFocusOption(string preferredFocusId)
        {
            if (!string.IsNullOrWhiteSpace(preferredFocusId))
            {
                OpenVisionWorkspaceSampleFocusOption match = sampleFocusOptions
                    .FirstOrDefault(option => string.Equals(option.Id, preferredFocusId, StringComparison.OrdinalIgnoreCase));
                if (match != null)
                {
                    return match;
                }
            }

            return sampleFocusOptions.FirstOrDefault();
        }

        private List<VisionPipelineSampleCatalogItem> GetSourceFilteredSamples()
        {
            if (SelectedCatalogSourceOption == null)
            {
                return samples.ToList();
            }

            return samples
                .Where(item => SelectedCatalogSourceOption.Matches(item))
                .ToList();
        }

        private List<VisionPipelineSampleCatalogItem> GetFocusFilteredSamples()
        {
            IEnumerable<VisionPipelineSampleCatalogItem> sourceSamples = GetSourceFilteredSamples();
            if (SelectedSampleFocusOption == null)
            {
                return sourceSamples.ToList();
            }

            return sourceSamples
                .Where(item => SelectedSampleFocusOption.Matches(item))
                .ToList();
        }

        // CanOpen은 읽을 때마다 이미지와 Pipeline 파일의 존재를 확인합니다. 묶음 결과는 선택한 샘플에만
        // 달려 있는데 바인딩 속성 10여 개와 CanExecute가 각각 이 메서드를 호출하므로, 선택이 바뀔 때까지
        // 결과를 보관해 창을 열 때와 조작할 때마다 파일 조회가 반복되지 않게 합니다.
        // 반환한 목록은 호출부에서 읽기만 합니다.
        private VisionPipelineSampleCatalogItem pairSamplesSelection;
        private List<VisionPipelineSampleCatalogItem> pairSamplesForSelection;

        private List<VisionPipelineSampleCatalogItem> ResolvePairSamples()
        {
            if (SelectedSample == null || string.IsNullOrWhiteSpace(SelectedSample.PairGroup))
            {
                return new List<VisionPipelineSampleCatalogItem>();
            }

            if (pairSamplesForSelection != null && ReferenceEquals(pairSamplesSelection, SelectedSample))
            {
                return pairSamplesForSelection;
            }

            string pairGroup = SelectedSample.PairGroup.Trim();
            List<VisionPipelineSampleCatalogItem> resolved = samples
                .Where(item => item != null
                    && item.CanOpen
                    && string.Equals(item.PairGroup?.Trim(), pairGroup, StringComparison.OrdinalIgnoreCase))
                .OrderBy(item => IsOkReference(item) ? 0 : 1)
                .ThenBy(item => item.SampleName, StringComparer.OrdinalIgnoreCase)
                .ToList();
            pairSamplesSelection = SelectedSample;
            pairSamplesForSelection = resolved;
            return resolved;
        }

        private List<VisionPipelineSampleCatalogItem> ResolveCounterpartSamples()
        {
            if (SelectedSample == null)
            {
                return new List<VisionPipelineSampleCatalogItem>();
            }

            bool selectedIsOk = IsOkReference(SelectedSample);
            bool selectedIsNg = IsNgReference(SelectedSample);
            return ResolvePairSamples()
                .Where(item => !ReferenceEquals(item, SelectedSample))
                .Where(item =>
                    selectedIsOk
                        ? IsNgReference(item)
                        : selectedIsNg
                            ? IsOkReference(item)
                            : true)
                .ToList();
        }

        private VisionPipelineSampleCatalogItem ResolveVisibleCounterpartSample()
        {
            return ResolveCounterpartSamples()
                .FirstOrDefault(MatchesSampleFilter);
        }

        private string ResolveQuickDecisionMetricText()
        {
            if (SelectedSample == null)
            {
                return OpenVisionLanguageService.T("Workspace.SamplePicker.Metrics");
            }

            HashSet<string> selectedNames = new HashSet<string>(
                SelectedSample.ExpectedMetrics
                    .Where(metric => metric != null && !string.IsNullOrWhiteSpace(metric.Name))
                    .Select(metric => metric.Name.Trim()),
                StringComparer.OrdinalIgnoreCase);
            if (selectedNames.Count == 0)
            {
                return OpenVisionLanguageService.T("Workspace.SamplePicker.Metrics");
            }

            HashSet<string> counterpartNames = new HashSet<string>(
                ResolveCounterpartSamples()
                    .SelectMany(item => item.ExpectedMetrics)
                    .Where(metric => metric != null && !string.IsNullOrWhiteSpace(metric.Name))
                    .Select(metric => metric.Name.Trim()),
                StringComparer.OrdinalIgnoreCase);

            List<string> commonNames = selectedNames
                .Where(counterpartNames.Contains)
                .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
                .Take(2)
                .ToList();
            if (commonNames.Count == 0)
            {
                commonNames = selectedNames
                    .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
                    .Take(2)
                    .ToList();
            }

            return commonNames.Count == 0
                ? OpenVisionLanguageService.T("Workspace.SamplePicker.Metrics")
                : string.Join(", ", commonNames);
        }

        #endregion

        #region Presentation Helpers

        private OpenVisionWorkspaceSamplePairDecisionGuide PairDecisionGuide =>
            OpenVisionWorkspaceSamplePairDecisionGuidePresenter.Create(SelectedSample, ResolvePairSamples());

        private static bool IsOkReference(VisionPipelineSampleCatalogItem item)
        {
            return item != null
                && !item.ExpectsFailure
                && string.Equals(item.PairRole?.Trim(), "Good", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsNgReference(VisionPipelineSampleCatalogItem item)
        {
            return item != null
                && (item.ExpectsFailure
                    || string.Equals(item.PairRole?.Trim(), "Bad", StringComparison.OrdinalIgnoreCase));
        }

        private static bool IsExploreSample(VisionPipelineSampleCatalogItem item)
        {
            return string.Equals(item?.ValidationMode?.Trim(), "Explore", StringComparison.OrdinalIgnoreCase);
        }

        private static bool ContainsAny(string text, string secondText, params string[] tokens)
        {
            string first = text ?? string.Empty;
            string second = secondText ?? string.Empty;
            return tokens.Any(token =>
                first.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0
                || second.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0);
        }

        private string FormatMetricExplanation(VisionPipelineSampleExpectedMetric metric)
        {
            if (metric == null || string.IsNullOrWhiteSpace(metric.Name))
            {
                return string.Empty;
            }

            string range = FormatMetricRange(metric);
            string name = metric.Name.Trim();
            if (string.Equals(name, "ScoreMax", StringComparison.OrdinalIgnoreCase))
            {
                return string.Format(CultureInfo.CurrentCulture, OpenVisionLanguageService.T("Workspace.SamplePicker.ExplainScoreFormat"), range);
            }

            if (string.Equals(name, "ResultCount", StringComparison.OrdinalIgnoreCase))
            {
                return string.Format(CultureInfo.CurrentCulture, OpenVisionLanguageService.T("Workspace.SamplePicker.ExplainCountFormat"), range);
            }

            if (name.IndexOf("Angle", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return string.Format(CultureInfo.CurrentCulture, OpenVisionLanguageService.T("Workspace.SamplePicker.ExplainAngleFormat"), range);
            }

            if (name.IndexOf("Width", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("Area", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return string.Format(CultureInfo.CurrentCulture, OpenVisionLanguageService.T("Workspace.SamplePicker.ExplainSizeFormat"), range);
            }

            if (name.IndexOf("Edge", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return string.Format(CultureInfo.CurrentCulture, OpenVisionLanguageService.T("Workspace.SamplePicker.ExplainEdgeFormat"), range);
            }

            if (name.IndexOf("Mean", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return string.Format(CultureInfo.CurrentCulture, OpenVisionLanguageService.T("Workspace.SamplePicker.ExplainMeanFormat"), range);
            }

            return string.Format(CultureInfo.CurrentCulture, OpenVisionLanguageService.T("Workspace.SamplePicker.ExplainOtherFormat"), name, range);
        }

        private static string FormatMetricRange(VisionPipelineSampleExpectedMetric metric)
        {
            string minimum = metric.Minimum?.Trim() ?? string.Empty;
            string maximum = metric.Maximum?.Trim() ?? string.Empty;
            if (!string.IsNullOrWhiteSpace(minimum) && !string.IsNullOrWhiteSpace(maximum))
            {
                return minimum == maximum ? minimum : minimum + "~" + maximum;
            }

            if (!string.IsNullOrWhiteSpace(minimum))
            {
                return ">= " + minimum;
            }

            if (!string.IsNullOrWhiteSpace(maximum))
            {
                return "<= " + maximum;
            }

            return "-";
        }

        private string FormatPairReference(VisionPipelineSampleCatalogItem item)
        {
            string role = IsNgReference(item)
                ? OpenVisionLanguageService.T("Workbench.Status.Ng")
                : IsOkReference(item)
                    ? OpenVisionLanguageService.T("Workbench.Status.Ok")
                    : OpenVisionLanguageService.T("Workspace.SamplePair.Reference");
            return role + ": " + item.SampleName;
        }

        private bool MatchesSampleFilter(object value)
        {
            if (value is not VisionPipelineSampleCatalogItem sample)
            {
                return false;
            }

            if (SelectedCatalogSourceOption != null && !SelectedCatalogSourceOption.Matches(sample))
            {
                return false;
            }

            if (SelectedSampleFocusOption != null && !SelectedSampleFocusOption.Matches(sample))
            {
                return false;
            }

            if (SelectedLearnPathOption != null && !SelectedLearnPathOption.Matches(sample))
            {
                return false;
            }

            string query = searchText?.Trim();
            if (string.IsNullOrWhiteSpace(query))
            {
                return true;
            }

            string[] tokens = query.Split(new[] { ' ', '\t', ',', ';' }, StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length == 0)
            {
                return true;
            }

            string searchable = string.Join(
                " ",
                sample.SampleName,
                sample.Category,
                sample.Goal,
                sample.ToolFlowText,
                sample.ExpectedText,
                sample.PairText,
                sample.CatalogSourceDisplayName,
                sample.CheckGuideText,
                sample.FixGuideText);

            return tokens.All(token => searchable.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0);
        }

        #endregion

        #region Image Preview

        private static ImageSource LoadImageSource(string path)
        {
            if (OpenVisionWorkspaceImageAdmission.GetPixelLimitError(path) != null) { return null; }
            return OpenVisionBitmapImagePreviewFactory.TryCreateFromPath(path, decodePixelWidth: 420);
        }

        #endregion

        #region Localization Helpers



        #endregion
    }
}
