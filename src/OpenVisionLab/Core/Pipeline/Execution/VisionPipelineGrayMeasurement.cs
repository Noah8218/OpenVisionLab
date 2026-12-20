using OpenCvSharp;
using OpenVisionLab.Vision2D;
using OpenVisionLab.Vision2D.Pipeline;
using OpenVisionLab.Vision2D.Property;
using OpenVisionLab.Vision2D.Result;
using OpenVisionLab.Vision2D.Tool;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Threading;

namespace OpenVisionLab
{
    internal static class VisionPipelineGrayMeasurement
    {
        internal const string ConvertColorToGray = "ConvertColorToGray";
        internal const string MaskLayerParameter = "MaskLayer";
        private const string UseDiagnosticOverlays = nameof(RotatedCaliperTool.UseDiagnosticOverlays);
        private static readonly string[] CaliperFitMetrics =
        {
            "Caliper.RmsResidualPx", "Caliper.MaxResidualPx", "Caliper.RadiusPx", "Caliper.DiameterPx",
            "Caliper.CircleCoverageDegrees", "Caliper.MaximumCircleGapDegrees", "Caliper.LineCenterXPx",
            "Caliper.LineCenterYPx", "Caliper.LineNormalX", "Caliper.LineNormalY", "Caliper.LineSignedDistancePx"
        };

        internal static IVisionTool CreateTool(VisionPipelineStep step)
        {
            ReadHostOption(step, ConvertColorToGray);
            bool isCaliper = VisionPipelineNormalizer.NormalizeToolType(step.ToolType) == "rotatedcaliper";
            var profileMode = isCaliper ? VisionPipelineCaliperProfilePairsTool.ReadMode(step) : VisionPipelineCaliperProfilePairsTool.ProfileMode.Off;
            if (profileMode != VisionPipelineCaliperProfilePairsTool.ProfileMode.Off
                && !step.Parameters.Any(entry => string.Equals(entry.Key, nameof(RotatedCaliperToolProperty.StationCount), StringComparison.OrdinalIgnoreCase)
                    && int.TryParse(entry.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int count) && count >= 1))
            {
                throw new ArgumentException(OpenVisionLanguageService.T("Workbench.CaliperProfilePairs.StationCountRequired"));
            }

            bool diagnostics = isCaliper && ReadHostOption(step, UseDiagnosticOverlays);
            bool posedCaliper = isCaliper && ReadHostOption(step, VisionPipelineFixtureFrameService.ConsumeParameter);
            ReadHostOption(step, VisionPipelineNormalizer.AllowBranchInputParameter);
            ReadHostOption(step, VisionPipelineNormalizer.AllowBranchInputAlias);
            VisionPipelineStep sdkStep = new VisionPipelineStep { Name = step.Name, ToolType = step.ToolType };
            sdkStep.Artifacts.AddRange(step.Artifacts);
            foreach (KeyValuePair<string, string> parameter in step.Parameters)
            {
                if (string.Equals(parameter.Key, ConvertColorToGray, StringComparison.OrdinalIgnoreCase)
                    || VisionPipelineNormalizer.IsBranchInputParameter(parameter.Key)
                    || (isCaliper ? IsCaliperHostOption(parameter.Key) || VisionPipelineMatchRepeat.IsParameter(parameter.Key)
                        : IsMaskLayerParameter(parameter.Key) || VisionPipelineRegionMask.IsKey(parameter.Key)))
                {
                    continue;
                }

                sdkStep.Parameters.Add(parameter.Key, parameter.Value);
            }

            IVisionTool tool = VisionPipelineToolFactory.Create(sdkStep);
            if (tool is RotatedCaliperTool caliper)
            {
                caliper.UseDiagnosticOverlays = diagnostics;
            }

            if (posedCaliper && tool is RotatedCaliperTool posed && posed.property.Shape != CaliperShape.Line)
            {
                posed.Dispose();
                throw new ArgumentException("A posed RotatedCaliper requires Shape=Line.");
            }

            if (profileMode != VisionPipelineCaliperProfilePairsTool.ProfileMode.Off && tool is RotatedCaliperTool profileTool)
            {
                using (profileTool)
                {
                    return new VisionPipelineCaliperProfilePairsTool(profileTool.Name, profileTool.property, profileMode);
                }
            }
            return tool;
        }

        internal static string GetMaskLayer(VisionPipelineStep step)
        {
            if (VisionPipelineNormalizer.NormalizeToolType(step?.ToolType) != "grayregionstatistics")
            {
                return null;
            }

            string layer = step.Parameters.FirstOrDefault(parameter => IsMaskLayerParameter(parameter.Key)).Value?.Trim();
            return string.IsNullOrEmpty(layer) ? null : layer;
        }

        private static bool IsMaskLayerParameter(string key) =>
            string.Equals(key, MaskLayerParameter, StringComparison.OrdinalIgnoreCase);

        internal static bool ProducesMask(VisionPipelineStep step, bool inputIsMask)
        {
            if (step.InputDisplayOnly || step.OutputDisplayOnly)
            {
                return false;
            }

            string tool = VisionPipelineNormalizer.NormalizeToolType(step.ToolType);
            return tool switch
            {
                "hsvrange" or "hsv" or "hsvmask" or "colorhsv" or "colormask" => true,
                "labcolorrange" or "localspotrange" => true,
                "blob" => VisionPipelineNormalizer.IsBlobMaskOutput(step),
                "morphology" => inputIsMask,
                "threshold" => IsBinaryThreshold(step),
                "referencedifference" => step.Parameters.Any(p =>
                    string.Equals(p.Key, "ReferenceIntermediate", StringComparison.OrdinalIgnoreCase)
                    && string.Equals(p.Value?.Trim(), nameof(ReferenceIntermediate.ValidMask), StringComparison.OrdinalIgnoreCase)),
                _ => false
            };
        }

        private static bool IsBinaryThreshold(VisionPipelineStep step)
        {
            ThresholdToolMode mode = ReadEnum(step, nameof(ThresholdToolProperty.Mode), ThresholdToolMode.Threshold);
            if (mode == ThresholdToolMode.Range)
            {
                return true;
            }

            ThresholdTypes type = mode == ThresholdToolMode.Adaptive
                ? ReadEnum(step, nameof(ThresholdToolProperty.AdaptiveThresholdType), ThresholdTypes.Binary)
                : ReadEnum(step, nameof(ThresholdToolProperty.ThresholdType), ThresholdTypes.Binary);
            if (mode == ThresholdToolMode.Threshold)
            {
                type &= ~(ThresholdTypes.Otsu | ThresholdTypes.Triangle);
            }

            return (mode == ThresholdToolMode.Threshold || mode == ThresholdToolMode.Adaptive)
                && type is ThresholdTypes.Binary or ThresholdTypes.BinaryInv;
        }

        private static T ReadEnum<T>(VisionPipelineStep step, string key, T fallback) where T : struct, Enum
        {
            string value = step.Parameters.FirstOrDefault(parameter => string.Equals(parameter.Key, key, StringComparison.OrdinalIgnoreCase)).Value;
            return Enum.TryParse(value, true, out T parsed) ? parsed : fallback;
        }

        internal static bool IsValidMask(Mat mask, Mat input) =>
            mask != null && !mask.IsDisposed && mask.Dims == 2 && !mask.Empty() && mask.Type() == MatType.CV_8UC1
            && mask.Width == input.Width && mask.Height == input.Height;

        internal static VisionToolResult ExecuteMasked(
            GrayRegionStatisticsTool tool, Mat gray, Mat mask, string maskLayer, CancellationToken cancellationToken)
        {
            Stopwatch stopwatch = Stopwatch.StartNew();
            GrayRegionStatisticsToolProperty settings = tool.property;
            Rect roi = settings.UseRoi ? settings.Roi : new Rect(0, 0, gray.Width, gray.Height);
            if ((long)roi.X + roi.Width > gray.Width || (long)roi.Y + roi.Height > gray.Height)
            {
                return VisionToolResult.Failed(VisionToolErrorCode.InvalidRoi, OpenVisionLanguageService.T("Workbench.MaskStatistics.OutsideRoi"), stopwatch.Elapsed);
            }

            using Mat grayRoi = settings.UseRoi ? new Mat(gray, roi) : null;
            using Mat maskRoi = settings.UseRoi ? new Mat(mask, roi) : null;
            GrayRegionStatisticsEvidence evidence = GrayRegionStatisticsTool.MeasureMasked(
                grayRoi ?? gray, maskRoi ?? mask, lowClipThreshold: settings.LowClipThreshold,
                highClipThreshold: settings.HighClipThreshold, cancellationToken: cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            if (!evidence.HasSamples)
            {
                string message = string.Format(CultureInfo.CurrentCulture, OpenVisionLanguageService.T("Workbench.MaskStatistics.Empty"), maskLayer);
                VisionToolResult empty = VisionPipelineJudgment.Unmeasured(message, stopwatch.Elapsed);
                empty.Metrics["GrayRegion.PixelCount"] = 0d;
                return empty;
            }

            var metrics = new Dictionary<string, double>
            {
                ["GrayRegion.PixelCount"] = evidence.PixelCount,
                ["GrayRegion.RoiX"] = roi.X,
                ["GrayRegion.RoiY"] = roi.Y,
                ["GrayRegion.RoiWidth"] = roi.Width,
                ["GrayRegion.RoiHeight"] = roi.Height,
                ["GrayRegion.LowClipThreshold"] = evidence.LowClipThreshold,
                ["GrayRegion.HighClipThreshold"] = evidence.HighClipThreshold,
                ["GrayRegion.LowClippedCount"] = evidence.LowClippedCount,
                ["GrayRegion.HighClippedCount"] = evidence.HighClippedCount,
                ["GrayRegion.LowClippedRatio"] = evidence.LowClippedRatio,
                ["GrayRegion.HighClippedRatio"] = evidence.HighClippedRatio,
                ["GrayRegion.P05"] = evidence.P05,
                ["GrayRegion.P95"] = evidence.P95,
                ["GrayRegion.RobustContrast"] = evidence.RobustContrast,
                ["GrayRegion.HorizontalPairCount"] = evidence.HorizontalPairCount,
                ["GrayRegion.VerticalPairCount"] = evidence.VerticalPairCount
            };
            if (evidence.MeanAbsDx.HasValue) { metrics["GrayRegion.MeanAbsDx"] = evidence.MeanAbsDx.Value; }
            if (evidence.MeanAbsDy.HasValue) { metrics["GrayRegion.MeanAbsDy"] = evidence.MeanAbsDy.Value; }
            VisionToolResult result = VisionToolResult.Passed(gray.Clone(), stopwatch.Elapsed, metrics);
            AddRectangle(result, new RectangleF(roi.X, roi.Y, roi.Width, roi.Height),
                OpenVisionLanguageService.T("Workbench.MaskStatistics.RoiOverlay"));
            return result;
        }

        internal static bool TryPrepareInput(VisionPipelineStep step, Mat input, out Mat converted, out string error)
        {
            error = string.Empty;
            bool supportedColor = IsSupportedColor(input);
            if (TryConvertInput(input, supportedColor && ReadHostOption(step, ConvertColorToGray), out converted))
            {
                return true;
            }

            string action = supportedColor
                ? $"Use a Gray8 input layer or set {ConvertColorToGray}=true for this step."
                : "Use a two-dimensional Gray8 input layer. Automatic conversion supports only 8-bit BGR or BGRA.";
            error = $"{step.ToolType} requires a two-dimensional Gray8 (CV_8UC1) image. Input is {input.Type()} ({input.Dims}D). {action}";
            return false;
        }

        internal static bool TryConvertInput(Mat input, bool convertColor, out Mat converted)
        {
            converted = null;
            MatType type = input.Type();
            if (input.Dims == 2 && type == MatType.CV_8UC1)
            {
                return true;
            }

            if (convertColor && IsSupportedColor(input))
            {
                ImageChannelOrder order = type == MatType.CV_8UC3 ? ImageChannelOrder.Bgr : ImageChannelOrder.Bgra;
                converted = OpenCvHelper.CreateGray8(input, order);
                return true;
            }

            return false;
        }

        private static bool IsSupportedColor(Mat input) =>
            input.Dims == 2 && (input.Type() == MatType.CV_8UC3 || input.Type() == MatType.CV_8UC4);

        internal static void CaptureEvidence(IVisionTool tool, VisionToolResult result)
        {
            if (tool is GrayRegionStatisticsTool gray && gray.LatestStatistics != null)
            {
                Rect roi = gray.LatestStatistics.AppliedRoi;
                AddRectangle(result, new RectangleF(roi.X, roi.Y, roi.Width, roi.Height), "Gray statistics ROI / input px");
            }
            else if (tool is RotatedCaliperTool caliper && result.CaliperMeasurement is CaliperMeasurementEvidence evidence)
            {
                if (evidence.Acceptance != CaliperAcceptance.Accepted)
                {
                    foreach (string key in CaliperFitMetrics)
                    {
                        result.Metrics.Remove(key);
                    }
                }

                CaptureCaliperOverlays(caliper, result, evidence);
                if (result.Success && evidence.Acceptance == CaliperAcceptance.Rejected)
                {
                    VisionPipelineJudgment.MarkNg(result, "Caliper quality rejected: " + evidence.Reason);
                }
            }
        }

        internal static bool IsCaliperHostOption(string key) =>
            string.Equals(key, UseDiagnosticOverlays, StringComparison.OrdinalIgnoreCase)
            || VisionPipelineFeatureRoi.IsKey(key)
            || VisionPipelineCaliperProfilePairsTool.IsModeParameter(key)
            || string.Equals(key, VisionPipelineFixtureFrameService.ConsumeParameter, StringComparison.OrdinalIgnoreCase)
            || string.Equals(key, VisionPipelineFixtureFrameService.FrameNameParameter, StringComparison.OrdinalIgnoreCase);

        internal static bool ReadHostOption(VisionPipelineStep step, string key)
        {
            bool? option = null;
            foreach (KeyValuePair<string, string> parameter in step.Parameters)
            {
                if (!string.Equals(parameter.Key, key, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (option.HasValue)
                {
                    throw new ArgumentException($"'{key}' must be specified only once.");
                }

                if (!bool.TryParse(parameter.Value, out bool parsed))
                {
                    throw new ArgumentException($"'{key}' expects True or False.");
                }

                option = parsed;
            }

            return option ?? false;
        }

        private static void CaptureCaliperOverlays(RotatedCaliperTool caliper, VisionToolResult result, CaliperMeasurementEvidence evidence)
        {
            // The SDK overlay stream can contain an unqualified fit. The SDK evidence remains intact.
            result.Overlays.Clear();
            RotatedCaliperToolProperty settings = caliper.property;
            bool circleLabelsOnRight = settings.CenterX + settings.Radius + 100D <= evidence.InputImageSize.Width;
            AddScanBounds(settings, result, evidence);
            if (evidence.Shape == CaliperShape.Circle)
            {
                AddCircle(result, settings.CenterX, settings.CenterY, settings.Radius, true, circleLabelsOnRight);
            }

            if (evidence.Acceptance == CaliperAcceptance.Accepted)
            {
                if (evidence.Circle is CaliperCircleGeometry circle)
                {
                    AddCircle(result, circle.CenterX, circle.CenterY, circle.Radius, false, circleLabelsOnRight);
                }
                else if (VisionPipelineGeometryFeatureStore.Get(result).FirstOrDefault(feature => feature.Kind == VisionPipelineGeometryKind.Segment) is { } segment)
                {
                    AddLine(result, segment.X1, segment.Y1, segment.X2, segment.Y2,
                        OpenVisionLanguageService.T("Workbench.Caliper.FittedSegment"));
                }
            }

            HashSet<int> used = new HashSet<int>(evidence.UsedPointIds);
            VisionToolOverlay usedPoints = new VisionToolOverlay { Kind = VisionToolOverlayKind.Points };
            foreach (CaliperStationEvidence station in evidence.Stations)
            {
                Point2d center = station.StationCenter;
                Point2d normal = station.ScanNormal;
                if (caliper.UseDiagnosticOverlays)
                {
                    double halfScan = settings.ScanLength / 2D;
                    AddLine(result, center.X - normal.X * halfScan, center.Y - normal.Y * halfScan,
                        center.X + normal.X * halfScan, center.Y + normal.Y * halfScan);
                }

                const double marker = 2.75D;
                if (station.EdgePoint is Point2d hit)
                {
                    if (used.Contains(station.StationId))
                    {
                        usedPoints.Points.Add(new PointF((float)hit.X, (float)hit.Y));
                    }
                    else
                    {
                        AddLine(result, hit.X - marker, hit.Y - marker, hit.X + marker, hit.Y + marker);
                        AddLine(result, hit.X - marker, hit.Y + marker, hit.X + marker, hit.Y - marker);
                    }
                }
                else
                {
                    // Two tangential ticks mark the empty scan without inventing a hit.
                    // On a circle, draw them toward the outside of the sampling path to keep the ring clear.
                    double offset = evidence.Shape == CaliperShape.Circle ? settings.ScanLength / 2D : 0D;
                    center = new Point2d(center.X + normal.X * offset, center.Y + normal.Y * offset);
                    double dx = normal.Y * marker;
                    double dy = normal.X * marker;
                    double nx = normal.X * marker;
                    double ny = normal.Y * marker;
                    AddLine(result, center.X - nx - dx, center.Y - ny + dy, center.X - nx + dx, center.Y - ny - dy);
                    AddLine(result, center.X + nx - dx, center.Y + ny + dy, center.X + nx + dx, center.Y + ny - dy);
                }
            }

            if (usedPoints.Points.Count > 0)
            {
                result.Overlays.Add(usedPoints);
            }
        }

        private static void AddCircle(VisionToolResult result, double x, double y, double radius, bool initial, bool labelsOnRight)
        {
            const int segments = 64;
            double increment = 2D * Math.PI / segments;
            for (int index = 0; index < segments; index += initial ? 2 : 1)
            {
                double start = index * increment;
                double end = start + increment;
                AddLine(result, x + radius * Math.Cos(start), y + radius * Math.Sin(start),
                    x + radius * Math.Cos(end), y + radius * Math.Sin(end));
            }

            // Anchor both captions beyond the contour on the side with room for the label.
            double direction = labelsOnRight ? 1D : -1D;
            double side = initial ? -1D : 1D;
            double contourOffset = radius / Math.Sqrt(2D);
            double anchorX = x + radius + 14D;
            if (!labelsOnRight)
            {
                anchorX = Math.Max(24D, x - radius - 72D);
            }
            double anchorY = y + side * (radius + 20D);
            AddLine(result, x + direction * contourOffset, y + side * contourOffset, anchorX, anchorY);
            AddLine(result, anchorX, anchorY, anchorX + direction * 24D, anchorY,
                OpenVisionLanguageService.T(initial ? "Workbench.Caliper.InitialCircle" : "Workbench.Caliper.FittedCircle"));
        }

        private static void AddLine(VisionToolResult result, double x1, double y1, double x2, double y2, string label = "")
        {
            result.Overlays.Add(new VisionToolOverlay
            {
                Kind = VisionToolOverlayKind.Line,
                Label = label,
                Start = new PointF((float)x1, (float)y1),
                End = new PointF((float)x2, (float)y2)
            });
        }

        private static void AddScanBounds(RotatedCaliperToolProperty settings, VisionToolResult result, CaliperMeasurementEvidence evidence)
        {
            if (evidence.Stations.Count == 0)
            {
                return;
            }

            double halfScan = settings.ScanLength / 2D;
            double halfTangent = settings.TangentWidth / 2D;
            double minX = double.PositiveInfinity, minY = double.PositiveInfinity;
            double maxX = double.NegativeInfinity, maxY = double.NegativeInfinity;
            foreach (CaliperStationEvidence station in evidence.Stations)
            {
                double halfX = Math.Abs(station.ScanNormal.X) * halfScan + Math.Abs(station.ScanNormal.Y) * halfTangent;
                double halfY = Math.Abs(station.ScanNormal.Y) * halfScan + Math.Abs(station.ScanNormal.X) * halfTangent;
                minX = Math.Min(minX, station.StationCenter.X - halfX);
                minY = Math.Min(minY, station.StationCenter.Y - halfY);
                maxX = Math.Max(maxX, station.StationCenter.X + halfX);
                maxY = Math.Max(maxY, station.StationCenter.Y + halfY);
            }

            string label = evidence.Shape == CaliperShape.Line ? OpenVisionLanguageService.T("Workbench.Caliper.ScanBounds") : string.Empty;
            AddRectangle(result, new RectangleF((float)minX, (float)minY, (float)(maxX - minX), (float)(maxY - minY)), label);
        }

        private static void AddRectangle(VisionToolResult result, RectangleF bounds, string label)
        {
            result.Overlays.Add(new VisionToolOverlay
            {
                Kind = VisionToolOverlayKind.Rectangle,
                Label = label,
                Bounds = bounds,
                Center = new PointF(bounds.X + bounds.Width / 2F, bounds.Y + bounds.Height / 2F)
            });
        }
    }
}
