using System;
using System.Globalization;

namespace OpenVisionLab
{
    internal static class OpenVisionNativeToolPersistenceStatusText
    {
        public static string CreateLoadFailure(
            string toolName,
            string recipeName,
            string errorMessage,
            string backupPath)
        {
            string displayRecipeName = DisplayRecipeName(recipeName);
            string displayError = DisplayError(errorMessage);
            string format;
            object[] arguments;
            if (!string.IsNullOrWhiteSpace(backupPath))
            {
                format = OpenVisionLanguageService.T("VisionTool.Persistence.LoadRecoveredInvalidFormat");
                arguments = new object[]
                {
                    toolName,
                    displayRecipeName,
                    backupPath,
                    displayError
                };
            }
            else
            {
                format = OpenVisionLanguageService.T("VisionTool.Persistence.LoadFailedFormat");
                arguments = new object[]
                {
                    toolName,
                    displayRecipeName,
                    displayError
                };
            }

            return string.Format(
                CultureInfo.CurrentCulture,
                format,
                arguments);
        }

        public static string CreateSaveFailure(
            string toolName,
            string recipeName,
            string errorMessage)
        {
            string format = OpenVisionLanguageService.T("VisionTool.Persistence.SaveFailedFormat");
            return string.Format(
                CultureInfo.CurrentCulture,
                format,
                toolName,
                DisplayRecipeName(recipeName),
                DisplayError(errorMessage));
        }

        public static string CreateSaveRecovered(
            string toolName,
            string recipeName)
        {
            string format = OpenVisionLanguageService.T("VisionTool.Persistence.SaveRecoveredFormat");
            return string.Format(
                CultureInfo.CurrentCulture,
                format,
                toolName,
                DisplayRecipeName(recipeName));
        }

        private static string DisplayRecipeName(string recipeName)
        {
            return string.IsNullOrWhiteSpace(recipeName)
                ? OpenVisionLanguageService.T("VisionTool.Persistence.DefaultRecipe")
                : recipeName;
        }

        private static string DisplayError(string errorMessage)
        {
            return string.IsNullOrWhiteSpace(errorMessage)
                ? OpenVisionLanguageService.T("VisionTool.Persistence.UnknownError")
                : errorMessage;
        }

        private static string LocalizedText(
            string key,
            string fallbackText)
        {
            string value = OpenVisionLanguageService.T(key);
            return string.IsNullOrWhiteSpace(value)
                || string.Equals(value, key, StringComparison.Ordinal)
                ? fallbackText ?? string.Empty
                : value;
        }
    }
}
