using OpenVisionLab.Core.Integration;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;

namespace OpenVisionLab
{
    internal sealed record VisionReplayTarget(int Step, string Name, string Metric, string Unit)
    {
        internal bool Known => !string.IsNullOrEmpty(Metric) && Unit != TwoDIntegrationMetricUnits.Unknown
            && TwoDIntegrationMetricUnits.Resolve(Metric) == Unit;
    }

    internal sealed record VisionReplayExpectation(VisionReplayTarget Target, double Value, double? Tolerance);

    internal sealed record VisionReplayCase(VisionReplayFile Image, string Expected, VisionReplayTarget Target, double? Value)
    {
        [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public double? Tolerance { get; init; }

        [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public VisionReplayExpectation[] Additional { get; init; }

        internal bool Extended => Tolerance.HasValue || Additional != null;

        internal IEnumerable<VisionReplayExpectation> Expectations()
        {
            if (Target != null && Value.HasValue) yield return new(Target, Value.Value, Tolerance);
            if (Additional != null) foreach (var item in Additional) yield return item;
        }
    }

    // A local set references original files. Opening it never loads a pipeline or executes images.
    internal sealed record VisionReplaySet(int Version, string Definition, VisionReplayFile[] Assets, VisionReplayCase[] Cases)
    {
        internal static InvalidDataException Invalid() => new(OpenVisionLanguageService.T("VisionTool.Replay.InvalidSet"));

        internal static VisionReplaySet Create(VisionPipelineReplay plan, VisionReplayCase[] cases) =>
            new(cases.Any(c => c?.Extended == true) ? 2 : 1, plan.XmlHash, plan.Assets.ToArray(), cases);

        internal void Verify(VisionPipelineReplay plan, CancellationToken token)
        {
            if (Version is not (1 or 2) || Definition != plan.XmlHash || Assets == null || !Assets.SequenceEqual(plan.Assets)
                || Cases == null || Cases.Length == 0) { throw Invalid(); }
            using var recipe = plan.Verify();
            var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var item in Cases)
            {
                token.ThrowIfCancellationRequested();
                string path = item?.Image?.Path;
                if (string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path) || !paths.Add(Path.GetFullPath(path))
                    || item.Expected is not (null or "OK" or "NG") || (item.Value == null) != (item.Target == null))
                {
                    throw Invalid();
                }
                if (item.Extended && (Version == 1 || item.Target == null)) throw Invalid();
                var seen = new HashSet<VisionReplayTarget>();
                foreach (var expected in item.Expectations())
                {
                    if (expected?.Target is not { } target || !target.Known || !seen.Add(target)
                        || !double.IsFinite(expected.Value) || expected.Tolerance is double limit && (!double.IsFinite(limit) || limit < 0)
                        || plan.Pipeline.Steps.ElementAtOrDefault(target.Step)?.Name != target.Name || string.IsNullOrWhiteSpace(target.Name))
                        throw Invalid();
                }
                VisionPipelineReplay.RequireImage(path);
                using var file = item.Image.Open();
            }
        }

        internal static VisionReplaySet Open(string path, VisionPipelineReplay plan, CancellationToken token)
        {
            using var stream = File.OpenRead(path);
            if (stream.Length > 16 * 1024 * 1024) { throw Invalid(); }
            var set = JsonSerializer.Deserialize<VisionReplaySet>(stream) ?? throw Invalid();
            set.Verify(plan, token);
            return set;
        }

        internal void Save(string path, VisionPipelineReplay plan, CancellationToken token)
        {
            if (!Path.GetExtension(path).Equals(".ovset", StringComparison.OrdinalIgnoreCase)) { throw Invalid(); }
            Verify(plan, token);
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write))
                {
                    JsonSerializer.Serialize(stream, this);
                    if (stream.Length > 16 * 1024 * 1024) { throw Invalid(); }
                }
                token.ThrowIfCancellationRequested();
                File.Move(temp, path, true);
            }
            finally { if (File.Exists(temp)) { File.Delete(temp); } }
        }
    }
}
