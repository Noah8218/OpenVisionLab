using Microsoft.Win32;
using OpenVisionLab.Core;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Data;

namespace OpenVisionLab
{
    internal sealed class RecipeDialogAdapter
    {
        private readonly Func<Window> ownerWindowProvider;
        private readonly Queue<OpenVisionRecipePendingEditDecision> pendingRecipeEditDecisionsForTest =
            new Queue<OpenVisionRecipePendingEditDecision>();

        internal RecipeDialogAdapter(Func<Window> ownerWindowProvider)
        {
            this.ownerWindowProvider = ownerWindowProvider ?? throw new ArgumentNullException(nameof(ownerWindowProvider));
        }

        internal Func<string, string, string, bool> QualifiedSnapshotLifecycleConfirmationForTest { get; set; }

        internal Func<string, bool> QualifiedSnapshotEvidenceOpenerForTest { get; set; }

        internal void QueuePendingRecipeEditDecisionForTest(OpenVisionRecipePendingEditDecision decision)
        {
            pendingRecipeEditDecisionsForTest.Enqueue(decision);
        }

        internal OpenVisionRecipePendingEditDecision DecidePendingEdit(
            OpenVisionRecipePendingEditRequest request)
        {
            if (pendingRecipeEditDecisionsForTest.Count > 0)
            {
                return pendingRecipeEditDecisionsForTest.Dequeue();
            }

            OpenVisionRecipePendingEditDialog dialog = new OpenVisionRecipePendingEditDialog(request)
            {
                Owner = ownerWindowProvider()
            };
            if (dialog.Owner != null) { dialog.SetBinding(OpenVisionWorkbenchThemeBehavior.ThemeNameProperty, new Binding { Source = dialog.Owner, Path = new PropertyPath("(0)", OpenVisionWorkbenchThemeBehavior.ThemeNameProperty) }); }
            try { dialog.ShowDialog(); return dialog.Decision; }
            finally { BindingOperations.ClearBinding(dialog, OpenVisionWorkbenchThemeBehavior.ThemeNameProperty); }
        }

        internal bool ConfirmDeleteRecipe(string recipeName)
        {
            return DecidePendingEdit(new OpenVisionRecipePendingEditRequest
            {
                IsRecipeDelete = true,
                RecipeName = recipeName
            }) == OpenVisionRecipePendingEditDecision.ApplyAndContinue;
        }

        internal bool ConfirmQualifiedSnapshotLifecycle(
            string snapshotId,
            string action,
            string reason)
        {
            if (QualifiedSnapshotLifecycleConfirmationForTest != null)
            {
                return QualifiedSnapshotLifecycleConfirmationForTest(
                    snapshotId,
                    action,
                    reason);
            }

            string normalizedAction = string.Equals(
                action,
                "Revoked",
                StringComparison.Ordinal)
                ? "Revoke"
                : "Supersede";
            string message = string.Format(
                System.Globalization.CultureInfo.CurrentCulture,
                OpenVisionLanguageService.T("Shell.Dialog.QualifiedSnapshot.ConfirmFormat"),
                normalizedAction,
                snapshotId,
                reason);
            MessageBoxResult result = MessageBox.Show(
                ownerWindowProvider(),
                message,
                OpenVisionLanguageService.T("Shell.Dialog.QualifiedSnapshot.Title"),
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);
            return result == MessageBoxResult.Yes;
        }

        internal bool OpenQualifiedSnapshotEvidence(string directory)
        {
            if (QualifiedSnapshotEvidenceOpenerForTest != null)
            {
                return QualifiedSnapshotEvidenceOpenerForTest(directory);
            }

            if (string.IsNullOrWhiteSpace(directory)
                || !Directory.Exists(directory))
            {
                return false;
            }

            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = directory,
                    UseShellExecute = true
                });
                return true;
            }
            catch
            {
                return false;
            }
        }

        internal bool ConfirmDeletePipeline(string recipeName, string pipelineName)
        {
            string message = string.Format(
                System.Globalization.CultureInfo.CurrentCulture,
                OpenVisionLanguageService.T("Shell.Dialog.DeletePipeline.ConfirmFormat"),
                recipeName,
                pipelineName);
            MessageBoxResult result = MessageBox.Show(
                ownerWindowProvider(),
                message,
                OpenVisionLanguageService.T("Shell.Dialog.DeletePipeline.Title"),
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);
            return result == MessageBoxResult.Yes;
        }

        internal bool ConfirmDeleteStep(string stepName)
        {
            return DecidePendingEdit(new OpenVisionRecipePendingEditRequest
            {
                IsStepDelete = true,
                StepName = stepName
            }) == OpenVisionRecipePendingEditDecision.ApplyAndContinue;
        }

        internal string SelectImportPipelineXmlPath()
        {
            OpenFileDialog dialog = new OpenFileDialog
            {
                Title = OpenVisionLanguageService.T("Shell.Dialog.OpenPipelineOrReview"),
                Filter = OpenVisionLanguageService.T("Shell.Dialog.Filter.OpenPipelineOrReview"),
                Multiselect = false
            };

            return dialog.ShowDialog(ownerWindowProvider()) == true ? dialog.FileName : string.Empty;
        }

        internal string SelectLocatorEvidencePacketPath()
        {
            OpenFileDialog dialog = new OpenFileDialog
            {
                Title = OpenVisionLanguageService.T("Shell.Dialog.OpenLocatorEvidence"),
                Filter = OpenVisionLanguageService.T("Shell.Dialog.Filter.OpenLocatorEvidence"),
                Multiselect = false
            };

            return dialog.ShowDialog(ownerWindowProvider()) == true ? dialog.FileName : string.Empty;
        }

        internal string SelectLocatorEvidenceReviewDecisionPath()
        {
            OpenFileDialog dialog = new OpenFileDialog
            {
                Title = OpenVisionLanguageService.T("Shell.Dialog.OpenLocatorDecision"),
                Filter = OpenVisionLanguageService.T("Shell.Dialog.Filter.OpenLocatorDecision"),
                Multiselect = false
            };

            return dialog.ShowDialog(ownerWindowProvider()) == true ? dialog.FileName : string.Empty;
        }

        internal string SelectExportPipelineXmlPath(string suggestedFileName)
        {
            SaveFileDialog dialog = new SaveFileDialog
            {
                Title = OpenVisionLanguageService.T("Shell.Dialog.ExportPipeline"),
                Filter = OpenVisionLanguageService.T("Shell.Dialog.Filter.ExportPipeline"),
                FileName = string.IsNullOrWhiteSpace(suggestedFileName) ? "Pipeline.xml" : suggestedFileName,
                AddExtension = true,
                DefaultExt = ".xml",
                OverwritePrompt = true
            };

            return dialog.ShowDialog(ownerWindowProvider()) == true ? dialog.FileName : string.Empty;
        }

        internal string SelectExportRecipeReviewBundlePath(string suggestedFileName)
        {
            SaveFileDialog dialog = new SaveFileDialog
            {
                Title = OpenVisionLanguageService.T("Shell.Dialog.ExportReviewBundle"),
                Filter = OpenVisionLanguageService.T("Shell.Dialog.Filter.ExportReviewBundle"),
                FileName = string.IsNullOrWhiteSpace(suggestedFileName) ? "Pipeline.review.zip" : suggestedFileName,
                AddExtension = true,
                DefaultExt = ".zip",
                OverwritePrompt = true
            };

            return dialog.ShowDialog(ownerWindowProvider()) == true ? dialog.FileName : string.Empty;
        }

        internal IReadOnlyList<string> SelectValidationSetImagePaths(string expected)
        {
            OpenFileDialog dialog = new OpenFileDialog
            {
                Title = string.Format(System.Globalization.CultureInfo.CurrentCulture, OpenVisionLanguageService.T("Shell.Dialog.AddValidationImagesFormat"), expected),
                Filter = OpenVisionLanguageService.T("Shell.Dialog.Filter.ValidationImages"),
                Multiselect = true,
                CheckFileExists = true
            };

            return dialog.ShowDialog(ownerWindowProvider()) == true
                ? dialog.FileNames
                : Array.Empty<string>();
        }

        internal string SelectValidationSetFolderPath(string expected)
        {
            OpenFolderDialog dialog = new OpenFolderDialog
            {
                Title = string.Format(System.Globalization.CultureInfo.CurrentCulture, OpenVisionLanguageService.T("Shell.Dialog.AddValidationFolderFormat"), expected),
                Multiselect = false
            };

            return dialog.ShowDialog(ownerWindowProvider()) == true
                ? dialog.FolderName
                : string.Empty;
        }

        internal string SelectValidationSetReplacementImagePath(string missingPath)
        {
            OpenFileDialog dialog = new OpenFileDialog
            {
                Title = string.Format(System.Globalization.CultureInfo.CurrentCulture, OpenVisionLanguageService.T("Shell.Dialog.ReplaceValidationImageFormat"), Path.GetFileName(missingPath)),
                Filter = OpenVisionLanguageService.T("Shell.Dialog.Filter.ValidationImages"),
                Multiselect = false,
                CheckFileExists = true
            };

            return dialog.ShowDialog(ownerWindowProvider()) == true
                ? dialog.FileName
                : string.Empty;
        }

        internal bool ConfirmDeleteValidationSet(string setName)
        {
            MessageBoxResult result = MessageBox.Show(
                ownerWindowProvider(),
                string.Format(System.Globalization.CultureInfo.CurrentCulture, OpenVisionLanguageService.T("Shell.Dialog.DeleteValidationSet.ConfirmFormat"), setName),
                OpenVisionLanguageService.T("Shell.Dialog.DeleteValidationSet.Title"),
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);
            return result == MessageBoxResult.Yes;
        }

    }
}
