using OpenCvSharp;
using OpenVisionLab.Vision2D.Pipeline;
using OpenVisionLab.Vision2D.Result;
using OpenVisionLab.Vision2D.Tool;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using static OpenVisionLab.VisionPipelineGeometryMeasureService;

namespace OpenVisionLab
{
    internal static class VisionPipelineEllipseMeasureService
    {
        internal const string MinimumCoverageParameter = "EllipseMinimumCoverageDeg";
        internal const string MaximumRmsParameter = "EllipseMaximumRmsPx";
        internal const string MinimumAxisGapParameter = "EllipseMinimumAxisGap";

        private readonly record struct Settings(double MinimumCoverage, double MaximumRms, double MinimumAxisGap);

        internal static string GetSettingsError(VisionPipelineStep step) => Parse(step, out _) ?? VisionPipelinePointCollection.GetTargetError(step, "A");

        internal static VisionToolResult Execute(VisionPipelineStep step, Mat input, VisionPipelineRunResult run,
            VisionPipelineSourceFrameId frame, CancellationToken token)
        {
            var timer = Stopwatch.StartNew();
            string issue = Parse(step, out var settings) ?? VisionPipelinePointCollection.GetTargetError(step, "A");
            if (issue != null) { return VisionToolResult.Failed(VisionToolErrorCode.InvalidParameter, issue, timer.Elapsed); }
            token.ThrowIfCancellationRequested();
            if (!VisionPipelinePointCollection.TryResolve(step, run, frame, out var collection))
            {
                string reason = GetString(step.Parameters, "ContourTargetA").Length == 0 ? PointCollectionSourceMessage(step) : Message("ContourTargetMissing");
                return VisionPipelineJudgment.Ng(reason, timer.Elapsed);
            }

            var observations = collection.Select(item => item.Value).ToArray();
            EllipseMeasurement fit = EllipseMeasurement.Measure(observations, settings.MinimumCoverage, settings.MaximumRms, settings.MinimumAxisGap);
            token.ThrowIfCancellationRequested();
            bool measured = fit.Center.HasValue;
            string status = fit.Status.ToString();
            string label = Message("Mode.FitEllipse");
            var outline = new VisionToolOverlay { Kind = VisionToolOverlayKind.Points, Label = label };
            outline.Points.AddRange(observations.Select(ToPointF));
            var result = VisionToolResult.Passed(CreateColor(input), timer.Elapsed,
                new Dictionary<string, double> { [VisionPipelineKnownMetrics.ResultCount] = measured ? 1D : 0D }, new[] { outline });
            result.Message = label;
            var items = new List<VisionPipelineMeasurementItem>();
            void AddMeasurement(string name, string metric, string unit, double? value)
            {
                if (value.HasValue) { result.Metrics[metric] = value.Value; }
                items.Add(new("Ellipse", string.Empty, value.HasValue ? "Measured" : "Unavailable", name, unit, value,
                    value.HasValue ? string.Empty : status));
            }

            AddMeasurement("SupportCount", "Ellipse.SupportCount", "count", fit.DistinctPointCount);
            AddMeasurement("Coverage", "Ellipse.CoverageDeg", "deg", fit.CoverageDegrees);
            AddMeasurement("RadialRms", "Ellipse.RadialRmsPx", "px", fit.RadialRmsPx);
            AddMeasurement("CenterX", "Ellipse.CenterX", "px", fit.Center?.X);
            AddMeasurement("CenterY", "Ellipse.CenterY", "px", fit.Center?.Y);
            AddMeasurement("MajorDiameter", "Ellipse.MajorDiameterPx", "px", fit.MajorDiameterPx);
            AddMeasurement("MinorDiameter", "Ellipse.MinorDiameterPx", "px", fit.MinorDiameterPx);
            AddMeasurement("Angle", "Ellipse.AngleDeg", "deg", fit.MajorAxisAngleDegrees);
            VisionPipelineMeasurementItems.Set(result, items);

            if (fit.Center is Point2d center)
            {
                var feature = CreatePoint(step, input, "Center", center);
                feature.SupportCount = fit.DistinctPointCount;
                feature.CoverageDeg = fit.CoverageDegrees.Value;
                feature.FitResidualPx = fit.RadialRmsPx.Value;
                VisionPipelineGeometryFeatureStore.Set(result, new[] { feature });
                result.Overlays.Add(new VisionToolOverlay { Kind = VisionToolOverlayKind.Point, Center = ToPointF(center), Label = feature.FeatureName });
                if (fit.MajorAxisAngleDegrees is double angle)
                {
                    var axes = new Size2f((float)fit.MajorDiameterPx.Value, (float)fit.MinorDiameterPx.Value);
                    var ellipse = new RotatedRect(new Point2f((float)center.X, (float)center.Y), axes, (float)angle);
                    Cv2.Ellipse(result.ResultImage, ellipse, new Scalar(0, 255, 0), 2, LineTypes.AntiAlias);
                }
                else
                {
                    result.Message = Message("EllipseAngleUnavailable");
                }
            }
            else
            {
                VisionPipelineJudgment.MarkNg(result, Message("EllipseUnavailable", status));
            }
            result.Elapsed = timer.Elapsed;
            return result;
        }

        private static string Parse(VisionPipelineStep step, out Settings settings)
        {
            settings = default;
            double coverage = GetDouble(step.Parameters, MinimumCoverageParameter, double.NaN);
            if (!(coverage > 0D && coverage <= 360D)) { return Message("EllipseCoverageInvalid"); }
            double rms = GetDouble(step.Parameters, MaximumRmsParameter, double.NaN);
            if (!double.IsFinite(rms) || rms < 0D) { return Message("EllipseRmsInvalid"); }
            double gap = GetDouble(step.Parameters, MinimumAxisGapParameter, double.NaN);
            if (!(gap >= 0D && gap < 1D)) { return Message("EllipseAxisGapInvalid"); }
            settings = new Settings(coverage, rms, gap);
            return null;
        }
    }
}
