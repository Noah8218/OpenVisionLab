using OpenVisionLab.Core.Geometry2D;
using OpenVisionLab.Vision2D.Blob;
using OpenVisionLab.Vision2D.Pipeline;
using OpenVisionLab.Vision2D.Property;
using OpenVisionLab.Vision2D.Result;
using OpenVisionLab.Vision2D.Tool;
using OpenCvSharp;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using MatchingEvidence = OpenVisionLab.Vision2D.Result.MatchingPose;

namespace OpenVisionLab
{
    public enum VisionPipelineGeometryKind
    {
        Point,
        Segment,
        Circle
    }

    public sealed class VisionPipelineGeometryFeatureResult
    {
        public string SourceStep { get; set; } = string.Empty;
        public string FeatureName { get; set; } = string.Empty;
        public VisionPipelineGeometryKind Kind { get; set; }
        public string CoordinateLayer { get; set; } = string.Empty;
        public int ImageWidth { get; set; }
        public int ImageHeight { get; set; }
        public double X1 { get; set; }
        public double Y1 { get; set; }
        public double X2 { get; set; }
        public double Y2 { get; set; }
        public double CenterX { get; set; }
        public double CenterY { get; set; }
        public double RadiusPx { get; set; }
        internal double? BoundsWidthPx { get; set; }
        internal double? BoundsHeightPx { get; set; }
        public int SupportCount { get; set; }
        public double SupportRatio { get; set; }
        public double CoverageDeg { get; set; }
        public double FitResidualPx { get; set; }

        public string Identity => $"{SourceStep}/{FeatureName}";
        public string GeometryText => Kind == VisionPipelineGeometryKind.Point
            ? $"({CenterX:0.###}, {CenterY:0.###})"
            : Kind == VisionPipelineGeometryKind.Segment
                ? $"({X1:0.###}, {Y1:0.###}) -> ({X2:0.###}, {Y2:0.###})"
                : $"C({CenterX:0.###}, {CenterY:0.###}) R={RadiusPx:0.###}";
        public string QualityText => $"support {SupportCount} / {SupportRatio:0.###}, residual {FitResidualPx:0.###}px";

        public VisionPipelineGeometryFeatureResult Clone()
        {
            return (VisionPipelineGeometryFeatureResult)MemberwiseClone();
        }
    }

    internal static class VisionPipelineGeometryFeatureCatalog
    {
        public static IEnumerable<(string FeatureName, VisionPipelineGeometryKind Kind)> GetDeclaredFeatures(
            VisionPipelineStep step, IReadOnlyList<VisionPipelineStep> earlier = null)
        {
            if (VisionPipelineMatchRepeat.IsEnabled(step))
            {
                // Only explicitly assigned sites can be selected across runs.
                if (earlier != null)
                {
                    foreach (var feature in VisionPipelineMatchRepeat.DeclaredFeatures(step, earlier)) { yield return feature; }
                }
                yield break;
            }
            string type = VisionPipelineNormalizer.NormalizeToolType(step?.ToolType);
            if (type == "line" || type == "linegauge")
            {
                yield return ("Segment", VisionPipelineGeometryKind.Segment);
                yield return ("Start", VisionPipelineGeometryKind.Point);
                yield return ("End", VisionPipelineGeometryKind.Point);
                yield return ("Midpoint", VisionPipelineGeometryKind.Point);
            }
            else if (type == "caliperedgepair")
            {
                yield return ("Start", VisionPipelineGeometryKind.Point);
                yield return ("End", VisionPipelineGeometryKind.Point);
                yield return ("Midpoint", VisionPipelineGeometryKind.Point);
            }
            else if (type == "rotatedcaliper")
            {
                if (VisionPipelineCaliperProfilePairsTool.IsEnabled(step)) { yield break; }
                string shape = step.Parameters.FirstOrDefault(parameter =>
                    string.Equals(parameter.Key, nameof(RotatedCaliperToolProperty.Shape), StringComparison.OrdinalIgnoreCase)).Value;
                if (shape == null)
                {
                    yield return ("Segment", VisionPipelineGeometryKind.Segment);
                }
                else if (Enum.TryParse(shape, true, out CaliperShape parsedShape))
                {
                    if (parsedShape == CaliperShape.Line)
                    {
                        yield return ("Segment", VisionPipelineGeometryKind.Segment);
                    }
                    else if (parsedShape == CaliperShape.Circle)
                    {
                        yield return ("Circle", VisionPipelineGeometryKind.Circle);
                        yield return ("Center", VisionPipelineGeometryKind.Point);
                    }
                }
            }
            else if (type == "blob" || type == "matching"
                || type == "templatematching"
                || type == "edgebasedmatching"
                || type == "edgebasedtemplatematching"
                || type == "edgetemplatematching")
            {
                yield return ("Center", VisionPipelineGeometryKind.Point);
            }
            else if (type == "circlegauge")
            {
                yield return ("Circle", VisionPipelineGeometryKind.Circle);
                yield return ("Center", VisionPipelineGeometryKind.Point);
            }
            else if (type == "linefixture" || type == "dualedgefixture")
            {
                yield return ("Origin", VisionPipelineGeometryKind.Point);
            }
            else if ((type == "geometrymeasure" || type == "geometricmeasurement")
                && VisionPipelineGeometryMeasureService.TryGetMode(step, out GeometryMeasurementMode mode))
            {
                if (VisionPipelineResultSeries.IsMode(mode)) { yield break; }
                if (mode == GeometryMeasurementMode.FeatureRow)
                {
                    foreach (string site in VisionPipelineFeatureRowService.SiteNames(step))
                    {
                        yield return (site, VisionPipelineGeometryKind.Point);
                    }
                }
                else if (mode == GeometryMeasurementMode.FeatureLayout)
                {
                    foreach (string site in VisionPipelineFeatureLayoutService.SiteNames(step))
                    {
                        yield return (site, VisionPipelineGeometryKind.Point);
                    }
                }
                else if (mode == GeometryMeasurementMode.FitLine)
                {
                    yield return ("Segment", VisionPipelineGeometryKind.Segment);
                }
                else if (mode == GeometryMeasurementMode.FitCircle)
                {
                    yield return ("Circle", VisionPipelineGeometryKind.Circle);
                    yield return ("Center", VisionPipelineGeometryKind.Point);
                }
                else if (mode == GeometryMeasurementMode.FitEllipse)
                {
                    yield return ("Center", VisionPipelineGeometryKind.Point);
                }
                else if (mode == GeometryMeasurementMode.LineLineIntersection)
                {
                    yield return ("Intersection", VisionPipelineGeometryKind.Point);
                }
                else if (VisionPipelineGeometryMeasureService.IsCircleIntersection(mode))
                {
                    yield return ("Intersection1", VisionPipelineGeometryKind.Point);
                    yield return ("Intersection2", VisionPipelineGeometryKind.Point);
                }
                else if (mode is not (GeometryMeasurementMode.LineLineAngle or GeometryMeasurementMode.ScalarCalculation) && !VisionPipelinePairedProfile.IsMode(mode))
                {
                    yield return ("MeasureStart", VisionPipelineGeometryKind.Point);
                    yield return ("MeasureEnd", VisionPipelineGeometryKind.Point);
                }
            }
        }

        internal static bool RequiresCurrentFrame(VisionPipelineStep step, string featureName) =>
            VisionPipelineMatchRepeat.IsEnabled(step) ||
            (VisionPipelineGeometryMeasureService.IsGeometryMeasure(step?.ToolType)
                && VisionPipelineGeometryMeasureService.TryGetMode(step, out GeometryMeasurementMode mode)
                && (VisionPipelineGeometryMeasureService.IsFit(mode) || mode == GeometryMeasurementMode.FeatureLayout))
            || (VisionPipelineNormalizer.NormalizeToolType(step?.ToolType) == "rotatedcaliper"
                && string.Equals(featureName, "Circle", StringComparison.OrdinalIgnoreCase));

    }

    internal static class VisionPipelineGeometryFeatureStore
    {
        private sealed class Holder
        {
            public IReadOnlyList<VisionPipelineGeometryFeatureResult> Items { get; set; }
                = Array.Empty<VisionPipelineGeometryFeatureResult>();
            public VisionPipelineSourceFrameId? Frame { get; set; }
        }

        private static readonly ConditionalWeakTable<VisionToolResult, Holder> results
            = new ConditionalWeakTable<VisionToolResult, Holder>();

        public static void Set(VisionToolResult result, IEnumerable<VisionPipelineGeometryFeatureResult> items)
        {
            if (result == null)
            {
                return;
            }

            IReadOnlyList<VisionPipelineGeometryFeatureResult> stable = (items
                    ?? Enumerable.Empty<VisionPipelineGeometryFeatureResult>())
                .Where(item => item != null)
                .Select(item => item.Clone())
                .OrderBy(item => item.SourceStep, StringComparer.OrdinalIgnoreCase)
                .ThenBy(item => item.FeatureName, StringComparer.OrdinalIgnoreCase)
                .ToList();
            results.Remove(result);
            results.Add(result, new Holder { Items = stable });
        }

        internal static void RecordFrame(VisionToolResult result, VisionPipelineSourceFrameId frame, bool suppliesCenters)
        {
            // Multiple accepted objects may supply centers without a single Center feature.
            if (results.TryGetValue(result, out Holder holder)) { holder.Frame = frame; }
            else if (suppliesCenters)
            {
                results.Add(result, new Holder { Frame = frame });
            }
        }

        internal static bool UsesFrame(VisionToolResult result, VisionPipelineSourceFrameId frame) =>
            results.TryGetValue(result, out Holder holder) && holder.Frame?.Matches(frame) == true;

        public static IReadOnlyList<VisionPipelineGeometryFeatureResult> Get(VisionToolResult result)
        {
            return result != null && results.TryGetValue(result, out Holder holder)
                ? holder.Items
                : Array.Empty<VisionPipelineGeometryFeatureResult>();
        }

        public static bool TryGet(
            VisionToolResult result,
            string sourceStep,
            string featureName,
            out VisionPipelineGeometryFeatureResult feature)
        {
            feature = Get(result).SingleOrDefault(item =>
                string.Equals(item.SourceStep, sourceStep, StringComparison.OrdinalIgnoreCase)
                && string.Equals(item.FeatureName, featureName, StringComparison.OrdinalIgnoreCase));
            return feature != null;
        }
    }

    internal static class VisionPipelineGeometryFeatureCaptureService
    {
        public static void Capture(
            VisionPipelineStep step,
            Mat input,
            IVisionTool executedTool,
            VisionToolResult toolResult)
        {
            if (step == null || input == null || input.Empty() || toolResult?.Success != true)
            {
                return;
            }

            if (executedTool is MatchingTool or EdgeBasedTemplateMatchingTool)
            {
                CaptureMatchingCenter(step, input, toolResult.Matches, toolResult);
                return;
            }

            if (executedTool is BlobTool)
            {
                IEnumerable<VisionObjectObservation> candidates = toolResult.ObjectCandidates;
                VisionObjectObservation[] accepted = candidates.Where(candidate => candidate?.Accepted == true).Take(2).ToArray();
                if (accepted.Length == 1 && IsCenterInImage(input, accepted[0].Center.X, accepted[0].Center.Y))
                {
                    VisionObjectObservation blob = accepted[0];
                    PublishCenter(step, input, toolResult, blob.Center.X, blob.Center.Y, 1, 1D, 0D,
                        blob.Bounding.Width, blob.Bounding.Height);
                }

                return;
            }

            if (executedTool is CornerTool corner)
            {
                VisionPipelinePointCollection.CaptureCorners(toolResult, corner.results);
                return;
            }

            if (executedTool is RotatedCaliperTool && toolResult.CaliperMeasurement is CaliperMeasurementEvidence caliper)
            {
                if (caliper.Shape == CaliperShape.Circle)
                {
                    CaptureCaliperCircle(step, input, toolResult, caliper);
                }
                else
                {
                    CaptureCaliperSegment(step, input, toolResult, caliper);
                }

                return;
            }

            if (!(executedTool is LineGaugeTool lineTool))
            {
                return;
            }

            VisionPipelineResultSeries.CaptureLines(toolResult, lineTool.resultList ?? new List<LineGaugeResult>());
            if (lineTool.property is LineGaugeToolProperty { UseSubpixelMeasurement: true })
            {
                CaptureSubpixelGauge(step, input, toolResult.LineGauges.Select(item => item.SubpixelEvidence), toolResult);
                return;
            }

            List<LineGaugeResult> usable = (lineTool.resultList ?? new List<LineGaugeResult>())
                .Where(item => IsUsable(item?.FitLine))
                .ToList();
            if (usable.Count != 1)
            {
                return;
            }

            LineGaugeResult lineResult = usable[0];
            LineSegment2D line = lineResult.FitLine;
            Point2d start = new Point2d(line.Start.X, line.Start.Y);
            Point2d end = new Point2d(line.End.X, line.End.Y);
            int supportCount = lineResult.edgeList?.Count ?? 0;
            double residual = CalculateResidual(lineResult.edgeList, start.X, start.Y, end.X, end.Y);
            PublishGaugeFeatures(step, input, toolResult, start, end, supportCount, 1D, residual);
        }

        private static void CaptureSubpixelGauge(VisionPipelineStep step, Mat input,
            IEnumerable<LineGaugeSubpixelEvidence> evidence, VisionToolResult result)
        {
            LineGaugeSubpixelEvidence[] usable = evidence.Where(item => item?.HasFit == true).Take(2).ToArray();
            if (usable.Length != 1)
            {
                return;
            }

            LineGaugeSubpixelEvidence fit = usable[0];
            bool hasEndpoints = TryGetSupportedEndpoints(ObservedLine2D.FromGauge(fit), out Point2d start, out Point2d end);
            if (fit.ProjectsX ? start.Y > end.Y : start.X > end.X)
            {
                (start, end) = (end, start);
            }
            if (hasEndpoints && IsFinite(fit.OrthogonalRmse))
            {
                double supportRatio = fit.SampleCount / (double)(fit.SampleCount + fit.RejectedPointCount);
                PublishGaugeFeatures(step, input, result, start, end, fit.SampleCount, supportRatio, fit.OrthogonalRmse);
            }
        }

        private static void CaptureCaliperCircle(VisionPipelineStep step, Mat input, VisionToolResult result, CaliperMeasurementEvidence evidence)
        {
            CaliperCircleGeometry circle = evidence.Circle;
            if (evidence.Acceptance != CaliperAcceptance.Accepted || circle == null
                || !IsCenterInImage(input, circle.CenterX, circle.CenterY)
                || !evidence.RmsResidual.HasValue || !IsFinite(evidence.RmsResidual.Value))
            {
                return;
            }

            int supportCount = evidence.UsedPointIds.Count;
            double supportRatio = supportCount / (double)evidence.Stations.Count;
            var feature = CreateCircle(step, input, new Point2d(circle.CenterX, circle.CenterY), circle.Radius,
                supportCount, supportRatio, evidence.RmsResidual.Value);
            feature.CoverageDeg = evidence.CircleCoverageDegrees.GetValueOrDefault();
            var center = CreateCenter(feature);
            VisionPipelineGeometryFeatureStore.Set(result, double.IsFinite(circle.Radius) && circle.Radius > 0D
                ? new[] { feature, center } : new[] { center });
        }

        private static void CaptureCaliperSegment(VisionPipelineStep step, Mat input, VisionToolResult result, CaliperMeasurementEvidence evidence)
        {
            if (evidence.Shape != CaliperShape.Line || evidence.Acceptance != CaliperAcceptance.Accepted
                || evidence.Line == null || !evidence.RmsResidual.HasValue || !IsFinite(evidence.RmsResidual.Value))
            {
                return;
            }

            bool hasEndpoints = TryGetSupportedEndpoints(ObservedLine2D.FromCaliper(evidence), out Point2d start, out Point2d end);
            if (hasEndpoints)
            {
                double supportRatio = evidence.UsedPointIds.Count / (double)evidence.Stations.Count;
                VisionPipelineGeometryFeatureStore.Set(result, new[]
                {
                    CreateSegment(step, input, start, end, evidence.UsedPointIds.Count, supportRatio, evidence.RmsResidual.Value)
                });
            }
        }

        internal static bool TryGetSupportedEndpoints(ObservedLine2D line, out Point2d start, out Point2d end)
        {
            start = default;
            end = default;
            if (line == null)
            {
                return false;
            }

            Point2d anchor = line.Anchor;
            Point2d normal = line.Normal;
            double minimum = line.MinimumTangent;
            double maximum = line.MaximumTangent;
            start = new Point2d(anchor.X - minimum * normal.Y, anchor.Y + minimum * normal.X);
            end = new Point2d(anchor.X - maximum * normal.Y, anchor.Y + maximum * normal.X);
            return IsFinite(start.X) && IsFinite(start.Y) && IsFinite(end.X) && IsFinite(end.Y);
        }

        private static void PublishGaugeFeatures(VisionPipelineStep step, Mat input, VisionToolResult result, Point2d start, Point2d end,
            int supportCount, double supportRatio, double residual)
        {
            VisionPipelineGeometryFeatureResult segment = CreateSegment(step, input, start, end, supportCount, supportRatio, residual);

            VisionPipelineGeometryFeatureResult CreatePoint(string name, double x, double y)
            {
                VisionPipelineGeometryFeatureResult point = segment.Clone();
                point.FeatureName = name;
                point.Kind = VisionPipelineGeometryKind.Point;
                point.X1 = point.CenterX = x;
                point.Y1 = point.CenterY = y;
                return point;
            }

            VisionPipelineGeometryFeatureStore.Set(result, new[]
            {
                segment,
                CreatePoint("Start", start.X, start.Y),
                CreatePoint("End", end.X, end.Y),
                CreatePoint("Midpoint", segment.CenterX, segment.CenterY)
            });
        }

        internal static VisionPipelineGeometryFeatureResult CreateSegment(VisionPipelineStep step, Mat input, Point2d start, Point2d end,
            int supportCount, double supportRatio, double residual)
        {
            return new VisionPipelineGeometryFeatureResult
            {
                SourceStep = step.Name ?? string.Empty,
                FeatureName = "Segment",
                Kind = VisionPipelineGeometryKind.Segment,
                CoordinateLayer = step.InputLayer ?? string.Empty,
                ImageWidth = input.Width,
                ImageHeight = input.Height,
                X1 = start.X,
                Y1 = start.Y,
                X2 = end.X,
                Y2 = end.Y,
                CenterX = (start.X + end.X) / 2D,
                CenterY = (start.Y + end.Y) / 2D,
                SupportCount = supportCount,
                SupportRatio = supportRatio,
                FitResidualPx = residual
            };
        }

        internal static VisionPipelineGeometryFeatureResult CreateCircle(VisionPipelineStep step, Mat input, Point2d center, double radius,
            int supportCount, double supportRatio, double residual)
        {
            var circle = VisionPipelineGeometryMeasureService.CreatePoint(step, input, "Circle", center);
            circle.Kind = VisionPipelineGeometryKind.Circle;
            circle.RadiusPx = radius;
            circle.SupportCount = supportCount;
            circle.SupportRatio = supportRatio;
            circle.FitResidualPx = residual;
            return circle;
        }

        internal static VisionPipelineGeometryFeatureResult CreateCenter(VisionPipelineGeometryFeatureResult circle)
        {
            var center = circle.Clone();
            center.FeatureName = "Center";
            center.Kind = VisionPipelineGeometryKind.Point;
            center.RadiusPx = 0D;
            center.CoverageDeg = 0D;
            return center;
        }

        private static void CaptureMatchingCenter(
            VisionPipelineStep step,
            Mat input,
            IEnumerable<MatchingEvidence> matchingResults,
            VisionToolResult toolResult)
        {
            List<MatchingEvidence> usable = (matchingResults ?? Enumerable.Empty<MatchingEvidence>())
                .Where(item => item != null && IsCenterInImage(input, item.Center.X, item.Center.Y))
                .ToList();
            if (usable.Count != 1)
            {
                return;
            }

            MatchingEvidence match = usable[0];
            double normalizedScore = Math.Max(0D, Math.Min(1D, match.Score / 100D));
            PublishCenter(step, input, toolResult, match.Center.X, match.Center.Y, 1, normalizedScore, 0D);
        }

        private static bool IsCenterInImage(Mat input, double x, double y)
        {
            return IsFinite(x) && IsFinite(y) && x >= 0D && y >= 0D && x < input.Width && y < input.Height;
        }

        private static void PublishCenter(VisionPipelineStep step, Mat input, VisionToolResult result, double x, double y,
            int supportCount, double supportRatio, double residual, double? width = null, double? height = null)
        {
            VisionPipelineGeometryFeatureStore.Set(result, new[]
            {
                new VisionPipelineGeometryFeatureResult
                {
                    SourceStep = step.Name ?? string.Empty,
                    FeatureName = "Center",
                    Kind = VisionPipelineGeometryKind.Point,
                    CoordinateLayer = step.InputLayer ?? string.Empty,
                    ImageWidth = input.Width,
                    ImageHeight = input.Height,
                    X1 = x,
                    Y1 = y,
                    CenterX = x,
                    CenterY = y,
                    BoundsWidthPx = width,
                    BoundsHeightPx = height,
                    SupportCount = supportCount,
                    SupportRatio = supportRatio,
                    FitResidualPx = residual
                }
            });
        }

        private static bool IsUsable(LineSegment2D line)
        {
            if (line == null)
            {
                return false;
            }

            double length = line.Distance();
            return IsFinite(line.Start.X)
                && IsFinite(line.Start.Y)
                && IsFinite(line.End.X)
                && IsFinite(line.End.Y)
                && IsFinite(length)
                && length > 0D;
        }

        private static double CalculateResidual(
            IEnumerable<OpenCvSharp.Point> points,
            double x1,
            double y1,
            double x2,
            double y2)
        {
            List<OpenCvSharp.Point> values = (points ?? Enumerable.Empty<OpenCvSharp.Point>()).ToList();
            double dx = x2 - x1;
            double dy = y2 - y1;
            double denominator = Math.Sqrt(dx * dx + dy * dy);
            if (values.Count == 0 || denominator <= 0D)
            {
                return 0D;
            }

            double squared = values.Sum(point =>
            {
                double distance = Math.Abs(dy * point.X - dx * point.Y + x2 * y1 - y2 * x1) / denominator;
                return distance * distance;
            });
            return Math.Sqrt(squared / values.Count);
        }

        private static bool IsFinite(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }
    }
}
