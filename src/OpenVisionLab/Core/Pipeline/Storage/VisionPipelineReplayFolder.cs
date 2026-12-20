using OpenVisionLab.Vision2D.Pipeline;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;

namespace OpenVisionLab
{
    // Local reproducer only. Neither the two-file review ZIP nor a qualified recipe snapshot.
    internal static class VisionPipelineReplayFolder
    {
        private const string Recipe = "pipeline.xml";
        private const string Result = "result.json";
        private const string Receipt = "result.sha256";

        private sealed record Manifest(int Schema, string Source, string OriginalDefinition, bool Gray, bool Normalized,
            Dictionary<string, string> Layers, Dictionary<string, string> Files, VisionReplayResult Result,
            VisionReplayCase[] Cases = null)
        {
            [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
            public int? IntermediateStep { get; init; }
        }

        internal sealed record Intermediate(int Index, byte[] Png)
        {
            internal static string FileName(int index) => $"image-step-{index + 1:D3}.png";
        }

        internal static string Save(string parent, VisionPipelineReplay plan, VisionReplayFile source, VisionReplayResult result, Intermediate capture = null) =>
            Write(parent, plan, source, result, null, CancellationToken.None, capture);

        internal static string Export(string parent, VisionPipelineReplay plan, VisionReplaySet set, CancellationToken token)
        {
            set?.Verify(plan, token);
            return Write(parent, plan, null, null, set?.Cases ?? Array.Empty<VisionReplayCase>(), token);
        }

        private static string Write(string parent, VisionPipelineReplay plan, VisionReplayFile source, VisionReplayResult result,
            VisionReplayCase[] cases, CancellationToken token, Intermediate capture = null)
        {
            token.ThrowIfCancellationRequested();
            using var verified = plan.Verify();
            VisionPipeline pipeline = VisionPipelineStepEditService.Copy(plan.Pipeline);
            RequirePortableSettings(pipeline);
            CheckLocal(Path.GetFullPath(parent));
            string root = Path.Combine(Path.GetFullPath(parent), (cases == null ? "Replay-" : "Recipe-") + Guid.NewGuid().ToString("N"));
            if (Directory.Exists(root)) { throw VisionReplayFile.Changed(root); }
            string destination = root;
            if (cases != null || capture != null) { root += ".partial"; }
            if (Directory.Exists(root)) { throw VisionReplayFile.Changed(root); }
            Directory.CreateDirectory(root);
            CheckLocal(root);
            var files = new Dictionary<string, string>();
            var names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            string Copy(VisionReplayFile file)
            {
                token.ThrowIfCancellationRequested();
                if (names.TryGetValue(file.Path, out string name))
                {
                    if (files[name] != file.Sha256) { throw VisionReplayFile.Changed(file.Path); }
                    return name;
                }
                using var inputFile = file.Open();
                VisionPipelineReplay.RequireImage(file.Path);
                VisionPipelineSampleCheckService.ValidateInspectionImageFormat(file.Path);
                name = (names.Count == 0 ? "source" : "image-" + names.Count) + Path.GetExtension(file.Path).ToLowerInvariant();
                string path = Path.Combine(root, name);
                using (var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write)) { inputFile.CopyTo(output); }
                if (VisionReplayFile.Capture(path).Sha256 != file.Sha256) { throw VisionReplayFile.Changed(name); }
                names.Add(file.Path, name);
                files.Add(name, file.Sha256);
                return name;
            }

            string input = source == null ? null : Copy(source);
            foreach (var asset in plan.Assets) { Copy(asset); }
            var layers = plan.Inputs.ToDictionary(pair => pair.Key, pair => Copy(pair.Value));
            VisionPipelineReplay.MapImages(pipeline, (_, path) => "./" + names[path]);
            string recipePath = Path.Combine(root, Recipe);
            if (!VisionPipelineStorage.TrySaveToFile(recipePath, pipeline, out string message))
            {
                throw new IOException(message);
            }
            files.Add(Recipe, VisionReplayFile.Capture(recipePath).Sha256);
            var relativeCases = cases?.Select(item => item with { Image = item.Image with { Path = Copy(item.Image) } }).ToArray();
            if (capture != null)
            {
                if (capture.Index < 0 || capture.Index >= result.Steps.Length || capture.Png.Length == 0)
                    throw VisionReplaySet.Invalid();
                string name = Intermediate.FileName(capture.Index);
                string path = Path.Combine(root, name);
                File.WriteAllBytes(path, capture.Png);
                files.Add(name, VisionReplayFile.Capture(path).Sha256);
            }
            var receipt = new Manifest(cases == null ? (capture == null ? 1 : 4) : cases.Any(c => c.Extended) ? 3 : 2, input, plan.XmlHash, plan.Gray, plan.Normalized, layers, files, result, relativeCases) { IntermediateStep = capture?.Index };
            string resultPath = Path.Combine(root, Result);
            File.WriteAllBytes(resultPath, JsonSerializer.SerializeToUtf8Bytes(receipt, new JsonSerializerOptions { WriteIndented = true }));
            File.WriteAllText(Path.Combine(root, Receipt), VisionReplayFile.Capture(resultPath).Sha256);
            if (cases != null)
            {
                token.ThrowIfCancellationRequested();
                OpenPackage(root, token);
                Directory.Move(root, destination);
            }
            else if (capture != null)
            {
                Open(root);
                Directory.Move(root, destination);
            }
            return destination;
        }

        internal static (VisionPipelineReplay Plan, VisionReplayFile Source, VisionReplayResult Result) Open(string folder)
        {
            var item = Read(folder, false, CancellationToken.None);
            return (item.Plan, item.Source, item.Result);
        }

        internal static (VisionPipelineReplay Plan, VisionReplayCase[] Cases) OpenPackage(string folder, CancellationToken token)
        {
            var item = Read(folder, true, token);
            return (item.Plan, item.Cases);
        }

        private static (VisionPipelineReplay Plan, VisionReplayFile Source, VisionReplayResult Result, VisionReplayCase[] Cases)
            Read(string folder, bool package, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            string root = Path.GetFullPath(folder);
            CheckLocal(root);
            string Local(string name)
            {
                if (string.IsNullOrWhiteSpace(name) || name != Path.GetFileName(name) || name.Contains(':')
                    || name.Any(char.IsControl) || name.TrimEnd('.', ' ') != name)
                {
                    throw VisionReplayFile.Changed(name);
                }
                string path = Path.Combine(root, name);
                if (!File.Exists(path) || File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint))
                {
                    throw VisionReplayFile.Changed(name);
                }
                return path;
            }
            if (new FileInfo(Local(Receipt)).Length > 128 || new FileInfo(Local(Result)).Length > 16 * 1024 * 1024)
                throw VisionReplayFile.Changed(Result);
            var receipt = new VisionReplayFile(Local(Result), File.ReadAllText(Local(Receipt)).Trim());
            using var file = receipt.Open();
            var manifest = JsonSerializer.Deserialize<Manifest>(file);
            if (manifest == null || (package ? manifest.Schema is not (2 or 3) : manifest.Schema is not (1 or 4)) || (manifest.Schema == 4) != manifest.IntermediateStep.HasValue || manifest.Layers == null || manifest.Files == null
                || (package ? manifest.Cases == null || manifest.Source != null || manifest.Result != null
                    : manifest.Result?.Steps == null || manifest.Result.Steps.Any(s => s?.Metrics == null)))
            {
                throw VisionReplayFile.Changed(Result);
            }

            var used = new HashSet<string>();
            VisionReplayFile Resolve(string name)
            {
                if (name != Recipe)
                {
                    VisionPipelineReplay.RequireImage(name);
                    if (!(name.StartsWith("source.", StringComparison.Ordinal) || name.StartsWith("image-", StringComparison.Ordinal)))
                    {
                        throw VisionReplayFile.Changed(name);
                    }
                }
                if (!manifest.Files.TryGetValue(name, out string hash)) { throw VisionReplayFile.Changed(name); }
                used.Add(name);
                return new VisionReplayFile(Local(name), hash);
            }

            var xml = Resolve(Recipe);
            using var xmlStream = xml.Open();
            if (!SerializeHelper.TryLoadFromXmlFile(xml.Path, out VisionPipeline pipeline) || pipeline == null)
            {
                throw VisionReplayFile.Changed(Recipe);
            }
            RequirePortableSettings(pipeline);
            // Only validated sibling image names can become runtime paths, even if the manifest was rewritten.
            VisionReplayFile Image(string name)
            {
                token.ThrowIfCancellationRequested();
                if (name == Recipe) { throw VisionReplayFile.Changed(name); }
                var image = Resolve(name);
                using var read = image.Open();
                return image;
            }
            VisionPipelineReplay.MapImages(pipeline, (_, path) =>
            {
                if (!path.StartsWith("./", StringComparison.Ordinal)) { throw VisionReplayFile.Changed(path); }
                return Image(path.Substring(2)).Path;
            });
            VisionReplayFile source = package ? null : Image(manifest.Source);
            var loaded = package ? manifest.Cases.Select(item =>
            {
                if (item?.Image == null) { throw VisionReplaySet.Invalid(); }
                var image = Image(item.Image.Path);
                if (image.Sha256 != item.Image.Sha256) { throw VisionReplayFile.Changed(item.Image.Path); }
                return item with { Image = image };
            }).ToArray() : null;
            var inputs = manifest.Layers.ToDictionary(pair => pair.Key, pair => Image(pair.Value), StringComparer.OrdinalIgnoreCase);
            if (manifest.IntermediateStep is int index)
            {
                if (index < 0 || index >= manifest.Result.Steps.Length) throw VisionReplaySet.Invalid();
                var retained = Image(Intermediate.FileName(index));
                using var verifiedImage = retained.Open();
            }
            if (used.Count != manifest.Files.Count || !package && pipeline.Steps.Count != manifest.Result.Steps.Length)
            {
                throw VisionReplayFile.Changed(Result);
            }
            var plan = new VisionPipelineReplay(pipeline, manifest.Gray, manifest.Normalized, inputs, xml);
            foreach (var image in plan.Assets)
            {
                if (manifest.Files[Path.GetFileName(image.Path)] != image.Sha256) { throw VisionReplayFile.Changed(image.Path); }
            }
            if (manifest.Schema == 2 && loaded.Any(item => item.Extended)) throw VisionReplaySet.Invalid();
            if (loaded?.Length > 0) { VisionReplaySet.Create(plan, loaded).Verify(plan, token); }
            return (plan, source, manifest.Result, loaded);
        }

        private static void RequirePortableSettings(VisionPipeline pipeline)
        {
            // Extension parameters are opaque. Refuse credentials and untracked file references rather than exporting them.
            foreach (var item in pipeline.Steps.SelectMany(step => step.Parameters))
            {
                if (string.IsNullOrWhiteSpace(item.Value)) { continue; }
                string key = new string(item.Key.Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant();
                if (key.Contains("password") || key.Contains("apikey") || key.Contains("token") || key.Contains("secret")
                    || key.Contains("credential") || key.Contains("privatekey")
                    || key.EndsWith("path", StringComparison.Ordinal) && !VisionPipelineStorage.IsTemplatePath(item.Key))
                {
                    throw VisionReplayFile.Changed(item.Key);
                }
            }
        }

        internal static void CheckLocal(string root)
        {
            if (root.StartsWith(@"\\", StringComparison.Ordinal)) { throw VisionReplayFile.Changed(root); }
            for (var current = new DirectoryInfo(root); current != null; current = current.Parent)
            {
                if (current.Attributes.HasFlag(FileAttributes.ReparsePoint)) { throw VisionReplayFile.Changed(root); }
            }
        }
    }
}
