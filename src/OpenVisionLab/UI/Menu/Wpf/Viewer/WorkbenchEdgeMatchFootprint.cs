using OpenCvSharp;
using OpenVisionLab.Common;
using OpenVisionLab.Vision2D;
using OpenVisionLab.Vision2D.Result;
using OpenVisionLab.Vision2D.Tool;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace OpenVisionLab
{
    internal static class WorkbenchEdgeMatchFootprint
    {
        internal static Bitmap CreateCleanModelImage(Bitmap source, VisionPipelineStepResultSummary result)
        {
            if (source == null || result is not { Executed: true, Skipped: false, IsToolError: false, IsNoDetection: false }
                || source.Width != result.ResultImageWidth || source.Height != result.ResultImageHeight
                || result.EdgeBasedMatchingDiagnostics is not { State: "Success", ModelPoints.Count: > 0 } evidence
                || result.EdgeMatchingPoses.Count == 0 || result.EdgeMatchingPoses.Any(pose => Math.Abs(pose.Scale - 1D) > 0.000001D))
            {
                return null;
            }

            // The diagnostics expose the original taught model. The SDK resamples points for scaled templates.
            using Mat image = source.ToMat();
            OpenCvHelper.SetImageChannel3(image);
            foreach (MatchingPose pose in result.EdgeMatchingPoses)
            {
                double radians = Math.Round(pose.Angle, 6) * Math.PI / 180D;
                double cos = Math.Cos(radians);
                double sin = Math.Sin(radians);
                double templateCenterX = evidence.TemplateWidth / 2D - evidence.ModelCenter.X;
                double templateCenterY = evidence.TemplateHeight / 2D - evidence.ModelCenter.Y;
                double modelCenterX = pose.Center.X - (templateCenterX * cos + templateCenterY * sin);
                double modelCenterY = pose.Center.Y - (-templateCenterX * sin + templateCenterY * cos);
                foreach (PointF point in evidence.ModelPoints)
                {
                    double offsetX = Math.Round(point.X - evidence.ModelCenter.X);
                    double offsetY = Math.Round(point.Y - evidence.ModelCenter.Y);
                    int x = (int)Math.Round(modelCenterX + Math.Round(offsetX * cos + offsetY * sin));
                    int y = (int)Math.Round(modelCenterY + Math.Round(-offsetX * sin + offsetY * cos));
                    if (x >= 0 && y >= 0 && x < image.Width && y < image.Height)
                        Cv2.Circle(image, new OpenCvSharp.Point(x, y), 1, new Scalar(50, 205, 50), -1, LineTypes.AntiAlias);
                }
                Cv2.Circle(image, new OpenCvSharp.Point((int)Math.Round(pose.Center.X), (int)Math.Round(pose.Center.Y)), 4, Scalar.Red, -1);
            }
            return image.ToBitmap();
        }

        internal static IEnumerable<OpenVisionMainPaneOverlay> Overlays(VisionPipelineStepResultSummary result)
        {
            if (result?.EdgeBasedMatchingDiagnostics == null) { yield break; }
            foreach (VisionToolOverlay overlay in result.Overlays)
            {
                PointF[] corners = Corners(result, overlay, out double? scale);
                if (corners != null) { yield return new(VisionPipelineOverlayMergeService.CloneOverlay(overlay), false, false, Footprint: corners, MatchScale: scale); }
            }
        }

        internal static PointF[] Corners(VisionPipelineStepResultSummary result, VisionToolOverlay overlay, out double? scale)
        {
            scale = null;
            if (result is not { Executed: true, Skipped: false, IsToolError: false, IsNoDetection: false }
                || result.EdgeBasedMatchingDiagnostics is not { State: "Success", TemplateWidth: > 0, TemplateHeight: > 0 } evidence
                || overlay.Kind != VisionToolOverlayKind.Rectangle)
            {
                return null;
            }

            MatchingPose pose = result.EdgeMatchingPoses.FirstOrDefault(match =>
                match.Center.X == overlay.Center.X && match.Center.Y == overlay.Center.Y && match.Angle == overlay.Angle);
            if (pose == null || !float.IsFinite(pose.Center.X) || !float.IsFinite(pose.Center.Y)
                || !double.IsFinite(pose.Angle) || !double.IsFinite(pose.Scale) || pose.Scale <= 0)
            {
                return null;
            }

            scale = pose.Scale;
            double halfWidth = evidence.TemplateWidth * pose.Scale / 2;
            double halfHeight = evidence.TemplateHeight * pose.Scale / 2;
            double radians = pose.Angle * Math.PI / 180;
            double cos = Math.Cos(radians);
            double sin = Math.Sin(radians);
            // Positive SDK angles rotate counter-clockwise in image coordinates, where Y grows down.
            PointF Transform(double x, double y) => new((float)(pose.Center.X + x * cos + y * sin), (float)(pose.Center.Y - x * sin + y * cos));
            return new[] { Transform(-halfWidth, -halfHeight), Transform(halfWidth, -halfHeight),
                Transform(halfWidth, halfHeight), Transform(-halfWidth, halfHeight) };
        }
    }
}
