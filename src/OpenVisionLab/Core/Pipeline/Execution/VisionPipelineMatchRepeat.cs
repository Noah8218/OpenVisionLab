using OpenCvSharp;
using OpenVisionLab.Vision2D;
using OpenVisionLab.Vision2D.Pipeline;
using OpenVisionLab.Vision2D.Property;
using OpenVisionLab.Vision2D.Tool;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Threading;
using Metrics = OpenVisionLab.VisionPipelineKnownMetrics;
using Positions = OpenVisionLab.VisionPipelineMultiMatchMeanService;

namespace OpenVisionLab
{
    // Each position invokes the normal operation once, using the retained matching results.
    internal static class VisionPipelineMatchRepeat
    {
        internal const string ValidCountMetric = "RepeatValidCount";
        internal const string ExcludedCountMetric = "RepeatExcludedCount";
        internal const string CaliperRmsResidualMetric = "Caliper.RmsResidualPx";

        internal enum Unit { GV, Count, Px2, Px }

        private sealed record Measurement(string Key, Unit Unit, bool CountsNoDetection = false,
            double UpperLimit = double.MaxValue, bool RequiresQualityGate = false);

        private sealed record Operation(VisionToolErrorCode NoDetection, params Measurement[] Measurements);

        private static readonly Measurement ResultCount = new(Metrics.ResultCount, Unit.Count, CountsNoDetection: true);
        private static readonly Measurement AreaMax = new(Metrics.AreaMax, Unit.Px2);
        private static readonly Operation Line = new(VisionToolErrorCode.LineGaugeEdgeNotFound, new Measurement(Metrics.LineLengthAvg, Unit.Px));
        private static readonly IReadOnlyDictionary<string, Operation> Operations = new Dictionary<string, Operation>
        {
            ["mean"] = new(VisionToolErrorCode.None, new Measurement(Metrics.MeanValueAvg, Unit.GV, UpperLimit: 255)),
            ["blob"] = new(VisionToolErrorCode.BlobNoResult, ResultCount, AreaMax),
            ["contour"] = new(VisionToolErrorCode.ContourNoResult, ResultCount, AreaMax),
            ["line"] = Line,
            ["linegauge"] = Line,
            ["rotatedcaliper"] = new(VisionToolErrorCode.CaliperNoEdge,
                new Measurement(Metrics.CaliperObservedPointCount, Unit.Count, CountsNoDetection: true),
                new Measurement(CaliperRmsResidualMetric, Unit.Px, RequiresQualityGate: true))
        };

        internal const string ReferenceStep = "RepeatReferenceStep";
        internal const string SiteStep = "RepeatSiteStep";
        internal const string MaskStep = "RepeatMaskStep";
        internal const string SourceFeature = "RepeatSourceFeature";
        internal const string FollowRotation = "RepeatFollowRotation";
        internal const string AdditionalMetrics = "RepeatAdditionalMetrics";
        internal static readonly string[] StepReferences = { Positions.SourceStepParameter, ReferenceStep, SiteStep, MaskStep };
        private static readonly string[] PoseKeys =
        {
            Positions.SourceStepParameter, Positions.ReferenceXParameter, Positions.ReferenceYParameter,
            Positions.ReferenceAngleParameter, Positions.ReferenceScaleParameter, Positions.ReferenceImageWidthParameter,
            Positions.ReferenceImageHeightParameter, SourceFeature, FollowRotation
        };

        private static readonly string[] Keys =
        {
            "RepeatMatches", "RepeatMetric", "RepeatMinimum", "RepeatMaximum", ReferenceStep, SiteStep, MaskStep,
            SourceFeature, FollowRotation, AdditionalMetrics,
            Positions.SourceStepParameter, Positions.ReferenceXParameter, Positions.ReferenceYParameter,
            Positions.ReferenceAngleParameter, Positions.ReferenceScaleParameter, Positions.ReferenceImageWidthParameter,
            Positions.ReferenceImageHeightParameter, Positions.MinimumInstancesParameter, Positions.MaximumInstancesParameter,
            Positions.MinimumValidPixelRatioParameter, Positions.RequireAllParameter, Positions.MinimumPassCountParameter
        };

        private static readonly string[] AggregateMetrics =
        {
            Positions.InstanceAggregatePassedMetric, Positions.InstancePassCountMetric, Positions.InstanceFailCountMetric,
            Positions.InstanceCountMetric, Metrics.ResultCount, ValidCountMetric, ExcludedCountMetric
        };

        internal static bool IsParameter(string key) => Keys.Contains(key, StringComparer.OrdinalIgnoreCase);

        internal static bool Supports(VisionPipelineStep step) => GetOperation(step) != null;

        internal static bool IsEnabled(VisionPipelineStep step) =>
            step?.Parameters != null && bool.TryParse(Read(step, "RepeatMatches"), out bool enabled) && enabled;

        internal static IReadOnlyList<string> GetMeasurementKeys(VisionPipelineStep step) =>
            GetOperation(step)?.Measurements.Where(metric => IsAvailable(step, metric)).Select(metric => metric.Key).ToArray()
            ?? Array.Empty<string>();

        internal static IReadOnlyList<string> GetAggregateMetricKeys(VisionPipelineStep step)
        {
            Measurement measurement = GetMeasurement(step);
            return measurement == null ? AggregateMetrics : AggregateMetrics.Concat(ValueMetricKeys(measurement.Unit)).ToArray();
        }

        internal static string[] ValueMetricKeys(Unit unit) =>
            new[] { "RepeatValueMin" + unit, "RepeatValueMax" + unit, "RepeatValueAvg" + unit };

        internal static bool TryGetMetricDisplayName(string metric, out string name)
        {
            string key = "Workbench.Repeat.Metric." + metric;
            if (OpenVisionLanguageService.TryGetEntry(key, out _, out _))
            {
                name = OpenVisionLanguageService.T(key);
                return true;
            }

            name = null;
            return false;
        }

        internal static bool TryGetValueMetricUnit(string key, out Unit unit)
        {
            foreach (Unit candidate in Enum.GetValues<Unit>())
            {
                if (ValueMetricKeys(candidate).Contains(key, StringComparer.OrdinalIgnoreCase))
                {
                    unit = candidate;
                    return true;
                }
            }

            unit = default;
            return false;
        }

        internal static string UnitLabel(Unit unit) => unit switch
        {
            Unit.GV => "GV",
            Unit.Px => "px",
            Unit.Px2 => "px²",
            _ => "count"
        };

        private static bool Same(string x, string y) => string.Equals(x, y, StringComparison.OrdinalIgnoreCase);

        private static string Text(string key) => OpenVisionLanguageService.T("Workbench.Repeat." + key);

        private static string Read(VisionPipelineStep step, string key, string fallback = "") =>
            step?.Parameters?.FirstOrDefault(p => Same(p.Key, key)).Value?.Trim() ?? fallback;

        private static bool Number(string text, out double value) =>
            double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && double.IsFinite(value);

        private static bool IsCaliper(VisionPipelineStep step) =>
            VisionPipelineNormalizer.NormalizeToolType(step?.ToolType) == "rotatedcaliper";

        private static Operation GetOperation(VisionPipelineStep step)
        {
            string type = VisionPipelineNormalizer.NormalizeToolType(step?.ToolType);
            if (!Operations.TryGetValue(type, out Operation operation))
            {
                return null;
            }

            if (IsCaliper(step) && (!Enum.TryParse(Read(step, nameof(RotatedCaliperToolProperty.Shape), "Line"), true, out CaliperShape shape)
                || shape != CaliperShape.Line
                || !VisionPipelineCaliperProfilePairsTool.TryReadMode(Read(step, VisionPipelineCaliperProfilePairsTool.ModeParameter), out var mode)
                || mode != VisionPipelineCaliperProfilePairsTool.ProfileMode.Off))
            {
                return null;
            }

            return operation;
        }

        private static bool IsAvailable(VisionPipelineStep step, Measurement metric) =>
            !metric.RequiresQualityGate || Same(Read(step, nameof(RotatedCaliperToolProperty.QualityGateEnabled)), "true");

        private static Measurement GetMeasurement(VisionPipelineStep step) =>
            GetOperation(step)?.Measurements.FirstOrDefault(metric => Same(metric.Key, Read(step, "RepeatMetric")) && IsAvailable(step, metric));

        internal static IReadOnlyList<string> GetSelectedMeasurementKeys(VisionPipelineStep step) =>
            new[] { GetMeasurement(step) }.Concat(GetAdditionalMeasurements(step) ?? Array.Empty<Measurement>())
                .Where(metric => metric != null).Select(metric => metric.Key).ToArray();

        private static Measurement[] GetAdditionalMeasurements(VisionPipelineStep step)
        {
            string text = Read(step, AdditionalMetrics);
            if (text.Length == 0) { return Array.Empty<Measurement>(); }
            var operation = GetOperation(step);
            var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { Read(step, "RepeatMetric") };
            var metrics = new List<Measurement>();
            foreach (string key in text.Split(';', StringSplitOptions.TrimEntries))
            {
                var measurement = operation?.Measurements.FirstOrDefault(m => Same(m.Key, key) && IsAvailable(step, m));
                if (measurement == null || !keys.Add(key)) { return null; }
                metrics.Add(measurement);
            }
            return metrics.ToArray();
        }

        internal static bool UsesPoints(VisionPipelineStep step) => Read(step, SourceFeature).Length > 0;

        private static bool RequestsPointRotation(VisionPipelineStep step) =>
            UsesPoints(step) && Same(Read(step, FollowRotation), "true");

        internal static string GetSettingsError(VisionPipelineStep step) =>
            IsEnabled(step) && RequestsPointRotation(step) ? Text("PointRotation")
            : TryReadSettings(step, out _, out _, out _, out _) ? null : Text("InvalidSettings");

        private static bool TryReadSettings(VisionPipelineStep step, out Measurement metric, out Rect region, out double lo, out double hi)
        {
            metric = null;
            region = default;
            lo = hi = 0;
            if (!bool.TryParse(Read(step, "RepeatMatches", "false"), out bool enabled)) { return false; }
            if (!enabled) { return true; }

            metric = GetMeasurement(step);
            if (metric == null || GetAdditionalMeasurements(step) == null || RequestsPointRotation(step)
                || !bool.TryParse(Read(step, FollowRotation, UsesPoints(step) ? "false" : "true"), out _)
                || step.InputDisplayOnly || step.OutputDisplayOnly || !Same(step.InputLayer, "Main")
                || !Same(Read(step, "USE_MULTI_ROI", "false"), "false")
                || !Same(Read(step, "USE_FIXTURE_FRAME", "false"), "false")
                || VisionPipelineNormalizer.IsBlobMaskOutput(step)
                || VisionPipelineContourRefinement.GetSourceLayer(step) != null
                || !int.TryParse(Read(step, Positions.ReferenceImageWidthParameter), out int width) || width < 1
                || !int.TryParse(Read(step, Positions.ReferenceImageHeightParameter), out int height) || height < 1
                || !Number(Read(step, Positions.ReferenceXParameter), out double cx) || cx < 0 || cx >= width
                || !Number(Read(step, Positions.ReferenceYParameter), out double cy) || cy < 0 || cy >= height
                || (!UsesPoints(step) && (!Number(Read(step, Positions.ReferenceAngleParameter), out _)
                    || !Number(Read(step, Positions.ReferenceScaleParameter, "1"), out double scale) || scale <= 0))
                || !Number(Read(step, Positions.MinimumValidPixelRatioParameter, "0.5"), out double ratio) || ratio is <= 0 or > 1
                || !int.TryParse(Read(step, Positions.MinimumInstancesParameter, "1"), out int min) || min < 1
                || !int.TryParse(Read(step, Positions.MaximumInstancesParameter, "8"), out int max) || max < min || max > 64
                || !bool.TryParse(Read(step, Positions.RequireAllParameter, "true"), out bool requireAll)
                || (!requireAll && (!int.TryParse(Read(step, Positions.MinimumPassCountParameter, "1"), out int need) || need < 1 || need > max))
                || !Number(Read(step, "RepeatMinimum"), out lo) || !Number(Read(step, "RepeatMaximum"), out hi)
                || lo < 0 || lo > hi || hi > metric.UpperLimit)
            {
                return false;
            }

            if (IsCaliper(step))
            {
                return TryGetCaliperRegion(step, width, height, out region);
            }

            if (!Same(Read(step, "USE_ROI"), "true")
                || !VisionPipelineValidator.TryParseRoi(Read(step, "CvROI"), out int x, out int y, out int w, out int h)
                || x < 0 || y < 0 || w < 1 || h < 1 || (long)x + w > width || (long)y + h > height)
            {
                return false;
            }

            region = new Rect(x, y, w, h);
            return true;
        }

        private static RotatedCaliperToolProperty ReadCaliper(VisionPipelineStep step)
        {
            if (!IsCaliper(step)) { return null; }
            try
            {
                using var tool = (RotatedCaliperTool)VisionPipelineAppToolFactory.Create(CreateOperationStep(step));
                return tool.property;
            }
            catch (ArgumentException)
            {
                return null;
            }
        }

        private static bool TryGetCaliperRegion(VisionPipelineStep step, int width, int height, out Rect region)
        {
            region = default;
            var property = ReadCaliper(step);
            if (property == null || property.USE_ROI || property.StationCount is < 1 or > 10000 || property.StationPitch <= 0
                || property.ScanSampleCount is < 5 or > 4096 || property.TangentSampleCount is < 1 or > 1024
                || (long)property.StationCount * property.ScanSampleCount * property.TangentSampleCount > 4000000
                || property.ScanLength <= 0 || property.TangentWidth < 0)
            {
                return false;
            }

            // The two endpoint stations bound every scan. Include both neighbors of each bilinear tap.
            double halfSpan = (property.StationCount - 1) * property.StationPitch / 2
                + (property.TangentSampleCount > 1 ? property.TangentWidth / 2 : 0);
            double halfScan = property.ScanLength / 2;
            double radians = property.AngleDegrees * Math.PI / 180;
            double cos = Math.Abs(Math.Cos(radians));
            double sin = Math.Abs(Math.Sin(radians));
            double rounding = 1e-12 * (Math.Abs(property.CenterX) + Math.Abs(property.CenterY) + halfSpan + halfScan + 1);
            double dx = cos * halfSpan + sin * halfScan + rounding;
            double dy = sin * halfSpan + cos * halfScan + rounding;
            double left = Math.Floor(property.CenterX - dx), right = Math.Floor(property.CenterX + dx) + 1;
            double top = Math.Floor(property.CenterY - dy), bottom = Math.Floor(property.CenterY + dy) + 1;
            if (!(left >= 0 && top >= 0 && right < width && bottom < height))
            {
                return false;
            }

            region = new Rect((int)left, (int)top, (int)(right - left + 1), (int)(bottom - top + 1));
            return true;
        }

        // A rotated caliper may fit even when a corner of its enclosing rectangle is outside the source.
        // Only in that case inspect the bilinear support of the actual SDK station samples.
        private static bool Contains(VisionPipelineNormalizedSourceFootprint footprint, Rect region, RotatedCaliperToolProperty p)
        {
            if (footprint.Contains(region)) { return true; }
            if (p == null) { return false; }
            double angle = p.AngleDegrees * Math.PI / 180;
            double tx = Math.Cos(angle), ty = Math.Sin(angle);
            for (int i = 0; i < p.StationCount; i++)
            {
                double offset = (i - (p.StationCount - 1) / 2.0) * p.StationPitch;
                double x = p.CenterX + offset * tx, y = p.CenterY + offset * ty;
                for (int j = 0; j < p.ScanSampleCount; j++)
                {
                    double along = -p.ScanLength / 2 + j * (p.ScanLength / (p.ScanSampleCount - 1));
                    for (int k = 0; k < p.TangentSampleCount; k++)
                    {
                        double across = p.TangentSampleCount == 1 ? 0 : -p.TangentWidth / 2 + k * (p.TangentWidth / (p.TangentSampleCount - 1));
                        int left = (int)Math.Floor(x - along * ty + across * tx);
                        int top = (int)Math.Floor(y + along * tx + across * ty);
                        if (!footprint.Contains(new Rect(left, top, 2, 2))) { return false; }
                    }
                }
            }
            return true;
        }

        internal sealed record PreviewRegion(int Candidate, Point2d[] Corners, bool Inside);

        internal static IReadOnlyList<PreviewRegion> Preview(VisionPipelineStep step, IReadOnlyList<VisionPipelineMatchResultEvidence> candidates)
        {
            var regions = new List<PreviewRegion>();
            if (candidates.Count == 0 || !TryReadSettings(step, out var metric, out Rect roi, out _, out _) || metric == null
                || !TryConfiguration(step, new OpenCvSharp.Size(candidates[0].ImageWidth, candidates[0].ImageHeight), roi, out var config)
                || candidates.Count < config.MinimumInstances || candidates.Count > config.MaximumInstances
                || (!UsesPoints(step) && Positions.TryFindOverlap(candidates, config.MaximumOverlapRatio, out _))) { return regions; }

            var p = ReadCaliper(step);
            double angle = (p?.AngleDegrees ?? 0) * Math.PI / 180;
            double cos = Math.Cos(angle), sin = Math.Sin(angle);
            double dx = p == null ? (roi.Width - 1) / 2d : (p.StationCount - 1) * p.StationPitch / 2 + (p.TangentSampleCount > 1 ? p.TangentWidth / 2 : 0);
            double dy = p == null ? (roi.Height - 1) / 2d : p.ScanLength / 2;
            double cx = p?.CenterX ?? roi.X + dx, cy = p?.CenterY ?? roi.Y + dy;
            foreach (var match in Positions.OrderRowMajor(candidates, config.RowTolerance))
            {
                double delta = Same(Read(step, FollowRotation), "false") ? 0
                    : VisionPipelineFixtureFrameService.NormalizeAngle(match.Angle - config.ReferenceAngle);
                double scale = match.Scale / config.ReferenceScale;
                if (!Same(match.SourceStep, config.SourceStep) || !Same(match.CoordinateLayer, step.InputLayer)
                    || match.ImageWidth != config.ReferenceImageWidth || match.ImageHeight != config.ReferenceImageHeight
                    || !double.IsFinite(scale) || scale < config.MinimumScaleRatio || scale > config.MaximumScaleRatio
                    || Math.Abs(delta) > config.MaximumAngleDelta) { return Array.Empty<PreviewRegion>(); }
                using Mat matrix = VisionPipelineNormalizeImageTool.CreateMatrix(match.CenterX, match.CenterY,
                    config.ReferenceX, config.ReferenceY, delta, scale);
                var footprint = VisionPipelineNormalizedSourceFootprint.Create(matrix, match.ImageWidth, match.ImageHeight, InterpolationFlags.Linear);
                Point2d Corner(double x, double y) => footprint.Map(cx + x * cos - y * sin, cy + x * sin + y * cos);
                var corners = new[] { Corner(-dx, -dy), Corner(dx, -dy), Corner(dx, dy), Corner(-dx, dy) };
                regions.Add(new PreviewRegion(match.NativeIndex, corners, Contains(footprint, roi, p)));
            }
            return regions;
        }

        private static VisionPipelineStep CreateOperationStep(VisionPipelineStep step)
        {
            var body = VisionPipelineStepEditService.CopyStep(step);
            foreach (string key in body.Parameters.Keys.Where(IsParameter).ToArray()) { body.Parameters.Remove(key); }
            body.UseAcceptance = false;
            return body;
        }

        private static VisionPipelineStep Find(IReadOnlyList<VisionPipelineStep> earlier, string name)
        {
            if (name.Length == 0) { return null; }
            var selected = earlier.Where(s => s?.Enabled == true && Same(s.Name, name)).Take(2).ToArray();
            return selected.Length == 1 ? selected[0] : null;
        }

        internal static bool Compatible(VisionPipelineStep target, VisionPipelineStep source, string key)
        {
            if (source == null || !source.Enabled || source.InputDisplayOnly || source.OutputDisplayOnly
                || !Same(source.InputLayer, target.InputLayer)) { return false; }
            if (key == ReferenceStep) { return IsEnabled(source) && Read(source, ReferenceStep).Length == 0; }
            if (key == SiteStep)
            {
                return VisionPipelineGeometryMeasureService.IsGeometryMeasure(source.ToolType)
                    && VisionPipelineGeometryMeasureService.TryGetMode(source, out var mode) && mode == GeometryMeasurementMode.FeatureLayout
                    && Same(Read(source, VisionPipelineGeometryMeasureService.SourceStepAParameter), Read(target, Positions.SourceStepParameter))
                    && (!UsesPoints(target) || (Same(Read(source, VisionPipelineGeometryMeasureService.SourceFeatureAParameter), Read(target, SourceFeature))
                        && Read(source, "ContourTargetA").Length == 0));
            }

            string type = VisionPipelineNormalizer.NormalizeToolType(source.ToolType);
            return key == MaskStep && !IsEnabled(source) && VisionPipelineGrayMeasurement.ProducesMask(source, false)
                && Same(Read(source, "USE_ROI", "false"), "false") && Same(Read(source, "USE_FIXTURE_FRAME", "false"), "false")
                && type is "threshold" or "hsvrange"
                && VisionPipelineNormalizer.NormalizeToolType(target.ToolType) is "blob" or "contour";
        }

        internal static VisionPipelineStep ResolvePose(VisionPipelineStep step, IReadOnlyList<VisionPipelineStep> earlier)
        {
            string name = Read(step, ReferenceStep);
            if (name.Length == 0) { return step; }
            var reference = Find(earlier, name);
            if (!Compatible(step, reference, ReferenceStep)) { return null; }
            var copy = VisionPipelineStepEditService.CopyStep(step);
            foreach (string key in PoseKeys)
            {
                string old = copy.Parameters.Keys.FirstOrDefault(k => Same(k, key));
                if (old != null) { copy.Parameters.Remove(old); }
                string value = Read(reference, key, null);
                if (value != null) { copy.Parameters[key] = value; }
            }
            return copy;
        }

        internal static string GetSourceError(VisionPipelineStep step, IReadOnlyList<VisionPipelineStep> earlierEnabled)
        {
            if (!IsEnabled(step)) { return GetSettingsError(step); }
            step = ResolvePose(step, earlierEnabled);
            if (step == null) { return Text("InvalidReference"); }
            if (GetSettingsError(step) is string error) { return error; }
            foreach (string key in new[] { SiteStep, MaskStep })
            {
                string link = Read(step, key);
                if (link.Length == 0) { continue; }
                var producer = Find(earlierEnabled, link);
                if (!Compatible(step, producer, key)
                    || VisionPipelineLineFixtureService.FindSourceFrameOverwrite(producer, earlierEnabled, step.InputLayer) != null)
                {
                    return Text(key == SiteStep ? "InvalidSite" : "InvalidMask");
                }
            }
            string name = Read(step, Positions.SourceStepParameter);
            return CompatibleSource(step, Find(earlierEnabled, name), earlierEnabled)
                ? null : Text(UsesPoints(step) ? "InvalidPointSource" : "InvalidSource");
        }

        internal static bool CompatibleSource(VisionPipelineStep target, VisionPipelineStep source, IReadOnlyList<VisionPipelineStep> earlier)
        {
            if (source == null || !source.Enabled || source.InputDisplayOnly || source.OutputDisplayOnly
                || !Same(source.InputLayer, target.InputLayer)
                || VisionPipelineLineFixtureService.FindSourceFrameOverwrite(source, earlier, target.InputLayer) != null) { return false; }
            if (UsesPoints(target))
            {
                return VisionPipelinePointCollection.GetFeatureNames(source, GeometryMeasurementMode.FeatureLayout)
                    .Any(feature => Same(feature, Read(target, SourceFeature)));
            }
            return VisionPipelineFeatureLayoutService.SupportsPose(source)
                && int.TryParse(Read(source, "NUM_MATCH"), out int count) && count >= 2;
        }

        private static bool TryConfiguration(VisionPipelineStep step, OpenCvSharp.Size size, Rect region, out Positions.Configuration config)
        {
            var settings = new VisionPipelineStep { InputLayer = step.InputLayer };
            foreach (var pair in step.Parameters.Where(p => IsParameter(p.Key))) { settings.Parameters[pair.Key] = pair.Value; }
            settings.Parameters[Positions.RelativeRoiParameter] = FormattableString.Invariant($"{region.X},{region.Y},{region.Width},{region.Height}");
            if (UsesPoints(step))
            {
                foreach (string key in settings.Parameters.Keys.Where(key => Same(key, Positions.ReferenceAngleParameter)
                    || Same(key, Positions.ReferenceScaleParameter)).ToArray()) { settings.Parameters.Remove(key); }
                settings.Parameters[Positions.ReferenceAngleParameter] = "0";
                settings.Parameters[Positions.ReferenceScaleParameter] = "1";
            }
            if (bool.Parse(Read(step, Positions.RequireAllParameter, "true")))
            {
                settings.Parameters[Positions.MinimumPassCountParameter] = "1";
            }
            return Positions.TryReadConfiguration(settings, size, out config, out _);
        }

        internal static VisionToolResult Execute(VisionPipelineStep step, Mat input, VisionPipelineRunResult run,
            VisionPipelineSourceFrameId frame, CancellationToken token, Func<VisionPipelineStep, Mat, VisionToolResult> invoke)
        {
            var timer = Stopwatch.StartNew();
            var earlier = run.StepResults.Where(s => s?.Step?.Enabled == true).Select(s => s.Step).ToArray();
            step = ResolvePose(step, earlier);
            if (RequestsPointRotation(step))
            {
                return VisionToolResult.Failed(VisionToolErrorCode.InvalidParameter, Text("PointRotation"), timer.Elapsed);
            }
            if (step == null || !TryReadSettings(step, out Measurement metric, out Rect region, out double minimum, out double maximum)
                || metric == null || !TryConfiguration(step, input.Size(), region, out var config))
            {
                return VisionToolResult.Failed(VisionToolErrorCode.InvalidParameter, Text("InvalidSettings"), timer.Elapsed);
            }
            IReadOnlyList<VisionPipelineMatchResultEvidence> candidates;
            string[] pointIds = Array.Empty<string>();
            bool usesPoints = UsesPoints(step);
            if (usesPoints)
            {
                if (!VisionPipelinePointCollection.TryResolve(step, run, frame, config.SourceStep, Read(step, SourceFeature), "", out var points)
                    || points.Any(point => point.Value.X < 0 || point.Value.Y < 0 || point.Value.X >= input.Width || point.Value.Y >= input.Height))
                {
                    return RejectRun(input, timer, Text("InvalidPointSource"), 0);
                }
                pointIds = points.Select(point => point.Key).ToArray();
                candidates = PointPlacements(step, input.Size(), points);
            }
            else
            {
                if (!Positions.TryResolveSource(step, input, run, config.SourceStep, out candidates, out _))
                {
                    return RejectRun(input, timer, Text("InvalidSource"), candidates.Count);
                }
                var source = run.StepResults.Single(s => s?.Step?.Enabled == true && Same(s.Step.Name, config.SourceStep));
                if (!VisionPipelineGeometryFeatureStore.UsesFrame(source.ToolResult, frame)
                    || candidates.Select(match => match.NativeIndex).Distinct().Count() != candidates.Count)
                {
                    return VisionToolResult.Failed(VisionToolErrorCode.InvalidParameter, Text("InvalidSource"), timer.Elapsed);
                }
                if (Same(Read(step, FollowRotation), "false"))
                {
                    candidates = candidates.Select(candidate =>
                    {
                        var position = candidate.Clone();
                        position.Angle = config.ReferenceAngle;
                        return position;
                    }).ToArray();
                }
            }

            if (candidates.Count < config.MinimumInstances || candidates.Count > config.MaximumInstances)
            {
                return RejectRun(input, timer, Text("Failed"), candidates.Count);
            }

            if (!usesPoints && Positions.TryFindOverlap(candidates, config.MaximumOverlapRatio, out _))
            {
                return RejectRun(input, timer, Text("Failed"), candidates.Count);
            }

            VisionPipelineStep body = CreateOperationStep(step);
            var mask = Find(earlier, Read(step, MaskStep));
            if (Read(step, MaskStep).Length > 0)
            {
                if (!Compatible(step, mask, MaskStep)) { return RejectRun(input, timer, Text("InvalidMask"), candidates.Count); }
                body.InputLayer = mask.OutputLayer;
                var chain = new VisionPipeline();
                chain.Steps.AddRange(new[] { mask, body });
                VisionPipelineNormalizer.NormalizeChainedInspectionPreprocessing(chain, body, 1);
            }
            var sites = new Dictionary<string, string>(StringComparer.Ordinal);
            IReadOnlyList<(string Id, string State, Point2d? Expected)> unmeasuredSites = Array.Empty<(string, string, Point2d?)>();
            if (Read(step, SiteStep).Length > 0)
            {
                var layout = Find(earlier, Read(step, SiteStep));
                var assignment = run.StepResults.FirstOrDefault(s => s?.Step == layout);
                if (!Compatible(step, layout, SiteStep) || assignment?.AcceptancePassed != true || assignment.Skipped
                    || assignment.ToolResult is not VisionPipelineFeatureLayoutService.Result { Success: true } assigned
                    || !VisionPipelineGeometryFeatureStore.UsesFrame(assigned, frame))
                {
                    return RejectRun(input, timer, Text("InvalidSite"), candidates.Count);
                }
                if (usesPoints)
                {
                    unmeasuredSites = assigned.Layout.Sites.Values.Where(site => site.ObservationId == null)
                        .Select(site => (site.Id, site.Status.ToString(), site.ExpectedImagePoint)).ToArray();
                }
                foreach (var site in assigned.Layout.Sites.Values)
                {
                    if (site.ObservationId != null) { sites.Add(site.ObservationId, site.Id); }
                }
            }
            var geometry = new List<VisionPipelineGeometryFeatureResult>();
            var caliper = ReadCaliper(step);
            Operation operation = GetOperation(step);
            var selected = new[] { metric }.Concat(GetAdditionalMeasurements(step)).ToArray();
            var overlays = new List<VisionToolOverlay>();
            var items = new List<VisionPipelineMeasurementItem>();
            var observations = new List<VisionPipelineInstanceResult>();
            foreach (var match in Positions.OrderRowMajor(candidates, config.RowTolerance))
            {
                token.ThrowIfCancellationRequested();
                var valuesAtPosition = new double?[selected.Length];
                var states = Enumerable.Repeat("Unavailable", selected.Length).ToArray();
                var reasons = new string[selected.Length];
                string native = usesPoints ? pointIds[match.NativeIndex] : match.NativeIndex.ToString(CultureInfo.InvariantCulture);
                sites.TryGetValue(native, out string site);
                string id = site ?? native;
                void Measure(Mat normalized, VisionPipelineInstanceResult item, VisionPipelineNormalizedSourceFootprint footprint)
                {
                    using VisionToolResult intermediate = mask == null ? null : invoke(mask, normalized);
                    if (mask != null && (intermediate?.Success != true || VisionPipelineJudgment.IsMarked(intermediate)
                        || !VisionPipelineGrayMeasurement.IsValidMask(intermediate.ResultImage, normalized)))
                    {
                        Array.Fill(states, "Error");
                        item.RejectReason = Text("InvalidMask");
                        return;
                    }
                    token.ThrowIfCancellationRequested();
                    using VisionToolResult measured = invoke(body, intermediate?.ResultImage ?? normalized);
                    bool noDetection = operation.NoDetection != VisionToolErrorCode.None && measured.ErrorCode == operation.NoDetection;
                    bool measuredOk = measured.Success && !VisionPipelineJudgment.IsMarked(measured);
                    if (measuredOk && metric.Key == Metrics.LineLengthAvg)
                    {
                        VisionPipelineMetricEnrichmentService.Enrich(measured, body);
                    }
                    for (int i = 0; i < selected.Length; i++)
                    {
                        if (noDetection && selected[i].CountsNoDetection) { valuesAtPosition[i] = 0; }
                        else if (measuredOk && measured.Metrics.TryGetValue(selected[i].Key, out double number) && double.IsFinite(number))
                        {
                            valuesAtPosition[i] = number;
                        }
                        if (valuesAtPosition[i].HasValue) { states[i] = "Measured"; }
                        else
                        {
                            states[i] = noDetection ? "NoDetection" : VisionPipelineJudgment.IsNg(measured) || i > 0 ? "Unavailable" : "Error";
                            reasons[i] = string.IsNullOrWhiteSpace(measured.Message) ? Text("Unavailable") : measured.Message;
                        }
                    }

                    if (valuesAtPosition[0] is not double value)
                    {
                        item.RejectReason = reasons[0];
                        return;
                    }
                    if (metric.Key == Metrics.MeanValueAvg) { item.MeanValue = value; }
                    item.Accepted = value >= minimum && value <= maximum;
                    if (!item.Accepted) { states[0] = "Rejected"; item.RejectReason = reasons[0] = Text("Failed"); }
                    else { PublishGeometry(step, footprint, measured, input.Size(), match.Scale / config.ReferenceScale, id, geometry); }
                }

                var observation = Positions.InspectInstance(input, null, overlays, match, observations.Count + 1, config, Measure, footprint => Contains(footprint, region, caliper));
                if (usesPoints && site != null) { observation.InstanceId = site; }
                observations.Add(observation);
                for (int i = 0; i < selected.Length; i++)
                {
                    items.Add(new VisionPipelineMeasurementItem(observation.InstanceId, $"{config.SourceStep}/{native}",
                        states[i], selected[i].Key, UnitLabel(selected[i].Unit), valuesAtPosition[i],
                        reasons[i] ?? (valuesAtPosition[i].HasValue ? "" : observation.RejectReason)) { SiteId = site });
                }
                overlays[^1].Label = observation.InstanceId + " · " + id + " " + observation.StateText + " " + (valuesAtPosition[0]?.ToString("0.###", CultureInfo.InvariantCulture) ?? "—");
            }

            foreach (var site in unmeasuredSites)
            {
                foreach (var measurement in selected)
                {
                    items.Add(new VisionPipelineMeasurementItem(site.Id, "", site.State, measurement.Key,
                        UnitLabel(measurement.Unit), null, site.State) { SiteId = site.Id, ExpectedPosition = site.Expected });
                }
            }

            int positionCount = observations.Count + unmeasuredSites.Count;
            int passed = observations.Count(item => item.Accepted);
            bool accepted = (config.RequireAll ? passed == positionCount : passed >= config.MinimumPassCount)
                && !items.Any(item => item.State == "Error");
            var values = items.Where(item => item.Metric == metric.Key && item.Value.HasValue).Select(item => item.Value.Value).ToArray();
            var metrics = new Dictionary<string, double>
            {
                [Metrics.ResultCount] = positionCount,
                [Positions.InstanceCountMetric] = positionCount,
                [Positions.InstancePassCountMetric] = passed,
                [Positions.InstanceFailCountMetric] = positionCount - passed,
                [Positions.InstanceAggregatePassedMetric] = accepted ? 1 : 0,
                [ValidCountMetric] = values.Length,
                [ExcludedCountMetric] = positionCount - values.Length
            };
            if (values.Length > 0)
            {
                string[] keys = ValueMetricKeys(metric.Unit);
                metrics[keys[0]] = values.Min();
                metrics[keys[1]] = values.Max();
                metrics[keys[2]] = values.Average();
            }

            foreach (var feature in geometry)
            {
                overlays.Add(new VisionToolOverlay
                {
                    Kind = feature.Kind == VisionPipelineGeometryKind.Segment ? VisionToolOverlayKind.Line : VisionToolOverlayKind.Point,
                    Label = feature.FeatureName,
                    Center = new System.Drawing.PointF((float)feature.CenterX, (float)feature.CenterY),
                    Start = new System.Drawing.PointF((float)feature.X1, (float)feature.Y1),
                    End = new System.Drawing.PointF((float)feature.X2, (float)feature.Y2)
                });
            }
            VisionToolResult result = VisionToolResult.Passed(input.Clone(), timer.Elapsed, metrics, overlays);
            if (geometry.Count > 0) { VisionPipelineGeometryFeatureStore.Set(result, geometry); }
            VisionPipelineMeasurementItems.Set(result, items);
            if (metric.Key == Metrics.MeanValueAvg) { VisionPipelineInstanceResultStore.Set(result, observations); }
            if (!accepted) { VisionPipelineJudgment.MarkNg(result, Text("Failed")); }
            else { result.Message = Text("Passed"); }
            return result;
        }

        internal static IReadOnlyList<VisionPipelineMatchResultEvidence> PointPlacements(VisionPipelineStep step,
            OpenCvSharp.Size size, IReadOnlyList<KeyValuePair<string, Point2d>> points) =>
            points.Select((point, index) => new VisionPipelineMatchResultEvidence
            {
                NativeIndex = index, SourceStep = Read(step, Positions.SourceStepParameter), CoordinateLayer = step.InputLayer,
                ImageWidth = size.Width, ImageHeight = size.Height, CenterX = point.Value.X, CenterY = point.Value.Y
            }).ToArray();

        internal static IEnumerable<(string, VisionPipelineGeometryKind)> DeclaredFeatures(VisionPipelineStep step, IReadOnlyList<VisionPipelineStep> earlier)
        {
            var layout = Find(earlier, Read(step, SiteStep));
            if (layout == null || !VisionPipelineGeometryMeasureService.IsGeometryMeasure(layout.ToolType)) { yield break; }
            string type = VisionPipelineNormalizer.NormalizeToolType(step.ToolType);
            foreach (string site in VisionPipelineFeatureLayoutService.SiteNames(layout))
            {
                if (type is "line" or "linegauge" || (type == "rotatedcaliper" && Same(Read(step, "QualityGateEnabled"), "true")))
                {
                    yield return ("Segment@" + site, VisionPipelineGeometryKind.Segment);
                    if (type == "rotatedcaliper") { continue; }
                    yield return ("Start@" + site, VisionPipelineGeometryKind.Point);
                    yield return ("Midpoint@" + site, VisionPipelineGeometryKind.Point);
                    yield return ("End@" + site, VisionPipelineGeometryKind.Point);
                }
                else if (type is "blob" or "contour") { yield return ("Center@" + site, VisionPipelineGeometryKind.Point); }
            }
        }

        private static void PublishGeometry(VisionPipelineStep step, VisionPipelineNormalizedSourceFootprint footprint,
            VisionToolResult measured, OpenCvSharp.Size size, double scale, string id, List<VisionPipelineGeometryFeatureResult> result)
        {
            string type = VisionPipelineNormalizer.NormalizeToolType(step.ToolType);
            if (type is "blob" or "contour")
            {
                var objects = VisionPipelineObjectResultStore.Get(measured).Where(candidate => candidate.Accepted).ToArray();
                foreach (var obj in objects)
                {
                    var center = footprint.Map(obj.CenterX, obj.CenterY);
                    result.Add(new VisionPipelineGeometryFeatureResult
                    {
                        SourceStep = step.Name, CoordinateLayer = step.InputLayer,
                        Kind = VisionPipelineGeometryKind.Point, SupportCount = 1, SupportRatio = 1,
                        FeatureName = "Center@" + id + (objects.Length == 1 ? "" : "#" + obj.CandidateId),
                        ImageWidth = size.Width, ImageHeight = size.Height,
                        X1 = center.X, Y1 = center.Y, CenterX = center.X, CenterY = center.Y
                    });
                }
                return;
            }
            foreach (var local in VisionPipelineGeometryFeatureStore.Get(measured))
            {
                var mapped = local.Clone();
                mapped.FeatureName += "@" + id;
                mapped.CoordinateLayer = step.InputLayer;
                mapped.FitResidualPx *= scale;
                Point2d center = footprint.Map(local.CenterX, local.CenterY);
                mapped.CenterX = center.X;
                mapped.CenterY = center.Y;
                Point2d start = footprint.Map(local.X1, local.Y1);
                mapped.X1 = start.X;
                mapped.Y1 = start.Y;
                if (local.Kind == VisionPipelineGeometryKind.Segment)
                {
                    Point2d end = footprint.Map(local.X2, local.Y2);
                    mapped.X2 = end.X;
                    mapped.Y2 = end.Y;
                }
                else { mapped.X2 = mapped.Y2 = 0; }
                result.Add(mapped);
            }
        }

        private static VisionToolResult RejectRun(Mat input, Stopwatch timer, string reason, int count)
        {
            var result = VisionPipelineJudgment.Ng(reason, timer.Elapsed, input.Clone());
            result.Metrics[Positions.InstanceCountMetric] = count;
            result.Metrics[Positions.InstanceAggregatePassedMetric] = 0;
            result.Metrics[ValidCountMetric] = 0;
            result.Metrics[ExcludedCountMetric] = count;
            return result;
        }
    }
}
