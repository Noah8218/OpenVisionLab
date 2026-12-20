using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace OpenVisionLab
{
    internal sealed class VisionReplayScore
    {
        public int Ok { get; private set; }
        public int Ng { get; private set; }
        public int Errors { get; private set; }
        public int Unjudged { get; private set; }
        public int Compared { get; private set; }
        public int FalseRejects { get; private set; }
        public int FalseAccepts { get; private set; }
        public int Missing { get; private set; }
        public int? ComparedFalseRejects => Compared == 0 ? null : FalseRejects;
        public int? ComparedFalseAccepts => Compared == 0 ? null : FalseAccepts;
        internal Dictionary<VisionReplayTarget, (int Count, double MeanAbsolute)> ErrorsByTarget { get; } = new();

        internal Dictionary<VisionReplayTarget, (int Tested, int Outside)> Limits { get; } = new();

        internal static string Transition(string expected, string a, string b)
        {
            if (a is not ("OK" or "NG") || b is not ("OK" or "NG")) return "NotComparable";
            if (a == b) return "Unchanged";
            if (expected is not ("OK" or "NG")) return "UnlabeledChange";
            if (expected == b) return "Corrected";
            return b == "OK" ? "NewFalseAccept" : "NewFalseReject";
        }

        internal void Add(VisionReplayCase item, VisionReplayResult run)
        {
            switch (run.Status)
            {
                case "OK": Ok++; break;
                case "NG": Ng++; break;
                case "RUN OK": Unjudged++; break;
                default: Errors++; break;
            }
            if (item.Expected is "OK" or "NG" && run.Status is "OK" or "NG")
            {
                Compared++;
                if (item.Expected == "OK" && run.Status == "NG") { FalseRejects++; }
                if (item.Expected == "NG" && run.Status == "OK") { FalseAccepts++; }
            }
            foreach (var reference in item.Expectations()) AddMeasurement(reference, run);
        }

        internal static bool TryRead(VisionReplayExpectation reference, VisionReplayResult run, out double value)
        {
            value = default;
            var target = reference.Target;
            var step = target == null ? null : run.Steps.ElementAtOrDefault(target.Step);
            return run.Status is ("OK" or "NG" or "RUN OK") && step != null && step.Name == target.Name
                && step.State is ("OK" or "NG") && target.Known && step.Metrics.TryGetValue(target.Metric, out value)
                && double.IsFinite(value - reference.Value);
        }

        private void AddMeasurement(VisionReplayExpectation reference, VisionReplayResult run)
        {
            if (!TryRead(reference, run, out double value))
            {
                Missing++;
                return;
            }
            double expected = reference.Value;
            var target = reference.Target;
            if (reference.Tolerance is double limit)
            {
                var previous = Limits.GetValueOrDefault(target);
                Limits[target] = (previous.Tested + 1, previous.Outside + (Math.Abs(value - expected) > limit ? 1 : 0));
            }
            var (count, mean) = ErrorsByTarget.GetValueOrDefault(target);
            ErrorsByTarget[target] = (count + 1, mean + (Math.Abs(value - expected) - mean) / (count + 1));
        }
    }

    internal sealed record VisionReplaySetting(int Step, string Key, decimal Minimum, decimal Maximum, bool Integer)
    {
        // Only explicit numeric settings with known bounds. No routing, file, ROI or acceptance edits.
        internal static VisionReplaySetting[] Options(VisionPipelineReplay plan)
        {
            var result = new List<VisionReplaySetting>();
            for (int i = 0; i < plan.Pipeline.Steps.Count; i++)
            {
                var step = plan.Pipeline.Steps[i];
                if (!step.Enabled) { continue; }
                string tool = step.ToolType.ToLowerInvariant();
                void Offer(string key, decimal min, decimal max, bool integer = false)
                {
                    if (step.Parameters.ContainsKey(key)) { result.Add(new(i, key, min, max, integer)); }
                }
                if (tool is "matching" or "templatematching" or "edgebasedmatching" or "edgebasedtemplatematching" or "edgetemplatematching")
                {
                    Offer("NUM_MATCH", 1, 100, true);
                    Offer("SCORE_MIN", 0, 1);
                }
                if (tool is "threshold" or "blob" or "contour" && step.Parameters.TryGetValue("USE_THRESHOLD", out var enabled)
                    && bool.TryParse(enabled, out bool use) && use) { Offer("THRESHOLD", 0, 255); }
                if (tool == "threshold" && step.Parameters.TryGetValue("Mode", out var mode)
                    && mode.Equals("Threshold", StringComparison.OrdinalIgnoreCase) && !result.Any(s => s.Step == i && s.Key.Equals("Threshold", StringComparison.OrdinalIgnoreCase)))
                    Offer("Threshold", 0, 255);
                if (tool is "blob" or "contour" && step.Parameters.TryGetValue("MAX_AREA", out string maximum)
                    && decimal.TryParse(maximum, NumberStyles.Float, CultureInfo.InvariantCulture, out decimal bound) && bound > 0)
                    Offer("MIN_AREA", 0, bound, true);
                if (tool == "referencedifference") { Offer("DifferenceThreshold", 0, 255, true); }
            }
            return result.ToArray();
        }

        internal static InvalidDataException Invalid() => new(OpenVisionLanguageService.T("VisionTool.Replay.InvalidRange"));

        internal string[] Values(decimal start, decimal end, decimal increment)
        {
            if (start < Minimum || end > Maximum || start > end || increment <= 0
                || (Integer && (start % 1 != 0 || end % 1 != 0 || increment % 1 != 0))) { throw Invalid(); }
            var values = new List<string>();
            for (decimal value = start; value <= end;)
            {
                if (values.Count == 50) { throw Invalid(); }
                string text = value.ToString("G29", CultureInfo.InvariantCulture);
                if (!VisionPipelineStepParameterSchema.TryValidateValue(Key, text, out _)) { throw Invalid(); }
                values.Add(text);
                if (end - value < increment) { break; }
                value += increment;
            }
            return values.ToArray();
        }
    }

    internal sealed record VisionReplayAxis(VisionReplaySetting Setting, decimal Start, decimal End, decimal Increment)
    {
        internal string[] Values() => Setting.Values(Start, End, Increment);
    }

    internal sealed record VisionReplayBenchmark(string Value, VisionReplayScore Score, double FirstMean, double LastMean,
        double Mean, double P95, double Maximum, long StartBytes, long EndBytes, long SampledMaxBytes)
    {
        internal static async Task<VisionReplayBenchmark[]> RunAsync(VisionPipelineReplay plan, VisionReplaySet set,
            VisionReplaySetting setting, decimal start, decimal end, decimal increment, int repeats, CancellationToken token,
            IProgress<(int Done, int Total)> progress = null, VisionReplayAxis second = null)
        {
            if (repeats is < 1 or > 100 || setting != null && !VisionReplaySetting.Options(plan).Contains(setting))
            {
                throw VisionReplaySetting.Invalid();
            }
            string[] values = setting?.Values(start, end, increment) ?? new[] { "" };
            if (second != null && (setting == null || second.Setting == setting || !VisionReplaySetting.Options(plan).Contains(second.Setting)))
                throw VisionReplaySetting.Invalid();
            string[] columns = second?.Values() ?? new[] { "" };
            if (values.Length * columns.Length > 50) throw VisionReplaySetting.Invalid();
            set.Verify(plan, token);
            using var recipe = plan.Verify();
            using var process = Process.GetCurrentProcess();
            long Bytes() { process.Refresh(); return process.PrivateMemorySize64; }
            int done = 0;
            int total = checked(values.Length * columns.Length * repeats * set.Cases.Length);
            var results = new List<VisionReplayBenchmark>();
            foreach (string value in values)
            foreach (string column in columns)
            {
                token.ThrowIfCancellationRequested();
                var variant = plan;
                if (setting != null)
                {
                    var copy = VisionPipelineStepEditService.Copy(plan.Pipeline);
                    copy.Steps[setting.Step].Parameters[setting.Key] = value;
                    if (second != null) copy.Steps[second.Setting.Step].Parameters[second.Setting.Key] = column;
                    variant = new VisionPipelineReplay(copy, plan.Gray, plan.Normalized, plan.Inputs);
                }
                var score = new VisionReplayScore();
                var elapsed = new List<double>();
                long initial = Bytes(), last = initial, peak = initial;
                for (int round = 0; round < repeats; round++)
                {
                    foreach (var item in set.Cases)
                    {
                        token.ThrowIfCancellationRequested();
                        var timer = Stopwatch.StartNew();
                        var run = await variant.RunAsync(item.Image, variant.Pipeline.Steps.Count, token).ConfigureAwait(false);
                        elapsed.Add(timer.Elapsed.TotalMilliseconds);
                        score.Add(item, run);
                        last = Bytes();
                        peak = Math.Max(peak, last);
                        done++;
                        if (done % Math.Max(1, total / 100) == 0 || done == total) { progress?.Report((done, total)); }
                    }
                }
                double first = elapsed.Take(set.Cases.Length).Average(), final = elapsed.TakeLast(set.Cases.Length).Average();
                elapsed.Sort();
                string label = second == null ? value : $"{value}   /   {second.Setting.Key} = {column}";
                results.Add(new(label, score, first, final, elapsed.Average(), elapsed[(int)Math.Ceiling(elapsed.Count * 0.95) - 1],
                    elapsed[^1], initial, last, peak));
            }
            token.ThrowIfCancellationRequested();
            return results.ToArray();
        }
    }
}
