using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace OpenVisionLab
{
    public sealed partial class OpenVisionLayerViewerView
    {
        private enum InspectionMode { None, Profile, Histogram }
        private InspectionMode inspectionMode;
        private Point? inspectionStart, inspectionEnd;
        private bool inspectionDragging;
        private BitmapSource displayedOriginal;
        private bool originalCoversImage;
        private int[] histogram;
        private int visibleSplit;

        private void OpenLineProfile(object sender, RoutedEventArgs e) => SetInspectionMode(InspectionMode.Profile);
        private void OpenRoiHistogram(object sender, RoutedEventArgs e) => SetInspectionMode(InspectionMode.Histogram);
        private void OpenOverlayAppearance(object sender, RoutedEventArgs e)
        {
            if (mainPane?.CanEditOverlayAppearance != true) return;
            ShowViewerReview(WorkbenchViewerReviewWindow.PersistentOverlayEditor(ViewerTheme, mainPane.OverlayStepName,
                mainPane.OverlayAppearance, mainPane.PersistOverlayAppearance));
        }

        private void CaptureBeforeResult(object sender, RoutedEventArgs e)
        {
            if (mainPane?.CaptureBeforeResult() != true) return;
            ShowViewerReview(WorkbenchViewerReviewWindow.CaptureNotice(ViewerTheme));
        }

        private void OpenResultComparison(object sender, RoutedEventArgs e)
        {
            if (mainPane?.ReadComparison() is { } review)
                ShowViewerReview(WorkbenchViewerReviewWindow.Comparison(ViewerTheme, review.Before, review.After,
                    TryFindResource("ShellHost.MainImagesScrollViewerTemplate") as ControlTemplate));
        }

        private void OpenResultSnapshots(object sender, RoutedEventArgs e)
        {
            if (mainPane?.HasResultSnapshots != true) return;
            ShowViewerReview(WorkbenchViewerReviewWindow.Snapshots(ViewerTheme, mainPane.ResultSnapshots,
                mainPane.ApplyResultSnapshot, mainPane.ReadComparison,
                TryFindResource("ShellHost.MainImagesScrollViewerTemplate") as ControlTemplate));
        }

        private string ViewerTheme => OpenVisionWorkbenchThemeBehavior.GetThemeName(this);

        private void ShowViewerReview(WorkbenchViewerReviewWindow review)
        {
            if (Window.GetWindow(this) is Window owner) { review.Owner = owner; }
            review.ShowDialog();
        }
        private void CloseInspection(object sender, RoutedEventArgs e)
        {
            SetInspectionMode(InspectionMode.None);
            mainPaneMenu.Focus();
        }

        private void SetInspectionMode(InspectionMode mode)
        {
            inspectionMode = mode;
            inspectionPanel.Visibility = mode == InspectionMode.None ? Visibility.Collapsed : Visibility.Visible;
            lineProfileItem.IsCheckable = lineProfileItem.IsChecked = mode == InspectionMode.Profile;
            roiHistogramItem.IsCheckable = roiHistogramItem.IsChecked = mode == InspectionMode.Histogram;
            layerImageSurface.Cursor = mode == InspectionMode.None ? null : Cursors.Cross;
            ResetInspectionSelection();
            if (mode != InspectionMode.None) { layerImageSurface.Focus(); }
        }

        private void ResetInspectionSelection()
        {
            bool release = inspectionDragging;
            inspectionDragging = false;
            inspectionStart = inspectionEnd = null;
            if (release && layerImageSurface.IsMouseCaptured) { layerImageSurface.ReleaseMouseCapture(); }
            inspectionSelection.Children.Clear();
            inspectionPlot.Visibility = histogramRange.Visibility = Visibility.Collapsed;
            inspectionPlot.Plot(null);
            histogram = null;
            inspectionScale.Text = string.Empty;
            inspectionDescription.Text = T(inspectionMode == InspectionMode.Profile ? "DrawLine" : "DrawRoi");
        }

        private bool BeginSignalSelection(MouseButtonEventArgs e)
        {
            if (inspectionMode == InspectionMode.None) return false;
            if (TryLocateInspectionPixel(e.GetPosition(layerImageSurface), out Point pixel))
            {
                inspectionStart = inspectionEnd = pixel;
                inspectionDragging = layerImageSurface.CaptureMouse();
                layerImageSurface.Focus();
                DrawInspectionSelection();
            }
            return true;
        }

        private void MoveSignalSelection(object sender, MouseEventArgs e)
        {
            if (!inspectionDragging) return;
            if (TryLocateInspectionPixel(e.GetPosition(layerImageSurface), out Point pixel))
            {
                inspectionEnd = pixel;
                DrawInspectionSelection();
            }
            e.Handled = true;
        }

        private bool EndSignalSelection(MouseButtonEventArgs e)
        {
            if (inspectionMode == InspectionMode.None) return false;
            if (!inspectionDragging) return true;
            if (TryLocateInspectionPixel(e.GetPosition(layerImageSurface), out Point pixel)) { inspectionEnd = pixel; }
            inspectionDragging = false;
            layerImageSurface.ReleaseMouseCapture();
            RefreshInspection();
            DrawInspectionSelection();
            return true;
        }

        private void CancelSignalDrag(object sender, MouseEventArgs e)
        {
            if (inspectionDragging) { ResetInspectionSelection(); }
        }

        private void InspectionKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Escape || inspectionMode == InspectionMode.None) return;
            if (inspectionDragging) { ResetInspectionSelection(); }
            else { CloseInspection(sender, e); }
            e.Handled = true;
        }

        private bool TryLocateInspectionPixel(Point surfacePoint, out Point pixel)
        {
            pixel = default;
            if (!fallbackImageZoomController.TryReadPointer(surfacePoint, out var status)) return false;
            pixel = new Point(status.ImageX, status.ImageY);
            return true;
        }

        private void DrawInspectionSelection()
        {
            inspectionSelection.Children.Clear();
            if (inspectionStart is not Point start || inspectionEnd is not Point end) return;
            Point from = new(start.X + .5, start.Y + .5), to = new(end.X + .5, end.Y + .5);
            if (inspectionMode == InspectionMode.Histogram)
            {
                from = new Point(Math.Min(start.X, end.X), Math.Min(start.Y, end.Y));
                to = new Point(Math.Max(start.X, end.X) + 1, Math.Max(start.Y, end.Y) + 1);
            }
            if (!fallbackImageZoomController.TryMapImagePoint(from, out Point a)
                || !fallbackImageZoomController.TryMapImagePoint(to, out Point b)) return;
            Shape shape;
            if (inspectionMode == InspectionMode.Histogram)
            {
                shape = new Rectangle { Width = b.X - a.X, Height = b.Y - a.Y };
                Canvas.SetLeft(shape, a.X);
                Canvas.SetTop(shape, a.Y);
            }
            else { shape = new Line { X1 = a.X, X2 = b.X, Y1 = a.Y, Y2 = b.Y }; }
            shape.StrokeThickness = 2;
            shape.SetResourceReference(Shape.StrokeProperty, "OpenVision.Workbench.CanvasSelectionBrush");
            inspectionSelection.Children.Add(shape);
        }

        private void UpdateDisplayedSignal(BitmapSource original, bool clean, double divider)
        {
            if (!ReferenceEquals(displayedOriginal, original)) { originalSignal = null; }
            displayedOriginal = original;
            originalCoversImage = clean && original != null;
            visibleSplit = 0;
            if (original != null && ownedLayerImage != null && !clean && divider >= 0
                && fallbackImageZoomController.TryMapImagePoint(default, out Point origin)
                && fallbackImageZoomController.TryMapImagePoint(new Point(ownedLayerImage.Width, 0), out Point end) && end.X > origin.X)
            {
                double boundary = mainDisplayOverlays.ActualWidth * divider / 100;
                visibleSplit = (int)Math.Clamp(Math.Ceiling((boundary - origin.X) * ownedLayerImage.Width / (end.X - origin.X) - .5), 0, ownedLayerImage.Width);
            }
        }

        private string FormatPointer()
        {
            if (!pointerStatus.HasPixel) return "X —  Y —  GV —";
            int x = pointerStatus.ImageX, y = pointerStatus.ImageY;
            if (mainPane == null) return $"X {x}  Y {y}  GV {pointerStatus.GrayValue}";
            var pixel = new ViewerPixel(pointerStatus.Red, pointerStatus.Green, pointerStatus.Blue);
            if (displayedOriginal != null && (originalCoversImage || x < visibleSplit))
            {
                mainPane.ReadOriginal(image =>
                {
                    if (x < image.Width && y < image.Height)
                    {
                        var color = image.GetPixel(x, y);
                        pixel = new ViewerPixel(color.R, color.G, color.B);
                    }
                });
            }
            var (hue, saturation, value) = pixel.Hsv;
            string readout = string.Format(CultureInfo.CurrentCulture, T("PixelFormat"), x, y, pixel.Gray, pixel.Red, pixel.Green, pixel.Blue, hue, saturation, value);
            if (displayedOriginal != null && (originalCoversImage || x < visibleSplit)) return readout;
            var (input, alignment, calibration) = pointEvidence;
            if (input)
            {
                readout = string.Format(CultureInfo.CurrentCulture, T("InputCoordinates"), readout);
            }
            if (alignment is System.Windows.Media.Matrix matrix && ownedLayerImage != null)
            {
                Point aligned = matrix.Transform(new Point(x, y));
                if (aligned.X >= 0 && aligned.Y >= 0 && aligned.X < ownedLayerImage.Width && aligned.Y < ownedLayerImage.Height)
                    readout += "\n" + string.Format(CultureInfo.CurrentCulture, T("AlignedCoordinates"), aligned.X, aligned.Y);
            }
            if (calibration != null)
                readout += "\n" + string.Format(CultureInfo.CurrentCulture, T("CalibratedCoordinates"),
                    (x - calibration.PointAX) * calibration.MillimetersPerPixel, (y - calibration.PointAY) * calibration.MillimetersPerPixel);
            return readout;
        }

        private BitmapSource originalSignal;
        private BitmapSource lastInspectionOutput, lastInspectionOriginal;
        private int lastInspectionSplit;
        private bool lastInspectionClean;

        private void RefreshInspectionAfterDisplay()
        {
            if (inspectionDragging || inspectionStart == null || inspectionMode == InspectionMode.None) return;
            if (ReferenceEquals(lastInspectionOutput, layerFallbackImage.Source) && ReferenceEquals(lastInspectionOriginal, displayedOriginal)
                && lastInspectionSplit == visibleSplit && lastInspectionClean == originalCoversImage) return;
            RefreshInspection();
        }

        private void RefreshInspection()
        {
            if (inspectionStart is not Point a || inspectionEnd is not Point b || inspectionDragging
                || layerFallbackImage.Source is not BitmapSource preview || ownedLayerImage == null) return;
            lastInspectionOutput = preview;
            lastInspectionOriginal = displayedOriginal;
            lastInspectionSplit = visibleSplit;
            lastInspectionClean = originalCoversImage;
            if (displayedOriginal != null && originalSignal == null)
                mainPane?.ReadOriginal(bitmap => originalSignal = ExactPixels(displayedOriginal, bitmap));
            BitmapSource image = originalCoversImage ? originalSignal : ExactPixels(preview, ownedLayerImage);
            if (image == null) return;
            var signal = new WorkbenchViewerPixelSignal(image, originalSignal, visibleSplit);
            if (a.X >= signal.Width || b.X >= signal.Width || a.Y >= signal.Height || b.Y >= signal.Height)
            {
                ResetInspectionSelection();
                return;
            }
            inspectionPlot.Visibility = Visibility.Visible;
            if (inspectionMode == InspectionMode.Profile)
            {
                var (gray, edge) = signal.Profile(a, b);
                int peak = edge.Max();
                int sample = peak == 0 ? -1 : Array.IndexOf(edge, peak);
                inspectionPlot.Plot(gray, edge, peakSample: sample);
                double length = (b - a).Length;
                inspectionDescription.Text = string.Format(CultureInfo.CurrentCulture, T("LineFormat"), a.X, a.Y, b.X, b.Y, length);
                inspectionScale.Text = sample < 0 ? T("LineNoEdge") : string.Format(CultureInfo.CurrentCulture,
                    T("LinePeakEdge"), (sample - .5) * length / (gray.Length - 1), peak);
                return;
            }
            Int32Rect roi = new((int)Math.Min(a.X, b.X), (int)Math.Min(a.Y, b.Y), (int)Math.Abs(a.X - b.X) + 1, (int)Math.Abs(a.Y - b.Y) + 1);
            histogram = signal.Histogram(roi);
            histogramRange.Visibility = Visibility.Visible;
            inspectionDescription.Text = string.Format(CultureInfo.CurrentCulture, T("RoiFormat"), roi.X, roi.Y, roi.Width, roi.Height);
            UpdateThresholdRange();
        }

        private static BitmapSource ExactPixels(BitmapSource preview, System.Drawing.Bitmap bitmap) =>
            preview.PixelWidth == bitmap.Width && preview.PixelHeight == bitmap.Height
                ? preview : OpenVisionBitmapImagePreviewFactory.Create(bitmap, int.MaxValue);

        private void HistogramThresholdChanged(object sender, TextChangedEventArgs e)
        {
            if (histogram != null) { UpdateThresholdRange(); }
        }

        private void UpdateThresholdRange()
        {
            bool valid = int.TryParse(histogramMinimum.Text, out int low) && int.TryParse(histogramMaximum.Text, out _);
            int.TryParse(histogramMaximum.Text, out int high);
            if (!valid || low < 0 || high > 255 || high < low)
            {
                inspectionPlot.Plot(histogram, minimum: 1, maximum: 0);
                inspectionScale.Text = T("InvalidRange");
                return;
            }
            inspectionPlot.Plot(histogram, minimum: low, maximum: high);
            int total = histogram.Sum();
            int inRange = 0;
            for (int i = low; i <= high; i++) { inRange += histogram[i]; }
            inspectionScale.Text = string.Format(CultureInfo.CurrentCulture, T("HistogramScale"), low, high, inRange, total);
        }

        internal void InspectRegionForTest(bool useHistogram, Point start, Point end)
        {
            SetInspectionMode(useHistogram ? InspectionMode.Histogram : InspectionMode.Profile);
            inspectionStart = start;
            inspectionEnd = end;
            RefreshInspection();
            DrawInspectionSelection();
        }

        internal bool ProbeDisplayedPixelForTest(Point pixel) =>
            fallbackImageZoomController.TryMapImagePoint(new Point(pixel.X + .5, pixel.Y + .5), out Point surface)
            && fallbackImageZoomController.UpdatePointerStatusForTest(surface);

        private static string T(string key) => OpenVisionLanguageService.T("Workbench.Pane.Inspect." + key);
    }
}
