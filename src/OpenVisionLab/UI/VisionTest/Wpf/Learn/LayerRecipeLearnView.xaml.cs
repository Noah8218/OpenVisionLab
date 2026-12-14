using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using static OpenVisionLab.LearnCellVisuals;

namespace OpenVisionLab
{
    /// <summary>Owns the Layer/Recipe lesson controls and timer; the presenter owns its teaching routes.</summary>
    public sealed partial class LayerRecipeLearnView : UserControl
    {
        private readonly LayerRecipeLearnPresenter presenter = new();
        private VisionToolLanguageChangeController languageChangeController;
        private readonly DispatcherTimer layerRecipeAnimationTimer;
        private readonly List<Border> layerRecipeLayerCells = new();
        private readonly List<TextBlock> layerRecipeLayerTexts = new();
        private readonly List<Border> layerRecipeFlowCells = new();
        private readonly List<TextBlock> layerRecipeFlowTexts = new();
        private bool isLayerRecipeAnimationAdvancing;
        private readonly Brush animationNeutralBrush;
        private readonly Brush animationCandidateBrush;
        private readonly Brush animationPassBrush;

        public LayerRecipeLearnView()
        {
            InitializeComponent();
            animationNeutralBrush = (Brush)FindResource("Learn.Animation.NeutralBrush");
            animationCandidateBrush = (Brush)FindResource("Learn.Animation.CandidateBrush");
            animationPassBrush = (Brush)FindResource("Learn.Animation.PassBrush");
            layerRecipeAnimationTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(520) };
            BuildLayerRecipeCells();
            layerRecipeStepSlider.Value = 2;
            UpdateLayerRecipeGuide();
            Loaded += OnLoaded;
            Unloaded += OnUnloaded;
        }

        internal double LayerRecipeSelectedStepForTest
        {
            get => layerRecipeStepSlider.Value;
            set => layerRecipeStepSlider.Value = Math.Max(1, Math.Min(4, value));
        }

        internal string LayerRecipeFormulaTextForTest => txtLayerRecipeFormula.Text ?? string.Empty;

        internal int LayerRecipeAnimationStepForTest => presenter.AnimationStep;

        internal string LayerRecipeAnimationStatusTextForTest => txtLayerRecipeAnimationStatus.Text ?? string.Empty;

        internal void RefreshSelection()
        {
            UpdateLayerRecipeGuide();
        }

        internal void StopAnimation()
        {
            layerRecipeAnimationTimer.Stop();
        }

        private void RefreshLanguage()
        {
            UpdateLayerRecipeGuide();
            btnLayerRecipePlay.Content = OpenVisionLanguageService.T(layerRecipeAnimationTimer.IsEnabled ? "Learn.Binary.Button.Pause" : "Learn.Binary.Button.Play");
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            languageChangeController ??= VisionToolLanguageChangeController.Attach(RefreshLanguage);
            RefreshLanguage();
            layerRecipeAnimationTimer.Tick += LayerRecipeAnimationTimer_Tick;
        }

        private void OnUnloaded(object sender, RoutedEventArgs e)
        {
            languageChangeController?.Dispose();
            languageChangeController = null;
            // A detached View retires its timer; rehosting preserves selection without restarting playback.
            StopAnimation();
            layerRecipeAnimationTimer.Tick -= LayerRecipeAnimationTimer_Tick;
            btnLayerRecipePlay.Content = OpenVisionLanguageService.T("Learn.Binary.Button.Play");
        }

        internal void ResetLayerRecipeAnimationForTest()
        {
            ResetLayerRecipeAnimation();
        }

        internal void AdvanceLayerRecipeAnimationForTest()
        {
            AdvanceLayerRecipeAnimation();
        }

        internal void ToggleLayerRecipeAnimationForTest()
        {
            LayerRecipePlayButton_Click(this, new RoutedEventArgs());
        }

        private void BuildLayerRecipeCells()
        {
            layerRecipeLayerGrid.Children.Clear();
            layerRecipeFlowGrid.Children.Clear();
            layerRecipeLayerCells.Clear();
            layerRecipeLayerTexts.Clear();
            layerRecipeFlowCells.Clear();
            layerRecipeFlowTexts.Clear();

            foreach (string layer in presenter.Layers)
            {
                Border cell = CreateSmallValueCell(layer, 230);
                TextBlock text = (TextBlock)cell.Child;
                layerRecipeLayerGrid.Children.Add(cell);
                layerRecipeLayerCells.Add(cell);
                layerRecipeLayerTexts.Add(text);
            }

            for (int i = 0; i < presenter.Steps.Count; i++)
            {
                AddLayerRecipeFlowCell((i + 1).ToString(CultureInfo.InvariantCulture));
                AddLayerRecipeFlowCell(presenter.Steps[i].Input);
                AddLayerRecipeFlowCell(presenter.Steps[i].Tool);
                AddLayerRecipeFlowCell(presenter.Steps[i].Output);
            }
        }

        private void AddLayerRecipeFlowCell(string text)
        {
            Border cell = CreateSmallValueCell(text, 230);
            TextBlock textBlock = (TextBlock)cell.Child;
            layerRecipeFlowGrid.Children.Add(cell);
            layerRecipeFlowCells.Add(cell);
            layerRecipeFlowTexts.Add(textBlock);
        }

        private void UpdateLayerRecipeGuide()
        {
            presenter.SelectStep(layerRecipeStepSlider.Value);
            txtLayerRecipeSelectedStep.Text = presenter.SelectedStepText;
            txtLayerRecipeFormula.Text = presenter.FormulaText;
            txtLayerRecipeMeaning.Text = presenter.MeaningText;
            txtLayerRecipeAnimationStatus.Text = presenter.AnimationStatusText;

            for (int i = 0; i < layerRecipeFlowCells.Count; i++)
            {
                bool selectedRow = presenter.IsSelectedFlowCell(i);
                layerRecipeFlowCells[i].SetResourceReference(Border.BackgroundProperty, selectedRow ? "Learn.Animation.CandidateBrush" : "OpenVision.Workbench.RaisedBrush");
                if (selectedRow) layerRecipeFlowTexts[i].Foreground = GetContrastBrush(layerRecipeFlowCells[i].Background);
                else layerRecipeFlowTexts[i].SetResourceReference(TextBlock.ForegroundProperty, "OpenVision.Workbench.TextBrush");
            }

            for (int i = 0; i < layerRecipeLayerCells.Count; i++)
            {
                bool routeLayer = presenter.IsRouteLayer(i);
                layerRecipeLayerCells[i].SetResourceReference(Border.BackgroundProperty, routeLayer ? "Learn.Animation.PassBrush" : "OpenVision.Workbench.RaisedBrush");
                if (routeLayer) layerRecipeLayerTexts[i].Foreground = GetContrastBrush(layerRecipeLayerCells[i].Background);
                else layerRecipeLayerTexts[i].SetResourceReference(TextBlock.ForegroundProperty, "OpenVision.Workbench.TextBrush");
            }
        }

        private void ResetLayerRecipeAnimation()
        {
            layerRecipeAnimationTimer.Stop();
            btnLayerRecipePlay.Content = OpenVisionLanguageService.T("Learn.Binary.Button.Play");
            presenter.ResetAnimation();
            txtLayerRecipeSelectedStep.Text = presenter.SelectedStepText;
            txtLayerRecipeAnimationStatus.Text = presenter.AnimationStatusText;

            for (int i = 0; i < layerRecipeFlowCells.Count; i++)
            {
                layerRecipeFlowCells[i].Background = animationNeutralBrush;
                layerRecipeFlowTexts[i].Foreground = GetContrastBrush(layerRecipeFlowCells[i].Background);
            }

            for (int i = 0; i < layerRecipeLayerCells.Count; i++)
            {
                layerRecipeLayerCells[i].Background = animationNeutralBrush;
                layerRecipeLayerTexts[i].Foreground = GetContrastBrush(layerRecipeLayerCells[i].Background);
            }
        }

        private void AdvanceLayerRecipeAnimation()
        {
            presenter.AdvanceAnimation();
            // Timer-driven slider synchronization must not be treated as a manual pause.
            isLayerRecipeAnimationAdvancing = true;
            try
            {
                layerRecipeStepSlider.Value = presenter.AnimationStep;
                UpdateLayerRecipeGuide();
            }
            finally
            {
                isLayerRecipeAnimationAdvancing = false;
            }
            if (presenter.IsAnimationComplete)
            {
                layerRecipeAnimationTimer.Stop();
                btnLayerRecipePlay.Content = OpenVisionLanguageService.T("Learn.Binary.Button.Play");
            }
        }

        private void LayerRecipeAnimationTimer_Tick(object sender, EventArgs e)
        {
            AdvanceLayerRecipeAnimation();
        }

        private void LayerRecipeStepSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (IsLoaded)
            {
                if (!isLayerRecipeAnimationAdvancing)
                {
                    layerRecipeAnimationTimer.Stop();
                    btnLayerRecipePlay.Content = OpenVisionLanguageService.T("Learn.Binary.Button.Play");
                }
                UpdateLayerRecipeGuide();
            }
        }

        private void LayerRecipePlayButton_Click(object sender, RoutedEventArgs e)
        {
            if (layerRecipeAnimationTimer.IsEnabled)
            {
                layerRecipeAnimationTimer.Stop();
                btnLayerRecipePlay.Content = OpenVisionLanguageService.T("Learn.Binary.Button.Play");
                return;
            }

            if (presenter.IsAnimationComplete)
            {
                ResetLayerRecipeAnimation();
            }

            btnLayerRecipePlay.Content = OpenVisionLanguageService.T("Learn.Binary.Button.Pause");
            layerRecipeAnimationTimer.Start();
        }

        private void LayerRecipeStepButton_Click(object sender, RoutedEventArgs e)
        {
            layerRecipeAnimationTimer.Stop();
            btnLayerRecipePlay.Content = OpenVisionLanguageService.T("Learn.Binary.Button.Play");
            AdvanceLayerRecipeAnimation();
        }

        private void LayerRecipeResetButton_Click(object sender, RoutedEventArgs e)
        {
            ResetLayerRecipeAnimation();
        }
    }
}
