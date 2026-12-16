using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace OpenVisionLab
{
    public partial class WorkbenchToolHelpView : UserControl
    {
        private IInputElement previousFocus;

        public WorkbenchToolHelpView() => InitializeComponent();

        private void OnVisibilityChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (IsVisible)
            {
                previousFocus = Keyboard.FocusedElement;
                Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() =>
                {
                    if (IsVisible) close.Focus();
                }));
            }
            else if (previousFocus is UIElement element)
            {
                previousFocus = null;
                Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() =>
                {
                    if (!IsVisible && element.IsVisible && element.IsEnabled) element.Focus();
                }));
            }
        }

        private void OnPreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape && DataContext is WorkbenchToolPalette palette && palette.ClosePreviewCommand.CanExecute(null))
            {
                palette.ClosePreviewCommand.Execute(null);
                e.Handled = true;
            }
        }
    }
}
