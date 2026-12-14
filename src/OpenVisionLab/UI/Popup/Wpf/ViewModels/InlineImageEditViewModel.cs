using OpenVisionLab.Mvvm;
using System;
using System.Windows.Input;

namespace OpenVisionLab
{
    internal sealed class InlineImageEditViewModel : ObservableObject
    {
        private string status = string.Empty;
        private readonly Func<int> regionCount;

        internal InlineImageEditViewModel(bool multi, bool template, Func<int> regionCount)
        {
            IsMulti = multi; IsTemplate = template; this.regionCount = regionCount;
            ApplyCommand = new RelayCommand(() => Requested?.Invoke("apply"));
            CancelCommand = new RelayCommand(() => Requested?.Invoke("cancel"));
            WholeCommand = new RelayCommand(() => Requested?.Invoke("whole"));
            AddCommand = new RelayCommand(() => Requested?.Invoke("add"));
            DeleteCommand = new RelayCommand(() => Requested?.Invoke("delete"));
            LargeCommand = new RelayCommand(() => Requested?.Invoke("large"));
        }

        internal event Action<string> Requested;
        public bool IsMulti { get; }
        public bool IsTemplate { get; }
        public string Title => IsTemplate ? OpenVisionLanguageService.T("InlineImageEdit.TemplateRegion") : IsMulti ? string.Format(OpenVisionLanguageService.T("InlineImageEdit.RegionsFormat"), regionCount()) : "ROI";
        internal void RefreshTitle() => OnPropertyChanged(nameof(Title));
        public string Notice => OpenVisionLanguageService.T("InlineImageEdit.Notice");
        public string ApplyText => IsTemplate ? OpenVisionLanguageService.T("InlineImageEdit.RegisterTemplate") : OpenVisionLanguageService.T("InlineImageEdit.Apply");
        public string CancelText => OpenVisionLanguageService.T("Common.Cancel");
        public string WholeText => OpenVisionLanguageService.T("InlineImageEdit.WholeImage");
        public string AddText => OpenVisionLanguageService.T("InlineImageEdit.Add");
        public string DeleteText => OpenVisionLanguageService.T("InlineImageEdit.DeleteSelected");
        public string LargeText => OpenVisionLanguageService.T("InlineImageEdit.EditLarger");
        public string Status { get => status; internal set => SetProperty(ref status, value); }
        public ICommand ApplyCommand { get; }
        public ICommand CancelCommand { get; }
        public ICommand WholeCommand { get; }
        public ICommand AddCommand { get; }
        public ICommand DeleteCommand { get; }
        public ICommand LargeCommand { get; }

    }
}
