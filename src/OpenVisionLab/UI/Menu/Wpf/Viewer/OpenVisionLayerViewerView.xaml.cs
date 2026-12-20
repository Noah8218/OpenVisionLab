using OpenVisionLab.Vision2D.Tool;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Threading;

namespace OpenVisionLab
{
    public sealed partial class OpenVisionLayerViewerView : UserControl, IOpenVisionDockedLayerViewer, INotifyPropertyChanged, IDisposable
    {
        private static readonly object liveInstancesSync = new();
        private static readonly List<WeakReference<OpenVisionLayerViewerView>> liveInstances = new();
        private readonly OpenVisionBitmapCanvasPresenter canvasPresenter;
        private readonly OpenVisionZoomableImageController fallbackImageZoomController;
        internal WorkbenchMaskCanvas MaskCanvas { get; }
        private DispatcherOperation pendingCanvasRefresh;
        private DispatcherOperation pendingOverlayRefresh;
        private Bitmap ownedLayerImage;
        private bool isCompactChrome;
        private OpenVisionWorkbenchViewerPane mainPane;
        private Bitmap lastMainSourceImage;
        private string lastMainSource;
        private bool disposed;
        private bool updatingMainImage;
        private bool showingCleanModel;
        private bool applyingMainViewport;
        private bool pendingMainViewport;
        private IReadOnlyList<OpenVisionMainPaneOverlay> displayOverlays = Array.Empty<OpenVisionMainPaneOverlay>();
        private OpenVisionZoomableImageStatus pointerStatus = OpenVisionZoomableImageStatus.Empty;

        public OpenVisionLayerViewerView()
        {
            lock (liveInstancesSync)
            {
                liveInstances.Add(new WeakReference<OpenVisionLayerViewerView>(this));
            }

            InitializeComponent();
            canvasPresenter = new OpenVisionBitmapCanvasPresenter("OpenVisionLab_LayerViewer", "Layer");
            fallbackImageZoomController = new OpenVisionZoomableImageController(layerImageSurface, layerFallbackImage, ApplyPointerStatus, usePixelZoomRange: true);
            layerCanvas.DataContext = canvasPresenter.CanvasViewModel;
            mainPaneFooter.DataContext = this;
            MaskCanvas = new WorkbenchMaskCanvas(layerImageSurface, maskShapeDrawing, fallbackImageZoomController, RenderDisplayOverlays);
            layerImageSurface.PreviewMouseLeftButtonDown += StartSelection;
            layerImageSurface.PreviewMouseMove += MoveMaskPointer;
            layerImageSurface.LostMouseCapture += LoseMaskCapture;
            layerImageSurface.PreviewKeyDown += MaskKeyDown;
            layerImageSurface.PreviewMouseLeftButtonUp += FinishSelection;
            layerImageSurface.PreviewMouseMove += MoveSignalSelection;
            layerImageSurface.LostMouseCapture += CancelSignalDrag;
            layerImageSurface.PreviewKeyDown += InspectionKeyDown;
            fallbackImageZoomController.ZoomChanged += OnZoomChanged;
            fallbackImageZoomController.ViewportChanged += OnViewportChanged;
            layerImageSurface.SizeChanged += OnImageSurfaceSizeChanged;
            ApplyEmptyText();
            layerCanvas.Loaded += LayerCanvas_Loaded;
            OpenVisionLanguageService.LanguageChanged += OnLanguageChanged;
            // AvalonDock raises Unloaded during pane rearrangement; document/window close paths own disposal.
        }

        public event PropertyChangedEventHandler PropertyChanged;

        public event EventHandler PointerStatusChanged;

        OpenVisionZoomableImageStatus IOpenVisionDockedLayerViewer.PointerStatus => pointerStatus;

        public event EventHandler ZoomChanged
        {
            add => fallbackImageZoomController.ZoomChanged += value;
            remove => fallbackImageZoomController.ZoomChanged -= value;
        }

        public double ZoomScale => fallbackImageZoomController.PixelZoomScale;
        public string PointerText => FormatPointer();
        public string ZoomText => HasImage ? Math.Round(ZoomScale * 100D, MidpointRounding.AwayFromZero).ToString(CultureInfo.InvariantCulture) + "%" : string.Empty;
        public static readonly DependencyProperty NavigationChangedCommandProperty = DependencyProperty.Register(nameof(NavigationChangedCommand), typeof(ICommand), typeof(OpenVisionLayerViewerView));
        public ICommand NavigationChangedCommand { get => (ICommand)GetValue(NavigationChangedCommandProperty); set => SetValue(NavigationChangedCommandProperty, value); }
        internal OpenVisionImageViewport? ViewportForTest => fallbackImageZoomController.CaptureViewport();
        internal void PanImageByForTest(double x, double y) => fallbackImageZoomController.PanByForTest(x, y);
        internal OpenVisionWorkbenchViewerPane MainPane => mainPane;
        internal void SetMainPane(OpenVisionWorkbenchViewerPane pane)
        {
            if (mainPane == null) { Resources.MergedDictionaries.Clear(); }
            mainPane = pane;
            layerImageSurface.Focusable = true;
            MinWidth = 0;
            mainPaneHeader.DataContext = mainPaneEmpty.DataContext = pane;
            layerViewerFrame.DataContext = pane;
            layerViewerFrame.ClearValue(Border.BorderBrushProperty);
            layerViewerFrame.Style = (Style)Resources["MainPane.FrameStyle"];
            SetBinding(NavigationChangedCommandProperty, new Binding(nameof(pane.NavigationChangedCommand)) { Source = pane });
            layerViewerFrame.SetResourceReference(Border.BackgroundProperty, "OpenVision.Workbench.CanvasBrush");
            imageFrame.SetResourceReference(Border.BackgroundProperty, "OpenVision.Workbench.CanvasBrush");
            imageFrame.BorderThickness = new Thickness(0);
            imageFrame.Margin = new Thickness(0);
            mainPaneHeader.Visibility = mainPaneFooter.Visibility = Visibility.Visible;
            statusRow.Height = new GridLength(0);
            viewerRootGrid.Margin = new Thickness(0);
            pane.FitAction = FitImageToView;
        }
        private (bool Input, System.Windows.Media.Matrix? Alignment, VisionPipelineScaleCalibrationRecord Calibration) pointEvidence;

        internal void UpdateMainPaneImage(Bitmap image, Bitmap displayPreview = null)
        {
            bool newFrame = !ReferenceEquals(lastMainSourceImage, image) || lastMainSource != mainPane.Source;
            WorkbenchViewerDetail maskDetail = image == null ? null : mainPane.MaskEditor;
            maskShapeTools.DataContext = maskDetail;
            MaskCanvas.Attach(maskDetail, image == null ? default : new OpenCvSharp.Size(image.Width, image.Height), newFrame);
            if (newFrame)
            {
                if (lastMainSource != mainPane.Source || image == null) { SetInspectionMode(InspectionMode.None); }
                updatingMainImage = true;
                try { SetLayer(mainPane.Title, image, string.Empty); } finally { updatingMainImage = false; }
                lastMainSourceImage = image; lastMainSource = mainPane.Source;
            }
            else { txtLayerTitle.Text = mainPane.Title; }
            if (displayPreview != null || showingCleanModel)
                layerFallbackImage.Source = OpenVisionBitmapImagePreviewFactory.Create(displayPreview ?? ownedLayerImage);
            showingCleanModel = displayPreview != null;
            pointEvidence = mainPane.PointEvidence(image);
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(PointerText)));
            emptyOverlay.Visibility = Visibility.Collapsed;
            mainPaneEmpty.Visibility = image == null ? Visibility.Visible : Visibility.Collapsed;
            ApplyMainViewport();
            SetDisplayOverlays(mainPane.Overlays);
        }
        internal void SetDisplayOverlays(IReadOnlyList<OpenVisionMainPaneOverlay> overlays)
        {
            displayOverlays = overlays ?? Array.Empty<OpenVisionMainPaneOverlay>();
            RenderDisplayOverlays();
        }
        internal int DisplayOverlayVisualCountForTest => mainDisplayOverlays.Children.Count;
        private void RenderDisplayOverlays()
        {
            if (disposed || pendingOverlayRefresh != null) { return; }
            pendingOverlayRefresh = Dispatcher.BeginInvoke(new Action(() => { pendingOverlayRefresh = null; DrawDisplayOverlays(); }), DispatcherPriority.Render);
        }
        private System.Windows.Point? selectionStart;

        private void EditMaskOnImage(object sender, RoutedEventArgs e)
        {
            if (MaskCanvas.Begin()) SetInspectionMode(InspectionMode.None);
        }

        private void DrawMaskPolygon(object sender, RoutedEventArgs e) => MaskCanvas.SetMode(WorkbenchMaskCanvas.ShapeMode.Polygon);
        private void DrawMaskRectangle(object sender, RoutedEventArgs e) => MaskCanvas.SetMode(WorkbenchMaskCanvas.ShapeMode.Rectangle);
        private void FinishMaskPolygon(object sender, RoutedEventArgs e) => MaskCanvas.FinishPolygon();
        private void LoseMaskCapture(object sender, MouseEventArgs e) => MaskCanvas.LostCapture();
        private void UndoMaskShape(object sender, RoutedEventArgs e) => MaskCanvas.Undo();
        private void RedoMaskShape(object sender, RoutedEventArgs e) => MaskCanvas.Redo();
        private void DeleteMaskShape(object sender, RoutedEventArgs e) => MaskCanvas.DeleteShape();
        private void DeleteMaskVertex(object sender, RoutedEventArgs e) => MaskCanvas.DeleteVertex();
        private void UpdateMaskRectangle(object sender, RoutedEventArgs e) => MaskCanvas.SetRectangleCoordinates(maskRectangleCoordinates.Text);

        private void ApplyMaskShape(object sender, RoutedEventArgs e)
        {
            if (maskRectangleFields.Visibility == Visibility.Visible && maskRectangleCoordinates.Text != lastMaskCoordinates
                && !MaskCanvas.SetRectangleCoordinates(maskRectangleCoordinates.Text)) return;
            if (maskShapeTools.DataContext is WorkbenchViewerDetail detail && detail.ApplyCommand.CanExecute(null))
                detail.ApplyCommand.Execute(null);
        }

        private void MaskRectangleKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Enter) return;
            MaskCanvas.SetRectangleCoordinates(maskRectangleCoordinates.Text);
            e.Handled = true;
        }

        private void MoveMaskPointer(object sender, MouseEventArgs e)
        {
            if (MaskCanvas.PointerMove(e.GetPosition(layerImageSurface))) e.Handled = true;
        }

        private void MaskKeyDown(object sender, KeyEventArgs e)
        {
            if (!MaskCanvas.Active || e.OriginalSource != layerImageSurface) return;
            if (e.Key == Key.Escape) mainPane.MaskEditor?.CancelCommand.Execute(null);
            else if (e.Key == Key.Enter && MaskCanvas.IsPolygon) MaskCanvas.FinishPolygon();
            else if (!MaskCanvas.HandleKey(e.Key, Keyboard.Modifiers)) return;
            e.Handled = true;
        }

        private string lastMaskCoordinates;

        private void RenderMaskTools()
        {
            maskShapeTools.Visibility = MaskCanvas.Active || MaskCanvas.CanBegin ? Visibility.Visible : Visibility.Collapsed;
            editMaskOnImage.Visibility = MaskCanvas.Active ? Visibility.Collapsed : Visibility.Visible;
            activeMaskTools.Visibility = MaskCanvas.Active ? Visibility.Visible : Visibility.Collapsed;
            finishMaskPolygon.Visibility = MaskCanvas.IsPolygon ? Visibility.Visible : Visibility.Collapsed;
            undoMaskShape.IsEnabled = MaskCanvas.CanUndo;
            redoMaskShape.IsEnabled = MaskCanvas.CanRedo;
            deleteMaskShape.IsEnabled = MaskCanvas.CanDeleteShape;
            deleteMaskVertex.IsEnabled = MaskCanvas.CanDeleteVertex;
            string coordinates = MaskCanvas.RectangleCoordinates;
            maskRectangleFields.Visibility = coordinates == null ? Visibility.Collapsed : Visibility.Visible;
            if (coordinates != lastMaskCoordinates)
            {
                lastMaskCoordinates = coordinates;
                maskRectangleCoordinates.Text = coordinates ?? string.Empty;
            }
            maskShapeHint.Text = OpenVisionLanguageService.T(MaskCanvas.Mode switch
            {
                WorkbenchMaskCanvas.ShapeMode.Polygon => "Workbench.Region.DrawPolygonHint",
                WorkbenchMaskCanvas.ShapeMode.Rectangle => "Workbench.Region.DrawRectangleHint",
                _ => "Workbench.Region.EditShapeHint"
            });
            MaskCanvas.Render();
        }

        private void StartSelection(object sender, MouseButtonEventArgs e)
        {
            if (MaskCanvas.Active && MaskCanvas.PointerDown(e.GetPosition(layerImageSurface)))
            {
                if (!MaskCanvas.IsPolygon) layerImageSurface.CaptureMouse();
                e.Handled = true;
                return;
            }
            if (e.ChangedButton == MouseButton.Left && BeginSignalSelection(e)) { e.Handled = true; return; }
            selectionStart = mainPane != null && e.ChangedButton == MouseButton.Left
                ? e.GetPosition(layerImageSurface) : null;
        }

        private void FinishSelection(object sender, MouseButtonEventArgs e)
        {
            if (MaskCanvas.Active && MaskCanvas.PointerUp(e.GetPosition(layerImageSurface)))
            {
                if (layerImageSurface.IsMouseCaptured) layerImageSurface.ReleaseMouseCapture();
                e.Handled = true;
                return;
            }
            if (e.ChangedButton == MouseButton.Left && EndSignalSelection(e)) { e.Handled = true; return; }
            var start = selectionStart;
            selectionStart = null;
            if (mainPane == null || start == null || e.ChangedButton != MouseButton.Left) return;
            var end = e.GetPosition(layerImageSurface);
            if ((end - start.Value).Length > SystemParameters.MinimumHorizontalDragDistance) return;
            SelectGeometryAt(end);
        }

        internal bool SelectGeometryAt(System.Windows.Point target)
        {
            if (disposed || mainPane == null || !HasImage) return false;
            double best = 9D;
            VisionToolOverlay found = null;
            bool tied = false;
            foreach (var overlay in displayOverlays)
            {
                if (overlay.IsSelected || overlay.IsRejected || overlay.IsRoi) continue;
                var shape = overlay.Shape;
                PointF start = shape.Kind switch
                {
                    VisionToolOverlayKind.Line => shape.Start,
                    VisionToolOverlayKind.Rectangle => new PointF(shape.Bounds.Left + shape.Bounds.Width/2, shape.Bounds.Top + shape.Bounds.Height/2),
                    _ => shape.Center
                };
                if (shape.Kind == VisionToolOverlayKind.Points
                    || !fallbackImageZoomController.TryMapImagePoint(new System.Windows.Point(start.X,start.Y), out var a)) continue;
                double distance = (target - a).Length;
                if (shape.Kind == VisionToolOverlayKind.Line
                    && fallbackImageZoomController.TryMapImagePoint(new System.Windows.Point(shape.End.X,shape.End.Y), out var b))
                {
                    var ab = b - a;
                    if (ab.LengthSquared > 0)
                        distance = (target - (a + ab * Math.Clamp(((target - a) * ab) / ab.LengthSquared,0D,1D))).Length;
                }
                if (distance < best) { found = shape; best = distance; tied = false; }
                else if (distance == best) { tied = true; }
            }
            return found != null && !tied && mainPane.SelectGeometry(found);
        }

        private void DrawDisplayOverlays()
        {
            RenderMaskTools();
            mainDisplayOverlays.Children.Clear();
            if (disposed || !HasImage) { return; }
            DrawInspectionSelection();
            List<Rect> acceptedLabels = new List<Rect>();
            foreach (OpenVisionMainPaneOverlay overlay in displayOverlays)
            {
                if (MaskCanvas.Active && overlay.IsProjection) continue;
                VisionToolOverlay shape = overlay.Shape;
                WorkbenchViewerOverlayAppearance appearance = overlay.Appearance;
                string brush = "OpenVision.Workbench." + (overlay.IsSelected || overlay.IsProjection ? "CanvasSelectionBrush" : overlay.IsRejected ? "CanvasRejectedBrush" : overlay.IsRoi ? "CanvasRoiBrush" : overlay.Failed ? "CanvasNgBrush" : "CanvasOkBrush");
                if (!fallbackImageZoomController.TryMapImagePoint(new System.Windows.Point(shape.Kind == VisionToolOverlayKind.Rectangle ? shape.Bounds.Left : shape.Kind == VisionToolOverlayKind.Line ? shape.Start.X : shape.Center.X,
                    shape.Kind == VisionToolOverlayKind.Rectangle ? shape.Bounds.Top : shape.Kind == VisionToolOverlayKind.Line ? shape.Start.Y : shape.Center.Y), out System.Windows.Point anchor)) { continue; }
                double? matchBottom = null;
                if (overlay.Footprint is PointF[] corners)
                {
                    System.Windows.Point[] points = new System.Windows.Point[corners.Length];
                    bool mapped = true;
                    for (int i = 0; i < corners.Length; i++)
                    {
                        mapped &= fallbackImageZoomController.TryMapImagePoint(new System.Windows.Point(corners[i].X, corners[i].Y), out points[i]);
                    }
                    if (!mapped) { continue; }
                    anchor = new(points.Min(point => point.X), points.Min(point => point.Y));
                    if (!showingCleanModel) { matchBottom = points.Max(point => point.Y); }
                    var borderPoints = new System.Windows.Media.PointCollection(points);
                    var outline = new System.Windows.Shapes.Polygon
                    {
                        Points = borderPoints,
                        StrokeThickness = (appearance?.Width ?? 2D) + 2D,
                        Opacity = (appearance?.Opacity ?? 1D) * (showingCleanModel ? 1D : 0.45D)
                    };
                    outline.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, "OpenVision.Workbench.CanvasBrush");
                    var border = new System.Windows.Shapes.Polygon { Points = borderPoints, StrokeThickness = 2D, Opacity = showingCleanModel ? 1D : 0.8D };
                    border.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, "OpenVision.Workbench.CanvasMatchFootprintBrush");
                    ApplyOverlayStroke(border, appearance);
                    mainDisplayOverlays.Children.Add(outline);
                    mainDisplayOverlays.Children.Add(border);
                }
                else if (shape.Kind == VisionToolOverlayKind.Rectangle && shape.Bounds.Width > 0 && shape.Bounds.Height > 0
                    && fallbackImageZoomController.TryMapImagePoint(new System.Windows.Point(shape.Bounds.Right, shape.Bounds.Bottom), out System.Windows.Point end))
                {
                    System.Windows.Shapes.Rectangle box = new() { Width = Math.Abs(end.X - anchor.X), Height = Math.Abs(end.Y - anchor.Y), StrokeThickness = overlay.IsSelected ? 3D : 1.5D };
                    if (overlay.IsRejected) { box.StrokeDashArray = new System.Windows.Media.DoubleCollection { 3D, 3D }; }
                    if (overlay.IsRoi) { box.StrokeDashArray = new System.Windows.Media.DoubleCollection { 4D, 3D }; }
                    box.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, brush);
                    ApplyOverlayStroke(box, appearance);
                    Canvas.SetLeft(box, Math.Min(anchor.X, end.X)); Canvas.SetTop(box, Math.Min(anchor.Y, end.Y)); mainDisplayOverlays.Children.Add(box);
                    if (overlay.IsSelected
                        && fallbackImageZoomController.TryMapImagePoint(new System.Windows.Point(shape.Bounds.Left - 5D, shape.Bounds.Top - 5D), out System.Windows.Point frameStart)
                        && fallbackImageZoomController.TryMapImagePoint(new System.Windows.Point(shape.Bounds.Right + 5D, shape.Bounds.Bottom + 5D), out System.Windows.Point frameEnd))
                    {
                        System.Windows.Shapes.Rectangle frame = new() { Width = Math.Abs(frameEnd.X - frameStart.X), Height = Math.Abs(frameEnd.Y - frameStart.Y), StrokeThickness = 1D };
                        frame.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, brush);
                        Canvas.SetLeft(frame, Math.Min(frameStart.X, frameEnd.X)); Canvas.SetTop(frame, Math.Min(frameStart.Y, frameEnd.Y)); mainDisplayOverlays.Children.Add(frame);
                    }
                }
                else if (shape.Kind == VisionToolOverlayKind.Line && fallbackImageZoomController.TryMapImagePoint(new System.Windows.Point(shape.End.X, shape.End.Y), out System.Windows.Point endLine))
                {
                    if (overlay.IsDimension)
                    {
                        var delta = new Vector(overlay.ArrowX, overlay.ArrowY) * ZoomScale;
                        if (delta.Length > 0) { AddOverlayLine(anchor, anchor + delta, brush, appearance: appearance); AddOverlayLine(endLine, endLine + delta, brush, appearance: appearance); }
                        anchor += delta;
                        endLine += delta;
                        var direction = endLine - anchor;
                        if (direction.Length > 0)
                        {
                            double length = Math.Min(8, direction.Length / 3);
                            direction.Normalize();
                            var normal = new Vector(-direction.Y, direction.X) * (length / 2);
                            foreach (var side in new[] { normal, -normal })
                            {
                                AddOverlayLine(anchor, anchor + direction * length + side, brush, appearance: appearance);
                                AddOverlayLine(endLine, endLine - direction * length + side, brush, appearance: appearance);
                            }
                        }
                        AddOverlayLine(anchor, endLine, brush, appearance: appearance);
                        anchor += (endLine - anchor) / 2;
                    }
                    else if (overlay.IsFixtureDisplacement)
                    {
                        AddOverlayLine(anchor, endLine, brush);
                        var direction = endLine - anchor;
                        if (direction.Length > 0)
                        {
                            double length = Math.Min(8, direction.Length / 3);
                            direction.Normalize();
                            var normal = new Vector(-direction.Y, direction.X) * (length / 2);
                            AddOverlayLine(endLine, endLine - direction * length + normal, brush);
                            AddOverlayLine(endLine, endLine - direction * length - normal, brush);
                        }
                        anchor += (endLine - anchor) / 2;
                    }
                    else AddOverlayLine(anchor, endLine, brush, overlay.IsRoi, appearance);
                }
                else if (shape.Kind is VisionToolOverlayKind.Point or VisionToolOverlayKind.Points)
                {
                    IEnumerable<PointF> points = shape.Kind == VisionToolOverlayKind.Points ? shape.Points : new[] { shape.Center };
                    foreach (PointF point in points)
                    {
                        if (!fallbackImageZoomController.TryMapImagePoint(new System.Windows.Point(point.X, point.Y), out System.Windows.Point center)) { continue; }
                        AddOverlayLine(new System.Windows.Point(center.X - 4D, center.Y), new System.Windows.Point(center.X + 4D, center.Y), brush, overlay.IsRoi, appearance);
                        AddOverlayLine(new System.Windows.Point(center.X, center.Y - 4D), new System.Windows.Point(center.X, center.Y + 4D), brush, overlay.IsRoi, appearance);
                    }
                }
                // The row and each detected band already have outlines. Reserve labels for the actual intervals.
                if (overlay.IsSpacing && shape.Kind == VisionToolOverlayKind.Rectangle) { continue; }
                if (mainPane?.ShowLabels == false) continue;
                if (!string.IsNullOrWhiteSpace(shape.Label))
                {
                    string displayLabel = matchBottom.HasValue && overlay.MatchScale is double scale
                        ? string.Format(CultureInfo.CurrentCulture, OpenVisionLanguageService.T("Workbench.Pane.Overlay.Pose"),
                            shape.Center.X, shape.Center.Y, shape.Angle, scale)
                        : WorkbenchDetectionImage.DisplayLabel(overlay);
                    TextBlock label = new() { Text = displayLabel, FontSize = 11D, FontWeight = FontWeights.SemiBold };
                    label.SetResourceReference(TextBlock.ForegroundProperty, brush);
                    Border caption = new() { Child = label, Padding = new Thickness(3D, 1D, 3D, 1D), CornerRadius = new CornerRadius(2D) };
                    caption.SetResourceReference(Border.BackgroundProperty, "OpenVision.Workbench.CanvasBrush");
                    if (appearance != null)
                    {
                        if (appearance.Color is System.Windows.Media.Color color) label.Foreground = new System.Windows.Media.SolidColorBrush(color);
                        caption.Opacity = appearance.Opacity;
                    }
                    double x = anchor.X + 3D;
                    double y = Math.Max(0D, anchor.Y - 19D);
                    // The SDK raster already carries a score above the match. Keep the pose caption clear of it.
                    if (matchBottom.HasValue)
                    {
                        caption.Measure(new System.Windows.Size(double.PositiveInfinity, double.PositiveInfinity));
                        x = Math.Clamp(x, 0D, Math.Max(0D, mainDisplayOverlays.ActualWidth - caption.DesiredSize.Width));
                        double below = matchBottom.Value + 3D;
                        y = below + caption.DesiredSize.Height <= mainDisplayOverlays.ActualHeight
                            ? below : Math.Max(0D, y - 22D * ZoomScale);
                    }
                    if (overlay.IsDimension)
                    {
                        label.FontSize = 13D;
                        caption.Measure(new System.Windows.Size(double.PositiveInfinity, double.PositiveInfinity));
                        x = Math.Clamp(anchor.X + 48D + overlay.LabelX * ZoomScale, 0D, Math.Max(0D, mainDisplayOverlays.ActualWidth - caption.DesiredSize.Width));
                        y = Math.Clamp(anchor.Y + overlay.LabelY * ZoomScale - caption.DesiredSize.Height / 2D, 0D, Math.Max(0D, mainDisplayOverlays.ActualHeight - caption.DesiredSize.Height));
                        AddOverlayLine(anchor, new System.Windows.Point(x, y + caption.DesiredSize.Height / 2D), brush, appearance: appearance);
                    }
                    bool marker = !overlay.IsDimension && (shape.Kind == VisionToolOverlayKind.Line || shape.Kind == VisionToolOverlayKind.Point);
                    if (marker || overlay.IsAcceptedObject || overlay.IsSpacing || overlay.IsStation || overlay.IsRoi)
                    {
                        // Measure using the same font and pixel rounding as the viewer, even before insertion.
                        if (overlay.IsStation)
                        {
                            label.FontFamily = FontFamily;
                            caption.UseLayoutRounding = UseLayoutRounding;
                        }
                        caption.Measure(new System.Windows.Size(double.PositiveInfinity, double.PositiveInfinity));
                        x = Math.Clamp(x, 0D, Math.Max(0D, mainDisplayOverlays.ActualWidth - caption.DesiredSize.Width));
                        if (overlay.IsStation)
                        {
                            // Keep every measurement line. Only label visible stations, at their actual screen position.
                            if (anchor.X < 0 || anchor.X > mainDisplayOverlays.ActualWidth
                                || anchor.Y < 0 || anchor.Y > mainDisplayOverlays.ActualHeight) { continue; }
                            y = Math.Min(y, Math.Max(0D, mainDisplayOverlays.ActualHeight - caption.DesiredSize.Height));
                        }
                        Rect bounds = new Rect(new System.Windows.Point(x, y), caption.DesiredSize);
                        if (marker)
                        {
                            double limit = Math.Max(0D, mainDisplayOverlays.ActualHeight - bounds.Height);
                            bounds.Y = Math.Clamp(y, 0D, limit);
                            double pitch = bounds.Height + 2D;
                            while (bounds.Y >= pitch && acceptedLabels.Exists(previous => previous.IntersectsWith(bounds)))
                                bounds.Y -= pitch;
                            while (bounds.Y + pitch <= limit && acceptedLabels.Exists(previous => previous.IntersectsWith(bounds)))
                                bounds.Y += pitch;
                            y = bounds.Y;
                            Panel.SetZIndex(caption, 1);
                        }
                        else if (overlay.IsRoi)
                        {
                            // Later sides of the projected polygon must never cross the caption.
                            Panel.SetZIndex(caption, 1);
                            if (bounds.Left > bounds.Width + 6D && acceptedLabels.Exists(previous => previous.IntersectsWith(bounds)))
                            {
                                bounds.X -= bounds.Width + 6D;
                            }
                            double limit = Math.Max(0, mainDisplayOverlays.ActualHeight - bounds.Height);
                            bounds.Y = Math.Min(bounds.Y, limit);
                            while (bounds.Y + bounds.Height + 2D <= limit && acceptedLabels.Exists(previous => previous.IntersectsWith(bounds)))
                            {
                                bounds.Y += bounds.Height + 2D;
                            }
                            x = bounds.X;
                            y = bounds.Y;
                        }
                        if (overlay.IsStation) { bounds.Inflate(3D, 2D); }
                        if (overlay.IsSpacing)
                        {
                            double height = caption.DesiredSize.Height + 2;
                            y = Math.Clamp(y, 0D, Math.Max(0D, mainDisplayOverlays.ActualHeight - height));
                            bounds.Y = y;
                            while (y >= height && acceptedLabels.Exists(previous => previous.IntersectsWith(bounds)))
                            {
                                y -= height;
                                bounds.Y = y;
                            }
                        }
                        if (acceptedLabels.Exists(previous => previous.IntersectsWith(bounds))) { continue; }
                        acceptedLabels.Add(bounds);
                    }

                    Canvas.SetLeft(caption, x);
                    Canvas.SetTop(caption, y);
                    mainDisplayOverlays.Children.Add(caption);
                }
            }
            bool clean = mainPane?.CleanBackground == true;
            var original = mainPane?.Original(ownedLayerImage, clean);
            UpdateDisplayedSignal(original, clean, mainPane?.Divider ?? -1);
            if (original != null && fallbackImageZoomController.TryMapImagePoint(default, out var start)
                && fallbackImageZoomController.TryMapImagePoint(new System.Windows.Point(ownedLayerImage.Width, ownedLayerImage.Height), out var finish))
            {
                if (clean)
                {
                    var background = new System.Windows.Controls.Image
                    {
                        Source = original, Width = finish.X - start.X, Height = finish.Y - start.Y, Stretch = System.Windows.Media.Stretch.Fill
                    };
                    Canvas.SetLeft(background, start.X);
                    Canvas.SetTop(background, start.Y);
                    Panel.SetZIndex(background, -1);
                    mainDisplayOverlays.Children.Add(background);
                }
                if (mainPane.Divider < 0) { RefreshInspectionAfterDisplay(); return; }
                double split = mainDisplayOverlays.ActualWidth * mainPane.Divider / 100;
                var image = new System.Windows.Controls.Image
                {
                    Source = original, Width = finish.X - start.X, Height = finish.Y - start.Y, Stretch = System.Windows.Media.Stretch.Fill,
                    Clip = new System.Windows.Media.RectangleGeometry(new Rect(0, 0, Math.Max(0, split - start.X), finish.Y - start.Y))
                };
                Canvas.SetLeft(image, start.X);
                Canvas.SetTop(image, start.Y);
                Panel.SetZIndex(image, 2);
                mainDisplayOverlays.Children.Add(image);
                AddOverlayLine(new System.Windows.Point(split, 0), new System.Windows.Point(split, mainDisplayOverlays.ActualHeight), "OpenVision.Workbench.CanvasSelectionBrush");
                Panel.SetZIndex(mainDisplayOverlays.Children[mainDisplayOverlays.Children.Count - 1], 3);
            }
            RefreshInspectionAfterDisplay();
        }
        private void AddOverlayLine(System.Windows.Point start, System.Windows.Point end, string brush, bool outline = false, WorkbenchViewerOverlayAppearance appearance = null)
        {
            void Draw(string resource, double width)
            {
                System.Windows.Shapes.Line line = new() { X1 = start.X, Y1 = start.Y, X2 = end.X, Y2 = end.Y, StrokeThickness = width };
                line.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, resource);
                if (resource == brush) { ApplyOverlayStroke(line, appearance); }
                mainDisplayOverlays.Children.Add(line);
            }
            if (outline) { Draw("OpenVision.Workbench.CanvasBrush", 3.5D); }
            Draw(brush, 1.5D);
        }

        internal static void ApplyOverlayStroke(System.Windows.Shapes.Shape shape, WorkbenchViewerOverlayAppearance appearance)
        {
            if (appearance == null) return;
            if (appearance.Color is System.Windows.Media.Color color) shape.Stroke = new System.Windows.Media.SolidColorBrush(color);
            shape.StrokeThickness = appearance.Width;
            shape.Opacity = appearance.Opacity;
        }

        private void OnZoomChanged(object sender, EventArgs e)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ZoomText)));
            if (pendingMainViewport) { ApplyMainViewport(); }
            RenderDisplayOverlays();
        }
        private void ApplyMainViewport()
        {
            if (updatingMainImage || applyingMainViewport || mainPane?.Viewport is not OpenVisionImageViewport viewport) { return; }
            applyingMainViewport = true;
            try { pendingMainViewport = !fallbackImageZoomController.ApplyViewport(viewport); } finally { applyingMainViewport = false; }
        }
        private void OnImageSurfaceSizeChanged(object sender, SizeChangedEventArgs e) => RenderDisplayOverlays();

        private void OnViewportChanged(object sender, EventArgs e)
        {
            RenderDisplayOverlays();
            if (updatingMainImage || applyingMainViewport || fallbackImageZoomController.CaptureViewport() is not OpenVisionImageViewport viewport) { return; }
            ICommand command = NavigationChangedCommand;
            if (command?.CanExecute(viewport) == true) { command.Execute(viewport); }
        }

        public string LayerTitle => txtLayerTitle?.Text ?? string.Empty;

        public bool HasImage => canvasPresenter.HasImage;

        public bool IsCompactChrome => isCompactChrome;

        public bool IsCompactSizeReady => MinWidth <= 180
            && MinHeight <= 140
            && layerCanvas?.ShowStatusBar == false
            && layerCanvas?.ShowToolBar == false;

        public int ImagePixelWidth => canvasPresenter.ImagePixelWidth;

        public int ImagePixelHeight => canvasPresenter.ImagePixelHeight;

        public int TextureTileCount => canvasPresenter.TextureTileCount;

        internal static int LiveInstanceCountForTest
        {
            get
            {
                lock (liveInstancesSync)
                {
                    liveInstances.RemoveAll(reference => !reference.TryGetTarget(out _));
                    return liveInstances.Count;
                }
            }
        }

        internal static string LiveInstanceStatesForTest
        {
            get
            {
                lock (liveInstancesSync)
                {
                    liveInstances.RemoveAll(reference => !reference.TryGetTarget(out _));
                    List<string> states = new();
                    foreach (WeakReference<OpenVisionLayerViewerView> reference in liveInstances)
                    {
                        if (reference.TryGetTarget(out OpenVisionLayerViewerView view))
                        {
                            states.Add(
                                (view.disposed ? "Disposed:" : "Active:")
                                + view.LayerTitle
                                + (view.Tag is string ? ":Tagged" : ":Untagged"));
                        }
                    }

                    return string.Join("|", states);
                }
            }
        }

        public Bitmap CloneImageForTest()
        {
            return CloneLayerBitmap(ownedLayerImage);
        }

        public bool SaveImageToFileForTest(string path)
        {
            return canvasPresenter.SaveCurrentImage(path);
        }

        public void FitImageToView()
        {
            if (disposed || !canvasPresenter.HasImage) { return; }
            fallbackImageZoomController.Reset();
            canvasPresenter.FitImageToView();
        }

        public void FitImageToViewForTest() => FitImageToView();

        public void ZoomImage(double factor)
        {
            if (!disposed) { fallbackImageZoomController.ZoomImage(factor); }
        }

        public void ShowOriginalSize()
        {
            if (!disposed) { fallbackImageZoomController.ShowOriginalSize(); }
        }

        public void SetCompactChrome(bool compact)
        {
            isCompactChrome = compact;
            MinWidth = compact ? 160 : 420;
            MinHeight = compact ? 120 : 300;

            if (viewerRootGrid != null)
            {
                viewerRootGrid.Margin = compact ? new Thickness(3) : new Thickness(10);
            }

            if (layerHeader != null)
            {
                layerHeader.Visibility = compact ? Visibility.Collapsed : Visibility.Visible;
            }

            if (statusFooter != null)
            {
                statusFooter.Visibility = compact ? Visibility.Collapsed : Visibility.Visible;
            }

            if (statusRow != null)
            {
                statusRow.Height = compact ? new GridLength(0) : new GridLength(30);
            }

            if (imageFrame != null)
            {
                imageFrame.Margin = compact ? new Thickness(0) : new Thickness(0, 8, 0, 6);
            }

            if (layerCanvas != null)
            {
                layerCanvas.ShowStatusBar = !compact;
                layerCanvas.ShowToolBar = !compact;
            }
        }

        public void SetLayer(string layerTitle, Bitmap image, string statusText)
        {
            string canvasImageName = string.IsNullOrWhiteSpace(layerTitle) ? "Layer" : layerTitle;
            Bitmap displayImage = CloneLayerBitmap(image);
            Bitmap previousImage = ownedLayerImage;
            ownedLayerImage = displayImage;

            txtLayerTitle.Text = string.IsNullOrWhiteSpace(layerTitle) ? "-" : layerTitle;
            txtStatus.Text = string.IsNullOrWhiteSpace(statusText) ? "-" : statusText;
            canvasPresenter.SetBitmap(ownedLayerImage, canvasImageName);
            fallbackImageZoomController.SetStatusBitmap(ownedLayerImage);
            previousImage?.Dispose();
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ImagePixelWidth)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ImagePixelHeight)));

            if (ownedLayerImage == null)
            {
                txtLayerMeta.Text = OpenVisionLanguageService.T("Shell.LayerDetailNoImage");
                layerCanvas.Visibility = Visibility.Collapsed;
                layerFallbackImage.Source = null;
                layerFallbackImage.Visibility = Visibility.Collapsed;
                fallbackImageZoomController.Reset();
                emptyOverlay.Visibility = Visibility.Visible;
                return;
            }

            txtLayerMeta.Text = string.Format(CultureInfo.CurrentCulture, "{0}x{1}", ownedLayerImage.Width, ownedLayerImage.Height);
            layerCanvas.Visibility = Visibility.Collapsed;
            // Remote/capture paths can show the OpenGL HWND as blank; this visible fallback is navigation-only.
            layerFallbackImage.Source = OpenVisionBitmapImagePreviewFactory.Create(ownedLayerImage);
            layerFallbackImage.Visibility = Visibility.Visible;
            fallbackImageZoomController.Reset();
            emptyOverlay.Visibility = Visibility.Collapsed;
        }

        private void LayerCanvas_Loaded(object sender, RoutedEventArgs e)
        {
            pendingCanvasRefresh = Dispatcher.BeginInvoke(new Action(() =>
            {
                pendingCanvasRefresh = null;
                if (!disposed)
                {
                    canvasPresenter.RefreshCanvas();
                }
            }), DispatcherPriority.ContextIdle);
        }

        private void OnLanguageChanged(object sender, System.EventArgs e)
        {
            ApplyEmptyText();
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(PointerText)));
            if (inspectionMode != InspectionMode.None && inspectionStart == null)
                inspectionDescription.Text = T(inspectionMode == InspectionMode.Profile ? "DrawLine" : "DrawRoi");
            RenderDisplayOverlays();
        }

        public void Dispose()
        {
            if (disposed) { return; }
            disposed = true;

            OpenVisionLanguageService.LanguageChanged -= OnLanguageChanged;
            layerCanvas.Loaded -= LayerCanvas_Loaded;
            if (pendingCanvasRefresh?.Status == DispatcherOperationStatus.Pending)
            {
                pendingCanvasRefresh.Abort();
            }
            pendingCanvasRefresh = null;
            MaskCanvas.Attach(null, default, true);
            layerImageSurface.PreviewMouseMove -= MoveMaskPointer;
            layerImageSurface.LostMouseCapture -= LoseMaskCapture;
            layerImageSurface.PreviewKeyDown -= MaskKeyDown;
            layerImageSurface.PreviewMouseLeftButtonDown -= StartSelection;
            layerImageSurface.PreviewMouseLeftButtonUp -= FinishSelection;
            layerImageSurface.PreviewMouseMove -= MoveSignalSelection;
            layerImageSurface.LostMouseCapture -= CancelSignalDrag;
            layerImageSurface.PreviewKeyDown -= InspectionKeyDown;
            if (inspectionDragging) { ResetInspectionSelection(); }
            fallbackImageZoomController.ZoomChanged -= OnZoomChanged;
            fallbackImageZoomController.ViewportChanged -= OnViewportChanged;
            layerImageSurface.SizeChanged -= OnImageSurfaceSizeChanged;
            ClearValue(NavigationChangedCommandProperty);
            pendingOverlayRefresh?.Abort(); pendingOverlayRefresh = null;
            displayOverlays = Array.Empty<OpenVisionMainPaneOverlay>();
            mainDisplayOverlays.Children.Clear();
            if (mainPane != null) { mainPane.FitAction = null; }
            mainPane = null; lastMainSourceImage = null;
            layerCanvas.Dispose();
            canvasPresenter.Dispose();
            fallbackImageZoomController.Dispose();
            PointerStatusChanged = null;
            layerFallbackImage.Source = null;
            ReplaceOwnedLayerImage(null);
            DataContext = null;
            Content = null;
            GC.SuppressFinalize(this);
        }

        private void ApplyPointerStatus(OpenVisionZoomableImageStatus status)
        {
            pointerStatus = status ?? OpenVisionZoomableImageStatus.Empty;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(PointerText)));
            PointerStatusChanged?.Invoke(this, EventArgs.Empty);
        }

        private void ApplyEmptyText()
        {
            if (txtEmptyTitle != null)
            {
                txtEmptyTitle.Text = OpenVisionLanguageService.T("Shell.LayerDetailNoImage");
            }
        }

        private void ReplaceOwnedLayerImage(Bitmap image)
        {
            if (ReferenceEquals(ownedLayerImage, image))
            {
                return;
            }

            ownedLayerImage?.Dispose();
            ownedLayerImage = image;
        }

        private static Bitmap CloneLayerBitmap(Bitmap image)
        {
            if (image == null)
            {
                return null;
            }

            try
            {
                return image.Clone(new Rectangle(0, 0, image.Width, image.Height), image.PixelFormat);
            }
            catch
            {
                try
                {
                    return new Bitmap(image);
                }
                catch
                {
                    return null;
                }
            }
        }
    }
}
