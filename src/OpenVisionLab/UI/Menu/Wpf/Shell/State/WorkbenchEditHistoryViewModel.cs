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
        private string storedMessage = string.Empty;

        internal WorkbenchEditHistoryViewModel(OpenVisionWorkbenchPipelineViewModel owner)
        {
            this.owner = owner;
            RestoreCommand = new RelayCommand(() => owner.RestoreEditCheckpoint(Selected),
                () => owner.CanEdit && Selected != null);
            SaveStoredCommand = new RelayCommand(SaveStored, () => owner.CanEdit && owner.EditCheckpointScope != null);
            RestoreStoredCommand = new RelayCommand(RestoreStored, () => owner.CanEdit && StoredSelection != null);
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
                CommandManager.InvalidateRequerySuggested();
            }
        }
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
            if (!owner.CanEdit || StoredSelection == null || !owner.TryCommitPendingToolEdits()) return;
            string scope = owner.EditCheckpointScope;
            try
            {
                if (!owner.IsEditCheckpointBaseCurrent(scope) || StoredSelection.Baseline != owner.EditCheckpointBaseline)
                {
                    StoredMessage = Text("CheckpointStale");
                    return;
                }
                string folder = WorkbenchStoredEditCheckpoint.ScopeFolder(Root, scope);
                var current = WorkbenchStoredEditCheckpoint.ReadFile(WorkbenchStoredEditCheckpoint.FilePath(folder, StoredSelection.Id), scope);
                if (current.Baseline != StoredSelection.Baseline || !XNode.DeepEquals(current.Definition, StoredSelection.Definition))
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

                Dictionary<string, string> oldStep = oldFields[oldIndex];
                Dictionary<string, string> newStep = newFields[newIndex];
                foreach (string key in oldStep.Keys.Concat(newStep.Keys).Distinct(StringComparer.OrdinalIgnoreCase))
                {
                    oldStep.TryGetValue(key, out string oldValue);
                    newStep.TryGetValue(key, out string newValue);
                    if (oldValue != newValue) yield return $"{name} · {key} · {oldValue ?? "—"} → {newValue ?? "—"}";
                }
            }
        }

        private static string Position(int index) => index < 0 ? "—" : (index + 1).ToString("00", CultureInfo.CurrentCulture);

        private static Dictionary<string, string>[] ReadFields(VisionPipeline pipeline)
        {
            using var xml = new MemoryStream(VisionPipelineExecutionPlan.SerializePipeline(pipeline));
            return XDocument.Load(xml).Root.Element("Steps")?.Elements("Step").Select(step =>
            {
                var fields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (var field in step.Elements().Where(element => element.Name.LocalName != "Parameters"))
                    fields[field.Name.LocalName] = field.HasElements ? field.ToString(SaveOptions.DisableFormatting) : field.Value;
                foreach (var parameter in step.Element("Parameters")?.Elements("Parameter") ?? Enumerable.Empty<XElement>())
                    if (parameter.Element("Key")?.Value is string key)
                        fields[key] = parameter.Element("Value")?.Value ?? string.Empty;
                return fields;
            }).ToArray() ?? Array.Empty<Dictionary<string, string>>();
        }
    }
}
