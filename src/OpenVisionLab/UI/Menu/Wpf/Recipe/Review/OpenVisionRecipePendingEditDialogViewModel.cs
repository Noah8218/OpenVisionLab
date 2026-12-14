using System;
using System.Globalization;
using System.Windows.Input;
using OpenVisionLab.Mvvm;

namespace OpenVisionLab
{
    public sealed class OpenVisionRecipePendingEditDialogViewModel : ObservableObject
    {
        private readonly OpenVisionRecipePendingEditRequest request;
        private string errorText = string.Empty;

        private OpenVisionRecipePendingEditDialogViewModel(OpenVisionRecipePendingEditRequest request)
        {
            this.request = request;
            SaveCommand = new RelayCommand(() => Choose(OpenVisionRecipePendingEditDecision.ApplyAndContinue));
            DiscardCommand = new RelayCommand(() => Choose(OpenVisionRecipePendingEditDecision.Discard));
            CancelCommand = new RelayCommand(() => Choose(OpenVisionRecipePendingEditDecision.Cancel));
        }

        public event Action<OpenVisionRecipePendingEditDecision> DecisionRequested = delegate { };

        public ICommand SaveCommand { get; }
        public ICommand DiscardCommand { get; }
        public ICommand CancelCommand { get; }
        public bool ShowLegacyContext => !request.IsWorkbenchCopy && !IsDeleteConfirmation;
        public bool ShowDiscard => !IsDeleteConfirmation;
        public bool IsStepDelete => request.IsStepDelete;
        public bool IsRecipeDelete => request.IsRecipeDelete;
        public bool IsDeleteConfirmation => request.IsStepDelete || request.IsRecipeDelete;
        public bool IsApplyDefault => !request.IsRecipeDelete;
        public bool IsCancelDefault => request.IsRecipeDelete;
        public string ErrorText => errorText;
        public bool HasError => !string.IsNullOrWhiteSpace(errorText);

        private void Choose(OpenVisionRecipePendingEditDecision decision)
        {
            if (decision == OpenVisionRecipePendingEditDecision.ApplyAndContinue && request.IsWorkbenchCopy && request.TrySave?.Invoke() != true)
            {
                errorText = request.SaveError?.Invoke() ?? OpenVisionLanguageService.T("Workbench.Save.Failed");
                OnPropertyChanged(nameof(ErrorText));
                OnPropertyChanged(nameof(HasError));
                return;
            }
            DecisionRequested(decision);
        }

        public string TitleText { get; private set; } = string.Empty;

        public string HeadingText { get; private set; } = string.Empty;

        public string DetailText { get; private set; } = string.Empty;

        public string CurrentContextText { get; private set; } = string.Empty;

        public string TargetContextText { get; private set; } = string.Empty;

        public string ApplyButtonText { get; private set; } = string.Empty;

        public string DiscardButtonText { get; private set; } = string.Empty;

        public string CancelButtonText { get; private set; } = string.Empty;

        internal static OpenVisionRecipePendingEditDialogViewModel Create(
            OpenVisionRecipePendingEditRequest request)
        {
            if (request.IsWorkbenchCopy || request.IsStepDelete || request.IsRecipeDelete)
            {
                bool deleting = request.IsStepDelete || request.IsRecipeDelete;
                string titleKey = request.IsRecipeDelete ? "Workbench.Recipe.DeleteTitle" : deleting ? "Workbench.Menu.DeleteStep" : "Workbench.Pending.Title";
                string bodyKey = request.IsRecipeDelete ? "Workbench.Recipe.DeleteConfirmFormat" : deleting ? "Workbench.Step.DeleteConfirmFormat" : "Workbench.Pending.BodyFormat";
                return new OpenVisionRecipePendingEditDialogViewModel(request)
                {
                    TitleText = OpenVisionLanguageService.T(titleKey),
                    HeadingText = string.Format(CultureInfo.CurrentCulture,
                        OpenVisionLanguageService.T(bodyKey), request.IsStepDelete ? request.StepName : request.RecipeName),
                    DetailText = request.IsRecipeDelete ? OpenVisionLanguageService.T("Workbench.Recipe.DeleteDetail")
                        : deleting ? OpenVisionLanguageService.T("Workbench.Step.DeleteDetail")
                        : string.Format(CultureInfo.CurrentCulture, OpenVisionLanguageService.T("Workbench.Pending.CountFormat"), request.ChangeCount),
                    ApplyButtonText = OpenVisionLanguageService.T(deleting ? "Workbench.Menu.DeleteStep" : "Workbench.Pending.Save"),
                    DiscardButtonText = OpenVisionLanguageService.T("Workbench.Pending.DontSave"),
                    CancelButtonText = OpenVisionLanguageService.T("Workbench.Pending.Cancel")
                };
            }

            string transitionText = ResolveTransitionText(request.Kind);
            string target = string.IsNullOrWhiteSpace(request.TargetName)
                ? OpenVisionLanguageService.T("Recipe.PendingEditDialog.Create.CloseTheCurrentView")
                : request.TargetName.Trim();
            return new OpenVisionRecipePendingEditDialogViewModel(request)
            {
                TitleText = OpenVisionLanguageService.T("Recipe.PendingEditDialog.Create.UnappliedRecipeChanges"),
                HeadingText = OpenVisionLanguageService.T("Recipe.PendingEditDialog.Create.HowShouldTheStepEdit"),
                DetailText = string.Format(
                    CultureInfo.CurrentCulture,
                    OpenVisionLanguageService.T("Recipe.PendingEditDialog.Create.ChooseApplyDiscardOrCancel"),
                    transitionText),
                CurrentContextText = (OpenVisionLanguageService.T("Recipe.BatchRunComparisonRow.BuildReviewText.Current") + " ")
                    + BuildCurrentContext(request),
                TargetContextText = (OpenVisionLanguageService.T("Recipe.PendingEditDialog.Create.ContinueTo") + " ")
                    + target,
                ApplyButtonText = OpenVisionLanguageService.T("Recipe.PendingEditDialog.Create.ApplyAndContinue"),
                DiscardButtonText = OpenVisionLanguageService.T("Recipe.PendingEditDialog.Create.DiscardChanges"),
                CancelButtonText = OpenVisionLanguageService.T("Workbench.Pending.Cancel")
            };
        }

        private static string BuildCurrentContext(OpenVisionRecipePendingEditRequest request)
        {
            string[] parts =
            {
                request.RecipeName?.Trim() ?? string.Empty,
                request.PipelineName?.Trim() ?? string.Empty,
                request.StepName?.Trim() ?? string.Empty
            };
            string value = string.Join(" / ", Array.FindAll(parts, part => !string.IsNullOrWhiteSpace(part)));
            return string.IsNullOrWhiteSpace(value) ? "-" : value;
        }

        private static string ResolveTransitionText(OpenVisionRecipePendingEditTransitionKind kind)
        {
            return kind switch
            {
                OpenVisionRecipePendingEditTransitionKind.Step =>
                    OpenVisionLanguageService.T("Recipe.PendingEditDialog.ResolveTransitionText.MovingToAnotherStep"),
                OpenVisionRecipePendingEditTransitionKind.Pipeline =>
                    OpenVisionLanguageService.T("Recipe.PendingEditDialog.ResolveTransitionText.MovingToAnotherPipeline"),
                OpenVisionRecipePendingEditTransitionKind.Recipe =>
                    OpenVisionLanguageService.T("Recipe.PendingEditDialog.ResolveTransitionText.MovingToAnotherRecipe"),
                _ => OpenVisionLanguageService.T("Recipe.PendingEditDialog.ResolveTransitionText.ClosingRecipeManager")
            };
        }
    }
}
