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
using System.Runtime.CompilerServices;
using System.Threading;

namespace OpenVisionLab
{
    internal sealed record VisionPipelineCaliperPairTrackEvidence(
        IReadOnlyList<CaliperProfilePairs> Stations, IReadOnlyList<CaliperTrackSample> Samples);

    internal sealed class VisionPipelineCaliperPairTrackTool : ICancellableVisionTool
    {
        internal const string StartPolarityParameter = "StartPolarity";
        internal const string StartCenterParameter = "StartCenterPx";
        internal const string MaximumStartDistanceParameter = "MaximumStartDistancePx";
        internal const string MaximumShiftParameter = "MaximumShiftPx";
        internal const string MaximumWidthChangeParameter = "MaximumWidthChangePx";
        internal const string AmbiguityParameter = "AmbiguityPx";

        private const int MaximumPairs = 16_384;
        private const int MaximumTransitions = 2_000_000;
        private static readonly HashSet<string> allowedParameters = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            nameof(RotatedCaliperToolProperty.CenterX), nameof(RotatedCaliperToolProperty.CenterY),
            nameof(RotatedCaliperToolProperty.AngleDegrees), nameof(RotatedCaliperToolProperty.StationCount),
            nameof(RotatedCaliperToolProperty.StationPitch), nameof(RotatedCaliperToolProperty.ScanLength),
            nameof(RotatedCaliperToolProperty.ScanSampleCount), nameof(RotatedCaliperToolProperty.MinimumContrast),
            StartPolarityParameter, StartCenterParameter, MaximumStartDistanceParameter, MaximumShiftParameter,
            MaximumWidthChangeParameter, AmbiguityParameter, VisionPipelineGrayMeasurement.ConvertColorToGray
        };
        private static readonly ConditionalWeakTable<VisionToolResult, VisionPipelineCaliperPairTrackEvidence> evidenceByResult = new();

        private readonly RotatedCaliperToolProperty settings;
        private readonly CaliperPolarity startPolarity;
        private readonly double startCenter;
        private readonly double maximumStartDistance;
        private readonly double maximumShift;
        private readonly double maximumWidthChange;
        private readonly double ambiguity;
        private readonly bool convertColorToGray;

        internal VisionPipelineCaliperPairTrackTool(VisionPipelineStep step)
        {
            Name = step.Name;
            if (step.InputDisplayOnly || step.OutputDisplayOnly || step.Artifacts.Count != 0)
            {
                throw new ArgumentException(Message("UnsupportedStepOptions"));
            }

            var parameters = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (KeyValuePair<string, string> parameter in step.Parameters)
            {
                if (VisionPipelineNormalizer.IsBranchInputParameter(parameter.Key))
                {
                    if (!bool.TryParse(parameter.Value, out _))
                    {
                        throw new ArgumentException(Message("BooleanParameter", parameter.Key));
                    }
                    continue;
                }

                if (!allowedParameters.Contains(parameter.Key))
                {
                    throw new ArgumentException(Message("UnsupportedParameter", parameter.Key));
                }
                if (!parameters.TryAdd(parameter.Key, parameter.Value))
                {
                    throw new ArgumentException(Message("DuplicateParameter", parameter.Key));
                }
            }

            int scanSampleCount = ReadInteger(parameters, nameof(RotatedCaliperToolProperty.ScanSampleCount), 5, 1025);
            settings = new RotatedCaliperToolProperty
            {
                Shape = CaliperShape.Line,
                CenterX = ReadNumber(parameters, nameof(RotatedCaliperToolProperty.CenterX)),
                CenterY = ReadNumber(parameters, nameof(RotatedCaliperToolProperty.CenterY)),
                AngleDegrees = ReadNumber(parameters, nameof(RotatedCaliperToolProperty.AngleDegrees)),
                StationCount = ReadInteger(parameters, nameof(RotatedCaliperToolProperty.StationCount), 2, 512),
                StationPitch = ReadNumber(parameters, nameof(RotatedCaliperToolProperty.StationPitch), "PositiveParameter"),
                ScanLength = ReadNumber(parameters, nameof(RotatedCaliperToolProperty.ScanLength), "PositiveParameter"),
                ScanSampleCount = scanSampleCount,
                MinimumContrast = ReadNumber(parameters, nameof(RotatedCaliperToolProperty.MinimumContrast), "PositiveParameter"),
                Polarity = CaliperPolarity.Either,
                TangentWidth = 0,
                TangentSampleCount = 1,
                // The SDK will exclude unsupported response bins when forming pairs on clipped scans.
                MinimumProfileCoverage = 1D / scanSampleCount
            };

            double span = settings.StationPitch * (settings.StationCount - 1);
            double extent = span / 2 + settings.ScanLength / 2;
            if (!double.IsFinite(span) || !double.IsFinite(settings.AngleDegrees * Math.PI)
                || !double.IsFinite(Math.Abs(settings.CenterX) + extent)
                || !double.IsFinite(Math.Abs(settings.CenterY) + extent)
                || settings.ScanLength / (scanSampleCount - 1) == 0)
            {
                throw new ArgumentException(Message("InvalidGeometry"));
            }

            parameters.TryGetValue(StartPolarityParameter, out string polarity);
            if (string.Equals(polarity?.Trim(), nameof(CaliperPolarity.Rising), StringComparison.OrdinalIgnoreCase))
            {
                startPolarity = CaliperPolarity.Rising;
            }
            else if (string.Equals(polarity?.Trim(), nameof(CaliperPolarity.Falling), StringComparison.OrdinalIgnoreCase))
            {
                startPolarity = CaliperPolarity.Falling;
            }
            else
            {
                throw new ArgumentException(Message("StartPolarity"));
            }

            startCenter = ReadNumber(parameters, StartCenterParameter);
            maximumStartDistance = ReadNumber(parameters, MaximumStartDistanceParameter, "NonnegativeParameter");
            maximumShift = ReadNumber(parameters, MaximumShiftParameter, "NonnegativeParameter");
            maximumWidthChange = ReadNumber(parameters, MaximumWidthChangeParameter, "NonnegativeParameter");
            ambiguity = ReadNumber(parameters, AmbiguityParameter, "NonnegativeParameter");
            if (parameters.TryGetValue(VisionPipelineGrayMeasurement.ConvertColorToGray, out string convert)
                && !bool.TryParse(convert, out convertColorToGray))
            {
                throw new ArgumentException(Message("BooleanParameter", VisionPipelineGrayMeasurement.ConvertColorToGray));
            }
        }

        public string Name { get; }

        internal static VisionPipelineCaliperPairTrackEvidence GetEvidence(VisionToolResult result) =>
            result != null && evidenceByResult.TryGetValue(result, out var evidence) ? evidence : null;

        public VisionToolResult Execute(Mat source) => Execute(source, CancellationToken.None);

        public VisionToolResult Execute(Mat source, CancellationToken cancellationToken)
        {
            Stopwatch stopwatch = Stopwatch.StartNew();
            cancellationToken.ThrowIfCancellationRequested();
            if (source == null || source.IsDisposed || source.Empty()
                || !VisionPipelineGrayMeasurement.TryConvertInput(source, convertColorToGray, out Mat converted))
            {
                return VisionToolResult.Failed(VisionToolErrorCode.InputImageInvalid, Message("Input"), stopwatch.Elapsed);
            }

            using Mat convertedLifetime = converted;
            CaliperMeasurementEvidence measurement = RotatedCaliperTool.Measure(converted ?? source, settings,
                captureStationProfiles: true, cancellationToken: cancellationToken);
            var stations = new CaliperProfilePairs[measurement.Stations.Count];
            int pairCount = 0, previousCount = 0;
            long transitions = 0;
            for (int index = 0; index < stations.Length; index++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                CaliperProfilePairs pairs = CaliperProfilePairs.Measure(measurement.Stations[index].Profile, startPolarity);
                stations[index] = pairs;
                pairCount += pairs.Pairs.Count;
                // ponytail: bound the SDK's adjacent all-pairs search, which retains up to two paths per pair.
                transitions += 2L * previousCount * pairs.Pairs.Count;
                previousCount = pairs.Pairs.Count;
                if (pairCount > MaximumPairs || transitions > MaximumTransitions)
                {
                    return VisionToolResult.Failed(VisionToolErrorCode.InvalidParameter, Message("WorkLimit"), stopwatch.Elapsed);
                }
            }

            IReadOnlyList<CaliperTrackSample> samples = CaliperPairTrack.Evaluate(stations, startCenter, maximumStartDistance,
                maximumShift, maximumWidthChange, ambiguity, cancellationToken);
            CaliperTrackSample[] measured = samples.Where(sample => sample.Status == CaliperTrackStatus.Measured).ToArray();
            bool complete = measured.Length == settings.StationCount;
            cancellationToken.ThrowIfCancellationRequested();
            VisionToolResult result = complete
                ? VisionToolResult.Passed(source.Clone(), stopwatch.Elapsed)
                : VisionPipelineJudgment.Ng(Message("Incomplete", measured.Length, settings.StationCount), stopwatch.Elapsed, source.Clone());

            try
            {
                if (complete)
                {
                    result.Message = Message("Complete", measured.Length);
                    result.Metrics[VisionPipelineKnownMetrics.PairTrackMeanWidthPx] = measured.Average(sample => sample.Pair.WidthPx);
                }
                result.Metrics[VisionPipelineKnownMetrics.PairTrackCandidateCount] = pairCount;
                result.Metrics[VisionPipelineKnownMetrics.PairTrackMeasuredCount] = measured.Length;
                result.Metrics[VisionPipelineKnownMetrics.PairTrackMissingCount] = samples.Count(sample => sample.Status == CaliperTrackStatus.Missing);
                result.Metrics[VisionPipelineKnownMetrics.PairTrackOutsideStartRangeCount] = samples.Count(sample => sample.Status == CaliperTrackStatus.OutsideStartRange);
                result.Metrics[VisionPipelineKnownMetrics.PairTrackDisconnectedCount] = samples.Count(sample => sample.Status == CaliperTrackStatus.Disconnected);
                result.Metrics[VisionPipelineKnownMetrics.PairTrackAmbiguousCount] = samples.Count(sample => sample.Status == CaliperTrackStatus.Ambiguous);
                foreach (CaliperTrackSample sample in measured)
                {
                    Point2d start = sample.Pair.Start.EdgePoint.Value;
                    Point2d end = sample.Pair.End.EdgePoint.Value;
                    result.Overlays.Add(new VisionToolOverlay
                    {
                        Kind = VisionToolOverlayKind.Line,
                        Start = new PointF((float)start.X, (float)start.Y),
                        End = new PointF((float)end.X, (float)end.Y)
                    });
                }
                evidenceByResult.Add(result, new VisionPipelineCaliperPairTrackEvidence(Array.AsReadOnly(stations), samples));
                return result;
            }
            catch
            {
                result.Dispose();
                throw;
            }
        }

        private static double ReadNumber(Dictionary<string, string> parameters, string key, string rule = "FiniteParameter")
        {
            if (parameters.TryGetValue(key, out string text)
                && double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double value)
                && double.IsFinite(value)
                && (rule != "PositiveParameter" || value > 0)
                && (rule != "NonnegativeParameter" || value >= 0))
            {
                return value;
            }
            throw new ArgumentException(Message(rule, key));
        }

        private static int ReadInteger(Dictionary<string, string> parameters, string key, int minimum, int maximum)
        {
            if (parameters.TryGetValue(key, out string text)
                && int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int value)
                && value >= minimum && value <= maximum)
            {
                return value;
            }
            throw new ArgumentException(Message("IntegerParameter", key, minimum, maximum));
        }

        private static string Message(string key, params object[] values) =>
            string.Format(CultureInfo.CurrentCulture, OpenVisionLanguageService.T("Workbench.PairTrack." + key), values);
    }
}
