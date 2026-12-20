using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using CvSize = OpenCvSharp.Size;

namespace OpenVisionLab
{
    internal sealed class WorkbenchMaskCanvas
    {
        private readonly FrameworkElement surface;
        private readonly Canvas drawing;
        private readonly OpenVisionZoomableImageController viewport;
        private readonly Action refresh;
        private readonly List<Point> polygon = new();
        private WorkbenchViewerDetail detail;
        private CvSize size;
        private ShapeMode mode;
        private int selected = -1;
        private int vertex = -1;
        private bool rotating;
        private Point? start;
        private WorkbenchMaskShape preview;
        private readonly Stack<Draft> undo = new();
        private readonly Stack<Draft> redo = new();

        private sealed record Draft(string Text, Point[] Polygon, ShapeMode Mode, int Selection, int Vertex);

        internal WorkbenchMaskCanvas(FrameworkElement surface, Canvas drawing, OpenVisionZoomableImageController viewport, Action refresh)
        {
            this.surface = surface;
            this.drawing = drawing;
            this.viewport = viewport;
            this.refresh = refresh;
        }

        internal enum ShapeMode { Select, Polygon, Rectangle }
        internal bool Active => detail?.MaskEditOwner == this;
        internal bool CanBegin => detail?.CanEditMask == true && detail.MaskEditOwner == null;
        internal bool IsPolygon => mode == ShapeMode.Polygon;
        internal ShapeMode Mode => mode;
        internal bool CanUndo => Active && start == null && undo.Count > 0;
        internal bool CanRedo => Active && start == null && redo.Count > 0;
        internal bool CanDeleteShape => Active && start == null && selected >= 0 && selected < Shapes.Length;
        internal bool CanDeleteVertex => CanDeleteShape && vertex >= 0
            && !Shapes[selected].IsRectangle && Shapes[selected].Points.Length > 3;
        internal string RectangleCoordinates
        {
            get
            {
                if (!CanDeleteShape || !Shapes[selected].IsRectangle) return null;
                string[] values = Lines()[selected].Split(',');
                string coordinates = string.Join(", ", values.Select(value => value.Trim()));
                return values.Length == 4 ? coordinates + ", 0" : coordinates;
            }
        }
        private WorkbenchMaskShape[] Shapes => WorkbenchMaskShape.Read(detail.MaskRegions, detail.MaskOperation.Key) ?? Array.Empty<WorkbenchMaskShape>();

        internal void Attach(WorkbenchViewerDetail value, CvSize imageSize, bool changed)
        {
            if (Active && (changed || detail != value)) detail.CancelCommand.Execute(null);
            if (detail != value)
            {
                if (detail != null) detail.PropertyChanged -= OnDetailChanged;
                detail = value;
                if (detail != null) detail.PropertyChanged += OnDetailChanged;
            }
            size = imageSize;
        }

        internal bool Begin()
        {
            if (!CanBegin || !detail.BeginMaskEdit(this, size)) return false;
            surface.Focus();
            return true;
        }

        internal void SetMode(ShapeMode next)
        {
            if (!Active) return;
            ResetGesture();
            selected = vertex = -1;
            mode = next;
            surface.Focus();
            refresh();
        }

        internal bool PointerDown(Point position)
        {
            if (!Active) return false;
            var shapes = Shapes;
            bool hitsRotation = mode == ShapeMode.Select && selected >= 0 && selected < shapes.Length
                && RotationHandle(shapes[selected]) is Point handle && (handle - position).Length <= 9;
            if (!TryPixel(position, out Point point, hitsRotation))
            {
                if (mode != ShapeMode.Select) detail.MaskWarning("Workbench.Region.Outside");
                return true;
            }
            surface.Focus();
            if (mode == ShapeMode.Polygon)
            {
                if (polygon.Count == 128 || shapes.Length == 16 || polygon.Contains(point))
                    detail.MaskWarning("Workbench.Region.BadGeometry");
                else
                {
                    Record(Capture());
                    polygon.Add(point);
                    detail.MaskGesturePending = true;
                    detail.MaskWarning(null);
                }
            }
            else if (mode == ShapeMode.Rectangle)
            {
                start = point;
                detail.MaskGesturePending = true;
            }
            else
            {
                vertex = -1;
                rotating = hitsRotation;
                if (!rotating)
                {
                    selected = -1;
                    for (int index = shapes.Length - 1; index >= 0; index--)
                    {
                        var outline = Display(shapes[index].Points);
                        vertex = Array.FindIndex(outline, marker => (marker - position).Length <= 8);
                        if (vertex < 0 && !Geometry(outline).FillContains(position)) continue;
                        selected = index;
                        break;
                    }
                }
                if (selected >= 0)
                {
                    start = point;
                    detail.MaskGesturePending = true;
                }
            }
            refresh();
            return true;
        }

        internal bool PointerMove(Point position)
        {
            if (!Active || start is not Point anchor) return false;
            preview = null;
            if (TryPixel(position, out Point target, rotating))
            {
                if (mode == ShapeMode.Rectangle) preview = WorkbenchMaskShape.Rectangle(anchor, target);
                else
                {
                    var shapes = Shapes;
                    if (selected < 0 || selected >= shapes.Length) return true;
                    WorkbenchMaskShape original = shapes[selected];
                    if (rotating) preview = original.Rotate(anchor, target);
                    else if (vertex >= 0) preview = original.Resize(vertex, original.Points[vertex] + (target - anchor));
                    else preview = original.Move(target - anchor);
                }
                if (preview?.Fits(size) != true) preview = null;
            }
            refresh();
            return true;
        }

        internal bool PointerUp(Point position)
        {
            if (!Active) return false;
            if (start == null) return true;
            PointerMove(position);
            bool moved = !TryPixel(position, out Point target, rotating) || (target - start.Value).LengthSquared > 1e-10;
            if (moved)
            {
                if (preview == null) detail.MaskWarning("Workbench.Region.Outside");
                else if (Commit(preview, mode == ShapeMode.Rectangle)) mode = ShapeMode.Select;
            }
            ResetGesture();
            refresh();
            return true;
        }

        internal void FinishPolygon()
        {
            if (!Active || !IsPolygon) return;
            if (polygon.Count < 3)
            {
                detail.MaskWarning("Workbench.Region.BadGeometry");
                return;
            }
            if (!Commit(new WorkbenchMaskShape(polygon.ToArray(), false), append: true)) return;
            mode = ShapeMode.Select;
            ResetGesture();
            refresh();
        }

        internal void LostCapture()
        {
            if (start == null) return;
            ResetGesture();
            refresh();
        }

        internal void Render()
        {
            drawing.Children.Clear();
            if (!Active) return;
            var shapes = Shapes;
            for (int index = 0; index < shapes.Length; index++)
            {
                if (index == selected && preview != null && mode == ShapeMode.Select) DrawShape(preview, true);
                else DrawShape(shapes[index], index == selected);
            }
            if (mode == ShapeMode.Rectangle && preview != null) DrawShape(preview, false);
            if (polygon.Count > 0)
            {
                Point[] points = Display(polygon);
                Trace(points, false);
                foreach (Point point in points) Marker(point, false);
            }
        }

        internal bool HandleKey(Key key, ModifierKeys modifiers)
        {
            if (!Active || start != null) return false;
            if (modifiers == ModifierKeys.Control && key == Key.Z) { Undo(); return true; }
            if (modifiers == ModifierKeys.Control && key == Key.Y) { Redo(); return true; }
            if (key == Key.Delete && modifiers == ModifierKeys.Shift) { DeleteVertex(); return true; }
            if (key == Key.Delete && modifiers == ModifierKeys.None) { DeleteShape(); return true; }
            if (modifiers != ModifierKeys.None || !CanDeleteShape) return false;

            Vector delta = key switch
            {
                Key.Left => new Vector(-1, 0),
                Key.Right => new Vector(1, 0),
                Key.Up => new Vector(0, -1),
                Key.Down => new Vector(0, 1),
                _ => default
            };
            if (delta == default) return false;
            Commit(Shapes[selected].Move(delta), append: false);
            refresh();
            return true;
        }

        internal bool SetRectangleCoordinates(string text)
        {
            if (RectangleCoordinates == null) return false;
            text = text.Trim();
            if (text.Contains(';') || text.Contains('\n') || text.Contains('\r') || text.Split(',').Length != 5)
            {
                detail.MaskWarning("Workbench.Region.ExactRectangleInvalid");
                return false;
            }

            var lines = Lines();
            lines[selected] = text;
            return UpdateDraft(lines);
        }

        internal void DeleteShape()
        {
            if (!CanDeleteShape) return;
            var lines = Lines();
            lines.RemoveAt(selected);
            if (UpdateDraft(lines)) selected = vertex = -1;
            refresh();
        }

        internal void DeleteVertex()
        {
            if (!CanDeleteVertex) return;
            WorkbenchMaskShape shape = Shapes[selected];
            if (Commit(shape with { Points = shape.Points.Where((point, index) => index != vertex).ToArray() }, append: false))
                vertex = -1;
            refresh();
        }

        internal void Undo() { if (CanUndo) Restore(undo, redo); }
        internal void Redo() { if (CanRedo) Restore(redo, undo); }

        private void Restore(Stack<Draft> from, Stack<Draft> to)
        {
            Draft old = from.Peek();
            Draft current = Capture();
            if (!detail.SetMaskDraft(old.Text, size)) return;
            from.Pop();
            to.Push(current);
            mode = old.Mode;
            selected = old.Selection;
            vertex = old.Vertex;
            polygon.Clear();
            polygon.AddRange(old.Polygon);
            detail.MaskGesturePending = polygon.Count > 0;
            refresh();
        }

        private Draft Capture() => new(detail.MaskRegions, polygon.ToArray(), mode, selected, vertex);

        private void Record(Draft previous)
        {
            undo.Push(previous);
            redo.Clear();
        }

        private List<string> Lines() => detail.MaskRegions.Split(new[] { '\r', '\n' },
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();

        private bool UpdateDraft(List<string> lines)
        {
            Draft previous = Capture();
            string next = string.Join("\n", lines);
            if (!detail.SetMaskDraft(next, size)) return false;
            if (next != previous.Text) Record(previous);
            refresh();
            return true;
        }

        private bool Commit(WorkbenchMaskShape shape, bool append)
        {
            var lines = Lines();
            if (append) lines.Add(shape.Serialize());
            else lines[selected] = shape.Serialize();
            if (!UpdateDraft(lines)) return false;
            if (append) selected = lines.Count - 1;
            return true;
        }

        private void ResetGesture()
        {
            bool hadDrag = start.HasValue;
            polygon.Clear();
            preview = null;
            start = null;
            rotating = false;
            if (Active) detail.MaskGesturePending = false;
            if (hadDrag && surface.IsMouseCaptured) surface.ReleaseMouseCapture();
        }

        private void OnDetailChanged(object sender, PropertyChangedEventArgs e)
        {
            if (!Active)
            {
                // This release belongs only to an ROI gesture, never to viewer navigation.
                if (start != null || polygon.Count > 0) ResetGesture();
                mode = ShapeMode.Select;
                selected = vertex = -1;
                undo.Clear();
                redo.Clear();
            }
            else if (e.PropertyName == nameof(WorkbenchViewerDetail.MaskRegions) && selected >= Shapes.Length) selected = vertex = -1;
            refresh();
        }

        private bool TryPixel(Point surfacePoint, out Point pixel, bool allowOutside = false)
        {
            pixel = default;
            if (!viewport.TryMapImagePoint(default, out Point origin)
                || !viewport.TryMapImagePoint(new Point(size.Width, size.Height), out Point end)
                || end.X <= origin.X || end.Y <= origin.Y || (!allowOutside && !new Rect(origin, end).Contains(surfacePoint))) return false;
            double x = (surfacePoint.X - origin.X) * size.Width / (end.X - origin.X);
            double y = (surfacePoint.Y - origin.Y) * size.Height / (end.Y - origin.Y);
            pixel = allowOutside ? new Point(x, y) : new Point(Math.Clamp(x, 0, size.Width),
                Math.Clamp(y, 0, size.Height));
            return true;
        }

        internal Point[] Display(IEnumerable<Point> source) => source.Select(point =>
            viewport.TryMapImagePoint(point, out Point display) ? display : default).ToArray();

        private static StreamGeometry Geometry(Point[] points)
        {
            var geometry = new StreamGeometry();
            using var context = geometry.Open();
            context.BeginFigure(points[0], true, true);
            context.PolyLineTo(points.Skip(1).ToArray(), true, false);
            return geometry;
        }

        private Point? RotationHandle(WorkbenchMaskShape shape)
        {
            Point[] points = Display(shape.Points);
            Point middle = points[0] + (points[1] - points[0]) / 2;
            viewport.TryMapImagePoint(shape.Center, out Point center);
            Vector outwards = middle - center;
            if (outwards.Length < 1) return null;
            outwards.Normalize();
            return middle + 20 * outwards;
        }

        private void DrawShape(WorkbenchMaskShape shape, bool handles)
        {
            Point[] points = Display(shape.Points);
            Trace(points, true);
            if (!handles) return;
            for (int i = 0; i < points.Length; i++) Marker(points[i], false, i == vertex);
            if (RotationHandle(shape) is Point handle)
            {
                Trace(new[] { points[0] + (points[1] - points[0]) / 2, handle }, false);
                Marker(handle, true);
            }
        }

        private void Trace(Point[] points, bool close)
        {
            var coordinates = new PointCollection(points);
            if (close) coordinates.Add(points[0]);
            coordinates.Freeze();
            void Stroke(string resource, double width)
            {
                var line = new Polyline { Points = coordinates, StrokeThickness = width };
                line.SetResourceReference(Shape.StrokeProperty, "OpenVision.Workbench." + resource);
                drawing.Children.Add(line);
            }
            Stroke("CanvasBrush", 4);
            Stroke("CanvasSelectionBrush", 2);
        }

        private void Marker(Point point, bool rotation, bool selectedVertex = false)
        {
            Shape marker = rotation ? new Ellipse() : new Rectangle();
            marker.Width = marker.Height = rotation ? 12 : 9;
            marker.StrokeThickness = 2;
            marker.SetResourceReference(Shape.StrokeProperty, "OpenVision.Workbench.CanvasSelectionBrush");
            marker.SetResourceReference(Shape.FillProperty, selectedVertex ? "OpenVision.Workbench.CanvasSelectionBrush" : "OpenVision.Workbench.PanelBrush");
            Canvas.SetLeft(marker, point.X - marker.Width / 2);
            Canvas.SetTop(marker, point.Y - marker.Height / 2);
            drawing.Children.Add(marker);
        }
    }
}
