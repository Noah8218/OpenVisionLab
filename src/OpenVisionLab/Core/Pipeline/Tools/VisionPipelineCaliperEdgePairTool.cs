using OpenCvSharp;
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
    internal sealed class VisionPipelineCaliperEdgePairTool : ICancellableVisionTool
    {
        internal const string SectionCenterParameter = "SectionCenter";
        internal const string SectionDirectionParameter = "SectionDirection";
        internal const string MaximumParallelAngleParameter = "MaximumParallelAngleDegrees";
        internal const string MaximumSupportDistanceParameter = "MaximumSupportDistancePx";
        internal const string EquivalentIntersectionParameter = "EquivalentIntersectionPx";
        private const string LeftPrefix = "Left.";
        private const string RightPrefix = "Right.";
        private const string Selections = "Selections";

        private readonly string inputLayer;
        private readonly Point2d sectionCenter;
        private readonly Point2d sectionDirection;
        private readonly double maximumParallelAngle;
        private readonly double maximumSupportDistance;
        private readonly double equivalentIntersection;
        private readonly bool diagnostics;
        private readonly RotatedCaliperToolProperty[] left;
        private readonly RotatedCaliperToolProperty[] right;

        internal VisionPipelineCaliperEdgePairTool(VisionPipelineStep step)
        {
            Name = step.Name;
            inputLayer = step.InputLayer;
            if (step.Artifacts.Count != 0)
            {
                throw new ArgumentException("CaliperEdgePair does not accept artifact references.");
            }

            diagnostics = VisionPipelineGrayMeasurement.ReadHostOption(step, nameof(RotatedCaliperTool.UseDiagnosticOverlays));
            VisionPipelineGrayMeasurement.ReadHostOption(step, VisionPipelineGrayMeasurement.ConvertColorToGray);
            VisionPipelineGrayMeasurement.ReadHostOption(step, VisionPipelineFixtureFrameService.ConsumeParameter);
            VisionPipelineGrayMeasurement.ReadHostOption(step, VisionPipelineNormalizer.AllowBranchInputParameter);
            VisionPipelineGrayMeasurement.ReadHostOption(step, VisionPipelineNormalizer.AllowBranchInputAlias);
            var parameters = new Dictionary<string, string>(step.Parameters, StringComparer.OrdinalIgnoreCase);
            foreach (string key in parameters.Keys)
            {
                if (!key.StartsWith(LeftPrefix, StringComparison.OrdinalIgnoreCase)
                    && !key.StartsWith(RightPrefix, StringComparison.OrdinalIgnoreCase)
                    && !IsPairParameter(key))
                {
                    throw new ArgumentException($"'{key}' is not supported by CaliperEdgePair.");
                }
            }

            sectionCenter = ReadPoint(parameters, SectionCenterParameter);
            sectionDirection = NormalizeDirection(ReadPoint(parameters, SectionDirectionParameter));
            maximumParallelAngle = ReadNumber(parameters, MaximumParallelAngleParameter, 90d);
            maximumSupportDistance = ReadNumber(parameters, MaximumSupportDistanceParameter, double.MaxValue);
            equivalentIntersection = ReadNumber(parameters, EquivalentIntersectionParameter, double.MaxValue);
            left = ReadBoundary(parameters, LeftPrefix);
            right = ReadBoundary(parameters, RightPrefix);
        }

        public string Name { get; }

        public VisionToolResult Execute(Mat source) => Execute(source, CancellationToken.None);

        public VisionToolResult Execute(Mat source, CancellationToken cancellationToken)
        {
            Stopwatch elapsed = Stopwatch.StartNew();
            cancellationToken.ThrowIfCancellationRequested();
            if (source == null || source.Empty() || source.Dims != 2 || source.Type() != MatType.CV_8UC1)
            {
                return VisionToolResult.Failed(VisionToolErrorCode.InputImageInvalid,
                    "CaliperEdgePair requires a two-dimensional Gray8 (CV_8UC1) image.", elapsed.Elapsed);
            }

            CaliperMeasurementEvidence[] first = Measure(source, left, cancellationToken);
            CaliperMeasurementEvidence[] second = Measure(source, right, cancellationToken);
            CaliperEdgePairSelection pair = CaliperEdgePairSelection.Select(
                first, second, sectionCenter, sectionDirection, maximumParallelAngle, maximumSupportDistance,
                equivalentIntersection, cancellationToken);
            CaliperSectionWidth width = pair.Measurement;
            VisionToolResult result = pair.Status == CaliperEdgePairStatus.Measured
                ? VisionToolResult.Passed(source.Clone(), elapsed.Elapsed)
                : VisionPipelineJudgment.Unmeasured($"CaliperEdgePair: {pair.Status}.", elapsed.Elapsed, source.Clone());
            try
            {
                bool measured = pair.Status == CaliperEdgePairStatus.Measured;
                result.Metrics[VisionPipelineKnownMetrics.ResultCount] = measured ? 1d : 0d;
                result.Metrics["CaliperEdgePair.Status"] = (int)pair.Status;
                result.Metrics["SectionCenterX"] = sectionCenter.X;
                result.Metrics["SectionCenterY"] = sectionCenter.Y;
                result.Metrics["SectionDirectionX"] = sectionDirection.X;
                result.Metrics["SectionDirectionY"] = sectionDirection.Y;
                AddCandidateEvidence(result, left, first, pair.FirstCandidateIndex, LeftPrefix);
                AddCandidateEvidence(result, right, second, pair.SecondCandidateIndex, RightPrefix);
                if (measured)
                {
                    Point2d firstIntersection = width.FirstIntersection.Value;
                    Point2d secondIntersection = width.SecondIntersection.Value;
                    result.Metrics[VisionPipelineKnownMetrics.CaliperEdgePairWidthPx] = width.WidthPx.Value;
                    result.Metrics["FirstIntersectionX"] = firstIntersection.X;
                    result.Metrics["FirstIntersectionY"] = firstIntersection.Y;
                    result.Metrics["SecondIntersectionX"] = secondIntersection.X;
                    result.Metrics["SecondIntersectionY"] = secondIntersection.Y;
                    result.Metrics["FirstSupportDistancePx"] = width.FirstSupportDistancePx.Value;
                    result.Metrics["SecondSupportDistancePx"] = width.SecondSupportDistancePx.Value;
                    VisionPipelineStep origin = new VisionPipelineStep { Name = Name, InputLayer = inputLayer };
                    VisionPipelineGeometryFeatureStore.Set(result, new[]
                    {
                        VisionPipelineGeometryMeasureService.CreatePoint(origin, source, "Start", firstIntersection),
                        VisionPipelineGeometryMeasureService.CreatePoint(origin, source, "End", secondIntersection),
                        VisionPipelineGeometryMeasureService.CreatePoint(origin, source, "Midpoint", (firstIntersection + secondIntersection) * 0.5)
                    });
                    result.Message = "CaliperEdgePair: Measured.";
                    result.Overlays.Add(new VisionToolOverlay
                    {
                        Kind = VisionToolOverlayKind.Line,
                        Label = "Measured section / input px",
                        Start = ToPointF(firstIntersection),
                        End = ToPointF(secondIntersection)
                    });
                }

                return result;
            }
            catch
            {
                result.Dispose();
                throw;
            }
        }

        internal void ApplyFixture(VisionPipelineStep runtimeStep, MatchingCoordinateTransform transform)
        {
            Point2d followedCenter = transform.TransformPoint(sectionCenter);
            Point2d followedTip = transform.TransformPoint(sectionCenter + sectionDirection);
            Point2d followedDirection = NormalizeDirection(followedTip - followedCenter);
            SetParameter(runtimeStep.Parameters, SectionCenterParameter, FormatPoint(followedCenter));
            SetParameter(runtimeStep.Parameters, SectionDirectionParameter, FormatPoint(followedDirection));
            ApplyBoundaryFixture(runtimeStep.Parameters, transform, left[0], LeftPrefix);
            ApplyBoundaryFixture(runtimeStep.Parameters, transform, right[0], RightPrefix);
        }

        private static void ApplyBoundaryFixture(IDictionary<string, string> parameters, MatchingCoordinateTransform transform,
            RotatedCaliperToolProperty settings, string prefix)
        {
            Point2d point = transform.TransformPoint(new Point2d(settings.CenterX, settings.CenterY));
            SetParameter(parameters, prefix + nameof(settings.CenterX), point.X.ToString("R", CultureInfo.InvariantCulture));
            SetParameter(parameters, prefix + nameof(settings.CenterY), point.Y.ToString("R", CultureInfo.InvariantCulture));
            double angle = VisionPipelineFixtureFrameService.TransformMeasurementAngle(settings.AngleDegrees, transform);
            SetParameter(parameters, prefix + nameof(settings.AngleDegrees), angle.ToString("R", CultureInfo.InvariantCulture));
        }

        private static void SetParameter(IDictionary<string, string> parameters, string key, string value)
        {
            string existing = parameters.Keys.FirstOrDefault(name => string.Equals(name, key, StringComparison.OrdinalIgnoreCase));
            parameters[existing ?? key] = value;
        }

        private static CaliperMeasurementEvidence[] Measure(Mat source, RotatedCaliperToolProperty[] settings, CancellationToken token)
        {
            var candidates = new CaliperMeasurementEvidence[settings.Length];
            for (int i = 0; i < candidates.Length; i++)
            {
                candidates[i] = RotatedCaliperTool.Measure(source, settings[i], cancellationToken: token);
            }

            return candidates;
        }

        private void AddCandidateEvidence(VisionToolResult result, RotatedCaliperToolProperty[] settings, CaliperMeasurementEvidence[] candidates,
            int? selectedIndex, string prefix)
        {
            result.Metrics[prefix + "CandidateCount"] = candidates.Length;
            if (selectedIndex is int selected)
            {
                result.Metrics[prefix + "SelectedIndex"] = selected;
                result.Metrics[prefix + "SelectedMode"] = (int)settings[selected].Selection;
            }

            for (int index = 0; index < candidates.Length; index++)
            {
                CaliperMeasurementEvidence candidate = candidates[index];
                string metricPrefix = candidates.Length == 1 ? prefix : prefix + settings[index].Selection + ".";
                AddCandidateMetrics(result.Metrics, metricPrefix, candidate);
                if (candidates.Length > 1 && index == selectedIndex)
                {
                    AddCandidateMetrics(result.Metrics, prefix, candidate);
                }

                if (!diagnostics)
                {
                    continue;
                }

                foreach (int pointId in candidate.UsedPointIds)
                {
                    PointF point = ToPointF(candidate.Stations[pointId].EdgePoint.Value);
                    result.Overlays.Add(new VisionToolOverlay { Kind = VisionToolOverlayKind.Point, Label = metricPrefix + "edge", Center = point, Points = { point } });
                }
            }
        }

        private static void AddCandidateMetrics(IDictionary<string, double> metrics, string prefix, CaliperMeasurementEvidence candidate)
        {
            metrics[prefix + "Caliper.ObservedPointCount"] = candidate.OriginalPointIds.Count;
            metrics[prefix + "Caliper.UsedPointCount"] = candidate.UsedPointIds.Count;
            if (candidate.Acceptance != CaliperAcceptance.NotEvaluated)
            {
                metrics[prefix + "Caliper.QualityAccepted"] = candidate.Acceptance == CaliperAcceptance.Accepted ? 1d : 0d;
            }

            if (candidate.Line != null)
            {
                metrics[prefix + "Caliper.LineCenterXPx"] = candidate.Line.CenterX;
                metrics[prefix + "Caliper.LineCenterYPx"] = candidate.Line.CenterY;
            }
        }

        private static RotatedCaliperToolProperty[] ReadBoundary(Dictionary<string, string> parameters, string prefix)
        {
            var step = new VisionPipelineStep { ToolType = "RotatedCaliper" };
            string modesParameter = prefix + Selections;
            string selection = nameof(RotatedCaliperToolProperty.Selection);
            bool hasModes = parameters.TryGetValue(modesParameter, out string modesText);
            bool hasMode = parameters.TryGetValue(prefix + selection, out string modeText);
            if (hasModes && hasMode)
            {
                throw new ArgumentException($"{prefix}Selection and {modesParameter} cannot be set together.");
            }

            foreach (KeyValuePair<string, string> parameter in parameters)
            {
                if (parameter.Key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(parameter.Key, modesParameter, StringComparison.OrdinalIgnoreCase))
                {
                    step.Parameters.Add(parameter.Key.Substring(prefix.Length), parameter.Value);
                }
            }

            string[] required = { nameof(RotatedCaliperToolProperty.CenterX), nameof(RotatedCaliperToolProperty.CenterY),
                nameof(RotatedCaliperToolProperty.Polarity) };
            foreach (string key in required)
            {
                if (!parameters.ContainsKey(prefix + key))
                {
                    throw new ArgumentException($"CaliperEdgePair requires {prefix}{key}.");
                }
            }

            using RotatedCaliperTool caliper = (RotatedCaliperTool)VisionPipelineToolFactory.Create(step);
            if (caliper.property.Shape != CaliperShape.Line || !caliper.property.QualityGateEnabled)
            {
                throw new ArgumentException($"{prefix} requires Shape=Line and QualityGateEnabled=true.");
            }

            CaliperSelection[] modes = hasModes ? ReadModes(modesText, modesParameter)
                : hasMode ? new[] { ReadMode(modeText, prefix + selection) }
                : new[] { caliper.property.Selection };
            var settings = new RotatedCaliperToolProperty[modes.Length];
            for (int i = 0; i < modes.Length; i++)
            {
                if (modes[i] == caliper.property.Selection)
                {
                    settings[i] = caliper.property;
                    continue;
                }

                SetParameter(step.Parameters, selection, modes[i].ToString());
                using RotatedCaliperTool variant = (RotatedCaliperTool)VisionPipelineToolFactory.Create(step);
                settings[i] = variant.property;
            }

            return settings;
        }

        private static CaliperSelection[] ReadModes(string text, string key)
        {
            CaliperSelection[] modes = (text ?? string.Empty).Split(',').Select(item => ReadMode(item, key)).ToArray();
            if (modes.Distinct().Count() != modes.Length)
            {
                throw new ArgumentException($"{key} cannot repeat a selection mode.");
            }

            return modes;
        }

        private static CaliperSelection ReadMode(string text, string key)
        {
            string name = text?.Trim();
            if (Enum.TryParse(name, true, out CaliperSelection value) && Enum.IsDefined(value)
                && string.Equals(name, value.ToString(), StringComparison.OrdinalIgnoreCase))
            {
                return value;
            }

            throw new ArgumentException($"{key} requires Strongest, First or Last.");
        }

        private static bool IsPairParameter(string key) =>
            string.Equals(key, SectionCenterParameter, StringComparison.OrdinalIgnoreCase)
            || string.Equals(key, SectionDirectionParameter, StringComparison.OrdinalIgnoreCase)
            || string.Equals(key, MaximumParallelAngleParameter, StringComparison.OrdinalIgnoreCase)
            || string.Equals(key, MaximumSupportDistanceParameter, StringComparison.OrdinalIgnoreCase)
            || string.Equals(key, EquivalentIntersectionParameter, StringComparison.OrdinalIgnoreCase)
            || string.Equals(key, VisionPipelineGrayMeasurement.ConvertColorToGray, StringComparison.OrdinalIgnoreCase)
            || VisionPipelineGrayMeasurement.IsCaliperHostOption(key)
            || VisionPipelineNormalizer.IsBranchInputParameter(key);

        private static Point2d ReadPoint(Dictionary<string, string> parameters, string key)
        {
            if (parameters.TryGetValue(key, out string text) && TryReadPoint(text, out Point2d point))
            {
                return point;
            }

            throw new ArgumentException($"{key} requires two invariant finite numbers separated by a comma.");
        }

        internal static bool TryReadPoint(string text, out Point2d point)
        {
            string[] fields = (text ?? string.Empty).Split(',');
            if (fields.Length == 2 && TryReadFinite(fields[0], out double x) && TryReadFinite(fields[1], out double y))
            {
                point = new Point2d(x, y);
                return true;
            }

            point = default;
            return false;
        }

        private static double ReadNumber(Dictionary<string, string> parameters, string key, double maximum)
        {
            if (parameters.TryGetValue(key, out string text) && TryReadFinite(text, out double value)
                && value >= 0d && value <= maximum)
            {
                return value;
            }

            string requirement = key == MaximumParallelAngleParameter
                ? "a value from 0 to 90 degrees"
                : "a finite, nonnegative value in pixels";
            throw new ArgumentException($"{key} requires {requirement}.");
        }

        private static bool TryReadFinite(string text, out double value) =>
            double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && double.IsFinite(value);

        private static Point2d NormalizeDirection(Point2d direction)
        {
            double scale = Math.Max(Math.Abs(direction.X), Math.Abs(direction.Y));
            if (!double.IsFinite(scale) || scale == 0d)
            {
                throw new ArgumentException("SectionDirection must define a nonzero finite vector.");
            }

            double x = direction.X / scale;
            double y = direction.Y / scale;
            double length = Math.Sqrt(x * x + y * y);
            return new Point2d(x / length, y / length);
        }

        private static PointF ToPointF(Point2d point) => new PointF((float)point.X, (float)point.Y);

        private static string FormatPoint(Point2d point) =>
            point.X.ToString("R", CultureInfo.InvariantCulture) + "," + point.Y.ToString("R", CultureInfo.InvariantCulture);

    }
}
