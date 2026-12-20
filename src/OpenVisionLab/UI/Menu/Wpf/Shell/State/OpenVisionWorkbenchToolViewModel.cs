using MahApps.Metro.IconPacks;
using OpenVisionLab.Core;
using OpenVisionLab.Mvvm;
using OpenVisionLab.Vision2D.Pipeline;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Windows.Input;

namespace OpenVisionLab
{
    public sealed class OpenVisionWorkbenchToolViewModel : ObservableObject, IDisposable, IDataErrorInfo
    {
        private readonly OpenVisionWorkbenchPipelineViewModel pipeline;
        private readonly Dictionary<string, TestDraft> tests = new Dictionary<string, TestDraft>(StringComparer.Ordinal);
        private readonly Dictionary<string, string> acceptanceInputs = new Dictionary<string, string>(StringComparer.Ordinal);
        private IReadOnlyList<KeyValuePair<string, string>> acceptanceMetrics = Array.Empty<KeyValuePair<string, string>>();
        private string acceptanceMetricsKey = string.Empty;
        internal Func<string, (double X, double Y)?> SelectedDetection { get; set; }
        internal Func<VisionPipelineStep, string> PreviewAcceptance { get; set; }
        private EditorBinding editor;
        private TestDraft test;
        private int? requestedDropIndex;
        private bool rewireDropTarget;
        private int? dropIndex;
        private long dropRevision;
        private VisionPipelineStep baseline;
        private string contextKey = string.Empty;
        private string statusText = string.Empty;
        private string parameterEditError = string.Empty;
        private string appliedPresetNameKey = string.Empty;
        private string nImageActionKey = string.Empty;
        private string nImageActionKind = string.Empty;
        private string nImageActionArgument = string.Empty;
        private string routeActionKey = string.Empty;
        private string routeActionName = string.Empty;
        private string editActionKey = string.Empty;
        private string blockedReasonKey = string.Empty;
        private string blockedReasonArgument = string.Empty;
        private bool reopeningStep;
        private string newTestActionKey = string.Empty;
        private string newTestToolNameKey = string.Empty;
        private string executionActionKey = string.Empty;
        private string executionActionKind = string.Empty;
        private string executionActionName = string.Empty;
        private string executionActionNameKey = string.Empty;
        private string executionActionResultKind = string.Empty;
        private bool templateFailed;
        private int stepIndex = -1;
        private long generation;
        private bool changing;
        private bool disposed;
        private Func<bool> getAutoRunPreference = () => true;
        private Action<bool> saveAutoRunPreference;
        private byte[] observedStep = Array.Empty<byte>();

        internal OpenVisionWorkbenchToolViewModel(OpenVisionWorkbenchPipelineViewModel pipeline)
        {
            this.pipeline = pipeline ?? throw new ArgumentNullException(nameof(pipeline));
            Detail = new WorkbenchViewerDetail(this);
            RepeatMatches = new OpenVisionWorkbenchMatchRepeatEditor(this);
            ParameterLinks = new WorkbenchParameterLinkViewModel(draft => CanEditParameters && IsStepEditing && pipeline.ReplaceStep(stepIndex, draft, out _));
            pipeline.CanCommitToolEdits = () => !IsStepEditing || (!HasAcceptanceError && ToolParameterError.Length == 0);
            pipeline.CommitToolEdits = CommitPendingEdits;
            pipeline.CanStopToolRun = () => !disposed && editor?.CanCancelRun?.Invoke() == true;
            pipeline.StopToolRun = () => { if (!disposed) { editor?.CancelRun?.Invoke(); } };
            pipeline.PropertyChanged += OnPipelineChanged;
            pipeline.StepSelected += OnStepSelected;
            pipeline.NewTestRequested += OnNewTestRequested;
            pipeline.OpenOutputDraft = OpenOutputDraft;
            OpenVisionLanguageService.LanguageChanged += OnLanguageChanged;
            RestoreDefaultsCommand = new RelayCommand(RestoreDefaults, () => IsNewTest && CanEditParameters && editor.CreateDefaults != null);
            NewTestCommand = new RelayCommand(NewTestFromCurrent, () => IsStepEditing && CanEditParameters && editor.CaptureParameters != null && OpenTestRequested != null);
            RenameCommand = new RelayCommand(() => ExecuteStepCommand(pipeline.RenameCommand), () => IsStepEditing && CanEditParameters && pipeline.RenameCommand.CanExecute(null));
            DuplicateCommand = new RelayCommand(() => ExecuteStepCommand(pipeline.DuplicateCommand), () => IsStepEditing && CanEditParameters && pipeline.DuplicateCommand.CanExecute(null));
            DeleteCommand = new RelayCommand(() => ExecuteStepCommand(pipeline.DeleteCommand), () => IsStepEditing && CanEditParameters && pipeline.DeleteCommand.CanExecute(null));
            ParameterGuideCommand = new RelayCommand(() => editor?.ShowParameterGuide?.Invoke(), () => IsOpen && !disposed && editor.ShowParameterGuide != null);
            LearnCommand = new RelayCommand(() => OpenLearnRequested?.Invoke(ToolName),
                () => IsOpen && !disposed && OpenLearnRequested != null
                    && OpenVisionLearnTopicCatalog.TryResolveForToolType(ToolName, out _));
            RevertCommand = new RelayCommand(() => RevertCurrent(generation), () => IsStepEditing && CanEditParameters && pipeline.CanRevertSavedStep(stepIndex));
            RunCommand = new RelayCommand(() => { if (RunCommand.CanExecute(null)) { editor.Run.Invoke(); } },
                () => CanUseToolActions && !RequiresConditionRun && !RepeatMatches.Enabled && !pipeline.HasPersistenceFailure && editor.Run != null);
            RunSelectedStepCommand = new RelayCommand<object>(RunSelectedStep, parameter => parameter is int index && CanChangeSelection && !pipeline.HasPersistenceFailure && OpenStepRequested != null && pipeline.SelectStepCommand.CanExecute(index)
                && (!IsStepEditing || stepIndex != index || RunCommand.CanExecute(null)));
            RunToCommand = new RelayCommand(() => ExecuteStepCommand(pipeline.RunToSelectedCommand), () => IsStepEditing && CanUseToolActions && pipeline.RunToSelectedCommand.CanExecute(null));
            AddAfterCommand = new RelayCommand(() => AddCurrent(generation), () => CanAddToPipeline);
            AddBeforeCommand = new RelayCommand(() => AddCurrent(generation, 1), () => CanAddToPipeline && pipeline.SelectedStepIndex >= 0);
            AddEndCommand = new RelayCommand(() => AddCurrent(generation, 2), () => CanAddToPipeline);
            PreviewAcceptanceCommand = new RelayCommand(CompareAcceptance, () => CanEditParameters && !HasAcceptanceError && IsStepEditing);
            CancelAcceptanceEditCommand = new RelayCommand<string>(name => { acceptanceInputs.Remove(name); EditAcceptance(_ => { }); }, _ => HasAcceptance && CanEditParameters);
            DrawTemplateCommand = new RelayCommand(() => ChangeTemplate(false), () => HasTemplateCard && CanEditParameters);
            TemplateFileCommand = new RelayCommand(() => ChangeTemplate(true), () => HasTemplateCard && CanEditParameters);
        }

        public WorkbenchParameterLinkViewModel ParameterLinks { get; }
        public bool IsOpen => editor != null;
        public bool IsStepEditing => IsOpen && stepIndex >= 0;
        public bool IsNewTest => IsOpen && stepIndex < 0;
        internal bool RequiresAddBeforeRun => IsNewTest && editor.ApplyDraftRoute != null;
        public bool IsMainDraftVisible => IsNewTest && editor.SupportsPipeline;
        public bool CanRewireDropTarget => IsMainDraftVisible && dropIndex is int index
            && dropRevision == pipeline.RecipeRevision && (RewireDropTarget || pipeline.CanRewireDrop(index, test?.Step));
        public bool RewireDropTarget
        {
            get => rewireDropTarget;
            set
            {
                if (SetProperty(ref rewireDropTarget, value)) OnPropertyChanged(nameof(CanRewireDropTarget));
            }
        }
        public string DropRewireLabel => dropIndex is int index && pipeline.GetStep(index) is { } next
            ? string.Format(CultureInfo.CurrentCulture, this["Workbench.Edit.DropRewire"], index + 1, next.Name)
            : string.Empty;
        public string MainDraftRouteText => IsMainDraftVisible
            ? (dropIndex.HasValue ? AddAfterText + " · " : string.Empty)
                + (string.Equals(InputLayer, VisionRecipeRunner.DefaultInputLayer, StringComparison.OrdinalIgnoreCase) ? this["Workbench.Pane.Original"] : InputLayer)
                + " → " + OutputLayer
            : string.Empty;
        public string ToolName => editor?.ToolName ?? string.Empty;
        internal string DisplayName => IsOpen ? editor.DisplayName() : string.Empty;
        public string Title => IsStepEditing ? (stepIndex + 1).ToString("00", CultureInfo.InvariantCulture) + " · " + (pipeline.Rows.ElementAtOrDefault(stepIndex)?.Name ?? string.Empty)
            : IsOpen ? string.Format(CultureInfo.CurrentCulture, this["Workbench.Tool.NewFormat"], editor.DisplayName()) : string.Empty;
        public string Subtitle
        {
            get
            {
                if (!IsOpen) { return string.Empty; }
                string displayName = editor.DisplayName();
                bool same = string.Equals(displayName, editor.EnglishName, StringComparison.Ordinal);
                if (!IsStepEditing) return same ? string.Empty : editor.EnglishName;
                return same ? displayName : displayName + " · " + editor.EnglishName;
            }
        }
        public PackIconMaterialKind Icon => editor?.Icon ?? PackIconMaterialKind.Tools;
        public bool IsChanged => IsStepEditing && pipeline.Rows.ElementAtOrDefault(stepIndex)?.IsDirty == true;
        public string BadgeKind => IsStepEditing ? IsChanged ? "Changed" : "Saved" : "Testing";
        public PackIconMaterialKind BadgeIcon => IsStepEditing ? IsChanged ? PackIconMaterialKind.Circle : PackIconMaterialKind.CheckCircleOutline : PackIconMaterialKind.TestTube;
        public string RunText => this[IsStepEditing ? "Workbench.Tool.RunStep" : "Workbench.Tool.RunTool"];
        public WorkbenchViewerDetail Detail { get; }
        public OpenVisionWorkbenchMatchRepeatEditor RepeatMatches { get; }
        private bool RequiresConditionRun => IsStepEditing && pipeline.NeedsConditionRun(stepIndex);
        public bool ShowNativePreview => !RepeatMatches.Enabled && !RequiresConditionRun;
        public bool CanUseToolActions => CanEditParameters && !HasAcceptanceError && !editor.IsRunning();
        public bool CanAddToPipeline => IsNewTest && CanUseToolActions && editor.SupportsPipeline && test?.Added != true;
        public string AddAfterText => dropIndex is int index
            ? string.Format(CultureInfo.CurrentCulture, this["Workbench.Edit.AddAt"], index + 1)
            : this[pipeline.SelectedStepIndex >= 0 ? "Workbench.Tool.AddAfter" : "Workbench.Tool.AddEnd"];
        // 선택한 단계가 없으면 첫 항목이 이미 "맨 끝에 추가"로 표시됩니다. 같은 문구가 두 번 보이지 않도록
        // 그때는 별도 "맨 끝에 추가" 항목을 숨깁니다. 항목과 Command 바인딩은 그대로 둡니다.
        public System.Windows.Visibility AddEndVisibility => pipeline.SelectedStepIndex >= 0 ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
        public string AddTooltip => this[editor?.SupportsPipeline == true ? "Workbench.Tool.AddTooltip" : "Workbench.Tool.NotAddableTooltip"];
        public string BadgeText => this[IsStepEditing ? IsChanged
            ? "Workbench.Tool.BadgeChanged" : "Workbench.Tool.BadgeSaved" : "Workbench.Tool.BadgeTesting"];
        public string StatusText => statusText;
        public string ToolParameterError => parameterEditError.Length > 0 ? parameterEditError
            : RepeatMatches.Problem.Length > 0 ? RepeatMatches.Problem : editor?.GetParameterProblem?.Invoke() ?? string.Empty;
        public bool HasStatus => !string.IsNullOrWhiteSpace(statusText);
        internal int NImageIndex { get; private set; }
        internal int NImagePlanned { get; private set; }
        internal int NImagePrefix { get; private set; }
        internal Func<IReadOnlyList<string>> NImagePaths { get; set; }
        public string NImageActionKey => nImageActionKey;
        public string NImageActionKind => nImageActionKind;
        public string NImageActionArgument => nImageActionArgument;
        public string NImageToolTip
        {
            get
            {
                int count = NImagePaths?.Invoke().Count ?? 0;
                string text = string.Format(CultureInfo.CurrentCulture, this["Workbench.Tool.NImageCountFormat"], count);
                try
                {
                    var snapshot = CaptureNImagePipeline(CurrentStep);
                    if (snapshot.Steps.Count > 1) { text += string.Format(CultureInfo.CurrentCulture, this["Workbench.Tool.NImagePrefixFormat"], string.Join(" → ", snapshot.Steps.Take(snapshot.Steps.Count - 1).Select(step => step.Name))); }
                }
                catch (InvalidOperationException) { text += " · " + this["Workbench.Tool.Unavailable"]; }
                catch (ArgumentNullException) { }
                return text;
            }
        }
        internal IReadOnlyList<string> NImageExternalInputLayers(VisionPipeline frozen) => pipeline.NImageExternalInputLayers(frozen);
        internal string NImageContextKey => pipeline.ContextKey;
        internal VisionPipeline CaptureNImagePipeline(VisionPipelineStep step) => pipeline.CaptureNImagePipeline(step, IsStepEditing ? stepIndex : DraftPosition);
        internal void SetNImageRunning(long token, bool value, Action stop)
        {
            if (!value || IsActive(token)) { pipeline.SetNImageRunning(value, stop); }
        }
        internal void RequestNImageStop(long token)
        {
            if (IsActive(token) && pipeline.StopCommand.CanExecute(null)) { pipeline.StopCommand.Execute(null); }
        }
        internal void NotifyNImageAction(long token, string key, string kind, string argument, int index = 0, int planned = 0, int prefix = 0)
        {
            if (!IsActive(token)) { return; }
            NImageIndex = index; NImagePlanned = planned; NImagePrefix = prefix;
            nImageActionKey = key;
            nImageActionKind = kind;
            nImageActionArgument = argument;
            OnPropertyChanged(nameof(NImageActionKey));
        }
        public string RouteActionKey => routeActionKey;
        public string RouteActionName => routeActionName;
        public string EditActionKey => editActionKey;
        // 단계 추가나 출력 이름 변경이 거부된 이유입니다. StatusText는 작업대 화면 어디에도 표시되지 않으므로,
        // 하단 상태 표시줄이 읽을 수 있게 키와 인자를 따로 알립니다.
        public string BlockedReasonKey => blockedReasonKey;
        public string BlockedReasonArgument => blockedReasonArgument;
        private void NotifyBlocked(string key, string argument = "")
        {
            blockedReasonKey = key;
            blockedReasonArgument = argument ?? string.Empty;
            OnPropertyChanged(nameof(BlockedReasonKey));
        }
        // pipeline.ValidateOutput이 돌려준 거부 사유(이미 현재 언어 문구)를 그대로 알립니다.
        private void NotifyOutputRejected(string reason) => NotifyBlocked("Workbench.Notice.PlainFormat", reason);
        public string NewTestActionKey => newTestActionKey;
        public string NewTestToolNameKey => newTestToolNameKey;
        public string ExecutionActionKey => executionActionKey;
        public string ExecutionActionKind => executionActionKind;
        public string ExecutionActionName => executionActionName;
        public string ExecutionActionNameKey => executionActionNameKey;
        public string ExecutionActionResultKind => executionActionResultKind;
        public string AppliedPresetNameKey => appliedPresetNameKey;
        public bool HasPresetApplied => IsOpen && !string.IsNullOrEmpty(appliedPresetNameKey);
        public string PresetAppliedText => HasPresetApplied ? string.Format(CultureInfo.CurrentCulture, this["Workbench.Tool.PresetAppliedFormat"], this[appliedPresetNameKey]) : string.Empty;
        public bool HasTemplateCard => IsOpen && editor.GetTemplateStatus != null;
        public bool HasTemplateError => HasTemplateCard && templateFailed;
        public string TemplateErrorText => this["Workbench.Status.Error"];
        public bool HasTemplate => editor?.GetTemplateStatus?.Invoke()?.IsReady == true;
        public System.Windows.Media.ImageSource TemplateThumbnail => editor?.GetTemplateThumbnail?.Invoke();
        public string TemplatePath => editor?.GetTemplateStatus?.Invoke()?.Path ?? string.Empty;
        internal int TeachingStepIndex => IsStepEditing ? stepIndex : -1;
        public string TeachingSummary => WorkbenchTeachingPresenter.Describe(CurrentStep,
            IsResultPrevious || pipeline.IsRunning || editor?.IsRunning() == true ? null : CurrentResult,
            editor?.GetTemplateStatus?.Invoke());
        public string TemplateInfo
        {
            get
            {
                OpenVisionLab.Contracts.VisionToolTemplateStatus status = editor?.GetTemplateStatus?.Invoke();
                return status?.IsReady == true ? status.Width.ToString(CultureInfo.InvariantCulture) + "×"
                    + status.Height.ToString(CultureInfo.InvariantCulture) + " px · " + System.IO.Path.GetFileName(status.Path)
                    : this["Workbench.Tool.TemplateMissing"];
            }
        }
        public string DrawTemplateText => this[HasTemplate ? "Workbench.Tool.TemplateRedraw" : "Workbench.Tool.TemplateDraw"];
        internal VisionPipelineStepResultSummary CurrentResult => IsStepEditing ? pipeline.GetResult(stepIndex) : test?.Result;
        public bool HasResult => CurrentResult != null;
        public bool IsResultPrevious => HasResult && (IsStepEditing ? pipeline.IsResultPrevious(stepIndex) : test.ResultPrevious || test.InputRevision != pipeline.InputRevision);
        public string ResultKind => editor?.IsRunning() == true ? "Running" : IsResultPrevious ? "Previous"
            : OpenVisionPipelineReviewResultPresenter.WorkbenchResultKind(CurrentStep, CurrentResult);
        public bool SupportsAutoRun => IsOpen && !RequiresConditionRun && ToolName.ToLowerInvariant() is "threshold" or "filter" or "morphology" or "arithmetic"
            or "edgedetection" or "rotatescale" or "hsv" or "histogram" or "mean" or "matching";
        public bool HasAutoRunOption => SupportsAutoRun && (!IsStepEditing || editor.LivePreviewAvailable == null)
            && (ToolName != "Matching" || editor.AutoPreviewOptedIn?.Invoke() == true);
        public bool HasLivePreview => editor?.LivePreviewAvailable?.Invoke() == true;
        public bool CanToggleLivePreview => HasLivePreview && (IsLivePreviewEnabled || CanUseToolActions);
        public bool IsLivePreviewEnabled
        {
            get => editor?.GetLivePreview?.Invoke() == true;
            set => editor?.SetLivePreview?.Invoke(value);
        }

        internal void NotifyLivePreviewChanged()
        {
            OnPropertyChanged(nameof(HasLivePreview));
            OnPropertyChanged(nameof(CanToggleLivePreview));
            OnPropertyChanged(nameof(IsLivePreviewEnabled));
        }
        public bool CanToggleAutoRun => SupportsAutoRun && CanEditParameters;
        public bool IsAutoRunEnabled
        {
            get => !RequiresConditionRun && getAutoRunPreference();
            set { if (CanToggleAutoRun && value != getAutoRunPreference()) { saveAutoRunPreference?.Invoke(value); NotifyAutoRunPreferenceChanged(); } }
        }
        public string ResultStatusText => this[ResultKind == "NotRun" && !HasResult ? "PipelineReview.Execution.NotRun" : "Workbench.Status." + ResultKind];
        public string ResultElapsedText => CurrentResult?.Executed == true && !CurrentResult.Skipped
            ? OpenVisionPipelineReviewResultPresenter.FormatWorkbenchElapsed(CurrentResult.ElapsedMilliseconds) : string.Empty;
        public string ResultHint => IsStepEditing && VisionPipelineParameterLinks.Configured(CurrentStep) && !HasResult
            ? this["Workbench.ParameterLink.RunToStep"] : RequiresConditionRun && !HasResult ? VisionPipelineRegionMask.Configured(CurrentStep)
                ? this["Workbench.Region.RunToStep"] : VisionPipelineStepLinks.Text("RunToCondition") : IsResultPrevious ? this["Workbench.Result.Previous"] : RequiresAddBeforeRun ? this["Workbench.Pane.AddBeforeRun"] : !HasResult ? this[IsStepEditing ? "Workbench.Result.NotRunStep" : "Workbench.Result.NotRunTool"]
            : OpenVisionPipelineReviewResultPresenter.FormatWorkbenchNextAction(CurrentResult);
        public bool HasResultHint => !string.IsNullOrEmpty(ResultHint);
        public string ResultSummaryText => OpenVisionPipelineReviewResultPresenter.FormatWorkbenchSummary(CurrentResult);
        public IReadOnlyList<KeyValuePair<string, string>> ResultMetrics => !HasResult ? Array.Empty<KeyValuePair<string, string>>()
            : OpenVisionPipelineReviewResultPresenter.OrderResultMetrics(CurrentStep, CurrentResult.Metrics)
                .Concat(CurrentResult.Metrics.Where(metric => metric.Key == VisionPipelineKnownMetrics.ResultImageWidth))
                .OrderBy(metric => OpenVisionLanguageService.T("Workbench.Metric." + metric.Key) == "Workbench.Metric." + metric.Key ? 1 : 0).Take(6)
                .Select(metric => new KeyValuePair<string, string>(OpenVisionPipelineReviewResultPresenter.WorkbenchMetricName(metric.Key),
                    OpenVisionPipelineReviewResultPresenter.WorkbenchMetricValue(metric.Key, metric.Value))).ToArray();
        public string ResultReason => CurrentResult != null && (!CurrentResult.Success || CurrentResult.IsAcceptanceNg)
            ? OpenVisionPipelineReviewResultPresenter.FormatWorkbenchFailure(CurrentStep, CurrentResult) : string.Empty;
        public bool HasResultReason => !string.IsNullOrEmpty(ResultReason);
        public bool HasAcceptance => AcceptanceMetrics.Count > 0;
        public bool CanEditAcceptance => HasAcceptance && UseAcceptance && CanEditParameters;
        public bool CanToggleAcceptance => HasAcceptance && CanEditParameters;
        public bool CanEditAcceptanceMinimum => CanEditAcceptance && UseAcceptanceMinimum;
        public bool CanEditAcceptanceMaximum => CanEditAcceptance && UseAcceptanceMaximum;
        public string AcceptancePreview { get; private set; } = string.Empty;
        public string RequiredCount
        {
            get => CurrentStep?.Parameters.GetValueOrDefault(VisionPipelineAcceptanceComparison.Minimum) ?? string.Empty;
            set => SetRequirement(VisionPipelineAcceptanceComparison.Minimum, value);
        }
        public string RequiredLocations
        {
            get => CurrentStep?.Parameters.GetValueOrDefault(VisionPipelineAcceptanceComparison.Locations) ?? string.Empty;
            set => SetRequirement(VisionPipelineAcceptanceComparison.Locations, value);
        }
        public bool HasCustomAcceptance => UseAcceptance && (AcceptanceTimeLimitText != "0" ||
            !string.IsNullOrWhiteSpace(RequiredCount) || !string.IsNullOrWhiteSpace(RequiredLocations));
        public bool HasAcceptanceError => !string.IsNullOrEmpty(AcceptanceError);
        public string AcceptanceError => !UseAcceptance ? string.Empty : new[]
            { nameof(AcceptanceMinimumText), nameof(AcceptanceMaximumText), nameof(AcceptanceTimeLimitText) }
            .Select(AcceptanceInputError).FirstOrDefault(error => !string.IsNullOrEmpty(error))
            ?? VisionPipelineAcceptanceComparison.GetSettingsError(CurrentStep) ?? string.Empty;
        string IDataErrorInfo.Error => AcceptanceError;
        string IDataErrorInfo.this[string name] => AcceptanceInputError(name);
        public IReadOnlyList<KeyValuePair<string, string>> AcceptanceMetrics
        {
            get
            {
                bool repeat = RepeatMatches.Enabled;
                VisionPipelineStep current = CurrentStep;
                IReadOnlyList<string> repeatMetrics = repeat ? VisionPipelineMatchRepeat.GetAggregateMetricKeys(current) : null;
                string key = ToolName + "|" + current?.ToolType + "|" + OpenVisionLanguageService.CurrentLanguage + "|"
                    + (repeatMetrics == null ? string.Empty : string.Join(",", repeatMetrics));
                if (key == acceptanceMetricsKey) { return acceptanceMetrics; }
                IReadOnlyList<string> names = repeatMetrics ?? (ToolName.ToLowerInvariant() switch
                {
                    "blob" or "contour" => new[] { "ResultCount", "AreaMax", "AreaMin", "AreaAvg", "BoundsWidthMax", "BoundsHeightMax" },
                    "matching" or "edgebasedmatching" or "featurematching" => new[] { "ScoreMax", "ResultCount" },
                    "mean" => new[] { "MeanValueAvg" },
                    "hsv" => new[] { "MaskPixelRatio", "MaskPixelCount" },
                    "line" => new[] { "EdgeCount", "LineLengthMax", "DistancePxAvg", "DistanceMmAvg", "DistanceMmRange", "IntersectionX", "IntersectionY" },
                    _ => Array.Empty<string>()
                });
                IReadOnlyList<string> produced = repeatMetrics
                    ?? VisionPipelineKnownMetrics.GetMetricNamesForTool(current?.ToolType ?? ToolName);
                acceptanceMetricsKey = key;
                acceptanceMetrics = names.Where(name => produced.Contains(name, StringComparer.OrdinalIgnoreCase)).Select(name =>
                {
                    string unit = OpenVisionPipelineReviewResultPresenter.WorkbenchMetricFormat(name).Unit;
                    string label = OpenVisionPipelineReviewResultPresenter.WorkbenchMetricName(name);
                    return new KeyValuePair<string, string>(name, string.IsNullOrEmpty(unit) || unit == "count" ? label : label + " (" + unit + ")");
                }).ToArray();
                return acceptanceMetrics;
            }
        }
        public bool UseAcceptance
        {
            get => CurrentStep?.UseAcceptance == true;
            set
            {
                if (!CanToggleAcceptance || value == UseAcceptance) { return; }
                EditAcceptance(step =>
                {
                    step.UseAcceptance = value;
                    if (value && string.IsNullOrEmpty(step.AcceptanceMetricName)) { step.AcceptanceMetricName = AcceptanceMetrics.First().Key; }
                });
            }
        }
        public string AcceptanceMetricName
        {
            get => string.IsNullOrEmpty(CurrentStep?.AcceptanceMetricName) ? AcceptanceMetrics.FirstOrDefault().Key : CurrentStep.AcceptanceMetricName;
            set
            {
                if (CanEditAcceptance && AcceptanceMetrics.Any(metric => metric.Key == value) && value != CurrentStep.AcceptanceMetricName)
                    EditAcceptance(step => step.AcceptanceMetricName = value);
            }
        }
        public KeyValuePair<string, string>? SelectedAcceptanceMetric
        {
            get
            {
                KeyValuePair<string, string> metric = AcceptanceMetrics.FirstOrDefault(item => item.Key == AcceptanceMetricName);
                return string.IsNullOrEmpty(metric.Key) ? null : metric;
            }
            set { if (value.HasValue) { AcceptanceMetricName = value.Value.Key; } }
        }
        public string AcceptanceUnit
        {
            get
            {
                string unit = OpenVisionPipelineReviewResultPresenter.WorkbenchMetricFormat(AcceptanceMetricName).Unit;
                return unit == "count" ? this["Workbench.Unit.Count"] : unit;
            }
        }
        public bool UseAcceptanceMinimum
        {
            get => CurrentStep?.UseAcceptanceMetricMinimum == true;
            set { if (CanEditAcceptance && value != UseAcceptanceMinimum) { EditAcceptance(step => step.UseAcceptanceMetricMinimum = value); } }
        }
        public bool UseAcceptanceMaximum
        {
            get => CurrentStep?.UseAcceptanceMetricMaximum == true;
            set { if (CanEditAcceptance && value != UseAcceptanceMaximum) { EditAcceptance(step => step.UseAcceptanceMetricMaximum = value); } }
        }
        public string AcceptanceMinimumText
        {
            get => AcceptanceInput(nameof(AcceptanceMinimumText), CurrentStep?.AcceptanceMetricMinimum ?? 0D);
            set => SetAcceptanceInput(nameof(AcceptanceMinimumText), value, CanEditAcceptanceMinimum);
        }
        public string AcceptanceMaximumText
        {
            get => AcceptanceInput(nameof(AcceptanceMaximumText), CurrentStep?.AcceptanceMetricMaximum ?? 0D);
            set => SetAcceptanceInput(nameof(AcceptanceMaximumText), value, CanEditAcceptanceMaximum);
        }
        public string AcceptanceTimeLimitText
        {
            get => AcceptanceInput(nameof(AcceptanceTimeLimitText), CurrentStep?.MaxElapsedMilliseconds ?? 0D);
            set => SetAcceptanceInput(nameof(AcceptanceTimeLimitText), value, CanEditAcceptance);
        }
        public string this[string key] => OpenVisionLanguageService.T(key);
        public ICommand RenameCommand { get; }
        public ICommand DuplicateCommand { get; }
        public ICommand DeleteCommand { get; }
        public ICommand RestoreDefaultsCommand { get; }
        public ICommand NewTestCommand { get; }
        public ICommand ParameterGuideCommand { get; }
        public ICommand LearnCommand { get; }
        public ICommand RevertCommand { get; }
        public ICommand RunCommand { get; }
        public ICommand RunSelectedStepCommand { get; }
        public ICommand RunToCommand { get; }
        public ICommand AddAfterCommand { get; }
        public ICommand AddBeforeCommand { get; }
        public ICommand AddEndCommand { get; }
        public ICommand PreviewAcceptanceCommand { get; }
        public ICommand CancelAcceptanceEditCommand { get; }
        public ICommand DrawTemplateCommand { get; }
        public ICommand TemplateFileCommand { get; }
        public string LearnText => IsOpen ? string.Format(CultureInfo.CurrentCulture, this["Workbench.Tool.LearnFormat"], editor.DisplayName()) : string.Empty;
        internal Action<int> OpenStepRequested { get; set; }
        internal Action<string> OpenTestRequested { get; set; }
        internal Action<string> OpenLearnRequested { get; set; }
        internal Action RefreshRoute { get; set; }
        public bool CanEditParameters => IsOpen && !disposed && !changing && pipeline.CanEdit
            && (!editor.IsRunning() || editor.IsLivePreviewRunning?.Invoke() == true);
        internal bool CanChangeSelection => !disposed && pipeline.CanEdit && (editor == null || !editor.IsRunning());
        // 레이어 이름만 읽을 때는 단계를 복사하지 않습니다(CurrentStep은 단계 편집 중이면 호출마다 XML 직렬화로 복사).
        // 결과는 CurrentStep?.InputLayer / CurrentStep?.OutputLayer와 같습니다.
        internal bool TryGetCurrentRoute(out string inputLayer, out string outputLayer)
        {
            if (IsStepEditing) { return pipeline.TryGetStepRoute(stepIndex, out inputLayer, out outputLayer); }
            inputLayer = test?.Step?.InputLayer;
            outputLayer = test?.Step?.OutputLayer;
            return test?.Step != null;
        }
        // 입력 선택란·입력 미리보기·단계 실행(F8)이 쓰는 입력입니다. 저장된 입력이 원본이어도 실행 직전 자동 연결이 앞 단계 출력을 쓰면
        // 그 출력을 돌려줍니다. 그래야 선택란이 단계 카드·파이프라인 실행(F5)과 같은 입력을 보여 줍니다.
        internal string InputLayer => (IsStepEditing ? pipeline.ResolveEffectiveInput(stepIndex)
            : test?.Step is VisionPipelineStep draft && (VisionPipelineGeometryMeasureService.IsGeometryMeasure(draft.ToolType)
                || VisionPipelineLineFixtureService.IsLineFixture(draft.ToolType)) ? draft.InputLayer
            : test?.Step != null ? pipeline.ResolveEffectiveInput(test.Step, DraftPosition) : null) ?? VisionRecipeRunner.DefaultInputLayer;
        // 초안을 기본 추가(선택 단계 뒤, 선택이 없으면 맨 끝)했을 때 들어갈 위치입니다.
        private int DraftPosition => dropIndex is int index && dropRevision == pipeline.RecipeRevision
            ? index : pipeline.SelectedStepIndex >= 0 ? pipeline.SelectedStepIndex + 1 : pipeline.StepCount;

        internal void BeginToolDrop(string tool, int index, Action open)
        {
            if (!pipeline.CanEdit || index < 0 || index > pipeline.StepCount || !pipeline.TryCommitPendingToolEdits()) return;
            requestedDropIndex = index;
            long previousGeneration = generation;
            try { open(); }
            finally { requestedDropIndex = null; }
            if (generation == previousGeneration && IsNewTest && string.Equals(
                VisionPipelineNormalizer.NormalizeToolType(ToolName), VisionPipelineNormalizer.NormalizeToolType(tool), StringComparison.Ordinal))
            {
                SetDropIndex(index);
                if (!test.InputChosen && !VisionPipelineMatchRepeat.IsEnabled(test.Step))
                {
                    test.Step.InputLayer = ResolveDraftDefaultInput();
                    if (test.Result != null) test.ResultPrevious = true;
                }
                RaiseState();
            }
        }

        private void SetDropIndex(int? index)
        {
            rewireDropTarget = false;
            dropIndex = index;
            dropRevision = pipeline.RecipeRevision;
        }
        internal string InputLayerB => CurrentStep is VisionPipelineStep step && step.Parameters.TryGetValue("InputLayerB", out string value) ? value : string.Empty;
        internal string OutputLayer => TryGetCurrentRoute(out _, out string output) && output != null ? output : string.Empty;
        internal VisionPipelineStep CurrentStep => IsStepEditing ? pipeline.GetStep(stepIndex) : test?.Step;
        internal VisionPipelineStep StepForParameterCapture => IsStepEditing || test?.CopiedFromStep == true ? CurrentStep : null;
        internal string GetStepToolType(int index) => pipeline.GetStep(index)?.ToolType;
        internal VisionPipelinePropertyContext GetPropertyContext(int index) =>
            new VisionPipelinePropertyContext(pipeline.CopyWorkingPipeline(), index < 0 ? DraftPosition : index);
        internal System.Drawing.Size? GetDraftInputImageSize(string layer) => pipeline.GetAvailableInputImageSize(layer, DraftPosition);

        internal IReadOnlyList<string> GetRepeatMatchSources(VisionPipelineStep step) =>
            string.Equals(step.InputLayer, VisionRecipeRunner.DefaultInputLayer, StringComparison.OrdinalIgnoreCase)
                ? GetPropertyContext(stepIndex).GetCompatibleMultiMatchSourceSteps(step.InputLayer, string.Empty).ToArray()
                : Array.Empty<string>();

        internal VisionPipelineStep[] RepeatEarlier => GetPropertyContext(stepIndex).GetGeometryDraftEarlierSteps();

        internal VisionPipelineStepResultSummary GetRepeatSource(string name, out int index)
        {
            for (index = 0; index < (IsStepEditing ? stepIndex : DraftPosition); index++)
            {
                var source = pipeline.GetStep(index);
                if (source?.Enabled != true || !string.Equals(source.Name, name, StringComparison.OrdinalIgnoreCase)) { continue; }
                var result = pipeline.GetResult(index);
                return !pipeline.IsResultPrevious(index) && result is { Executed: true, Success: true, Skipped: false, IsAcceptanceNg: false }
                    ? result : null;
            }
            return null;
        }

        internal System.Windows.Media.Imaging.BitmapSource GetRepeatImage(int index) => pipeline.GetRepeatImage(index);

        internal string GetRepeatMatchProblem(VisionPipelineStep step, int? insertion = null)
        {
            if (!VisionPipelineMatchRepeat.IsEnabled(step)) { return VisionPipelineMatchRepeat.GetSettingsError(step) ?? string.Empty; }

            if (step.UseAcceptance && (step.UseAcceptanceMetricMinimum || step.UseAcceptanceMetricMaximum)
                && !VisionPipelineMatchRepeat.GetAggregateMetricKeys(step).Contains(step.AcceptanceMetricName, StringComparer.OrdinalIgnoreCase))
            {
                return this["Workbench.Repeat.AggregateMetric"];
            }

            VisionPipelinePropertyContext context = GetPropertyContext(insertion ?? stepIndex);
            string source = context.GetRepeatMatchSourceError(step);
            if (source != null || IsStepEditing) { return source ?? string.Empty; }
            return VisionPipelineMultiMatchMeanPropertyAdapter.GetDraftSizeProblem(
                VisionPipelineMatchRepeat.ResolvePose(step, context.GetGeometryDraftEarlierSteps()),
                pipeline.GetAvailableInputImageSize(step.InputLayer, insertion ?? DraftPosition)) ?? string.Empty;
        }

        internal void EditRepeatMatches(Action<VisionPipelineStep> apply)
        {
            if (RepeatMatches.Available) EditViewerSettings(apply);
        }

        internal void EditViewerSettings(Action<VisionPipelineStep> apply, bool displayOnly = false)
        {
            if (!CanEditParameters) { return; }
            VisionPipelineStep step = CurrentStep;
            if (step == null) { return; }
            apply(step);
            changing = true;
            try
            {
                if (IsStepEditing)
                {
                    if (pipeline.ReplaceStep(stepIndex, step, out string error, displayOnly))
                    {
                        observedStep = SerializeStep(pipeline.GetStep(stepIndex));
                    }
                    parameterEditError = error;
                }
                else if (test.Result != null) { test.ResultPrevious = true; }
            }
            finally { changing = false; }
            RaiseState();
        }
        internal string ValidateImportedOutput(string output, int index) => pipeline.ValidateOutput(output, index);
        internal bool IsActive(long token) => !disposed && token == generation && editor != null;
        internal bool IsEditingSession(long token, int index) => IsActive(token) && !changing && stepIndex == index
            && string.Equals(contextKey, pipeline.ContextKey, StringComparison.Ordinal)
            && (index < 0 || observedStep.SequenceEqual(SerializeStep(pipeline.GetStep(index))));
        internal bool TryAcquireInputSnapshot(string layerName, out System.Drawing.Bitmap snapshot) => pipeline.TryAcquireResultSnapshot(layerName, out snapshot);

        internal IReadOnlyList<KeyValuePair<string, string>> GetInputLayerChoices(IEnumerable<string> openedLayers)
        {
            List<KeyValuePair<string, string>> choices = new List<KeyValuePair<string, string>>
                { new KeyValuePair<string, string>(VisionRecipeRunner.DefaultInputLayer, this["Workbench.Pane.Original"]) };
            HashSet<string> names = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { VisionRecipeRunner.DefaultInputLayer };
            int beforeIndex = IsStepEditing ? stepIndex : pipeline.SelectedStepIndex >= 0 ? pipeline.SelectedStepIndex + 1 : pipeline.StepCount;
            for (int index = 0; index < beforeIndex; index++)
            {
                VisionPipelineStep step = pipeline.GetStep(index);
                if (step?.Enabled == true && !string.IsNullOrWhiteSpace(step.OutputLayer) && names.Add(step.OutputLayer))
                {
                    choices.Add(new KeyValuePair<string, string>(step.OutputLayer, (index + 1).ToString("00", CultureInfo.InvariantCulture) + " · " + step.OutputLayer));
                }
            }
            HashSet<string> pipelineOutputs = new HashSet<string>(Enumerable.Range(0, pipeline.StepCount)
                .Select(index => pipeline.GetStep(index)?.OutputLayer).Where(layer => !string.IsNullOrWhiteSpace(layer)), StringComparer.OrdinalIgnoreCase);
            foreach (string layer in openedLayers ?? Array.Empty<string>())
            {
                if (!string.IsNullOrWhiteSpace(layer) && !string.Equals(layer, OutputLayer, StringComparison.OrdinalIgnoreCase) && !pipelineOutputs.Contains(layer) && names.Add(layer))
                {
                    choices.Add(new KeyValuePair<string, string>(layer, layer));
                }
            }
            foreach (string current in new[] { InputLayer, InputLayerB }.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if ((current == InputLayer || !string.IsNullOrWhiteSpace(current) || VisionPipelineArithmeticStep.RequiresInputLayerB(CurrentStep)) && names.Add(current ?? string.Empty))
                {
                    choices.Add(new KeyValuePair<string, string>(current ?? string.Empty, this["Workbench.Tool.Unavailable"] + " " + current));
                }
            }
            return choices;
        }

        internal void ConfigureAutoRunPreference(Func<bool> get, Action<bool> save)
        {
            getAutoRunPreference = get ?? throw new ArgumentNullException(nameof(get));
            saveAutoRunPreference = save ?? throw new ArgumentNullException(nameof(save));
            NotifyAutoRunPreferenceChanged();
        }
        internal void NotifyAutoRunPreferenceChanged() => OnPropertyChanged(nameof(IsAutoRunEnabled));

        internal void NotifyPresetApplied(string displayNameKey)
        {
            if (!CanEditParameters || string.IsNullOrWhiteSpace(displayNameKey)) { return; }
            appliedPresetNameKey = displayNameKey;
            RaiseState();
            OnPropertyChanged(nameof(AppliedPresetNameKey));
        }

        internal void NotifyExecutionState(long token)
        {
            if (IsActive(token)) { RaiseState(); }
        }

        internal void NotifyExecutionStarted(long token, VisionPipelineStep step)
        {
            if (!IsActive(token) || step == null) { return; }
            PresentExecutionAction(IsStepEditing ? "Workbench.Action.StepRunStartedFormat" : "Workbench.Action.ToolRunStartedFormat", "Running",
                IsStepEditing ? step.Name : string.Empty, IsStepEditing ? string.Empty : newTestToolNameKey);
        }

        internal void PublishResult(long token, VisionPipelineStepResultSummary summary, VisionPipelineStep executedStep = null)
        {
            if (!IsActive(token) || summary == null) { return; }
            bool stepEditing = IsStepEditing;
            VisionPipelineStep step = executedStep ?? CurrentStep;
            string name = stepEditing ? step?.Name ?? string.Empty : string.Empty;
            string nameKey = stepEditing ? string.Empty : newTestToolNameKey;
            string resultKind = OpenVisionPipelineReviewResultPresenter.WorkbenchResultKind(step, summary);
            appliedPresetNameKey = string.Empty;
            if (stepEditing) { pipeline.PublishToolResult(stepIndex, summary); }
            else { test.Result = summary; test.ResultPrevious = false; test.InputRevision = pipeline.InputRevision; }
            RaiseState();
            if (!IsActive(token)) { return; }
            if (resultKind is "Cancelled" or "Disabled" or "Bypassed" or "NotRun") { PresentExecutionAction("Workbench.Action.RunEnded", "Warning", string.Empty, string.Empty); }
            else
            {
                // 검출 없음은 정상 실행이지만 OK 판정이 아니므로 상태줄을 OK 색으로 칠하지 않습니다.
                string kind = resultKind == "Error" ? "Error" : stepEditing && resultKind != "NoDetection" ? resultKind == "Ng" ? "Ng" : "Ok" : string.Empty;
                // 결과가 오류면 "실행 완료 · … · 오류"가 모순으로 읽히므로 "완료"가 없는 문구를 씁니다.
                string key = resultKind == "Error"
                    ? (stepEditing ? "Workbench.Action.StepRunErrorFormat" : "Workbench.Action.ToolRunErrorFormat")
                    : (stepEditing ? "Workbench.Action.StepRunCompletedFormat" : "Workbench.Action.ToolRunCompletedFormat");
                PresentExecutionAction(key, kind, name, nameKey, resultKind);
            }
        }

        private void PresentExecutionAction(string key, string kind, string name, string nameKey, string resultKind = "")
        {
            executionActionKey = key;
            executionActionKind = kind;
            executionActionName = name;
            executionActionNameKey = nameKey;
            executionActionResultKind = resultKind;
            OnPropertyChanged(nameof(ExecutionActionKey));
        }

        internal void InvalidateResult(long token)
        {
            if (!IsActive(token)) { return; }
            if (IsStepEditing) { pipeline.InvalidateToolResult(stepIndex); }
            else if (test.Result != null) { test.ResultPrevious = true; }
            RaiseState();
        }

        internal long Activate(OpenVisionRecipeContext context, EditorBinding binding, int selectedStep = -1)
        {
            if (disposed) { throw new ObjectDisposedException(nameof(OpenVisionWorkbenchToolViewModel)); }
            string discardedAcceptance = PendingAcceptanceDiscard();
            changing = true;
            try
            {
                editor = binding ?? throw new ArgumentNullException(nameof(binding));
                contextKey = pipeline.ContextKey;
                stepIndex = selectedStep;
                SetDropIndex(selectedStep < 0 ? requestedDropIndex : null);
                generation++;
                RefreshRoute = null;
                statusText = string.Empty;
                parameterEditError = string.Empty;
                appliedPresetNameKey = string.Empty;
                templateFailed = false;
                acceptanceInputs.Clear();
                if (selectedStep >= 0)
                {
                    VisionPipelineStep step = pipeline.GetStep(selectedStep) ?? throw new ArgumentOutOfRangeException(nameof(selectedStep));
                    editor.ApplyStep(step);
                    baseline = editor.CreateStep();
                    observedStep = SerializeStep(step);
                    test = null;
                }
                else
                {
                    string key = contextKey + "\n" + binding.ToolName;
                    if (DraftSource?.Reference != null) key += "\n" + DraftSource.Reference + "\n" + DraftSource.Field;
                    if (!tests.TryGetValue(key, out test))
                    {
                        object parameters = editor.LoadParameters(context);
                        editor.RestoreParameters(parameters);
                        test = new TestDraft { Parameters = editor.CaptureParameters(), Step = editor.CreateStep() ?? new VisionPipelineStep { ToolType = binding.ToolName } };
                        test.Step.Name = editor.DisplayName();
                        if (VisionPipelineGeometryMeasureService.IsGeometryMeasure(test.Step.ToolType))
                        {
                            test.AutomaticName = test.AutomaticBaseName = test.Step.Name;
                            SetUniqueGeometryDraftName(test);
                        }
                        test.Step.InputLayer = ResolveDraftDefaultInput();
                        test.Step.OutputLayer = CreateTestOutput(binding.ToolName);
                        editor.InitializeTestRoute?.Invoke(test.Step);
                        editor.ApplyDraftRoute?.Invoke(test.Step);
                        tests.Add(key, test);
                    }
                    else
                    {
                        editor.RestoreParameters(test.Parameters);
                        if (test.AutomaticName != null) { SetUniqueGeometryDraftName(test); }
                        if (test.Added)
                        {
                            // 이 초안은 이미 단계로 추가됐습니다. 같은 툴을 다시 여는 것은 새 단계를 준비하는 것이므로
                            // 처음 열 때와 같은 기준으로 입력(선택한 단계의 출력)과 출력 이름을 다시 정합니다.
                            // 그대로 두면 출력 이름이 방금 추가한 단계와 겹쳐 추가가 거부되고, 입력도 이전 단계에 머뭅니다.
                            // 파라미터는 직전에 쓰던 값을 유지합니다.
                            test.Added = false;
                            test.InputChosen = false;
                            if (!VisionPipelineMatchRepeat.IsEnabled(test.Step)) { test.Step.InputLayer = ResolveDraftDefaultInput(); }
                            test.Step.OutputLayer = CreateTestOutput(binding.ToolName);
                            editor.InitializeTestRoute?.Invoke(test.Step);
                            editor.ApplyDraftRoute?.Invoke(test.Step);
                            if (test.ParameterBaseline != null)
                            {
                                test.ParameterBaseline.InputLayer = test.Step.InputLayer;
                                test.ParameterBaseline.OutputLayer = test.Step.OutputLayer;
                            }
                            if (test.Result != null) { test.ResultPrevious = true; }
                        }
                        else if (editor.ApplyDraftRoute == null)
                        {
                            if (!string.IsNullOrEmpty(pipeline.ValidateOutput(test.Step.OutputLayer)))
                            {
                                // 추가하지 않은 초안인데 다른 경로(XML 가져오기, 다른 툴의 출력 이름 변경)로 같은 이름의 단계가 생긴 경우입니다.
                                test.Step.OutputLayer = CreateTestOutput(binding.ToolName);
                            }

                            // 입력을 직접 고르지 않은 초안은 처음 연 뒤 단계가 추가·선택되었을 수 있으므로 현재 기본 입력을 다시 따릅니다.
                            // 그대로 두면 이미지만 있을 때 연 초안이 계속 원본을 입력으로 보여 주고, 추가하면 실행 직전 자동 연결로 다른 입력을 씁니다.
                            string defaultInput = ResolveDraftDefaultInput();
                            if (!test.InputChosen && !VisionPipelineMatchRepeat.IsEnabled(test.Step)
                                && !string.Equals(test.Step.InputLayer, defaultInput, StringComparison.OrdinalIgnoreCase))
                            {
                                test.Step.InputLayer = defaultInput;
                                if (test.Result != null) { test.ResultPrevious = true; }
                            }
                        }
                    }
                    baseline = test.ParameterBaseline ?? editor.CreateStep();
                    if (editor.ApplyDraftRoute != null) { test.ParameterBaseline = baseline; }
                }
            }
            finally { changing = false; }
            RaiseState();
            if (selectedStep < 0)
            {
                newTestActionKey = RequiresAddBeforeRun ? "Workbench.Action.AddDraftFormat"
                    : editor.SupportsPipeline ? "Workbench.Action.ToolTestOpenedFormat" : "Workbench.Action.ToolTestOpenedRunOnlyFormat";
                newTestToolNameKey = OpenVisionShellCommandCatalog.DisplayNameKey(binding.ToolName == "RotateScale" ? "RotateAndScale" : binding.ToolName);
                OnPropertyChanged(nameof(NewTestActionKey));
            }
            if (!string.IsNullOrEmpty(discardedAcceptance)) { NotifyBlocked("Workbench.Action.AcceptanceDiscardedFormat", discardedAcceptance); }
            return generation;
        }

        private void SetUniqueGeometryDraftName(TestDraft draft)
        {
            if (draft.Parameters is not VisionPipelineStepPropertyMapper.IPipelineStepMetadata metadata
                || !string.Equals(metadata.PipelineStepName, draft.AutomaticName, StringComparison.Ordinal))
            {
                return;
            }

            var candidate = new VisionPipelineStep { Name = draft.AutomaticBaseName, ToolType = draft.Step.ToolType };
            VisionPipelineAppendService.EnsureUniqueStepName(pipeline.CopyWorkingPipeline(), candidate);
            draft.Step.Name = metadata.PipelineStepName = draft.AutomaticName = candidate.Name;
            if (draft.ParameterBaseline != null) { draft.ParameterBaseline.Name = candidate.Name; }
        }

        private string ResolveDraftDefaultInput(int? lastIndex = null) => editor.ApplyDraftRoute != null
            ? VisionRecipeRunner.DefaultInputLayer
            : lastIndex.HasValue || dropIndex.HasValue
                ? pipeline.ResolveNewStepInput(lastIndex ?? DraftPosition - 1) : pipeline.ResolveNewStepInput();

        internal void Deactivate(long token)
        {
            if (!IsActive(token)) { return; }
            string discardedAcceptance = PendingAcceptanceDiscard();
            editor = null;
            test = null;
            baseline = null;
            parameterEditError = string.Empty;
            stepIndex = -1;
            SetDropIndex(null);
            generation++;
            RefreshRoute = null;
            acceptanceInputs.Clear();
            RaiseState();
            if (!string.IsNullOrEmpty(discardedAcceptance)) { NotifyBlocked("Workbench.Action.AcceptanceDiscardedFormat", discardedAcceptance); }
        }

        // 판정 조건에 잘못된 값(문자, 하한 > 상한 등)을 넣은 채 다른 툴·단계로 옮기면 그 입력은 버려집니다.
        // 아무 말 없이 이전 값으로 돌아가면 운영자가 값이 적용된 줄 알 수 있으므로, 버린 사유를 알림으로 남깁니다.
        // 다른 툴의 단계를 고르면 이전 툴 문서가 먼저 Deactivate되고 새 문서가 Activate되므로 두 곳에서 모두 확인합니다.
        // Deactivate가 편집기를 비우므로 같은 입력을 두 번 알리지는 않습니다.
        private string PendingAcceptanceDiscard() => IsOpen && UseAcceptance && acceptanceInputs.Count > 0 ? AcceptanceError : string.Empty;

        internal void ParametersChanged(long token)
        {
            if (!IsActive(token) || changing || !pipeline.CanEdit) { return; }
            changing = true;
            try
            {
                VisionPipelineStep captured = editor.CreateStep();
                bool valid = editor.MergeCapturedStep == null || string.IsNullOrEmpty(editor.GetParameterProblem?.Invoke());
                string editError = string.Empty;
                if (IsNewTest)
                {
                    byte[] previous = SerializeStep(test.Step);
                    test.Parameters = editor.CaptureParameters();
                    if (captured != null && valid)
                    {
                        string previousInput = test.Step.InputLayer;
                        MergeDraftStep(captured);
                        if (!string.Equals(test.Step.InputLayer, previousInput, StringComparison.OrdinalIgnoreCase)) { test.InputChosen = true; }
                    }
                    if (!previous.SequenceEqual(SerializeStep(test.Step)) && test.Result != null) { test.ResultPrevious = true; }
                }
                else if (captured != null && valid)
                {
                    VisionPipelineStep next = pipeline.GetStep(stepIndex);
                    if (next != null)
                    {
                        if (editor.MergeCapturedStep == null) { MergeParameters(next, baseline, captured); }
                        else { editor.MergeCapturedStep(next, baseline ?? next, captured); }
                        valid = pipeline.ReplaceStep(stepIndex, next, out editError);
                        if (valid) { observedStep = SerializeStep(pipeline.GetStep(stepIndex)); }
                    }
                }
                if (valid && (captured != null || editor.MergeCapturedStep == null)) { baseline = captured; }
                if (editError.Length > 0 && editError != parameterEditError) { NotifyOutputRejected(editError); }
                parameterEditError = editError;
            }
            finally { changing = false; }
            RaiseState();
        }

        private void MergeDraftStep(VisionPipelineStep captured)
        {
            if (editor.ApplyDraftRoute == null) { MergeParameters(test.Step, baseline, captured); }
            else
            {
                editor.MergeCapturedStep(test.Step, baseline ?? test.Step, captured);
                test.ParameterBaseline = captured;
            }
        }

        internal bool CommitPendingEdits()
        {
            if (!IsOpen) { return true; }
            if (editor.CommitPendingEdits?.Invoke() == false) { return false; }
            ParametersChanged(generation);
            return !IsStepEditing || (!HasAcceptanceError && ToolParameterError.Length == 0);
        }

        internal bool SetRoute(long token, string input, string inputB, string output)
        {
            if (!IsActive(token) || changing || !pipeline.CanEdit) { return false; }
            string error = pipeline.ValidateOutput(output, stepIndex, checkNaming: !string.Equals(OutputLayer, output?.Trim(), StringComparison.Ordinal));
            if (error.Length > 0) { return RejectRoute(error); }

            string actionKey = string.Empty, actionName = string.Empty;
            changing = true;
            try
            {
                VisionPipelineStep next = IsStepEditing ? pipeline.GetStep(stepIndex) : test.Step;
                byte[] previous = SerializeStep(next);
                string previousInput = next.InputLayer, previousOutput = next.OutputLayer;
                string previousInputB = next.Parameters.TryGetValue("InputLayerB", out string value) ? value : string.Empty;
                int position = IsStepEditing ? stepIndex : DraftPosition;
                // 입력 선택란은 자동 연결을 반영한 입력(InputLayer)을 보여 줍니다. 받은 입력이 그 값과 같으면 운영자가 입력을 바꾸지 않은 것이므로
                // (출력 이름만 바꾼 경우 등) 저장된 입력을 그대로 둡니다. 원본으로 저장된 자동 연결 단계가 명시 입력으로 바뀌지 않게 합니다.
                string previousEffective = pipeline.ResolveEffectiveInput(next, position) ?? VisionRecipeRunner.DefaultInputLayer;
                string requestedInput = input ?? VisionRecipeRunner.DefaultInputLayer;
                bool inputChanged = !string.Equals(previousEffective, requestedInput, StringComparison.OrdinalIgnoreCase);
                next.InputLayer = inputChanged ? requestedInput : previousInput ?? requestedInput;
                next.OutputLayer = output.Trim();
                if (string.Equals(ToolName, "Arithmetic", StringComparison.OrdinalIgnoreCase)) { next.Parameters["InputLayerB"] = inputB ?? string.Empty; }
                if (inputChanged)
                {
                    // 전처리 단계 바로 뒤의 검사 단계는 입력이 원본이면 실행할 때 앞 단계 출력으로 자동 연결됩니다.
                    // 운영자가 입력 선택란에서 원본을 직접 고른 경우에는 그 선택이 실행에 적용되도록 분기 입력 허용을 함께 기록합니다.
                    // 기록하지 않으면 상태 문구는 "입력: 원본"인데 단계 카드와 실행은 앞 단계 출력을 씁니다. 다른 레이어를 고르면 표시를 지웁니다.
                    // 저장된 입력이 이미 원본이어도 선택란에는 자동 연결된 앞 단계 출력이 보이므로, 바뀌었는지는 실제 실행 입력으로 판단합니다.
                    bool toSource = string.Equals(next.InputLayer?.Trim(), VisionRecipeRunner.DefaultInputLayer, StringComparison.OrdinalIgnoreCase);
                    if (toSource && !VisionPipelineMatchRepeat.IsEnabled(next) && pipeline.WouldChainLinkInput(next.ToolType, position))
                    {
                        next.Parameters[VisionPipelineNormalizer.AllowBranchInputParameter] = "true";
                    }
                    else if (!toSource) { next.Parameters.Remove(VisionPipelineNormalizer.AllowBranchInputParameter); }
                    if (!IsStepEditing) { test.InputChosen = true; }
                }
                if (IsStepEditing)
                {
                    if (!pipeline.ReplaceStep(stepIndex, next, out error)) { return RejectRoute(error); }
                }
                else if (!previous.SequenceEqual(SerializeStep(next)))
                {
                    editor.ApplyDraftRoute?.Invoke(next);
                    if (test.Result != null) { test.ResultPrevious = true; }
                }
                if (!string.Equals(previousOutput, next.OutputLayer, StringComparison.Ordinal))
                {
                    actionKey = "Workbench.Action.OutputChangedFormat";
                    actionName = next.OutputLayer;
                }
                else if (string.Equals(ToolName, "Arithmetic", StringComparison.OrdinalIgnoreCase) && !string.Equals(previousInputB, next.Parameters["InputLayerB"], StringComparison.Ordinal))
                {
                    actionKey = "Workbench.Action.InputChangedFormat";
                    actionName = next.Parameters["InputLayerB"];
                }
                else if (inputChanged)
                {
                    actionKey = "Workbench.Action.InputChangedFormat";
                    actionName = next.InputLayer;
                }
                statusText = string.Empty;
            }
            finally { changing = false; }
            RaiseState();
            if (!string.IsNullOrEmpty(actionKey))
            {
                routeActionKey = actionKey;
                routeActionName = actionName;
                OnPropertyChanged(nameof(RouteActionKey));
            }
            return true;
        }

        private bool RejectRoute(string error)
        {
            statusText = error;
            RaiseState();
            if (error.Length > 0) { NotifyOutputRejected(error); }
            return false;
        }

        internal VisionPipelineStep AddCurrent(long token, int position = 0)
        {
            if (!IsActive(token) || !CanAddToPipeline) { return null; }
            if (position == 1 && pipeline.SelectedStepIndex < 0) { return null; }
            if (position == 0 && dropIndex.HasValue && dropRevision != pipeline.RecipeRevision)
            {
                NotifyOutputRejected(this["Workbench.Edit.DropStale"]);
                return null;
            }
            if (!CommitPendingEdits()) { return null; }
            // 보정은 아래 ParametersChanged가 단계에 병합하기 전에 끝나야 합니다.
            if (!RepeatMatches.Enabled) { editor.PrepareForPipelineAdd?.Invoke(); }
            if (editor.ApplyDraftRoute != null)
            {
                string parameterProblem = ToolParameterError;
                if (parameterProblem.Length > 0)
                {
                    NotifyOutputRejected(parameterProblem);
                    return null;
                }
            }
            if (editor.CreateStep() == null) { statusText = this["Workbench.Tools.NotAddable"]; RaiseState(); NotifyBlocked("Workbench.Action.AddBlockedNoStep"); return null; }
            if (!editor.TemplateReady()) { statusText = this["Workbench.Tool.TemplateMissing"]; RaiseState(); NotifyBlocked("Workbench.Action.AddBlockedTemplateMissing"); return null; }
            ParametersChanged(token);
            string error = pipeline.ValidateOutput(test.Step.OutputLayer);
            if (!string.IsNullOrEmpty(error))
            {
                statusText = error;
                RaiseState();
                NotifyOutputRejected(error);
                return null;
            }
            VisionPipelineStep added;
            changing = true;
            try
            {
                VisionPipelineStep step = VisionPipelineStepEditService.CopyStep(test.Step);
                if (editor.ApplyDraftRoute == null) { step.Name = editor.DisplayName(); }
                int selection = pipeline.SelectedStepIndex;
                int insertion = position == 2 ? pipeline.StepCount : position == 1 ? selection : DraftPosition;
                // 초안의 기본 입력은 선택 단계의 출력이라, 선택 단계 앞에 넣으면 아직 만들어지지 않은 레이어가 되어 "입력 없음"이 됩니다.
                // 운영자가 입력을 직접 고르지 않았으면 들어갈 자리 앞에서 이미지를 출력하는 단계를 기준으로 다시 정합니다.
                bool rerouted = false;
                bool repeat = VisionPipelineMatchRepeat.IsEnabled(step);
                if (insertion != DraftPosition && !test.InputChosen && !repeat)
                {
                    string beforeInput = ResolveDraftDefaultInput(insertion - 1);
                    rerouted = !string.Equals(step.InputLayer, beforeInput, StringComparison.OrdinalIgnoreCase);
                    step.InputLayer = beforeInput;
                }
                if (repeat && GetRepeatMatchProblem(step, insertion) is { Length: > 0 } repeatProblem)
                {
                    NotifyOutputRejected(repeatProblem);
                    return null;
                }
                if (editor.ApplyDraftRoute != null && !ValidateMappedDraftInput(step, insertion)) { return null; }
                bool dropped = position == 0 && dropIndex.HasValue;
                added = pipeline.InsertStep(insertion, step, requireValid: dropped, rewire: dropped && RewireDropTarget);
                if (added == null && dropped) NotifyOutputRejected(pipeline.StatusText);
                // 입력을 다시 정했으면 초안의 툴 실행 결과는 다른 입력으로 얻은 것이므로 이전 결과로 표시합니다.
                if (added != null && !repeat && test.Result != null) { pipeline.PublishToolResult(insertion, test.Result, IsResultPrevious || rerouted); }
                if (added != null) { test.Added = true; SetDropIndex(null); }
            }
            finally { changing = false; }
            if (added != null) { OpenStepRequested?.Invoke(pipeline.SelectedStepIndex); }
            RaiseState();
            if (added != null) { editActionKey = "Workbench.Action.StepAdded"; OnPropertyChanged(nameof(EditActionKey)); }
            return added;
        }

        private bool ValidateMappedDraftInput(VisionPipelineStep step, int insertion)
        {
            try
            {
                bool isGeometry = VisionPipelineGeometryMeasureService.IsGeometryMeasure(step.ToolType)
                    || VisionPipelineLineFixtureService.IsLineFixture(step.ToolType);
                if (isGeometry && GetPropertyContext(insertion).GetGeometryDraftSourceProblem(step) is string sourceProblem)
                {
                    NotifyOutputRejected(sourceProblem);
                    return false;
                }

                bool isPointFixture = VisionPipelinePointFixtureService.IsPointFixture(step.ToolType);
                if (isPointFixture && GetPropertyContext(insertion).GetPointFixtureDraftProblem(step) is string pointProblem)
                {
                    NotifyOutputRejected(pointProblem);
                    return false;
                }
                bool isMultiMatchMean = VisionPipelineMultiMatchMeanService.IsMultiMatchMean(step.ToolType);
                if (isMultiMatchMean)
                {
                    string problem = GetPropertyContext(insertion).GetMultiMatchDraftSourceProblem(step)
                        ?? VisionPipelineMultiMatchMeanPropertyAdapter.GetDraftSizeProblem(step, pipeline.GetAvailableInputImageSize(step.InputLayer, insertion));
                    if (problem != null)
                    {
                        NotifyOutputRejected(problem);
                        return false;
                    }
                }
                bool isOverlayMerge = VisionPipelineOverlayMergeService.IsMergeTool(step.ToolType);
                if (isOverlayMerge && GetPropertyContext(insertion).GetOverlayDraftSourceProblem(
                    step.InputLayer, step.Name, step.Parameters.GetValueOrDefault("SourceSteps")) is string overlayProblem)
                {
                    NotifyOutputRejected(overlayProblem);
                    return false;
                }
                bool isPinArrayGap = VisionPipelineNormalizer.NormalizeToolType(step.ToolType) == "pinarraygap";
                if (isPinArrayGap && VisionPipelinePinArrayGapPropertyAdapter.GetDraftSizeProblem(
                    step, pipeline.GetAvailableInputImageSize(step.InputLayer, insertion)) is string spacingProblem)
                {
                    NotifyOutputRejected(spacingProblem);
                    return false;
                }
                if (isGeometry && !string.Equals(step.InputLayer, pipeline.ResolveEffectiveInput(step, insertion), StringComparison.OrdinalIgnoreCase))
                {
                    step.Parameters[VisionPipelineNormalizer.AllowBranchInputParameter] = bool.TrueString;
                }

                // The existing capture resolves earlier image and mask producers without running the pipeline.
                VisionPipeline proposed = pipeline.CaptureNImagePipeline(step, insertion);
                bool isCaliper = VisionPipelineCaliperPropertyAdapter.Supports(step.ToolType);
                bool isPairTrack = VisionPipelineNormalizer.NormalizeToolType(step.ToolType) == "caliperpairtrack";
                if (!isCaliper && !isPairTrack && !isGeometry && !isPointFixture && !isMultiMatchMean && !isOverlayMerge && !isPinArrayGap) { return true; }

                VisionPipelineStep target = proposed.Steps[^1];
                if (isCaliper || isPairTrack)
                {
                    int? channels = pipeline.GetAvailableInputChannels(target.InputLayer, insertion);
                    bool convertColor = VisionPipelineGrayMeasurement.ReadHostOption(target, VisionPipelineGrayMeasurement.ConvertColorToGray);
                    if (channels.HasValue && channels != 1 && (!convertColor || channels is not (3 or 4)))
                    {
                        NotifyOutputRejected(this[isPairTrack ? "Workbench.PairTrack.Input" : "Workbench.CaliperDraft.InputGray"]);
                        return false;
                    }
                }

                if (isCaliper)
                {
                    string problem = VisionPipelineCaliperPropertyAdapter.ValidateForSave(proposed, pipeline.CopyWorkingPipeline());
                    if (!string.IsNullOrEmpty(problem))
                    {
                        NotifyOutputRejected(problem);
                        return false;
                    }
                }

                string error = VisionPipelineStepEditService.Validate(
                    proposed, OpenVisionNImagePipelineCapture.ExternalInputLayers(proposed).Prepend(VisionRecipeRunner.DefaultInputLayer))
                    .Errors.FirstOrDefault();
                if (error == null) { return true; }
                NotifyOutputRejected(OpenVisionPipelineReviewResultPresenter.FormatWorkbenchValidation(error, target, proposed.Steps.Count - 1));
                return false;
            }
            catch (InvalidOperationException error)
            {
                NotifyOutputRejected(error.Message);
                return false;
            }
        }

        internal bool RevertCurrent(long token)
        {
            if (!IsActive(token) || !IsStepEditing || !CanEditParameters || !pipeline.RevertSavedStep(stepIndex)) { return false; }
            statusText = string.Empty;
            appliedPresetNameKey = string.Empty;
            RaiseState();
            editActionKey = "Workbench.Step.Reverted";
            OnPropertyChanged(nameof(EditActionKey));
            return true;
        }

        private string CreateTestOutput(string toolName)
        {
            bool isReferenceDifference = VisionPipelineNormalizer.NormalizeToolType(toolName) == "referencedifference";
            bool isOverlayMerge = VisionPipelineOverlayMergeService.IsMergeTool(toolName);
            string prefix = isReferenceDifference ? "Diff" : isOverlayMerge ? "Review" : toolName;
            bool isPinArrayGap = VisionPipelineNormalizer.NormalizeToolType(toolName) == "pinarraygap";
            if (isPinArrayGap) { prefix = "Spacing"; }
            string output = isReferenceDifference || isOverlayMerge || isPinArrayGap ? prefix : prefix + "_1";
            for (int suffix = 2; !string.IsNullOrEmpty(pipeline.ValidateOutput(output)); suffix++) { output = prefix + "_" + suffix.ToString(CultureInfo.InvariantCulture); }
            return output;
        }

        private void CompareAcceptance()
        {
            AcceptancePreview = !string.IsNullOrEmpty(ToolParameterError) ? ToolParameterError
                : PreviewAcceptance?.Invoke(CurrentStep) ?? this["Workbench.Acc.PreviewRerun"];
            OnPropertyChanged(nameof(AcceptancePreview));
        }

        private void SetRequirement(string key, string value)
        {
            if (!CanEditAcceptance) { return; }
            EditAcceptance(step =>
            {
                if (string.IsNullOrWhiteSpace(value)) { step.Parameters.Remove(key); }
                else { step.Parameters[key] = value.Trim(); }
            });
        }

        private void EditAcceptance(Action<VisionPipelineStep> edit)
        {
            changing = true;
            try
            {
                VisionPipelineStep step = CurrentStep;
                byte[] previous = SerializeStep(step);
                edit(step);
                if (step.UseAcceptance && new[] { nameof(AcceptanceMinimumText), nameof(AcceptanceMaximumText), nameof(AcceptanceTimeLimitText) }
                    .All(name => string.IsNullOrEmpty(AcceptanceInputError(name, step))))
                {
                    if (step.UseAcceptanceMetricMinimum) { step.AcceptanceMetricMinimum = double.Parse(AcceptanceInput(nameof(AcceptanceMinimumText), step.AcceptanceMetricMinimum), CultureInfo.CurrentCulture); }
                    if (step.UseAcceptanceMetricMaximum) { step.AcceptanceMetricMaximum = double.Parse(AcceptanceInput(nameof(AcceptanceMaximumText), step.AcceptanceMetricMaximum), CultureInfo.CurrentCulture); }
                    step.MaxElapsedMilliseconds = double.Parse(AcceptanceInput(nameof(AcceptanceTimeLimitText), step.MaxElapsedMilliseconds), CultureInfo.CurrentCulture);
                }
                if (IsStepEditing) { pipeline.ReplaceStep(stepIndex, step); observedStep = SerializeStep(pipeline.GetStep(stepIndex)); }
                else if (!previous.SequenceEqual(SerializeStep(step)) && test.Result != null) { test.ResultPrevious = true; }
            }
            finally { changing = false; }
            RaiseState();
        }

        private string AcceptanceInput(string name, double number) => acceptanceInputs.TryGetValue(name, out string text)
            ? text : number.ToString("G", CultureInfo.CurrentCulture);

        private void SetAcceptanceInput(string name, string text, bool canEdit)
        {
            if (!canEdit) { return; }
            if (!string.Equals(AcceptanceInput(name, name == nameof(AcceptanceMinimumText) ? CurrentStep.AcceptanceMetricMinimum
                : name == nameof(AcceptanceMaximumText) ? CurrentStep.AcceptanceMetricMaximum : CurrentStep.MaxElapsedMilliseconds), text, StringComparison.Ordinal))
            {
                if (IsStepEditing) { pipeline.InvalidateToolResult(stepIndex); }
                else if (test.Result != null) { test.ResultPrevious = true; }
            }
            acceptanceInputs[name] = text ?? string.Empty;
            EditAcceptance(_ => { });
        }

        private string AcceptanceInputError(string name) => AcceptanceInputError(name, CurrentStep);

        private string AcceptanceInputError(string name, VisionPipelineStep step)
        {
            if (step?.UseAcceptance != true || !HasAcceptance || (name == nameof(AcceptanceMinimumText) && !step.UseAcceptanceMetricMinimum)
                || (name == nameof(AcceptanceMaximumText) && !step.UseAcceptanceMetricMaximum)
                || (name != nameof(AcceptanceMinimumText) && name != nameof(AcceptanceMaximumText) && name != nameof(AcceptanceTimeLimitText))) { return string.Empty; }
            string label = this[name == nameof(AcceptanceMinimumText) ? "Workbench.Acc.Lower"
                : name == nameof(AcceptanceMaximumText) ? "Workbench.Acc.Upper" : "Workbench.Acc.TimeLimit"];
            string text = AcceptanceInput(name, name == nameof(AcceptanceMinimumText) ? step.AcceptanceMetricMinimum
                : name == nameof(AcceptanceMaximumText) ? step.AcceptanceMetricMaximum : step.MaxElapsedMilliseconds);
            if (!double.TryParse(text, NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.CurrentCulture, out double number))
                return string.Format(CultureInfo.CurrentCulture, this["Workbench.Validate.Detail.91Numeric"], label);
            if (!double.IsFinite(number)) { return string.Format(CultureInfo.CurrentCulture, this["Workbench.Validate.Detail.84Finite"], label); }
            if (name == nameof(AcceptanceTimeLimitText)) { return number < 0D ? this["Workbench.Validate.Detail.06Time"] : string.Empty; }
            // 개수 지표(검출 개수 등)의 기준은 0 이상의 정수여야 합니다. 음수나 소수를 받으면 단계 카드에 "-5~…개"처럼 뜻 없는 조건이 표시됩니다.
            if (OpenVisionPipelineReviewResultPresenter.WorkbenchMetricFormat(step.AcceptanceMetricName ?? AcceptanceMetricName).Unit == "count")
            {
                if (number < 0D) { return string.Format(CultureInfo.CurrentCulture, this["Workbench.Validate.Detail.82AtLeastZero"], label); }
                if (number != Math.Floor(number)) { return string.Format(CultureInfo.CurrentCulture, this["Workbench.Validate.Detail.90Integer"], label); }
            }
            return step.UseAcceptanceMetricMinimum && step.UseAcceptanceMetricMaximum
                && double.TryParse(AcceptanceInput(nameof(AcceptanceMinimumText), step.AcceptanceMetricMinimum), NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.CurrentCulture, out double minimum)
                && double.TryParse(AcceptanceInput(nameof(AcceptanceMaximumText), step.AcceptanceMetricMaximum), NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.CurrentCulture, out double maximum) && minimum > maximum
                ? this["Workbench.Validate.Detail.07AcceptanceRange"] : string.Empty;
        }

        private void ExecuteStepCommand(ICommand command)
        {
            if (IsStepEditing && CanEditParameters && command.CanExecute(null)) { command.Execute(null); }
        }

        internal void NotifyEditAction(long token, string key)
        {
            if (!IsActive(token)) { return; }
            editActionKey = key;
            OnPropertyChanged(nameof(EditActionKey));
        }

        private void ChangeTemplate(bool fromFile)
        {
            if (!HasTemplateCard || !CanEditParameters || editor.ChangeTemplate == null) { return; }
            long session = generation;
            editor.ChangeTemplate(fromFile, result =>
            {
                if (!IsActive(session)) { return; }
                if (result.HasValue) { templateFailed = !result.Value; statusText = result.Value ? string.Empty : this["Workbench.Status.Error"]; }
                RaiseState();
            });
        }

        private void RestoreDefaults()
        {
            if (!IsNewTest || !CanEditParameters || editor.CreateDefaults == null) { return; }
            changing = true;
            try
            {
                byte[] previous = SerializeStep(test.Step);
                editor.RestoreParameters(editor.CreateDefaults());
                editor.ApplyDraftRoute?.Invoke(test.Step);
                VisionPipelineStep captured = editor.CreateStep();
                test.Parameters = editor.CaptureParameters();
                if (captured != null) { MergeDraftStep(captured); }
                if (!previous.SequenceEqual(SerializeStep(test.Step)) && test.Result != null) { test.ResultPrevious = true; }
                baseline = captured;
                editor.ClearResult?.Invoke();
                statusText = string.Empty;
                appliedPresetNameKey = string.Empty;
                templateFailed = false;
                RefreshRoute?.Invoke();
            }
            finally { changing = false; }
            RaiseState();
            editActionKey = "Workbench.Action.DefaultsRestored";
            OnPropertyChanged(nameof(EditActionKey));
        }

        private void NewTestFromCurrent()
        {
            if (!IsStepEditing || !CanEditParameters || editor.CaptureParameters == null || OpenTestRequested == null) { return; }
            ParametersChanged(generation);
            VisionPipelineStep draft = VisionPipelineStepEditService.CopyStep(CurrentStep);
            if (draft == null) { return; }
            draft.Name = editor.DisplayName();
            if (!VisionPipelineMatchRepeat.IsEnabled(draft)) { draft.InputLayer = draft.OutputLayer; }
            draft.OutputLayer = CreateTestOutput(ToolName);
            draft.Enabled = true;
            tests[contextKey + "\n" + ToolName] = new TestDraft { Parameters = editor.CaptureParameters(), Step = draft, InputChosen = true, CopiedFromStep = true };
            editor.ClearResult?.Invoke();
            OpenTestRequested(ToolName);
        }

        internal OpenVisionRouteChoice DraftSource { get; private set; }

        private bool OpenOutputDraft(OpenVisionRouteChoice choice)
        {
            string tool = choice.Tool;
            string layer = choice.Layer;
            if (!CanChangeSelection || OpenTestRequested == null || string.IsNullOrWhiteSpace(layer)) return false;
            DraftSource = choice;
            try { OpenTestRequested(tool); }
            finally { DraftSource = null; }
            if (!IsNewTest || !string.Equals(ToolName, tool, StringComparison.OrdinalIgnoreCase)) return false;
            if (!SetRoute(generation, layer, InputLayerB, OutputLayer)) return false;
            test.InputChosen = true;
            RefreshRoute?.Invoke();
            return true;
        }

        private void OnNewTestRequested(object sender, EventArgs e)
        {
            if (!CanChangeSelection) { return; }
            OpenStepRequested?.Invoke(pipeline.SelectedStepIndex);
            if (IsStepEditing && stepIndex == pipeline.SelectedStepIndex) { NewTestFromCurrent(); }
        }

        private static void MergeParameters(VisionPipelineStep target, VisionPipelineStep previous, VisionPipelineStep captured)
        {
            // A single candidate can become a list. Never leave both Selection and Selections in the step.
            if (previous != null && VisionPipelineCaliperPropertyAdapter.Supports(captured.ToolType))
            {
                foreach (string key in previous.Parameters.Keys.Where(key => !captured.Parameters.ContainsKey(key)))
                {
                    target.Parameters.Remove(key);
                }
            }
            if (previous != null && !string.Equals(previous.ToolType, captured.ToolType, StringComparison.Ordinal))
            {
                target.ToolType = captured.ToolType;
                // Line은 측정 목적을 바꾸면 ToolType과 파라미터 구성이 함께 바뀝니다(에지: 접두사 없는 키, 거리 측정·교차점: Left*/Right* 키).
                // 이전 구성의 키를 남겨 두면, 예컨대 에지 구성의 미지정 CvROI(0,0,0,0)가 거리 측정 단계에 남아 Pipeline 검증 오류가 됩니다.
                // 직전 캡처에는 있었고 새 캡처에는 없는 키만 지웁니다. 편집기가 만든 적 없는 키(판정 조건, 경로 등)는 그대로 둡니다.
                foreach (string staleKey in previous.Parameters.Keys.Where(key => !captured.Parameters.ContainsKey(key)).ToList())
                {
                    target.Parameters.Remove(staleKey);
                }
            }
            foreach (KeyValuePair<string, string> parameter in captured.Parameters)
            {
                if (previous?.Parameters.TryGetValue(parameter.Key, out string oldValue) == true && string.Equals(oldValue, parameter.Value, StringComparison.Ordinal)) { continue; }
                target.Parameters[parameter.Key] = parameter.Value;
            }
        }

        private void RunSelectedStep(object parameter)
        {
            if (parameter is not int index || !RunSelectedStepCommand.CanExecute(parameter)) { return; }
            pipeline.SelectStepCommand.Execute(index);
            if (IsStepEditing && stepIndex == index && RunCommand.CanExecute(null)) { RunCommand.Execute(null); }
        }

        private void OnStepSelected(object sender, EventArgs e)
        {
            if (!changing && !disposed && pipeline.CanEditSelected) { OpenStepRequested?.Invoke(pipeline.SelectedStepIndex); }
        }

        private void OnPipelineChanged(object sender, PropertyChangedEventArgs e)
        {
            if (changing || disposed || editor == null || e.PropertyName != nameof(pipeline.Rows)) { return; }
            if (!string.Equals(contextKey, pipeline.ContextKey, StringComparison.Ordinal))
            {
                editor = null;
                test = null;
                baseline = null;
                parameterEditError = string.Empty;
                stepIndex = -1;
                SetDropIndex(null);
                generation++;
                RefreshRoute = null;
                RaiseState();
                return;
            }
            if (IsStepEditing)
            {
                VisionPipelineStep current = pipeline.GetStep(stepIndex);
                if (current == null) { Deactivate(generation); return; }
                if (pipeline.SelectedStepIndex != stepIndex) { return; }
                if (baseline != null && !string.Equals(current.ToolType, baseline.ToolType, StringComparison.Ordinal))
                {
                    // 단계를 다시 여는 도중에 같은 알림이 다시 들어오면 재귀가 끝나지 않습니다(다시 열어도 종류가
                    // 맞지 않는 단계가 있으면 스택이 넘칠 때까지 반복). 여는 중에는 한 번만 요청합니다.
                    if (reopeningStep) { return; }
                    reopeningStep = true;
                    try { OpenStepRequested?.Invoke(stepIndex); }
                    finally { reopeningStep = false; }
                    return;
                }
                byte[] nextSnapshot = SerializeStep(current);
                if (observedStep.SequenceEqual(nextSnapshot))
                {
                    changing = true;
                    try { RefreshRoute?.Invoke(); }
                    finally { changing = false; }
                    RaiseState();
                    return;
                }
                changing = true;
                try { editor.ApplyStep(current); baseline = editor.CreateStep(); observedStep = nextSnapshot; parameterEditError = string.Empty; acceptanceInputs.Clear(); RefreshRoute?.Invoke(); }
                finally { changing = false; }
            }
            else if (IsNewTest)
            {
                changing = true;
                try { RefreshRoute?.Invoke(); }
                finally { changing = false; }
            }
            RaiseState();
        }

        private void OnLanguageChanged(object sender, EventArgs e)
        {
            RaiseState();
            if (IsOpen && !changing && !disposed)
            {
                changing = true;
                try { RefreshRoute?.Invoke(); }
                finally { changing = false; }
            }
            OnPropertyChanged(nameof(SelectedAcceptanceMetric));
        }
        private static byte[] SerializeStep(VisionPipelineStep step)
        {
            if (step == null) { return Array.Empty<byte>(); }
            VisionPipeline single = new VisionPipeline();
            single.Steps.Add(step);
            return VisionPipelineExecutionPlan.SerializePipeline(single);
        }
        private void RaiseState()
        {
            AcceptancePreview = string.Empty;
            RepeatMatches.Reload(IsOpen ? CurrentStep : null);
            ParameterLinks.Reload(IsStepEditing ? CurrentStep : null, IsStepEditing ? Enumerable.Range(0, stepIndex)
                .Select(pipeline.GetStep).ToArray() : Array.Empty<VisionPipelineStep>(), CanEditParameters);
            Detail.Reload(IsStepEditing ? CurrentStep : null);
            OnPropertyChanged(string.Empty);
            CommandManager.InvalidateRequerySuggested();
        }

        public void Dispose()
        {
            if (disposed) { return; }
            disposed = true;
            pipeline.PropertyChanged -= OnPipelineChanged;
            pipeline.StepSelected -= OnStepSelected;
            pipeline.NewTestRequested -= OnNewTestRequested;
            pipeline.OpenOutputDraft = null;
            OpenVisionLanguageService.LanguageChanged -= OnLanguageChanged;
            tests.Clear();
            acceptanceInputs.Clear();
            pipeline.CanCommitToolEdits = null;
            pipeline.CommitToolEdits = null;
            pipeline.CanStopToolRun = null;
            pipeline.StopToolRun = null;
            editor = null;
            RefreshRoute = null;
            OpenStepRequested = null;
            OpenTestRequested = null;
            OpenLearnRequested = null;
        }

        internal sealed class EditorBinding
        {
            internal string ToolName { get; set; }
            internal Func<string> DisplayName { get; set; }
            internal string EnglishName { get; set; }
            internal PackIconMaterialKind Icon { get; set; }
            internal Func<OpenVisionRecipeContext, object> LoadParameters { get; set; }
            internal Func<object> CaptureParameters { get; set; }
            internal Action<object> RestoreParameters { get; set; }
            internal Func<VisionPipelineStep> CreateStep { get; set; }
            internal Func<string> GetParameterProblem { get; set; }
            internal Action<VisionPipelineStep, VisionPipelineStep, VisionPipelineStep> MergeCapturedStep { get; set; }
            internal Func<bool> CommitPendingEdits { get; set; }
            // 파이프라인에 추가하기 직전에 툴이 설정값을 보정할 때 씁니다(예: Line의 미지정 ROI). 없으면 아무 일도 하지 않습니다.
            internal Action PrepareForPipelineAdd { get; set; }
            internal bool SupportsPipeline { get; set; }
            internal Action<VisionPipelineStep> InitializeTestRoute { get; set; }
            // Mapped drafts show and edit route fields in the same property grid as their tool parameters.
            internal Action<VisionPipelineStep> ApplyDraftRoute { get; set; }
            internal Action<VisionPipelineStep> ApplyStep { get; set; }
            internal Func<bool> TemplateReady { get; set; }
            internal Func<OpenVisionLab.Contracts.VisionToolTemplateStatus> GetTemplateStatus { get; set; }
            internal Func<System.Windows.Media.ImageSource> GetTemplateThumbnail { get; set; }
            internal Action<bool, Action<bool?>> ChangeTemplate { get; set; }
            internal Func<bool> IsRunning { get; set; }
            // 실행 중인 툴 실행(F8)을 취소합니다. 문서의 실행 경계가 결과를 취소로 게시합니다. 없으면 중지할 수 없습니다.
            internal Func<bool> CanCancelRun { get; set; }
            internal Func<bool> LivePreviewAvailable { get; set; }
            internal Func<bool> IsLivePreviewRunning { get; set; }
            internal Func<bool> GetLivePreview { get; set; }
            internal Action<bool> SetLivePreview { get; set; }
            internal Action CancelRun { get; set; }
            internal Func<bool> AutoPreviewOptedIn { get; set; }
            internal Action Run { get; set; }
            internal Func<object> CreateDefaults { get; set; }
            internal Action ClearResult { get; set; }
            internal Action ShowParameterGuide { get; set; }
        }

        private sealed class TestDraft
        {
            internal object Parameters { get; set; }
            internal VisionPipelineStep Step { get; set; }
            internal VisionPipelineStep ParameterBaseline { get; set; }
            internal VisionPipelineStepResultSummary Result { get; set; }
            internal bool ResultPrevious { get; set; }
            internal long InputRevision { get; set; }
            // 이 초안으로 단계를 추가한 뒤 아직 다시 열지 않았다는 표시입니다(Activate에서 입력·출력을 새로 정함).
            internal bool Added { get; set; }
            // 운영자가 입력 선택란에서 입력을 직접 골랐거나(SetRoute) 단계에서 이어 만든 초안이면 true입니다.
            // false인 초안은 다시 열 때 현재 기본 입력(선택한 단계의 출력)을 따릅니다.
            internal bool InputChosen { get; set; }
            internal bool CopiedFromStep { get; set; }
            internal string AutomaticBaseName { get; set; }
            internal string AutomaticName { get; set; }
        }
    }
}
