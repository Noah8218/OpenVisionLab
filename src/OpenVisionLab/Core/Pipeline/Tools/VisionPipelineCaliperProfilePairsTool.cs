using OpenCvSharp;
using OpenVisionLab.Vision2D.Pipeline;
using OpenVisionLab.Vision2D.Property;
using OpenVisionLab.Vision2D.Result;
using OpenVisionLab.Vision2D.Tool;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;

namespace OpenVisionLab
{
    public sealed record VisionPipelineCaliperPairStation(CaliperStationEvidence Station, CaliperProfilePairs Evidence)
    {
        public int StationId => Station.StationId;
        public CaliperStationStatus Status => Station.Status;
    }

    internal sealed class VisionPipelineCaliperProfilePairsTool : ICancellableVisionTool
    {
        internal const string ModeParameter = "ProfilePairs";

        internal enum ProfileMode { Off, Rising, Falling }

        private static readonly ConditionalWeakTable<VisionToolResult, IReadOnlyList<VisionPipelineCaliperPairStation>> Results = new();
        private readonly RotatedCaliperToolProperty settings;
        private readonly CaliperPolarity startPolarity;

        public string Name { get; }

        internal VisionPipelineCaliperProfilePairsTool(string name, RotatedCaliperToolProperty settings, ProfileMode mode)
        {
            Name = name;
            this.settings = settings;
            this.settings.Polarity = CaliperPolarity.Either;
            this.settings.QualityGateEnabled = false;
            startPolarity = mode == ProfileMode.Rising ? CaliperPolarity.Rising : CaliperPolarity.Falling;
        }

        internal static IReadOnlyList<VisionPipelineCaliperPairStation> GetEvidence(VisionToolResult result) =>
            result != null && Results.TryGetValue(result, out var stations) ? stations : Array.Empty<VisionPipelineCaliperPairStation>();

        internal static bool IsEnabled(VisionPipelineStep step) =>
            VisionPipelineNormalizer.NormalizeToolType(step?.ToolType) == "rotatedcaliper"
            && TryReadMode(step.Parameters.FirstOrDefault(entry => IsModeParameter(entry.Key)).Value, out ProfileMode mode)
            && mode != ProfileMode.Off;

        internal static bool IsModeParameter(string key) => string.Equals(key, ModeParameter, StringComparison.OrdinalIgnoreCase);

        internal static bool TryReadMode(string value, out ProfileMode mode)
        {
            mode = ProfileMode.Off;
            return string.IsNullOrWhiteSpace(value)
                || (Enum.TryParse(value, true, out mode) && Enum.IsDefined(mode)
                    && string.Equals(value.Trim(), mode.ToString(), StringComparison.OrdinalIgnoreCase));
        }

        internal static ProfileMode ReadMode(VisionPipelineStep step)
        {
            string[] values = step.Parameters.Where(entry => IsModeParameter(entry.Key)).Select(entry => entry.Value).ToArray();
            if (values.Length > 1 || !TryReadMode(values.FirstOrDefault(), out ProfileMode mode))
            {
                throw new ArgumentException(OpenVisionLanguageService.T("Workbench.CaliperProfilePairs.InvalidMode"));
            }
            return mode;
        }

        public VisionToolResult Execute(Mat source) => Execute(source, CancellationToken.None);

        public VisionToolResult Execute(Mat source, CancellationToken cancellationToken)
        {
            var timer = Stopwatch.StartNew();
            if (source == null || source.Empty() || source.Dims != 2 || source.Type() != MatType.CV_8UC1)
            {
                return VisionToolResult.Failed(VisionToolErrorCode.InputImageInvalid,
                    OpenVisionLanguageService.T("Workbench.CaliperDraft.InputGray"), timer.Elapsed);
            }

            CaliperMeasurementEvidence scan = RotatedCaliperTool.Measure(source, settings,
                captureStationProfiles: true, cancellationToken: cancellationToken);
            var stations = new VisionPipelineCaliperPairStation[scan.Stations.Count];
            var overlays = new List<VisionToolOverlay>();
            for (int index = 0; index < stations.Length; index++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                CaliperStationEvidence station = scan.Stations[index];
                CaliperProfilePairs measurement = CaliperProfilePairs.Measure(station.Profile, startPolarity);
                stations[index] = new VisionPipelineCaliperPairStation(station, measurement);
                foreach (CaliperProfilePair pair in measurement.Pairs)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    overlays.Add(new VisionToolOverlay
                    {
                        Kind = VisionToolOverlayKind.Line,
                        Start = new PointF((float)pair.Start.EdgePoint.Value.X, (float)pair.Start.EdgePoint.Value.Y),
                        End = new PointF((float)pair.End.EdgePoint.Value.X, (float)pair.End.EdgePoint.Value.Y)
                    });
                }
            }

            cancellationToken.ThrowIfCancellationRequested();
            var result = VisionToolResult.Passed(source.Clone(), timer.Elapsed,
                new Dictionary<string, double> { [VisionPipelineKnownMetrics.ResultCount] = overlays.Count }, overlays);
            Results.Add(result, Array.AsReadOnly(stations));
            if (overlays.Count == 0)
            {
                VisionPipelineJudgment.MarkNg(result, OpenVisionLanguageService.T("Workbench.CaliperProfilePairs.NoPairs"));
            }
            return result;
        }
    }
}
