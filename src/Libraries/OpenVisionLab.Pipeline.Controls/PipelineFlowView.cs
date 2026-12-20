using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace OpenVisionLab.Pipeline.Controls
{
    public sealed class PipelineFlowView : UserControl
    {
        private static readonly Brush DefaultSurfaceBrush = new SolidColorBrush(Color.FromRgb(255, 255, 255));
        private Brush SurfaceBrush => TryFindResource("OpenVision.Workbench.RaisedBrush") as Brush ?? DefaultSurfaceBrush;
        private static readonly Brush DefaultPanelBrush = new SolidColorBrush(Color.FromRgb(243, 246, 248));
        private Brush PanelBrush => TryFindResource("OpenVision.Workbench.PanelBrush") as Brush ?? DefaultPanelBrush;
        private static readonly Brush DefaultFlowBorderBrush = new SolidColorBrush(Color.FromRgb(214, 225, 230));
        private Brush FlowBorderBrush => TryFindResource("OpenVision.Workbench.LineAltBrush") as Brush ?? DefaultFlowBorderBrush;
        private static readonly Brush DefaultAccentBrush = new SolidColorBrush(Color.FromRgb(21, 124, 134));
        private Brush AccentBrush => TryFindResource("OpenVision.Workbench.AccentOnSoftBrush") as Brush ?? DefaultAccentBrush;
        private static readonly Brush DefaultMutedBrush = new SolidColorBrush(Color.FromRgb(92, 111, 130));
        private Brush MutedBrush => TryFindResource("OpenVision.Workbench.SecondaryTextBrush") as Brush ?? DefaultMutedBrush;
        private static readonly Brush DefaultSelectedBrush = new SolidColorBrush(Color.FromRgb(216, 236, 238));
        private Brush SelectedBrush => TryFindResource("OpenVision.Workbench.AccentSoftBrush") as Brush ?? DefaultSelectedBrush;
        private static readonly Brush DefaultSelectedBorderBrush = new SolidColorBrush(Color.FromRgb(21, 124, 134));
        private Brush SelectedBorderBrush => TryFindResource("OpenVision.Workbench.AccentLineBrush") as Brush ?? DefaultSelectedBorderBrush;
        private static readonly Brush DefaultBranchBrush = new SolidColorBrush(Color.FromRgb(173, 96, 0));
        private Brush BranchBrush => TryFindResource("OpenVision.Workbench.StaleBrush") as Brush ?? DefaultBranchBrush;
        private static readonly Brush DefaultBranchBackgroundBrush = new SolidColorBrush(Color.FromRgb(255, 244, 224));
        private Brush BranchBackgroundBrush => TryFindResource("OpenVision.Workbench.StaleSoftBrush") as Brush ?? DefaultBranchBackgroundBrush;
        private static readonly Brush DefaultMissingInputBrush = new SolidColorBrush(Color.FromRgb(176, 66, 48));
        private Brush MissingInputBrush => TryFindResource("OpenVision.Workbench.NgBrush") as Brush ?? DefaultMissingInputBrush;
        private static readonly Brush DefaultMissingInputBackgroundBrush = new SolidColorBrush(Color.FromRgb(253, 237, 234));
        private Brush MissingInputBackgroundBrush => TryFindResource("OpenVision.Workbench.NgSoftBrush") as Brush ?? DefaultMissingInputBackgroundBrush;

        private readonly StackPanel stepPanel;
        private readonly TextBlock emptyText;
        private readonly Dictionary<int, Border> rowBorders = new Dictionary<int, Border>();
        private readonly Dictionary<int, Border> cardBorders = new Dictionary<int, Border>();
        private readonly Dictionary<int, Border> inputBorders = new Dictionary<int, Border>();
        private readonly Dictionary<int, Border> outputBorders = new Dictionary<int, Border>();
        private readonly List<PipelineFlowStepItem> steps = new List<PipelineFlowStepItem>();
        private bool languageChangedSubscribed;

        public event EventHandler<PipelineFlowStepSelectedEventArgs> StepSelected;

        public PipelineFlowView()
        {
            Background = DefaultPanelBrush;

            Grid root = new Grid();

            ScrollViewer scrollViewer = new ScrollViewer
            {
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Padding = new Thickness(2)
            };

            stepPanel = new StackPanel
            {
                Orientation = Orientation.Vertical
            };

            emptyText = new TextBlock
            {
                Text = OpenVisionLanguageService.T("PipelineFlow.NoSteps"),
                Foreground = MutedBrush,
                FontSize = 12,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(12)
            };

            scrollViewer.Content = stepPanel;
            root.Children.Add(scrollViewer);
            Content = root;

            SubscribeLanguageChanged();
            Loaded += (sender, e) => { SubscribeLanguageChanged(); RefreshPalette(); };
            Unloaded += (sender, e) => UnsubscribeLanguageChanged();
        }

        public int SelectedIndex { get; private set; } = -1;

        public PipelineFlowPreviewMode SelectedPreviewMode { get; private set; } = PipelineFlowPreviewMode.Overlay;

        public void SetSteps(IEnumerable<PipelineFlowStepItem> items)
        {
            steps.Clear();
            if (items != null)
            {
                steps.AddRange(items.Where(item => item != null));
            }

            Rebuild();
        }

        public void SelectStep(int index)
        {
            SelectStep(index, SelectedPreviewMode);
        }

        public void SelectStep(int index, PipelineFlowPreviewMode mode)
        {
            SelectedIndex = index;
            SelectedPreviewMode = mode;
            foreach (PipelineFlowStepItem step in steps)
            {
                step.IsSelected = step.Index == index;
            }

            UpdateSelectionVisuals();
        }

        private void Rebuild()
        {
            stepPanel.Children.Clear();
            rowBorders.Clear();
            cardBorders.Clear();
            inputBorders.Clear();
            outputBorders.Clear();

            if (steps.Count == 0)
            {
                stepPanel.Children.Add(emptyText);
                return;
            }

            foreach (PipelineFlowStepItem step in steps)
            {
                stepPanel.Children.Add(CreateStepRow(step));
            }

            UpdateSelectionVisuals();
        }

        protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
        {
            base.OnPropertyChanged(e);
            if (e.Property == BackgroundProperty && IsLoaded) RefreshPalette();
        }

        private void RefreshPalette()
        {
            emptyText.Foreground = MutedBrush;
            Rebuild();
        }

        private void OnLanguageChanged(object sender, EventArgs e)
        {
            emptyText.Text = OpenVisionLanguageService.T("PipelineFlow.NoSteps");
            Rebuild();
        }

        private void SubscribeLanguageChanged()
        {
            if (languageChangedSubscribed)
            {
                return;
            }

            OpenVisionLanguageService.LanguageChanged += OnLanguageChanged;
            languageChangedSubscribed = true;
        }

        private void UnsubscribeLanguageChanged()
        {
            if (!languageChangedSubscribed)
            {
                return;
            }

            OpenVisionLanguageService.LanguageChanged -= OnLanguageChanged;
            languageChangedSubscribed = false;
        }

        private FrameworkElement CreateStepRow(PipelineFlowStepItem step)
        {
            Border row = new Border
            {
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Margin = new Thickness(0, 0, 0, 8),
                Padding = new Thickness(0),
                Cursor = Cursors.Hand,
                Tag = step
            };

            Grid layout = new Grid();
            layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            Border card = CreateStepCard(step);
            Grid.SetRow(card, 0);
            layout.Children.Add(card);

            Grid layerFlow = new Grid
            {
                Margin = new Thickness(0, 4, 0, 0)
            };
            layerFlow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            layerFlow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(18) });
            layerFlow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Border input = CreateLayerPill(ResolveInputPillLabel(step), step.InputLayer, step.HasInputImage, true, step.IsBranch, step.IsInputMissing, step.ExpectedInputLayer);
            Grid.SetColumn(input, 0);
            layerFlow.Children.Add(input);

            FrameworkElement arrow = CreateArrow(step.IsBranch);
            Grid.SetColumn(arrow, 1);
            layerFlow.Children.Add(arrow);

            Border output = CreateLayerPill(OpenVisionLanguageService.T("PipelineFlow.Output"), step.OutputLayer, step.HasOutputImage, false, false, false, null);
            Grid.SetColumn(output, 2);
            layerFlow.Children.Add(output);

            Grid.SetRow(layerFlow, 1);
            layout.Children.Add(layerFlow);

            row.Child = layout;
            row.MouseLeftButtonDown += (sender, args) =>
            {
                RaiseStepSelected(step, PipelineFlowPreviewMode.Overlay);
            };
            card.MouseLeftButtonDown += (sender, args) =>
            {
                args.Handled = true;
                RaiseStepSelected(step, PipelineFlowPreviewMode.Overlay);
            };
            input.MouseLeftButtonDown += (sender, args) =>
            {
                args.Handled = true;
                RaiseStepSelected(step, PipelineFlowPreviewMode.Input);
            };
            output.MouseLeftButtonDown += (sender, args) =>
            {
                args.Handled = true;
                RaiseStepSelected(step, PipelineFlowPreviewMode.Output);
            };

            rowBorders[step.Index] = row;
            cardBorders[step.Index] = card;
            inputBorders[step.Index] = input;
            outputBorders[step.Index] = output;
            return row;
        }

        private void RaiseStepSelected(PipelineFlowStepItem step, PipelineFlowPreviewMode mode)
        {
            if (step == null)
            {
                return;
            }

            SelectStep(step.Index, mode);
            StepSelected?.Invoke(this, new PipelineFlowStepSelectedEventArgs(step.Index, mode));
        }

        private Border CreateLayerPill(string label, string layerName, bool hasImage, bool isInput, bool isBranch, bool isMissingInput, string expectedInputLayer)
        {
            Brush background = ResolveLayerBackgroundBrush(hasImage, isInput, isBranch, isMissingInput);
            Brush foreground = isMissingInput
                ? MissingInputBrush
                : hasImage
                ? (isInput ? (TryFindResource("OpenVision.Workbench.OkBrush") as Brush ?? new SolidColorBrush(Color.FromRgb(13, 122, 85))) : (TryFindResource("OpenVision.Workbench.AccentOnSoftBrush") as Brush ?? new SolidColorBrush(Color.FromRgb(21, 124, 134))))
                : MutedBrush;
            if (isInput && isBranch && !isMissingInput)
            {
                background = BranchBackgroundBrush;
                foreground = BranchBrush;
            }

            StackPanel content = new StackPanel
            {
                Orientation = Orientation.Vertical
            };
            content.Children.Add(new TextBlock
            {
                Text = label,
                Foreground = foreground,
                FontSize = 10,
                FontWeight = FontWeights.Bold,
                TextAlignment = TextAlignment.Center,
                Margin = new Thickness(0, 0, 0, 1)
            });
            content.Children.Add(new TextBlock
            {
                Text = string.IsNullOrWhiteSpace(layerName) ? "-" : layerName.Trim(),
                TextWrapping = TextWrapping.Wrap,
                Foreground = foreground,
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                TextAlignment = TextAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            content.Children.Add(new TextBlock
            {
                Visibility = hasImage && !isMissingInput ? Visibility.Collapsed : Visibility.Visible,
                Text = ResolveLayerActionText(hasImage, isInput, isMissingInput),
                Foreground = foreground,
                FontSize = 10,
                FontWeight = FontWeights.Normal,
                TextAlignment = TextAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(0, 1, 0, 0),
                Opacity = hasImage ? 0.95 : 0.75
            });

            return new Border
            {
                Background = background,
                BorderBrush = ResolveLayerBorderBrush(hasImage, isInput, isBranch, isMissingInput),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(4),
                MinHeight = 34,
                Padding = new Thickness(3, 2, 3, 2),
                Cursor = Cursors.Hand,
                ToolTip = BuildLayerToolTip(label, layerName, isInput, isBranch, expectedInputLayer),
                Child = content
            };
        }

        private static string ResolveLayerActionText(bool hasImage, bool isInput, bool isMissingInput)
        {
            if (isMissingInput)
            {
                return OpenVisionLanguageService.T("PipelineReview.Status.InputMissing");
            }

            if (!hasImage)
            {
                return OpenVisionLanguageService.T("PipelineFlow.RunPreviewRequired");
            }

            return isInput
                ? OpenVisionLanguageService.T("PipelineFlow.ViewInputImage")
                : OpenVisionLanguageService.T("PipelineFlow.ViewOutputImage");
        }

        private FrameworkElement CreateArrow(bool isBranch)
        {
            Brush brush = isBranch ? BranchBrush : MutedBrush;
            return new Path
            {
                Data = Geometry.Parse("M 4 9 H 15 M 11 5 L 16 9 L 11 13"),
                Stroke = brush,
                StrokeThickness = 1.6,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round,
                Width = 20,
                Height = 18,
                Stretch = Stretch.None,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                UseLayoutRounding = true
            };
        }

        private static string ResolveInputPillLabel(PipelineFlowStepItem step)
        {
            if (step == null)
            {
                return OpenVisionLanguageService.T("PipelineFlow.Input");
            }

            if (step.IsBranch)
            {
                return OpenVisionLanguageService.T("PipelineFlow.BranchInput");
            }

            return string.IsNullOrWhiteSpace(step.ExpectedInputLayer)
                ? OpenVisionLanguageService.T("PipelineFlow.SourceImage")
                : OpenVisionLanguageService.T("PipelineFlow.PreviousOutput");
        }

        private Border CreateStepCard(PipelineFlowStepItem step)
        {
            Grid cardGrid = new Grid();
            cardGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            cardGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            cardGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            cardGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            cardGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            TextBlock name = new TextBlock
            {
                Text = FormatStepName(step),
                TextWrapping = TextWrapping.Wrap,
                Foreground = AccentBrush,
                FontSize = 12,
                FontWeight = FontWeights.Bold,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(0, 0, 8, 1)
            };
            Grid.SetColumn(name, 0);
            Grid.SetRow(name, 0);
            cardGrid.Children.Add(name);

            StackPanel badgePanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right
            };
            if (step.IsBranch)
            {
                badgePanel.Children.Add(CreateFlowBadge(OpenVisionLanguageService.T("PipelineFlow.Branch")));
            }

            badgePanel.Children.Add(CreateStatusBadge(step.Status, step.StatusText));
            Grid.SetColumn(badgePanel, 1);
            Grid.SetRow(badgePanel, 0);
            cardGrid.Children.Add(badgePanel);

            TextBlock tool = new TextBlock
            {
                Text = SafeText(step.ToolType, "Tool"),
                Foreground = MutedBrush,
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            Grid.SetColumn(tool, 0);
            Grid.SetColumnSpan(tool, 2);
            Grid.SetRow(tool, 1);
            cardGrid.Children.Add(tool);

            if (!string.IsNullOrWhiteSpace(step.FlowStateText))
            {
                TextBlock flowState = new TextBlock
                {
                    Text = step.FlowStateText.Trim(),
                    Foreground = step.IsInputMissing ? MissingInputBrush : step.IsBranch ? BranchBrush : MutedBrush,
                    FontSize = 10,
                    FontWeight = FontWeights.SemiBold,
                    TextWrapping = TextWrapping.Wrap,
                    ToolTip = step.FlowStateText.Trim(),
                    Margin = new Thickness(0, 3, 0, 0)
                };
                Grid.SetColumn(flowState, 0);
                Grid.SetColumnSpan(flowState, 2);
                Grid.SetRow(flowState, 2);
                cardGrid.Children.Add(flowState);
            }

            return new Border
            {
                Background = SurfaceBrush,
                BorderBrush = FlowBorderBrush,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(4),
                MinHeight = 44,
                Padding = new Thickness(6, 4, 6, 4),
                Cursor = Cursors.Hand,
                ToolTip = BuildStepToolTip(step),
                Child = cardGrid
            };
        }

        private Border CreateFlowBadge(string text)
        {
            return new Border
            {
                Background = BranchBrush,
                CornerRadius = new CornerRadius(3),
                Padding = new Thickness(5, 2, 5, 2),
                Margin = new Thickness(0, 0, 4, 0),
                Child = new TextBlock
                {
                    Text = SafeText(text, "BRANCH"),
                    Foreground = Brushes.White,
                    FontSize = 10,
                    FontWeight = FontWeights.Bold,
                    TextTrimming = TextTrimming.CharacterEllipsis
                }
            };
        }

        private Border CreateStatusBadge(PipelineFlowStepStatus status, string statusText)
        {
            Brush brush = ResolveStatusBrush(status);
            return new Border
            {
                Background = brush,
                CornerRadius = new CornerRadius(3),
                Padding = new Thickness(6, 2, 6, 2),
                Child = new TextBlock
                {
                    Text = SafeText(statusText, FormatStatus(status)),
                    Foreground = Brushes.White,
                    FontSize = 10,
                    FontWeight = FontWeights.Bold,
                    TextTrimming = TextTrimming.CharacterEllipsis
                }
            };
        }

        private void UpdateSelectionVisuals()
        {
            foreach (PipelineFlowStepItem step in steps)
            {
                bool selected = step.Index == SelectedIndex;
                if (rowBorders.TryGetValue(step.Index, out Border row))
                {
                    row.Background = selected ? SelectedBrush : Brushes.Transparent;
                    row.Padding = new Thickness(0);
                    row.BorderThickness = selected ? new Thickness(1) : new Thickness(0);
                    row.BorderBrush = selected ? SelectedBorderBrush : Brushes.Transparent;
                }

                if (cardBorders.TryGetValue(step.Index, out Border card))
                {
                    bool overlaySelected = selected && SelectedPreviewMode == PipelineFlowPreviewMode.Overlay;
                    card.BorderBrush = overlaySelected ? SelectedBorderBrush : step.IsBranch ? BranchBrush : FlowBorderBrush;
                    card.BorderThickness = overlaySelected ? new Thickness(2) : new Thickness(step.IsBranch ? 1.5 : 1);
                }

                if (inputBorders.TryGetValue(step.Index, out Border input))
                {
                    bool inputSelected = selected && SelectedPreviewMode == PipelineFlowPreviewMode.Input;
                    input.Background = inputSelected ? SelectedBrush : ResolveLayerBackgroundBrush(step.HasInputImage, true, step.IsBranch, step.IsInputMissing);
                    input.BorderBrush = inputSelected ? SelectedBorderBrush : ResolveLayerBorderBrush(step.HasInputImage, true, step.IsBranch, step.IsInputMissing);
                    input.BorderThickness = inputSelected ? new Thickness(2) : new Thickness(1);
                }

                if (outputBorders.TryGetValue(step.Index, out Border output))
                {
                    bool outputSelected = selected && SelectedPreviewMode == PipelineFlowPreviewMode.Output;
                    output.Background = outputSelected ? SelectedBrush : ResolveLayerBackgroundBrush(step.HasOutputImage, false, false, false);
                    output.BorderBrush = outputSelected ? SelectedBorderBrush : ResolveLayerBorderBrush(step.HasOutputImage, false, false, false);
                    output.BorderThickness = outputSelected ? new Thickness(2) : new Thickness(1);
                }
            }
        }

        private Brush ResolveLayerBackgroundBrush(bool hasImage, bool isInput, bool isBranch, bool isMissingInput)
        {
            if (isMissingInput)
            {
                return MissingInputBackgroundBrush;
            }

            if (isInput && isBranch)
            {
                return BranchBackgroundBrush;
            }

            if (!hasImage)
            {
                return (TryFindResource("OpenVision.Workbench.PanelAltBrush") as Brush ?? new SolidColorBrush(Color.FromRgb(248, 250, 252)));
            }

            return isInput
                ? (TryFindResource("OpenVision.Workbench.OkSoftBrush") as Brush ?? new SolidColorBrush(Color.FromRgb(225, 246, 235)))
                : (TryFindResource("OpenVision.Workbench.AccentSoftBrush") as Brush ?? new SolidColorBrush(Color.FromRgb(216, 236, 238)));
        }

        private Brush ResolveLayerBorderBrush(bool hasImage, bool isInput, bool isBranch, bool isMissingInput)
        {
            if (isMissingInput)
            {
                return MissingInputBrush;
            }

            if (isInput && isBranch)
            {
                return BranchBrush;
            }

            if (!hasImage)
            {
                return FlowBorderBrush;
            }

            return isInput
                ? (TryFindResource("OpenVision.Workbench.OkBrush") as Brush ?? new SolidColorBrush(Color.FromRgb(13, 122, 85)))
                : (TryFindResource("OpenVision.Workbench.AccentOnSoftBrush") as Brush ?? new SolidColorBrush(Color.FromRgb(21, 124, 134)));
        }

        private Brush ResolveStatusBrush(PipelineFlowStepStatus status)
        {
            switch (status)
            {
                case PipelineFlowStepStatus.Passed:
                    return new SolidColorBrush(Color.FromRgb(13, 122, 85));
                case PipelineFlowStepStatus.Error:
                    return new SolidColorBrush(Color.FromRgb(210, 45, 45));
                case PipelineFlowStepStatus.Failed:
                case PipelineFlowStepStatus.Timeout:
                    return new SolidColorBrush(Color.FromRgb(205, 58, 58));
                case PipelineFlowStepStatus.Canceled:
                    return new SolidColorBrush(Color.FromRgb(145, 70, 70));
                case PipelineFlowStepStatus.Running:
                    return new SolidColorBrush(Color.FromRgb(220, 135, 30));
                case PipelineFlowStepStatus.Loaded:
                    return new SolidColorBrush(Color.FromRgb(21, 124, 134));
                case PipelineFlowStepStatus.MissingInput:
                    return MissingInputBrush;
                case PipelineFlowStepStatus.Skipped:
                    return new SolidColorBrush(Color.FromRgb(120, 128, 138));
                default:
                    return new SolidColorBrush(Color.FromRgb(116, 128, 142));
            }
        }

        private static string FormatStatus(PipelineFlowStepStatus status)
        {
            switch (status)
            {
                case PipelineFlowStepStatus.Passed:
                    return "OK";
                case PipelineFlowStepStatus.Error:
                    return "ERR";
                case PipelineFlowStepStatus.Failed:
                    return "NG";
                case PipelineFlowStepStatus.Running:
                    return "RUN";
                case PipelineFlowStepStatus.Loaded:
                    return "LOAD";
                case PipelineFlowStepStatus.Skipped:
                    return "SKIP";
                case PipelineFlowStepStatus.Canceled:
                    return "CANCEL";
                case PipelineFlowStepStatus.Timeout:
                    return "TIME";
                case PipelineFlowStepStatus.MissingInput:
                    return OpenVisionLanguageService.T("PipelineReview.Status.InputMissing");
                default:
                    return "WAIT";
            }
        }

        private static string SafeText(string text, string fallback)
        {
            return string.IsNullOrWhiteSpace(text) ? fallback : text.Trim();
        }

        private static string BuildLayerToolTip(string label, string layerName, bool isInput, bool isBranch, string expectedInputLayer)
        {
            string text = string.Format(
                CultureInfo.CurrentCulture,
                OpenVisionLanguageService.T("PipelineFlow.LayerTooltip"),
                label,
                SafeText(layerName, "-"));
            text += Environment.NewLine + (isInput
                ? OpenVisionLanguageService.T("PipelineFlow.ViewInputImage")
                : OpenVisionLanguageService.T("PipelineFlow.ViewOutputImage"));

            if (isInput && isBranch)
            {
                text += Environment.NewLine + string.Format(
                    CultureInfo.CurrentCulture,
                    OpenVisionLanguageService.T("PipelineFlow.BranchInputTooltip"),
                    SafeText(layerName, "-"),
                    SafeText(expectedInputLayer, "-"));
            }

            return text;
        }

        private static string BuildStepToolTip(PipelineFlowStepItem step)
        {
            if (step == null)
            {
                return OpenVisionLanguageService.T("PipelineFlow.OverlayTooltip");
            }

            string text = OpenVisionLanguageService.T("PipelineFlow.OverlayTooltip");
            if (step.IsBranch)
            {
                text += Environment.NewLine + string.Format(
                    CultureInfo.CurrentCulture,
                    OpenVisionLanguageService.T("PipelineFlow.BranchStepTooltip"),
                    SafeText(step.InputLayer, "-"),
                    SafeText(step.ExpectedInputLayer, "-"));
            }

            return text;
        }

        private static string FormatStepName(PipelineFlowStepItem step)
        {
            string name = SafeText(step?.Name, "Step");
            if (HasNumberPrefix(name))
            {
                return name;
            }

            int index = step == null ? 0 : step.Index + 1;
            return $"{index:00} {name}";
        }

        private static bool HasNumberPrefix(string text)
        {
            return !string.IsNullOrWhiteSpace(text)
                && text.Length >= 2
                && char.IsDigit(text[0])
                && char.IsDigit(text[1])
                && (text.Length == 2 || char.IsWhiteSpace(text[2]) || text[2] == '.' || text[2] == '_' || text[2] == '-');
        }
    }
}
