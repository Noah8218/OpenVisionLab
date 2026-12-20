using DrawingBitmap = System.Drawing.Bitmap;
using OpenVisionLab.Pipeline.Controls;
using OpenVisionLab.Vision2D.Pipeline;
using OpenVisionLab.Vision2D.Result;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using WpfImage = System.Windows.Controls.Image;
using WpfPoint = System.Windows.Point;

namespace OpenVisionLab
{
    public partial class OpenVisionPipelineReviewView : UserControl
    {
        #region Core

        private IReadOnlyList<VisionPipelineObjectResult> objectResults = Array.Empty<VisionPipelineObjectResult>();
        private VisionPipelineStep objectMetricStep;
        private Func<VisionPipelineObjectResult, OpenCvSharp.Mat> acquireObjectMask;
        private bool objectHighlightUsesPixels;
        private VisionPipelineObjectMetricKind objectMetricKind = VisionPipelineObjectMetricKind.Area;
        private VisionPipelineObjectMetricDistribution objectMetricDistribution;
        private bool suppressObjectSelection;
        private IReadOnlyList<VisionPipelineInstanceResult> instanceResults =
            Array.Empty<VisionPipelineInstanceResult>();
        private bool suppressInstanceSelection;
        private EdgeBasedMatchingDiagnosticEvidence localizedMatcherEvidence;
        private IReadOnlyDictionary<string, double> localizedMatcherMetrics;
        private IReadOnlyList<MatchingPose> localizedMatcherPoses;
        private IReadOnlyList<VisionPipelineGeometryFeatureResult> geometryResults = Array.Empty<VisionPipelineGeometryFeatureResult>();
        private bool suppressGeometrySelection;
        private VisionPipelineCircleEvidence circleEvidence;
        private IReadOnlyList<VisionPipelineCircleSampleEvidence> circleSamples =
            Array.Empty<VisionPipelineCircleSampleEvidence>();
        private VisionToolSignalEvidence circleResidualSignal;
        private bool suppressCircleSelection;
        private bool showCircleProfile;
        private IReadOnlyList<VisionPipelineGeometryFeatureResult> scaleCalibrationPoints = Array.Empty<VisionPipelineGeometryFeatureResult>();
        private bool suppressScaleCalibrationSelection;
        private bool suppressFixtureConsumerSelection;
        private bool hasScaleCalibrationRecord;
        private string scaleCalibrationStatusKey = "PipelineReview.ScaleCalibration.Waiting";
        private object[] scaleCalibrationStatusArguments = Array.Empty<object>();
        private OpenVisionRecipeRunEvidence historicalRunEvidence;
        private readonly OpenVisionPipelineReviewLayoutController layoutController;
        private readonly OpenVisionPipelineReviewImageResourceOwner imageResources =
            new OpenVisionPipelineReviewImageResourceOwner();

        public OpenVisionPipelineReviewView()
        {
            InitializeComponent();
            layoutController = new OpenVisionPipelineReviewLayoutController(
                T,
                reviewSummaryGrid,
                reviewSummaryRow,
                reviewSummaryGapRow,
                reviewDetailHost,
                reviewDetailTabs,
                reviewDetailSplitter,
                reviewDetailGapRow,
                reviewDetailRow,
                btnReviewGuideToggle,
                btnReviewDetailsToggle,
                reviewDetailsToggleIcon,
                matcherDiagnosticTab,
                objectInspectorTab,
                circleEvidenceTab,
                btnStepFlowToggle,
                stepFlowColumn,
                stepFlowPanel,
                lblStepFlow,
                stepFlowFocusHost,
                pipelineFlowView,
                stepFlowToggleIcon);
            ViewModel = new OpenVisionPipelineReviewViewModel();
            DataContext = ViewModel;
            pipelineFlowView.StepSelected += OnPipelineFlowStepSelected;
            objectMetricPlot.SampleSelectionRequested += ObjectMetricPlot_SampleSelectionRequested;
            circleEvidencePlot.SampleSelectionRequested += CircleEvidencePlot_SampleSelectionRequested;
            cmbScaleUnit.ItemsSource = new[]
            {
                new VisionScaleCalibrationUnitOption(VisionScaleCalibrationUnit.Millimeter, "mm"),
                new VisionScaleCalibrationUnitOption(VisionScaleCalibrationUnit.Micrometer, "µm"),
                new VisionScaleCalibrationUnitOption(VisionScaleCalibrationUnit.Inch, "inch")
            };
            cmbScaleUnit.DisplayMemberPath = nameof(VisionScaleCalibrationUnitOption.DisplayText);
            cmbScaleUnit.SelectedIndex = 0;
            ApplyLocalization();
            Loaded += OnLoaded;
            SizeChanged += OnViewSizeChanged;
            btnReviewGuideToggle.Checked += OnReviewGuideToggleChanged;
            btnReviewGuideToggle.Unchecked += OnReviewGuideToggleChanged;
            btnReviewDetailsToggle.Checked += OnReviewDetailsToggleChanged;
            btnReviewDetailsToggle.Unchecked += OnReviewDetailsToggleChanged;
            btnStepFlowToggle.Checked += OnStepFlowToggleChanged;
            btnStepFlowToggle.Unchecked += OnStepFlowToggleChanged;
            Unloaded += OnUnloaded;
            layoutController.Initialize();
        }

        public event EventHandler<PipelineFlowStepSelectedEventArgs> StepSelected = delegate { };
        public event EventHandler RunReviewRequested = delegate { };
        public event EventHandler PreviousStepRequested = delegate { };
        public event EventHandler NextStepRequested = delegate { };
        public event EventHandler FirstIssueStepRequested = delegate { };
        public event EventHandler OpenPairSampleRequested = delegate { };
        public event EventHandler UseSelectedMatchingPoseRequested = delegate { };
        public event EventHandler ReturnToRecipeRequested = delegate { };
        public event EventHandler OpenSelectedToolLearnRequested = delegate { };
        public event EventHandler EditSelectedStepRequested = delegate { };
        public event EventHandler EditFixtureProducerRequested = delegate { };
        public event EventHandler EditFixtureMeasurementRequested = delegate { };
        public event EventHandler<OpenVisionPipelineReviewFixtureConsumerSelectedEventArgs> FixtureConsumerSelected = delegate { };
        public event EventHandler<VisionScaleCalibrationRequestedEventArgs> ScaleCalibrationRequested = delegate { };
        public event EventHandler<VisionScaleCalibrationApplyRequestedEventArgs> ScaleCalibrationApplyRequested = delegate { };

        public OpenVisionPipelineReviewViewModel ViewModel { get; }
        public string SelectedStepText => ViewModel.SelectedStepText;
        public string SelectedToolText => ViewModel.SelectedToolText;
        public string SelectedStatusText => ViewModel.SelectedStatusText;
        public string RecipeContextText => ViewModel.RecipeContextText;
        public string ReviewProgressText => ViewModel.ReviewProgressText;
        public string FlowSummaryText => ViewModel.FlowSummaryText;
        public string ParameterSummaryText => ViewModel.ParameterSummaryText;
        public string ValidationStatusText => ViewModel.ValidationStatusText;
        public string ValidationDetailText => ViewModel.ValidationDetailText;
        public string ResultSummaryText => ViewModel.ResultSummaryText;
        public string ResultDetailText => ViewModel.ResultDetailText;
        public string RunLogText => ViewModel.RunLogText;
        public string ReadinessSummaryText => ViewModel.ReadinessSummaryText;
        public string ReviewGuideStageText => ViewModel.ReviewGuideStageText;
        public string ReviewGuideCurrentStepText => ViewModel.ReviewGuideCurrentStepText;
        public string ReviewGuideNextActionText => ViewModel.ReviewGuideNextActionText;
        public string ReviewGuideResultDecisionText => ViewModel.ReviewGuideResultDecisionText;
        public string ReviewGuideDetailText => ViewModel.ReviewGuideDetailText;
        public string ReviewGuidePairText => ViewModel.ReviewGuidePairText;
        public string ReviewGuidePairActionText => ViewModel.ReviewGuidePairActionText;
        public string ReviewGuidePairMetricText => ViewModel.ReviewGuidePairMetricText;
        public string ReviewGuideChecklistText => ViewModel.ReviewGuideChecklistText;
        public string ReviewGuideParameterFocusText => ViewModel.ReviewGuideParameterFocusText;
        public string ReviewGuideTriageFailureText => ViewModel.ReviewGuideTriageFailureText;
        public string ReviewGuideTriageAdjustmentText => ViewModel.ReviewGuideTriageAdjustmentText;
        public string ReviewGuideTriageRerunText => ViewModel.ReviewGuideTriageRerunText;
        public bool CanOpenReviewGuidePairAction => ViewModel.CanOpenReviewGuidePairAction;
        public bool CanSelectPreviousStep => ViewModel.CanSelectPreviousStep;
        public bool CanSelectNextStep => ViewModel.CanSelectNextStep;
        public bool CanSelectFirstIssueStep => ViewModel.CanSelectFirstIssueStep;
        public bool HasInputPreview => ViewModel.HasInputPreview;
        public bool HasOutputPreview => ViewModel.HasOutputPreview;
        internal BitmapImage OutputPreviewImageForTest => ViewModel.OutputPreviewImageForTest;
        public int ObjectResultCount => objectResults.Count;
        public int SelectedObjectResultNumber => objectResultsGrid.SelectedItem is VisionPipelineObjectResult item ? item.Number : 0;
        internal string ValidationLabelTextForTest => lblState.Text;
        internal string ResultLabelTextForTest => lblTopResult.Text;
        internal string ObjectInspectorTitleForTest => objectInspectorTab.Header?.ToString() ?? string.Empty;
        internal string ObjectCandidateCountTextForTest => objectResultCountText.Text;
        internal string ObjectCandidateGuideTextForTest => txtObjectCandidateGuide.Text;
        internal int InstanceResultCountForTest => instanceResults.Count;
        internal string SelectedInstanceIdForTest =>
            instanceResultsGrid.SelectedItem is VisionPipelineInstanceResult item
                ? item.InstanceId
                : string.Empty;
        internal void SelectInstanceForTest(int index)
        {
            if (index < 0 || index >= instanceResults.Count)
            {
                return;
            }

            VisionPipelineInstanceResult item = instanceResults[index];
            instanceResultsGrid.SelectedItem = item;
            instanceResultsGrid.ScrollIntoView(item);
        }
        public bool HasObjectHighlight { get; private set; }
        public int SelectedFlowIndex => pipelineFlowView.SelectedIndex;
        public bool IsFixtureDesignerVisible => ViewModel.IsFixtureDesignerVisible;
        public string FixtureRelationshipText => ViewModel.FixtureRelationshipText;
        public string ScaleCalibrationStatusText => txtScaleCalibrationStatus.Text;
        public string ScaleCalibrationResultText => txtScaleCalibrationResult.Text;

        private void OnLanguageChanged(object sender, EventArgs e)
        {
            ApplyLocalization();
            UpdateObjectMetricSelection();
            RefreshObjectHighlightLabel();
        }

        private void OnLoaded(object sender, System.Windows.RoutedEventArgs e)
        {
            OpenVisionLanguageService.LanguageChanged -= OnLanguageChanged;
            OpenVisionLanguageService.LanguageChanged += OnLanguageChanged;
            OnLanguageChanged(this, EventArgs.Empty);
            layoutController.OnSizeChanged(ActualHeight, ActualWidth);
        }

        private void OnUnloaded(object sender, System.Windows.RoutedEventArgs e)
        {
            OpenVisionLanguageService.LanguageChanged -= OnLanguageChanged;
            // Dock/float reparents the same view. Its own toggle handlers live with the view.
            if (Dispatcher.HasShutdownStarted)
            {
                ReleaseDetachedImages();
                return;
            }
            Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, new Action(ReleaseDetachedImages));
        }

        private void ReleaseDetachedImages()
        {
            if (IsLoaded) return;
            acquireObjectMask = null;
            imageResources.Dispose();
        }

        private void ApplyLocalization()
        {
            foreach (OpenVisionLocalizationEntry entry in OpenVisionLanguageService.GetDefaultEntries("PipelineReview.")) Resources[entry.Key] = OpenVisionLanguageService.T(entry.Key);
            localizedDetailColumn0.Header = OpenVisionLanguageService.T("PipelineReview.DetailColumn.Id");
            localizedDetailColumn1.Header = OpenVisionLanguageService.T("PipelineReview.DetailColumn.State");
            localizedDetailColumn2.Header = OpenVisionLanguageService.T("PipelineReview.DetailColumn.Score");
            localizedDetailColumn3.Header = OpenVisionLanguageService.T("PipelineReview.DetailColumn.CenterX");
            localizedDetailColumn4.Header = OpenVisionLanguageService.T("PipelineReview.DetailColumn.CenterY");
            localizedDetailColumn5.Header = OpenVisionLanguageService.T("PipelineReview.DetailColumn.Angle");
            localizedDetailColumn6.Header = OpenVisionLanguageService.T("PipelineReview.DetailColumn.Scale");
            localizedDetailColumn7.Header = OpenVisionLanguageService.T("PipelineReview.DetailColumn.Mean");
            localizedDetailColumn8.Header = OpenVisionLanguageService.T("PipelineReview.DetailColumn.Valid");
            localizedDetailColumn9.Header = OpenVisionLanguageService.T("PipelineReview.DetailColumn.RejectReason");
            localizedDetailColumn10.Header = OpenVisionLanguageService.T("PipelineReview.DetailColumn.Group");
            localizedDetailColumn11.Header = OpenVisionLanguageService.T("PipelineReview.DetailColumn.Diagnostic");
            localizedDetailColumn12.Header = OpenVisionLanguageService.T("PipelineReview.DetailColumn.CurrentEvidence");
            localizedDetailColumn13.Header = OpenVisionLanguageService.T("PipelineReview.DetailColumn.Feature");
            localizedDetailColumn14.Header = OpenVisionLanguageService.T("PipelineReview.DetailColumn.Kind");
            localizedDetailColumn15.Header = OpenVisionLanguageService.T("PipelineReview.DetailColumn.Geometry");
            localizedDetailColumn16.Header = OpenVisionLanguageService.T("PipelineReview.DetailColumn.CoordinateLayer");
            localizedDetailColumn17.Header = OpenVisionLanguageService.T("PipelineReview.DetailColumn.FitEvidence");
            localizedDetailColumn18.Header = OpenVisionLanguageService.T("PipelineReview.DetailColumn.Number");
            localizedDetailColumn19.Header = OpenVisionLanguageService.T("PipelineReview.DetailColumn.Angle");
            localizedDetailColumn20.Header = OpenVisionLanguageService.T("PipelineReview.DetailColumn.State");
            localizedDetailColumn21.Header = OpenVisionLanguageService.T("PipelineReview.DetailColumn.EdgeGv");
            localizedDetailColumn22.Header = OpenVisionLanguageService.T("PipelineReview.DetailColumn.Residual");
            localizedDetailColumn23.Header = OpenVisionLanguageService.T("PipelineReview.DetailColumn.Reason");
            RefreshDetailLocalization();
            lblStepFlow.Text = OpenVisionLanguageService.T("PipelineReview.StepFlow");
            lblStep.Text = OpenVisionLanguageService.T("PipelineReview.Step");
            lblRoute.Text = OpenVisionLanguageService.T("PipelineReview.Route");
            lblState.Text = OpenVisionLanguageService.T("PipelineReview.Validation");
            lblTopResult.Text = OpenVisionLanguageService.T("PipelineReview.Result");
            lblInput.Text = OpenVisionLanguageService.T("PipelineReview.Input");
            lblOutput.Text = OpenVisionLanguageService.T("PipelineReview.Output");
            lblFlow.Text = OpenVisionLanguageService.T("PipelineReview.Flow");
            lblParameters.Text = OpenVisionLanguageService.T("PipelineReview.Parameters");
            lblValidation.Text = OpenVisionLanguageService.T("PipelineReview.Validation");
            lblResult.Text = OpenVisionLanguageService.T("PipelineReview.Result");
            lblRunLog.Text = OpenVisionLanguageService.T("PipelineReview.RunLog");
            objectInspectorTab.Header = OpenVisionLanguageService.T("PipelineReview.ObjectInspector.Title");
            objectRegionColumn.Header = OpenVisionLanguageService.T("PipelineReview.ObjectInspector.RegionColumn");
            objectStateColumn.Header = OpenVisionLanguageService.T("PipelineReview.ObjectInspector.StateColumn");
            objectAreaColumn.Header = OpenVisionLanguageService.T("PipelineReview.ObjectInspector.AreaColumn");
            objectCenterXColumn.Header = OpenVisionLanguageService.T("PipelineReview.ObjectInspector.CenterXColumn");
            objectCenterYColumn.Header = OpenVisionLanguageService.T("PipelineReview.ObjectInspector.CenterYColumn");
            objectAngleColumn.Header = OpenVisionLanguageService.T("PipelineReview.ObjectInspector.AngleColumn");
            objectRejectReasonColumn.Header = OpenVisionLanguageService.T("PipelineReview.ObjectInspector.RejectReasonColumn");
            txtObjectCandidateGuide.Text = OpenVisionLanguageService.T("PipelineReview.ObjectInspector.CandidateGuide");
            instanceInspectorTab.Header = OpenVisionLanguageService.T("PipelineReview.InstanceInspector.Title");
            geometryReviewTab.Header = OpenVisionLanguageService.T("PipelineReview.GeometryReview.Title");
            circleEvidenceTab.Header = OpenVisionLanguageService.T("PipelineReview.CircleEvidence.Title");
            matcherDiagnosticTab.Header = OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Title");
            btnCircleResidualPlot.Content = OpenVisionLanguageService.T("PipelineReview.CircleEvidence.Residuals");
            btnCircleProfilePlot.Content = OpenVisionLanguageService.T("PipelineReview.CircleEvidence.Profile");
            scaleCalibrationTab.Header = OpenVisionLanguageService.T("PipelineReview.ScaleCalibration.Title");
            stepDetailsTab.Header = OpenVisionLanguageService.T("PipelineReview.StepDetails.Title");
            fixtureDesignerTab.Header = OpenVisionLanguageService.T("PipelineReview.FixtureDesigner.Title");
            lblObjectHighlight.Text = OpenVisionLanguageService.T("PipelineReview.ObjectInspector.Highlight");
            lblInstanceHighlight.Text = OpenVisionLanguageService.T("PipelineReview.InstanceInspector.Highlight");
            lblGeometryHighlight.Text = OpenVisionLanguageService.T("PipelineReview.GeometryReview.Highlight");
            lblScaleCalibrationPreview.Text = OpenVisionLanguageService.T("PipelineReview.ScaleCalibration.Preview");
            lblScaleCalibrationInputs.Text = OpenVisionLanguageService.T("PipelineReview.ScaleCalibration.Inputs");
            lblScaleKnownDistance.Text = OpenVisionLanguageService.T("PipelineReview.ScaleCalibration.KnownDistance");
            lblScaleCalibrationResult.Text = OpenVisionLanguageService.T("PipelineReview.ScaleCalibration.Result");
            txtCalculateScaleCalibrationButton.Text = OpenVisionLanguageService.T("PipelineReview.ScaleCalibration.Calculate");
            txtApplyScaleCalibrationButton.Text = OpenVisionLanguageService.T("PipelineReview.ScaleCalibration.Apply");
            lblReadiness.Text = OpenVisionLanguageService.T("PipelineReview.Readiness.Title");
            txtReviewGuideToggle.Text = OpenVisionLanguageService.T("PipelineReview.Guide.Toggle");
            txtReviewDetailsToggle.Text = OpenVisionLanguageService.T("PipelineReview.Details.Toggle");
            txtReviewDetailsSummary.Text = OpenVisionLanguageService.T("PipelineReview.Details.Summary");
            lblReviewGuideStage.Text = OpenVisionLanguageService.T("PipelineReview.Guide.Stage");
            lblReviewGuideCurrent.Text = OpenVisionLanguageService.T("PipelineReview.Guide.Current");
            lblReviewGuideNext.Text = OpenVisionLanguageService.T("PipelineReview.Guide.Next");
            lblReviewGuideDecision.Text = OpenVisionLanguageService.T("PipelineReview.Guide.Decision");
            lblReviewGuidePair.Text = OpenVisionLanguageService.T("PipelineReview.Guide.Pair");
            lblReviewGuidePairMetric.Text = OpenVisionLanguageService.T("PipelineReview.Guide.PairMetric");
            lblReviewGuideChecklist.Text = OpenVisionLanguageService.T("PipelineReview.Guide.Checklist");
            lblReviewGuideTriageFailure.Text = OpenVisionLanguageService.T("PipelineReview.Guide.TriageFailure");
            lblReviewGuideTriageAdjustment.Text = OpenVisionLanguageService.T("PipelineReview.Guide.TriageAdjustment");
            lblReviewGuideTriageRerun.Text = OpenVisionLanguageService.T("PipelineReview.Guide.TriageRerun");
            txtPreviousStepButton.Text = OpenVisionLanguageService.T("PipelineReview.PreviousStep");
            txtNextStepButton.Text = OpenVisionLanguageService.T("PipelineReview.NextStep");
            txtFirstIssueStepButton.Text = OpenVisionLanguageService.T("PipelineReview.FirstIssueStep");
            txtOpenSelectedToolLearnButton.Text = OpenVisionLanguageService.T("PipelineReview.OpenSelectedToolLearnButton");
            txtEditSelectedStepButton.Text = OpenVisionLanguageService.T("PipelineReview.EditSelectedStepButton");
            btnPreviousStep.ToolTip = OpenVisionLanguageService.T("PipelineReview.PreviousStepToolTip");
            btnNextStep.ToolTip = OpenVisionLanguageService.T("PipelineReview.NextStepToolTip");
            btnFirstIssueStep.ToolTip = OpenVisionLanguageService.T("PipelineReview.FirstIssueStepToolTip");
            btnOpenSelectedToolLearn.ToolTip = OpenVisionLanguageService.T("PipelineReview.OpenSelectedToolLearnToolTip");
            btnEditSelectedStep.ToolTip = OpenVisionLanguageService.T("PipelineReview.EditSelectedStepToolTip");
            txtReturnToRecipeButton.Text = OpenVisionLanguageService.T("PipelineReview.ReturnToRecipe");
            btnReturnToRecipe.ToolTip = OpenVisionLanguageService.T("PipelineReview.ReturnToRecipeToolTip");
            txtUseSelectedMatchingPoseButton.Text = OpenVisionLanguageService.T("PipelineReview.FixtureTeach.Button");
            txtLegacyUseSelectedMatchingPoseButton.Text = OpenVisionLanguageService.T("PipelineReview.FixtureTeach.Button");
            btnUseSelectedMatchingPose.ToolTip = OpenVisionLanguageService.T("PipelineReview.FixtureTeach.ButtonToolTip");
            btnLegacyUseSelectedMatchingPose.ToolTip = btnUseSelectedMatchingPose.ToolTip;
            lblFixtureRelationship.Text = OpenVisionLanguageService.T("PipelineReview.FixtureDesigner.Relationship");
            lblFixtureSource.Text = OpenVisionLanguageService.T("PipelineReview.FixtureDesigner.Source");
            lblFixtureNormalized.Text = OpenVisionLanguageService.T("PipelineReview.FixtureDesigner.Normalized");
            lblFixtureState.Text = OpenVisionLanguageService.T("PipelineReview.FixtureDesigner.State");
            if (fixtureConsumerGrid.Columns.Count >= 7)
            {
                fixtureConsumerGrid.Columns[1].Header = OpenVisionLanguageService.T("PipelineReview.FixtureDesigner.Consumer");
                fixtureConsumerGrid.Columns[2].Header = OpenVisionLanguageService.T("PipelineReview.FixtureDesigner.Tool");
                fixtureConsumerGrid.Columns[3].Header = OpenVisionLanguageService.T("PipelineReview.FixtureDesigner.ReferenceRoi");
                fixtureConsumerGrid.Columns[4].Header = OpenVisionLanguageService.T("PipelineReview.FixtureDesigner.Route");
                fixtureConsumerGrid.Columns[5].Header = OpenVisionLanguageService.T("PipelineReview.FixtureDesigner.ConsumerState");
                fixtureConsumerGrid.Columns[6].Header = OpenVisionLanguageService.T("PipelineReview.FixtureDesigner.Evidence");
            }
            txtFixtureProducerEditButton.Text = OpenVisionLanguageService.T("PipelineReview.FixtureDesigner.EditProducer");
            txtFixtureMeasurementEditButton.Text = OpenVisionLanguageService.T("PipelineReview.FixtureDesigner.EditMeasurement");
            txtFixtureRunButton.Text = OpenVisionLanguageService.T("PipelineReview.RunReview");
            btnFixtureProducerEdit.ToolTip = OpenVisionLanguageService.T("PipelineReview.FixtureDesigner.EditProducerToolTip");
            btnFixtureMeasurementEdit.ToolTip = OpenVisionLanguageService.T("PipelineReview.FixtureDesigner.EditMeasurementToolTip");
            btnFixtureRun.ToolTip = OpenVisionLanguageService.T("PipelineReview.FixtureDesigner.RunToolTip");
            layoutController.UpdateReviewDetailsToggleVisuals();
            layoutController.UpdateStepFlowToggleVisuals();
            if (historicalRunEvidence != null)
            {
                ViewModel.SetHistoricalRunContext(historicalRunEvidence);
                ApplyHistoricalRunReadOnlyPresentation();
            }
        }

        private void RefreshDetailLocalization()
        {
            instanceResultCountText.Text = string.Format(CultureInfo.CurrentCulture, OpenVisionLanguageService.T("PipelineReview.InstanceInspector.CountFormat"), instanceResults.Count, instanceResults.Count(item => item.Accepted), instanceResults.Count(item => !item.Accepted));
            geometryResultCountText.Text = string.Format(CultureInfo.CurrentCulture, OpenVisionLanguageService.T("PipelineReview.GeometryReview.CountFormat"), geometryResults.Count);
            if (!hasScaleCalibrationRecord) txtScaleCalibrationResult.Text = OpenVisionLanguageService.T("PipelineReview.ScaleCalibration.NotTaught");
            if (!string.IsNullOrEmpty(scaleCalibrationStatusKey)) txtScaleCalibrationStatus.Text = string.Format(CultureInfo.CurrentCulture, OpenVisionLanguageService.T(scaleCalibrationStatusKey), scaleCalibrationStatusArguments);
            if (circleEvidence == null) circleEvidenceSummaryText.Text = OpenVisionLanguageService.T("PipelineReview.CircleEvidence.NoEvidence");
            else
            {
                circleEvidenceSummaryText.Text = OpenVisionPipelineReviewCircleEvidencePresenter.FormatSummary(circleEvidence);
                circleResidualSignal = OpenVisionPipelineReviewCircleEvidencePresenter.CreateResidualEvidence(circleEvidence, imageResources.CircleSourceImage, imageResources.ObjectResultBaseImage);
            }
            geometryResultsGrid.Items.Refresh();
            circleSamplesGrid.Items.Refresh();
            RefreshCircleEvidencePlot();
            if (imageResources.MatcherDiagnosticState == null) matcherDiagnosticSummaryText.Text = OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.NoEvidence");
            else
            {
                object selectedTab = reviewDetailTabs.SelectedItem;
                int selectedRow = matcherDiagnosticGrid.SelectedIndex;
                SetMatcherDiagnostics(true, localizedMatcherEvidence, localizedMatcherMetrics, imageResources.ObjectMetricSourceImage, localizedMatcherPoses);
                matcherDiagnosticGrid.SelectedIndex = selectedRow;
                reviewDetailTabs.SelectedItem = selectedTab;
            }
        }

        private static string T(string key, string fallbackText)
        {
            string value = OpenVisionLanguageService.T(key);
            return string.IsNullOrWhiteSpace(value) || string.Equals(value, key, StringComparison.Ordinal)
                ? fallbackText ?? string.Empty
                : value;
        }

        public void SetPipelineHeader(string pipelineName, int stepCount)
        {
            ViewModel.SetPipelineHeader(pipelineName, stepCount);
        }

        public void SetRecipeContext(string recipeName)
        {
            ViewModel.SetRecipeContext(recipeName);
        }

        public void SetReviewProgress(string progressText)
        {
            ViewModel.SetReviewProgress(progressText);
        }

        public void SetSteps(IEnumerable<PipelineFlowStepItem> steps)
        {
            pipelineFlowView.SetSteps(steps ?? Enumerable.Empty<PipelineFlowStepItem>());
        }

        public void SelectStep(int index, PipelineFlowPreviewMode mode)
        {
            pipelineFlowView.SelectStep(index, mode);
        }

        public void SetSelectedStep(
            string name,
            string toolType,
            string status,
            string inputLayer,
            Bitmap inputImage,
            string outputLayer,
            Bitmap outputImage,
            string flowSummary,
            string parameterSummary,
            string runLog)
        {
            acquireObjectMask = null;
            objectHighlightUsesPixels = false;
            RefreshObjectHighlightLabel();
            ReplaceObjectResultBaseImage(outputImage);
            ViewModel.SetSelectedStep(
                name,
                toolType,
                status,
                inputLayer,
                inputImage,
                outputLayer,
                outputImage,
                flowSummary,
                parameterSummary,
                runLog);
        }

        public void SetObjectResults(bool isSupportedTool, IEnumerable<VisionPipelineObjectResult> results)
        {
            SetObjectResults(isSupportedTool, null, results, null, null);
        }

        internal void SetObjectResults(
            bool isSupportedTool,
            VisionPipelineStep step,
            IEnumerable<VisionPipelineObjectResult> results,
            Bitmap sourceImage,
            Bitmap resultImage,
            Func<VisionPipelineObjectResult, OpenCvSharp.Mat> acquireMask = null)
        {
            acquireObjectMask = acquireMask;
            suppressObjectSelection = true;
            objectResults = (results ?? Enumerable.Empty<VisionPipelineObjectResult>()).ToList();
            objectMetricStep = step;
            objectMetricKind = VisionPipelineObjectMetricKind.Area;
            imageResources.ReplaceObjectMetricSourceImage(sourceImage);
            objectResultsGrid.ItemsSource = objectResults;
            objectInspectorTab.Visibility = isSupportedTool
                ? System.Windows.Visibility.Visible
                : System.Windows.Visibility.Collapsed;
            objectResultCountText.Text = string.Format(CultureInfo.CurrentCulture, OpenVisionLanguageService.T("PipelineReview.ObjectInspector.CountFormat"), objectResults.Count, objectResults.Count(item => item.Accepted), objectResults.Count(item => !item.Accepted));
            objectResultsGrid.SelectedItem = null;
            suppressObjectSelection = false;
            HasObjectHighlight = false;
            RefreshObjectMetricDistribution(resultImage);
            layoutController.UpdateReviewDetailRowHeight();

            if (isSupportedTool)
            {
                reviewDetailTabs.SelectedItem = objectInspectorTab;
                VisionPipelineObjectResult first = objectResults.FirstOrDefault(item => item.Accepted)
                    ?? objectResults.FirstOrDefault();
                if (first != null)
                {
                    objectResultsGrid.SelectedItem = first;
                    objectResultsGrid.ScrollIntoView(first);
                }
                else
                {
                    RestoreObjectResultPreview();
                }
            }
            else
            {
                reviewDetailTabs.SelectedItem = stepDetailsTab;
                RestoreObjectResultPreview();
            }
        }

        public void SetGeometryResults(bool isSupportedTool, IEnumerable<VisionPipelineGeometryFeatureResult> results)
        {
            suppressGeometrySelection = true;
            geometryResults = (results ?? Enumerable.Empty<VisionPipelineGeometryFeatureResult>()).ToList();
            geometryResultsGrid.ItemsSource = geometryResults;
            geometryReviewTab.Visibility = isSupportedTool
                ? System.Windows.Visibility.Visible
                : System.Windows.Visibility.Collapsed;
            geometryResultCountText.Text = string.Format(CultureInfo.CurrentCulture, OpenVisionLanguageService.T("PipelineReview.GeometryReview.CountFormat"), geometryResults.Count);
            geometryResultsGrid.SelectedItem = null;
            suppressGeometrySelection = false;

            if (isSupportedTool)
            {
                reviewDetailTabs.SelectedItem = geometryReviewTab;
                VisionPipelineGeometryFeatureResult first = geometryResults.FirstOrDefault();
                if (first != null)
                {
                    geometryResultsGrid.SelectedItem = first;
                    geometryResultsGrid.ScrollIntoView(first);
                }
                else
                {
                    RestoreObjectResultPreview();
                }
            }
        }

        public void SetInstanceResults(
            bool isSupportedTool,
            IEnumerable<VisionPipelineInstanceResult> results)
        {
            suppressInstanceSelection = true;
            instanceResults = (results ?? Enumerable.Empty<VisionPipelineInstanceResult>())
                .Select(item => item?.Clone())
                .Where(item => item != null)
                .OrderBy(item => item.Number)
                .ToList();
            instanceResultsGrid.ItemsSource = instanceResults;
            instanceInspectorTab.Visibility = isSupportedTool
                ? System.Windows.Visibility.Visible
                : System.Windows.Visibility.Collapsed;
            instanceResultCountText.Text = string.Format(CultureInfo.CurrentCulture, OpenVisionLanguageService.T("PipelineReview.InstanceInspector.CountFormat"), instanceResults.Count, instanceResults.Count(item => item.Accepted), instanceResults.Count(item => !item.Accepted));
            instanceResultsGrid.SelectedItem = null;
            suppressInstanceSelection = false;
            layoutController.UpdateReviewDetailRowHeight();

            if (isSupportedTool)
            {
                reviewDetailTabs.SelectedItem = instanceInspectorTab;
                VisionPipelineInstanceResult first =
                    instanceResults.FirstOrDefault(item => !item.Accepted)
                    ?? instanceResults.FirstOrDefault();
                if (first != null)
                {
                    instanceResultsGrid.SelectedItem = first;
                    instanceResultsGrid.ScrollIntoView(first);
                }
                else
                {
                    RestoreObjectResultPreview();
                }
            }
        }

        internal void SetCircleEvidence(
            bool isCircleGauge,
            VisionPipelineCircleEvidence evidence,
            Bitmap sourceImage,
            Bitmap resultImage)
        {
            suppressCircleSelection = true;
            circleEvidence = evidence?.Clone();
            circleSamples = circleEvidence?.Samples?.ToList()
                ?? (IReadOnlyList<VisionPipelineCircleSampleEvidence>)Array.Empty<VisionPipelineCircleSampleEvidence>();
            circleSamplesGrid.ItemsSource = circleSamples;
            circleEvidenceTab.Visibility = isCircleGauge
                ? System.Windows.Visibility.Visible
                : System.Windows.Visibility.Collapsed;
            layoutController.UpdateReviewDetailRowHeight();
            imageResources.ReplaceCircleSourceImage(sourceImage);
            circleResidualSignal = circleEvidence == null
                ? null
                : OpenVisionPipelineReviewCircleEvidencePresenter.CreateResidualEvidence(
                    circleEvidence,
                    imageResources.CircleSourceImage,
                    resultImage);
            showCircleProfile = false;
            circleEvidenceSummaryText.Text = circleEvidence != null ? OpenVisionPipelineReviewCircleEvidencePresenter.FormatSummary(circleEvidence) : OpenVisionLanguageService.T("PipelineReview.CircleEvidence.NoEvidence");
            circleEvidenceSummaryText.ToolTip = circleEvidenceSummaryText.Text;
            circleSamplesGrid.SelectedItem = null;
            suppressCircleSelection = false;

            if (!isCircleGauge)
            {
                circleEvidencePlot.SetEvidence(null);
                return;
            }

            reviewDetailTabs.SelectedItem = circleEvidenceTab;
            VisionPipelineCircleSampleEvidence first =
                circleSamples.FirstOrDefault(item => item.FitInlier)
                ?? circleSamples.FirstOrDefault(item => item.ContrastAccepted)
                ?? circleSamples.FirstOrDefault();
            if (first != null)
            {
                SelectCircleSampleInternal(first);
            }
            else
            {
                RefreshCircleEvidencePlot();
                RestoreObjectResultPreview();
            }
        }

        internal void SetMatcherDiagnostics(
            bool isEdgeBasedMatching,
            EdgeBasedMatchingDiagnosticEvidence evidence,
            IReadOnlyDictionary<string, double> metrics,
            Bitmap sourceImage,
            IReadOnlyList<MatchingPose> poses)
        {
            EdgeBasedMatchingDiagnosticEvidence currentEvidence = isEdgeBasedMatching ? evidence : null;
            bool newEvidence = !ReferenceEquals(localizedMatcherEvidence, currentEvidence);
            localizedMatcherEvidence = currentEvidence;
            localizedMatcherMetrics = localizedMatcherEvidence != null ? metrics : null;
            localizedMatcherPoses = localizedMatcherEvidence != null ? poses : null;
            imageResources.ReplaceMatcherDiagnosticState(OpenVisionPipelineReviewMatcherDiagnosticPresenter.Create(
                localizedMatcherEvidence,
                localizedMatcherMetrics,
                sourceImage,
                localizedMatcherPoses));
            matcherDiagnosticTab.Visibility = isEdgeBasedMatching
                ? System.Windows.Visibility.Visible
                : System.Windows.Visibility.Collapsed;
            matcherDiagnosticGrid.ItemsSource =
                imageResources.MatcherDiagnosticState?.Rows
                ?? (IReadOnlyList<OpenVisionPipelineReviewMatcherDiagnosticRow>)
                    Array.Empty<OpenVisionPipelineReviewMatcherDiagnosticRow>();
            ViewModel.SetMatcherDiagnosticPreviews(
                imageResources.MatcherDiagnosticState?.ModelPreview,
                imageResources.MatcherDiagnosticState?.CandidatePreview);
            matcherDiagnosticSummaryText.Text = imageResources.MatcherDiagnosticState?.SummaryText
                ?? OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.NoEvidence");
            matcherDiagnosticSummaryText.ToolTip = matcherDiagnosticSummaryText.Text;
            layoutController.UpdateReviewDetailRowHeight();

            if (isEdgeBasedMatching)
            {
                reviewDetailTabs.SelectedItem = matcherDiagnosticTab;
                if (newEvidence && matcherDiagnosticGrid.Items.Count > 0)
                {
                    matcherDiagnosticGrid.ScrollIntoView(matcherDiagnosticGrid.Items[0]);
                }
            }
        }

        private void RefreshObjectMetricDistribution(Bitmap resultImage = null)
        {
            objectMetricDistribution = OpenVisionPipelineReviewObjectDistributionPresenter.Create(
                objectMetricStep,
                objectResults,
                objectMetricKind,
                imageResources.ObjectMetricSourceImage,
                resultImage ?? imageResources.ObjectResultBaseImage);
            objectMetricPlot.SetEvidence(objectMetricDistribution?.Evidence);
            objectMetricSummaryText.Text = objectMetricDistribution?.SummaryText
                ?? OpenVisionLanguageService.T("PipelineReview.ObjectInspector.NoDistribution");
            objectMetricSummaryText.ToolTip = objectMetricSummaryText.Text;
            btnObjectMetricArea.FontWeight = objectMetricKind == VisionPipelineObjectMetricKind.Area
                ? System.Windows.FontWeights.SemiBold
                : System.Windows.FontWeights.Normal;
            btnObjectMetricWidth.FontWeight = objectMetricKind == VisionPipelineObjectMetricKind.BoundsWidth
                ? System.Windows.FontWeights.SemiBold
                : System.Windows.FontWeights.Normal;
            btnObjectMetricHeight.FontWeight = objectMetricKind == VisionPipelineObjectMetricKind.BoundsHeight
                ? System.Windows.FontWeights.SemiBold
                : System.Windows.FontWeights.Normal;
            UpdateObjectMetricSelection();
        }

        private void SelectObjectMetricKindInternal(VisionPipelineObjectMetricKind kind)
        {
            objectMetricKind = kind;
            RefreshObjectMetricDistribution();
        }

        private void UpdateObjectMetricSelection()
        {
            VisionPipelineObjectResult selected =
                objectResultsGrid?.SelectedItem as VisionPipelineObjectResult;
            objectMetricPlot.SetSelectionX(
                selected == null || objectMetricDistribution == null
                    ? (double?)null
                    : objectMetricDistribution.GetValue(selected));
            if (objectMetricDistribution != null)
            {
                string maximumText = objectMetricDistribution.MaximumIsUnbounded
                    ? "unbounded"
                    : objectMetricDistribution.MaximumValue.ToString("0.###", System.Globalization.CultureInfo.CurrentCulture);
                string selectionText = selected == null
                    ? "No object selected"
                    : selected.Accepted
                        ? $"Selected #{selected.Number} OK — accepted by current object gates"
                        : $"Selected #{selected.Number} REJECT — {selected.RejectReason}";
                string hierarchy = FormatContourSelection(selected);
                objectMetricSummaryText.Text =
                    (hierarchy.Length == 0 ? string.Empty : hierarchy + " | ")
                    + $"{objectMetricDistribution.MetricName} | "
                    + $"{objectMetricDistribution.MinimumKey} {objectMetricDistribution.MinimumValue:0.###} .. "
                    + $"{objectMetricDistribution.MaximumKey} {maximumText} | {selectionText}";
                objectMetricSummaryText.ToolTip = objectMetricSummaryText.Text;
            }
        }

        private string FormatContourSelection(VisionPipelineObjectResult selected)
        {
            if (selected?.IsHole is not bool isHole)
            {
                return string.Empty;
            }

            if (isHole)
            {
                VisionPipelineObjectResult parent = objectResults.FirstOrDefault(row => row.RegionIndex == selected.RegionIndex
                    && row.IsHole == false && string.Equals(row.CandidateId, selected.ParentCandidateId, StringComparison.Ordinal));
                if (parent != null)
                {
                    string key = parent.Accepted ? "PipelineReview.ObjectInspector.HoleParent" : "PipelineReview.ObjectInspector.HoleExcludedParent";
                    return string.Format(CultureInfo.CurrentCulture, OpenVisionLanguageService.T(key), parent.Number);
                }

                return OpenVisionLanguageService.T("PipelineReview.ObjectInspector.Hole");
            }

            return selected.NetAreaPx2 is double area && double.IsFinite(area) && area >= 0
                ? string.Format(CultureInfo.CurrentCulture, OpenVisionLanguageService.T("PipelineReview.ObjectInspector.OuterNetArea"), area)
                : OpenVisionLanguageService.T("PipelineReview.ObjectInspector.OuterContour");
        }

        private void OnViewSizeChanged(object sender, System.Windows.SizeChangedEventArgs e)
        {
            layoutController.OnSizeChanged(ActualHeight, ActualWidth);
        }

        private void OnReviewGuideToggleChanged(object sender, System.Windows.RoutedEventArgs e)
        {
            layoutController.OnReviewGuideToggleChanged();
        }

        private void OnReviewDetailsToggleChanged(object sender, System.Windows.RoutedEventArgs e)
        {
            layoutController.OnReviewDetailsToggleChanged();
        }

        private void OnStepFlowToggleChanged(object sender, System.Windows.RoutedEventArgs e)
        {
            layoutController.OnStepFlowToggleChanged();
        }

        internal bool MatcherDiagnosticTabVisibleForTest =>
            matcherDiagnosticTab.Visibility == System.Windows.Visibility.Visible;

        internal string MatcherDiagnosticStateForTest =>
            imageResources.MatcherDiagnosticState?.State ?? string.Empty;

        internal string MatcherDiagnosticEvidenceIdForTest =>
            imageResources.MatcherDiagnosticState?.EvidenceId ?? string.Empty;

        internal int MatcherDiagnosticRowCountForTest =>
            imageResources.MatcherDiagnosticState?.Rows?.Count ?? 0;

        internal int MatcherDiagnosticModelPointCountForTest =>
            imageResources.MatcherDiagnosticState?.ModelPointCount ?? 0;

        internal bool MatcherDiagnosticHasSelectedCandidateForTest =>
            imageResources.MatcherDiagnosticState?.HasSelectedCandidate == true;

        internal bool MatcherDiagnosticHasAlternativeForTest =>
            imageResources.MatcherDiagnosticState?.HasStrongestSpatialAlternative == true;

        internal int CircleEvidenceSampleCountForTest => circleSamples.Count;

        internal int SelectedCircleSampleNumberForTest =>
            (circleSamplesGrid.SelectedItem as VisionPipelineCircleSampleEvidence)?.Number ?? 0;

        internal int CircleEvidencePlotSeriesCountForTest => circleEvidencePlot.SeriesCount;

        internal bool CircleEvidenceTabVisibleForTest =>
            circleEvidenceTab.Visibility == System.Windows.Visibility.Visible;

        internal bool CircleEvidenceShowsProfileForTest => showCircleProfile;

        internal void ShowCircleResidualPlotForTest()
        {
            showCircleProfile = false;
            RefreshCircleEvidencePlot();
        }

        internal void ShowCircleProfilePlotForTest()
        {
            showCircleProfile = true;
            RefreshCircleEvidencePlot();
        }

        internal void SelectCircleSampleFromPlotForTest(double scanNumber)
        {
            circleEvidencePlot.SelectSampleForTest(scanNumber);
        }

        internal bool SelectCircleSampleAtImagePointForTest(double x, double y)
        {
            VisionPipelineCircleSampleEvidence selected = circleSamples
                .Where(item => item?.HasEdgePoint == true)
                .Select(item =>
                {
                    double dx = item.EdgeX - x;
                    double dy = item.EdgeY - y;
                    return (item, distance: Math.Sqrt(dx * dx + dy * dy));
                })
                .OrderBy(entry => entry.distance)
                .FirstOrDefault()
                .item;
            if (selected == null)
            {
                return false;
            }

            SelectCircleSampleInternal(selected);
            return true;
        }

        private void SelectCircleSampleInternal(VisionPipelineCircleSampleEvidence sample)
        {
            if (sample == null || circleSamplesGrid == null)
            {
                return;
            }

            suppressCircleSelection = true;
            circleSamplesGrid.SelectedItem = sample;
            circleSamplesGrid.ScrollIntoView(sample);
            circleSamplesGrid.UpdateLayout();
            circleSamplesGrid.ScrollIntoView(sample);
            ShowCircleSampleHighlight(sample);
            suppressCircleSelection = false;
            RefreshCircleEvidencePlot();
        }

        private void RefreshCircleEvidencePlot()
        {
            VisionPipelineCircleSampleEvidence selected =
                circleSamplesGrid.SelectedItem as VisionPipelineCircleSampleEvidence;
            VisionToolSignalEvidence signal = showCircleProfile
                ? OpenVisionPipelineReviewCircleEvidencePresenter.CreateProfileEvidence(
                    circleEvidence,
                    selected,
                    imageResources.CircleSourceImage,
                    imageResources.ObjectResultBaseImage,
                    circleResidualSignal?.SourceSha256,
                    circleResidualSignal?.ResultSha256)
                : circleResidualSignal;
            circleEvidencePlot.SetEvidence(signal);
            circleEvidencePlot.SetSelectionX(
                !showCircleProfile && selected != null ? selected.Number : null);
            circlePlotCaptionText.Text = showCircleProfile
                ? selected == null
                    ? OpenVisionLanguageService.T("PipelineReview.CircleEvidence.SelectScan")
                    : string.Format(CultureInfo.CurrentCulture, OpenVisionLanguageService.T("PipelineReview.CircleEvidence.ProfileCaptionFormat"), selected.Number, selected.AngleDeg)
                : selected == null
                    ? OpenVisionLanguageService.T("PipelineReview.CircleEvidence.ResidualGuide")
                    : string.Format(CultureInfo.CurrentCulture, OpenVisionLanguageService.T("PipelineReview.CircleEvidence.ResidualCaptionFormat"), selected.Number, OpenVisionPipelineReviewCircleEvidencePresenter.FormatState(selected.StateText), selected.ResidualText)
                        + (string.IsNullOrWhiteSpace(selected.RejectReason)
                            ? string.Empty
                            : " / " + selected.RejectReason);
            circlePlotCaptionText.ToolTip = circlePlotCaptionText.Text;
            btnCircleProfilePlot.IsEnabled = selected != null;
        }

        internal void SetScaleCalibrationState(
            IEnumerable<VisionPipelineGeometryFeatureResult> points,
            IEnumerable<VisionPipelineScaleTargetOption> targets,
            VisionPipelineScaleCalibrationRecord record,
            Bitmap coordinateImage,
            string statusText)
        {
            suppressScaleCalibrationSelection = true;
            scaleCalibrationPoints = (points ?? Enumerable.Empty<VisionPipelineGeometryFeatureResult>())
                .Where(item => item?.Kind == VisionPipelineGeometryKind.Point)
                .Select(item => item.Clone())
                .ToList();
            cmbScalePointA.ItemsSource = scaleCalibrationPoints;
            cmbScalePointB.ItemsSource = scaleCalibrationPoints;

            VisionPipelineGeometryFeatureResult pointA = scaleCalibrationPoints.FirstOrDefault(item =>
                string.Equals(item.Identity, record?.PointAIdentity, StringComparison.OrdinalIgnoreCase))
                ?? scaleCalibrationPoints.FirstOrDefault();
            VisionPipelineGeometryFeatureResult pointB = scaleCalibrationPoints.FirstOrDefault(item =>
                string.Equals(item.Identity, record?.PointBIdentity, StringComparison.OrdinalIgnoreCase))
                ?? scaleCalibrationPoints.FirstOrDefault(item => !ReferenceEquals(item, pointA));
            cmbScalePointA.SelectedItem = pointA;
            cmbScalePointB.SelectedItem = pointB;

            List<VisionPipelineScaleTargetOption> targetItems = (targets ?? Enumerable.Empty<VisionPipelineScaleTargetOption>()).ToList();
            cmbScaleTargetStep.ItemsSource = targetItems;
            cmbScaleTargetStep.SelectedItem = targetItems.FirstOrDefault(item =>
                record?.AppliedStepNames?.Contains(item.StepName, StringComparer.OrdinalIgnoreCase) == true)
                ?? targetItems.FirstOrDefault();

            hasScaleCalibrationRecord = record != null;
            if (record != null)
            {
                txtScaleKnownDistance.Text = record.KnownDistance.ToString("0.###############", System.Globalization.CultureInfo.CurrentCulture);
                cmbScaleUnit.SelectedItem = cmbScaleUnit.Items
                    .Cast<VisionScaleCalibrationUnitOption>()
                    .FirstOrDefault(item => item.Unit == record.KnownDistanceUnit);
                string shortenedHash = record.SourceImageSha256.Length > 20
                    ? $"{record.SourceImageSha256.Substring(0, 12)}...{record.SourceImageSha256.Substring(record.SourceImageSha256.Length - 8)}"
                    : record.SourceImageSha256;
                txtScaleCalibrationResult.Text = string.Format(
                    System.Globalization.CultureInfo.CurrentCulture,
                    "{0:0.######} px = {1:0.######} {2} µm {3:0.############} mm/px\n{4} / SHA-256 {5}",
                    record.PixelDistance,
                    record.KnownDistance,
                    OpenVisionPipelineReviewViewRenderService.ResolveUnitText(record.KnownDistanceUnit),
                    record.MillimetersPerPixel,
                    record.CoordinateLayer,
                    shortenedHash);
                txtScaleCalibrationResult.ToolTip = "SHA-256 " + record.SourceImageSha256;
            }
            else
            {
                txtScaleCalibrationResult.Text = OpenVisionLanguageService.T("PipelineReview.ScaleCalibration.NotTaught");
            }

            imageResources.ReplaceScaleCalibrationBaseImage(coordinateImage);
            suppressScaleCalibrationSelection = false;
            SetScaleCalibrationStatus(statusText);
            RefreshScaleCalibrationPreview();
        }

        internal void SetScaleCalibrationLocalizedStatus(string key, params object[] arguments)
        {
            SetScaleCalibrationStatus(string.Format(CultureInfo.CurrentCulture, OpenVisionLanguageService.T(key), arguments));
            scaleCalibrationStatusKey = key;
            scaleCalibrationStatusArguments = arguments;
        }

        public void SetScaleCalibrationStatus(string statusText)
        {
            scaleCalibrationStatusArguments = Array.Empty<object>();
            scaleCalibrationStatusKey = string.IsNullOrWhiteSpace(statusText) ? "PipelineReview.ScaleCalibration.Waiting" : OpenVisionLanguageService.GetEntries().FirstOrDefault(entry => entry.Key.StartsWith("PipelineReview.ScaleCalibration.", StringComparison.Ordinal) && (entry.Korean == statusText || entry.English == statusText))?.Key;
            txtScaleCalibrationStatus.Text = string.IsNullOrWhiteSpace(statusText)
                ? OpenVisionLanguageService.T("PipelineReview.ScaleCalibration.Waiting")
                : statusText.Trim();
            btnCalculateScaleCalibration.IsEnabled = scaleCalibrationPoints.Count >= 2 && imageResources.ScaleCalibrationBaseImage != null;
            btnApplyScaleCalibration.IsEnabled = hasScaleCalibrationRecord && cmbScaleTargetStep.SelectedItem != null;
        }

        internal void SelectScaleCalibrationTabForTest()
        {
            reviewDetailTabs.SelectedItem = scaleCalibrationTab;
        }

        internal bool RequestScaleCalibrationForTest(
            string pointAIdentity,
            string pointBIdentity,
            double knownDistance,
            VisionScaleCalibrationUnit unit)
        {
            cmbScalePointA.SelectedItem = scaleCalibrationPoints.FirstOrDefault(item =>
                string.Equals(item.Identity, pointAIdentity, StringComparison.OrdinalIgnoreCase));
            cmbScalePointB.SelectedItem = scaleCalibrationPoints.FirstOrDefault(item =>
                string.Equals(item.Identity, pointBIdentity, StringComparison.OrdinalIgnoreCase));
            cmbScaleUnit.SelectedItem = cmbScaleUnit.Items
                .Cast<VisionScaleCalibrationUnitOption>()
                .FirstOrDefault(item => item.Unit == unit);
            txtScaleKnownDistance.Text = knownDistance.ToString("0.###############", System.Globalization.CultureInfo.InvariantCulture);
            if (cmbScalePointA.SelectedItem == null || cmbScalePointB.SelectedItem == null)
            {
                return false;
            }

            BtnCalculateScaleCalibration_Click(this, new System.Windows.RoutedEventArgs());
            return true;
        }

        internal bool RequestScaleCalibrationApplyForTest(int stepIndex)
        {
            VisionPipelineScaleTargetOption target = cmbScaleTargetStep.Items
                .Cast<VisionPipelineScaleTargetOption>()
                .FirstOrDefault(item => item.StepIndex == stepIndex);
            if (target == null)
            {
                return false;
            }

            cmbScaleTargetStep.SelectedItem = target;
            BtnApplyScaleCalibration_Click(this, new System.Windows.RoutedEventArgs());
            return true;
        }

        public void SelectObjectResultForTest(int index)
        {
            if (index < 0 || index >= objectResults.Count)
            {
                return;
            }

            objectResultsGrid.SelectedItem = objectResults[index];
            objectResultsGrid.ScrollIntoView(objectResults[index]);
        }

        public void SelectObjectResultFromImageForTest(int index)
        {
            if (index < 0 || index >= objectResults.Count)
            {
                return;
            }

            VisionPipelineObjectResult item = objectResults[index];
            SelectObjectAt(item.CenterX, item.CenterY);
        }

        internal int ObjectMetricDistributionSeriesCountForTest => objectMetricPlot.SeriesCount;

        internal int ObjectMetricDistributionMarkerCountForTest =>
            objectMetricDistribution?.Evidence?.Markers?.Count ?? 0;

        internal string ObjectMetricDistributionEvidenceIdForTest =>
            objectMetricDistribution?.Evidence?.EvidenceId ?? string.Empty;

        internal string ObjectMetricDistributionSummaryForTest =>
            objectMetricDistribution?.SummaryText ?? string.Empty;

        internal string ObjectMetricDistributionMetricForTest =>
            objectMetricDistribution?.MetricName ?? string.Empty;

        internal double? ObjectMetricDistributionSelectionForTest => objectMetricPlot.SelectionX;

        internal VisionToolSignalEvidence ObjectMetricDistributionEvidenceForTest =>
            objectMetricDistribution?.Evidence;

        internal void SelectObjectMetricForTest(VisionPipelineObjectMetricKind kind)
        {
            SelectObjectMetricKindInternal(kind);
        }

        internal void SelectObjectMetricFromPlotForTest(double value)
        {
            objectMetricPlot.SelectSampleForTest(value);
        }

        public void SetValidation(string status, string details)
        {
            ViewModel.SetValidation(status, details);
        }

        public void SetReadiness(OpenVisionPipelineReviewReadinessState state)
        {
            ViewModel.SetReadiness(state);
        }

        public void SetReviewGuide(OpenVisionPipelineReviewGuideState state)
        {
            ViewModel.SetReviewGuide(state);
        }

        public void SetReviewGuidePairAction(string actionText, bool canOpen)
        {
            ViewModel.SetReviewGuidePairAction(actionText, canOpen);
        }

        public void SetReviewGuidePairMetric(string metricText)
        {
            ViewModel.SetReviewGuidePairMetric(metricText);
        }

        public void SetNavigationState(int selectedIndex, int stepCount)
        {
            ViewModel.SetNavigationState(selectedIndex, stepCount);
        }

        public void SetIssueNavigationState(bool canSelectFirstIssueStep)
        {
            ViewModel.SetIssueNavigationState(canSelectFirstIssueStep);
        }

        public void SetSelectedToolLearnState(bool canOpen)
        {
            ViewModel.SetSelectedToolLearnState(canOpen);
        }

        public void SetResultSummary(string summary, string details)
        {
            ViewModel.SetResultSummary(summary, details);
        }

        internal void SetHistoricalRunEvidence(
            OpenVisionRecipeRunEvidence evidence,
            Bitmap sourceImage,
            Bitmap drawingImage)
        {
            historicalRunEvidence = evidence ?? throw new ArgumentNullException(nameof(evidence));
            OpenVisionRecipeRunEvidenceDrawing drawing = evidence.DefaultDrawing
                ?? throw new InvalidOperationException("The saved run has no selected Step drawing.");
            if (sourceImage == null || drawingImage == null)
            {
                throw new InvalidOperationException("The saved run source or drawing image is unavailable.");
            }

            ViewModel.SetHistoricalRunContext(evidence);
            SetSelectedStep(
                drawing.StepText,
                drawing.ToolType,
                drawing.StepStatus,
                OpenVisionLanguageService.T("PipelineReview.StoredSource") + " | " + evidence.SampleName,
                sourceImage,
                OpenVisionLanguageService.T("PipelineReview.StoredDrawing") + " | " + drawing.StepName,
                drawingImage,
                drawing.InputLayer + " -> " + drawing.OutputLayer,
                drawing.ParameterSummaryText + Environment.NewLine
                    + OpenVisionLanguageService.T("PipelineReview.Metrics") + ": " + drawing.MetricSummaryText,
                evidence.BuildStatusText(drawing) + Environment.NewLine + drawing.RunLogText);
            SetResultSummary(
                evidence.ExpectedText + " → " + evidence.ActualStatus + " | " + evidence.JudgmentText,
                evidence.BuildStatusText(drawing));
            SetValidation(
                OpenVisionLanguageService.T("PipelineReview.StoredResult"),
                evidence.StatusText);
            ApplyHistoricalRunReadOnlyPresentation();
            ViewModel.SetHistoricalRunContext(evidence);
        }

        private void ApplyHistoricalRunReadOnlyPresentation()
        {
            btnReviewGuideToggle.IsChecked = false;
            btnReviewGuideToggle.Visibility = Visibility.Collapsed;
            btnStepFlowToggle.IsChecked = false;
            btnStepFlowToggle.Visibility = Visibility.Collapsed;
            stepFlowPanel.Visibility = Visibility.Collapsed;
            stepFlowColumn.Width = new GridLength(0D);
            btnReviewDetailsToggle.IsChecked = true;
            layoutController.OnReviewDetailsToggleChanged();
            btnReviewDetailsToggle.Visibility = Visibility.Collapsed;
            reviewDetailTabs.SelectedItem = stepDetailsTab;
            reviewDetailTabs.Visibility = Visibility.Visible;
            fixtureDesignerTab.Visibility = Visibility.Collapsed;
            objectInspectorTab.Visibility = Visibility.Collapsed;
            instanceInspectorTab.Visibility = Visibility.Collapsed;
            matcherDiagnosticTab.Visibility = Visibility.Collapsed;
            geometryReviewTab.Visibility = Visibility.Collapsed;
            circleEvidenceTab.Visibility = Visibility.Collapsed;
            scaleCalibrationTab.Visibility = Visibility.Collapsed;
            btnPreviousStep.Visibility = Visibility.Collapsed;
            btnNextStep.Visibility = Visibility.Collapsed;
            btnFirstIssueStep.Visibility = Visibility.Collapsed;
            btnOpenSelectedToolLearn.Visibility = Visibility.Collapsed;
            btnEditSelectedStep.Visibility = Visibility.Collapsed;
            btnRunReview.IsEnabled = false;
            btnUseSelectedMatchingPose.IsEnabled = false;
            btnLegacyUseSelectedMatchingPose.IsEnabled = false;
            btnFixtureProducerEdit.IsEnabled = false;
            btnFixtureMeasurementEdit.IsEnabled = false;
            btnFixtureRun.IsEnabled = false;
            btnCalculateScaleCalibration.IsEnabled = false;
            btnApplyScaleCalibration.IsEnabled = false;
        }

        public void SetRunReviewBusy(bool isBusy)
        {
            if (isBusy && acquireObjectMask != null)
            {
                acquireObjectMask = null;
                RestoreObjectResultPreview();
            }

            ViewModel.SetRunReviewBusy(isBusy);
        }

        public void SetFixtureTeachState(bool isVisible, bool poseAvailable, string statusText)
        {
            ViewModel.SetFixtureTeachState(isVisible, poseAvailable, statusText);
        }

        public void SetFixtureDesignerState(
            bool isVisible,
            string relationshipText,
            string templateText,
            string referenceText,
            string currentText,
            string qualityText,
            string sourceText,
            Bitmap sourcePreview,
            string normalizedText,
            Bitmap normalizedPreview,
            Bitmap templatePreview,
            bool canTeachReference,
            bool canEditProducer,
            bool canEditMeasurement,
            IReadOnlyList<OpenVisionPipelineReviewFixtureConsumerRow> consumers,
            int selectedMeasurementIndex)
        {
            ViewModel.SetFixtureDesignerState(
                isVisible,
                relationshipText,
                templateText,
                referenceText,
                currentText,
                qualityText,
                sourceText,
                sourcePreview,
                normalizedText,
                normalizedPreview,
                templatePreview,
                canTeachReference,
                canEditProducer,
                canEditMeasurement,
                consumers);
            suppressFixtureConsumerSelection = true;
            try
            {
                fixtureConsumerGrid.SelectedItem = ViewModel.FixtureConsumers
                    .FirstOrDefault(item => item.StepIndex == selectedMeasurementIndex);
            }
            finally
            {
                suppressFixtureConsumerSelection = false;
            }
        }

        public void SetEmptyState(string pipelineName)
        {
            SetSteps(Array.Empty<PipelineFlowStepItem>());
            ViewModel.SetEmptyState(pipelineName);
        }

        private void ReplaceObjectResultBaseImage(Bitmap image)
        {
            imageResources.ReplaceObjectResultBaseImage(image);
            HasObjectHighlight = false;
        }

        #endregion

        #region Events

        private void OnPipelineFlowStepSelected(object sender, PipelineFlowStepSelectedEventArgs e)
        {
            if (e == null)
            {
                return;
            }

            StepSelected?.Invoke(this, e);
        }

        private void BtnReturnToRecipe_Click(object sender, RoutedEventArgs e)
        {
            ReturnToRecipeRequested?.Invoke(this, EventArgs.Empty);
        }

        private void BtnPreviousStep_Click(object sender, RoutedEventArgs e)
        {
            PreviousStepRequested?.Invoke(this, EventArgs.Empty);
        }

        private void BtnNextStep_Click(object sender, RoutedEventArgs e)
        {
            NextStepRequested?.Invoke(this, EventArgs.Empty);
        }

        private void BtnFirstIssueStep_Click(object sender, RoutedEventArgs e)
        {
            FirstIssueStepRequested?.Invoke(this, EventArgs.Empty);
        }

        private void BtnOpenSelectedToolLearn_Click(object sender, RoutedEventArgs e)
        {
            OpenSelectedToolLearnRequested?.Invoke(this, EventArgs.Empty);
        }

        private void BtnEditSelectedStep_Click(object sender, RoutedEventArgs e)
        {
            EditSelectedStepRequested?.Invoke(this, EventArgs.Empty);
        }

        private void BtnUseSelectedMatchingPose_Click(object sender, RoutedEventArgs e)
        {
            UseSelectedMatchingPoseRequested?.Invoke(this, EventArgs.Empty);
        }

        private void BtnEditFixtureProducer_Click(object sender, RoutedEventArgs e)
        {
            EditFixtureProducerRequested?.Invoke(this, EventArgs.Empty);
        }

        private void BtnEditFixtureMeasurement_Click(object sender, RoutedEventArgs e)
        {
            EditFixtureMeasurementRequested?.Invoke(this, EventArgs.Empty);
        }

        private void FixtureConsumerGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (suppressFixtureConsumerSelection
                || fixtureConsumerGrid.SelectedItem is not OpenVisionPipelineReviewFixtureConsumerRow row)
            {
                return;
            }

            FixtureConsumerSelected?.Invoke(
                this,
                new OpenVisionPipelineReviewFixtureConsumerSelectedEventArgs(row.StepIndex));
        }

        private void BtnOpenPairSample_Click(object sender, RoutedEventArgs e)
        {
            OpenPairSampleRequested?.Invoke(this, EventArgs.Empty);
        }

        private void BtnRunReview_Click(object sender, RoutedEventArgs e)
        {
            RunReviewRequested?.Invoke(this, EventArgs.Empty);
        }

        private void ScalePoint_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (suppressScaleCalibrationSelection)
            {
                return;
            }

            RefreshScaleCalibrationPreview();
            SetScaleCalibrationStatus(null);
        }

        private void BtnCalculateScaleCalibration_Click(object sender, RoutedEventArgs e)
        {
            VisionPipelineGeometryFeatureResult pointA = cmbScalePointA.SelectedItem as VisionPipelineGeometryFeatureResult;
            VisionPipelineGeometryFeatureResult pointB = cmbScalePointB.SelectedItem as VisionPipelineGeometryFeatureResult;
            if (pointA == null || pointB == null)
            {
                SetScaleCalibrationLocalizedStatus("PipelineReview.ScaleCalibration.InvalidPoint");
                return;
            }

            if (!OpenVisionPipelineReviewViewRenderService.TryParsePositiveDouble(txtScaleKnownDistance.Text, out double knownDistance))
            {
                SetScaleCalibrationLocalizedStatus("PipelineReview.ScaleCalibration.InvalidKnownDistance");
                return;
            }

            VisionScaleCalibrationUnit unit = VisionScaleCalibrationUnit.Millimeter;
            if (cmbScaleUnit.SelectedItem is VisionScaleCalibrationUnitOption unitOption)
            {
                unit = unitOption.Unit;
            }

            ScaleCalibrationRequested?.Invoke(
                this,
                new VisionScaleCalibrationRequestedEventArgs(
                    pointA.Identity,
                    pointB.Identity,
                    knownDistance,
                    unit));
        }

        private void BtnApplyScaleCalibration_Click(object sender, RoutedEventArgs e)
        {
            if (cmbScaleTargetStep.SelectedItem is not VisionPipelineScaleTargetOption selectedTarget)
            {
                SetScaleCalibrationLocalizedStatus("PipelineReview.ScaleCalibration.SelectTarget");
                return;
            }

            ScaleCalibrationApplyRequested?.Invoke(
                this,
                new VisionScaleCalibrationApplyRequestedEventArgs(selectedTarget.StepIndex));
        }

        private void ImgOutputPreview_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (sender is not WpfImage image)
            {
                return;
            }

            if (!TryTranslateImageClickToImagePoint(image, imageResources.ObjectResultBaseImage, e.GetPosition(image), out double x, out double y))
            {
                return;
            }

            if (sender == imgObjectResultPreview)
            {
                SelectObjectAtImagePointForTest(x, y);
                e.Handled = true;
                return;
            }

            SelectObjectAt(x, y);
            e.Handled = true;
        }

        private void ImgGeometryResultPreview_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (sender is not WpfImage image)
            {
                return;
            }

            if (!TryTranslateImageClickToImagePoint(image, imageResources.ObjectResultBaseImage, e.GetPosition(image), out double x, out double y))
            {
                return;
            }

            SelectGeometryAtImagePointForTest(x, y);
            e.Handled = true;
        }

        private void ImgCircleEvidencePreview_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (sender is not WpfImage image
                || !TryTranslateImageClickToImagePoint(
                    image,
                    imageResources.ObjectResultBaseImage,
                    e.GetPosition(image),
                    out double x,
                    out double y))
            {
                return;
            }

            SelectCircleSampleAtImagePointForTest(x, y);
            e.Handled = true;
        }

        private void ObjectResultsGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (suppressObjectSelection)
            {
                return;
            }

            VisionPipelineObjectResult selected = objectResultsGrid?.SelectedItem as VisionPipelineObjectResult;
            suppressObjectSelection = true;
            ShowObjectHighlight(selected);
            UpdateObjectMetricSelection();
            suppressObjectSelection = false;
        }

        private void GeometryResultsGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (suppressGeometrySelection)
            {
                return;
            }

            VisionPipelineGeometryFeatureResult selected = geometryResultsGrid?.SelectedItem as VisionPipelineGeometryFeatureResult;
            suppressGeometrySelection = true;
            ShowGeometryHighlight(selected);
            suppressGeometrySelection = false;
        }

        private void InstanceResultsGrid_SelectionChanged(
            object sender,
            SelectionChangedEventArgs e)
        {
            if (suppressInstanceSelection)
            {
                return;
            }

            VisionPipelineInstanceResult selected =
                instanceResultsGrid?.SelectedItem as VisionPipelineInstanceResult;
            suppressInstanceSelection = true;
            ShowInstanceHighlight(selected);
            suppressInstanceSelection = false;
        }

        private void CircleSamplesGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (suppressCircleSelection)
            {
                return;
            }

            VisionPipelineCircleSampleEvidence selected =
                circleSamplesGrid?.SelectedItem as VisionPipelineCircleSampleEvidence;
            if (selected == null)
            {
                RestoreObjectResultPreview();
                RefreshCircleEvidencePlot();
                return;
            }

            ShowCircleSampleHighlight(selected);
            RefreshCircleEvidencePlot();
        }

        private void CircleEvidencePlot_SampleSelectionRequested(
            object sender,
            VisionToolSignalSampleSelectedEventArgs e)
        {
            if (showCircleProfile || circleSamples == null || circleSamples.Count == 0)
            {
                return;
            }

            int number = (int)Math.Round(e.X);
            VisionPipelineCircleSampleEvidence selected =
                circleSamples.OrderBy(item => Math.Abs(item.Number - number)).FirstOrDefault();
            if (selected != null)
            {
                SelectCircleSampleInternal(selected);
            }
        }

        private void ObjectMetricPlot_SampleSelectionRequested(
            object sender,
            VisionToolSignalSampleSelectedEventArgs e)
        {
            if (objectMetricDistribution == null || objectResults == null || objectResults.Count == 0)
            {
                return;
            }

            VisionPipelineObjectResult selected = objectResults
                .OrderBy(item => Math.Abs(objectMetricDistribution.GetValue(item) - e.X))
                .ThenBy(item => item.Number)
                .FirstOrDefault();
            if (selected != null)
            {
                SelectObjectAtInternal(selected);
            }
        }

        private void BtnObjectMetricArea_Click(object sender, System.Windows.RoutedEventArgs e)
        {
            SelectObjectMetricKindInternal(VisionPipelineObjectMetricKind.Area);
        }

        private void BtnObjectMetricWidth_Click(object sender, System.Windows.RoutedEventArgs e)
        {
            SelectObjectMetricKindInternal(VisionPipelineObjectMetricKind.BoundsWidth);
        }

        private void BtnObjectMetricHeight_Click(object sender, System.Windows.RoutedEventArgs e)
        {
            SelectObjectMetricKindInternal(VisionPipelineObjectMetricKind.BoundsHeight);
        }

        private void BtnCircleResidualPlot_Click(object sender, System.Windows.RoutedEventArgs e)
        {
            showCircleProfile = false;
            RefreshCircleEvidencePlot();
        }

        private void BtnCircleProfilePlot_Click(object sender, System.Windows.RoutedEventArgs e)
        {
            showCircleProfile = true;
            RefreshCircleEvidencePlot();
        }

        private void SelectObjectAt(double x, double y)
        {
            VisionPipelineObjectResult selected = objectResults
                .Select(item =>
                {
                    if (item == null)
                    {
                        return (item: item, distance: double.PositiveInfinity);
                    }

                    double dx = x - item.CenterX;
                    double dy = y - item.CenterY;
                    return (item, distance: Math.Sqrt(dx * dx + dy * dy));
                })
                .Where(entry => entry.item != null && !double.IsInfinity(entry.distance))
                .OrderBy(entry => entry.distance)
                .FirstOrDefault()
                .item;
            if (selected == null)
            {
                return;
            }

            SelectObjectAtInternal(selected);
        }

        internal void SelectObjectAtImagePointForTest(double x, double y)
        {
            SelectObjectAt(x, y);
        }

        private void SelectObjectAtInternal(VisionPipelineObjectResult item)
        {
            if (objectResultsGrid == null)
            {
                return;
            }

            suppressObjectSelection = true;
            objectResultsGrid.SelectedItem = item;
            objectResultsGrid.ScrollIntoView(item);
            ShowObjectHighlight(item);
            UpdateObjectMetricSelection();
            suppressObjectSelection = false;
        }

        internal bool SelectGeometryAtImagePointForTest(double x, double y)
        {
            if (geometryResults == null || geometryResults.Count == 0)
            {
                if (geometryResultsGrid != null)
                {
                    suppressGeometrySelection = true;
                    geometryResultsGrid.SelectedItem = null;
                    ShowGeometryHighlight(null);
                    suppressGeometrySelection = false;
                }

                return false;
            }

            double tolerance = imageResources.ObjectResultBaseImage == null
                ? 8D
                : Math.Max(6D, Math.Min(imageResources.ObjectResultBaseImage.Width, imageResources.ObjectResultBaseImage.Height) / 80D);
            (VisionPipelineGeometryFeatureResult feature, double distance) best = geometryResults
                .Select(item => (item: item, distance: OpenVisionPipelineReviewViewRenderService.GeometryHitDistance(item, x, y)))
                .Where(entry => entry.item != null && entry.distance <= tolerance)
                .OrderBy(entry => entry.distance)
                .FirstOrDefault();

            if (geometryResultsGrid == null || best.feature == null)
            {
                return false;
            }

            suppressGeometrySelection = true;
            geometryResultsGrid.SelectedItem = best.feature;
            geometryResultsGrid.ScrollIntoView(best.feature);
            ShowGeometryHighlight(best.feature);
            suppressGeometrySelection = false;
            return true;
        }

        internal string SelectedGeometryIdentityForTest =>
            (geometryResultsGrid.SelectedItem as VisionPipelineGeometryFeatureResult)?.Identity ?? string.Empty;

        private void RefreshScaleCalibrationPreview()
        {
            if (imageResources.ScaleCalibrationBaseImage == null)
            {
                ViewModel.SetScaleCalibrationPreview(null);
                return;
            }

            VisionPipelineGeometryFeatureResult pointA = cmbScalePointA.SelectedItem as VisionPipelineGeometryFeatureResult;
            VisionPipelineGeometryFeatureResult pointB = cmbScalePointB.SelectedItem as VisionPipelineGeometryFeatureResult;
            if (pointA == null || pointB == null)
            {
                ViewModel.SetScaleCalibrationPreview(imageResources.ScaleCalibrationBaseImage);
                return;
            }

            DrawingBitmap preview = OpenVisionPipelineReviewViewRenderService.CreateScaleCalibrationPreview(
                imageResources.ScaleCalibrationBaseImage,
                pointA,
                pointB,
                out string previewText);
            if (preview == null)
            {
                ViewModel.SetScaleCalibrationPreview(imageResources.ScaleCalibrationBaseImage);
            }
            else
            {
                ViewModel.SetScaleCalibrationPreview(preview);
            }

            preview?.Dispose();

            if (!string.IsNullOrWhiteSpace(previewText))
            {
                lblScaleCalibrationPreview.Text = previewText;
            }
        }

        private void ShowObjectHighlight(VisionPipelineObjectResult item)
        {
            if (item == null || imageResources.ObjectResultBaseImage == null)
            {
                RestoreObjectResultPreview();
                return;
            }

            using OpenCvSharp.Mat mask = acquireObjectMask?.Invoke(item);
            using DrawingBitmap pixelPreview =
                OpenVisionPipelineReviewViewRenderService.CreateBlobPixelHighlight(imageResources.ObjectResultBaseImage, mask, item.Accepted);
            if (pixelPreview != null)
            {
                objectHighlightUsesPixels = true;
                RefreshObjectHighlightLabel();
                ViewModel.SetHighlightedOutputPreview(pixelPreview);
                HasObjectHighlight = true;
                return;
            }

            objectHighlightUsesPixels = false;
            RefreshObjectHighlightLabel();
            DrawingBitmap preview = OpenVisionPipelineReviewViewRenderService.CreateObjectHighlight(imageResources.ObjectResultBaseImage, item);
            if (preview == null)
            {
                RestoreObjectResultPreview();
                return;
            }

            ViewModel.SetHighlightedOutputPreview(preview);
            preview.Dispose();
            HasObjectHighlight = true;
        }

        private void ShowGeometryHighlight(VisionPipelineGeometryFeatureResult item)
        {
            if (item == null || imageResources.ObjectResultBaseImage == null)
            {
                RestoreObjectResultPreview();
                return;
            }

            DrawingBitmap preview = OpenVisionPipelineReviewViewRenderService.CreateGeometryHighlight(imageResources.ObjectResultBaseImage, item);
            if (preview == null)
            {
                RestoreObjectResultPreview();
                return;
            }

            ViewModel.SetHighlightedOutputPreview(preview);
            preview.Dispose();
            HasObjectHighlight = true;
        }

        private void ShowInstanceHighlight(VisionPipelineInstanceResult item)
        {
            if (item == null || imageResources.ObjectResultBaseImage == null)
            {
                RestoreObjectResultPreview();
                return;
            }

            DrawingBitmap preview =
                OpenVisionPipelineReviewInstanceRenderService.CreateHighlight(
                    imageResources.ObjectResultBaseImage,
                    item);
            if (preview == null)
            {
                RestoreObjectResultPreview();
                return;
            }

            ViewModel.SetHighlightedOutputPreview(preview);
            preview.Dispose();
            HasObjectHighlight = true;
        }

        private void ShowCircleSampleHighlight(VisionPipelineCircleSampleEvidence item)
        {
            if (item == null || imageResources.ObjectResultBaseImage == null || circleEvidence == null)
            {
                RestoreObjectResultPreview();
                return;
            }

            DrawingBitmap preview =
                OpenVisionPipelineReviewCircleEvidenceRenderService.CreateSampleHighlight(
                    imageResources.ObjectResultBaseImage,
                    circleEvidence,
                    item);
            if (preview == null)
            {
                RestoreObjectResultPreview();
                return;
            }

            ViewModel.SetHighlightedOutputPreview(preview);
            preview.Dispose();
            HasObjectHighlight = true;
        }

        private void RefreshObjectHighlightLabel()
        {
            lblObjectHighlight.Text = OpenVisionLanguageService.T(objectHighlightUsesPixels
                ? "PipelineReview.ObjectInspector.BlobPixelHighlight"
                : "PipelineReview.ObjectInspector.Highlight");
        }

        private void RestoreObjectResultPreview()
        {
            objectHighlightUsesPixels = false;
            RefreshObjectHighlightLabel();
            ViewModel.SetHighlightedOutputPreview(imageResources.ObjectResultBaseImage);
            HasObjectHighlight = false;
        }

        private static bool TryTranslateImageClickToImagePoint(
            WpfImage image,
            DrawingBitmap imageBitmap,
            WpfPoint controlPoint,
            out double imageX,
            out double imageY)
        {
            imageX = 0D;
            imageY = 0D;

            if (imageBitmap == null || image?.Source == null)
            {
                return false;
            }

            if (image.ActualWidth <= 0D
                || image.ActualHeight <= 0D
                || imageBitmap.Width <= 0
                || imageBitmap.Height <= 0)
            {
                return false;
            }

            Rect displayedImage = GetDisplayedImageRect(image, imageBitmap);
            if (!displayedImage.Contains(controlPoint) || displayedImage.Width <= 0D || displayedImage.Height <= 0D)
            {
                return false;
            }

            imageX = ((controlPoint.X - displayedImage.Left) / displayedImage.Width) * imageBitmap.Width;
            imageY = ((controlPoint.Y - displayedImage.Top) / displayedImage.Height) * imageBitmap.Height;

            imageX = Math.Max(0D, Math.Min(imageBitmap.Width - 1D, imageX));
            imageY = Math.Max(0D, Math.Min(imageBitmap.Height - 1D, imageY));
            return true;
        }

        private static Rect GetDisplayedImageRect(WpfImage image, DrawingBitmap imageBitmap)
        {
            if (image == null || imageBitmap == null || image.ActualWidth <= 0D || image.ActualHeight <= 0D)
            {
                return Rect.Empty;
            }

            double imageAspect = imageBitmap.Width / (double)imageBitmap.Height;
            double controlAspect = image.ActualWidth / image.ActualHeight;
            if (controlAspect > imageAspect)
            {
                double displayedWidth = image.ActualHeight * imageAspect;
                return new Rect(
                    (image.ActualWidth - displayedWidth) / 2D,
                    0D,
                    displayedWidth,
                    image.ActualHeight);
            }

            double displayedHeight = image.ActualWidth / imageAspect;
            return new Rect(
                0D,
                (image.ActualHeight - displayedHeight) / 2D,
                image.ActualWidth,
                displayedHeight);
        }

        #endregion
    }

internal sealed class VisionScaleCalibrationUnitOption
    {
        public VisionScaleCalibrationUnitOption(VisionScaleCalibrationUnit unit, string displayText)
        {
            Unit = unit;
            DisplayText = displayText ?? string.Empty;
        }

        public VisionScaleCalibrationUnit Unit { get; }
        public string DisplayText { get; }
    }

    public sealed class OpenVisionPipelineReviewFixtureConsumerSelectedEventArgs : EventArgs
    {
        public OpenVisionPipelineReviewFixtureConsumerSelectedEventArgs(int stepIndex)
        {
            StepIndex = stepIndex;
        }

        public int StepIndex { get; }
    }

    public sealed class VisionScaleCalibrationRequestedEventArgs : EventArgs
    {
        public VisionScaleCalibrationRequestedEventArgs(
            string pointAIdentity,
            string pointBIdentity,
            double knownDistance,
            VisionScaleCalibrationUnit unit)
        {
            PointAIdentity = pointAIdentity ?? string.Empty;
            PointBIdentity = pointBIdentity ?? string.Empty;
            KnownDistance = knownDistance;
            Unit = unit;
        }

        public string PointAIdentity { get; }
        public string PointBIdentity { get; }
        public double KnownDistance { get; }
        public VisionScaleCalibrationUnit Unit { get; }
    }

    public sealed class VisionScaleCalibrationApplyRequestedEventArgs : EventArgs
    {
        public VisionScaleCalibrationApplyRequestedEventArgs(int stepIndex)
        {
            StepIndex = stepIndex;
        }

        public int StepIndex { get; }
    }
}
