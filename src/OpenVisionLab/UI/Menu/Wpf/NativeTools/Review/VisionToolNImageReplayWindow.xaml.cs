using System.ComponentModel;
using System.Windows;

namespace OpenVisionLab
{
    public partial class VisionToolNImageReplayWindow : Window
    {
        internal VisionToolNImageReplayWindow(VisionToolNImageReplayController controller)
        {
            InitializeComponent();
            DataContext = controller;
        }

        protected override void OnClosing(CancelEventArgs e)
        {
            base.OnClosing(e);
            if (DataContext is VisionToolNImageReplayController { Idle: false }) { e.Cancel = true; }
        }
    }
}
