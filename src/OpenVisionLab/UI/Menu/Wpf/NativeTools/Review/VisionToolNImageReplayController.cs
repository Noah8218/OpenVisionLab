using Microsoft.Win32;
using OpenVisionLab.Common;
using OpenVisionLab.Mvvm;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Globalization;
using OpenVisionLab.Core.Integration;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media.Imaging;

namespace OpenVisionLab
{
    internal sealed record VisionReplayRow(VisionReplayFile Source, VisionReplayResult A, VisionReplayResult B)
    {
        public BitmapSource OutputA { get; init; }
        public BitmapSource OutputB { get; init; }
        public string LabelA { get; init; }
        public string LabelB { get; init; }
        public string Image => Path.GetFileName(Source.Path);
        public string Status => Join(StatusText, " → ");
        public string Time => Join(r => r.Milliseconds > 0 ? r.Milliseconds.ToString("0.###") : "—");
        public string Count => Join(r => Values(r, key => key == VisionPipelineKnownMetrics.ResultCount));
        public string Missing => Join(r => Values(r, key => key.EndsWith(".MissingCount", StringComparison.Ordinal)
            || key == VisionPipelineMatchRepeat.ExcludedCountMetric));

        internal static string StatusText(VisionReplayResult result) => result.Status switch
        {
            "RUN OK" => OpenVisionLanguageService.T("VisionTool.Replay.NA"),
            "ERROR" => OpenVisionLanguageService.T("VisionTool.Replay.Error"),
            _ => result.Status
        };

        private string Join(Func<VisionReplayResult, string> text, string separator = " / ") =>
            B == null ? text(A) : text(A) + separator + text(B);

        private static string Values(VisionReplayResult result, Func<string, bool> match)
        {
            var values = result.Steps.SelectMany((step, index) => step.Metrics.Where(metric => match(metric.Key))
                .Select(metric => (index, metric.Value))).ToArray();
            return values.Length == 0 ? "—" : string.Join(", ", values.Select(value =>
                (values.Length > 1 ? "#" + (value.index + 1) + " " : "") + value.Value.ToString("0.###")));
        }
    }

    internal sealed class VisionToolNImageReplayController : ObservableObject
    {
        private readonly string[] originalPaths;
        private string[] paths;
        private VisionReplayCase[] cases = Array.Empty<VisionReplayCase>();
        private VisionReplayTarget[] targets = Array.Empty<VisionReplayTarget>();
        private VisionReplaySetting[] settings = Array.Empty<VisionReplaySetting>();
        private int caseIndex = -1;
        private int settingIndex;
        private string comparison;
        private string series;
        private string startValue;
        private string endValue;
        private string increment;
        private string repeats;
        private string[] targetValues = Array.Empty<string>();
        private VisionPipelineReplay first;
        private VisionPipelineReplay second;
        private VisionReplayRow selected;
        private int side;
        private int step;
        private int panel;
        private int metric;
        private string[] keys = Array.Empty<string>();
        private (string Image, VisionReplayStep Data)[] samples;
        private bool stale;
        private CancellationTokenSource cancellation;
        private string status;
        private string a;
        private string b;

        internal VisionToolNImageReplayController(IEnumerable<string> files, VisionToolNImageVerificationSession session = null,
            VisionToolNImageVerificationRow initial = null)
        {
            originalPaths = files.Where(path => !string.IsNullOrWhiteSpace(path)).ToArray();
            PickA = new RelayCommand<Window>(owner => Pick(owner, false), _ => Idle);
            PickB = new RelayCommand<Window>(owner => Pick(owner, true), _ => Idle);
            Reset = new RelayCommand(Clear, () => Idle);
            Run = new RelayCommand(async () => await CompareAsync(), () => Idle && paths.Length > 0 && first != null && a != null);
            Play = new RelayCommand(async () => await ReplayAsync(), () => Idle && Preview != null && Step >= 0);
            Open = new RelayCommand<Window>(owner => Folder(owner, false), _ => Idle);
            Save = new RelayCommand<Window>(owner => Folder(owner, true), _ => Idle && Preview != null);
            Stop = new RelayCommand(() => cancellation?.Cancel(), () => !Idle);
            ExportPackage = new RelayCommand<Window>(owner => ChooseOutput(owner, "PackageExport"), _ => Idle && first != null);
            ExportSet = new RelayCommand<Window>(owner => ChooseOutput(owner, "PackageSet"), _ => Idle && HasCases);
            ImportPackage = new RelayCommand<Window>(owner => ChooseOutput(owner, "PackageOpen"), _ => Idle);
            SaveReport = new RelayCommand<Window>(owner => ChooseOutput(owner, "Report"), _ => Idle && Rows.Count > 0 && !stale);
            OpenSet = new RelayCommand<Window>(owner => ChooseSet(owner, false), _ => Idle && a != null);
            SaveSet = new RelayCommand<Window>(owner => ChooseSet(owner, true), _ => Idle && HasCases);
            RunRange = new RelayCommand(async () => await BenchmarkAsync(), () => Idle && HasCases);
            Clear();
            if (session == null) { return; }
            first = session.Replay;
            stale = session.DefinitionChanged;
            if (first != null)
            {
                foreach (var row in session.Rows.Where(item => item.Original != null && item.Recorded != null))
                {
                    Rows.Add(new VisionReplayRow(row.Original, row.Recorded, null));
                }
                Selected = Rows.FirstOrDefault(row => row.Source == initial?.Original) ?? DefaultRow();
            }
            if (Selected == null) { Status = this["NoReceipt"]; }
        }

        public string this[string key] => OpenVisionLanguageService.T("VisionTool.Replay." + key);
        public RelayCommand<Window> PickA { get; }
        public RelayCommand<Window> PickB { get; }
        public RelayCommand<Window> Open { get; }
        public RelayCommand<Window> Save { get; }
        public RelayCommand Reset { get; }
        public RelayCommand Run { get; }
        public RelayCommand Play { get; }
        public RelayCommand Stop { get; }
        public ObservableCollection<VisionReplayRow> Rows { get; } = new();
        public string A => "A · " + (a ?? (first != null ? this["Previous"] : this["Pick"]));
        public string B => "B · " + (b ?? this["Pick"]);
        public bool Idle => cancellation == null;
        public string Status { get => status; private set => SetProperty(ref status, value); }
        public string Summary => Rows.Any(row => row.B != null)
            ? string.Format(this["Compare"], Rows.Count(row => row.A.Status == "NG" && row.B.Status == "OK"),
                Rows.Count(row => row.A.Status == "OK" && row.B.Status == "NG")) : this["Setup"];
        public string[] Sides { get; } = new[] { "A", "B" };
        public bool CanChangeSide => Selected?.B != null;
        public string[] Steps => Plan?.Pipeline.Steps.Select((item, index) => $"{index + 1} · {item.Name}").ToArray() ?? Array.Empty<string>();
        public BitmapImage Preview { get; private set; }
        public string Evidence { get; private set; }
        public string[] Panels => new[] { this["SourceLog"], this["OutputPair"], this["Timing"], this["Distribution"], this["Changes"], this["ValidationSet"], this["Range"] };
        public string[] Metrics => keys.Select(VisionReplayAnalysis.MetricName).ToArray();
        public string Changes => VisionReplayAnalysis.Changes(first?.Pipeline, second?.Pipeline);
        public string PairDetails { get; private set; }
        public string LeftReport { get; private set; }
        public string RightReport { get; private set; }
        public VisionReplayTiming[] Timings { get; private set; } = Array.Empty<VisionReplayTiming>();
        public string TimingNote => Timings.Length == 0 ? this["NoTiming"] : string.Format(this["TimingNote"], Sides[Side], Rows.Count);
        public VisionReplayDistribution Distribution => !ValidStep || Metric < 0 || Metric >= keys.Length
            ? new VisionReplayDistribution(this["NoMetric"], Array.Empty<VisionReplayPoint>())
            : VisionReplayAnalysis.Distribution(Plan.Pipeline.Steps[Step], keys[Metric], samples);
        public int Panel
        {
            get => panel;
            set { if (value >= 0 && SetProperty(ref panel, value)) { Analyze(); } }
        }
        public int Metric
        {
            get => metric;
            set { if (SetProperty(ref metric, value)) { OnPropertyChanged(nameof(Distribution)); } }
        }
        public RelayCommand<Window> ExportPackage { get; }
        public RelayCommand<Window> ExportSet { get; }
        public RelayCommand<Window> ImportPackage { get; }
        public RelayCommand<Window> SaveReport { get; }
        public RelayCommand<Window> OpenSet { get; }
        public RelayCommand<Window> SaveSet { get; }
        public RelayCommand RunRange { get; }
        public bool HasCases => cases.Length != 0;
        public string[] Images => cases.Select((x, i) => $"{i + 1} · {Path.GetFileName(x.Image.Path)}").ToArray();
        public string[] Outcomes => new[] { this["Unset"], "OK", "NG" };
        public string[] Targets => targets.Select(TargetName).Prepend(this["Unset"]).ToArray();
        public string[] Settings => settings.Select(x => $"{x.Step + 1} · {x.Key} ({x.Minimum}–{x.Maximum})").Prepend(this["OriginalOnly"]).ToArray();
        public string SetHint => HasCases ? this["SetHintReady"] : this["SetHint"];
        public string Comparison { get => comparison; private set => SetProperty(ref comparison, value); }
        public string Series { get => series; private set => SetProperty(ref series, value); }
        public string StartValue { get => startValue; set { if (SetProperty(ref startValue, value)) { Series = ""; } } }
        public string EndValue { get => endValue; set { if (SetProperty(ref endValue, value)) { Series = ""; } } }
        public string Increment { get => increment; set { if (SetProperty(ref increment, value)) { Series = ""; } } }
        public string Repeats { get => repeats; set { if (SetProperty(ref repeats, value)) { Series = ""; } } }
        public bool HasRange => SettingIndex > 0;
        public int SettingIndex
        {
            get => settingIndex;
            set
            {
                if (value < 0 || value > settings.Length || !SetProperty(ref settingIndex, value)) { return; }
                OnPropertyChanged(nameof(HasRange));
                Series = "";
            }
        }
        public int CaseIndex
        {
            get => caseIndex;
            set
            {
                if (value < 0 || value >= cases.Length || !SetProperty(ref caseIndex, value)) { return; }
                if (Panel == 5 && Rows.Count == cases.Length && Selected != Rows[value]) { Selected = Rows[value]; }
                OnPropertyChanged(nameof(CasePath));
                OnPropertyChanged(nameof(ExpectedIndex));
                OnPropertyChanged(nameof(TargetIndex));
                OnPropertyChanged(nameof(TargetValue));
            }
        }
        public string CasePath => caseIndex < 0 ? "" : cases[caseIndex].Image.Path;
        public int ExpectedIndex
        {
            get => caseIndex < 0 ? 0 : cases[caseIndex].Expected switch { "OK" => 1, "NG" => 2, _ => 0 };
            set
            {
                if (caseIndex < 0 || value < 0 || value > 2 || value == ExpectedIndex) { return; }
                cases[caseIndex] = cases[caseIndex] with { Expected = value == 0 ? null : Outcomes[value] };
                CompareLabels();
            }
        }
        public int TargetIndex
        {
            get => caseIndex < 0 ? 0 : Array.IndexOf(targets, cases[caseIndex].Target) + 1;
            set
            {
                if (caseIndex < 0 || value < 0 || value > targets.Length || value == TargetIndex) { return; }
                cases[caseIndex] = cases[caseIndex] with { Target = value == 0 ? null : targets[value - 1] };
                TargetValue = "";
                OnPropertyChanged(nameof(TargetValue));
            }
        }
        public string TargetValue
        {
            get => caseIndex < 0 ? "" : targetValues[caseIndex];
            set
            {
                if (caseIndex < 0 || value == TargetValue) { return; }
                targetValues[caseIndex] = value;
                OnPropertyChanged(nameof(TargetValue));
                CompareLabels();
            }
        }

        private bool ValidStep => Step >= 0 && Step < Plan?.Pipeline.Steps.Count;
        private VisionPipelineReplay Plan => side == 1 ? second : first;
        private VisionReplayResult Recorded => side == 1 ? Selected?.B : Selected?.A;

        public VisionReplayRow Selected
        {
            get => selected;
            set
            {
                if (!SetProperty(ref selected, value)) { return; }
                if (value != null && HasCases && Rows.Count == cases.Length) { CaseIndex = Rows.IndexOf(value); }
                side = 0;
                OnPropertyChanged(nameof(CanChangeSide));
                OnPropertyChanged(nameof(Side));
                SelectPlan();
            }
        }

        public int Side
        {
            get => side;
            set { if ((value == 0 || value == 1 && CanChangeSide) && SetProperty(ref side, value)) { SelectPlan(); } }
        }

        public int Step
        {
            get => step;
            set { if (SetProperty(ref step, value)) { Refresh(); } }
        }

        internal static void Show(Window owner, IEnumerable<string> files, VisionToolNImageVerificationSession session = null,
            VisionToolNImageVerificationRow selected = null, string theme = null)
        {
            var controller = new VisionToolNImageReplayController(files, session, selected);
            var window = new VisionToolNImageReplayWindow(controller) { Owner = owner };
            OpenVisionWorkbenchThemeBehavior.SetThemeName(window, theme ?? (owner == null ? null :
                OpenVisionWorkbenchThemeBehavior.GetThemeName(owner)) ?? "Light");
            window.ShowDialog();
        }

        private VisionReplayRow DefaultRow() =>
            Rows.FirstOrDefault(row => row.A.Status is "NG" or "ERROR") ?? Rows.FirstOrDefault();

        private void Clear()
        {
            paths = originalPaths;
            first = second = null;
            ResetCases();
            a = b = null;
            stale = false;
            ClearRows();
        }

        private void ClearRows()
        {
            Comparison = Series = "";
            panel = 0;
            PairDetails = LeftReport = RightReport = "";
            Timings = Array.Empty<VisionReplayTiming>();
            keys = Array.Empty<string>();
            samples = Array.Empty<(string, VisionReplayStep)>();
            metric = -1;
            Rows.Clear();
            Selected = null;
            Preview = null;
            Evidence = "";
            Status = string.Format(this["Start"], paths.Length);
            OnPropertyChanged(string.Empty);
            RefreshCommands();
        }

        private void Analyze()
        {
            if (Panel == 1)
            {
                PairDetails = Selected?.B == null ? this["NeedPair"] : Status;
                LeftReport = RightReport = "";
                if (Selected?.B != null && Preview != null)
                {
                    string Report(VisionReplayResult result) => string.Join("\n", result.Steps.Select((s, index) =>
                        $"{index + 1} · {s.Name} · {s.State}\n" + string.Join("\n", s.Metrics.Select(m =>
                            $"{VisionReplayAnalysis.MetricName(m.Key)}   {m.Value:G8}"))));
                    PairDetails = "";
                    LeftReport = Report(Selected.A);
                    RightReport = Report(Selected.B);
                }
                OnPropertyChanged(nameof(LeftReport));
                OnPropertyChanged(nameof(RightReport));
                OnPropertyChanged(nameof(PairDetails));
            }
            if (Panel == 2)
            {
                Timings = Plan == null ? Array.Empty<VisionReplayTiming>()
                    : VisionReplayAnalysis.Timings(Plan.Pipeline, Rows.Select(row => Side == 1 ? row.B : row.A).ToArray());
                OnPropertyChanged(nameof(Timings));
                OnPropertyChanged(nameof(TimingNote));
            }
            if (Panel == 3)
            {
                var definition = ValidStep ? Plan.Pipeline.Steps[Step] : null;
                samples = definition == null ? Array.Empty<(string, VisionReplayStep)>()
                    : Rows.Select(row => (row.Image, VisionReplayAnalysis.At(Side == 1 ? row.B : row.A, Step, definition))).ToArray();
                var names = samples.Where(row => row.Data != null).SelectMany(row => row.Data.Metrics.Keys);
                if (definition?.UseAcceptance == true && !string.IsNullOrEmpty(definition.AcceptanceMetricName))
                {
                    names = names.Prepend(definition.AcceptanceMetricName);
                }
                keys = names.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
                OnPropertyChanged(nameof(Metrics));
                metric = keys.Length == 0 ? -1 : 0;
                OnPropertyChanged(nameof(Metric));
                OnPropertyChanged(nameof(Distribution));
            }
        }

        private void SelectPlan()
        {
            OnPropertyChanged(nameof(Steps));
            step = Selected == null ? -1 : Steps.Length - 1;
            OnPropertyChanged(nameof(Step));
            Refresh();
        }

        private void Refresh(VisionReplayResult replay = null)
        {
            Preview = null;
            Evidence = "";
            Status = this["Select"];
            if (Recorded != null && Plan != null)
            {
                try
                {
                    using var files = Plan.Verify();
                    using var source = Selected.Source.Open();
                    Preview = OpenVisionBitmapImagePreviewFactory.TryCreateFromStream(source);
                    if (Preview == null) { throw VisionReplayFile.Changed(Selected.Source.Path); }
                    Status = stale ? this["Different"] : this["Ready"];
                }
                catch (Exception ex) { Status = ex.GetBaseException().Message; }
                string report = string.Join(Environment.NewLine, (replay ?? Recorded).Steps.Select((s, i) =>
                    $"{i + 1} · {s.Name} · {s.State}   " + string.Join("   ", s.Metrics.Select(m => $"{m.Key} {m.Value:0.###}"))));
                string xml = Encoding.UTF8.GetString(VisionPipelineExecutionPlan.SerializePipeline(Plan.Pipeline));
                Evidence = $"{Selected.Source.Path}\n{(replay == null ? this["Previous"] : this["Current"])} · " +
                    $"{VisionReplayRow.StatusText(replay ?? Recorded)} · {(replay ?? Recorded).Milliseconds:0.###} ms\n{report}\n\n{xml}";
            }
            OnPropertyChanged(nameof(Preview));
            OnPropertyChanged(nameof(Evidence));
            OnPropertyChanged(nameof(Summary));
            Analyze();
            RefreshCommands();
        }

        private void Pick(Window owner, bool sideB)
        {
            var dialog = new OpenFileDialog { Filter = "XML (*.xml)|*.xml", Title = this["Pick"] };
            if (dialog.ShowDialog(owner) == true) { SelectFile(dialog.FileName, sideB); }
        }

        internal void SelectFile(string path, bool sideB)
        {
            if (!Idle) { return; }
            try
            {
                var loaded = VisionPipelineReplay.Load(path);
                if (sideB) { second = loaded; b = Path.GetFileName(path); }
                else { first = loaded; a = Path.GetFileName(path); stale = false; paths = originalPaths; ResetCases(); }
                ClearRows();
                if (a != null) { Status = this["Run"] + " · " + paths.Length; }
            }
            catch (Exception ex) { Status = this["FileError"] + " " + ex.GetBaseException().Message; }
        }

        private async void ChooseOutput(Window owner, string action)
        {
            var dialog = new OpenFolderDialog { Title = this[action] };
            if (dialog.ShowDialog(owner) == true) await UseOutputAsync(dialog.FolderName, action);
        }

        internal Task UseOutputAsync(string path, string action) => ExecuteAsync(async token =>
        {
            if (action == "PackageOpen")
            {
                var item = await Task.Run(() => VisionPipelineReplayFolder.OpenPackage(path, token), token);
                token.ThrowIfCancellationRequested();
                Clear();
                first = item.Plan;
                a = new DirectoryInfo(path).Name;
                if (item.Cases.Length != 0) paths = item.Cases.Select(x => x.Image.Path).ToArray();
                ResetCases(item.Cases);
                if (HasCases) Panel = 5;
                Status = HasCases ? string.Format(this["PackageLoaded"], paths.Length) : this["PackageReady"];
                return;
            }

            string output;
            if (action == "Report")
            {
                var rows = Rows.ToArray();
                output = await Task.Run(() => VisionReplayReport.Write(path, rows, token), token);
            }
            else
            {
                var plan = first;
                var set = action == "PackageSet" ? Snapshot() : null;
                output = await Task.Run(() => VisionPipelineReplayFolder.Export(path, plan, set, token), token);
            }
            Status = this[action == "Report" ? "ReportSaved" : "PackageSaved"] + " " + output;
        });

        private void Folder(Window owner, bool save)
        {
            var dialog = new OpenFolderDialog { Title = save ? this["Copy"] : this["Open"] };
            if (dialog.ShowDialog(owner) == true) { UseFolder(dialog.FolderName, save); }
        }

        internal void UseFolder(string path, bool save)
        {
            if (!Idle) { return; }
            try
            {
                if (save)
                {
                    var review = OpenVisionRecipeDependencyReviewService.Review(Plan.Pipeline, "", false, null);
                    if (review.BlockingDependencyCount != 0) { Status = review.Report; return; }
                    string root = VisionPipelineReplayFolder.Save(path, Plan, Selected.Source, Recorded);
                    Status = this["Saved"] + " " + root;
                    return;
                }
                var item = VisionPipelineReplayFolder.Open(path);
                Clear();
                first = item.Plan;
                Rows.Add(new VisionReplayRow(item.Source, item.Result, null));
                Selected = Rows[0];
                OnPropertyChanged(nameof(A));
            }
            catch (Exception ex) { Status = this["FileError"] + " " + ex.GetBaseException().Message; }
        }

        internal Task CompareAsync() => ExecuteAsync(async token =>
        {
            int reviewPanel = Panel;
            ClearRows();
            for (int index = 0; index < paths.Length; index++)
            {
                token.ThrowIfCancellationRequested();
                string path = paths[index];
                Status = $"{this["Running"]} · {index + 1} / {paths.Length} · {Path.GetFileName(path)}";
                var row = await Task.Run(async () =>
                {
                    VisionReplayFile image = HasCases ? cases[index].Image : VisionReplayFile.Capture(path);
                    using var sameImage = image.Open();
                    BitmapSource outputA = null, outputB = null;
                    string labelA = this["NoImage"], labelB = labelA;
                    var left = await first.RunAsync(image, first.Pipeline.Steps.Count, token,
                        run => (outputA, labelA) = Capture(run));
                    var right = second == null ? null : await second.RunAsync(image, second.Pipeline.Steps.Count, token,
                        run => (outputB, labelB) = Capture(run));
                    return new VisionReplayRow(image, left, right)
                    {
                        OutputA = outputA, OutputB = outputB, LabelA = "A · " + labelA, LabelB = "B · " + labelB
                    };
                }, token);
                Rows.Add(row);
            }
            if (a != null && Rows.Count > 0)
            {
                if (!HasCases) { ResetCases(Rows.Select(row => new VisionReplayCase(row.Source, null, null, null)).ToArray()); }
                targets = targets.Concat(Rows.SelectMany(row => row.A.Steps.SelectMany((item, index) =>
                    item.Metrics.Keys.Select(key => new VisionReplayTarget(index, item.Name, key, TwoDIntegrationMetricUnits.Resolve(key))))))
                    .Where(t => t.Known).Distinct().ToArray();
                OnPropertyChanged(nameof(Targets));
                OnPropertyChanged(nameof(TargetIndex));
                OnPropertyChanged(nameof(TargetValue));
                CompareLabels();
            }
            Selected = reviewPanel == 5 && HasCases ? Rows[caseIndex] : DefaultRow();
            if (reviewPanel is 5 or 6) { Panel = reviewPanel; }
            else if (Selected?.B != null) { Panel = 1; }
        });

        private (BitmapSource, string) Capture(VisionRecipeRunResult result)
        {
            if (result.ResultImage == null || result.ResultImage.Empty()) { return (null, this["NoImage"]); }
            using var bitmap = BitmapImageConverter.ToBitmap(result.ResultImage);
            using var drawing = new System.Drawing.Bitmap(bitmap);
            var final = result.Steps.LastOrDefault(item => item.HasResultImage && item.Name == result.FinalStepName);
            if (final?.Overlays.Count > 0) { VisionPipelineRunReportImageRenderer.RenderInPlace(drawing, final, null); }
            var thumbnail = OpenVisionBitmapImagePreviewFactory.Create(drawing, 480);
            return (thumbnail, thumbnail == null ? this["NoImage"] : result.FinalStepName);
        }

        internal Task ReplayAsync() => ExecuteAsync(async token =>
        {
            var source = Selected.Source;
            var plan = Plan;
            int through = Step + 1;
            var result = await Task.Run(() => plan.RunAsync(source, through, token), token);
            Panel = 0;
            Refresh(result);
        });

        private async Task ExecuteAsync(Func<CancellationToken, Task> work)
        {
            if (!Idle) { return; }
            using var operation = new CancellationTokenSource();
            cancellation = operation;
            Status = this["Running"];
            RefreshCommands();
            try { await work(operation.Token); }
            catch (OperationCanceledException) { Status = this["Stopped"]; }
            catch (Exception ex)
            {
                if (Selected != null) { Refresh(); }
                Status = ex.GetBaseException().Message;
            }
            finally
            {
                cancellation = null;
                OnPropertyChanged(nameof(Summary));
                RefreshCommands();
            }
        }

        private void ResetCases(VisionReplayCase[] items = null)
        {
            cases = items ?? Array.Empty<VisionReplayCase>();
            targetValues = cases.Select(x => x.Value?.ToString("R", CultureInfo.InvariantCulture) ?? "").ToArray();
            targets = cases.Select(x => x.Target).Where(x => x != null).Distinct().ToArray();
            settings = first == null ? Array.Empty<VisionReplaySetting>() : VisionReplaySetting.Options(first);
            caseIndex = HasCases ? 0 : -1;
            settingIndex = 0;
            StartValue = EndValue = "";
            Increment = Repeats = "1";
            Comparison = Series = "";
            OnPropertyChanged(string.Empty);
        }

        private static string TargetName(VisionReplayTarget target) => $"{target.Step + 1} · {target.Metric} ({target.Unit})";

        private VisionReplaySet Snapshot()
        {
            var saved = cases.Select((item, i) =>
            {
                if (string.IsNullOrWhiteSpace(targetValues[i])) { return item with { Target = null, Value = null }; }
                if (item.Target == null || !double.TryParse(targetValues[i], NumberStyles.Float, CultureInfo.InvariantCulture, out double number)
                    || !double.IsFinite(number)) { throw new InvalidDataException(this["SetInvalidValue"]); }
                return item with { Value = number };
            }).ToArray();
            return VisionReplaySet.Create(first, saved);
        }

        private void CompareLabels()
        {
            Series = "";
            try
            {
                var set = Snapshot();
                if (Rows.Count != cases.Length) { Comparison = this["SetOpened"]; return; }
                var score = new VisionReplayScore();
                for (int i = 0; i < cases.Length; i++) { score.Add(set.Cases[i], Rows[i].A); }
                Comparison = "A · " + SummaryText(score);
            }
            catch (InvalidDataException ex) { Comparison = ex.Message; }
        }

        private string SummaryText(VisionReplayScore score)
        {
            var lines = new List<string>
            {
                string.Format(this["Outcomes"], score.Ok, score.Ng, score.Unjudged, score.Errors),
                score.Compared == 0 ? this["NoComparison"] : string.Format(this["Judged"], score.Compared, score.FalseRejects, score.FalseAccepts)
            };
            foreach (var (target, stats) in score.ErrorsByTarget)
            {
                lines.Add(TargetName(target) + " · " + string.Format(this["MeanError"], stats.MeanAbsolute, target.Unit, stats.Count));
            }
            if (score.Missing > 0) { lines.Add(string.Format(this["Unmeasured"], score.Missing)); }
            return string.Join("\n", lines);
        }

        private void ChooseSet(Window owner, bool save)
        {
            Microsoft.Win32.FileDialog dialog = save ? new SaveFileDialog() : new OpenFileDialog();
            dialog.Filter = this["ValidationSet"] + " (*.ovset)|*.ovset";
            dialog.Title = this[save ? "SaveSet" : "OpenSet"];
            if (dialog.ShowDialog(owner) == true) { _ = UseSetAsync(dialog.FileName, save); }
        }

        internal Task UseSetAsync(string path, bool save) => ExecuteAsync(async token =>
        {
            if (save)
            {
                var set = Snapshot();
                await Task.Run(() => set.Save(path, first, token), token);
                Status = this["SetSaved"] + " " + path;
                return;
            }
            var loaded = await Task.Run(() => VisionReplaySet.Open(path, first, token), token);
            token.ThrowIfCancellationRequested();
            paths = loaded.Cases.Select(x => x.Image.Path).ToArray();
            ClearRows();
            ResetCases(loaded.Cases);
            Panel = 5;
            Status = this["SetOpened"] + " " + path;
        });

        internal Task BenchmarkAsync() => ExecuteAsync(async token =>
        {
            Series = "";
            var set = Snapshot();
            var setting = settings.ElementAtOrDefault(SettingIndex - 1);
            decimal Parse(string text) => setting == null ? 0 :
                decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out decimal value) ? value : throw VisionReplaySetting.Invalid();
            if (!int.TryParse(Repeats, out int repeats)) { throw VisionReplaySetting.Invalid(); }
            var start = Parse(StartValue);
            var end = Parse(EndValue);
            var increment = Parse(Increment);
            var progress = new Progress<(int Done, int Total)>(p =>
            {
                if (cancellation?.Token == token) { Status = $"{this["Running"]} · {p.Done} / {p.Total}"; }
            });
            var reports = await Task.Run(() => VisionReplayBenchmark.RunAsync(first, set, setting, start, end, increment, repeats, token, progress), token);
            token.ThrowIfCancellationRequested();
            Series = string.Join("\n\n", reports.Select(r =>
                (setting == null ? this["OriginalOnly"] : $"{setting.Step + 1} · {setting.Key} = {r.Value}") + " · " +
                string.Format(this["Series"], cases.Length, repeats, r.Mean, r.P95, r.Maximum) + "\n" +
                string.Format(this["Profile"], r.FirstMean, r.LastMean, r.StartBytes / 1048576d, r.EndBytes / 1048576d, r.SampledMaxBytes / 1048576d)
                + "\n" + SummaryText(r.Score)));
            Status = this["Range"] + " · " + reports.Length;
        });

        private void RefreshCommands()
        {
            OnPropertyChanged(nameof(Idle));
            PickA.RaiseCanExecuteChanged();
            PickB.RaiseCanExecuteChanged();
            Run.RaiseCanExecuteChanged();
            Reset.RaiseCanExecuteChanged();
            Play.RaiseCanExecuteChanged();
            Open.RaiseCanExecuteChanged();
            Save.RaiseCanExecuteChanged();
            Stop.RaiseCanExecuteChanged();
            ExportPackage.RaiseCanExecuteChanged();
            ImportPackage.RaiseCanExecuteChanged();
            ExportSet.RaiseCanExecuteChanged();
            SaveReport.RaiseCanExecuteChanged();
            OpenSet.RaiseCanExecuteChanged();
            SaveSet.RaiseCanExecuteChanged();
            RunRange.RaiseCanExecuteChanged();
        }
    }
}
