using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;

namespace OpenVisionLab
{
    // F6 keeps its execution and history owners. Capture file identities while each input is read.
    internal sealed class VisionToolNImageBatchCapture : IDisposable
    {
        private readonly List<VisionToolNImageVerificationRow> rows = new();
        private readonly IDisposable lockedAssets;
        private readonly VisionPipelineExecutionProvenance provenance;

        private VisionToolNImageBatchCapture(VisionPipelineReplay plan)
        {
            provenance = VisionPipelineExecutionPlan.CreateIdentityOnly(plan.Pipeline);
            lockedAssets = plan.Verify();
            Session = new VisionToolNImageVerificationSession { Replay = plan, Rows = rows, PipelineName = plan.Pipeline.Name };
        }

        internal VisionToolNImageVerificationSession Session { get; }

        internal static VisionToolNImageBatchCapture Start(OpenVisionWorkbenchPipelineViewModel pipeline)
        {
            var definition = pipeline.CopyWorkingPipeline();
            if (pipeline.NImageExternalInputLayers(definition).Count != 0) { return null; }
            foreach (var step in definition.Steps) { VisionPipelineJudgment.ApplyIntrinsicMeanAcceptance(step); }
            // F6 executes VisionPipelineExecutionPlan.Create on the copy with intrinsic acceptance applied.
            VisionPipelineNormalizer.NormalizeForRun(definition);
            try { return new VisionToolNImageBatchCapture(new VisionPipelineReplay(definition, false, true)); }
            catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
            {
                // F6 must report its own asset errors. Never publish an unverified replay in this case.
                return null;
            }
        }

        internal FileStream Open(string path) => VisionToolNImageVerificationService.OpenInputForReplay(path);

        internal void Record(OpenVisionWorkbenchImageItem image, FileStream file)
        {
            var result = image.Result;
            if (result?.Source != "batch" || result.IsStale || result.Summaries.Count == 0) { return; }
            var steps = result.Definition.Steps.Select((step, index) =>
                result.Summaries.TryGetValue(index, out var summary)
                    ? new VisionReplayStep(step.Name, summary.Status,
                        summary.Metrics.Where(m => double.IsFinite(m.Value)).ToDictionary(m => m.Key, m => m.Value),
                        summary.Executed && double.IsFinite(summary.ElapsedMilliseconds) && summary.ElapsedMilliseconds > 0 ? summary.ElapsedMilliseconds : null)
                    : new VisionReplayStep(step.Name, "NOT RUN", new())).ToArray();
            string status = result.Verdict switch { "Ok" => "OK", "Ng" => "NG", "Error" => "ERROR", _ => "RUN OK" };
            rows.Add(new VisionToolNImageVerificationRow
            {
                ImagePath = image.Path,
                Original = new VisionReplayFile(file.Name, Convert.ToHexString(SHA256.HashData(file))),
                Recorded = new VisionReplayResult(status, result.ElapsedMilliseconds, provenance.ApplicationIdentity, provenance.VisionSdkIdentity, steps),
                Status = status, IsCompleted = true, Index = rows.Count + 1
            });
        }

        public void Dispose() => lockedAssets.Dispose();
    }
}
