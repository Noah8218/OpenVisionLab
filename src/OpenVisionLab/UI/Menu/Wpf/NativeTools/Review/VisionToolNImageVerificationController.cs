using OpenVisionLab.Vision2D.Pipeline;
using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media.Imaging;
using OpenVisionLab.Mvvm;

namespace OpenVisionLab
{
    internal sealed class VisionToolNImageVerificationController : INotifyPropertyChanged, IDisposable
    {
        private readonly string toolName;
        private readonly string recipeName;
        private readonly Func<VisionPipelineStep> createStep;
        private readonly bool normalizeInputToGray;
        private CancellationTokenSource cancellationSource;
        private VisionToolNImageVerificationSession session;
        private VisionToolNImageVerificationRow selectedRow;
        private BitmapImage selectedSourceImage;
        private BitmapImage selectedDrawingImage;
        private string statusText = string.Empty;
        private string progressText = string.Empty;
        private string selectedEvidenceText = string.Empty;
        private bool isRunning;
        private bool disposed;
        private Func<VisionPipeline> captureMainPipeline;
        private Func<string, Dictionary<string, (string Path, string Name)>> captureMainImages;
        private IReadOnlyList<string> mainImageNames;
        private Func<IReadOnlyDictionary<string, string>> mainInputSnapshots;
        private Func<string> mainInputIdentity;
        private Func<bool> mainSessionActive;
        private Action<bool, Action> mainRunning;
        private Action<VisionToolNImageVerificationProgress> mainProgress;
        private Func<VisionToolNImageVerificationSession, string, bool> mainFinished;
        private Action mainStopping;
        private string evidenceDirectory = string.Empty;
        private bool evidenceTransferred;
        private bool stopNotified;
        private int runEpoch;

        private VisionToolNImageValidationPromotionResult lastPromotionResult;
        private readonly RelayCommand<Window> addFilesCommand;
        private readonly RelayCommand<Window> addFolderCommand;
        private readonly RelayCommand<Window> clearImagesCommand;
        private readonly RelayCommand runCommand;
        private readonly RelayCommand stopCommand;
        private readonly RelayCommand<Window> exportHtmlCommand;
        private readonly RelayCommand<Window> promoteLocatorValidationCommand;
        private readonly VisionToolLanguageChangeController languageChangeController;

        public VisionToolNImageVerificationController(
            string toolName,
            string recipeName,
            Func<VisionPipelineStep> createStep,
            bool normalizeInputToGray)
        {
            this.toolName = string.IsNullOrWhiteSpace(toolName) ? "Tool" : toolName.Trim();
            this.recipeName = string.IsNullOrWhiteSpace(recipeName) ? "Default" : recipeName.Trim();
            this.createStep = createStep ?? throw new ArgumentNullException(nameof(createStep));
            this.normalizeInputToGray = normalizeInputToGray;
            addFilesCommand = new RelayCommand<Window>(AddFiles, _ => CanEditImages);
            addFolderCommand = new RelayCommand<Window>(AddFolder, _ => CanEditImages);
            clearImagesCommand = new RelayCommand<Window>(_ => ClearImages(), _ => CanEditImages);
            runCommand = new RelayCommand(Run, () => CanRun);
            stopCommand = new RelayCommand(Stop, () => CanStop);
            exportHtmlCommand = new RelayCommand<Window>(ExportHtml, _ => CanExport);
            ReplayCommand = new RelayCommand<Window>(owner =>
                VisionToolNImageReplayController.Show(owner, ImagePaths, session, SelectedRow), _ => !disposed && !IsRunning);
            promoteLocatorValidationCommand = new RelayCommand<Window>(
                PromptAndPromoteLocatorValidation,
                _ => CanPromoteLocatorValidation);
            languageChangeController = VisionToolLanguageChangeController.Attach(RefreshLocalization);
            StatusText = OpenVisionLanguageService.T("VisionTool.NImage.SelectImageFilesOrOne");
            RefreshState();
        }

        internal void ConfigureMain(IReadOnlyList<string> paths, Func<VisionPipeline> capture, Func<bool> active,
            Action<bool, Action> running, Action<VisionToolNImageVerificationProgress> progress,
            Func<VisionToolNImageVerificationSession, string, bool> finished, Action stopping,
            Func<string, Dictionary<string, (string Path, string Name)>> captureImages = null, IReadOnlyList<string> names = null, Func<IReadOnlyDictionary<string, string>> inputSnapshots = null, Func<string> inputIdentity = null, VisionToolNImageVerificationSession retained = null)
        {
            captureMainImages = captureImages;
            mainImageNames = names;
            mainInputSnapshots = inputSnapshots;
            mainInputIdentity = inputIdentity;
            captureMainPipeline = capture ?? throw new ArgumentNullException(nameof(capture));
            mainSessionActive = active ?? throw new ArgumentNullException(nameof(active));
            mainRunning = running;
            mainProgress = progress;
            mainFinished = finished;
            mainStopping = stopping;
            foreach (string path in paths ?? Array.Empty<string>()) { ImagePaths.Add(path); }
            StatusText = OpenVisionLanguageService.T("VisionTool.NImage.UseTheMainImageList");
            PopulatePendingRows();
            if (retained != null)
            {
                session = retained;
                evidenceDirectory = retained.EvidenceDirectory;
                evidenceTransferred = true;
                Rows.Clear();
                foreach (var row in retained.Rows) { Rows.Add(row); }
                SelectedRow = Rows.FirstOrDefault();
                StatusText = OpenVisionLanguageService.T("VisionTool.NImage.RetainedFrozenTestResultsRun");
            }
            OnPropertyChanged(nameof(ScopeText));
            RefreshState();
        }

        public event PropertyChangedEventHandler PropertyChanged;

        public ObservableCollection<string> ImagePaths { get; } = new ObservableCollection<string>();
        public ObservableCollection<VisionToolNImageVerificationRow> Rows { get; } =
            new ObservableCollection<VisionToolNImageVerificationRow>();

        public ICommand AddFilesCommand => addFilesCommand;

        public ICommand AddFolderCommand => addFolderCommand;

        public ICommand ClearImagesCommand => clearImagesCommand;

        public ICommand RunCommand => runCommand;

        public ICommand StopCommand => stopCommand;
        public ICommand MainStopCommand => captureMainPipeline == null ? null : stopCommand;

        public ICommand ExportHtmlCommand => exportHtmlCommand;
        public RelayCommand<Window> ReplayCommand { get; }
        public string ReplayText => OpenVisionLanguageService.T("VisionTool.Replay.Title");

        public ICommand PromoteLocatorValidationCommand => promoteLocatorValidationCommand;

        public string WindowTitle => string.Format(System.Globalization.CultureInfo.CurrentCulture, OpenVisionLanguageService.T("VisionTool.NImage.WindowTitle"), toolName);

        public string ScopeText => captureMainPipeline != null ? OpenVisionLanguageService.T("VisionTool.NImage.MainImagesPredecessorGatesExcluded") : OpenVisionLanguageService.T("VisionTool.NImage.FreezeTheCurrentToolView");

        public string SelectedCountText => string.Format(System.Globalization.CultureInfo.CurrentCulture, OpenVisionLanguageService.T("VisionTool.NImage.SelectedCountText"), ImagePaths.Count);

        public string ResultCountText => string.Format(System.Globalization.CultureInfo.CurrentCulture, OpenVisionLanguageService.T("VisionTool.NImage.ResultCountText"), Rows.Count(row => row.IsCompleted), Rows.Count(row => row.Status == "OK"), Rows.Count(row => row.IsNg), Rows.Count(row => row.IsError), Rows.Count(row => row.IsUngated));

        public string AddFilesText => OpenVisionLanguageService.T("VisionTool.NImage.AddFiles");
        public string AddFilesToolTipText => OpenVisionLanguageService.T("VisionTool.NImage.AddFilesToolTip");
        public string AddFolderText => OpenVisionLanguageService.T("VisionTool.NImage.AddFolder");
        public string AddFolderToolTipText => OpenVisionLanguageService.T("VisionTool.NImage.AddFolderToolTip");
        public string ClearImagesText => OpenVisionLanguageService.T("VisionTool.NImage.ClearImages");
        public string ClearImagesToolTipText => OpenVisionLanguageService.T("VisionTool.NImage.ClearImagesToolTip");
        public string RunText => OpenVisionLanguageService.T("VisionTool.NImage.Run");
        public string RunToolTipText => OpenVisionLanguageService.T("VisionTool.NImage.RunToolTip");
        public string StopText => OpenVisionLanguageService.T("VisionTool.NImage.Stop");
        public string StopToolTipText => OpenVisionLanguageService.T("VisionTool.NImage.StopToolTip");
        public string ExportHtmlText => OpenVisionLanguageService.T("VisionTool.NImage.ExportHtml");
        public string ExportHtmlToolTipText => OpenVisionLanguageService.T("VisionTool.NImage.ExportHtmlToolTip");
        public string ImageListTitleText => OpenVisionLanguageService.T("VisionTool.NImage.ImageListTitle");
        public string FileHeaderText => OpenVisionLanguageService.T("VisionTool.NImage.FileHeader");
        public string StatusHeaderText => OpenVisionLanguageService.T("VisionTool.NImage.StatusHeader");
        public string MetricHeaderText => OpenVisionLanguageService.T("Workbench.Results.Metric");
        public string ReviewReasonHeaderText => OpenVisionLanguageService.T("VisionTool.NImage.ReviewReasonHeader");
        public string SourceImageHeaderText => OpenVisionLanguageService.T("VisionTool.NImage.SourceImageHeader");
        public string ResultImageHeaderText => OpenVisionLanguageService.T("VisionTool.NImage.ResultImageHeader");
        public string ImageNavigationHintText => OpenVisionLanguageService.T("VisionTool.NImage.ImageNavigationHint");

        public string StatusText
        {
            get => statusText;
            private set => SetProperty(ref statusText, value);
        }

        public string ProgressText
        {
            get => progressText;
            private set => SetProperty(ref progressText, value);
        }

        public string SelectedEvidenceText
        {
            get => selectedEvidenceText;
            private set => SetProperty(ref selectedEvidenceText, value);
        }

        public bool IsRunning
        {
            get => isRunning;
            private set
            {
                if (SetProperty(ref isRunning, value))
                {
                    RefreshState();
                }
            }
        }

        public bool CanEditImages => !disposed && captureMainPipeline == null && !IsRunning;
        public bool CanRun => !disposed && !IsRunning && ImagePaths.Count > 0 && (mainSessionActive?.Invoke() ?? true);
        public bool CanStop => IsRunning && (captureMainPipeline == null || !stopNotified);
        public bool CanExport => !IsRunning
            && session != null
            && !string.IsNullOrWhiteSpace(session.BatchSummaryPath)
            && File.Exists(session.BatchSummaryPath);
        public bool IsLocatorPromotionSupported => captureMainPipeline == null && IsLocatorToolName(toolName);
        public bool CanPromoteLocatorValidation => IsLocatorPromotionSupported
            && !IsRunning
            && session != null
            && !session.WasCancelled
            && session.Rows.Count > 0
            && session.Rows.All(row => row.Success);
        public string PromoteLocatorValidationText => OpenVisionLanguageService.T("VisionTool.NImage.PromoteLocatorValidation");
        public string PromoteLocatorValidationToolTipText => OpenVisionLanguageService.T("VisionTool.NImage.PromoteLocatorValidationToolTip");
        public string PromotionConfirmationText => string.Format(System.Globalization.CultureInfo.CurrentCulture, OpenVisionLanguageService.T("VisionTool.NImage.PromotionConfirmationText"), recipeName, Rows.Count);
        internal VisionToolNImageValidationPromotionResult LastPromotionResult => lastPromotionResult;

        public VisionToolNImageVerificationRow SelectedRow
        {
            get => selectedRow;
            set
            {
                if (SetProperty(ref selectedRow, value))
                {
                    LoadSelectedEvidence();
                }
            }
        }

        public BitmapImage SelectedSourceImage
        {
            get => selectedSourceImage;
            private set => SetProperty(ref selectedSourceImage, value);
        }

        public BitmapImage SelectedDrawingImage
        {
            get => selectedDrawingImage;
            private set => SetProperty(ref selectedDrawingImage, value);
        }

        private void AddFiles(Window owner)
        {
            OpenFileDialog dialog = new OpenFileDialog
            {
                Title = OpenVisionLanguageService.T("VisionTool.NImage.AddNImageVerificationFiles"),
                Filter = OpenVisionLanguageService.T("VisionTool.AutoMPoint.ImageFilter"),
                Multiselect = true,
                CheckFileExists = true,
                InitialDirectory = OpenVisionImageDirectoryResolver.ResolveOpenImageDirectory(null)
            };
            if (dialog.ShowDialog(owner) == true)
            {
                AddImagePaths(dialog.FileNames);
            }
        }

        private void AddFolder(Window owner)
        {
            OpenFolderDialog dialog = new OpenFolderDialog
            {
                Title = OpenVisionLanguageService.T("VisionTool.NImage.AddOneNImageVerification"),
                Multiselect = false,
                InitialDirectory = OpenVisionImageDirectoryResolver.ResolveOpenImageDirectory(null)
            };
            if (dialog.ShowDialog(owner) != true)
            {
                return;
            }

            OpenVisionImageDirectoryResolver.RememberImagePath(dialog.FolderName);

            if (!OpenVisionRecipeValidationSetStorage.TryGetTopLevelImagePaths(
                    dialog.FolderName,
                    out IReadOnlyList<string> paths,
                    out string error))
            {
                StatusText = OpenVisionLanguageService.T("VisionTool.NImage.CouldNotReadFolder") + " " + error;
                return;
            }

            AddImagePaths(paths);
        }

        public void AddImagePaths(IEnumerable<string> paths)
        {
            try
            {
                List<string> combined = VisionToolNImageVerificationService.NormalizeImagePaths(
                    ImagePaths.Concat(paths ?? Enumerable.Empty<string>()));
                ImagePaths.Clear();
                foreach (string path in combined)
                {
                    ImagePaths.Add(path);
                }

                ClearRetainedResults();
                PopulatePendingRows();
                OpenVisionImageDirectoryResolver.RememberImagePath(ImagePaths.FirstOrDefault());
                StatusText = string.Format(System.Globalization.CultureInfo.CurrentCulture, OpenVisionLanguageService.T("VisionTool.NImage.PreparedImages"), ImagePaths.Count);
            }
            catch (Exception ex)
            {
                StatusText = ex.GetBaseException().Message;
            }

            RefreshState();
        }

        private void ClearImages()
        {
            if (IsRunning)
            {
                return;
            }

            ImagePaths.Clear();
            ClearRetainedResults();
            StatusText = OpenVisionLanguageService.T("VisionTool.NImage.ClearedTheImageList");
            RefreshState();
        }

        public async Task RunAsync()
        {
            if (!CanRun)
            {
                return;
            }

            string inputIdentity;
            try { inputIdentity = mainInputIdentity?.Invoke(); }
            catch (Exception ex) { StatusText = ex.GetBaseException().Message; return; }
            VisionPipeline frozen = null;
            try { frozen = captureMainPipeline?.Invoke(); }
            catch (Exception ex) { StatusText = OpenVisionLanguageService.T("VisionTool.NImage.VerificationFailed") + " " + ex.GetBaseException().Message; return; }
            ReleaseEvidence();
            if (captureMainPipeline != null) { evidenceDirectory = Path.Combine(Path.GetTempPath(), "OpenVisionLab", "NImage", Guid.NewGuid().ToString("N")); }
            string runEvidenceDirectory = evidenceDirectory;
            Dictionary<string, (string Path, string Name)> identities;
            try { identities = captureMainImages?.Invoke(runEvidenceDirectory); }
            catch (Exception ex) { ReleaseEvidence(); StatusText = OpenVisionLanguageService.T("VisionTool.NImage.VerificationFailed") + " " + ex.GetBaseException().Message; return; }
            IReadOnlyList<string> frozenPaths = identities?.Keys.ToArray() ?? ImagePaths.ToArray();
            int epoch = ++runEpoch;
            stopNotified = false;
            cancellationSource?.Dispose();
            cancellationSource = new CancellationTokenSource();
            CancellationToken token = cancellationSource.Token;
            PopulatePendingRows();
            session = null;
            IsRunning = true;
            mainRunning?.Invoke(true, Stop);
            StatusText = OpenVisionLanguageService.T("VisionTool.NImage.FreezingCurrentSettingsAndStarting");
            ProgressText = $"0 / {ImagePaths.Count:N0}";
            Progress<VisionToolNImageVerificationProgress> progress =
                new Progress<VisionToolNImageVerificationProgress>(item =>
                {
                    if (epoch != runEpoch || !IsRunning) { return; }
                    if (disposed || (mainSessionActive?.Invoke() == false)) { cancellationSource?.Cancel(); return; }
                    mainProgress?.Invoke(item);
                    if (item.IsStarting) { return; }
                    int rowIndex = item.CompletedCount - 1;
                    if (rowIndex >= 0 && rowIndex < Rows.Count)
                    {
                        Rows[rowIndex] = item.Row;
                    }
                    else
                    {
                        Rows.Add(item.Row);
                    }
                    ProgressText = $"{item.CompletedCount:N0} / {item.TotalCount:N0}";
                    NotifyResultCounts();
                });

            string failure = string.Empty;
            try
            {
                session = await VisionToolNImageVerificationService.RunAsync(
                    toolName,
                    recipeName,
                    createStep,
                    normalizeInputToGray,
                    frozenPaths,
                    progress,
                    token, frozen, runEvidenceDirectory, identities, mainInputSnapshots?.Invoke(), inputIdentity,
                    executionPipelineIsNormalized: frozen != null);
                if (disposed) { return; }
                Rows.Clear();
                foreach (VisionToolNImageVerificationRow row in session.Rows)
                {
                    Rows.Add(row);
                }

                SelectedRow = Rows.FirstOrDefault(row => !row.Success)
                    ?? Rows.FirstOrDefault(row => !string.IsNullOrWhiteSpace(row.ReviewReasonText))
                    ?? Rows.FirstOrDefault();
                string state = session.WasCancelled
                    ? OpenVisionLanguageService.T("VisionTool.NImage.StoppedPartialResult")
                    : OpenVisionLanguageService.T("VisionTool.NImage.Completed");
                StatusText = session.HasAcceptance
                    ? string.Format(System.Globalization.CultureInfo.CurrentCulture, OpenVisionLanguageService.T("VisionTool.NImage.CompletedWithGate"), state, Rows.Count)
                    : string.Format(System.Globalization.CultureInfo.CurrentCulture, OpenVisionLanguageService.T("VisionTool.NImage.CompletedWithoutGate"), state, Rows.Count);
            }
            catch (Exception ex)
            {
                failure = ex.GetBaseException().Message;
                if (!disposed) { StatusText = OpenVisionLanguageService.T("VisionTool.NImage.VerificationFailed") + " " + failure; }
            }
            finally
            {
                mainRunning?.Invoke(false, null);
                if (mainSessionActive?.Invoke() == true) { evidenceTransferred = mainFinished?.Invoke(session, failure) == true; }
                IsRunning = false;
                if (disposed) { ReleaseEvidence(); }
                int completedCount = Rows.Count(row => row.IsCompleted);
                ProgressText = completedCount == 0 ? string.Empty : $"{completedCount:N0} / {ImagePaths.Count:N0}";
                NotifyResultCounts();
            }
        }

        public void Stop()
        {
            if (!CanStop)
            {
                return;
            }

            cancellationSource?.Cancel();
            if (!stopNotified) { stopNotified = true; mainStopping?.Invoke(); }
            RefreshState();
            StatusText = OpenVisionLanguageService.T("VisionTool.NImage.StopRequestedPartialResultsWill");
        }

        private async void Run()
        {
            await RunAsync();
            RefreshState();
        }

        private void PromptAndPromoteLocatorValidation(Window owner)
        {
            if (!CanPromoteLocatorValidation)
            {
                return;
            }

            MessageBoxResult result = MessageBox.Show(
                owner ?? Application.Current?.MainWindow,
                PromotionConfirmationText,
                OpenVisionLanguageService.T("VisionTool.NImage.PromoteLocator"),
                MessageBoxButton.YesNo,
                MessageBoxImage.Question,
                MessageBoxResult.No);
            if (result != MessageBoxResult.Yes)
            {
                return;
            }

            PromoteLocatorValidation();
        }

        private void ExportHtml(Window owner)
        {
            if (!CanExport)
            {
                return;
            }

            SaveFileDialog dialog = new SaveFileDialog
            {
                Title = OpenVisionLanguageService.T("VisionTool.NImage.SaveNImageVerificationHTML"),
                Filter = OpenVisionLanguageService.T("VisionTool.NImage.HtmlFileFilter"),
                AddExtension = true,
                DefaultExt = ".html",
                InitialDirectory = OpenVisionImageDirectoryResolver.ResolveOpenImageDirectory(null),
                FileName =
                    $"OpenVisionLab_{SanitizeFileName(toolName)}_NImage_{DateTime.Now:yyyyMMdd_HHmmss}.html"
            };
            if (dialog.ShowDialog(owner) != true)
            {
                return;
            }

            if (VisionToolNImageVerificationHtmlReportExporter.TryExport(
                    session,
                    dialog.FileName,
                    OpenVisionLanguageService.CurrentLanguage,
                    out string error))
            {
                OpenVisionImageDirectoryResolver.RememberImagePath(dialog.FileName);
                StatusText = OpenVisionLanguageService.T("VisionTool.NImage.SavedHTMLReport") + " " + dialog.FileName;
            }
            else
            {
                StatusText = OpenVisionLanguageService.T("VisionTool.NImage.CouldNotSaveHTMLReport") + " " + error;
            }
        }

        public bool PromoteLocatorValidation()
        {
            if (!CanPromoteLocatorValidation)
            {
                return false;
            }

            if (!VisionToolNImageValidationPromotionService.TryPromoteLocatorExpectedSuccess(
                    recipeName,
                    session,
                    out VisionToolNImageValidationPromotionResult promotion,
                    out string error))
            {
                StatusText = OpenVisionLanguageService.T("VisionTool.NImage.RecipeManagerPromotionFailed") + " " + error;
                return false;
            }

            lastPromotionResult = promotion;
            StatusText = string.Format(
                System.Globalization.CultureInfo.CurrentCulture,
                OpenVisionLanguageService.T("VisionTool.NImage.PromotionCompleteRecipe0Pipeline"),
                promotion.RecipeName,
                promotion.PipelineName,
                promotion.ValidationSetName,
                promotion.ImageCount);
            RefreshState();
            return true;
        }

        public void Dispose()
        {
            if (disposed)
            {
                return;
            }

            if (IsRunning) { Stop(); }
            disposed = true;
            cancellationSource?.Cancel();
            cancellationSource?.Dispose();
            cancellationSource = null;
            languageChangeController.Dispose();
            if (!IsRunning) { ReleaseEvidence(); }
        }

        private void ReleaseEvidence()
        {
            string directory = evidenceDirectory;
            evidenceDirectory = string.Empty;
            bool retained = evidenceTransferred;
            evidenceTransferred = false;
            if (retained || string.IsNullOrEmpty(directory)) { return; }
            try { if (Directory.Exists(directory)) { Directory.Delete(directory, true); } }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        private void ClearRetainedResults()
        {
            Rows.Clear();
            SelectedRow = null;
            session = null;
            ProgressText = string.Empty;
            NotifyResultCounts();
        }

        private void PopulatePendingRows()
        {
            Rows.Clear();
            int index = 0;
            foreach (string path in ImagePaths)
            {
                Rows.Add(new VisionToolNImageVerificationRow
                {
                    Index = ++index,
                    ImagePath = path,
                    DisplayName = mainImageNames?.ElementAtOrDefault(index - 1) ?? string.Empty,
                    Status = OpenVisionLanguageService.T("VisionTool.NImage.READY"),
                    IsCompleted = false
                });
            }

            SelectedRow = Rows.FirstOrDefault();
            NotifyResultCounts();
        }

        private void LoadSelectedEvidence()
        {
            SelectedSourceImage = null;
            SelectedDrawingImage = null;
            SelectedEvidenceText = string.Empty;
            if (SelectedRow == null)
            {
                return;
            }

            if (!SelectedRow.IsCompleted)
            {
                string sizeError = OpenVisionWorkspaceImageAdmission.GetPixelLimitError(SelectedRow.ImagePath);
                if (sizeError == null)
                {
                    SelectedSourceImage = OpenVisionBitmapImagePreviewFactory.TryCreateFromPath(SelectedRow.ImagePath, decodePixelWidth: 0);
                }
                SelectedEvidenceText = sizeError ?? OpenVisionLanguageService.T("VisionTool.NImage.ReadyToRunTheDecision");
                return;
            }

            VisionToolNImageVerificationRow row = SelectedRow;
            using (FileStream source = VisionToolNImageVerificationService.TryOpenVerifiedImage(row.SourceSnapshotPath, row.SourceSha256))
            {
                SelectedSourceImage = OpenVisionBitmapImagePreviewFactory.TryCreateFromStream(source);
            }
            using (FileStream drawing = VisionToolNImageVerificationService.TryOpenVerifiedImage(row.DrawingPath, row.DrawingSha256))
            {
                SelectedDrawingImage = OpenVisionBitmapImagePreviewFactory.TryCreateFromStream(drawing);
            }

            List<string> parts = new List<string>();
            if (SelectedSourceImage == null)
            {
                parts.Add(OpenVisionLanguageService.T("VisionTool.NImage.Report.SourceSnapshotHashMismatch"));
            }
            if (SelectedDrawingImage == null)
            {
                parts.Add(OpenVisionLanguageService.T(string.IsNullOrWhiteSpace(row.DrawingPath)
                    ? "VisionTool.NImage.Report.ResultDrawingMissing"
                    : "VisionTool.NImage.Report.ResultDrawingHashMismatch"));
            }
            parts.Add($"#{row.Index:0000} {row.FileName}");
            parts.Add(row.Status + $" · {row.TotalMilliseconds:0.###} ms");

            if (!string.IsNullOrWhiteSpace(row.TargetStep?.Name))
            {
                parts.Add(string.Format(OpenVisionLanguageService.T(row.TargetStep.TargetLabelKey), row.TargetStep.Name));
            }
            if (SelectedDrawingImage != null && row.DrawingStep is VisionToolNImageVerificationStep drawingStep)
            {
                parts.Add(string.Format(OpenVisionLanguageService.T("VisionTool.NImage.Report.DrawingStep"), drawingStep.Name));
                if (!string.IsNullOrWhiteSpace(drawingStep.InputLayer) && !string.IsNullOrWhiteSpace(drawingStep.OutputLayer))
                {
                    parts.Add(string.Format(OpenVisionLanguageService.T("VisionTool.NImage.DrawingLayers"), drawingStep.InputLayer, drawingStep.OutputLayer));
                }
                if (!string.IsNullOrWhiteSpace(drawingStep.ConfiguredRoi))
                {
                    parts.Add(string.Format(OpenVisionLanguageService.T("VisionTool.NImage.ConfiguredRoi"), drawingStep.ConfiguredRoi));
                }
            }

            if (!string.IsNullOrWhiteSpace(row.FailedStep) && row.FailedStep.Trim() != "-")
            {
                parts.Add(OpenVisionLanguageService.T("VisionTool.NImage.FailedStep") + " " + row.FailedStep);
            }
            parts.Add(row.MetricText);
            if (SelectedSourceImage != null)
            {
                parts.Add(OpenVisionLanguageService.T("VisionTool.NImage.Report.InputSHA256") + " · " + row.SourceSha256);
            }
            if (!string.IsNullOrWhiteSpace(row.ReviewReasonText))
            {
                parts.Add(OpenVisionLanguageService.T("VisionTool.NImage.ReviewReason") + " " + row.ReviewReasonText);
            }
            if (!string.IsNullOrWhiteSpace(row.Message))
            {
                parts.Add(OpenVisionLanguageService.T("VisionTool.NImage.Message") + " " + row.Message);
            }

            SelectedEvidenceText = string.Join(Environment.NewLine, parts);
        }

        private void RefreshState()
        {
            addFilesCommand?.RaiseCanExecuteChanged();
            addFolderCommand?.RaiseCanExecuteChanged();
            clearImagesCommand?.RaiseCanExecuteChanged();
            runCommand?.RaiseCanExecuteChanged();
            stopCommand?.RaiseCanExecuteChanged();
            exportHtmlCommand?.RaiseCanExecuteChanged();
            ReplayCommand?.RaiseCanExecuteChanged();
            promoteLocatorValidationCommand?.RaiseCanExecuteChanged();
            OnPropertyChanged(nameof(SelectedCountText));
            OnPropertyChanged(nameof(CanEditImages));
            OnPropertyChanged(nameof(CanRun));
            OnPropertyChanged(nameof(CanStop));
            OnPropertyChanged(nameof(CanExport));
            OnPropertyChanged(nameof(IsLocatorPromotionSupported));
            OnPropertyChanged(nameof(CanPromoteLocatorValidation));
            OnPropertyChanged(nameof(PromotionConfirmationText));
        }

        private void NotifyResultCounts()
        {
            OnPropertyChanged(nameof(ResultCountText));
            OnPropertyChanged(nameof(CanExport));
            OnPropertyChanged(nameof(CanPromoteLocatorValidation));
            OnPropertyChanged(nameof(PromotionConfirmationText));
        }

        private void RefreshLocalization()
        {
            OnPropertyChanged(nameof(ReplayText));
            for (int index = 0; index < Rows.Count; index++)
            {
                VisionToolNImageVerificationRow row = Rows[index];
                if (row.IsCompleted)
                {
                    continue;
                }

                Rows[index] = new VisionToolNImageVerificationRow
                {
                    Index = row.Index,
                    ImagePath = row.ImagePath,
                    Status = OpenVisionLanguageService.T("VisionTool.NImage.READY"),
                    IsCompleted = false
                };
            }

            foreach (string propertyName in new[]
            {
                nameof(WindowTitle), nameof(ScopeText), nameof(SelectedCountText), nameof(ResultCountText),
                nameof(AddFilesText), nameof(AddFilesToolTipText), nameof(AddFolderText), nameof(AddFolderToolTipText),
                nameof(ClearImagesText), nameof(ClearImagesToolTipText), nameof(RunText), nameof(RunToolTipText),
                nameof(StopText), nameof(StopToolTipText), nameof(ExportHtmlText), nameof(ExportHtmlToolTipText),
                nameof(ImageListTitleText), nameof(FileHeaderText), nameof(StatusHeaderText), nameof(MetricHeaderText),
                nameof(ReviewReasonHeaderText), nameof(SourceImageHeaderText), nameof(ResultImageHeaderText),
                nameof(ImageNavigationHintText),
                nameof(PromoteLocatorValidationText), nameof(PromoteLocatorValidationToolTipText),
                nameof(PromotionConfirmationText)
            })
            {
                OnPropertyChanged(propertyName);
            }

            if (SelectedRow != null)
            {
                LoadSelectedEvidence();
            }
        }

        private bool SetProperty<T>(ref T field, T value, [CallerMemberName] string propertyName = null)
        {
            if (EqualityComparer<T>.Default.Equals(field, value))
            {
                return false;
            }

            field = value;
            OnPropertyChanged(propertyName);
            return true;
        }

        private void OnPropertyChanged([CallerMemberName] string propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }

        private static string SanitizeFileName(string value)
        {
            char[] invalid = Path.GetInvalidFileNameChars();
            string sanitized = new string((value ?? string.Empty)
                .Select(character => invalid.Contains(character) || char.IsWhiteSpace(character) ? '_' : character)
                .ToArray());
            return string.IsNullOrWhiteSpace(sanitized) ? "Tool" : sanitized;
        }

        private static bool IsLocatorToolName(string value)
        {
            return string.Equals(value, "Matching", StringComparison.OrdinalIgnoreCase)
                || string.Equals(value, "EdgeBasedMatching", StringComparison.OrdinalIgnoreCase)
                || string.Equals(value, "FeatureMatching", StringComparison.OrdinalIgnoreCase);
        }
    }
}
