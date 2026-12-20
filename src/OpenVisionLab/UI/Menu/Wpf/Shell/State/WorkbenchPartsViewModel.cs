using OpenVisionLab.Mvvm;
using OpenVisionLab.Vision2D.Pipeline;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Input;

namespace OpenVisionLab
{
    public sealed partial class WorkbenchPartsViewModel : ObservableObject
    {
        private readonly OpenVisionWorkbenchPipelineViewModel owner;
        private readonly HashSet<int> selection = new();
        private readonly HashSet<string> folded = new(StringComparer.OrdinalIgnoreCase);
        private VisionPipeline clipboard;
        private VisionPipelinePart pending;
        private PartInput[] translatedInputs;
        private long revision = -1;
        private int anchor = -1;
        private string groupName = string.Empty;
        private string message = string.Empty;
        private bool expanded;
        private bool libraryOpen;
        private string bundleName = string.Empty;
        private string bundleDescription = string.Empty;
        private string libraryMessage = string.Empty;
        private WorkbenchStepBundle selectedBundle;
        private string editBundleName = string.Empty;
        private string editBundleDescription = string.Empty;
        private string batchParameter;
        private string batchValue = string.Empty;
        private string batchMessage = string.Empty;

        internal WorkbenchPartsViewModel(OpenVisionWorkbenchPipelineViewModel owner)
        {
            this.owner = owner;
            SelectCommand = new RelayCommand<Tuple<object, bool, bool>>(Select, item => owner.CanEdit && !owner.IsRenaming && item?.Item1 is int);
            CopyCommand = new RelayCommand(Copy, CanCopy);
            PasteCommand = new RelayCommand(() => Prepare(clipboard), () => owner.CanEdit && clipboard != null);
            SaveCommand = new RelayCommand(Save, CanCopy);
            LoadCommand = new RelayCommand(Load, () => owner.CanEdit);
            GroupCommand = new RelayCommand(() => Group(false), CanCopy);
            UngroupCommand = new RelayCommand(() => Group(true), () => CanCopy() && Selected.Any(i => owner.Rows[i].PartGroup.Length > 0));
            FoldCommand = new RelayCommand<string>(Fold);
            InputChangedCommand = new RelayCommand(() =>
            {
                if (pending == null) return;
                message = InputMessage();
                OnPropertyChanged(nameof(Message));
            });
            AppendCommand = new RelayCommand(Append, () => owner.CanEdit && pending != null);
            CancelCommand = new RelayCommand(() => { pending = null; Report(string.Empty); });
            SaveBundleCommand = new RelayCommand(SaveBundle, () => CanCopy() && !string.IsNullOrWhiteSpace(BundleName));
            OpenBundleCommand = new RelayCommand(OpenBundle, CanManageBundle);
            UpdateBundleCommand = new RelayCommand(UpdateBundle, () => CanManageBundle() && WorkbenchStepBundle.IsValidName(EditBundleName.Trim()));
            ExportBundleCommand = new RelayCommand(ExportBundle, () => CanManageBundle() && PickOutput != null);
            ImportBundleCommand = new RelayCommand(ImportBundle, () => owner.CanEdit && PickInput != null);
            ConfigureSettingsCommands();
            ApplyBatchCommand = new RelayCommand(ApplyBatch, () => owner.CanEdit && !owner.IsRenaming
                && BatchParameters.Contains(BatchParameter, StringComparer.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(BatchValue));
        }

        internal Func<string> PickInput { get; set; }
        internal Func<string, string> PickOutput { get; set; }
        internal string BundleDirectory { get; set; }
        private string LibraryPath => BundleDirectory ?? Path.Combine(AppPathService.DataRootDirectory, "CONFIG", "StepBundles");
        public string this[string key] => OpenVisionLanguageService.T(key.StartsWith("Workbench.", StringComparison.Ordinal)
            ? key : "Workbench.Parts." + key);
        public string Caption => Format("Toggle", Selected.Length);
        public bool Expanded { get => expanded; set { if (SetProperty(ref expanded, value)) Refresh(); } }
        public string GroupName { get => groupName; set => SetProperty(ref groupName, value ?? string.Empty); }
        public bool HasPending => pending != null;
        public bool ShowTools => !HasPending;
        public string Message => message;
        public IReadOnlyList<PartInput> Inputs => pending == null ? null : translatedInputs;
        public ICommand SelectCommand { get; }
        public ICommand CopyCommand { get; }
        public ICommand PasteCommand { get; }
        public ICommand SaveCommand { get; }
        public ICommand LoadCommand { get; }
        public ICommand GroupCommand { get; }
        public ICommand UngroupCommand { get; }
        public ICommand FoldCommand { get; }
        public ICommand InputChangedCommand { get; }
        public ICommand AppendCommand { get; }
        public ICommand CancelCommand { get; }
        public bool LibraryOpen
        {
            get => libraryOpen;
            set
            {
                if (!SetProperty(ref libraryOpen, value) || !value) return;
                RefreshLibrary();
            }
        }
        public string BundleName { get => bundleName; set => SetProperty(ref bundleName, value ?? string.Empty); }
        public string BundleDescription { get => bundleDescription; set => SetProperty(ref bundleDescription, value ?? string.Empty); }
        public string LibraryMessage { get => libraryMessage; private set => SetProperty(ref libraryMessage, value); }
        public IReadOnlyList<WorkbenchStepBundle> Bundles { get; private set; } = Array.Empty<WorkbenchStepBundle>();
        public WorkbenchStepBundle SelectedBundle
        {
            get => selectedBundle;
            set
            {
                if (!SetProperty(ref selectedBundle, value)) return;
                EditBundleName = value?.Name ?? string.Empty;
                EditBundleDescription = value?.Description ?? string.Empty;
                OnPropertyChanged(nameof(CanDeleteBundle));
                CommandManager.InvalidateRequerySuggested();
            }
        }
        public string EditBundleName { get => editBundleName; set => SetProperty(ref editBundleName, value ?? string.Empty); }
        public string EditBundleDescription { get => editBundleDescription; set => SetProperty(ref editBundleDescription, value ?? string.Empty); }
        public bool CanDeleteBundle => CanManageBundle();
        public ICommand UpdateBundleCommand { get; }
        public ICommand ExportBundleCommand { get; }
        public ICommand ImportBundleCommand { get; }
        public ICommand SaveBundleCommand { get; }
        public ICommand OpenBundleCommand { get; }
        public IReadOnlyList<string> BatchParameters { get; private set; } = Array.Empty<string>();
        public string BatchParameter
        {
            get => batchParameter;
            set { if (SetProperty(ref batchParameter, value)) OnPropertyChanged(nameof(BatchCurrentValues)); }
        }
        public string BatchValue { get => batchValue; set => SetProperty(ref batchValue, value ?? string.Empty); }
        public string BatchMessage { get => batchMessage; private set => SetProperty(ref batchMessage, value); }
        public string BatchCurrentValues => string.IsNullOrEmpty(BatchParameter) ? string.Empty
            : string.Join(" · ", Selected.Select(i => owner.GetStep(i)).Where(step => step != null)
                .Select(step => VisionPipelineStepLinks.Read(step, BatchParameter)).Distinct());
        public ICommand ApplyBatchCommand { get; }

        private int[] Selected => selection.Count > 0 ? selection.OrderBy(i => i).ToArray()
            : owner.HasSelection ? new[] { owner.SelectedStepIndex } : Array.Empty<int>();

        private string Format(string key, int count) => string.Format(CultureInfo.CurrentCulture, this[key], count);
        private bool CanCopy() => owner.CanEdit && !owner.IsRenaming && Selected.Length > 0;

        internal void Reset(bool reload = false)
        {
            selection.Clear();
            anchor = -1;
            if (reload)
            {
                folded.Clear();
                pending = null;
                groupName = message = string.Empty;
            }
        }

        internal void Refresh()
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var parameters = owner.BatchParameterKeys(Selected);
            if (!BatchParameters.SequenceEqual(parameters, StringComparer.OrdinalIgnoreCase))
            {
                BatchParameters = parameters;
                if (!parameters.Contains(BatchParameter, StringComparer.OrdinalIgnoreCase)) BatchParameter = null;
            }
            RefreshSettings();
            foreach (var row in owner.Rows)
            {
                bool first = row.PartGroup.Length > 0 && seen.Add(row.PartGroup);
                bool marked = selection.Count > 0 ? selection.Contains(row.Index) : row.Index == owner.SelectedStepIndex;
                row.SetPartState(expanded && marked, first, folded.Contains(row.PartGroup));
            }
            OnPropertyChanged(string.Empty);
            CommandManager.InvalidateRequerySuggested();
        }

        private void Report(string value)
        {
            expanded = true;
            message = value;
            Refresh();
        }

        private void Select(Tuple<object, bool, bool> choice)
        {
            int index = (int)choice.Item1;
            if (!choice.Item2 && !choice.Item3)
            {
                Reset();
                owner.SelectStepCommand.Execute(index);
                Refresh();
                return;
            }

            if (anchor < 0) anchor = owner.HasSelection ? owner.SelectedStepIndex : index;
            if (choice.Item3)
            {
                if (!choice.Item2) selection.Clear();
                for (int i = Math.Min(anchor, index); i <= Math.Max(anchor, index); i++) selection.Add(i);
            }
            else
            {
                if (selection.Count == 0) selection.Add(anchor);
                if (!selection.Add(index)) selection.Remove(index);
                anchor = index;
            }
            Expanded = true;
            Refresh();
        }

        private void Fold(string group)
        {
            if (!folded.Add(group)) folded.Remove(group);
            Refresh();
        }

        private void Group(bool remove)
        {
            if (!owner.TryCommitPendingToolEdits()) return;
            string name = remove ? string.Empty : GroupName.Trim();
            if (!remove && name.Length == 0) { Report(this["BadName"]); return; }
            var draft = VisionPipelinePart.Group(owner.CopyWorkingPipeline(), Selected, name, owner.SelectedStepIndex);
            folded.Remove(name);
            owner.ApplyPart(draft, groupOnly: true);
            GroupName = string.Empty;
            Report(string.Empty);
        }

        private VisionPipeline Extract() => VisionPipelinePart.Extract(owner.CopyWorkingPipeline(), Selected);

        private void RefreshLibrary()
        {
            try
            {
                Bundles = WorkbenchStepBundle.ReadLibrary(LibraryPath);
                LibraryMessage = string.Empty;
                OnPropertyChanged(nameof(Bundles));
            }
            catch (Exception error) when (WorkbenchStepBundle.IsStorageError(error))
            {
                LibraryMessage = OpenVisionLanguageService.T("Workbench.Edit.LibraryError") + " " + error.GetBaseException().Message;
            }
        }

        private void SaveBundle()
        {
            if (!CanCopy() || !owner.TryCommitPendingToolEdits()) return;
            try
            {
                string name = BundleName.Trim();
                if (!WorkbenchStepBundle.Save(LibraryPath, name, BundleDescription.Trim(), Extract()))
                {
                    LibraryMessage = OpenVisionLanguageService.T("Workbench.Edit.BundleDuplicate");
                    return;
                }
                RefreshLibrary();
                SelectedBundle = Bundles.FirstOrDefault(item => item.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
                if (SelectedBundle != null) LibraryMessage = OpenVisionLanguageService.T("Workbench.Edit.BundleSaved");
            }
            catch (Exception error) when (WorkbenchStepBundle.IsStorageError(error))
            {
                LibraryMessage = OpenVisionLanguageService.T("Workbench.Edit.LibraryError") + " " + error.GetBaseException().Message;
            }
        }

        private bool CanManageBundle() => owner.CanEdit && SelectedBundle != null && Bundles.Contains(SelectedBundle);

        private void SelectBundle(string name)
        {
            RefreshLibrary();
            SelectedBundle = Bundles.FirstOrDefault(item => string.Equals(item.Name, name, StringComparison.OrdinalIgnoreCase));
        }

        private void UpdateBundle()
        {
            if (!CanManageBundle() || !WorkbenchStepBundle.IsValidName(EditBundleName.Trim())) return;
            try
            {
                string name = EditBundleName.Trim();
                if (!SelectedBundle.Update(LibraryPath, name, EditBundleDescription.Trim()))
                {
                    LibraryMessage = this["Workbench.Edit.BundleDuplicate"];
                    return;
                }
                SelectBundle(name);
                if (SelectedBundle != null) LibraryMessage = this["Workbench.Edit.BundleUpdated"];
            }
            catch (Exception error) when (WorkbenchStepBundle.IsStorageError(error))
            {
                ReportLibraryError(error);
            }
        }

        internal void DeleteBundle(Func<string, bool> confirm)
        {
            if (!CanManageBundle()) return;
            var bundle = SelectedBundle;
            if (confirm?.Invoke(bundle.Name) != true || !CanManageBundle() || bundle != SelectedBundle) return;
            try
            {
                bundle.Delete();
                SelectBundle(null);
                LibraryMessage = this["Workbench.Edit.BundleDeleted"];
            }
            catch (Exception error) when (WorkbenchStepBundle.IsStorageError(error))
            {
                ReportLibraryError(error);
            }
        }

        private void ExportBundle()
        {
            if (!CanManageBundle() || PickOutput == null) return;
            var bundle = SelectedBundle;
            string fileName = string.Concat(bundle.Name.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
            string destination = PickOutput(fileName + ".bundle.xml");
            if (string.IsNullOrWhiteSpace(destination) || !CanManageBundle() || bundle != SelectedBundle) return;
            try
            {
                string directory = Path.GetDirectoryName(Path.GetFullPath(destination));
                if (string.Equals(directory, Path.GetFullPath(LibraryPath), StringComparison.OrdinalIgnoreCase))
                {
                    LibraryMessage = this["Workbench.Edit.BundleExportLibrary"];
                    return;
                }
                bundle.Export(destination);
                LibraryMessage = this["Workbench.Edit.BundleExported"];
            }
            catch (Exception error) when (WorkbenchStepBundle.IsStorageError(error))
            {
                ReportLibraryError(error);
            }
        }

        private void ImportBundle()
        {
            if (!owner.CanEdit || PickInput == null) return;
            string source = PickInput();
            if (string.IsNullOrWhiteSpace(source) || !owner.CanEdit) return;
            try
            {
                var bundle = WorkbenchStepBundle.Read(source);
                if (!WorkbenchStepBundle.Save(LibraryPath, bundle.Name, bundle.Description, bundle.ReadPipeline()))
                {
                    LibraryMessage = this["Workbench.Edit.BundleDuplicate"];
                    return;
                }
                SelectBundle(bundle.Name);
                if (SelectedBundle != null) LibraryMessage = this["Workbench.Edit.BundleImported"];
            }
            catch (Exception error) when (WorkbenchStepBundle.IsStorageError(error))
            {
                ReportLibraryError(error);
            }
        }

        private void ReportLibraryError(Exception error) =>
            LibraryMessage = this["Workbench.Edit.LibraryError"] + " " + error.GetBaseException().Message;

        private void OpenBundle()
        {
            if (!owner.CanEdit || SelectedBundle == null) return;
            try
            {
                Prepare(SelectedBundle.ReadPipeline());
                LibraryMessage = pending == null ? string.Empty : pendingExternalReferences;
            }
            catch (Exception error) when (WorkbenchStepBundle.IsStorageError(error))
            {
                LibraryMessage = OpenVisionLanguageService.T("Workbench.Edit.LibraryError") + " " + error.GetBaseException().Message;
            }
        }

        private void ApplyBatch()
        {
            string result = owner.ApplyBatchParameter(Selected, BatchParameter, BatchValue.Trim());
            BatchMessage = result.Length == 0 ? OpenVisionLanguageService.T("Workbench.Edit.BatchApplied") : result;
        }

        private void Copy()
        {
            if (!owner.TryCommitPendingToolEdits()) return;
            clipboard = Extract();
            pending = null;
            Report(Format("Copied", clipboard.Steps.Count));
        }

        private void Save()
        {
            if (!owner.TryCommitPendingToolEdits()) return;
            string path = PickOutput?.Invoke("Part.pipeline.xml");
            if (string.IsNullOrWhiteSpace(path)) return;
            Report(VisionPipelineStorage.TrySaveToFile(path, Extract(), out string error) ? this["Saved"] : error);
        }

        private void Load()
        {
            string path = PickInput?.Invoke();
            if (string.IsNullOrWhiteSpace(path)) return;
            pending = null;
            try
            {
                if (VisionPipelineStorage.TryLoadFromFile(path, out var part, out _) && part.Steps.Count > 0
                    && part.Steps.All(s => s != null && !string.IsNullOrWhiteSpace(s.ToolType)))
                {
                    Prepare(part);
                    return;
                }
            }
            catch (Exception e) when (e is ArgumentException or IOException or UnauthorizedAccessException or InvalidOperationException)
            {
                Report(this["ReadError"] + " " + e.GetBaseException().Message);
                return;
            }
            Report(this["ReadError"]);
        }

        internal void RefreshLanguage()
        {
            settingsRevision = -1;
            translatedInputs = pending?.Inputs.ToArray();
            message = pending == null ? string.Empty : InputMessage();
        }

        private string pendingExternalReferences = string.Empty;
        private string InputMessage()
        {
            string instruction = pending.Inputs.Any(input => string.IsNullOrWhiteSpace(input.Selected))
                ? this["Missing"] : Format("Review", pending.Count);
            return pendingExternalReferences.Length == 0 ? instruction : instruction + Environment.NewLine + pendingExternalReferences;
        }

        private void Prepare(VisionPipeline part)
        {
            if (part == null || !owner.TryCommitPendingToolEdits()) return;
            pending = new VisionPipelinePart(part, owner.CopyWorkingPipeline(), owner.PartLayers());
            string[] references = part.Steps.SelectMany(step => step.Parameters).Where(parameter =>
                    (VisionPipelineStorage.IsReferencePath(parameter.Key) || VisionPipelineStorage.IsTemplatePath(parameter.Key))
                    && !string.IsNullOrWhiteSpace(parameter.Value))
                .Select(parameter => parameter.Value).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            pendingExternalReferences = references.Length == 0 ? string.Empty
                : OpenVisionLanguageService.T("Workbench.Edit.BundleReferences") + Environment.NewLine + string.Join(Environment.NewLine, references);
            revision = owner.RecipeRevision;
            RefreshLanguage();
            Report(message);
        }

        private void Append()
        {
            if (pending == null || !owner.TryCommitPendingToolEdits()) return;
            if (revision != owner.RecipeRevision) { pending = null; Report(this["Stale"]); return; }
            var edit = pending.Append(owner.CopyWorkingPipeline(), owner.PartLayers());
            if (edit.Error.Length > 0) { Report(edit.Error); return; }
            int count = pending.Count;
            pending = null;
            owner.ApplyPart(edit, groupOnly: false);
            Report(Format("Added", count));
        }
    }
}
