using System;
using System.Collections.Generic;

namespace OpenVisionLab
{
    internal static class OpenVisionRecipePersistenceStatusPresenter
    {
        public static string CreateCompactText(
            VisionPipelinePersistenceState state)
        {
            if (state == null)
            {
                return string.Empty;
            }

            return state.Kind switch
            {
                VisionPipelinePersistenceStateKind.InvalidFileSubstituted =>
                    OpenVisionLanguageService.T("Recipe.PersistenceStatus.CreateCompactText.SavedPipelineWasDamagedAn"),
                VisionPipelinePersistenceStateKind.LoadFailed =>
                    OpenVisionLanguageService.T("Recipe.PersistenceStatus.CreateCompactText.SavedPipelineCouldNotBe"),
                VisionPipelinePersistenceStateKind.SaveFailed =>
                    OpenVisionLanguageService.T("Recipe.PersistenceStatus.CreateCompactText.PipelineSaveFailedCurrentEdits"),
                VisionPipelinePersistenceStateKind.SaveRecovered =>
                    OpenVisionLanguageService.T("Recipe.PersistenceStatus.CreateCompactText.PipelineSaveRecoveredTheCurrent"),
                VisionPipelinePersistenceStateKind.LifecycleRecoveryRequired =>
                    OpenVisionLanguageService.T("Recipe.PersistenceStatus.CreateCompactText.PipelineLifecycleRecoveryRequiredAn"),
                VisionPipelinePersistenceStateKind.LifecycleRecovered =>
                    OpenVisionLanguageService.T("Recipe.PersistenceStatus.CreateCompactText.PipelineLifecycleRecoveredTheInterrupted"),
                _ => string.Empty
            };
        }

        public static string CreateHelpText(
            VisionPipelinePersistenceState state)
        {
            if (state == null)
            {
                return string.Empty;
            }

            List<string> lines = new List<string>
            {
                CreateCompactText(state),
                (OpenVisionLanguageService.T("Recipe.OperatorDecision.BuildHandoffReportText.Recipe") + " ")
                    + state.RecipeName,
                (OpenVisionLanguageService.T("Recipe.SampleRunSummary.FormatSampleAndPipeline.Pipeline") + " ")
                    + state.PipelineName,
                (OpenVisionLanguageService.T("Recipe.PersistenceStatus.CreateHelpText.SavedPath") + " ")
                    + state.SourcePath
            };

            if (!string.IsNullOrWhiteSpace(state.BackupPath))
            {
                lines.Add(
                    (OpenVisionLanguageService.T("Recipe.PersistenceStatus.CreateHelpText.PreservedPriorFile") + " ")
                    + state.BackupPath);
            }

            if (!string.IsNullOrWhiteSpace(state.ErrorMessage))
            {
                lines.Add(
                    (OpenVisionLanguageService.T("Recipe.PersistenceStatus.CreateHelpText.Cause") + " ")
                    + state.ErrorMessage);
            }

            if (state.IsFailure)
            {
                lines.Add(
                    OpenVisionLanguageService.T("Recipe.PersistenceStatus.CreateHelpText.DoNotUseThisState"));
            }
            else
            {
                lines.Add(
                    OpenVisionLanguageService.T("Recipe.PersistenceStatus.CreateHelpText.ReopenAndVerifyTheSame"));
            }

            return string.Join(Environment.NewLine, lines);
        }

        public static string CreateCompactText(
            RecipeDataPersistenceState state)
        {
            if (state == null)
            {
                return string.Empty;
            }

            return state.Kind switch
            {
                RecipeDataPersistenceStateKind.InvalidFileSubstituted =>
                    OpenVisionLanguageService.T("Recipe.PersistenceStatus.CreateCompactText.SavedRecipeDataWasDamaged"),
                RecipeDataPersistenceStateKind.LoadFailed =>
                    OpenVisionLanguageService.T("Recipe.PersistenceStatus.CreateCompactText.RecipeDataCouldNotBe"),
                RecipeDataPersistenceStateKind.SaveFailed =>
                    OpenVisionLanguageService.T("Recipe.PersistenceStatus.CreateCompactText.RecipeDataSaveFailedCurrent"),
                RecipeDataPersistenceStateKind.SaveRecovered =>
                    OpenVisionLanguageService.T("Recipe.PersistenceStatus.CreateCompactText.RecipeDataSaveRecoveredThe"),
                _ => string.Empty
            };
        }

        public static string CreateHelpText(
            RecipeDataPersistenceState state)
        {
            if (state == null)
            {
                return string.Empty;
            }

            List<string> lines = new List<string>
            {
                CreateCompactText(state),
                (OpenVisionLanguageService.T("Recipe.OperatorDecision.BuildHandoffReportText.Recipe") + " ")
                    + state.RecipeName,
                (OpenVisionLanguageService.T("Recipe.PersistenceStatus.CreateHelpText.RecipeDataPath") + " ")
                    + state.SourcePath
            };

            if (!string.IsNullOrWhiteSpace(state.BackupPath))
            {
                lines.Add(
                    (OpenVisionLanguageService.T("Recipe.PersistenceStatus.CreateHelpText.PreservedPriorFile") + " ")
                    + state.BackupPath);
            }

            if (!string.IsNullOrWhiteSpace(state.ErrorMessage))
            {
                lines.Add(
                    (OpenVisionLanguageService.T("Recipe.PersistenceStatus.CreateHelpText.Cause") + " ")
                    + state.ErrorMessage);
            }

            lines.Add(
                state.IsFailure
                    ? OpenVisionLanguageService.T("Recipe.PersistenceStatus.CreateHelpText.DoNotUseThisState")
                    : OpenVisionLanguageService.T("Recipe.PersistenceStatus.CreateHelpText.ReopenAndVerifyTheSame2"));

            return string.Join(Environment.NewLine, lines);
        }
    }
}
