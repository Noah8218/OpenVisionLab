using OpenVisionLab.Vision2D.Pipeline;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace OpenVisionLab
{
    internal enum OpenVisionRecipeReviewBundlePathState
    {
        Found,
        RelocationCandidate,
        Missing,
        ContentMismatch
    }

    internal sealed class OpenVisionRecipeReviewBundlePathReview
    {
        internal OpenVisionRecipeReviewBundlePathReview(
            bool isDependency,
            string name,
            string stepName,
            string parameterName,
            string sourcePath,
            string reviewedPath,
            OpenVisionRecipeReviewBundlePathState state,
            string detail)
        {
            IsDependency = isDependency;
            Name = name ?? string.Empty;
            StepName = stepName ?? string.Empty;
            ParameterName = parameterName ?? string.Empty;
            SourcePath = sourcePath ?? string.Empty;
            ReviewedPath = reviewedPath ?? string.Empty;
            State = state;
            Detail = detail ?? string.Empty;
        }

        internal bool IsDependency { get; }

        internal string Name { get; }

        internal string StepName { get; }

        internal string ParameterName { get; }

        internal string SourcePath { get; }

        internal string ReviewedPath { get; }

        internal OpenVisionRecipeReviewBundlePathState State { get; }

        internal string Detail { get; }

        internal bool IsContentMismatch => State == OpenVisionRecipeReviewBundlePathState.ContentMismatch;
    }

    internal sealed class OpenVisionRecipeReviewBundleInspection
    {
        internal OpenVisionRecipeReviewBundleInspection(
            string packagePath,
            string pipelineXml,
            string integrityReport,
            string pathReport,
            IReadOnlyList<OpenVisionRecipeReviewBundlePathReview> pathReviews)
        {
            PackagePath = packagePath ?? string.Empty;
            PipelineXml = pipelineXml ?? string.Empty;
            IntegrityReport = integrityReport ?? string.Empty;
            PathReport = pathReport ?? string.Empty;
            PathReviews = pathReviews ?? Array.Empty<OpenVisionRecipeReviewBundlePathReview>();
        }

        internal string PackagePath { get; }

        internal string PipelineXml { get; }

        internal string IntegrityReport { get; }

        internal string PathReport { get; }

        internal IReadOnlyList<OpenVisionRecipeReviewBundlePathReview> PathReviews { get; }

        internal OpenVisionRecipeReviewBundlePathReview FindDependency(string stepName, string parameterName, string sourcePath)
        {
            return PathReviews.FirstOrDefault(item =>
                item.IsDependency
                && string.Equals(item.StepName, stepName ?? string.Empty, StringComparison.OrdinalIgnoreCase)
                && string.Equals(item.ParameterName, parameterName ?? string.Empty, StringComparison.OrdinalIgnoreCase)
                && string.Equals(NormalizePath(item.SourcePath), NormalizePath(sourcePath), StringComparison.OrdinalIgnoreCase));
        }

        private static string NormalizePath(string value)
        {
            return (value ?? string.Empty).Trim().Trim('"');
        }
    }

    internal static class OpenVisionRecipeReviewBundleInspector
    {
        internal const string FormatName = "OpenVisionLab.RecipeReviewBundle";
        internal const int SupportedSchemaVersion = 1;

        private const long MaxPipelineEntryBytes = 5L * 1024L * 1024L;
        private const long MaxManifestEntryBytes = 2L * 1024L * 1024L;

        private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        };

        internal static bool TryInspect(string packagePath, out OpenVisionRecipeReviewBundleInspection inspection)
        {
            inspection = new OpenVisionRecipeReviewBundleInspection(
                packagePath,
                string.Empty,
                OpenVisionLanguageService.T("Recipe.ReviewBundleInspector.TryInspect.ReviewBundleDryRunNG"),
                OpenVisionLanguageService.T("Recipe.ReviewBundleInspector.TryInspect.PathReviewWasNotExecuted"),
                Array.Empty<OpenVisionRecipeReviewBundlePathReview>());

            if (string.IsNullOrWhiteSpace(packagePath) || !File.Exists(packagePath))
            {
                inspection = Failure(packagePath, OpenVisionLanguageService.T("Recipe.ReviewBundleInspector.TryInspect.ReviewBundleFileWasNot"));
                return false;
            }

            try
            {
                string fullPath = Path.GetFullPath(packagePath);
                using FileStream stream = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read);
                using ZipArchive archive = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: false);
                if (archive.Entries.Count != 2
                    || archive.Entries.GroupBy(entry => entry.FullName, StringComparer.OrdinalIgnoreCase).Any(group => group.Count() != 1))
                {
                    inspection = Failure(fullPath, OpenVisionLanguageService.T("Recipe.ReviewBundleInspector.TryInspect.ASchemaV1BundleMust"));
                    return false;
                }

                ZipArchiveEntry pipelineEntry = archive.Entries.SingleOrDefault(entry =>
                    string.Equals(entry.FullName, OpenVisionRecipeReviewBundleExporter.PipelineEntryName, StringComparison.Ordinal));
                ZipArchiveEntry manifestEntry = archive.Entries.SingleOrDefault(entry =>
                    string.Equals(entry.FullName, OpenVisionRecipeReviewBundleExporter.ManifestEntryName, StringComparison.Ordinal));
                if (pipelineEntry == null || manifestEntry == null)
                {
                    inspection = Failure(fullPath, OpenVisionLanguageService.T("Recipe.ReviewBundleInspector.TryInspect.RequiredBundleEntriesAreMissing"));
                    return false;
                }

                byte[] pipelineBytes = ReadEntryBytes(pipelineEntry, MaxPipelineEntryBytes);
                byte[] manifestBytes = ReadEntryBytes(manifestEntry, MaxManifestEntryBytes);
                ReviewManifest manifest = JsonSerializer.Deserialize<ReviewManifest>(manifestBytes, JsonOptions);
                if (!TryValidateManifest(manifest, pipelineBytes, out string manifestError))
                {
                    inspection = Failure(fullPath, manifestError);
                    return false;
                }

                string pipelineXml = new UTF8Encoding(false, true).GetString(pipelineBytes);
                if (!SerializeHelper.TryLoadFromXmlText(pipelineXml, out VisionPipeline pipeline, out string loadError) || pipeline == null)
                {
                    inspection = Failure(fullPath, (OpenVisionLanguageService.T("Recipe.ReviewBundleInspector.TryInspect.PipelineXmlCouldNotBe") + " ") + loadError);
                    return false;
                }

                if (!DependencyManifestMatchesPipeline(manifest.Dependencies, pipeline))
                {
                    inspection = Failure(fullPath, OpenVisionLanguageService.T("Recipe.ReviewBundleInspector.TryInspect.ManifestDependenciesDoNotMatch"));
                    return false;
                }

                int stepCount = pipeline.Steps?.Count(step => step != null) ?? 0;
                if (manifest.Summary == null
                    || manifest.Summary.StepCount != stepCount
                    || manifest.Summary.DependencyCount != (manifest.Dependencies?.Count ?? 0))
                {
                    inspection = Failure(fullPath, OpenVisionLanguageService.T("Recipe.ReviewBundleInspector.TryInspect.ManifestSummaryCountsDoNot"));
                    return false;
                }

                string packageDirectory = Path.GetDirectoryName(fullPath) ?? string.Empty;
                List<OpenVisionRecipeReviewBundlePathReview> reviews = new List<OpenVisionRecipeReviewBundlePathReview>();
                reviews.AddRange((manifest.Dependencies ?? new List<ReviewFileRecord>())
                    .Select(item => BuildPathReview(item, packageDirectory, isDependency: true)));
                reviews.AddRange((manifest.References ?? new List<ReviewFileRecord>())
                    .Select(item => BuildPathReview(item, packageDirectory, isDependency: false)));

                string integrityReport = string.Join(Environment.NewLine, new[]
                {
                    OpenVisionLanguageService.T("Recipe.ReviewBundleInspector.TryInspect.ReviewBundleDryRunOK"),
                    (OpenVisionLanguageService.T("Recipe.ReviewBundleInspector.TryInspect.File") + " ") + fullPath,
                    string.Format(
                        CultureInfo.CurrentCulture,
                        OpenVisionLanguageService.T("Recipe.ReviewBundleInspector.TryInspect.FormatSchemaV"),
                        manifest.Format,
                        manifest.SchemaVersion),
                    string.Format(
                        CultureInfo.CurrentCulture,
                        OpenVisionLanguageService.T("Recipe.ReviewBundleInspector.TryInspect.EntriesIntegrityPipelineXmlN0"),
                        pipelineBytes.LongLength),
                    (OpenVisionLanguageService.T("Recipe.ReviewBundleInspector.TryInspect.ExportingAppVersion") + " ") + FormatValue(manifest.ApplicationVersion),
                    (OpenVisionLanguageService.T("Recipe.ReviewBundleInspector.TryInspect.XMLValidationAtExport") + " ") + FormatValue(manifest.Validation?.Status),
                    OpenVisionLanguageService.T("Recipe.ReviewBundleInspector.TryInspect.PolicyReferencesNotEmbeddedImport")
                });

                inspection = new OpenVisionRecipeReviewBundleInspection(
                    fullPath,
                    pipelineXml,
                    integrityReport,
                    BuildPathReport(reviews),
                    reviews);
                return true;
            }
            catch (Exception ex)
            {
                inspection = Failure(packagePath, ex.GetBaseException().Message);
                return false;
            }
        }

        private static bool TryValidateManifest(ReviewManifest manifest, byte[] pipelineBytes, out string error)
        {
            if (manifest == null)
            {
                error = OpenVisionLanguageService.T("Recipe.ReviewBundleInspector.TryValidateManifest.ReviewManifestJsonCouldNot");
                return false;
            }

            if (!string.Equals(manifest.Format, FormatName, StringComparison.Ordinal)
                || manifest.SchemaVersion != SupportedSchemaVersion
                || !string.Equals(manifest.PipelineXmlSchema, "VisionPipeline", StringComparison.Ordinal)
                || manifest.PipelineXml == null
                || !string.Equals(manifest.PipelineXml.Entry, OpenVisionRecipeReviewBundleExporter.PipelineEntryName, StringComparison.Ordinal))
            {
                error = OpenVisionLanguageService.T("Recipe.ReviewBundleInspector.TryValidateManifest.TheReviewBundleFormatOr");
                return false;
            }

            if (manifest.PackagePolicy == null
                || manifest.PackagePolicy.ReferencedFilesCopied
                || manifest.PackagePolicy.PrivateLocalAssetsCopied
                || manifest.PackagePolicy.ImportExecuted
                || manifest.PackagePolicy.PreviewOrRunExecuted)
            {
                error = OpenVisionLanguageService.T("Recipe.ReviewBundleInspector.TryValidateManifest.TheBundleDoesNotMatch");
                return false;
            }

            string actualHash = ComputeSha256(pipelineBytes);
            if (manifest.PipelineXml.SizeBytes != pipelineBytes.LongLength
                || !string.Equals(manifest.PipelineXml.Sha256, actualHash, StringComparison.OrdinalIgnoreCase))
            {
                error = OpenVisionLanguageService.T("Recipe.ReviewBundleInspector.TryValidateManifest.PipelineXmlSizeOrSHA");
                return false;
            }

            error = string.Empty;
            return true;
        }

        private static bool DependencyManifestMatchesPipeline(IReadOnlyList<ReviewFileRecord> manifestDependencies, VisionPipeline pipeline)
        {
            List<string> expected = new List<string>();
            foreach (VisionPipelineStep step in pipeline.Steps ?? new List<VisionPipelineStep>())
            {
                if (step?.Parameters == null)
                {
                    continue;
                }

                foreach (KeyValuePair<string, string> parameter in step.Parameters)
                {
                    if (OpenVisionRecipeDependencyReviewService.LooksLikeDependencyPath(parameter.Key, parameter.Value))
                    {
                        expected.Add(BuildDependencyKey(step.Name, parameter.Key, parameter.Value));
                    }
                }
            }

            List<string> actual = (manifestDependencies ?? Array.Empty<ReviewFileRecord>())
                .Select(item => BuildDependencyKey(item.StepName, item.ParameterName, item.SourcePath))
                .ToList();
            expected.Sort(StringComparer.OrdinalIgnoreCase);
            actual.Sort(StringComparer.OrdinalIgnoreCase);
            return expected.SequenceEqual(actual, StringComparer.OrdinalIgnoreCase);
        }

        private static string BuildDependencyKey(string stepName, string parameterName, string sourcePath)
        {
            return (stepName ?? string.Empty).Trim()
                + "\n" + (parameterName ?? string.Empty).Trim()
                + "\n" + NormalizePath(sourcePath);
        }

        private static OpenVisionRecipeReviewBundlePathReview BuildPathReview(
            ReviewFileRecord record,
            string packageDirectory,
            bool isDependency)
        {
            record ??= new ReviewFileRecord();
            string sourcePath = NormalizePath(record.SourcePath);
            string currentPath = ResolveCurrentPath(sourcePath);
            if (!string.IsNullOrWhiteSpace(currentPath) && File.Exists(currentPath))
            {
                return EvaluateExistingPath(record, isDependency, currentPath, isRelocationCandidate: false);
            }

            string relocationCandidate = ResolveRelocationCandidate(packageDirectory, sourcePath);
            if (!string.IsNullOrWhiteSpace(relocationCandidate) && File.Exists(relocationCandidate))
            {
                return EvaluateExistingPath(record, isDependency, relocationCandidate, isRelocationCandidate: true);
            }

            return new OpenVisionRecipeReviewBundlePathReview(
                isDependency,
                record.Name,
                record.StepName,
                record.ParameterName,
                sourcePath,
                sourcePath,
                OpenVisionRecipeReviewBundlePathState.Missing,
                OpenVisionLanguageService.T("Recipe.ReviewBundleInspector.BuildPathReview.NeitherTheSourcePathNor"));
        }

        private static OpenVisionRecipeReviewBundlePathReview EvaluateExistingPath(
            ReviewFileRecord record,
            bool isDependency,
            string path,
            bool isRelocationCandidate)
        {
            try
            {
                FileInfo file = new FileInfo(path);
                bool sizeMatches = !record.SizeBytes.HasValue || record.SizeBytes.Value == file.Length;
                bool hashMatches = string.IsNullOrWhiteSpace(record.Sha256)
                    || string.Equals(record.Sha256, ComputeFileSha256(path), StringComparison.OrdinalIgnoreCase);
                if (!sizeMatches || !hashMatches)
                {
                    return new OpenVisionRecipeReviewBundlePathReview(
                        isDependency,
                        record.Name,
                        record.StepName,
                        record.ParameterName,
                        NormalizePath(record.SourcePath),
                        path,
                        OpenVisionRecipeReviewBundlePathState.ContentMismatch,
                        OpenVisionLanguageService.T("Recipe.ReviewBundleInspector.EvaluateExistingPath.SizeSHADiffersFromThe"));
                }

                return new OpenVisionRecipeReviewBundlePathReview(
                    isDependency,
                    record.Name,
                    record.StepName,
                    record.ParameterName,
                    NormalizePath(record.SourcePath),
                    path,
                    isRelocationCandidate
                        ? OpenVisionRecipeReviewBundlePathState.RelocationCandidate
                        : OpenVisionRecipeReviewBundlePathState.Found,
                    isRelocationCandidate
                        ? OpenVisionLanguageService.T("Recipe.ReviewBundleInspector.EvaluateExistingPath.AdjacentBundleCandidateWithMatching")
                        : OpenVisionLanguageService.T("Recipe.ReviewBundleInspector.EvaluateExistingPath.CurrentPathMatchesTheExport"));
            }
            catch (Exception ex)
            {
                return new OpenVisionRecipeReviewBundlePathReview(
                    isDependency,
                    record.Name,
                    record.StepName,
                    record.ParameterName,
                    NormalizePath(record.SourcePath),
                    path,
                    OpenVisionRecipeReviewBundlePathState.ContentMismatch,
                    (OpenVisionLanguageService.T("Recipe.ReviewBundleInspector.EvaluateExistingPath.FileEvidenceCouldNotBe") + " ") + ex.GetBaseException().Message);
            }
        }

        private static string ResolveCurrentPath(string sourcePath)
        {
            try
            {
                return OpenVisionRecipeDependencyReviewService.ResolveDependencySourcePath(sourcePath);
            }
            catch
            {
                return string.Empty;
            }
        }

        private static string ResolveRelocationCandidate(string packageDirectory, string sourcePath)
        {
            if (string.IsNullOrWhiteSpace(packageDirectory) || string.IsNullOrWhiteSpace(sourcePath))
            {
                return string.Empty;
            }

            try
            {
                string relativeCandidate = Path.IsPathRooted(sourcePath)
                    ? Path.GetFileName(sourcePath)
                    : sourcePath;
                string candidate = Path.GetFullPath(Path.Combine(packageDirectory, relativeCandidate));
                string relativeToPackage = Path.GetRelativePath(packageDirectory, candidate);
                if (Path.IsPathRooted(relativeToPackage)
                    || relativeToPackage.Equals("..", StringComparison.Ordinal)
                    || relativeToPackage.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal)
                    || relativeToPackage.StartsWith(".." + Path.AltDirectorySeparatorChar, StringComparison.Ordinal))
                {
                    return string.Empty;
                }

                return candidate;
            }
            catch
            {
                return string.Empty;
            }
        }

        private static string BuildPathReport(IReadOnlyList<OpenVisionRecipeReviewBundlePathReview> reviews)
        {
            int dependencyCount = reviews.Count(item => item.IsDependency);
            int referenceCount = reviews.Count(item => !item.IsDependency);
            int found = reviews.Count(item => item.State == OpenVisionRecipeReviewBundlePathState.Found);
            int relocation = reviews.Count(item => item.State == OpenVisionRecipeReviewBundlePathState.RelocationCandidate);
            int missing = reviews.Count(item => item.State == OpenVisionRecipeReviewBundlePathState.Missing);
            int changed = reviews.Count(item => item.State == OpenVisionRecipeReviewBundlePathState.ContentMismatch);
            return string.Join(Environment.NewLine, new[]
            {
                OpenVisionLanguageService.T("Recipe.ReviewBundleInspector.BuildPathReport.ReviewBundlePathDryRun"),
                string.Format(
                    CultureInfo.CurrentCulture,
                    OpenVisionLanguageService.T("Recipe.ReviewBundleInspector.BuildPathReport.TargetsPipelineDependenciesReviewReferences"),
                    dependencyCount,
                    referenceCount),
                string.Format(
                    CultureInfo.CurrentCulture,
                    OpenVisionLanguageService.T("Recipe.ReviewBundleInspector.BuildPathReport.ResultCurrentPathRelocationCandidate"),
                    found,
                    relocation,
                    missing,
                    changed),
                OpenVisionLanguageService.T("Recipe.ReviewBundleInspector.BuildPathReport.PolicyCandidatesAreReportedOnly"),
                relocation > 0
                    ? OpenVisionLanguageService.T("Recipe.ReviewBundleInspector.BuildPathReport.NextVerifyCandidateEvidenceExplicitly")
                    : OpenVisionLanguageService.T("Recipe.ReviewBundleInspector.BuildPathReport.NextResolveMissingChangedItems")
            });
        }

        private static byte[] ReadEntryBytes(ZipArchiveEntry entry, long maximumBytes)
        {
            if (entry.Length < 0 || entry.Length > maximumBytes)
            {
                throw new InvalidDataException(string.Format(
                    CultureInfo.InvariantCulture,
                    "Bundle entry '{0}' exceeds the {1} byte limit.",
                    entry.FullName,
                    maximumBytes));
            }

            using Stream stream = entry.Open();
            using MemoryStream buffer = new MemoryStream((int)Math.Min(entry.Length, int.MaxValue));
            byte[] chunk = new byte[81920];
            long total = 0;
            int read;
            while ((read = stream.Read(chunk, 0, chunk.Length)) > 0)
            {
                total += read;
                if (total > maximumBytes)
                {
                    throw new InvalidDataException("Bundle entry expanded beyond the allowed size.");
                }

                buffer.Write(chunk, 0, read);
            }

            return buffer.ToArray();
        }

        private static OpenVisionRecipeReviewBundleInspection Failure(string packagePath, string detail)
        {
            return new OpenVisionRecipeReviewBundleInspection(
                packagePath,
                string.Empty,
                OpenVisionLanguageService.T("Recipe.ReviewBundleInspector.TryInspect.ReviewBundleDryRunNG") + Environment.NewLine + detail,
                OpenVisionLanguageService.T("Recipe.ReviewBundleInspector.Failure.FixTheIntegrityIssueThen"),
                Array.Empty<OpenVisionRecipeReviewBundlePathReview>());
        }

        private static string ComputeSha256(byte[] content)
        {
            return Convert.ToHexString(SHA256.HashData(content)).ToLowerInvariant();
        }

        private static string ComputeFileSha256(string path)
        {
            using FileStream stream = File.OpenRead(path);
            using SHA256 sha256 = SHA256.Create();
            return Convert.ToHexString(sha256.ComputeHash(stream)).ToLowerInvariant();
        }

        private static string NormalizePath(string value)
        {
            return (value ?? string.Empty).Trim().Trim('"');
        }

        private static string FormatValue(string value)
        {
            return string.IsNullOrWhiteSpace(value) ? "-" : value.Trim();
        }

        private sealed class ReviewManifest
        {
            public ReviewManifest()
            {
            }

            public string Format { get; set; }

            public int SchemaVersion { get; set; }

            public string ApplicationVersion { get; set; }

            public string PipelineXmlSchema { get; set; }

            public ReviewPackagePolicy PackagePolicy { get; set; }

            public ReviewPipelineXmlRecord PipelineXml { get; set; }

            public ReviewValidationRecord Validation { get; set; }

            public ReviewSummaryRecord Summary { get; set; }

            public List<ReviewFileRecord> Dependencies { get; set; }

            public List<ReviewFileRecord> References { get; set; }
        }

        private sealed class ReviewPackagePolicy
        {
            public ReviewPackagePolicy()
            {
            }

            public bool ReferencedFilesCopied { get; set; }

            public bool PrivateLocalAssetsCopied { get; set; }

            public bool ImportExecuted { get; set; }

            public bool PreviewOrRunExecuted { get; set; }
        }

        private sealed class ReviewPipelineXmlRecord
        {
            public ReviewPipelineXmlRecord()
            {
            }

            public string Entry { get; set; }

            public long SizeBytes { get; set; }

            public string Sha256 { get; set; }
        }

        private sealed class ReviewValidationRecord
        {
            public ReviewValidationRecord()
            {
            }

            public string Status { get; set; }
        }

        private sealed class ReviewSummaryRecord
        {
            public ReviewSummaryRecord()
            {
            }

            public int StepCount { get; set; }

            public int DependencyCount { get; set; }
        }

        private sealed class ReviewFileRecord
        {
            public ReviewFileRecord()
            {
            }

            public string Name { get; set; }

            public string StepName { get; set; }

            public string ParameterName { get; set; }

            public string SourcePath { get; set; }

            public long? SizeBytes { get; set; }

            public string Sha256 { get; set; }
        }
    }
}
