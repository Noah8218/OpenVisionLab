using MahApps.Metro.IconPacks;
using OpenVisionLab.Core;
using OpenVisionLab.Vision2D.Pipeline;
using OpenVisionLab.Vision2D.Tool;
using OpenVisionLab.ImageSpace.Core;
using OpenVisionLab.Mvvm;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Input;
using Size = System.Windows.Size;

namespace OpenVisionLab
{
    // Main display slots are separate from ImageSpace layers and inspection input routing.
    public sealed class OpenVisionWorkbenchViewerViewModel : ObservableObject, IDisposable
    {
        private readonly IDisplayManager displayManager;
        private readonly OpenVisionWorkbenchViewModel workbench;
        private readonly Dictionary<int, OpenVisionWorkbenchViewerPane[]> layouts;
        private readonly Dictionary<string, Bitmap> snapshots = new();
        private readonly Dictionary<string, string> snapshotNames = new();
        private readonly Dictionary<string, IReadOnlyList<OpenVisionMainPaneOverlay>> snapshotOverlays = new();
        private readonly WorkbenchOverlayAppearanceStore overlayAppearances;
        private readonly List<WorkbenchViewerResultSnapshot> resultSnapshots = new();
        private int layout = 2;
        private int activeIndex = 1;
        private bool disposed;
        private bool sync = true;
        private bool overlayVisible = true;
        private bool roiVisible = true;
        private bool pointsVisible = true, fitsVisible = true, measuresVisible = true, labelsVisible = true, compare;
        private double divider = 50;
        private Bitmap original;
        private System.Windows.Media.Imaging.BitmapSource originalPreview;
        private string resultObjectLayer;
        private bool resultObjectsInFinal;
        private IReadOnlyList<VisionToolOverlay> rejectedResultObjects = Array.Empty<VisionToolOverlay>();
        private VisionToolOverlay selectedResultObject;

        internal OpenVisionWorkbenchViewerViewModel(IDisplayManager displayManager, OpenVisionWorkbenchViewModel workbench)
        {
            this.displayManager = displayManager ?? throw new ArgumentNullException(nameof(displayManager));
            this.workbench = workbench ?? throw new ArgumentNullException(nameof(workbench));
            overlayAppearances = new WorkbenchOverlayAppearanceStore(Path.Combine(AppPathService.DataRootDirectory, "CONFIG", "WORKBENCH_OVERLAYS"));
            layouts = new Dictionary<int, OpenVisionWorkbenchViewerPane[]>
            {
                [1] = CreatePanes(1, "follow:out"),
                [2] = CreatePanes(2, "follow:in", "follow:out"),
                [4] = CreatePanes(4, "layer:Main", "follow:in", "follow:out", "final")
            };
            ToggleOverlayCommand = new RelayCommand(() => IsOverlayVisible = !IsOverlayVisible, () => !disposed);
            ToggleRoiCommand = new RelayCommand(() => IsRoiVisible = !IsRoiVisible, () => !disposed);
            ToggleSyncCommand = new RelayCommand(() => IsSyncEnabled = !IsSyncEnabled, () => !disposed);
            SingleCommand = new RelayCommand(() => SetLayout(1));
            Split2Command = new RelayCommand(() => SetLayout(2));
            Split4Command = new RelayCommand(() => SetLayout(4));
            ClearSnapshotsCommand = new RelayCommand(ClearSnapshots, () => snapshots.Count > 0);
            workbench.Pipeline.PropertyChanged += OnSourceStateChanged;
            workbench.Tool.PropertyChanged += OnSourceStateChanged;
            workbench.Shell.PropertyChanged += OnSourceStateChanged;
            OpenVisionLanguageService.LanguageChanged += OnLanguageChanged;
        }

        internal event EventHandler LayoutChanged = delegate { };
        internal event EventHandler SourcesChanged = delegate { };
        internal bool IsDisposed => disposed;
        public int Layout => layout;
        public bool IsSyncEnabled
        {
            get => sync;
            set
            {
                if (disposed || !SetProperty(ref sync, value)) { return; }
                OnPropertyChanged(nameof(SyncIcon));
                if (value && Panes.ElementAtOrDefault(activeIndex)?.Viewport is OpenVisionImageViewport viewport) { PublishViewport(Panes[activeIndex], viewport); }
            }
        }
        public PackIconMaterialKind SyncIcon => sync ? PackIconMaterialKind.LinkVariant : PackIconMaterialKind.LinkVariantOff;
        public ICommand ToggleSyncCommand { get; }
        internal void PublishViewport(OpenVisionWorkbenchViewerPane source, OpenVisionImageViewport viewport)
        {
            if (disposed || !source.HasImage || !viewport.IsValid) { return; }
            bool changed = false;
            foreach (OpenVisionWorkbenchViewerPane pane in sync ? layouts.Values.SelectMany(value => value) : new[] { source }) { changed |= pane.SetViewport(viewport); }
            if (changed) { NotifySources(); }
        }
        public bool IsOverlayVisible { get => overlayVisible; set { if (!disposed && SetProperty(ref overlayVisible, value)) { NotifySources(); } } }
        public bool IsRoiVisible { get => roiVisible; set { if (!disposed && SetProperty(ref roiVisible, value)) { NotifySources(); } } }
        public bool PointsVisible { get => pointsVisible; set { if (SetProperty(ref pointsVisible, value)) NotifySources(); } }
        public bool FitsVisible { get => fitsVisible; set { if (SetProperty(ref fitsVisible, value)) NotifySources(); } }
        public bool MeasuresVisible { get => measuresVisible; set { if (SetProperty(ref measuresVisible, value)) NotifySources(); } }
        public bool LabelsVisible { get => labelsVisible; set { if (SetProperty(ref labelsVisible, value)) NotifySources(); } }
        public bool Compare { get => compare; set { if (SetProperty(ref compare, value)) { if (!value) { original = null; originalPreview = null; } NotifySources(); } } }
        public double Divider { get => divider; set { if (SetProperty(ref divider, value)) NotifySources(); } }

        internal bool CleanBackground(OpenVisionWorkbenchViewerPane pane)
        {
            if (disposed || pane.Source == "follow:in" || pane.Source == "final" || pane.Source.StartsWith("snap:", StringComparison.Ordinal)) return false;
            int index = ProducerIndex(pane);
            var result = workbench.Pipeline.GetResult(index);
            if (result?.Success != true || !VisionPipelineStepLinks.Same(result.InputLayer, "Main")
                || workbench.Pipeline.IsResultPrevious(index)) return false;
            // Geometry output has burned-in annotations. Draw the same-run input under the movable vectors.
            if (result.Metrics.ContainsKey(VisionPipelineKnownMetrics.GeometryDistancePx)
                && result.Overlays.Any(o => o.Label == "Geometry construction")) return true;
            return result.Overlays.Count > 0 && (!overlayVisible || !pointsVisible || !fitsVisible || !labelsVisible)
                && VisionPipelineNormalizer.NormalizeToolType(result.ToolType) is "rotatedcaliper" or "caliperedgepair" or "line" or "linegauge";
        }

        internal System.Windows.Media.Imaging.BitmapSource Original(OpenVisionWorkbenchViewerPane pane, Bitmap output, bool clean)
        {
            if ((!compare && !clean) || disposed || output == null || pane.Source.StartsWith("snap:", StringComparison.Ordinal)
                || pane.Source == "follow:in" || (pane.Source != "final" && VisionPipelineStepLinks.Same(ResolveLayer(pane.Source), "Main"))) return null;
            using var lease = displayManager.ImageSpace.AcquireImage("Main");
            var image = lease?.Image;
            if (image == null || image.Size != output.Size) return null;
            if (!ReferenceEquals(original, image))
            {
                originalPreview = OpenVisionBitmapImagePreviewFactory.Create(image);
                original = image;
            }
            return originalPreview;
        }

        internal void ReadOriginal(Action<Bitmap> read)
        {
            using var lease = displayManager.ImageSpace.AcquireImage("Main");
            if (lease?.Image is Bitmap source) { read(source); }
        }

        internal bool Visible(OpenVisionMainPaneOverlay item)
        {
            if (item.IsRoi) return roiVisible;
            if (!overlayVisible) return false;
            if (item.IsDimension || item.IsSpacing || item.IsStation) return measuresVisible;
            if (item.Shape.Kind is VisionToolOverlayKind.Point or VisionToolOverlayKind.Points) return pointsVisible;
            return item.Shape.Kind != VisionToolOverlayKind.Line || fitsVisible;
        }

        public ICommand ToggleOverlayCommand { get; }
        public ICommand ToggleRoiCommand { get; }
        public bool IsSingle => layout == 1;
        public bool IsSplit2 => layout == 2;
        public bool IsSplit4 => layout == 4;
        public IReadOnlyList<OpenVisionWorkbenchViewerPane> Panes => layouts[layout];
        public string ActivePaneId => Panes[Math.Clamp(activeIndex, 0, Panes.Count - 1)].Id;
        public ICommand SingleCommand { get; }
        public ICommand Split2Command { get; }
        public ICommand Split4Command { get; }
        public ICommand ClearSnapshotsCommand { get; }
        public string this[string key] => OpenVisionLanguageService.T(key);
        internal OpenVisionShellHostWorkspaceCommandSurface Workspace => workbench.Workspace;
        internal OpenVisionWorkbenchPipelineViewModel Pipeline => workbench.Pipeline;
        internal bool HasInputImage => workbench.Shell.WorkspaceInputPreview != null;
        internal Func<string, bool> OpenLayerWindow { get; set; }
        internal Action<string, Bitmap, IReadOnlyList<OpenVisionMainPaneOverlay>> OpenSnapshotWindow { get; set; }
        internal Action<string, Bitmap> SaveImage { get; set; }

        internal OpenVisionWorkbenchViewerPane FindPane(string id) => Panes.FirstOrDefault(pane => pane.Id == id);
        internal string[] DocumentIds => Panes.Select(pane => pane.Id).ToArray();

        internal void Activate(string id)
        {
            int index = Array.FindIndex(layouts[layout], pane => pane.Id == id);
            if (index < 0) { return; }
            activeIndex = index;
            foreach (OpenVisionWorkbenchViewerPane pane in Panes) { pane.NotifyActive(); }
        }

        internal string ResolveLayer(string source)
        {
            if (disposed) { return null; }
            if (source.StartsWith("layer:", StringComparison.Ordinal)) { return source[6..]; }
            if (source == "final") { return "Main"; }
            // pane마다, 그리고 이름·이미지·오버레이를 읽을 때마다 호출됩니다. 레이어 이름만 필요하므로 단계를 복사하지 않습니다.
            string input, output;
            bool hasStep = workbench.Tool.IsOpen
                ? workbench.Tool.TryGetCurrentRoute(out input, out output)
                : workbench.Pipeline.TryGetStepRoute(workbench.Pipeline.SelectedStepIndex, out input, out output);
            return source == "follow:in" ? (hasStep ? input : null) ?? "Main" : hasStep ? output : null;
        }

        internal void ReadImage(OpenVisionWorkbenchViewerPane pane, Action<Bitmap> read)
        {
            if (disposed) { read(null); return; }
            if (pane.Source.StartsWith("snap:", StringComparison.Ordinal))
            {
                snapshots.TryGetValue(pane.Source, out Bitmap snapshot);
                read(snapshot);
                return;
            }
            string layerName = ResolveLayer(pane.Source);
            if (workbench.Pipeline.TryAcquireResultSnapshot(layerName, out Bitmap result))
            {
                using (result) { read(result); }
                return;
            }
            using ImageSpaceImageLease lease = string.IsNullOrWhiteSpace(layerName) ? null : displayManager.ImageSpace.AcquireImage(layerName);
            read(lease?.Image);
        }

        internal Bitmap CreateDisplayPreview(OpenVisionWorkbenchViewerPane pane)
        {
            if (disposed || !overlayVisible) { return null; }
            int index = ProducerIndex(pane);
            var pipeline = workbench.Pipeline;
            var result = pipeline.GetResult(index);
            if (result?.EdgeBasedMatchingDiagnostics == null) { return null; }
            using var input = displayManager.ImageSpace.AcquireImage(VisionRecipeRunner.DefaultInputLayer);
            return pipeline.IsCurrentMainInput(index, result, input?.Image)
                ? WorkbenchEdgeMatchFootprint.CreateCleanModelImage(input.Image, result) : null;
        }

        internal IReadOnlyList<KeyValuePair<string, string>> SourceOptions
        {
            get
            {
                if (disposed) { return Array.Empty<KeyValuePair<string, string>>(); }
                List<KeyValuePair<string, string>> choices = new()
                {
                    new("follow:in", this["Workbench.Pane.Input"]),
                    new("follow:out", this["Workbench.Pane.Output"]),
                    new("final", this["Workbench.Pane.Final"]),
                    new("layer:Main", this["Workbench.Pane.Original"])
                };
                foreach (string name in workbench.Pipeline.Rows.Select(row => row.OutputLayer).Concat(workbench.Shell.LayerOptions)
                    .Append(workbench.Tool.OutputLayer).Where(name => !string.IsNullOrWhiteSpace(name)).Distinct(StringComparer.OrdinalIgnoreCase))
                {
                    string key = "layer:" + name;
                    if (choices.All(choice => !string.Equals(choice.Key, key, StringComparison.OrdinalIgnoreCase))) { choices.Add(new(key, name)); }
                }
                choices.AddRange(snapshotNames.Select(item => new KeyValuePair<string, string>(item.Key, item.Value)));
                return choices;
            }
        }

        internal bool RequiresAddBeforeRun => workbench.Tool?.RequiresAddBeforeRun == true;

        internal bool IsTrialOutput(OpenVisionWorkbenchViewerPane pane) => !disposed && workbench.Tool.IsNewTest
            && pane.Source != "final" && !pane.Source.StartsWith("snap:", StringComparison.Ordinal)
            && !string.Equals(ResolveLayer(pane.Source), "Main", StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrWhiteSpace(workbench.Tool.OutputLayer) && string.Equals(ResolveLayer(pane.Source), workbench.Tool.OutputLayer, StringComparison.OrdinalIgnoreCase);

        internal int ProducerIndex(OpenVisionWorkbenchViewerPane pane) => pane.Source == "final" || pane.Source.StartsWith("snap:", StringComparison.Ordinal) || IsTrialOutput(pane) ? -1
            : workbench.Pipeline.Rows.ToList().FindLastIndex(row => string.Equals(row.OutputLayer, ResolveLayer(pane.Source), StringComparison.OrdinalIgnoreCase));

        internal bool IsPrevious(OpenVisionWorkbenchViewerPane pane) => pane.Source.StartsWith("snap:", StringComparison.Ordinal) ? false
            : pane.Source == "final" ? workbench.Pipeline.IsVerdictPrevious : IsTrialOutput(pane) ? workbench.Tool.IsResultPrevious : workbench.Pipeline.IsResultPrevious(ProducerIndex(pane));

        private int OverlayStepIndex(OpenVisionWorkbenchViewerPane pane) => pane.Source == "final" ? workbench.Pipeline.SelectedStepIndex : ProducerIndex(pane);

        private Guid StepKey(int index) => workbench.Pipeline.ViewerStepIdentity(index);

        internal bool CanEditOverlayAppearance(OpenVisionWorkbenchViewerPane pane)
        {
            int index = OverlayStepIndex(pane);
            return !disposed && index >= 0 && (pane.Source != "final" || workbench.Pipeline.IsStepJudged(index))
                && workbench.Pipeline.GetResult(index)?.Overlays.Count > 0;
        }

        internal string OverlayStepName(OpenVisionWorkbenchViewerPane pane) =>
            workbench.Pipeline.Rows.ElementAtOrDefault(OverlayStepIndex(pane))?.Name ?? pane.Title;

        private WorkbenchViewerOverlayAppearance OverlayAppearance(int index) =>
            overlayAppearances.Read(OverlayScope(index));

        private string OverlayScope(int index) => workbench.Pipeline.ViewerStepStorageKey(index) is string step
            && !workbench.Pipeline.ContextKey.StartsWith("\n", StringComparison.Ordinal)
            ? workbench.Pipeline.ContextKey + "\n" + step : null;

        internal WorkbenchViewerOverlayAppearance OverlayAppearance(OpenVisionWorkbenchViewerPane pane) =>
            OverlayAppearance(OverlayStepIndex(pane));

        internal string SetOverlayAppearance(OpenVisionWorkbenchViewerPane pane, WorkbenchViewerOverlayAppearance appearance)
        {
            if (!CanEditOverlayAppearance(pane)
                || !overlayAppearances.TryWrite(OverlayScope(OverlayStepIndex(pane)), appearance))
                return this["Workbench.Pane.Inspect.OverlaySaveFailed"];
            NotifySources();
            return string.Empty;
        }

        private VisionPipelineStepResultSummary ComparableResult(OpenVisionWorkbenchViewerPane pane)
        {
            int index = ProducerIndex(pane);
            var pipeline = workbench.Pipeline;
            if (disposed || !pane.HasImage || index < 0 || pipeline.IsRunning || pipeline.IsResultPrevious(index)) return null;
            var result = pipeline.GetResult(index);
            return result?.Executed == true && !result.Skipped && !result.IsToolError ? result : null;
        }

        internal bool CanCaptureResultComparison(OpenVisionWorkbenchViewerPane pane) => ComparableResult(pane) != null;

        internal bool CanOpenResultComparison(OpenVisionWorkbenchViewerPane pane)
        {
            var current = ComparableResult(pane);
            return current != null && ComparisonBaseline(pane, current) != null;
        }

        private WorkbenchViewerResultSnapshot ComparisonBaseline(OpenVisionWorkbenchViewerPane pane, VisionPipelineStepResultSummary current) =>
            ResultSnapshotsFor(pane).FirstOrDefault(before => before.Input.TryGetTarget(out var input)
                && ReferenceEquals(input, workbench.Shell.WorkspaceInputPreview)
                && (!before.Run.TryGetTarget(out var previous) || !ReferenceEquals(previous, current)));

        internal IReadOnlyList<WorkbenchViewerResultSnapshot> ResultSnapshotsFor(OpenVisionWorkbenchViewerPane pane)
        {
            int index = ProducerIndex(pane);
            return index < 0 ? Array.Empty<WorkbenchViewerResultSnapshot>() : resultSnapshots.Where(saved =>
                saved.Step == StepKey(index) && saved.Context == workbench.Pipeline.ContextKey).ToArray();
        }

        internal bool CaptureBeforeResult(OpenVisionWorkbenchViewerPane pane)
        {
            var current = ComparableResult(pane);
            var input = workbench.Shell.WorkspaceInputPreview;
            if (current == null || input == null) return false;
            if (ResultSnapshotsFor(pane).Any(saved => saved.Run.TryGetTarget(out var prior) && ReferenceEquals(prior, current))) return true;
            var evidence = CaptureComparisonEvidence(pane, current, out var parameters);
            resultSnapshots.Insert(0, new WorkbenchViewerResultSnapshot(StepKey(ProducerIndex(pane)),
                workbench.Pipeline.ContextKey, new(current), new(input), evidence, parameters,
                workbench.Images.CurrentName, DateTime.Now));
            // Bounded because the evidence owns an image. The newest snapshots remain available.
            if (resultSnapshots.Count > WorkbenchViewerResultSnapshot.Limit) resultSnapshots.RemoveAt(resultSnapshots.Count - 1);
            NotifySources();
            return true;
        }

        internal (WorkbenchViewerResultEvidence Before, WorkbenchViewerResultEvidence After)? ReadComparison(OpenVisionWorkbenchViewerPane pane)
        {
            var current = ComparableResult(pane);
            var baseline = current == null ? null : ComparisonBaseline(pane, current);
            return baseline == null ? null : (baseline.Evidence, CaptureComparisonEvidence(pane, current, out _));
        }

        internal (WorkbenchViewerResultEvidence Before, WorkbenchViewerResultEvidence After)? ReadComparison(
            OpenVisionWorkbenchViewerPane pane, WorkbenchViewerResultSnapshot before)
        {
            var current = ComparableResult(pane);
            return current == null || !ResultSnapshotsFor(pane).Contains(before)
                || (before.Run.TryGetTarget(out var run) && ReferenceEquals(run, current))
                ? null : (before.Evidence, CaptureComparisonEvidence(pane, current, out _));
        }

        internal string ApplyResultSnapshot(OpenVisionWorkbenchViewerPane pane, WorkbenchViewerResultSnapshot snapshot)
        {
            if (!ResultSnapshotsFor(pane).Contains(snapshot)) return this["Workbench.Command.ContextUnavailable"];
            return workbench.Pipeline.ApplyViewerSnapshot(snapshot.Settings);
        }

        private WorkbenchViewerResultEvidence CaptureComparisonEvidence(OpenVisionWorkbenchViewerPane pane, VisionPipelineStepResultSummary result,
            out IReadOnlyDictionary<Guid, WorkbenchViewerStepSettings> capturedParameters)
        {
            System.Windows.Media.Imaging.BitmapSource preview = null;
            ReadImage(pane, image => { if (image != null) preview = OpenVisionBitmapImagePreviewFactory.Create(image); });
            var pipeline = workbench.Pipeline;
            var definitions = pipeline.CopyWorkingPipeline().Steps;
            var sources = VisionPipelineStepLinks.Resolve(definitions);
            var parameters = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var settings = new Dictionary<Guid, WorkbenchViewerStepSettings>();
            var visited = new HashSet<int>();
            AddParameters(ProducerIndex(pane));
            capturedParameters = settings;
            return WorkbenchViewerResultEvidence.Capture(result, preview, parameters);

            void AddParameters(int index)
            {
                if (index < 0 || !visited.Add(index) || pipeline.IsResultPrevious(index)) return;
                var execution = pipeline.GetResult(index);
                if (execution?.Executed == true && !execution.Skipped)
                {
                    var step = definitions[index];
                    settings.Add(StepKey(index), new(VisionPipelineNormalizer.NormalizeToolType(step.ToolType),
                        step.Parameters.ToDictionary(item => item.Key, item => item.Value, StringComparer.OrdinalIgnoreCase)));
                    foreach (var parameter in execution.Parameters)
                        parameters[(index + 1).ToString(CultureInfo.InvariantCulture) + " · " + execution.Name + " · " + parameter.Key] = parameter.Value;
                }
                foreach (int source in sources[index]) { AddParameters(source); }
            }
        }

        internal bool CanRunToSource(OpenVisionWorkbenchViewerPane pane) => !disposed && workbench.Pipeline.RunToRowCommand.CanExecute(ProducerIndex(pane));
        internal void RunToSource(OpenVisionWorkbenchViewerPane pane) { if (CanRunToSource(pane)) { workbench.Pipeline.RunToRowCommand.Execute(ProducerIndex(pane)); } }

        private string SnapshotParameterHint(OpenVisionWorkbenchViewerPane pane)
        {
            VisionPipelineStepResultSummary result = IsTrialOutput(pane) ? workbench.Tool.CurrentResult : workbench.Pipeline.GetResult(ProducerIndex(pane));
            if (result?.Executed != true || result.Skipped) { return string.Empty; }
            if (result.ToolType == "Threshold") { return OpenVisionPipelineReviewResultPresenter.FormatWorkbenchSummary(result); }
            if (result.ToolType == "Filter" && result.Parameters.TryGetValue("FilterType", out string type))
            {
                result.Parameters.TryGetValue(type == "MedianBlur" ? "MedianKernelSize" : "KernelWidth", out string kernel);
                return type + " " + kernel;
            }
            return string.Empty;
        }

        internal string DisplayName(OpenVisionWorkbenchViewerPane pane)
        {
            if (snapshotNames.TryGetValue(pane.Source, out string snapshotName)) { return snapshotName; }
            if (pane.Source == "final") { return this["Workbench.Pane.FinalName"]; }
            string name = ResolveLayer(pane.Source);
            if (string.IsNullOrWhiteSpace(name)) { return this["Workbench.Pane.NoSelection"]; }
            if (string.Equals(name, "Main", StringComparison.OrdinalIgnoreCase)) { return this["Workbench.Pane.Original"]; }
            int index = workbench.Pipeline.Rows.ToList().FindIndex(row => string.Equals(row.OutputLayer, name, StringComparison.OrdinalIgnoreCase));
            return (index >= 0 ? (index + 1).ToString("00", CultureInfo.InvariantCulture) + " · " : string.Empty) + name;
        }

        internal IReadOnlyList<OpenVisionMainPaneOverlay> ReadOverlays(OpenVisionWorkbenchViewerPane pane)
        {
            if (disposed) { return Array.Empty<OpenVisionMainPaneOverlay>(); }
            if (pane.Source.StartsWith("snap:", StringComparison.Ordinal)) { return snapshotOverlays.TryGetValue(pane.Source, out var frozen) ? frozen : Array.Empty<OpenVisionMainPaneOverlay>(); }
            List<OpenVisionMainPaneOverlay> overlays = new();
            // pane이 보는 레이어는 이 메서드 안에서 바뀌지 않으므로 한 번만 구합니다. 판정 여부는 단계를 복사하지 않고 읽습니다.
            bool isFinal = pane.Source == "final";
            string paneLayer = isFinal ? null : ResolveLayer(pane.Source);
            var trialResult = IsTrialOutput(pane) ? workbench.Tool.CurrentResult : null;
            bool isEdgeTrial = trialResult?.EdgeBasedMatchingDiagnostics != null;
            foreach (OpenVisionWorkbenchStepViewModel row in isEdgeTrial ? Enumerable.Empty<OpenVisionWorkbenchStepViewModel>() : workbench.Pipeline.Rows)
            {
                VisionPipelineStepResultSummary result = workbench.Pipeline.GetResult(row.Index);
                if (result == null || !result.Executed || result.Skipped || (isFinal ? !workbench.Pipeline.IsStepJudged(row.Index) : !string.Equals(row.OutputLayer, paneLayer, StringComparison.OrdinalIgnoreCase))) { continue; }
                bool spacing = VisionPipelineNormalizer.NormalizeToolType(result.ToolType) is "pinarraygap" or "adjacentpingap";
                bool station = result.MeasurementItems?.FirstOrDefault()?.Metric is "SignedDeviation" or "RadialThickness"
                    || result.Metrics?.ContainsKey(VisionPipelineMatchRepeat.ValidCountMetric) == true;
                var settings = result.Metrics.ContainsKey(VisionPipelineKnownMetrics.GeometryDistancePx) ? workbench.Pipeline.GetStep(row.Index) : null;
                var appearance = OverlayAppearance(row.Index);
                double Shift(int i) => VisionPipelineFeatureRoi.Value(settings, VisionPipelineFeatureRoi.Display[i]);
                foreach (VisionToolOverlay overlay in result.Overlays)
                {
                    bool acceptedObject = overlay.Kind == VisionToolOverlayKind.Rectangle
                        && string.Equals(overlay.Label, "Accepted object", StringComparison.Ordinal)
                        && result.ObjectResults.Any(item => item.Accepted && overlay.Bounds == new RectangleF(
                            (float)item.BoundsX, (float)item.BoundsY, (float)item.BoundsWidth, (float)item.BoundsHeight));
                    var shape = VisionPipelineOverlayMergeService.CloneOverlay(overlay);
                    bool dimension = false;
                    if (shape.Kind == VisionToolOverlayKind.Line && shape.Label == "Measured section / input px"
                        && result.Metrics.TryGetValue(VisionPipelineKnownMetrics.CaliperEdgePairWidthPx, out double width))
                    {
                        shape.Label = width.ToString("0.###", CultureInfo.CurrentCulture) + " px";
                        dimension = true;
                    }
                    else if (result.Metrics.TryGetValue(VisionPipelineKnownMetrics.GeometryDistancePx, out double distance))
                    {
                        if (shape.Kind == VisionToolOverlayKind.Line && shape.Label == "Geometry construction")
                        {
                            shape.Label = distance.ToString("0.###", CultureInfo.CurrentCulture) + " px";
                            dimension = true;
                        }
                        else if (shape.Label is "Source A" or "Source B")
                        {
                            string side = shape.Label == "Source A" ? "A" : "B";
                            shape.Label = result.Parameters.TryGetValue("SourceFeature" + side, out string feature)
                                && feature.StartsWith("Site", StringComparison.Ordinal) ? feature : side;
                        }
                    }
                    overlays.Add(new OpenVisionMainPaneOverlay(shape, false, !result.Success, IsAcceptedObject: acceptedObject,
                        IsSpacing: spacing, IsStation: station, IsDimension: dimension,
                        ArrowX: dimension ? Shift(0) : 0, ArrowY: dimension ? Shift(1) : 0,
                        LabelX: dimension ? Shift(2) : 0, LabelY: dimension ? Shift(3) : 0, Appearance: appearance,
                        Footprint: isFinal ? null : WorkbenchEdgeMatchFootprint.Corners(result, overlay)));
                }
            }
            if (isEdgeTrial && !workbench.Tool.IsResultPrevious)
            {
                overlays.AddRange(WorkbenchEdgeMatchFootprint.Overlays(trialResult));
            }
            VisionPipelineStep holder = workbench.Tool.IsOpen ? workbench.Tool.CurrentStep : workbench.Pipeline.GetStep(workbench.Pipeline.SelectedStepIndex);
            if (!isFinal && holder != null)
            {
                var pipeline = workbench.Pipeline;
                int index = workbench.Tool.IsOpen ? workbench.Tool.TeachingStepIndex : pipeline.SelectedStepIndex;
                bool current = !pipeline.IsRunning && (workbench.Tool.IsOpen ? !workbench.Tool.IsResultPrevious : !pipeline.IsResultPrevious(index));
                var result = current ? (workbench.Tool.IsOpen ? workbench.Tool.CurrentResult : pipeline.GetResult(index)) : null;
                if (VisionPipelineStepLinks.Same(holder.InputLayer, paneLayer))
                {
                    WorkbenchTeachingPresenter.AddOverlays(overlays, holder, result);
                    if (workbench.Tool.IsStepEditing && !pipeline.IsRunning && VisionPipelineFeatureRoi.Configured(holder))
                        workbench.Tool.Detail.Preview(overlays, holder);
                }
                else if (index > 0 && !pipeline.IsRunning && !string.IsNullOrEmpty(paneLayer))
                {
                    // Only the actual normalized input writer maps this ROI back to the original image.
                    int writer = pipeline.Rows.Take(index).LastOrDefault(row => row.IsEnabled && VisionPipelineStepLinks.Same(row.OutputLayer, holder.InputLayer))?.Index ?? -1;
                    var source = pipeline.GetStep(writer);
                    if (source?.Enabled == true && VisionPipelineFixtureFrameService.IsNormalizeImageConsumer(source)
                        && VisionPipelineStepLinks.Same(source.InputLayer, paneLayer) && !pipeline.IsResultPrevious(writer))
                    {
                        WorkbenchTeachingPresenter.AddOverlays(overlays, holder, pipeline.GetResult(writer), normalized: true);
                    }
                }
            }
            if (!string.IsNullOrWhiteSpace(resultObjectLayer) && (pane.Source == "final" ? resultObjectsInFinal : string.Equals(resultObjectLayer, ResolveLayer(pane.Source), StringComparison.OrdinalIgnoreCase)))
            {
                overlays.AddRange(rejectedResultObjects.Select(shape => new OpenVisionMainPaneOverlay(VisionPipelineOverlayMergeService.CloneOverlay(shape), false, false, IsRejected: true)));
                if (selectedResultObject != null) { overlays.Add(new(VisionPipelineOverlayMergeService.CloneOverlay(selectedResultObject), false, false, IsSelected: true)); }
            }
            return overlays.OrderBy(item => item.IsRoi || item.IsRejected || item.IsSelected ? int.MaxValue : item.Appearance?.Order ?? 0).ToArray();
        }

        internal bool SelectGeometry(VisionToolOverlay shape, string source) =>
            !disposed && !source.StartsWith("snap:", StringComparison.Ordinal) && source != "final"
            && workbench.Results?.SelectGeometry(shape, ResolveLayer(source)) == true;

        internal void SetResultObjects(string layer, IReadOnlyList<VisionToolOverlay> rejected, VisionToolOverlay selected, bool includeInFinal)
        {
            if (disposed) { return; }
            resultObjectLayer = layer;
            resultObjectsInFinal = includeInFinal;
            rejectedResultObjects = rejected.Select(VisionPipelineOverlayMergeService.CloneOverlay).ToArray();
            selectedResultObject = selected == null ? null : VisionPipelineOverlayMergeService.CloneOverlay(selected);
            NotifySources();
        }

        internal void Pin(OpenVisionWorkbenchViewerPane pane)
        {
            if (pane.Source.StartsWith("follow:", StringComparison.Ordinal))
            {
                string name = ResolveLayer(pane.Source);
                if (!string.IsNullOrWhiteSpace(name)) { pane.Source = "layer:" + name; }
            }
            else { pane.Source = pane.DefaultSource; }
        }

        internal void Snapshot(OpenVisionWorkbenchViewerPane pane)
        {
            ReadImage(pane, image =>
            {
                if (image == null) { return; }
                string key = "snap:" + Guid.NewGuid().ToString("N");
                snapshots.Add(key, new Bitmap(image));
                snapshotOverlays.Add(key, ReadOverlays(pane).Select(overlay => overlay with { Shape = VisionPipelineOverlayMergeService.CloneOverlay(overlay.Shape) }).ToArray());
                string hint = SnapshotParameterHint(pane);
                snapshotNames.Add(key, DisplayName(pane) + (string.IsNullOrEmpty(hint) ? string.Empty : " (" + hint + ")") + " · " + DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture));
                pane.Source = key;
            });
            NotifySources();
        }

        internal void Save(OpenVisionWorkbenchViewerPane pane)
        {
            Bitmap copy = null;
            ReadImage(pane, image => copy = OpenVisionPreviewImageFileService.CloneBitmapPreservingPixelFormat(image));
            using (copy) { if (copy != null) { SaveImage?.Invoke(DisplayName(pane), copy); } }
        }
        internal bool CanSaveDetection(OpenVisionWorkbenchViewerPane pane)
        {
            if (disposed || !pane.HasImage) return false;
            if (pane.IsSnapshot) return snapshotOverlays.TryGetValue(pane.Source, out var frozen) && frozen.Any(IsDetectionOverlay);
            if (workbench.Pipeline.IsRunning || IsPrevious(pane)) return false;
            if (pane.Source == "final") return workbench.Pipeline.Rows.Any(row =>
                workbench.Pipeline.IsStepJudged(row.Index) && workbench.Pipeline.GetResult(row.Index)?.Overlays.Count > 0);
            return workbench.Pipeline.GetResult(ProducerIndex(pane))?.Overlays.Count > 0;
        }

        internal Bitmap CreateDetectionImage(OpenVisionWorkbenchViewerPane pane)
        {
            if (disposed || !pane.HasImage || (!pane.IsSnapshot && (workbench.Pipeline.IsRunning || IsPrevious(pane)))) return null;
            var overlays = DetectionOverlays(pane);
            if (overlays.Length == 0) return null;
            Bitmap captured = null;
            ReadImage(pane, layer =>
            {
                if (layer == null) return;
                if (CleanBackground(pane))
                {
                    ReadOriginal(source =>
                    {
                        if (source?.Size == layer.Size) captured = WorkbenchDetectionImage.Render(source, overlays);
                    });
                }
                captured ??= WorkbenchDetectionImage.Render(layer, overlays);
            });
            return captured;
        }

        private OpenVisionMainPaneOverlay[] DetectionOverlays(OpenVisionWorkbenchViewerPane pane) =>
            ReadOverlays(pane).Where(IsDetectionOverlay).ToArray();

        private static bool IsDetectionOverlay(OpenVisionMainPaneOverlay mark) => !mark.IsRoi && !mark.IsProjection && !mark.IsSelected;

        internal void SaveDetection(OpenVisionWorkbenchViewerPane pane)
        {
            using Bitmap image = CreateDetectionImage(pane);
            if (image != null) SaveImage?.Invoke(DisplayName(pane) + " - " + this["Workbench.Pane.Inspect.DetectionImage"], image);
        }
        internal void Open(OpenVisionWorkbenchViewerPane pane)
        {
            if (!pane.Source.StartsWith("snap:", StringComparison.Ordinal) && OpenLayerWindow?.Invoke(ResolveLayer(pane.Source)) == true) { return; }
            ReadImage(pane, image => { if (image != null) { OpenSnapshotWindow?.Invoke(DisplayName(pane), image, ReadOverlays(pane)); } });
        }

        internal void NotifySources()
        {
            if (disposed) { return; }
            foreach (OpenVisionWorkbenchViewerPane pane in layouts.Values.SelectMany(value => value)) { pane.NotifySource(); }
            SourcesChanged(this, EventArgs.Empty);
            CommandManager.InvalidateRequerySuggested();
        }

        private OpenVisionWorkbenchViewerPane[] CreatePanes(int count, params string[] sources) => sources.Select((source, index) => new OpenVisionWorkbenchViewerPane(this, $"MainViewer:{count}:{index}", source)).ToArray();
        private void SetLayout(int count)
        {
            if (disposed) { return; }
            if (layout == count) { OnPropertyChanged(nameof(IsSingle)); OnPropertyChanged(nameof(IsSplit2)); OnPropertyChanged(nameof(IsSplit4)); return; }
            layout = count;
            activeIndex = Math.Min(activeIndex, count - 1);
            OnPropertyChanged(nameof(Layout)); OnPropertyChanged(nameof(IsSingle)); OnPropertyChanged(nameof(IsSplit2)); OnPropertyChanged(nameof(IsSplit4)); OnPropertyChanged(nameof(Panes));
            foreach (OpenVisionWorkbenchViewerPane pane in Panes) { pane.NotifyActive(); }
            LayoutChanged(this, EventArgs.Empty);
        }

        private void ClearSnapshots()
        {
            foreach (OpenVisionWorkbenchViewerPane pane in layouts.Values.SelectMany(value => value))
            {
                if (pane.Source.StartsWith("snap:", StringComparison.Ordinal)) { pane.RestoreDefault(); }
            }
            foreach (Bitmap image in snapshots.Values) { image.Dispose(); }
            snapshots.Clear(); snapshotNames.Clear(); snapshotOverlays.Clear();
            NotifySources();
        }
        private void OnSourceStateChanged(object sender, PropertyChangedEventArgs e)
        {
            // Pipeline publishes a full snapshot after Rows has synchronously refreshed the active Tool.
            if (ReferenceEquals(sender, workbench.Pipeline))
            {
                if (string.IsNullOrEmpty(e.PropertyName)) { NotifySources(); }
                return;
            }
            if (ReferenceEquals(sender, workbench.Tool) && workbench.Pipeline.IsPublishingState) { return; }
            if (string.IsNullOrEmpty(e.PropertyName) || e.PropertyName is "InputLayer" or "OutputLayer" or "IsOpen" or "CurrentStep" or "LayerOptions") { NotifySources(); }
        }
        private void OnLanguageChanged(object sender, EventArgs e) { OnPropertyChanged(string.Empty); NotifySources(); }
        public void Dispose()
        {
            if (disposed) { return; }
            disposed = true;
            original = null;
            originalPreview = null;
            workbench.Pipeline.PropertyChanged -= OnSourceStateChanged;
            workbench.Tool.PropertyChanged -= OnSourceStateChanged;
            workbench.Shell.PropertyChanged -= OnSourceStateChanged;
            OpenVisionLanguageService.LanguageChanged -= OnLanguageChanged;
            foreach (Bitmap image in snapshots.Values) { image.Dispose(); }
            snapshots.Clear(); snapshotNames.Clear(); snapshotOverlays.Clear();
            rejectedResultObjects = Array.Empty<VisionToolOverlay>(); selectedResultObject = null; resultObjectLayer = null;
            resultSnapshots.Clear();
            foreach (OpenVisionWorkbenchViewerPane pane in layouts.Values.SelectMany(value => value)) { pane.FitAction = null; pane.UpdateImage(null); }
            CommandManager.InvalidateRequerySuggested();
            LayoutChanged = delegate { }; SourcesChanged = delegate { };
            OpenLayerWindow = null; OpenSnapshotWindow = null; SaveImage = null;
        }
    }

    internal sealed record OpenVisionMainPaneOverlay(OpenVisionLab.Vision2D.Tool.VisionToolOverlay Shape, bool IsRoi, bool Failed,
        bool IsSelected = false, bool IsRejected = false, bool IsAcceptedObject = false, bool IsSpacing = false, bool IsStation = false, bool IsDimension = false,
        bool IsProjection = false, double ArrowX = 0, double ArrowY = 0, double LabelX = 0, double LabelY = 0,
        WorkbenchViewerOverlayAppearance Appearance = null, PointF[] Footprint = null);

    public sealed class OpenVisionWorkbenchViewerPane : ObservableObject
    {
        internal bool SelectGeometry(VisionToolOverlay shape) => owner.SelectGeometry(shape, source);
        private readonly OpenVisionWorkbenchViewerViewModel owner;
        private string source;
        private bool hasImage;
        private bool isNarrow;
        private bool isShort;
        private bool isMediumHeight;
        private bool isEmptyActionsStacked;
        private string sizeText = string.Empty;
        private OpenVisionImageViewport? viewport;
        internal OpenVisionWorkbenchViewerPane(OpenVisionWorkbenchViewerViewModel owner, string id, string source)
        {
            this.owner = owner; Id = id; this.source = DefaultSource = source;
            NavigationChangedCommand = new RelayCommand<OpenVisionImageViewport>(value => owner.PublishViewport(this, value), _ => !owner.IsDisposed);
            PinCommand = new RelayCommand(() => owner.Pin(this), () => !owner.IsDisposed && (IsPinned || !string.IsNullOrWhiteSpace(owner.ResolveLayer(Source))));
            FitCommand = new RelayCommand(() => FitAction?.Invoke(), () => HasImage);
            UpdateSizeCommand = new RelayCommand<Size>(size =>
            {
                SetProperty(ref isNarrow, size.Width <= 440D, nameof(IsNarrow));
                SetProperty(ref isShort, size.Height <= 220D, nameof(IsShort));
                SetProperty(ref isMediumHeight, size.Height <= 300D, nameof(IsMediumHeight));
                SetProperty(ref isEmptyActionsStacked, size.Height <= 220D && size.Width <= 260D, nameof(IsEmptyActionsStacked));
            });
            SnapshotCommand = new RelayCommand(() => owner.Snapshot(this), () => HasImage);
            SaveDetectionCommand = new RelayCommand(() => owner.SaveDetection(this), () => owner.CanSaveDetection(this));
            SaveCommand = new RelayCommand(() => owner.Save(this), () => HasImage);
            OpenCommand = new RelayCommand(() => owner.Open(this), () => HasImage);
            RunToSourceCommand = new RelayCommand(() => owner.RunToSource(this), () => owner.CanRunToSource(this));
        }
        internal IReadOnlyList<OpenVisionMainPaneOverlay> Overlays => owner.ReadOverlays(this).Where(owner.Visible).ToArray();
        internal bool ShowLabels => owner.LabelsVisible;
        internal double Divider => owner.Compare ? owner.Divider : -1;
        internal bool CleanBackground => owner.CleanBackground(this);
        internal System.Windows.Media.Imaging.BitmapSource Original(Bitmap image, bool clean) => owner.Original(this, image, clean);
        internal void ReadOriginal(Action<Bitmap> read) => owner.ReadOriginal(read);
        public bool CanEditOverlayAppearance => owner.CanEditOverlayAppearance(this);
        public bool CanCaptureResultComparison => owner.CanCaptureResultComparison(this);
        public bool CanOpenResultComparison => owner.CanOpenResultComparison(this);
        internal string OverlayStepName => owner.OverlayStepName(this);
        internal WorkbenchViewerOverlayAppearance OverlayAppearance => owner.OverlayAppearance(this);
        internal void SetOverlayAppearance(WorkbenchViewerOverlayAppearance appearance) => owner.SetOverlayAppearance(this, appearance);
        internal string PersistOverlayAppearance(WorkbenchViewerOverlayAppearance appearance) => owner.SetOverlayAppearance(this, appearance);
        internal bool CaptureBeforeResult() => owner.CaptureBeforeResult(this);
        internal (WorkbenchViewerResultEvidence Before, WorkbenchViewerResultEvidence After)? ReadComparison() => owner.ReadComparison(this);
        internal (WorkbenchViewerResultEvidence Before, WorkbenchViewerResultEvidence After)? ReadComparison(WorkbenchViewerResultSnapshot before) =>
            owner.ReadComparison(this, before);
        public bool HasResultSnapshots => ResultSnapshots.Count > 0;
        internal IReadOnlyList<WorkbenchViewerResultSnapshot> ResultSnapshots => owner.ResultSnapshotsFor(this);
        internal string ApplyResultSnapshot(WorkbenchViewerResultSnapshot snapshot) => owner.ApplyResultSnapshot(this, snapshot);
        internal Bitmap CreateDetectionImage() => owner.CreateDetectionImage(this);
        public OpenVisionImageViewport? Viewport => viewport;
        public ICommand NavigationChangedCommand { get; }
        internal bool SetViewport(OpenVisionImageViewport value) => SetProperty(ref viewport, value, nameof(Viewport));
        public string Id { get; }
        internal string DefaultSource { get; }
        public string Source
        {
            get => source;
            set { if (!string.IsNullOrWhiteSpace(value) && owner.SourceOptions.Any(choice => choice.Key == value) && SetProperty(ref source, value)) { owner.NotifySources(); } }
        }
        public string this[string key] => owner[key];
        public bool IsNarrow => isNarrow;
        public bool IsShort => isShort;
        public bool IsMediumHeight => isMediumHeight;
        public bool IsEmptyActionsStacked => isEmptyActionsStacked;
        public ICommand UpdateSizeCommand { get; }
        public bool HasImage => hasImage;
        public bool IsEmpty => !hasImage;
        public bool IsSnapshot => HasImage && source.StartsWith("snap:", StringComparison.Ordinal);
        public bool IsPrevious => HasImage && owner.IsPrevious(this);
        public bool ShowFinalVerdict => source == "final" && HasImage && owner.Pipeline.HasVerdict && !owner.Pipeline.IsVerdictPrevious && owner.Pipeline.VerdictKind is "Ok" or "Ng" or "Error";
        public string FinalVerdictValue => owner.Pipeline.VerdictValue;
        public string FinalVerdictKind => owner.Pipeline.VerdictKind;
        public IReadOnlyList<OpenVisionWorkbenchStepViewModel> FinalFailureRows => ShowFinalVerdict ? owner.Pipeline.Rows.Where(row =>
        {
            VisionPipelineStepResultSummary result = owner.Pipeline.GetResult(row.Index);
            return row.HasError && result?.Executed == true && !result.Skipped && (!result.Success || result.IsAcceptanceNg);
        }).ToArray() : Array.Empty<OpenVisionWorkbenchStepViewModel>();
        public bool HasFinalReasons => FinalFailureRows.Count > 0;
        public bool ShowRunToAction => IsEmpty && owner.HasInputImage && owner.ProducerIndex(this) >= 0;
        public bool IsActive => owner.ActivePaneId == Id;
        public bool IsPinned => !source.StartsWith("follow:", StringComparison.Ordinal);
        public string Title => owner.DisplayName(this) + (owner.IsTrialOutput(this) ? " · " + owner["Workbench.Results.Test"] : string.Empty);
        public string Kind => owner[source == "final" ? "Workbench.Pane.Judgement" : source.StartsWith("snap:", StringComparison.Ordinal) ? "Workbench.Pane.Snapshot"
            : source == "follow:in" ? "Workbench.Pane.InputKind" : source == "follow:out" ? "Workbench.Pane.OutputKind" : "Workbench.Pane.Layer"];
        public PackIconMaterialKind Icon => source == "final" ? PackIconMaterialKind.Layers : source.StartsWith("snap:", StringComparison.Ordinal) ? PackIconMaterialKind.Pin
            : source.StartsWith("follow:", StringComparison.Ordinal) ? PackIconMaterialKind.ArrowRightThin : PackIconMaterialKind.ImageOutline;
        public PackIconMaterialKind PinIcon => IsPinned ? PackIconMaterialKind.Pin : PackIconMaterialKind.PinOff;
        public string SizeText => sizeText;
        public bool IsTrialEmpty => IsEmpty && owner.HasInputImage && owner.IsTrialOutput(this);
        public string EmptyTitle => owner[source == "follow:out" && string.IsNullOrWhiteSpace(owner.ResolveLayer(source)) ? "Workbench.Pane.NoStep" : IsTrialEmpty ? "Shell.DirectStatusReady" : "Workbench.Viewer.NoImage"];
        public PackIconMaterialKind EmptyIcon => source == "follow:out" && string.IsNullOrWhiteSpace(owner.ResolveLayer(source)) ? PackIconMaterialKind.CursorDefaultOutline
            : !owner.HasInputImage && !source.StartsWith("snap:", StringComparison.Ordinal) && !string.IsNullOrWhiteSpace(owner.ResolveLayer(source)) ? PackIconMaterialKind.ImagePlusOutline : PackIconMaterialKind.ImageOffOutline;
        public string EmptyDetail => source == "follow:out" && string.IsNullOrWhiteSpace(owner.ResolveLayer(source)) ? owner["Workbench.Pane.SelectStep"]
            : source.StartsWith("snap:", StringComparison.Ordinal) ? owner["Workbench.Pane.SelectImage"] : string.IsNullOrWhiteSpace(owner.ResolveLayer(source)) ? string.Empty
            : !owner.HasInputImage || owner.ResolveLayer(source) == "Main" ? owner["Workbench.Pane.EmptyImageDetail"] : IsTrialEmpty ? owner["ToolView.NoOutputImageDetail"] : string.Format(CultureInfo.CurrentCulture, owner["Workbench.Pane.NotMade"], Title);
        private bool CanPromptRun => IsTrialEmpty && !owner.RequiresAddBeforeRun;
        public string EmptyDetailPrefix => IsTrialEmpty && owner.RequiresAddBeforeRun ? owner["Workbench.Pane.AddBeforeRun"]
            : IsTrialEmpty ? OpenVisionLanguageService.CurrentLanguage == OpenVisionLanguage.English ? owner["Workbench.Pane.RunPrompt"] + " " : string.Empty : EmptyDetail;
        public string EmptyDetailAction => CanPromptRun ? owner["Workbench.Tool.RunTool"] + (OpenVisionLanguageService.CurrentLanguage == OpenVisionLanguage.Korean ? "(F8)" : " (F8)") : string.Empty;
        public string EmptyDetailSuffix => CanPromptRun ? (OpenVisionLanguageService.CurrentLanguage == OpenVisionLanguage.Korean ? owner["Workbench.Pane.RunPrompt"] : string.Empty) + "." : string.Empty;
        public bool ShowOpenActions => IsEmpty && !owner.HasInputImage && !source.StartsWith("snap:", StringComparison.Ordinal) && !string.IsNullOrWhiteSpace(owner.ResolveLayer(source));
        public IReadOnlyList<KeyValuePair<string, string>> Sources => owner.SourceOptions;
        internal Action FitAction { get; set; }
        public ICommand FitCommand { get; }
        public ICommand PinCommand { get; }
        public ICommand SnapshotCommand { get; }
        public ICommand SaveDetectionCommand { get; }
        public ICommand SaveCommand { get; }
        public ICommand OpenCommand { get; }
        public ICommand RunToSourceCommand { get; }
        public ICommand ClearSnapshotsCommand => owner.ClearSnapshotsCommand;
        public ICommand LoadImageCommand => owner.Workspace.LoadImageCommand;
        public ICommand OpenFolderCommand => owner.Workspace.OpenFolderCommand;
        public ICommand OpenSampleCommand => owner.Workspace.OpenSampleCommand;
        internal void UpdateImage(Bitmap image)
        {
            hasImage = image != null;
            sizeText = image == null ? string.Empty : image.Width.ToString(CultureInfo.InvariantCulture) + "×" + image.Height.ToString(CultureInfo.InvariantCulture);
            OnPropertyChanged(nameof(HasImage)); OnPropertyChanged(nameof(IsEmpty)); OnPropertyChanged(nameof(SizeText)); OnPropertyChanged(nameof(ShowOpenActions));
            OnPropertyChanged(nameof(IsSnapshot)); OnPropertyChanged(nameof(IsPrevious)); OnPropertyChanged(nameof(ShowRunToAction));
            OnPropertyChanged(nameof(ShowFinalVerdict)); OnPropertyChanged(nameof(FinalFailureRows)); OnPropertyChanged(nameof(HasFinalReasons));
            OnPropertyChanged(nameof(IsTrialEmpty)); OnPropertyChanged(nameof(EmptyTitle)); OnPropertyChanged(nameof(EmptyDetail));
            OnPropertyChanged(nameof(EmptyDetailPrefix)); OnPropertyChanged(nameof(EmptyDetailAction)); OnPropertyChanged(nameof(EmptyDetailSuffix));
            OnPropertyChanged(nameof(CanCaptureResultComparison)); OnPropertyChanged(nameof(CanOpenResultComparison));
            OnPropertyChanged(nameof(HasResultSnapshots));
        }
        internal void RestoreDefault() { source = DefaultSource; NotifySource(); }
        internal void NotifyActive() => OnPropertyChanged(nameof(IsActive));
        internal void NotifySource()
        {
            OnPropertyChanged(string.Empty);
        }
    }
}
