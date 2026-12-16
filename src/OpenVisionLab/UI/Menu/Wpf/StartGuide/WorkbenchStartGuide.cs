using OpenVisionLab.Mvvm;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;

namespace OpenVisionLab
{
    public sealed class WorkbenchStartGuide : ObservableObject
    {
        private static readonly string[] Topics = { "Open", "Tools", "Region", "Connect", "Run", "Result" };
        private readonly Func<bool> canOpen;
        private readonly Action changed;
        private readonly Action saveFailed;
        private readonly Func<WorkbenchExample, Task<string>> openExample;
        private Func<bool> finish;
        private bool offered;
        private bool galleryFromGuide;
        private string exampleError = string.Empty;
        private int index;

        internal WorkbenchStartGuide(Func<bool> canOpen, Action changed, Action saveFailed,
            Func<WorkbenchExample, Task<string>> openExample)
        {
            this.canOpen = canOpen;
            this.changed = changed;
            this.saveFailed = saveFailed;
            this.openExample = openExample;
            OpenCommand = new RelayCommand(Open, () => !IsReading && !IsOpeningExample && canOpen());
            CloseCommand = new RelayCommand(Close, () => IsOpen && !IsOpeningExample);
            BackCommand = new RelayCommand(() => Index--, () => IsOpen && !IsOpeningExample && index > 0);
            NextCommand = new RelayCommand(() => { if (AtEnd) Close(); else Index++; }, () => IsOpen && !IsOpeningExample);
            LocateCommand = new RelayCommand(() => SetMode(true, true), () => IsReading && !IsOpeningExample);
            ReturnCommand = new RelayCommand(() => SetMode(true, false), () => IsTour && canOpen());
            GalleryCommand = new RelayCommand(OpenGallery, () => !IsGallery && !IsOpeningExample && (IsReading || canOpen()));
            CloseGalleryCommand = new RelayCommand(CloseGallery, () => IsGallery && !IsOpeningExample);
            TryExampleCommand = new RelayCommand(() => ExampleOpening = OpenExampleAsync(WorkbenchExample.Contacts),
                () => IsReading && !IsOpeningExample);
            OpenExampleCommand = new RelayCommand<WorkbenchExample>(example => ExampleOpening = OpenExampleAsync(example),
                example => IsGallery && !IsOpeningExample && Examples.Contains(example));
        }

        public ICommand OpenCommand { get; }
        public ICommand CloseCommand { get; }
        public ICommand BackCommand { get; }
        public ICommand NextCommand { get; }
        public ICommand LocateCommand { get; }
        public ICommand ReturnCommand { get; }
        public ICommand GalleryCommand { get; }
        public ICommand CloseGalleryCommand { get; }
        public ICommand TryExampleCommand { get; }
        public ICommand OpenExampleCommand { get; }
        public Task ExampleOpening { get; private set; } = Task.CompletedTask;

        public bool IsOpen { get; private set; }
        public bool IsTour { get; private set; }
        public bool IsGallery { get; private set; }
        public bool IsReading => IsOpen && !IsTour && !IsGallery;
        public bool IsOpeningExample { get; private set; }
        public string ExampleStatus => IsOpeningExample ? this["OpeningExample"] : exampleError;
        public string GalleryCloseText => OpenVisionLanguageService.T("Common.Close");
        public IReadOnlyList<WorkbenchExample> Examples { get; } = Array.AsReadOnly(new[]
        {
            WorkbenchExample.Contacts, WorkbenchExample.Shapes, WorkbenchExample.PcbSolder,
            WorkbenchExample.CapsuleShell, WorkbenchExample.MechanicalPart
        });
        public bool AtEnd => index == Topics.Length - 1;
        public string this[string key] => OpenVisionLanguageService.T("Workbench.Start." + key);
        public string Title => this[Topics[index]];
        public string Instructions => this[Topics[index] + ".Help"];
        public string Hint => this[Topics[index] + ".Tip"];
        public string Advance => this[AtEnd ? "Done" : "Next"];
        public string Progress => $"{index + 1} / {Topics.Length}";
        public IReadOnlyList<KeyValuePair<string, string>> Steps => Topics.Select((topic, n) =>
            new KeyValuePair<string, string>($"{n + 1:00}", this[topic])).ToArray();
        public int Index
        {
            get => index;
            set
            {
                if (!IsOpen || value == index || value < 0 || value >= Topics.Length) return;
                index = value;
                OnPropertyChanged(nameof(Index));
                OnPropertyChanged(nameof(Title));
                OnPropertyChanged(nameof(Instructions));
                OnPropertyChanged(nameof(Hint));
                OnPropertyChanged(nameof(Advance));
                OnPropertyChanged(nameof(Progress));
                OnPropertyChanged(nameof(AtEnd));
                CommandManager.InvalidateRequerySuggested();
            }
        }

        internal void Offer(SystemState state)
        {
            if (offered || state?.ShouldOfferStartGuide != true) return;
            offered = true;
            finish = state.TryFinishStartGuide;
            Open();
        }

        internal void RefreshLanguage() => OnPropertyChanged(string.Empty);

        private void Open()
        {
            if (!canOpen() || IsReading) return;
            if (!IsOpen) index = 0;
            SetMode(true, false);
        }

        private void SetMode(bool open, bool tour)
        {
            IsOpen = open;
            IsTour = tour;
            IsGallery = false;
            exampleError = string.Empty;
            RefreshMode();
        }

        private void RefreshMode()
        {
            changed();
            OnPropertyChanged(string.Empty);
            CommandManager.InvalidateRequerySuggested();
        }

        private void Close()
        {
            if (!IsOpen || IsOpeningExample) return;
            SetMode(false, false);
            if (finish == null) return;
            if (finish()) finish = null;
            else saveFailed();
        }

        private void OpenGallery()
        {
            galleryFromGuide = IsReading || IsTour;
            IsOpen = true;
            IsTour = false;
            IsGallery = true;
            exampleError = string.Empty;
            RefreshMode();
        }

        private void CloseGallery() => SetMode(galleryFromGuide, false);

        private async Task OpenExampleAsync(WorkbenchExample example)
        {
            IsOpeningExample = true;
            exampleError = string.Empty;
            RefreshMode();
            try { exampleError = await openExample(example); }
            finally
            {
                IsOpeningExample = false;
                if (exampleError.Length == 0) Close();
                else RefreshMode();
            }
        }
    }
}
