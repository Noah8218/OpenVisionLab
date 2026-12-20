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
        internal VisionPipelineReplayFolder.Intermediate FailureA { get; init; }
        internal VisionPipelineReplayFolder.Intermediate FailureB { get; init; }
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
        private sealed record ReferenceText(string Value, string Tolerance);
        private Dictionary<VisionReplayTarget, ReferenceText>[] references = Array.Empty<Dictionary<VisionReplayTarget, ReferenceText>>();
        private string secondStart = "", secondEnd = "", secondIncrement = "1";
        private int secondSetting;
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
        public string Status
        {
            get => status;
            private set
            {
                SetProperty(ref status, value);
                StatusPath = null;
                OnPropertyChanged(nameof(StatusPath));
            }
        }

        public string StatusPath { get; private set; }

        private void FileStatus(string message, string path)
        {
            Status = message + " · " + Path.GetFileName(Path.TrimEndingDirectorySeparator(path));
            StatusPath = path;
            OnPropertyChanged(nameof(StatusPath));
        }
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
        private int timingMode;
        public string[] TimingModes => new[] { this["TimingP95"], this["TimingShare"], this["TimingMean"] };
        public string TimingHint => this[timingMode switch { 1 => "TimingShareHint", 2 => "TimingMeanHint", _ => "TimingP95Hint" }];
        public int TimingMode
        {
            get => timingMode;
            set
            {
                if (value is < 0 or > 2 || !SetProperty(ref timingMode, value)) return;
                OnPropertyChanged(nameof(TimingHint));
                OnPropertyChanged(nameof(TimingBars));
            }
        }
        public VisionReplayTiming[] TimingBars => VisionReplayAnalysis.RankTimings(Timings, TimingMode);
        public string TimingNote => Timings.Length == 0 ? this["NoTiming"] : string.Format(this["TimingNote"], Sides[Side], Rows.Count);
        public VisionReplayDistribution Distribution => !ValidStep || Metric < 0 || Metric >= keys.Length
            ? new VisionReplayDistribution(this["NoMetric"], Array.Empty<VisionReplayPoint>())
            : VisionReplayAnalysis.Distribution(Plan.Pipeline.Steps[Step], keys[Metric], samples);
        private bool byBoundary;
        public bool ByBoundary
        {
            get => byBoundary;
            set { if (SetProperty(ref byBoundary, value)) OnPropertyChanged(nameof(RankedPoints)); }
        }
        public VisionReplayPoint[] RankedPoints
        {
            get
            {
                var d = Distribution;
                return !ByBoundary || !d.HasBounds ? d.Points : d.Points.OrderBy(x => x.MarginToLimit ?? double.PositiveInfinity).ToArray();
            }
        }
        public bool RetainFailures { get; set; }
        private VisionPipelineReplayFolder.Intermediate Retained => Side == 1 ? Selected?.FailureB : Selected?.FailureA;
        public string RetainedInfo => Retained is { } saved ? string.Format(this["Retained"], saved.Index + 1) : "";
        public int Panel
        {
            get => panel;
            set { if (value >= 0 && SetProperty(ref panel, value)) { Analyze(); } }
        }
        public int Metric
        {
            get => metric;
            set { if (SetProperty(ref metric, value)) { NotifyDistribution(); } }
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
        public string[] TargetLabels => targets.Select(MetricLabel).Prepend(this["ChooseMetric"]).ToArray();
        private string MetricLabel(VisionReplayTarget target) =>
            string.Format(this["StepMetric"], target.Step + 1, VisionReplayAnalysis.MetricName(target.Metric));
        public bool HasTarget => TargetIndex > 0;
        public string[] Settings => settings.Select(x => $"{x.Step + 1} · {x.Key} ({x.Minimum}–{x.Maximum})").Prepend(this["OriginalOnly"]).ToArray();
        public string SetHint => HasCases ? this["SetHintReady"] : this["SetHint"];
        public string Comparison
        {
            get => comparison;
            private set
            {
                SetProperty(ref comparison, value);
                NotifySummary();
            }
        }

        private void NotifySummary()
        {
            OnPropertyChanged(nameof(Verdict));
            OnPropertyChanged(nameof(Exceptions));
        }

        private string[] issues = Array.Empty<string>();
        private bool HasResult => caseIndex >= 0 && Rows.Count == cases.Length && !string.IsNullOrEmpty(Comparison);
        public string Verdict
        {
            get
            {
                if (!HasResult) return HasCases ? this["RunToCompare"] : this["SetHint"];
                var row = Rows[caseIndex];
                string decision = this["RecipeDecision"] + "    " + (row.B == null ? $"A  {row.A.Status}" : $"A  {row.A.Status}   →   B  {row.B.Status}");
                if (row.B == null) return decision;
                var transition = VisionReplayScore.Transition(cases[caseIndex].Expected, row.A.Status, row.B.Status);
                return transition == "Unchanged" ? decision : decision + "     " + this[transition];
            }
        }

        public string Exceptions => !HasResult ? "" : issues.Length == cases.Length ? issues[caseIndex] : Comparison;

        private readonly Dictionary<int, int> mappings = new();
        public bool CanMap => second != null && HasTarget;
        public string[] MappingOptions => second == null ? Array.Empty<string>() :
            second.Pipeline.Steps.Select((step, i) => $"{i + 1} · {step.Name} ({step.ToolType})").Prepend(this["Automatic"]).ToArray();

        public int MappingIndex
        {
            get => !CanMap ? 0 : mappings.GetValueOrDefault(cases[caseIndex].Target.Step, -1) + 1;
            set
            {
                if (!CanMap || value < 0 || value > second.Pipeline.Steps.Count || value == MappingIndex) return;
                var source = cases[caseIndex].Target;
                int bIndex = value - 1;
                if (value == 0) mappings.Remove(source.Step);
                else if (!Compatible(source, bIndex) || mappings.Any(x => x.Key != source.Step && x.Value == bIndex))
                {
                    Status = this["MapInvalid"];
                    OnPropertyChanged(nameof(MappingIndex));
                    return;
                }
                else mappings[source.Step] = bIndex;
                Status = this["Mapped"];
                OnPropertyChanged(nameof(MappingIndex));
                CompareLabels();
            }
        }

        private bool Compatible(VisionReplayTarget target, int index)
        {
            var left = first.Pipeline.Steps.ElementAtOrDefault(target.Step);
            var right = second.Pipeline.Steps.ElementAtOrDefault(index);
            return target.Known && left?.Name == target.Name && right?.Enabled == true && left.ToolType == right.ToolType;
        }

        private VisionReplayTarget MapTarget(VisionReplayTarget target)
        {
            bool manual = mappings.TryGetValue(target.Step, out int index);
            if (!manual) index = target.Step;
            if (!Compatible(target, index) || mappings.Any(p => p.Key != target.Step && p.Value == index)) return null;
            var step = second.Pipeline.Steps[index];
            if (!manual && step.Name != target.Name) return null;
            return target with { Step = index, Name = step.Name };
        }

        private string ExceptionsFor(VisionReplayCase item, VisionReplayRow row)
        {
            var lines = new List<string>();
            var used = new HashSet<string>();
            var duplicates = item.Expectations().Where(e => !used.Add(e.Target.Metric)).Select(e => e.Target.Metric).ToHashSet();
            foreach (var expected in item.Expectations())
            {
                var target = expected.Target;
                var notes = new List<string>();
                void Check(string side, VisionReplayResult result)
                {
                    if (result == null) return;
                    var keyTarget = side == "B" ? MapTarget(target) : target;
                    if (keyTarget == null) { notes.Add(this["TargetMismatch"]); return; }
                    if (!VisionReplayScore.TryRead(expected with { Target = keyTarget }, result, out double value))
                        notes.Add(side + " " + this["NoReading"]);
                    else if (expected.Tolerance is double tolerance && Math.Abs(value - expected.Value) > tolerance)
                    {
                        bool below = value < expected.Value;
                        double bound = below ? expected.Value - tolerance : expected.Value + tolerance;
                        string key = target.Unit == "count" ? (below ? "TooFew" : "TooMany") : (below ? "Below" : "Above");
                        notes.Add(string.Format(this[key], side, value, bound, Math.Abs(value - expected.Value) - tolerance));
                    }
                }
                Check("A", row.A);
                Check("B", row.B);
                if (notes.Count == 0) continue;
                bool repeated = duplicates.Contains(target.Metric);
                string label = repeated ? MetricLabel(target) : VisionReplayAnalysis.MetricName(target.Metric);
                lines.Add(label + "     " + string.Join("    ·    ", notes));
            }
            return string.Join(Environment.NewLine, lines);
        }
        public VisionReplayBenchmark[] Combinations { get; private set; } = Array.Empty<VisionReplayBenchmark>();
        public string Series
        {
            get => series;
            private set
            {
                if (string.IsNullOrEmpty(value)) Combinations = Array.Empty<VisionReplayBenchmark>();
                SetProperty(ref series, value);
                OnPropertyChanged(nameof(Combinations));
            }
        }
        public string StartValue { get => startValue; set { if (SetProperty(ref startValue, value)) { RangeChanged(); } } }
        public string EndValue { get => endValue; set { if (SetProperty(ref endValue, value)) { RangeChanged(); } } }
        public string Increment { get => increment; set { if (SetProperty(ref increment, value)) { RangeChanged(); } } }
        public string Repeats { get => repeats; set { if (SetProperty(ref repeats, value)) { RangeChanged(); } } }
        public string[] SecondSettings => Settings.Skip(1).Prepend(this["NoSecond"]).ToArray();
        public int SecondSetting
        {
            get => secondSetting;
            set
            {
                if (value < 0 || value > settings.Length || !SetProperty(ref secondSetting, value)) return;
                OnPropertyChanged(nameof(HasSecond));
                RangeChanged();
            }
        }
        public bool HasSecond => HasRange && secondSetting > 0;
        public string SecondStart { get => secondStart; set { if (SetProperty(ref secondStart, value)) RangeChanged(); } }
        public string SecondEnd { get => secondEnd; set { if (SetProperty(ref secondEnd, value)) RangeChanged(); } }
        public string SecondIncrement { get => secondIncrement; set { if (SetProperty(ref secondIncrement, value)) RangeChanged(); } }
        public string RangeSize
        {
            get
            {
                if (!HasCases) return "";
                try
                {
                    var axes = Axes();
                    int combinations = (axes.A?.Values().Length ?? 1) * (axes.B?.Values().Length ?? 1);
                    if (combinations > 50) return this["InvalidRange"];
                    return string.Format(this["RangeSize"], combinations, (long)combinations * cases.Length * axes.Passes);
                }
                catch (InvalidDataException) { return this["InvalidRange"]; }
            }
        }

        private void RangeChanged()
        {
            Series = "";
            OnPropertyChanged(nameof(RangeSize));
        }

        private (VisionReplayAxis A, VisionReplayAxis B, int Passes) Axes()
        {
            if (!int.TryParse(Repeats, out int passes) || passes is < 1 or > 100) throw VisionReplaySetting.Invalid();
            decimal Parse(string text) => decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var n)
                ? n : throw VisionReplaySetting.Invalid();
            VisionReplayAxis firstAxis = HasRange ? new(settings[SettingIndex - 1], Parse(StartValue), Parse(EndValue), Parse(Increment)) : null;
            if (HasSecond && SecondSetting == SettingIndex) throw VisionReplaySetting.Invalid();
            VisionReplayAxis secondAxis = HasSecond ? new(settings[SecondSetting - 1], Parse(SecondStart), Parse(SecondEnd), Parse(SecondIncrement)) : null;
            return (firstAxis, secondAxis, passes);
        }

        public bool HasRange => SettingIndex > 0;
        public int SettingIndex
        {
            get => settingIndex;
            set
            {
                if (value < 0 || value > settings.Length || !SetProperty(ref settingIndex, value)) { return; }
                OnPropertyChanged(nameof(HasRange));
                if (!HasRange) SecondSetting = 0;
                OnPropertyChanged(nameof(HasSecond));
                RangeChanged();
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
                NotifySummary();
                OnPropertyChanged(nameof(ReferenceList));
                OnPropertyChanged(nameof(TargetTolerance));
                OnPropertyChanged(nameof(ExpectedIndex));
                OnPropertyChanged(nameof(TargetIndex));
                OnPropertyChanged(nameof(HasTarget));
                OnPropertyChanged(nameof(CanMap));
                OnPropertyChanged(nameof(MappingIndex));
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
                OnPropertyChanged(nameof(ExpectedIndex));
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
                OnPropertyChanged(nameof(TargetIndex));
                OnPropertyChanged(nameof(HasTarget));
                OnPropertyChanged(nameof(CanMap));
                OnPropertyChanged(nameof(MappingIndex));
                OnPropertyChanged(nameof(TargetTolerance));
                OnPropertyChanged(nameof(TargetValue));
            }
        }
        private ReferenceText CurrentReference => caseIndex >= 0 && cases[caseIndex].Target is { } key
            ? references[caseIndex].GetValueOrDefault(key) : null;

        public string TargetValue
        {
            get => CurrentReference?.Value ?? "";
            set => ChangeReference(value, TargetTolerance);
        }

        public string TargetTolerance
        {
            get => CurrentReference?.Tolerance ?? "";
            set => ChangeReference(TargetValue, value);
        }

        public string ReferenceList => caseIndex < 0 ? "" : string.Join("\n", references[caseIndex].Select(pair =>
            MetricLabel(pair.Key) + " = " + pair.Value.Value + (string.IsNullOrWhiteSpace(pair.Value.Tolerance) ? "" : " ± " + pair.Value.Tolerance)));

        private void ChangeReference(string value, string tolerance)
        {
            if (caseIndex < 0 || cases[caseIndex].Target is not { } key) return;
            if (string.IsNullOrWhiteSpace(value) && string.IsNullOrWhiteSpace(tolerance)) references[caseIndex].Remove(key);
            else references[caseIndex][key] = new(value, tolerance);
            OnPropertyChanged(nameof(TargetValue));
            OnPropertyChanged(nameof(TargetTolerance));
            OnPropertyChanged(nameof(ReferenceList));
            CompareLabels();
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
            mappings.Clear();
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

        private void NotifyDistribution()
        {
            if (!Distribution.HasBounds) ByBoundary = false;
            OnPropertyChanged(nameof(Distribution));
            OnPropertyChanged(nameof(RankedPoints));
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
                OnPropertyChanged(nameof(TimingBars));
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
                NotifyDistribution();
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
                    OpenVisionWorkspaceImageAdmission.EnsureWithinPixelLimit(Selected.Source.Path);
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
            OnPropertyChanged(nameof(RetainedInfo));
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
                mappings.Clear();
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
            FileStatus(this[action == "Report" ? "ReportSaved" : "PackageSaved"], output);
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
                    string root = VisionPipelineReplayFolder.Save(path, Plan, Selected.Source, Recorded, Retained);
                    FileStatus(this["Saved"], root);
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
            bool keep = RetainFailures;
            long remaining = 64L * 1024 * 1024;
            bool skipped = false;
            VisionPipelineReplayFolder.Intermediate CaptureEvidence(VisionRecipeRunResult run)
            {
                int last = run.Steps.FindIndex(step => step.Executed && !step.Success);
                if (last < 1 || run.PipelineRunResult?.StepResults == null || run.EffectivePipeline?.Steps == null) return null;
                last = Math.Min(last, run.EffectivePipeline.Steps.Count);
                for (int i = last - 1; i >= 0; i--)
                {
                    var step = run.PipelineRunResult.StepResults.FirstOrDefault(x => ReferenceEquals(x.Step, run.EffectivePipeline.Steps[i]));
                    var frame = step?.ToolResult?.ResultImage;
                    if (!run.Steps[i].Executed || frame == null || frame.Empty()) continue;
                    if (frame.Total() * frame.ElemSize() > remaining || frame.Channels() is not (1 or 3 or 4) || (frame.Depth() != 0 && frame.Depth() != 2)) { skipped = true; return null; }
                    byte[] bytes;
                    try { bytes = frame.ImEncode(".png"); }
                    catch (OpenCvSharp.OpenCVException) { skipped = true; return null; }
                    if (bytes.Length > remaining) { skipped = true; return null; }
                    remaining -= bytes.Length;
                    return new(i, bytes);
                }
                return null;
            }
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
                    VisionPipelineReplayFolder.Intermediate fa = null, fb = null;
                    var left = await first.RunAsync(image, first.Pipeline.Steps.Count, token,
                        run => (outputA, labelA) = Capture(run), keep ? run => fa = CaptureEvidence(run) : null);
                    var right = second == null ? null : await second.RunAsync(image, second.Pipeline.Steps.Count, token,
                        run => (outputB, labelB) = Capture(run), keep ? run => fb = CaptureEvidence(run) : null);
                    return new VisionReplayRow(image, left, right)
                    {
                        FailureA = fa, FailureB = fb,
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
                OnPropertyChanged(nameof(TargetLabels));
                OnPropertyChanged(nameof(TargetIndex));
                OnPropertyChanged(nameof(HasTarget));
                OnPropertyChanged(nameof(CanMap));
                OnPropertyChanged(nameof(MappingIndex));
                OnPropertyChanged(nameof(TargetValue));
                CompareLabels();
            }
            Selected = reviewPanel == 5 && HasCases ? Rows[caseIndex] : DefaultRow();
            if (reviewPanel is 5 or 6) { Panel = reviewPanel; }
            else if (Selected?.B != null) { Panel = 1; }
            if (skipped) Status = this["CaptureLimit"];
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
            mappings.Clear();
            cases = items ?? Array.Empty<VisionReplayCase>();
            references = cases.Select(x => x.Expectations().ToDictionary(item => item.Target,
                item => new ReferenceText(item.Value.ToString("R", CultureInfo.InvariantCulture),
                    item.Tolerance?.ToString("R", CultureInfo.InvariantCulture) ?? ""))).ToArray();
            targets = references.SelectMany(x => x.Keys).Distinct().ToArray();
            settings = first == null ? Array.Empty<VisionReplaySetting>() : VisionReplaySetting.Options(first);
            caseIndex = HasCases ? 0 : -1;
            settingIndex = secondSetting = 0;
            secondStart = secondEnd = "";
            secondIncrement = "1";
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
                double Number(string text) => double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double n)
                    && double.IsFinite(n) ? n : throw new InvalidDataException(this["SetInvalidValue"]);
                var all = references[i].Select(pair => new VisionReplayExpectation(pair.Key, Number(pair.Value.Value),
                    string.IsNullOrWhiteSpace(pair.Value.Tolerance) ? null : Number(pair.Value.Tolerance))).ToArray();
                if (all.Any(x => x.Tolerance < 0)) throw new InvalidDataException(this["SetInvalidValue"]);
                var main = all.FirstOrDefault();
                return new VisionReplayCase(item.Image, item.Expected, main?.Target, main?.Value)
                {
                    Tolerance = main?.Tolerance, Additional = all.Length > 1 ? all.Skip(1).ToArray() : null
                };
            }).ToArray();
            return VisionReplaySet.Create(first, saved);
        }

        private void CompareLabels()
        {
            Series = "";
            issues = Array.Empty<string>();
            try
            {
                var set = Snapshot();
                if (Rows.Count != cases.Length) { Comparison = this["SetOpened"]; return; }
                issues = set.Cases.Select((item, i) => ExceptionsFor(item, Rows[i])).ToArray();
                var score = new VisionReplayScore();
                for (int i = 0; i < cases.Length; i++) { score.Add(set.Cases[i], Rows[i].A); }
                var report = new List<string> { "A · " + SummaryText(score) };
                if (second != null)
                {
                    var changes = new List<string>();
                    var alternate = new VisionReplayScore();
                    for (int i = 0; i < cases.Length; i++)
                    {
                        var item = set.Cases[i];
                        var row = Rows[i];
                        if (row.Source != item.Image || row.B == null) throw new InvalidDataException(this["InvalidSet"]);
                        // A numeric reference is comparable only on the same named, typed step and unit.
                        var mapped = item.Expectations().Select(x => x with { Target = MapTarget(x.Target) })
                            .Where(x => x.Target != null).ToArray();
                        if (mapped.Length != item.Expectations().Count()) changes.Add($"{i + 1} · {row.Image} · " + this["TargetMismatch"]);
                        var primary = mapped.FirstOrDefault();
                        alternate.Add(new VisionReplayCase(row.Source, item.Expected, primary?.Target, primary?.Value)
                            { Tolerance = primary?.Tolerance, Additional = mapped.Skip(1).ToArray() }, row.B);
                        string transition = VisionReplayScore.Transition(item.Expected, row.A.Status, row.B.Status);
                        if (transition != "Unchanged")
                            changes.Add($"{i + 1} · {row.Image} · {row.Status} · " + this[transition]);
                    }
                    report.Add("B · " + SummaryText(alternate));
                    report.AddRange(changes);
                }
                Comparison = string.Join("\n", report);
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
                lines.Add(MetricLabel(target) + " · " + string.Format(this["MeanError"], stats.MeanAbsolute, target.Unit, stats.Count));
            }
            foreach (var (target, limits) in score.Limits)
                lines.Add(MetricLabel(target) + " · " + string.Format(this["OutsideTolerance"], limits.Outside, limits.Tested));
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
                FileStatus(this["SetSaved"], path);
                return;
            }
            var loaded = await Task.Run(() => VisionReplaySet.Open(path, first, token), token);
            token.ThrowIfCancellationRequested();
            paths = loaded.Cases.Select(x => x.Image.Path).ToArray();
            ClearRows();
            ResetCases(loaded.Cases);
            Panel = 5;
            FileStatus(this["SetOpened"], path);
        });

        internal Task BenchmarkAsync() => ExecuteAsync(async token =>
        {
            Series = "";
            var set = Snapshot();
            var (axis, otherAxis, repeats) = Axes();
            var setting = axis?.Setting;
            var progress = new Progress<(int Done, int Total)>(p =>
            {
                if (cancellation?.Token == token) { Status = $"{this["Running"]} · {p.Done} / {p.Total}"; }
            });
            var reports = await Task.Run(() => VisionReplayBenchmark.RunAsync(first, set, setting, axis?.Start ?? 0, axis?.End ?? 0, axis?.Increment ?? 1, repeats, token, progress, otherAxis), token);
            token.ThrowIfCancellationRequested();
            Combinations = reports.Select(report => report with
            {
                Value = setting == null ? this["OriginalOnly"] : $"{setting.Key} = {report.Value}"
            }).ToArray();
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
