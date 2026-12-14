using OpenVisionLab.Vision2D.Pipeline;
using OpenVisionLab.Vision2D.Property;
using OpenVisionLab.Vision2D.Tool;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;

namespace OpenVisionLab
{
    internal static class VisionPipelineRunReportImageRenderer
    {
        private const int MaxPointCount = 500;

        // SiftTool publishes the bounds of the projected corners, not the corners themselves.
        internal static bool UsesProjectedMatchBounds(string toolType) =>
            VisionPipelineNormalizer.NormalizeToolType(toolType) is "featurematching" or "feature" or "sift";

        public static Bitmap Render(Bitmap source, VisionPipelineStepResult stepResult, int index)
        {
            if (source == null)
            {
                return null;
            }

            Bitmap preview = new Bitmap(source);
            RenderInPlace(preview, stepResult, index);
            return preview;
        }

        public static void RenderInPlace(Bitmap target, VisionPipelineStepResult stepResult, int index)
        {
            if (target == null)
            {
                return;
            }

            VisionPipelineStepResultSummary summary = VisionPipelineResultSummaryService.CreateStepSummary(index, stepResult);
            Color overlayColor = ResolveOverlayColor(summary.Status);
            Color textBackColor = ResolveOverlayTextBackColor(summary.Status);

            using (Graphics graphics = Graphics.FromImage(target))
            {
                graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                DrawOverlays(
                    graphics,
                    stepResult?.ToolResult?.Overlays,
                    stepResult?.Step?.ToolType,
                    target.Size,
                    overlayColor,
                    textBackColor);
                bool hasJudgment = stepResult?.Step?.UseAcceptance == true;
                string caliperCaption = BuildCaliperCaption(summary.ToolType, summary.Status, hasJudgment, summary.Metrics,
                    stepResult?.ToolResult?.CaliperMeasurement?.Stations.Count);
                DrawStepBadge(graphics, caliperCaption ?? BuildStepBadgeText(stepResult?.Step, summary), target.Size,
                    CaliperCaptionColor(caliperCaption, summary.Status, hasJudgment, textBackColor));
            }
        }

        // Batch sample checks retain summaries after the native step images are disposed.
        // Re-render the persisted overlay summaries onto the original sample without rerunning the recipe.
        public static void RenderInPlace(Bitmap target, VisionRecipeStepRunSummary summary, VisionPipelineStep step)
        {
            if (target == null || summary == null)
            {
                return;
            }

            Color overlayColor = ResolveOverlayColor(summary.Status);
            Color textBackColor = ResolveOverlayTextBackColor(summary.Status);
            using (Graphics graphics = Graphics.FromImage(target))
            {
                graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                DrawOverlays(
                    graphics,
                    CreateSummaryOverlays(summary.Overlays),
                    summary.ToolType,
                    target.Size,
                    overlayColor,
                    textBackColor);
                int? stationCount = summary.Parameters != null
                    && summary.Parameters.TryGetValue(nameof(RotatedCaliperToolProperty.StationCount), out string countValue)
                    && int.TryParse(countValue, NumberStyles.Integer, CultureInfo.InvariantCulture, out int count)
                    && count > 0 ? count : null;
                string caliperCaption = BuildCaliperCaption(summary.ToolType, summary.Status, summary.AcceptanceEvaluated,
                    summary.Metrics, stationCount);
                if (caliperCaption != null)
                {
                    DrawStepBadge(graphics, caliperCaption, target.Size,
                        CaliperCaptionColor(caliperCaption, summary.Status, summary.AcceptanceEvaluated, textBackColor));
                    return;
                }

                string label = (string.IsNullOrWhiteSpace(summary.Status) ? "-" : summary.Status)
                    + " | "
                    + (string.IsNullOrWhiteSpace(step?.Name) ? summary.Name : step.Name);
                if (IsFailureStatus(summary.Status) && !string.IsNullOrWhiteSpace(summary.Message))
                {
                    label += " | " + TruncateText(summary.Message, 72);
                }

                using (Brush textBrush = new SolidBrush(Color.White))
                using (Brush textBackBrush = new SolidBrush(textBackColor))
                using (Font font = new Font("Segoe UI", 10F, FontStyle.Bold, GraphicsUnit.Pixel))
                {
                    DrawOverlayLabel(graphics, label, new PointF(6F, 24F), target.Size, textBrush, textBackBrush, font);
                }
            }
        }

        private static IEnumerable<VisionToolOverlay> CreateSummaryOverlays(IEnumerable<VisionRecipeOverlaySummary> summaries)
        {
            foreach (VisionRecipeOverlaySummary summary in summaries ?? Enumerable.Empty<VisionRecipeOverlaySummary>())
            {
                if (summary == null
                    || !Enum.TryParse(summary.Kind, true, out VisionToolOverlayKind kind))
                {
                    continue;
                }

                VisionToolOverlay overlay = new VisionToolOverlay
                {
                    Kind = kind,
                    Label = summary.Label ?? string.Empty,
                    Bounds = new RectangleF(summary.BoundsX, summary.BoundsY, summary.BoundsWidth, summary.BoundsHeight),
                    Center = new PointF(summary.CenterX, summary.CenterY),
                    Start = new PointF(summary.StartX, summary.StartY),
                    End = new PointF(summary.EndX, summary.EndY),
                    Angle = summary.Angle
                };
                overlay.Points.AddRange((summary.Points ?? new List<VisionRecipeOverlayPointSummary>())
                    .Select(point => new PointF(point.X, point.Y)));
                yield return overlay;
            }
        }

        private static void DrawOverlays(
            Graphics graphics,
            IEnumerable<VisionToolOverlay> overlays,
            string toolType,
            Size imageSize,
            Color overlayColor,
            Color textBackColor)
        {
            using (Pen boxPen = new Pen(overlayColor, 2F))
            using (Pen centerPen = new Pen(Color.FromArgb(245, overlayColor), 2F))
            using (Pen orientationPen = new Pen(Color.FromArgb(245, 255, 196, 0), 2F))
            using (Pen pinArrayRoiPen = new Pen(Color.FromArgb(0, 210, 225), 2F))
            using (Pen pinArrayPinPen = new Pen(Color.FromArgb(0, 220, 90), 2F))
            using (Pen pinArrayGapPen = new Pen(Color.FromArgb(235, 60, 60), 2F))
            using (Brush pointBrush = new SolidBrush(Color.FromArgb(210, overlayColor)))
            using (Brush caliperPointBrush = new SolidBrush(Color.FromArgb(77, 225, 255)))
            using (Brush textBrush = new SolidBrush(Color.White))
            using (Brush textBackBrush = new SolidBrush(textBackColor))
            using (Font font = new Font("Segoe UI", 9F, FontStyle.Bold, GraphicsUnit.Pixel))
            {
                bool isPinArrayGap = string.Equals(toolType, "PinArrayGap", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(toolType, "AdjacentPinGap", StringComparison.OrdinalIgnoreCase);
                bool isCaliper = VisionPipelineNormalizer.NormalizeToolType(toolType) == "rotatedcaliper";
                bool usesProjectedMatchBounds = UsesProjectedMatchBounds(toolType);
                foreach (VisionToolOverlay overlay in overlays ?? Enumerable.Empty<VisionToolOverlay>())
                {
                    if (overlay == null)
                    {
                        continue;
                    }

                    Pen geometryPen = boxPen;
                    if (isPinArrayGap)
                    {
                        geometryPen = overlay.Kind == VisionToolOverlayKind.Line
                            ? pinArrayGapPen
                            : (overlay.Label ?? string.Empty).StartsWith("Row ROI", StringComparison.OrdinalIgnoreCase)
                                ? pinArrayRoiPen
                                : pinArrayPinPen;
                    }

                    switch (overlay.Kind)
                    {
                        case VisionToolOverlayKind.Rectangle:
                            DrawRectangleOverlay(graphics, overlay, imageSize, geometryPen, geometryPen, orientationPen, textBrush, textBackBrush, font,
                                usesProjectedMatchBounds);
                            break;
                        case VisionToolOverlayKind.Point:
                            DrawCenterMarker(graphics, overlay.Center, imageSize, centerPen, pointBrush);
                            DrawOverlayLabel(graphics, overlay.Label, overlay.Center, imageSize, textBrush, textBackBrush, font);
                            break;
                        case VisionToolOverlayKind.Points:
                            DrawPointOverlay(graphics, overlay, imageSize, isCaliper ? caliperPointBrush : pointBrush, isCaliper ? 2F : 1.5F);
                            break;
                        case VisionToolOverlayKind.Line:
                            DrawLineOverlay(graphics, overlay, imageSize, geometryPen, geometryPen, textBrush, textBackBrush, font, !isCaliper);
                            break;
                    }
                }
            }
        }

        private static void DrawRectangleOverlay(
            Graphics graphics,
            VisionToolOverlay overlay,
            Size imageSize,
            Pen boxPen,
            Pen centerPen,
            Pen orientationPen,
            Brush textBrush,
            Brush textBackBrush,
            Font font,
            bool usesProjectedMatchBounds)
        {
            Size boundsLimit = usesProjectedMatchBounds
                ? new Size(imageSize.Width - 1, imageSize.Height - 1)
                : imageSize;
            RectangleF bounds = ClampRectangle(overlay.Bounds, boundsLimit);
            if (bounds.Width <= 0 || bounds.Height <= 0)
            {
                return;
            }

            PointF center = IsFinitePoint(overlay.Center)
                ? ClampPoint(overlay.Center, imageSize)
                : new PointF(bounds.X + bounds.Width / 2F, bounds.Y + bounds.Height / 2F);
            bool showHeading = double.IsFinite(overlay.Angle) && Math.Abs(overlay.Angle) >= 0.000001;
            if (usesProjectedMatchBounds || !showHeading)
            {
                graphics.DrawRectangle(boxPen, bounds.X, bounds.Y, bounds.Width, bounds.Height);
            }

            if (showHeading)
            {
                float halfWidth = bounds.Width / 2F;
                float halfHeight = bounds.Height / 2F;
                // Native Matching publishes a positive angle in image coordinates (Y grows downward),
                // so the report drawing must negate the mathematical rotation used by System.Drawing.
                double radians = -overlay.Angle * Math.PI / 180d;
                float cos = (float)Math.Cos(radians);
                float sin = (float)Math.Sin(radians);
                if (!usesProjectedMatchBounds)
                {
                    PointF[] corners =
                    {
                        RotateAroundCenter(-halfWidth, -halfHeight, center, cos, sin),
                        RotateAroundCenter(halfWidth, -halfHeight, center, cos, sin),
                        RotateAroundCenter(halfWidth, halfHeight, center, cos, sin),
                        RotateAroundCenter(-halfWidth, halfHeight, center, cos, sin)
                    };
                    graphics.DrawPolygon(boxPen, corners);
                }

                float axisLength = Math.Min(Math.Max(halfWidth * 0.4F, 18F), 52F);
                PointF axisEnd = RotateAroundCenter(axisLength, 0F, center, cos, sin);
                graphics.DrawLine(orientationPen, center, axisEnd);
                graphics.FillEllipse(orientationPen.Brush, axisEnd.X - 2.5F, axisEnd.Y - 2.5F, 5F, 5F);
            }

            DrawCenterMarker(graphics, center, imageSize, centerPen, null);
            DrawOverlayLabel(graphics, overlay.Label, new PointF(bounds.X, bounds.Y), imageSize, textBrush, textBackBrush, font);
        }

        private static PointF RotateAroundCenter(float x, float y, PointF center, float cos, float sin)
        {
            return new PointF(
                center.X + x * cos - y * sin,
                center.Y + x * sin + y * cos);
        }

        private static bool IsFinitePoint(PointF point)
        {
            return !float.IsNaN(point.X)
                && !float.IsInfinity(point.X)
                && !float.IsNaN(point.Y)
                && !float.IsInfinity(point.Y);
        }

        private static void DrawLineOverlay(
            Graphics graphics,
            VisionToolOverlay overlay,
            Size imageSize,
            Pen linePen,
            Pen centerPen,
            Brush textBrush,
            Brush textBackBrush,
            Font font,
            bool drawCenter)
        {
            PointF start = ClampPoint(overlay.Start, imageSize);
            PointF end = ClampPoint(overlay.End, imageSize);
            if (Math.Abs(start.X - end.X) < 0.000001 && Math.Abs(start.Y - end.Y) < 0.000001)
            {
                return;
            }

            graphics.DrawLine(linePen, start, end);
            PointF center = new PointF((start.X + end.X) / 2F, (start.Y + end.Y) / 2F);
            if (drawCenter)
            {
                DrawCenterMarker(graphics, center, imageSize, centerPen, null);
            }
            DrawOverlayLabel(graphics, overlay.Label, center, imageSize, textBrush, textBackBrush, font);
        }

        private static void DrawPointOverlay(Graphics graphics, VisionToolOverlay overlay, Size imageSize, Brush pointBrush, float radius)
        {
            int count = 0;
            foreach (PointF point in overlay.Points)
            {
                if (count++ >= MaxPointCount)
                {
                    break;
                }

                PointF clamped = ClampPoint(point, imageSize);
                graphics.FillEllipse(pointBrush, clamped.X - radius, clamped.Y - radius, 2F * radius, 2F * radius);
            }
        }

        private static void DrawStepBadge(Graphics graphics, string text, Size imageSize, Color backColor)
        {
            if (string.IsNullOrWhiteSpace(text) || imageSize.Width <= 12 || imageSize.Height <= 12)
            {
                return;
            }

            text = TruncateText(text, 120);
            using (Font font = new Font("Segoe UI", 11F, FontStyle.Bold, GraphicsUnit.Pixel))
            using (Brush textBrush = new SolidBrush(Color.White))
            using (Brush backBrush = new SolidBrush(backColor))
            using (StringFormat format = new StringFormat
            {
                Alignment = StringAlignment.Near,
                LineAlignment = StringAlignment.Center,
                Trimming = StringTrimming.EllipsisCharacter,
                FormatFlags = StringFormatFlags.NoWrap
            })
            {
                SizeF textSize = graphics.MeasureString(text, font);
                float width = Math.Min(Math.Max(96F, textSize.Width + 16F), Math.Max(12F, imageSize.Width - 12F));
                float height = Math.Min(Math.Max(22F, textSize.Height + 8F), Math.Max(12F, imageSize.Height - 12F));
                RectangleF bounds = new RectangleF(6F, 6F, width, height);
                graphics.FillRectangle(backBrush, bounds);
                graphics.DrawRectangle(Pens.White, bounds.X, bounds.Y, bounds.Width, bounds.Height);
                graphics.DrawString(text, font, textBrush, new RectangleF(bounds.X + 8F, bounds.Y + 2F, bounds.Width - 12F, bounds.Height - 4F), format);
            }
        }

        private static Color CaliperCaptionColor(string caption, string status, bool hasJudgment, Color defaultColor) =>
            caption != null && status == "OK" && !hasJudgment ? Color.FromArgb(225, 40, 50, 64) : defaultColor;

        private static string BuildCaliperCaption(string toolType, string status, bool hasJudgment,
            IReadOnlyDictionary<string, double> metrics, int? stationCount)
        {
            if (VisionPipelineNormalizer.NormalizeToolType(toolType) != "rotatedcaliper" || metrics == null
                || !metrics.TryGetValue("Caliper.MeasurementEstablished", out double established))
            {
                return null;
            }

            bool hasQualityDecision = metrics.TryGetValue("Caliper.QualityAccepted", out double qualityAccepted);
            if (status == "NG" && hasQualityDecision && qualityAccepted == 0d)
            {
                return Join(status, OpenVisionLanguageService.T("Workbench.Caliper.ReportFitRejected"),
                    Count("Caliper.UsedPointCount", "Workbench.Caliper.ReportUsedFormat"));
            }

            if (status != "OK")
            {
                return null;
            }

            string judgment = hasJudgment ? status : null;
            if (established == 0d)
            {
                return Join(judgment, OpenVisionLanguageService.T("Workbench.Caliper.ReportNotMeasured"),
                    Count("Caliper.ObservedPointCount", "Workbench.Caliper.ReportObservedFormat"));
            }

            if (!hasQualityDecision || qualityAccepted != 1d)
            {
                return Join(judgment, OpenVisionLanguageService.T("Workbench.Caliper.ReportNotMeasured"),
                    OpenVisionLanguageService.T("Workbench.Caliper.ReportDiagnosticOnly"));
            }

            return Join(judgment, OpenVisionLanguageService.T("Workbench.Caliper.ReportMeasured"),
                Count("Caliper.UsedPointCount", "Workbench.Caliper.ReportUsedFormat"));

            string Count(string metric, string key)
            {
                if (!metrics.TryGetValue(metric, out double points) || !double.IsFinite(points) || points < 0d)
                {
                    return null;
                }

                string value = points.ToString("0", CultureInfo.CurrentCulture);
                if (stationCount is int total && total >= points)
                {
                    value += "/" + total.ToString(CultureInfo.CurrentCulture);
                }
                return string.Format(CultureInfo.CurrentCulture, OpenVisionLanguageService.T(key), value);
            }

            static string Join(params string[] parts) => string.Join(" | ", parts.Where(part => !string.IsNullOrWhiteSpace(part)));
        }

        private static string BuildStepBadgeText(VisionPipelineStep step, VisionPipelineStepResultSummary summary)
        {
            if (summary == null || string.IsNullOrWhiteSpace(summary.Status))
            {
                return string.Empty;
            }

            List<string> parts = new List<string> { summary.Status };
            string metricText = BuildMetricText(step, summary);
            if (!string.IsNullOrWhiteSpace(metricText))
            {
                parts.Add(metricText);
            }

            if (IsFailureStatus(summary.Status) && !string.IsNullOrWhiteSpace(summary.Message))
            {
                parts.Add(TruncateText(summary.Message, 72));
            }

            return string.Join(" | ", parts.Where(part => !string.IsNullOrWhiteSpace(part)));
        }

        private static string BuildMetricText(VisionPipelineStep step, VisionPipelineStepResultSummary summary)
        {
            string metricName = ResolveMetricName(step, summary);
            if (string.IsNullOrWhiteSpace(metricName))
            {
                return string.Empty;
            }

            double metricValue = 0d;
            bool hasValue = summary?.Metrics != null && summary.Metrics.TryGetValue(metricName, out metricValue);
            string valueText = hasValue ? metricValue.ToString("0.###", CultureInfo.InvariantCulture) : "N/A";
            string label = VisionPipelineKnownMetrics.GetDisplayName(metricName);
            string criteriaText = BuildAcceptanceCriteriaText(step, metricName);
            return string.IsNullOrWhiteSpace(criteriaText)
                ? $"{label}: {valueText}"
                : $"{label}: {valueText} ({criteriaText})";
        }

        private static string ResolveMetricName(VisionPipelineStep step, VisionPipelineStepResultSummary summary)
        {
            if (!string.IsNullOrWhiteSpace(step?.AcceptanceMetricName))
            {
                return step.AcceptanceMetricName;
            }

            if (summary?.Metrics == null || summary.Metrics.Count == 0)
            {
                return string.Empty;
            }

            foreach (string metricName in VisionPipelineKnownMetrics.GetMetricNamesForTool(step?.ToolType))
            {
                if (summary.Metrics.ContainsKey(metricName))
                {
                    return metricName;
                }
            }

            return VisionPipelineKnownMetrics.OrderMetrics(summary.Metrics).FirstOrDefault().Key ?? string.Empty;
        }

        private static string BuildAcceptanceCriteriaText(VisionPipelineStep step, string metricName)
        {
            if (step == null
                || !step.UseAcceptance
                || string.IsNullOrWhiteSpace(metricName)
                || !string.Equals(step.AcceptanceMetricName, metricName, StringComparison.OrdinalIgnoreCase))
            {
                return string.Empty;
            }

            bool hasMinimum = step.UseAcceptanceMetricMinimum;
            bool hasMaximum = step.UseAcceptanceMetricMaximum;
            if (hasMinimum && hasMaximum)
            {
                if (Math.Abs(step.AcceptanceMetricMinimum - step.AcceptanceMetricMaximum) < 0.000001)
                {
                    return $"target = {step.AcceptanceMetricMinimum:0.###}";
                }

                return $"target {step.AcceptanceMetricMinimum:0.###}..{step.AcceptanceMetricMaximum:0.###}";
            }

            if (hasMinimum)
            {
                return $"target >= {step.AcceptanceMetricMinimum:0.###}";
            }

            if (hasMaximum)
            {
                return $"target <= {step.AcceptanceMetricMaximum:0.###}";
            }

            return string.Empty;
        }

        private static void DrawCenterMarker(Graphics graphics, PointF center, Size imageSize, Pen pen, Brush brush)
        {
            PointF point = ClampPoint(center, imageSize);
            const float radius = 4F;
            graphics.DrawLine(pen, point.X - radius, point.Y, point.X + radius, point.Y);
            graphics.DrawLine(pen, point.X, point.Y - radius, point.X, point.Y + radius);
            if (brush != null)
            {
                graphics.FillEllipse(brush, point.X - 2F, point.Y - 2F, 4F, 4F);
            }
        }

        private static void DrawOverlayLabel(Graphics graphics, string label, PointF anchor, Size imageSize, Brush textBrush, Brush textBackBrush, Font font)
        {
            if (string.IsNullOrWhiteSpace(label))
            {
                return;
            }

            PointF point = ClampPoint(anchor, imageSize);
            SizeF textSize = graphics.MeasureString(label, font);
            float x = Math.Min(Math.Max(point.X, 0), Math.Max(0, imageSize.Width - textSize.Width - 4));
            float y = Math.Max(0, point.Y - textSize.Height - 4);
            RectangleF background = new RectangleF(x, y, textSize.Width + 4, textSize.Height + 2);
            graphics.FillRectangle(textBackBrush, background);
            graphics.DrawString(label, font, textBrush, x + 2, y + 1);
        }

        private static RectangleF ClampRectangle(RectangleF rectangle, Size imageSize)
        {
            float x = Math.Max(0, Math.Min(rectangle.X, imageSize.Width));
            float y = Math.Max(0, Math.Min(rectangle.Y, imageSize.Height));
            float right = Math.Max(0, Math.Min(rectangle.Right, imageSize.Width));
            float bottom = Math.Max(0, Math.Min(rectangle.Bottom, imageSize.Height));
            return new RectangleF(x, y, Math.Max(0, right - x), Math.Max(0, bottom - y));
        }

        private static PointF ClampPoint(PointF point, Size imageSize)
        {
            return new PointF(
                Math.Max(0, Math.Min(point.X, imageSize.Width)),
                Math.Max(0, Math.Min(point.Y, imageSize.Height)));
        }

        private static Color ResolveOverlayColor(string status)
        {
            switch ((status ?? string.Empty).Trim().ToUpperInvariant())
            {
                case "OK":
                    return Color.FromArgb(0, 210, 120);
                case "NG":
                case "TIMEOUT":
                    return Color.FromArgb(235, 60, 60);
                case "RUN":
                    return Color.FromArgb(245, 160, 30);
                case "CANCEL":
                case "SKIP":
                    return Color.FromArgb(145, 150, 158);
                default:
                    return Color.FromArgb(60, 140, 220);
            }
        }

        private static Color ResolveOverlayTextBackColor(string status)
        {
            Color color = ResolveOverlayColor(status);
            return Color.FromArgb(190, Math.Max(0, color.R - 35), Math.Max(0, color.G - 35), Math.Max(0, color.B - 35));
        }

        private static bool IsFailureStatus(string status)
        {
            string normalized = (status ?? string.Empty).Trim().ToUpperInvariant();
            return normalized == "NG" || normalized == "TIMEOUT" || normalized == "CANCEL";
        }

        private static string TruncateText(string text, int maxLength)
        {
            if (string.IsNullOrWhiteSpace(text) || maxLength <= 0)
            {
                return string.Empty;
            }

            return text.Length <= maxLength
                ? text
                : text.Substring(0, Math.Max(0, maxLength - 3)) + "...";
        }
    }
}
