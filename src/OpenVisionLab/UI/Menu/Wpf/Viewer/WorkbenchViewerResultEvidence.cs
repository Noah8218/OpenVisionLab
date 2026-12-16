using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace OpenVisionLab
{
    internal sealed record WorkbenchViewerOverlayAppearance(Color? Color, double Width, double Opacity, int Order);

    internal sealed record WorkbenchViewerResultSnapshot(Guid Step, string Context, WeakReference<VisionPipelineStepResultSummary> Run,
        WeakReference<BitmapSource> Input, WorkbenchViewerResultEvidence Evidence,
        IReadOnlyDictionary<Guid, WorkbenchViewerStepSettings> Settings, string InputName, DateTime CapturedAt)
    {
        internal const int Limit = 12;
        public string DisplayName => CapturedAt.ToString("HH:mm:ss.fff", CultureInfo.CurrentCulture) + " · " + InputName;
    }

    internal sealed record WorkbenchViewerStepSettings(string ToolType, IReadOnlyDictionary<string, string> Parameters);

    internal sealed record WorkbenchViewerResultEvidence(string Name, string Input, BitmapSource Image,
        IReadOnlyDictionary<string, string> Parameters, IReadOnlyDictionary<string, double> Metrics,
        IReadOnlyList<string> Positions, IReadOnlyList<string> Measurements, int? Accepted, int? Candidates)
    {
        internal static WorkbenchViewerResultEvidence Capture(VisionPipelineStepResultSummary result, BitmapSource preview,
            IReadOnlyDictionary<string, string> parameters)
        {
            string[] positions;
            int? accepted = null, candidates = null;
            if (result.ObjectResults.Count > 0)
            {
                positions = result.ObjectResults.Select(o => Position(o.CandidateId, o.CenterX, o.CenterY,
                    o.CoordinateFrame, o.StateText)).ToArray();
                accepted = result.ObjectResults.Count(o => o.Accepted);
                candidates = result.ObjectResults.Count;
            }
            else if (result.MatchResults.Count > 0)
            {
                positions = result.MatchResults.Select(o => Position(o.NativeIndex.ToString(CultureInfo.CurrentCulture),
                    o.CenterX, o.CenterY, o.CoordinateLayer, o.Score.ToString("0.###", CultureInfo.CurrentCulture))).ToArray();
            }
            else
            {
                positions = result.InstanceResults.Select(o => Position(o.InstanceId, o.CenterX, o.CenterY,
                    result.InputLayer, o.StateText)).ToArray();
                if (result.InstanceResults.Count > 0)
                {
                    accepted = result.InstanceResults.Count(o => o.Accepted);
                    candidates = result.InstanceResults.Count;
                }
                else
                {
                    positions = result.GeometryFeatures.Select(g => g.FeatureName + " · " + g.GeometryText + " px · " + g.CoordinateLayer).ToArray();
                }
            }

            string[] measurements = result.MeasurementItems.Select(m =>
            {
                string label = OpenVisionPipelineReviewResultPresenter.WorkbenchMetricName(m.Metric);
                string value = m.Value?.ToString("0.###", CultureInfo.CurrentCulture) ?? "—";
                return string.Join(" · ", new[] { m.Id, label, (value + " " + m.Unit).Trim(), m.Reason }
                    .Where(t => !string.IsNullOrWhiteSpace(t)));
            }).ToArray();
            return new WorkbenchViewerResultEvidence(result.Name, result.InputLayer, preview,
                parameters,
                result.Metrics.ToDictionary(m => m.Key, m => m.Value, StringComparer.OrdinalIgnoreCase),
                positions, measurements, accepted, candidates);
        }

        private static string Position(string id, double x, double y, string layer, string state) =>
            string.Format(CultureInfo.CurrentCulture, "{0} · X {1:0.###}  Y {2:0.###} px · {3} · {4}", id, x, y, layer, state);
    }
}
