using OpenVisionLab.Mvvm;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;

namespace OpenVisionLab
{
    // Store stable command IDs. Never retain a localized tile after the catalog is rebuilt.
    public sealed class WorkbenchToolPalette : ObservableObject
    {
        private const int RecentLimit = 6;
        private readonly OpenVisionShellPreviewViewModel catalog;
        private readonly Action save;
        private readonly Func<bool> canPreview;
        private readonly Action previewChanged;
        private readonly ICommand learnCommand;
        private readonly Func<OpenVisionShellNavItem, OpenVisionStepPreview> currentToolPreview;
        private readonly List<string> favorites;
        private readonly List<string> recent;
        private string tab = "All";
        private string previewId;

        internal WorkbenchToolPalette(OpenVisionShellPreviewViewModel catalog, SystemStateConfig preferences, Action save,
            Func<bool> canPreview, Action previewChanged, ICommand learnCommand,
            Func<OpenVisionShellNavItem, OpenVisionStepPreview> currentToolPreview)
        {
            this.catalog = catalog;
            this.save = save;
            this.canPreview = canPreview;
            this.previewChanged = previewChanged;
            this.learnCommand = learnCommand;
            this.currentToolPreview = currentToolPreview;
            var ids = Items().ToDictionary(item => item.CommandId, StringComparer.OrdinalIgnoreCase);
            List<string> Restore(string[] values, int limit) => (values ?? Array.Empty<string>())
                .Select(text => text?.Trim() ?? string.Empty).Where(ids.ContainsKey)
                .Select(id => ids[id].CommandId).Distinct().Take(limit).ToList();

            favorites = Restore(preferences.WorkbenchFavoriteTools, ids.Count);
            recent = Restore(preferences.WorkbenchRecentTools, RecentLimit);
            ToggleFavoriteCommand = new RelayCommand<OpenVisionShellNavItem>(ToggleFavorite);
            ClearRecentCommand = new RelayCommand(ClearRecent, () => recent.Count > 0);
            SelectTabCommand = new RelayCommand<string>(SelectTab);
            PreviewToolCommand = new RelayCommand<OpenVisionShellNavItem>(item => SetPreview(item.CommandId),
                item => item != null && Items().Contains(item) && canPreview());
            ClosePreviewCommand = new RelayCommand(ClosePreview, () => IsPreviewOpen);
            LearnPreviewCommand = new RelayCommand(LearnPreview, () => learnCommand?.CanExecute(PreviewItem) == true);
            Refresh();
        }

        public string[] Favorites => favorites.ToArray();
        public string[] Recent => recent.ToArray();
        public string Tab => tab;
        public bool ShowClearRecent => tab == "Recent" && recent.Count > 0;
        public IReadOnlyList<OpenVisionShellNavGroup> Groups { get; private set; }
        public string EmptyText { get; private set; }
        public ICommand ToggleFavoriteCommand { get; }
        public ICommand ClearRecentCommand { get; }
        public ICommand SelectTabCommand { get; }
        public ICommand PreviewToolCommand { get; }
        public ICommand ClosePreviewCommand { get; }
        public ICommand LearnPreviewCommand { get; }
        public bool IsPreviewOpen => previewId != null;
        private OpenVisionShellNavItem PreviewItem => IsPreviewOpen ? Items().FirstOrDefault(item => item.CommandId == previewId) : null;
        public WorkbenchToolHelp Preview { get; private set; }
        public string this[string key] => OpenVisionLanguageService.T(key);

        private void SetPreview(string id)
        {
            previewId = id;
            RefreshPreview();
            OnPropertyChanged(nameof(IsPreviewOpen));
            previewChanged();
            CommandManager.InvalidateRequerySuggested();
        }

        internal void ClosePreview()
        {
            if (IsPreviewOpen) SetPreview(null);
        }

        internal void RefreshPreview()
        {
            var item = PreviewItem;
            Preview = item == null ? null : new WorkbenchToolHelp(item, currentToolPreview(item));
            OnPropertyChanged(nameof(Preview));
        }

        private void LearnPreview()
        {
            OpenVisionShellNavItem item = PreviewItem;
            if (learnCommand?.CanExecute(item) != true) return;
            SetPreview(null);
            learnCommand.Execute(item);
        }

        internal void RefreshPreviewLanguage()
        {
            OnPropertyChanged("Item[]");
            if (IsPreviewOpen) RefreshPreview();
        }

        private IEnumerable<OpenVisionShellNavItem> Items() =>
            catalog?.WorkbenchToolGroups.SelectMany(group => group.Items) ?? Enumerable.Empty<OpenVisionShellNavItem>();

        private void SelectTab(string value)
        {
            if (value is not ("All" or "Favorites" or "Recent") || tab == value) return;
            tab = value;
            Refresh();
        }

        private void ToggleFavorite(OpenVisionShellNavItem item)
        {
            if (item == null || !Items().Contains(item)) return;
            if (!favorites.Remove(item.CommandId)) favorites.Add(item.CommandId);
            item.IsFavorite = favorites.Contains(item.CommandId);
            if (tab == "Favorites") Refresh();
            save();
        }

        internal void Used(OpenVisionShellNavItem item)
        {
            if (item == null || !Items().Contains(item) || recent.FirstOrDefault() == item.CommandId) return;
            recent.Remove(item.CommandId);
            recent.Insert(0, item.CommandId);
            if (recent.Count > RecentLimit) recent.RemoveAt(RecentLimit);
            if (tab == "Recent") Refresh();
            save();
        }

        private void ClearRecent()
        {
            if (recent.Count == 0) return;
            recent.Clear();
            Refresh();
            save();
        }

        internal void ResetView()
        {
            if (!string.IsNullOrEmpty(catalog?.ToolSearchText)) catalog.ToolSearchText = string.Empty;
            SelectTab("All");
        }

        internal void Refresh()
        {
            var all = catalog?.WorkbenchToolGroups ?? Array.Empty<OpenVisionShellNavGroup>();
            var items = all.SelectMany(group => group.Items).ToDictionary(item => item.CommandId);
            foreach (var item in items.Values) item.IsFavorite = favorites.Contains(item.CommandId);
            if (tab == "All") Groups = all;
            else
            {
                var selected = (tab == "Favorites" ? favorites : recent)
                    .Where(id => items.ContainsKey(id) && items[id].IsVisible).Select(id => items[id]).ToArray();
                Groups = selected.Length == 0 ? Array.Empty<OpenVisionShellNavGroup>() :
                    new[] { new OpenVisionShellNavGroup(OpenVisionLanguageService.T("Workbench.Palette." + tab), selected) };
            }
            EmptyText = Groups.Any(group => group.VisibleItemCount != 0) ? string.Empty :
                OpenVisionLanguageService.T(catalog?.IsToolSearchActive == true || tab == "All"
                    ? "Workbench.Tools.NoMatch" : "Workbench.Palette.Empty" + tab);
            OnPropertyChanged(nameof(Groups));
            OnPropertyChanged(nameof(Tab));
            OnPropertyChanged(nameof(ShowClearRecent));
            OnPropertyChanged(nameof(EmptyText));
        }
    }
}
