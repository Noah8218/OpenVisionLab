using System;
using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace OpenVisionLab
{
    public partial class WorkbenchStartGuideView : UserControl
    {
        private readonly DispatcherTimer timer = new();
        private GifBitmapDecoder decoder;
        private WorkbenchStartGuide model;
        private IInputElement previousFocus;
        private int frame;
        private string clip;
        private bool paused;
        private Rect lastTarget;
        private Size lastSize;

        public WorkbenchStartGuideView()
        {
            InitializeComponent();
            timer.Tick += (_, _) => DrawFrame((frame + 1) % decoder.Frames.Count);
            Loaded += (_, _) => Attach(DataContext as WorkbenchStartGuide);
            DataContextChanged += (_, e) => { if (IsLoaded) Attach(e.NewValue as WorkbenchStartGuide); };
            Unloaded += (_, _) => Attach(null);
            IsVisibleChanged += (_, _) => Refresh();
        }

        private void Attach(WorkbenchStartGuide next)
        {
            if (model != null) model.PropertyChanged -= Changed;
            model = next;
            if (model != null) model.PropertyChanged += Changed;
            Refresh();
        }

        private void Changed(object sender, PropertyChangedEventArgs e)
        {
            if (string.IsNullOrEmpty(e.PropertyName) || e.PropertyName == nameof(WorkbenchStartGuide.Index)) Refresh();
        }

        private void Refresh()
        {
            LayoutUpdated -= PositionHighlight;
            if (model?.IsOpen != true || !IsVisible)
            {
                ReleaseClip();
                if (model?.IsOpen != true)
                {
                    if (IsKeyboardFocusWithin && previousFocus is UIElement { IsVisible: true, IsEnabled: true } element)
                        element.Focus();
                    previousFocus = null;
                    paused = false;
                }
                return;
            }
            if (model.IsGallery)
            {
                if (!IsKeyboardFocusWithin) previousFocus = Keyboard.FocusedElement;
                ReleaseClip();
                FocusWhenReady(closeExamples);
                return;
            }
            if (model.IsTour)
            {
                ReleaseClip();
                lastSize = default;
                LayoutUpdated += PositionHighlight;
                PositionHighlight(this, EventArgs.Empty);
                FocusWhenReady(returnButton);
                return;
            }

            if (!IsKeyboardFocusWithin) previousFocus = Keyboard.FocusedElement;
            string language = OpenVisionLanguageService.CurrentLanguage == OpenVisionLanguage.English ? "en" : "ko";
            string key = $"{language}-{model.Index + 1:00}";
            if (clip != key) LoadClip(key);
            if (!IsKeyboardFocusWithin) FocusWhenReady(advance);
        }

        private void FocusWhenReady(Button button)
        {
            Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() =>
            {
                if (IsVisible && button.IsVisible && button.IsEnabled) button.Focus();
            }));
        }

        private void LoadClip(string key)
        {
            ReleaseClip();
            clip = key;
            try
            {
                var uri = new Uri($"pack://application:,,,/OpenVisionLab;component/UI/Menu/Wpf/StartGuide/Media/{key}.gif");
                using Stream stream = Application.GetResourceStream(uri)?.Stream ?? throw new FileNotFoundException(key);
                decoder = new GifBitmapDecoder(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
                fallback.Visibility = Visibility.Collapsed;
                play.Visibility = decoder.Frames.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
                DrawFrame(0);
            }
            catch (Exception e) when (e is IOException or NotSupportedException or FileFormatException or ArgumentException)
            {
                ReleaseClip();
                play.Visibility = Visibility.Collapsed;
                fallback.Visibility = Visibility.Visible;
            }
        }

        private void DrawFrame(int index)
        {
            frame = index;
            var image = decoder.Frames[index];
            demo.Source = image;
            play.Content = model[paused ? "Play" : "Pause"];
            if (paused || decoder.Frames.Count < 2) return;
            object delay = (image.Metadata as BitmapMetadata)?.GetQuery("/grctlext/Delay");
            timer.Interval = TimeSpan.FromMilliseconds(delay is ushort ticks && ticks > 0 ? ticks * 10 : 1200);
            timer.Start();
        }

        private void ToggleMotion(object sender, RoutedEventArgs e)
        {
            if (decoder == null) return;
            paused = !paused;
            timer.Stop();
            DrawFrame(frame);
        }

        private void ReleaseClip()
        {
            timer.Stop();
            demo.Source = null;
            clip = null;
            decoder = null;
        }

        private void PositionHighlight(object sender, EventArgs e)
        {
            if (model?.IsTour != true || !IsVisible || ActualWidth <= 0 || ActualHeight <= 0 ||
                Window.GetWindow(this) is not OpenVisionShellHostWindow window) return;
            var host = window.WorkbenchHost;
            var name = model.Index switch
            {
                0 => "guideImageMenu",
                1 => "workbenchPipelineAddTool",
                2 => "guideToolSettings",
                3 => "guidePipeline",
                4 => "guideRun",
                _ => "guideResults"
            };
            var target = host?.FindName(name) as FrameworkElement;
            if (model.Index == 2 && host?.FindName("toolInspectorPanel") is FrameworkElement { IsVisible: true } inspector)
                target = inspector;
            Rect area = Rect.Empty;
            if (target is { IsVisible: true, ActualWidth: > 0, ActualHeight: > 0 })
            {
                var origin = target.TranslatePoint(new Point(), this);
                if (double.IsFinite(origin.X) && double.IsFinite(origin.Y))
                {
                    area = new Rect(origin, target.RenderSize);
                    area.Inflate(4, 4);
                    area.Intersect(new Rect(RenderSize));
                }
            }
            tipText.Text = area.IsEmpty ? model["Hidden"] : model.Hint;
            if (area == lastTarget && lastSize == RenderSize) return;
            lastTarget = area;
            lastSize = RenderSize;
            highlight.Visibility = area.IsEmpty ? Visibility.Collapsed : Visibility.Visible;
            if (area.IsEmpty)
            {
                shade.Data = null;
                return;
            }
            Canvas.SetLeft(highlight, area.Left);
            Canvas.SetTop(highlight, area.Top);
            highlight.Width = area.Width;
            highlight.Height = area.Height;
            shade.Data = new CombinedGeometry(GeometryCombineMode.Exclude,
                new RectangleGeometry(new Rect(RenderSize)), new RectangleGeometry(area, 6, 6));
            tip.HorizontalAlignment = area.Width > ActualWidth / 4 && area.Height > ActualHeight / 2
                ? area.Left > 0 ? HorizontalAlignment.Left : HorizontalAlignment.Right : HorizontalAlignment.Center;
            tip.VerticalAlignment = area.Top > ActualHeight / 2 ? VerticalAlignment.Top : VerticalAlignment.Bottom;
        }
    }

}
