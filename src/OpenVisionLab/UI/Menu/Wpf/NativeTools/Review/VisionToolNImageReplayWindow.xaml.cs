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
            foreach (var column in ComparisonGrid.Columns)
            {
                if (column.Header is System.Windows.Controls.TextBlock { Tag: string key } header)
                    header.SetBinding(System.Windows.Controls.TextBlock.TextProperty,
                        new System.Windows.Data.Binding("[" + key + "]") { Source = controller });
            }
        }

        protected override void OnClosing(CancelEventArgs e)
        {
            base.OnClosing(e);
            if (DataContext is VisionToolNImageReplayController { Idle: false }) { e.Cancel = true; }
        }
    }
}
