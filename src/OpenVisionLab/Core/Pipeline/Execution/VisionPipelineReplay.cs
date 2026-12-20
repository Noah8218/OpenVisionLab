using OpenCvSharp;
using OpenVisionLab.Common;
using OpenVisionLab.Core;
using OpenVisionLab.Vision2D;
using OpenVisionLab.Vision2D.Pipeline;
using OpenVisionLab.Vision._1._Tools.OpenCV;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

namespace OpenVisionLab
{
    internal sealed record VisionReplayFile(string Path, string Sha256)
    {
        internal static VisionReplayFile Capture(string path)
        {
            using FileStream stream = File.OpenRead(path);
            return new VisionReplayFile(stream.Name, Convert.ToHexString(SHA256.HashData(stream)));
        }

        internal FileStream Open()
        {
            if (string.IsNullOrEmpty(Path) || !File.Exists(Path)) { throw Changed(Path); }
            FileStream file = File.OpenRead(Path);
            try
            {
                if (Convert.ToHexString(SHA256.HashData(file)) != Sha256) { throw Changed(Path); }
                file.Position = 0;
                return file;
            }
            catch { file.Dispose(); throw; }
        }

        internal static InvalidDataException Changed(string path) =>
            new InvalidDataException(OpenVisionLanguageService.T("VisionTool.Replay.Changed") + " " + path);
    }

    internal sealed record VisionReplayStep(string Name, string State, Dictionary<string, double> Metrics, double? Milliseconds = null)
    {
        public string Reason { get; init; }
    }

    internal sealed record VisionReplayResult(string Status, double Milliseconds, string App, string Sdk, VisionReplayStep[] Steps)
    {
        internal static VisionReplayResult FromReport(string status, VisionPipelineRunReport report) =>
            report == null ? null : new VisionReplayResult(status, report.TotalMilliseconds,
                report.ExecutionProvenance?.ApplicationIdentity, report.ExecutionProvenance?.VisionSdkIdentity,
                report.Steps.Select(step => new VisionReplayStep(step.Name, step.Status,
                    step.Metrics.Where(m => double.IsFinite(m.Value)).ToDictionary(m => m.Name, m => m.Value),
                    step.Executed && double.IsFinite(step.ElapsedMilliseconds) && step.ElapsedMilliseconds > 0 ? step.ElapsedMilliseconds : null)
                    { Reason = string.IsNullOrWhiteSpace(step.AcceptanceMessage) ? step.Message : step.AcceptanceMessage }).ToArray());

        internal static VisionReplayResult FromRun(VisionRecipeRunResult run)
        {
            string status = run.HasToolError ? "ERROR" : !run.Success ? "NG"
                : run.Steps.Any(step => step.Executed && step.AcceptanceEvaluated) ? "OK" : "RUN OK";
            return new VisionReplayResult(status, run.TotalMilliseconds,
                run.ExecutionProvenance.ApplicationIdentity, run.ExecutionProvenance.VisionSdkIdentity,
                run.Steps.Select(step => new VisionReplayStep(step.Name, step.Status,
                    step.Metrics.Where(m => double.IsFinite(m.Value)).ToDictionary(m => m.Key, m => m.Value),
                    step.Executed && double.IsFinite(step.ElapsedMilliseconds) && step.ElapsedMilliseconds > 0 ? step.ElapsedMilliseconds : null)
                    { Reason = string.IsNullOrWhiteSpace(step.AcceptanceMessage) ? step.Message : step.AcceptanceMessage }).ToArray());
        }
    }

    // Keep only a frozen definition and file identities. Neither browsing nor replay can mutate the live pipeline.
    internal sealed class VisionPipelineReplay
    {
        private readonly VisionReplayFile originalXml;
        private readonly VisionReplayFile[] assets;

        internal VisionPipeline Pipeline { get; }
        internal string XmlHash { get; }
        internal bool Gray { get; }
        internal bool Normalized { get; }
        internal IReadOnlyDictionary<string, VisionReplayFile> Inputs { get; }
        internal IEnumerable<VisionReplayFile> Assets => assets;

        internal VisionPipelineReplay(VisionPipeline pipeline, bool gray, bool normalized,
            IReadOnlyDictionary<string, VisionReplayFile> inputs = null, VisionReplayFile xml = null)
        {
            Pipeline = VisionPipelineStepEditService.Copy(pipeline);
            if (Pipeline.Steps.Count == 0) { throw new InvalidDataException(OpenVisionLanguageService.T("VisionTool.Replay.NoSteps")); }
            Gray = gray;
            Normalized = normalized;
            originalXml = xml;
            Inputs = inputs ?? new Dictionary<string, VisionReplayFile>();
            var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            MapImages(Pipeline, (key, path) =>
            {
                RequireImage(path);
                string resolved = VisionPipelineAppToolFactory.ResolveTemplatePath(path);
                RequireImage(resolved);
                paths.Add(resolved);
                return resolved;
            });
            assets = paths.Select(VisionReplayFile.Capture).ToArray();
            XmlHash = DefinitionHash();
        }

        internal static VisionPipelineReplay Load(string path)
        {
            VisionReplayFile xml = VisionReplayFile.Capture(path);
            using var read = xml.Open();
            if (!VisionPipelineStorage.TryLoadFromFile(xml.Path, out VisionPipeline pipeline, out string error))
            {
                throw new InvalidDataException(error);
            }
            return new VisionPipelineReplay(pipeline, false, false, xml: xml);
        }

        internal static void RequireImage(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || path.Replace('/', '\\').StartsWith(@"\\", StringComparison.Ordinal)
                || path.Contains(':') && (!Path.IsPathFullyQualified(path) || path.LastIndexOf(':') != 1)
                || Path.GetExtension(path).ToLowerInvariant() is not (".png" or ".bmp" or ".jpg" or ".jpeg" or ".tif" or ".tiff"))
            {
                throw VisionReplayFile.Changed(path);
            }
        }

        internal static void MapImages(VisionPipeline pipeline, Func<string, string, string> map)
        {
            foreach (var step in pipeline.Steps)
            {
                foreach (string key in step.Parameters.Keys.ToArray())
                {
                    string value = step.Parameters[key]?.Trim();
                    if (string.IsNullOrEmpty(value)) { continue; }
                    if (VisionPipelineStorage.IsTemplatePath(key) || VisionPipelineStorage.IsReferencePath(key))
                    {
                        step.Parameters[key] = map(key, value.Trim('"'));
                    }
                    else if (key.Equals("ReferencePaths", StringComparison.OrdinalIgnoreCase))
                    {
                        step.Parameters[key] = string.Join(";", value.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                            .Select(path => map(key, path)));
                    }
                }
            }
        }

        private string DefinitionHash() => Convert.ToHexString(SHA256.HashData(VisionPipelineExecutionPlan.SerializePipeline(Pipeline)));

        internal IDisposable Verify()
        {
            if (XmlHash != DefinitionHash()) { throw VisionReplayFile.Changed("XML"); }
            var locks = new FileLocks();
            try
            {
                if (originalXml != null) { locks.Add(originalXml.Open()); }
                foreach (var file in assets.Concat(Inputs.Values)) { locks.Add(file.Open()); }
                return locks;
            }
            catch { locks.Dispose(); throw; }
        }

        internal async Task<VisionReplayResult> RunAsync(VisionReplayFile source, int through, CancellationToken token,
            Action<VisionRecipeRunResult> captureOutput = null, Action<VisionRecipeRunResult> onFailure = null)
        {
            if (through < 1 || through > Pipeline.Steps.Count) { throw new ArgumentOutOfRangeException(nameof(through)); }
            token.ThrowIfCancellationRequested();
            using var verification = Verify();
            using var file = source.Open();
            VisionPipeline copy = VisionPipelineStepEditService.Copy(Pipeline);
            copy.Steps.RemoveRange(through, copy.Steps.Count - through);
            VisionPipelineSampleCheckService.ValidateInspectionImageFormat(source.Path);
            using var bitmap = new Bitmap(file);
            using var image = BitmapImageConverter.ToMat(bitmap);
            if (Gray) { OpenCvHelper.SetImageChannel1(image); }
            var layers = new Dictionary<string, Mat>(StringComparer.OrdinalIgnoreCase);
            try
            {
                foreach (var input in Inputs)
                {
                    OpenVisionWorkspaceImageAdmission.EnsureWithinPixelLimit(input.Value.Path);
                    using var other = new Bitmap(input.Value.Path);
                    layers.Add(input.Key, BitmapImageConverter.ToMat(other));
                }
                using var result = await new VisionRecipeRunner().RunAsync(copy, image, VisionRecipeRunner.DefaultInputLayer,
                    VisionRecipeRunner.DefaultStepTimeoutMilliseconds, token, layers, Normalized, onFailure).ConfigureAwait(false);
                token.ThrowIfCancellationRequested();
                captureOutput?.Invoke(result);
                return VisionReplayResult.FromRun(result);
            }
            finally { foreach (Mat layer in layers.Values) { layer.Dispose(); } }
        }

        private sealed class FileLocks : List<FileStream>, IDisposable
        {
            public void Dispose() { foreach (FileStream file in this) { file.Dispose(); } }
        }
    }
}
