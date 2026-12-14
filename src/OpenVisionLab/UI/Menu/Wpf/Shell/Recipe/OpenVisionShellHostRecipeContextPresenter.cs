using System;
using System.Globalization;
using System.Windows.Controls;

namespace OpenVisionLab
{
    internal sealed class OpenVisionShellHostRecipeContextPresenter
    {
        private readonly TextBlock labelText;
        private readonly TextBlock valueText;
        private readonly Func<OpenVisionRecipeContext> contextProvider;

        public OpenVisionShellHostRecipeContextPresenter(
            TextBlock labelText,
            TextBlock valueText,
            Func<OpenVisionRecipeContext> contextProvider)
        {
            this.labelText = labelText ?? throw new ArgumentNullException(nameof(labelText));
            this.valueText = valueText ?? throw new ArgumentNullException(nameof(valueText));
            this.contextProvider = contextProvider ?? throw new ArgumentNullException(nameof(contextProvider));
        }

        public void Refresh()
        {
            OpenVisionRecipeContext context = contextProvider();
            labelText.Text = OpenVisionLanguageService.T("RecipeContext.Label");
            valueText.Text = FormatScopeText(context);
            valueText.ToolTip = string.Format(
                CultureInfo.CurrentCulture,
                "{0}: {1}\n{2}: {3}\n{4}: {5}\n{6}",
                OpenVisionLanguageService.T("RecipeContext.Recipe"),
                context.Name,
                OpenVisionLanguageService.T("RecipeContext.Pipeline"),
                context.PipelineName,
                OpenVisionLanguageService.T("RecipeContext.ActiveLayer"),
                context.ActiveLayerName,
                OpenVisionLanguageService.T("RecipeContext.ScopeHint"));
        }

        private static string FormatScopeText(OpenVisionRecipeContext context)
        {
            string dirtySuffix = context.IsDirty ? " *" : string.Empty;
            return string.Format(
                CultureInfo.CurrentCulture,
                OpenVisionLanguageService.T("RecipeContext.ScopeFormat"),
                context.PipelineName,
                dirtySuffix);
        }


    }
}
