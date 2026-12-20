using OpenVisionLab.Vision2D.Result;
using OpenVisionLab.Vision2D.Tool;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;

namespace OpenVisionLab
{
    public sealed record VisionPipelineMeasurementItem(string Id, string SourceId, string State, string Metric,
        string Unit, double? Value, string Reason)
    {
        internal OpenCvSharp.Point2d? ExpectedPosition { get; init; }
        internal int? MeasuredOverlayIndex { get; init; }
        public string SiteId { get; init; }
    }

    internal static class VisionPipelineMeasurementItems
    {
        private static readonly ConditionalWeakTable<VisionToolResult, IReadOnlyList<VisionPipelineMeasurementItem>> Items = new();

        internal static void Set(VisionToolResult result, IEnumerable<VisionPipelineMeasurementItem> values) =>
            Items.Add(result, Array.AsReadOnly(values.ToArray()));

        internal static IReadOnlyList<VisionPipelineMeasurementItem> Get(VisionToolResult result)
        {
            if (result == null) { return Array.Empty<VisionPipelineMeasurementItem>(); }
            if (Items.TryGetValue(result, out var stored)) { return stored; }
            var stations = VisionPipelineCaliperProfilePairsTool.GetEvidence(result);
            if (stations.Count > 0) { return Array.AsReadOnly(DescribeStations(stations).ToArray()); }
            var track = VisionPipelineCaliperPairTrackTool.GetEvidence(result);
            if (track != null)
            {
                // The track emits one overlay for each measured sample, in sample order.
                int overlayIndex = 0;
                return Array.AsReadOnly(track.Samples.Select(s => new VisionPipelineMeasurementItem(
                    FormattableString.Invariant($"S{s.StationId}"), string.Empty, s.Status.ToString(), "Width", "px",
                    s.Status == CaliperTrackStatus.Measured ? s.Pair.WidthPx : null,
                    s.Status == CaliperTrackStatus.Measured ? string.Empty : s.Status.ToString())
                {
                    MeasuredOverlayIndex = s.Status == CaliperTrackStatus.Measured ? overlayIndex++ : null
                }).ToArray());
            }
            return Array.Empty<VisionPipelineMeasurementItem>();
        }

        private static IEnumerable<VisionPipelineMeasurementItem> DescribeStations(IReadOnlyList<VisionPipelineCaliperPairStation> stations)
        {
            // The profile emits pair-width segments in station/pair order.
            int overlayIndex = 0;
            foreach (var station in stations)
            {
                string source = FormattableString.Invariant($"S{station.StationId}");
                if (station.Evidence.Pairs.Count == 0)
                {
                    yield return new(source, source, "Unavailable", "Width", "px", null, station.Status.ToString());
                }
                foreach (var pair in station.Evidence.Pairs)
                {
                    string id = FormattableString.Invariant($"{source}.{pair.Ordinal}");
                    yield return new(id, source, "Measured", "Width", "px", pair.WidthPx, string.Empty)
                    {
                        MeasuredOverlayIndex = overlayIndex++
                    };
                    if (pair.Ordinal == 0) { continue; }
                    yield return new(id, source, pair.GapBeforePx.HasValue ? "Measured" : "Unavailable", "Gap", "px",
                        pair.GapBeforePx, pair.GapBeforePx.HasValue ? string.Empty : "NoSupport");
                    yield return new(id, source, pair.PitchFromPreviousPx.HasValue ? "Measured" : "Unavailable", "Pitch", "px",
                        pair.PitchFromPreviousPx, pair.PitchFromPreviousPx.HasValue ? string.Empty : "NoSupport");
                }
            }
        }

        internal static IEnumerable<VisionPipelineMeasurementItem> DescribeRow(FeatureRowInspection row,
            IReadOnlyList<FeatureRowObservation> ordered)
        {
            foreach (var source in row.Observations)
            {
                string status = !source.InRow ? "Outside" : row.Sites.Count == 0 ? "Observed" :
                    source.FirstEligibleSite is int n ? row.Sites[n].Status.ToString() : "Unassigned";
                yield return new VisionPipelineMeasurementItem(source.Id, source.Id, status, "Station", "px",
                    source.StationPx, source.InRow ? string.Empty : "Outside");
            }
            string Name(int i) => row.Sites.Count == 0 ? ordered[i].Id : FormattableString.Invariant($"Site{i + 1}");
            for (int i = 0; i < ordered.Count; i++)
            {
                var current = ordered[i];
                if (row.Sites.Count > 0)
                {
                    string state = row.Sites[i].Status.ToString();
                    yield return new VisionPipelineMeasurementItem(Name(i), current?.Id ?? string.Empty, state, "Position", "px",
                        current?.StationPx, current == null ? state : string.Empty);
                }
                if (i == 0) { continue; }
                var previous = ordered[i - 1];
                double? length = current?.StationPx - previous?.StationPx;
                if (length.HasValue && !double.IsFinite(length.Value)) { length = null; }
                string why = length.HasValue ? string.Empty :
                    previous == null ? row.Sites[i - 1].Status.ToString() :
                    current == null ? row.Sites[i].Status.ToString() : "NonFinite";
                yield return new VisionPipelineMeasurementItem(Name(i - 1) + " → " + Name(i),
                    (previous?.Id ?? "—") + " → " + (current?.Id ?? "—"),
                    length.HasValue ? "Measured" : "Unavailable", "Pitch", "px", length, why);
            }
        }
    }
}
