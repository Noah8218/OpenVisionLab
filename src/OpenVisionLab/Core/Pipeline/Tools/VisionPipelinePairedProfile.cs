using OpenCvSharp;
using OpenVisionLab.Vision2D.Pipeline;
using OpenVisionLab.Vision2D.Property;
using OpenVisionLab.Vision2D.Result;
using OpenVisionLab.Vision2D.Tool;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Threading;

namespace OpenVisionLab
{
    internal static class VisionPipelinePairedProfile
    {
        // Bound the number of retained result rows before the SDK allocates its station list.
        private const int MaxStations = 100000;

        internal static bool IsMode(GeometryMeasurementMode mode) =>
            mode is GeometryMeasurementMode.ContourDeviation or GeometryMeasurementMode.RadialProfile;

        internal static bool IsPaired(VisionPipelineStep step) =>
            VisionPipelineGeometryMeasureService.IsGeometryMeasure(step?.ToolType)
            && VisionPipelineGeometryMeasureService.TryGetMode(step, out var mode) && IsMode(mode);

        internal static string FeatureName(GeometryMeasurementMode mode) =>
            mode == GeometryMeasurementMode.ContourDeviation ? "Vertices" : "Stations";

        internal static bool SupportsSource(VisionPipelineStep step, GeometryMeasurementMode mode)
        {
            if (step == null || step.InputDisplayOnly || step.OutputDisplayOnly || VisionPipelineMatchRepeat.IsEnabled(step))
                return false;

            string type = VisionPipelineNormalizer.NormalizeToolType(step.ToolType);
            if (mode == GeometryMeasurementMode.ContourDeviation) return type == "contour";

            return mode == GeometryMeasurementMode.RadialProfile && type == "rotatedcaliper"
                && Enum.TryParse(Read(step, "Shape"), true, out CaliperShape shape) && shape == CaliperShape.Circle
                && bool.TryParse(Read(step, "QualityGateEnabled"), out bool gate) && gate
                && VisionPipelineCaliperProfilePairsTool.TryReadMode(Read(step, "ProfilePairs"), out var profile)
                && profile == VisionPipelineCaliperProfilePairsTool.ProfileMode.Off;
        }

        internal static string GetSettingsError(VisionPipelineStep step)
        {
            if (!VisionPipelineGeometryMeasureService.TryGetMode(step, out var mode) || !IsMode(mode))
                return Text("PairSource");
            if (mode == GeometryMeasurementMode.ContourDeviation && !ReadSampling(step, out _, out _, out _))
                return Text("DeviationSettings");
            if (mode == GeometryMeasurementMode.ContourDeviation)
                return VisionPipelinePointCollection.GetTargetError(step, "A") ?? VisionPipelinePointCollection.GetTargetError(step, "B");
            return null;
        }

        internal static string GetSourceError(VisionPipelineStep step, IReadOnlyList<VisionPipelineStep> earlier)
        {
            if (!VisionPipelineGeometryMeasureService.TryGetMode(step, out var mode) || !IsMode(mode)
                || Same(Read(step, "SourceStepA"), Read(step, "SourceStepB"))) return Text("PairSource");
            foreach (string side in new[] { "A", "B" })
            {
                string name = Read(step, "SourceStep" + side);
                var matches = earlier.Where(x => x?.Enabled == true && Same(name, x.Name)).Take(2).ToArray();
                if (name.Length == 0 || matches.Length != 1 || !SupportsSource(matches[0], mode)
                    || !Same(matches[0].InputLayer, step.InputLayer)
                    || !Same(Read(step, "SourceFeature" + side), FeatureName(mode))
                    || VisionPipelineLineFixtureService.FindSourceFrameOverwrite(matches[0], earlier, step.InputLayer) != null)
                    return Text("PairSource");
            }
            return null;
        }

        internal static VisionToolResult Execute(VisionPipelineStep step, Mat input, VisionPipelineRunResult run,
            VisionPipelineSourceFrameId frame, CancellationToken token)
        {
            var timer = Stopwatch.StartNew();
            token.ThrowIfCancellationRequested();
            var issue = GetSettingsError(step) ?? GetSourceError(step, run.StepResults.Select(s => s.Step).ToArray());
            if (issue != null) return VisionToolResult.Failed(VisionToolErrorCode.InvalidParameter, issue, timer.Elapsed);

            VisionToolResult Source(string key)
            {
                var row = run.StepResults.Single(s => s.Step.Enabled && Same(Read(step, key), s.Step.Name));
                return !row.Skipped && row.AcceptancePassed && row.ToolResult?.Success == true
                    && VisionPipelineGeometryFeatureStore.UsesFrame(row.ToolResult, frame) ? row.ToolResult : null;
            }
            var first = Source("SourceStepA");
            var second = Source("SourceStepB");
            if (first == null || second == null) return VisionPipelineJudgment.Ng(Text("PairSource"), timer.Elapsed, input.Clone());
            VisionPipelineGeometryMeasureService.TryGetMode(step, out var mode);
            bool contour = mode == GeometryMeasurementMode.ContourDeviation;
            var rows = new List<VisionPipelineMeasurementItem>();
            var marks = new List<VisionToolOverlay>();
            var metrics = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
            string sources = Read(step, "SourceStepA") + " / " + Read(step, "SourceStepB");
            try
            {
                if (contour)
                {
                    if (!VisionPipelinePointCollection.TryVertices(first, step, "A", out var reference)
                        || !VisionPipelinePointCollection.TryVertices(second, step, "B", out var measured))
                    {
                        bool targeted = Read(step, "ContourTargetA").Length > 0 || Read(step, "ContourTargetB").Length > 0;
                        return VisionPipelineJudgment.Ng(Text(targeted ? "ContourTargetMissing" : "ContourRequired"), timer.Elapsed, input.Clone());
                    }
                    ReadSampling(step, out double interval, out double reach, out double limit);
                    double count = 0;
                    for (int i = 0; i < reference.Length; i++)
                    {
                        var v = reference[i] - reference[(i + 1) % reference.Length];
                        count += Math.Max(1, Math.Ceiling(Math.Sqrt(v.X * v.X + v.Y * v.Y) / interval));
                    }
                    if (count > MaxStations)
                        return VisionToolResult.Failed(VisionToolErrorCode.InvalidParameter, Text("DeviationSize"), timer.Elapsed);

                    var profile = ContourDeviationInspection.Measure(reference, measured, interval, reach, limit, token);
                    metrics["Deviation.RaisedArcPx"] = profile.RaisedArcPx;
                    metrics["Deviation.RecessedArcPx"] = profile.RecessedArcPx;
                    metrics["Deviation.UnmeasuredArcPx"] = profile.UnmeasuredArcPx;
                    foreach (var station in profile.Stations)
                    {
                        token.ThrowIfCancellationRequested();
                        string id = "S" + (rows.Count + 1).ToString(CultureInfo.InvariantCulture);
                        string reason = station.SignedDistancePx.HasValue ? "" : station.Status.ToString();
                        rows.Add(new VisionPipelineMeasurementItem(id, sources, station.Status.ToString(), "SignedDeviation", "px", station.SignedDistancePx, reason));
                        if (station.SignedDistancePx is double distance)
                            marks.Add(Segment(station.Point, station.Point + station.OutwardNormal * distance, id));
                    }
                }
                else
                {
                    if (first.CaliperMeasurement?.Acceptance != CaliperAcceptance.Accepted
                        || second.CaliperMeasurement?.Acceptance != CaliperAcceptance.Accepted)
                        return VisionPipelineJudgment.Ng(Text("RadialMismatch"), timer.Elapsed, input.Clone());
                    var profile = CaliperRadialWallProfile.Measure(first.CaliperMeasurement, second.CaliperMeasurement, token);
                    metrics["Radial.MissingCount"] = profile.MissingPairCount;
                    metrics["Radial.ReversedCount"] = profile.ReversedPairCount;
                    metrics["Radial.RetainedCount"] = profile.RetainedOrderedPairCount;
                    foreach (var station in profile.Stations)
                    {
                        string id = "S" + station.StationId.ToString(CultureInfo.InvariantCulture);
                        bool ordered = station.SignedSeparationPx >= 0;
                        string state = !station.SignedSeparationPx.HasValue ? "Missing" : !ordered ? "Reversed"
                            : station.OuterRetained && station.InnerRetained ? "Measured" : "Excluded";
                        rows.Add(new VisionPipelineMeasurementItem(id, sources, state, "RadialThickness", "px",
                            state == "Measured" ? station.SignedSeparationPx : null, state == "Measured" ? "" : state));
                        if (state == "Measured" && station.Inner.EdgePoint is Point2d a && station.Outer.EdgePoint is Point2d b)
                            marks.Add(Segment(a, b, id));
                    }
                }
            }
            catch (ArgumentException)
            {
                return VisionPipelineJudgment.Ng(Text(contour ? "ContourRequired" : "RadialMismatch"), timer.Elapsed, input.Clone());
            }

            var valid = rows.Where(item => item.Value.HasValue).Select(item => item.Value.Value).ToArray();
            metrics[VisionPipelineKnownMetrics.ResultCount] = valid.Length;
            string prefix = contour ? "Deviation." : "Radial.";
            metrics[prefix + "ExcludedCount"] = rows.Count - valid.Length;
            if (valid.Length > 0)
            {
                metrics[prefix + "MinPx"] = valid.Min();
                metrics[prefix + "MaxPx"] = valid.Max();
                metrics[prefix + "AvgPx"] = valid.Average();
            }

            using var drawing = new Mat();
            if (input.Channels() == 1) Cv2.CvtColor(input, drawing, ColorConversionCodes.GRAY2BGR);
            else if (input.Channels() == 4) Cv2.CvtColor(input, drawing, ColorConversionCodes.BGRA2BGR);
            else input.CopyTo(drawing);
            foreach (var mark in marks)
            {
                token.ThrowIfCancellationRequested();
                Cv2.Line(drawing, new Point((int)Math.Round(mark.Start.X), (int)Math.Round(mark.Start.Y)),
                    new Point((int)Math.Round(mark.End.X), (int)Math.Round(mark.End.Y)), new Scalar(0, 255, 0), 1, LineTypes.AntiAlias);
            }
            var result = VisionToolResult.Passed(drawing.Clone(), timer.Elapsed, metrics, marks);
            VisionPipelineMeasurementItems.Set(result, rows);
            if (valid.Length == 0) VisionPipelineJudgment.MarkNg(result, Text("PairMissing"));
            else result.Message = Text("Mode." + mode);
            return result;
        }

        private static VisionToolOverlay Segment(Point2d a, Point2d b, string id) => new()
        {
            Kind = VisionToolOverlayKind.Line,
            Label = id,
            Start = new System.Drawing.PointF((float)a.X, (float)a.Y),
            End = new System.Drawing.PointF((float)b.X, (float)b.Y)
        };

        private static bool ReadSampling(VisionPipelineStep step, out double spacing, out double reach, out double depth)
        {
            double Number(string key) => double.TryParse(Read(step, key), NumberStyles.Float, CultureInfo.InvariantCulture, out double v)
                && double.IsFinite(v) ? v : double.NaN;
            spacing = Number("DeviationSpacingPx");
            reach = Number("DeviationReachPx");
            depth = Number("DeviationDepthPx");
            return spacing > 0 && reach > 0 && depth > 0 && depth <= reach;
        }

        private static string Read(VisionPipelineStep step, string key) =>
            step.Parameters.FirstOrDefault(pair => Same(pair.Key, key)).Value?.Trim() ?? string.Empty;

        private static bool Same(string a, string b) => string.Equals(a?.Trim(), b?.Trim(), StringComparison.OrdinalIgnoreCase);
        private static string Text(string key) => OpenVisionLanguageService.T("Workbench.GeometryMeasure." + key);
    }
}