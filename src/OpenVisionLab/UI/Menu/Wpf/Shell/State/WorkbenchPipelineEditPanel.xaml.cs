using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace OpenVisionLab
{
    public partial class WorkbenchPipelineEditPanel : UserControl
    {
        public WorkbenchPipelineEditPanel() => InitializeComponent();

        private void OnSettingsChoiceChanged(object sender, RoutedEventArgs e) =>
            System.Windows.Input.CommandManager.InvalidateRequerySuggested();

        private void OnStoredCheckpointSelected(object sender, SelectionChangedEventArgs e)
        {
            if (e.AddedItems.Count == 0) return;
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() => restoreStoredCheckpoint.BringIntoView()));
        }

        private void OnResetCheckpoints(object sender, RoutedEventArgs e)
        {
            if (DataContext is not OpenVisionWorkbenchPipelineViewModel pipeline
                || Window.GetWindow(this) is not Window owner) return;
            pipeline.EditHistory.ResetStored(() => MessageBox.Show(owner,
                OpenVisionLanguageService.T("Workbench.Edit.CheckpointResetConfirm"),
                OpenVisionLanguageService.T("Workbench.Edit.ResetStoredCheckpoints"),
                MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes);
        }

        private void OnDeleteBundle(object sender, RoutedEventArgs e)
        {
            if (sender is not FrameworkElement { DataContext: WorkbenchPartsViewModel parts }
                || Window.GetWindow(this) is not Window owner) return;
            parts.DeleteBundle(name => MessageBox.Show(owner,
                string.Format(CultureInfo.CurrentCulture, parts["Workbench.Edit.BundleDeleteConfirm"], name),
                parts["Workbench.Edit.BundleDelete"], MessageBoxButton.YesNo, MessageBoxImage.Warning,
                MessageBoxResult.No) == MessageBoxResult.Yes);
        }
    }
}
