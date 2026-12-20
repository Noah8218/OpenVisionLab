using OpenVisionLab.Vision2D;
using OpenVisionLab.Vision2D.Pipeline;
using OpenVisionLab.Vision2D.Property;
using OpenVisionLab.Mvvm;
using OpenVisionLab.Logging;
using OpenVisionLab.Vision._1._Tools.OpenCV;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using System.Xml;
using System.Xml.Linq;
using System.Xml.Serialization;
using static OpenVisionLab.DEFINE;
using static OpenVisionLab.OpenVisionRecipeLlmIntent;

using System.Text;
namespace OpenVisionLab
{
    public sealed class OpenVisionShellHostRecipeCommandSurface : ObservableObject
    {
        #region Fields

        private readonly Func<string> currentRecipeProvider;
        private readonly Action<string> switchRecipe;
        private readonly Func<string, bool> saveRuntimeRecipeCopy;
        private readonly Func<string> recipeDescriptionProvider;
        private readonly Action prepareRecipeSave;
        private readonly Func<long> savedRevisionProvider;
        private readonly Action refreshAfterSwitch;
        private readonly Func<Task> waitForRecipeSwitchCompletion;
        private readonly Func<string, bool> confirmDeleteRecipe;
        private readonly Func<string, string, bool> confirmDeletePipeline;
        private readonly Func<string> selectImportPipelineXmlPath;
        private readonly Func<string> selectLocatorEvidencePacketPath;
        private readonly Func<string> selectLocatorEvidenceReviewDecisionPath;
        private readonly Action<string> copyTextToClipboard;
        private readonly Func<bool> clipboardContainsText;
        private readonly Func<string> readClipboardText;
        private readonly Func<Task> yieldToUi;
        private readonly Action flushUi;
        private readonly Func<string, string> selectExportPipelineXmlPath;
        private readonly Func<string, string> selectExportReviewBundlePath;
        private readonly Func<string, IReadOnlyList<string>> selectValidationSetImagePaths;
        private readonly Func<string, string> selectValidationSetFolderPath;
        private readonly Func<string, string> selectValidationSetReplacementImagePath;
        private readonly Func<string, bool> confirmDeleteValidationSet;
        private readonly Action openLlmXmlReview;
        private readonly Action openPipelineReview;
        private readonly Func<string, OpenVisionRecipeLayerCard> layerCardProvider;
        private readonly Func<string, bool> navigateLayer;
        private readonly Func<string, string, bool> loadImageIntoLayer;
        private readonly Func<OpenVisionRecipeRunEvidence, bool> openSelectedBatchRunEvidence;
        private readonly Action openPinArrayGapValidationRuns;
        private readonly Action openPipelineXmlSteps;
        private readonly Action closeRecipeManager;
        private readonly Action openRecipeManagerStepSettings;
        private readonly Action openRecipeManagerValidationDetail;
        private readonly Action<string> openMainRecipeWork;
        private readonly Action restoreRecipeManagerOpenToggle;
        private readonly Action restoreRecipeManagerAdvancedReviewToggle;
        private readonly Action<VISION_MENU> selectStepTool;
        private readonly Func<bool> commitSelectedStepEdit;
        private readonly Func<bool> saveRecipe;
        private readonly OpenVisionRecipeStepEditApplyOwner stepEditApplyOwner;
        private readonly OpenVisionRecipeStepEditApplyProjectionOwner stepEditApplyProjectionOwner;
        private readonly OpenVisionRecipeWorkspaceLifecycleProjectionOwner workspaceLifecycleProjectionOwner;
        private readonly OpenVisionRecipeManagerSummaryProjectionOwner recipeManagerSummaryProjectionOwner;
        private readonly OpenVisionRecipePipelineOptionProjectionOwner recipePipelineOptionProjectionOwner;
        private readonly OpenVisionRecipePendingEditTransitionController pendingEditTransitionController;
        private readonly IReadOnlyList<string> llmToolTemplateOptions = new[]
        {
            OpenVisionGuidedSetupCatalog.PinGapTemplate,
            OpenVisionGuidedSetupCatalog.PinArrayGapTemplate,
            OpenVisionGuidedSetupCatalog.DarkBandGapTemplate,
            OpenVisionGuidedSetupCatalog.HybridRelativeRoiGapTemplate,
            OpenVisionGuidedSetupCatalog.LocatorRelativeBlobTemplate,
            "Line Measurement",
            OpenVisionGuidedSetupCatalog.MatchingTemplate,
            OpenVisionGuidedSetupCatalog.FeatureMatchingTemplate,
            OpenVisionGuidedSetupCatalog.EdgeBasedMatchingTemplate,
            OpenVisionGuidedSetupCatalog.ReferenceDifferenceTemplate,
            OpenVisionGuidedSetupCatalog.ContourTemplate,
            OpenVisionGuidedSetupCatalog.BlobTemplate,
            OpenVisionGuidedSetupCatalog.MeanTemplate
        };
        private IReadOnlyList<string> recipeOptions = Array.Empty<string>();
        private IReadOnlyList<string> filteredRecipeOptions = Array.Empty<string>();
        private IReadOnlyList<OpenVisionRecipePipelineOption> pipelineOptions = Array.Empty<OpenVisionRecipePipelineOption>();
        private IReadOnlyList<OpenVisionRecipePipelineOption> filteredPipelineOptions = Array.Empty<OpenVisionRecipePipelineOption>();
        private IReadOnlyList<OpenVisionRecipeSampleOption> sampleOptions = Array.Empty<OpenVisionRecipeSampleOption>();
        private IReadOnlyList<OpenVisionRecipeBatchRunOption> recentBatchRunOptions = Array.Empty<OpenVisionRecipeBatchRunOption>();
        private IReadOnlyList<OpenVisionRecipeBatchRunOption> benchmarkBaselineRunOptions = Array.Empty<OpenVisionRecipeBatchRunOption>();
        private IReadOnlyList<OpenVisionRecipeBatchRunComparisonRow> recentBatchRunComparisonRows = Array.Empty<OpenVisionRecipeBatchRunComparisonRow>();
        private IReadOnlyList<OpenVisionRecipeSampleMatrixRow> sampleMatrixRows = Array.Empty<OpenVisionRecipeSampleMatrixRow>();
        private IReadOnlyList<OpenVisionRecipeDependencyReviewRow> llmXmlDraftDependencyRows = Array.Empty<OpenVisionRecipeDependencyReviewRow>();
        private readonly IReadOnlyList<OpenVisionRecipeValidationSuiteScopeOption> validationSuiteScopeOptions = OpenVisionRecipeValidationSuiteScopeOption.CreateDefaults();
        private OpenVisionRecipeValidationSuiteScopeOption selectedValidationSuiteScopeOption;
        private OpenVisionRecipeBatchRunOption selectedRecentBatchRunOption;
        private OpenVisionRecipeBatchRunOption selectedBenchmarkBaselineRunOption;
        private OpenVisionRecipeBatchSampleResultOption selectedRecentBatchSampleResultOption;
        private OpenVisionRecipeBatchRunComparisonRow selectedRecentBatchRunComparisonRow;
        private OpenVisionRecipeSampleMatrixRow selectedSampleMatrixRow;
        private OpenVisionRecipePipelineStepPreview selectedPipelinePreviewStep;
        private readonly OpenVisionRecipeStepEditSessionViewModel selectedStepEditSession =
            new OpenVisionRecipeStepEditSessionViewModel();
        private readonly OpenVisionRecipeExecutionSessionViewModel executionSession =
            new OpenVisionRecipeExecutionSessionViewModel();
        private string selectedRecipeName = string.Empty;
        private string recipeFilterText = string.Empty;
        private int recipeManagerSortIndex;
        private IReadOnlyDictionary<string, string> recipeManagerLibraryDetails = new Dictionary<string, string>();
        private IReadOnlyList<OpenVisionRecipeValidationSetOption> recipeManagerValidationSets = Array.Empty<OpenVisionRecipeValidationSetOption>();
        private IReadOnlyList<OpenVisionRecipeBatchRunOption> recipeManagerRecentRuns = Array.Empty<OpenVisionRecipeBatchRunOption>();
        private string recipeManagerValidationReadStatus = string.Empty;
        private string pipelineFilterText = string.Empty;
        private bool showRecentBatchNgOnly;
        private bool showRecentBatchReviewQueueOnly;
        private string editRecipeName = string.Empty;
        private string pipelineEditName = string.Empty;
        private string selectedLlmToolTemplate = "Template Matching";
        private string llmInspectionGoalText = string.Empty;
        private string llmDetectionPointText = string.Empty;
        private string pinGapIntentRoiText = OpenVisionRecipePinGapIntentSkill.DefaultRoiSamplesText;
        private string darkBandGapIntentRoiText = OpenVisionRecipeDarkBandGapIntentSkill.DefaultRoiText;
        private string hybridReferencePoseText = string.Empty;
        private string hybridRelativeRoiText = string.Empty;
        private string hybridScoreMarginText = OpenVisionRecipeHybridRelativeRoiIntentSkill.DefaultScoreMargin.ToString(CultureInfo.InvariantCulture);
        private string hybridAngleMinimumText = OpenVisionRecipeHybridRelativeRoiIntentSkill.DefaultAngleMinimum.ToString(CultureInfo.InvariantCulture);
        private string hybridAngleMaximumText = OpenVisionRecipeHybridRelativeRoiIntentSkill.DefaultAngleMaximum.ToString(CultureInfo.InvariantCulture);
        private string hybridScaleRatioMinimumText = OpenVisionRecipeHybridRelativeRoiIntentSkill.DefaultScaleRatioMinimum.ToString(CultureInfo.InvariantCulture);
        private string hybridScaleRatioMaximumText = OpenVisionRecipeHybridRelativeRoiIntentSkill.DefaultScaleRatioMaximum.ToString(CultureInfo.InvariantCulture);
        private string hybridMinimumValidPixelRatioText = OpenVisionRecipeHybridRelativeRoiIntentSkill.DefaultMinimumValidPixelRatio.ToString(CultureInfo.InvariantCulture);
        private string pinGapIntentDistanceMinText = "0.40";
        private string pinGapIntentDistanceMaxText = "0.55";
        private string pinGapIntentRangeMaxText = "0.06";
        private string pinGapIntentScaleText = "0.006";
        private readonly IReadOnlyList<string> pinArrayGapPolarityOptions = new[]
        {
            OpenVisionRecipePinArrayGapIntentSkill.SupportedPinPolarity,
            "Bright"
        };
        private readonly IReadOnlyList<string> pinArrayGapMeasurementOptions = new[]
        {
            OpenVisionRecipePinArrayGapIntentSkill.SupportedMeasurementDefinition,
            "Center-to-center pitch"
        };
        private string pinArrayGapRoiText = string.Empty;
        private string pinArrayGapPolarityText = OpenVisionRecipePinArrayGapIntentSkill.SupportedPinPolarity;
        private string pinArrayGapMeasurementText = OpenVisionRecipePinArrayGapIntentSkill.SupportedMeasurementDefinition;
        private string pinArrayGapRangeMaxText = string.Empty;
        private string pinArrayGapDarkThresholdText = OpenVisionRecipePinArrayGapIntentSkill.DefaultDarkThreshold.ToString(CultureInfo.InvariantCulture);
        private string pinArrayGapMinDarkCoverageRatioText = OpenVisionRecipePinArrayGapIntentSkill.DefaultMinimumDarkCoverageRatio.ToString(CultureInfo.InvariantCulture);
        private string pinArrayGapMinPinWidthText = OpenVisionRecipePinArrayGapIntentSkill.DefaultMinimumPinWidth.ToString(CultureInfo.InvariantCulture);
        private string pinArrayGapMaxPinBreakWidthText = OpenVisionRecipePinArrayGapIntentSkill.DefaultMaximumPinBreakWidth.ToString(CultureInfo.InvariantCulture);
        private string pinArrayGapMinGapWidthText = OpenVisionRecipePinArrayGapIntentSkill.DefaultMinimumGapWidth.ToString(CultureInfo.InvariantCulture);
        private string blobCountIntentRoiText = "0,0,572,420";
        private string blobCountIntentThresholdText = "128";
        private string blobCountIntentMinCountText = "1";
        private string blobCountIntentMaxCountText = "99";
        private string blobCountIntentMinAreaText = "50";
        private string blobCountIntentMaxAreaText = "999999";
        private string contourCountIntentRoiText = "0,0,572,420";
        private string contourCountIntentThresholdText = "150";
        private string contourCountIntentMinCountText = "5";
        private string contourCountIntentMaxCountText = "5";
        private string contourCountIntentMinAreaText = "700";
        private string contourCountIntentMaxAreaText = "9000";
        private string matchingIntentSearchRoiText = "0,0,572,420";
        private string matchingIntentScoreMinText = "0.60";
        private string matchingIntentExpectedCountText = "1";
        private string featureMatchingIntentScoreMinText = "0.85";
        private string featureMatchingIntentRansacReprojThresholdText = "4";
        private string featureMatchingIntentAcceptanceScoreMinText = "80";
        private string edgeBasedIntentScoreMinText = "0.70";
        private string edgeBasedIntentSearchCountText = "1";
        private string edgeBasedIntentCannyLowText = "30";
        private string edgeBasedIntentCannyHighText = "90";
        private string edgeBasedIntentAcceptanceScoreMinText = "70";
        private string referenceDifferencePath2 = string.Empty;
        private string referenceDifferencePath3 = string.Empty;
        private string referenceDifferencePath4 = string.Empty;
        private string referenceDifferenceThresholdText = "35";
        private string referenceDifferenceMinimumAreaText = "80";
        private string referenceDifferenceMaximumAreaText = "20000";
        private string meanIntentRoiText = string.Empty;
        private string meanIntentTypeText = "Mean";
        private string meanIntentMinimumText = "185";
        private string meanIntentMaximumText = "220";
        private string llmPromptText = string.Empty;
        private IReadOnlyList<KeyValuePair<OpenVisionRecipePipelineStepPreview, string>> llmDraftReviewRows = Array.Empty<KeyValuePair<OpenVisionRecipePipelineStepPreview, string>>();
        private string validatedLlmDraftName = string.Empty;
        private string llmXmlDraftText = string.Empty;
        private string llmReferenceImagePath = string.Empty;
        private string llmXmlDraftValidationReport = string.Empty;
        private string llmXmlDraftDependencyReport = string.Empty;
        private string llmXmlDraftReviewReport = string.Empty;
        private string llmXmlDraftDiffReport = string.Empty;
        private string llmPromptCopyStatusText = string.Empty;
        private string llmBrowserAssistStatusText = string.Empty;
        private string llmReviewBundleCopyStatusText = string.Empty;
        private string llmXmlDraftPasteStatusText = string.Empty;
        private string locatorEvidencePacketPath = string.Empty;
        private string locatorEvidencePacketStatusText = string.Empty;
        private string locatorEvidenceReviewText = string.Empty;
        private BitmapSource locatorEvidenceOverlayImage;
        private OpenVisionRecipeLocatorRelativeBlobEvidencePacket loadedLocatorEvidencePacket;
        private string loadedLocatorEvidencePacketPath = string.Empty;
        private bool locatorEvidenceCompilationReady;
        private OpenVisionRecipeLocatorRelativeBlobReviewDecision loadedLocatorEvidenceReviewDecision;
        private string loadedLocatorEvidenceReviewDecisionPath = string.Empty;
        private string locatorEvidenceReviewDecisionPath = string.Empty;
        private string locatorEvidenceReviewDecisionStatusText = string.Empty;
        private string locatorEvidenceVisualCorrespondence = OpenVisionRecipeLocatorRelativeBlobReviewDecision.NotReviewed;
        private string locatorEvidenceReviewer = string.Empty;
        private string locatorEvidenceReviewNotes = string.Empty;
        private string operatorHandoffReportStatusText = string.Empty;
        private string selectedRecentBatchRunReviewCopyStatusText = string.Empty;
        private string pinArrayGapValidationStatusText = string.Empty;
        private bool isPinArrayGapValidationIdentityFrozen;
        private string newValidationSetName = "Local_Validation_Set";
        private string validationSetPendingNotes = string.Empty;
        private string validationSetPendingVariantId = string.Empty;
        private string validationSetPendingMetricName = string.Empty;
        private string validationSetPendingMetricMinimum = string.Empty;
        private string validationSetPendingMetricMaximum = string.Empty;
        private string statusText = string.Empty;
        private readonly OpenVisionRecipeValidationSetDocumentOwner validationSetDocumentOwner =
            new OpenVisionRecipeValidationSetDocumentOwner();
        private readonly OpenVisionRecipeValidationEvidenceOwner validationEvidenceOwner =
            new OpenVisionRecipeValidationEvidenceOwner();
        private readonly OpenVisionRecipePinArrayGapValidationIdentityOwner pinArrayGapValidationIdentityOwner =
            new OpenVisionRecipePinArrayGapValidationIdentityOwner();
        private readonly OpenVisionRecipeValidationSetSelectionOwner validationSetSelectionOwner;
        private readonly OpenVisionRecipeStepEditLoader stepEditLoader = new OpenVisionRecipeStepEditLoader();
        private OpenVisionWorkbenchPipelineViewModel workbenchPipeline;
        private readonly OpenVisionRecipeStepPreviewNavigationOwner stepPreviewNavigationOwner =
            new OpenVisionRecipeStepPreviewNavigationOwner();
        private readonly OpenVisionRecipePipelineExchangeUseCase pipelineExchangeUseCase = new OpenVisionRecipePipelineExchangeUseCase();
        private readonly OpenVisionRecipePipelineExchangeProjectionOwner pipelineExchangeProjectionOwner = new OpenVisionRecipePipelineExchangeProjectionOwner();
        private readonly OpenVisionRecipeReviewBundleDryRunProjectionOwner reviewBundleDryRunProjectionOwner = new OpenVisionRecipeReviewBundleDryRunProjectionOwner();
        private readonly OpenVisionRecipeLlmDraftReviewOwner llmDraftReviewOwner = new OpenVisionRecipeLlmDraftReviewOwner();
        private readonly OpenVisionRecipeRunHistoryOrchestrationOwner runHistoryOrchestrationOwner = new OpenVisionRecipeRunHistoryOrchestrationOwner();
        private readonly OpenVisionRecipePipelineLifecycleUseCase pipelineLifecycleUseCase = new OpenVisionRecipePipelineLifecycleUseCase();
        private readonly OpenVisionRecipePipelineLifecycleProjectionOwner pipelineLifecycleProjectionOwner;
        private readonly OpenVisionRecipeWorkspaceUseCase recipeWorkspaceUseCase = new OpenVisionRecipeWorkspaceUseCase();
        private readonly OpenVisionRecipeQualifiedSnapshotController qualifiedSnapshotController;
        private readonly Func<string, string, string, bool> confirmQualifiedSnapshotLifecycle;
        private readonly Func<string, bool> openQualifiedSnapshotEvidence;
        private OpenVisionRecipeReviewBundleInspection loadedReviewBundleInspection;
        private bool llmXmlDraftImportReady;
        private bool isGuidedSetupDraftStale;
        private bool isRefreshingOptions;
        private bool isSelectingRecipe;
        private long mainRecipeOpenVersion;
        private bool isSwitchingRecipe;
        private bool hasRecipeSaveFailure;
        private string saveActionKey = string.Empty;
        private string transitionActionKey = string.Empty;
        private string transitionActionName = string.Empty;
        private bool isRecipeManagerDetailContextActive;
        private string recipeManagerSelectedRecipeName = string.Empty;
        private string recipeManagerSelectedPipelineName = string.Empty;
        private IReadOnlyList<string> recipeManagerSelectedPipelineOptions = Array.Empty<string>();
        private IReadOnlyList<OpenVisionRecipePipelineOption> recipeManagerPipelineOptions = Array.Empty<OpenVisionRecipePipelineOption>();
        private OpenVisionRecipePipelineOption recipeManagerSelectedPipelineOption;
        private string recipeManagerPipelineEditName = string.Empty;
        private bool isOpeningRecipeManagerWork;
        private OpenVisionRecipeManagerSummary recipeManagerSelectedSummary = OpenVisionRecipeManagerSummary.Empty;
        private OpenVisionRecipePipelineOption selectedPipelineOption;
        private OpenVisionRecipeSampleOption selectedSampleOption;
        private OpenVisionRecipePairSampleRunSummary selectedPairSampleResult;
        private OpenVisionRecipeManagerSummary selectedRecipeSummary = OpenVisionRecipeManagerSummary.Empty;

        #endregion

        #region Constructors

        internal OpenVisionShellHostRecipeCommandSurface(
            Func<string> currentRecipeProvider,
            Action<string> switchRecipe,
            Action refreshAfterSwitch,
            Func<string, bool> confirmDeleteRecipe = null,
            Func<string, string, bool> confirmDeletePipeline = null,
            Func<string> selectImportPipelineXmlPath = null,
            Func<string, string> selectExportPipelineXmlPath = null,
            Func<string, string> selectExportReviewBundlePath = null,
            Func<string, OpenVisionRecipeLayerCard> layerCardProvider = null,
            Func<string, bool> navigateLayer = null,
            Func<string, string, bool> loadImageIntoLayer = null,
            Action<VISION_MENU> selectStepTool = null,
            Func<bool> commitSelectedStepEdit = null,
            Action openLlmXmlReview = null,
            Func<string, IReadOnlyList<string>> selectValidationSetImagePaths = null,
            Func<string, string> selectValidationSetFolderPath = null,
            Func<string, string> selectValidationSetReplacementImagePath = null,
            Func<string, bool> confirmDeleteValidationSet = null,
            Action openPipelineReview = null,
            Func<OpenVisionRecipeRunEvidence, bool> openSelectedBatchRunEvidence = null,
            Action openPinArrayGapValidationRuns = null,
            Func<OpenVisionRecipePendingEditRequest, OpenVisionRecipePendingEditDecision> decidePendingEdit = null,
            Func<string, VisionPipeline, OpenVisionRecipeRoundTripValidationResult> validateStepEditRoundTrip = null,
            Action<string, VisionPipeline> saveStepEditPipeline = null,
            OpenVisionRecipeQualifiedSnapshotController qualifiedSnapshotController = null,
            Func<string, string, string, bool> confirmQualifiedSnapshotLifecycle = null,
            Func<string, bool> openQualifiedSnapshotEvidence = null,
            Action openPipelineXmlSteps = null,
            Func<bool> saveRecipe = null,
            Func<Task> waitForRecipeSwitchCompletion = null,
            Func<string> selectLocatorEvidencePacketPath = null,
            Func<string> selectLocatorEvidenceReviewDecisionPath = null,
            Action<string> copyTextToClipboard = null,
            Func<bool> clipboardContainsText = null,
            Func<string> readClipboardText = null,
            Func<Task> yieldToUi = null,
            Action flushUi = null,
            Action closeRecipeManager = null,
            Action openRecipeManagerStepSettings = null,
            Action openRecipeManagerValidationDetail = null,
            Action restoreRecipeManagerOpenToggle = null,
            Action restoreRecipeManagerAdvancedReviewToggle = null,
            Action<string> openMainRecipeWork = null,
            Func<string, bool> saveRuntimeRecipeCopy = null,
            Func<string> recipeDescriptionProvider = null,
            Action prepareRecipeSave = null,
            Func<long> savedRevisionProvider = null)
        {
            this.currentRecipeProvider = currentRecipeProvider ?? throw new ArgumentNullException(nameof(currentRecipeProvider));
            this.switchRecipe = switchRecipe ?? throw new ArgumentNullException(nameof(switchRecipe));
            this.saveRuntimeRecipeCopy = saveRuntimeRecipeCopy;
            this.recipeDescriptionProvider = recipeDescriptionProvider ?? (() => string.Empty);
            this.prepareRecipeSave = prepareRecipeSave ?? (() => { });
            this.savedRevisionProvider = savedRevisionProvider ?? (() => 0);
            this.refreshAfterSwitch = refreshAfterSwitch ?? throw new ArgumentNullException(nameof(refreshAfterSwitch));
            validationSetSelectionOwner = new OpenVisionRecipeValidationSetSelectionOwner(validationSetDocumentOwner);
            this.waitForRecipeSwitchCompletion = waitForRecipeSwitchCompletion ?? (() => Task.CompletedTask);
            this.confirmDeleteRecipe = confirmDeleteRecipe ?? (_ => true);
            this.confirmDeletePipeline = confirmDeletePipeline ?? ((_, _) => true);
            this.selectImportPipelineXmlPath = selectImportPipelineXmlPath ?? (() => string.Empty);
            this.selectLocatorEvidencePacketPath = selectLocatorEvidencePacketPath ?? (() => string.Empty);
            this.selectLocatorEvidenceReviewDecisionPath = selectLocatorEvidenceReviewDecisionPath ?? (() => string.Empty);
            this.copyTextToClipboard = copyTextToClipboard ?? (_ => throw new InvalidOperationException("Clipboard callback is not configured."));
            this.clipboardContainsText = clipboardContainsText ?? (() => false);
            this.readClipboardText = readClipboardText ?? (() => string.Empty);
            this.yieldToUi = yieldToUi ?? (() => Task.CompletedTask);
            this.flushUi = flushUi ?? (() => { });
            this.selectExportPipelineXmlPath = selectExportPipelineXmlPath ?? (_ => string.Empty);
            this.selectExportReviewBundlePath = selectExportReviewBundlePath ?? (_ => string.Empty);
            this.selectValidationSetImagePaths = selectValidationSetImagePaths ?? (_ => Array.Empty<string>());
            this.selectValidationSetFolderPath = selectValidationSetFolderPath ?? (_ => string.Empty);
            this.selectValidationSetReplacementImagePath = selectValidationSetReplacementImagePath ?? (_ => string.Empty);
            this.confirmDeleteValidationSet = confirmDeleteValidationSet ?? (_ => true);
            this.openLlmXmlReview = openLlmXmlReview ?? (() => { });
            this.openPipelineReview = openPipelineReview ?? (() => { });
            this.layerCardProvider = layerCardProvider ?? OpenVisionRecipeLayerCard.CreateMissing;
            this.navigateLayer = navigateLayer ?? (_ => false);
            this.loadImageIntoLayer = loadImageIntoLayer ?? ((_, _) => false);
            this.openSelectedBatchRunEvidence = openSelectedBatchRunEvidence ?? (_ => false);
            this.openPinArrayGapValidationRuns = openPinArrayGapValidationRuns ?? (() => { });
            this.openPipelineXmlSteps = openPipelineXmlSteps ?? (() => { });
            this.closeRecipeManager = closeRecipeManager ?? (() => { });
            this.openRecipeManagerStepSettings = openRecipeManagerStepSettings ?? (() => { });
            this.openRecipeManagerValidationDetail = openRecipeManagerValidationDetail ?? (() => { });
            this.openMainRecipeWork = openMainRecipeWork ?? (_ => { });
            this.restoreRecipeManagerOpenToggle = restoreRecipeManagerOpenToggle ?? (() => { });
            this.restoreRecipeManagerAdvancedReviewToggle = restoreRecipeManagerAdvancedReviewToggle ?? (() => { });
            this.qualifiedSnapshotController =
                qualifiedSnapshotController
                ?? new OpenVisionRecipeQualifiedSnapshotController();
            this.confirmQualifiedSnapshotLifecycle =
                confirmQualifiedSnapshotLifecycle ?? ((_, _, _) => false);
            this.openQualifiedSnapshotEvidence =
                openQualifiedSnapshotEvidence ?? (_ => false);
            this.selectStepTool = selectStepTool;
            this.commitSelectedStepEdit = commitSelectedStepEdit ?? (() => true);
            this.saveRecipe = saveRecipe ?? (() => false);
            stepEditApplyOwner = new OpenVisionRecipeStepEditApplyOwner(
                validateStepEditRoundTrip,
                saveStepEditPipeline);
            stepEditApplyProjectionOwner = new OpenVisionRecipeStepEditApplyProjectionOwner();
            pipelineLifecycleProjectionOwner = new OpenVisionRecipePipelineLifecycleProjectionOwner();
            workspaceLifecycleProjectionOwner = new OpenVisionRecipeWorkspaceLifecycleProjectionOwner();
            recipeManagerSummaryProjectionOwner = new OpenVisionRecipeManagerSummaryProjectionOwner();
            recipePipelineOptionProjectionOwner = new OpenVisionRecipePipelineOptionProjectionOwner();
            pendingEditTransitionController = new OpenVisionRecipePendingEditTransitionController(
                decidePendingEdit ?? (_ => OpenVisionRecipePendingEditDecision.Cancel),
                () => workbenchPipeline == null ? TryApplySelectedStepParameters() : TrySaveSelectedRecipe(),
                DiscardSelectedStepEdit);
            selectedStepEditSession.PropertyChanged += OnSelectedStepEditSessionPropertyChanged;
            executionSession.PropertyChanging += OnExecutionSessionPropertyChanging;
            executionSession.PropertyChanged += OnExecutionSessionPropertyChanged;
            executionSession.BatchRunSaved += OnExecutionBatchRunSaved;
            executionSession.CommandStateChanged += OnExecutionCommandStateChanged;
            selectedValidationSuiteScopeOption = validationSuiteScopeOptions.FirstOrDefault();
            executionSession.SetStatus(OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.Initialize.SelectASuiteScopeThen"));
            SetLlmXmlDraftDependencyPlaceholder(OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.Initialize.PasteOrLoadAnXML"));
            LocatorEvidencePacketStatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.Initialize.SelectAnEvidencePacketTo");
            LocatorEvidenceReviewText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.Initialize.WaitingLoadAHashVerified");
            LocatorEvidenceReviewDecisionStatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.Initialize.WaitingLoadAnEvidencePacket");
            LlmBrowserAssistStatusText = CreateLlmBrowserAssistReadyText();

            CreateRecipeCommand = new RelayCommand(CreateRecipe);
            CreateNamedRecipeCommand = new RelayCommand(CreateNamedRecipe, CanCreateNamedRecipe);
            DuplicateRecipeCommand = new RelayCommand(DuplicateSelectedRecipe, CanDuplicateSelectedRecipe);
            RenameRecipeCommand = new RelayCommand(RenameSelectedRecipe, CanRenameSelectedRecipe);
            DeleteRecipeCommand = new RelayCommand(DeleteSelectedRecipe, CanDeleteSelectedRecipe);
            CancelRecipeNameEditCommand = new RelayCommand(() => EditRecipeName = RecipeManagerSelectedRecipeName);
            ManageBrowsedPipelineCommand = new RelayCommand<string>(ManageBrowsedPipeline, CanManageBrowsedPipeline);
            CancelPipelineNameEditCommand = new RelayCommand(() => RecipeManagerPipelineEditName = RecipeManagerSelectedPipelineName);
            OpenMainRecentRecipeCommand = new RelayCommand<string>(async name => { InvalidateCommandFileStateCache(); if (CanOpenMainRecentRecipe(name)) { await SelectRecipeAsync(name); } }, CanOpenMainRecentRecipe);
            SaveRecipeCommand = new RelayCommand(SaveSelectedRecipe, CanUseSelectedRecipe);
            ImportPipelineXmlCommand = new RelayCommand(ImportPipelineXml, CanUseSelectedRecipe);
            ExportPipelineXmlCommand = new RelayCommand(ExportActivePipelineXml, CanUseSelectedRecipe);
            ExportRecipeReviewBundleCommand = new RelayCommand(ExportActivePipelineReviewBundle, CanUseSelectedRecipe);
            ImportBrowsedPipelineXmlCommand = new RelayCommand(ImportBrowsedPipelineXml, CanUseBrowsedRecipe);
            ExportBrowsedPipelineXmlCommand = new RelayCommand(ExportBrowsedPipelineXml, CanExportBrowsedInspection);
            ExportBrowsedReviewBundleCommand = new RelayCommand(ExportBrowsedReviewBundle, CanExportBrowsedInspection);
            DuplicateFromSampleCommand = new RelayCommand(DuplicatePipelineFromSample, CanDuplicatePipelineFromSample);
            ActivatePipelineCommand = new RelayCommand(ActivateSelectedPipeline, CanUseSelectedPipeline);
            DuplicatePipelineCommand = new RelayCommand(DuplicateSelectedPipeline, CanUseSelectedPipeline);
            RenamePipelineCommand = new RelayCommand(RenameSelectedPipeline, CanRenameSelectedPipeline);
            DeletePipelineCommand = new RelayCommand(DeleteSelectedPipeline, CanDeleteSelectedPipeline);
            LoadLlmXmlDraftCommand = new RelayCommand(LoadLlmXmlDraft, CanUseSelectedRecipe);
            LoadLocatorEvidencePacketCommand = new RelayCommand(LoadLocatorEvidencePacket, CanUseSelectedRecipe);
            LoadLocatorEvidenceReviewDecisionCommand = new RelayCommand(LoadLocatorEvidenceReviewDecision, CanUseSelectedRecipe);
            ApproveLocatorEvidenceReviewDecisionCommand = new RelayCommand(ApproveLocatorEvidenceReviewDecision, CanRecordLocatorEvidenceReviewDecision);
            RejectLocatorEvidenceReviewDecisionCommand = new RelayCommand(RejectLocatorEvidenceReviewDecision, CanRecordLocatorEvidenceReviewDecision);
            RequestLocatorEvidenceReplacementCommand = new RelayCommand(RequestLocatorEvidenceReplacement, CanRecordLocatorEvidenceReviewDecision);
            CompileLocatorEvidencePacketCommand = new RelayCommand(CompileLocatorEvidencePacket, CanCompileLocatorEvidencePacket);
            ValidateLlmXmlDraftCommand = new RelayCommand(ValidateLlmXmlDraft, CanUseLlmXmlDraft);
            ImportLlmXmlDraftCommand = new RelayCommand(ImportLlmXmlDraft, CanImportLlmXmlDraft);
            CopyLlmPromptCommand = new RelayCommand(CopyLlmPrompt, CanCopyLlmPrompt);
            CopyLlmReviewBundleCommand = new RelayCommand(CopyLlmReviewBundle, CanCopyLlmReviewBundle);
            PasteLlmXmlDraftFromClipboardCommand = new RelayCommand(PasteLlmXmlDraftFromClipboard);
            UseSelectedSampleReferenceCommand = new RelayCommand(UseSelectedSampleReference, CanUseSelectedSampleReference);
            SuggestPinGapIntentRoiSamplesCommand = new RelayCommand(SuggestPinGapIntentRoiSamples, CanSuggestPinGapIntentRoiSamples);
            RunSelectedSampleCheckCommand = new RelayCommand(RunSelectedSampleCheck, CanRunSelectedSampleCheck);
            RunSelectedSamplePairCheckCommand = new RelayCommand(RunSelectedSamplePairCheck, CanRunSelectedSamplePairCheck);
            RunCatalogBenchmarkCommand = new RelayCommand(RunCatalogBenchmark, CanRunCatalogBenchmark);
            RunValidationSuiteCommand = new RelayCommand(RunValidationSuite, CanRunValidationSuite);
            StopValidationSuiteCommand = new RelayCommand(RequestValidationSuiteStop, CanStopValidationSuite);
            RerunCorrectedOutputCommand = new RelayCommand(
                RerunCorrectedOutput,
                CanRerunCorrectedOutput);
            CreateValidationSetFromSelectedPairCommand = new RelayCommand(
                CreateValidationSetFromSelectedPair,
                CanCreateValidationSetFromSelectedPair);
            CreateValidationSetCommand = new RelayCommand(CreateValidationSet, CanCreateValidationSet);
            DeleteValidationSetCommand = new RelayCommand(DeleteValidationSet, CanDeleteValidationSet);
            AddValidationSetOkImagesCommand = new RelayCommand(
                () => AddValidationSetImages(OpenVisionRecipeValidationSetImage.ExpectedOk),
                CanAddValidationSetImages);
            AddValidationSetNgImagesCommand = new RelayCommand(
                () => AddValidationSetImages(OpenVisionRecipeValidationSetImage.ExpectedNg),
                CanAddValidationSetImages);
            AddValidationSetOkFolderCommand = new RelayCommand(
                () => AddValidationSetFolder(OpenVisionRecipeValidationSetImage.ExpectedOk),
                CanAddValidationSetImages);
            AddValidationSetNgFolderCommand = new RelayCommand(
                () => AddValidationSetFolder(OpenVisionRecipeValidationSetImage.ExpectedNg),
                CanAddValidationSetImages);
            RepairValidationSetImagePathCommand = new RelayCommand(
                RepairValidationSetImagePath,
                CanRepairValidationSetImagePath);
            RemoveValidationSetImageCommand = new RelayCommand(RemoveValidationSetImage, CanRemoveValidationSetImage);
            ApplyValidationSetVariantContractCommand = new RelayCommand(
                ApplyValidationSetVariantContract,
                CanApplyValidationSetVariantContract);
            ResetValidationSetVariantContractCommand = new RelayCommand(
                ResetValidationSetVariantContract,
                CanApplyValidationSetVariantContract);
            SelectPairSampleResultCommand = new RelayCommand<OpenVisionRecipePairSampleRunSummary>(
                SelectPairSampleResult,
                CanSelectPairSampleResult);
            BuildLlmPromptCommand = new RelayCommand(BuildLlmPrompt, CanUseSelectedRecipe);
            CreateLlmTemplateXmlDraftCommand = new RelayCommand(CreateLlmTemplateXmlDraft, CanUseSelectedRecipe);
            CreateGuidedSetupStarterXmlCommand = new RelayCommand(CreateGuidedSetupStarterXml, CanCreateGuidedSetupStarterXml);
            CreatePinGapIntentXmlDraftCommand = new RelayCommand(CreatePinGapIntentXmlDraft, CanUseSelectedRecipe);
            CreateBlobCountIntentXmlDraftCommand = new RelayCommand(CreateBlobCountIntentXmlDraft, CanUseSelectedRecipe);
            CreateContourCountIntentXmlDraftCommand = new RelayCommand(CreateContourCountIntentXmlDraft, CanUseSelectedRecipe);
            RefreshLlmDraftReviewCommand = new RelayCommand(RefreshLlmDraftReview, CanUseLlmXmlDraft);
            NavigateSelectedStepInputLayerCommand = new RelayCommand(NavigateSelectedStepInputLayer, CanNavigateSelectedStepInputLayer);
            NavigateSelectedStepOutputLayerCommand = new RelayCommand(NavigateSelectedStepOutputLayer, CanNavigateSelectedStepOutputLayer);
            FocusSelectedRunFailureStepCommand = new RelayCommand(FocusSelectedRunFailureStep, CanFocusSelectedRunFailureStep);
            LoadSelectedRunSampleImageToInputLayerCommand = new RelayCommand(LoadSelectedRunSampleImageToInputLayer, CanLoadSelectedRunSampleImageToInputLayer);
            PrepareSelectedRunFailureCorrectionCommand = new RelayCommand(
                PrepareSelectedRunFailureCorrection,
                CanPrepareSelectedRunFailureCorrection);
            OpenSelectedRecentBatchRunEvidenceCommand = new RelayCommand(OpenSelectedRecentBatchRunEvidence, CanOpenSelectedRecentBatchRunEvidence);
            FreezePinArrayGapValidationIdentityCommand = new RelayCommand(
                FreezePinArrayGapValidationIdentity,
                CanFreezePinArrayGapValidationIdentity);
            OpenPinArrayGapValidationRunsCommand = new RelayCommand(
                OpenPinArrayGapValidationRuns,
                CanOpenPinArrayGapValidationRuns);
            SelectPreviousPipelinePreviewStepCommand = new RelayCommand(SelectPreviousPipelinePreviewStep, CanSelectPreviousPipelinePreviewStep);
            SelectNextPipelinePreviewStepCommand = new RelayCommand(SelectNextPipelinePreviewStep, CanSelectNextPipelinePreviewStep);
            OpenSelectedStepToolCommand = new RelayCommand(OpenSelectedStepTool, CanOpenSelectedStepTool);
            LoadSelectedStepParametersCommand = new RelayCommand(LoadSelectedStepParameters, CanLoadSelectedStepParameters);
            ResetSelectedStepDisplayDefaultsCommand = new RelayCommand(
                ResetSelectedStepDisplayDefaults,
                CanResetSelectedStepDisplayDefaults);
            ApplySelectedStepParametersCommand = new RelayCommand(ApplySelectedStepParameters, CanApplySelectedStepParameters);
            MarkSelectedStepEditDirtyCommand = new RelayCommand(
                MarkSelectedStepEditDirty,
                CanApplySelectedStepParameters);
            CopyOperatorHandoffReportCommand = new RelayCommand(CopyOperatorHandoffReport, CanCopyOperatorHandoffReport);
            CopySelectedRecentBatchRunReviewCommand = new RelayCommand(CopySelectedRecentBatchRunReview, CanCopySelectedRecentBatchRunReview);
            RunRecipeGuidedNextActionCommand = new RelayCommand(RunRecipeGuidedNextAction, CanRunRecipeGuidedNextAction);
            OpenPipelineReviewCommand = new RelayCommand(this.openPipelineReview, CanUseSelectedRecipe);
            OpenMainRecipeWorkCommand = new RelayCommand<string>(section => OpenMainRecipeWork(section), CanOpenMainRecipeWork);
            ApplyRecipeManagerSelectionToMainCommand = new RelayCommand(
                ApplyRecipeManagerSelectionToMain,
                CanApplyRecipeManagerSelectionToMain);
            OpenRecipeManagerStepSettingsCommand = new RelayCommand<OpenVisionRecipePipelineStepPreview>(
                OpenRecipeManagerStepSettings,
                CanOpenRecipeManagerStepSettings);
            OpenRecipeManagerValidationDetailCommand = new RelayCommand(
                OpenRecipeManagerValidationDetail,
                CanOpenRecipeManagerValidationDetail);
            RefreshRecipeManagerOptionsCommand = new RelayCommand(RefreshOptions);
            HandleRecipeManagerCloseCommand = new RelayCommand<bool>(HandleRecipeManagerClose);
            HandleRecipeAdvancedReviewToggleCommand = new RelayCommand<bool>(HandleRecipeAdvancedReviewToggle);
            InitializeQualifiedSnapshotCommands();
            RefreshSampleOptions();
            RefreshOptions();
            RefreshQualifiedSnapshotOptions();
        }

        #endregion

        internal event EventHandler<string> MainRecipeOpened = delegate { };

        #region Binding Properties

        public IReadOnlyList<string> RecipeOptions
        {
            get => recipeOptions;
            private set
            {
                if (SetProperty(ref recipeOptions, value ?? Array.Empty<string>()))
                {
                    OnPropertyChanged(nameof(RecipeLibrarySummaryText));
                }
            }
        }

        public IReadOnlyList<string> FilteredRecipeOptions
        {
            get => filteredRecipeOptions;
            private set
            {
                if (SetProperty(ref filteredRecipeOptions, value ?? Array.Empty<string>()))
                {
                    OnPropertyChanged(nameof(RecipeLibrarySummaryText));
                }
            }
        }

        public IReadOnlyList<OpenVisionRecipePipelineOption> PipelineOptions
        {
            get => pipelineOptions;
            private set
            {
                if (SetProperty(ref pipelineOptions, value ?? Array.Empty<OpenVisionRecipePipelineOption>()))
                {
                    OnPropertyChanged(nameof(PipelineListSummaryText));
                    ApplyPipelineFilter();
                }
            }
        }

        public IReadOnlyList<OpenVisionRecipePipelineOption> FilteredPipelineOptions
        {
            get => filteredPipelineOptions;
            private set
            {
                if (SetProperty(ref filteredPipelineOptions, value ?? Array.Empty<OpenVisionRecipePipelineOption>()))
                {
                    OnPropertyChanged(nameof(PipelineListSummaryText));
                }
            }
        }

        public IReadOnlyList<OpenVisionRecipeSampleOption> SampleOptions
        {
            get => sampleOptions;
            private set => SetProperty(ref sampleOptions, value ?? Array.Empty<OpenVisionRecipeSampleOption>());
        }

        public IReadOnlyList<OpenVisionRecipeValidationSuiteScopeOption> ValidationSuiteScopeOptions => validationSuiteScopeOptions;

        public OpenVisionRecipeValidationSuiteScopeOption SelectedValidationSuiteScopeOption
        {
            get => selectedValidationSuiteScopeOption;
            set
            {
                if (SetProperty(ref selectedValidationSuiteScopeOption, value ?? validationSuiteScopeOptions.FirstOrDefault()))
                {
                    OnPropertyChanged(nameof(IsLocalValidationSetSelected));
                    OnPropertyChanged(nameof(ValidationSuiteSummaryText));
                    NotifyValidationSetEvidenceChanged();
                    NotifyQualifiedSnapshotContextChanged();
                    RefreshCommandState();
                }
            }
        }

        public bool IsLocalValidationSetSelected => string.Equals(
            SelectedValidationSuiteScopeOption?.Key,
            OpenVisionRecipeValidationSuiteScopeOption.LocalValidationSetKey,
            StringComparison.OrdinalIgnoreCase);

        public IReadOnlyList<OpenVisionRecipeValidationSetOption> ValidationSetOptions
        {
            get => validationSetSelectionOwner.Options;
        }

        public OpenVisionRecipeValidationSetOption SelectedValidationSetOption
        {
            get => validationSetSelectionOwner.Selected;
            set
            {
                if (validationSetSelectionOwner.SelectSet(value))
                {
                    InvalidateCommandFileStateCache();
                    RefreshValidationSetImageRows();
                    OnPropertyChanged(nameof(SelectedValidationSetOption));
                    OnPropertyChanged(nameof(ValidationSetSelectionSummaryText));
                    OnPropertyChanged(nameof(ValidationSuiteSummaryText));
                    NotifyValidationSetEvidenceChanged();
                    RefreshCommandState();
                }
            }
        }

        public OpenVisionRecipeValidationSetOption PinArrayGapTrainValidationSetOption
        {
            get => validationSetSelectionOwner.Train;
            set
            {
                if (validationSetSelectionOwner.SelectTrain(value))
                {
                    OnPropertyChanged(nameof(PinArrayGapTrainValidationSetOption));
                    RefreshPinArrayGapValidationIdentityState();
                    RefreshCommandState();
                }
            }
        }

        public OpenVisionRecipeValidationSetOption PinArrayGapValidationValidationSetOption
        {
            get => validationSetSelectionOwner.Validation;
            set
            {
                if (validationSetSelectionOwner.SelectValidation(value))
                {
                    OnPropertyChanged(nameof(PinArrayGapValidationValidationSetOption));
                    RefreshPinArrayGapValidationIdentityState();
                    RefreshCommandState();
                }
            }
        }

        public OpenVisionRecipeValidationSetOption PinArrayGapTestValidationSetOption
        {
            get => validationSetSelectionOwner.Test;
            set
            {
                if (validationSetSelectionOwner.SelectTest(value))
                {
                    OnPropertyChanged(nameof(PinArrayGapTestValidationSetOption));
                    RefreshPinArrayGapValidationIdentityState();
                    RefreshCommandState();
                }
            }
        }

        public string PinArrayGapValidationStatusText
        {
            get => string.IsNullOrWhiteSpace(pinArrayGapValidationStatusText)
                ? OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.PinArrayGapValidationStatusText.PHASENOTFROZENSelectA")
                : pinArrayGapValidationStatusText;
            private set => SetProperty(ref pinArrayGapValidationStatusText, value ?? string.Empty);
        }

        public bool IsPinArrayGapValidationIdentityFrozen
        {
            get => isPinArrayGapValidationIdentityFrozen;
            private set => SetProperty(ref isPinArrayGapValidationIdentityFrozen, value);
        }

        public IReadOnlyList<OpenVisionRecipeValidationSetImageRow> ValidationSetImageRows
        {
            get => validationSetSelectionOwner.ImageRows;
        }

        public OpenVisionRecipeValidationSetImageRow SelectedValidationSetImageRow
        {
            get => validationSetSelectionOwner.SelectedImage;
            set
            {
                if (validationSetSelectionOwner.SelectImage(value))
                {
                    OnPropertyChanged(nameof(SelectedValidationSetImageRow));
                    LoadSelectedValidationVariantContract();
                    RefreshCommandState();
                }
            }
        }

        public string NewValidationSetName
        {
            get => newValidationSetName;
            set
            {
                if (SetProperty(ref newValidationSetName, value ?? string.Empty))
                {
                    RefreshCommandState();
                }
            }
        }

        public string ValidationSetPendingNotes
        {
            get => validationSetPendingNotes;
            set => SetProperty(ref validationSetPendingNotes, value ?? string.Empty);
        }

        public IReadOnlyList<OpenVisionRecipeBatchRunOption> RecentBatchRunOptions
        {
            get => recentBatchRunOptions;
            private set => SetProperty(ref recentBatchRunOptions, value ?? Array.Empty<OpenVisionRecipeBatchRunOption>());
        }

        public IReadOnlyList<OpenVisionRecipeBatchSampleResultOption> FilteredRecentBatchRunSampleResults =>
            OpenVisionRecipeRunHistoryPresenter.BuildFilteredSampleResults(
                SelectedRecentBatchRunOption,
                ShowRecentBatchNgOnly,
                ShowRecentBatchReviewQueueOnly);

        public bool ShowRecentBatchNgOnly
        {
            get => showRecentBatchNgOnly;
            set
            {
                if (SetProperty(ref showRecentBatchNgOnly, value))
                {
                    if (value && showRecentBatchReviewQueueOnly)
                    {
                        showRecentBatchReviewQueueOnly = false;
                        OnPropertyChanged(nameof(ShowRecentBatchReviewQueueOnly));
                    }

                    SelectedRecentBatchSampleResultOption = OpenVisionRecipeRunHistoryPresenter.SelectDefaultBatchSampleResult(
                        SelectedRecentBatchRunOption,
                        ShowRecentBatchNgOnly,
                        ShowRecentBatchReviewQueueOnly);
                    OnPropertyChanged(nameof(FilteredRecentBatchRunSampleResults));
                    OnPropertyChanged(nameof(RecentBatchRunNgOnlyText));
                    OnPropertyChanged(nameof(RecentBatchRunNgFilterSummaryText));
                    OnPropertyChanged(nameof(RecentBatchRunReviewQueueSummaryText));
                    OnPropertyChanged(nameof(SelectedRecentBatchRunReviewText));
                    CommandManager.InvalidateRequerySuggested();
                }
            }
        }

        public bool ShowRecentBatchReviewQueueOnly
        {
            get => showRecentBatchReviewQueueOnly;
            set
            {
                if (SetProperty(ref showRecentBatchReviewQueueOnly, value))
                {
                    if (value && showRecentBatchNgOnly)
                    {
                        showRecentBatchNgOnly = false;
                        OnPropertyChanged(nameof(ShowRecentBatchNgOnly));
                    }

                    SelectedRecentBatchSampleResultOption = OpenVisionRecipeRunHistoryPresenter.SelectDefaultBatchSampleResult(
                        SelectedRecentBatchRunOption,
                        ShowRecentBatchNgOnly,
                        ShowRecentBatchReviewQueueOnly);
                    OnPropertyChanged(nameof(FilteredRecentBatchRunSampleResults));
                    OnPropertyChanged(nameof(RecentBatchRunNgFilterSummaryText));
                    OnPropertyChanged(nameof(RecentBatchRunReviewQueueSummaryText));
                    OnPropertyChanged(nameof(SelectedRecentBatchRunReviewText));
                    CommandManager.InvalidateRequerySuggested();
                }
            }
        }

        public IReadOnlyList<OpenVisionRecipeBatchRunOption> BenchmarkBaselineRunOptions
        {
            get => benchmarkBaselineRunOptions;
            private set => SetProperty(ref benchmarkBaselineRunOptions, value ?? Array.Empty<OpenVisionRecipeBatchRunOption>());
        }

        public IReadOnlyList<OpenVisionRecipeBatchRunComparisonRow> RecentBatchRunComparisonRows
        {
            get => recentBatchRunComparisonRows;
            private set
            {
                if (SetProperty(ref recentBatchRunComparisonRows, value ?? Array.Empty<OpenVisionRecipeBatchRunComparisonRow>()))
                {
                    OnPropertyChanged(nameof(RecentBatchRunComparisonSummaryText));
                }
            }
        }

        public IReadOnlyList<OpenVisionRecipeSampleMatrixRow> SampleMatrixRows
        {
            get => sampleMatrixRows;
            private set
            {
                if (SetProperty(ref sampleMatrixRows, value ?? Array.Empty<OpenVisionRecipeSampleMatrixRow>()))
                {
                    OnPropertyChanged(nameof(SampleMatrixSummaryText));
                }
            }
        }

        public OpenVisionRecipeSampleMatrixRow SelectedSampleMatrixRow
        {
            get => selectedSampleMatrixRow;
            set
            {
                if (SetProperty(ref selectedSampleMatrixRow, value))
                {
                    if (!string.IsNullOrWhiteSpace(value?.FailedStep))
                    {
                        SelectedPipelinePreviewStep = FindPipelinePreviewStep(value.FailedStep);
                    }

                    OnPropertyChanged(nameof(SelectedSampleMatrixReviewText));
                    OnPropertyChanged(nameof(OperatorDecisionEvidenceText));
                    OnPropertyChanged(nameof(FailureReviewText));
                    OnPropertyChanged(nameof(PipelineSelectedStepOperatorContextText));
                }
            }
        }

        public IReadOnlyList<OpenVisionRecipeDependencyReviewRow> LlmXmlDraftDependencyRows
        {
            get => llmXmlDraftDependencyRows;
            private set => SetProperty(ref llmXmlDraftDependencyRows, value ?? Array.Empty<OpenVisionRecipeDependencyReviewRow>());
        }

        public OpenVisionRecipeBatchRunOption SelectedRecentBatchRunOption
        {
            get => selectedRecentBatchRunOption;
            set
            {
                if (SetProperty(ref selectedRecentBatchRunOption, value))
                {
                    SelectedRecentBatchSampleResultOption = OpenVisionRecipeRunHistoryPresenter.SelectDefaultBatchSampleResult(
                        value,
                        ShowRecentBatchNgOnly,
                        ShowRecentBatchReviewQueueOnly);
                    RefreshBenchmarkBaselineRunOptions();
                    RefreshRecentBatchRunComparison();
                    SelectedRecentBatchRunReviewCopyStatusText = string.Empty;
                    OnPropertyChanged(nameof(FilteredRecentBatchRunSampleResults));
                    OnPropertyChanged(nameof(RecentBatchRunNgFilterSummaryText));
                    OnPropertyChanged(nameof(RecentBatchRunReviewQueueSummaryText));
                    OnPropertyChanged(nameof(SelectedRecentBatchRunReviewText));
                    OnPropertyChanged(nameof(OperatorDecisionEvidenceText));
                    OnPropertyChanged(nameof(FailureReviewText));
                    OnPropertyChanged(nameof(PipelineSelectedStepOperatorContextText));
                    if (!isRefreshingOptions)
                    {
                        OnPropertyChanged(nameof(CorrectedOutputRerunText));
                        OnPropertyChanged(nameof(CorrectedOutputRerunToolTipText));
                    }
                    OnPropertyChanged(nameof(CorrectedOutputReviewText));
                    NotifyQualifiedSnapshotContextChanged(includePreflight: !isRefreshingOptions);
                    CommandManager.InvalidateRequerySuggested();
                }
            }
        }

        public OpenVisionRecipeBatchRunOption SelectedBenchmarkBaselineRunOption
        {
            get => selectedBenchmarkBaselineRunOption;
            set
            {
                if (SetProperty(ref selectedBenchmarkBaselineRunOption, value))
                {
                    RefreshRecentBatchRunComparison();
                    OnPropertyChanged(nameof(RecentBatchRunComparisonSummaryText));
                    CommandManager.InvalidateRequerySuggested();
                }
            }
        }

        public OpenVisionRecipeBatchRunComparisonRow SelectedRecentBatchRunComparisonRow
        {
            get => selectedRecentBatchRunComparisonRow;
            set
            {
                if (SetProperty(ref selectedRecentBatchRunComparisonRow, value))
                {
                    OpenVisionRecipeBatchSampleResultOption matchingSample = SelectedRecentBatchRunOption?.SampleResults?
                        .FirstOrDefault(result => result != null
                            && string.Equals(result.SampleName, value?.SampleName, StringComparison.OrdinalIgnoreCase));
                    if (matchingSample != null && !ReferenceEquals(SelectedRecentBatchSampleResultOption, matchingSample))
                    {
                        SelectedRecentBatchSampleResultOption = matchingSample;
                    }

                    if (!string.IsNullOrWhiteSpace(value?.FailedStep))
                    {
                        SelectedPipelinePreviewStep = FindPipelinePreviewStep(value.FailedStep);
                    }

                    OnPropertyChanged(nameof(SelectedRecentBatchRunComparisonReviewText));
                    OnPropertyChanged(nameof(FailureReviewText));
                    OnPropertyChanged(nameof(PipelineSelectedStepOperatorContextText));
                    CommandManager.InvalidateRequerySuggested();
                }
            }
        }

        public OpenVisionRecipeBatchSampleResultOption SelectedRecentBatchSampleResultOption
        {
            get => selectedRecentBatchSampleResultOption;
            set
            {
                if (SetProperty(ref selectedRecentBatchSampleResultOption, value))
                {
                    SelectedPipelinePreviewStep = FindPipelinePreviewStep(value?.FailedStep);
                    SelectedRecentBatchRunReviewCopyStatusText = string.Empty;
                    OnPropertyChanged(nameof(SelectedRecentBatchRunReviewText));
                    OnPropertyChanged(nameof(FailureReviewText));
                    OnPropertyChanged(nameof(PipelineSelectedStepOperatorContextText));
                    CommandManager.InvalidateRequerySuggested();
                }
            }
        }

        public OpenVisionRecipePipelineStepPreview SelectedPipelinePreviewStep
        {
            get => selectedPipelinePreviewStep;
            set
            {
                if (IsSamePipelinePreviewStep(selectedPipelinePreviewStep, value))
                {
                    if (SetProperty(ref selectedPipelinePreviewStep, value))
                    {
                        OnPropertyChanged(nameof(SelectedPipelinePreviewStepIndex));
                        RefreshSelectedPipelineStepFlow();
                        OnPropertyChanged(nameof(OpenSelectedStepToolText));
                        OnPropertyChanged(nameof(FailureReviewText));
                        OnPropertyChanged(nameof(PipelineSelectedStepOperatorContextText));
                        OnPropertyChanged(nameof(CorrectedOutputReviewText));
                        CommandManager.InvalidateRequerySuggested();
                    }

                    return;
                }

                if (!TryLeaveSelectedStepEdit(
                    OpenVisionRecipePendingEditTransitionKind.Step,
                    value?.DisplayText))
                {
                    OnPropertyChanged(nameof(SelectedPipelinePreviewStep));
                    OnPropertyChanged(nameof(SelectedPipelinePreviewStepIndex));
                    return;
                }

                if (SetProperty(ref selectedPipelinePreviewStep, value))
                {
                    OnPropertyChanged(nameof(SelectedPipelinePreviewStepIndex));
                    ClearSelectedStepEdit();
                    RefreshSelectedPipelineStepFlow();
                    OnPropertyChanged(nameof(OpenSelectedStepToolText));
                    OnPropertyChanged(nameof(FailureReviewText));
                    OnPropertyChanged(nameof(PipelineSelectedStepOperatorContextText));
                    OnPropertyChanged(nameof(CorrectedOutputReviewText));
                    CommandManager.InvalidateRequerySuggested();
                }
            }
        }

        public int? SelectedPipelinePreviewStepIndex
        {
            get => selectedPipelinePreviewStep?.Index;
            set
            {
                OpenVisionRecipePipelineStepPreview step = SelectedRecipeSummary?.PipelinePreviewSteps?
                    .FirstOrDefault(candidate => candidate.Index == value);
                if (step != null)
                {
                    SelectedPipelinePreviewStep = step;
                }

                OnPropertyChanged(nameof(SelectedPipelinePreviewStepIndex));
                SynchronizationContext.Current?.Post(
                    _ => OnPropertyChanged(nameof(SelectedPipelinePreviewStepIndex)), null);
            }
        }

        public object SelectedStepEditObject
        {
            get => selectedStepEditSession.EditObject;
        }

        public string ValidationSetPendingVariantId
        {
            get => validationSetPendingVariantId;
            set
            {
                if (SetProperty(ref validationSetPendingVariantId, value ?? string.Empty))
                {
                    RefreshCommandState();
                }
            }
        }

        public string ValidationSetPendingMetricName
        {
            get => validationSetPendingMetricName;
            set
            {
                if (SetProperty(ref validationSetPendingMetricName, value ?? string.Empty))
                {
                    RefreshCommandState();
                }
            }
        }

        public string ValidationSetPendingMetricMinimum
        {
            get => validationSetPendingMetricMinimum;
            set
            {
                if (SetProperty(ref validationSetPendingMetricMinimum, value ?? string.Empty))
                {
                    RefreshCommandState();
                }
            }
        }

        public string ValidationSetPendingMetricMaximum
        {
            get => validationSetPendingMetricMaximum;
            set
            {
                if (SetProperty(ref validationSetPendingMetricMaximum, value ?? string.Empty))
                {
                    RefreshCommandState();
                }
            }
        }

        public bool HasSelectedStepEditObject => SelectedStepEditObject != null;

        public bool HasSelectedOverlayMergeEditObject =>
            VisionPipelineOverlayMergePropertyAdapter.IsProperty(SelectedStepEditObject);

        public string SelectedStepEditStatusText =>
            string.IsNullOrWhiteSpace(selectedStepEditSession.StatusText)
                ? OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.SelectedStepEditStatusText.LoadStepParametersReviewThem")
                : selectedStepEditSession.StatusText;

        public string SaveActionKey => saveActionKey;
        public long SavedRevision => savedRevisionProvider();
        public string TransitionActionKey => transitionActionKey;
        public string TransitionActionName => transitionActionName;

        public bool HasRecipeSaveFailure { get => hasRecipeSaveFailure; private set => SetProperty(ref hasRecipeSaveFailure, value); }

        public bool IsSelectedStepEditDirty => selectedStepEditSession.IsDirty;

        public IReadOnlyList<string> LlmToolTemplateOptions => llmToolTemplateOptions;

        public IReadOnlyList<string> PinArrayGapPolarityOptions => pinArrayGapPolarityOptions;

        public IReadOnlyList<string> PinArrayGapMeasurementOptions => pinArrayGapMeasurementOptions;

        public string SelectedRecipeName
        {
            get => selectedRecipeName;
            set => SelectRecipe(value);
        }

        public string MainRecipeName
        {
            get => NormalizeRecipeName(currentRecipeProvider());
            set => SelectRecipe(value);
        }

        public string RecipeManagerSelectedRecipeName
        {
            get => recipeManagerSelectedRecipeName;
            set
            {
                string normalized = NormalizeRecipeName(value);
                if (!RecipeOptions.Contains(normalized, StringComparer.OrdinalIgnoreCase)
                    || !SetProperty(ref recipeManagerSelectedRecipeName, normalized))
                {
                    return;
                }

                IReadOnlyList<string> pipelineNames = RecipeWorkspaceService.GetVisionPipelineNames(normalized);
                RecipeManagerSelectedPipelineOptions = pipelineNames;
                string activePipelineName = VisionPipelineStorage.LoadActivePipelineName(
                    normalized,
                    VisionPipelineAppendService.DefaultPipelineName);
                RecipeManagerSelectedPipelineName = pipelineNames.FirstOrDefault(name =>
                    string.Equals(name, activePipelineName, StringComparison.OrdinalIgnoreCase))
                    ?? pipelineNames.FirstOrDefault()
                    ?? activePipelineName;
                OnPropertyChanged(nameof(RecipeManagerSelectionIsCurrentMain));
                OnPropertyChanged(nameof(RecipeManagerApplyToMainEnabled));
                EditRecipeName = normalized;
                RefreshRecipeManagerSelectedSummary();
                OnPropertyChanged(nameof(RecipeManagerFileTargetText));
            }
        }

        public IReadOnlyList<string> RecipeManagerSelectedPipelineOptions
        {
            get => recipeManagerSelectedPipelineOptions;
            private set => SetProperty(ref recipeManagerSelectedPipelineOptions, value ?? Array.Empty<string>());
        }

        public string RecipeManagerSelectedPipelineName
        {
            get => recipeManagerSelectedPipelineName;
            set
            {
                string normalized = NormalizePipelineName(value);
                if (RecipeManagerSelectedPipelineOptions.Count > 0
                    && !RecipeManagerSelectedPipelineOptions.Contains(normalized, StringComparer.OrdinalIgnoreCase))
                {
                    return;
                }

                if (SetProperty(ref recipeManagerSelectedPipelineName, normalized))
                {
                    RecipeManagerPipelineEditName = normalized;
                    RefreshRecipeManagerSelectedSummary(refreshPipelineOptions: false);
                    SetProperty(ref recipeManagerSelectedPipelineOption,
                        RecipeManagerPipelineOptions.FirstOrDefault(option => string.Equals(option.PipelineName, normalized, StringComparison.OrdinalIgnoreCase)),
                        nameof(RecipeManagerSelectedPipelineOption));
                    OnPropertyChanged(nameof(RecipeManagerFileTargetText));
                    RefreshCommandState();
                }
            }
        }

        public IReadOnlyList<OpenVisionRecipePipelineOption> RecipeManagerPipelineOptions
        {
            get => recipeManagerPipelineOptions;
            private set
            {
                if (SetProperty(ref recipeManagerPipelineOptions, value ?? Array.Empty<OpenVisionRecipePipelineOption>()))
                {
                    SetProperty(ref recipeManagerSelectedPipelineOption,
                        RecipeManagerPipelineOptions.FirstOrDefault(option => string.Equals(option.PipelineName, RecipeManagerSelectedPipelineName, StringComparison.OrdinalIgnoreCase)),
                        nameof(RecipeManagerSelectedPipelineOption));
                }
            }
        }

        public OpenVisionRecipePipelineOption RecipeManagerSelectedPipelineOption
        {
            get => recipeManagerSelectedPipelineOption;
            set
            {
                if (value != null && SetProperty(ref recipeManagerSelectedPipelineOption, value))
                {
                    RecipeManagerSelectedPipelineName = value.PipelineName;
                }
            }
        }

        public string RecipeManagerPipelineEditName
        {
            get => recipeManagerPipelineEditName;
            set
            {
                if (SetProperty(ref recipeManagerPipelineEditName, value ?? string.Empty))
                {
                    RefreshCommandState();
                }
            }
        }

        public string RecipeManagerCurrentWorkText => MainRecipeName + " / " + (SelectedPipelineOption?.PipelineName ?? "-");

        public OpenVisionRecipeManagerSummary RecipeManagerSelectedSummary
        {
            get => recipeManagerSelectedSummary;
            private set
            {
                if (SetProperty(ref recipeManagerSelectedSummary, value ?? OpenVisionRecipeManagerSummary.Empty))
                {
                    OnPropertyChanged(nameof(RecipeManagerApplyToMainEnabled));
                }
            }
        }

        public bool RecipeManagerSelectionIsCurrentMain => string.Equals(
            RecipeManagerSelectedRecipeName,
            MainRecipeName,
            StringComparison.OrdinalIgnoreCase);

        public bool RecipeManagerApplyToMainEnabled =>
            !IsSwitchingRecipe
            && !isOpeningRecipeManagerWork
            && !string.IsNullOrWhiteSpace(RecipeManagerSelectedRecipeName)
            && RecipeOptions.Contains(RecipeManagerSelectedRecipeName, StringComparer.OrdinalIgnoreCase)
            && RecipeManagerSelectedPipelineOptions.Contains(RecipeManagerSelectedPipelineName, StringComparer.OrdinalIgnoreCase)
            && RecipeManagerSelectedSummary.XmlValid;

        public bool IsRecipeManagerDetailContextActive => isRecipeManagerDetailContextActive;

        public string RecipeFilterText
        {
            get => recipeFilterText;
            set
            {
                if (!SetProperty(ref recipeFilterText, value ?? string.Empty))
                {
                    return;
                }

                ApplyRecipeFilter();
            }
        }

        public int RecipeManagerSortIndex
        {
            get => recipeManagerSortIndex;
            set { if (SetProperty(ref recipeManagerSortIndex, value == 1 ? 1 : 0)) { ApplyRecipeFilter(); } }
        }

        public IReadOnlyList<OpenVisionRecipeValidationSetOption> RecipeManagerValidationSets => recipeManagerValidationSets;
        public IReadOnlyDictionary<string, string> RecipeManagerLibraryDetails => recipeManagerLibraryDetails;
        public IReadOnlyList<OpenVisionRecipeBatchRunOption> RecipeManagerRecentRuns => recipeManagerRecentRuns;
        public int RecipeManagerTotalSteps => RecipeManagerPipelineOptions.Sum(option => option.StepCount);
        public string RecipeManagerValidationReadStatus => recipeManagerValidationReadStatus;
        public string RecipeManagerRecentSummary => RecipeManagerRecentRuns.FirstOrDefault()?.DisplayText ?? OpenVisionLanguageService.T("Workbench.Manager.NoRuns");
        public string RecipeManagerDescription => ReadRecipeManagerData(RecipeManagerSelectedRecipeName)?.Description ?? string.Empty;
        public string RecipeManagerSavedVersion => (ReadRecipeManagerData(RecipeManagerSelectedRecipeName) is DataState data ? "r" + data.SavedRevision : "-")
            + " / " + (RecipeWorkspaceService.GetRecipeLastWriteTime(RecipeManagerSelectedRecipeName)?.ToString("yyyy-MM-dd HH:mm:ss") ?? "-");

        public string PipelineFilterText
        {
            get => pipelineFilterText;
            set
            {
                if (!SetProperty(ref pipelineFilterText, value ?? string.Empty))
                {
                    return;
                }

                ApplyPipelineFilter();
            }
        }

        public string EditRecipeName
        {
            get => editRecipeName;
            set
            {
                if (SetProperty(ref editRecipeName, value ?? string.Empty))
                {
                    RefreshCommandState();
                }
            }
        }

        public string PipelineEditName
        {
            get => pipelineEditName;
            set
            {
                if (SetProperty(ref pipelineEditName, value ?? string.Empty))
                {
                    RefreshCommandState();
                }
            }
        }

        public string SelectedLlmToolTemplate
        {
            get => selectedLlmToolTemplate;
            set
            {
                if (SetProperty(ref selectedLlmToolTemplate, string.IsNullOrWhiteSpace(value) ? llmToolTemplateOptions[0] : value))
                {
                    llmXmlDraftImportReady = false;
                    OnPropertyChanged(nameof(GuidedSetupReadinessText));
                    OnPropertyChanged(nameof(LlmResultChannelContractSummaryText));
                    RefreshPinArrayGapValidationIdentityState();
                    NotifyGuidedSetupIntentInputChanged();
                    RefreshCommandState();
                }
            }
        }

        internal bool SelectGuidedSetupForTool(VISION_MENU menu)
        {
            if (!OpenVisionGuidedSetupCatalog.TryResolveTemplate(menu, out string template))
            {
                return false;
            }

            SelectedLlmToolTemplate = template;
            return true;
        }

        public string LlmInspectionGoalText
        {
            get => llmInspectionGoalText;
            set
            {
                if (SetProperty(ref llmInspectionGoalText, value ?? string.Empty))
                {
                    RefreshCommandState();
                }
            }
        }

        public string LlmDetectionPointText
        {
            get => llmDetectionPointText;
            set
            {
                if (SetProperty(ref llmDetectionPointText, value ?? string.Empty))
                {
                    RefreshCommandState();
                }
            }
        }

        public string PinGapIntentRoiText
        {
            get => pinGapIntentRoiText;
            set
            {
                if (SetProperty(ref pinGapIntentRoiText, value ?? string.Empty))
                {
                    OnPropertyChanged(nameof(PinGapIntentWorkflowText));
                    OnPropertyChanged(nameof(PinGapIntentCalibrationReviewText));
                    OnPropertyChanged(nameof(PinGapIntentFeedbackText));
                    OnPropertyChanged(nameof(PinGapIntentLatestRunText));
                    NotifyGuidedSetupIntentInputChanged();
                    RefreshCommandState();
                }
            }
        }

        public string DarkBandGapIntentRoiText
        {
            get => darkBandGapIntentRoiText;
            set
            {
                if (SetProperty(ref darkBandGapIntentRoiText, value ?? string.Empty))
                {
                    NotifyGuidedSetupIntentInputChanged();
                    RefreshCommandState();
                }
            }
        }

        public string HybridReferencePoseText
        {
            get => hybridReferencePoseText;
            set
            {
                if (SetProperty(ref hybridReferencePoseText, value ?? string.Empty))
                {
                    NotifyHybridRelativeRoiIntentTextChanged();
                }
            }
        }

        public string HybridRelativeRoiText
        {
            get => hybridRelativeRoiText;
            set
            {
                if (SetProperty(ref hybridRelativeRoiText, value ?? string.Empty))
                {
                    NotifyHybridRelativeRoiIntentTextChanged();
                }
            }
        }

        public string HybridScoreMarginText
        {
            get => hybridScoreMarginText;
            set
            {
                if (SetProperty(ref hybridScoreMarginText, value ?? string.Empty))
                {
                    NotifyHybridRelativeRoiIntentTextChanged();
                }
            }
        }

        public string HybridAngleMinimumText
        {
            get => hybridAngleMinimumText;
            set
            {
                if (SetProperty(ref hybridAngleMinimumText, value ?? string.Empty))
                {
                    NotifyHybridRelativeRoiIntentTextChanged();
                }
            }
        }

        public string HybridAngleMaximumText
        {
            get => hybridAngleMaximumText;
            set
            {
                if (SetProperty(ref hybridAngleMaximumText, value ?? string.Empty))
                {
                    NotifyHybridRelativeRoiIntentTextChanged();
                }
            }
        }

        public string HybridScaleRatioMinimumText
        {
            get => hybridScaleRatioMinimumText;
            set
            {
                if (SetProperty(ref hybridScaleRatioMinimumText, value ?? string.Empty))
                {
                    NotifyHybridRelativeRoiIntentTextChanged();
                }
            }
        }

        public string HybridScaleRatioMaximumText
        {
            get => hybridScaleRatioMaximumText;
            set
            {
                if (SetProperty(ref hybridScaleRatioMaximumText, value ?? string.Empty))
                {
                    NotifyHybridRelativeRoiIntentTextChanged();
                }
            }
        }

        public string HybridMinimumValidPixelRatioText
        {
            get => hybridMinimumValidPixelRatioText;
            set
            {
                if (SetProperty(ref hybridMinimumValidPixelRatioText, value ?? string.Empty))
                {
                    NotifyHybridRelativeRoiIntentTextChanged();
                }
            }
        }

        public string PinGapIntentDistanceMinText
        {
            get => pinGapIntentDistanceMinText;
            set
            {
                if (SetProperty(ref pinGapIntentDistanceMinText, value ?? string.Empty))
                {
                    OnPropertyChanged(nameof(PinGapIntentWorkflowText));
                    OnPropertyChanged(nameof(PinGapIntentCalibrationReviewText));
                    OnPropertyChanged(nameof(PinGapIntentFeedbackText));
                    OnPropertyChanged(nameof(PinGapIntentLatestRunText));
                    NotifyGuidedSetupIntentInputChanged();
                    RefreshCommandState();
                }
            }
        }

        public string PinGapIntentDistanceMaxText
        {
            get => pinGapIntentDistanceMaxText;
            set
            {
                if (SetProperty(ref pinGapIntentDistanceMaxText, value ?? string.Empty))
                {
                    OnPropertyChanged(nameof(PinGapIntentWorkflowText));
                    OnPropertyChanged(nameof(PinGapIntentCalibrationReviewText));
                    OnPropertyChanged(nameof(PinGapIntentFeedbackText));
                    OnPropertyChanged(nameof(PinGapIntentLatestRunText));
                    NotifyGuidedSetupIntentInputChanged();
                    RefreshCommandState();
                }
            }
        }

        public string PinGapIntentRangeMaxText
        {
            get => pinGapIntentRangeMaxText;
            set
            {
                if (SetProperty(ref pinGapIntentRangeMaxText, value ?? string.Empty))
                {
                    OnPropertyChanged(nameof(PinGapIntentWorkflowText));
                    OnPropertyChanged(nameof(PinGapIntentCalibrationReviewText));
                    OnPropertyChanged(nameof(PinGapIntentFeedbackText));
                    OnPropertyChanged(nameof(PinGapIntentLatestRunText));
                    NotifyGuidedSetupIntentInputChanged();
                    RefreshCommandState();
                }
            }
        }

        public string PinGapIntentScaleText
        {
            get => pinGapIntentScaleText;
            set
            {
                if (SetProperty(ref pinGapIntentScaleText, value ?? string.Empty))
                {
                    OnPropertyChanged(nameof(PinGapIntentDistanceMinLabelText));
                    OnPropertyChanged(nameof(PinGapIntentDistanceMaxLabelText));
                    OnPropertyChanged(nameof(PinGapIntentWorkflowText));
                    OnPropertyChanged(nameof(PinGapIntentCalibrationReviewText));
                    OnPropertyChanged(nameof(PinGapIntentFeedbackText));
                    OnPropertyChanged(nameof(PinGapIntentLatestRunText));
                    NotifyGuidedSetupIntentInputChanged();
                    RefreshCommandState();
                }
            }
        }

        public string PinArrayGapRoiText
        {
            get => pinArrayGapRoiText;
            set
            {
                if (SetProperty(ref pinArrayGapRoiText, value ?? string.Empty))
                {
                    NotifyPinArrayGapIntentTextChanged();
                }
            }
        }

        public string PinArrayGapPolarityText
        {
            get => pinArrayGapPolarityText;
            set
            {
                if (SetProperty(ref pinArrayGapPolarityText, value ?? string.Empty))
                {
                    NotifyPinArrayGapIntentTextChanged();
                }
            }
        }

        public string PinArrayGapMeasurementText
        {
            get => pinArrayGapMeasurementText;
            set
            {
                if (SetProperty(ref pinArrayGapMeasurementText, value ?? string.Empty))
                {
                    NotifyPinArrayGapIntentTextChanged();
                }
            }
        }

        public string PinArrayGapRangeMaxText
        {
            get => pinArrayGapRangeMaxText;
            set
            {
                if (SetProperty(ref pinArrayGapRangeMaxText, value ?? string.Empty))
                {
                    NotifyPinArrayGapIntentTextChanged();
                }
            }
        }

        public string PinArrayGapDarkThresholdText
        {
            get => pinArrayGapDarkThresholdText;
            set
            {
                if (SetProperty(ref pinArrayGapDarkThresholdText, value ?? string.Empty))
                {
                    NotifyPinArrayGapIntentTextChanged();
                }
            }
        }

        public string PinArrayGapMinDarkCoverageRatioText
        {
            get => pinArrayGapMinDarkCoverageRatioText;
            set
            {
                if (SetProperty(ref pinArrayGapMinDarkCoverageRatioText, value ?? string.Empty))
                {
                    NotifyPinArrayGapIntentTextChanged();
                }
            }
        }

        public string PinArrayGapMinPinWidthText
        {
            get => pinArrayGapMinPinWidthText;
            set
            {
                if (SetProperty(ref pinArrayGapMinPinWidthText, value ?? string.Empty))
                {
                    NotifyPinArrayGapIntentTextChanged();
                }
            }
        }

        public string PinArrayGapMaxPinBreakWidthText
        {
            get => pinArrayGapMaxPinBreakWidthText;
            set
            {
                if (SetProperty(ref pinArrayGapMaxPinBreakWidthText, value ?? string.Empty))
                {
                    NotifyPinArrayGapIntentTextChanged();
                }
            }
        }

        public string PinArrayGapMinGapWidthText
        {
            get => pinArrayGapMinGapWidthText;
            set
            {
                if (SetProperty(ref pinArrayGapMinGapWidthText, value ?? string.Empty))
                {
                    NotifyPinArrayGapIntentTextChanged();
                }
            }
        }

        public string BlobCountIntentRoiText
        {
            get => blobCountIntentRoiText;
            set
            {
                if (SetProperty(ref blobCountIntentRoiText, value ?? string.Empty))
                {
                    NotifyBlobCountIntentTextChanged();
                }
            }
        }

        public string BlobCountIntentThresholdText
        {
            get => blobCountIntentThresholdText;
            set
            {
                if (SetProperty(ref blobCountIntentThresholdText, value ?? string.Empty))
                {
                    NotifyBlobCountIntentTextChanged();
                }
            }
        }

        public string BlobCountIntentMinCountText
        {
            get => blobCountIntentMinCountText;
            set
            {
                if (SetProperty(ref blobCountIntentMinCountText, value ?? string.Empty))
                {
                    NotifyBlobCountIntentTextChanged();
                }
            }
        }

        public string BlobCountIntentMaxCountText
        {
            get => blobCountIntentMaxCountText;
            set
            {
                if (SetProperty(ref blobCountIntentMaxCountText, value ?? string.Empty))
                {
                    NotifyBlobCountIntentTextChanged();
                }
            }
        }

        public string BlobCountIntentMinAreaText
        {
            get => blobCountIntentMinAreaText;
            set
            {
                if (SetProperty(ref blobCountIntentMinAreaText, value ?? string.Empty))
                {
                    NotifyBlobCountIntentTextChanged();
                }
            }
        }

        public string BlobCountIntentMaxAreaText
        {
            get => blobCountIntentMaxAreaText;
            set
            {
                if (SetProperty(ref blobCountIntentMaxAreaText, value ?? string.Empty))
                {
                    NotifyBlobCountIntentTextChanged();
                }
            }
        }

        public string ContourCountIntentRoiText
        {
            get => contourCountIntentRoiText;
            set
            {
                if (SetProperty(ref contourCountIntentRoiText, value ?? string.Empty))
                {
                    NotifyContourCountIntentTextChanged();
                }
            }
        }

        public string ContourCountIntentThresholdText
        {
            get => contourCountIntentThresholdText;
            set
            {
                if (SetProperty(ref contourCountIntentThresholdText, value ?? string.Empty))
                {
                    NotifyContourCountIntentTextChanged();
                }
            }
        }

        public string ContourCountIntentMinCountText
        {
            get => contourCountIntentMinCountText;
            set
            {
                if (SetProperty(ref contourCountIntentMinCountText, value ?? string.Empty))
                {
                    NotifyContourCountIntentTextChanged();
                }
            }
        }

        public string ContourCountIntentMaxCountText
        {
            get => contourCountIntentMaxCountText;
            set
            {
                if (SetProperty(ref contourCountIntentMaxCountText, value ?? string.Empty))
                {
                    NotifyContourCountIntentTextChanged();
                }
            }
        }

        public string ContourCountIntentMinAreaText
        {
            get => contourCountIntentMinAreaText;
            set
            {
                if (SetProperty(ref contourCountIntentMinAreaText, value ?? string.Empty))
                {
                    NotifyContourCountIntentTextChanged();
                }
            }
        }

        public string ContourCountIntentMaxAreaText
        {
            get => contourCountIntentMaxAreaText;
            set
            {
                if (SetProperty(ref contourCountIntentMaxAreaText, value ?? string.Empty))
                {
                    NotifyContourCountIntentTextChanged();
                }
            }
        }

        public string MatchingIntentSearchRoiText
        {
            get => matchingIntentSearchRoiText;
            set
            {
                if (SetProperty(ref matchingIntentSearchRoiText, value ?? string.Empty))
                {
                    NotifyMatchingIntentTextChanged();
                }
            }
        }

        public string MatchingIntentScoreMinText
        {
            get => matchingIntentScoreMinText;
            set
            {
                if (SetProperty(ref matchingIntentScoreMinText, value ?? string.Empty))
                {
                    NotifyMatchingIntentTextChanged();
                }
            }
        }

        public string MatchingIntentExpectedCountText
        {
            get => matchingIntentExpectedCountText;
            set
            {
                if (SetProperty(ref matchingIntentExpectedCountText, value ?? string.Empty))
                {
                    NotifyMatchingIntentTextChanged();
                }
            }
        }

        public string FeatureMatchingIntentScoreMinText
        {
            get => featureMatchingIntentScoreMinText;
            set
            {
                if (SetProperty(ref featureMatchingIntentScoreMinText, value ?? string.Empty))
                {
                    NotifyFeatureMatchingIntentTextChanged();
                }
            }
        }

        public string FeatureMatchingIntentRansacReprojThresholdText
        {
            get => featureMatchingIntentRansacReprojThresholdText;
            set
            {
                if (SetProperty(ref featureMatchingIntentRansacReprojThresholdText, value ?? string.Empty))
                {
                    NotifyFeatureMatchingIntentTextChanged();
                }
            }
        }

        public string FeatureMatchingIntentAcceptanceScoreMinText
        {
            get => featureMatchingIntentAcceptanceScoreMinText;
            set
            {
                if (SetProperty(ref featureMatchingIntentAcceptanceScoreMinText, value ?? string.Empty))
                {
                    NotifyFeatureMatchingIntentTextChanged();
                }
            }
        }

        public string EdgeBasedIntentScoreMinText
        {
            get => edgeBasedIntentScoreMinText;
            set
            {
                if (SetProperty(ref edgeBasedIntentScoreMinText, value ?? string.Empty))
                {
                    NotifyEdgeBasedIntentTextChanged();
                }
            }
        }

        public string EdgeBasedIntentSearchCountText
        {
            get => edgeBasedIntentSearchCountText;
            set
            {
                if (SetProperty(ref edgeBasedIntentSearchCountText, value ?? string.Empty))
                {
                    NotifyEdgeBasedIntentTextChanged();
                }
            }
        }

        public string EdgeBasedIntentCannyLowText
        {
            get => edgeBasedIntentCannyLowText;
            set
            {
                if (SetProperty(ref edgeBasedIntentCannyLowText, value ?? string.Empty))
                {
                    NotifyEdgeBasedIntentTextChanged();
                }
            }
        }

        public string EdgeBasedIntentCannyHighText
        {
            get => edgeBasedIntentCannyHighText;
            set
            {
                if (SetProperty(ref edgeBasedIntentCannyHighText, value ?? string.Empty))
                {
                    NotifyEdgeBasedIntentTextChanged();
                }
            }
        }

        public string EdgeBasedIntentAcceptanceScoreMinText
        {
            get => edgeBasedIntentAcceptanceScoreMinText;
            set
            {
                if (SetProperty(ref edgeBasedIntentAcceptanceScoreMinText, value ?? string.Empty))
                {
                    NotifyEdgeBasedIntentTextChanged();
                }
            }
        }

        public string ReferenceDifferencePath2
        {
            get => referenceDifferencePath2;
            set
            {
                if (SetProperty(ref referenceDifferencePath2, value ?? string.Empty))
                {
                    NotifyReferenceDifferenceIntentTextChanged();
                }
            }
        }

        public string ReferenceDifferencePath3
        {
            get => referenceDifferencePath3;
            set
            {
                if (SetProperty(ref referenceDifferencePath3, value ?? string.Empty))
                {
                    NotifyReferenceDifferenceIntentTextChanged();
                }
            }
        }

        public string ReferenceDifferencePath4
        {
            get => referenceDifferencePath4;
            set
            {
                if (SetProperty(ref referenceDifferencePath4, value ?? string.Empty))
                {
                    NotifyReferenceDifferenceIntentTextChanged();
                }
            }
        }

        public string ReferenceDifferenceThresholdText
        {
            get => referenceDifferenceThresholdText;
            set
            {
                if (SetProperty(ref referenceDifferenceThresholdText, value ?? string.Empty))
                {
                    NotifyReferenceDifferenceIntentTextChanged();
                }
            }
        }

        public string ReferenceDifferenceMinimumAreaText
        {
            get => referenceDifferenceMinimumAreaText;
            set
            {
                if (SetProperty(ref referenceDifferenceMinimumAreaText, value ?? string.Empty))
                {
                    NotifyReferenceDifferenceIntentTextChanged();
                }
            }
        }

        public string ReferenceDifferenceMaximumAreaText
        {
            get => referenceDifferenceMaximumAreaText;
            set
            {
                if (SetProperty(ref referenceDifferenceMaximumAreaText, value ?? string.Empty))
                {
                    NotifyReferenceDifferenceIntentTextChanged();
                }
            }
        }

        public IReadOnlyList<string> MeanIntentTypeOptions => OpenVisionRecipeMeanIntentSkill.MeanTypeOptions;

        public string MeanIntentRoiText
        {
            get => meanIntentRoiText;
            set
            {
                if (SetProperty(ref meanIntentRoiText, value ?? string.Empty))
                {
                    NotifyMeanIntentTextChanged();
                }
            }
        }

        public string MeanIntentTypeText
        {
            get => meanIntentTypeText;
            set
            {
                if (SetProperty(ref meanIntentTypeText, value ?? string.Empty))
                {
                    NotifyMeanIntentTextChanged();
                }
            }
        }

        public string MeanIntentMinimumText
        {
            get => meanIntentMinimumText;
            set
            {
                if (SetProperty(ref meanIntentMinimumText, value ?? string.Empty))
                {
                    NotifyMeanIntentTextChanged();
                }
            }
        }

        public string MeanIntentMaximumText
        {
            get => meanIntentMaximumText;
            set
            {
                if (SetProperty(ref meanIntentMaximumText, value ?? string.Empty))
                {
                    NotifyMeanIntentTextChanged();
                }
            }
        }

        public IReadOnlyList<KeyValuePair<OpenVisionRecipePipelineStepPreview, string>> LlmDraftReviewRows => llmDraftReviewRows;
        public bool IsLlmXmlDraftReady => CanImportLlmXmlDraft();
        internal string ValidatedLlmDraftName => validatedLlmDraftName;

        public string LlmPromptText
        {
            get => llmPromptText;
            set
            {
                if (SetProperty(ref llmPromptText, value ?? string.Empty))
                {
                    CommandManager.InvalidateRequerySuggested();
                }
            }
        }

        public string LlmXmlDraftText
        {
            get => llmXmlDraftText;
            set
            {
                if (SetProperty(ref llmXmlDraftText, value ?? string.Empty))
                {
                    InvalidateLocatorEvidenceCompilation();
                    llmXmlDraftImportReady = false;
                    ClearLoadedReviewBundleContext();
                    llmDraftReviewRows = Array.Empty<KeyValuePair<OpenVisionRecipePipelineStepPreview, string>>();
                    OnPropertyChanged(nameof(LlmDraftReviewRows));
                    OnPropertyChanged(nameof(IsLlmXmlDraftReady));
                    RefreshCommandState();
                }
            }
        }

        public string LlmReferenceImagePath
        {
            get => llmReferenceImagePath;
            set
            {
                if (SetProperty(ref llmReferenceImagePath, value ?? string.Empty))
                {
                    NotifyGuidedSetupIntentInputChanged();
                    RefreshCommandState();
                }
            }
        }

        public string LlmXmlDraftValidationReport
        {
            get => llmXmlDraftValidationReport;
            private set => SetProperty(ref llmXmlDraftValidationReport, value ?? string.Empty);
        }

        public string LlmXmlDraftDependencyReport
        {
            get => llmXmlDraftDependencyReport;
            private set => SetProperty(ref llmXmlDraftDependencyReport, value ?? string.Empty);
        }

        public string LlmXmlDraftReviewReport
        {
            get => llmXmlDraftReviewReport;
            private set => SetProperty(ref llmXmlDraftReviewReport, value ?? string.Empty);
        }

        public string LlmXmlDraftDiffReport
        {
            get => llmXmlDraftDiffReport;
            private set => SetProperty(ref llmXmlDraftDiffReport, value ?? string.Empty);
        }

        public string StatusText
        {
            get => statusText;
            private set => SetProperty(ref statusText, value ?? string.Empty);
        }

        public OpenVisionRecipeSampleOption SelectedSampleOption
        {
            get => selectedSampleOption;
            set
            {
                if (SetProperty(ref selectedSampleOption, value))
                {
                    InvalidateCommandFileStateCache();
                    LatestSampleRunSummary = OpenVisionRecipeSampleRunSummary.CreatePending(value);
                    LatestPairRunSummary = OpenVisionRecipePairRunSummary.CreatePending(value);
                    RefreshSampleMatrixRows();
                    OnPropertyChanged(nameof(SelectedSampleAcceptanceSummaryText));
                    OnPropertyChanged(nameof(RunSelectedSampleCheckText));
                    OnPropertyChanged(nameof(RunSelectedSamplePairCheckText));
                    OnPropertyChanged(nameof(ValidationSuiteSummaryText));
                    OnPropertyChanged(nameof(RecipeGuidedSetupText));
                    NotifyGuidedSetupIntentInputChanged();
                    RefreshCommandState();
                }
            }
        }

        public OpenVisionRecipePipelineOption SelectedPipelineOption
        {
            get => selectedPipelineOption;
            set => SelectPipelineOption(value);
        }

        public OpenVisionWorkbenchPipelineViewModel WorkbenchPipeline => workbenchPipeline;

        public bool IsWorkbenchPipelineDirty => workbenchPipeline?.IsDirty == true;

        internal bool CanUseWorkbenchContext => CanUseSelectedRecipe() && !IsSwitchingRecipe && !IsSelectedStepEditDirty
            && !executionSession.IsSampleCheckRunning && !executionSession.IsPairCheckRunning
            && !executionSession.IsCatalogBenchmarkRunning && !executionSession.IsValidationSuiteRunning
            && !executionSession.IsLocalValidationSetRunning;

        public bool HasSelectedPipelinePersistenceStatus =>
            selectedPipelineOption?.HasPersistenceStatus == true;

        public bool HasSelectedPipelinePersistenceFailure =>
            selectedPipelineOption?.HasPersistenceFailure == true;

        public string SelectedPipelinePersistenceStatusText =>
            selectedPipelineOption?.PersistenceStatusText
            ?? string.Empty;

        public string SelectedPipelinePersistenceHelpText =>
            selectedPipelineOption?.PersistenceHelpText
            ?? string.Empty;

        private RecipeDataPersistenceState SelectedRecipeDataPersistenceState
        {
            get
            {
                if (string.IsNullOrWhiteSpace(
                    selectedRecipeName))
                {
                    return null;
                }

                RecipeDataStorage.TryGetPersistenceState(
                    selectedRecipeName,
                    out RecipeDataPersistenceState state);
                return state;
            }
        }

        public bool HasSelectedRecipePersistenceStatus =>
            HasSelectedPipelinePersistenceStatus
            || SelectedRecipeDataPersistenceState != null;

        public bool HasSelectedRecipePersistenceFailure =>
            HasSelectedPipelinePersistenceFailure
            || SelectedRecipeDataPersistenceState?.IsFailure == true;

        public string SelectedRecipePersistenceStatusText =>
            string.Join(
                Environment.NewLine,
                new[]
                {
                    SelectedPipelinePersistenceStatusText,
                    OpenVisionRecipePersistenceStatusPresenter
                        .CreateCompactText(
                            SelectedRecipeDataPersistenceState)
                }.Where(text =>
                    !string.IsNullOrWhiteSpace(text)));

        public string SelectedRecipePersistenceHelpText =>
            string.Join(
                Environment.NewLine
                + Environment.NewLine,
                new[]
                {
                    SelectedPipelinePersistenceHelpText,
                    OpenVisionRecipePersistenceStatusPresenter
                        .CreateHelpText(
                            SelectedRecipeDataPersistenceState)
                }.Where(text =>
                    !string.IsNullOrWhiteSpace(text)));

        public OpenVisionRecipeManagerSummary SelectedRecipeSummary
        {
            get => selectedRecipeSummary;
            private set
            {
                OpenVisionRecipePipelineStepPreview previousStep = selectedPipelinePreviewStep;
                if (SetProperty(ref selectedRecipeSummary, value ?? OpenVisionRecipeManagerSummary.Empty))
                {
                    OnPropertyChanged(nameof(HasCurrentRecipeSampleExecution));
                    OnPropertyChanged(nameof(RecipeOverviewLastResultValueText));
                    OnPropertyChanged(nameof(RecipeOverviewLastResultToolTipText));
                    NotifyOperatorReviewChanged(includeGuidedNextAction: !isRefreshingOptions);
                    OnPropertyChanged(nameof(RecipeGuidedSetupText));
                    RefreshSelectedPipelineStepFlow();
                    OpenVisionRecipePipelineStepPreview targetStep =
                        FindPipelinePreviewStep(SelectedRecentBatchSampleResultOption?.FailedStep)
                        ?? selectedRecipeSummary.PipelinePreviewSteps?.FirstOrDefault(step =>
                            previousStep != null
                            && step.Index == previousStep.Index
                            && string.Equals(step.Name, previousStep.Name, StringComparison.Ordinal)
                            && string.Equals(step.ToolType, previousStep.ToolType, StringComparison.OrdinalIgnoreCase));
                    SelectedPipelinePreviewStep = targetStep;
                }
            }
        }

        public OpenVisionRecipeSampleRunSummary LatestSampleRunSummary
        {
            get => executionSession.LatestSampleRunSummary;
            private set => executionSession.LatestSampleRunSummary = value;
        }

        public OpenVisionRecipePairRunSummary LatestPairRunSummary
        {
            get => executionSession.LatestPairRunSummary;
            private set => executionSession.LatestPairRunSummary = value;
        }

        public OpenVisionRecipeCatalogBenchmarkSummary LatestCatalogBenchmarkSummary
        {
            get => executionSession.LatestCatalogBenchmarkSummary;
            private set => executionSession.LatestCatalogBenchmarkSummary = value;
        }

        public OpenVisionRecipePairSampleRunSummary SelectedPairSampleResult
        {
            get => selectedPairSampleResult;
            private set
            {
                if (SetProperty(ref selectedPairSampleResult, value))
                {
                    NotifyOperatorReviewChanged();
                    OnPropertyChanged(nameof(FailureReviewText));
                    OnPropertyChanged(nameof(PipelineSelectedStepOperatorContextText));
                    CommandManager.InvalidateRequerySuggested();
                }
            }
        }

        #region Commands

        public ICommand CreateRecipeCommand { get; private set; }

        public ICommand CreateNamedRecipeCommand { get; private set; }

        public ICommand DuplicateRecipeCommand { get; private set; }

        public ICommand RenameRecipeCommand { get; private set; }

        public ICommand DeleteRecipeCommand { get; private set; }

        public ICommand OpenMainRecentRecipeCommand { get; }
        public ICommand SaveRecipeCommand { get; private set; }

        public ICommand ImportPipelineXmlCommand { get; private set; }

        public ICommand ExportPipelineXmlCommand { get; private set; }

        public ICommand ExportRecipeReviewBundleCommand { get; private set; }

        public ICommand ImportBrowsedPipelineXmlCommand { get; private set; }

        public ICommand ExportBrowsedPipelineXmlCommand { get; private set; }

        public ICommand ExportBrowsedReviewBundleCommand { get; private set; }

        public ICommand DuplicateFromSampleCommand { get; private set; }

        public ICommand ActivatePipelineCommand { get; private set; }

        public ICommand DuplicatePipelineCommand { get; private set; }

        public ICommand RenamePipelineCommand { get; private set; }

        public ICommand DeletePipelineCommand { get; private set; }

        public ICommand LoadLlmXmlDraftCommand { get; private set; }

        public ICommand LoadLocatorEvidencePacketCommand { get; private set; }

        public ICommand LoadLocatorEvidenceReviewDecisionCommand { get; private set; }

        public ICommand ApproveLocatorEvidenceReviewDecisionCommand { get; private set; }

        public ICommand RejectLocatorEvidenceReviewDecisionCommand { get; private set; }

        public ICommand RequestLocatorEvidenceReplacementCommand { get; private set; }

        public ICommand CompileLocatorEvidencePacketCommand { get; private set; }

        public ICommand ValidateLlmXmlDraftCommand { get; private set; }

        public ICommand ImportLlmXmlDraftCommand { get; private set; }

        public ICommand CopyLlmPromptCommand { get; private set; }

        public ICommand CopyLlmReviewBundleCommand { get; private set; }

        public ICommand PasteLlmXmlDraftFromClipboardCommand { get; private set; }

        public ICommand UseSelectedSampleReferenceCommand { get; private set; }

        public ICommand SuggestPinGapIntentRoiSamplesCommand { get; private set; }

        public ICommand RunSelectedSampleCheckCommand { get; private set; }

        public ICommand RunSelectedSamplePairCheckCommand { get; private set; }

        public ICommand RunCatalogBenchmarkCommand { get; private set; }

        public ICommand RunValidationSuiteCommand { get; private set; }

        public ICommand StopValidationSuiteCommand { get; private set; }

        public ICommand RerunCorrectedOutputCommand { get; private set; }

        public ICommand CreateValidationSetFromSelectedPairCommand { get; private set; }

        public ICommand CreateValidationSetCommand { get; private set; }

        public ICommand DeleteValidationSetCommand { get; private set; }

        public ICommand AddValidationSetOkImagesCommand { get; private set; }

        public ICommand AddValidationSetNgImagesCommand { get; private set; }

        public ICommand AddValidationSetOkFolderCommand { get; private set; }

        public ICommand AddValidationSetNgFolderCommand { get; private set; }

        public ICommand RepairValidationSetImagePathCommand { get; private set; }

        public ICommand RemoveValidationSetImageCommand { get; private set; }

        public ICommand ApplyValidationSetVariantContractCommand { get; private set; }

        public ICommand ResetValidationSetVariantContractCommand { get; private set; }

        public ICommand SelectPairSampleResultCommand { get; private set; }

        public ICommand BuildLlmPromptCommand { get; private set; }

        public ICommand CreateLlmTemplateXmlDraftCommand { get; private set; }

        public ICommand CreateGuidedSetupStarterXmlCommand { get; private set; }

        public ICommand CreatePinGapIntentXmlDraftCommand { get; private set; }

        public ICommand CreateBlobCountIntentXmlDraftCommand { get; private set; }

        public ICommand CreateContourCountIntentXmlDraftCommand { get; private set; }

        public ICommand RefreshLlmDraftReviewCommand { get; private set; }

        public ICommand NavigateSelectedStepInputLayerCommand { get; private set; }

        public ICommand NavigateSelectedStepOutputLayerCommand { get; private set; }

        public ICommand FocusSelectedRunFailureStepCommand { get; private set; }

        public ICommand LoadSelectedRunSampleImageToInputLayerCommand { get; private set; }

        public ICommand PrepareSelectedRunFailureCorrectionCommand { get; private set; }

        public ICommand OpenSelectedRecentBatchRunEvidenceCommand { get; private set; }

        public ICommand FreezePinArrayGapValidationIdentityCommand { get; private set; }

        public ICommand OpenPinArrayGapValidationRunsCommand { get; private set; }

        public ICommand SelectPreviousPipelinePreviewStepCommand { get; private set; }

        public ICommand SelectNextPipelinePreviewStepCommand { get; private set; }

        public ICommand OpenSelectedStepToolCommand { get; private set; }

        public ICommand LoadSelectedStepParametersCommand { get; private set; }

        public ICommand ResetSelectedStepDisplayDefaultsCommand { get; private set; }

        public ICommand ApplySelectedStepParametersCommand { get; private set; }

        public ICommand MarkSelectedStepEditDirtyCommand { get; private set; }

        public ICommand CopyOperatorHandoffReportCommand { get; private set; }

        public ICommand CopySelectedRecentBatchRunReviewCommand { get; private set; }

        public ICommand RunRecipeGuidedNextActionCommand { get; private set; }

        public ICommand OpenPipelineReviewCommand { get; private set; }

        public ICommand OpenMainRecipeWorkCommand { get; private set; }

        public ICommand ApplyRecipeManagerSelectionToMainCommand { get; private set; }

        public ICommand CancelRecipeNameEditCommand { get; private set; }

        public ICommand ManageBrowsedPipelineCommand { get; private set; }

        public ICommand CancelPipelineNameEditCommand { get; private set; }

        public ICommand OpenRecipeManagerStepSettingsCommand { get; private set; }

        public ICommand OpenRecipeManagerValidationDetailCommand { get; private set; }

        public ICommand RefreshRecipeManagerOptionsCommand { get; private set; }

        public ICommand HandleRecipeManagerCloseCommand { get; private set; }

        public ICommand HandleRecipeAdvancedReviewToggleCommand { get; private set; }

        #endregion

        public string NewRecipeButtonText => OpenVisionLanguageService.T("Workbench.Recipe.NewTitle");

        public string RecipeSelectorToolTipText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.RecipeSelectorToolTipText.SelectOrSwitchRecipe");

        public string ManagerButtonText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.ManagerButtonText.ManageRecipes");

        public string MainRecipeWorkText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.MainRecipeWorkText.InspectionWork");

        public string MainRecipeValidationText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.MainRecipeValidationText.ValidationAndHistory");

        public string MainRecipeBuilderText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.MainRecipeBuilderText.BuildInspection");

        public string MainRecipeLlmText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.MainRecipeLlmText.LLMAssist");

        public string SaveRecipeText => OpenVisionLanguageService.T("Workbench.Menu.SaveRecipe");

        public string SaveRecipeToolTipText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.SaveRecipeToolTipText.SaveTheCurrentRecipeSettings");

        public string RecipeSwitchingTitleText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.RecipeSwitchingTitleText.LoadingRecipe");

        public bool IsSwitchingRecipe
        {
            get => isSwitchingRecipe;
            private set
            {
                if (SetProperty(ref isSwitchingRecipe, value))
                {
                    OnPropertyChanged(nameof(RecipeManagerApplyToMainEnabled));
                }
            }
        }

        public string ManagerButtonShortText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.ManagerButtonShortText.Manage");

        public string ManagerTitleText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.ManagerTitleText.RecipeManager");

        public string RecipeOverviewTabText => OpenVisionLanguageService.T("Log.SummaryMode");

        public string RecipeAdvancedReviewText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.RecipeAdvancedReviewText.AdvancedReview");

        public string RecipeReturnToSummaryText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.RecipeReturnToSummaryText.BackToSummary");

        public string RecipeTechnicalReviewText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.RecipeTechnicalReviewText.SelectedRecipeTechnicalReview");

        public string RecipeOverviewTitleText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.RecipeOverviewTitleText.SelectedRecipe");

        public string RecipeOverviewPipelineText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.RecipeOverviewPipelineText.Pipeline");

        public string RecipeOverviewValidationText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.RecipeOverviewValidationText.Validation");

        public string RecipeManagerApplyToMainText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.RecipeManagerApplyToMainText.OpenWorkWithSelectedInspection");

        public string RecipeManagerNameEditHintText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.RecipeManagerNameEditHintText.RenameF2EnterToSave");

        public string RecipeManagerActivateInspectionText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.RecipeManagerActivateInspectionText.SetActiveInspection");

        public string RecipeManagerBrowseHintText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.RecipeManagerBrowseHintText.SelectToInspectSavedContents");

        public string RecipeManagerEmptyStepsText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.RecipeManagerEmptyStepsText.OpenTheWorkAndAdd");

        public string RecipeManagerInspectionLabelText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.RecipeManagerInspectionLabelText.SavedInspection");

        public string RecipeManagerMainContextLabelText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.RecipeManagerMainContextLabelText.CurrentMainWork");

        public string RecipeManagerStepsLabelText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.RecipeManagerStepsLabelText.SavedStepsAndValues");

        public string RecipeManagerStoredParametersLabelText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.RecipeManagerStoredParametersLabelText.SavedValuesUnitsWhereDefined");

        public string RecipeManagerEditStepSettingsText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.RecipeManagerEditStepSettingsText.EditSettings");

        public string RecipeManagerInspectionSelectorToolTipText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.RecipeManagerInspectionSelectorToolTipText.SelectASavedInspectionThis");

        public string RecipeOverviewSelectedSampleText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.RecipeOverviewSelectedSampleText.CurrentWorkSample");

        public string RecipeOverviewSelectedSampleContextText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.RecipeOverviewSelectedSampleContextText.RunASampleCheckTo");

        public string RecipeOverviewLastResultText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.RecipeOverviewLastResultText.CurrentRecipeCheckResult");

        public bool HasCurrentRecipeSampleExecution =>
            LatestSampleRunSummary?.IsForRecipePipeline(
                SelectedRecipeSummary?.RecipeName,
                SelectedRecipeSummary?.PreviewPipelineName) == true;

        public string RecipeOverviewLastResultValueText => HasCurrentRecipeSampleExecution
            ? LatestSampleRunSummary.CompactText
            : OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.RecipeOverviewLastResultValueText.NotCheckedYet");

        public string RecipeOverviewLastResultToolTipText => HasCurrentRecipeSampleExecution
            ? LatestSampleRunSummary.DisplayText
            : OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.RecipeOverviewLastResultToolTipText.RunASampleCheckWith");

        public string OpenPipelineReviewText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.OpenPipelineReviewText.NextOpenPipeline");

        public string OpenImageListValidationText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.OpenImageListValidationText.ImageListValidation");

        public string OpenImageListValidationToolTipText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.OpenImageListValidationToolTipText.OpensSequentialOKNGImage");

        public string ManagerWorkbenchText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.ManagerWorkbenchText.Library");

        public string RecipeListText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.RecipeListText.RecipeList");

        public string RecipeLibraryText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.RecipeLibraryText.RecipeLibrary");

        public string RecipeLibrarySummaryText => recipeManagerSummaryProjectionOwner.ProjectLibrarySummary(
            RecipeLibraryText,
            RecipeOptions?.Count ?? 0,
            FilteredRecipeOptions?.Count ?? 0);

        public string ReviewWorkspaceText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.ReviewWorkspaceText.SelectedRecipe");

        public string RecipeGuidedSetupText =>
            OpenVisionRecipeGuidedWorkflowPresenter.BuildSetupText(
                SelectedRecipeSummary,
                LatestSampleRunSummary,
                LatestPairRunSummary,
                SelectedSampleOption?.Sample != null);

        public string RecipeGuidedNextActionText =>
            OpenVisionRecipeGuidedWorkflowPresenter.BuildNextActionText(CreateRecipeGuidedWorkflowActionRequest());

        public string RecipeFilterLabelText => OpenVisionLanguageService.T("Localization.Search");

        public string EditRecipeNameLabelText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.EditRecipeNameLabelText.SelectedNewName");

        public string CreateNamedRecipeText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.CreateNamedRecipeText.Create");

        public string DuplicateRecipeText => OpenVisionLanguageService.T("Workbench.Menu.DuplicateStep");

        public string RenameRecipeText => OpenVisionLanguageService.T("Shell.RenameLayerShort");

        public string DeleteRecipeText => OpenVisionLanguageService.T("Workbench.Menu.DeleteStep");

        public string ImportPipelineXmlText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.ImportPipelineXmlText.ImportXML");

        public string ExportPipelineXmlText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.ExportPipelineXmlText.ExportXML");

        public string ExportRecipeReviewBundleText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.ExportRecipeReviewBundleText.ReviewBundle");

        public string RecipeManagerFileActionsText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.RecipeManagerFileActionsText.FileActions");

        public string RecipeManagerActiveInspectionText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.RecipeManagerActiveInspectionText.ActiveInspection");

        public string RecipeManagerBrowsedInspectionText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.RecipeManagerBrowsedInspectionText.BrowsedInspection");

        public string RecipeManagerFileTargetText => (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.RecipeManagerFileTargetText.Target") + " ")
            + RecipeManagerSelectedRecipeName + " / " + RecipeManagerSelectedPipelineName;

        public string RecipeManagerImportImpactText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.RecipeManagerImportImpactText.ImportedXMLBecomesTheSelected");

        public string ExportRecipeReviewBundleToolTipText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.ExportRecipeReviewBundleToolTipText.ExportsXMLAndAReview");

        public string RecipeDetailText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.RecipeDetailText.RecipeDetails");

        public string RecipePipelineTabText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.RecipePipelineTabText.InspectionSetup");

        public string RecipeGuidedSetupTabText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.MainRecipeBuilderText.BuildInspection");

        public string RecipeLlmXmlTabText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.RecipeLlmXmlTabText.LLMXML");

        public string RecipeLlmBrowserAssistTabText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.RecipeLlmBrowserAssistTabText.WebAssist");

        public string RecipePreviewTabText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.RecipePreviewTabText.StepPreview");

        public string DuplicateFromSampleText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.DuplicateFromSampleText.SampleCopy");

        public string PipelineListText => OpenVisionLanguageService.T("Workbench.Manager.Pipelines");

        public string PipelineListSummaryText => recipePipelineOptionProjectionOwner.ProjectListSummary(
            PipelineListText,
            PipelineOptions?.Count ?? 0,
            FilteredPipelineOptions?.Count ?? 0);

        public string PipelineFilterLabelText => OpenVisionLanguageService.T("Localization.Search");

        public string PipelineNameText => OpenVisionLanguageService.T("Workbench.Pipeline.Name");

        public string ActivatePipelineText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.ActivatePipelineText.Active");

        public string DuplicatePipelineText => OpenVisionLanguageService.T("Workbench.Menu.DuplicateStep");

        public string RenamePipelineText => OpenVisionLanguageService.T("Shell.RenameLayerShort");

        public string DeletePipelineText => OpenVisionLanguageService.T("Workbench.Menu.DeleteStep");

        public string SampleSourceText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.SampleSourceText.SampleSource");

        public string SampleAcceptanceText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.SampleAcceptanceText.SampleAcceptance");

        public string SampleCheckResultText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.SampleCheckResultText.SampleCheckResult");

        public string PairCheckResultText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.PairCheckResultText.GoodBadPairCheck");

        public string SampleMatrixText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.SampleMatrixText.SampleMatrix");

        public string SampleMatrixSummaryText =>
            OpenVisionRecipeSampleMatrixPresenter.BuildSummaryText(
                SampleMatrixRows,
                SelectedSampleOption?.Sample);

        public string SelectedSampleMatrixReviewText =>
            SelectedSampleMatrixRow?.ReviewText
            ?? OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.SelectedSampleMatrixReviewText.SelectASampleMatrixRow");

        public string RecentBatchRunsText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.RecentBatchRunsText.RecentPairCheckRuns");

        public string RecentBatchRunSampleResultsText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.RecentBatchRunSampleResultsText.SelectedRunSampleResults");

        public string RecentBatchRunNgOnlyText => SelectedRecentBatchRunOption?.IsJudgmentSuite == true
            ? OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.RecentBatchRunNgOnlyText.MisclassifiedOnly")
            : OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.RecentBatchRunNgOnlyText.NGOnly");

        public string RecentBatchRunNgFilterSummaryText =>
            OpenVisionRecipeRunHistoryPresenter.BuildNgFilterSummaryText(
                SelectedRecentBatchRunOption,
                ShowRecentBatchNgOnly);

        public string RecentBatchRunReviewQueueOnlyText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.RecentBatchRunReviewQueueOnlyText.ReviewQueue");

        public string RecentBatchRunReviewQueueSummaryText =>
            OpenVisionRecipeRunHistoryPresenter.BuildReviewQueueSummaryText(SelectedRecentBatchRunOption);

        public string RecentBatchRunComparisonText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.RecentBatchRunComparisonText.BenchmarkRegressionDiff");

        public string RecentBatchRunStepTimingText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.RecentBatchRunStepTimingText.StepBottlenecks");

        public string BenchmarkBaselineRunText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.BenchmarkBaselineRunText.BaselineRun");

        public string RecentBatchRunComparisonSummaryText =>
            OpenVisionRecipeRunHistoryPresenter.BuildComparisonSummaryText(
                SelectedRecentBatchRunOption,
                SelectedBenchmarkBaselineRunOption,
                OpenVisionRecipeRunHistoryPresenter.ResolveBaselineRunOption(
                    SelectedBenchmarkBaselineRunOption,
                    SelectedRecentBatchRunOption,
                    RecentBatchRunOptions),
                RecentBatchRunComparisonRows);

        public string SelectedRecentBatchRunComparisonReviewText =>
            SelectedRecentBatchRunComparisonRow?.ReviewText
            ?? OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.SelectedRecentBatchRunComparisonReviewText.SelectADiffRowTo");

        public string SelectedRecentBatchRunReviewLabelText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.SelectedRecentBatchRunReviewLabelText.SelectedRunReview");

        public string SelectedRecentBatchRunReviewText =>
            OpenVisionRecipeRunReviewPresenter.BuildSelectedBatchRunReviewText(
                SelectedRecentBatchRunOption,
                SelectedRecentBatchSampleResultOption,
                FindPipelinePreviewStep(SelectedRecentBatchSampleResultOption?.FailedStep));

        public string CopySelectedRecentBatchRunReviewText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.CopySelectedRecentBatchRunReviewText.CopyReview");

        public string OpenSelectedRecentBatchRunEvidenceText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.OpenSelectedRecentBatchRunEvidenceText.ReviewResultInPipelineReview");

        public string CatalogBenchmarkText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.CatalogBenchmarkText.CatalogBenchmark");

        public string RunCatalogBenchmarkText =>
            executionSession.IsCatalogBenchmarkRunning ? OpenVisionLanguageService.T("PipelineReview.Progress.Running") : OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.RunCatalogBenchmarkText.RunCatalog");

        public string RunCatalogBenchmarkShortText =>
            executionSession.IsCatalogBenchmarkRunning ? OpenVisionLanguageService.T("Workbench.Status.Running") : OpenVisionLanguageService.T("AiRecipe.Catalog");

        public string CatalogBenchmarkSummaryText =>
            LatestCatalogBenchmarkSummary?.CompactText
            ?? OpenVisionRecipeCatalogBenchmarkSummary.Empty.CompactText;

        public string CatalogBenchmarkDetailText =>
            LatestCatalogBenchmarkSummary?.DetailText
            ?? OpenVisionRecipeCatalogBenchmarkSummary.Empty.DetailText;

        public string ValidationSuiteText => OpenVisionLanguageService.T("Recipe.Fields.Suite");

        public string ValidationSuiteScopeLabelText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.ValidationSuiteScopeLabelText.Scope");

        public string RunValidationSuiteText =>
            executionSession.IsValidationSuiteRunning
                ? OpenVisionLanguageService.T("PipelineReview.Progress.Running")
                : IsLocalValidationSetSelected
                    ? OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.RunValidationSuiteText.RunImageList")
                    : OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.RunValidationSuiteText.RunSuite");

        public string StopValidationSuiteText => executionSession.StopRequested
            ? OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.StopValidationSuiteText.Stopping")
            : OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.StopValidationSuiteText.Stop");

        public bool IsLocalValidationSetRunning => executionSession.IsLocalValidationSetRunning;

        public string ValidationSuiteSummaryText =>
            OpenVisionRecipeValidationSetPresenter.BuildValidationSuiteSummaryText(
                selectedRecipeName,
                SelectedPipelineOption?.PipelineName,
                SelectedValidationSuiteScopeOption?.DisplayText,
                IsLocalValidationSetSelected,
                ValidationSetSelectionSummaryText,
                SelectedSampleOption?.SampleName,
                LatestSampleRunSummary?.CompactText,
                LatestPairRunSummary?.CompactText,
                LatestCatalogBenchmarkSummary?.CompactText);

        public string ValidationSetText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.ValidationSetText.LocalValidationSet");

        public string ValidationSetSelectionLabelText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.ValidationSetSelectionLabelText.Set");

        public string NewValidationSetNameLabelText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.NewValidationSetNameLabelText.NewName");

        public string CreateValidationSetText => OpenVisionLanguageService.T("Workbench.Recipe.Create");

        public string DeleteValidationSetText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.DeleteValidationSetText.DeleteSet");

        public string ValidationSetPendingNotesLabelText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.ValidationSetPendingNotesLabelText.NewImageNotes");

        public string ValidationSetVariantIdLabelText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.ValidationSetVariantIdLabelText.Variant");

        public string ValidationSetMetricNameLabelText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.ValidationSetMetricNameLabelText.ExpectedMetric");

        public string ValidationSetMetricMinimumLabelText => OpenVisionLanguageService.T("PropertyGrid.HsvRange.Minimum");

        public string ValidationSetMetricMaximumLabelText => OpenVisionLanguageService.T("PropertyGrid.HsvRange.Maximum");

        public string ApplyValidationSetVariantContractText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.ApplyValidationSetVariantContractText.ApplySelected");

        public string ResetValidationSetVariantContractText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.ResetValidationSetVariantContractText.Reset");

        public string ValidationSetVariantContractToolTipText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.ValidationSetVariantContractToolTipText.ShowsAndEditsTheSelected");

        public string AddValidationSetOkImagesText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.AddValidationSetOkImagesText.AddOKImages");

        public string AddValidationSetNgImagesText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.AddValidationSetNgImagesText.AddNGImages");

        public string ValidationSetFolderBatchLabelText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.ValidationSetFolderBatchLabelText.FolderBatch");

        public string AddValidationSetOkFolderText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.AddValidationSetOkFolderText.LoadOKFolder");

        public string AddValidationSetNgFolderText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.AddValidationSetNgFolderText.LoadNGFolder");

        public string AddValidationSetFolderToolTipText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.AddValidationSetFolderToolTipText.AddsSupportedImagesDirectlyIn");

        public string RepairValidationSetImagePathText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.RepairValidationSetImagePathText.RepairMissing");

        public string RepairValidationSetImagePathToolTipText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.RepairValidationSetImagePathToolTipText.ConnectsTheSelectedMissingImage");

        public string RemoveValidationSetImageText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.RemoveValidationSetImageText.RemoveSelected");

        public string ValidationSetSelectionSummaryText =>
            OpenVisionRecipeValidationSetPresenter.BuildSelectionSummaryText(
                validationSetDocumentOwner.StorageReady,
                SelectedValidationSetOption,
                ValidationSetImageRows);

        public string ValidationSetEvidenceText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.ValidationSetEvidenceText.ValidationEvidence");

        public string ValidationSetExpectedLabelText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.ValidationSetExpectedLabelText.ExpectedOKNG");

        public string ValidationSetAcceptanceLabelText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.ValidationSetAcceptanceLabelText.AcceptanceGate");

        public string ValidationSetCalibrationLabelText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.ValidationSetCalibrationLabelText.Calibration");

        public string ValidationSetNextActionLabelText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.ValidationSetNextActionLabelText.NextAction");

        public string ValidationSetExpectedText =>
            OpenVisionRecipeValidationSetPresenter.BuildExpectedText(
                validationSetDocumentOwner.StorageReady,
                SelectedValidationSetOption);

        public string ValidationSetAcceptanceText => BuildValidationSetAcceptanceText();

        public string ValidationSetCalibrationText => BuildValidationSetCalibrationText();

        public string ValidationSetNextActionText =>
            OpenVisionRecipeValidationSetPresenter.BuildNextActionText(
                executionSession.IsValidationSuiteRunning,
                validationSetDocumentOwner.StorageReady,
                SelectedValidationSetOption,
                SelectedPipelineOption != null);

        public string SelectedRecentBatchRunReviewCopyStatusText
        {
            get => selectedRecentBatchRunReviewCopyStatusText;
            private set => SetProperty(ref selectedRecentBatchRunReviewCopyStatusText, value ?? string.Empty);
        }

        public string ValidationSuiteStatusText
        {
            get => executionSession.StatusText;
            private set => executionSession.SetStatus(value);
        }

        public string RunSelectedSampleCheckText => executionSession.IsSampleCheckRunning ? OpenVisionLanguageService.T("PipelineReview.Progress.Running") : OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.RunSelectedSampleCheckText.RunCheck");

        public string RunSelectedSamplePairCheckText => executionSession.IsPairCheckRunning ? OpenVisionLanguageService.T("PipelineReview.Progress.Running") : OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.RunSelectedSamplePairCheckText.RunPair");

        public string CreateValidationSetFromSelectedPairText =>
            OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.CreateValidationSetFromSelectedPairText.SavePairAsSet");

        public string CreateValidationSetFromSelectedPairToolTipText =>
            OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.CreateValidationSetFromSelectedPairToolTipText.SaveTheSelectedCatalogOK");

        public string SelectedSampleAcceptanceSummaryText =>
            SelectedSampleOption?.AcceptanceSummaryText ?? OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.SelectedSampleAcceptanceSummaryText.SelectASampleToReview");

        public string OperatorReviewText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.OperatorReviewText.OperatorReview");

        public string PipelineVariantComparisonText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.PipelineVariantComparisonText.PipelineVariantComparison");

        public string PipelineVariantComparisonReport => BuildPipelineVariantComparisonReport();

        public string PipelineReviewTabText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.PipelineReviewTabText.Review");

        public string PipelineReportTabText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.PipelineReportTabText.Report");

        public string PipelineRunHistoryTabText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.PipelineRunHistoryTabText.Runs");

        public string PipelineStepSettingsTabText => OpenVisionLanguageService.T("PipelineReview.Guide.Current");

        public string PipelineXmlStepTabText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.PipelineXmlStepTabText.TechnicalXML");

        public string OperatorRunReviewLabelText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.OperatorRunReviewLabelText.RunReviewSummary");

        public string OperatorRunReviewText =>
            OpenVisionRecipeRunReviewPresenter.BuildOperatorRunReviewText(
                SelectedRecipeSummary,
                LatestSampleRunSummary,
                LatestPairRunSummary)
            + OpenVisionRecipeRunReviewPresenter.BuildSelectedPairRoleSuffix(SelectedPairSampleResult);

        public string OperatorDecisionBoardText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.OperatorDecisionBoardText.OperatorDecisionBoard");

        public string OperatorValidationChecklistText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.OperatorValidationChecklistText.ValidationChecklist");

        public IReadOnlyList<OpenVisionRecipeOperatorValidationRow> OperatorValidationChecklistRows => BuildOperatorDecisionPresentation().ValidationRows;

        public string OperatorResultChannelsText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.OperatorResultChannelsText.JudgementOutputs");

        public IReadOnlyList<OpenVisionRecipeOperatorResultChannelRow> OperatorResultChannelRows => BuildOperatorDecisionPresentation().ResultChannels;

        public IReadOnlyList<OpenVisionRecipeOperatorResultChannelRow> OperatorResultChannelBoardRows => BuildOperatorDecisionPresentation().ResultChannels;

        public string OperatorDecisionXmlCardText => BuildOperatorDecisionPresentation().XmlCardText;

        public string OperatorDecisionSampleCardText => BuildOperatorDecisionPresentation().SampleCardText;

        public string OperatorDecisionPairCardText => BuildOperatorDecisionPresentation().PairCardText;

        public string OperatorDecisionSummaryStatusText => BuildOperatorDecisionPresentation().SummaryStatusText;

        public string OperatorDecisionNextActionText => BuildOperatorDecisionPresentation().NextActionText;

        public string OperatorDecisionEvidenceText => BuildOperatorDecisionPresentation().EvidenceText;

        public string OperatorHandoffReportText => BuildOperatorDecisionPresentation().HandoffReportText;

        public string CopyOperatorHandoffReportText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.CopyOperatorHandoffReportText.CopyReport");

        public string OperatorHandoffReportStatusText
        {
            get => operatorHandoffReportStatusText;
            private set => SetProperty(ref operatorHandoffReportStatusText, value ?? string.Empty);
        }

        public string FailureReviewLabelText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.FailureReviewLabelText.FailedStepRerunComparison");

        public string FailureReviewText => OpenVisionRecipePipelineStepReviewPresenter.BuildFailureReviewText(
            SelectedPipelinePreviewStep,
            SelectedPairSampleResult,
            SelectedRecentBatchSampleResultOption);

        public string ViewFailureInputLayerText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.ViewFailureInputLayerText.ViewInput");

        public string ViewFailureOutputLayerText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.ViewFailureOutputLayerText.ViewOutput");

        public string FocusSelectedRunFailureStepText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.FocusSelectedRunFailureStepText.FailedStep");

        public string LoadSelectedRunSampleImageToInputLayerText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.LoadSelectedRunSampleImageToInputLayerText.SampleInput");

        public string PrepareSelectedRunFailureCorrectionText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.PrepareSelectedRunFailureCorrectionText.PrepareCorrection");

        public string PrepareSelectedRunFailureCorrectionToolTipText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.PrepareSelectedRunFailureCorrectionToolTipText.LoadTheFailedStepAnd");

        public string RerunFailurePairCheckText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.RerunFailurePairCheckText.RerunGoodBad");

        public string CorrectedOutputRerunText => IsSelectedStepEditDirty
            ? OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.CorrectedOutputRerunText.ApplyBeforeRerun")
            : IsSelectedRunLocalValidationSet()
                ? OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.CorrectedOutputRerunText.RerunSameSet")
                : RerunFailurePairCheckText;

        public string CorrectedOutputRerunToolTipText
        {
            get
            {
                if (IsSelectedStepEditDirty)
                {
                    return OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.CorrectedOutputRerunToolTipText.APendingStepEditMust");
                }

                if (!IsSelectedRunLocalValidationSet())
                {
                    return OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.CorrectedOutputRerunToolTipText.ExplicitlyRerunTheCurrentCatalog");
                }

                return TryResolveSelectedRunValidationSet(
                        out OpenVisionRecipeValidationSetOption option,
                        out string reason)
                    ? (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.CorrectedOutputRerunToolTipText.ExplicitlyRerunTheSameValidation") + " ")
                        + option.Name
                    : reason;
            }
        }

        public string LoadFailureStepParametersText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.LoadFailureStepParametersText.ReviewParameters");

        public string LlmXmlValidationReportText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.LlmXmlValidationReportText.LLMXMLValidationReport");

        public string PipelinePreviewStepListText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.PipelinePreviewStepListText.PipelinePreviewStepList");

        public string PipelineStepComparisonText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.PipelineStepComparisonText.StepComparison");

        public string PipelineSelectedStepDetailText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.PipelineSelectedStepDetailText.SelectCurrentStep");

        public string PipelineWidenImageText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.PipelineWidenImageText.WidenImage");

        public string PipelineExpandToolRailText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.PipelineExpandToolRailText.ExpandTools");

        public string PipelineSelectedStepRouteText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.PipelineSelectedStepRouteText.InputOutputLayers");

        public string PipelineSelectedStepInputLayerText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.PipelineSelectedStepInputLayerText.InputLayer");

        public string PipelineSelectedStepOutputLayerText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.PipelineSelectedStepOutputLayerText.OutputLayer");

        public string PipelineSelectedStepAcceptanceText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.ValidationSetAcceptanceLabelText.AcceptanceGate");

        public string PipelineSelectedStepParametersText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.PipelineSelectedStepParametersText.FullParameters");

        public string PipelineSelectedStepRoiTemplateText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.PipelineSelectedStepRoiTemplateText.ROITemplate");

        public string PipelineSelectedStepPropertyGridText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.PipelineSelectedStepPropertyGridText.CurrentStepSettings");

        public string PipelineStepFlowText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.PipelineStepFlowText.StepFlowFocus");

        public string PipelineSelectedStepOperatorContextText => OpenVisionRecipePipelineStepReviewPresenter.BuildOperatorContext(
            SelectedPipelinePreviewStep,
            SelectedPairSampleResult,
            SelectedRecentBatchSampleResultOption,
            SelectedRecentBatchRunComparisonRow);

        public string PipelineStepFlowReviewText => OpenVisionRecipePipelineStepReviewPresenter.BuildStepFlowReview(
            SelectedRecipeSummary?.PipelinePreviewSteps ?? Array.Empty<OpenVisionRecipePipelineStepPreview>(),
            SelectedPipelinePreviewStep,
            GetPipelinePreviewStepByOffset(-1),
            GetPipelinePreviewStepByOffset(1));

        public string BranchOutputComparisonText => OpenVisionRecipePipelineStepReviewPresenter.BuildBranchOutputComparisonText(
            SelectedRecipeSummary?.PipelinePreviewSteps ?? Array.Empty<OpenVisionRecipePipelineStepPreview>(),
            SelectedPipelinePreviewStep);

        public IReadOnlyList<OpenVisionRecipeBranchOutputComparisonRow> BranchOutputComparisonRows =>
            OpenVisionRecipePipelineStepReviewPresenter.BuildBranchOutputComparisonRows(
                SelectedRecipeSummary?.PipelinePreviewSteps ?? Array.Empty<OpenVisionRecipePipelineStepPreview>(),
                SelectedPipelinePreviewStep);

        public string PreviousPipelineStepText => OpenVisionRecipePipelineStepReviewPresenter.BuildStepSlotText(
            GetPipelinePreviewStepByOffset(-1),
            OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.PreviousPipelineStepText.NoPreviousStep"));

        public string CurrentPipelineStepText => OpenVisionRecipePipelineStepReviewPresenter.BuildStepSlotText(
            SelectedPipelinePreviewStep,
            OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.CurrentPipelineStepText.NoSelectedStep"));

        public string NextPipelineStepText => OpenVisionRecipePipelineStepReviewPresenter.BuildStepSlotText(
            GetPipelinePreviewStepByOffset(1),
            OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.NextPipelineStepText.NoNextStep"));

        public string SelectPreviousPipelineStepText => OpenVisionLanguageService.T("PipelineReview.PreviousStep");

        public string SelectNextPipelineStepText => OpenVisionLanguageService.T("Workbench.Llm.Next");

        public string LoadSelectedStepParametersText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.LoadSelectedStepParametersText.LoadParameters");

        public string ResetSelectedStepDisplayDefaultsText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.ResetSelectedStepDisplayDefaultsText.DisplayDefaults");

        public string ApplySelectedStepParametersText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.ApplySelectedStepParametersText.ApplyToXML");

        public string CorrectedOutputReviewLabelText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.CorrectedOutputReviewLabelText.CorrectedOutputReview");

        public string CorrectedOutputReviewText =>
            string.IsNullOrWhiteSpace(selectedStepEditSession.CorrectedOutputReviewText)
                ? OpenVisionRecipePipelineStepReviewPresenter.BuildCorrectedOutputReviewText(
                    SelectedPipelinePreviewStep,
                    selectedStepEditSession.IsDirty,
                    SelectedStepEditObject,
                    IsSelectedRunLocalValidationSet())
                : selectedStepEditSession.CorrectedOutputReviewText;

        public string OpenSelectedStepToolText =>
            SelectedPipelinePreviewStep?.EditorActionText
            ?? OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.OpenSelectedStepToolText.OpenTool");

        public string LlmAssistantText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.LlmAssistantText.GuidedSetupLLMAssistant");

        public string GuidedSetupNoLlmText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.GuidedSetupNoLlmText.CreateADraftXMLFrom");

        public string GuidedSetupIntentLabelText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.GuidedSetupIntentLabelText.InspectionIntent");

        public string GuidedSetupSelectedSampleLabelText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.GuidedSetupSelectedSampleLabelText.SelectedSample");

        public string GuidedSetupCreateStarterText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.GuidedSetupCreateStarterText.CreateDraftXML");

        public bool IsGuidedSetupDraftStale => isGuidedSetupDraftStale;

        public string GuidedSetupDraftLabelText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.GuidedSetupDraftLabelText.GeneratedDraftXMLLLMOptional")
            + (IsGuidedSetupDraftStale
                ? OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.GuidedSetupDraftLabelText.SettingsChangedCreateTheDraft")
                : string.Empty);

        public string GuidedSetupNextText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.GuidedSetupNextText.NextReviewTheGeneratedDraft");

        public string GuidedSetupActionBoundaryText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.GuidedSetupActionBoundaryText.CreateDraftXMLGeneratesAn");

        private const string GuidedSetupStarterXmlNoAutoRunContract =
            "Starter XML creation only updates the draft; it does not create layers, import a recipe, Preview, or Run.";

        public string GuidedSetupSummaryText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.GuidedSetupSummaryText.ChooseAnInspectionIntentAnd");

        public string GuidedSetupReadinessText =>
            OpenVisionRecipeGuidedSetupReadinessPresenter.BuildReadinessText(SelectedLlmToolTemplate);

        public string OpenLlmGuidedSetupText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.OpenLlmGuidedSetupText.SetUpInspection");

        public bool IsGuidedSetupIntentInputReady =>
            OpenVisionRecipeGuidedSetupReadinessPresenter.Evaluate(CreateGuidedSetupReadinessInput()).IsReady;

        public string GuidedSetupIntentInputStatusText =>
            OpenVisionRecipeGuidedSetupReadinessPresenter.Evaluate(CreateGuidedSetupReadinessInput()).Text;

        public string LlmToolTemplateText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.GuidedSetupIntentLabelText.InspectionIntent");

        public string LlmInspectionGoalLabelText => OpenVisionLanguageService.T("Workbench.Llm.Goal");

        public string LlmDetectionPointLabelText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.LlmDetectionPointLabelText.DetectionPoints");

        public string PinGapIntentSkillText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.PinGapIntentSkillText.PinGapSkill");

        public string PinGapIntentRoiLabelText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.PinGapIntentRoiLabelText.ROISamples");

        public string PinGapIntentDistanceMinLabelText => OpenVisionLanguageService.T("Recipe.Fields.Min") + " " + PinGapIntentUnitText;

        public string PinGapIntentDistanceMaxLabelText => OpenVisionLanguageService.T("Recipe.Fields.Max") + " " + PinGapIntentUnitText;

        public string PinGapIntentRangeMaxLabelText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.PinGapIntentRangeMaxLabelText.Range");

        public string PinGapIntentScaleLabelText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.PinGapIntentScaleLabelText.MmPx");

        public string CreatePinGapIntentXmlText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.GuidedSetupCreateStarterText.CreateDraftXML");

        public string SuggestPinGapIntentRoiSamplesText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.SuggestPinGapIntentRoiSamplesText.SampleROI");

        public string DarkBandGapIntentSkillText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.DarkBandGapIntentSkillText.DarkBandGapMeasurement");

        public string DarkBandGapIntentRoiLabelText => OpenVisionLanguageService.T("Recipe.Fields.CoarseRoi");

        public string DarkBandGapIntentBoundaryText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.DarkBandGapIntentBoundaryText.PXMeasurementOnlyBlueUpper");

        public string HybridRelativeRoiIntentSkillText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.HybridRelativeRoiIntentSkillText.LocatorAlignedRelativeROIGap");

        public string HybridLocatorTemplateLabelText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.HybridLocatorTemplateLabelText.LocatorTemplate");

        public string HybridSearchRoiLabelText => OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.SearchROI");

        public string HybridReferencePoseLabelText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.HybridReferencePoseLabelText.ReferencePose");

        public string HybridRelativeRoiLabelText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.HybridRelativeRoiLabelText.MeasurementROI");

        public string HybridScoreMinimumLabelText => "SCORE_MIN";

        public string HybridScoreMarginLabelText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.HybridScoreMarginLabelText.ScoreMargin");

        public string HybridAngleRangeLabelText => OpenVisionLanguageService.T("PropertyGrid.Type.MatchingProperty.FIND_ANGLE_MIN.DisplayName");

        public string HybridScaleRatioRangeLabelText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.HybridScaleRatioRangeLabelText.ScaleRatio");

        public string HybridMinimumValidPixelRatioLabelText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.HybridMinimumValidPixelRatioLabelText.MinValidRatio");

        public string HybridRelativeRoiBoundaryText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.HybridRelativeRoiBoundaryText.MatchingFindsPositionAngleScale");

        public string PinGapIntentWorkflowText =>
            (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.PinGapIntentWorkflowText.Gates") + " ")
            + PinGapIntentAverageMetricName
            + " "
            + PinGapIntentDistanceMinText
            + ".."
            + PinGapIntentDistanceMaxText
            + " "
            + PinGapIntentUnitText
            + ", "
            + PinGapIntentRangeMetricName
            + " <= "
            + PinGapIntentRangeMaxText
            + " "
            + PinGapIntentUnitText
            + OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.PinGapIntentWorkflowText.PIXELPERMMMmPx")
            + OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.PinGapIntentWorkflowText.DefaultWholePinArraySamples");

        public string PinGapIntentCalibrationReviewText =>
            OpenVisionRecipeIntentFeedbackPresenter.BuildPinGapCalibrationReviewText(
                IsPinGapPixelOnly,
                PinGapIntentDistanceMinText,
                PinGapIntentDistanceMaxText,
                PinGapIntentRangeMaxText,
                PinGapIntentScaleText);

        public string PinGapIntentFeedbackText =>
            OpenVisionLanguageService.T(IsPinGapPixelOnly
                ? "Recipe.PinGap.FeedbackPixels"
                : "Recipe.PinGap.FeedbackCalibrated");

        public string PinGapIntentLatestRunText =>
            OpenVisionRecipeIntentFeedbackPresenter.BuildPinGapLatestRunText(
                LatestSampleRunSummary,
                IsPinGapPixelOnly,
                PinGapIntentDistanceMinText,
                PinGapIntentDistanceMaxText,
                PinGapIntentRangeMaxText);

        public string PinArrayGapRoiLabelText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.PinArrayGapRoiLabelText.RowROIS");

        public string PinArrayGapPolarityLabelText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.PinArrayGapPolarityLabelText.PinPolarity");

        public string PinArrayGapMeasurementLabelText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.PinArrayGapMeasurementLabelText.Measurement");

        public string PinArrayGapRangeMaxLabelText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.PinArrayGapRangeMaxLabelText.RangeMaxPx");

        public string PinArrayGapDarkThresholdLabelText => "DarkThreshold";

        public string PinArrayGapMinDarkCoverageRatioLabelText => OpenVisionLanguageService.T("Recipe.Fields.DarkRatio");

        public string PinArrayGapMinPinWidthLabelText => OpenVisionLanguageService.T("Recipe.Fields.PinWidth");

        public string PinArrayGapMaxPinBreakWidthLabelText => OpenVisionLanguageService.T("Recipe.Fields.Break");

        public string PinArrayGapMinGapWidthLabelText => OpenVisionLanguageService.T("Recipe.Fields.Gap");

        public string PinArrayGapIntentContractText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.PinArrayGapIntentContractText.EachROIMustContainOne");

        public string PinArrayGapValidationSetsLabelText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.PinArrayGapValidationSetsLabelText.PhaseSets");

        public string PinArrayGapTrainLabelText => "Train";

        public string PinArrayGapValidationLabelText => "Validation";

        public string PinArrayGapTestLabelText => "Test";

        public string FreezePinArrayGapValidationIdentityText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.FreezePinArrayGapValidationIdentityText.FreezeIdentity");

        public string OpenPinArrayGapValidationRunsText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.OpenPinArrayGapValidationRunsText.OpenExplicitRuns");

        public string PinArrayGapValidationBoundaryText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.PinArrayGapValidationBoundaryText.FreezeRecordsXMLSetHashes");

        public string BlobCountIntentSkillText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.BlobCountIntentSkillText.BlobCountSkill");

        public string BlobCountIntentRoiLabelText => OpenVisionLanguageService.T("PropertyGrid.Category.ROI");

        public string BlobCountIntentThresholdLabelText => OpenVisionLanguageService.T("Threshold.Title");

        public string BlobCountIntentMinCountLabelText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.BlobCountIntentMinCountLabelText.MinCount");

        public string BlobCountIntentMaxCountLabelText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.BlobCountIntentMaxCountLabelText.MaxCount");

        public string BlobCountIntentMinAreaLabelText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.BlobCountIntentMinAreaLabelText.MinArea");

        public string BlobCountIntentMaxAreaLabelText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.BlobCountIntentMaxAreaLabelText.MaxArea");

        public string CreateBlobCountIntentXmlText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.GuidedSetupCreateStarterText.CreateDraftXML");

        public string BlobCountIntentWorkflowText =>
            (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.BlobCountIntentWorkflowText.GatesResultCount") + " ")
            + BlobCountIntentMinCountText
            + ".."
            + BlobCountIntentMaxCountText
            + (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.BlobCountIntentWorkflowText.Area") + " ")
            + BlobCountIntentMinAreaText
            + ".."
            + BlobCountIntentMaxAreaText
            + OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.BlobCountIntentWorkflowText.NextBlobCountXMLValidate");

        public string BlobCountIntentFeedbackText =>
            OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.BlobCountIntentFeedbackText.FeedbackCountNGMeansTune");

        public string BlobCountIntentLatestRunText =>
            OpenVisionRecipeIntentFeedbackPresenter.BuildBlobCountLatestRunText(
                LatestSampleRunSummary,
                BlobCountIntentMinCountText,
                BlobCountIntentMaxCountText);

        public string ContourCountIntentSkillText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.ContourCountIntentSkillText.ContourCountSizeSkill");

        public string ContourCountIntentRoiLabelText => OpenVisionLanguageService.T("PropertyGrid.Category.ROI");

        public string ContourCountIntentThresholdLabelText => OpenVisionLanguageService.T("Threshold.Title");

        public string ContourCountIntentMinCountLabelText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.BlobCountIntentMinCountLabelText.MinCount");

        public string ContourCountIntentMaxCountLabelText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.BlobCountIntentMaxCountLabelText.MaxCount");

        public string ContourCountIntentMinAreaLabelText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.BlobCountIntentMinAreaLabelText.MinArea");

        public string ContourCountIntentMaxAreaLabelText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.BlobCountIntentMaxAreaLabelText.MaxArea");

        public string CreateContourCountIntentXmlText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.GuidedSetupCreateStarterText.CreateDraftXML");

        public string ContourCountIntentWorkflowText =>
            (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.BlobCountIntentWorkflowText.GatesResultCount") + " ")
            + ContourCountIntentMinCountText
            + ".."
            + ContourCountIntentMaxCountText
            + (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.ContourCountIntentWorkflowText.AreaMax") + " ")
            + ContourCountIntentMaxAreaText
            + OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.ContourCountIntentWorkflowText.ReviewOverlayNextContourXML");

        public string ContourCountIntentFeedbackText =>
            OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.ContourCountIntentFeedbackText.FeedbackCountNGMeansTune");

        public string ContourCountIntentLatestRunText =>
            OpenVisionRecipeIntentFeedbackPresenter.BuildContourCountLatestRunText(
                LatestSampleRunSummary,
                ContourCountIntentMinCountText,
                ContourCountIntentMaxCountText,
                ContourCountIntentMaxAreaText);

        public string MatchingIntentTemplatePathLabelText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.MatchingIntentTemplatePathLabelText.TemplatePath");

        public string MatchingIntentSearchRoiLabelText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.MatchingIntentSearchRoiLabelText.SearchROI");

        public string MatchingIntentScoreMinLabelText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.MatchingIntentScoreMinLabelText.MinScore");

        public string MatchingIntentExpectedCountLabelText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.MatchingIntentExpectedCountLabelText.ExpectedCount");

        public string FeatureMatchingIntentTemplatePathLabelText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.FeatureMatchingIntentTemplatePathLabelText.FeatureTemplate");

        public string FeatureMatchingIntentScopeLabelText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.FeatureMatchingIntentScopeLabelText.InspectionScope");

        public string FeatureMatchingIntentScopeValueText => OpenVisionLanguageService.T("VisionTool.Review.FullImage");

        public string FeatureMatchingIntentScoreMinLabelText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.FeatureMatchingIntentScoreMinLabelText.RatioMin");

        public string FeatureMatchingIntentRansacReprojThresholdLabelText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.FeatureMatchingIntentRansacReprojThresholdLabelText.RANSACPx");

        public string FeatureMatchingIntentAcceptanceScoreMinLabelText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.FeatureMatchingIntentAcceptanceScoreMinLabelText.ScoreMaxMin");

        public string EdgeBasedIntentTemplatePathLabelText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.EdgeBasedIntentTemplatePathLabelText.EdgeTemplate");

        public string EdgeBasedIntentScopeLabelText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.FeatureMatchingIntentScopeLabelText.InspectionScope");

        public string EdgeBasedIntentScopeValueText => OpenVisionLanguageService.T("VisionTool.Review.FullImage");

        public string EdgeBasedIntentScoreMinLabelText => OpenVisionLanguageService.T("PropertyGrid.Property.SCORE_MIN.DisplayName");

        public string EdgeBasedIntentSearchCountLabelText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.EdgeBasedIntentSearchCountLabelText.SearchCount");

        public string EdgeBasedIntentCannyLowLabelText => OpenVisionLanguageService.T("Recipe.Fields.CannyLow");

        public string EdgeBasedIntentCannyHighLabelText => OpenVisionLanguageService.T("Recipe.Fields.CannyHigh");

        public string EdgeBasedIntentAcceptanceScoreMinLabelText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.FeatureMatchingIntentAcceptanceScoreMinLabelText.ScoreMaxMin");

        public string ReferenceDifferencePath1LabelText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.ReferenceDifferencePath1LabelText.GoodReference");

        public string ReferenceDifferencePath2LabelText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.ReferenceDifferencePath2LabelText.GoodReference");

        public string ReferenceDifferencePath3LabelText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.ReferenceDifferencePath3LabelText.GoodReference");

        public string ReferenceDifferencePath4LabelText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.ReferenceDifferencePath4LabelText.GoodReference");

        public string ReferenceDifferenceThresholdLabelText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.ReferenceDifferenceThresholdLabelText.DifferenceThreshold");

        public string ReferenceDifferenceMinimumAreaLabelText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.ReferenceDifferenceMinimumAreaLabelText.MinDefectArea");

        public string ReferenceDifferenceMaximumAreaLabelText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.ReferenceDifferenceMaximumAreaLabelText.MaxDefectArea");

        public string ReferenceDifferenceBoundaryText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.ReferenceDifferenceBoundaryText.TheOperatorExplicitlyApprovesEach");

        public string MeanIntentRoiLabelText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.MeanIntentRoiLabelText.ROIOptional");

        public string MeanIntentTypeLabelText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.MeanIntentTypeLabelText.MeanType");

        public string MeanIntentMinimumLabelText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.MeanIntentMinimumLabelText.MinGV");

        public string MeanIntentMaximumLabelText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.MeanIntentMaximumLabelText.MaxGV");

        public string LlmResultChannelContractSummaryText =>
            (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.LlmResultChannelContractSummaryText.SelectedIntentLocksToolFamily") + " ")
            + ResolveIntentSummary(SelectedLlmToolTemplate)
            + OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.LlmResultChannelContractSummaryText.ResultChannelsAreDerivedFrom");

        public string BuildLlmPromptButtonText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.BuildLlmPromptButtonText.BuildPrompt");

        public string OpenLlmBrowserAssistText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.RecipeLlmBrowserAssistTabText.WebAssist");

        public string LlmBrowserAssistTitleText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.LlmBrowserAssistTitleText.AuthorXMLInChatGPTWeb");

        public string LlmBrowserAssistBoundaryText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.LlmBrowserAssistBoundaryText.OpenVisionLabDoesNotManageAPI");

        public string OpenLlmBrowserAssistChatGptText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.OpenLlmBrowserAssistChatGptText.OpenChatGPT");

        public string OpenLlmBrowserAssistExternalText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.OpenLlmBrowserAssistExternalText.ExternalBrowser");

        public string LlmBrowserAssistStatusText
        {
            get => llmBrowserAssistStatusText;
            private set => SetProperty(ref llmBrowserAssistStatusText, value ?? string.Empty);
        }

        public string CopyLlmPromptText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.CopyLlmPromptText.CopyPrompt");

        public string LlmPromptCopyStatusText
        {
            get => llmPromptCopyStatusText;
            private set => SetProperty(ref llmPromptCopyStatusText, value ?? string.Empty);
        }

        public string CreateLlmTemplateXmlText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.GuidedSetupCreateStarterText.CreateDraftXML");

        public string RefreshLlmDraftReviewText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.PipelineReviewTabText.Review");

        public string LlmPromptPreviewText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.LlmPromptPreviewText.PromptPreview");

        public string LlmXmlDraftLabelText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.LlmXmlDraftLabelText.LLMXMLDraft");

        public string CopyLlmReviewBundleText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.CopyLlmReviewBundleText.CopyReview");

        public string PasteLlmXmlDraftText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.PasteLlmXmlDraftText.PasteXML");

        public string LlmReviewBundleCopyStatusText
        {
            get => llmReviewBundleCopyStatusText;
            private set => SetProperty(ref llmReviewBundleCopyStatusText, value ?? string.Empty);
        }

        public string LlmXmlDraftPasteStatusText
        {
            get => llmXmlDraftPasteStatusText;
            private set => SetProperty(ref llmXmlDraftPasteStatusText, value ?? string.Empty);
        }

        public string LoadLlmXmlDraftText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.LoadLlmXmlDraftText.LoadXMLBundle");

        public string ValidateLlmXmlDraftButtonText => OpenVisionLanguageService.T("AiRecipe.Validate");

        public string ImportLlmXmlDraftText => OpenVisionLanguageService.T("Pipeline.Import");

        public string UseSelectedSampleReferenceText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.UseSelectedSampleReferenceText.UseSample");

        public string LlmReferenceImageText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.LlmReferenceImageText.ReferenceImage");

        public string LlmDraftValidationText => loadedReviewBundleInspection == null
            ? OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.LlmDraftValidationText.DraftValidation")
            : OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.LlmDraftValidationText.ReviewBundleXMLValidation");

        public string LlmDependencyReportText => loadedReviewBundleInspection == null
            ? OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.LlmDependencyReportText.DependencyCopyReport")
            : OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.LlmDependencyReportText.BundleDependencyRelocationReview");

        public string LlmDependencyPathRowsText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.LlmDependencyPathRowsText.PathReview");

        public string LlmDraftReviewReportText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.LlmDraftReviewReportText.DraftImportReview");

        public string LlmDraftDiffReportText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.LlmDraftDiffReportText.LLMXMLDiffReview");

        public string RecipeEditValidationText =>
            OpenVisionRecipeLifecycleValidationPresenter.BuildRecipeEditValidationText(
                CreateRecipeEditValidationRequest());

        public string PipelineEditValidationText =>
            OpenVisionRecipeLifecycleValidationPresenter.BuildPipelineEditValidationText(
                CreatePipelineEditValidationRequest());



        #endregion

        internal IReadOnlyList<OpenVisionRecipeBatchRunOption> ReadMainHistory() => runHistoryOrchestrationOwner.BuildHistoryOptions(MainRecipeName);

        #region Run History Selection

        private void RefreshRecentBatchRunOptions()
        {
            string recipeName = NormalizeRecipeName(selectedRecipeName);
            string pipelineName = selectedPipelineOption?.PipelineName ?? string.Empty;
            string previousSummaryPath = SelectedRecentBatchRunOption?.SummaryPath ?? string.Empty;
            OpenVisionRecipeRunHistorySelection selection = runHistoryOrchestrationOwner.BuildRecentRunSelection(
                recipeName,
                pipelineName,
                previousSummaryPath);
            RecentBatchRunOptions = selection.Options;
            SelectedRecentBatchRunOption = selection.SelectedOption;
        }

        private void RefreshBenchmarkBaselineRunOptions()
        {
            string previousBaselinePath = selectedBenchmarkBaselineRunOption?.SummaryPath ?? string.Empty;
            OpenVisionRecipeRunHistorySelection selection = runHistoryOrchestrationOwner.BuildBaselineRunSelection(
                SelectedRecentBatchRunOption,
                RecentBatchRunOptions,
                previousBaselinePath);
            BenchmarkBaselineRunOptions = selection.Options;
            SelectedBenchmarkBaselineRunOption = selection.SelectedOption;
        }

        #endregion


        #region Selection, execution, guided setup, step edit and notifications

        public void RefreshOptions()
        {
            InvalidateCommandFileStateCache();
            if (isRefreshingOptions)
            {
                return;
            }

            try
            {
                isRefreshingOptions = true;
                string current = NormalizeRecipeName(currentRecipeProvider());
                string previousBrowse = recipeManagerSelectedRecipeName;
                string previousNameEdit = EditRecipeName;
                IReadOnlyList<string> names = RecipeWorkspaceService.GetRecipeNames()
                    .Append(current)
                    .Where(name => !string.IsNullOrWhiteSpace(name))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
                    .ToList();

                if (!isRecipeManagerDetailContextActive)
                {
                    SetSelectedRecipeName(current, refreshCommandState: false);
                }
                RecipeOptions = names;
                RefreshRecipeManagerLibraryDetails();
                ApplyRecipeFilter();
                string browseRecipe = RecipeOptions.Contains(recipeManagerSelectedRecipeName, StringComparer.OrdinalIgnoreCase)
                    ? recipeManagerSelectedRecipeName
                    : current;
                RecipeManagerSelectedRecipeName = browseRecipe;
                if (!isRecipeManagerDetailContextActive)
                {
                    EditRecipeName = string.Equals(previousBrowse, browseRecipe, StringComparison.OrdinalIgnoreCase) ? previousNameEdit : browseRecipe;
                }
                RefreshRecipeManagerSelectedSummary();
            }
            finally
            {
                isRefreshingOptions = false;
            }

            RefreshCommandState();
        }

        public bool TryEnterRecipeManagerSettingsDetail(string pipelineName, int stepNumber)
        {
            string recipeName = NormalizeRecipeName(RecipeManagerSelectedRecipeName);
            string requestedPipeline = NormalizePipelineName(pipelineName);
            if (stepNumber <= 0 || !TryEnterRecipeManagerDetailContext(recipeName, requestedPipeline))
            {
                return false;
            }

            if (FocusPipelineStepForEdit(recipeName, requestedPipeline, stepNumber))
            {
                return true;
            }

            RestoreRecipeManagerContextAfterDetail();
            return false;
        }

        private void OpenMainRecipeWork(string section, bool preserveCurrentWork = false)
        {
            string recipeName = NormalizeRecipeName(currentRecipeProvider());
            string pipelineName = string.Equals(selectedRecipeName, recipeName, StringComparison.OrdinalIgnoreCase)
                ? selectedPipelineOption?.PipelineName
                : null;
            if (string.IsNullOrWhiteSpace(pipelineName))
            {
                pipelineName = VisionPipelineStorage.LoadActivePipelineName(
                    recipeName,
                    VisionPipelineAppendService.DefaultPipelineName);
            }

            if (preserveCurrentWork)
            {
                isRecipeManagerDetailContextActive = true;
                OnPropertyChanged(nameof(IsRecipeManagerDetailContextActive));
            }
            else if (!TryEnterRecipeManagerDetailContext(recipeName, pipelineName))
            {
                return;
            }

            RecipeManagerSelectedRecipeName = recipeName;
            RecipeManagerSelectedPipelineName = pipelineName;
            openMainRecipeWork(section);
        }

        private bool CanOpenMainRecipeWork(string section) =>
            !IsSwitchingRecipe
            && !isRecipeManagerDetailContextActive
            && RecipeOptions.Contains(MainRecipeName, StringComparer.OrdinalIgnoreCase);

        public bool TryEnterRecipeManagerValidationDetail()
        {
            string recipeName = NormalizeRecipeName(RecipeManagerSelectedRecipeName);
            if (!TryEnterRecipeManagerDetailContext(recipeName, RecipeManagerSelectedPipelineName))
            {
                return false;
            }

            return true;
        }

        public bool TryReturnRecipeManagerToBrowse()
        {
            if (!isRecipeManagerDetailContextActive)
            {
                return true;
            }

            if (!TryLeaveSelectedStepEdit(
                OpenVisionRecipePendingEditTransitionKind.Recipe,
                RecipeManagerSelectedRecipeName))
            {
                return false;
            }

            RestoreRecipeManagerContextAfterDetail();
            return true;
        }

        public async Task<bool> ApplyRecipeManagerSelectionToMainAsync()
        {
            string recipeName = NormalizeRecipeName(RecipeManagerSelectedRecipeName);
            string pipelineName = RecipeManagerSelectedPipelineName;
            if (!RecipeManagerApplyToMainEnabled || isRecipeManagerDetailContextActive)
            {
                return false;
            }

            bool sameRecipe = string.Equals(MainRecipeName, recipeName, StringComparison.OrdinalIgnoreCase);
            bool sameWork = sameRecipe
                && string.Equals(selectedRecipeName, recipeName, StringComparison.OrdinalIgnoreCase)
                && string.Equals(SelectedPipelineOption?.PipelineName, pipelineName, StringComparison.OrdinalIgnoreCase);
            if (sameWork)
            {
                return true;
            }

            try
            {
                string path = RecipeWorkspaceService.GetVisionPipelinePath(recipeName, pipelineName);
                if (!VisionPipelineStorage.TryLoadFromFile(path, out _, out string message))
                {
                    StatusText = message;
                    RefreshRecipeManagerSelectedSummary();
                    return false;
                }

                if (!TryLeaveSelectedStepEdit(
                    sameRecipe ? OpenVisionRecipePendingEditTransitionKind.Pipeline : OpenVisionRecipePendingEditTransitionKind.Recipe,
                    recipeName + " / " + pipelineName))
                {
                    return false;
                }

                await SelectRecipeAsync(recipeName);
                if (!string.Equals(MainRecipeName, recipeName, StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }

                RefreshPipelineOptions(pipelineName);
                return string.Equals(SelectedPipelineOption?.PipelineName, pipelineName, StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception ex)
            {
                StatusText = (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.ApplyRecipeManagerSelectionToMainAsync.CouldNotOpenWork") + " ") + ex.GetBaseException().Message;
                return false;
            }
        }

        private async void ApplyRecipeManagerSelectionToMain()
        {
            if (await ApplyRecipeManagerSelectionToMainAsync())
            {
                isOpeningRecipeManagerWork = true;
                try
                {
                    closeRecipeManager();
                }
                finally
                {
                    isOpeningRecipeManagerWork = false;
                }

            }
        }

        private bool CanApplyRecipeManagerSelectionToMain() =>
            RecipeManagerApplyToMainEnabled && !isRecipeManagerDetailContextActive;

        private void OpenRecipeManagerStepSettings(OpenVisionRecipePipelineStepPreview step)
        {
            if (step != null
                && TryEnterRecipeManagerSettingsDetail(RecipeManagerSelectedPipelineName, step.Index))
            {
                openRecipeManagerStepSettings();
            }
        }

        private bool CanOpenRecipeManagerStepSettings(OpenVisionRecipePipelineStepPreview step) =>
            step != null
            && step.Index > 0
            && !isRecipeManagerDetailContextActive
            && RecipeOptions.Contains(RecipeManagerSelectedRecipeName, StringComparer.OrdinalIgnoreCase);

        private void OpenRecipeManagerValidationDetail()
        {
            if (!TryEnterRecipeManagerValidationDetail())
            {
                return;
            }

            SelectLocalValidationSetScope();
            openRecipeManagerValidationDetail();
        }

        private bool CanOpenRecipeManagerValidationDetail() =>
            !isRecipeManagerDetailContextActive
            && RecipeOptions.Contains(RecipeManagerSelectedRecipeName, StringComparer.OrdinalIgnoreCase);

        private void HandleRecipeAdvancedReviewToggle(bool isChecked)
        {
            if (!isChecked
                && isRecipeManagerDetailContextActive
                && !TryReturnRecipeManagerToBrowse())
            {
                restoreRecipeManagerAdvancedReviewToggle();
            }
        }

        private void HandleRecipeManagerClose(bool restoreContextAfterClose)
        {
            if (!TryCloseRecipeManager(restoreContextAfterClose))
            {
                restoreRecipeManagerOpenToggle();
            }
        }

        public void SelectLocalValidationSetScope()
        {
            OpenVisionRecipeValidationSuiteScopeOption option = validationSuiteScopeOptions.FirstOrDefault(candidate =>
                string.Equals(
                    candidate?.Key,
                    OpenVisionRecipeValidationSuiteScopeOption.LocalValidationSetKey,
                    StringComparison.OrdinalIgnoreCase));
            if (option != null)
            {
                SelectedValidationSuiteScopeOption = option;
            }
        }

        public bool PrepareWorkspaceSampleContext(
            string sampleName,
            string pipelineName)
        {
            string requestedPipeline = NormalizePipelineName(pipelineName);
            if (string.IsNullOrWhiteSpace(sampleName)
                || string.IsNullOrWhiteSpace(requestedPipeline))
            {
                StatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.PrepareWorkspaceSampleContext.CannotPrepareTheWorkspaceSample");
                return false;
            }

            if (string.Equals(
                    selectedPipelineOption?.PipelineName,
                    requestedPipeline,
                    StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (TryLeaveSelectedStepEdit(
                    OpenVisionRecipePendingEditTransitionKind.Pipeline,
                    requestedPipeline))
            {
                return true;
            }

            StatusText = (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.PrepareWorkspaceSampleContext.OpeningTheSampleWasCancelled") + " ")
                + sampleName;
            return false;
        }

        public bool SynchronizeWorkspaceSampleContext(
            string sampleName,
            string pipelineName)
        {
            string requestedPipeline = NormalizePipelineName(pipelineName);
            RefreshPipelineOptions(requestedPipeline);
            RefreshSampleOptions();

            OpenVisionRecipePipelineOption pipelineOption =
                PipelineOptions.FirstOrDefault(option => string.Equals(
                    option?.PipelineName,
                    requestedPipeline,
                    StringComparison.OrdinalIgnoreCase));
            OpenVisionRecipeSampleOption sampleOption =
                SampleOptions.FirstOrDefault(option => string.Equals(
                    option?.SampleName,
                    sampleName,
                    StringComparison.OrdinalIgnoreCase));
            if (pipelineOption == null || sampleOption == null)
            {
                StatusText = (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.SynchronizeWorkspaceSampleContext.CouldNotSynchronizeTheWorkspace") + " ")
                    + sampleName;
                RefreshCommandState();
                return false;
            }

            SelectedPipelineOption = pipelineOption;
            SelectedSampleOption = sampleOption;
            StatusText = (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.SynchronizeWorkspaceSampleContext.WorkspaceSampleContextSynchronized") + " ")
                + sampleName
                + " / "
                + requestedPipeline
                + OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.SynchronizeWorkspaceSampleContext.PreviewRunWasNotExecuted");
            return true;
        }

        public bool FocusPipelineStepForEdit(string recipeName, string pipelineName, int stepNumber)
        {
            string requestedRecipe = NormalizeRecipeName(recipeName);
            string requestedPipeline = NormalizePipelineName(pipelineName);
            if (string.IsNullOrWhiteSpace(requestedRecipe)
                || string.IsNullOrWhiteSpace(requestedPipeline)
                || stepNumber <= 0)
            {
                StatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.FocusPipelineStepForEdit.CannotOpenStepSettingsCheck");
                return false;
            }

            if (!string.Equals(selectedRecipeName, requestedRecipe, StringComparison.OrdinalIgnoreCase))
            {
                SelectRecipe(requestedRecipe);
                if (!string.Equals(selectedRecipeName, requestedRecipe, StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }
            }

            RefreshPipelineOptions(requestedPipeline);
            OpenVisionRecipePipelineOption option = PipelineOptions.FirstOrDefault(candidate =>
                string.Equals(candidate.PipelineName, requestedPipeline, StringComparison.OrdinalIgnoreCase));
            if (option == null)
            {
                StatusText = (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.FocusPipelineStepForEdit.PipelineNotFound") + " ") + requestedPipeline;
                return false;
            }

            SelectedPipelineOption = option;
            if (!string.Equals(
                selectedPipelineOption?.PipelineName,
                requestedPipeline,
                StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            OpenVisionRecipeSampleOption matchingSample = SampleOptions.FirstOrDefault(candidate =>
                string.Equals(
                    "Sample_" + SanitizePathSegment(candidate.SampleName),
                    requestedPipeline,
                    StringComparison.OrdinalIgnoreCase));
            if (matchingSample != null)
            {
                SelectedSampleOption = matchingSample;
            }

            OpenVisionRecipePipelineStepPreview step = SelectedRecipeSummary?.PipelinePreviewSteps?
                .FirstOrDefault(candidate => candidate.Index == stepNumber);
            if (step == null)
            {
                StatusText = (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.FocusPipelineStepForEdit.StepNotFound") + " ")
                    + stepNumber.ToString(CultureInfo.InvariantCulture);
                return false;
            }

            SelectedPipelinePreviewStep = step;
            bool propertyLoaded = LoadSelectedStepParametersForEdit(updateStatus: true);
            StatusText = propertyLoaded
                ? (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.FocusPipelineStepForEdit.StepSettingsReady") + " ") + step.Name
                : (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.FocusPipelineStepForEdit.StepSelectedReviewItsXML") + " ") + step.Name;
            return true;
        }

        public void RefreshLocalization()
        {
            OnPropertyChanged(nameof(NewRecipeButtonText));
            OnPropertyChanged(nameof(RecipeSelectorToolTipText));
            OnPropertyChanged(nameof(ManagerButtonText));
            OnPropertyChanged(nameof(MainRecipeWorkText));
            OnPropertyChanged(nameof(MainRecipeValidationText));
            OnPropertyChanged(nameof(MainRecipeBuilderText));
            OnPropertyChanged(nameof(MainRecipeLlmText));
            OnPropertyChanged(nameof(SaveRecipeText));
            OnPropertyChanged(nameof(SaveRecipeToolTipText));
            OnPropertyChanged(nameof(RecipeSwitchingTitleText));
            OnPropertyChanged(nameof(ManagerButtonShortText));
            OnPropertyChanged(nameof(ManagerTitleText));
            OnPropertyChanged(nameof(RecipeOverviewTabText));
            OnPropertyChanged(nameof(RecipeAdvancedReviewText));
            OnPropertyChanged(nameof(RecipeReturnToSummaryText));
            OnPropertyChanged(nameof(RecipeTechnicalReviewText));
            OnPropertyChanged(nameof(RecipeOverviewTitleText));
            OnPropertyChanged(nameof(RecipeOverviewPipelineText));
            OnPropertyChanged(nameof(RecipeOverviewValidationText));
            OnPropertyChanged(nameof(RecipeManagerApplyToMainText));
            OnPropertyChanged(nameof(RecipeManagerNameEditHintText));
            OnPropertyChanged(nameof(RecipeManagerActivateInspectionText));
            OnPropertyChanged(nameof(RecipeManagerBrowseHintText));
            OnPropertyChanged(nameof(RecipeManagerEmptyStepsText));
            OnPropertyChanged(nameof(RecipeManagerInspectionLabelText));
            OnPropertyChanged(nameof(RecipeManagerMainContextLabelText));
            OnPropertyChanged(nameof(RecipeManagerStepsLabelText));
            OnPropertyChanged(nameof(RecipeManagerStoredParametersLabelText));
            OnPropertyChanged(nameof(RecipeManagerEditStepSettingsText));
            OnPropertyChanged(nameof(RecipeManagerInspectionSelectorToolTipText));
            OnPropertyChanged(nameof(RecipeOverviewSelectedSampleText));
            OnPropertyChanged(nameof(RecipeOverviewSelectedSampleContextText));
            OnPropertyChanged(nameof(RecipeOverviewLastResultText));
            OnPropertyChanged(nameof(RecipeOverviewLastResultValueText));
            OnPropertyChanged(nameof(RecipeOverviewLastResultToolTipText));
            OnPropertyChanged(nameof(OpenPipelineReviewText));
            OnPropertyChanged(nameof(OpenImageListValidationText));
            OnPropertyChanged(nameof(OpenImageListValidationToolTipText));
            OnPropertyChanged(nameof(ManagerWorkbenchText));
            OnPropertyChanged(nameof(RecipeListText));
            OnPropertyChanged(nameof(RecipeLibraryText));
            OnPropertyChanged(nameof(RecipeLibrarySummaryText));
            OnPropertyChanged(nameof(ReviewWorkspaceText));
            OnPropertyChanged(nameof(RecipeGuidedSetupText));
            OnPropertyChanged(nameof(RecipeGuidedNextActionText));
            OnPropertyChanged(nameof(RecipeFilterLabelText));
            OnPropertyChanged(nameof(EditRecipeNameLabelText));
            OnPropertyChanged(nameof(CreateNamedRecipeText));
            OnPropertyChanged(nameof(DuplicateRecipeText));
            OnPropertyChanged(nameof(RenameRecipeText));
            OnPropertyChanged(nameof(DeleteRecipeText));
            OnPropertyChanged(nameof(ImportPipelineXmlText));
            OnPropertyChanged(nameof(ExportPipelineXmlText));
            OnPropertyChanged(nameof(ExportRecipeReviewBundleText));
            OnPropertyChanged(nameof(RecipeManagerFileActionsText));
            OnPropertyChanged(nameof(RecipeManagerActiveInspectionText));
            OnPropertyChanged(nameof(RecipeManagerBrowsedInspectionText));
            OnPropertyChanged(nameof(RecipeManagerFileTargetText));
            OnPropertyChanged(nameof(RecipeManagerImportImpactText));
            OnPropertyChanged(nameof(ExportRecipeReviewBundleToolTipText));
            OnPropertyChanged(nameof(RecipeDetailText));
            OnPropertyChanged(nameof(RecipePipelineTabText));
            OnPropertyChanged(nameof(RecipeGuidedSetupTabText));
            OnPropertyChanged(nameof(RecipeLlmXmlTabText));
            OnPropertyChanged(nameof(RecipeLlmBrowserAssistTabText));
            OnPropertyChanged(nameof(RecipePreviewTabText));
            OnPropertyChanged(nameof(DuplicateFromSampleText));
            OnPropertyChanged(nameof(PipelineListText));
            OnPropertyChanged(nameof(PipelineListSummaryText));
            OnPropertyChanged(nameof(PipelineFilterLabelText));
            OnPropertyChanged(nameof(PipelineNameText));
            OnPropertyChanged(nameof(ActivatePipelineText));
            OnPropertyChanged(nameof(DuplicatePipelineText));
            OnPropertyChanged(nameof(RenamePipelineText));
            OnPropertyChanged(nameof(DeletePipelineText));
            OnPropertyChanged(nameof(SampleSourceText));
            OnPropertyChanged(nameof(SampleAcceptanceText));
            OnPropertyChanged(nameof(SampleCheckResultText));
            OnPropertyChanged(nameof(PairCheckResultText));
            OnPropertyChanged(nameof(SampleMatrixText));
            OnPropertyChanged(nameof(SampleMatrixSummaryText));
            OnPropertyChanged(nameof(SelectedSampleMatrixReviewText));
            OnPropertyChanged(nameof(RecentBatchRunsText));
            OnPropertyChanged(nameof(RecentBatchRunSampleResultsText));
            OnPropertyChanged(nameof(RecentBatchRunNgOnlyText));
            OnPropertyChanged(nameof(RecentBatchRunNgFilterSummaryText));
            OnPropertyChanged(nameof(RecentBatchRunReviewQueueOnlyText));
            OnPropertyChanged(nameof(RecentBatchRunReviewQueueSummaryText));
            OnPropertyChanged(nameof(RecentBatchRunComparisonText));
            OnPropertyChanged(nameof(BenchmarkBaselineRunText));
            OnPropertyChanged(nameof(RecentBatchRunComparisonSummaryText));
            OnPropertyChanged(nameof(SelectedRecentBatchRunComparisonReviewText));
            OnPropertyChanged(nameof(SelectedRecentBatchRunReviewLabelText));
            OnPropertyChanged(nameof(SelectedRecentBatchRunReviewText));
            OnPropertyChanged(nameof(CopySelectedRecentBatchRunReviewText));
            OnPropertyChanged(nameof(OpenSelectedRecentBatchRunEvidenceText));
            OnPropertyChanged(nameof(CatalogBenchmarkText));
            OnPropertyChanged(nameof(RunCatalogBenchmarkText));
            OnPropertyChanged(nameof(RunCatalogBenchmarkShortText));
            OnPropertyChanged(nameof(CatalogBenchmarkSummaryText));
            OnPropertyChanged(nameof(CatalogBenchmarkDetailText));
            OnPropertyChanged(nameof(RunValidationSuiteText));
            OnPropertyChanged(nameof(StopValidationSuiteText));
            OnPropertyChanged(nameof(ValidationSetText));
            OnPropertyChanged(nameof(ValidationSetSelectionLabelText));
            OnPropertyChanged(nameof(NewValidationSetNameLabelText));
            OnPropertyChanged(nameof(CreateValidationSetText));
            OnPropertyChanged(nameof(DeleteValidationSetText));
            OnPropertyChanged(nameof(ValidationSetPendingNotesLabelText));
            OnPropertyChanged(nameof(AddValidationSetOkImagesText));
            OnPropertyChanged(nameof(AddValidationSetNgImagesText));
            OnPropertyChanged(nameof(ValidationSetFolderBatchLabelText));
            OnPropertyChanged(nameof(AddValidationSetOkFolderText));
            OnPropertyChanged(nameof(AddValidationSetNgFolderText));
            OnPropertyChanged(nameof(AddValidationSetFolderToolTipText));
            OnPropertyChanged(nameof(RepairValidationSetImagePathText));
            OnPropertyChanged(nameof(RepairValidationSetImagePathToolTipText));
            OnPropertyChanged(nameof(RemoveValidationSetImageText));
            OnPropertyChanged(nameof(ValidationSetSelectionSummaryText));
            OnPropertyChanged(nameof(ValidationSetEvidenceText));
            OnPropertyChanged(nameof(ValidationSetExpectedLabelText));
            OnPropertyChanged(nameof(ValidationSetAcceptanceLabelText));
            OnPropertyChanged(nameof(ValidationSetCalibrationLabelText));
            OnPropertyChanged(nameof(ValidationSetNextActionLabelText));
            NotifyValidationSetEvidenceChanged();
            OnPropertyChanged(nameof(RunSelectedSampleCheckText));
            OnPropertyChanged(nameof(RunSelectedSamplePairCheckText));
            OnPropertyChanged(nameof(SelectedSampleAcceptanceSummaryText));
            OnPropertyChanged(nameof(OperatorReviewText));
            OnPropertyChanged(nameof(PipelineVariantComparisonText));
            OnPropertyChanged(nameof(PipelineVariantComparisonReport));
            OnPropertyChanged(nameof(PipelineReviewTabText));
            OnPropertyChanged(nameof(PipelineReportTabText));
            OnPropertyChanged(nameof(PipelineRunHistoryTabText));
            OnPropertyChanged(nameof(PipelineStepSettingsTabText));
            OnPropertyChanged(nameof(PipelineXmlStepTabText));
            OnPropertyChanged(nameof(OperatorRunReviewLabelText));
            NotifyOperatorReviewChanged();
            OnPropertyChanged(nameof(OperatorDecisionBoardText));
            OnPropertyChanged(nameof(CopyOperatorHandoffReportText));
            OnPropertyChanged(nameof(FailureReviewLabelText));
            OnPropertyChanged(nameof(FailureReviewText));
            OnPropertyChanged(nameof(ViewFailureInputLayerText));
            OnPropertyChanged(nameof(ViewFailureOutputLayerText));
            OnPropertyChanged(nameof(FocusSelectedRunFailureStepText));
            OnPropertyChanged(nameof(LoadSelectedRunSampleImageToInputLayerText));
            OnPropertyChanged(nameof(PrepareSelectedRunFailureCorrectionText));
            OnPropertyChanged(nameof(PrepareSelectedRunFailureCorrectionToolTipText));
            OnPropertyChanged(nameof(RerunFailurePairCheckText));
            OnPropertyChanged(nameof(CorrectedOutputRerunText));
            OnPropertyChanged(nameof(CorrectedOutputRerunToolTipText));
            OnPropertyChanged(nameof(LoadFailureStepParametersText));
            OnPropertyChanged(nameof(LlmXmlValidationReportText));
            OnPropertyChanged(nameof(PipelinePreviewStepListText));
            OnPropertyChanged(nameof(PipelineStepComparisonText));
            OnPropertyChanged(nameof(PipelineSelectedStepDetailText));
            OnPropertyChanged(nameof(PipelineWidenImageText));
            OnPropertyChanged(nameof(PipelineExpandToolRailText));
            OnPropertyChanged(nameof(PipelineSelectedStepOperatorContextText));
            OnPropertyChanged(nameof(PipelineSelectedStepRouteText));
            OnPropertyChanged(nameof(PipelineSelectedStepInputLayerText));
            OnPropertyChanged(nameof(PipelineSelectedStepOutputLayerText));
            OnPropertyChanged(nameof(PipelineSelectedStepAcceptanceText));
            OnPropertyChanged(nameof(PipelineSelectedStepParametersText));
            OnPropertyChanged(nameof(PipelineSelectedStepRoiTemplateText));
            OnPropertyChanged(nameof(PipelineSelectedStepPropertyGridText));
            OnPropertyChanged(nameof(PipelineStepFlowText));
            OnPropertyChanged(nameof(PipelineStepFlowReviewText));
            OnPropertyChanged(nameof(BranchOutputComparisonText));
            OnPropertyChanged(nameof(BranchOutputComparisonRows));
            OnPropertyChanged(nameof(PreviousPipelineStepText));
            OnPropertyChanged(nameof(CurrentPipelineStepText));
            OnPropertyChanged(nameof(NextPipelineStepText));
            OnPropertyChanged(nameof(SelectPreviousPipelineStepText));
            OnPropertyChanged(nameof(SelectNextPipelineStepText));
            OnPropertyChanged(nameof(LoadSelectedStepParametersText));
            OnPropertyChanged(nameof(ApplySelectedStepParametersText));
            OnPropertyChanged(nameof(CorrectedOutputReviewLabelText));
            OnPropertyChanged(nameof(CorrectedOutputReviewText));
            OnPropertyChanged(nameof(SelectedStepEditStatusText));
            OnPropertyChanged(nameof(OpenSelectedStepToolText));
            OnPropertyChanged(nameof(LlmAssistantText));
            OnPropertyChanged(nameof(GuidedSetupNoLlmText));
            OnPropertyChanged(nameof(GuidedSetupIntentLabelText));
            OnPropertyChanged(nameof(GuidedSetupSelectedSampleLabelText));
            OnPropertyChanged(nameof(GuidedSetupCreateStarterText));
            OnPropertyChanged(nameof(GuidedSetupDraftLabelText));
            OnPropertyChanged(nameof(GuidedSetupNextText));
            OnPropertyChanged(nameof(GuidedSetupActionBoundaryText));
            OnPropertyChanged(nameof(GuidedSetupSummaryText));
            OnPropertyChanged(nameof(GuidedSetupReadinessText));
            OnPropertyChanged(nameof(OpenLlmGuidedSetupText));
            OnPropertyChanged(nameof(IsGuidedSetupIntentInputReady));
            OnPropertyChanged(nameof(GuidedSetupIntentInputStatusText));
            OnPropertyChanged(nameof(MatchingIntentTemplatePathLabelText));
            OnPropertyChanged(nameof(MatchingIntentSearchRoiLabelText));
            OnPropertyChanged(nameof(MatchingIntentScoreMinLabelText));
            OnPropertyChanged(nameof(MatchingIntentExpectedCountLabelText));
            OnPropertyChanged(nameof(FeatureMatchingIntentTemplatePathLabelText));
            OnPropertyChanged(nameof(FeatureMatchingIntentScopeLabelText));
            OnPropertyChanged(nameof(FeatureMatchingIntentScopeValueText));
            OnPropertyChanged(nameof(FeatureMatchingIntentScoreMinLabelText));
            OnPropertyChanged(nameof(FeatureMatchingIntentRansacReprojThresholdLabelText));
            OnPropertyChanged(nameof(FeatureMatchingIntentAcceptanceScoreMinLabelText));
            OnPropertyChanged(nameof(EdgeBasedIntentTemplatePathLabelText));
            OnPropertyChanged(nameof(EdgeBasedIntentScopeLabelText));
            OnPropertyChanged(nameof(EdgeBasedIntentScopeValueText));
            OnPropertyChanged(nameof(EdgeBasedIntentScoreMinLabelText));
            OnPropertyChanged(nameof(EdgeBasedIntentSearchCountLabelText));
            OnPropertyChanged(nameof(EdgeBasedIntentCannyLowLabelText));
            OnPropertyChanged(nameof(EdgeBasedIntentCannyHighLabelText));
            OnPropertyChanged(nameof(EdgeBasedIntentAcceptanceScoreMinLabelText));
            OnPropertyChanged(nameof(ReferenceDifferencePath1LabelText));
            OnPropertyChanged(nameof(ReferenceDifferencePath2LabelText));
            OnPropertyChanged(nameof(ReferenceDifferencePath3LabelText));
            OnPropertyChanged(nameof(ReferenceDifferencePath4LabelText));
            OnPropertyChanged(nameof(ReferenceDifferenceThresholdLabelText));
            OnPropertyChanged(nameof(ReferenceDifferenceMinimumAreaLabelText));
            OnPropertyChanged(nameof(ReferenceDifferenceMaximumAreaLabelText));
            OnPropertyChanged(nameof(ReferenceDifferenceBoundaryText));
            OnPropertyChanged(nameof(MeanIntentRoiLabelText));
            OnPropertyChanged(nameof(MeanIntentTypeLabelText));
            OnPropertyChanged(nameof(MeanIntentMinimumLabelText));
            OnPropertyChanged(nameof(MeanIntentMaximumLabelText));
            OnPropertyChanged(nameof(LlmToolTemplateText));
            OnPropertyChanged(nameof(LlmInspectionGoalLabelText));
            OnPropertyChanged(nameof(LlmDetectionPointLabelText));
            OnPropertyChanged(nameof(LlmResultChannelContractSummaryText));
            OnPropertyChanged(nameof(PinGapIntentWorkflowText));
            OnPropertyChanged(nameof(DarkBandGapIntentSkillText));
            OnPropertyChanged(nameof(DarkBandGapIntentRoiLabelText));
            OnPropertyChanged(nameof(DarkBandGapIntentBoundaryText));
            OnPropertyChanged(nameof(HybridRelativeRoiIntentSkillText));
            OnPropertyChanged(nameof(HybridLocatorTemplateLabelText));
            OnPropertyChanged(nameof(HybridSearchRoiLabelText));
            OnPropertyChanged(nameof(HybridReferencePoseLabelText));
            OnPropertyChanged(nameof(HybridRelativeRoiLabelText));
            OnPropertyChanged(nameof(HybridScoreMinimumLabelText));
            OnPropertyChanged(nameof(HybridScoreMarginLabelText));
            OnPropertyChanged(nameof(HybridAngleRangeLabelText));
            OnPropertyChanged(nameof(HybridScaleRatioRangeLabelText));
            OnPropertyChanged(nameof(HybridMinimumValidPixelRatioLabelText));
            OnPropertyChanged(nameof(HybridRelativeRoiBoundaryText));
            OnPropertyChanged(nameof(PinGapIntentCalibrationReviewText));
            OnPropertyChanged(nameof(PinGapIntentFeedbackText));
            OnPropertyChanged(nameof(PinGapIntentLatestRunText));
            OnPropertyChanged(nameof(PinArrayGapRoiLabelText));
            OnPropertyChanged(nameof(PinArrayGapPolarityLabelText));
            OnPropertyChanged(nameof(PinArrayGapMeasurementLabelText));
            OnPropertyChanged(nameof(PinArrayGapRangeMaxLabelText));
            OnPropertyChanged(nameof(PinArrayGapDarkThresholdLabelText));
            OnPropertyChanged(nameof(PinArrayGapMinDarkCoverageRatioLabelText));
            OnPropertyChanged(nameof(PinArrayGapMinPinWidthLabelText));
            OnPropertyChanged(nameof(PinArrayGapMaxPinBreakWidthLabelText));
            OnPropertyChanged(nameof(PinArrayGapMinGapWidthLabelText));
            OnPropertyChanged(nameof(PinArrayGapIntentContractText));
            OnPropertyChanged(nameof(PinArrayGapValidationSetsLabelText));
            OnPropertyChanged(nameof(PinArrayGapTrainLabelText));
            OnPropertyChanged(nameof(PinArrayGapValidationLabelText));
            OnPropertyChanged(nameof(PinArrayGapTestLabelText));
            OnPropertyChanged(nameof(FreezePinArrayGapValidationIdentityText));
            OnPropertyChanged(nameof(OpenPinArrayGapValidationRunsText));
            OnPropertyChanged(nameof(PinArrayGapValidationBoundaryText));
            RefreshPinArrayGapValidationIdentityState();
            OnPropertyChanged(nameof(PinArrayGapValidationStatusText));
            OnPropertyChanged(nameof(BuildLlmPromptButtonText));
            OnPropertyChanged(nameof(OpenLlmBrowserAssistText));
            OnPropertyChanged(nameof(LlmBrowserAssistTitleText));
            OnPropertyChanged(nameof(LlmBrowserAssistBoundaryText));
            OnPropertyChanged(nameof(OpenLlmBrowserAssistChatGptText));
            OnPropertyChanged(nameof(OpenLlmBrowserAssistExternalText));
            OnPropertyChanged(nameof(CopyLlmPromptText));
            OnPropertyChanged(nameof(CreateLlmTemplateXmlText));
            OnPropertyChanged(nameof(RefreshLlmDraftReviewText));
            OnPropertyChanged(nameof(LlmPromptPreviewText));
            OnPropertyChanged(nameof(LlmXmlDraftLabelText));
            OnPropertyChanged(nameof(CopyLlmReviewBundleText));
            OnPropertyChanged(nameof(PasteLlmXmlDraftText));
            OnPropertyChanged(nameof(LoadLlmXmlDraftText));
            OnPropertyChanged(nameof(ValidateLlmXmlDraftButtonText));
            OnPropertyChanged(nameof(ImportLlmXmlDraftText));
            OnPropertyChanged(nameof(UseSelectedSampleReferenceText));
            OnPropertyChanged(nameof(LlmReferenceImageText));
            OnPropertyChanged(nameof(LocatorEvidencePacketLabelText));
            OnPropertyChanged(nameof(LocatorEvidenceLoadText));
            OnPropertyChanged(nameof(LocatorEvidenceCompileText));
            OnPropertyChanged(nameof(LocatorEvidenceReviewLabelText));
            OnPropertyChanged(nameof(LocatorEvidenceOverlayLabelText));
            OnPropertyChanged(nameof(LocatorEvidenceBoundaryText));
            OnPropertyChanged(nameof(LocatorEvidenceReviewDecisionLabelText));
            OnPropertyChanged(nameof(LocatorEvidenceReviewDecisionLoadText));
            OnPropertyChanged(nameof(LocatorEvidenceVisualCorrespondenceLabelText));
            OnPropertyChanged(nameof(LocatorEvidenceReviewerLabelText));
            OnPropertyChanged(nameof(LocatorEvidenceReviewNotesLabelText));
            OnPropertyChanged(nameof(LocatorEvidenceApproveText));
            OnPropertyChanged(nameof(LocatorEvidenceRejectText));
            OnPropertyChanged(nameof(LocatorEvidenceReplacementText));
            OnPropertyChanged(nameof(LlmDraftValidationText));
            OnPropertyChanged(nameof(LlmDependencyReportText));
            OnPropertyChanged(nameof(LlmDependencyPathRowsText));
            OnPropertyChanged(nameof(LlmDraftReviewReportText));
            OnPropertyChanged(nameof(LlmDraftDiffReportText));
            OnPropertyChanged(nameof(RecipeEditValidationText));
            OnPropertyChanged(nameof(PipelineEditValidationText));
            RefreshSampleOptions();
            RefreshValidationSetOptions();
            RefreshRecentBatchRunOptions();
            UpdateSelectedRecipeSummary();
            RefreshRecipeManagerSelectedSummary();
            RefreshRecipeManagerLibraryDetails();
        }

        internal void SetLlmBrowserAssistStatus(OpenVisionRecipeLlmBrowserAssistOpenResult result)
        {
            LlmBrowserAssistStatusText = result switch
            {
                OpenVisionRecipeLlmBrowserAssistOpenResult.EmbeddedChatGptOpened => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.SetLlmBrowserAssistStatus.ChatGPTOpenedInWebAssist"),
                OpenVisionRecipeLlmBrowserAssistOpenResult.ExternalChatGptOpened => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.SetLlmBrowserAssistStatus.ChatGPTOpenedInTheDefault"),
                OpenVisionRecipeLlmBrowserAssistOpenResult.EmbeddedBrowserUnavailable => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.SetLlmBrowserAssistStatus.TheEmbeddedBrowserIsUnavailable"),
                _ => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.SetLlmBrowserAssistStatus.ChatGPTCouldNotBeOpened")
            };
        }

        private string CreateLlmBrowserAssistReadyText()
        {
            return OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.CreateLlmBrowserAssistReadyText.NoAutomaticSignInSend");
        }

        internal bool CanOpenMainRecentRecipe(string name) => CanCreateMainRecipe(false) && workbenchPipeline.CanCommitToolEdits?.Invoke() != false
            && RecipeWorkspaceService.IsValidRecipeName(name) && !string.Equals(MainRecipeName, name, StringComparison.OrdinalIgnoreCase)
            && GetCommandRecipeNames().Contains(name, StringComparer.OrdinalIgnoreCase);

        private bool IsMainRecipeOpenComplete(string name)
        {
            if (workbenchPipeline == null || !string.Equals(NormalizeRecipeName(currentRecipeProvider()), name, StringComparison.OrdinalIgnoreCase)
                || !string.Equals(selectedRecipeName, name, StringComparison.OrdinalIgnoreCase)
                || selectedPipelineOption == null) { return false; }
            RecipeDataPersistenceState dataState = SelectedRecipeDataPersistenceState;
            if (dataState?.IsFailure == true && dataState.Kind != RecipeDataPersistenceStateKind.SaveFailed) { return false; }
            if (VisionPipelineStorage.TryGetPersistenceState(name, selectedPipelineOption.PipelineName, out VisionPipelinePersistenceState state)
                && state.IsFailure && state.Kind != VisionPipelinePersistenceStateKind.SaveFailed) { return false; }
            return VisionPipelineStorage.TryLoadFromFile(RecipeWorkspaceService.GetVisionPipelinePath(name, selectedPipelineOption.PipelineName), out _, out _);
        }

        private async Task ObserveMainRecipeOpenAsync(string name, long version)
        {
            try
            {
                await waitForRecipeSwitchCompletion();
                if (version == mainRecipeOpenVersion && IsMainRecipeOpenComplete(name)) { MainRecipeOpened(this, name); }
            }
            catch (Exception ex) when (ex is OperationCanceledException or ObjectDisposedException) { }
            catch (Exception ex) { OVLog.Write(LogCategory.System, LogLevel.Warning, nameof(ObserveMainRecipeOpenAsync) + ": " + ex.Message); }
        }

        private async void SelectRecipe(string recipeName)
        {
            await SelectRecipeAsync(recipeName);
        }

        private async Task SelectRecipeAsync(string recipeName)
        {
            if (string.IsNullOrWhiteSpace(recipeName))
            {
                return;
            }

            if (isRefreshingOptions)
            {
                return;
            }

            string normalized = NormalizeRecipeName(recipeName);
            if (string.Equals(selectedRecipeName, normalized, StringComparison.Ordinal))
            {
                SetSelectedRecipeName(normalized);
                return;
            }

            if (!TryLeaveSelectedStepEdit(
                OpenVisionRecipePendingEditTransitionKind.Recipe,
                normalized))
            {
                OnPropertyChanged(nameof(SelectedRecipeName));
                return;
            }

            if (isSelectingRecipe)
            {
                OnPropertyChanged(nameof(SelectedRecipeName));
                return;
            }

            try
            {
                isSelectingRecipe = true;
                BeginRecipeSwitchingState(normalized);
                await yieldToUi();
                RecipeWorkspaceService.EnsureVisionWorkspace(normalized);
                long openVersion = ++mainRecipeOpenVersion;
                switchRecipe(normalized);
                if (!string.Equals(
                    NormalizeRecipeName(currentRecipeProvider()),
                    normalized,
                    StringComparison.OrdinalIgnoreCase))
                {
                    StatusText = string.Format(
                        CultureInfo.CurrentCulture,
                        OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.SelectRecipeAsync.RecipeLoadFailed"),
                        normalized);
                    OnPropertyChanged(nameof(SelectedRecipeName));
                    return;
                }

                RefreshAfterRecipeSwitchIfNeeded(normalized);
                await waitForRecipeSwitchCompletion();
                if (isRecipeManagerDetailContextActive)
                {
                    SetSelectedRecipeName(normalized);
                    RecipeManagerSelectedRecipeName = normalized;
                }
                StatusText = string.Format(
                    CultureInfo.CurrentCulture,
                    OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.SelectRecipeAsync.Selected"),
                    normalized);
                if (openVersion == mainRecipeOpenVersion && IsMainRecipeOpenComplete(normalized)) { MainRecipeOpened(this, normalized); }
                if (string.Equals(NormalizeRecipeName(currentRecipeProvider()), normalized, StringComparison.OrdinalIgnoreCase)
                    && string.Equals(selectedRecipeName, normalized, StringComparison.OrdinalIgnoreCase)
                    && SelectedRecipeSummary?.XmlValid == true && selectedPipelineOption?.XmlValid == true && !HasSelectedRecipePersistenceFailure)
                {
                    transitionActionKey = "Workbench.Action.RecipeOpenedFormat";
                    transitionActionName = normalized;
                    OnPropertyChanged(nameof(TransitionActionKey));
                }
            }
            finally
            {
                IsSwitchingRecipe = false;
                isSelectingRecipe = false;
            }
        }

        private void BeginRecipeSwitchingState(string recipeName)
        {
            IsSwitchingRecipe = true;
            StatusText = string.Format(
                CultureInfo.CurrentCulture,
                OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.BeginRecipeSwitchingState.SwitchingRecipe"),
                recipeName);

            flushUi();
        }

        private void RefreshAfterRecipeSwitchIfNeeded(string recipeName)
        {
            if (string.Equals(
                    selectedRecipeName,
                    NormalizeRecipeName(recipeName),
                    StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            // The normal shell path refreshes from RecipeState.EventChangedRecipe.
            // Keep this fallback for isolated command-surface hosts without that event.
            RefreshOptions();
            refreshAfterSwitch();
        }

        private void SelectPipelineOption(OpenVisionRecipePipelineOption option)
        {
            if (option == null)
            {
                return;
            }

            bool contextChanged = selectedPipelineOption != null && !string.Equals(selectedPipelineOption.PipelineName, option.PipelineName, StringComparison.OrdinalIgnoreCase);

            if (!string.Equals(
                    selectedPipelineOption?.PipelineName,
                    option.PipelineName,
                    StringComparison.OrdinalIgnoreCase)
                && !TryLeaveSelectedStepEdit(
                    OpenVisionRecipePendingEditTransitionKind.Pipeline,
                    option.PipelineName))
            {
                OnPropertyChanged(nameof(SelectedPipelineOption));
                return;
            }

            if (!SetProperty(ref selectedPipelineOption, option, nameof(SelectedPipelineOption)))
            {
                PipelineEditName = option.PipelineName;
                NotifySelectedPipelinePersistenceStatusChanged();
                return;
            }

            NotifySelectedPipelinePersistenceStatusChanged();
            SelectedPipelinePreviewStep = null;
            PipelineEditName = option.PipelineName;
            LatestCatalogBenchmarkSummary = OpenVisionRecipeCatalogBenchmarkSummary.Empty;
            UpdateSelectedRecipeSummary();
            RefreshRecentBatchRunOptions();
            RefreshPinArrayGapValidationIdentityState();
            NotifyValidationSetEvidenceChanged();
            NotifyQualifiedSnapshotContextChanged();
            RefreshCommandState();
            if (contextChanged && !isRefreshingOptions && !IsSwitchingRecipe && SelectedRecipeSummary?.XmlValid == true
                && selectedPipelineOption?.XmlValid == true && !HasSelectedRecipePersistenceFailure)
            {
                transitionActionKey = "Workbench.Action.PipelineSwitchedFormat";
                transitionActionName = option.PipelineName;
                OnPropertyChanged(nameof(TransitionActionKey));
            }
        }

        private OpenVisionRecipeEditValidationRequest CreateRecipeEditValidationRequest()
        {
            return new OpenVisionRecipeEditValidationRequest
            {
                SelectedRecipeName = NormalizeRecipeName(RecipeManagerSelectedRecipeName),
                RequestedRecipeName = EditRecipeName,
                RecipeNames = RecipeOptions
            };
        }

        private void NotifyOperatorReviewChanged(bool includeGuidedNextAction = true)
        {
            OnPropertyChanged(nameof(OperatorRunReviewText));
            OnPropertyChanged(nameof(OperatorDecisionXmlCardText));
            OnPropertyChanged(nameof(OperatorDecisionSampleCardText));
            OnPropertyChanged(nameof(OperatorDecisionPairCardText));
            OnPropertyChanged(nameof(OperatorDecisionSummaryStatusText));
            OnPropertyChanged(nameof(OperatorDecisionNextActionText));
            OnPropertyChanged(nameof(OperatorDecisionEvidenceText));
            OnPropertyChanged(nameof(OperatorValidationChecklistText));
            OnPropertyChanged(nameof(OperatorValidationChecklistRows));
            OnPropertyChanged(nameof(OperatorResultChannelsText));
            OnPropertyChanged(nameof(OperatorResultChannelRows));
            OnPropertyChanged(nameof(OperatorResultChannelBoardRows));
            OnPropertyChanged(nameof(OperatorHandoffReportText));
            if (includeGuidedNextAction)
            {
                OnPropertyChanged(nameof(RecipeGuidedNextActionText));
            }
            CommandManager.InvalidateRequerySuggested();
        }

        private void RefreshSampleMatrixRows()
        {
            VisionPipelineSampleCatalogItem selectedSample = SelectedSampleOption?.Sample;
            IReadOnlyList<OpenVisionRecipeSampleMatrixRow> rows =
                OpenVisionRecipeSampleMatrixPresenter.BuildRows(selectedSample, LatestPairRunSummary);
            OpenVisionRecipeSampleMatrixRow previous = SelectedSampleMatrixRow;
            SampleMatrixRows = rows;
            SelectedSampleMatrixRow = OpenVisionRecipeSampleMatrixPresenter.SelectDefaultRow(rows, previous);
            OnPropertyChanged(nameof(SampleMatrixSummaryText));
            OnPropertyChanged(nameof(SelectedSampleMatrixReviewText));
        }




        private void NotifyValidationSetEvidenceChanged()
        {
            OnPropertyChanged(nameof(ValidationSetExpectedText));
            OnPropertyChanged(nameof(ValidationSetAcceptanceText));
            OnPropertyChanged(nameof(ValidationSetCalibrationText));
            OnPropertyChanged(nameof(ValidationSetNextActionText));
        }


        private string BuildValidationSetAcceptanceText()
        {
            return BuildValidationSetEvidence().AcceptanceText;
        }

        private string BuildValidationSetCalibrationText()
        {
            return BuildValidationSetEvidence().CalibrationText;
        }

        private OpenVisionRecipeValidationEvidence BuildValidationSetEvidence()
        {
            return validationEvidenceOwner.Build(
                NormalizeRecipeName(selectedRecipeName),
                SelectedPipelineOption?.PipelineName ?? string.Empty,
                SelectedPipelineOption != null);
        }



        private OpenVisionRecipeOperatorDecisionPresentation BuildOperatorDecisionPresentation()
        {
            OpenVisionRecipePairSampleRunSummary selectedRole = SelectedPairSampleResult;
            OpenVisionRecipeSampleMatrixRow selectedMatrix = SelectedSampleMatrixRow;
            OpenVisionRecipeBatchSampleResultOption selectedBatchSample = SelectedRecentBatchSampleResultOption;
            OpenVisionRecipeBatchRunComparisonRow selectedBatchComparison = SelectedRecentBatchRunComparisonRow;
            string evidenceFailedStepName = OpenVisionRecipeOperatorDecisionPresenter.ResolveEvidenceFailedStepName(
                selectedRole,
                selectedMatrix,
                selectedBatchSample,
                selectedBatchComparison);
            OpenVisionRecipePipelineStepPreview evidenceStep = !string.IsNullOrWhiteSpace(evidenceFailedStepName)
                ? FindPipelinePreviewStep(evidenceFailedStepName)
                : SelectedPipelinePreviewStep;
            OpenVisionRecipePipelineStepPreview handoffStep = selectedRole?.CanOpenFailedStep == true
                ? FindPipelinePreviewStep(selectedRole.FailedStepText)
                : SelectedPipelinePreviewStep;

            return OpenVisionRecipeOperatorDecisionPresenter.Build(
                new OpenVisionRecipeOperatorDecisionRequest(
                    SelectedRecipeSummary,
                    LatestSampleRunSummary,
                    LatestPairRunSummary,
                    LatestCatalogBenchmarkSummary,
                    RecentBatchRunComparisonRows,
                    RecentBatchRunComparisonSummaryText,
                    selectedMatrix,
                    selectedRole,
                    selectedBatchSample,
                    selectedBatchComparison,
                    SelectedSampleOption?.Sample?.ExpectedText,
                    evidenceStep,
                    handoffStep));
        }

        private bool CanCopyOperatorHandoffReport()
        {
            return !string.IsNullOrWhiteSpace(OperatorHandoffReportText);
        }

        private void CopyOperatorHandoffReport()
        {
            string report = OperatorHandoffReportText;
            if (string.IsNullOrWhiteSpace(report))
            {
                OperatorHandoffReportStatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.CopyOperatorHandoffReport.NoReportToCopy");
                return;
            }

            try
            {
                copyTextToClipboard(report);
                OperatorHandoffReportStatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.CopyOperatorHandoffReport.ReportCopiedToClipboard");
            }
            catch (Exception ex)
            {
                OperatorHandoffReportStatusText = (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.CopyOperatorHandoffReport.ClipboardCopyFailed") + " ") + ex.Message;
            }
        }

        private bool CanCopySelectedRecentBatchRunReview()
        {
            return SelectedRecentBatchRunOption != null
                && !string.IsNullOrWhiteSpace(SelectedRecentBatchRunOption.SummaryPath)
                && !string.IsNullOrWhiteSpace(SelectedRecentBatchRunReviewText);
        }

        private void CopySelectedRecentBatchRunReview()
        {
            string review = SelectedRecentBatchRunReviewText;
            if (string.IsNullOrWhiteSpace(review))
            {
                SelectedRecentBatchRunReviewCopyStatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.CopySelectedRecentBatchRunReview.NoRunReviewToCopy");
                return;
            }

            try
            {
                copyTextToClipboard(review);
                SelectedRecentBatchRunReviewCopyStatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.CopySelectedRecentBatchRunReview.RunReviewCopiedToClipboard");
            }
            catch (Exception ex)
            {
                SelectedRecentBatchRunReviewCopyStatusText = (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.CopySelectedRecentBatchRunReview.RunReviewCopyFailed") + " ") + ex.Message;
            }
        }

        private bool CanRunRecipeGuidedNextAction()
        {
            return OpenVisionRecipeGuidedWorkflowPresenter.ResolveNextAction(
                CreateRecipeGuidedWorkflowActionRequest()) != OpenVisionRecipeGuidedWorkflowAction.None;
        }

        private void RunRecipeGuidedNextAction()
        {
            InvalidateCommandFileStateCache();
            switch (OpenVisionRecipeGuidedWorkflowPresenter.ResolveNextAction(
                CreateRecipeGuidedWorkflowActionRequest()))
            {
                case OpenVisionRecipeGuidedWorkflowAction.ValidateLlmXmlDraft:
                    ValidateLlmXmlDraft();
                    return;
                case OpenVisionRecipeGuidedWorkflowAction.DuplicatePipelineFromSample:
                    DuplicatePipelineFromSample();
                    return;
                case OpenVisionRecipeGuidedWorkflowAction.ActivateSelectedPipeline:
                    ActivateSelectedPipeline();
                    return;
                case OpenVisionRecipeGuidedWorkflowAction.RunSelectedSampleCheck:
                    RunSelectedSampleCheck();
                    return;
                case OpenVisionRecipeGuidedWorkflowAction.LoadSelectedStepParameters:
                    LoadSelectedStepParameters();
                    return;
                case OpenVisionRecipeGuidedWorkflowAction.RunSelectedSamplePairCheck:
                    RunSelectedSamplePairCheck();
                    return;
                case OpenVisionRecipeGuidedWorkflowAction.OpenSelectedStepTool:
                    OpenSelectedStepTool();
                    return;
                default:
                    StatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.RunRecipeGuidedNextAction.NoGuidedNextActionIs");
                    return;
            }
        }

        private OpenVisionRecipeGuidedWorkflowActionRequest CreateRecipeGuidedWorkflowActionRequest()
        {
            return new OpenVisionRecipeGuidedWorkflowActionRequest
            {
                Summary = SelectedRecipeSummary,
                Sample = LatestSampleRunSummary,
                Pair = LatestPairRunSummary,
                CanValidateLlmXmlDraft = CanUseLlmXmlDraft(),
                CanDuplicatePipelineFromSample = CanDuplicatePipelineFromSample(),
                CanActivateSelectedPipeline = CanUseSelectedPipeline(),
                CanRunSelectedSampleCheck = CanRunSelectedSampleCheck(),
                CanLoadSelectedStepParameters = CanLoadSelectedStepParameters(),
                CanRunSelectedSamplePairCheck = CanRunSelectedSamplePairCheck(),
                CanOpenSelectedStepTool = CanOpenSelectedStepTool()
            };
        }

        private void RefreshRecentBatchRunComparison()
        {
            OpenVisionRecipeRunHistoryComparison comparison = runHistoryOrchestrationOwner.BuildComparison(
                SelectedRecentBatchRunOption,
                SelectedBenchmarkBaselineRunOption,
                RecentBatchRunOptions);
            RecentBatchRunComparisonRows = comparison.Rows;
            SelectedRecentBatchRunComparisonRow = comparison.SelectedRow;
            OnPropertyChanged(nameof(RecentBatchRunComparisonSummaryText));
            OnPropertyChanged(nameof(SelectedRecentBatchRunComparisonReviewText));
        }










        private OpenVisionRecipePipelineEditValidationRequest CreatePipelineEditValidationRequest()
        {
            return new OpenVisionRecipePipelineEditValidationRequest
            {
                SelectedRecipeName = NormalizeRecipeName(selectedRecipeName),
                RecipeNames = RecipeOptions,
                HasSelectedPipelineOption = SelectedPipelineOption != null,
                SelectedPipelineName = SelectedPipelineOption?.PipelineName,
                RequestedPipelineName = PipelineEditName,
                NormalizedPipelineName = NormalizePipelineName(PipelineEditName),
                PipelineNames = PipelineOptions
                    .Select(option => option.PipelineName)
                    .ToArray()
            };
        }


        private void SuggestPinGapIntentRoiSamples()
        {
            string imagePath = ResolvePinGapRoiSuggestionImagePath();
            if (string.IsNullOrWhiteSpace(imagePath))
            {
                StatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.SuggestPinGapIntentRoiSamples.NoSampleReferenceImageIs");
                return;
            }

            try
            {
                (int width, int height) = OpenVisionBitmapImagePreviewFactory.ReadPixelSize(imagePath);
                IReadOnlyList<OpenVisionRecipePinGapIntentSkill.RoiSample> samples =
                    OpenVisionRecipePinGapIntentSkill.CreateScaledRoiSamples(width, height);
                PinGapIntentRoiText = OpenVisionRecipePinGapIntentSkill.FormatRoiSamples(samples);
                StatusText = (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.SuggestPinGapIntentRoiSamples.SuggestedPinGapROISamples") + " ")
                    + Path.GetFileName(imagePath)
                    + " ("
                    + width.ToString(CultureInfo.InvariantCulture)
                    + "x"
                    + height.ToString(CultureInfo.InvariantCulture)
                    + ")";
            }
            catch (Exception ex)
            {
                StatusText = (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.SuggestPinGapIntentRoiSamples.PinGapROISuggestionFailed") + " ")
                    + ex.GetBaseException().Message;
            }
        }

        private async void RunValidationSuite()
        {
            await RunValidationSuiteAsync();
        }

        private async Task RunValidationSuiteAsync()
        {
            InvalidateCommandFileStateCache();
            if (!CanRunValidationSuite())
            {
                return;
            }

            await executionSession.RunValidationSuiteAsync(
                SelectedValidationSuiteScopeOption?.Key ?? OpenVisionRecipeValidationSuiteScopeOption.SelectedSampleKey,
                NormalizeRecipeName(selectedRecipeName),
                SelectedPipelineOption?.PipelineName ?? string.Empty,
                SelectedSampleOption,
                SelectedValidationSetOption);
        }

        private bool CanStopValidationSuite()
        {
            return executionSession.CanStop;
        }

        private void RequestValidationSuiteStop()
        {
            if (!CanStopValidationSuite())
            {
                return;
            }

            executionSession.RequestStop(OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.RequestValidationSuiteStop.StoppingAfterTheCurrentImage"));
        }

        private async void RunSelectedSampleCheck()
        {
            await RunSelectedSampleCheckAsync();
        }

        private async Task RunSelectedSampleCheckAsync()
        {
            if (!CanRunSelectedSampleCheck())
            {
                return;
            }

            await executionSession.RunSelectedSampleCheckAsync(
                NormalizeRecipeName(selectedRecipeName),
                SelectedPipelineOption?.PipelineName ?? string.Empty,
                SelectedSampleOption);
        }

        private async void RunSelectedSamplePairCheck()
        {
            await RunSelectedSamplePairCheckAsync();
        }

        private async Task RunSelectedSamplePairCheckAsync()
        {
            InvalidateCommandFileStateCache();
            if (!CanRunSelectedSamplePairCheck())
            {
                return;
            }

            await executionSession.RunSelectedSamplePairCheckAsync(
                NormalizeRecipeName(selectedRecipeName),
                SelectedPipelineOption?.PipelineName ?? string.Empty,
                SelectedSampleOption);
        }

        private async void RunCatalogBenchmark()
        {
            await RunCatalogBenchmarkAsync();
        }

        private async Task RunCatalogBenchmarkAsync()
        {
            if (!CanRunCatalogBenchmark())
            {
                return;
            }

            await executionSession.RunCatalogBenchmarkAsync(
                NormalizeRecipeName(selectedRecipeName),
                SelectedPipelineOption?.PipelineName ?? string.Empty);
        }

        private void BuildLlmPrompt()
        {
            LlmPromptText = BuildLlmPromptText();
            StatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.BuildLlmPrompt.BuiltLLMPromptFromCurrent");
        }

        private bool CanCopyLlmPrompt()
        {
            return !string.IsNullOrWhiteSpace(LlmPromptText);
        }

        private void CopyLlmPrompt()
        {
            string prompt = LlmPromptText;
            if (string.IsNullOrWhiteSpace(prompt))
            {
                LlmPromptCopyStatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.CopyLlmPrompt.NoPromptToCopy");
                return;
            }

            try
            {
                copyTextToClipboard(prompt);
                LlmPromptCopyStatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.CopyLlmPrompt.PromptCopiedToClipboard");
            }
            catch (Exception ex)
            {
                LlmPromptCopyStatusText = (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.CopyLlmPrompt.PromptCopyFailed") + " ") + ex.Message;
            }
        }

        private bool CanCopyLlmReviewBundle()
        {
            return !string.IsNullOrWhiteSpace(LlmXmlDraftText)
                || !string.IsNullOrWhiteSpace(LlmXmlDraftValidationReport)
                || !string.IsNullOrWhiteSpace(LlmXmlDraftDependencyReport)
                || !string.IsNullOrWhiteSpace(LlmXmlDraftDiffReport);
        }

        private void CopyLlmReviewBundle()
        {
            string bundle = BuildLlmReviewBundleText();
            if (string.IsNullOrWhiteSpace(bundle))
            {
                LlmReviewBundleCopyStatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.CopyLlmReviewBundle.NoReviewBundleToCopy");
                return;
            }

            try
            {
                copyTextToClipboard(bundle);
                LlmReviewBundleCopyStatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.CopyLlmReviewBundle.LLMReviewBundleCopiedTo");
            }
            catch (Exception ex)
            {
                LlmReviewBundleCopyStatusText = (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.CopyLlmReviewBundle.LLMReviewBundleCopyFailed") + " ") + ex.Message;
            }
        }

        private void PasteLlmXmlDraftFromClipboard()
        {
            try
            {
                if (!clipboardContainsText())
                {
                    LlmXmlDraftPasteStatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.PasteLlmXmlDraftFromClipboard.ClipboardDoesNotContainXML");
                    return;
                }

                string xmlText = readClipboardText();
                if (string.IsNullOrWhiteSpace(xmlText))
                {
                    LlmXmlDraftPasteStatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.PasteLlmXmlDraftFromClipboard.ClipboardXMLTextIsEmpty");
                    return;
                }

                LlmXmlDraftText = xmlText;
                LlmXmlDraftPasteStatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.PasteLlmXmlDraftFromClipboard.PastedClipboardXMLIntoThe");
                StatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.PasteLlmXmlDraftFromClipboard.LLMXMLDraftPastedFrom");
            }
            catch (Exception ex)
            {
                LlmXmlDraftPasteStatusText = (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.PasteLlmXmlDraftFromClipboard.PasteXMLFailed") + " ") + ex.Message;
            }
        }

        private string BuildLlmReviewBundleText()
        {
            if (!CanCopyLlmReviewBundle())
            {
                return string.Empty;
            }

            string recipeName = NormalizeRecipeName(selectedRecipeName);
            return OpenVisionRecipeLlmReviewBundleBuilder.Build(new OpenVisionRecipeLlmReviewBundleRequest
            {
                RecipeName = recipeName,
                PipelineName = SelectedPipelineOption?.PipelineName ?? string.Empty,
                Template = SelectedLlmToolTemplate,
                SelectedStepOperatorContextText = PipelineSelectedStepOperatorContextText,
                FailureReviewText = FailureReviewText,
                ValidationReport = LlmXmlDraftValidationReport,
                DependencyReport = LlmXmlDraftDependencyReport,
                DraftReviewReport = LlmXmlDraftReviewReport,
                DiffReport = LlmXmlDraftDiffReport,
                XmlDraftText = LlmXmlDraftText
            });
        }

        internal string BuildLlmReviewBundleTextForTest()
        {
            return BuildLlmReviewBundleText();
        }

        private void CreateLlmTemplateXmlDraft()
        {
            VisionPipeline pipeline = CreateLlmTemplatePipeline();
            LlmPromptText = BuildLlmPromptText();
            LlmXmlDraftText = SerializePipelineToXmlText(pipeline);
            ValidateLlmXmlDraftText(false);
            StatusText = (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.CreateLlmTemplateXmlDraft.CreatedGuidedSetupDraftXML") + " ")
                + SelectedLlmToolTemplate;
        }

        private void CreateGuidedSetupStarterXml()
        {
            if (OpenVisionRecipeLlmIntent.IsHybridRelativeRoiGapTemplate(SelectedLlmToolTemplate))
            {
                CreateHybridRelativeRoiIntentXmlDraft();
            }
            else if (OpenVisionRecipeLlmIntent.IsPinArrayGapTemplate(SelectedLlmToolTemplate))
            {
                CreatePinArrayGapIntentXmlDraft();
            }
            else if (OpenVisionRecipeLlmIntent.IsDarkBandGapTemplate(SelectedLlmToolTemplate))
            {
                CreateDarkBandGapIntentXmlDraft();
            }
            else if (OpenVisionRecipeLlmIntent.IsLocatorRelativeBlobTemplate(SelectedLlmToolTemplate))
            {
                CreateLocatorRelativeBlobIntentXmlDraft();
            }
            else if (IsLineDistanceTemplate(SelectedLlmToolTemplate))
            {
                CreatePinGapIntentXmlDraft();
            }
            else if (IsBlobTemplate(SelectedLlmToolTemplate))
            {
                CreateBlobCountIntentXmlDraft();
            }
            else if (IsContourTemplate(SelectedLlmToolTemplate))
            {
                CreateContourCountIntentXmlDraft();
            }
            else if (IsEdgeBasedTemplate(SelectedLlmToolTemplate))
            {
                CreateEdgeBasedIntentXmlDraft();
            }
            else if (IsFeatureMatchingTemplate(SelectedLlmToolTemplate))
            {
                CreateFeatureMatchingIntentXmlDraft();
            }
            else if (IsMatchingTemplate(SelectedLlmToolTemplate))
            {
                CreateMatchingIntentXmlDraft();
            }
            else if (IsReferenceDifferenceTemplate(SelectedLlmToolTemplate))
            {
                CreateReferenceDifferenceIntentXmlDraft();
            }
            else if (IsMeanTemplate(SelectedLlmToolTemplate))
            {
                CreateMeanIntentXmlDraft();
            }
            else
            {
                CreateLlmTemplateXmlDraft();
            }

            if (llmXmlDraftImportReady && !string.IsNullOrWhiteSpace(LlmXmlDraftText))
            {
                SetGuidedSetupDraftStale(false);
            }
        }

        private bool CanCreateGuidedSetupStarterXml()
        {
            return CanUseSelectedRecipe() && IsGuidedSetupIntentInputReady;
        }

        private bool IsPinGapPixelOnly => string.IsNullOrWhiteSpace(PinGapIntentScaleText);

        private string PinGapIntentUnitText => IsPinGapPixelOnly ? "px" : "mm";

        private string PinGapIntentAverageMetricName => IsPinGapPixelOnly
            ? VisionPipelineKnownMetrics.DistancePxAvg
            : VisionPipelineKnownMetrics.DistanceMmAvg;

        private string PinGapIntentRangeMetricName => IsPinGapPixelOnly
            ? VisionPipelineKnownMetrics.DistancePxRange
            : VisionPipelineKnownMetrics.DistanceMmRange;

        private bool CanFreezePinArrayGapValidationIdentity()
        {
            return OpenVisionRecipeLlmIntent.IsPinArrayGapTemplate(SelectedLlmToolTemplate)
                && !executionSession.IsValidationSuiteRunning
                && validationSetDocumentOwner.StorageReady
                && CanUseSelectedPipeline()
                && PinArrayGapTrainValidationSetOption != null
                && PinArrayGapValidationValidationSetOption != null
                && PinArrayGapTestValidationSetOption != null;
        }

        private void FreezePinArrayGapValidationIdentity()
        {
            if (!CanFreezePinArrayGapValidationIdentity())
            {
                return;
            }

            string recipeName = NormalizeRecipeName(selectedRecipeName);
            OpenVisionRecipePinArrayGapValidationIdentityResult result =
                pinArrayGapValidationIdentityOwner.Freeze(
                    recipeName,
                    SelectedPipelineOption?.PipelineName ?? string.Empty,
                    PinArrayGapTrainValidationSetOption,
                    PinArrayGapValidationValidationSetOption,
                    PinArrayGapTestValidationSetOption);
            if (!result.Succeeded)
            {
                IsPinArrayGapValidationIdentityFrozen = false;
                PinArrayGapValidationStatusText = (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.FreezePinArrayGapValidationIdentity.PHASEREVIEW") + " ") + result.Error;
                StatusText = PinArrayGapValidationStatusText;
                RefreshCommandState();
                return;
            }

            IsPinArrayGapValidationIdentityFrozen = true;
            PinArrayGapValidationStatusText = BuildPinArrayGapFrozenStatus(result.Record);
            StatusText = PinArrayGapValidationStatusText;
            RefreshCommandState();
        }

        private bool CanOpenPinArrayGapValidationRuns()
        {
            return OpenVisionRecipeLlmIntent.IsPinArrayGapTemplate(SelectedLlmToolTemplate)
                && validationSetDocumentOwner.StorageReady
                && CanUseSelectedPipeline()
                && PinArrayGapTrainValidationSetOption != null;
        }

        private void OpenPinArrayGapValidationRuns()
        {
            if (!CanOpenPinArrayGapValidationRuns())
            {
                return;
            }

            SelectedValidationSetOption = PinArrayGapTrainValidationSetOption;
            SelectLocalValidationSetScope();
            openPinArrayGapValidationRuns();
            StatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.OpenPinArrayGapValidationRuns.TrainSetSelectedExplicitlyRun");
        }

        private void RefreshPinArrayGapValidationIdentityState()
        {
            IsPinArrayGapValidationIdentityFrozen = false;
            if (SelectedPipelineOption == null
                || PinArrayGapTrainValidationSetOption == null
                || PinArrayGapValidationValidationSetOption == null
                || PinArrayGapTestValidationSetOption == null)
            {
                PinArrayGapValidationStatusText = string.Empty;
                return;
            }

            string recipeName = NormalizeRecipeName(selectedRecipeName);
            OpenVisionRecipePinArrayGapValidationIdentityResult result =
                pinArrayGapValidationIdentityOwner.Evaluate(
                    recipeName,
                    SelectedPipelineOption?.PipelineName ?? string.Empty,
                    PinArrayGapTrainValidationSetOption,
                    PinArrayGapValidationValidationSetOption,
                    PinArrayGapTestValidationSetOption);
            if (!result.Succeeded)
            {
                PinArrayGapValidationStatusText = result.Error.Contains("does not exist", StringComparison.OrdinalIgnoreCase)
                    ? OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.RefreshPinArrayGapValidationIdentityState.PHASENOTFROZENReviewThe")
                    : (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.FreezePinArrayGapValidationIdentity.PHASEREVIEW") + " ") + result.Error;
                return;
            }

            if (!result.Matches)
            {
                PinArrayGapValidationStatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.RefreshPinArrayGapValidationIdentityState.PHASESTALEXMLOrSet");
                return;
            }

            IsPinArrayGapValidationIdentityFrozen = true;
            PinArrayGapValidationStatusText = BuildPinArrayGapFrozenStatus(result.Record);
        }

        private static string BuildPinArrayGapFrozenStatus(OpenVisionRecipePinArrayGapValidationRecord record)
        {
            if (record == null)
            {
                return string.Empty;
            }

            return string.Format(
                CultureInfo.InvariantCulture,
                OpenVisionLanguageService.T("Recipe.Validation.FrozenSummary"),
                record.PipelineName,
                record.Train.ImageCount,
                record.Validation.ImageCount,
                record.Test.ImageCount,
                record.DistancePxRangeMaximum);
        }

        private void NotifyPinArrayGapIntentTextChanged()
        {
            OnPropertyChanged(nameof(PinArrayGapIntentContractText));
            NotifyGuidedSetupIntentInputChanged();
            RefreshCommandState();
        }

        private void NotifyHybridRelativeRoiIntentTextChanged()
        {
            OnPropertyChanged(nameof(HybridRelativeRoiBoundaryText));
            NotifyGuidedSetupIntentInputChanged();
            RefreshCommandState();
        }

        private void NotifyBlobCountIntentTextChanged()
        {
            OnPropertyChanged(nameof(BlobCountIntentWorkflowText));
            OnPropertyChanged(nameof(BlobCountIntentFeedbackText));
            OnPropertyChanged(nameof(BlobCountIntentLatestRunText));
            NotifyGuidedSetupIntentInputChanged();
            RefreshCommandState();
        }

        private void NotifyGuidedSetupIntentInputChanged()
        {
            InvalidateLocatorEvidenceCompilation();
            if (!string.IsNullOrWhiteSpace(LlmXmlDraftText))
            {
                llmXmlDraftImportReady = false;
                SetGuidedSetupDraftStale(true);
            }

            OnPropertyChanged(nameof(IsGuidedSetupIntentInputReady));
            OnPropertyChanged(nameof(GuidedSetupIntentInputStatusText));
        }

        private void SetGuidedSetupDraftStale(bool value)
        {
            if (isGuidedSetupDraftStale == value)
            {
                return;
            }

            isGuidedSetupDraftStale = value;
            OnPropertyChanged(nameof(IsGuidedSetupDraftStale));
            OnPropertyChanged(nameof(GuidedSetupDraftLabelText));
        }

        private void NotifyContourCountIntentTextChanged()
        {
            OnPropertyChanged(nameof(ContourCountIntentWorkflowText));
            OnPropertyChanged(nameof(ContourCountIntentFeedbackText));
            OnPropertyChanged(nameof(ContourCountIntentLatestRunText));
            NotifyGuidedSetupIntentInputChanged();
            RefreshCommandState();
        }

        private void NotifyMatchingIntentTextChanged()
        {
            NotifyGuidedSetupIntentInputChanged();
            RefreshCommandState();
        }

        private void NotifyFeatureMatchingIntentTextChanged()
        {
            NotifyGuidedSetupIntentInputChanged();
            RefreshCommandState();
        }

        private void NotifyEdgeBasedIntentTextChanged()
        {
            NotifyGuidedSetupIntentInputChanged();
            RefreshCommandState();
        }

        private void NotifyReferenceDifferenceIntentTextChanged()
        {
            NotifyGuidedSetupIntentInputChanged();
            RefreshCommandState();
        }

        private void NotifyMeanIntentTextChanged()
        {
            NotifyGuidedSetupIntentInputChanged();
            RefreshCommandState();
        }

        private void CreateHybridRelativeRoiIntentXmlDraft()
        {
            if (!OpenVisionRecipeHybridRelativeRoiIntentSkill.TryValidateInputs(
                    LlmReferenceImagePath,
                    MatchingIntentSearchRoiText,
                    HybridRelativeRoiText,
                    HybridReferencePoseText,
                    MatchingIntentScoreMinText,
                    HybridScoreMarginText,
                    HybridAngleMinimumText,
                    HybridAngleMaximumText,
                    HybridScaleRatioMinimumText,
                    HybridScaleRatioMaximumText,
                    HybridMinimumValidPixelRatioText,
                    out OpenVisionRecipePinGapIntentSkill.RoiSample searchRoi,
                    out OpenVisionRecipePinGapIntentSkill.RoiSample measurementRoi,
                    out OpenVisionRecipeHybridRelativeRoiIntentSkill.ReferencePose referencePose,
                    out double scoreMinimum,
                    out double scoreMargin,
                    out double angleMinimum,
                    out double angleMaximum,
                    out double scaleRatioMinimum,
                    out double scaleRatioMaximum,
                    out double minimumValidPixelRatio,
                    out string message))
            {
                StatusText = (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.CreateHybridRelativeRoiIntentXmlDraft.CheckLocatorAlignedGapInputs") + " ") + message;
                return;
            }

            VisionPipeline pipeline = OpenVisionRecipeHybridRelativeRoiIntentSkill.CreateMeasurementPipeline(
                LlmReferenceImagePath,
                searchRoi,
                measurementRoi,
                referencePose,
                scoreMinimum,
                scoreMargin,
                angleMinimum,
                angleMaximum,
                scaleRatioMinimum,
                scaleRatioMaximum,
                minimumValidPixelRatio);
            SelectedLlmToolTemplate = OpenVisionGuidedSetupCatalog.HybridRelativeRoiGapTemplate;
            LlmPromptText = BuildLlmPromptText();
            LlmXmlDraftText = SerializePipelineToXmlText(pipeline);
            ValidateLlmXmlDraftText(false);
            StatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.CreateHybridRelativeRoiIntentXmlDraft.CreatedTheLocatorAlignedRelative");
        }

        private void CreatePinArrayGapIntentXmlDraft()
        {
            string sourceImagePath = ResolvePinGapRoiSuggestionImagePath();
            if (string.IsNullOrWhiteSpace(sourceImagePath))
            {
                StatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.CreatePinArrayGapIntentXmlDraft.SelectASampleOrReference");
                return;
            }

            bool roiReady = OpenVisionRecipePinArrayGapIntentSkill.TryParseRowRois(
                PinArrayGapRoiText,
                out IReadOnlyList<OpenVisionRecipePinGapIntentSkill.RoiSample> rowRois,
                out string roiMessage);
            bool thresholdReady = int.TryParse(
                PinArrayGapDarkThresholdText,
                NumberStyles.Integer,
                CultureInfo.InvariantCulture,
                out int darkThreshold);
            bool coverageReady = double.TryParse(
                PinArrayGapMinDarkCoverageRatioText,
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out double minimumDarkCoverageRatio);
            bool minimumPinWidthReady = int.TryParse(
                PinArrayGapMinPinWidthText,
                NumberStyles.Integer,
                CultureInfo.InvariantCulture,
                out int minimumPinWidth);
            bool maximumBreakWidthReady = int.TryParse(
                PinArrayGapMaxPinBreakWidthText,
                NumberStyles.Integer,
                CultureInfo.InvariantCulture,
                out int maximumPinBreakWidth);
            bool minimumGapWidthReady = int.TryParse(
                PinArrayGapMinGapWidthText,
                NumberStyles.Integer,
                CultureInfo.InvariantCulture,
                out int minimumGapWidth);
            string rangeText = (PinArrayGapRangeMaxText ?? string.Empty).Trim();
            bool measurementOnly = rangeText.Length == 0;
            bool rangeReady = measurementOnly
                || (double.TryParse(
                        rangeText,
                        NumberStyles.Float,
                        CultureInfo.InvariantCulture,
                        out double parsedRangeMaximum)
                    && !double.IsNaN(parsedRangeMaximum)
                    && !double.IsInfinity(parsedRangeMaximum)
                    && parsedRangeMaximum > 0D);

            if (!roiReady
                || !thresholdReady
                || !coverageReady
                || !minimumPinWidthReady
                || !maximumBreakWidthReady
                || !minimumGapWidthReady
                || !rangeReady)
            {
                StatusText = (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.CreatePinArrayGapIntentXmlDraft.CheckPinRowEdgeGap") + " ")
                    + roiMessage;
                return;
            }

            try
            {
                (int width, int height) = OpenVisionBitmapImagePreviewFactory.ReadPixelSize(sourceImagePath);
                if (!OpenVisionRecipePinArrayGapIntentSkill.TryValidateV1Inputs(
                        PinArrayGapMeasurementText,
                        PinArrayGapPolarityText,
                        OpenVisionRecipePinArrayGapIntentSkill.SupportedUnitMode,
                        rowRois,
                        width,
                        height,
                        darkThreshold,
                        minimumDarkCoverageRatio,
                        minimumPinWidth,
                        maximumPinBreakWidth,
                        minimumGapWidth,
                        out string validationMessage))
                {
                    StatusText = validationMessage;
                    return;
                }

                double maximumDistancePxRange = measurementOnly
                    ? 0D
                    : double.Parse(rangeText, NumberStyles.Float, CultureInfo.InvariantCulture);
                VisionPipeline pipeline = measurementOnly
                    ? OpenVisionRecipePinArrayGapIntentSkill.CreateMeasurementPipeline(
                        rowRois,
                        darkThreshold,
                        minimumDarkCoverageRatio,
                        minimumPinWidth,
                        maximumPinBreakWidth,
                        minimumGapWidth)
                    : OpenVisionRecipePinArrayGapIntentSkill.CreateJudgedPipeline(
                        rowRois,
                        darkThreshold,
                        minimumDarkCoverageRatio,
                        minimumPinWidth,
                        maximumPinBreakWidth,
                        minimumGapWidth,
                        maximumDistancePxRange);

                SelectedLlmToolTemplate = OpenVisionGuidedSetupCatalog.PinArrayGapTemplate;
                LlmPromptText = BuildLlmPromptText();
                LlmXmlDraftText = SerializePipelineToXmlText(pipeline);
                ValidateLlmXmlDraftText(false);
                StatusText = measurementOnly
                    ? OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.CreatePinArrayGapIntentXmlDraft.CreatedAPinRowEdge")
                    : OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.CreatePinArrayGapIntentXmlDraft.CreatedAPinRowEdge2");
            }
            catch (Exception ex)
            {
                StatusText = (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.CreatePinArrayGapIntentXmlDraft.PinRowEdgeGapXML") + " ")
                    + ex.GetBaseException().Message;
            }
        }

        private void CreatePinGapIntentXmlDraft()
        {
            bool pixelOnly = IsPinGapPixelOnly;
            double mmPerPixel = 0;
            if (!OpenVisionRecipePinGapIntentSkill.TryParseRoiSamples(PinGapIntentRoiText, out IReadOnlyList<OpenVisionRecipePinGapIntentSkill.RoiSample> roiSamples, out string roiMessage)
                || !OpenVisionRecipePinGapIntentSkill.TryParsePositiveDouble(PinGapIntentDistanceMinText, out double minimumDistance)
                || !OpenVisionRecipePinGapIntentSkill.TryParsePositiveDouble(PinGapIntentDistanceMaxText, out double maximumDistance)
                || !OpenVisionRecipePinGapIntentSkill.TryParsePositiveDouble(PinGapIntentRangeMaxText, out double maximumRange)
                || (!pixelOnly && !OpenVisionRecipePinGapIntentSkill.TryParsePositiveDouble(PinGapIntentScaleText, out mmPerPixel)))
            {
                StatusText = (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.CreatePinGapIntentXmlDraft.CheckPinGapSkillInputs") + " ")
                    + roiMessage;
                return;
            }

            if (minimumDistance > maximumDistance)
            {
                StatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.CreatePinGapIntentXmlDraft.PinGapMinCannotBe");
                return;
            }

            SelectedLlmToolTemplate = "Pin gap / edge distance (LineDistance)";
            VisionPipeline pipeline = pixelOnly
                ? OpenVisionRecipePinGapIntentSkill.CreatePixelPipeline(
                    roiSamples,
                    minimumDistance,
                    maximumDistance,
                    maximumRange)
                : OpenVisionRecipePinGapIntentSkill.CreatePipeline(
                    roiSamples,
                    minimumDistance,
                    maximumDistance,
                    maximumRange,
                    mmPerPixel);

            LlmPromptText = BuildLlmPromptText()
                + Environment.NewLine
                + Environment.NewLine
                + "[Pin gap skill inputs]"
                + Environment.NewLine
                + "ROI samples: " + OpenVisionRecipePinGapIntentSkill.FormatRoiSamples(roiSamples)
                + Environment.NewLine
                + "Default scope: whole visible pin array unless the user marked one specific pair or region."
                + Environment.NewLine
                + "Unit mode: " + (pixelOnly ? "PX-ONLY (no physical-unit claim)" : "MM-READY")
                + Environment.NewLine
                + "Nominal " + PinGapIntentAverageMetricName + ": " + minimumDistance.ToString("0.###", CultureInfo.InvariantCulture)
                + ".." + maximumDistance.ToString("0.###", CultureInfo.InvariantCulture) + " " + PinGapIntentUnitText
                + Environment.NewLine
                + "Consistency " + PinGapIntentRangeMetricName + " max: " + maximumRange.ToString("0.###", CultureInfo.InvariantCulture) + " " + PinGapIntentUnitText
                + Environment.NewLine
                + "Scale mm/px: " + (pixelOnly ? "not provided" : mmPerPixel.ToString("0.######", CultureInfo.InvariantCulture))
                + Environment.NewLine
                + "Generated contract: every ROI sample gets " + PinGapIntentAverageMetricName + " and " + PinGapIntentRangeMetricName + " gates, then a final OverlayMerge review. No Step runs until the user explicitly validates/imports/runs.";
            LlmXmlDraftText = SerializePipelineToXmlText(pipeline);
            ValidateLlmXmlDraftText(false);
            StatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.CreatePinGapIntentXmlDraft.CreatedPinGapSkillXML");
        }

        private void CreateDarkBandGapIntentXmlDraft()
        {
            if (!OpenVisionRecipeDarkBandGapIntentSkill.TryParseCoarseRoi(
                    DarkBandGapIntentRoiText,
                    out OpenVisionRecipePinGapIntentSkill.RoiSample roi,
                    out string message))
            {
                StatusText = OpenVisionLanguageService.T("Recipe.Gap.CheckRoi") + " " + message;
                return;
            }

            SelectedLlmToolTemplate = OpenVisionGuidedSetupCatalog.DarkBandGapTemplate;
            VisionPipeline pipeline = OpenVisionRecipeDarkBandGapIntentSkill.CreateMeasurementPipeline(roi);
            LlmPromptText = BuildLlmPromptText();
            LlmXmlDraftText = SerializePipelineToXmlText(pipeline);
            ValidateLlmXmlDraftText(false);
            StatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.CreateDarkBandGapIntentXmlDraft.CreatedADarkBandGap");
        }

        private void CreateLocatorRelativeBlobIntentXmlDraft()
        {
            if (!OpenVisionRecipeLocatorRelativeBlobIntentSkill.TryCreatePlan(
                    LlmReferenceImagePath,
                    MatchingIntentSearchRoiText,
                    HybridRelativeRoiText,
                    HybridReferencePoseText,
                    MatchingIntentScoreMinText,
                    HybridScoreMarginText,
                    HybridAngleMinimumText,
                    HybridAngleMaximumText,
                    HybridScaleRatioMinimumText,
                    HybridScaleRatioMaximumText,
                    HybridMinimumValidPixelRatioText,
                    BlobCountIntentThresholdText,
                    BlobCountIntentMinAreaText,
                    BlobCountIntentMaxAreaText,
                    ResolveLocatorRelativeBlobExpectedCountText(),
                    out OpenVisionRecipeLocatorRelativeBlobIntentSkill.Plan plan,
                    out string message))
            {
                StatusText = (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.CreateLocatorRelativeBlobIntentXmlDraft.CheckEvidenceConstrainedLocatorBlob") + " ") + message;
                return;
            }

            SelectedLlmToolTemplate = OpenVisionGuidedSetupCatalog.LocatorRelativeBlobTemplate;
            LlmPromptText = BuildLlmPromptText();
            LlmXmlDraftText = SerializePipelineToXmlText(
                OpenVisionRecipeLocatorRelativeBlobIntentSkill.CreateMeasurementPipeline(plan));
            ValidateLlmXmlDraftText(false);
            StatusText = plan.IsMeasurementOnly
                ? OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.CreateLocatorRelativeBlobIntentXmlDraft.CreatedAnEvidenceConstrainedLocator")
                : OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.CreateLocatorRelativeBlobIntentXmlDraft.CreatedAnEvidenceConstrainedLocator2");
        }

        private string ResolveLocatorRelativeBlobExpectedCountText()
        {
            if (!OpenVisionRecipeBlobCountIntentSkill.TryParseNonNegativeInt(
                    BlobCountIntentMinCountText,
                    out int minimum)
                || !OpenVisionRecipeBlobCountIntentSkill.TryParseNonNegativeInt(
                    BlobCountIntentMaxCountText,
                    out int maximum)
                || minimum != maximum)
            {
                return string.Empty;
            }

            return minimum.ToString(CultureInfo.InvariantCulture);
        }

        private void CreateBlobCountIntentXmlDraft()
        {
            if (!OpenVisionRecipeBlobCountIntentSkill.TryParseRoi(BlobCountIntentRoiText, out int roiX, out int roiY, out int roiWidth, out int roiHeight, out string roiMessage)
                || !OpenVisionRecipeBlobCountIntentSkill.TryParseByte(BlobCountIntentThresholdText, out int threshold)
                || !OpenVisionRecipeBlobCountIntentSkill.TryParseNonNegativeInt(BlobCountIntentMinCountText, out int minCount)
                || !OpenVisionRecipeBlobCountIntentSkill.TryParseNonNegativeInt(BlobCountIntentMaxCountText, out int maxCount)
                || !OpenVisionRecipeBlobCountIntentSkill.TryParsePositiveInt(BlobCountIntentMinAreaText, out int minArea)
                || !OpenVisionRecipeBlobCountIntentSkill.TryParsePositiveInt(BlobCountIntentMaxAreaText, out int maxArea))
            {
                StatusText = (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.CreateBlobCountIntentXmlDraft.CheckBlobCountSkillInputs") + " ")
                    + roiMessage;
                return;
            }

            if (minCount > maxCount)
            {
                StatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.CreateBlobCountIntentXmlDraft.BlobCountMinCountCannot");
                return;
            }

            if (minArea > maxArea)
            {
                StatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.CreateBlobCountIntentXmlDraft.BlobCountMinAreaCannot");
                return;
            }

            SelectedLlmToolTemplate = "Threshold + Blob";
            VisionPipeline pipeline = OpenVisionRecipeBlobCountIntentSkill.CreatePipeline(
                roiX,
                roiY,
                roiWidth,
                roiHeight,
                threshold,
                minCount,
                maxCount,
                minArea,
                maxArea);

            LlmPromptText = BuildLlmPromptText()
                + Environment.NewLine
                + Environment.NewLine
                + "[Blob count skill inputs]"
                + Environment.NewLine
                + "ROI: " + OpenVisionRecipeBlobCountIntentSkill.FormatRoi(roiX, roiY, roiWidth, roiHeight)
                + Environment.NewLine
                + "Threshold: " + threshold.ToString(CultureInfo.InvariantCulture)
                + Environment.NewLine
                + "Expected ResultCount: " + minCount.ToString(CultureInfo.InvariantCulture)
                + ".." + maxCount.ToString(CultureInfo.InvariantCulture)
                + Environment.NewLine
                + "Blob area px: " + minArea.ToString(CultureInfo.InvariantCulture)
                + ".." + maxArea.ToString(CultureInfo.InvariantCulture)
                + Environment.NewLine
                + "Generated contract: Step 1 creates a binary layer, Step 2 judges ResultCount. Neither Step runs until the user explicitly validates/imports/runs.";
            LlmXmlDraftText = SerializePipelineToXmlText(pipeline);
            ValidateLlmXmlDraftText(false);
            StatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.CreateBlobCountIntentXmlDraft.CreatedBlobCountSkillXML");
        }

        private void CreateContourCountIntentXmlDraft()
        {
            if (!OpenVisionRecipeContourCountIntentSkill.TryParseRoi(ContourCountIntentRoiText, out int roiX, out int roiY, out int roiWidth, out int roiHeight, out string roiMessage)
                || !OpenVisionRecipeContourCountIntentSkill.TryParseByte(ContourCountIntentThresholdText, out int threshold)
                || !OpenVisionRecipeContourCountIntentSkill.TryParseNonNegativeInt(ContourCountIntentMinCountText, out int minCount)
                || !OpenVisionRecipeContourCountIntentSkill.TryParseNonNegativeInt(ContourCountIntentMaxCountText, out int maxCount)
                || !OpenVisionRecipeContourCountIntentSkill.TryParsePositiveInt(ContourCountIntentMinAreaText, out int minArea)
                || !OpenVisionRecipeContourCountIntentSkill.TryParsePositiveInt(ContourCountIntentMaxAreaText, out int maxArea))
            {
                StatusText = (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.CreateContourCountIntentXmlDraft.CheckContourSkillInputsROI") + " ")
                    + roiMessage;
                return;
            }

            if (minCount > maxCount)
            {
                StatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.CreateContourCountIntentXmlDraft.ContourMinCountCannotBe");
                return;
            }

            if (minArea > maxArea)
            {
                StatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.CreateContourCountIntentXmlDraft.ContourMinAreaCannotBe");
                return;
            }

            SelectedLlmToolTemplate = "Shape boundary (Contour)";
            VisionPipeline pipeline = OpenVisionRecipeContourCountIntentSkill.CreatePipeline(
                roiX,
                roiY,
                roiWidth,
                roiHeight,
                threshold,
                minCount,
                maxCount,
                minArea,
                maxArea);

            LlmPromptText = BuildLlmPromptText()
                + Environment.NewLine
                + Environment.NewLine
                + "[Contour count/size skill inputs]"
                + Environment.NewLine
                + "ROI: " + OpenVisionRecipeContourCountIntentSkill.FormatRoi(roiX, roiY, roiWidth, roiHeight)
                + Environment.NewLine
                + "Threshold: " + threshold.ToString(CultureInfo.InvariantCulture)
                + Environment.NewLine
                + "Expected ResultCount: " + minCount.ToString(CultureInfo.InvariantCulture)
                + ".." + maxCount.ToString(CultureInfo.InvariantCulture)
                + Environment.NewLine
                + "Contour area px: " + minArea.ToString(CultureInfo.InvariantCulture)
                + ".." + maxArea.ToString(CultureInfo.InvariantCulture)
                + Environment.NewLine
                + "Generated contract: Step 1 creates a binary layer, Step 2 judges ResultCount, Step 3 judges AreaMax. No Step runs until the user explicitly validates/imports/runs.";
            LlmXmlDraftText = SerializePipelineToXmlText(pipeline);
            ValidateLlmXmlDraftText(false);
            StatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.CreateContourCountIntentXmlDraft.CreatedContourCountSizeSkill");
        }

        private void CreateMatchingIntentXmlDraft()
        {
            string templatePath = (LlmReferenceImagePath ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(templatePath) || !File.Exists(templatePath))
            {
                StatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.CreateMatchingIntentXmlDraft.SelectATemplateImageBefore");
                return;
            }

            if (!OpenVisionRecipeMatchingIntentSkill.TryParseRoi(MatchingIntentSearchRoiText, out int roiX, out int roiY, out int roiWidth, out int roiHeight, out string roiMessage)
                || !OpenVisionRecipeMatchingIntentSkill.TryParseScore(MatchingIntentScoreMinText, out double scoreMinimum)
                || !OpenVisionRecipeMatchingIntentSkill.TryParsePositiveInt(MatchingIntentExpectedCountText, out int expectedCount))
            {
                StatusText = (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.CreateMatchingIntentXmlDraft.CheckMatchingInputsSearchROI") + " ")
                    + roiMessage;
                return;
            }

            SelectedLlmToolTemplate = "Template Matching";
            VisionPipeline pipeline = OpenVisionRecipeMatchingIntentSkill.CreatePipeline(
                templatePath,
                roiX,
                roiY,
                roiWidth,
                roiHeight,
                scoreMinimum,
                expectedCount);

            LlmPromptText = BuildLlmPromptText()
                + Environment.NewLine
                + Environment.NewLine
                + "[Matching target-presence skill inputs]"
                + Environment.NewLine
                + "Template path: " + templatePath
                + Environment.NewLine
                + "Search ROI: " + OpenVisionRecipeBlobCountIntentSkill.FormatRoi(roiX, roiY, roiWidth, roiHeight)
                + Environment.NewLine
                + "SCORE_MIN: " + scoreMinimum.ToString("0.###", CultureInfo.InvariantCulture)
                + Environment.NewLine
                + "Expected ResultCount: " + expectedCount.ToString(CultureInfo.InvariantCulture)
                + Environment.NewLine
                + "Generated contract: Matching filters candidates with SCORE_MIN and judges exact ResultCount. No Step runs until the user explicitly validates/imports/runs.";
            LlmXmlDraftText = SerializePipelineToXmlText(pipeline);
            ValidateLlmXmlDraftText(false);
            StatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.CreateMatchingIntentXmlDraft.CreatedMatchingTargetPresenceSkill");
        }

        private void CreateFeatureMatchingIntentXmlDraft()
        {
            string templatePath = (LlmReferenceImagePath ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(templatePath) || !File.Exists(templatePath))
            {
                StatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.CreateFeatureMatchingIntentXmlDraft.SelectAFeatureMatchingTemplate");
                return;
            }

            if (!OpenVisionRecipeFeatureMatchingIntentSkill.TryParseScore(FeatureMatchingIntentScoreMinText, out double scoreMinimum)
                || !OpenVisionRecipeFeatureMatchingIntentSkill.TryParsePositiveDouble(FeatureMatchingIntentRansacReprojThresholdText, out double ransacReprojectionThreshold)
                || !OpenVisionRecipeFeatureMatchingIntentSkill.TryParseAcceptanceScoreMinimum(FeatureMatchingIntentAcceptanceScoreMinText, out double acceptanceScoreMinimum))
            {
                StatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.CreateFeatureMatchingIntentXmlDraft.CheckFeatureMatchingInputsRatio");
                return;
            }

            SelectedLlmToolTemplate = OpenVisionGuidedSetupCatalog.FeatureMatchingTemplate;
            VisionPipeline pipeline = OpenVisionRecipeFeatureMatchingIntentSkill.CreatePipeline(
                templatePath,
                scoreMinimum,
                ransacReprojectionThreshold,
                acceptanceScoreMinimum);

            LlmPromptText = BuildLlmPromptText()
                + Environment.NewLine
                + Environment.NewLine
                + "[Feature matching skill inputs]"
                + Environment.NewLine
                + "Feature template path: " + templatePath
                + Environment.NewLine
                + "Inspection scope: full image (USE_ROI=false)"
                + Environment.NewLine
                + "Ratio minimum: " + scoreMinimum.ToString("0.###", CultureInfo.InvariantCulture)
                + Environment.NewLine
                + "RANSAC reprojection threshold px: " + ransacReprojectionThreshold.ToString("0.###", CultureInfo.InvariantCulture)
                + Environment.NewLine
                + "Accepted ScoreMax: " + acceptanceScoreMinimum.ToString("0.###", CultureInfo.InvariantCulture) + "..100"
                + Environment.NewLine
                + "Generated contract: FeatureMatching uses ScoreMax as the acceptance gate. ResultCount is review evidence only. No Step runs until the user explicitly validates/imports/runs.";
            LlmXmlDraftText = SerializePipelineToXmlText(pipeline);
            ValidateLlmXmlDraftText(false);
            StatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.CreateFeatureMatchingIntentXmlDraft.CreatedFeatureMatchingSkillXML");
        }

        private void CreateEdgeBasedIntentXmlDraft()
        {
            string templatePath = (LlmReferenceImagePath ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(templatePath) || !File.Exists(templatePath))
            {
                StatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.CreateEdgeBasedIntentXmlDraft.SelectAnEdgeBasedMatching");
                return;
            }

            if (!OpenVisionRecipeEdgeBasedMatchingIntentSkill.TryParseScore(EdgeBasedIntentScoreMinText, out double scoreMinimum)
                || !OpenVisionRecipeEdgeBasedMatchingIntentSkill.TryParsePositiveInt(EdgeBasedIntentSearchCountText, out int searchCount)
                || !OpenVisionRecipeEdgeBasedMatchingIntentSkill.TryParseByte(EdgeBasedIntentCannyLowText, out int cannyLow)
                || !OpenVisionRecipeEdgeBasedMatchingIntentSkill.TryParseByte(EdgeBasedIntentCannyHighText, out int cannyHigh)
                || !OpenVisionRecipeEdgeBasedMatchingIntentSkill.TryParseAcceptanceScoreMinimum(EdgeBasedIntentAcceptanceScoreMinText, out double acceptanceScoreMinimum))
            {
                StatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.CreateEdgeBasedIntentXmlDraft.CheckEdgeBasedMatchingInputs");
                return;
            }

            if (cannyLow > cannyHigh)
            {
                StatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.CreateEdgeBasedIntentXmlDraft.CannyLowCannotBeGreater");
                return;
            }

            SelectedLlmToolTemplate = OpenVisionGuidedSetupCatalog.EdgeBasedMatchingTemplate;
            VisionPipeline pipeline = OpenVisionRecipeEdgeBasedMatchingIntentSkill.CreatePipeline(
                templatePath,
                scoreMinimum,
                searchCount,
                cannyLow,
                cannyHigh,
                acceptanceScoreMinimum);

            LlmPromptText = BuildLlmPromptText()
                + Environment.NewLine
                + Environment.NewLine
                + "[Edge based matching skill inputs]"
                + Environment.NewLine
                + "Edge template path: " + templatePath
                + Environment.NewLine
                + "Inspection scope: full image (USE_ROI=false)"
                + Environment.NewLine
                + "Minimum score: " + scoreMinimum.ToString("0.###", CultureInfo.InvariantCulture)
                + Environment.NewLine
                + "Search count: " + searchCount.ToString(CultureInfo.InvariantCulture)
                + Environment.NewLine
                + "Canny low/high: " + cannyLow.ToString(CultureInfo.InvariantCulture) + "/" + cannyHigh.ToString(CultureInfo.InvariantCulture)
                + Environment.NewLine
                + "Accepted ScoreMax: " + acceptanceScoreMinimum.ToString("0.###", CultureInfo.InvariantCulture) + "..100"
                + Environment.NewLine
                + "Generated contract: EdgeBasedMatching uses ScoreMax as the acceptance gate. ResultCount is review evidence only. No Step runs until the user explicitly validates/imports/runs.";
            LlmXmlDraftText = SerializePipelineToXmlText(pipeline);
            ValidateLlmXmlDraftText(false);
            StatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.CreateEdgeBasedIntentXmlDraft.CreatedEdgeBasedMatchingSkill");
        }

        private void CreateReferenceDifferenceIntentXmlDraft()
        {
            if (!OpenVisionRecipeReferenceDifferenceIntentSkill.TryCollectReferencePaths(
                    LlmReferenceImagePath,
                    ReferenceDifferencePath2,
                    ReferenceDifferencePath3,
                    ReferenceDifferencePath4,
                    out IReadOnlyList<string> referencePaths)
                || !OpenVisionRecipeReferenceDifferenceIntentSkill.TryParseThreshold(
                    ReferenceDifferenceThresholdText,
                    out int differenceThreshold)
                || !OpenVisionRecipeReferenceDifferenceIntentSkill.TryParsePositiveArea(
                    ReferenceDifferenceMinimumAreaText,
                    out int minimumArea)
                || !OpenVisionRecipeReferenceDifferenceIntentSkill.TryParsePositiveArea(
                    ReferenceDifferenceMaximumAreaText,
                    out int maximumArea)
                || minimumArea > maximumArea)
            {
                StatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.CreateReferenceDifferenceIntentXmlDraft.CheckExistingGoodReferencesDifference");
                return;
            }

            SelectedLlmToolTemplate = OpenVisionGuidedSetupCatalog.ReferenceDifferenceTemplate;
            VisionPipeline pipeline = OpenVisionRecipeReferenceDifferenceIntentSkill.CreatePipeline(
                referencePaths,
                differenceThreshold,
                minimumArea,
                maximumArea);

            LlmPromptText = BuildLlmPromptText()
                + Environment.NewLine
                + Environment.NewLine
                + "[Golden-reference defect skill inputs]"
                + Environment.NewLine
                + "Approved Good references: " + string.Join(" | ", referencePaths)
                + Environment.NewLine
                + "Difference threshold: " + differenceThreshold.ToString(CultureInfo.InvariantCulture)
                + Environment.NewLine
                + "Defect area: " + minimumArea.ToString(CultureInfo.InvariantCulture)
                + ".." + maximumArea.ToString(CultureInfo.InvariantCulture)
                + Environment.NewLine
                + "Generated contract: ReferenceDifference registers against the approved references and accepts only ResultCount=0. References are never learned or replaced automatically. No Step runs until the user explicitly validates/imports/runs.";
            LlmXmlDraftText = SerializePipelineToXmlText(pipeline);
            ValidateLlmXmlDraftText(false);
            StatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.CreateReferenceDifferenceIntentXmlDraft.CreatedGoldenReferenceDefectXML");
        }

        private void CreateMeanIntentXmlDraft()
        {
            if (!OpenVisionRecipeMeanIntentSkill.TryParseOptionalRoi(MeanIntentRoiText, out bool useRoi, out int roiX, out int roiY, out int roiWidth, out int roiHeight, out string roiMessage)
                || !OpenVisionRecipeMeanIntentSkill.TryParseMeanType(MeanIntentTypeText, out MeanType meanType)
                || !OpenVisionRecipeMeanIntentSkill.TryParseByte(MeanIntentMinimumText, out int minimum)
                || !OpenVisionRecipeMeanIntentSkill.TryParseByte(MeanIntentMaximumText, out int maximum))
            {
                StatusText = (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.CreateMeanIntentXmlDraft.CheckMeanInputsROIIs") + " ")
                    + roiMessage;
                return;
            }

            if (minimum > maximum)
            {
                StatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.CreateMeanIntentXmlDraft.MeanMinGVCannotBe");
                return;
            }

            SelectedLlmToolTemplate = "Mean Intensity";
            VisionPipeline pipeline = OpenVisionRecipeMeanIntentSkill.CreatePipeline(
                useRoi,
                roiX,
                roiY,
                roiWidth,
                roiHeight,
                meanType,
                minimum,
                maximum);

            string scopeText = useRoi
                ? OpenVisionRecipeBlobCountIntentSkill.FormatRoi(roiX, roiY, roiWidth, roiHeight)
                : "full image";
            LlmPromptText = BuildLlmPromptText()
                + Environment.NewLine
                + Environment.NewLine
                + "[Mean brightness-drift skill inputs]"
                + Environment.NewLine
                + "Scope: " + scopeText
                + Environment.NewLine
                + "Mean type: " + meanType
                + Environment.NewLine
                + "Accepted MeanValueAvg GV: " + minimum.ToString(CultureInfo.InvariantCulture)
                + ".." + maximum.ToString(CultureInfo.InvariantCulture)
                + Environment.NewLine
                + "Generated contract: Mean judges MeanValueAvg inside the configured GV band. No Step runs until the user explicitly validates/imports/runs.";
            LlmXmlDraftText = SerializePipelineToXmlText(pipeline);
            ValidateLlmXmlDraftText(false);
            StatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.CreateMeanIntentXmlDraft.CreatedMeanBrightnessDriftSkill");
        }

        private void RefreshLlmDraftReview()
        {
            ValidateLlmXmlDraftText(false);
        }

        public void CreateLlmTemplateXmlDraftForTest()
        {
            CreateLlmTemplateXmlDraft();
        }

        public void RefreshRecentBatchRunOptionsForTest()
        {
            RefreshRecentBatchRunOptions();
        }

        public void SetPairRunSummaryForTest(IReadOnlyList<OpenVisionRecipePairSampleRunSummary> results)
        {
            LatestPairRunSummary = OpenVisionRecipePairRunSummary.FromResults(
                SelectedSampleOption,
                SelectedPipelineOption?.PipelineName ?? string.Empty,
                results ?? Array.Empty<OpenVisionRecipePairSampleRunSummary>(),
                string.Empty);
        }

        public void SetCatalogBenchmarkSummaryForTest(IReadOnlyList<VisionPipelineBatchSampleRunResult> results)
        {
            LatestCatalogBenchmarkSummary = OpenVisionRecipeCatalogBenchmarkSummary.FromResults(
                SelectedPipelineOption?.PipelineName ?? string.Empty,
                results ?? Array.Empty<VisionPipelineBatchSampleRunResult>(),
                string.Empty);
        }


        internal string BuildMainLlmPrompt(bool includeCurrentPipeline)
        {
            string prompt = BuildLlmPromptText(includeCurrentPipeline, includeReferenceImage: false);
            return includeCurrentPipeline && workbenchPipeline != null
                ? prompt + Environment.NewLine + "Current working pipeline XML (reference only; do not overwrite):" + Environment.NewLine
                    + System.Text.Encoding.UTF8.GetString(VisionPipelineExecutionPlan.SerializePipeline(workbenchPipeline.CopyWorkingPipeline()))
                : prompt;
        }

        internal bool TrySaveMainLlmDraft(string name, bool open, out string error)
        {
            if (!CanImportLlmXmlDraft() || !string.Equals(MainRecipeName, NormalizeRecipeName(selectedRecipeName), StringComparison.OrdinalIgnoreCase))
            {
                error = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.TrySaveMainLlmDraft.ValidateTheXMLAgain"); return false;
            }
            if (!RecipeWorkspaceService.TryNormalizeStoragePathSegment(name, string.Empty, "Pipeline name", out string normalized, out error)) { return false; }
            string targetPath = RecipeWorkspaceService.GetVisionPipelinePath(MainRecipeName, normalized);
            if (File.Exists(targetPath) || Directory.Exists(targetPath)
                || RecipeWorkspaceService.GetVisionPipelineNames(MainRecipeName).Contains(normalized, StringComparer.OrdinalIgnoreCase))
            {
                error = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.TrySaveMainLlmDraft.APipelineWithThisName"); return false;
            }
            bool saved = ImportLlmXmlDraft(normalized, open);
            error = saved ? string.Empty : OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.TrySaveMainLlmDraft.SavingWasNotCompletedCheck");
            return saved;
        }

        private string BuildLlmPromptText(bool includeCurrentPipelineName = true, bool includeReferenceImage = true)
        {
            string recipeName = NormalizeRecipeName(selectedRecipeName);
            string activePipelineName = VisionPipelineStorage.LoadActivePipelineName(
                recipeName,
                VisionPipelineAppendService.DefaultPipelineName);
            return OpenVisionRecipeLlmPromptBuilder.Build(new OpenVisionRecipeLlmPromptRequest
            {
                RecipeName = recipeName,
                ActivePipelineName = includeCurrentPipelineName ? activePipelineName : string.Empty,
                Template = SelectedLlmToolTemplate,
                InspectionGoal = LlmInspectionGoalText,
                DetectionPoints = LlmDetectionPointText,
                ReferenceImagePath = !includeReferenceImage ? string.Empty : OpenVisionRecipeLlmIntent.IsPinArrayGapTemplate(SelectedLlmToolTemplate)
                    ? ResolvePinGapRoiSuggestionImagePath()
                    : LlmReferenceImagePath,
                PinGapAverageMetricName = PinGapIntentAverageMetricName,
                PinGapRangeMetricName = PinGapIntentRangeMetricName,
                PinGapRoiText = PinGapIntentRoiText,
                PinGapIsPixelOnly = IsPinGapPixelOnly,
                PinGapDistanceMinText = PinGapIntentDistanceMinText,
                PinGapDistanceMaxText = PinGapIntentDistanceMaxText,
                PinGapRangeMaxText = PinGapIntentRangeMaxText,
                PinGapUnitText = PinGapIntentUnitText,
                PinGapScaleText = PinGapIntentScaleText,
                PinArrayGapRoiText = PinArrayGapRoiText,
                PinArrayGapPolarityText = PinArrayGapPolarityText,
                PinArrayGapMeasurementText = PinArrayGapMeasurementText,
                PinArrayGapRangeMaxText = PinArrayGapRangeMaxText,
                PinArrayGapDarkThresholdText = PinArrayGapDarkThresholdText,
                PinArrayGapMinDarkCoverageRatioText = PinArrayGapMinDarkCoverageRatioText,
                PinArrayGapMinPinWidthText = PinArrayGapMinPinWidthText,
                PinArrayGapMaxPinBreakWidthText = PinArrayGapMaxPinBreakWidthText,
                PinArrayGapMinGapWidthText = PinArrayGapMinGapWidthText,
                DarkBandGapRoiText = DarkBandGapIntentRoiText,
                HybridReferencePoseText = HybridReferencePoseText,
                HybridRelativeRoiText = HybridRelativeRoiText,
                HybridSearchRoiText = MatchingIntentSearchRoiText,
                HybridScoreMinimumText = MatchingIntentScoreMinText,
                HybridScoreMarginText = HybridScoreMarginText,
                HybridAngleMinimumText = HybridAngleMinimumText,
                HybridAngleMaximumText = HybridAngleMaximumText,
                HybridScaleRatioMinimumText = HybridScaleRatioMinimumText,
                HybridScaleRatioMaximumText = HybridScaleRatioMaximumText,
                HybridMinimumValidPixelRatioText = HybridMinimumValidPixelRatioText,
                BlobCountThresholdText = BlobCountIntentThresholdText,
                BlobCountMinCountText = BlobCountIntentMinCountText,
                BlobCountMaxCountText = BlobCountIntentMaxCountText,
                BlobCountMinAreaText = BlobCountIntentMinAreaText,
                BlobCountMaxAreaText = BlobCountIntentMaxAreaText
            });
        }

        private OpenVisionRecipeGuidedSetupReadinessInput CreateGuidedSetupReadinessInput()
        {
            return new OpenVisionRecipeGuidedSetupReadinessInput
            {
                Template = SelectedLlmToolTemplate,
                ReferenceImagePath = LlmReferenceImagePath,
                PinGapRoiText = PinGapIntentRoiText,
                DarkBandGapRoiText = DarkBandGapIntentRoiText,
                HybridReferencePoseText = HybridReferencePoseText,
                HybridRelativeRoiText = HybridRelativeRoiText,
                HybridSearchRoiText = MatchingIntentSearchRoiText,
                HybridScoreMinimumText = MatchingIntentScoreMinText,
                HybridScoreMarginText = HybridScoreMarginText,
                HybridAngleMinimumText = HybridAngleMinimumText,
                HybridAngleMaximumText = HybridAngleMaximumText,
                HybridScaleRatioMinimumText = HybridScaleRatioMinimumText,
                HybridScaleRatioMaximumText = HybridScaleRatioMaximumText,
                HybridMinimumValidPixelRatioText = HybridMinimumValidPixelRatioText,
                PinGapPixelOnly = IsPinGapPixelOnly,
                PinGapDistanceMinText = PinGapIntentDistanceMinText,
                PinGapDistanceMaxText = PinGapIntentDistanceMaxText,
                PinGapRangeMaxText = PinGapIntentRangeMaxText,
                PinGapScaleText = PinGapIntentScaleText,
                PinArrayGapRoiText = PinArrayGapRoiText,
                PinArrayGapSourceImagePath = ResolvePinGapRoiSuggestionImagePath(),
                PinArrayGapPolarityText = PinArrayGapPolarityText,
                PinArrayGapMeasurementText = PinArrayGapMeasurementText,
                PinArrayGapRangeMaxText = PinArrayGapRangeMaxText,
                PinArrayGapDarkThresholdText = PinArrayGapDarkThresholdText,
                PinArrayGapMinDarkCoverageRatioText = PinArrayGapMinDarkCoverageRatioText,
                PinArrayGapMinPinWidthText = PinArrayGapMinPinWidthText,
                PinArrayGapMaxPinBreakWidthText = PinArrayGapMaxPinBreakWidthText,
                PinArrayGapMinGapWidthText = PinArrayGapMinGapWidthText,
                BlobCountRoiText = BlobCountIntentRoiText,
                BlobCountThresholdText = BlobCountIntentThresholdText,
                BlobCountMinCountText = BlobCountIntentMinCountText,
                BlobCountMaxCountText = BlobCountIntentMaxCountText,
                BlobCountMinAreaText = BlobCountIntentMinAreaText,
                BlobCountMaxAreaText = BlobCountIntentMaxAreaText,
                ContourCountRoiText = ContourCountIntentRoiText,
                ContourCountThresholdText = ContourCountIntentThresholdText,
                ContourCountMinCountText = ContourCountIntentMinCountText,
                ContourCountMaxCountText = ContourCountIntentMaxCountText,
                ContourCountMinAreaText = ContourCountIntentMinAreaText,
                ContourCountMaxAreaText = ContourCountIntentMaxAreaText,
                MatchingSearchRoiText = MatchingIntentSearchRoiText,
                MatchingScoreMinText = MatchingIntentScoreMinText,
                MatchingExpectedCountText = MatchingIntentExpectedCountText,
                FeatureMatchingScoreMinText = FeatureMatchingIntentScoreMinText,
                FeatureMatchingRansacReprojThresholdText = FeatureMatchingIntentRansacReprojThresholdText,
                FeatureMatchingAcceptanceScoreMinText = FeatureMatchingIntentAcceptanceScoreMinText,
                EdgeBasedScoreMinText = EdgeBasedIntentScoreMinText,
                EdgeBasedSearchCountText = EdgeBasedIntentSearchCountText,
                EdgeBasedCannyLowText = EdgeBasedIntentCannyLowText,
                EdgeBasedCannyHighText = EdgeBasedIntentCannyHighText,
                EdgeBasedAcceptanceScoreMinText = EdgeBasedIntentAcceptanceScoreMinText,
                ReferenceDifferencePath2 = ReferenceDifferencePath2,
                ReferenceDifferencePath3 = ReferenceDifferencePath3,
                ReferenceDifferencePath4 = ReferenceDifferencePath4,
                ReferenceDifferenceThresholdText = ReferenceDifferenceThresholdText,
                ReferenceDifferenceMinimumAreaText = ReferenceDifferenceMinimumAreaText,
                ReferenceDifferenceMaximumAreaText = ReferenceDifferenceMaximumAreaText,
                MeanRoiText = MeanIntentRoiText,
                MeanTypeText = MeanIntentTypeText,
                MeanMinimumText = MeanIntentMinimumText,
                MeanMaximumText = MeanIntentMaximumText
            };
        }

        private VisionPipeline CreateLlmTemplatePipeline()
        {
            return OpenVisionRecipeLlmTemplateDraftBuilder.Create(
                SelectedLlmToolTemplate,
                LlmReferenceImagePath,
                OpenVisionRecipeLlmIntent.IsPinArrayGapTemplate(SelectedLlmToolTemplate)
                    ? PinArrayGapRoiText
                    : OpenVisionRecipeLlmIntent.IsDarkBandGapTemplate(SelectedLlmToolTemplate)
                        ? DarkBandGapIntentRoiText
                        : PinGapIntentRoiText,
                MatchingIntentSearchRoiText,
                HybridRelativeRoiText,
                HybridReferencePoseText,
                MatchingIntentScoreMinText,
                HybridScoreMarginText,
                HybridAngleMinimumText,
                HybridAngleMaximumText,
                HybridScaleRatioMinimumText,
                HybridScaleRatioMaximumText,
                HybridMinimumValidPixelRatioText,
                BlobCountIntentThresholdText,
                BlobCountIntentMinAreaText,
                BlobCountIntentMaxAreaText,
                OpenVisionRecipeLlmIntent.IsLocatorRelativeBlobTemplate(SelectedLlmToolTemplate)
                    ? ResolveLocatorRelativeBlobExpectedCountText()
                    : null);
        }

        private static string SerializePipelineToXmlText(VisionPipeline pipeline)
        {
            using (StringWriter writer = new StringWriter(CultureInfo.InvariantCulture))
            {
                XmlSerializer serializer = new XmlSerializer(typeof(VisionPipeline));
                serializer.Serialize(writer, pipeline);
                return writer.ToString();
            }
        }

        private string BuildPipelineVariantComparisonReport()
        {
            if (!CanUseSelectedRecipe() || SelectedPipelineOption == null)
            {
                return OpenVisionRecipePipelineComparisonPresenter.BuildVariantComparison(
                    activePipeline: null,
                    selectedPipeline: null,
                    hasSelectedPipeline: false,
                    selectedIsActive: false);
            }

            string recipeName = NormalizeRecipeName(selectedRecipeName);
            string activePipelineName = VisionPipelineStorage.LoadActivePipelineName(
                recipeName,
                VisionPipelineAppendService.DefaultPipelineName);
            VisionPipeline activePipeline = VisionPipelineStorage.Load(recipeName, activePipelineName);
            VisionPipeline selectedPipeline = VisionPipelineStorage.Load(recipeName, SelectedPipelineOption.PipelineName);
            return OpenVisionRecipePipelineComparisonPresenter.BuildVariantComparison(
                activePipeline,
                selectedPipeline,
                hasSelectedPipeline: true,
                selectedIsActive: string.Equals(
                    activePipelineName,
                    SelectedPipelineOption.PipelineName,
                    StringComparison.OrdinalIgnoreCase));
        }



        private bool CanUseSelectedRecipe()
        {
            string selected = NormalizeRecipeName(selectedRecipeName);
            return workbenchPipeline?.IsRunning != true && !string.IsNullOrWhiteSpace(selected)
                && RecipeOptions.Any(name => string.Equals(name, selected, StringComparison.OrdinalIgnoreCase));
        }

        private bool CanUseBrowsedRecipe()
        {
            return !IsSwitchingRecipe
                && !isRecipeManagerDetailContextActive
                && RecipeOptions.Contains(RecipeManagerSelectedRecipeName, StringComparer.OrdinalIgnoreCase);
        }

        private bool CanExportBrowsedInspection()
        {
            return CanUseBrowsedRecipe()
                && RecipeManagerSelectedPipelineOptions.Contains(
                    RecipeManagerSelectedPipelineName, StringComparer.OrdinalIgnoreCase);
        }

        private bool CanUseSelectedPipeline()
        {
            return CanUseSelectedRecipe()
                && SelectedPipelineOption != null
                && PipelineOptions.Any(option => string.Equals(
                    option.PipelineName,
                    SelectedPipelineOption.PipelineName,
                    StringComparison.OrdinalIgnoreCase));
        }

        private bool CanRenameSelectedPipeline()
        {
            string newName = NormalizePipelineName(PipelineEditName);
            return CanUseSelectedPipeline()
                && RecipeWorkspaceService.IsValidRecipeName(newName)
                && !string.Equals(SelectedPipelineOption.PipelineName, newName, StringComparison.OrdinalIgnoreCase)
                && !PipelineOptions.Any(option => string.Equals(option.PipelineName, newName, StringComparison.OrdinalIgnoreCase));
        }

        private bool CanDeleteSelectedPipeline()
        {
            return CanUseSelectedPipeline()
                && PipelineOptions.Count > 1;
        }

        private bool CanDuplicatePipelineFromSample()
        {
            return CanUseSelectedRecipe()
                && SelectedSampleOption != null
                && !string.IsNullOrWhiteSpace(SelectedSampleOption.PipelinePath)
                && File.Exists(SelectedSampleOption.PipelinePath);
        }


        private bool CanUseSelectedSampleReference()
        {
            return SelectedSampleOption?.Sample != null
                && !string.IsNullOrWhiteSpace(SelectedSampleOption.Sample.ImageFullPath)
                && File.Exists(SelectedSampleOption.Sample.ImageFullPath);
        }

        private bool CanSuggestPinGapIntentRoiSamples()
        {
            return !string.IsNullOrWhiteSpace(ResolvePinGapRoiSuggestionImagePath());
        }

        private string ResolvePinGapRoiSuggestionImagePath()
        {
            string selectedSamplePath = SelectedSampleOption?.Sample?.ImageFullPath ?? string.Empty;
            if (!string.IsNullOrWhiteSpace(selectedSamplePath) && File.Exists(selectedSamplePath))
            {
                return selectedSamplePath;
            }

            string referenceImagePath = LlmReferenceImagePath;
            if (!string.IsNullOrWhiteSpace(referenceImagePath) && File.Exists(referenceImagePath))
            {
                return referenceImagePath;
            }

            return string.Empty;
        }

        private bool CanRunSelectedSampleCheck()
        {
            if (executionSession.IsValidationSuiteRunning
                || executionSession.IsCatalogBenchmarkRunning
                || executionSession.IsSampleCheckRunning
                || !CanUseSelectedPipeline()
                || HasSelectedRecipePersistenceFailure
                || SelectedSampleOption?.Sample == null)
            {
                return false;
            }

            string pipelinePath = RecipeWorkspaceService.ResolveVisionPipelinePath(
                NormalizeRecipeName(selectedRecipeName),
                SelectedPipelineOption.PipelineName);
            return !string.IsNullOrWhiteSpace(SelectedSampleOption.Sample.ImageFullPath)
                && File.Exists(SelectedSampleOption.Sample.ImageFullPath)
                && !string.IsNullOrWhiteSpace(pipelinePath)
                && File.Exists(pipelinePath);
        }

        private bool CanRunSelectedSamplePairCheck()
        {
            if (executionSession.IsValidationSuiteRunning
                || executionSession.IsCatalogBenchmarkRunning
                || executionSession.IsPairCheckRunning
                || executionSession.IsSampleCheckRunning
                || !CanUseSelectedPipeline()
                || HasSelectedRecipePersistenceFailure
                || SelectedSampleOption?.Sample == null)
            {
                return false;
            }

            if (string.IsNullOrWhiteSpace(SelectedSampleOption.Sample.PairGroup))
            {
                return false;
            }

            string pipelinePath = RecipeWorkspaceService.ResolveVisionPipelinePath(
                NormalizeRecipeName(selectedRecipeName),
                SelectedPipelineOption.PipelineName);
            if (string.IsNullOrWhiteSpace(pipelinePath) || !File.Exists(pipelinePath))
            {
                return false;
            }

            return HasCommandPairSamples(SelectedSampleOption.Sample);
        }

        private bool CanRunCatalogBenchmark()
        {
            if (executionSession.IsValidationSuiteRunning
                || executionSession.IsCatalogBenchmarkRunning
                || executionSession.IsPairCheckRunning
                || executionSession.IsSampleCheckRunning
                || !CanUseSelectedPipeline()
                || HasSelectedRecipePersistenceFailure)
            {
                return false;
            }

            string pipelinePath = RecipeWorkspaceService.ResolveVisionPipelinePath(
                NormalizeRecipeName(selectedRecipeName),
                SelectedPipelineOption.PipelineName);
            if (string.IsNullOrWhiteSpace(pipelinePath) || !File.Exists(pipelinePath))
            {
                return false;
            }

            return executionSession.HasCatalogBenchmarkSamples;
        }

        private bool CanRunValidationSuite()
        {
            if (executionSession.IsValidationSuiteRunning)
            {
                return false;
            }

            string scope = SelectedValidationSuiteScopeOption?.Key ?? OpenVisionRecipeValidationSuiteScopeOption.SelectedSampleKey;
            if (string.Equals(scope, OpenVisionRecipeValidationSuiteScopeOption.LocalValidationSetKey, StringComparison.OrdinalIgnoreCase))
            {
                return CanRunLocalValidationSet();
            }

            if (string.Equals(scope, OpenVisionRecipeValidationSuiteScopeOption.GoodBadPairKey, StringComparison.OrdinalIgnoreCase))
            {
                return CanRunSelectedSamplePairCheck();
            }

            if (string.Equals(scope, OpenVisionRecipeValidationSuiteScopeOption.CatalogKey, StringComparison.OrdinalIgnoreCase))
            {
                return CanRunCatalogBenchmark();
            }

            return CanRunSelectedSampleCheck();
        }

        private bool CanRunLocalValidationSet()
        {
            return CanRunLocalValidationSet(SelectedValidationSetOption);
        }

        private void NotifySelectedPipelinePersistenceStatusChanged()
        {
            OnPropertyChanged(
                nameof(HasSelectedPipelinePersistenceStatus));
            OnPropertyChanged(
                nameof(HasSelectedPipelinePersistenceFailure));
            OnPropertyChanged(
                nameof(SelectedPipelinePersistenceStatusText));
            OnPropertyChanged(
                nameof(SelectedPipelinePersistenceHelpText));
            OnPropertyChanged(
                nameof(HasSelectedRecipePersistenceStatus));
            OnPropertyChanged(
                nameof(HasSelectedRecipePersistenceFailure));
            OnPropertyChanged(
                nameof(SelectedRecipePersistenceStatusText));
            OnPropertyChanged(
                nameof(SelectedRecipePersistenceHelpText));
        }

        private bool CanRunLocalValidationSet(
            OpenVisionRecipeValidationSetOption option)
        {
            if (!validationSetDocumentOwner.StorageReady
                || executionSession.IsValidationSuiteRunning
                || executionSession.IsCatalogBenchmarkRunning
                || executionSession.IsPairCheckRunning
                || executionSession.IsSampleCheckRunning
                || !CanUseSelectedPipeline()
                || HasSelectedRecipePersistenceFailure
                || option?.Set?.Images == null
                || option.Set.Images.Count == 0
                || !AreCommandValidationImagesPresent(option.Set.Images))
            {
                return false;
            }

            if (option.Set.IsIdentityLocked
                && !string.Equals(
                    option.Set.PipelineName,
                    SelectedPipelineOption.PipelineName,
                    StringComparison.Ordinal))
            {
                return false;
            }

            string pipelinePath = RecipeWorkspaceService.ResolveVisionPipelinePath(
                NormalizeRecipeName(selectedRecipeName),
                SelectedPipelineOption.PipelineName);
            return File.Exists(pipelinePath);
        }

        // 명령 활성 판단(CanExecute)이 디스크에서 읽는 값을 보관합니다. CommandManager.RequerySuggested는
        // 클릭·키 입력·포커스 이동마다 모든 명령의 CanExecute를 다시 부르고, 최근 레시피 메뉴는 메뉴가 닫혀 있어도
        // 항목마다 판단하므로 레시피 폴더 열거, 샘플 카탈로그 CSV 읽기, 검증 이미지별 File.Exists가 매번 반복됐습니다.
        // - 쌍 샘플 판단은 선택한 샘플 객체가, 이미지 존재 판단은 이미지 목록 객체나 개수가 바뀌면 다시 계산합니다.
        // - 샘플·검증 세트 선택 변경, RefreshOptions(레시피 생성·복제·이름 변경·삭제·전환 뒤 호출),
        //   RefreshValidationSetOptions(레시피 전환, 검증 세트 생성·삭제, 이미지 추가·제거·경로 복구, 세트 저장 실패 뒤 호출)가
        //   전체를 비웁니다. 텍스트 입력마다 불리는 RefreshCommandState에서는 비우지 않습니다.
        // - 실행 명령은 시작할 때 전체를 비우고 다시 판단하므로, 실행 직전에는 항상 최신 파일 상태를 확인합니다.
        // 앱 밖에서 파일이 바뀌면 버튼 상태는 위 시점이나 실행 시도 때 반영됩니다. Pipeline XML 존재 확인은
        // 다른 owner(작업본 저장)가 파일을 만들 수 있어 보관하지 않고 매번 확인합니다.
        private string[] commandRecipeNames;
        private VisionPipelineSampleCatalogItem commandPairSample;
        private bool commandPairSampleRunnable;
        private List<OpenVisionRecipeValidationSetImage> commandValidationImages;
        private int commandValidationImageCount;
        private bool commandValidationImagesPresent;

        private void InvalidateCommandFileStateCache()
        {
            commandRecipeNames = null;
            commandPairSample = null;
            commandValidationImages = null;
        }

        private string[] GetCommandRecipeNames()
        {
            return commandRecipeNames ??= RecipeWorkspaceService.GetRecipeNames();
        }

        private bool HasCommandPairSamples(VisionPipelineSampleCatalogItem sample)
        {
            if (!ReferenceEquals(commandPairSample, sample))
            {
                commandPairSampleRunnable = VisionPipelineSampleCheckService.GetPairSamples(sample).Count >= 2;
                commandPairSample = sample;
            }

            return commandPairSampleRunnable;
        }

        private bool AreCommandValidationImagesPresent(List<OpenVisionRecipeValidationSetImage> images)
        {
            if (!ReferenceEquals(commandValidationImages, images)
                || commandValidationImageCount != images.Count)
            {
                commandValidationImagesPresent = !images.Any(image => image == null || !image.Exists);
                commandValidationImages = images;
                commandValidationImageCount = images.Count;
            }

            return commandValidationImagesPresent;
        }

        private void ApplyRecipeFilter()
        {
            string filter = (RecipeFilterText ?? string.Empty).Trim();
            IEnumerable<string> source = RecipeOptions;
            if (!string.IsNullOrWhiteSpace(filter))
            {
                source = source.Where(name => name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0
                    || (ReadRecipeManagerData(name)?.Description ?? string.Empty).IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0);
            }

            FilteredRecipeOptions = RecipeManagerSortIndex == 1
                ? source.OrderBy(name => name, StringComparer.CurrentCultureIgnoreCase).ToList()
                : source.OrderByDescending(RecipeWorkspaceService.GetRecipeLastWriteTime).ThenBy(name => name, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        private void ApplyPipelineFilter()
        {
            FilteredPipelineOptions = recipePipelineOptionProjectionOwner.Filter(
                PipelineOptions,
                PipelineFilterText);
        }

        private void RefreshSampleOptions()
        {
            string previousSampleName = SelectedSampleOption?.SampleName ?? string.Empty;
            IReadOnlyList<OpenVisionRecipeSampleOption> options = VisionPipelineSampleCatalogItem.LoadRunnable()
                .Where(sample => sample != null
                    && sample.CanOpen
                    && sample.CatalogSourceKind != VisionPipelineSampleCatalogSourceKind.LocalLegacy)
                .OrderBy(sample => sample.CatalogSourceKind == VisionPipelineSampleCatalogSourceKind.Product ? 0 : 1)
                .ThenBy(sample => sample.SampleName, StringComparer.OrdinalIgnoreCase)
                .Select(sample => new OpenVisionRecipeSampleOption(sample))
                .ToList();

            executionSession.HasCatalogBenchmarkSamples = options.Any(option =>
                option?.Sample?.CatalogSourceKind == VisionPipelineSampleCatalogSourceKind.Product);
            SampleOptions = options;
            SelectedSampleOption = options.FirstOrDefault(option =>
                    string.Equals(option.SampleName, previousSampleName, StringComparison.OrdinalIgnoreCase))
                ?? options.FirstOrDefault();
        }

        private void RefreshPipelineOptions(string preferredPipelineName = null, bool refreshCommandState = true, bool preserveSelectedOption = false)
        {
            string recipeName = NormalizeRecipeName(selectedRecipeName);
            string activePipelineName = VisionPipelineStorage.LoadActivePipelineName(
                recipeName,
                VisionPipelineAppendService.DefaultPipelineName);
            string[] pipelineNames = RecipeWorkspaceService.GetVisionPipelineNames(recipeName);
            if (pipelineNames.Length == 0)
            {
                VisionPipelineStorage.Load(recipeName, activePipelineName);
                pipelineNames = RecipeWorkspaceService.GetVisionPipelineNames(recipeName);
                if (pipelineNames.Length == 0
                    && VisionPipelineStorage.TryGetPersistenceState(
                        recipeName,
                        activePipelineName,
                        out _))
                {
                    pipelineNames = new[] { activePipelineName };
                }
            }

            OpenVisionRecipePipelineOptionProjection projection =
                recipePipelineOptionProjectionOwner.Project(
                    new OpenVisionRecipePipelineOptionProjectionRequest
                    {
                        RecipeName = recipeName,
                        PipelineNames = pipelineNames,
                        ActivePipelineName = activePipelineName,
                        PreferredPipelineName = preferredPipelineName,
                        NormalizedPreferredPipelineName = NormalizePipelineName(preferredPipelineName),
                        PreviousSelectedPipelineName = selectedPipelineOption?.PipelineName
                    });
            if (preserveSelectedOption)
            {
                PipelineOptions = projection.Options.Select(option => string.Equals(option.PipelineName, selectedPipelineOption?.PipelineName, StringComparison.OrdinalIgnoreCase) ? selectedPipelineOption : option).ToList();
                RefreshCommandState(); return;
            }
            PipelineOptions = projection.Options;
            OpenVisionRecipePipelineOption selectedOption = projection.SelectedOption;

            if (!EqualityComparer<OpenVisionRecipePipelineOption>.Default.Equals(selectedPipelineOption, selectedOption))
            {
                selectedPipelineOption = selectedOption;
                OnPropertyChanged(nameof(SelectedPipelineOption));
                NotifySelectedPipelinePersistenceStatusChanged();
            }

            PipelineEditName = selectedOption?.PipelineName ?? string.Empty;
            LatestCatalogBenchmarkSummary = OpenVisionRecipeCatalogBenchmarkSummary.Empty;
            RefreshRecentBatchRunOptions();
            UpdateSelectedRecipeSummary();
            RefreshPinArrayGapValidationIdentityState();
            if (refreshCommandState)
            {
                RefreshCommandState();
            }
        }

        private bool CanSelectPairSampleResult(OpenVisionRecipePairSampleRunSummary result)
        {
            return result != null
                && LatestPairRunSummary?.SampleResults?.Contains(result) == true;
        }

        private void SelectPairSampleResult(OpenVisionRecipePairSampleRunSummary result)
        {
            if (result == null)
            {
                return;
            }

            SelectedPairSampleResult = result;
            OpenVisionRecipePipelineStepPreview step = FindPipelinePreviewStep(result.FailedStepText);
            if (step != null)
            {
                SelectedPipelinePreviewStep = step;
                StatusText = (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.SelectPairSampleResult.SelectedRoleFailedStep") + " ") + step.DisplayText;
            }
            else
            {
                StatusText = result.Success
                    ? (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.SelectPairSampleResult.RoleCheckOK") + " ") + result.Role
                    : (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.SelectPairSampleResult.CouldNotFindFailedStep") + " ") + result.Role;
            }
        }

        private OpenVisionRecipePipelineStepPreview FindPipelinePreviewStep(string failedStep)
        {
            return stepPreviewNavigationOwner.Find(
                SelectedRecipeSummary?.PipelinePreviewSteps,
                failedStep);
        }

        private void UpdateSelectedRecipeSummary()
        {
            string recipeName = NormalizeRecipeName(selectedRecipeName);
            string[] pipelineNames = RecipeWorkspaceService.GetVisionPipelineNames(recipeName);
            string activePipelineName = VisionPipelineStorage.LoadActivePipelineName(
                recipeName,
                VisionPipelineAppendService.DefaultPipelineName);
            string previewPipelineName = selectedPipelineOption?.PipelineName ?? activePipelineName;
            string pipelinePath = RecipeWorkspaceService.GetVisionPipelinePath(recipeName, previewPipelineName);
            int pipelineCount =
                PipelineOptions?.Count
                ?? pipelineNames.Length;
            DateTime? lastWriteTime = RecipeWorkspaceService.GetRecipeLastWriteTime(recipeName);
            bool storedXmlLoaded = VisionPipelineStorage.TryLoadFromFile(
                pipelinePath,
                out VisionPipeline activePipeline,
                out string xmlMessage);
            bool xmlOk =
                storedXmlLoaded
                && !HasSelectedRecipePersistenceFailure;
            if (storedXmlLoaded
                && HasSelectedRecipePersistenceFailure)
            {
                xmlMessage =
                    SelectedRecipePersistenceStatusText;
            }
            SelectedRecipeSummary = recipeManagerSummaryProjectionOwner.Project(
                new OpenVisionRecipeManagerSummaryProjectionRequest
                {
                    RecipeName = recipeName,
                    ActivePipelineName = activePipelineName,
                    PreviewPipelineName = previewPipelineName,
                    PipelineCount = pipelineCount,
                    LastWriteTime = lastWriteTime,
                    XmlValid = xmlOk,
                    XmlMessage = xmlMessage,
                    PipelinePath = pipelinePath,
                    Pipeline = activePipeline,
                    LayerCardProvider = layerCardProvider
                });
            OnPropertyChanged(nameof(PipelineVariantComparisonReport));
        }

        private bool TryEnterRecipeManagerDetailContext(string recipeName, string pipelineName)
        {
            if (string.IsNullOrWhiteSpace(recipeName)
                || !RecipeOptions.Contains(recipeName, StringComparer.OrdinalIgnoreCase))
            {
                StatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.TryEnterRecipeManagerDetailContext.TheSelectedRecipeCouldNot");
                return false;
            }

            if (!TryLeaveSelectedStepEdit(
                OpenVisionRecipePendingEditTransitionKind.Recipe,
                recipeName))
            {
                return false;
            }

            isRecipeManagerDetailContextActive = true;
            OnPropertyChanged(nameof(IsRecipeManagerDetailContextActive));
            SetSelectedRecipeName(recipeName, refreshCommandState: false);
            if (!string.IsNullOrWhiteSpace(pipelineName))
            {
                RefreshPipelineOptions(pipelineName, refreshCommandState: false);
            }
            RefreshValidationSetOptions(refreshCommandState: false);
            RefreshCommandState();
            return true;
        }

        private void RestoreRecipeManagerContextAfterDetail()
        {
            ClearSelectedStepEdit();
            isRecipeManagerDetailContextActive = false;
            OnPropertyChanged(nameof(IsRecipeManagerDetailContextActive));
            SetSelectedRecipeName(
                NormalizeRecipeName(currentRecipeProvider()),
                refreshCommandState: false);
            RefreshRecipeManagerSelectedSummary();
            RefreshCommandState();
        }

        private static DataState ReadRecipeManagerData(string recipeName)
        {
            if (string.IsNullOrWhiteSpace(recipeName)) { return null; }
            // 목록 조회는 LoadConfig의 손상 파일 복원과 저장을 실행하면 안 된다.
            string path = RecipeWorkspaceService.GetContainedStoragePath(RecipeWorkspaceService.GetRecipeDirectoryPath(recipeName), "VISION.xml", "Recipe data");
            return SerializeHelper.TryLoadFromXmlFile(path, out DataState data)
                && data != null && (data.SavedRevision == 0 || !string.IsNullOrEmpty(data.SavedContentHash)) ? data : null;
        }

        private void RefreshRecipeManagerLibraryDetails()
        {
            Dictionary<string, string> details = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string name in RecipeOptions)
            {
                DataState data = ReadRecipeManagerData(name);
                string revision = data == null ? "-" : data.SavedRevision.ToString(CultureInfo.CurrentCulture);
                string modified = RecipeWorkspaceService.GetRecipeLastWriteTime(name)?.ToString("yyyy-MM-dd HH:mm") ?? "-";
                string sets = OpenVisionRecipeValidationSetStorage.TryLoad(name, out OpenVisionRecipeValidationSetDocument document, out _)
                    ? document.Sets.Count.ToString(CultureInfo.CurrentCulture) : "-";
                details[name] = string.Format(CultureInfo.CurrentCulture, OpenVisionLanguageService.T("Workbench.Manager.LibraryDetailFormat"),
                    revision, modified, RecipeWorkspaceService.GetVisionPipelineNames(name).Length, sets);
            }
            recipeManagerLibraryDetails = details;
            OnPropertyChanged(nameof(RecipeManagerLibraryDetails));
        }

        private void RefreshRecipeManagerStoredContents(string recipeName)
        {
            bool valid = OpenVisionRecipeValidationSetStorage.TryLoad(recipeName, out OpenVisionRecipeValidationSetDocument sets, out string error);
            recipeManagerValidationSets = valid ? sets.Sets.Select(set => new OpenVisionRecipeValidationSetOption(set)).ToList() : Array.Empty<OpenVisionRecipeValidationSetOption>();
            recipeManagerValidationReadStatus = valid
                ? (recipeManagerValidationSets.Count == 0 ? OpenVisionLanguageService.T("Workbench.Manager.NoSets") : string.Empty)
                : error;
            recipeManagerRecentRuns = runHistoryOrchestrationOwner.BuildRecipeRunOptions(recipeName, RecipeManagerSelectedPipelineOptions);
            OnPropertyChanged(nameof(RecipeManagerValidationSets));
            OnPropertyChanged(nameof(RecipeManagerValidationReadStatus));
            OnPropertyChanged(nameof(RecipeManagerRecentRuns));
            OnPropertyChanged(nameof(RecipeManagerRecentSummary));
            OnPropertyChanged(nameof(RecipeManagerTotalSteps));
            OnPropertyChanged(nameof(RecipeManagerDescription));
            OnPropertyChanged(nameof(RecipeManagerSavedVersion));
        }

        private void RefreshRecipeManagerSelectedSummary(bool refreshPipelineOptions = true)
        {
            string recipeName = NormalizeRecipeName(RecipeManagerSelectedRecipeName);
            if (string.IsNullOrWhiteSpace(recipeName)
                || string.IsNullOrWhiteSpace(RecipeManagerSelectedPipelineName))
            {
                RecipeManagerPipelineOptions = Array.Empty<OpenVisionRecipePipelineOption>();
                RecipeManagerSelectedSummary = OpenVisionRecipeManagerSummary.Empty;
                return;
            }

            IReadOnlyList<string> pipelineNames = RecipeWorkspaceService.GetVisionPipelineNames(recipeName);
            string activePipelineName = VisionPipelineStorage.LoadActivePipelineName(
                recipeName,
                VisionPipelineAppendService.DefaultPipelineName);
            string pipelinePath = RecipeWorkspaceService.GetVisionPipelinePath(
                recipeName,
                RecipeManagerSelectedPipelineName);
            bool xmlValid = VisionPipelineStorage.TryLoadFromFile(
                pipelinePath,
                out VisionPipeline pipeline,
                out string xmlMessage);
            if (refreshPipelineOptions)
            {
                RecipeManagerPipelineOptions = recipePipelineOptionProjectionOwner.Project(
                    new OpenVisionRecipePipelineOptionProjectionRequest
                    {
                        RecipeName = recipeName,
                        PipelineNames = pipelineNames,
                        ActivePipelineName = activePipelineName,
                        PreferredPipelineName = RecipeManagerSelectedPipelineName,
                        NormalizedPreferredPipelineName = RecipeManagerSelectedPipelineName,
                        PreviousSelectedPipelineName = RecipeManagerSelectedPipelineName
                    }).Options;
            }
            RefreshRecipeManagerStoredContents(recipeName);
            RecipeManagerSelectedSummary = recipeManagerSummaryProjectionOwner.Project(
                new OpenVisionRecipeManagerSummaryProjectionRequest
                {
                    RecipeName = recipeName,
                    ActivePipelineName = activePipelineName,
                    PreviewPipelineName = RecipeManagerSelectedPipelineName,
                    PipelineCount = pipelineNames.Count,
                    LastWriteTime = RecipeWorkspaceService.GetRecipeLastWriteTime(recipeName),
                    XmlValid = xmlValid,
                    XmlMessage = xmlMessage,
                    PipelinePath = pipelinePath,
                    Pipeline = xmlValid ? pipeline : null,
                    LayerCardProvider = null
                });
        }

        private void NavigateSelectedStepInputLayer()
        {
            NavigateStepLayer(SelectedPipelinePreviewStep?.InputLayerCard);
        }

        private bool CanNavigateSelectedStepInputLayer()
        {
            return CanNavigateStepLayer(SelectedPipelinePreviewStep?.InputLayerCard);
        }

        private void NavigateSelectedStepOutputLayer()
        {
            NavigateStepLayer(SelectedPipelinePreviewStep?.OutputLayerCard);
        }

        private bool CanNavigateSelectedStepOutputLayer()
        {
            return CanNavigateStepLayer(SelectedPipelinePreviewStep?.OutputLayerCard);
        }

        private void FocusSelectedRunFailureStep()
        {
            OpenVisionRecipePipelineStepPreview step = ResolveSelectedRunFailureStep();
            if (step == null)
            {
                StatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.FocusSelectedRunFailureStep.NoLinkedFailedStep");
                return;
            }

            SelectedPipelinePreviewStep = step;
            StatusText = (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.FocusSelectedRunFailureStep.FailedStepSelected") + " ") + step.DisplayText;
        }

        private bool CanFocusSelectedRunFailureStep()
        {
            return ResolveSelectedRunFailureStep() != null;
        }

        private void LoadSelectedRunSampleImageToInputLayer()
        {
            OpenVisionRecipePipelineStepPreview step = ResolveSelectedRunFailureStep();
            string sampleImagePath = ResolveSelectedRunSampleImagePath();
            if (step == null)
            {
                StatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.FocusSelectedRunFailureStep.NoLinkedFailedStep");
                return;
            }

            if (string.IsNullOrWhiteSpace(sampleImagePath) || !File.Exists(sampleImagePath))
            {
                StatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.LoadSelectedRunSampleImageToInputLayer.CouldNotFindTheSample");
                return;
            }

            if (loadImageIntoLayer(step.InputLayer, sampleImagePath))
            {
                SelectedPipelinePreviewStep = step;
                StatusText = (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.LoadSelectedRunSampleImageToInputLayer.SampleImageLoadedToInput") + " ") + step.InputLayer;
            }
            else
            {
                StatusText = (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.LoadSelectedRunSampleImageToInputLayer.CouldNotLoadSampleImage") + " ") + step.InputLayer;
            }

            CommandManager.InvalidateRequerySuggested();
        }

        private bool CanLoadSelectedRunSampleImageToInputLayer()
        {
            OpenVisionRecipePipelineStepPreview step = ResolveSelectedRunFailureStep();
            return step != null
                && !string.IsNullOrWhiteSpace(step.InputLayer)
                && File.Exists(ResolveSelectedRunSampleImagePath());
        }

        private void PrepareSelectedRunFailureCorrection()
        {
            OpenVisionRecipePipelineStepPreview step = ResolveSelectedRunFailureStep();
            string sampleImagePath = ResolveSelectedRunSampleImagePath();
            if (step == null)
            {
                StatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.FocusSelectedRunFailureStep.NoLinkedFailedStep");
                return;
            }

            if (string.IsNullOrWhiteSpace(sampleImagePath) || !File.Exists(sampleImagePath))
            {
                StatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.PrepareSelectedRunFailureCorrection.CouldNotFindTheRetained");
                return;
            }

            if (IsSamePipelinePreviewStep(SelectedPipelinePreviewStep, step)
                && selectedStepEditSession.IsDirty
                && !TryLeaveSelectedStepEdit(
                    OpenVisionRecipePendingEditTransitionKind.Step,
                    step.DisplayText))
            {
                StatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.PrepareSelectedRunFailureCorrection.CorrectionPreparationStoppedBecauseThe");
                return;
            }

            SelectedPipelinePreviewStep = step;
            if (!IsSamePipelinePreviewStep(SelectedPipelinePreviewStep, step))
            {
                StatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.PrepareSelectedRunFailureCorrection.CorrectionPreparationStoppedBecauseThe");
                return;
            }

            if (!LoadSelectedStepParametersForEdit(updateStatus: true))
            {
                return;
            }

            if (!loadImageIntoLayer(step.InputLayer, sampleImagePath))
            {
                StatusText = (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.PrepareSelectedRunFailureCorrection.LoadedTheFailedStepParameters") + " ")
                    + step.InputLayer;
                CommandManager.InvalidateRequerySuggested();
                return;
            }

            openPipelineXmlSteps();
            StatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.PrepareSelectedRunFailureCorrection.CorrectionPreparationCompleteTheSample");
            CommandManager.InvalidateRequerySuggested();
        }

        private bool CanPrepareSelectedRunFailureCorrection()
        {
            return CanLoadSelectedRunSampleImageToInputLayer();
        }

        private void RerunCorrectedOutput()
        {
            InvalidateCommandFileStateCache();
            if (IsSelectedStepEditDirty)
            {
                StatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.RerunCorrectedOutput.RerunBlockedApplyOrDiscard");
                return;
            }

            if (!IsSelectedRunLocalValidationSet())
            {
                RunSelectedSamplePairCheck();
                return;
            }

            if (!TryResolveSelectedRunValidationSet(
                    out OpenVisionRecipeValidationSetOption validationSet,
                    out string reason))
            {
                StatusText = reason;
                return;
            }

            OpenVisionRecipeValidationSuiteScopeOption localScope =
                ValidationSuiteScopeOptions.FirstOrDefault(option => string.Equals(
                    option?.Key,
                    OpenVisionRecipeValidationSuiteScopeOption.LocalValidationSetKey,
                    StringComparison.OrdinalIgnoreCase));
            if (localScope == null)
            {
                StatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.RerunCorrectedOutput.TheLocalValidationSetSuite");
                return;
            }

            SelectedValidationSuiteScopeOption = localScope;
            SelectedValidationSetOption = validationSet;
            if (!CanRunLocalValidationSet(validationSet))
            {
                StatusText = (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.RerunCorrectedOutput.TheSameValidationSetCannot") + " ")
                    + validationSet.Name;
                return;
            }

            StatusText = (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.RerunCorrectedOutput.StartedRerunningTheSameValidation") + " ")
                + validationSet.Name;
            RunValidationSuite();
        }

        private bool CanRerunCorrectedOutput()
        {
            if (IsSelectedStepEditDirty)
            {
                return false;
            }

            if (!IsSelectedRunLocalValidationSet())
            {
                return CanRunSelectedSamplePairCheck();
            }

            return TryResolveSelectedRunValidationSet(
                    out OpenVisionRecipeValidationSetOption validationSet,
                    out _)
                && CanRunLocalValidationSet(validationSet);
        }

        private bool IsSelectedRunLocalValidationSet()
        {
            string suiteKind =
                SelectedRecentBatchRunOption?.RunSummary?.SuiteKind
                ?? string.Empty;
            return string.Equals(
                    suiteKind,
                    "LocalValidationSet",
                    StringComparison.OrdinalIgnoreCase)
                || string.Equals(
                    suiteKind,
                    "LocalValidationSetPartial",
                    StringComparison.OrdinalIgnoreCase);
        }

        private bool TryResolveSelectedRunValidationSet(
            out OpenVisionRecipeValidationSetOption validationSet,
            out string reason)
        {
            validationSet = null;
            reason = string.Empty;
            VisionPipelineBatchRunSummary summary =
                SelectedRecentBatchRunOption?.RunSummary;
            if (summary == null || !IsSelectedRunLocalValidationSet())
            {
                reason = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.TryResolveSelectedRunValidationSet.TheSelectedRunIsNot");
                return false;
            }

            string recipeName = NormalizeRecipeName(selectedRecipeName);
            string pipelineName = SelectedPipelineOption?.PipelineName
                ?? string.Empty;
            if (!string.Equals(
                    summary.RecipeName,
                    recipeName,
                    StringComparison.Ordinal)
                || !string.Equals(
                    summary.PipelineName,
                    pipelineName,
                    StringComparison.Ordinal))
            {
                reason = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.TryResolveSelectedRunValidationSet.TheSelectedRunRecipePipeline");
                return false;
            }

            validationSet = ValidationSetOptions.FirstOrDefault(option =>
                string.Equals(
                    option?.Name,
                    summary.SuiteName,
                    StringComparison.Ordinal));
            if (validationSet == null)
            {
                reason = (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.TryResolveSelectedRunValidationSet.CouldNotFindTheSource") + " ")
                    + summary.SuiteName;
                return false;
            }

            return true;
        }

        private void OpenSelectedRecentBatchRunEvidence()
        {
            if (!OpenVisionRecipeRunEvidence.TryCreate(
                    SelectedRecentBatchSampleResultOption,
                    NormalizeRecipeName(selectedRecipeName),
                    SelectedRecentBatchRunOption?.RunSummary?.PipelineName
                        ?? SelectedPipelineOption?.PipelineName
                        ?? string.Empty,
                    out OpenVisionRecipeRunEvidence evidence,
                    out string reason))
            {
                StatusText = reason;
                return;
            }

            if (openSelectedBatchRunEvidence(evidence))
            {
                StatusText = (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.OpenSelectedRecentBatchRunEvidence.OpenedTheStoredRunResult") + " ")
                    + evidence.SampleName;
            }
            else
            {
                StatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.OpenSelectedRecentBatchRunEvidence.PipelineReviewHandoffWasCanceled");
            }
        }

        private bool CanOpenSelectedRecentBatchRunEvidence()
        {
            return OpenVisionRecipeRunEvidence.TryCreate(
                SelectedRecentBatchSampleResultOption,
                out _,
                out _);
        }

        private OpenVisionRecipePipelineStepPreview ResolveSelectedRunFailureStep()
        {
            string failedStep = SelectedRecentBatchRunComparisonRow?.FailedStep;
            if (string.IsNullOrWhiteSpace(failedStep))
            {
                failedStep = SelectedRecentBatchSampleResultOption?.FailedStep;
            }

            return FindPipelinePreviewStep(failedStep);
        }

        private string ResolveSelectedRunSampleImagePath()
        {
            string path = SelectedRecentBatchRunComparisonRow?.SampleImagePath;
            if (File.Exists(path))
            {
                return path;
            }

            path = SelectedRecentBatchSampleResultOption?.SampleImagePath;
            if (File.Exists(path))
            {
                return path;
            }

            path = SelectedRecentBatchSampleResultOption?.ReportPath;
            if (File.Exists(path))
            {
                return path;
            }

            string sampleName = SelectedRecentBatchSampleResultOption?.SampleName;
            if (string.IsNullOrWhiteSpace(sampleName))
            {
                sampleName = SelectedRecentBatchRunComparisonRow?.SampleName;
            }

            if (string.IsNullOrWhiteSpace(sampleName))
            {
                return string.Empty;
            }

            VisionPipelineSampleCatalogItem sample = sampleOptions?
                .Select(option => option?.Sample)
                .FirstOrDefault(item => item != null
                    && string.Equals(item.SampleName, sampleName, StringComparison.OrdinalIgnoreCase));
            if (sample == null)
            {
                sample = VisionPipelineSampleCatalogItem.LoadRunnable()
                    .FirstOrDefault(item => item != null
                        && string.Equals(item.SampleName, sampleName, StringComparison.OrdinalIgnoreCase));
            }

            return File.Exists(sample?.ImageFullPath) ? sample.ImageFullPath : string.Empty;
        }

        private void SelectPreviousPipelinePreviewStep()
        {
            SelectPipelinePreviewStepByOffset(-1);
        }

        private bool CanSelectPreviousPipelinePreviewStep()
        {
            return GetPipelinePreviewStepByOffset(-1) != null;
        }

        private void SelectNextPipelinePreviewStep()
        {
            SelectPipelinePreviewStepByOffset(1);
        }

        private bool CanSelectNextPipelinePreviewStep()
        {
            return GetPipelinePreviewStepByOffset(1) != null;
        }

        private void SelectPipelinePreviewStepByOffset(int offset)
        {
            OpenVisionRecipePipelineStepPreview target = GetPipelinePreviewStepByOffset(offset);
            if (target == null)
            {
                return;
            }

            SelectedPipelinePreviewStep = target;
            StatusText = (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.SelectPipelinePreviewStepByOffset.SelectedStep") + " ")
                + target.Index.ToString(CultureInfo.InvariantCulture)
                + "/"
                + (SelectedRecipeSummary?.PipelinePreviewSteps?.Count ?? 0).ToString(CultureInfo.InvariantCulture)
                + " "
                + target.Name;
        }

        private OpenVisionRecipePipelineStepPreview GetPipelinePreviewStepByOffset(int offset)
        {
            return stepPreviewNavigationOwner.GetByOffset(
                SelectedRecipeSummary?.PipelinePreviewSteps,
                SelectedPipelinePreviewStep,
                offset);
        }

        private void RefreshSelectedPipelineStepFlow()
        {
            OnPropertyChanged(nameof(PipelineStepFlowReviewText));
            OnPropertyChanged(nameof(BranchOutputComparisonText));
            OnPropertyChanged(nameof(BranchOutputComparisonRows));
            OnPropertyChanged(nameof(PreviousPipelineStepText));
            OnPropertyChanged(nameof(CurrentPipelineStepText));
            OnPropertyChanged(nameof(NextPipelineStepText));
            CommandManager.InvalidateRequerySuggested();
        }

        private void OpenSelectedStepTool()
        {
            if (!TryResolveSelectedStepMenu(out VISION_MENU menu))
            {
                StatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.OpenSelectedStepTool.NoToolIsAvailableFor");
                return;
            }

            if (!LoadSelectedStepParametersForEdit(updateStatus: true))
            {
                return;
            }

            SeedNativeToolSession(SelectedStepEditObject);
            selectStepTool?.Invoke(menu);
            StatusText = (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.OpenSelectedStepTool.LoadedStepParametersIntoTool") + " ") + SelectedPipelinePreviewStep.ToolType;
        }

        private bool CanOpenSelectedStepTool()
        {
            return selectStepTool != null && TryResolveSelectedStepMenu(out _);
        }

        private void LoadSelectedStepParameters()
        {
            LoadSelectedStepParametersForEdit(updateStatus: true);
        }

        private bool CanLoadSelectedStepParameters()
        {
            return SelectedPipelinePreviewStep != null;
        }

        private void ApplySelectedStepParameters()
        {
            TryApplySelectedStepParameters();
        }

        private void ResetSelectedStepDisplayDefaults()
        {
            if (!VisionPipelineOverlayMergePropertyAdapter.TryResetRenderingDefaults(
                SelectedStepEditObject))
            {
                SetSelectedStepEditStatus(OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.ResetSelectedStepDisplayDefaults.TheSelectedStepHasNo"));
                return;
            }

            OnPropertyChanged(nameof(SelectedStepEditObject));
            MarkSelectedStepEditDirty();
            OnPropertyChanged(nameof(CorrectedOutputReviewText));
            SetSelectedStepEditStatus(OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.ResetSelectedStepDisplayDefaults.DisplaySettingsWereResetTo"));
        }

        private bool CanResetSelectedStepDisplayDefaults()
        {
            return VisionPipelineOverlayMergePropertyAdapter.IsProperty(
                SelectedStepEditObject);
        }

        private bool TryApplySelectedStepParameters(bool prepareFullSave = false)
        {
            if (SelectedStepEditObject == null && !LoadSelectedStepParametersForEdit(updateStatus: true))
            {
                return false;
            }

            if (!commitSelectedStepEdit())
            {
                SetSelectedStepEditStatus(OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.TryApplySelectedStepParameters.CouldNotCommitThePending"));
                return false;
            }

            OpenVisionRecipeStepEditLoadResult selectedStepLoad = LoadSelectedStepEdit();
            if (!selectedStepLoad.Succeeded)
            {
                SetSelectedStepEditStatus(selectedStepLoad.Message);
                return false;
            }

            string recipeName = selectedStepLoad.RecipeName;
            string pipelineName = selectedStepLoad.PipelineName;
            VisionPipeline pipeline = selectedStepLoad.Pipeline;
            VisionPipelineStep step = selectedStepLoad.Step;

            if (prepareFullSave) { prepareRecipeSave(); }
            OpenVisionRecipeStepEditApplyResult applyResult = stepEditApplyOwner.Apply(
                recipeName,
                pipelineName,
                pipeline,
                step,
                SelectedStepEditObject);
            if (!applyResult.Succeeded)
            {
                OpenVisionRecipeStepEditApplyProjection failureProjection =
                    stepEditApplyProjectionOwner.ProjectFailure(applyResult);
                SetSelectedStepEditStatus(failureProjection.SelectedStepEditStatusText);
                if (!string.IsNullOrWhiteSpace(failureProjection.ShellStatusText))
                {
                    StatusText = failureProjection.ShellStatusText;
                }

                return false;
            }

            string validationMessage = applyResult.ValidationMessage;
            int selectedIndex = SelectedPipelinePreviewStep?.Index ?? 0;
            selectedStepEditSession.MarkClean();
            RefreshPipelineOptions(pipelineName);
            SelectedPipelinePreviewStep = SelectedRecipeSummary?.PipelinePreviewSteps?
                .FirstOrDefault(stepPreview => stepPreview.Index == selectedIndex);
            LoadSelectedStepParametersForEdit(updateStatus: false);
            OpenVisionRecipeStepEditApplyProjection successProjection =
                stepEditApplyProjectionOwner.ProjectSuccess(
                    pipelineName,
                    selectedIndex,
                    SelectedPipelinePreviewStep,
                    validationMessage,
                    IsSelectedRunLocalValidationSet());
            SetSelectedStepEditStatus(successProjection.SelectedStepEditStatusText);
            SetCorrectedOutputReview(successProjection.CorrectedOutputReviewText);
            StatusText = successProjection.ShellStatusText;
            return true;
        }

        private bool CanApplySelectedStepParameters()
        {
            return SelectedStepEditObject != null;
        }

        public void MarkSelectedStepEditDirty()
        {
            selectedStepEditSession.MarkDirty(
                OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.MarkSelectedStepEditDirty.EditedNotYetAppliedTo"));
        }

        internal void FailNextRecipeStepSaveForTest()
        {
            stepEditApplyOwner.FailNextSaveForTest();
        }

        internal void FailNextRecipeStepRoundTripValidationForTest()
        {
            stepEditApplyOwner.FailNextRoundTripValidationForTest();
        }

        private bool LoadSelectedStepParametersForEdit(bool updateStatus)
        {
            OpenVisionRecipeStepEditLoadResult selectedStepLoad = LoadSelectedStepEdit();
            if (!selectedStepLoad.Succeeded)
            {
                ClearSelectedStepEdit();
                if (updateStatus)
                {
                    SetSelectedStepEditStatus(selectedStepLoad.Message);
                }

                return false;
            }

            selectedStepEditSession.Load(
                selectedStepLoad.EditObject,
                (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.LoadSelectedStepParametersForEdit.Loaded") + " ")
                + selectedStepLoad.PipelineName
                + " / Step "
                + (SelectedPipelinePreviewStep?.Index ?? 0).ToString(CultureInfo.InvariantCulture),
                updateStatus);

            return true;
        }

        private OpenVisionRecipeStepEditLoadResult LoadSelectedStepEdit()
        {
            return stepEditLoader.Load(
                NormalizeRecipeName(selectedRecipeName),
                selectedPipelineOption?.PipelineName,
                SelectedPipelinePreviewStep);
        }

        private static void SeedNativeToolSession(object property)
        {
            switch (property)
            {
                case BlobProperty blob:
                    OpenVisionNativeToolPropertySessionStore.SetRepositoryProperty("Blob_1", repository => repository.Blobs, blob);
                    break;
                case ContourProperty contour:
                    OpenVisionNativeToolPropertySessionStore.SetRepositoryProperty("Contour_1", repository => repository.Contours, contour);
                    break;
                case MatchingProperty matching:
                    OpenVisionNativeToolPropertySessionStore.SetRepositoryProperty("Matching_1", repository => repository.Matchings, matching);
                    break;
                case EdgeBasedMatchingProperty edgeBasedMatching:
                    OpenVisionNativeToolPropertySessionStore.SetRepositoryProperty("EdgeBasedMatching_1", repository => repository.EdgeBasedMatchings, edgeBasedMatching);
                    break;
                case FeatureMatchingProperty featureMatching:
                    OpenVisionNativeToolPropertySessionStore.SetRepositoryProperty("Feature_1", repository => repository.Features, featureMatching);
                    break;
                case LineGaugeProperty line:
                    OpenVisionNativeToolPropertySessionStore.SetRepositoryProperty("Line(L)_1", repository => repository.Lines_L, line);
                    break;
                default:
                    if (VisionPipelineStepPropertyMapper.TryCreateLineGaugePair(property, out LineGaugeProperty left, out LineGaugeProperty right))
                    {
                        OpenVisionNativeToolPropertySessionStore.SetRepositoryProperty("Line(L)_1", repository => repository.Lines_L, left);
                        OpenVisionNativeToolPropertySessionStore.SetRepositoryProperty("Line(R)_1", repository => repository.Lines_R, right);
                    }

                    break;
            }
        }

        private void SetSelectedStepEditStatus(string value)
        {
            selectedStepEditSession.SetStatus(value);
        }

        private void SetCorrectedOutputReview(string value)
        {
            selectedStepEditSession.SetCorrectedOutputReview(value);
        }

        private void ClearSelectedStepEdit()
        {
            selectedStepEditSession.Clear();
        }

        private void DiscardSelectedStepEdit()
        {
            if (workbenchPipeline?.IsDirty != true)
            {
                HasRecipeSaveFailure = false;
            }

            ClearSelectedStepEdit();
        }

        internal bool TryCloseRecipeManager(bool restoreContextAfterClose = true)
        {
            if (isOpeningRecipeManagerWork)
            {
                return true;
            }

            if (!TryLeaveSelectedStepEdit(
                OpenVisionRecipePendingEditTransitionKind.RecipeManagerClose,
                OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.TryCloseRecipeManager.CloseRecipeManager")))
            {
                return false;
            }

            if (restoreContextAfterClose && isRecipeManagerDetailContextActive)
            {
                RestoreRecipeManagerContextAfterDetail();
            }

            return true;
        }

        private bool TryLeaveSelectedStepEdit(
            OpenVisionRecipePendingEditTransitionKind kind,
            string targetName)
        {
            if (workbenchPipeline != null && !workbenchPipeline.TryLeave(new OpenVisionRecipePendingEditRequest
            {
                Kind = kind,
                RecipeName = NormalizeRecipeName(selectedRecipeName),
                PipelineName = selectedPipelineOption?.PipelineName ?? string.Empty,
                TargetName = targetName ?? string.Empty
            }))
            {
                return false;
            }

            return pendingEditTransitionController.TryLeave(
                selectedStepEditSession.IsDirty,
                new OpenVisionRecipePendingEditRequest
                {
                    Kind = kind,
                    RecipeName = NormalizeRecipeName(selectedRecipeName),
                    PipelineName = selectedPipelineOption?.PipelineName ?? string.Empty,
                    StepName = selectedPipelinePreviewStep?.DisplayText ?? string.Empty,
                    TargetName = targetName ?? string.Empty
                });
        }

        internal void AttachWorkbenchPipeline(OpenVisionWorkbenchPipelineViewModel value)
        {
            workbenchPipeline = value;
            workbenchPipeline.PropertyChanged += OnWorkbenchPipelineChanged;
            OnPropertyChanged(nameof(WorkbenchPipeline));
        }

        internal void DetachWorkbenchPipeline(OpenVisionWorkbenchPipelineViewModel value)
        {
            if (!ReferenceEquals(workbenchPipeline, value)) { return; }
            workbenchPipeline.PropertyChanged -= OnWorkbenchPipelineChanged;
            workbenchPipeline = null;
        }

        private void OnWorkbenchPipelineChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            OnPropertyChanged(nameof(IsWorkbenchPipelineDirty));
            CommandManager.InvalidateRequerySuggested();
        }

        internal VisionPipeline LoadWorkbenchPipeline()
        {
            string name = selectedPipelineOption?.PipelineName ?? VisionPipelineAppendService.DefaultPipelineName;
            string path = RecipeWorkspaceService.GetVisionPipelinePath(NormalizeRecipeName(selectedRecipeName), name);
            return VisionPipelineStorage.TryLoadFromFile(path, out VisionPipeline value, out _)
                ? value : new VisionPipeline { Name = name };
        }

        internal bool SaveWorkbenchPipeline(VisionPipeline value)
        {
            try
            {
                prepareRecipeSave();
                OpenVisionRecipeStepEditApplyResult result = stepEditApplyOwner.Apply(
                    NormalizeRecipeName(selectedRecipeName), selectedPipelineOption?.PipelineName ?? value.Name, value, null, null, applyProperty: false);
                if (!result.Succeeded) { HasRecipeSaveFailure = true; StatusText = result.Message; return false; }
                return SaveRuntimeRecipe();
            }
            catch (Exception ex)
            {
                HasRecipeSaveFailure = true;
                StatusText = string.Format(CultureInfo.CurrentCulture, OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.SaveWorkbenchPipeline.RecipeSaveFailed"),
                    NormalizeRecipeName(selectedRecipeName), ex.GetBaseException().Message);
                return false;
            }
        }

        internal bool TryCloseWorkbench() => TryLeaveSelectedStepEdit(OpenVisionRecipePendingEditTransitionKind.RecipeManagerClose, string.Empty);

        private bool IsSamePipelinePreviewStep(
            OpenVisionRecipePipelineStepPreview left,
            OpenVisionRecipePipelineStepPreview right)
        {
            return stepPreviewNavigationOwner.AreSame(left, right);
        }

        private void OnSelectedStepEditSessionPropertyChanged(
            object sender,
            System.ComponentModel.PropertyChangedEventArgs e)
        {
            switch (e?.PropertyName)
            {
                case nameof(OpenVisionRecipeStepEditSessionViewModel.EditObject):
                    OnPropertyChanged(nameof(SelectedStepEditObject));
                    OnPropertyChanged(nameof(HasSelectedStepEditObject));
                    OnPropertyChanged(nameof(HasSelectedOverlayMergeEditObject));
                    RefreshCommandState();
                    break;
                case nameof(OpenVisionRecipeStepEditSessionViewModel.IsDirty):
                    OnPropertyChanged(nameof(IsSelectedStepEditDirty));
                    NotifyQualifiedSnapshotContextChanged();
                    RefreshCommandState();
                    break;
                case nameof(OpenVisionRecipeStepEditSessionViewModel.StatusText):
                    OnPropertyChanged(nameof(SelectedStepEditStatusText));
                    RefreshCommandState();
                    break;
                case nameof(OpenVisionRecipeStepEditSessionViewModel.CorrectedOutputReviewText):
                    OnPropertyChanged(nameof(CorrectedOutputReviewText));
                    break;
            }
        }

        private void OnExecutionSessionPropertyChanging(object sender, System.ComponentModel.PropertyChangingEventArgs e)
        {
            switch (e?.PropertyName)
            {
                case nameof(OpenVisionRecipeExecutionSessionViewModel.LatestSampleRunSummary):
                case nameof(OpenVisionRecipeExecutionSessionViewModel.LatestPairRunSummary):
                case nameof(OpenVisionRecipeExecutionSessionViewModel.LatestCatalogBenchmarkSummary):
                    OnPropertyChanging(e.PropertyName);
                    break;
            }
        }

        private void OnExecutionSessionPropertyChanged(
            object sender,
            System.ComponentModel.PropertyChangedEventArgs e)
        {
            switch (e?.PropertyName)
            {
                case nameof(OpenVisionRecipeExecutionSessionViewModel.ExecutionStatusText):
                    StatusText = executionSession.ExecutionStatusText;
                    break;
                case nameof(OpenVisionRecipeExecutionSessionViewModel.LatestSampleRunSummary):
                    OnPropertyChanged(nameof(LatestSampleRunSummary));
                    OnPropertyChanged(nameof(HasCurrentRecipeSampleExecution));
                    OnPropertyChanged(nameof(RecipeOverviewLastResultValueText));
                    OnPropertyChanged(nameof(RecipeOverviewLastResultToolTipText));
                    NotifyOperatorReviewChanged();
                    OnPropertyChanged(nameof(RecipeGuidedSetupText));
                    OnPropertyChanged(nameof(PinGapIntentLatestRunText));
                    OnPropertyChanged(nameof(BlobCountIntentLatestRunText));
                    OnPropertyChanged(nameof(ContourCountIntentLatestRunText));
                    OnPropertyChanged(nameof(ValidationSuiteSummaryText));
                    break;
                case nameof(OpenVisionRecipeExecutionSessionViewModel.LatestPairRunSummary):
                    OnPropertyChanged(nameof(LatestPairRunSummary));
                    SelectedPairSampleResult = OpenVisionRecipeRunHistoryPresenter.SelectDefaultPairSampleResult(LatestPairRunSummary);
                    RefreshSampleMatrixRows();
                    NotifyOperatorReviewChanged();
                    OnPropertyChanged(nameof(FailureReviewText));
                    OnPropertyChanged(nameof(PipelineSelectedStepOperatorContextText));
                    OnPropertyChanged(nameof(RecipeGuidedSetupText));
                    OnPropertyChanged(nameof(ValidationSuiteSummaryText));
                    break;
                case nameof(OpenVisionRecipeExecutionSessionViewModel.LatestCatalogBenchmarkSummary):
                    OnPropertyChanged(nameof(LatestCatalogBenchmarkSummary));
                    OnPropertyChanged(nameof(CatalogBenchmarkSummaryText));
                    OnPropertyChanged(nameof(CatalogBenchmarkDetailText));
                    OnPropertyChanged(nameof(RecipeGuidedSetupText));
                    OnPropertyChanged(nameof(ValidationSuiteSummaryText));
                    NotifyOperatorReviewChanged();
                    break;
                case nameof(OpenVisionRecipeExecutionSessionViewModel.IsValidationSuiteRunning):
                    OnPropertyChanged(nameof(RunValidationSuiteText));
                    OnPropertyChanged(nameof(ValidationSuiteSummaryText));
                    OnPropertyChanged(nameof(ValidationSetNextActionText));
                    break;
                case nameof(OpenVisionRecipeExecutionSessionViewModel.IsLocalValidationSetRunning):
                    OnPropertyChanged(nameof(IsLocalValidationSetRunning));
                    break;
                case nameof(OpenVisionRecipeExecutionSessionViewModel.IsSampleCheckRunning):
                    OnPropertyChanged(nameof(RunSelectedSampleCheckText));
                    break;
                case nameof(OpenVisionRecipeExecutionSessionViewModel.IsPairCheckRunning):
                    OnPropertyChanged(nameof(RunSelectedSamplePairCheckText));
                    break;
                case nameof(OpenVisionRecipeExecutionSessionViewModel.IsCatalogBenchmarkRunning):
                    OnPropertyChanged(nameof(RunCatalogBenchmarkText));
                    OnPropertyChanged(nameof(RunCatalogBenchmarkShortText));
                    break;
                case nameof(OpenVisionRecipeExecutionSessionViewModel.StopRequested):
                    OnPropertyChanged(nameof(StopValidationSuiteText));
                    break;
                case nameof(OpenVisionRecipeExecutionSessionViewModel.StatusText):
                    OnPropertyChanged(nameof(ValidationSuiteStatusText));
                    OnPropertyChanged(nameof(ValidationSuiteSummaryText));
                    OnPropertyChanged(nameof(ValidationSetNextActionText));
                    break;
            }
        }

        private void OnExecutionBatchRunSaved(object sender, EventArgs e)
        {
            RefreshRecentBatchRunOptions();
        }

        private void OnExecutionCommandStateChanged(object sender, EventArgs e)
        {
            RefreshCommandState();
        }

        private bool TryResolveSelectedStepMenu(out VISION_MENU menu)
        {
            return TryResolveStepToolMenu(SelectedPipelinePreviewStep?.ToolType, out menu);
        }

        private static bool TryResolveStepToolMenu(string toolType, out VISION_MENU menu)
        {
            menu = VISION_MENU.Pipeline;
            string normalized = (toolType ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(normalized))
            {
                return false;
            }

            switch (normalized.ToLowerInvariant())
            {
                case "threshold":
                    menu = VISION_MENU.Threshold;
                    return true;
                case "filter":
                    menu = VISION_MENU.Filter;
                    return true;
                case "morphology":
                    menu = VISION_MENU.Morphology;
                    return true;
                case "arithmetic":
                    menu = VISION_MENU.Arithmetic;
                    return true;
                case "blob":
                    menu = VISION_MENU.Blob;
                    return true;
                case "contour":
                    menu = VISION_MENU.Contour;
                    return true;
                case "line":
                case "linegauge":
                case "linedistance":
                case "lineintersection":
                    menu = VISION_MENU.Line;
                    return true;
                case "matching":
                case "templatematching":
                    menu = VISION_MENU.Matching;
                    return true;
                case "edgebasedmatching":
                case "edgebased":
                case "edge":
                    menu = VISION_MENU.EdgeBasedMatching;
                    return true;
                case "featurematching":
                case "feature":
                    menu = VISION_MENU.FeatureMatching;
                    return true;
                case "mean":
                    menu = VISION_MENU.Mean;
                    return true;
                default:
                    return false;
            }
        }

        private void NavigateStepLayer(OpenVisionRecipeLayerCard card)
        {
            if (!CanNavigateStepLayer(card))
            {
                return;
            }

            bool moved = navigateLayer(card.LayerName);
            StatusText = moved
                ? (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.NavigateStepLayer.LayerSelected") + " ") + card.LayerName
                : (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.NavigateStepLayer.LayerUnavailable") + " ") + card.LayerName;
        }

        private static bool CanNavigateStepLayer(OpenVisionRecipeLayerCard card)
        {
            return card != null
                && !string.IsNullOrWhiteSpace(card.LayerName)
                && !string.Equals(card.LayerName, "-", StringComparison.Ordinal);
        }

        private static string CreateUniquePipelineName(string recipeName, string requestedBaseName)
        {
            string baseName = SanitizePathSegment(string.IsNullOrWhiteSpace(requestedBaseName)
                ? VisionPipelineAppendService.DefaultPipelineName
                : requestedBaseName.Trim());
            string candidate = baseName;
            int index = 2;
            HashSet<string> existing = RecipeWorkspaceService.GetVisionPipelineNames(recipeName).ToHashSet(StringComparer.OrdinalIgnoreCase);
            while (existing.Contains(candidate)
                || File.Exists(RecipeWorkspaceService.GetVisionPipelinePath(recipeName, candidate))
                || Directory.Exists(RecipeWorkspaceService.GetVisionPipelinePath(recipeName, candidate)))
            {
                candidate = baseName + "_" + index.ToString(CultureInfo.InvariantCulture);
                index++;
            }

            return candidate;
        }

        private static string SanitizePathSegment(string value)
        {
            char[] invalidChars = Path.GetInvalidFileNameChars();
            string sanitized = new string((value ?? string.Empty)
                .Select(ch => invalidChars.Contains(ch) ? '_' : ch)
                .ToArray());
            return string.IsNullOrWhiteSpace(sanitized) ? "Item" : sanitized;
        }

        private void SetSelectedRecipeName(string recipeName, bool refreshCommandState = true)
        {
            string normalized = NormalizeRecipeName(recipeName);
            bool changed = !string.Equals(selectedRecipeName, normalized, StringComparison.Ordinal);
            selectedRecipeName = normalized;
            if (changed)
            {
                HasRecipeSaveFailure = false;
                SelectedPipelinePreviewStep = null;
                llmXmlDraftImportReady = false;
                validationSetSelectionOwner.ClearPinnedSelections();
                PinArrayGapValidationStatusText = string.Empty;
                IsPinArrayGapValidationIdentityFrozen = false;
                OnPropertyChanged(nameof(SelectedRecipeName));
                OnPropertyChanged(nameof(MainRecipeName));
                OnPropertyChanged(nameof(RecipeManagerSelectionIsCurrentMain));
                OnPropertyChanged(nameof(RecipeManagerApplyToMainEnabled));
                OnPropertyChanged(nameof(PinArrayGapTrainValidationSetOption));
                OnPropertyChanged(nameof(PinArrayGapValidationValidationSetOption));
                OnPropertyChanged(nameof(PinArrayGapTestValidationSetOption));
            }

            if (!string.Equals(editRecipeName, normalized, StringComparison.Ordinal))
            {
                editRecipeName = normalized;
                OnPropertyChanged(nameof(EditRecipeName));
            }

            string preferredPipelineName = changed
                ? VisionPipelineStorage.LoadActivePipelineName(normalized, VisionPipelineAppendService.DefaultPipelineName)
                : selectedPipelineOption?.PipelineName;
            RefreshPipelineOptions(preferredPipelineName, refreshCommandState);
            RefreshValidationSetOptions(refreshCommandState: refreshCommandState);
        }

        private void RefreshCommandState()
        {
            OnPropertyChanged(nameof(IsLlmXmlDraftReady));
            OnPropertyChanged(nameof(RecipeEditValidationText));
            OnPropertyChanged(nameof(PipelineEditValidationText));
            OnPropertyChanged(nameof(RecipeManagerCurrentWorkText));
            OnPropertyChanged(nameof(RecipeGuidedNextActionText));
            OnPropertyChanged(nameof(RunValidationSuiteText));
            OnPropertyChanged(nameof(StopValidationSuiteText));
            OnPropertyChanged(nameof(IsLocalValidationSetRunning));
            OnPropertyChanged(nameof(ValidationSuiteSummaryText));
            OnPropertyChanged(nameof(CorrectedOutputRerunText));
            OnPropertyChanged(nameof(CorrectedOutputRerunToolTipText));
            OnPropertyChanged(nameof(QualifiedSnapshotPreflightText));
            CommandManager.InvalidateRequerySuggested();
        }

        private static string NormalizeRecipeName(string recipeName)
        {
            return string.IsNullOrWhiteSpace(recipeName) ? "Default" : recipeName.Trim();
        }

        private static string NormalizePipelineName(string pipelineName)
        {
            return SanitizePathSegment(string.IsNullOrWhiteSpace(pipelineName) ? "Pipeline" : pipelineName.Trim());
        }

        #endregion


        #region LLM/XML draft and evidence review

        private void LoadLlmXmlDraft()
        {
            string path = selectImportPipelineXmlPath();
            if (string.IsNullOrWhiteSpace(path))
            {
                StatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.LoadLlmXmlDraft.LLMXMLDraftLoadCanceled");
                return;
            }

            LoadLlmXmlDraftFromPath(path);
        }

        private void LoadLocatorEvidencePacket()
        {
            string path = selectLocatorEvidencePacketPath();
            if (string.IsNullOrWhiteSpace(path))
            {
                LocatorEvidencePacketStatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.LoadLocatorEvidencePacket.EvidencePacketLoadCanceled");
                return;
            }

            LoadLocatorEvidencePacketFromPath(path);
        }

        public bool LoadLocatorEvidencePacketFromPath(string path)
        {
            string normalizedPath;
            try
            {
                normalizedPath = string.IsNullOrWhiteSpace(path)
                    ? string.Empty
                    : Path.GetFullPath(path.Trim());
            }
            catch (Exception exception)
            {
                LocatorEvidencePacketPath = path ?? string.Empty;
                loadedLocatorEvidencePacket = null;
                loadedLocatorEvidencePacketPath = string.Empty;
                locatorEvidenceCompilationReady = false;
                LocatorEvidenceOverlayImage = null;
                ClearLoadedLocatorEvidenceReviewDecision();
                LocatorEvidencePacketStatusText = (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.LoadLocatorEvidencePacketFromPath.TheEvidencePacketPathIs") + " ") + exception.GetBaseException().Message;
                LocatorEvidenceReviewText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.LoadLocatorEvidencePacketFromPath.SelectAValidPacketJson");
                OnPropertyChanged(nameof(IsLocatorEvidencePacketLoaded));
                OnPropertyChanged(nameof(IsLocatorEvidenceCompilationReady));
                RefreshCommandState();
                return false;
            }
            LocatorEvidencePacketPath = normalizedPath;
            loadedLocatorEvidencePacket = null;
            loadedLocatorEvidencePacketPath = string.Empty;
            locatorEvidenceCompilationReady = false;
            LocatorEvidenceOverlayImage = null;
            ClearLoadedLocatorEvidenceReviewDecision();

            if (!OpenVisionRecipeLocatorRelativeBlobEvidencePacket.TryLoad(
                    normalizedPath,
                    out OpenVisionRecipeLocatorRelativeBlobEvidencePacket packet,
                    out string message))
            {
                LocatorEvidencePacketStatusText = (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.LoadLocatorEvidencePacketFromPath.EvidencePacketValidationFailed") + " ") + message;
                LocatorEvidenceReviewText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.LoadLocatorEvidencePacketFromPath.HashCandidateOrCoordinateFrame");
                OnPropertyChanged(nameof(IsLocatorEvidencePacketLoaded));
                OnPropertyChanged(nameof(IsLocatorEvidenceCompilationReady));
                RefreshCommandState();
                return false;
            }

            try
            {
                BitmapSource overlay = OpenVisionBitmapImagePreviewFactory.CreateFromPath(packet.PreviewOverlayPath);
                loadedLocatorEvidencePacket = packet;
                loadedLocatorEvidencePacketPath = normalizedPath;
                LocatorEvidenceOverlayImage = overlay;
                LocatorEvidenceReviewText = BuildLocatorEvidenceReviewText(packet);
                LocatorEvidencePacketStatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.LoadLocatorEvidencePacketFromPath.EvidencePacketVerifiedSelectCompile");
                LocatorEvidenceReviewDecisionStatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.LoadLocatorEvidencePacketFromPath.PacketVerifiedLoadItsReview");
                OnPropertyChanged(nameof(IsLocatorEvidencePacketLoaded));
                OnPropertyChanged(nameof(IsLocatorEvidenceCompilationReady));
                RefreshCommandState();
                return true;
            }
            catch (Exception exception)
            {
                LocatorEvidencePacketStatusText = (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.LoadLocatorEvidencePacketFromPath.TheEvidencePacketOverlayCould") + " ") + exception.GetBaseException().Message;
                LocatorEvidenceReviewText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.LoadLocatorEvidencePacketFromPath.TheReviewOverlayCouldNot");
                OnPropertyChanged(nameof(IsLocatorEvidencePacketLoaded));
                OnPropertyChanged(nameof(IsLocatorEvidenceCompilationReady));
                RefreshCommandState();
                return false;
            }
        }

        private void LoadLocatorEvidenceReviewDecision()
        {
            string path = selectLocatorEvidenceReviewDecisionPath();
            if (string.IsNullOrWhiteSpace(path))
            {
                LocatorEvidenceReviewDecisionStatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.LoadLocatorEvidenceReviewDecision.ReviewDecisionLoadCanceled");
                return;
            }

            LoadLocatorEvidenceReviewDecisionFromPath(path);
        }

        public bool LoadLocatorEvidenceReviewDecisionFromPath(string path)
        {
            if (loadedLocatorEvidencePacket == null
                || string.IsNullOrWhiteSpace(loadedLocatorEvidencePacketPath))
            {
                LocatorEvidenceReviewDecisionStatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.LoadLocatorEvidenceReviewDecisionFromPath.LoadAVerifiedEvidencePacket");
                return false;
            }

            string normalizedPath;
            try
            {
                normalizedPath = string.IsNullOrWhiteSpace(path)
                    ? string.Empty
                    : Path.GetFullPath(path.Trim());
            }
            catch (Exception exception)
            {
                ClearLoadedLocatorEvidenceReviewDecision();
                LocatorEvidenceReviewDecisionStatusText = (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.LoadLocatorEvidenceReviewDecisionFromPath.TheReviewDecisionPathIs") + " ") + exception.GetBaseException().Message;
                RefreshCommandState();
                return false;
            }

            ClearLoadedLocatorEvidenceReviewDecision();
            LocatorEvidenceReviewDecisionPath = normalizedPath;
            if (!OpenVisionRecipeLocatorRelativeBlobReviewDecision.TryLoad(
                    normalizedPath,
                    out OpenVisionRecipeLocatorRelativeBlobReviewDecision decision,
                    out string message))
            {
                LocatorEvidenceReviewDecisionStatusText = (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.LoadLocatorEvidenceReviewDecisionFromPath.ReviewDecisionValidationFailed") + " ") + message;
                RefreshCommandState();
                return false;
            }

            if (!TryCreateCurrentLocatorRelativeBlobPlan(
                    out OpenVisionRecipeLocatorRelativeBlobIntentSkill.Plan plan,
                    out string planMessage))
            {
                LocatorEvidenceReviewDecisionStatusText = (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.LoadLocatorEvidenceReviewDecisionFromPath.TheReviewDecisionCannotBe") + " ") + planMessage;
                RefreshCommandState();
                return false;
            }

            if (!decision.TryValidateAgainst(
                    loadedLocatorEvidencePacketPath,
                    loadedLocatorEvidencePacket,
                    plan,
                    out string currentMessage))
            {
                LocatorEvidenceReviewDecisionStatusText = (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.LoadLocatorEvidenceReviewDecisionFromPath.TheReviewDecisionDoesNot") + " ") + currentMessage;
                RefreshCommandState();
                return false;
            }

            loadedLocatorEvidenceReviewDecision = decision;
            loadedLocatorEvidenceReviewDecisionPath = normalizedPath;
            LocatorEvidenceVisualCorrespondence = decision.VisualCorrespondence;
            LocatorEvidenceReviewer = decision.Reviewer;
            LocatorEvidenceReviewNotes = string.Equals(
                decision.Decision,
                OpenVisionRecipeLocatorRelativeBlobReviewDecision.Pending,
                StringComparison.Ordinal)
                ? string.Empty
                : decision.Notes;
            LocatorEvidenceReviewDecisionStatusText = BuildLocatorEvidenceReviewDecisionStatus(decision);
            OnPropertyChanged(nameof(IsLocatorEvidenceReviewDecisionLoaded));
            RefreshCommandState();
            return true;
        }

        private void ApproveLocatorEvidenceReviewDecision()
        {
            RecordLocatorEvidenceReviewDecision(OpenVisionRecipeLocatorRelativeBlobReviewDecision.Approved);
        }

        private void RejectLocatorEvidenceReviewDecision()
        {
            RecordLocatorEvidenceReviewDecision(OpenVisionRecipeLocatorRelativeBlobReviewDecision.Rejected);
        }

        private void RequestLocatorEvidenceReplacement()
        {
            RecordLocatorEvidenceReviewDecision(OpenVisionRecipeLocatorRelativeBlobReviewDecision.ReplacementRequested);
        }

        public bool RecordLocatorEvidenceReviewDecision(string decision)
        {
            if (loadedLocatorEvidencePacket == null
                || string.IsNullOrWhiteSpace(loadedLocatorEvidencePacketPath)
                || loadedLocatorEvidenceReviewDecision == null
                || string.IsNullOrWhiteSpace(loadedLocatorEvidenceReviewDecisionPath))
            {
                LocatorEvidenceReviewDecisionStatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.RecordLocatorEvidenceReviewDecision.LoadThePacketAndReview");
                return false;
            }

            if (string.Equals(
                    LocatorEvidenceVisualCorrespondence,
                    OpenVisionRecipeLocatorRelativeBlobReviewDecision.NotReviewed,
                    StringComparison.Ordinal))
            {
                LocatorEvidenceReviewDecisionStatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.RecordLocatorEvidenceReviewDecision.SelectPASSOrFAILFor");
                return false;
            }

            if (string.IsNullOrWhiteSpace(LocatorEvidenceReviewer)
                || string.IsNullOrWhiteSpace(LocatorEvidenceReviewNotes))
            {
                LocatorEvidenceReviewDecisionStatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.RecordLocatorEvidenceReviewDecision.EnterAReviewerAndReview");
                return false;
            }

            if (!TryCreateCurrentLocatorRelativeBlobPlan(
                    out OpenVisionRecipeLocatorRelativeBlobIntentSkill.Plan plan,
                    out string planMessage))
            {
                LocatorEvidenceReviewDecisionStatusText = (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.RecordLocatorEvidenceReviewDecision.TheCurrentGuidedSetupSettings") + " ") + planMessage;
                return false;
            }

            if (!loadedLocatorEvidenceReviewDecision.TryValidateAgainst(
                    loadedLocatorEvidencePacketPath,
                    loadedLocatorEvidencePacket,
                    plan,
                    out string beforeApplyMessage))
            {
                LocatorEvidenceReviewDecisionStatusText = (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.RecordLocatorEvidenceReviewDecision.TheExistingReviewDecisionIs") + " ") + beforeApplyMessage;
                RefreshCommandState();
                return false;
            }

            if (!loadedLocatorEvidenceReviewDecision.TryApplyOperatorDecision(
                    decision,
                    LocatorEvidenceVisualCorrespondence,
                    LocatorEvidenceReviewer.Trim(),
                    LocatorEvidenceReviewNotes.Trim(),
                    DateTimeOffset.UtcNow,
                    out string applyMessage))
            {
                LocatorEvidenceReviewDecisionStatusText = (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.RecordLocatorEvidenceReviewDecision.TheReviewDecisionCouldNot") + " ")
                    + applyMessage;
                RefreshCommandState();
                return false;
            }

            if (!loadedLocatorEvidenceReviewDecision.TryValidateAgainst(
                    loadedLocatorEvidencePacketPath,
                    loadedLocatorEvidencePacket,
                    plan,
                    out string afterApplyMessage))
            {
                LocatorEvidenceReviewDecisionStatusText = (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.RecordLocatorEvidenceReviewDecision.TheReviewDecisionCouldNot") + " ")
                    + afterApplyMessage;
                RefreshCommandState();
                return false;
            }

            string savePath = ResolveLocatorEvidenceReviewDecisionSavePath(loadedLocatorEvidenceReviewDecisionPath);
            if (!loadedLocatorEvidenceReviewDecision.TrySave(savePath, out string saveMessage))
            {
                LocatorEvidenceReviewDecisionStatusText = (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.RecordLocatorEvidenceReviewDecision.ReviewDecisionSaveFailedRecipe") + " ") + saveMessage;
                RefreshCommandState();
                return false;
            }

            if (!OpenVisionRecipeLocatorRelativeBlobReviewDecision.TryLoad(
                    savePath,
                    out OpenVisionRecipeLocatorRelativeBlobReviewDecision persistedDecision,
                    out string reloadMessage))
            {
                LocatorEvidenceReviewDecisionStatusText = (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.RecordLocatorEvidenceReviewDecision.TheSavedReviewDecisionFailed") + " ")
                    + reloadMessage;
                RefreshCommandState();
                return false;
            }

            if (!persistedDecision.TryValidateAgainst(
                    loadedLocatorEvidencePacketPath,
                    loadedLocatorEvidencePacket,
                    plan,
                    out string persistedValidationMessage))
            {
                LocatorEvidenceReviewDecisionStatusText = (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.RecordLocatorEvidenceReviewDecision.TheSavedReviewDecisionFailed") + " ")
                    + persistedValidationMessage;
                RefreshCommandState();
                return false;
            }

            loadedLocatorEvidenceReviewDecision = persistedDecision;
            loadedLocatorEvidenceReviewDecisionPath = savePath;
            LocatorEvidenceReviewDecisionPath = savePath;
            LocatorEvidenceVisualCorrespondence = persistedDecision.VisualCorrespondence;
            LocatorEvidenceReviewer = persistedDecision.Reviewer;
            LocatorEvidenceReviewNotes = persistedDecision.Notes;
            LocatorEvidenceReviewDecisionStatusText = BuildLocatorEvidenceReviewDecisionStatus(persistedDecision)
                + OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.RecordLocatorEvidenceReviewDecision.SavedImportIsEnabledOnly");
            OnPropertyChanged(nameof(IsLocatorEvidenceReviewDecisionLoaded));
            RefreshCommandState();
            return true;
        }

        private bool CanRecordLocatorEvidenceReviewDecision()
        {
            return CanUseSelectedRecipe()
                && loadedLocatorEvidencePacket != null
                && loadedLocatorEvidenceReviewDecision != null;
        }

        private bool TryValidateLocatorEvidenceReviewDecisionForPromotion(out string message)
        {
            message = string.Empty;
            if (!OpenVisionRecipeLlmIntent.IsLocatorRelativeBlobTemplate(SelectedLlmToolTemplate))
            {
                return true;
            }

            if (loadedLocatorEvidencePacket == null
                || string.IsNullOrWhiteSpace(loadedLocatorEvidencePacketPath))
            {
                message = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.TryValidateLocatorEvidenceReviewDecisionForPromotion.LocatorRecipePromotionRequiresA");
                return false;
            }

            if (string.IsNullOrWhiteSpace(loadedLocatorEvidenceReviewDecisionPath))
            {
                message = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.TryValidateLocatorEvidenceReviewDecisionForPromotion.LocatorRecipePromotionRequiresA2");
                return false;
            }

            if (!OpenVisionRecipeLocatorRelativeBlobReviewDecision.TryLoad(
                    loadedLocatorEvidenceReviewDecisionPath,
                    out OpenVisionRecipeLocatorRelativeBlobReviewDecision persistedDecision,
                    out string loadMessage))
            {
                message = loadMessage;
                return false;
            }

            if (!TryCreateCurrentLocatorRelativeBlobPlan(
                    out OpenVisionRecipeLocatorRelativeBlobIntentSkill.Plan plan,
                    out string planMessage))
            {
                message = planMessage;
                return false;
            }

            if (!persistedDecision.TryValidateAgainst(
                    loadedLocatorEvidencePacketPath,
                    loadedLocatorEvidencePacket,
                    plan,
                    out string validationMessage))
            {
                message = validationMessage;
                return false;
            }

            if (!string.Equals(
                    persistedDecision.Decision,
                    OpenVisionRecipeLocatorRelativeBlobReviewDecision.Approved,
                    StringComparison.Ordinal))
            {
                message = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.TryValidateLocatorEvidenceReviewDecisionForPromotion.TheCurrentReviewDecisionIs");
                return false;
            }

            return true;
        }

        private void ClearLoadedLocatorEvidenceReviewDecision()
        {
            loadedLocatorEvidenceReviewDecision = null;
            loadedLocatorEvidenceReviewDecisionPath = string.Empty;
            LocatorEvidenceReviewDecisionPath = string.Empty;
            LocatorEvidenceVisualCorrespondence = OpenVisionRecipeLocatorRelativeBlobReviewDecision.NotReviewed;
            LocatorEvidenceReviewer = string.Empty;
            LocatorEvidenceReviewNotes = string.Empty;
            LocatorEvidenceReviewDecisionStatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.Initialize.WaitingLoadAnEvidencePacket");
            OnPropertyChanged(nameof(IsLocatorEvidenceReviewDecisionLoaded));
        }

        private string BuildLocatorEvidenceReviewDecisionStatus(
            OpenVisionRecipeLocatorRelativeBlobReviewDecision decision)
        {
            return (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.BuildLocatorEvidenceReviewDecisionStatus.ReviewDecision") + " ")
                + decision.Decision
                + " / visual="
                + decision.VisualCorrespondence
                + " / CandidateId="
                + decision.ReviewedCandidateId;
        }

        private static string ResolveLocatorEvidenceReviewDecisionSavePath(string path)
        {
            const string templateSuffix = ".template.json";
            if (!string.IsNullOrWhiteSpace(path)
                && path.EndsWith(templateSuffix, StringComparison.OrdinalIgnoreCase))
            {
                return path.Substring(0, path.Length - templateSuffix.Length) + ".json";
            }

            return path;
        }

        private void CompileLocatorEvidencePacket()
        {
            CompileLocatorEvidencePacketFromCurrentSettings();
        }

        private bool TryCreateCurrentLocatorRelativeBlobPlan(
            out OpenVisionRecipeLocatorRelativeBlobIntentSkill.Plan plan,
            out string message)
        {
            return OpenVisionRecipeLocatorRelativeBlobIntentSkill.TryCreatePlan(
                LlmReferenceImagePath,
                MatchingIntentSearchRoiText,
                HybridRelativeRoiText,
                HybridReferencePoseText,
                MatchingIntentScoreMinText,
                HybridScoreMarginText,
                HybridAngleMinimumText,
                HybridAngleMaximumText,
                HybridScaleRatioMinimumText,
                HybridScaleRatioMaximumText,
                HybridMinimumValidPixelRatioText,
                BlobCountIntentThresholdText,
                BlobCountIntentMinAreaText,
                BlobCountIntentMaxAreaText,
                ResolveLocatorRelativeBlobExpectedCountText(),
                out plan,
                out message);
        }

        public bool CompileLocatorEvidencePacketFromCurrentSettings()
        {
            locatorEvidenceCompilationReady = false;
            if (loadedLocatorEvidencePacket == null)
            {
                LocatorEvidencePacketStatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.LoadLocatorEvidenceReviewDecisionFromPath.LoadAVerifiedEvidencePacket");
                OnPropertyChanged(nameof(IsLocatorEvidenceCompilationReady));
                return false;
            }

            if (!OpenVisionRecipeLlmIntent.IsLocatorRelativeBlobTemplate(SelectedLlmToolTemplate))
            {
                LocatorEvidencePacketStatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.CompileLocatorEvidencePacketFromCurrentSettings.SelectTheLocatorRelativeBlob");
                OnPropertyChanged(nameof(IsLocatorEvidenceCompilationReady));
                return false;
            }

            if (!TryCreateCurrentLocatorRelativeBlobPlan(
                    out OpenVisionRecipeLocatorRelativeBlobIntentSkill.Plan plan,
                    out string planMessage))
            {
                LocatorEvidencePacketStatusText = (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.CompileLocatorEvidencePacketFromCurrentSettings.TheCurrentGuidedSetupSettings") + " ") + planMessage;
                LocatorEvidenceReviewText = BuildLocatorEvidenceReviewText(loadedLocatorEvidencePacket)
                    + Environment.NewLine
                    + Environment.NewLine
                    + (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.CompileLocatorEvidencePacketFromCurrentSettings.CurrentSettingsComparisonNG") + " ")
                    + planMessage;
                OnPropertyChanged(nameof(IsLocatorEvidenceCompilationReady));
                RefreshCommandState();
                return false;
            }

            if (!OpenVisionRecipeLocatorRelativeBlobIntentSkill.TryCompile(
                    loadedLocatorEvidencePacket,
                    plan,
                    out VisionPipeline pipeline,
                    out string compileMessage))
            {
                LocatorEvidencePacketStatusText = (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.CompileLocatorEvidencePacketFromCurrentSettings.EvidencePacketCompileFailed") + " ") + compileMessage;
                LocatorEvidenceReviewText = BuildLocatorEvidenceReviewText(loadedLocatorEvidencePacket)
                    + Environment.NewLine
                    + Environment.NewLine
                    + (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.CompileLocatorEvidencePacketFromCurrentSettings.EvidenceCompileNG") + " ")
                    + compileMessage;
                OnPropertyChanged(nameof(IsLocatorEvidenceCompilationReady));
                RefreshCommandState();
                return false;
            }

            LlmPromptText = BuildLlmPromptText();
            LlmXmlDraftText = SerializePipelineToXmlText(pipeline);
            bool xmlReady = ValidateLlmXmlDraftText(false);
            locatorEvidenceCompilationReady = xmlReady;
            LocatorEvidencePacketStatusText = xmlReady
                ? OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.CompileLocatorEvidencePacketFromCurrentSettings.EvidencePacketCompileOKOnly")
                : OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.CompileLocatorEvidencePacketFromCurrentSettings.TheEvidencePacketIsValid");
            LocatorEvidenceReviewText = BuildLocatorEvidenceReviewText(loadedLocatorEvidencePacket)
                + Environment.NewLine
                + Environment.NewLine
                + OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.CompileLocatorEvidencePacketFromCurrentSettings.CurrentSettingsComparisonOKOnly")
                + Environment.NewLine
                + OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.CompileLocatorEvidencePacketFromCurrentSettings.NextValidateImportTheXML");
            OnPropertyChanged(nameof(IsLocatorEvidenceCompilationReady));
            RefreshCommandState();
            return xmlReady;
        }

        private bool CanCompileLocatorEvidencePacket()
        {
            return CanUseSelectedRecipe()
                && loadedLocatorEvidencePacket != null
                && OpenVisionRecipeLlmIntent.IsLocatorRelativeBlobTemplate(SelectedLlmToolTemplate);
        }

        private void InvalidateLocatorEvidenceCompilation()
        {
            if (!locatorEvidenceCompilationReady)
            {
                return;
            }

            locatorEvidenceCompilationReady = false;
            if (loadedLocatorEvidencePacket != null)
            {
                LocatorEvidencePacketStatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.InvalidateLocatorEvidenceCompilation.GuidedSetupOrXMLChanged");
                LocatorEvidenceReviewText = BuildLocatorEvidenceReviewText(loadedLocatorEvidencePacket)
                    + Environment.NewLine
                    + Environment.NewLine
                    + OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.InvalidateLocatorEvidenceCompilation.StateSTALECompileItAgain");
            }

            OnPropertyChanged(nameof(IsLocatorEvidenceCompilationReady));
        }

        public string LocatorEvidencePacketPath
        {
            get => locatorEvidencePacketPath;
            set
            {
                string next = value ?? string.Empty;
                if (SetProperty(ref locatorEvidencePacketPath, next))
                {
                    if ((loadedLocatorEvidencePacket != null
                            || loadedLocatorEvidenceReviewDecision != null)
                        && !AreSamePath(next, loadedLocatorEvidencePacketPath))
                    {
                        loadedLocatorEvidencePacket = null;
                        loadedLocatorEvidencePacketPath = string.Empty;
                        locatorEvidenceCompilationReady = false;
                        LocatorEvidenceOverlayImage = null;
                        ClearLoadedLocatorEvidenceReviewDecision();
                        LocatorEvidencePacketStatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.LocatorEvidencePacketPath.ThePacketPathChangedLoad");
                        LocatorEvidenceReviewText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.LocatorEvidencePacketPath.WaitingLoadTheNewEvidence");
                        OnPropertyChanged(nameof(IsLocatorEvidencePacketLoaded));
                        OnPropertyChanged(nameof(IsLocatorEvidenceCompilationReady));
                    }

                    RefreshCommandState();
                }
            }
        }

        public string LocatorEvidencePacketStatusText
        {
            get => locatorEvidencePacketStatusText;
            private set => SetProperty(ref locatorEvidencePacketStatusText, value ?? string.Empty);
        }

        public string LocatorEvidenceReviewDecisionPath
        {
            get => locatorEvidenceReviewDecisionPath;
            set
            {
                string next = value ?? string.Empty;
                if (!SetProperty(ref locatorEvidenceReviewDecisionPath, next))
                {
                    return;
                }

                if (loadedLocatorEvidenceReviewDecision != null
                    && !AreSamePath(next, loadedLocatorEvidenceReviewDecisionPath))
                {
                    loadedLocatorEvidenceReviewDecision = null;
                    loadedLocatorEvidenceReviewDecisionPath = string.Empty;
                    LocatorEvidenceVisualCorrespondence = OpenVisionRecipeLocatorRelativeBlobReviewDecision.NotReviewed;
                    LocatorEvidenceReviewer = string.Empty;
                    LocatorEvidenceReviewNotes = string.Empty;
                    LocatorEvidenceReviewDecisionStatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.LocatorEvidenceReviewDecisionPath.TheReviewDecisionPathChanged");
                    OnPropertyChanged(nameof(IsLocatorEvidenceReviewDecisionLoaded));
                }

                RefreshCommandState();
            }
        }

        public string LocatorEvidenceReviewDecisionStatusText
        {
            get => locatorEvidenceReviewDecisionStatusText;
            private set => SetProperty(ref locatorEvidenceReviewDecisionStatusText, value ?? string.Empty);
        }

        public string LocatorEvidenceVisualCorrespondence
        {
            get => locatorEvidenceVisualCorrespondence;
            set
            {
                if (SetProperty(ref locatorEvidenceVisualCorrespondence, value ?? string.Empty))
                {
                    RefreshCommandState();
                }
            }
        }

        public string LocatorEvidenceReviewer
        {
            get => locatorEvidenceReviewer;
            set
            {
                if (SetProperty(ref locatorEvidenceReviewer, value ?? string.Empty))
                {
                    RefreshCommandState();
                }
            }
        }

        public string LocatorEvidenceReviewNotes
        {
            get => locatorEvidenceReviewNotes;
            set
            {
                if (SetProperty(ref locatorEvidenceReviewNotes, value ?? string.Empty))
                {
                    RefreshCommandState();
                }
            }
        }

        public string LocatorEvidenceReviewText
        {
            get => locatorEvidenceReviewText;
            private set => SetProperty(ref locatorEvidenceReviewText, value ?? string.Empty);
        }

        public BitmapSource LocatorEvidenceOverlayImage
        {
            get => locatorEvidenceOverlayImage;
            private set => SetProperty(ref locatorEvidenceOverlayImage, value);
        }

        public bool IsLocatorEvidencePacketLoaded => loadedLocatorEvidencePacket != null;

        public bool IsLocatorEvidenceReviewDecisionLoaded => loadedLocatorEvidenceReviewDecision != null;

        public bool IsLocatorEvidenceCompilationReady => locatorEvidenceCompilationReady;

        public string LocatorEvidencePacketLabelText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.LocatorEvidencePacketLabelText.EvidencePacket");

        public string LocatorEvidenceLoadText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.LocatorEvidenceLoadText.LoadPacket");

        public string LocatorEvidenceCompileText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.LocatorEvidenceCompileText.ValidateCompile");

        public string LocatorEvidenceReviewDecisionLabelText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.LocatorEvidenceReviewDecisionLabelText.ReviewDecision");

        public string LocatorEvidenceReviewDecisionLoadText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.LocatorEvidenceReviewDecisionLoadText.LoadDecision");

        public string LocatorEvidenceVisualCorrespondenceLabelText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.LocatorEvidenceVisualCorrespondenceLabelText.VisualCorrespondence");

        public string LocatorEvidenceReviewerLabelText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.LocatorEvidenceReviewerLabelText.Reviewer");

        public string LocatorEvidenceReviewNotesLabelText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.LocatorEvidenceReviewNotesLabelText.ReviewNotes");

        public string LocatorEvidenceApproveText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.LocatorEvidenceApproveText.ApproveCandidate");

        public string LocatorEvidenceRejectText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.LocatorEvidenceRejectText.RejectCandidate");

        public string LocatorEvidenceReplacementText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.LocatorEvidenceReplacementText.RequestReplacement");

        public string LocatorEvidenceReviewLabelText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.LocatorEvidenceReviewLabelText.CandidateIntegrityReview");

        public string LocatorEvidenceOverlayLabelText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.LocatorEvidenceOverlayLabelText.CurrentRunOverlay");

        public string LocatorEvidenceBoundaryText => OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.LocatorEvidenceBoundaryText.LoadOnlyReviewsThePacket");

        private string BuildLocatorEvidenceReviewText(OpenVisionRecipeLocatorRelativeBlobEvidencePacket packet)
        {
            StringBuilder review = new StringBuilder();
            review.AppendLine("Schema: " + packet.SchemaVersion);
            review.AppendLine("Skill: " + packet.SkillId + " / " + packet.SkillVersion);
            review.AppendLine("Source: " + packet.SourceImagePath);
            review.AppendLine("Source SHA-256: " + packet.SourceImageSha256);
            review.AppendLine("Template: " + packet.LocatorTemplatePath);
            review.AppendLine("Template SHA-256: " + packet.LocatorTemplateSha256);
            review.AppendLine("Overlay: " + packet.PreviewOverlayPath);
            review.AppendLine("Overlay SHA-256: " + packet.PreviewOverlaySha256);
            review.AppendLine("Frame: " + packet.CoordinateFrame + " / "
                + packet.SourceImageWidth.ToString(CultureInfo.InvariantCulture) + "x"
                + packet.SourceImageHeight.ToString(CultureInfo.InvariantCulture));
            review.AppendLine("Selected CandidateId: " + packet.SelectedCandidateId);
            foreach (OpenVisionRecipeLocatorRelativeBlobEvidenceCandidate candidate in packet.Candidates)
            {
                review.AppendLine(
                    candidate.CandidateId
                    + " / native=" + candidate.NativeIndex.ToString(CultureInfo.InvariantCulture)
                    + " / accepted=" + candidate.Accepted.ToString(CultureInfo.InvariantCulture)
                    + " / center=(" + candidate.CenterX.ToString("0.###", CultureInfo.InvariantCulture)
                    + "," + candidate.CenterY.ToString("0.###", CultureInfo.InvariantCulture) + ")"
                    + " / score=" + candidate.Score.ToString("0.###", CultureInfo.InvariantCulture)
                    + " / margin=" + candidate.ScoreMargin.ToString("0.###", CultureInfo.InvariantCulture));
            }

            return review.ToString().TrimEnd();
        }

        private static bool AreSamePath(string left, string right)
        {
            try
            {
                return string.Equals(
                    Path.GetFullPath(left ?? string.Empty).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
                    Path.GetFullPath(right ?? string.Empty).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
                    StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }

        public bool LoadLlmXmlDraftFromPath(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            {
                StatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.LoadLlmXmlDraftFromPath.LLMXMLDraftFileWas");
                return false;
            }

            if (IsReviewBundlePath(path))
            {
                return LoadReviewBundleForDryRun(path);
            }

            LlmXmlDraftText = File.ReadAllText(path);
            StatusText = (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.LoadLlmXmlDraftFromPath.LoadedLLMXMLDraft") + " ") + Path.GetFileName(path);
            return ValidateLlmXmlDraftText(false);
        }

        private bool LoadReviewBundleForDryRun(string path)
        {
            if (!OpenVisionRecipeReviewBundleInspector.TryInspect(path, out OpenVisionRecipeReviewBundleInspection inspection))
            {
                ClearLoadedReviewBundleContext();
                LlmXmlDraftValidationReport = inspection.IntegrityReport;
                LlmXmlDraftDependencyReport = inspection.PathReport;
                SetLlmXmlDraftDependencyPlaceholder(OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.LoadReviewBundleForDryRun.FixTheBundleIntegrityIssue"));
                OpenVisionRecipeReviewBundleDryRunProjection failureProjection = reviewBundleDryRunProjectionOwner.Project(
                    inspectionSucceeded: false,
                    xmlReady: false);
                StatusText = failureProjection.StatusText;
                openLlmXmlReview();
                return failureProjection.Succeeded;
            }

            LlmXmlDraftText = inspection.PipelineXml;
            loadedReviewBundleInspection = inspection;
            OnPropertyChanged(nameof(LlmDraftValidationText));
            OnPropertyChanged(nameof(LlmDependencyReportText));
            bool xmlReady = ValidateLlmXmlDraftText(false);
            OpenVisionRecipeReviewBundleDryRunProjection reviewProjection = reviewBundleDryRunProjectionOwner.Project(
                inspectionSucceeded: true,
                xmlReady: xmlReady);
            StatusText = reviewProjection.StatusText;
            openLlmXmlReview();
            return reviewProjection.Succeeded;
        }

        private static bool IsReviewBundlePath(string path)
        {
            return !string.IsNullOrWhiteSpace(path)
                && (path.EndsWith(".review.zip", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(Path.GetExtension(path), ".zip", StringComparison.OrdinalIgnoreCase));
        }

        private void ClearLoadedReviewBundleContext()
        {
            if (loadedReviewBundleInspection == null)
            {
                return;
            }

            loadedReviewBundleInspection = null;
            OnPropertyChanged(nameof(LlmDraftValidationText));
            OnPropertyChanged(nameof(LlmDependencyReportText));
            LlmXmlDraftValidationReport = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.ClearLoadedReviewBundleContext.XMLLoadedFromTheReview");
            LlmXmlDraftDependencyReport = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.ClearLoadedReviewBundleContext.BundlePathEvidenceWasDetached");
            SetLlmXmlDraftDependencyPlaceholder(OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.ClearLoadedReviewBundleContext.ValidateTheChangedXMLAgain"));
        }

        private void ValidateLlmXmlDraft()
        {
            ValidateLlmXmlDraftText(false);
        }

        public bool ValidateLlmXmlDraftTextForTest()
        {
            return ValidateLlmXmlDraftText(false);
        }

        private void ImportLlmXmlDraft() => ImportLlmXmlDraft(null, activate: true);

        private bool ImportLlmXmlDraft(string requestedPipelineName, bool activate)
        {
            if (!TryValidateLocatorEvidenceReviewDecisionForPromotion(out string reviewDecisionMessage))
            {
                llmXmlDraftImportReady = false;
                LocatorEvidenceReviewDecisionStatusText = (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.ImportLlmXmlDraft.RecipePromotionBlocked") + " ") + reviewDecisionMessage;
                StatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.ImportLlmXmlDraft.ALocatorRecipeCannotBe");
                RefreshCommandState();
                return false;
            }

            if (!TryBuildLlmDraftPipeline(copyDependencies: true, out VisionPipeline pipeline, out string validationReport, out string dependencyReport))
            {
                llmXmlDraftImportReady = false;
                LlmXmlDraftValidationReport = validationReport;
                LlmXmlDraftDependencyReport = dependencyReport;
                LlmXmlDraftReviewReport = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.ImportLlmXmlDraft.DraftReviewSkippedValidationFailed");
                LlmXmlDraftDiffReport = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.ImportLlmXmlDraft.DiffReviewSkippedValidationFailed");
                StatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.ImportLlmXmlDraft.LLMXMLDraftIsNot");
                RefreshCommandState();
                return false;
            }

            string recipeName = NormalizeRecipeName(selectedRecipeName);
            string basePipelineName = string.IsNullOrWhiteSpace(pipeline.Name)
                ? "LLM_Draft_" + DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture)
                : pipeline.Name.Trim();
            pipeline.Name = requestedPipelineName ?? CreateUniquePipelineName(recipeName, basePipelineName);
            if (activate && !TryLeaveSelectedStepEdit(
                OpenVisionRecipePendingEditTransitionKind.Pipeline,
                pipeline.Name))
            {
                return false;
            }

            if (OpenVisionRecipeDependencyReviewService.TryCopyReferenceImageToRecipe(
                recipeName,
                pipeline.Name,
                LlmReferenceImagePath,
                out string copiedReferenceImagePath))
            {
                dependencyReport = string.IsNullOrWhiteSpace(dependencyReport)
                    ? (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.ImportLlmXmlDraft.ReferenceImageCopied") + " ") + copiedReferenceImagePath
                    : dependencyReport + Environment.NewLine + (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.ImportLlmXmlDraft.ReferenceImageCopied") + " ") + copiedReferenceImagePath;
            }
            OpenVisionRecipeLlmDraftReview review = llmDraftReviewOwner.Build(
                NormalizeRecipeName(selectedRecipeName),
                pipeline);
            LlmXmlDraftReviewReport = review.ImportReviewText;
            LlmXmlDraftDiffReport = review.DiffReviewText;
            VisionPipelineStorage.Save(recipeName, pipeline);
            if (activate) { VisionPipelineStorage.SaveActivePipelineName(recipeName, pipeline.Name); }
            LlmXmlDraftValidationReport = validationReport;
            LlmXmlDraftDependencyReport = dependencyReport;
            StatusText = (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.ImportLlmXmlDraft.ImportedLLMXMLDraft") + " ") + pipeline.Name;
            if (activate)
            {
                RefreshPipelineOptions(pipeline.Name); RefreshOptions(); refreshAfterSwitch();
            }
            else
            {
                RefreshPipelineOptions(selectedPipelineOption?.PipelineName, preserveSelectedOption: true);
                if (string.Equals(RecipeManagerSelectedRecipeName, recipeName, StringComparison.OrdinalIgnoreCase)) { RefreshRecipeManagerSelectedSummary(); }
                RefreshRecipeManagerLibraryDetails();
            }
            return true;
        }

        private void UseSelectedSampleReference()
        {
            if (SelectedSampleOption?.Sample == null || string.IsNullOrWhiteSpace(SelectedSampleOption.Sample.ImageFullPath))
            {
                StatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.UseSelectedSampleReference.NoSelectedSampleImageIs");
                return;
            }

            LlmReferenceImagePath = SelectedSampleOption.Sample.ImageFullPath;
            StatusText = (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.UseSelectedSampleReference.ReferenceImageSetFromSample") + " ") + SelectedSampleOption.Sample.SampleName;
        }

        private bool ValidateLlmXmlDraftText(bool copyDependencies)
        {
            bool ok = TryBuildLlmDraftPipeline(copyDependencies, out VisionPipeline pipeline, out string validationReport, out string dependencyReport);
            if (loadedReviewBundleInspection != null)
            {
                validationReport = loadedReviewBundleInspection.IntegrityReport
                    + Environment.NewLine
                    + Environment.NewLine
                    + validationReport;
                dependencyReport = loadedReviewBundleInspection.PathReport
                    + Environment.NewLine
                    + Environment.NewLine
                    + dependencyReport;
            }

            LlmXmlDraftValidationReport = validationReport;
            LlmXmlDraftDependencyReport = dependencyReport;
            OpenVisionRecipeLlmDraftReview review = ok
                ? llmDraftReviewOwner.Build(NormalizeRecipeName(selectedRecipeName), pipeline)
                : null;
            LlmXmlDraftReviewReport = review?.ImportReviewText
                ?? OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.ImportLlmXmlDraft.DraftReviewSkippedValidationFailed");
            LlmXmlDraftDiffReport = review?.DiffReviewText
                ?? OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.ImportLlmXmlDraft.DiffReviewSkippedValidationFailed");
            llmXmlDraftImportReady = ok;
            validatedLlmDraftName = ok ? pipeline.Name : string.Empty;
            llmDraftReviewRows = review?.Steps ?? Array.Empty<KeyValuePair<OpenVisionRecipePipelineStepPreview, string>>();
            OnPropertyChanged(nameof(LlmDraftReviewRows)); OnPropertyChanged(nameof(IsLlmXmlDraftReady));
            StatusText = ok ? OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.ValidateLlmXmlDraftText.LLMXMLDraftValidationOK") : OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.ValidateLlmXmlDraftText.LLMXMLDraftValidationNG");
            RefreshCommandState();
            return ok;
        }

        private bool TryBuildLlmDraftPipeline(
            bool copyDependencies,
            out VisionPipeline pipeline,
            out string validationReport,
            out string dependencyReport)
        {
            OpenVisionRecipeLlmDraftValidationResult result =
                OpenVisionRecipeLlmDraftValidationService.Validate(
                    new OpenVisionRecipeLlmDraftValidationRequest(
                        LlmXmlDraftText,
                        NormalizeRecipeName(selectedRecipeName),
                        SelectedLlmToolTemplate,
                        LlmReferenceImagePath,
                        loadedReviewBundleInspection == null,
                        loadedReviewBundleInspection,
                        copyDependencies,
                        OpenVisionRecipeLlmIntent.IsPinArrayGapTemplate(SelectedLlmToolTemplate)
                            ? CreatePinArrayGapIntentValidationContext()
                            : null,
                        OpenVisionRecipeLlmIntent.IsDarkBandGapTemplate(SelectedLlmToolTemplate)
                            ? new OpenVisionRecipeDarkBandGapIntentValidationContext(DarkBandGapIntentRoiText)
                            : null,
                        OpenVisionRecipeLlmIntent.IsHybridRelativeRoiGapTemplate(SelectedLlmToolTemplate)
                            ? CreateHybridRelativeRoiIntentValidationContext()
                            : null,
                        OpenVisionRecipeLlmIntent.IsLocatorRelativeBlobTemplate(SelectedLlmToolTemplate)
                            ? CreateLocatorRelativeBlobIntentValidationContext()
                            : null));

            pipeline = result.Pipeline;
            validationReport = result.ValidationReport;
            dependencyReport = result.DependencyReport;
            LlmXmlDraftDependencyRows = result.DependencyRows;
            return result.Success;
        }

        private OpenVisionRecipePinArrayGapIntentValidationContext CreatePinArrayGapIntentValidationContext()
        {
            int sourceWidth = 0;
            int sourceHeight = 0;
            string sourceImagePath = ResolvePinGapRoiSuggestionImagePath();
            if (!string.IsNullOrWhiteSpace(sourceImagePath))
            {
                try
                {
                    (int width, int height) = OpenVisionBitmapImagePreviewFactory.ReadPixelSize(sourceImagePath);
                    sourceWidth = width;
                    sourceHeight = height;
                }
                catch
                {
                    sourceWidth = 0;
                    sourceHeight = 0;
                }
            }

            return new OpenVisionRecipePinArrayGapIntentValidationContext(
                PinArrayGapRoiText,
                PinArrayGapPolarityText,
                PinArrayGapMeasurementText,
                PinArrayGapRangeMaxText,
                PinArrayGapDarkThresholdText,
                PinArrayGapMinDarkCoverageRatioText,
                PinArrayGapMinPinWidthText,
                PinArrayGapMaxPinBreakWidthText,
                PinArrayGapMinGapWidthText,
                sourceWidth,
                sourceHeight);
        }

        private OpenVisionRecipeHybridRelativeRoiIntentValidationContext CreateHybridRelativeRoiIntentValidationContext()
        {
            return new OpenVisionRecipeHybridRelativeRoiIntentValidationContext(
                LlmReferenceImagePath,
                MatchingIntentSearchRoiText,
                HybridRelativeRoiText,
                HybridReferencePoseText,
                MatchingIntentScoreMinText,
                HybridScoreMarginText,
                HybridAngleMinimumText,
                HybridAngleMaximumText,
                HybridScaleRatioMinimumText,
                HybridScaleRatioMaximumText,
                HybridMinimumValidPixelRatioText);
        }

        private OpenVisionRecipeLocatorRelativeBlobIntentValidationContext CreateLocatorRelativeBlobIntentValidationContext()
        {
            return new OpenVisionRecipeLocatorRelativeBlobIntentValidationContext(
                LlmReferenceImagePath,
                MatchingIntentSearchRoiText,
                HybridRelativeRoiText,
                HybridReferencePoseText,
                MatchingIntentScoreMinText,
                HybridScoreMarginText,
                HybridAngleMinimumText,
                HybridAngleMaximumText,
                HybridScaleRatioMinimumText,
                HybridScaleRatioMaximumText,
                HybridMinimumValidPixelRatioText,
                BlobCountIntentThresholdText,
                BlobCountIntentMinAreaText,
                BlobCountIntentMaxAreaText,
                ResolveLocatorRelativeBlobExpectedCountText());
        }

        private void SetLlmXmlDraftDependencyPlaceholder(string action)
        {
            LlmXmlDraftDependencyRows = new[]
            {
                new OpenVisionRecipeDependencyReviewRow(
                    OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.SetLlmXmlDraftDependencyPlaceholder.Waiting"),
                    "-",
                    "-",
                    "-",
                    action)
            };
        }

        private bool CanUseLlmXmlDraft()
        {
            return CanUseSelectedRecipe()
                && !string.IsNullOrWhiteSpace(LlmXmlDraftText);
        }

        private bool CanImportLlmXmlDraft()
        {
            if (!CanUseLlmXmlDraft() || !llmXmlDraftImportReady)
            {
                return false;
            }

            return !OpenVisionRecipeLlmIntent.IsLocatorRelativeBlobTemplate(SelectedLlmToolTemplate)
                || (loadedLocatorEvidencePacket != null
                    && loadedLocatorEvidenceReviewDecision != null
                    && string.Equals(
                        loadedLocatorEvidenceReviewDecision.Decision,
                        OpenVisionRecipeLocatorRelativeBlobReviewDecision.Approved,
                        StringComparison.Ordinal)
                    && !string.IsNullOrWhiteSpace(loadedLocatorEvidenceReviewDecisionPath));
        }


        #endregion


        #region Pipeline XML and review bundle exchange

        private void ImportBrowsedPipelineXml()
        {
            string recipeName = RecipeManagerSelectedRecipeName;
            string path = selectImportPipelineXmlPath();
            if (string.IsNullOrWhiteSpace(path))
            {
                StatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.ImportBrowsedPipelineXml.ImportCanceled");
                return;
            }

            ImportBrowsedPipelineXmlFromPath(recipeName, path);
        }

        public bool ImportBrowsedPipelineXmlFromPath(string recipeName, string path)
        {
            if (!CanUseBrowsedRecipe()
                || !string.Equals(recipeName, RecipeManagerSelectedRecipeName, StringComparison.OrdinalIgnoreCase))
            {
                StatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.ImportBrowsedPipelineXmlFromPath.SelectTheFileOperationRecipe");
                return false;
            }

            if (IsReviewBundlePath(path))
            {
                return LoadReviewBundleForDryRun(path);
            }

            bool isCurrentMain = string.Equals(recipeName, MainRecipeName, StringComparison.OrdinalIgnoreCase);
            if (isCurrentMain && !TryLeaveSelectedStepEdit(
                OpenVisionRecipePendingEditTransitionKind.Pipeline,
                Path.GetFileNameWithoutExtension(path)))
            {
                return false;
            }

            OpenVisionRecipePipelineExchangeResult result = pipelineExchangeUseCase.Import(recipeName, path);
            OpenVisionRecipePipelineExchangeProjection projection = pipelineExchangeProjectionOwner.Project(
                OpenVisionRecipePipelineExchangeOperation.Import,
                result);
            StatusText = projection.StatusText;
            if (!projection.Succeeded)
            {
                RefreshRecipeManagerSelectedSummary();
                return false;
            }

            if (isCurrentMain)
            {
                RefreshPipelineOptions(projection.PipelineName);
            }

            RecipeManagerSelectedPipelineOptions = RecipeWorkspaceService.GetVisionPipelineNames(recipeName);
            RecipeManagerSelectedPipelineName = projection.PipelineName;
            RefreshOptions();
            EditRecipeName = recipeName;
            if (isCurrentMain)
            {
                refreshAfterSwitch();
            }

            return true;
        }

        private void ExportBrowsedPipelineXml()
        {
            string recipeName = RecipeManagerSelectedRecipeName;
            string pipelineName = RecipeManagerSelectedPipelineName;
            string path = selectExportPipelineXmlPath(SanitizePathSegment(pipelineName) + ".xml");
            if (string.IsNullOrWhiteSpace(path))
            {
                StatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.ExportBrowsedPipelineXml.ExportCanceled");
                return;
            }

            ExportBrowsedPipelineXmlToPath(recipeName, pipelineName, path);
        }

        public bool ExportBrowsedPipelineXmlToPath(string recipeName, string pipelineName, string path)
        {
            if (!CanUseBrowsedRecipe()
                || !string.Equals(recipeName, RecipeManagerSelectedRecipeName, StringComparison.OrdinalIgnoreCase)
                || !string.Equals(pipelineName, RecipeManagerSelectedPipelineName, StringComparison.OrdinalIgnoreCase)
                || !RecipeManagerSelectedPipelineOptions.Contains(pipelineName, StringComparer.OrdinalIgnoreCase))
            {
                StatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.ExportBrowsedPipelineXmlToPath.SelectTheFileOperationTarget");
                return false;
            }

            OpenVisionRecipePipelineExchangeResult result = pipelineExchangeUseCase.Export(recipeName, pipelineName, path);
            OpenVisionRecipePipelineExchangeProjection projection = pipelineExchangeProjectionOwner.Project(
                OpenVisionRecipePipelineExchangeOperation.Export,
                result);
            StatusText = projection.StatusText;
            RefreshRecipeManagerSelectedSummary();
            return projection.Succeeded;
        }

        private void ExportBrowsedReviewBundle()
        {
            string recipeName = RecipeManagerSelectedRecipeName;
            string pipelineName = RecipeManagerSelectedPipelineName;
            string path = selectExportReviewBundlePath(SanitizePathSegment(pipelineName) + ".review.zip");
            if (string.IsNullOrWhiteSpace(path))
            {
                StatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.ExportBrowsedReviewBundle.ReviewBundleExportCanceled");
                return;
            }

            ExportBrowsedReviewBundleToPath(recipeName, pipelineName, path);
        }

        public bool ExportBrowsedReviewBundleToPath(string recipeName, string pipelineName, string path)
        {
            if (!CanUseBrowsedRecipe()
                || !string.Equals(recipeName, RecipeManagerSelectedRecipeName, StringComparison.OrdinalIgnoreCase)
                || !string.Equals(pipelineName, RecipeManagerSelectedPipelineName, StringComparison.OrdinalIgnoreCase)
                || !RecipeManagerSelectedPipelineOptions.Contains(pipelineName, StringComparer.OrdinalIgnoreCase))
            {
                StatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.ExportBrowsedPipelineXmlToPath.SelectTheFileOperationTarget");
                return false;
            }

            IReadOnlyList<OpenVisionRecipeReviewReference> references = string.Equals(
                recipeName, MainRecipeName, StringComparison.OrdinalIgnoreCase)
                ? BuildRecipeReviewReferences()
                : Array.Empty<OpenVisionRecipeReviewReference>();
            OpenVisionRecipePipelineExchangeResult result = pipelineExchangeUseCase.ExportReviewBundle(
                recipeName, pipelineName, path, references);
            OpenVisionRecipePipelineExchangeProjection projection = pipelineExchangeProjectionOwner.Project(
                OpenVisionRecipePipelineExchangeOperation.ExportReviewBundle, result);
            StatusText = projection.StatusText;
            return projection.Succeeded;
        }

        private void ImportPipelineXml()
        {
            string path = selectImportPipelineXmlPath();
            if (string.IsNullOrWhiteSpace(path))
            {
                StatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.ImportBrowsedPipelineXml.ImportCanceled");
                return;
            }

            ImportPipelineXmlFromPath(path);
        }

        public bool ImportPipelineXmlFromPath(string path)
        {
            string recipeName = NormalizeRecipeName(selectedRecipeName);
            if (!CanUseSelectedRecipe())
            {
                StatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.ImportPipelineXmlFromPath.NoRecipeSelected");
                return false;
            }

            if (IsReviewBundlePath(path))
            {
                return LoadReviewBundleForDryRun(path);
            }

            if (!TryLeaveSelectedStepEdit(
                OpenVisionRecipePendingEditTransitionKind.Pipeline,
                Path.GetFileNameWithoutExtension(path)))
            {
                return false;
            }

            OpenVisionRecipePipelineExchangeResult result = pipelineExchangeUseCase.Import(recipeName, path);
            OpenVisionRecipePipelineExchangeProjection projection = pipelineExchangeProjectionOwner.Project(
                OpenVisionRecipePipelineExchangeOperation.Import,
                result);
            if (!projection.Succeeded)
            {
                StatusText = projection.StatusText;
                UpdateSelectedRecipeSummary();
                return false;
            }

            RefreshPipelineOptions(projection.PipelineName);
            StatusText = projection.StatusText;
            RefreshOptions();
            refreshAfterSwitch();
            return true;
        }

        private void ExportActivePipelineXml()
        {
            string recipeName = NormalizeRecipeName(selectedRecipeName);
            string activePipelineName = VisionPipelineStorage.LoadActivePipelineName(
                recipeName,
                VisionPipelineAppendService.DefaultPipelineName);
            string suggestedFileName = SanitizePathSegment(activePipelineName) + ".xml";
            string path = selectExportPipelineXmlPath(suggestedFileName);
            if (string.IsNullOrWhiteSpace(path))
            {
                StatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.ExportBrowsedPipelineXml.ExportCanceled");
                return;
            }

            ExportActivePipelineXmlToPath(path);
        }

        public bool ExportActivePipelineXmlToPath(string path)
        {
            string recipeName = NormalizeRecipeName(selectedRecipeName);
            if (!CanUseSelectedRecipe())
            {
                StatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.ImportPipelineXmlFromPath.NoRecipeSelected");
                return false;
            }

            string activePipelineName = VisionPipelineStorage.LoadActivePipelineName(
                recipeName,
                VisionPipelineAppendService.DefaultPipelineName);
            OpenVisionRecipePipelineExchangeResult result = pipelineExchangeUseCase.Export(
                recipeName,
                activePipelineName,
                path);
            OpenVisionRecipePipelineExchangeProjection projection = pipelineExchangeProjectionOwner.Project(
                OpenVisionRecipePipelineExchangeOperation.Export,
                result);
            if (!projection.Succeeded)
            {
                StatusText = projection.StatusText;
                UpdateSelectedRecipeSummary();
                return false;
            }

            StatusText = projection.StatusText;
            UpdateSelectedRecipeSummary();
            return true;
        }

        private void ExportActivePipelineReviewBundle()
        {
            string recipeName = NormalizeRecipeName(selectedRecipeName);
            string activePipelineName = VisionPipelineStorage.LoadActivePipelineName(
                recipeName,
                VisionPipelineAppendService.DefaultPipelineName);
            string suggestedFileName = SanitizePathSegment(activePipelineName) + ".review.zip";
            string path = selectExportReviewBundlePath(suggestedFileName);
            if (string.IsNullOrWhiteSpace(path))
            {
                StatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.ExportBrowsedReviewBundle.ReviewBundleExportCanceled");
                return;
            }

            ExportActivePipelineReviewBundleToPath(path);
        }

        public bool ExportActivePipelineReviewBundleToPath(string path)
        {
            if (!CanUseSelectedRecipe())
            {
                StatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.ImportPipelineXmlFromPath.NoRecipeSelected");
                return false;
            }

            string recipeName = NormalizeRecipeName(selectedRecipeName);
            string activePipelineName = VisionPipelineStorage.LoadActivePipelineName(
                recipeName,
                VisionPipelineAppendService.DefaultPipelineName);
            OpenVisionRecipePipelineExchangeResult result = pipelineExchangeUseCase.ExportReviewBundle(
                recipeName,
                activePipelineName,
                path,
                BuildRecipeReviewReferences());
            OpenVisionRecipePipelineExchangeProjection projection = pipelineExchangeProjectionOwner.Project(
                OpenVisionRecipePipelineExchangeOperation.ExportReviewBundle,
                result);
            if (!projection.Succeeded)
            {
                StatusText = projection.StatusText;
                return false;
            }

            StatusText = projection.StatusText;
            return true;
        }

        private IReadOnlyList<OpenVisionRecipeReviewReference> BuildRecipeReviewReferences()
        {
            List<OpenVisionRecipeReviewReference> references = new List<OpenVisionRecipeReviewReference>();
            VisionPipelineSampleCatalogItem sample = SelectedSampleOption?.Sample;
            if (sample != null)
            {
                references.Add(new OpenVisionRecipeReviewReference(
                    "SelectedSampleImage",
                    sample.SampleName,
                    sample.ImageFullPath,
                    sample.CatalogSourceId));
                references.Add(new OpenVisionRecipeReviewReference(
                    "SelectedSamplePipeline",
                    sample.SampleName,
                    sample.PipelineFullPath,
                    sample.CatalogSourceId));
                references.Add(new OpenVisionRecipeReviewReference(
                    "SelectedSampleReferenceImage",
                    sample.SampleName,
                    sample.ReferenceImageFullPath,
                    sample.CatalogSourceId));
            }

            if (!string.IsNullOrWhiteSpace(LlmReferenceImagePath))
            {
                references.Add(new OpenVisionRecipeReviewReference(
                    "LlmReferenceImage",
                    Path.GetFileName(LlmReferenceImagePath),
                    LlmReferenceImagePath,
                    "OperatorSelected"));
            }

            return references
                .Where(reference => !string.IsNullOrWhiteSpace(reference.Path))
                .ToList();
        }


        #endregion


        #region Pipeline lifecycle

        private bool CanManageBrowsedPipeline(string operation)
        {
            if (!CanExportBrowsedInspection())
            {
                return false;
            }

            return operation switch
            {
                "Activate" => RecipeManagerSelectedSummary.XmlValid
                    && !string.Equals(RecipeManagerSelectedSummary.ActivePipelineName, RecipeManagerSelectedPipelineName, StringComparison.OrdinalIgnoreCase),
                "Duplicate" => RecipeWorkspaceService.IsValidRecipeName(RecipeManagerPipelineEditName),
                "Rename" => RecipeWorkspaceService.IsValidRecipeName(RecipeManagerPipelineEditName)
                    && !RecipeManagerSelectedPipelineOptions.Contains(RecipeManagerPipelineEditName.Trim(), StringComparer.OrdinalIgnoreCase),
                "Delete" => RecipeManagerSelectedPipelineOptions.Count > 1,
                _ => false
            };
        }

        private void ManageBrowsedPipeline(string operation)
        {
            if (!CanManageBrowsedPipeline(operation))
            {
                return;
            }

            string recipeName = RecipeManagerSelectedRecipeName;
            string pipelineName = RecipeManagerSelectedPipelineName;
            string requestedName = RecipeManagerPipelineEditName.Trim();
            bool isMain = string.Equals(recipeName, MainRecipeName, StringComparison.OrdinalIgnoreCase);
            bool changesWork = isMain
                && string.Equals(pipelineName, SelectedPipelineOption?.PipelineName, StringComparison.OrdinalIgnoreCase)
                && (operation == "Rename" || operation == "Delete");
            if (operation == "Delete" && !confirmDeletePipeline(recipeName, pipelineName))
            {
                StatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.ManageBrowsedPipeline.PipelineDeleteCanceled");
                return;
            }
            if ((changesWork || (isMain && operation == "Activate"))
                && !TryLeaveSelectedStepEdit(OpenVisionRecipePendingEditTransitionKind.Pipeline, requestedName))
            {
                return;
            }

            try
            {
                OpenVisionRecipePipelineLifecycleOperation kind = Enum.Parse<OpenVisionRecipePipelineLifecycleOperation>(operation);
                OpenVisionRecipePipelineLifecycleResult result = kind switch
                {
                    OpenVisionRecipePipelineLifecycleOperation.Activate => pipelineLifecycleUseCase.Activate(recipeName, pipelineName),
                    OpenVisionRecipePipelineLifecycleOperation.Duplicate => pipelineLifecycleUseCase.Duplicate(recipeName, pipelineName, requestedName, activateCopy: false),
                    OpenVisionRecipePipelineLifecycleOperation.Rename => pipelineLifecycleUseCase.Rename(recipeName, pipelineName, requestedName),
                    _ => pipelineLifecycleUseCase.Delete(recipeName, pipelineName)
                };
                OpenVisionRecipePipelineLifecycleProjection projection = pipelineLifecycleProjectionOwner.Project(kind, result);
                StatusText = projection.StatusText;
                if (!projection.Succeeded)
                {
                    return;
                }

                RecipeManagerSelectedPipelineOptions = RecipeWorkspaceService.GetVisionPipelineNames(recipeName);
                RecipeManagerSelectedPipelineName = projection.PipelineName;
                RecipeManagerPipelineEditName = projection.PipelineName;
                RefreshRecipeManagerSelectedSummary();
                if (isMain)
                {
                    RefreshPipelineOptions(changesWork ? projection.PipelineName : SelectedPipelineOption?.PipelineName);
                    refreshAfterSwitch();
                }
                RefreshCommandState();
            }
            catch (Exception ex)
            {
                StatusText = (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.ManageBrowsedPipeline.InspectionManagementFailed") + " ") + ex.GetBaseException().Message;
            }
        }

        private void ActivateSelectedPipeline()
        {
            OpenVisionRecipePipelineOption option = SelectedPipelineOption;
            if (!CanUseSelectedPipeline())
            {
                StatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.ActivateSelectedPipeline.NoPipelineSelected");
                return;
            }

            if (!TryLeaveSelectedStepEdit(
                OpenVisionRecipePendingEditTransitionKind.Pipeline,
                option.PipelineName))
            {
                return;
            }

            string recipeName = NormalizeRecipeName(selectedRecipeName);
            OpenVisionRecipePipelineLifecycleResult result = pipelineLifecycleUseCase.Activate(recipeName, option.PipelineName);
            OpenVisionRecipePipelineLifecycleProjection projection = pipelineLifecycleProjectionOwner.Project(
                OpenVisionRecipePipelineLifecycleOperation.Activate,
                result);
            StatusText = projection.StatusText;
            RefreshPipelineOptions(projection.PipelineName);
            refreshAfterSwitch();
        }

        private void DuplicateSelectedPipeline()
        {
            OpenVisionRecipePipelineOption option = SelectedPipelineOption;
            if (!CanUseSelectedPipeline())
            {
                StatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.ActivateSelectedPipeline.NoPipelineSelected");
                return;
            }

            string recipeName = NormalizeRecipeName(selectedRecipeName);
            string requestedName = NormalizePipelineName(PipelineEditName);
            if (!TryLeaveSelectedStepEdit(
                OpenVisionRecipePendingEditTransitionKind.Pipeline,
                requestedName))
            {
                return;
            }

            OpenVisionRecipePipelineLifecycleResult result = pipelineLifecycleUseCase.Duplicate(
                recipeName,
                option.PipelineName,
                requestedName);
            OpenVisionRecipePipelineLifecycleProjection projection = pipelineLifecycleProjectionOwner.Project(
                OpenVisionRecipePipelineLifecycleOperation.Duplicate,
                result);
            if (!projection.Succeeded)
            {
                StatusText = projection.StatusText;
                RefreshPipelineOptions(option.PipelineName);
                return;
            }

            StatusText = projection.StatusText;
            RefreshPipelineOptions(projection.PipelineName);
            refreshAfterSwitch();
        }

        private void RenameSelectedPipeline()
        {
            OpenVisionRecipePipelineOption option = SelectedPipelineOption;
            if (!CanRenameSelectedPipeline())
            {
                StatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.RenameSelectedPipeline.CannotRenameThisPipeline");
                return;
            }

            string recipeName = NormalizeRecipeName(selectedRecipeName);
            string targetName = NormalizePipelineName(PipelineEditName);
            if (!TryLeaveSelectedStepEdit(
                OpenVisionRecipePendingEditTransitionKind.Pipeline,
                targetName))
            {
                return;
            }

            bool wasActive = option.IsActive;
            OpenVisionRecipePipelineLifecycleResult result = pipelineLifecycleUseCase.Rename(
                recipeName,
                option.PipelineName,
                targetName);
            OpenVisionRecipePipelineLifecycleProjection projection = pipelineLifecycleProjectionOwner.Project(
                OpenVisionRecipePipelineLifecycleOperation.Rename,
                result);
            if (!projection.Succeeded)
            {
                StatusText = projection.StatusText;
                RefreshPipelineOptions(option.PipelineName);
                return;
            }

            StatusText = projection.StatusText;
            RefreshPipelineOptions(projection.PipelineName);
            if (wasActive)
            {
                refreshAfterSwitch();
            }
        }

        private void DeleteSelectedPipeline()
        {
            OpenVisionRecipePipelineOption option = SelectedPipelineOption;
            if (!CanDeleteSelectedPipeline())
            {
                StatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.DeleteSelectedPipeline.CannotDeleteThisPipeline");
                return;
            }

            string recipeName = NormalizeRecipeName(selectedRecipeName);
            if (!confirmDeletePipeline(recipeName, option.PipelineName))
            {
                StatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.ManageBrowsedPipeline.PipelineDeleteCanceled");
                return;
            }

            if (!TryLeaveSelectedStepEdit(
                OpenVisionRecipePendingEditTransitionKind.Pipeline,
                (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.DeleteSelectedPipeline.DeletePipeline") + " ") + option.PipelineName))
            {
                return;
            }

            bool wasActive = option.IsActive;
            OpenVisionRecipePipelineLifecycleResult result = pipelineLifecycleUseCase.Delete(recipeName, option.PipelineName);
            OpenVisionRecipePipelineLifecycleProjection projection = pipelineLifecycleProjectionOwner.Project(
                OpenVisionRecipePipelineLifecycleOperation.Delete,
                result);
            if (!projection.Succeeded)
            {
                StatusText = projection.StatusText;
                RefreshPipelineOptions(option.PipelineName);
                return;
            }

            StatusText = projection.StatusText;
            RefreshPipelineOptions(projection.PipelineName);
            if (wasActive)
            {
                refreshAfterSwitch();
            }
        }

        private void DuplicatePipelineFromSample()
        {
            if (SelectedSampleOption == null)
            {
                StatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.DuplicatePipelineFromSample.SelectASamplePipelineFirst");
                return;
            }

            DuplicatePipelineFromSampleOption(SelectedSampleOption);
        }

        public bool DuplicatePipelineFromSampleOption(OpenVisionRecipeSampleOption sampleOption)
        {
            string recipeName = NormalizeRecipeName(selectedRecipeName);
            if (!CanUseSelectedRecipe())
            {
                StatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.ImportPipelineXmlFromPath.NoRecipeSelected");
                return false;
            }

            if (sampleOption == null || string.IsNullOrWhiteSpace(sampleOption.PipelinePath))
            {
                StatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.DuplicatePipelineFromSampleOption.SamplePipelineIsNotAvailable");
                return false;
            }

            if (!TryLeaveSelectedStepEdit(
                OpenVisionRecipePendingEditTransitionKind.Pipeline,
                sampleOption.SampleName))
            {
                return false;
            }

            OpenVisionRecipePipelineLifecycleResult result = pipelineLifecycleUseCase.DuplicateFromSample(
                recipeName,
                sampleOption.PipelinePath,
                sampleOption.SampleName);
            OpenVisionRecipePipelineLifecycleProjection projection = pipelineLifecycleProjectionOwner.Project(
                OpenVisionRecipePipelineLifecycleOperation.DuplicateFromSample,
                result);
            if (!projection.Succeeded)
            {
                StatusText = projection.StatusText;
                UpdateSelectedRecipeSummary();
                return false;
            }

            RefreshPipelineOptions(projection.PipelineName);
            StatusText = projection.StatusText;
            RefreshOptions();
            refreshAfterSwitch();
            return true;
        }


        #endregion


        #region Qualified snapshots

        private readonly IReadOnlyList<OpenVisionRecipeQualificationScopeOption>
            qualificationScopeOptions =
                OpenVisionRecipeQualificationScopeOption.CreateDefaults();
        private OpenVisionRecipeQualificationScopeOption
            selectedQualificationScopeOption;
        private IReadOnlyList<OpenVisionRecipeQualifiedSnapshotOption>
            qualifiedSnapshotOptions =
                Array.Empty<OpenVisionRecipeQualifiedSnapshotOption>();
        private OpenVisionRecipeQualifiedSnapshotOption
            selectedQualifiedSnapshotOption;
        private string qualificationNote = string.Empty;
        private string qualifiedSnapshotLifecycleReason = string.Empty;
        private string qualifiedSnapshotWorkingCopyName = "Qualified_Working_Copy";
        private string qualifiedSnapshotStatusText = string.Empty;

        public IReadOnlyList<OpenVisionRecipeQualificationScopeOption>
            QualificationScopeOptions => qualificationScopeOptions;

        public OpenVisionRecipeQualificationScopeOption
            SelectedQualificationScopeOption
        {
            get => selectedQualificationScopeOption;
            set
            {
                if (SetProperty(
                        ref selectedQualificationScopeOption,
                        value ?? qualificationScopeOptions.FirstOrDefault()))
                {
                    OnPropertyChanged(nameof(QualificationScopeClaimText));
                    NotifyQualifiedSnapshotContextChanged();
                }
            }
        }

        public IReadOnlyList<OpenVisionRecipeQualifiedSnapshotOption>
            QualifiedSnapshotOptions
        {
            get => qualifiedSnapshotOptions;
            private set => SetProperty(
                ref qualifiedSnapshotOptions,
                value ?? Array.Empty<OpenVisionRecipeQualifiedSnapshotOption>());
        }

        public OpenVisionRecipeQualifiedSnapshotOption
            SelectedQualifiedSnapshotOption
        {
            get => selectedQualifiedSnapshotOption;
            set
            {
                if (SetProperty(ref selectedQualifiedSnapshotOption, value))
                {
                    OnPropertyChanged(
                        nameof(SelectedQualifiedSnapshotDetailText));
                    CommandManager.InvalidateRequerySuggested();
                }
            }
        }

        public string QualificationNote
        {
            get => qualificationNote;
            set
            {
                if (SetProperty(ref qualificationNote, value ?? string.Empty))
                {
                    NotifyQualifiedSnapshotContextChanged();
                }
            }
        }

        public string QualifiedSnapshotLifecycleReason
        {
            get => qualifiedSnapshotLifecycleReason;
            set
            {
                if (SetProperty(
                        ref qualifiedSnapshotLifecycleReason,
                        value ?? string.Empty))
                {
                    CommandManager.InvalidateRequerySuggested();
                }
            }
        }

        public string QualifiedSnapshotWorkingCopyName
        {
            get => qualifiedSnapshotWorkingCopyName;
            set
            {
                if (SetProperty(
                        ref qualifiedSnapshotWorkingCopyName,
                        value ?? string.Empty))
                {
                    CommandManager.InvalidateRequerySuggested();
                }
            }
        }

        public string QualifiedSnapshotStatusText
        {
            get => string.IsNullOrWhiteSpace(qualifiedSnapshotStatusText)
                ? OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.QualifiedSnapshotStatusText.ReviewTheSelectedRunEvidence")
                : qualifiedSnapshotStatusText;
            private set => SetProperty(
                ref qualifiedSnapshotStatusText,
                value ?? string.Empty);
        }

        public string QualificationScopeClaimText =>
            SelectedQualificationScopeOption?.ClaimText
            ?? OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.QualificationScopeClaimText.SelectAQualificationScope");

        public string QualifiedSnapshotPreflightText
        {
            get
            {
                if (IsSelectedStepEditDirty)
                {
                    return OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.QualifiedSnapshotPreflightText.BlockedApplyOrDiscardThe");
                }

                VisionPipelineBatchRunSummary summary =
                    SelectedRecentBatchRunOption?.RunSummary;
                if (summary == null
                    || string.IsNullOrWhiteSpace(
                        SelectedRecentBatchRunOption?.SummaryPath))
                {
                    return OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.QualifiedSnapshotPreflightText.BlockedSelectASavedLocal");
                }

                if (!string.Equals(
                        summary.SuiteKind,
                        "LocalValidationSet",
                        StringComparison.OrdinalIgnoreCase))
                {
                    return OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.QualifiedSnapshotPreflightText.BlockedPartialOrGenericRuns");
                }

                if (SelectedValidationSetOption?.Set == null
                    || !string.Equals(
                        SelectedValidationSetOption.Set.Name,
                        summary.SuiteName,
                        StringComparison.Ordinal)
                    || SelectedValidationSetOption.Set.IsIdentityLocked
                        && !string.Equals(
                        SelectedValidationSetOption.Set.PipelineName,
                        SelectedPipelineOption?.PipelineName,
                        StringComparison.Ordinal))
                {
                    return OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.QualifiedSnapshotPreflightText.BlockedSelectTheValidationSet");
                }

                if (string.IsNullOrWhiteSpace(QualificationNote))
                {
                    return OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.QualifiedSnapshotPreflightText.BlockedEnterAnOperatorQualification");
                }

                string counts = summary.TotalCount.ToString(
                        CultureInfo.InvariantCulture)
                    + " rows | correct "
                    + summary.JudgmentCorrectCount.ToString(
                        CultureInfo.InvariantCulture)
                    + " | FA "
                    + summary.FalseAcceptCount.ToString(
                        CultureInfo.InvariantCulture)
                    + " | FR "
                    + summary.FalseRejectCount.ToString(
                        CultureInfo.InvariantCulture)
                    + " | errors "
                    + summary.ExecutionErrorCount.ToString(
                        CultureInfo.InvariantCulture);
                return (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.QualifiedSnapshotPreflightText.ReadyCreateWillExactlyReverify") + " ")
                    + counts;
            }
        }

        public string SelectedQualifiedSnapshotDetailText =>
            SelectedQualifiedSnapshotOption == null
                ? OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.SelectedQualifiedSnapshotDetailText.SelectASnapshotToShow")
                : SelectedQualifiedSnapshotOption.DetailText
                    + " | ID "
                    + SelectedQualifiedSnapshotOption.SnapshotId;

        public string QualifiedRecipeSnapshotText =>
            OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.QualifiedRecipeSnapshotText.QualifiedRecipeSnapshot");

        public string QualificationScopeText =>
            OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.QualificationScopeText.QualificationScope");

        public string QualificationNoteText =>
            OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.QualificationNoteText.OperatorNote");

        public string CreateQualifiedSnapshotText =>
            OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.CreateQualifiedSnapshotText.CreateSnapshot");

        public string VerifyQualifiedSnapshotText =>
            OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.VerifyQualifiedSnapshotText.VerifyIntegrity");

        public string OpenQualifiedSnapshotEvidenceText =>
            OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.OpenQualifiedSnapshotEvidenceText.OpenEvidence");

        public string CreateQualifiedSnapshotWorkingCopyText =>
            OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.CreateQualifiedSnapshotWorkingCopyText.WorkingCopy");

        public string SupersedeQualifiedSnapshotText =>
            OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.SupersedeQualifiedSnapshotText.Supersede");

        public string RevokeQualifiedSnapshotText =>
            OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.RevokeQualifiedSnapshotText.Revoke");

        public string RefreshQualifiedSnapshotsText =>
            OpenVisionLanguageService.T("PipelineBatch.btnRefresh.Text");

        public string QualifiedSnapshotLifecycleReasonText =>
            OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.QualifiedSnapshotLifecycleReasonText.SupersedeRevokeReason");

        public string QualifiedSnapshotWorkingCopyNameText =>
            OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.QualifiedSnapshotWorkingCopyNameText.WorkingRecipeName");

        public ICommand CreateQualifiedSnapshotCommand { get; private set; }
        public ICommand VerifyQualifiedSnapshotCommand { get; private set; }
        public ICommand OpenQualifiedSnapshotEvidenceCommand { get; private set; }
        public ICommand CreateQualifiedSnapshotWorkingCopyCommand { get; private set; }
        public ICommand SupersedeQualifiedSnapshotCommand { get; private set; }
        public ICommand RevokeQualifiedSnapshotCommand { get; private set; }
        public ICommand RefreshQualifiedSnapshotsCommand { get; private set; }

        private void InitializeQualifiedSnapshotCommands()
        {
            selectedQualificationScopeOption =
                qualificationScopeOptions.FirstOrDefault();
            CreateQualifiedSnapshotCommand = new RelayCommand(
                CreateQualifiedSnapshot,
                CanCreateQualifiedSnapshot);
            VerifyQualifiedSnapshotCommand = new RelayCommand(
                VerifyQualifiedSnapshot,
                CanUseSelectedQualifiedSnapshot);
            OpenQualifiedSnapshotEvidenceCommand = new RelayCommand(
                OpenQualifiedSnapshotEvidence,
                CanOpenQualifiedSnapshotEvidence);
            CreateQualifiedSnapshotWorkingCopyCommand = new RelayCommand(
                CreateQualifiedSnapshotWorkingCopy,
                CanCreateQualifiedSnapshotWorkingCopy);
            SupersedeQualifiedSnapshotCommand = new RelayCommand(
                SupersedeQualifiedSnapshot,
                CanSupersedeQualifiedSnapshot);
            RevokeQualifiedSnapshotCommand = new RelayCommand(
                RevokeQualifiedSnapshot,
                CanRevokeQualifiedSnapshot);
            RefreshQualifiedSnapshotsCommand = new RelayCommand(
                () => RefreshQualifiedSnapshotOptions());
        }

        private void CreateQualifiedSnapshot()
        {
            OpenVisionRecipeQualificationEvaluation evaluation =
                EvaluateQualifiedSnapshot();
            if (!evaluation.Success)
            {
                SetQualifiedSnapshotActionStatus(
                    false,
                    string.Join(" | ", evaluation.Errors));
                return;
            }

            OpenVisionRecipeQualifiedSnapshotActionResult result =
                qualifiedSnapshotController.Create(evaluation);
            SetQualifiedSnapshotActionStatus(result.Success, result.Message);
            RefreshQualifiedSnapshotOptions(result.SnapshotId);
        }

        private void SupersedeQualifiedSnapshot()
        {
            string predecessor =
                SelectedQualifiedSnapshotOption?.SnapshotId ?? string.Empty;
            string reason = QualifiedSnapshotLifecycleReason.Trim();
            if (!confirmQualifiedSnapshotLifecycle(
                    predecessor,
                    "Superseded",
                    reason))
            {
                SetQualifiedSnapshotActionStatus(
                    false,
                    OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.SupersedeQualifiedSnapshot.SupersedeWasCancelled"));
                return;
            }

            OpenVisionRecipeQualificationEvaluation evaluation =
                qualifiedSnapshotController.Evaluate(
                    NormalizeRecipeName(selectedRecipeName),
                    SelectedPipelineOption?.PipelineName ?? string.Empty,
                    SelectedRecentBatchRunOption,
                    SelectedValidationSetOption,
                    SelectedQualificationScopeOption,
                    QualificationNote,
                    IsSelectedStepEditDirty,
                    predecessor,
                    reason);
            OpenVisionRecipeQualifiedSnapshotActionResult result =
                qualifiedSnapshotController.Supersede(
                    evaluation,
                    predecessor,
                    reason);
            SetQualifiedSnapshotActionStatus(result.Success, result.Message);
            RefreshQualifiedSnapshotOptions(
                result.Success ? result.SnapshotId : predecessor);
        }

        private void RevokeQualifiedSnapshot()
        {
            string snapshotId =
                SelectedQualifiedSnapshotOption?.SnapshotId ?? string.Empty;
            string reason = QualifiedSnapshotLifecycleReason.Trim();
            if (!confirmQualifiedSnapshotLifecycle(
                    snapshotId,
                    "Revoked",
                    reason))
            {
                SetQualifiedSnapshotActionStatus(
                    false,
                    OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.RevokeQualifiedSnapshot.RevokeWasCancelled"));
                return;
            }

            OpenVisionRecipeQualifiedSnapshotActionResult result =
                qualifiedSnapshotController.Revoke(snapshotId, reason);
            SetQualifiedSnapshotActionStatus(result.Success, result.Message);
            RefreshQualifiedSnapshotOptions(snapshotId);
        }

        private void VerifyQualifiedSnapshot()
        {
            string snapshotId =
                SelectedQualifiedSnapshotOption?.SnapshotId ?? string.Empty;
            OpenVisionRecipeQualifiedSnapshotActionResult result =
                qualifiedSnapshotController.Verify(
                    snapshotId,
                    NormalizeRecipeName(selectedRecipeName),
                    SelectedPipelineOption?.PipelineName ?? string.Empty,
                    GetCurrentQualifiedSnapshotPipelinePath(),
                    SelectedValidationSetOption?.Set,
                    null);
            SetQualifiedSnapshotActionStatus(result.Success, result.Message);
            RefreshQualifiedSnapshotOptions(snapshotId);
        }

        private void OpenQualifiedSnapshotEvidence()
        {
            string snapshotId =
                SelectedQualifiedSnapshotOption?.SnapshotId ?? string.Empty;
            if (!qualifiedSnapshotController.TryGetEvidenceDirectory(
                    snapshotId,
                    out string directory,
                    out string error))
            {
                SetQualifiedSnapshotActionStatus(false, error);
                return;
            }

            bool opened = openQualifiedSnapshotEvidence(directory);
            SetQualifiedSnapshotActionStatus(
                opened,
                opened
                    ? (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.OpenQualifiedSnapshotEvidence.OpenedSnapshotEvidenceFolder") + " ")
                        + directory
                    : (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.OpenQualifiedSnapshotEvidence.CouldNotOpenSnapshotEvidence") + " ")
                        + directory);
        }

        private void CreateQualifiedSnapshotWorkingCopy()
        {
            string snapshotId =
                SelectedQualifiedSnapshotOption?.SnapshotId ?? string.Empty;
            OpenVisionRecipeQualifiedSnapshotActionResult result =
                qualifiedSnapshotController.CreateWorkingCopy(
                    snapshotId,
                    QualifiedSnapshotWorkingCopyName);
            SetQualifiedSnapshotActionStatus(result.Success, result.Message);
            if (result.Success)
            {
                RefreshOptions();
            }
        }

        private OpenVisionRecipeQualificationEvaluation
            EvaluateQualifiedSnapshot()
        {
            return qualifiedSnapshotController.Evaluate(
                NormalizeRecipeName(selectedRecipeName),
                SelectedPipelineOption?.PipelineName ?? string.Empty,
                SelectedRecentBatchRunOption,
                SelectedValidationSetOption,
                SelectedQualificationScopeOption,
                QualificationNote,
                IsSelectedStepEditDirty);
        }

        private bool CanCreateQualifiedSnapshot()
        {
            VisionPipelineBatchRunSummary summary =
                SelectedRecentBatchRunOption?.RunSummary;
            return !IsSelectedStepEditDirty
                && !executionSession.IsValidationSuiteRunning
                && summary != null
                && string.Equals(
                    summary.SuiteKind,
                    "LocalValidationSet",
                    StringComparison.OrdinalIgnoreCase)
                && SelectedValidationSetOption?.Set != null
                && string.Equals(
                    SelectedValidationSetOption.Set.Name,
                    summary.SuiteName,
                    StringComparison.Ordinal)
                && (!SelectedValidationSetOption.Set.IsIdentityLocked
                    || string.Equals(
                        SelectedValidationSetOption.Set.PipelineName,
                        SelectedPipelineOption?.PipelineName,
                        StringComparison.Ordinal))
                && !string.IsNullOrWhiteSpace(QualificationNote)
                && File.Exists(SelectedRecentBatchRunOption.SummaryPath);
        }

        private bool CanUseSelectedQualifiedSnapshot()
        {
            return SelectedQualifiedSnapshotOption != null
                && !string.IsNullOrWhiteSpace(
                    SelectedQualifiedSnapshotOption.SnapshotId);
        }

        private bool CanOpenQualifiedSnapshotEvidence()
        {
            return CanUseSelectedQualifiedSnapshot()
                && SelectedQualifiedSnapshotOption.PayloadIntegrityValid;
        }

        private bool CanCreateQualifiedSnapshotWorkingCopy()
        {
            return CanOpenQualifiedSnapshotEvidence()
                && RecipeWorkspaceService.IsValidRecipeName(
                    QualifiedSnapshotWorkingCopyName)
                && !RecipeWorkspaceService.GetRecipeNames().Contains(
                    QualifiedSnapshotWorkingCopyName.Trim(),
                    StringComparer.OrdinalIgnoreCase);
        }

        private bool CanSupersedeQualifiedSnapshot()
        {
            return CanUseSelectedQualifiedSnapshot()
                && string.Equals(
                    SelectedQualifiedSnapshotOption.LifecycleState,
                    "Qualified",
                    StringComparison.Ordinal)
                && !string.IsNullOrWhiteSpace(
                    QualifiedSnapshotLifecycleReason)
                && CanCreateQualifiedSnapshot();
        }

        private bool CanRevokeQualifiedSnapshot()
        {
            return CanUseSelectedQualifiedSnapshot()
                && string.Equals(
                    SelectedQualifiedSnapshotOption.LifecycleState,
                    "Qualified",
                    StringComparison.Ordinal)
                && !string.IsNullOrWhiteSpace(
                    QualifiedSnapshotLifecycleReason);
        }

        private void RefreshQualifiedSnapshotOptions(
            string preferredSnapshotId = "")
        {
            string preferred = string.IsNullOrWhiteSpace(preferredSnapshotId)
                ? SelectedQualifiedSnapshotOption?.SnapshotId ?? string.Empty
                : preferredSnapshotId;
            IReadOnlyList<OpenVisionRecipeQualifiedSnapshotOption> options =
                qualifiedSnapshotController.List(
                    NormalizeRecipeName(selectedRecipeName),
                    SelectedPipelineOption?.PipelineName ?? string.Empty,
                    GetCurrentQualifiedSnapshotPipelinePath(),
                    SelectedValidationSetOption?.Set);
            QualifiedSnapshotOptions = options;
            SelectedQualifiedSnapshotOption = options.FirstOrDefault(option =>
                    string.Equals(
                        option.SnapshotId,
                        preferred,
                        StringComparison.OrdinalIgnoreCase))
                ?? options.FirstOrDefault();
            OnPropertyChanged(nameof(SelectedQualifiedSnapshotDetailText));
            CommandManager.InvalidateRequerySuggested();
        }

        private string GetCurrentQualifiedSnapshotPipelinePath()
        {
            if (SelectedPipelineOption == null
                || string.IsNullOrWhiteSpace(selectedRecipeName))
            {
                return string.Empty;
            }

            try
            {
                return RecipeWorkspaceService.GetVisionPipelinePath(
                    NormalizeRecipeName(selectedRecipeName),
                    SelectedPipelineOption.PipelineName);
            }
            catch (Exception exception) when (
                exception is ArgumentException
                || exception is IOException
                || exception is InvalidOperationException)
            {
                return string.Empty;
            }
        }

        private void NotifyQualifiedSnapshotContextChanged(bool includePreflight = true)
        {
            if (includePreflight)
            {
                OnPropertyChanged(nameof(QualifiedSnapshotPreflightText));
            }
            OnPropertyChanged(nameof(QualificationScopeClaimText));
            CommandManager.InvalidateRequerySuggested();
        }

        private void SetQualifiedSnapshotActionStatus(
            bool success,
            string message)
        {
            QualifiedSnapshotStatusText =
                (success ? "OK | " : "BLOCKED | ")
                + (message ?? string.Empty);
            StatusText = QualifiedSnapshotStatusText;
        }

        internal void DiscardSelectedStepEditForQualificationTest()
        {
            ClearSelectedStepEdit();
            NotifyQualifiedSnapshotContextChanged();
            RefreshCommandState();
        }

        internal void MarkSelectedStepEditDirtyForQualificationTest()
        {
            selectedStepEditSession.MarkDirty(
                "Qualification test pending Step edit.");
            NotifyQualifiedSnapshotContextChanged();
            RefreshCommandState();
        }


        #endregion


        #region Recipe workspace lifecycle

        public bool CanUseMainValidationSets => !IsSwitchingRecipe && WorkbenchPipeline != null && !WorkbenchPipeline.IsRunning && !executionSession.IsValidationSuiteRunning;

        internal IReadOnlyList<OpenVisionRecipeValidationSetOption> GetMainValidationSets(out string error)
        {
            try
            {
                if (!OpenVisionRecipeValidationSetStorage.TryLoad(NormalizeRecipeName(currentRecipeProvider()), out OpenVisionRecipeValidationSetDocument document, out error)) { return Array.Empty<OpenVisionRecipeValidationSetOption>(); }
                return document.Sets.Select(set => new OpenVisionRecipeValidationSetOption(set)).ToArray();
            }
            catch (Exception exception) { error = exception.GetBaseException().Message; return Array.Empty<OpenVisionRecipeValidationSetOption>(); }
        }

        internal bool TrySaveMainValidationSet(string name, IReadOnlyList<OpenVisionRecipeValidationSetImage> images, out string error)
        {
            error = string.Empty;
            if (!CanUseMainValidationSets) { return false; }
            name = name?.Trim() ?? string.Empty;
            if (name.Length == 0) { error = OpenVisionLanguageService.T("Workbench.ValidationSet.NameRequired"); return false; }
            if (name.Length > 60 || name.IndexOfAny("\\/:*?\"<>|".ToCharArray()) >= 0 || name.Any(char.IsControl)) { error = OpenVisionLanguageService.T("Workbench.ValidationSet.NameInvalid"); return false; }
            if (images == null || images.Count == 0) { error = OpenVisionLanguageService.T("Workbench.ValidationSet.NoLabels"); return false; }
            try
            {
                string recipeName = NormalizeRecipeName(currentRecipeProvider());
                var owner = new OpenVisionRecipeValidationSetDocumentOwner();
                if (!owner.TryLoad(recipeName, out error)) { return false; }
                if (!owner.TryCreateSet(name)) { error = OpenVisionLanguageService.T("Workbench.ValidationSet.NameExists"); return false; }
                foreach (var group in images.GroupBy(image => image.Expected))
                {
                    if (!owner.TryAddImages(name, group.Select(image => image.Path), group.Key, string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, out int added, out int updated, out int skipped, out error) || skipped > 0 || added + updated != group.Count())
                    {
                        if (string.IsNullOrEmpty(error)) { error = OpenVisionLanguageService.T("Workbench.ValidationSet.FileRequired"); }
                        return false;
                    }
                }
                if (!owner.TryCaptureImageHashes(name, out error) || !owner.TrySave(recipeName, out error)) { return false; }
                if (string.Equals(NormalizeRecipeName(selectedRecipeName), recipeName, StringComparison.OrdinalIgnoreCase)) { RefreshValidationSetOptions(name, refreshCommandState: false); }
                if (string.Equals(RecipeManagerSelectedRecipeName, recipeName, StringComparison.OrdinalIgnoreCase)) { RefreshRecipeManagerSelectedSummary(); }
                RefreshRecipeManagerLibraryDetails();
                return true;
            }
            catch (Exception exception) { error = exception.GetBaseException().Message; return false; }
        }

        internal bool CanCreateMainPipeline => CanCreateMainRecipe(false);
        internal bool CanRenameMainPipeline => CanCreateMainRecipe(false) && SelectedPipelineOption != null;

        internal string NewMainPipelineName()
        {
            string[] names = RecipeWorkspaceService.GetVisionPipelineNames(MainRecipeName);
            int index = names.Length + 1;
            string prefix = OpenVisionLanguageService.T("Workbench.Pipeline.DefaultNamePrefix");
            string name;
            do { name = prefix + "_" + (index++).ToString(CultureInfo.InvariantCulture); } while (names.Contains(name, StringComparer.OrdinalIgnoreCase));
            return name;
        }

        internal string ValidateMainPipelineName(string requestedName, string sourceName = null)
        {
            if (string.IsNullOrWhiteSpace(requestedName)) { return "Workbench.Pipeline.NameRequired"; }
            if (requestedName.Trim().Length > 60 || !RecipeWorkspaceService.TryNormalizeStoragePathSegment(requestedName, VisionPipelineAppendService.DefaultPipelineName, "Pipeline name", out string name, out _)) { return "Workbench.Pipeline.NameInvalid"; }
            return RecipeWorkspaceService.GetVisionPipelineNames(MainRecipeName).Any(existing => !string.Equals(existing, sourceName, StringComparison.OrdinalIgnoreCase) && string.Equals(existing, name, StringComparison.OrdinalIgnoreCase)) ? "Workbench.Pipeline.NameExists" : string.Empty;
        }

        internal (bool Succeeded, bool Canceled, string Error) CreateMainPipeline(string requestedName)
        {
            if (!CanCreateMainPipeline) { return (false, false, OpenVisionLanguageService.T("Workbench.Command.ContextUnavailable")); }
            string validation = ValidateMainPipelineName(requestedName);
            if (!string.IsNullOrEmpty(validation)) { return (false, false, OpenVisionLanguageService.T(validation)); }
            if (!TryLeaveSelectedStepEdit(OpenVisionRecipePendingEditTransitionKind.Pipeline, requestedName)) { return (false, true, string.Empty); }
            validation = ValidateMainPipelineName(requestedName);
            if (!string.IsNullOrEmpty(validation)) { return (false, false, OpenVisionLanguageService.T(validation)); }
            OpenVisionRecipePipelineLifecycleResult result = pipelineLifecycleUseCase.CreateEmpty(MainRecipeName, requestedName);
            if (!result.Succeeded) { return (false, false, OpenVisionLanguageService.T("Workbench.Pipeline.CreateFailed") + " " + result.Detail); }
            SelectedPipelinePreviewStep = null;
            RefreshPipelineOptions(result.PipelineName);
            if (string.Equals(NormalizeRecipeName(RecipeManagerSelectedRecipeName), MainRecipeName, StringComparison.OrdinalIgnoreCase)) { RefreshRecipeManagerSelectedSummary(); }
            refreshAfterSwitch();
            return (string.Equals(SelectedPipelineOption?.PipelineName, result.PipelineName, StringComparison.OrdinalIgnoreCase), false, string.Empty);
        }


        internal (bool Succeeded, bool Canceled, string Error) ExportMainPipelineXml()
        {
            if (!CanRenameMainPipeline) { return (false, false, OpenVisionLanguageService.T("Workbench.Command.ContextUnavailable")); }
            string recipeName = MainRecipeName;
            string pipelineName = SelectedPipelineOption.PipelineName;
            try
            {
                string path = selectExportPipelineXmlPath(SanitizePathSegment(pipelineName) + ".xml");
                if (string.IsNullOrWhiteSpace(path) || !CanRenameMainPipeline
                    || !string.Equals(recipeName, MainRecipeName, StringComparison.OrdinalIgnoreCase)
                    || !string.Equals(pipelineName, SelectedPipelineOption?.PipelineName, StringComparison.OrdinalIgnoreCase)) { return (false, true, string.Empty); }
                OpenVisionRecipePipelineExchangeResult result = pipelineExchangeUseCase.ExportExisting(recipeName, pipelineName, path);
                StatusText = pipelineExchangeProjectionOwner.Project(OpenVisionRecipePipelineExchangeOperation.Export, result).StatusText;
                return (result.Succeeded, false, result.Detail);
            }
            catch (Exception exception) { return (false, false, exception.GetBaseException().Message); }
        }

        internal (bool Succeeded, bool Canceled, string Error) DuplicateMainPipeline()
        {
            if (!CanRenameMainPipeline) { return (false, false, OpenVisionLanguageService.T("Workbench.Pipeline.SelectionChanged")); }
            string recipeName = MainRecipeName;
            string sourceName = SelectedPipelineOption.PipelineName;
            string requestedName = sourceName + " " + OpenVisionLanguageService.T("Workbench.Recipe.CopySuffix");
            if (!TryLeaveSelectedStepEdit(OpenVisionRecipePendingEditTransitionKind.Pipeline, requestedName)) { return (false, true, string.Empty); }
            if (!CanRenameMainPipeline || !string.Equals(MainRecipeName, recipeName, StringComparison.OrdinalIgnoreCase) || !string.Equals(SelectedPipelineOption?.PipelineName, sourceName, StringComparison.OrdinalIgnoreCase)) { return (false, false, OpenVisionLanguageService.T("Workbench.Pipeline.SelectionChanged")); }
            OpenVisionRecipePipelineLifecycleResult result = pipelineLifecycleUseCase.Duplicate(recipeName, sourceName, requestedName, activateCopy: false);
            if (!result.Succeeded) { return (false, false, result.Detail); }
            RefreshPipelineOptions(sourceName);
            if (string.Equals(NormalizeRecipeName(RecipeManagerSelectedRecipeName), MainRecipeName, StringComparison.OrdinalIgnoreCase)) { RefreshRecipeManagerSelectedSummary(); }
            return (true, false, string.Empty);
        }

        internal (bool Succeeded, bool Canceled, string Error) RenameMainPipeline(string sourceName, string requestedName)
        {
            if (!CanRenameMainPipeline || !string.Equals(SelectedPipelineOption?.PipelineName, sourceName, StringComparison.OrdinalIgnoreCase)) { return (false, false, OpenVisionLanguageService.T("Workbench.Pipeline.SelectionChanged")); }
            string validation = ValidateMainPipelineName(requestedName, sourceName);
            if (!string.IsNullOrEmpty(validation)) { return (false, false, OpenVisionLanguageService.T(validation)); }
            string name = requestedName.Trim();
            if (string.Equals(sourceName, name, StringComparison.OrdinalIgnoreCase)) { return (true, false, string.Empty); }
            if (!TryLeaveSelectedStepEdit(OpenVisionRecipePendingEditTransitionKind.Pipeline, name)) { return (false, true, string.Empty); }
            validation = ValidateMainPipelineName(name, sourceName);
            if (!string.IsNullOrEmpty(validation)) { return (false, false, OpenVisionLanguageService.T(validation)); }
            OpenVisionRecipePipelineLifecycleResult result = pipelineLifecycleUseCase.Rename(MainRecipeName, sourceName, name);
            if (!result.Succeeded) { return (false, false, OpenVisionLanguageService.T("Workbench.Pipeline.RenameFailed") + " " + result.Detail); }
            SelectedPipelinePreviewStep = null;
            RefreshPipelineOptions(result.PipelineName);
            if (string.Equals(NormalizeRecipeName(RecipeManagerSelectedRecipeName), MainRecipeName, StringComparison.OrdinalIgnoreCase)) { RefreshRecipeManagerSelectedSummary(); }
            refreshAfterSwitch();
            return (string.Equals(SelectedPipelineOption?.PipelineName, result.PipelineName, StringComparison.OrdinalIgnoreCase), false, string.Empty);
        }

        public string MainRecipeDescription => recipeDescriptionProvider();
        internal bool CanCreateMainRecipe(bool saveAs) => !IsSwitchingRecipe && !isRecipeManagerDetailContextActive
            && workbenchPipeline != null && !workbenchPipeline.IsRunning && !executionSession.IsValidationSuiteRunning
            && (!saveAs || saveRuntimeRecipeCopy != null);

        internal string ValidateMainRecipe(string name, string description, string firstPipeline, bool saveAs)
            => recipeWorkspaceUseCase.ValidateWorkbenchRecipe(name, description, firstPipeline, saveAs);

        internal bool HasUnsavedExampleSource => workbenchPipeline?.IsDirty == true ||
            selectedStepEditSession.IsDirty || HasRecipeSaveFailure || workbenchPipeline?.CanCommitToolEdits?.Invoke() == false;

        internal async Task<(string ImagePath, string Error)> OpenWorkbenchExampleAsync(WorkbenchExample example)
        {
            if (!CanCreateMainRecipe(false) || HasUnsavedExampleSource)
                return (null, OpenVisionLanguageService.T("Workbench.Command.ContextUnavailable"));
            string suffix = Guid.NewGuid().ToString("N")[..8];
            string name = $"Practice_{example.Id}_{suffix}";
            string imagePath = null;
            OpenVisionRecipeWorkspaceResult result = recipeWorkspaceUseCase.CreateWorkbenchRecipe(
                name, example.Title, example.CreatePipeline(), saveRuntimeCopy: target =>
                {
                    VisionToolStorage.InitializeWorkspace(target);
                    imagePath = example.PrepareImage(target);
                    return true;
                });
            if (!result.Succeeded) return (null, result.Error);
            await CreateAndSwitchRecipeAsync(result);
            return IsMainRecipeOpenComplete(name)
                ? (imagePath, string.Empty)
                : (null, OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.CreateMainRecipeAsync.CouldNotOpenTheRecipe"));
        }

        internal async Task<(bool Succeeded, bool Canceled, string Error)> CreateMainRecipeAsync(string name, string description, string firstPipeline, bool copyCurrent, bool saveAs)
        {
            if (!CanCreateMainRecipe(saveAs)) { return (false, false, OpenVisionLanguageService.T("Workbench.Command.ContextUnavailable")); }
            string validation = ValidateMainRecipe(name, description, firstPipeline, saveAs);
            if (!string.IsNullOrEmpty(validation)) { return (false, false, OpenVisionLanguageService.T(validation)); }
            if (!saveAs && !TryLeaveSelectedStepEdit(OpenVisionRecipePendingEditTransitionKind.Recipe, name)) { return (false, true, string.Empty); }
            VisionPipeline pipeline = saveAs || copyCurrent ? workbenchPipeline.CopyWorkingPipeline() : new VisionPipeline();
            if (!saveAs) { pipeline.Name = firstPipeline.Trim(); }
            OpenVisionRecipeWorkspaceResult result = recipeWorkspaceUseCase.CreateWorkbenchRecipe(name, description, pipeline,
                saveAs ? NormalizeRecipeName(currentRecipeProvider()) : null, saveAs || copyCurrent ? saveRuntimeRecipeCopy : null);
            if (!result.Succeeded) { StatusText = OpenVisionLanguageService.T("Workbench.Recipe.SaveFailed"); return (false, false, StatusText + " " + result.Error); }
            await CreateAndSwitchRecipeAsync(result);
            bool selected = string.Equals(NormalizeRecipeName(currentRecipeProvider()), result.RecipeName, StringComparison.OrdinalIgnoreCase);
            return selected ? (true, false, string.Empty) : (false, false, OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.CreateMainRecipeAsync.CouldNotOpenTheRecipe"));
        }


        private async void CreateRecipe()
        {
            if (!TryLeaveSelectedStepEdit(
                OpenVisionRecipePendingEditTransitionKind.Recipe,
                OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.CreateRecipe.NewRecipe")))
            {
                return;
            }

            await CreateAndSwitchRecipeAsync(recipeWorkspaceUseCase.Create());
        }

        private void CreateNamedRecipe()
        {
            string requestedName = EditRecipeName?.Trim();
            if (!CanCreateNamedRecipe())
            {
                StatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.CreateNamedRecipe.CheckTheNewRecipeName");
                return;
            }

            OpenVisionRecipeWorkspaceResult result = recipeWorkspaceUseCase.Create(requestedName);
            OpenVisionRecipeWorkspaceLifecycleProjection projection =
                workspaceLifecycleProjectionOwner.Project(
                    OpenVisionRecipeWorkspaceLifecycleOperation.Create,
                    result);
            if (!result.Succeeded)
            {
                StatusText = projection.StatusText;
                return;
            }

            RefreshOptions();
            RecipeManagerSelectedRecipeName = result.RecipeName;
            StatusText = projection.StatusText;
        }

        private bool CanCreateNamedRecipe()
        {
            string requestedName = EditRecipeName?.Trim();
            return recipeWorkspaceUseCase.CanCreate(requestedName);
        }

        private void DuplicateSelectedRecipe()
        {
            string sourceName = NormalizeRecipeName(RecipeManagerSelectedRecipeName);
            string requestedName = NormalizeRecipeName(EditRecipeName);
            OpenVisionRecipeWorkspaceResult result = recipeWorkspaceUseCase.Duplicate(sourceName, requestedName);
            OpenVisionRecipeWorkspaceLifecycleProjection projection =
                workspaceLifecycleProjectionOwner.Project(
                    OpenVisionRecipeWorkspaceLifecycleOperation.Duplicate,
                    result);
            if (!result.Succeeded)
            {
                StatusText = projection.StatusText;
                return;
            }

            RefreshOptions();
            RecipeManagerSelectedRecipeName = result.RecipeName;
            StatusText = projection.StatusText;
        }

        private bool CanDuplicateSelectedRecipe()
        {
            string selected = NormalizeRecipeName(RecipeManagerSelectedRecipeName);
            string requested = EditRecipeName?.Trim();
            return recipeWorkspaceUseCase.CanDuplicate(selected, requested, RecipeOptions);
        }

        private void RenameSelectedRecipe()
        {
            string oldName = NormalizeRecipeName(RecipeManagerSelectedRecipeName);
            string newName = NormalizeRecipeName(EditRecipeName);
            bool renamesCurrentMain = string.Equals(
                oldName,
                NormalizeRecipeName(currentRecipeProvider()),
                StringComparison.OrdinalIgnoreCase);
            if (!CanRenameSelectedRecipe())
            {
                StatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.RenameSelectedRecipe.CannotRenameThisRecipe");
                return;
            }

            if (renamesCurrentMain && !TryLeaveSelectedStepEdit(
                OpenVisionRecipePendingEditTransitionKind.Recipe,
                newName))
            {
                return;
            }

            OpenVisionRecipeWorkspaceResult result = recipeWorkspaceUseCase.Rename(oldName, newName);
            OpenVisionRecipeWorkspaceLifecycleProjection projection =
                workspaceLifecycleProjectionOwner.Project(
                    OpenVisionRecipeWorkspaceLifecycleOperation.Rename,
                    result);
            if (!result.Succeeded)
            {
                StatusText = projection.StatusText;
                return;
            }

            long openVersion = mainRecipeOpenVersion;
            if (renamesCurrentMain)
            {
                openVersion = ++mainRecipeOpenVersion;
                switchRecipe(result.RecipeName);
                refreshAfterSwitch();
            }

            RefreshOptions();
            RecipeManagerSelectedRecipeName = result.RecipeName;
            StatusText = projection.StatusText;
            if (renamesCurrentMain) { _ = ObserveMainRecipeOpenAsync(result.RecipeName, openVersion); }
        }

        private bool CanRenameSelectedRecipe()
        {
            string oldName = NormalizeRecipeName(RecipeManagerSelectedRecipeName);
            string newName = NormalizeRecipeName(EditRecipeName);
            return recipeWorkspaceUseCase.CanRename(oldName, newName, RecipeOptions);
        }

        private void DeleteSelectedRecipe()
        {
            string deletedName = NormalizeRecipeName(RecipeManagerSelectedRecipeName);
            bool deletesCurrentMain = string.Equals(
                deletedName,
                NormalizeRecipeName(currentRecipeProvider()),
                StringComparison.OrdinalIgnoreCase);
            if (!CanDeleteSelectedRecipe())
            {
                StatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.DeleteSelectedRecipe.CannotDeleteThisRecipe");
                return;
            }

            if (!confirmDeleteRecipe(deletedName))
            {
                StatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.DeleteSelectedRecipe.DeleteCanceled");
                return;
            }

            if (deletesCurrentMain && !TryLeaveSelectedStepEdit(
                OpenVisionRecipePendingEditTransitionKind.Recipe,
                (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.DeleteSelectedRecipe.DeleteRecipe") + " ") + deletedName))
            {
                return;
            }

            string fallback = RecipeOptions
                .FirstOrDefault(name => !string.Equals(name, deletedName, StringComparison.OrdinalIgnoreCase));
            fallback = NormalizeRecipeName(fallback);
            OpenVisionRecipeWorkspaceResult result = recipeWorkspaceUseCase.Delete(deletedName, fallback);
            OpenVisionRecipeWorkspaceLifecycleProjection projection =
                workspaceLifecycleProjectionOwner.Project(
                    OpenVisionRecipeWorkspaceLifecycleOperation.Delete,
                    result,
                    deletedName);
            if (!result.Succeeded)
            {
                StatusText = projection.StatusText;
                return;
            }

            long openVersion = mainRecipeOpenVersion;
            if (deletesCurrentMain)
            {
                openVersion = ++mainRecipeOpenVersion;
                switchRecipe(result.RecipeName);
                refreshAfterSwitch();
            }

            RefreshOptions();
            RecipeManagerSelectedRecipeName = result.RecipeName;
            StatusText = projection.StatusText;
            if (deletesCurrentMain) { _ = ObserveMainRecipeOpenAsync(result.RecipeName, openVersion); }
        }

        private bool CanDeleteSelectedRecipe()
        {
            string selected = NormalizeRecipeName(RecipeManagerSelectedRecipeName);
            return !string.Equals(selected, MainRecipeName, StringComparison.OrdinalIgnoreCase)
                && recipeWorkspaceUseCase.CanDelete(selected, RecipeOptions);
        }

        private async Task CreateAndSwitchRecipeAsync(OpenVisionRecipeWorkspaceResult result)
        {
            OpenVisionRecipeWorkspaceLifecycleProjection projection =
                workspaceLifecycleProjectionOwner.Project(
                    OpenVisionRecipeWorkspaceLifecycleOperation.Create,
                    result);
            if (!projection.Succeeded)
            {
                return;
            }

            try
            {
                BeginRecipeSwitchingState(result.RecipeName);
                await yieldToUi();
                long openVersion = ++mainRecipeOpenVersion;
                switchRecipe(result.RecipeName);
                RefreshAfterRecipeSwitchIfNeeded(result.RecipeName);
                await waitForRecipeSwitchCompletion();
                if (openVersion == mainRecipeOpenVersion && IsMainRecipeOpenComplete(result.RecipeName)) { MainRecipeOpened(this, result.RecipeName); }
                StatusText = projection.StatusText;
            }
            finally
            {
                IsSwitchingRecipe = false;
            }
        }

        private void SaveSelectedRecipe() => TrySaveSelectedRecipe();

        internal bool TrySaveSelectedRecipe()
        {
            if (string.IsNullOrWhiteSpace(NormalizeRecipeName(selectedRecipeName))) { return false; }
            try
            {
                // 저장 실패 표시(HasRecipeSaveFailure)만 켜면 저장 상태 툴팁(StatusText)이 비어 운영자가 이유를 알 수 없으므로 사유를 함께 남깁니다.
                if (workbenchPipeline != null && (workbenchPipeline.IsRunning || !workbenchPipeline.TryCommitPendingToolEdits()))
                {
                    HasRecipeSaveFailure = true;
                    StatusText = OpenVisionLanguageService.T(workbenchPipeline.IsRunning ? "Workbench.Save.FailedRunning" : "Workbench.Save.FailedToolSettings");
                    return false;
                }
                if (selectedStepEditSession.IsDirty && !TryApplySelectedStepParameters(prepareFullSave: true)) { HasRecipeSaveFailure = true; return false; }
                bool pipelineChanged = workbenchPipeline?.IsDirty == true;
                if (workbenchPipeline != null && !workbenchPipeline.TrySave())
                {
                    HasRecipeSaveFailure = true;
                    if (!string.IsNullOrWhiteSpace(workbenchPipeline.StatusText)) { StatusText = workbenchPipeline.StatusText; }
                    return false;
                }
                return pipelineChanged || SaveRuntimeRecipe();
            }
            catch (Exception ex)
            {
                HasRecipeSaveFailure = true;
                StatusText = string.Format(CultureInfo.CurrentCulture, OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.SaveWorkbenchPipeline.RecipeSaveFailed"),
                    NormalizeRecipeName(selectedRecipeName), ex.GetBaseException().Message);
                return false;
            }
        }

        private bool SaveRuntimeRecipe()
        {
            prepareRecipeSave();
            bool saved = saveRecipe();
            HasRecipeSaveFailure = !saved;
            StatusText = string.Format(CultureInfo.CurrentCulture,
                saved ? OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.SaveRuntimeRecipe.RecipeSaved") : OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.SaveRuntimeRecipe.RecipeSaveFailed"),
                NormalizeRecipeName(selectedRecipeName));
            if (saved)
            {
                saveActionKey = "Workbench.Action.RecipeSaved";
                OnPropertyChanged(nameof(SavedRevision));
                OnPropertyChanged(nameof(SaveActionKey));
            }
            return saved;
        }


        #endregion


        #region Validation sets

        private void CreateValidationSetFromSelectedPair()
        {
            CreateValidationSetFromSelectedPairCore();
        }

        internal bool CreateValidationSetFromSelectedPairForTest()
        {
            return CreateValidationSetFromSelectedPairCore();
        }

        private bool CreateValidationSetFromSelectedPairCore()
        {
            if (!CanCreateValidationSetFromSelectedPair())
            {
                return false;
            }

            OpenVisionRecipeCatalogPairValidationSetImportResult result =
                validationSetDocumentOwner.ImportCatalogPair(
                    SelectedSampleOption.Sample,
                    SampleOptions.Select(option => option?.Sample),
                    SelectedPipelineOption?.PipelineName);
            if (!result.Success)
            {
                ValidationSuiteStatusText = (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.CreateValidationSetFromSelectedPairCore.CatalogPairImportERROR") + " ")
                    + result.Error;
                return false;
            }

            if (!TrySaveValidationSetDocument(OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.CreateValidationSetFromSelectedPairCore.SaveCatalogPairAsValidation")))
            {
                return false;
            }

            SelectedValidationSuiteScopeOption = ValidationSuiteScopeOptions.FirstOrDefault(option =>
                string.Equals(
                    option.Key,
                    OpenVisionRecipeValidationSuiteScopeOption.LocalValidationSetKey,
                    StringComparison.OrdinalIgnoreCase));
            RefreshValidationSetOptions(result.SetName);
            NewValidationSetName = CreateUniqueValidationSetName();
            ValidationSuiteStatusText = string.Format(
                CultureInfo.CurrentCulture,
                result.Updated
                    ? OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.CreateValidationSetFromSelectedPairCore.UpdatedCatalogPairValidationSet")
                    : OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.CreateValidationSetFromSelectedPairCore.CreatedCatalogPairValidationSet"),
                result.SetName,
                result.OkCount,
                result.NgCount);
            StatusText = ValidationSuiteStatusText;
            return true;
        }

        private bool CanCreateValidationSetFromSelectedPair()
        {
            return validationSetDocumentOwner.StorageReady
                && !executionSession.IsValidationSuiteRunning
                && !executionSession.IsSampleCheckRunning
                && !executionSession.IsPairCheckRunning
                && !executionSession.IsCatalogBenchmarkRunning
                && OpenVisionRecipeCatalogPairValidationSetService.CanImport(
                    SelectedSampleOption?.Sample,
                    SampleOptions.Select(option => option?.Sample));
        }

        private void CreateValidationSet()
        {
            if (!CanCreateValidationSet())
            {
                return;
            }

            string name = NewValidationSetName.Trim();
            if (!validationSetDocumentOwner.TryCreateSet(name))
            {
                return;
            }

            if (!TrySaveValidationSetDocument(OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.CreateValidationSet.CreateValidationSet")))
            {
                return;
            }

            RefreshValidationSetOptions(name);
            NewValidationSetName = CreateUniqueValidationSetName();
            ValidationSuiteStatusText = (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.CreateValidationSet.CreatedLocalValidationSet") + " ") + name;
        }

        private bool CanCreateValidationSet()
        {
            string name = NewValidationSetName?.Trim() ?? string.Empty;
            return validationSetDocumentOwner.StorageReady
                && !executionSession.IsValidationSuiteRunning
                && OpenVisionRecipeValidationSetStorage.IsValidSetName(name)
                && !validationSetDocumentOwner.ContainsSet(name);
        }

        private void DeleteValidationSet()
        {
            OpenVisionRecipeValidationSetOption option = SelectedValidationSetOption;
            if (!CanDeleteValidationSet() || option == null || !confirmDeleteValidationSet(option.Name))
            {
                return;
            }

            if (!validationSetDocumentOwner.TryDeleteSet(option.Name))
            {
                return;
            }

            if (!TrySaveValidationSetDocument(OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.DeleteValidationSet.DeleteValidationSet")))
            {
                return;
            }

            RefreshValidationSetOptions();
            ValidationSuiteStatusText = (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.DeleteValidationSet.DeletedLocalValidationSet") + " ") + option.Name;
        }

        private bool CanDeleteValidationSet()
        {
            return validationSetDocumentOwner.StorageReady
                && !executionSession.IsValidationSuiteRunning
                && SelectedValidationSetOption != null;
        }

        private void AddValidationSetImages(string expected)
        {
            if (!CanAddValidationSetImages())
            {
                return;
            }

            try
            {
                IReadOnlyList<string> paths = selectValidationSetImagePaths(expected) ?? Array.Empty<string>();
                AddValidationSetImages(
                    expected,
                    paths,
                    ValidationSetPendingNotes,
                    ValidationSetPendingVariantId,
                    ValidationSetPendingMetricName,
                    ValidationSetPendingMetricMinimum,
                    ValidationSetPendingMetricMaximum);
            }
            catch (Exception ex)
            {
                ValidationSuiteStatusText = (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.AddValidationSetImages.ImageSelectionERROR") + " ") + ex.GetBaseException().Message;
            }
        }

        private void AddValidationSetFolder(string expected)
        {
            if (!CanAddValidationSetImages())
            {
                return;
            }

            try
            {
                string folderPath = selectValidationSetFolderPath(expected) ?? string.Empty;
                if (!string.IsNullOrWhiteSpace(folderPath))
                {
                    AddValidationSetFolder(
                        expected,
                        folderPath,
                        ValidationSetPendingNotes,
                        ValidationSetPendingVariantId,
                        ValidationSetPendingMetricName,
                        ValidationSetPendingMetricMinimum,
                        ValidationSetPendingMetricMaximum);
                }
            }
            catch (Exception ex)
            {
                ValidationSuiteStatusText = (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.AddValidationSetFolder.FolderSelectionERROR") + " ")
                    + ex.GetBaseException().Message;
            }
        }

        internal bool AddValidationSetFolderForTest(string expected, string folderPath, string notes = "")
        {
            return AddValidationSetFolder(expected, folderPath, notes, string.Empty, string.Empty, string.Empty, string.Empty);
        }

        internal bool AddValidationSetFolderForTest(
            string expected,
            string folderPath,
            string notes,
            string variantId,
            string metricName,
            string metricMinimum,
            string metricMaximum)
        {
            return AddValidationSetFolder(
                expected,
                folderPath,
                notes,
                variantId,
                metricName,
                metricMinimum,
                metricMaximum);
        }

        private bool AddValidationSetFolder(
            string expected,
            string folderPath,
            string notes,
            string variantId,
            string metricName,
            string metricMinimum,
            string metricMaximum)
        {
            if (!CanAddValidationSetImages())
            {
                return false;
            }

            if (!OpenVisionRecipeValidationSetStorage.TryGetTopLevelImagePaths(
                    folderPath,
                    out IReadOnlyList<string> paths,
                    out string error))
            {
                ValidationSuiteStatusText = OpenVisionRecipeValidationSetPresenter.BuildFolderImageRegistrationError(error);
                return false;
            }

            if (paths.Count == 0)
            {
                ValidationSuiteStatusText = OpenVisionRecipeValidationSetPresenter.BuildEmptyFolderImageRegistrationStatus();
                return false;
            }

            return AddValidationSetImages(
                expected,
                paths,
                notes,
                variantId,
                metricName,
                metricMinimum,
                metricMaximum);
        }

        internal bool AddValidationSetImagesForTest(string expected, IEnumerable<string> paths, string notes = "")
        {
            return AddValidationSetImages(expected, paths, notes, string.Empty, string.Empty, string.Empty, string.Empty);
        }

        internal bool AddValidationSetImagesForTest(
            string expected,
            IEnumerable<string> paths,
            string notes,
            string variantId,
            string metricName,
            string metricMinimum,
            string metricMaximum)
        {
            return AddValidationSetImages(
                expected,
                paths,
                notes,
                variantId,
                metricName,
                metricMinimum,
                metricMaximum);
        }

        private bool AddValidationSetImages(
            string expected,
            IEnumerable<string> paths,
            string notes,
            string variantId,
            string metricName,
            string metricMinimum,
            string metricMaximum)
        {
            OpenVisionRecipeValidationSetOption option = SelectedValidationSetOption;
            if (!CanAddValidationSetImages() || option?.Set == null)
            {
                return false;
            }

            if (!validationSetDocumentOwner.TryAddImages(
                    option.Name,
                    paths,
                    expected,
                    notes,
                    variantId,
                    metricName,
                    metricMinimum,
                    metricMaximum,
                    out int added,
                    out int updated,
                    out int skipped,
                    out string contractError))
            {
                if (!string.IsNullOrWhiteSpace(contractError))
                {
                    ValidationSuiteStatusText = (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.AddValidationSetImages.VariantContractERROR") + " ")
                        + contractError;
                    return false;
                }

                if (skipped > 0)
                {
                    ValidationSuiteStatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.AddValidationSetImages.NoSupportedExistingImagesWere");
                }

                return false;
            }

            string setName = option.Name;
            if (!TrySaveValidationSetDocument(OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.AddValidationSetImages.AddValidationImages")))
            {
                return false;
            }

            RefreshValidationSetOptions(setName);
            ValidationSuiteStatusText = OpenVisionRecipeValidationSetPresenter.BuildImageRegistrationStatus(
                expected,
                added,
                updated,
                skipped);
            return true;
        }

        private void LoadSelectedValidationVariantContract()
        {
            OpenVisionRecipeValidationSetImage image = SelectedValidationSetImageRow?.Image;
            validationSetPendingVariantId = image?.VariantId ?? string.Empty;
            validationSetPendingMetricName = image?.ExpectedMetricName ?? string.Empty;
            validationSetPendingMetricMinimum = image?.ExpectedMetricMinimum ?? string.Empty;
            validationSetPendingMetricMaximum = image?.ExpectedMetricMaximum ?? string.Empty;
            OnPropertyChanged(nameof(ValidationSetPendingVariantId));
            OnPropertyChanged(nameof(ValidationSetPendingMetricName));
            OnPropertyChanged(nameof(ValidationSetPendingMetricMinimum));
            OnPropertyChanged(nameof(ValidationSetPendingMetricMaximum));
        }

        private void ApplyValidationSetVariantContract()
        {
            OpenVisionRecipeValidationSetOption option = SelectedValidationSetOption;
            OpenVisionRecipeValidationSetImageRow row = SelectedValidationSetImageRow;
            if (!CanApplyValidationSetVariantContract()
                || option?.Set == null
                || row?.Image == null)
            {
                return;
            }

            if (!validationSetDocumentOwner.TryApplyVariantContract(
                    option.Name,
                    row.Path,
                    ValidationSetPendingVariantId,
                    ValidationSetPendingMetricName,
                    ValidationSetPendingMetricMinimum,
                    ValidationSetPendingMetricMaximum,
                    out string error))
            {
                ValidationSuiteStatusText = (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.AddValidationSetImages.VariantContractERROR") + " ") + error;
                return;
            }

            string setName = option.Name;
            string imagePath = row.Path;
            if (!TrySaveValidationSetDocument(OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.ApplyValidationSetVariantContract.ApplyValidationVariant")))
            {
                return;
            }

            RefreshValidationSetOptions(setName);
            SelectedValidationSetImageRow = ValidationSetImageRows.FirstOrDefault(item =>
                string.Equals(item.Path, imagePath, StringComparison.OrdinalIgnoreCase));
            ValidationSuiteStatusText = OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.ApplyValidationSetVariantContract.SavedTheSelectedImageVariant");
        }

        private void ResetValidationSetVariantContract()
        {
            ValidationSetPendingVariantId = string.Empty;
            ValidationSetPendingMetricName = string.Empty;
            ValidationSetPendingMetricMinimum = string.Empty;
            ValidationSetPendingMetricMaximum = string.Empty;
            ApplyValidationSetVariantContract();
        }

        private bool CanApplyValidationSetVariantContract()
        {
            return validationSetDocumentOwner.StorageReady
                && !executionSession.IsValidationSuiteRunning
                && SelectedValidationSetOption?.Set != null
                && !SelectedValidationSetOption.Set.IsIdentityLocked
                && SelectedValidationSetImageRow?.Image != null;
        }

        private bool CanAddValidationSetImages()
        {
            return validationSetDocumentOwner.StorageReady
                && !executionSession.IsValidationSuiteRunning
                && SelectedValidationSetOption?.Set != null
                && !SelectedValidationSetOption.Set.IsIdentityLocked;
        }

        private void RepairValidationSetImagePath()
        {
            OpenVisionRecipeValidationSetImageRow row = SelectedValidationSetImageRow;
            if (!CanRepairValidationSetImagePath() || row == null)
            {
                return;
            }

            try
            {
                string replacementPath = selectValidationSetReplacementImagePath(row.Path) ?? string.Empty;
                if (!string.IsNullOrWhiteSpace(replacementPath))
                {
                    RepairValidationSetImagePath(replacementPath);
                }
            }
            catch (Exception ex)
            {
                ValidationSuiteStatusText = (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.RepairValidationSetImagePath.PathRepairERROR") + " ")
                    + ex.GetBaseException().Message;
            }
        }

        internal bool RepairValidationSetImagePathForTest(string replacementPath)
        {
            return RepairValidationSetImagePath(replacementPath);
        }

        private bool RepairValidationSetImagePath(string replacementPath)
        {
            OpenVisionRecipeValidationSetOption option = SelectedValidationSetOption;
            OpenVisionRecipeValidationSetImageRow row = SelectedValidationSetImageRow;
            if (!CanRepairValidationSetImagePath() || option?.Set == null || row?.Image == null)
            {
                return false;
            }

            string missingFileName = row.FileName;
            if (!validationSetDocumentOwner.TryRepairMissingImagePath(
                    option.Name,
                    row.Path,
                    replacementPath,
                    out string repairedPath,
                    out string error))
            {
                ValidationSuiteStatusText = (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.RepairValidationSetImagePath.PathRepairERROR") + " ") + error;
                return false;
            }

            string setName = option.Name;
            if (!TrySaveValidationSetDocument(OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.RepairValidationSetImagePath.RepairValidationImagePath")))
            {
                return false;
            }

            RefreshValidationSetOptions(setName);
            ValidationSuiteStatusText = string.Format(
                CultureInfo.CurrentCulture,
                OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.RepairValidationSetImagePath.RepairedMissingImagePath"),
                missingFileName,
                Path.GetFileName(repairedPath));
            return true;
        }

        private bool CanRepairValidationSetImagePath()
        {
            return validationSetDocumentOwner.StorageReady
                && !executionSession.IsValidationSuiteRunning
                && SelectedValidationSetOption?.Set != null
                && !SelectedValidationSetOption.Set.IsIdentityLocked
                && SelectedValidationSetImageRow?.Image != null
                && SelectedValidationSetImageRow.IsMissing;
        }

        private void RemoveValidationSetImage()
        {
            OpenVisionRecipeValidationSetOption option = SelectedValidationSetOption;
            OpenVisionRecipeValidationSetImageRow row = SelectedValidationSetImageRow;
            if (!CanRemoveValidationSetImage() || option?.Set == null || row?.Image == null)
            {
                return;
            }

            if (!validationSetDocumentOwner.TryRemoveImage(option.Name, row.Path))
            {
                return;
            }

            string setName = option.Name;
            if (!TrySaveValidationSetDocument(OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.RemoveValidationSetImage.RemoveValidationImage")))
            {
                return;
            }

            RefreshValidationSetOptions(setName);
            ValidationSuiteStatusText = (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.RemoveValidationSetImage.RemovedImageFromValidationSet") + " ") + row.FileName;
        }

        private bool CanRemoveValidationSetImage()
        {
            return validationSetDocumentOwner.StorageReady
                && !executionSession.IsValidationSuiteRunning
                && SelectedValidationSetOption?.Set != null
                && !SelectedValidationSetOption.Set.IsIdentityLocked
                && SelectedValidationSetImageRow?.Image != null;
        }

        private bool TrySaveValidationSetDocument(string operation)
        {
            if (validationSetDocumentOwner.TrySave(
                NormalizeRecipeName(selectedRecipeName),
                out string error))
            {
                return true;
            }

            RefreshValidationSetOptions();
            ValidationSuiteStatusText = OpenVisionRecipeValidationSetPresenter.BuildSaveErrorStatus(operation, error);
            return false;
        }

        private void RefreshValidationSetOptions(string preferredSetName = null, bool refreshCommandState = true)
        {
            InvalidateCommandFileStateCache();
            string recipeName = NormalizeRecipeName(selectedRecipeName);
            string previousName = preferredSetName
                ?? SelectedValidationSetOption?.Name
                ?? string.Empty;
            string previousTrainName = PinArrayGapTrainValidationSetOption?.Name ?? string.Empty;
            string previousValidationName = PinArrayGapValidationValidationSetOption?.Name ?? string.Empty;
            string previousTestName = PinArrayGapTestValidationSetOption?.Name ?? string.Empty;
            string previousImagePath = SelectedValidationSetImageRow?.Path ?? string.Empty;
            bool storageReady = validationSetDocumentOwner.TryLoad(recipeName, out string error);

            if (!storageReady)
            {
                validationSetSelectionOwner.Clear();
                OnPropertyChanged(nameof(ValidationSetOptions));
                OnPropertyChanged(nameof(SelectedValidationSetOption));
                OnPropertyChanged(nameof(PinArrayGapTrainValidationSetOption));
                OnPropertyChanged(nameof(PinArrayGapValidationValidationSetOption));
                OnPropertyChanged(nameof(PinArrayGapTestValidationSetOption));
                OnPropertyChanged(nameof(ValidationSetImageRows));
                OnPropertyChanged(nameof(SelectedValidationSetImageRow));
                OnPropertyChanged(nameof(ValidationSetSelectionSummaryText));
                LoadSelectedValidationVariantContract();
                ValidationSuiteStatusText = (OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.RefreshValidationSetOptions.LocalValidationSetLoadERROR") + " ") + error;
                RefreshPinArrayGapValidationIdentityState();
                NotifyValidationSetEvidenceChanged();
                if (refreshCommandState)
                {
                    RefreshCommandState();
                }
                return;
            }

            if (string.IsNullOrWhiteSpace(previousTrainName)
                && string.IsNullOrWhiteSpace(previousValidationName)
                && string.IsNullOrWhiteSpace(previousTestName)
                && pinArrayGapValidationIdentityOwner.TryGetFrozenSelectionNames(
                    recipeName,
                    out string frozenTrainName,
                    out string frozenValidationName,
                    out string frozenTestName))
            {
                previousTrainName = frozenTrainName;
                previousValidationName = frozenValidationName;
                previousTestName = frozenTestName;
            }

            validationSetSelectionOwner.Refresh(
                previousName,
                previousTrainName,
                previousValidationName,
                previousTestName,
                previousImagePath);
            OnPropertyChanged(nameof(ValidationSetOptions));
            OnPropertyChanged(nameof(SelectedValidationSetOption));
            OnPropertyChanged(nameof(PinArrayGapTrainValidationSetOption));
            OnPropertyChanged(nameof(PinArrayGapValidationValidationSetOption));
            OnPropertyChanged(nameof(PinArrayGapTestValidationSetOption));
            OnPropertyChanged(nameof(ValidationSetImageRows));
            OnPropertyChanged(nameof(SelectedValidationSetImageRow));
            LoadSelectedValidationVariantContract();
            RefreshPinArrayGapValidationIdentityState();
            NotifyValidationSetEvidenceChanged();

            OnPropertyChanged(nameof(ValidationSetSelectionSummaryText));
            if (refreshCommandState)
            {
                RefreshCommandState();
            }
        }

        private void RefreshValidationSetImageRows()
        {
            string previousPath = SelectedValidationSetImageRow?.Path ?? string.Empty;
            validationSetSelectionOwner.RefreshImageRows(previousPath);
            OnPropertyChanged(nameof(ValidationSetImageRows));
            OnPropertyChanged(nameof(SelectedValidationSetImageRow));
            LoadSelectedValidationVariantContract();
        }

        private string CreateUniqueValidationSetName()
        {
            return validationSetDocumentOwner.CreateUniqueSetName();
        }


        #endregion
}

}
