using OpenVisionLab.Vision2D;
using OpenVisionLab.Vision2D.Pipeline;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace OpenVisionLab
{
    internal sealed class OpenVisionRecipeDependencyReviewResult
    {
        internal OpenVisionRecipeDependencyReviewResult(
            string report,
            IReadOnlyList<OpenVisionRecipeDependencyReviewRow> rows,
            int blockingDependencyCount)
        {
            Report = report ?? string.Empty;
            Rows = rows ?? Array.Empty<OpenVisionRecipeDependencyReviewRow>();
            BlockingDependencyCount = Math.Max(0, blockingDependencyCount);
        }

        internal string Report { get; }

        internal IReadOnlyList<OpenVisionRecipeDependencyReviewRow> Rows { get; }

        internal int BlockingDependencyCount { get; }
    }

    internal static class OpenVisionRecipeDependencyReviewService
    {
        internal static OpenVisionRecipeDependencyReviewResult Review(
            VisionPipeline pipeline,
            string recipeName,
            bool copyDependencies,
            OpenVisionRecipeReviewBundleInspection reviewBundleInspection)
        {
            if (pipeline?.Steps == null || pipeline.Steps.Count == 0)
            {
                string action = OpenVisionLanguageService.T("Recipe.DependencyReview.Review.NoStepsAreAvailableFor");
                return new OpenVisionRecipeDependencyReviewResult(
                    OpenVisionLanguageService.T("Recipe.DependencyReview.Review.DependencyScanSkippedPipelineHas"),
                    new[]
                    {
                        new OpenVisionRecipeDependencyReviewRow(
                            OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.SetLlmXmlDraftDependencyPlaceholder.Waiting"),
                            "-",
                            "-",
                            "-",
                            action)
                    },
                    0);
            }

            List<OpenVisionRecipeDependencyReviewRow> rows = new List<OpenVisionRecipeDependencyReviewRow>();
            List<string> lines = new List<string>
            {
                copyDependencies
                    ? OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.LlmDependencyReportText.DependencyCopyReport")
                    : OpenVisionLanguageService.T("Recipe.DependencyReview.Review.DependencyScanReport")
            };
            int detected = 0;
            int copied = 0;
            int missing = 0;
            int changed = 0;
            foreach (VisionPipelineStep step in pipeline.Steps)
            {
                if (step?.Parameters == null)
                {
                    continue;
                }

                foreach (string key in step.Parameters.Keys.ToList())
                {
                    string value = step.Parameters[key];
                    if (!LooksLikeDependencyPath(key, value))
                    {
                        continue;
                    }

                    detected++;
                    OpenVisionRecipeReviewBundlePathReview bundleReview = reviewBundleInspection?.FindDependency(step.Name, key, value);
                    string sourcePath;
                    try
                    {
                        sourcePath = ResolveDependencySourcePath(value);
                    }
                    catch
                    {
                        sourcePath = string.Empty;
                    }

                    if (string.IsNullOrWhiteSpace(sourcePath) || !File.Exists(sourcePath))
                    {
                        if (bundleReview?.State == OpenVisionRecipeReviewBundlePathState.RelocationCandidate)
                        {
                            missing++;
                            rows.Add(new OpenVisionRecipeDependencyReviewRow(
                                OpenVisionLanguageService.T("Recipe.DependencyReview.Review.Relocation"),
                                step.Name,
                                key,
                                bundleReview.ReviewedPath,
                                OpenVisionLanguageService.T("Recipe.DependencyReview.Review.SHAMatchedCandidateExplicitlyUpdate")));
                            lines.Add((OpenVisionLanguageService.T("Recipe.DependencyReview.Review.RelocationCandidate") + " ") + bundleReview.ReviewedPath);
                            lines.Add((OpenVisionLanguageService.T("Recipe.DependencyReview.Review.OriginalXMLPath") + " ") + value);
                        }
                        else if (bundleReview?.IsContentMismatch == true)
                        {
                            changed++;
                            rows.Add(new OpenVisionRecipeDependencyReviewRow(
                                OpenVisionLanguageService.T("Recipe.DependencyReview.Review.Changed"),
                                step.Name,
                                key,
                                bundleReview.ReviewedPath,
                                bundleReview.Detail));
                            lines.Add((OpenVisionLanguageService.T("Recipe.DependencyReview.Review.ChangedCandidate") + " ") + bundleReview.ReviewedPath);
                        }
                        else
                        {
                            missing++;
                            rows.Add(new OpenVisionRecipeDependencyReviewRow(
                                OpenVisionLanguageService.T("Recipe.DependencyReview.Review.Missing"),
                                step.Name,
                                key,
                                value,
                                OpenVisionLanguageService.T("Recipe.DependencyReview.Review.AttachFileOrFixXML")));
                            lines.Add(string.Format(
                                CultureInfo.CurrentCulture,
                                OpenVisionLanguageService.T("Recipe.DependencyReview.Review.Missing2"),
                                step.Name,
                                key,
                                value));
                        }

                        continue;
                    }

                    if (bundleReview?.IsContentMismatch == true)
                    {
                        changed++;
                        rows.Add(new OpenVisionRecipeDependencyReviewRow(
                            OpenVisionLanguageService.T("Recipe.DependencyReview.Review.Changed"),
                            step.Name,
                            key,
                            sourcePath,
                            bundleReview.Detail));
                        lines.Add((OpenVisionLanguageService.T("Recipe.DependencyReview.Review.ContentChanged") + " ") + sourcePath);
                        lines.Add(OpenVisionLanguageService.T("Recipe.DependencyReview.Review.ActionAFileThatDiffers"));
                        continue;
                    }

                    if (!copyDependencies)
                    {
                        rows.Add(new OpenVisionRecipeDependencyReviewRow(
                            OpenVisionLanguageService.T("Recipe.DependencyReview.Review.Found"),
                            step.Name,
                            key,
                            sourcePath,
                            OpenVisionLanguageService.T("Recipe.DependencyReview.Review.CopyIntoRecipeOnImport")));
                        lines.Add(string.Format(
                            CultureInfo.CurrentCulture,
                            OpenVisionLanguageService.T("Recipe.DependencyReview.Review.Found2"),
                            step.Name,
                            key,
                            sourcePath));
                        continue;
                    }

                    string copiedPath = CopyDependencyToRecipe(recipeName, sourcePath);
                    step.Parameters[key] = copiedPath;
                    copied++;
                    rows.Add(new OpenVisionRecipeDependencyReviewRow(
                        OpenVisionLanguageService.T("MessageBox.Copied"),
                        step.Name,
                        key,
                        copiedPath,
                        OpenVisionLanguageService.T("Recipe.DependencyReview.Review.XMLPathUpdatedToCopied")));
                    lines.Add(string.Format(
                        CultureInfo.CurrentCulture,
                        OpenVisionLanguageService.T("Recipe.DependencyReview.Review.Copied"),
                        step.Name,
                        key,
                        copiedPath));
                    lines.Add((OpenVisionLanguageService.T("Recipe.DependencyReview.Review.Source") + " ") + sourcePath);
                }
            }

            if (reviewBundleInspection != null)
            {
                foreach (OpenVisionRecipeReviewBundlePathReview reference in reviewBundleInspection.PathReviews.Where(item => !item.IsDependency))
                {
                    rows.Add(BuildReviewBundleReferenceRow(reference));
                }
            }

            if (detected == 0)
            {
                if (rows.Count == 0)
                {
                    rows.Add(new OpenVisionRecipeDependencyReviewRow(
                        "None",
                        "-",
                        "-",
                        "-",
                        "No external dependency paths"));
                }

                lines.Add(OpenVisionLanguageService.T("Recipe.DependencyReview.Review.NoExternalImageTemplateDependencies"));
            }

            lines.Add(string.Format(
                CultureInfo.CurrentCulture,
                OpenVisionLanguageService.T("Recipe.DependencyReview.Review.SummaryDetectedCopiedMissingRelocation"),
                detected,
                copied,
                missing,
                changed));
            return new OpenVisionRecipeDependencyReviewResult(
                string.Join(Environment.NewLine, lines),
                rows,
                missing + changed);
        }

        internal static bool TryCopyReferenceImageToRecipe(
            string recipeName,
            string pipelineName,
            string referenceImagePath,
            out string copiedPath)
        {
            copiedPath = string.Empty;
            if (string.IsNullOrWhiteSpace(referenceImagePath) || !File.Exists(referenceImagePath))
            {
                return false;
            }

            string imageDirectory = RecipeWorkspaceService.GetVisionPipelineImageDirectory(recipeName, pipelineName);
            copiedPath = CreateUniqueFilePath(imageDirectory, "Reference_" + Path.GetFileName(referenceImagePath));
            File.Copy(referenceImagePath, copiedPath, overwrite: false);
            return true;
        }

        internal static bool LooksLikeDependencyPath(string key, string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return false;
            }

            string normalizedKey = key ?? string.Empty;
            bool keyLooksPath = normalizedKey.IndexOf("path", StringComparison.OrdinalIgnoreCase) >= 0
                || normalizedKey.IndexOf("template", StringComparison.OrdinalIgnoreCase) >= 0
                || normalizedKey.IndexOf("pattern", StringComparison.OrdinalIgnoreCase) >= 0;
            if (!keyLooksPath)
            {
                return false;
            }

            return IsSupportedDependencyExtension(Path.GetExtension(value.Trim()));
        }

        internal static string ResolveDependencySourcePath(string value)
        {
            string candidate = (value ?? string.Empty).Trim().Trim('"');
            if (string.IsNullOrWhiteSpace(candidate))
            {
                return string.Empty;
            }

            if (Path.IsPathRooted(candidate))
            {
                return Path.GetFullPath(candidate);
            }

            return AppPathService.ResolveExistingDataOrInstallationPath(candidate);
        }

        private static OpenVisionRecipeDependencyReviewRow BuildReviewBundleReferenceRow(OpenVisionRecipeReviewBundlePathReview review)
        {
            string status;
            string action;
            switch (review.State)
            {
                case OpenVisionRecipeReviewBundlePathState.Found:
                    status = OpenVisionLanguageService.T("Recipe.DependencyReview.BuildReviewBundleReferenceRow.Reference");
                    action = OpenVisionLanguageService.T("Recipe.DependencyReview.BuildReviewBundleReferenceRow.ReviewOnlyNoAutomaticCopy");
                    break;
                case OpenVisionRecipeReviewBundlePathState.RelocationCandidate:
                    status = OpenVisionLanguageService.T("Recipe.DependencyReview.BuildReviewBundleReferenceRow.RefCandidate");
                    action = OpenVisionLanguageService.T("Recipe.DependencyReview.BuildReviewBundleReferenceRow.SHAMatchedCandidateReviewOnly");
                    break;
                case OpenVisionRecipeReviewBundlePathState.ContentMismatch:
                    status = OpenVisionLanguageService.T("Recipe.DependencyReview.BuildReviewBundleReferenceRow.RefChanged");
                    action = review.Detail;
                    break;
                default:
                    status = OpenVisionLanguageService.T("Recipe.DependencyReview.BuildReviewBundleReferenceRow.RefMissing");
                    action = OpenVisionLanguageService.T("Recipe.DependencyReview.BuildReviewBundleReferenceRow.OptionalReviewEvidenceMissingPipeline");
                    break;
            }

            return new OpenVisionRecipeDependencyReviewRow(
                status,
                OpenVisionLanguageService.T("Recipe.DependencyReview.BuildReviewBundleReferenceRow.ReviewReference"),
                review.Name,
                review.ReviewedPath,
                action);
        }

        private static bool IsSupportedDependencyExtension(string extension)
        {
            return string.Equals(extension, ".bmp", StringComparison.OrdinalIgnoreCase)
                || string.Equals(extension, ".png", StringComparison.OrdinalIgnoreCase)
                || string.Equals(extension, ".jpg", StringComparison.OrdinalIgnoreCase)
                || string.Equals(extension, ".jpeg", StringComparison.OrdinalIgnoreCase)
                || string.Equals(extension, ".tif", StringComparison.OrdinalIgnoreCase)
                || string.Equals(extension, ".tiff", StringComparison.OrdinalIgnoreCase);
        }

        private static string CopyDependencyToRecipe(string recipeName, string sourcePath)
        {
            string templateDirectory = RecipeWorkspaceService.GetTemplateDirectory(recipeName);
            string targetPath = CreateUniqueFilePath(templateDirectory, Path.GetFileName(sourcePath));
            File.Copy(sourcePath, targetPath, overwrite: false);
            return AppPathService.GetDataRelativePath(targetPath);
        }

        private static string CreateUniqueFilePath(string directory, string fileName)
        {
            string safeName = RecipeWorkspaceService.NormalizeStoragePathSegment(
                fileName,
                "Dependency.bin",
                "Recipe dependency file name");
            string candidate = RecipeWorkspaceService.GetContainedStoragePath(
                directory,
                safeName,
                "Recipe dependency path");
            Directory.CreateDirectory(directory);
            if (!File.Exists(candidate))
            {
                return candidate;
            }

            string name = Path.GetFileNameWithoutExtension(safeName);
            string extension = Path.GetExtension(safeName);
            for (int index = 2; ; index++)
            {
                candidate = RecipeWorkspaceService.GetContainedStoragePath(
                    directory,
                    name + "_" + index.ToString(CultureInfo.InvariantCulture) + extension,
                    "Recipe dependency path");
                if (!File.Exists(candidate))
                {
                    return candidate;
                }
            }
        }
    }
}
