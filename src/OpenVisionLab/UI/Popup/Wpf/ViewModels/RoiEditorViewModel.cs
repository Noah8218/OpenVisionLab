using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using OpenVisionLab.Mvvm;

namespace OpenVisionLab
{
    internal sealed class RoiEditorViewModel : INotifyPropertyChanged
    {
        private static Rect? copiedRegion;
        private BitmapSource sourceImage;
        private BitmapSource patternPreviewImage;
        private RoiEditorRegionViewModel selectedRegion;
        private string statusText = OpenVisionLanguageService.T("RoiEditor.Ready");
        private bool readyStatus = true;
        private string coordinateText = OpenVisionLanguageService.T("RoiEditor.NoSelection");
        private int selectedX;
        private int selectedY;
        private int selectedWidth;
        private int selectedHeight;
        private string editError = string.Empty;

        public RoiEditorViewModel(string mode, double imageWidth, double imageHeight)
        {
            Mode = string.IsNullOrWhiteSpace(mode) ? "ROI" : mode;
            ImageWidth = imageWidth;
            ImageHeight = imageHeight;
            IsMultiRoiMode = string.Equals(Mode, "MULTI_ROI", StringComparison.OrdinalIgnoreCase);
            IsTrainingMode = string.Equals(Mode, "TRAIN", StringComparison.OrdinalIgnoreCase);
            EditCommand = new RelayCommand<string>(Edit, CanEdit);
        }

        public event PropertyChangedEventHandler PropertyChanged;
        internal event Action GeometryEdited;

        public string Mode { get; }

        public string Title => IsTrainingMode ? OpenVisionLanguageService.T("RoiEditor.PatternTitle") : IsMultiRoiMode ? OpenVisionLanguageService.T("RoiEditor.MultiTitle") : "ROI";

        public string PrimaryActionText => OpenVisionLanguageService.T(IsTrainingMode ? "RoiEditor.UsePattern" : "Common.OK");

        public string HelpText => OpenVisionLanguageService.T(IsMultiRoiMode ? "RoiEditor.Help.Multi" : "RoiEditor.Help.Single");

        public string ZoomOutText => OpenVisionLanguageService.T("RoiEditor.ZoomOut");

        public string ZoomInText => OpenVisionLanguageService.T("RoiEditor.ZoomIn");

        public string FitViewText => OpenVisionLanguageService.T("RoiEditor.FitView");

        public bool IsMultiRoiMode { get; }

        public bool IsTrainingMode { get; }

        public string EditError
        {
            get => editError;
            private set => SetField(ref editError, value);
        }

        public Visibility MultiRoiVisibility => IsMultiRoiMode ? Visibility.Visible : Visibility.Collapsed;

        public Visibility TrainingPreviewVisibility => IsTrainingMode ? Visibility.Visible : Visibility.Collapsed;

        public Visibility ClipboardVisibility => IsTrainingMode ? Visibility.Collapsed : Visibility.Visible;

        public double ImageWidth { get; }

        public double ImageHeight { get; }

        public ObservableCollection<RoiEditorRegionViewModel> Regions { get; } = new ObservableCollection<RoiEditorRegionViewModel>();

        public BitmapSource SourceImage
        {
            get => sourceImage;
            set => SetField(ref sourceImage, value);
        }

        public BitmapSource PatternPreviewImage
        {
            get => patternPreviewImage;
            set => SetField(ref patternPreviewImage, value);
        }

        public RoiEditorRegionViewModel SelectedRegion
        {
            get => selectedRegion;
            set
            {
                if (ReferenceEquals(selectedRegion, value)) { return; }
                if (selectedRegion != null) { selectedRegion.IsSelected = false; }
                selectedRegion = value;
                EditError = string.Empty;
                if (selectedRegion != null) { selectedRegion.IsSelected = true; }
                OnPropertyChanged();
                UpdateSelectionSummary();
            }
        }

        public string StatusText
        {
            get => statusText;
            set { readyStatus = false; SetField(ref statusText, value); }
        }

        public string CoordinateText
        {
            get => coordinateText;
            private set => SetField(ref coordinateText, value);
        }

        public int SelectedX
        {
            get => selectedX;
            set => SetField(ref selectedX, value);
        }

        public int SelectedY
        {
            get => selectedY;
            set => SetField(ref selectedY, value);
        }

        public int SelectedWidth
        {
            get => selectedWidth;
            set => SetField(ref selectedWidth, value);
        }

        public int SelectedHeight
        {
            get => selectedHeight;
            set => SetField(ref selectedHeight, value);
        }

        public ICommand EditCommand { get; }

        internal bool TrySetCoordinates(string x, string y, string width, string height)
        {
            if (SelectedRegion == null) { return true; }
            if (!int.TryParse(x, out int left) || !int.TryParse(y, out int top)
                || !int.TryParse(width, out int w) || !int.TryParse(height, out int h)
                || left < 0 || top < 0 || w < 1 || h < 1 || left > ImageWidth - w || top > ImageHeight - h)
            {
                EditError = OpenVisionLanguageService.T("InlineImageEdit.InvalidCoordinates");
                return false;
            }

            EditError = string.Empty;
            Rect rect = new Rect(left, top, w, h);
            if (SelectedRegion.ImageRect != rect)
            {
                ReplaceRegion(IndexOf(SelectedRegion), rect);
                GeometryEdited?.Invoke();
            }
            return true;
        }

        private bool CanEdit(string action) => action switch
        {
            "Copy" => !IsTrainingMode && SelectedRegion != null,
            "Paste" => !IsTrainingMode && copiedRegion.HasValue,
            _ => SelectedRegion != null && CanEditSelected(action)
        };

        private bool CanEditSelected(string action) => action switch
        {
            "Left" or "Right" or "Up" or "Down" or "Rotate" => true,
            "Duplicate" => IsMultiRoiMode,
            "CenterX" or "CenterY" or "Size" => IsMultiRoiMode && Regions.Count > 1,
            "SpaceX" or "SpaceY" => IsMultiRoiMode && Regions.Count > 2,
            _ => false
        };

        private void Edit(string action)
        {
            if (!CanEdit(action)) { return; }
            if (action == "Copy")
            {
                Rect rect = SelectedRegion.ImageRect;
                copiedRegion = new Rect(Math.Round(rect.X), Math.Round(rect.Y), Math.Round(rect.Width), Math.Round(rect.Height));
                EditError = string.Empty;
                CommandManager.InvalidateRequerySuggested();
                return;
            }
            if (action == "Paste")
            {
                Rect rect = copiedRegion.Value;
                if (rect.Width < 1 || rect.Height < 1 || rect.X < 0 || rect.Y < 0 || rect.Right > ImageWidth || rect.Bottom > ImageHeight)
                {
                    EditError = OpenVisionLanguageService.T("RoiEditor.Outside");
                    return;
                }
                if (SelectedRegion == null) AddRegion(rect);
                else ReplaceRegion(IndexOf(SelectedRegion), rect);
                GeometryEdited?.Invoke();
                return;
            }

            Rect anchor = SelectedRegion.ImageRect;
            EditError = string.Empty;
            if (action == "Duplicate")
            {
                double Shift(double start, double limit) => start < limit ? Math.Min(start + 12, limit) : Math.Max(0, start - 12);
                AddRegion(new Rect(Shift(anchor.X, ImageWidth - anchor.Width), Shift(anchor.Y, ImageHeight - anchor.Height), anchor.Width, anchor.Height));
            }
            else
            {
                // Work on a copy so an out-of-image result cannot leave half the list rearranged.
                var next = Regions.Select(region => region.ImageRect).ToArray();
                int selected = IndexOf(SelectedRegion);
                switch (action)
                {
                    case "Left": next[selected].Offset(-1, 0); break;
                    case "Right": next[selected].Offset(1, 0); break;
                    case "Up": next[selected].Offset(0, -1); break;
                    case "Down": next[selected].Offset(0, 1); break;
                    case "Rotate":
                        // Integer edges only. Keep the same central pixel across repeated quarter turns.
                        double delta = Math.Floor(anchor.Width / 2) - Math.Floor(anchor.Height / 2);
                        next[selected] = new Rect(anchor.X + delta, anchor.Y - delta, anchor.Height, anchor.Width);
                        break;
                    case "SpaceX":
                    case "SpaceY":
                        Distribute(next, action == "SpaceX");
                        break;
                    default:
                        for (int i = 0; i < next.Length; i++)
                        {
                            Rect item = next[i];
                            double w = action == "Size" ? anchor.Width : item.Width;
                            double h = action == "Size" ? anchor.Height : item.Height;
                            double x = action == "CenterX" ? anchor.X + (anchor.Width - w) / 2 : item.X + (item.Width - w) / 2;
                            double y = action == "CenterY" ? anchor.Y + (anchor.Height - h) / 2 : item.Y + (item.Height - h) / 2;
                            next[i] = new Rect(Math.Round(x), Math.Round(y), w, h);
                        }
                        break;
                }

                if (next.Any(rect => rect.X < 0 || rect.Y < 0 || rect.Right > ImageWidth || rect.Bottom > ImageHeight))
                {
                    EditError = OpenVisionLanguageService.T("RoiEditor.Outside");
                    return;
                }
                for (int i = 0; i < next.Length; i++) { Regions[i].ImageRect = next[i]; }
                UpdateSelectionSummary();
            }
            GeometryEdited?.Invoke();
        }

        private static void Distribute(Rect[] regions, bool horizontal)
        {
            double Center(Rect rect) => horizontal ? rect.X + rect.Width / 2 : rect.Y + rect.Height / 2;
            int[] order = Enumerable.Range(0, regions.Length).OrderBy(i => Center(regions[i])).ToArray();
            double start = Center(regions[order[0]]);
            double pitch = (Center(regions[order[^1]]) - start) / (order.Length - 1);
            for (int rank = 1; rank < order.Length - 1; rank++)
            {
                ref Rect rect = ref regions[order[rank]];
                double center = start + pitch * rank;
                if (horizontal) { rect.X = Math.Round(center - rect.Width / 2); }
                else { rect.Y = Math.Round(center - rect.Height / 2); }
            }
        }

        public RoiEditorRegionViewModel AddRegion(Rect imageRect)
        {
            RoiEditorRegionViewModel region = new RoiEditorRegionViewModel(imageRect);
            Regions.Add(region);
            SelectedRegion = region;
            UpdateSelectionSummary();
            return region;
        }

        public void SetSingleRegion(Rect imageRect)
        {
            Regions.Clear();
            if (!imageRect.IsEmpty && imageRect.Width > 0 && imageRect.Height > 0)
            {
                AddRegion(imageRect);
                return;
            }

            SelectedRegion = null;
        }

        public void SetRegions(IEnumerable<Rect> imageRects)
        {
            Regions.Clear();
            if (imageRects != null)
            {
                foreach (Rect rect in imageRects)
                {
                    if (rect.IsEmpty || rect.Width <= 0 || rect.Height <= 0) { continue; }
                    Regions.Add(new RoiEditorRegionViewModel(rect));
                }
            }

            SelectedRegion = Regions.Count > 0 ? Regions[0] : null;
            UpdateSelectionSummary();
        }

        public void ReplaceRegion(int index, Rect imageRect)
        {
            if (index < 0 || index >= Regions.Count) { return; }
            EditError = string.Empty;
            Regions[index].ImageRect = imageRect;
            if (ReferenceEquals(SelectedRegion, Regions[index]))
            {
                UpdateSelectionSummary();
            }
        }

        public void RemoveSelectedRegion()
        {
            if (SelectedRegion == null) { return; }

            int index = Regions.IndexOf(SelectedRegion);
            Regions.Remove(SelectedRegion);
            if (Regions.Count == 0)
            {
                SelectedRegion = null;
                return;
            }

            SelectedRegion = Regions[Math.Max(0, Math.Min(index, Regions.Count - 1))];
        }

        public void ClearRegions()
        {
            Regions.Clear();
            SelectedRegion = null;
            UpdateSelectionSummary();
        }

        public int IndexOf(RoiEditorRegionViewModel region)
        {
            return region == null ? -1 : Regions.IndexOf(region);
        }

        public void UpdateSelectionSummary()
        {
            if (SelectedRegion == null || SelectedRegion.ImageRect.IsEmpty)
            {
                CoordinateText = OpenVisionLanguageService.T("RoiEditor.NoSelection");
                SelectedX = 0;
                SelectedY = 0;
                SelectedWidth = 0;
                SelectedHeight = 0;
                return;
            }

            Rect rect = SelectedRegion.ImageRect;
            SelectedX = Math.Max(0, (int)Math.Round(rect.X));
            SelectedY = Math.Max(0, (int)Math.Round(rect.Y));
            SelectedWidth = Math.Max(0, (int)Math.Round(rect.Width));
            SelectedHeight = Math.Max(0, (int)Math.Round(rect.Height));
            CoordinateText = $"X {SelectedX} / Y {SelectedY} / W {SelectedWidth} / H {SelectedHeight}";
        }

        internal void SetReadyStatus()
        {
            readyStatus = true;
            SetField(ref statusText, OpenVisionLanguageService.T("RoiEditor.Ready"), nameof(StatusText));
        }

        internal void RefreshLocalization()
        {
            foreach (string property in new[] { nameof(Title), nameof(PrimaryActionText), nameof(HelpText), nameof(ZoomOutText), nameof(ZoomInText), nameof(FitViewText) }) OnPropertyChanged(property);
            if (readyStatus) SetReadyStatus();
            if (SelectedRegion == null || SelectedRegion.ImageRect.IsEmpty) CoordinateText = OpenVisionLanguageService.T("RoiEditor.NoSelection");
        }

        private bool SetField<T>(ref T field, T value, [CallerMemberName] string propertyName = null)
        {
            if (EqualityComparer<T>.Default.Equals(field, value)) { return false; }
            field = value;
            OnPropertyChanged(propertyName);
            return true;
        }

        private void OnPropertyChanged([CallerMemberName] string propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }

    internal sealed class RoiEditorRegionViewModel : INotifyPropertyChanged
    {
        private Rect imageRect;
        private bool isSelected;

        public RoiEditorRegionViewModel(Rect imageRect)
        {
            Id = Guid.NewGuid();
            this.imageRect = imageRect;
        }

        public event PropertyChangedEventHandler PropertyChanged;

        public Guid Id { get; }

        public Rect ImageRect
        {
            get => imageRect;
            set
            {
                if (imageRect == value) { return; }
                imageRect = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(DisplayText));
            }
        }

        public bool IsSelected
        {
            get => isSelected;
            set
            {
                if (isSelected == value) { return; }
                isSelected = value;
                OnPropertyChanged();
            }
        }

        public string DisplayText
        {
            get
            {
                if (ImageRect.IsEmpty) { return OpenVisionLanguageService.T("RoiEditor.Empty"); }
                return $"{Math.Round(ImageRect.X):0}, {Math.Round(ImageRect.Y):0}, {Math.Round(ImageRect.Width):0} x {Math.Round(ImageRect.Height):0}";
            }
        }

        private void OnPropertyChanged([CallerMemberName] string propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
