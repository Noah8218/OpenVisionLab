using System.Globalization;

namespace OpenVisionLab
{
    internal enum OpenVisionRecipeWorkspaceLifecycleOperation
    {
        Create,
        Duplicate,
        Rename,
        Delete
    }

    // Owns Recipe Manager lifecycle result-to-status projection without owning UI state.
    internal sealed class OpenVisionRecipeWorkspaceLifecycleProjectionOwner
    {
        internal OpenVisionRecipeWorkspaceLifecycleProjection Project(
            OpenVisionRecipeWorkspaceLifecycleOperation operation,
            OpenVisionRecipeWorkspaceResult result,
            string deletedRecipeName = null)
        {
            if (!result.Succeeded)
            {
                return OpenVisionRecipeWorkspaceLifecycleProjection.Failure(
                    BuildFailureStatus(operation));
            }

            string displayName = operation == OpenVisionRecipeWorkspaceLifecycleOperation.Delete
                ? deletedRecipeName
                : result.RecipeName;
            return OpenVisionRecipeWorkspaceLifecycleProjection.Success(
                result.RecipeName,
                BuildSuccessStatus(operation, displayName));
        }

        private static string BuildFailureStatus(
            OpenVisionRecipeWorkspaceLifecycleOperation operation)
        {
            switch (operation)
            {
                case OpenVisionRecipeWorkspaceLifecycleOperation.Duplicate:
                    return OpenVisionLanguageService.T("Recipe.WorkspaceLifecycleProjection.BuildFailureStatus.DuplicateFailed");
                case OpenVisionRecipeWorkspaceLifecycleOperation.Rename:
                    return OpenVisionLanguageService.T("Recipe.WorkspaceLifecycleProjection.BuildFailureStatus.RenameFailed");
                case OpenVisionRecipeWorkspaceLifecycleOperation.Delete:
                    return OpenVisionLanguageService.T("Recipe.WorkspaceLifecycleProjection.BuildFailureStatus.DeleteFailed");
                case OpenVisionRecipeWorkspaceLifecycleOperation.Create:
                    return OpenVisionLanguageService.T("Recipe.WorkspaceLifecycleProjection.BuildFailureStatus.RecipeCreationFailed");
                default:
                    return string.Empty;
            }
        }

        private static string BuildSuccessStatus(
            OpenVisionRecipeWorkspaceLifecycleOperation operation,
            string recipeName)
        {
            string format = operation switch
            {
                OpenVisionRecipeWorkspaceLifecycleOperation.Create =>
                    OpenVisionLanguageService.T("Recipe.WorkspaceLifecycleProjection.BuildSuccessStatus.Created"),
                OpenVisionRecipeWorkspaceLifecycleOperation.Duplicate =>
                    OpenVisionLanguageService.T("Recipe.WorkspaceLifecycleProjection.BuildSuccessStatus.Duplicated"),
                OpenVisionRecipeWorkspaceLifecycleOperation.Rename =>
                    OpenVisionLanguageService.T("Recipe.WorkspaceLifecycleProjection.BuildSuccessStatus.Renamed"),
                OpenVisionRecipeWorkspaceLifecycleOperation.Delete =>
                    OpenVisionLanguageService.T("Recipe.WorkspaceLifecycleProjection.BuildSuccessStatus.Deleted"),
                _ => string.Empty
            };
            return string.IsNullOrEmpty(format)
                ? string.Empty
                : string.Format(
                    CultureInfo.CurrentCulture,
                    format,
                    recipeName ?? string.Empty);
        }
    }

    internal sealed class OpenVisionRecipeWorkspaceLifecycleProjection
    {
        private OpenVisionRecipeWorkspaceLifecycleProjection(
            bool succeeded,
            string recipeName,
            string statusText)
        {
            Succeeded = succeeded;
            RecipeName = recipeName ?? string.Empty;
            StatusText = statusText ?? string.Empty;
        }

        internal bool Succeeded { get; }
        internal string RecipeName { get; }
        internal string StatusText { get; }

        internal static OpenVisionRecipeWorkspaceLifecycleProjection Success(
            string recipeName,
            string statusText)
        {
            return new OpenVisionRecipeWorkspaceLifecycleProjection(
                true,
                recipeName,
                statusText);
        }

        internal static OpenVisionRecipeWorkspaceLifecycleProjection Failure(
            string statusText)
        {
            return new OpenVisionRecipeWorkspaceLifecycleProjection(
                false,
                string.Empty,
                statusText);
        }
    }
}
