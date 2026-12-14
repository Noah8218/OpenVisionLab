using MahApps.Metro.IconPacks;
using System.ComponentModel;
using System.Windows;
using System.Windows.Media;

namespace OpenVisionLab.Docking.Controls
{
    public sealed class OpenVisionDockingGuideZoneContent : INotifyPropertyChanged
    {
        public PackIconMaterialKind IconKind { get; set; }

        public double IconSize { get; set; } = 24D;

        public Brush IconBrush { get; set; } = Brushes.LightBlue;

        private string title = string.Empty;

        public event PropertyChangedEventHandler PropertyChanged;

        public string TitleKey { get; set; } = string.Empty;

        public string Title
        {
            get => string.IsNullOrEmpty(TitleKey) ? title : OpenVisionLanguageService.T(TitleKey);
            set => title = value;
        }

        public Brush TitleBrush { get; set; } = Brushes.White;

        public FontWeight TitleFontWeight { get; set; } = FontWeights.SemiBold;

        private string detail = string.Empty;

        public string DetailKey { get; set; } = string.Empty;

        public string Detail
        {
            get => string.IsNullOrEmpty(DetailKey) ? detail : OpenVisionLanguageService.T(DetailKey);
            set => detail = value;
        }

        internal void RefreshLocalization()
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Title)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Detail)));
        }

        public Brush DetailBrush { get; set; } = Brushes.LightGray;

        public double DetailFontSize { get; set; } = 10D;
    }
}
