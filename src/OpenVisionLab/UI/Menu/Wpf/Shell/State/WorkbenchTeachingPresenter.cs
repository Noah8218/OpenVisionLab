using OpenVisionLab.Contracts;
using OpenVisionLab.Vision2D.Pipeline;
using OpenVisionLab.Vision2D.Tool;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using Frame = OpenVisionLab.VisionPipelineFixtureFrameService;
using Metrics = OpenVisionLab.VisionPipelineKnownMetrics;
using Repeat = OpenVisionLab.VisionPipelineMatchRepeat;
using Positions = OpenVisionLab.VisionPipelineMultiMatchMeanService;
using static OpenVisionLab.VisionPipelineStepLinks;

namespace OpenVisionLab
{
    internal static class WorkbenchTeachingPresenter
    {
        private static string Caption(string key, params object[] args) =>
            string.Format(CultureInfo.CurrentCulture, OpenVisionLanguageService.T("Workbench.Teaching." + key), args);

        private static bool Current(VisionPipelineStepResultSummary result) =>
            result is { Executed: true, Skipped: false, IsToolError: false, IsNoDetection: false } && (result.Success || result.IsAcceptanceNg);

        private static bool Flag(VisionPipelineStep step, string name) =>
            bool.TryParse(Read(step, name), out bool enabled) && enabled;

        internal static string Describe(VisionPipelineStep step, VisionPipelineStepResultSummary result, VisionToolTemplateStatus template)
        {
            if (step == null) { return string.Empty; }
            List<string> lines = new();
            bool current = Current(result);
            string state = Caption(current ? "Used" : "Pending");
            if (template != null && !string.IsNullOrWhiteSpace(template.Path))
            {
                lines.Add(Caption("Template", step.InputLayer, System.IO.Path.GetFileName(template.Path),
                    template.IsReady ? state : OpenVisionLanguageService.T("Workbench.Tool.TemplateMissing")));
            }
            string x = Read(step, Frame.ReferenceXParameter), y = Read(step, Frame.ReferenceYParameter);
            if (Repeat.IsEnabled(step) || Read(step, Positions.RelativeRoiParameter).Length != 0)
            {
                x = Read(step, Positions.ReferenceXParameter);
                y = Read(step, Positions.ReferenceYParameter);
            }
            if (x.Length > 0 && y.Length > 0 && (Frame.IsProducer(step) || Repeat.IsEnabled(step) || Read(step, Positions.RelativeRoiParameter).Length != 0))
            {
                lines.Add(Caption("Point", step.InputLayer, x, y, state));
            }
            if (Frame.IsConsumer(step))
            {
                lines.Add(Caption("Frame", Frame.GetFrameName(step), current && result.Metrics.ContainsKey(Metrics.FixtureCenterX)
                    ? state : Caption("Pending")));
            }
            bool layout = VisionPipelineGeometryMeasureService.TryGetMode(step, out var mode) && mode == GeometryMeasurementMode.FeatureLayout;
            string points = Read(step, layout ? VisionPipelineFeatureLayoutService.SitesParameter : VisionPipelinePointFixtureService.ReferencePointsParameter);
            if (points.Length > 0)
            {
                string[] sites = points.Split(';');
                string source = layout ? Read(step, "SourceStepA") : step.InputLayer;
                string metric = layout ? "Layout.PresentCount" : Metrics.PointFitPairCount;
                string applied = current && result.Metrics.TryGetValue(metric, out double used)
                    ? OpenVisionLanguageService.T("Workbench.Metric." + metric) + $" {used:0}/{sites.Length}" : Caption("Pending");
                string sample = sites.Length > 4 ? string.Join("; ", sites.Take(4)) + " …" : points;
                lines.Add(Caption("Points", source, sample, applied));
            }
            int count = VisionPipelineAppToolFactory.GetRectList(step.Parameters, "CvMASKS", null).Count(rect => rect.Width > 0 && rect.Height > 0);
            if (count > 0 || Flag(step, "USE_MASKING"))
            {
                string maskState = Caption(count == 0 ? "Empty" : "Pending");
                // A mask can reject the last candidate. Keep that evidence even on a no-result run.
                if (count > 0 && result is { Executed: true, Skipped: false, ObjectResults.Count: > 0 })
                {
                    int excluded = result.ObjectResults.Count(item => Same(item.RejectReasonCode, "Masked"));
                    maskState = OpenVisionLanguageService.T("Workbench.Results.Rejected") + $" {excluded}/{result.ObjectResults.Count}";
                }
                lines.Add(Caption("Masks", step.InputLayer, count, maskState));
            }
            string layer = VisionPipelineGrayMeasurement.GetMaskLayer(step);
            if (layer != null)
            {
                string maskStatus = result is { Executed: true, Skipped: false, IsToolError: false }
                    && result.Metrics.TryGetValue("GrayRegion.PixelCount", out double pixels)
                    ? Caption("Pixels", pixels) : Caption("Pending");
                lines.Add(Caption("Layer", layer, maskStatus));
            }
            string mask = Read(step, Repeat.MaskStep);
            if (Repeat.IsEnabled(step) && mask.Length != 0) { lines.Add(Caption("Layer", mask, state)); }
            return string.Join(Environment.NewLine, lines);
        }

        internal static bool HasSingleFixtureRoi(VisionPipelineStep step)
        {
            if (step?.Enabled != true || !Flag(step, "USE_ROI") || Flag(step, "USE_MULTI_ROI")
                || Repeat.IsEnabled(step) || Read(step, Positions.RelativeRoiParameter).Length > 0
                || VisionPipelineFeatureRoi.Configured(step)) return false;

            var region = VisionPipelineAppToolFactory.GetRect(step.Parameters, "CvROI", default);
            return region.Width > 0 && region.Height > 0;
        }

        internal static void AddOverlays(List<OpenVisionMainPaneOverlay> overlays, VisionPipelineStep step,
            VisionPipelineStepResultSummary result, bool normalized = false, bool showDisplacement = false)
        {
            void Rectangles(IEnumerable<OpenCvSharp.Rect> regions, string label, bool mask = false)
            {
                int index = 0;
                foreach (var rect in regions.Where(r => r.Width > 0 && r.Height > 0))
                {
                    overlays.Add(new(new VisionToolOverlay
                    {
                        Kind = VisionToolOverlayKind.Rectangle,
                        Bounds = new RectangleF(rect.X, rect.Y, rect.Width, rect.Height),
                        Label = label + " " + (++index).ToString(CultureInfo.InvariantCulture)
                    }, true, false, IsRejected: mask));
                }
            }

            void Point(double x, double y, string label, bool projected) =>
                overlays.Add(new(new VisionToolOverlay { Kind = VisionToolOverlayKind.Point, Center = new PointF((float)x, (float)y), Label = label },
                    true, false, IsProjection: projected));

            void Polygon(PointF[] corners, string label)
            {
                for (int i = 0; i < corners.Length; i++)
                {
                    overlays.Add(new(new VisionToolOverlay
                    {
                        Kind = VisionToolOverlayKind.Line, Start = corners[i], End = corners[(i + 1) % corners.Length],
                        Label = i == 0 ? label : string.Empty
                    }, true, false, IsProjection: true));
                }
            }

            bool relative = Read(step, Positions.RelativeRoiParameter).Length > 0;
            bool repeat = Repeat.IsEnabled(step) || relative;
            bool fixture = Frame.IsConsumer(step) || normalized;
            if (!normalized)
            {
                Rectangles(VisionPipelineAppToolFactory.GetRectList(step.Parameters, "CvMASKS", null), Caption("Mask"), true);
                if (Frame.IsProducer(step) || repeat)
                {
                    if (double.TryParse(Read(step, repeat ? Positions.ReferenceXParameter : Frame.ReferenceXParameter), NumberStyles.Float, CultureInfo.InvariantCulture, out double x)
                        && double.TryParse(Read(step, repeat ? Positions.ReferenceYParameter : Frame.ReferenceYParameter), NumberStyles.Float, CultureInfo.InvariantCulture, out double y)
                        && double.IsFinite(x) && double.IsFinite(y))
                    {
                        Point(x, y, Caption("Reference"), false);
                    }
                }
            }
            if (!relative && !Flag(step, "USE_ROI")) { return; }
            if (!relative && Flag(step, "USE_MULTI_ROI"))
            {
                if (!normalized) { Rectangles(VisionPipelineAppToolFactory.GetRectList(step.Parameters, "CvROIS", null), "ROI"); }
                return;
            }
            var region = VisionPipelineAppToolFactory.GetRect(step.Parameters, relative ? Positions.RelativeRoiParameter : "CvROI", default);
            if (region.Width <= 0 || region.Height <= 0) { return; }
            Rectangles(new[] { region }, fixture || repeat ? Caption("ReferenceRoi") : "ROI");
            if (!Current(result) && !(showDisplacement && fixture && !normalized && !repeat && result is { Executed: true, Skipped: false })) { return; }
            if (repeat && !normalized)
            {
                foreach (var item in result.InstanceResults.Where(r => r.RoiWidth > 0 && r.RoiHeight > 0))
                {
                    var rect = new RectangleF((float)(-item.RoiWidth / 2), (float)(-item.RoiHeight / 2), (float)item.RoiWidth, (float)item.RoiHeight);
                    Polygon(OpenVisionPipelineReviewFixturePresenter.TransformReferenceRoi(rect, 0, 0, item.RoiCenterX, item.RoiCenterY, item.RoiAngle, 1),
                        Caption("Projection") + " " + item.InstanceId);
                }
                return;
            }
            if (!fixture) { return; }
            bool Metric(string key, out double value) => result.Metrics.TryGetValue(key, out value) && double.IsFinite(value);
            if (!Metric(Metrics.FixtureCenterX, out double cx) || !Metric(Metrics.FixtureCenterY, out double cy)
                || !Metric(Metrics.FixtureOffsetX, out double dx) || !Metric(Metrics.FixtureOffsetY, out double dy)) { return; }
            double rx = cx - dx, ry = cy - dy;
            RectangleF bounds = new(region.X, region.Y, region.Width, region.Height);
            if (!showDisplacement)
            {
                Point(rx, ry, Caption("Reference"), false);
                Point(cx, cy, Caption("Current"), true);
            }
            if (normalized && Metric(Metrics.FixtureAngleDelta, out double angle) && Metric(Metrics.FixtureScaleRatio, out double scale) && scale > 0)
            {
                Polygon(OpenVisionPipelineReviewFixturePresenter.TransformReferenceRoi(bounds, rx, ry, cx, cy, angle, scale), Caption("Projection"));
            }
            else if (!normalized && Metric(Metrics.FixtureEffectiveRoiX, out double left) && Metric(Metrics.FixtureEffectiveRoiY, out double top))
            {
                // The translation-only runtime rounds to integer pixels. Use its actual rectangle.
                Polygon(OpenVisionPipelineReviewFixturePresenter.TransformReferenceRoi(bounds, region.X, region.Y, left, top, 0, 1), Caption("Projection"));
            }
            else { return; }

            if (showDisplacement)
            {
                Point(rx, ry, Caption("Reference"), false);
                Point(cx, cy, Caption("Current"), true);
                overlays.Add(new(new VisionToolOverlay
                {
                    Kind = VisionToolOverlayKind.Line, Start = new PointF((float)rx, (float)ry), End = new PointF((float)cx, (float)cy),
                    Label = Caption("FixtureDisplacement", dx, dy)
                }, true, false, IsProjection: true, IsFixtureDisplacement: true));
            }
        }
    }
}
