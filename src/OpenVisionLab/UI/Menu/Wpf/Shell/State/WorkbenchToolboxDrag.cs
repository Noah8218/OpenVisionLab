using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;

namespace OpenVisionLab
{
    public static class WorkbenchToolboxDrag
    {
        private const string ToolData = "OpenVisionLab.WorkbenchTool";

        public static readonly DependencyProperty IsSourceProperty = DependencyProperty.RegisterAttached("IsSource",
            typeof(bool), typeof(WorkbenchToolboxDrag), new PropertyMetadata(false, OnIsSourceChanged));

        private static readonly DependencyProperty MarkerProperty = DependencyProperty.RegisterAttached("Marker",
            typeof(InsertionMarker), typeof(WorkbenchToolboxDrag));

        public static void SetIsSource(DependencyObject element, bool value) => element.SetValue(IsSourceProperty, value);
        public static bool GetIsSource(DependencyObject element) => (bool)element.GetValue(IsSourceProperty);

        private static void OnIsSourceChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
        {
            if (sender is not ItemsControl source) return;
            var gesture = new DragGesture(source);
            if (args.NewValue is true) gesture.Attach();
        }

        internal static bool DragOver(ListBox steps, DragEventArgs args)
        {
            if (args.Data.GetData(ToolData) is not ToolDrop drag) return false;
            if (steps.IsEnabled && AdornerLayer.GetAdornerLayer(steps) is { } layer)
            {
                if (drag.MarkedList != null && drag.MarkedList != steps) RemoveMarker(drag.MarkedList);
                drag.MarkedList = steps;
                if (steps.GetValue(MarkerProperty) is not InsertionMarker marker)
                {
                    marker = new InsertionMarker(steps);
                    steps.SetValue(MarkerProperty, marker);
                    layer.Add(marker);
                    steps.DragLeave += OnDragLeave;
                }
                marker.Move(Insertion(steps, args).Y);
            }
            args.Effects = steps.IsEnabled ? DragDropEffects.Copy : DragDropEffects.None;
            args.Handled = true;
            return true;
        }

        internal static bool Drop(ListBox steps, DragEventArgs args, Action<OpenVisionShellNavItem, int> open)
        {
            if (args.Data.GetData(ToolData) is not ToolDrop drag) return false;
            RemoveMarker(steps);
            if (steps.IsEnabled) open(drag.Item, Insertion(steps, args).Index);
            args.Handled = true;
            return true;
        }

        private static (int Index, double Y) Insertion(ListBox steps, DragEventArgs args)
        {
            if (steps.Items.Count == 0) return (0, 2);
            if (ItemsControl.ContainerFromElement(steps, args.OriginalSource as DependencyObject) is ListBoxItem row
                && row.Tag is int index)
            {
                bool after = args.GetPosition(row).Y >= row.ActualHeight / 2D;
                double top = row.TranslatePoint(new Point(), steps).Y;
                return (after ? index + 1 : index, after ? top + row.ActualHeight : top);
            }
            if (steps.ItemContainerGenerator.ContainerFromIndex(steps.Items.Count - 1) is ListBoxItem last)
                return (steps.Items.Count, last.TranslatePoint(new Point(0, last.ActualHeight), steps).Y);
            return (steps.Items.Count, Math.Clamp(args.GetPosition(steps).Y, 2, Math.Max(2, steps.ActualHeight - 2)));
        }

        private static void OnDragLeave(object sender, DragEventArgs args) => RemoveMarker((ListBox)sender);

        private static void RemoveMarker(ListBox steps)
        {
            if (steps.GetValue(MarkerProperty) is not InsertionMarker marker) return;
            AdornerLayer.GetAdornerLayer(steps)?.Remove(marker);
            steps.ClearValue(MarkerProperty);
            steps.DragLeave -= OnDragLeave;
        }

        private sealed record ToolDrop(OpenVisionShellNavItem Item)
        {
            internal ListBox MarkedList { get; set; }
        }

        private sealed class DragGesture
        {
            private readonly ItemsControl source;
            private OpenVisionShellNavItem candidate;
            private Point origin;

            internal DragGesture(ItemsControl source) => this.source = source;

            internal void Attach()
            {
                source.PreviewMouseLeftButtonDown += OnMouseDown;
                source.PreviewMouseMove += OnMouseMove;
            }

            private void OnMouseDown(object sender, MouseButtonEventArgs args)
            {
                origin = args.GetPosition(source);
                candidate = null;
                for (DependencyObject visual = args.OriginalSource as Visual; visual != null && visual != source;
                    visual = VisualTreeHelper.GetParent(visual))
                {
                    if (visual is not Button button) continue;
                    if (button.Name == "navItemButton" && button.CommandParameter is OpenVisionShellNavItem item
                        && button.Command?.CanExecute(item) == true)
                        candidate = item;
                    break;
                }
            }

            private void OnMouseMove(object sender, MouseEventArgs args)
            {
                if (args.LeftButton != MouseButtonState.Pressed || candidate == null) return;
                Point position = args.GetPosition(source);
                if (Math.Abs(position.X - origin.X) < SystemParameters.MinimumHorizontalDragDistance
                    && Math.Abs(position.Y - origin.Y) < SystemParameters.MinimumVerticalDragDistance) return;
                var drag = new ToolDrop(candidate);
                candidate = null;
                args.Handled = true;
                try { DragDrop.DoDragDrop(source, new DataObject(ToolData, drag), DragDropEffects.Copy); }
                finally
                {
                    if (drag.MarkedList != null) RemoveMarker(drag.MarkedList);
                }
            }
        }

        private sealed class InsertionMarker : Adorner
        {
            private double y;

            internal InsertionMarker(ListBox steps) : base(steps) => IsHitTestVisible = false;

            internal void Move(double position)
            {
                y = Math.Clamp(position, 2, Math.Max(2, AdornedElement.RenderSize.Height - 2));
                InvalidateVisual();
            }

            protected override void OnRender(DrawingContext drawing)
            {
                var brush = (AdornedElement as FrameworkElement)?.TryFindResource("OpenVision.Workbench.AccentBrush") as Brush;
                drawing.DrawLine(new Pen(brush ?? SystemColors.HighlightBrush, 2), new Point(2, y),
                    new Point(Math.Max(2, AdornedElement.RenderSize.Width - 2), y));
            }
        }
    }
}
