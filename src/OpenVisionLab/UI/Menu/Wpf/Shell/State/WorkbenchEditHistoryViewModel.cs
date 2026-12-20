using OpenVisionLab.Mvvm;
using OpenVisionLab.Vision2D.Pipeline;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Input;
using System.Xml.Linq;

namespace OpenVisionLab
{
    public sealed class WorkbenchEditHistoryViewModel : ObservableObject
    {
        private readonly OpenVisionWorkbenchPipelineViewModel owner;
        private WorkbenchEditCheckpoint[] entries;
        private WorkbenchEditCheckpoint selected;
        private bool expanded;
        private WorkbenchStoredEditCheckpoint storedSelection;
        private bool hasStoredChanges;
        private string storedMessage = string.Empty;

        internal WorkbenchEditHistoryViewModel(OpenVisionWorkbenchPipelineViewModel owner)
        {
            this.owner = owner;
            RestoreCommand = new RelayCommand(() => owner.RestoreEditCheckpoint(Selected),
                () => owner.CanEdit && Selected != null);
            SaveStoredCommand = new RelayCommand(SaveStored, () => owner.CanEdit && owner.EditCheckpointScope != null);
            RestoreStoredCommand = new RelayCommand(RestoreStored, () => owner.CanEdit && hasStoredChanges
                && StoredSelection?.Baseline == owner.EditCheckpointBaseline);
        }

        public bool Expanded
        {
            get => expanded;
            set
            {
                if (!SetProperty(ref expanded, value)) return;
                OnPropertyChanged(nameof(Entries));
                if (value) RefreshStored();
            }
        }
        public IReadOnlyList<WorkbenchEditCheckpoint> Entries => !Expanded ? Array.Empty<WorkbenchEditCheckpoint>()
            : entries ??= owner.BuildEditHistory().ToArray();
        public WorkbenchEditCheckpoint Selected { get => selected; set => SetProperty(ref selected, value); }
        public ICommand RestoreCommand { get; }
        public ICommand SaveStoredCommand { get; }
        public ICommand RestoreStoredCommand { get; }
        public IReadOnlyList<WorkbenchStoredEditCheckpoint> StoredEntries { get; private set; } = Array.Empty<WorkbenchStoredEditCheckpoint>();
        public WorkbenchStoredEditCheckpoint StoredSelection
        {
            get => storedSelection;
            set
            {
                if (!SetProperty(ref storedSelection, value)) return;
                StoredMessage = value == null || value.Baseline == owner.EditCheckpointBaseline
                    ? string.Empty : Text("CheckpointStale");
                RefreshStoredComparison();
            }
        }
        public string StoredComparison { get; private set; } = string.Empty;
        public string StoredMessage { get => storedMessage; private set => SetProperty(ref storedMessage, value); }
        public bool HasStoredEntries => StoredEntries.Count > 0;
        internal string CheckpointDirectory { get; set; }
        private string Root => CheckpointDirectory ?? Path.Combine(AppPathService.DataRootDirectory, "CONFIG", "EditCheckpoints");
        private static string Text(string key) => OpenVisionLanguageService.T("Workbench.Edit." + key);

        private void SaveStored()
        {
            if (!owner.CanEdit || !owner.TryCommitPendingToolEdits()) return;
            string scope = owner.EditCheckpointScope;
            try
            {
                if (!owner.IsEditCheckpointBaseCurrent(scope))
                {
                    StoredMessage = Text("CheckpointStale");
                    return;
                }
                var draft = owner.CopyWorkingPipeline();
                var validation = VisionPipelineStepEditService.Validate(draft, owner.PartLayers());
                if (!validation.Success && draft.Steps.Count != 0)
                {
                    StoredMessage = validation.Errors[0];
                    return;
                }
                string folder = WorkbenchStoredEditCheckpoint.ScopeFolder(Root, scope);
                Guid id = WorkbenchStoredEditCheckpoint.Save(folder, scope, owner.EditCheckpointBaseline, draft);
                if (RefreshStored(id)) StoredMessage = Text("CheckpointSaved");
            }
            catch (Exception error) when (WorkbenchStepBundle.IsStorageError(error))
            {
                ReportError(error);
            }
        }

        private void RestoreStored()
        {
            var selectedCheckpoint = StoredSelection;
            if (!owner.CanEdit || selectedCheckpoint == null) return;
            string scope = owner.EditCheckpointScope;
            if (selectedCheckpoint.Baseline != owner.EditCheckpointBaseline)
            {
                StoredMessage = Text("CheckpointStale");
                return;
            }
            if (!hasStoredChanges) return;
            long revision = owner.RecipeRevision;
            if (!owner.TryCommitPendingToolEdits()) return;
            if (revision != owner.RecipeRevision || !ReferenceEquals(selectedCheckpoint, StoredSelection))
            {
                RefreshStoredComparison();
                StoredMessage = Text("CheckpointComparisonUpdated");
                return;
            }
            try
            {
                if (!owner.IsEditCheckpointBaseCurrent(scope))
                {
                    StoredMessage = Text("CheckpointStale");
                    return;
                }
                string folder = WorkbenchStoredEditCheckpoint.ScopeFolder(Root, scope);
                var current = WorkbenchStoredEditCheckpoint.ReadFile(WorkbenchStoredEditCheckpoint.FilePath(folder, selectedCheckpoint.Id), scope);
                if (current.Baseline != selectedCheckpoint.Baseline || !XNode.DeepEquals(current.Definition, selectedCheckpoint.Definition))
                {
                    StoredMessage = Text("CheckpointStale");
                    return;
                }
                string error = owner.RestoreStoredEditCheckpoint(current.ReadPipeline());
                StoredMessage = error.Length == 0 ? Text("CheckpointRestored") : error;
            }
            catch (Exception error) when (WorkbenchStepBundle.IsStorageError(error))
            {
                ReportError(error);
            }
        }

        internal void ResetStored(Func<bool> confirm)
        {
            if (!owner.CanEdit || !HasStoredEntries) return;
            string scope = owner.EditCheckpointScope;
            if (scope == null || confirm?.Invoke() != true || !owner.CanEdit
                || !string.Equals(scope, owner.EditCheckpointScope, StringComparison.OrdinalIgnoreCase)) return;
            try
            {
                string folder = WorkbenchStoredEditCheckpoint.ScopeFolder(Root, scope);
                foreach (var item in WorkbenchStoredEditCheckpoint.Read(folder, scope))
                    File.Delete(WorkbenchStoredEditCheckpoint.FilePath(folder, item.Id));
                if (RefreshStored()) StoredMessage = Text("CheckpointResetDone");
            }
            catch (Exception error) when (WorkbenchStepBundle.IsStorageError(error))
            {
                RefreshStored();
                ReportError(error);
            }
        }

        internal bool RefreshStored(Guid? selectedId = null)
        {
            try
            {
                string scope = owner.EditCheckpointScope;
                StoredEntries = scope == null ? Array.Empty<WorkbenchStoredEditCheckpoint>()
                    : WorkbenchStoredEditCheckpoint.Read(WorkbenchStoredEditCheckpoint.ScopeFolder(Root, scope), scope);
                var previousId = selectedId ?? StoredSelection?.Id;
                var selection = StoredEntries.FirstOrDefault(item => item.Id == previousId);
                OnPropertyChanged(nameof(StoredEntries));
                OnPropertyChanged(nameof(HasStoredEntries));
                StoredSelection = selection;
                return true;
            }
            catch (Exception error) when (WorkbenchStepBundle.IsStorageError(error))
            {
                StoredEntries = Array.Empty<WorkbenchStoredEditCheckpoint>();
                OnPropertyChanged(nameof(StoredEntries));
                OnPropertyChanged(nameof(HasStoredEntries));
                StoredSelection = null;
                ReportError(error);
                return false;
            }
        }

        private void RefreshStoredComparison()
        {
            string[] changes = StoredSelection == null ? Array.Empty<string>() : WorkbenchEditCheckpoint.CompareStored(
                owner.CopyWorkingPipeline(), StoredSelection.Definition).ToArray();
            hasStoredChanges = changes.Length > 0;
            StoredComparison = StoredSelection == null ? string.Empty
                : hasStoredChanges ? Text("CheckpointCompare") + Environment.NewLine + string.Join(Environment.NewLine, changes)
                : Text("CheckpointNoDifference");
            OnPropertyChanged(nameof(StoredComparison));
            CommandManager.InvalidateRequerySuggested();
        }

        private void ReportError(Exception error) => StoredMessage = Text("CheckpointStorageError") + " " + error.GetBaseException().Message;

        internal void Invalidate() => entries = null;

        internal void Reset()
        {
            Invalidate();
            selected = null;
            StoredSelection = null;
            StoredMessage = string.Empty;
            if (Expanded) RefreshStored();
        }

        internal void Refresh()
        {
            if (entries != null || !Expanded) return;
            var previous = selected;
            var current = Entries.FirstOrDefault(entry => ReferenceEquals(entry.Pipeline, previous?.Pipeline));
            OnPropertyChanged(nameof(Entries));
            Selected = current;
            RefreshStoredComparison();
        }
    }

    public sealed class WorkbenchEditCheckpoint
    {
        private readonly VisionPipeline before;
        private readonly Guid[] beforeIds;
        private readonly VisionPipeline after;
        private readonly Guid[] afterIds;
        private string details;

        internal WorkbenchEditCheckpoint(VisionPipeline pipeline, int distance, bool isRedo,
            VisionPipeline before, Guid[] beforeIds, VisionPipeline after, Guid[] afterIds)
        {
            Pipeline = pipeline;
            Distance = distance;
            IsRedo = isRedo;
            this.before = before;
            this.beforeIds = beforeIds;
            this.after = after;
            this.afterIds = afterIds;
        }

        internal VisionPipeline Pipeline { get; }
        internal int Distance { get; }
        internal bool IsRedo { get; }
        public string Label => string.Format(CultureInfo.CurrentCulture,
            OpenVisionLanguageService.T(IsRedo ? "Workbench.Edit.HistoryAfter" : "Workbench.Edit.HistoryBefore"), Distance);
        public string Details => details ??= string.Join(Environment.NewLine, Describe());

        private IEnumerable<string> Describe()
        {
            var oldFields = ReadFields(before);
            var newFields = ReadFields(after);
            string order = OpenVisionLanguageService.T("Workbench.Edit.StepPosition");
            foreach (Guid id in afterIds.Concat(beforeIds).Distinct())
            {
                int oldIndex = Array.IndexOf(beforeIds, id);
                int newIndex = Array.IndexOf(afterIds, id);
                string name = newIndex >= 0 ? after.Steps[newIndex].Name : before.Steps[oldIndex].Name;
                if (oldIndex != newIndex)
                    yield return $"{name} · {order} · {Position(oldIndex)} → {Position(newIndex)}";
                if (oldIndex < 0 || newIndex < 0) continue;

                foreach (string change in CompareFields(name, oldFields[oldIndex], newFields[newIndex]))
                    yield return change;
            }
        }

        private static string Position(int index) => index < 0 ? "—" : (index + 1).ToString("00", CultureInfo.CurrentCulture);

        internal static IEnumerable<string> CompareStored(VisionPipeline working, XElement checkpoint)
        {
            using var xml = new MemoryStream(VisionPipelineExecutionPlan.SerializePipeline(working));
            var before = XDocument.Load(xml).Root;
            if (XNode.DeepEquals(before, checkpoint)) yield break;
            var oldFields = ReadFields(before);
            var newFields = ReadFields(checkpoint);
            var pairs = Enumerable.Repeat(-1, oldFields.Length).ToArray();
            var used = new HashSet<int>();

            // Saved checkpoints have no step IDs. Match unique names first and unique tool/output pairs for renames.
            static string Name(Dictionary<string, string> step) => step.GetValueOrDefault("Name");
            static string Output(Dictionary<string, string> step) =>
                string.IsNullOrWhiteSpace(step.GetValueOrDefault("OutputLayer")) ? null
                : step.GetValueOrDefault("ToolType") + "\u001f" + step["OutputLayer"];

            foreach (var identity in new Func<Dictionary<string, string>, string>[] { Name, Output })
            {
                var uniqueBefore = UniqueSteps(oldFields, identity);
                var uniqueAfter = UniqueSteps(newFields, identity);
                foreach (var pair in uniqueBefore)
                    if (pairs[pair.Value] < 0 && uniqueAfter.TryGetValue(pair.Key, out int index) && used.Add(index))
                        pairs[pair.Value] = index;
            }

            for (int i = 0; i < Math.Min(oldFields.Length, newFields.Length); i++)
                if (pairs[i] < 0 && !used.Contains(i) && !CompareFields(string.Empty, oldFields[i], newFields[i]).Any())
                {
                    pairs[i] = i;
                    used.Add(i);
                }

            string order = OpenVisionLanguageService.T("Workbench.Edit.StepPosition");
            string removed = OpenVisionLanguageService.T("Workbench.Edit.CheckpointStepRemoved");
            string added = OpenVisionLanguageService.T("Workbench.Edit.CheckpointStepAdded");
            for (int i = 0; i < oldFields.Length; i++)
            {
                int target = pairs[i];
                string name = Position(i) + " " + Name(oldFields[i]);
                if (target < 0)
                {
                    yield return $"{name} · {removed}";
                    continue;
                }

                if (i != target) yield return $"{name} · {order} · {Position(i)} → {Position(target)}";
                foreach (string change in CompareFields(name, oldFields[i], newFields[target]))
                    yield return change;
            }

            for (int i = 0; i < newFields.Length; i++)
                if (!used.Contains(i)) yield return $"{Position(i)} {Name(newFields[i])} · {added}";

            foreach (string field in new[] { "Name", "schemaVersion" })
            {
                string oldValue = (string)before.Element(field) ?? (string)before.Attribute(field);
                string newValue = (string)checkpoint.Element(field) ?? (string)checkpoint.Attribute(field);
                if (oldValue != newValue)
                    yield return $"{field} · {oldValue ?? "—"} → {newValue ?? "—"}";
            }
        }

        private static Dictionary<string, int> UniqueSteps(Dictionary<string, string>[] steps, Func<Dictionary<string, string>, string> identity)
            => steps.Select((step, index) => (Key: identity(step), Index: index))
                .Where(item => !string.IsNullOrWhiteSpace(item.Key))
                .GroupBy(item => item.Key, StringComparer.OrdinalIgnoreCase)
                .Where(group => group.Count() == 1)
                .ToDictionary(group => group.Key, group => group.Single().Index, StringComparer.OrdinalIgnoreCase);

        private const string ParameterPrefix = "Parameters/";

        private static IEnumerable<string> CompareFields(string name, Dictionary<string, string> before, Dictionary<string, string> after)
        {
            foreach (string key in before.Keys.Concat(after.Keys).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                before.TryGetValue(key, out string oldValue);
                after.TryGetValue(key, out string newValue);
                string label = key.StartsWith(ParameterPrefix, StringComparison.Ordinal) ? key.Substring(ParameterPrefix.Length) : key;
                if (oldValue != newValue) yield return $"{name} · {label} · {oldValue ?? "—"} → {newValue ?? "—"}";
            }
        }

        private static Dictionary<string, string>[] ReadFields(VisionPipeline pipeline)
        {
            using var xml = new MemoryStream(VisionPipelineExecutionPlan.SerializePipeline(pipeline));
            return ReadFields(XDocument.Load(xml).Root);
        }

        private static Dictionary<string, string>[] ReadFields(XElement pipeline)
        {
            return pipeline.Element("Steps")?.Elements("Step").Select(step =>
            {
                var fields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (var field in step.Elements().Where(element => element.Name.LocalName != "Parameters"))
                    fields[field.Name.LocalName] = field.HasElements ? field.ToString(SaveOptions.DisableFormatting) : field.Value;
                foreach (var parameter in step.Element("Parameters")?.Elements("Parameter") ?? Enumerable.Empty<XElement>())
                    if (parameter.Element("Key")?.Value is string key)
                        fields[ParameterPrefix + key] = parameter.Element("Value")?.Value ?? string.Empty;
                return fields;
            }).ToArray() ?? Array.Empty<Dictionary<string, string>>();
        }
    }
}
