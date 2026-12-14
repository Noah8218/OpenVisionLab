using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace OpenVisionLab
{
    // Formats lifecycle name guidance from Host-provided selection state; it does not execute lifecycle commands.
    internal static class OpenVisionRecipeLifecycleValidationPresenter
    {
        internal static string BuildRecipeEditValidationText(OpenVisionRecipeEditValidationRequest request)
        {
            request = request ?? new OpenVisionRecipeEditValidationRequest();
            IReadOnlyList<string> recipeNames = request.RecipeNames ?? Array.Empty<string>();
            string selected = request.SelectedRecipeName?.Trim() ?? string.Empty;
            string requested = request.RequestedRecipeName?.Trim() ?? string.Empty;
            bool hasSelectedRecipe = !string.IsNullOrWhiteSpace(selected)
                && recipeNames.Any(name => string.Equals(name, selected, StringComparison.OrdinalIgnoreCase));

            if (string.IsNullOrWhiteSpace(requested))
            {
                return hasSelectedRecipe
                    ? OpenVisionLanguageService.T("Recipe.LifecycleValidation.BuildRecipeEditValidationText.BlankNameUsesAnAutomatic")
                    : OpenVisionLanguageService.T("Recipe.LifecycleValidation.BuildRecipeEditValidationText.SelectARecipeOrType");
            }

            if (!RecipeWorkspaceService.IsValidRecipeName(requested))
            {
                return OpenVisionLanguageService.T("Recipe.LifecycleValidation.BuildRecipeEditValidationText.TheNameContainsInvalidCharacters");
            }

            bool matchesSelected = string.Equals(selected, requested, StringComparison.OrdinalIgnoreCase);
            bool duplicateName = recipeNames.Any(name => string.Equals(name, requested, StringComparison.OrdinalIgnoreCase));

            if (!hasSelectedRecipe)
            {
                return OpenVisionLanguageService.T("Recipe.LifecycleValidation.BuildRecipeEditValidationText.NoRecipeIsSelectedSo");
            }

            if (matchesSelected)
            {
                return recipeNames.Count > 1
                    ? OpenVisionLanguageService.T("Recipe.LifecycleValidation.BuildRecipeEditValidationText.ThisIsTheSelectedRecipe")
                    : OpenVisionLanguageService.T("Recipe.LifecycleValidation.BuildRecipeEditValidationText.ThisIsTheOnlyRecipe");
            }

            if (duplicateName)
            {
                return OpenVisionLanguageService.T("Recipe.LifecycleValidation.BuildRecipeEditValidationText.ARecipeWithThisName");
            }

            return OpenVisionLanguageService.T("Recipe.LifecycleValidation.BuildRecipeEditValidationText.ThisNameIsAvailableFor");
        }

        internal static string BuildPipelineEditValidationText(OpenVisionRecipePipelineEditValidationRequest request)
        {
            request = request ?? new OpenVisionRecipePipelineEditValidationRequest();
            IReadOnlyList<string> recipeNames = request.RecipeNames ?? Array.Empty<string>();
            IReadOnlyList<string> pipelineNames = request.PipelineNames ?? Array.Empty<string>();
            string selectedRecipe = request.SelectedRecipeName?.Trim() ?? string.Empty;
            string selectedPipeline = request.SelectedPipelineName?.Trim() ?? string.Empty;
            string requested = request.RequestedPipelineName?.Trim() ?? string.Empty;
            string normalized = request.NormalizedPipelineName?.Trim() ?? string.Empty;
            bool hasSelectedRecipe = !string.IsNullOrWhiteSpace(selectedRecipe)
                && recipeNames.Any(name => string.Equals(name, selectedRecipe, StringComparison.OrdinalIgnoreCase));

            if (!hasSelectedRecipe)
            {
                return OpenVisionLanguageService.T("Recipe.LifecycleValidation.BuildPipelineEditValidationText.SelectARecipeFirst");
            }

            if (!request.HasSelectedPipelineOption)
            {
                return OpenVisionLanguageService.T("Recipe.LifecycleValidation.BuildPipelineEditValidationText.SelectAPipeline");
            }

            if (string.IsNullOrWhiteSpace(requested))
            {
                return OpenVisionLanguageService.T("Recipe.LifecycleValidation.BuildPipelineEditValidationText.PipelineNameCannotBeBlank");
            }

            if (!RecipeWorkspaceService.IsValidRecipeName(normalized))
            {
                return OpenVisionLanguageService.T("Recipe.LifecycleValidation.BuildPipelineEditValidationText.ThePipelineNameContainsInvalid");
            }

            if (!string.Equals(requested, normalized, StringComparison.Ordinal))
            {
                return string.Format(
                    CultureInfo.CurrentCulture,
                    OpenVisionLanguageService.T("Recipe.LifecycleValidation.BuildPipelineEditValidationText.InvalidCharactersWillBeSaved"),
                    normalized);
            }

            bool matchesSelected = string.Equals(selectedPipeline, normalized, StringComparison.OrdinalIgnoreCase);
            bool duplicateName = pipelineNames.Any(name => string.Equals(name, normalized, StringComparison.OrdinalIgnoreCase));

            if (matchesSelected)
            {
                return pipelineNames.Count > 1
                    ? OpenVisionLanguageService.T("Recipe.LifecycleValidation.BuildPipelineEditValidationText.ThisIsTheSelectedPipeline")
                    : OpenVisionLanguageService.T("Recipe.LifecycleValidation.BuildPipelineEditValidationText.ThisIsTheOnlyPipeline");
            }

            if (duplicateName)
            {
                return OpenVisionLanguageService.T("Recipe.LifecycleValidation.BuildPipelineEditValidationText.APipelineWithThisName");
            }

            return OpenVisionLanguageService.T("Recipe.LifecycleValidation.BuildPipelineEditValidationText.ThisPipelineNameIsAvailable");
        }
    }

    internal sealed class OpenVisionRecipeEditValidationRequest
    {
        internal string SelectedRecipeName { get; set; }

        internal string RequestedRecipeName { get; set; }

        internal IReadOnlyList<string> RecipeNames { get; set; }
    }

    internal sealed class OpenVisionRecipePipelineEditValidationRequest
    {
        internal string SelectedRecipeName { get; set; }

        internal IReadOnlyList<string> RecipeNames { get; set; }

        internal bool HasSelectedPipelineOption { get; set; }

        internal string SelectedPipelineName { get; set; }

        internal string RequestedPipelineName { get; set; }

        internal string NormalizedPipelineName { get; set; }

        internal IReadOnlyList<string> PipelineNames { get; set; }
    }
}
