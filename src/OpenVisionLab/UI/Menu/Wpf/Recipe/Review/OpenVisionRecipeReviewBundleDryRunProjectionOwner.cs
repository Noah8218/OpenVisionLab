namespace OpenVisionLab
{
    // Owns Review bundle dry-run result-to-status projection without owning review state.
    internal sealed class OpenVisionRecipeReviewBundleDryRunProjectionOwner
    {
        internal OpenVisionRecipeReviewBundleDryRunProjection Project(
            bool inspectionSucceeded,
            bool xmlReady)
        {
            if (!inspectionSucceeded)
            {
                return OpenVisionRecipeReviewBundleDryRunProjection.Failure(
                    OpenVisionLanguageService.T("Recipe.ReviewBundleDryRunProjection.Project.ReviewBundleDryRunNG"));
            }

            return OpenVisionRecipeReviewBundleDryRunProjection.Success(
                xmlReady
                    ? OpenVisionLanguageService.T("Recipe.ReviewBundleDryRunProjection.Project.ReviewBundleDryRunOK")
                    : OpenVisionLanguageService.T("Recipe.ReviewBundleDryRunProjection.Project.ReviewBundleIntegrityIsOK"));
        }
    }

    internal sealed class OpenVisionRecipeReviewBundleDryRunProjection
    {
        private OpenVisionRecipeReviewBundleDryRunProjection(
            bool succeeded,
            string statusText)
        {
            Succeeded = succeeded;
            StatusText = statusText ?? string.Empty;
        }

        internal bool Succeeded { get; }

        internal string StatusText { get; }

        internal static OpenVisionRecipeReviewBundleDryRunProjection Success(
            string statusText)
        {
            return new OpenVisionRecipeReviewBundleDryRunProjection(
                true,
                statusText);
        }

        internal static OpenVisionRecipeReviewBundleDryRunProjection Failure(
            string statusText)
        {
            return new OpenVisionRecipeReviewBundleDryRunProjection(
                false,
                statusText);
        }
    }
}
