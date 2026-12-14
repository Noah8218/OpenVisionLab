using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace OpenVisionLab
{
    // Formats read-only local-validation-set and Validation Suite status from already selected DTO state.
    internal static class OpenVisionRecipeValidationSetPresenter
    {
        internal static OpenVisionRecipeValidationSetOptionSelection BuildOptionSelection(
            OpenVisionRecipeValidationSetDocument document,
            string preferredName,
            string preferredTrainName,
            string preferredValidationName,
            string preferredTestName)
        {
            IReadOnlyList<OpenVisionRecipeValidationSetOption> options = (document?.Sets ?? new List<OpenVisionRecipeValidationSet>())
                .Where(set => set != null)
                .OrderBy(set => set.Name, StringComparer.OrdinalIgnoreCase)
                .Select(set => new OpenVisionRecipeValidationSetOption(set))
                .ToList();
            OpenVisionRecipeValidationSetOption selected = FindOption(options, preferredName) ?? options.FirstOrDefault();
            return new OpenVisionRecipeValidationSetOptionSelection(
                options,
                selected,
                FindOption(options, preferredTrainName),
                FindOption(options, preferredValidationName),
                FindOption(options, preferredTestName));
        }

        internal static OpenVisionRecipeValidationSetImageSelection BuildImageSelection(
            OpenVisionRecipeValidationSetOption option,
            string previousPath)
        {
            IReadOnlyList<OpenVisionRecipeValidationSetImageRow> rows = (IReadOnlyList<OpenVisionRecipeValidationSetImageRow>)(option?.Set?.Images?
                .Where(image => image != null)
                .Select(image => new OpenVisionRecipeValidationSetImageRow(image))
                .ToList()
                ) ?? Array.Empty<OpenVisionRecipeValidationSetImageRow>();
            OpenVisionRecipeValidationSetImageRow selected = rows.FirstOrDefault(row =>
                    string.Equals(row.Path, previousPath, StringComparison.OrdinalIgnoreCase))
                ?? rows.FirstOrDefault();
            return new OpenVisionRecipeValidationSetImageSelection(rows, selected);
        }

        internal static string BuildFolderImageRegistrationError(string error)
        {
            return (OpenVisionLanguageService.T("Recipe.ValidationSet.BuildFolderImageRegistrationError.FolderImageRegistrationERROR") + " ")
                + (error ?? string.Empty);
        }

        internal static string BuildEmptyFolderImageRegistrationStatus()
        {
            return OpenVisionLanguageService.T("Recipe.ValidationSet.BuildEmptyFolderImageRegistrationStatus.NoSupportedImagesWereFound");
        }

        internal static string BuildImageRegistrationStatus(
            string expected,
            int added,
            int updated,
            int skipped)
        {
            return string.Format(
                CultureInfo.CurrentCulture,
                OpenVisionLanguageService.T("Recipe.ValidationSet.BuildImageRegistrationStatus.ImagesAddedUpdatedSkipped"),
                expected,
                added,
                updated,
                skipped);
        }

        internal static string BuildSaveErrorStatus(string operation, string error)
        {
            return (operation ?? string.Empty) + " ERROR: " + (error ?? string.Empty);
        }

        internal static string BuildExpectedText(
            bool storageReady,
            OpenVisionRecipeValidationSetOption option)
        {
            if (!storageReady)
            {
                return OpenVisionLanguageService.T("Recipe.ValidationSet.BuildExpectedText.TheValidationSetFileCould");
            }

            if (option == null)
            {
                return OpenVisionLanguageService.T("Recipe.ValidationSet.BuildExpectedText.NoLocalValidationSetIs");
            }

            string summary = "OK " + option.OkCount.ToString(CultureInfo.InvariantCulture)
                + " / NG " + option.NgCount.ToString(CultureInfo.InvariantCulture)
                + " | " + (OpenVisionLanguageService.T("Recipe.ValidationSet.BuildExpectedText.Ready") + " ")
                + option.ReadyCount.ToString(CultureInfo.InvariantCulture)
                + "/" + option.ImageCount.ToString(CultureInfo.InvariantCulture);
            if (option.IsIdentityLocked)
            {
                return (OpenVisionLanguageService.T("Recipe.ValidationSet.BuildExpectedText.LocatorExpectedSuccess") + " ")
                    + option.OkCount.ToString(CultureInfo.InvariantCulture)
                    + "/"
                    + option.ImageCount.ToString(CultureInfo.InvariantCulture)
                    + " | "
                    + (OpenVisionLanguageService.T("Recipe.ValidationSet.BuildExpectedText.Pipeline") + " ")
                    + option.PipelineName
                    + " | SHA "
                    + ShortHash(option.PipelineDefinitionSha256);
            }

            return option.MissingCount > 0
                ? summary + " | " + (OpenVisionLanguageService.T("Recipe.ValidationSet.BuildExpectedText.Missing") + " ") + option.MissingCount.ToString(CultureInfo.InvariantCulture)
                : summary;
        }

        internal static string BuildNextActionText(
            bool isValidationSuiteRunning,
            bool storageReady,
            OpenVisionRecipeValidationSetOption option,
            bool hasSelectedPipeline)
        {
            if (isValidationSuiteRunning)
            {
                return OpenVisionLanguageService.T("Recipe.ValidationSet.BuildNextActionText.TheLocalSetIsRunning");
            }

            if (!storageReady)
            {
                return OpenVisionLanguageService.T("Recipe.ValidationSet.BuildNextActionText.FixTheValidationSetsXml");
            }

            if (option == null)
            {
                return OpenVisionLanguageService.T("Recipe.ValidationSet.BuildNextActionText.EnterASetNameClick");
            }

            if (option.IsIdentityLocked)
            {
                if (option.MissingCount > 0)
                {
                    return OpenVisionLanguageService.T("Recipe.ValidationSet.BuildNextActionText.AHashLockedImageIs");
                }

                if (!hasSelectedPipeline)
                {
                    return (OpenVisionLanguageService.T("Recipe.ValidationSet.BuildNextActionText.SelectTheLinkedLocatorPipeline") + " ")
                        + option.PipelineName;
                }

                return (OpenVisionLanguageService.T("Recipe.ValidationSet.BuildNextActionText.SelectTheLinkedPipelineThen") + " ")
                    + option.PipelineName;
            }

            if (option.MissingCount > 0)
            {
                return OpenVisionLanguageService.T("Recipe.ValidationSet.BuildNextActionText.SelectAMissingRowClick");
            }

            if (option.ImageCount == 0)
            {
                return OpenVisionLanguageService.T("Recipe.ValidationSet.BuildNextActionText.AddAtLeastOneExpected");
            }

            if (option.OkCount == 0 || option.NgCount == 0)
            {
                return OpenVisionLanguageService.T("Recipe.ValidationSet.BuildNextActionText.AddTheMissingExpectedRole");
            }

            if (!hasSelectedPipeline)
            {
                return OpenVisionLanguageService.T("Recipe.ValidationSet.BuildNextActionText.SelectThePipelineToEvaluate");
            }

            return OpenVisionLanguageService.T("Recipe.ValidationSet.BuildNextActionText.ReviewTheGateAndCalibration");
        }

        internal static string BuildSelectionSummaryText(
            bool storageReady,
            OpenVisionRecipeValidationSetOption option,
            IReadOnlyList<OpenVisionRecipeValidationSetImageRow> imageRows)
        {
            if (!storageReady)
            {
                return OpenVisionLanguageService.T("Recipe.ValidationSet.BuildSelectionSummaryText.ValidationSetsXmlCouldNot");
            }

            if (option == null)
            {
                return OpenVisionLanguageService.T("Recipe.ValidationSet.BuildSelectionSummaryText.NoLocalSetIsSaved");
            }

            string summary = option.Name
                + " | "
                + (OpenVisionLanguageService.T("Recipe.ValidationSet.BuildSelectionSummaryText.Images") + " ")
                + option.ImageCount.ToString(CultureInfo.InvariantCulture)
                + " | OK "
                + option.OkCount.ToString(CultureInfo.InvariantCulture)
                + " / NG "
                + option.NgCount.ToString(CultureInfo.InvariantCulture)
                + " | "
                + (OpenVisionLanguageService.T("Recipe.ValidationSet.BuildExpectedText.Ready") + " ")
                + option.ReadyCount.ToString(CultureInfo.InvariantCulture)
                + " / "
                + (OpenVisionLanguageService.T("Recipe.ValidationSet.BuildExpectedText.Missing") + " ")
                + option.MissingCount.ToString(CultureInfo.InvariantCulture);
            if (option.IsIdentityLocked)
            {
                summary += " | "
                    + OpenVisionLanguageService.T("Recipe.ValidationSet.BuildSelectionSummaryText.LocatorExpectedSuccessHashLocked")
                    + " | "
                    + option.PipelineName
                    + " | Step "
                    + ShortHash(option.PipelineDefinitionSha256)
                    + " | Images "
                    + ShortHash(option.ImageSetSha256);
            }

            if (option.MissingCount <= 0)
            {
                return summary;
            }

            string missing = string.Join(
                ", ",
                (imageRows ?? Array.Empty<OpenVisionRecipeValidationSetImageRow>())
                    .Where(row => row != null && row.IsMissing)
                    .Take(2)
                    .Select(row => row.FileName));
            return summary
                + Environment.NewLine
                + (OpenVisionLanguageService.T("Recipe.ValidationSet.BuildSelectionSummaryText.RepairMissingFilesBeforeRunning") + " ")
                + missing;
        }

        internal static string BuildValidationSuiteSummaryText(
            string recipeName,
            string pipelineName,
            string scopeDisplayText,
            bool isLocalValidationSetSelected,
            string validationSetSelectionSummary,
            string sampleName,
            string latestSampleSummary,
            string latestPairSummary,
            string latestCatalogSummary)
        {
            string recipe = Normalize(recipeName);
            string pipeline = Normalize(pipelineName);
            string scope = Normalize(scopeDisplayText);
            string header = "Active: "
                + recipe
                + " / "
                + pipeline
                + " | "
                + (OpenVisionLanguageService.T("Recipe.ValidationSet.BuildValidationSuiteSummaryText.Scope") + " ")
                + scope;
            if (isLocalValidationSetSelected)
            {
                return header
                    + Environment.NewLine
                    + (validationSetSelectionSummary ?? string.Empty);
            }

            return header
                + " | "
                + (OpenVisionLanguageService.T("Recipe.SampleRunSummary.FormatSampleAndPipeline.Sample") + " ")
                + Normalize(sampleName)
                + Environment.NewLine
                + (OpenVisionLanguageService.T("Recipe.ValidationSet.BuildValidationSuiteSummaryText.Latest") + " ")
                + Normalize(latestSampleSummary)
                + " / "
                + Normalize(latestPairSummary)
                + " / "
                + Normalize(latestCatalogSummary);
        }

        private static string Normalize(string value)
        {
            return string.IsNullOrWhiteSpace(value) ? "-" : value.Trim();
        }

        private static OpenVisionRecipeValidationSetOption FindOption(
            IEnumerable<OpenVisionRecipeValidationSetOption> options,
            string name)
        {
            return string.IsNullOrWhiteSpace(name)
                ? null
                : options?.FirstOrDefault(option =>
                    string.Equals(option?.Name, name, StringComparison.OrdinalIgnoreCase));
        }

        private static string ShortHash(string value)
        {
            string normalized = value?.Trim() ?? string.Empty;
            return normalized.Length <= 12 ? normalized : normalized.Substring(0, 12);
        }
    }

    internal sealed class OpenVisionRecipeValidationSetOptionSelection
    {
        internal OpenVisionRecipeValidationSetOptionSelection(
            IReadOnlyList<OpenVisionRecipeValidationSetOption> options,
            OpenVisionRecipeValidationSetOption selected,
            OpenVisionRecipeValidationSetOption train,
            OpenVisionRecipeValidationSetOption validation,
            OpenVisionRecipeValidationSetOption test)
        {
            Options = options ?? Array.Empty<OpenVisionRecipeValidationSetOption>();
            Selected = selected;
            Train = train;
            Validation = validation;
            Test = test;
        }

        internal IReadOnlyList<OpenVisionRecipeValidationSetOption> Options { get; }
        internal OpenVisionRecipeValidationSetOption Selected { get; }
        internal OpenVisionRecipeValidationSetOption Train { get; }
        internal OpenVisionRecipeValidationSetOption Validation { get; }
        internal OpenVisionRecipeValidationSetOption Test { get; }
    }

    internal sealed class OpenVisionRecipeValidationSetImageSelection
    {
        internal OpenVisionRecipeValidationSetImageSelection(
            IReadOnlyList<OpenVisionRecipeValidationSetImageRow> rows,
            OpenVisionRecipeValidationSetImageRow selected)
        {
            Rows = rows ?? Array.Empty<OpenVisionRecipeValidationSetImageRow>();
            Selected = selected;
        }

        internal IReadOnlyList<OpenVisionRecipeValidationSetImageRow> Rows { get; }
        internal OpenVisionRecipeValidationSetImageRow Selected { get; }
    }
}
