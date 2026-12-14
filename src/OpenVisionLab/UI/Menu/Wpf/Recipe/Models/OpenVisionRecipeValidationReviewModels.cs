using OpenVisionLab.Vision2D;
using OpenVisionLab.Vision2D.Pipeline;
using OpenVisionLab.Vision2D.Property;
using OpenVisionLab.Mvvm;
using OpenVisionLab.Vision._1._Tools.OpenCV;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using System.Xml;
using System.Xml.Linq;
using System.Xml.Serialization;
using static OpenVisionLab.DEFINE;

namespace OpenVisionLab
{
    public sealed class OpenVisionRecipeValidationSuiteScopeOption
    {
        public const string SelectedSampleKey = "SelectedSample";
        public const string LocalValidationSetKey = "LocalValidationSet";
        public const string GoodBadPairKey = "GoodBadPair";
        public const string CatalogKey = "Catalog";

        private OpenVisionRecipeValidationSuiteScopeOption(string key, string displayText, string detailText)
        {
            Key = key ?? string.Empty;
            DisplayText = displayText ?? string.Empty;
            DetailText = detailText ?? string.Empty;
        }

        public string Key { get; }

        public string DisplayText { get; }

        public string DetailText { get; }

        public static IReadOnlyList<OpenVisionRecipeValidationSuiteScopeOption> CreateDefaults()
        {
            return new[]
            {
                new OpenVisionRecipeValidationSuiteScopeOption(
                    SelectedSampleKey,
                    OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.GuidedSetupSelectedSampleLabelText.SelectedSample"),
                    OpenVisionLanguageService.T("Recipe.ValidationSuiteScopeOption.CreateDefaults.RunTheSelectedSampleAnd")),
                new OpenVisionRecipeValidationSuiteScopeOption(
                    LocalValidationSetKey,
                    OpenVisionLanguageService.T("Recipe.ValidationSuiteScopeOption.CreateDefaults.LocalSet"),
                    OpenVisionLanguageService.T("Recipe.ValidationSuiteScopeOption.CreateDefaults.ExplicitlyRunTheRecipeLocal")),
                new OpenVisionRecipeValidationSuiteScopeOption(
                    GoodBadPairKey,
                    "Good/Bad",
                    OpenVisionLanguageService.T("Recipe.ValidationSuiteScopeOption.CreateDefaults.RunGoodBadSamplesFrom")),
                new OpenVisionRecipeValidationSuiteScopeOption(
                    CatalogKey,
                    OpenVisionLanguageService.T("AiRecipe.Catalog"),
                    OpenVisionLanguageService.T("Recipe.ValidationSuiteScopeOption.CreateDefaults.RunTheFullProductCatalog"))
            };
        }
    }

    public sealed class OpenVisionRecipeDependencyReviewRow
    {
        public OpenVisionRecipeDependencyReviewRow(
            string status,
            string stepName,
            string parameterName,
            string path,
            string action)
        {
            Status = string.IsNullOrWhiteSpace(status) ? "-" : status;
            StepName = string.IsNullOrWhiteSpace(stepName) ? "-" : stepName;
            ParameterName = string.IsNullOrWhiteSpace(parameterName) ? "-" : parameterName;
            Path = string.IsNullOrWhiteSpace(path) ? "-" : path;
            Action = string.IsNullOrWhiteSpace(action) ? "-" : action;
        }

        public string Status { get; }

        public string StepName { get; }

        public string ParameterName { get; }

        public string Path { get; }

        public string Action { get; }
    }

    public sealed class OpenVisionRecipeBranchOutputComparisonRow
    {
        public OpenVisionRecipeBranchOutputComparisonRow(
            string status,
            string stepName,
            string route,
            string action)
        {
            Status = string.IsNullOrWhiteSpace(status) ? "-" : status;
            StepName = string.IsNullOrWhiteSpace(stepName) ? "-" : stepName;
            Route = string.IsNullOrWhiteSpace(route) ? "-" : route;
            Action = string.IsNullOrWhiteSpace(action) ? "-" : action;
        }

        public string Status { get; }

        public string StepName { get; }

        public string Route { get; }

        public string Action { get; }
    }

    public sealed class OpenVisionRecipeManagerSummary
    {
        public static OpenVisionRecipeManagerSummary Empty { get; } = new OpenVisionRecipeManagerSummary(
            string.Empty,
            string.Empty,
            string.Empty,
            0,
            0,
            false,
            string.Empty,
            string.Empty,
            Array.Empty<OpenVisionRecipePipelineStepPreview>());

        public OpenVisionRecipeManagerSummary(
            string recipeName,
            string activePipelineName,
            string previewPipelineName,
            int pipelineCount,
            int stepCount,
            bool xmlValid,
            string detailText,
            string llmXmlValidationReport,
            IReadOnlyList<OpenVisionRecipePipelineStepPreview> pipelinePreviewSteps)
        {
            RecipeName = recipeName ?? string.Empty;
            ActivePipelineName = activePipelineName ?? string.Empty;
            PreviewPipelineName = previewPipelineName ?? string.Empty;
            PipelineCount = pipelineCount;
            StepCount = stepCount;
            XmlValid = xmlValid;
            DetailText = detailText ?? string.Empty;
            LlmXmlValidationReport = llmXmlValidationReport ?? string.Empty;
            LlmXmlValidationIssues = OpenVisionRecipeValidationIssue.CreateRows(LlmXmlValidationReport, XmlValid);
            PipelinePreviewSteps = pipelinePreviewSteps ?? Array.Empty<OpenVisionRecipePipelineStepPreview>();
        }

        public string RecipeName { get; }

        public string ActivePipelineName { get; }

        public string PreviewPipelineName { get; }

        public int PipelineCount { get; }

        public int StepCount { get; }

        public bool XmlValid { get; }

        public string DetailText { get; }

        public string LlmXmlValidationReport { get; }

        public IReadOnlyList<OpenVisionRecipeValidationIssue> LlmXmlValidationIssues { get; }

        public IReadOnlyList<OpenVisionRecipePipelineStepPreview> PipelinePreviewSteps { get; }

        public string HeaderText =>
            (OpenVisionLanguageService.T("Recipe.ManagerSummary.HeaderText.SelectedRecipe") + " ")
            + (string.IsNullOrWhiteSpace(RecipeName) ? "-" : RecipeName);

        public string ActivePipelineDisplay =>
            (OpenVisionLanguageService.T("Recipe.ManagerSummary.ActivePipelineDisplay.Active") + " ")
            + (string.IsNullOrWhiteSpace(ActivePipelineName) ? "-" : ActivePipelineName);

        public string PipelineCountDisplay =>
            (OpenVisionLanguageService.T("Recipe.ManagerSummary.PipelineCountDisplay.Pipelines") + " ")
            + PipelineCount.ToString(CultureInfo.InvariantCulture);

        public string StepCountDisplay =>
            (OpenVisionLanguageService.T("Recipe.ManagerSummary.StepCountDisplay.Steps") + " ")
            + StepCount.ToString(CultureInfo.InvariantCulture);

        public string XmlStatusDisplay => XmlValid ? "XML OK" : "XML NG";

        public string PipelinePreviewStepListDisplay =>
            OpenVisionLanguageService.T("Recipe.ManagerSummary.PipelinePreviewStepListDisplay.PipelinePreviewStepList")
            + PipelinePreviewSteps.Count.ToString(CultureInfo.InvariantCulture)
            + ")";

        public string OperatorReviewText
        {
            get
            {
                if (!XmlValid)
                {
                    return OpenVisionLanguageService.T("Recipe.ManagerSummary.OperatorReviewText.XMLNeedsReviewBeforeRun");
                }

                if (StepCount <= 0)
                {
                    return OpenVisionLanguageService.T("Recipe.ManagerSummary.OperatorReviewText.AddAPipelineStepBefore");
                }

                if (!string.Equals(ActivePipelineName, PreviewPipelineName, StringComparison.OrdinalIgnoreCase))
                {
                    return OpenVisionLanguageService.T("Recipe.ManagerSummary.OperatorReviewText.ActivateThisPipelineOrChoose");
                }

                return OpenVisionLanguageService.T("Recipe.ManagerSummary.OperatorReviewText.ReviewReadyRunWithA");
            }
        }

        public string OperatorReviewChecklistText
        {
            get
            {
                if (!XmlValid)
                {
                    return string.Join(
                        Environment.NewLine,
                        OpenVisionLanguageService.T("Recipe.ManagerSummary.OperatorReviewChecklistText.ReviewErrorsInTheLLM"),
                        OpenVisionLanguageService.T("Recipe.ManagerSummary.OperatorReviewChecklistText.FixXMLPathsLayersToolType"),
                        OpenVisionLanguageService.T("Recipe.ManagerSummary.OperatorReviewChecklistText.ContinueToSampleCheckAfter"));
                }

                if (StepCount <= 0)
                {
                    return string.Join(
                        Environment.NewLine,
                        OpenVisionLanguageService.T("Recipe.ManagerSummary.OperatorReviewChecklistText.AddPipelineStepsOrDuplicate"),
                        OpenVisionLanguageService.T("Recipe.ManagerSummary.OperatorReviewChecklistText.CheckInputOutputLayerRoutes"),
                        OpenVisionLanguageService.T("Recipe.ManagerSummary.OperatorReviewChecklistText.RunSampleCheckToVerify"));
                }

                if (!string.Equals(ActivePipelineName, PreviewPipelineName, StringComparison.OrdinalIgnoreCase))
                {
                    return string.Join(
                        Environment.NewLine,
                        OpenVisionLanguageService.T("Recipe.ManagerSummary.OperatorReviewChecklistText.ActivateTheSelectedPipelineOr"),
                        OpenVisionLanguageService.T("Recipe.ManagerSummary.OperatorReviewChecklistText.RunSampleCheckAgainstThe"),
                        OpenVisionLanguageService.T("Recipe.ManagerSummary.OperatorReviewChecklistText.CompareResultLayersAndAcceptance"));
                }

                return string.Join(
                    Environment.NewLine,
                    OpenVisionLanguageService.T("Recipe.ManagerSummary.OperatorReviewChecklistText.RunCheckToInspectSelected"),
                    OpenVisionLanguageService.T("Recipe.ManagerSummary.OperatorReviewChecklistText.RunPairCheckToVerify"),
                    OpenVisionLanguageService.T("Recipe.ManagerSummary.OperatorReviewChecklistText.OnFailureTuneTheMatching"));
            }
        }
    }

    public sealed class OpenVisionRecipeValidationIssue
    {
        private OpenVisionRecipeValidationIssue(
            string severity,
            string location,
            string explanation,
            string action)
        {
            Severity = severity ?? string.Empty;
            Location = location ?? string.Empty;
            Explanation = explanation ?? string.Empty;
            Action = action ?? string.Empty;
        }

        public string Severity { get; }

        public string Location { get; }

        public string Explanation { get; }

        public string Action { get; }

        internal static IReadOnlyList<OpenVisionRecipeValidationIssue> CreateRows(string report, bool xmlValid)
        {
            List<OpenVisionRecipeValidationIssue> rows = new List<OpenVisionRecipeValidationIssue>();
            foreach (string line in SplitLines(report))
            {
                string trimmed = line.Trim();
                if (TryStripPrefix(trimmed, "오류: ", "Error: ", out string error))
                {
                    rows.Add(new OpenVisionRecipeValidationIssue(
                        OpenVisionLanguageService.T("Workbench.History.Error"),
                        OpenVisionLanguageService.T("Recipe.ValidationIssue.CreateRows.XMLRoute"),
                        error,
                        OpenVisionLanguageService.T("Recipe.ValidationIssue.CreateRows.FixToolTypeLayerAndParameters")));
                    continue;
                }

                if (TryStripPrefix(trimmed, "경고: ", "Warning: ", out string warning))
                {
                    rows.Add(new OpenVisionRecipeValidationIssue(
                        OpenVisionLanguageService.T("Recipe.ValidationIssue.CreateRows.Warning"),
                        OpenVisionLanguageService.T("Recipe.ValidationIssue.CreateRows.XMLRecipe"),
                        warning,
                        OpenVisionLanguageService.T("Recipe.ValidationIssue.CreateRows.CheckThatNamesBranchesAnd")));
                    continue;
                }

                if (trimmed.IndexOf("XML load:", StringComparison.OrdinalIgnoreCase) >= 0
                    && trimmed.IndexOf("OK", StringComparison.OrdinalIgnoreCase) < 0)
                {
                    rows.Add(new OpenVisionRecipeValidationIssue(
                        OpenVisionLanguageService.T("Workbench.History.Error"),
                        OpenVisionLanguageService.T("Recipe.ValidationIssue.CreateRows.XMLLoad"),
                        trimmed,
                        OpenVisionLanguageService.T("Recipe.ValidationIssue.CreateRows.RegenerateOrImportAValid")));
                }
            }

            if (rows.Count == 0)
            {
                rows.Add(new OpenVisionRecipeValidationIssue(
                    xmlValid ? "OK" : OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.PipelineReviewTabText.Review"),
                    OpenVisionLanguageService.T("Recipe.ValidationIssue.CreateRows.ValidationSummary"),
                    xmlValid
                        ? OpenVisionLanguageService.T("Recipe.ValidationIssue.CreateRows.LLMXMLStructureAndRoute")
                        : OpenVisionLanguageService.T("Recipe.ValidationIssue.CreateRows.ReviewTheValidationReport"),
                    xmlValid
                        ? OpenVisionLanguageService.T("Recipe.ValidationIssue.CreateRows.ContinueToSampleCheckOr")
                        : OpenVisionLanguageService.T("Recipe.ValidationIssue.CreateRows.ReviewErrorWarningLinesThen")));
            }

            return rows.Take(6).ToArray();
        }

        private static IEnumerable<string> SplitLines(string report)
        {
            return (report ?? string.Empty)
                .Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);
        }

        private static bool TryStripPrefix(string value, string koreanPrefix, string englishPrefix, out string stripped)
        {
            stripped = string.Empty;
            if (value.StartsWith(koreanPrefix, StringComparison.Ordinal))
            {
                stripped = value.Substring(koreanPrefix.Length).Trim();
                return true;
            }

            if (value.StartsWith(englishPrefix, StringComparison.OrdinalIgnoreCase))
            {
                stripped = value.Substring(englishPrefix.Length).Trim();
                return true;
            }

            return false;
        }
    }

    public sealed class OpenVisionRecipePipelineOption
    {
        private OpenVisionRecipePipelineOption(
            string pipelineName,
            bool isActive,
            int stepCount,
            bool xmlValid,
            bool routeValid,
            string statusText,
            VisionPipelinePersistenceState persistenceState)
        {
            PipelineName = pipelineName ?? string.Empty;
            IsActive = isActive;
            StepCount = stepCount;
            XmlValid = xmlValid;
            RouteValid = routeValid;
            StatusText = statusText ?? string.Empty;
            HasPersistenceStatus = persistenceState != null;
            HasPersistenceFailure =
                persistenceState?.IsFailure == true;
            PersistenceStatusText =
                OpenVisionRecipePersistenceStatusPresenter
                    .CreateCompactText(persistenceState);
            PersistenceHelpText =
                OpenVisionRecipePersistenceStatusPresenter
                    .CreateHelpText(persistenceState);
        }

        public string PipelineName { get; }

        public bool IsActive { get; }

        public int StepCount { get; }

        public bool XmlValid { get; }

        public bool RouteValid { get; }

        public string StatusText { get; }

        public bool HasPersistenceStatus { get; }

        public bool HasPersistenceFailure { get; }

        public string PersistenceStatusText { get; }

        public string PersistenceHelpText { get; }

        public string DisplayText =>
            (IsActive ? (OpenVisionLanguageService.T("Recipe.PipelineOption.DisplayText.ACTIVE") + " ") : string.Empty)
            + PipelineName;

        public string DetailText =>
            StepCount.ToString(CultureInfo.InvariantCulture)
            + (OpenVisionLanguageService.T("Recipe.PipelineOption.DetailText.StepS") + " ")
            + StatusText;

        internal static OpenVisionRecipePipelineOption Create(
            string recipeName,
            string pipelineName,
            string activePipelineName)
        {
            string name = string.IsNullOrWhiteSpace(pipelineName) ? "Pipeline" : pipelineName.Trim();
            string path = RecipeWorkspaceService.GetVisionPipelinePath(recipeName, name);
            bool isActive = string.Equals(name, activePipelineName, StringComparison.OrdinalIgnoreCase);
            VisionPipelineStorage.TryGetPersistenceState(
                recipeName,
                name,
                out VisionPipelinePersistenceState persistenceState);
            if (!VisionPipelineStorage.TryLoadFromFile(path, out VisionPipeline pipeline, out string message))
            {
                string loadStatus = persistenceState?.IsFailure == true
                    ? OpenVisionLanguageService.T("Recipe.PipelineOption.Create.StorageRestorationReviewRequired")
                    : "XML NG - " + message;
                return new OpenVisionRecipePipelineOption(
                    name,
                    isActive,
                    0,
                    false,
                    false,
                    loadStatus,
                    persistenceState);
            }

            VisionPipelineValidationResult validation = VisionPipelineValidator.Validate(pipeline, new[] { "Main" });
            if (persistenceState?.IsFailure == true)
            {
                return new OpenVisionRecipePipelineOption(
                    name,
                    isActive,
                    pipeline?.Steps?.Count ?? 0,
                    false,
                    false,
                    OpenVisionLanguageService.T("Recipe.PipelineOption.Create.StorageRestorationReviewRequired"),
                    persistenceState);
            }

            string status = validation.Success
                ? OpenVisionLanguageService.T("Recipe.PipelineOption.Create.XMLOKRouteOK")
                : (OpenVisionLanguageService.T("Recipe.PipelineOption.Create.XMLOKRouteNG") + " ") + validation.Errors.Count.ToString(CultureInfo.InvariantCulture);
            return new OpenVisionRecipePipelineOption(
                name,
                isActive,
                pipeline?.Steps?.Count ?? 0,
                true,
                validation.Success,
                status,
                persistenceState);
        }
    }

    public sealed class OpenVisionRecipeLayerCard
    {
        public OpenVisionRecipeLayerCard(string layerName, string statusText, BitmapSource thumbnail, bool canNavigate)
        {
            LayerName = string.IsNullOrWhiteSpace(layerName) ? "-" : layerName.Trim();
            StatusText = string.IsNullOrWhiteSpace(statusText) ? "-" : statusText.Trim();
            Thumbnail = thumbnail;
            CanNavigate = canNavigate;
        }

        public string LayerName { get; }

        public string StatusText { get; }

        public BitmapSource Thumbnail { get; }

        public bool CanNavigate { get; }

        public bool HasThumbnail => Thumbnail != null;

        public static OpenVisionRecipeLayerCard CreateMissing(string layerName)
        {
            return new OpenVisionRecipeLayerCard(
                layerName,
                OpenVisionLanguageService.T("Recipe.LayerCard.CreateMissing.LayerMissing"),
                null,
                false);
        }
    }

    public sealed class OpenVisionRecipePipelineStepPreview
    {
        internal OpenVisionRecipePipelineStepPreview(
            int index,
            VisionPipelineStep step,
            Func<string, OpenVisionRecipeLayerCard> layerCardProvider)
        {
            Index = index;
            Name = string.IsNullOrWhiteSpace(step?.Name) ? "Step " + index.ToString(CultureInfo.InvariantCulture) : step.Name.Trim();
            ToolType = string.IsNullOrWhiteSpace(step?.ToolType) ? "-" : step.ToolType.Trim();
            InputLayer = string.IsNullOrWhiteSpace(step?.InputLayer) ? "-" : step.InputLayer.Trim();
            OutputLayer = string.IsNullOrWhiteSpace(step?.OutputLayer) ? "-" : step.OutputLayer.Trim();
            SourceLayers = ResolveListParameter(step, "SourceLayers");
            SourceSteps = ResolveListParameter(step, "SourceSteps");
            InputLayerCard = CreateLayerCard(layerCardProvider, InputLayer);
            OutputLayerCard = CreateLayerCard(layerCardProvider, OutputLayer);
            ParameterCount = step?.Parameters?.Count ?? 0;
            IsEnabled = step?.Enabled ?? false;
            AcceptanceText = ResolveAcceptanceText(step);
            RouteText = (OpenVisionLanguageService.T("Recipe.PipelineStepPreview.Initialize.Layers") + " ") + Shorten(InputLayer, 34) + " -> " + Shorten(OutputLayer, 34);
            LayerRouteText = InputLayer + " -> " + OutputLayer;
            TableRouteText = Shorten(InputLayer, 8) + " -> " + Shorten(OutputLayer, 12);
            AcceptanceDetailText = ResolveAcceptanceDetailText(step);
            TableAcceptanceText = ResolveTableAcceptanceText(step);
            ParameterPreviewText = BuildParameterPreviewText(step);
            FullParameterText = BuildFullParameterText(step);
            FullParameterTextWithUnits = BuildFullParameterTextWithUnits(step);
            RoiMetadataText = BuildRoiMetadataText(step);
            TemplateMetadataText = BuildTemplateMetadataText(step);
            EditorActionText = BuildEditorActionText(ToolType);
        }

        public int Index { get; }

        public string Name { get; }

        public string ToolType { get; }

        public string InputLayer { get; }

        public string OutputLayer { get; }

        public IReadOnlyList<string> SourceLayers { get; }

        public IReadOnlyList<string> SourceSteps { get; }

        public OpenVisionRecipeLayerCard InputLayerCard { get; }

        public OpenVisionRecipeLayerCard OutputLayerCard { get; }

        public int ParameterCount { get; }

        public bool IsEnabled { get; }

        public string AcceptanceText { get; }

        public string RouteText { get; }

        public string LayerRouteText { get; }

        public string TableRouteText { get; }

        public string AcceptanceDetailText { get; }

        public string TableAcceptanceText { get; }

        public string ParameterPreviewText { get; }

        public string FullParameterText { get; }

        public string FullParameterTextWithUnits { get; }

        public string RoiMetadataText { get; }

        public string TemplateMetadataText { get; }

        public string EditorActionText { get; }

        // 사용 중인 단계에는 표시를 붙이지 않고, 사용 안 함인 단계만 표시합니다. 단계 이름과 툴 이름이 같으면 툴 이름은 생략합니다.
        public string DisplayText
        {
            get
            {
                string tool = OpenVisionShellCommandCatalog.ToolTypeDisplayName(ToolType);
                string name = OpenVisionWorkbenchStepViewModel.DisplayName(Name, ToolType);
                return Index.ToString(CultureInfo.InvariantCulture) + ". "
                    + (IsEnabled ? string.Empty : (OpenVisionLanguageService.T("Recipe.PipelineStepPreview.DisplayText.Disabled") + " "))
                    + Shorten(name, 42)
                    + (string.Equals(name.Trim(), tool, StringComparison.OrdinalIgnoreCase) ? string.Empty : " / " + tool);
            }
        }

        public string DetailText =>
            Shorten(InputLayer, 32)
            + " -> "
            + Shorten(OutputLayer, 32)
            + (OpenVisionLanguageService.T("Recipe.PipelineStepPreview.DetailText.Params") + " ")
            + ParameterCount.ToString(CultureInfo.InvariantCulture)
            + AcceptanceText;

        public string FullDetailText =>
            InputLayer
            + " -> "
            + OutputLayer
            + (OpenVisionLanguageService.T("Recipe.PipelineStepPreview.DetailText.Params") + " ")
            + ParameterCount.ToString(CultureInfo.InvariantCulture)
            + AcceptanceText;

        private static OpenVisionRecipeLayerCard CreateLayerCard(
            Func<string, OpenVisionRecipeLayerCard> layerCardProvider,
            string layerName)
        {
            if (layerCardProvider == null)
            {
                return OpenVisionRecipeLayerCard.CreateMissing(layerName);
            }

            return layerCardProvider(layerName) ?? OpenVisionRecipeLayerCard.CreateMissing(layerName);
        }

        private static IReadOnlyList<string> ResolveListParameter(VisionPipelineStep step, string key)
        {
            if (step?.Parameters == null || string.IsNullOrWhiteSpace(key))
            {
                return Array.Empty<string>();
            }

            string value = step.Parameters
                .Where(item => string.Equals(item.Key, key, StringComparison.OrdinalIgnoreCase))
                .Select(item => item.Value)
                .FirstOrDefault();
            if (string.IsNullOrWhiteSpace(value))
            {
                return Array.Empty<string>();
            }

            return value
                .Split(new[] { ';', ',', '|', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(item => item.Trim())
                .Where(item => !string.IsNullOrWhiteSpace(item))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        private static string Shorten(string value, int maxLength)
        {
            if (string.IsNullOrWhiteSpace(value) || value.Length <= maxLength)
            {
                return string.IsNullOrWhiteSpace(value) ? "-" : value;
            }

            return value.Substring(0, Math.Max(1, maxLength - 3)) + "...";
        }

        private static string ResolveAcceptanceText(VisionPipelineStep step)
        {
            if (step == null || !step.UseAcceptance)
            {
                return string.Empty;
            }

            string metric = string.IsNullOrWhiteSpace(step.AcceptanceMetricName) ? "result" : step.AcceptanceMetricName.Trim();
            List<string> gates = new List<string>();
            if (step.UseAcceptanceMetricMinimum)
            {
                gates.Add(">=" + step.AcceptanceMetricMinimum.ToString("0.###", CultureInfo.InvariantCulture));
            }

            if (step.UseAcceptanceMetricMaximum)
            {
                gates.Add("<=" + step.AcceptanceMetricMaximum.ToString("0.###", CultureInfo.InvariantCulture));
            }

            return gates.Count == 0
                ? (OpenVisionLanguageService.T("Recipe.PipelineStepPreview.ResolveAcceptanceText.Accept") + " ") + metric
                : (OpenVisionLanguageService.T("Recipe.PipelineStepPreview.ResolveAcceptanceText.Accept") + " ") + metric + " " + string.Join(" ", gates);
        }

        private static string ResolveTableAcceptanceText(VisionPipelineStep step)
        {
            if (step == null || !step.UseAcceptance)
            {
                return "-";
            }

            string metric = string.IsNullOrWhiteSpace(step.AcceptanceMetricName) ? "result" : step.AcceptanceMetricName.Trim();
            List<string> gates = new List<string>();
            if (step.UseAcceptanceMetricMinimum)
            {
                gates.Add(">=" + step.AcceptanceMetricMinimum.ToString("0.###", CultureInfo.InvariantCulture));
            }

            if (step.UseAcceptanceMetricMaximum)
            {
                gates.Add("<=" + step.AcceptanceMetricMaximum.ToString("0.###", CultureInfo.InvariantCulture));
            }

            return gates.Count == 0
                ? Shorten(metric, 12)
                : Shorten(metric, 12) + Environment.NewLine + string.Join(" ", gates);
        }

        private static string ResolveAcceptanceDetailText(VisionPipelineStep step)
        {
            if (step == null || !step.UseAcceptance)
            {
                return OpenVisionLanguageService.T("Recipe.PipelineStepPreview.ResolveAcceptanceDetailText.NoAcceptanceGate");
            }

            string metric = string.IsNullOrWhiteSpace(step.AcceptanceMetricName) ? "result" : step.AcceptanceMetricName.Trim();
            List<string> gates = new List<string>();
            if (step.UseAcceptanceMetricMinimum)
            {
                gates.Add(">=" + step.AcceptanceMetricMinimum.ToString("0.###", CultureInfo.InvariantCulture));
            }

            if (step.UseAcceptanceMetricMaximum)
            {
                gates.Add("<=" + step.AcceptanceMetricMaximum.ToString("0.###", CultureInfo.InvariantCulture));
            }

            return gates.Count == 0
                ? metric
                : metric + Environment.NewLine + string.Join(" ", gates);
        }

        private static string BuildParameterPreviewText(VisionPipelineStep step)
        {
            if (step?.Parameters == null || step.Parameters.Count == 0)
            {
                return OpenVisionLanguageService.T("Recipe.PipelineStepPreview.BuildParameterPreviewText.ParamsNone");
            }

            List<string> pairs = step.Parameters
                .OrderBy(parameter => parameter.Key, StringComparer.OrdinalIgnoreCase)
                .Take(4)
                .Select(parameter => parameter.Key + "=" + Shorten(parameter.Value, 18))
                .ToList();
            int remaining = Math.Max(0, step.Parameters.Count - pairs.Count);
            string suffix = remaining > 0 ? " +" + remaining.ToString(CultureInfo.InvariantCulture) : string.Empty;
            return (OpenVisionLanguageService.T("Recipe.PipelineStepPreview.BuildParameterPreviewText.Params") + " ") + string.Join(", ", pairs) + suffix;
        }

        private static string BuildFullParameterText(VisionPipelineStep step)
        {
            if (step?.Parameters == null || step.Parameters.Count == 0)
            {
                return OpenVisionLanguageService.T("Recipe.PipelineStepPreview.BuildFullParameterText.NoParameters");
            }

            return string.Join(
                Environment.NewLine,
                step.Parameters
                    .OrderBy(parameter => parameter.Key, StringComparer.OrdinalIgnoreCase)
                    .Select(parameter => parameter.Key + " = " + (parameter.Value ?? string.Empty)));
        }

        private static string BuildFullParameterTextWithUnits(VisionPipelineStep step)
        {
            if (step?.Parameters == null || step.Parameters.Count == 0)
            {
                return OpenVisionLanguageService.T("Recipe.PipelineStepPreview.BuildFullParameterText.NoParameters");
            }

            return string.Join(
                Environment.NewLine,
                step.Parameters
                    .OrderBy(parameter => parameter.Key, StringComparer.OrdinalIgnoreCase)
                    .Select(parameter =>
                    {
                        string unit = VisionToolParameterGuideCatalog.ResolveUnitForSavedParameter(parameter.Key);
                        return parameter.Key + " = " + (parameter.Value ?? string.Empty)
                            + (string.IsNullOrWhiteSpace(unit) ? string.Empty : " " + unit);
                    }));
        }

        private static string BuildRoiMetadataText(VisionPipelineStep step)
        {
            IDictionary<string, string> parameters = step?.Parameters;
            if (parameters == null || parameters.Count == 0)
            {
                return OpenVisionLanguageService.T("Recipe.PipelineStepPreview.BuildRoiMetadataText.ROINoParameters");
            }

            bool useRoi = GetBoolParameter(parameters, "USE_ROI");
            bool useMultiRoi = GetBoolParameter(parameters, "USE_MULTI_ROI");
            bool showSingleRoi = !parameters.ContainsKey("USE_ROI") || useRoi;
            bool showMultiRoi = !parameters.ContainsKey("USE_MULTI_ROI") || useMultiRoi;
            string roi = useMultiRoi ? GetParameter(parameters, "CvROIS")
                : showSingleRoi ? GetParameter(parameters, "CvROI") : string.Empty;
            if (string.IsNullOrWhiteSpace(roi))
            {
                roi = string.Join(
                    " | ",
                    parameters
                        .Where(parameter => parameter.Key?.IndexOf("ROI", StringComparison.OrdinalIgnoreCase) >= 0)
                        .Where(parameter => !string.IsNullOrWhiteSpace(parameter.Key)
                            && !parameter.Key.StartsWith("USE_", StringComparison.OrdinalIgnoreCase)
                            && (showSingleRoi || !string.Equals(parameter.Key, "CvROI", StringComparison.OrdinalIgnoreCase))
                            && (showMultiRoi || !string.Equals(parameter.Key, "CvROIS", StringComparison.OrdinalIgnoreCase)))
                        .OrderBy(parameter => parameter.Key, StringComparer.OrdinalIgnoreCase)
                        .Take(3)
                        .Select(parameter => parameter.Key + "=" + parameter.Value));
            }

            if (string.IsNullOrWhiteSpace(roi))
            {
                return useRoi || useMultiRoi
                    ? OpenVisionLanguageService.T("Recipe.PipelineStepPreview.BuildRoiMetadataText.ROIEnabledNoRegionValue")
                    : OpenVisionLanguageService.T("Recipe.PipelineStepPreview.BuildRoiMetadataText.ROIFullImage");
            }

            string prefix = useMultiRoi
                ? (OpenVisionLanguageService.T("Recipe.PipelineStepPreview.BuildRoiMetadataText.ROIMulti") + " ")
                : (OpenVisionLanguageService.T("Recipe.PipelineStepPreview.BuildRoiMetadataText.ROI") + " ");
            return prefix + Shorten(roi, 72);
        }

        private static string BuildTemplateMetadataText(VisionPipelineStep step)
        {
            IDictionary<string, string> parameters = step?.Parameters;
            if (parameters == null || parameters.Count == 0)
            {
                return OpenVisionLanguageService.T("Recipe.PipelineStepPreview.BuildTemplateMetadataText.TemplateNoParameters");
            }

            string templatePath = GetFirstParameter(parameters, "TemplatePath", "PATTERN_PATH", "PatternPath");
            if (string.IsNullOrWhiteSpace(templatePath))
            {
                return OpenVisionLanguageService.T("Recipe.PipelineStepPreview.BuildTemplateMetadataText.TemplateNone");
            }

            List<string> parts = new List<string>
            {
                "Template: " + Shorten(Path.GetFileName(templatePath.Trim()), 42)
            };
            string score = GetParameter(parameters, "SCORE_MIN");
            if (!string.IsNullOrWhiteSpace(score))
            {
                parts.Add("score >= " + score.Trim());
            }

            string count = GetParameter(parameters, "NUM_MATCH");
            if (!string.IsNullOrWhiteSpace(count))
            {
                parts.Add("count " + count.Trim());
            }

            return string.Join(" | ", parts);
        }

        private static string BuildEditorActionText(string toolType)
        {
            string name = string.IsNullOrWhiteSpace(toolType) ? "Tool" : toolType.Trim();
            return (OpenVisionLanguageService.T("Recipe.PipelineStepPreview.BuildEditorActionText.OpenTool") + " ") + name;
        }

        private static bool GetBoolParameter(IDictionary<string, string> parameters, string key)
        {
            string value = GetParameter(parameters, key);
            return bool.TryParse(value, out bool parsed) && parsed;
        }

        private static string GetFirstParameter(IDictionary<string, string> parameters, params string[] keys)
        {
            foreach (string key in keys ?? Array.Empty<string>())
            {
                string value = GetParameter(parameters, key);
                if (!string.IsNullOrWhiteSpace(value))
                {
                    return value;
                }
            }

            return string.Empty;
        }

        private static string GetParameter(IDictionary<string, string> parameters, string key)
        {
            if (parameters == null || string.IsNullOrWhiteSpace(key))
            {
                return string.Empty;
            }

            return parameters.TryGetValue(key, out string value) ? value ?? string.Empty : string.Empty;
        }
    }

    public sealed class OpenVisionRecipeOperatorValidationRow
    {
        private OpenVisionRecipeOperatorValidationRow(
            string itemText,
            string stateText,
            string evidenceText,
            string nextActionText)
        {
            ItemText = string.IsNullOrWhiteSpace(itemText) ? "-" : itemText.Trim();
            StateText = string.IsNullOrWhiteSpace(stateText) ? "WAIT" : stateText.Trim().ToUpperInvariant();
            EvidenceText = string.IsNullOrWhiteSpace(evidenceText) ? "-" : evidenceText.Trim();
            NextActionText = string.IsNullOrWhiteSpace(nextActionText) ? "-" : nextActionText.Trim();
        }

        public string ItemText { get; }

        public string StateText { get; }

        public string EvidenceText { get; }

        public string NextActionText { get; }

        public bool IsOk => string.Equals(StateText, "OK", StringComparison.OrdinalIgnoreCase);

        public bool IsNg => string.Equals(StateText, "NG", StringComparison.OrdinalIgnoreCase);

        public bool IsWait => !IsOk && !IsNg;

        public string DisplayText => ItemText + " | " + StateText + " | " + EvidenceText;

        public static OpenVisionRecipeOperatorValidationRow Create(
            string itemText,
            string stateText,
            string evidenceText,
            string nextActionText)
        {
            return new OpenVisionRecipeOperatorValidationRow(itemText, stateText, evidenceText, nextActionText);
        }
    }

    public sealed class OpenVisionRecipeOperatorResultChannelRow
    {
        private OpenVisionRecipeOperatorResultChannelRow(
            string channelText,
            string valueText,
            string sourceText,
            string useText)
        {
            ChannelText = string.IsNullOrWhiteSpace(channelText) ? "-" : channelText.Trim();
            ValueText = string.IsNullOrWhiteSpace(valueText) ? "-" : valueText.Trim();
            SourceText = string.IsNullOrWhiteSpace(sourceText) ? "-" : sourceText.Trim();
            UseText = string.IsNullOrWhiteSpace(useText) ? "-" : useText.Trim();
        }

        public string ChannelText { get; }

        public string ValueText { get; }

        public string SourceText { get; }

        public string UseText { get; }

        public bool IsOk => string.Equals(ValueText, "OK", StringComparison.OrdinalIgnoreCase);

        public bool IsNg => string.Equals(ValueText, "NG", StringComparison.OrdinalIgnoreCase);

        public bool IsWait => string.Equals(ValueText, "WAIT", StringComparison.OrdinalIgnoreCase);

        public string DisplayText => ChannelText + " | " + ValueText + " | " + SourceText;

        public static OpenVisionRecipeOperatorResultChannelRow Create(
            string channelText,
            string valueText,
            string sourceText,
            string useText)
        {
            return new OpenVisionRecipeOperatorResultChannelRow(channelText, valueText, sourceText, useText);
        }
    }

}
