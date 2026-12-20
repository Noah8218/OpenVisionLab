using OpenVisionLab.Vision2D.Tool;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Linq;

namespace OpenVisionLab
{
    internal static class WorkbenchDetectionImage
    {
        internal static string DisplayLabel(OpenVisionMainPaneOverlay overlay)
        {
            if (overlay.IsAcceptedObject) return OpenVisionLanguageService.T("Workbench.Pane.Overlay.AcceptedObject");
            const string valid = "Valid normalized pixels ";
            return overlay.Shape.Label switch
            {
                "Reference X axis" => OpenVisionLanguageService.T("Workbench.Pane.Overlay.ReferenceX"),
                "Reference Y axis" => OpenVisionLanguageService.T("Workbench.Pane.Overlay.ReferenceY"),
                "Reference center" => OpenVisionLanguageService.T("Workbench.Pane.Overlay.ReferenceCenter"),
                string value when value.StartsWith(valid, StringComparison.Ordinal) =>
                    string.Format(OpenVisionLanguageService.T("Workbench.Pane.Overlay.ValidPixels"), value.Substring(valid.Length)),
                _ => overlay.Shape.Label
            };
        }

        internal static Bitmap CreateNativePreview(Bitmap source, VisionPipelineStepResultSummary result)
        {
            if (source == null) { return null; }
            var appearance = new WorkbenchViewerOverlayAppearance(null, 2D, 0.8D, 0);
            var overlays = WorkbenchEdgeMatchFootprint.Overlays(result).Select(overlay => overlay with { Appearance = appearance }).ToArray();
            return overlays.Length == 0 ? null : Render(source, overlays, showLabels: false);
        }

        internal static Bitmap Render(Bitmap source, IReadOnlyList<OpenVisionMainPaneOverlay> overlays, bool showLabels = true)
        {
            var image = new Bitmap(source.Width, source.Height, PixelFormat.Format32bppPArgb);
            try
            {
                using var graphics = Graphics.FromImage(image);
                graphics.DrawImageUnscaled(source, 0, 0);
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using var font = new Font("Segoe UI", 12, FontStyle.Bold, GraphicsUnit.Pixel);
                foreach (var overlay in overlays) Draw(graphics, overlay, font, image.Size, showLabels);
                return image;
            }
            catch
            {
                image.Dispose();
                throw;
            }
        }

        private static void Draw(Graphics graphics, OpenVisionMainPaneOverlay overlay, Font font, Size size, bool showLabels)
        {
            var shape = overlay.Shape;
            var appearance = overlay.Appearance;
            int alpha = (int)Math.Round(255 * (appearance?.Opacity ?? 1));
            Color color = appearance?.Color is System.Windows.Media.Color custom ? Color.FromArgb(alpha, custom.R, custom.G, custom.B)
                : Color.FromArgb(alpha, overlay.IsRejected ? Color.FromArgb(140, 149, 165)
                    : overlay.Footprint != null ? Color.FromArgb(72, 223, 255)
                    : overlay.Failed ? Color.FromArgb(255, 97, 97) : Color.FromArgb(63, 209, 127));
            using var pen = new Pen(color, (float)(appearance?.Width ?? (overlay.Footprint != null ? 2D : 1.5D)));
            if (overlay.IsRejected) pen.DashStyle = DashStyle.Dash;
            PointF anchor;
            switch (shape.Kind)
            {
                case VisionToolOverlayKind.Rectangle:
                    var bounds = shape.Bounds;
                    anchor = bounds.Location;
                    if (overlay.Footprint is PointF[] corners)
                    {
                        using var outline = new Pen(Color.FromArgb(showLabels ? alpha : (int)Math.Round(alpha * 0.56D), 7, 8, 10), pen.Width + 2);
                        graphics.DrawPolygon(outline, corners);
                        graphics.DrawPolygon(pen, corners);
                        anchor = new(corners.Min(point => point.X), corners.Min(point => point.Y));
                    }
                    else if (bounds.Width > 0 && bounds.Height > 0)
                        graphics.DrawRectangle(pen, bounds.X, bounds.Y, bounds.Width, bounds.Height);
                    break;
                case VisionToolOverlayKind.Line:
                    anchor = shape.Start;
                    PointF end = shape.End;
                    if (overlay.IsDimension)
                    {
                        anchor = new PointF(anchor.X + (float)overlay.ArrowX, anchor.Y + (float)overlay.ArrowY);
                        end = new PointF(end.X + (float)overlay.ArrowX, end.Y + (float)overlay.ArrowY);
                        if (anchor != shape.Start)
                        {
                            graphics.DrawLine(pen, shape.Start, anchor);
                            graphics.DrawLine(pen, shape.End, end);
                        }
                        using var cap = new AdjustableArrowCap(3, 4);
                        pen.CustomStartCap = cap;
                        pen.CustomEndCap = cap;
                    }
                    graphics.DrawLine(pen, anchor, end);
                    if (overlay.IsDimension) anchor = new PointF((anchor.X + end.X) / 2 + (float)overlay.LabelX,
                        (anchor.Y + end.Y) / 2 + (float)overlay.LabelY);
                    break;
                case VisionToolOverlayKind.Points:
                    foreach (var point in shape.Points) DrawPoint(point);
                    anchor = shape.Center;
                    break;
                case VisionToolOverlayKind.Point:
                    anchor = shape.Center;
                    DrawPoint(anchor);
                    break;
                default:
                    return;
            }
            if (!showLabels || string.IsNullOrWhiteSpace(shape.Label) || (overlay.IsSpacing && shape.Kind == VisionToolOverlayKind.Rectangle)) return;
            string text = DisplayLabel(overlay);
            var label = graphics.MeasureString(text, font);
            float x = Math.Clamp(anchor.X + 3, 0, Math.Max(0, size.Width - label.Width));
            float bottom = overlay.Footprint == null ? float.NaN : overlay.Footprint.Max(point => point.Y) + 3;
            float y = bottom + label.Height <= size.Height ? bottom
                : Math.Clamp(anchor.Y - label.Height - 2, 0, Math.Max(0, size.Height - label.Height));
            using var background = new SolidBrush(Color.FromArgb(Math.Min(230, alpha), 7, 8, 10));
            using var foreground = new SolidBrush(color);
            graphics.FillRectangle(background, x, y, label.Width, label.Height);
            graphics.DrawString(text, font, foreground, x, y);

            void DrawPoint(PointF point)
            {
                graphics.DrawLine(pen, point.X - 4, point.Y, point.X + 4, point.Y);
                graphics.DrawLine(pen, point.X, point.Y - 4, point.X, point.Y + 4);
            }
        }
    }
}
