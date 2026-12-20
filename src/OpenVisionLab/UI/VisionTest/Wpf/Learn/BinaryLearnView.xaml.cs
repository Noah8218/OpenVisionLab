using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using static OpenVisionLab.DEFINE;
using static OpenVisionLab.LearnCellVisuals;

namespace OpenVisionLab
{
    /// <summary>Owns binary-topic controls and timer lifetime; BinaryLearnPresenter owns fixed lesson state and decisions.</summary>
    public sealed partial class BinaryLearnView : UserControl
    {
        private readonly BinaryLearnPresenter presenter = new();
        private readonly DispatcherTimer morphologyAnimationTimer;
        private readonly DispatcherTimer blobAnimationTimer;
        private readonly DispatcherTimer contourAnimationTimer;
        private readonly Brush animationNeutralBrush;
        private readonly Brush animationCandidateBrush;
        private readonly Brush animationPassBrush;
        private readonly List<Border> morphologyInputCells = new();
        private readonly List<Border> morphologyOutputCells = new();
        private readonly List<TextBlock> morphologyOutputTexts = new();
        private readonly List<Border> blobInputCells = new();
        private readonly List<Border> blobOutputCells = new();
        private readonly List<TextBlock> blobOutputTexts = new();
        private readonly List<Border> contourInputCells = new();
        private readonly List<Border> contourOutputCells = new();
        private readonly List<TextBlock> contourOutputTexts = new();
        private Action<VISION_MENU> openRelatedToolAction;
        private VisionToolLanguageChangeController languageChangeController;
        private bool morphologyToolOpened;
        private bool blobToolOpened;
        private bool contourToolOpened;

        public BinaryLearnView()
        {
            InitializeComponent();
            animationNeutralBrush = (Brush)FindResource("Learn.Animation.NeutralBrush");
            animationCandidateBrush = (Brush)FindResource("Learn.Animation.CandidateBrush");
            animationPassBrush = (Brush)FindResource("Learn.Animation.PassBrush");
            morphologyAnimationTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(280) };
            blobAnimationTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(420) };
            contourAnimationTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(420) };
            BuildMorphologyCells();
            BuildBlobCells();
            BuildContourCells();
            ApplyLocalization();
            blobMinAreaSlider.Value = 3;
            UpdateMorphologyGuide();
            UpdateBlobGuide();
            UpdateContourGuide();
            Loaded += OnLoaded;
            Unloaded += OnUnloaded;
        }

        internal void SelectTopic(int topicIndex)
        {
            Visibility = topicIndex is 4 or 5 or 6 ? Visibility.Visible : Visibility.Collapsed;
            morphologyTopicPanel.Visibility = topicIndex == 4 ? Visibility.Visible : Visibility.Collapsed;
            blobTopicPanel.Visibility = topicIndex == 5 ? Visibility.Visible : Visibility.Collapsed;
            contourTopicPanel.Visibility = topicIndex == 6 ? Visibility.Visible : Visibility.Collapsed;
        }

        private static string PlayText => OpenVisionLanguageService.T("Learn.Binary.Button.Play");

        private static string LocalizedText(string key) => OpenVisionLanguageService.T(key);

        // Tool 열기 버튼을 누른 뒤에는 Presenter가 만든 안내문이 표시되므로, 언어가 바뀌어도 그 문구를 초기 안내문으로 되돌리지 않는다.
        private void ApplyLocalization()
        {
            // A language refresh or reattachment must not jump to the final frame.
            RefreshMorphologyFrame();
            UpdateBlobGuide();
            UpdateContourGuide();
            string pauseText = LocalizedText("Learn.Binary.Button.Pause");
            string stepText = LocalizedText("Learn.Binary.Button.Step");
            string resetText = LocalizedText("Learn.Binary.Button.Reset");
            string practiceTitle = LocalizedText("Learn.Binary.Common.PracticeTitle");
            string relatedToolView = LocalizedText("Learn.Binary.Common.RelatedToolView");

            // Morphology
            txtMorphologyPracticeTitle.Text = practiceTitle;
            txtMorphologyPracticePipeline.Text = LocalizedText("Learn.Binary.Morphology.PracticePipeline");
            txtMorphologyPracticeSteps.Text = LocalizedText("Learn.Binary.Morphology.PracticeSteps");
            txtMorphologyIntroTitle.Text = LocalizedText("Learn.Binary.Morphology.IntroTitle");
            txtMorphologyIntroBody1.Text = LocalizedText("Learn.Binary.Morphology.IntroBody1");
            txtMorphologyIntroBody2.Text = LocalizedText("Learn.Binary.Morphology.IntroBody2");
            txtMorphologyRelatedLabel.Text = relatedToolView;
            btnMorphologyOpenTool.Content = LocalizedText("Learn.Binary.Morphology.OpenTool");
            btnMorphologyOpenTool.ToolTip = LocalizedText("Learn.Binary.Morphology.OpenToolToolTip");
            if (!morphologyToolOpened)
            {
                txtMorphologyToolLocationTitle.Text = LocalizedText("Learn.Binary.Morphology.LocationTitle");
                txtMorphologyToolLocationDetail.Text = LocalizedText("Learn.Binary.Morphology.LocationDetail");
            }

            btnMorphologyPlay.Content = morphologyAnimationTimer.IsEnabled ? pauseText : PlayText;
            btnMorphologyPlay.ToolTip = LocalizedText("Learn.Binary.Morphology.PlayToolTip");
            btnMorphologyStep.Content = stepText;
            btnMorphologyStep.ToolTip = LocalizedText("Learn.Binary.Morphology.StepToolTip");
            btnMorphologyReset.Content = resetText;
            btnMorphologyReset.ToolTip = LocalizedText("Learn.Binary.Morphology.ResetToolTip");
            txtMorphologyInputTitle.Text = LocalizedText("Learn.Binary.Morphology.InputTitle");
            txtMorphologyInputHint.Text = LocalizedText("Learn.Binary.Morphology.InputHint");
            txtMorphologyOutputTitle.Text = LocalizedText("Learn.Binary.Morphology.OutputTitle");
            txtMorphologyModeLabel.Text = LocalizedText("Learn.Binary.Morphology.ModeLabel");
            txtMorphologyNote.Text = LocalizedText("Learn.Binary.Morphology.Note");

            // Blob
            txtBlobPracticeTitle.Text = practiceTitle;
            txtBlobPracticePipeline.Text = LocalizedText("Learn.Binary.Blob.PracticePipeline");
            txtBlobPracticeSteps.Text = LocalizedText("Learn.Binary.Blob.PracticeSteps");
            txtBlobIntroTitle.Text = LocalizedText("Learn.Binary.Blob.IntroTitle");
            txtBlobIntroBody1.Text = LocalizedText("Learn.Binary.Blob.IntroBody1");
            txtBlobIntroBody2.Text = LocalizedText("Learn.Binary.Blob.IntroBody2");
            txtBlobRelatedLabel.Text = relatedToolView;
            btnBlobOpenTool.Content = LocalizedText("Learn.Binary.Blob.OpenTool");
            btnBlobOpenTool.ToolTip = LocalizedText("Learn.Binary.Blob.OpenToolToolTip");
            if (!blobToolOpened)
            {
                // 초기 위치 제목(PropertyGrid: ...)은 속성 이름뿐이라 XAML 값을 그대로 쓰고 설명만 언어별로 바꾼다.
                txtBlobToolLocationDetail.Text = LocalizedText("Learn.Binary.Blob.LocationDetail");
            }

            btnBlobPlay.Content = blobAnimationTimer.IsEnabled ? pauseText : PlayText;
            btnBlobPlay.ToolTip = LocalizedText("Learn.Binary.Blob.PlayToolTip");
            btnBlobStep.Content = stepText;
            btnBlobStep.ToolTip = LocalizedText("Learn.Binary.Blob.StepToolTip");
            btnBlobReset.Content = resetText;
            btnBlobReset.ToolTip = LocalizedText("Learn.Binary.Blob.ResetToolTip");
            txtBlobDecisionTitle.Text = LocalizedText("Learn.Binary.Blob.DecisionTitle");
            txtBlobDecisionUse.Text = LocalizedText("Learn.Binary.Blob.DecisionUse");
            txtBlobDecisionCheck.Text = LocalizedText("Learn.Binary.Blob.DecisionCheck");
            txtBlobInputTitle.Text = LocalizedText("Learn.Binary.Blob.InputTitle");
            txtBlobInputHint.Text = LocalizedText("Learn.Binary.Blob.InputHint");
            txtBlobOutputTitle.Text = LocalizedText("Learn.Binary.Blob.OutputTitle");
            txtBlobNote.Text = LocalizedText("Learn.Binary.Blob.Note");

            // Contour
            txtContourPracticeTitle.Text = practiceTitle;
            txtContourPracticePipeline.Text = LocalizedText("Learn.Binary.Contour.PracticePipeline");
            txtContourPracticeSteps.Text = LocalizedText("Learn.Binary.Contour.PracticeSteps");
            txtContourIntroTitle.Text = LocalizedText("Learn.Binary.Contour.IntroTitle");
            txtContourIntroBody1.Text = LocalizedText("Learn.Binary.Contour.IntroBody1");
            txtContourIntroBody2.Text = LocalizedText("Learn.Binary.Contour.IntroBody2");
            txtContourRelatedLabel.Text = relatedToolView;
            btnContourOpenTool.Content = LocalizedText("Learn.Binary.Contour.OpenTool");
            btnContourOpenTool.ToolTip = LocalizedText("Learn.Binary.Contour.OpenToolToolTip");
            if (!contourToolOpened)
            {
                txtContourToolLocationTitle.Text = LocalizedText("Learn.Binary.Contour.LocationTitle");
                txtContourToolLocationDetail.Text = LocalizedText("Learn.Binary.Contour.LocationDetail");
            }

            btnContourPlay.Content = contourAnimationTimer.IsEnabled ? pauseText : PlayText;
            btnContourPlay.ToolTip = LocalizedText("Learn.Binary.Contour.PlayToolTip");
            btnContourStep.Content = stepText;
            btnContourStep.ToolTip = LocalizedText("Learn.Binary.Contour.StepToolTip");
            btnContourReset.Content = resetText;
            btnContourReset.ToolTip = LocalizedText("Learn.Binary.Contour.ResetToolTip");
            txtContourDecisionTitle.Text = LocalizedText("Learn.Binary.Contour.DecisionTitle");
            txtContourDecisionUse.Text = LocalizedText("Learn.Binary.Contour.DecisionUse");
            txtContourDecisionCheck.Text = LocalizedText("Learn.Binary.Contour.DecisionCheck");
            txtContourInputTitle.Text = LocalizedText("Learn.Binary.Contour.InputTitle");
            txtContourInputHint.Text = LocalizedText("Learn.Binary.Contour.InputHint");
            txtContourOutputTitle.Text = LocalizedText("Learn.Binary.Contour.OutputTitle");
            txtContourModeLabel.Text = LocalizedText("Learn.Binary.Contour.ModeLabel");
            txtContourNote.Text = LocalizedText("Learn.Binary.Contour.Note");
        }

        internal void SetOpenRelatedToolAction(Action<VISION_MENU> action)
        {
            openRelatedToolAction = action;
            btnMorphologyOpenTool.IsEnabled = action != null;
            btnBlobOpenTool.IsEnabled = action != null;
            btnContourOpenTool.IsEnabled = action != null;
        }

        internal void StopAnimations()
        {
            morphologyAnimationTimer.Stop();
            blobAnimationTimer.Stop();
            contourAnimationTimer.Stop();
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            morphologyAnimationTimer.Tick += MorphologyAnimationTimer_Tick;
            blobAnimationTimer.Tick += BlobAnimationTimer_Tick;
            contourAnimationTimer.Tick += ContourAnimationTimer_Tick;
            // 화면이 열려 있는 동안에만 언어 변경 이벤트를 구독하고, 다시 붙을 때 현재 언어로 한 번 갱신한다.
            languageChangeController ??= VisionToolLanguageChangeController.Attach(ApplyLocalization);
            ApplyLocalization();
        }

        private void OnUnloaded(object sender, RoutedEventArgs e)
        {
            // Retire callbacks on removal; rehosting preserves the lesson without starting playback.
            StopAnimations();
            morphologyAnimationTimer.Tick -= MorphologyAnimationTimer_Tick;
            blobAnimationTimer.Tick -= BlobAnimationTimer_Tick;
            contourAnimationTimer.Tick -= ContourAnimationTimer_Tick;
            btnMorphologyPlay.Content = PlayText;
            btnBlobPlay.Content = PlayText;
            btnContourPlay.Content = PlayText;
            languageChangeController?.Dispose();
            languageChangeController = null;
        }

        internal bool CanOpenMorphologyToolForTest => btnMorphologyOpenTool.IsEnabled;
        internal bool CanOpenBlobToolForTest => btnBlobOpenTool.IsEnabled;
        internal bool CanOpenContourToolForTest => btnContourOpenTool.IsEnabled;
        internal string MorphologyToolLocationTitleForTest => txtMorphologyToolLocationTitle.Text ?? string.Empty;
        internal string MorphologyToolLocationDetailForTest => txtMorphologyToolLocationDetail.Text ?? string.Empty;
        internal string BlobToolLocationTitleForTest => txtBlobToolLocationTitle.Text ?? string.Empty;
        internal string BlobToolLocationDetailForTest => txtBlobToolLocationDetail.Text ?? string.Empty;
        internal string ContourToolLocationTitleForTest => txtContourToolLocationTitle.Text ?? string.Empty;
        internal string ContourToolLocationDetailForTest => txtContourToolLocationDetail.Text ?? string.Empty;

        internal int MorphologyModeIndexForTest
        {
            get => morphologyModeCombo.SelectedIndex;
            set => morphologyModeCombo.SelectedIndex = Math.Max(0, Math.Min(3, value));
        }

        internal string MorphologyFormulaTextForTest => txtMorphologyFormula.Text ?? string.Empty;

        internal int MorphologyAnimationStepForTest => presenter.MorphologyAnimationStep;

        internal string MorphologyAnimationStatusTextForTest => txtMorphologyAnimationStatus.Text ?? string.Empty;

        internal void ResetMorphologyAnimationForTest()
        {
            ResetMorphologyAnimation();
        }

        internal void AdvanceMorphologyAnimationForTest()
        {
            AdvanceMorphologyAnimation();
        }

        internal void ToggleMorphologyAnimationForTest()
        {
            MorphologyPlayButton_Click(this, new RoutedEventArgs());
        }

        internal double BlobMinAreaForTest
        {
            get => blobMinAreaSlider.Value;
            set => blobMinAreaSlider.Value = Math.Max(1, Math.Min(6, value));
        }

        internal string BlobFormulaTextForTest => txtBlobFormula.Text ?? string.Empty;

        internal int BlobAnimationStepForTest => presenter.BlobAnimationStep;

        internal string BlobAnimationStatusTextForTest => txtBlobAnimationStatus.Text ?? string.Empty;

        internal void ResetBlobAnimationForTest()
        {
            ResetBlobAnimation();
        }

        internal void AdvanceBlobAnimationForTest()
        {
            AdvanceBlobAnimation();
        }

        internal void ToggleBlobAnimationForTest()
        {
            BlobPlayButton_Click(this, new RoutedEventArgs());
        }

        internal int ContourDrawModeIndexForTest
        {
            get => contourDrawModeCombo.SelectedIndex;
            set => contourDrawModeCombo.SelectedIndex = Math.Max(0, Math.Min(2, value));
        }

        internal string ContourFormulaTextForTest => txtContourFormula.Text ?? string.Empty;

        internal int ContourAnimationStepForTest => presenter.ContourAnimationStep;

        internal string ContourAnimationStatusTextForTest => txtContourAnimationStatus.Text ?? string.Empty;

        internal void ResetContourAnimationForTest()
        {
            ResetContourAnimation();
        }

        internal void AdvanceContourAnimationForTest()
        {
            AdvanceContourAnimation();
        }

        internal void ToggleContourAnimationForTest()
        {
            ContourPlayButton_Click(this, new RoutedEventArgs());
        }

        private void BuildMorphologyCells()
        {
            morphologyInputGrid.Children.Clear();
            morphologyOutputGrid.Children.Clear();
            morphologyInputCells.Clear();
            morphologyOutputCells.Clear();
            morphologyOutputTexts.Clear();

            foreach (int value in presenter.MorphologySamples)
            {
                Border inputCell = CreateBinaryCell(value);
                morphologyInputGrid.Children.Add(inputCell);
                morphologyInputCells.Add(inputCell);
                Border outputCell = CreateBinaryCell(value);
                TextBlock outputText = (TextBlock)outputCell.Child;
                morphologyOutputGrid.Children.Add(outputCell);
                morphologyOutputCells.Add(outputCell);
                morphologyOutputTexts.Add(outputText);
            }
        }

        private void BuildBlobCells()
        {
            blobInputGrid.Children.Clear();
            blobOutputGrid.Children.Clear();
            blobInputCells.Clear();
            blobOutputCells.Clear();
            blobOutputTexts.Clear();

            foreach (int value in presenter.BlobSamples)
            {
                Border inputCell = CreateBinaryCell(value);
                blobInputGrid.Children.Add(inputCell);
                blobInputCells.Add(inputCell);
                Border outputCell = CreateBinaryCell(value);
                TextBlock outputText = (TextBlock)outputCell.Child;
                blobOutputGrid.Children.Add(outputCell);
                blobOutputCells.Add(outputCell);
                blobOutputTexts.Add(outputText);
            }
        }

        private void BuildContourCells()
        {
            contourInputGrid.Children.Clear();
            contourOutputGrid.Children.Clear();
            contourInputCells.Clear();
            contourOutputCells.Clear();
            contourOutputTexts.Clear();

            foreach (int value in presenter.ContourSamples)
            {
                Border inputCell = CreateBinaryCell(value);
                contourInputGrid.Children.Add(inputCell);
                contourInputCells.Add(inputCell);
                Border outputCell = CreateBinaryCell(value);
                TextBlock outputText = (TextBlock)outputCell.Child;
                contourOutputGrid.Children.Add(outputCell);
                contourOutputCells.Add(outputCell);
                contourOutputTexts.Add(outputText);
            }
        }

        internal void UpdateMorphologyGuide()
        {
            presenter.UpdateMorphology(GetSelectedMorphologyMode());
            morphologyAnimationTimer.Stop();
            btnMorphologyPlay.Content = PlayText;
            RefreshMorphologyFrame();
        }

        private void RefreshMorphologyFrame()
        {
            txtMorphologyFormula.Text = presenter.MorphologyFormulaText;
            txtMorphologyMeaning.Text = presenter.MorphologyMeaningText;
            PaintMorphologyAnimationFrame();
        }

        private void PaintMorphologyAnimationFrame()
        {
            presenter.SynchronizeMorphologyMode(GetSelectedMorphologyMode());
            IReadOnlyList<bool> result = presenter.MorphologyResult;
            SolidColorBrush kernelBorder = new(Color.FromRgb(21, 124, 134));
            SolidColorBrush centerBorder = new(Color.FromRgb(217, 119, 6));

            foreach (Border inputCell in morphologyInputCells)
            {
                inputCell.SetResourceReference(Border.BorderBrushProperty, "OpenVision.Workbench.FieldBorderBrush");
                inputCell.BorderThickness = new Thickness(1);
            }

            for (int i = 0; i < result.Count; i++)
            {
                bool processed = presenter.IsMorphologyCellProcessed(i);
                int value = processed && result[i] ? 255 : processed ? 0 : 226;
                morphologyOutputCells[i].Background = CreateGrayBrush(value);
                morphologyOutputTexts[i].Foreground = GetContrastBrush(morphologyOutputCells[i].Background);
                morphologyOutputTexts[i].Text = processed ? value > 0 ? "1" : "0" : ".";
            }

            if (presenter.ActiveMorphologyCellIndex >= 0)
            {
                int active = presenter.ActiveMorphologyCellIndex;
                int x = active % 5;
                int y = active / 5;
                for (int dy = -1; dy <= 1; dy++)
                {
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int nx = x + dx;
                        int ny = y + dy;
                        if (nx < 0 || nx >= 5 || ny < 0 || ny >= 5)
                        {
                            continue;
                        }

                        Border cell = morphologyInputCells[ny * 5 + nx];
                        cell.BorderBrush = kernelBorder;
                        cell.BorderThickness = new Thickness(2);
                    }
                }

                morphologyInputCells[active].BorderBrush = centerBorder;
                morphologyInputCells[active].BorderThickness = new Thickness(3);
                txtMorphologyAnimationStatus.Text = presenter.MorphologyAnimationStatusText;
                return;
            }

            txtMorphologyAnimationStatus.Text = presenter.MorphologyAnimationStatusText;
        }

        internal void UpdateBlobGuide()
        {
            presenter.UpdateBlob(blobMinAreaSlider.Value);
            txtBlobMinArea.Text = presenter.BlobMinimumAreaText;
            txtBlobFormula.Text = presenter.BlobFormulaText;
            txtBlobMeaning.Text = presenter.BlobMeaningText;
            PaintBlobAnimationFrame();
        }

        private void PaintBlobAnimationFrame()
        {
            presenter.UpdateBlob(blobMinAreaSlider.Value);
            foreach (Border inputCell in blobInputCells)
            {
                inputCell.SetResourceReference(Border.BorderBrushProperty, "OpenVision.Workbench.FieldBorderBrush");
                inputCell.BorderThickness = new Thickness(1);
            }

            for (int i = 0; i < presenter.BlobLabels.Count; i++)
            {
                BinaryLearnPresenter.CellKind kind = presenter.GetBlobCellKind(i);
                Brush background = kind switch
                {
                    BinaryLearnPresenter.CellKind.Background => Brushes.Black,
                    BinaryLearnPresenter.CellKind.Pending => new SolidColorBrush(Color.FromRgb(31, 41, 55)),
                    BinaryLearnPresenter.CellKind.Rejected => animationNeutralBrush,
                    BinaryLearnPresenter.CellKind.Candidate => animationCandidateBrush,
                    _ => animationPassBrush
                };
                PaintBlobCell(i, background, presenter.GetBlobCellText(i));
                if (kind != BinaryLearnPresenter.CellKind.Background && kind != BinaryLearnPresenter.CellKind.Pending && i < blobInputCells.Count)
                {
                    blobInputCells[i].BorderBrush = background;
                    blobInputCells[i].BorderThickness = presenter.BlobLabels[i] == presenter.VisibleBlobCount ? new Thickness(3) : new Thickness(2);
                }
            }

            txtBlobAnimationStatus.Text = presenter.BlobAnimationStatusText;
        }

        internal void UpdateContourGuide()
        {
            presenter.UpdateContour(GetSelectedContourDrawMode());
            txtContourFormula.Text = presenter.ContourFormulaText;
            txtContourMeaning.Text = presenter.ContourMeaningText;
            PaintContourAnimationFrame();
        }

        private void PaintContourAnimationFrame()
        {
            presenter.UpdateContour(GetSelectedContourDrawMode());
            Brush acceptedBrush = new SolidColorBrush(Color.FromRgb(229, 244, 247));
            foreach (Border inputCell in contourInputCells)
            {
                inputCell.SetResourceReference(Border.BorderBrushProperty, "OpenVision.Workbench.FieldBorderBrush");
                inputCell.BorderThickness = new Thickness(1);
            }

            for (int i = 0; i < presenter.ContourSamples.Count; i++)
            {
                if (presenter.IsContourInputHighlighted(i) && i < contourInputCells.Count)
                {
                    contourInputCells[i].BorderBrush = presenter.IsContourRegionAccepted(i) ? animationCandidateBrush : animationNeutralBrush;
                    contourInputCells[i].BorderThickness = new Thickness(2);
                }

                BinaryLearnPresenter.CellKind kind = presenter.GetContourCellKind(i);
                Brush background = kind switch
                {
                    BinaryLearnPresenter.CellKind.Background => Brushes.Black,
                    BinaryLearnPresenter.CellKind.Rejected => animationNeutralBrush,
                    BinaryLearnPresenter.CellKind.Contour => animationCandidateBrush,
                    BinaryLearnPresenter.CellKind.Box => animationPassBrush,
                    _ => acceptedBrush
                };
                PaintContourCell(i, background, presenter.GetContourCellText(i));
            }

            txtContourAnimationStatus.Text = presenter.ContourAnimationStatusText;
        }

        private void ResetMorphologyAnimation()
        {
            morphologyAnimationTimer.Stop();
            btnMorphologyPlay.Content = PlayText;
            presenter.ResetMorphologyAnimation();
            PaintMorphologyAnimationFrame();
        }

        private void AdvanceMorphologyAnimation()
        {
            presenter.AdvanceMorphologyAnimation();
            PaintMorphologyAnimationFrame();
            if (presenter.IsMorphologyAnimationComplete)
            {
                morphologyAnimationTimer.Stop();
                btnMorphologyPlay.Content = PlayText;
            }
        }

        private void ResetBlobAnimation()
        {
            blobAnimationTimer.Stop();
            btnBlobPlay.Content = PlayText;
            presenter.ResetBlobAnimation();
            PaintBlobAnimationFrame();
        }

        private void AdvanceBlobAnimation()
        {
            presenter.AdvanceBlobAnimation();
            PaintBlobAnimationFrame();
            if (presenter.IsBlobAnimationComplete)
            {
                blobAnimationTimer.Stop();
                btnBlobPlay.Content = PlayText;
            }
        }

        private void ResetContourAnimation()
        {
            contourAnimationTimer.Stop();
            btnContourPlay.Content = PlayText;
            presenter.ResetContourAnimation();
            PaintContourAnimationFrame();
        }

        private void AdvanceContourAnimation()
        {
            presenter.AdvanceContourAnimation();
            PaintContourAnimationFrame();
            if (presenter.IsContourAnimationComplete)
            {
                contourAnimationTimer.Stop();
                btnContourPlay.Content = PlayText;
            }
        }

        private static Border CreateBinaryCell(int value)
        {
            TextBlock textBlock = new()
            {
                Text = value > 0 ? "1" : "0",
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };

            Border cell = new()
            {
                Height = 28,
                Margin = new Thickness(0, 0, 5, 5),
                CornerRadius = new CornerRadius(3),
                BorderThickness = new Thickness(1),
                Background = CreateGrayBrush(value),
                Child = textBlock
            };

            cell.SetResourceReference(Border.BorderBrushProperty, "OpenVision.Workbench.FieldBorderBrush");
            textBlock.Foreground = GetContrastBrush(cell.Background);
            return cell;
        }

        private void PaintBlobCell(int index, Brush background, string text)
        {
            blobOutputCells[index].Background = background;
            blobOutputTexts[index].Foreground = GetContrastBrush(background);
            blobOutputTexts[index].Text = text;
        }

        private void PaintContourCell(int index, Brush background, string text)
        {
            contourOutputCells[index].Background = background;
            contourOutputTexts[index].Foreground = GetContrastBrush(background);
            contourOutputTexts[index].Text = text;
        }

        private void MorphologyAnimationTimer_Tick(object sender, EventArgs e)
        {
            AdvanceMorphologyAnimation();
        }

        private void BlobAnimationTimer_Tick(object sender, EventArgs e)
        {
            AdvanceBlobAnimation();
        }

        private void ContourAnimationTimer_Tick(object sender, EventArgs e)
        {
            AdvanceContourAnimation();
        }

        private void MorphologyModeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (IsLoaded)
            {
                UpdateMorphologyGuide();
            }
        }

        private void MorphologyPlayButton_Click(object sender, RoutedEventArgs e)
        {
            if (morphologyAnimationTimer.IsEnabled)
            {
                morphologyAnimationTimer.Stop();
                btnMorphologyPlay.Content = PlayText;
                return;
            }

            if (presenter.IsMorphologyAnimationComplete)
            {
                ResetMorphologyAnimation();
            }

            morphologyAnimationTimer.Start();
            btnMorphologyPlay.Content = LocalizedText("Learn.Binary.Button.Pause");
        }

        private void MorphologyStepButton_Click(object sender, RoutedEventArgs e)
        {
            morphologyAnimationTimer.Stop();
            btnMorphologyPlay.Content = PlayText;
            AdvanceMorphologyAnimation();
        }

        private void MorphologyResetButton_Click(object sender, RoutedEventArgs e)
        {
            ResetMorphologyAnimation();
        }

        private void BlobPlayButton_Click(object sender, RoutedEventArgs e)
        {
            if (blobAnimationTimer.IsEnabled)
            {
                blobAnimationTimer.Stop();
                btnBlobPlay.Content = PlayText;
                return;
            }

            if (presenter.IsBlobAnimationComplete)
            {
                ResetBlobAnimation();
            }

            blobAnimationTimer.Start();
            btnBlobPlay.Content = LocalizedText("Learn.Binary.Button.Pause");
        }

        private void BlobStepButton_Click(object sender, RoutedEventArgs e)
        {
            blobAnimationTimer.Stop();
            btnBlobPlay.Content = PlayText;
            AdvanceBlobAnimation();
        }

        private void BlobResetButton_Click(object sender, RoutedEventArgs e)
        {
            ResetBlobAnimation();
        }

        private void ContourPlayButton_Click(object sender, RoutedEventArgs e)
        {
            if (contourAnimationTimer.IsEnabled)
            {
                contourAnimationTimer.Stop();
                btnContourPlay.Content = PlayText;
                return;
            }

            if (presenter.IsContourAnimationComplete)
            {
                ResetContourAnimation();
            }

            contourAnimationTimer.Start();
            btnContourPlay.Content = LocalizedText("Learn.Binary.Button.Pause");
        }

        private void ContourStepButton_Click(object sender, RoutedEventArgs e)
        {
            contourAnimationTimer.Stop();
            btnContourPlay.Content = PlayText;
            AdvanceContourAnimation();
        }

        private void ContourResetButton_Click(object sender, RoutedEventArgs e)
        {
            ResetContourAnimation();
        }

        private void BlobMinAreaSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (IsLoaded)
            {
                UpdateBlobGuide();
            }
        }

        private void ContourDrawModeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (IsLoaded)
            {
                contourAnimationTimer.Stop();
                btnContourPlay.Content = PlayText;
                presenter.CompleteContourAnimation();
                UpdateContourGuide();
            }
        }

        private string GetSelectedMorphologyMode()
        {
            return (morphologyModeCombo.SelectedItem as ComboBoxItem)?.Tag as string ?? "Erosion";
        }

        private string GetSelectedContourDrawMode()
        {
            return (contourDrawModeCombo.SelectedItem as ComboBoxItem)?.Tag as string ?? "Contour";
        }

        private void OpenRelatedToolButton_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button button
                && Enum.TryParse(Convert.ToString(button.Tag, CultureInfo.InvariantCulture), out VISION_MENU menu))
            {
                // Keep callback-first ordering: a failed Tool open must not display a successful-open hint.
                openRelatedToolAction?.Invoke(menu);
                if (menu == VISION_MENU.Morphology && ReferenceEquals(button, btnMorphologyOpenTool))
                {
                    morphologyToolOpened = true;
                    txtMorphologyToolLocationTitle.Text = BinaryLearnPresenter.MorphologyOpenedTitle;
                    txtMorphologyToolLocationDetail.Text = BinaryLearnPresenter.MorphologyOpenedDetail;
                    return;
                }

                if (menu == VISION_MENU.Blob && ReferenceEquals(button, btnBlobOpenTool))
                {
                    blobToolOpened = true;
                    txtBlobToolLocationTitle.Text = BinaryLearnPresenter.BlobOpenedTitle;
                    txtBlobToolLocationDetail.Text = BinaryLearnPresenter.BlobOpenedDetail;
                    return;
                }

                if (menu == VISION_MENU.Contour && ReferenceEquals(button, btnContourOpenTool))
                {
                    contourToolOpened = true;
                    txtContourToolLocationTitle.Text = BinaryLearnPresenter.ContourOpenedTitle;
                    txtContourToolLocationDetail.Text = BinaryLearnPresenter.ContourOpenedDetail;
                }
            }
        }
    }
}
