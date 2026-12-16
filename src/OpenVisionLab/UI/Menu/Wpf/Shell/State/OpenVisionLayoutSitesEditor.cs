using OpenVisionLab.Mvvm;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;

namespace OpenVisionLab
{
    internal sealed class OpenVisionLayoutSitesEditor : ObservableObject
    {
        private readonly OpenVisionWorkbenchToolViewModel owner;
        private readonly Action<string> apply;
        private string source;
        private string sites;

        internal OpenVisionLayoutSitesEditor(OpenVisionWorkbenchToolViewModel owner, Action<string> apply)
        {
            this.owner = owner;
            this.apply = apply;
            EditCommand = new RelayCommand<string>(Edit, CanEdit);
        }

        public bool Visible => source != null;
        public string Error { get; private set; } = string.Empty;
        public int SelectedIndex { get; set; } = -1;
        public IReadOnlyList<string> Entries { get; private set; } = Array.Empty<string>();
        public ICommand EditCommand { get; }

        internal void Refresh((string Source, string Sites)? input)
        {
            if (source == input?.Source && sites == input?.Sites) { return; }
            source = input?.Source;
            sites = input?.Sites;
            int selection = SelectedIndex;
            Entries = Values().Select((pair, i) => $"Site{i + 1} · {pair}").ToArray();
            Error = string.Empty;
            OnPropertyChanged(nameof(Entries));
            SelectedIndex = Entries.Count == 0 ? -1 : Math.Clamp(selection, 0, Entries.Count - 1);
            OnPropertyChanged(string.Empty);
            CommandManager.InvalidateRequerySuggested();
        }

        private List<string> Values() => string.IsNullOrWhiteSpace(sites) ? new List<string>() : sites.Split(';').ToList();

        private bool CanEdit(string action) => Visible && owner.CanEditParameters && (action switch
        {
            "AddPoint" => source.Length > 0,
            "MoveUp" => SelectedIndex > 0,
            "MoveDown" => SelectedIndex >= 0 && SelectedIndex < Entries.Count - 1,
            "RemovePoint" => SelectedIndex >= 0,
            _ => false
        });

        private void Edit(string action)
        {
            if (!CanEdit(action)) { return; }
            var entries = Values();
            int index = SelectedIndex;
            if (action == "AddPoint")
            {
                var point = owner.SelectedDetection?.Invoke(source);
                if (!point.HasValue || !double.IsFinite(point.Value.X) || !double.IsFinite(point.Value.Y))
                {
                    Error = owner["Workbench.GeometryMeasure.NoPoint"];
                    OnPropertyChanged(nameof(Error));
                    return;
                }
                index = entries.Count;
                entries.Add(FormattableString.Invariant($"{point.Value.X:R},{point.Value.Y:R}"));
            }
            else if (action == "RemovePoint")
            {
                entries.RemoveAt(index);
            }
            else
            {
                int next = index + (action == "MoveUp" ? -1 : 1);
                (entries[index], entries[next]) = (entries[next], entries[index]);
                index = next;
            }
            SelectedIndex = index;
            apply(string.Join(";", entries));
        }
    }
}
