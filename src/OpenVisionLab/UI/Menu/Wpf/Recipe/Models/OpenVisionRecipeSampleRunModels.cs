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
    public sealed class OpenVisionRecipeSampleRunSummary
    {
        public static OpenVisionRecipeSampleRunSummary Empty { get; } = new OpenVisionRecipeSampleRunSummary(
            OpenVisionLanguageService.T("Recipe.SampleRunSummary.Empty.NotRunYet"),
            OpenVisionLanguageService.T("Recipe.SampleRunSummary.Empty.SelectASampleAndRun"),
            false);

        private OpenVisionRecipeSampleRunSummary(
            string statusText,
            string detailText,
            bool hasResult,
            string compactText = null,
            bool succeeded = false,
            string distanceMetricText = null,
            string recipeName = null,
            string pipelineName = null,
            string sampleName = null)
        {
            StatusText = statusText ?? string.Empty;
            DetailText = detailText ?? string.Empty;
            HasResult = hasResult;
            Succeeded = succeeded;
            CompactText = string.IsNullOrWhiteSpace(compactText) ? StatusText : compactText.Trim();
            DistanceMetricText = string.IsNullOrWhiteSpace(distanceMetricText) ? string.Empty : distanceMetricText.Trim();
            RecipeName = recipeName?.Trim() ?? string.Empty;
            PipelineName = pipelineName?.Trim() ?? string.Empty;
            SampleName = sampleName?.Trim() ?? string.Empty;
        }

        public string StatusText { get; }

        public string DetailText { get; }

        public bool HasResult { get; }

        public bool Succeeded { get; }

        public string CompactText { get; }

        public string DistanceMetricText { get; }

        public string RecipeName { get; }

        public string PipelineName { get; }

        public string SampleName { get; }

        public bool HasExecutionContext =>
            !string.IsNullOrWhiteSpace(RecipeName)
            && !string.IsNullOrWhiteSpace(PipelineName);

        public string DisplayText => StatusText + Environment.NewLine + DetailText;

        public static OpenVisionRecipeSampleRunSummary CreatePending(OpenVisionRecipeSampleOption sampleOption)
        {
            if (sampleOption == null)
            {
                return Empty;
            }

            return new OpenVisionRecipeSampleRunSummary(
                OpenVisionLanguageService.T("Recipe.SampleRunSummary.Empty.NotRunYet"),
                (OpenVisionLanguageService.T("Recipe.SampleRunSummary.CreatePending.ReadyToRunSelectedSample") + " ") + sampleOption.SampleName,
                false,
                (OpenVisionLanguageService.T("Recipe.SampleRunSummary.CreatePending.Ready") + " ") + sampleOption.SampleName);
        }

        public static OpenVisionRecipeSampleRunSummary CreateRunning(
            OpenVisionRecipeSampleOption sampleOption,
            string pipelineName)
        {
            return CreateRunning(sampleOption, string.Empty, pipelineName);
        }

        public static OpenVisionRecipeSampleRunSummary CreateRunning(
            OpenVisionRecipeSampleOption sampleOption,
            string recipeName,
            string pipelineName)
        {
            return new OpenVisionRecipeSampleRunSummary(
                OpenVisionLanguageService.T("Recipe.SampleRunSummary.CreateRunning.RunningSampleCheck"),
                FormatSampleAndPipeline(sampleOption, pipelineName),
                false,
                compactText: (OpenVisionLanguageService.T("Recipe.SampleRunSummary.CreateRunning.Running") + " ") + (string.IsNullOrWhiteSpace(sampleOption?.SampleName) ? "-" : sampleOption.SampleName),
                recipeName: recipeName,
                pipelineName: pipelineName,
                sampleName: sampleOption?.SampleName);
        }

        internal static OpenVisionRecipeSampleRunSummary FromResult(
            OpenVisionRecipeSampleOption sampleOption,
            string recipeName,
            string pipelineName,
            VisionPipelineSampleCheckResult result)
        {
            if (result == null)
            {
                return new OpenVisionRecipeSampleRunSummary(
                    OpenVisionLanguageService.T("Recipe.SampleRunSummary.FromResult.SampleCheckERROR"),
                    FormatSampleAndPipeline(sampleOption, pipelineName),
                    true,
                    compactText: OpenVisionLanguageService.T("Recipe.SampleRunSummary.FromResult.SampleCheckERROR"),
                    recipeName: recipeName,
                    pipelineName: pipelineName,
                    sampleName: sampleOption?.SampleName);
            }

            string status = string.IsNullOrWhiteSpace(result.Status) ? "-" : result.Status;
            string metric = string.IsNullOrWhiteSpace(result.MetricText) ? "-" : result.MetricText;
            List<string> lines = new List<string>
            {
                FormatSampleAndPipeline(sampleOption, pipelineName),
                (OpenVisionLanguageService.T("Recipe.SampleRunSummary.FromResult.Metric") + " ") + metric,
                (OpenVisionLanguageService.T("Recipe.SampleRunSummary.FromResult.Action") + " ") + (string.IsNullOrWhiteSpace(result.ActionSummaryText) ? "-" : result.ActionSummaryText),
                (OpenVisionLanguageService.T("Recipe.SampleRunSummary.FromResult.Next") + " ") + BuildSampleNextAction(result)
            };

            if (!string.IsNullOrWhiteSpace(result.FailedStepText))
            {
                lines.Add((OpenVisionLanguageService.T("Recipe.SampleRunSummary.FromResult.FailedStep") + " ") + result.FailedStepText);
            }

            if (!string.IsNullOrWhiteSpace(result.Message))
            {
                lines.Add((OpenVisionLanguageService.T("Recipe.SampleRunSummary.FromResult.Message") + " ") + result.Message);
            }

            string compact = (OpenVisionLanguageService.T("Recipe.SampleRunSummary.FromResult.SampleCheck") + " ") + status + " | " + metric;
            if (!result.Success && !string.IsNullOrWhiteSpace(result.FailedStepText))
            {
                compact += " | " + result.FailedStepText;
            }

            if (!result.Success)
            {
                compact += (OpenVisionLanguageService.T("Recipe.SampleRunSummary.FromResult.Next2") + " ") + BuildSampleNextAction(result);
            }

            return new OpenVisionRecipeSampleRunSummary(
                (OpenVisionLanguageService.T("Recipe.SampleRunSummary.FromResult.SampleCheck") + " ") + status,
                string.Join(Environment.NewLine, lines),
                true,
                compact,
                result.Success,
                result.DistanceMetricText,
                recipeName,
                pipelineName,
                sampleOption?.SampleName);
        }

        public bool IsForRecipePipeline(string recipeName, string pipelineName)
        {
            return HasExecutionContext
                && string.Equals(RecipeName, recipeName?.Trim(), StringComparison.OrdinalIgnoreCase)
                && string.Equals(PipelineName, pipelineName?.Trim(), StringComparison.OrdinalIgnoreCase);
        }

        private static string BuildSampleNextAction(VisionPipelineSampleCheckResult result)
        {
            if (result?.Success == true)
            {
                return OpenVisionLanguageService.T("Recipe.SampleRunSummary.BuildSampleNextAction.NoActionNeeded");
            }

            string message = result?.Message ?? string.Empty;
            if (message.IndexOf("missing", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return OpenVisionLanguageService.T("Recipe.SampleRunSummary.BuildSampleNextAction.CheckTheExpectedMetricName");
            }

            if (!string.IsNullOrWhiteSpace(result?.FailedStepText))
            {
                return OpenVisionLanguageService.T("Recipe.SampleRunSummary.BuildSampleNextAction.OpenTheFailedStepReview");
            }

            if (string.Equals(result?.Status, "ERROR", StringComparison.OrdinalIgnoreCase))
            {
                return OpenVisionLanguageService.T("Recipe.SampleRunSummary.BuildSampleNextAction.ValidateXMLSampleImagePath");
            }

            return OpenVisionLanguageService.T("Recipe.SampleRunSummary.BuildSampleNextAction.CompareMetricGateVersusActual");
        }

        private static string FormatSampleAndPipeline(OpenVisionRecipeSampleOption sampleOption, string pipelineName)
        {
            string sample = string.IsNullOrWhiteSpace(sampleOption?.SampleName) ? "-" : sampleOption.SampleName;
            string pipeline = string.IsNullOrWhiteSpace(pipelineName) ? "-" : pipelineName;
            return (OpenVisionLanguageService.T("Recipe.SampleRunSummary.FormatSampleAndPipeline.Sample") + " ") + sample
                + " / "
                + (OpenVisionLanguageService.T("Recipe.SampleRunSummary.FormatSampleAndPipeline.Pipeline") + " ") + pipeline;
        }
    }

    public sealed class OpenVisionRecipeSampleMatrixRow
    {
        private OpenVisionRecipeSampleMatrixRow(
            string role,
            string sampleName,
            string expectedText,
            string resultText,
            string metricText,
            string failedStep,
            string nextActionText,
            bool hasResult,
            bool success,
            bool isPlaceholder)
        {
            Role = string.IsNullOrWhiteSpace(role) ? "-" : role.Trim();
            SampleName = sampleName ?? string.Empty;
            ExpectedText = string.IsNullOrWhiteSpace(expectedText) ? "-" : expectedText.Trim();
            ResultText = string.IsNullOrWhiteSpace(resultText) ? "WAIT" : resultText.Trim();
            MetricText = string.IsNullOrWhiteSpace(metricText) ? "-" : metricText.Trim();
            FailedStep = failedStep ?? string.Empty;
            NextActionText = string.IsNullOrWhiteSpace(nextActionText) ? "-" : nextActionText.Trim();
            HasResult = hasResult;
            Success = success;
            IsPlaceholder = isPlaceholder;
        }

        public string Role { get; }

        public string SampleName { get; }

        public string ExpectedText { get; }

        public string ResultText { get; }

        public string MetricText { get; }

        public string FailedStep { get; }

        public string NextActionText { get; }

        public bool HasResult { get; }

        public bool Success { get; }

        public bool IsPlaceholder { get; }

        public string FailedStepDisplayText =>
            string.IsNullOrWhiteSpace(FailedStep) ? "-" : FailedStep.Trim();

        public string ResultBadgeText =>
            !HasResult ? "WAIT" : (Success ? "OK" : "NG");

        public string DisplayText =>
            Role + " | " + (string.IsNullOrWhiteSpace(SampleName) ? "-" : SampleName)
            + " | " + ResultBadgeText;

        public string ReviewText =>
            (OpenVisionLanguageService.T("Recipe.SampleRunSummary.FormatSampleAndPipeline.Sample") + " ") + (string.IsNullOrWhiteSpace(SampleName) ? "-" : SampleName)
            + Environment.NewLine
            + (OpenVisionLanguageService.T("Recipe.SampleMatrixRow.ReviewText.RoleResult") + " ") + Role + " / " + ResultBadgeText
            + Environment.NewLine
            + (OpenVisionLanguageService.T("Recipe.SampleMatrixRow.ReviewText.ExpectedGate") + " ") + ExpectedText
            + Environment.NewLine
            + (OpenVisionLanguageService.T("Recipe.SampleMatrixRow.ReviewText.CurrentMetric") + " ") + MetricText
            + Environment.NewLine
            + (OpenVisionLanguageService.T("Recipe.SampleMatrixRow.ReviewText.FailedStep") + " ") + FailedStepDisplayText
            + Environment.NewLine
            + (OpenVisionLanguageService.T("Recipe.SampleRunSummary.FromResult.Next") + " ") + NextActionText;

        internal static OpenVisionRecipeSampleMatrixRow Create(
            VisionPipelineSampleCatalogItem sample,
            OpenVisionRecipePairSampleRunSummary result)
        {
            if (sample == null)
            {
                return CreateEmpty();
            }

            bool hasResult = result != null;
            string role = string.IsNullOrWhiteSpace(sample.PairRole) ? "Sample" : sample.PairRole.Trim();
            string expected = sample.ExpectsFailure
                ? OpenVisionLanguageService.T("Recipe.SampleMatrixRow.Create.ExpectedControlledNGNoResult")
                : sample.ExpectedText;
            string metric = hasResult ? result.MetricText : sample.ExpectedText;
            string next = hasResult
                ? result.NextActionText
                : OpenVisionLanguageService.T("Recipe.SampleMatrixRow.Create.RunTheExplicitGoodBad");

            return new OpenVisionRecipeSampleMatrixRow(
                role,
                sample.SampleName,
                expected,
                hasResult ? result.ResultText : "WAIT",
                metric,
                result?.FailedStepText,
                next,
                hasResult,
                result?.Success ?? false,
                false);
        }

        public static OpenVisionRecipeSampleMatrixRow CreateEmpty()
        {
            return new OpenVisionRecipeSampleMatrixRow(
                "-",
                OpenVisionLanguageService.T("PipelineSamples.NoSample"),
                "-",
                "WAIT",
                "-",
                string.Empty,
                OpenVisionLanguageService.T("Recipe.SampleMatrixRow.CreateEmpty.SelectASample"),
                false,
                false,
                true);
        }
    }

    public sealed class OpenVisionRecipeCatalogBenchmarkSummary
    {
        public static OpenVisionRecipeCatalogBenchmarkSummary Empty { get; } = new OpenVisionRecipeCatalogBenchmarkSummary(
            OpenVisionLanguageService.T("Recipe.CatalogBenchmarkSummary.Empty.CatalogBenchmarkNotRun"),
            OpenVisionLanguageService.T("Recipe.CatalogBenchmarkSummary.Empty.RunTheCurrentPipelineAgainst"),
            false,
            false,
            string.Empty);

        private OpenVisionRecipeCatalogBenchmarkSummary(
            string compactText,
            string detailText,
            bool hasResult,
            bool succeeded,
            string summaryPath)
        {
            CompactText = compactText ?? string.Empty;
            DetailText = detailText ?? string.Empty;
            HasResult = hasResult;
            Succeeded = succeeded;
            SummaryPath = summaryPath ?? string.Empty;
        }

        public string CompactText { get; }

        public string DetailText { get; }

        public bool HasResult { get; }

        public bool Succeeded { get; }

        public string SummaryPath { get; }

        public static OpenVisionRecipeCatalogBenchmarkSummary CreateRunning(string pipelineName, int total)
        {
            string pipeline = string.IsNullOrWhiteSpace(pipelineName) ? "-" : pipelineName.Trim();
            return new OpenVisionRecipeCatalogBenchmarkSummary(
                OpenVisionLanguageService.T("Recipe.CatalogBenchmarkSummary.CreateRunning.CatalogBenchmarkRunning"),
                (OpenVisionLanguageService.T("Recipe.SampleRunSummary.FormatSampleAndPipeline.Pipeline") + " ") + pipeline
                + Environment.NewLine
                + (OpenVisionLanguageService.T("Recipe.CatalogBenchmarkSummary.CreateRunning.TargetProductSamples") + " ") + total.ToString(CultureInfo.InvariantCulture),
                false,
                false,
                string.Empty);
        }

        public static OpenVisionRecipeCatalogBenchmarkSummary CreateProgress(
            string pipelineName,
            int completed,
            int total,
            IReadOnlyList<VisionPipelineBatchSampleRunResult> results)
        {
            List<VisionPipelineBatchSampleRunResult> resultList =
                (results ?? Array.Empty<VisionPipelineBatchSampleRunResult>()).Where(result => result != null).ToList();
            int pass = resultList.Count(result => result.Success);
            int fail = resultList.Count(result => !result.Success);
            string compact = (OpenVisionLanguageService.T("Recipe.CatalogBenchmarkSummary.CreateProgress.Progress") + " ")
                + completed.ToString(CultureInfo.InvariantCulture)
                + "/"
                + total.ToString(CultureInfo.InvariantCulture)
                + " | OK "
                + pass.ToString(CultureInfo.InvariantCulture)
                + " / NG "
                + fail.ToString(CultureInfo.InvariantCulture);

            return new OpenVisionRecipeCatalogBenchmarkSummary(
                compact,
                (OpenVisionLanguageService.T("Recipe.SampleRunSummary.FormatSampleAndPipeline.Pipeline") + " ") + (string.IsNullOrWhiteSpace(pipelineName) ? "-" : pipelineName.Trim())
                + Environment.NewLine
                + compact
                + FormatFailurePreview(resultList),
                false,
                false,
                string.Empty);
        }

        public static OpenVisionRecipeCatalogBenchmarkSummary FromResults(
            string pipelineName,
            IReadOnlyList<VisionPipelineBatchSampleRunResult> results,
            string summaryPath)
        {
            List<VisionPipelineBatchSampleRunResult> resultList =
                (results ?? Array.Empty<VisionPipelineBatchSampleRunResult>()).Where(result => result != null).ToList();
            int total = resultList.Count;
            int pass = resultList.Count(result => result.Success);
            int fail = resultList.Count(result => !result.Success);
            bool ok = total > 0 && fail == 0;
            string compact = "Catalog "
                + (ok ? "OK" : "NG")
                + " | "
                + pass.ToString(CultureInfo.InvariantCulture)
                + "/"
                + total.ToString(CultureInfo.InvariantCulture)
                + OpenVisionLanguageService.T("Recipe.CatalogBenchmarkSummary.FromResults.Pass");

            List<string> lines = new List<string>
            {
                (OpenVisionLanguageService.T("Recipe.SampleRunSummary.FormatSampleAndPipeline.Pipeline") + " ") + (string.IsNullOrWhiteSpace(pipelineName) ? "-" : pipelineName.Trim()),
                (OpenVisionLanguageService.T("Recipe.CatalogBenchmarkSummary.FromResults.ProductSamples") + " ") + total.ToString(CultureInfo.InvariantCulture),
                (OpenVisionLanguageService.T("Recipe.CatalogBenchmarkSummary.FromResults.PassFail") + " ") + pass.ToString(CultureInfo.InvariantCulture) + "/" + fail.ToString(CultureInfo.InvariantCulture),
                (OpenVisionLanguageService.T("Recipe.SampleRunSummary.FromResult.Next") + " ") + (ok
                    ? OpenVisionLanguageService.T("Recipe.CatalogBenchmarkSummary.FromResults.NoRegressionWasFoundAcross")
                    : OpenVisionLanguageService.T("Recipe.CatalogBenchmarkSummary.FromResults.SelectNGSamplesInRun"))
            };
            string failurePreview = FormatFailurePreview(resultList);
            if (!string.IsNullOrWhiteSpace(failurePreview))
            {
                lines.Add(failurePreview.Trim());
            }

            if (!string.IsNullOrWhiteSpace(summaryPath))
            {
                lines.Add((OpenVisionLanguageService.T("Recipe.CatalogBenchmarkSummary.FromResults.SavedSummary") + " ") + summaryPath);
            }

            return new OpenVisionRecipeCatalogBenchmarkSummary(
                compact,
                string.Join(Environment.NewLine, lines),
                true,
                ok,
                summaryPath);
        }

        public static OpenVisionRecipeCatalogBenchmarkSummary FromError(string pipelineName, string message)
        {
            return new OpenVisionRecipeCatalogBenchmarkSummary(
                OpenVisionLanguageService.T("Recipe.CatalogBenchmarkSummary.FromError.CatalogBenchmarkERROR"),
                (OpenVisionLanguageService.T("Recipe.SampleRunSummary.FormatSampleAndPipeline.Pipeline") + " ") + (string.IsNullOrWhiteSpace(pipelineName) ? "-" : pipelineName.Trim())
                + Environment.NewLine
                + (OpenVisionLanguageService.T("Recipe.SampleRunSummary.FromResult.Message") + " ") + (message ?? string.Empty),
                true,
                false,
                string.Empty);
        }

        private static string FormatFailurePreview(IReadOnlyList<VisionPipelineBatchSampleRunResult> results)
        {
            List<VisionPipelineBatchSampleRunResult> failures = (results ?? Array.Empty<VisionPipelineBatchSampleRunResult>())
                .Where(result => result != null && !result.Success)
                .Take(5)
                .ToList();
            if (failures.Count == 0)
            {
                return string.Empty;
            }

            return Environment.NewLine
                + (OpenVisionLanguageService.T("Recipe.CatalogBenchmarkSummary.FormatFailurePreview.TopFailures") + " ")
                + string.Join(", ", failures.Select(FormatFailure));
        }

        private static string FormatFailure(VisionPipelineBatchSampleRunResult result)
        {
            string sample = string.IsNullOrWhiteSpace(result.SampleName) ? "-" : result.SampleName.Trim();
            string step = string.IsNullOrWhiteSpace(result.FailedStep) ? string.Empty : " @ " + result.FailedStep.Trim();
            return sample + step;
        }
    }

    public sealed class OpenVisionRecipePairRunSummary
    {
        public static OpenVisionRecipePairRunSummary Empty { get; } = new OpenVisionRecipePairRunSummary(
            OpenVisionLanguageService.T("Recipe.PairRunSummary.Empty.PairCheckNotRun"),
            OpenVisionLanguageService.T("Recipe.PairRunSummary.Empty.SelectAGoodBadSample"),
            false);

        private OpenVisionRecipePairRunSummary(
            string statusText,
            string detailText,
            bool hasResult,
            string compactText = null,
            bool succeeded = false,
            IReadOnlyList<OpenVisionRecipePairSampleRunSummary> sampleResults = null)
        {
            StatusText = statusText ?? string.Empty;
            DetailText = detailText ?? string.Empty;
            HasResult = hasResult;
            Succeeded = succeeded;
            CompactText = string.IsNullOrWhiteSpace(compactText) ? StatusText : compactText.Trim();
            SampleResults = sampleResults ?? Array.Empty<OpenVisionRecipePairSampleRunSummary>();
        }

        public string StatusText { get; }

        public string DetailText { get; }

        public bool HasResult { get; }

        public bool Succeeded { get; }

        public string CompactText { get; }

        public IReadOnlyList<OpenVisionRecipePairSampleRunSummary> SampleResults { get; }

        public string DisplayText => StatusText + Environment.NewLine + DetailText;

        public static OpenVisionRecipePairRunSummary CreatePending(OpenVisionRecipeSampleOption sampleOption)
        {
            if (sampleOption?.Sample == null || string.IsNullOrWhiteSpace(sampleOption.Sample.PairGroup))
            {
                return Empty;
            }

            return new OpenVisionRecipePairRunSummary(
                OpenVisionLanguageService.T("Recipe.PairRunSummary.Empty.PairCheckNotRun"),
                (OpenVisionLanguageService.T("Recipe.PairRunSummary.CreatePending.ReadyToRunPairGroup") + " ") + sampleOption.Sample.PairGroup,
                false,
                (OpenVisionLanguageService.T("Recipe.SampleRunSummary.CreatePending.Ready") + " ") + sampleOption.Sample.PairGroup);
        }

        public static OpenVisionRecipePairRunSummary CreateRunning(
            OpenVisionRecipeSampleOption sampleOption,
            string pipelineName,
            int sampleCount)
        {
            string group = string.IsNullOrWhiteSpace(sampleOption?.Sample?.PairGroup) ? "-" : sampleOption.Sample.PairGroup.Trim();
            return new OpenVisionRecipePairRunSummary(
                OpenVisionLanguageService.T("Recipe.PairRunSummary.CreateRunning.RunningGoodBadPairCheck"),
                "PairGroup: " + group + " / " + (OpenVisionLanguageService.T("Recipe.SampleRunSummary.FormatSampleAndPipeline.Pipeline") + " ") + (string.IsNullOrWhiteSpace(pipelineName) ? "-" : pipelineName),
                false,
                (OpenVisionLanguageService.T("Recipe.SampleRunSummary.CreateRunning.Running") + " ") + group + " (" + sampleCount.ToString(CultureInfo.InvariantCulture) + OpenVisionLanguageService.T("Recipe.PairRunSummary.CreateRunning.Samples") + ")");
        }

        internal static OpenVisionRecipePairRunSummary FromResults(
            OpenVisionRecipeSampleOption sampleOption,
            string pipelineName,
            IReadOnlyList<OpenVisionRecipePairSampleRunSummary> results,
            string summaryPath)
        {
            List<OpenVisionRecipePairSampleRunSummary> resultList = (results ?? Array.Empty<OpenVisionRecipePairSampleRunSummary>()).ToList();
            int total = resultList.Count;
            int pass = resultList.Count(result => result.Success);
            bool ok = total > 0 && pass == total;
            string group = string.IsNullOrWhiteSpace(sampleOption?.Sample?.PairGroup) ? "-" : sampleOption.Sample.PairGroup.Trim();
            string compact = (OpenVisionLanguageService.T("Recipe.PairRunSummary.FromResults.PairCheck") + " ") + (ok ? "OK" : "NG")
                + " | " + pass.ToString(CultureInfo.InvariantCulture)
                + "/" + total.ToString(CultureInfo.InvariantCulture)
                + OpenVisionLanguageService.T("Recipe.CatalogBenchmarkSummary.FromResults.Pass");

            if (resultList.Count > 0)
            {
                compact += " | " + string.Join(" | ", resultList.Select(result => result.CompactText));
            }

            List<string> lines = new List<string>
            {
                "PairGroup: " + group,
                (OpenVisionLanguageService.T("Recipe.SampleRunSummary.FormatSampleAndPipeline.Pipeline") + " ") + (string.IsNullOrWhiteSpace(pipelineName) ? "-" : pipelineName),
                (OpenVisionLanguageService.T("Recipe.PairRunSummary.FromResults.Pass") + " ") + pass.ToString(CultureInfo.InvariantCulture) + "/" + total.ToString(CultureInfo.InvariantCulture),
                (OpenVisionLanguageService.T("Recipe.SampleRunSummary.FromResult.Next") + " ") + (ok
                    ? OpenVisionLanguageService.T("Recipe.SampleRunSummary.BuildSampleNextAction.NoActionNeeded")
                    : OpenVisionLanguageService.T("Recipe.PairRunSummary.FromResults.OpenTheFailedSampleRole"))
            };
            lines.AddRange(resultList.Select(result => result.DisplayText));
            if (!string.IsNullOrWhiteSpace(summaryPath))
            {
                lines.Add((OpenVisionLanguageService.T("Recipe.CatalogBenchmarkSummary.FromResults.SavedSummary") + " ") + summaryPath);
            }

            return new OpenVisionRecipePairRunSummary(
                (OpenVisionLanguageService.T("Recipe.PairRunSummary.FromResults.PairCheck") + " ") + (ok ? "OK" : "NG"),
                string.Join(Environment.NewLine, lines),
                true,
                compact,
                ok,
                resultList);
        }

        internal static OpenVisionRecipePairRunSummary FromError(
            OpenVisionRecipeSampleOption sampleOption,
            string pipelineName,
            string message)
        {
            string group = string.IsNullOrWhiteSpace(sampleOption?.Sample?.PairGroup) ? "-" : sampleOption.Sample.PairGroup.Trim();
            return new OpenVisionRecipePairRunSummary(
                OpenVisionLanguageService.T("Recipe.PairRunSummary.FromError.PairCheckERROR"),
                "PairGroup: " + group
                + Environment.NewLine
                + (OpenVisionLanguageService.T("Recipe.SampleRunSummary.FormatSampleAndPipeline.Pipeline") + " ") + (string.IsNullOrWhiteSpace(pipelineName) ? "-" : pipelineName)
                + Environment.NewLine
                + (OpenVisionLanguageService.T("Recipe.SampleRunSummary.FromResult.Message") + " ") + (message ?? string.Empty),
                true,
                (OpenVisionLanguageService.T("Recipe.PairRunSummary.FromError.PairCheckERROR2") + " ") + group);
        }
    }

    public sealed class OpenVisionRecipePairSampleRunSummary
    {
        private OpenVisionRecipePairSampleRunSummary(
            string role,
            string sampleName,
            string status,
            bool success,
            string metricText,
            string message,
            string failedStepText)
        {
            Role = string.IsNullOrWhiteSpace(role) ? "Sample" : role.Trim();
            SampleName = sampleName ?? string.Empty;
            Status = status ?? string.Empty;
            Success = success;
            MetricText = metricText ?? string.Empty;
            Message = message ?? string.Empty;
            FailedStepText = failedStepText ?? string.Empty;
        }

        public string Role { get; }

        public string SampleName { get; }

        public string Status { get; }

        public bool Success { get; }

        public string MetricText { get; }

        public string Message { get; }

        public string FailedStepText { get; }

        public bool CanOpenFailedStep =>
            !Success && !string.IsNullOrWhiteSpace(FailedStepText) && FailedStepText.Trim() != "-";

        public string CompactText =>
            Role + " " + (string.IsNullOrWhiteSpace(Status) ? "-" : Status);

        public string ResultText =>
            Success ? "OK" : "NG";

        public string ActionText =>
            Success
                ? OpenVisionLanguageService.T("Recipe.PairSampleRunSummary.ActionText.MatchesExpectedResult")
                : OpenVisionLanguageService.T("Recipe.PairSampleRunSummary.ActionText.ReviewFailedStepAndGate");

        public string DisplayText =>
            Role + ": "
            + (string.IsNullOrWhiteSpace(SampleName) ? "-" : SampleName)
            + " / "
            + (string.IsNullOrWhiteSpace(Status) ? "-" : Status)
            + " / "
            + (string.IsNullOrWhiteSpace(MetricText) ? "-" : MetricText)
            + (string.IsNullOrWhiteSpace(Message) ? string.Empty : " / " + Message);

        public string OpenFailedStepText =>
            CanOpenFailedStep
                ? OpenVisionLanguageService.T("Recipe.PairSampleRunSummary.OpenFailedStepText.ViewStep")
                : OpenVisionLanguageService.T("Recipe.OpenVisionShellHostRecipeCommandSurface.PipelineReviewTabText.Review");

        public string NextActionText
        {
            get
            {
                if (Success)
                {
                    return OpenVisionLanguageService.T("Recipe.PairSampleRunSummary.NextActionText.MatchesTheExpectedResultConfirm");
                }

                if (CanOpenFailedStep)
                {
                    return OpenVisionLanguageService.T("Recipe.PairSampleRunSummary.NextActionText.SelectTheFailedStepThen");
                }

                return OpenVisionLanguageService.T("Recipe.PairSampleRunSummary.NextActionText.NoFailedStepWasRecorded");
            }
        }

        public string ReviewText =>
            Role + " / " + ResultText
            + Environment.NewLine
            + (OpenVisionLanguageService.T("Recipe.SampleRunSummary.FormatSampleAndPipeline.Sample") + " ") + (string.IsNullOrWhiteSpace(SampleName) ? "-" : SampleName)
            + Environment.NewLine
            + (OpenVisionLanguageService.T("Recipe.SampleRunSummary.FromResult.Metric") + " ") + (string.IsNullOrWhiteSpace(MetricText) ? "-" : MetricText)
            + Environment.NewLine
            + (OpenVisionLanguageService.T("Recipe.SampleMatrixRow.ReviewText.FailedStep") + " ") + (string.IsNullOrWhiteSpace(FailedStepText) ? "-" : FailedStepText)
            + Environment.NewLine
            + (OpenVisionLanguageService.T("Recipe.SampleRunSummary.FromResult.Next") + " ") + NextActionText;

        internal static OpenVisionRecipePairSampleRunSummary FromResult(
            VisionPipelineSampleCatalogItem sample,
            VisionPipelineSampleCheckResult result)
        {
            return new OpenVisionRecipePairSampleRunSummary(
                sample?.PairRole,
                sample?.SampleName,
                result?.Status,
                result?.Success ?? false,
                result?.MetricText,
                result?.Message,
                result?.FailedStepText);
        }

        internal static OpenVisionRecipePairSampleRunSummary CreateForTest(
            string role,
            string sampleName,
            string status,
            bool success,
            string metricText,
            string message,
            string failedStepText)
        {
            return new OpenVisionRecipePairSampleRunSummary(
                role,
                sampleName,
                status,
                success,
                metricText,
                message,
                failedStepText);
        }
    }

    public sealed class OpenVisionRecipeBatchStepTimingRow
    {
        private OpenVisionRecipeBatchStepTimingRow(string displayText, string timingText)
        {
            DisplayText = displayText ?? string.Empty;
            TimingText = timingText ?? string.Empty;
        }

        public string DisplayText { get; }

        public string TimingText { get; }

        internal static OpenVisionRecipeBatchStepTimingRow Create(
            VisionPipelineBatchRunSummaryStorage.BatchStepTimingStatistics statistics)
        {
            string name = string.IsNullOrWhiteSpace(statistics?.Name) ? "Step" : statistics.Name.Trim();
            string toolType = string.IsNullOrWhiteSpace(statistics?.ToolType) ? "-" : statistics.ToolType.Trim();
            string display = "#"
                + (statistics?.Index ?? 0).ToString("00", CultureInfo.InvariantCulture)
                + " "
                + name
                + " · "
                + toolType;
            int timingCount = statistics?.TimingCount ?? 0;
            int reportCount = statistics?.ReportCount ?? 0;
            string coverage = (OpenVisionLanguageService.T("Recipe.BatchStepTimingRow.Create.Coverage") + " ")
                + timingCount.ToString(CultureInfo.InvariantCulture)
                + "/"
                + reportCount.ToString(CultureInfo.InvariantCulture);
            if (timingCount <= 0)
            {
                return new OpenVisionRecipeBatchStepTimingRow(
                    display,
                    coverage + " · " + OpenVisionLanguageService.T("Recipe.BatchStepTimingRow.Create.NoTiming"));
            }

            string timing = coverage
                + " · avg "
                + statistics.AverageMilliseconds.ToString("0.0", CultureInfo.CurrentCulture)
                + " ms · p95 "
                + statistics.P95Milliseconds.ToString("0.0", CultureInfo.CurrentCulture)
                + " ms · max "
                + statistics.MaximumMilliseconds.ToString("0.0", CultureInfo.CurrentCulture)
                + " ms";
            return new OpenVisionRecipeBatchStepTimingRow(display, timing);
        }
    }

    public sealed class OpenVisionRecipeBatchRunOption
    {
        private OpenVisionRecipeBatchRunOption(
            string displayText,
            string detailText,
            string summaryPath,
            IReadOnlyList<OpenVisionRecipeBatchSampleResultOption> sampleResults,
            VisionPipelineBatchRunSummaryStorage.BatchRunStatistics statistics,
            VisionPipelineBatchRunSummaryStorage.BatchStepTimingAnalysis stepTimingAnalysis,
            VisionPipelineBatchRunSummary runSummary)
        {
            DisplayText = displayText ?? string.Empty;
            DetailText = detailText ?? string.Empty;
            SummaryPath = summaryPath ?? string.Empty;
            SampleResults = sampleResults ?? Array.Empty<OpenVisionRecipeBatchSampleResultOption>();
            Statistics = statistics ?? new VisionPipelineBatchRunSummaryStorage.BatchRunStatistics();
            StepTimingAnalysis = stepTimingAnalysis ?? new VisionPipelineBatchRunSummaryStorage.BatchStepTimingAnalysis();
            RunSummary = runSummary;
            ConfusionMatrix = VisionPipelineBatchOutcomeContract.BuildConfusionMatrix(
                runSummary?.Results,
                runSummary?.InputSampleCount ?? 0);
            AnalyticsText = FormatAnalyticsText(Statistics, IsJudgmentSuite ? SampleResults : null);
            StepTimingStatusText = FormatStepTimingStatusText(StepTimingAnalysis);
            StepTimingRows = StepTimingAnalysis.Steps
                .Select(OpenVisionRecipeBatchStepTimingRow.Create)
                .ToList();
        }

        public string DisplayText { get; }

        public string DetailText { get; }

        public string SummaryPath { get; }

        public IReadOnlyList<OpenVisionRecipeBatchSampleResultOption> SampleResults { get; }

        internal VisionPipelineBatchRunSummaryStorage.BatchRunStatistics Statistics { get; }

        internal VisionPipelineBatchRunSummaryStorage.BatchStepTimingAnalysis StepTimingAnalysis { get; }

        internal VisionPipelineBatchRunSummary RunSummary { get; }

        internal VisionPipelineBatchConfusionMatrix ConfusionMatrix { get; }

        public string AnalyticsText { get; }

        public string StepTimingStatusText { get; }

        public IReadOnlyList<OpenVisionRecipeBatchStepTimingRow> StepTimingRows { get; }

        public bool IsJudgmentSuite => SampleResults.Any(result => result?.HasExpectedOutcome == true);

        public bool IsPartialRun => string.Equals(
            RunSummary?.SuiteKind,
            "LocalValidationSetPartial",
            StringComparison.OrdinalIgnoreCase);

        public int JudgmentCorrectCount => SampleResults.Count(result =>
            result != null && result.HasExpectedOutcome && result.JudgmentCorrect);

        public int MisclassificationCount => SampleResults.Count(result =>
            result != null && result.HasExpectedOutcome && !result.JudgmentCorrect);

        public int FalseAcceptCount => SampleResults.Count(result => result?.IsFalseAccept == true);

        public int FalseRejectCount => SampleResults.Count(result => result?.IsFalseReject == true);

        public int ExecutionErrorCount => SampleResults.Count(result =>
            result != null && !result.ExecutionCompleted);

        public int ReviewQueueCount => SampleResults.Count(result => result?.IsInReviewQueue == true);

        private static string HistoryUnknown => OpenVisionLanguageService.T("Workbench.LayerManager.UnknownOrigin");
        public string HistoryStarted => DateTime.TryParse(RunSummary?.StartedAt, out DateTime started) ? started.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.CurrentCulture) : HistoryUnknown;
        public string HistoryPipeline => RunSummary?.PipelineName ?? HistoryUnknown;
        public string HistorySource => OpenVisionLanguageService.T("Recipe.BatchRunOption.HistorySource.RevisionSourceKindNotRecorded");
        public string HistorySnapshot => string.IsNullOrWhiteSpace(RunSummary?.ExecutionProvenance?.OriginalPipelineSha256)
            ? OpenVisionLanguageService.T("Recipe.BatchRunOption.HistorySnapshot.HistoricalSnapshotSHANotRecorded")
            : "SHA " + RunSummary.ExecutionProvenance.OriginalPipelineSha256;
        public int HistoryCount => RunSummary?.InputSampleCount > 0 ? RunSummary.InputSampleCount : RunSummary?.TotalCount ?? 0;
        private bool HasHistoryOutcomes => RunSummary?.Results?.Count > 0 && RunSummary.Results.All(result =>
            VisionPipelineBatchOutcomeContract.HasExplicitOutcome(result)
            && (string.Equals(result.ExecutionState, VisionPipelineBatchOutcomeContract.ErrorState, StringComparison.Ordinal)
                || VisionPipelineBatchOutcomeContract.TryResolveActualSuccess(result, out _)));
        public string HistoryOk => HasHistoryOutcomes ? RunSummary.Results.Count(result => VisionPipelineBatchOutcomeContract.TryResolveActualSuccess(result, out bool ok) && ok).ToString(CultureInfo.InvariantCulture) : HistoryUnknown;
        public string HistoryNg => HasHistoryOutcomes ? RunSummary.Results.Count(result => VisionPipelineBatchOutcomeContract.TryResolveActualSuccess(result, out bool ok) && !ok).ToString(CultureInfo.InvariantCulture) : HistoryUnknown;
        public string HistoryError => HasHistoryOutcomes ? ExecutionErrorCount.ToString(CultureInfo.InvariantCulture) : HistoryUnknown;
        public string HistoryMatch => HasHistoryOutcomes && IsJudgmentSuite ? JudgmentCorrectCount.ToString(CultureInfo.InvariantCulture) + "/" + SampleResults.Count(result => result.HasExpectedOutcome).ToString(CultureInfo.InvariantCulture) : HistoryUnknown;
        public string HistoryFalseAccept => HasHistoryOutcomes && IsJudgmentSuite ? FalseAcceptCount.ToString(CultureInfo.InvariantCulture) : HistoryUnknown;
        public string HistoryFalseReject => HasHistoryOutcomes && IsJudgmentSuite ? FalseRejectCount.ToString(CultureInfo.InvariantCulture) : HistoryUnknown;
        public string HistoryAverage => Statistics.TimingCount > 0 ? Statistics.AverageMilliseconds.ToString("0.00", CultureInfo.CurrentCulture) + " ms" : HistoryUnknown;
        public string HistoryP95 => Statistics.TimingCount > 0 ? Statistics.P95Milliseconds.ToString("0.00", CultureInfo.CurrentCulture) + " ms" : HistoryUnknown;
        public string HistoryCoverage => (OpenVisionLanguageService.T("Recipe.BatchRunOption.HistoryCoverage.RecordedResults") + " ") + (RunSummary?.Results?.Count ?? 0) + "/" + HistoryCount
            + (OpenVisionLanguageService.T("Recipe.BatchRunOption.HistoryCoverage.Timing") + " ") + Statistics.TimingCount + "/" + (RunSummary?.Results?.Count ?? 0);

        public string ReviewQueuePolicy => RunSummary?.ReviewQueuePolicy ?? string.Empty;

        public string ReviewQueueSha256 => RunSummary?.ReviewQueueSha256 ?? string.Empty;

        public bool HasPersistedReviewQueue => !string.IsNullOrWhiteSpace(ReviewQueuePolicy)
            && !string.IsNullOrWhiteSpace(ReviewQueueSha256);

        internal static OpenVisionRecipeBatchRunOption Create(
            VisionPipelineBatchRunSummaryStorage.BatchRunSummaryInfo summary)
        {
            if (summary == null)
            {
                return CreateEmpty();
            }

            VisionPipelineBatchRunSummary runSummary = VisionPipelineBatchRunSummaryStorage.Load(summary.SummaryPath);
            IReadOnlyList<OpenVisionRecipeBatchSampleResultOption> sampleResults = BuildSampleResults(runSummary);
            bool judgmentSuite = sampleResults.Any(result => result?.HasExpectedOutcome == true);
            int judgmentCorrect = sampleResults.Count(result =>
                result != null && result.HasExpectedOutcome && result.JudgmentCorrect);
            int misclassified = sampleResults.Count(result =>
                result != null && result.HasExpectedOutcome && !result.JudgmentCorrect);
            bool partial = string.Equals(runSummary?.SuiteKind, "LocalValidationSetPartial", StringComparison.OrdinalIgnoreCase);
            string status = partial
                ? OpenVisionLanguageService.T("Recipe.BatchRunOption.Create.PARTIAL")
                : (judgmentSuite ? misclassified == 0 : summary.FailCount == 0) && summary.TotalCount > 0
                    ? "OK"
                    : "NG";
            int passedCount = judgmentSuite ? judgmentCorrect : summary.PassCount;
            string display = summary.StartedAt.ToString("MM-dd HH:mm:ss", CultureInfo.CurrentCulture)
                + " | " + status
                + " | " + passedCount.ToString(CultureInfo.InvariantCulture)
                + "/" + summary.TotalCount.ToString(CultureInfo.InvariantCulture);
            string detail = FormatBatchRunDetail(summary, runSummary, sampleResults)
                + " | "
                + (OpenVisionLanguageService.T("Recipe.BatchRunOption.Create.Summary") + " ")
                + summary.SummaryPath;
            VisionPipelineBatchRunSummaryStorage.BatchRunStatistics statistics =
                VisionPipelineBatchRunSummaryStorage.CalculateStatistics(runSummary?.Results);
            VisionPipelineBatchRunSummaryStorage.BatchStepTimingAnalysis stepTimingAnalysis =
                VisionPipelineBatchRunSummaryStorage.CalculateStepTimingAnalysis(runSummary);
            return new OpenVisionRecipeBatchRunOption(
                display,
                detail,
                summary.SummaryPath,
                sampleResults,
                statistics,
                stepTimingAnalysis,
                runSummary);
        }

        private static string FormatStepTimingStatusText(
            VisionPipelineBatchRunSummaryStorage.BatchStepTimingAnalysis analysis)
        {
            if (analysis == null || analysis.SampleCount <= 0)
            {
                return OpenVisionLanguageService.T("Recipe.BatchRunOption.FormatStepTimingStatusText.NoSavedSampleResults");
            }

            string coverage = (OpenVisionLanguageService.T("Recipe.BatchRunOption.FormatStepTimingStatusText.Reports") + " ")
                + analysis.ReportCount.ToString(CultureInfo.InvariantCulture)
                + "/"
                + analysis.SampleCount.ToString(CultureInfo.InvariantCulture);
            if (analysis.IsAvailable)
            {
                return coverage
                    + " · p95 "
                    + (OpenVisionLanguageService.T("Recipe.BatchRunOption.FormatStepTimingStatusText.DescendingSteps") + " ")
                    + analysis.Steps.Count.ToString(CultureInfo.InvariantCulture);
            }

            string reason;
            switch (analysis.Availability)
            {
                case VisionPipelineBatchRunSummaryStorage.StepTimingAvailability.MissingReportPath:
                    reason = OpenVisionLanguageService.T("Recipe.BatchRunOption.FormatStepTimingStatusText.LinkedReportPathMissing");
                    break;
                case VisionPipelineBatchRunSummaryStorage.StepTimingAvailability.MissingReportFile:
                    reason = OpenVisionLanguageService.T("Recipe.BatchRunOption.FormatStepTimingStatusText.LinkedReportFileMissing");
                    break;
                case VisionPipelineBatchRunSummaryStorage.StepTimingAvailability.InvalidReport:
                    reason = OpenVisionLanguageService.T("Recipe.BatchRunOption.FormatStepTimingStatusText.LinkedReportCannotBeRead");
                    break;
                case VisionPipelineBatchRunSummaryStorage.StepTimingAvailability.ReportIdentityMismatch:
                    reason = OpenVisionLanguageService.T("Recipe.BatchRunOption.FormatStepTimingStatusText.RecipeOrPipelineMismatch");
                    break;
                case VisionPipelineBatchRunSummaryStorage.StepTimingAvailability.StepDefinitionMismatch:
                    reason = OpenVisionLanguageService.T("Recipe.BatchRunOption.FormatStepTimingStatusText.StepDefinitionsDiffer");
                    break;
                case VisionPipelineBatchRunSummaryStorage.StepTimingAvailability.NoEnabledSteps:
                    reason = OpenVisionLanguageService.T("Recipe.BatchRunOption.FormatStepTimingStatusText.NoEnabledSteps");
                    break;
                case VisionPipelineBatchRunSummaryStorage.StepTimingAvailability.NoStepTimings:
                    reason = OpenVisionLanguageService.T("Recipe.BatchRunOption.FormatStepTimingStatusText.NoStepTiming");
                    break;
                default:
                    reason = OpenVisionLanguageService.T("Recipe.BatchRunOption.FormatStepTimingStatusText.StepAnalysisUnavailable");
                    break;
            }

            string detail = string.IsNullOrWhiteSpace(analysis.Detail)
                ? string.Empty
                : " · " + analysis.Detail;
            return coverage + " · " + reason + detail;
        }

        private static string FormatAnalyticsText(
            VisionPipelineBatchRunSummaryStorage.BatchRunStatistics statistics,
            IReadOnlyList<OpenVisionRecipeBatchSampleResultOption> judgmentResults)
        {
            if (statistics == null || statistics.ResultCount <= 0)
            {
                return string.Empty;
            }

            int judgedCount = judgmentResults?.Count(result => result?.HasExpectedOutcome == true) ?? 0;
            int misclassified = judgmentResults?.Count(result =>
                result?.HasExpectedOutcome == true && !result.JudgmentCorrect) ?? 0;
            double failureRate = judgedCount > 0
                ? misclassified * 100.0 / judgedCount
                : statistics.FailureRatePercent;
            string correctness = (OpenVisionLanguageService.T("Recipe.BatchRunOption.FormatAnalyticsText.JudgmentFailure") + " ")
                + failureRate.ToString("0.0", CultureInfo.CurrentCulture)
                + "%";
            if (statistics.TimingCount <= 0)
            {
                return correctness + " | " + OpenVisionLanguageService.T("Recipe.BatchRunOption.FormatAnalyticsText.NoPerformanceTiming");
            }

            return correctness
                + " | "
                + (OpenVisionLanguageService.T("Recipe.BatchRunOption.FormatAnalyticsText.PerformanceAvg") + " ")
                + statistics.AverageMilliseconds.ToString("0.0", CultureInfo.CurrentCulture)
                + " ms · "
                + (OpenVisionLanguageService.T("Recipe.BatchRunOption.FormatAnalyticsText.Median") + " ")
                + statistics.MedianMilliseconds.ToString("0.0", CultureInfo.CurrentCulture)
                + " ms · p95 "
                + statistics.P95Milliseconds.ToString("0.0", CultureInfo.CurrentCulture)
                + " ms · "
                + (OpenVisionLanguageService.T("Recipe.BatchRunOption.FormatAnalyticsText.Max") + " ")
                + statistics.MaximumMilliseconds.ToString("0.0", CultureInfo.CurrentCulture)
                + " ms";
        }

        private static string FormatBatchRunDetail(
            VisionPipelineBatchRunSummaryStorage.BatchRunSummaryInfo summary,
            VisionPipelineBatchRunSummary runSummary,
            IReadOnlyList<OpenVisionRecipeBatchSampleResultOption> sampleResults)
        {
            if (sampleResults?.Any(result => result?.HasExpectedOutcome == true) == true)
            {
                int falseAccepts = sampleResults?.Count(result => result?.IsFalseAccept == true) ?? 0;
                int falseRejects = sampleResults?.Count(result => result?.IsFalseReject == true) ?? 0;
                int executionErrors = sampleResults?.Count(result =>
                    result != null && !result.ExecutionCompleted) ?? 0;
                int judgmentFailures = sampleResults?.Count(result =>
                    result != null && result.HasExpectedOutcome && !result.JudgmentCorrect) ?? 0;
                string partial = string.Equals(
                    runSummary?.SuiteKind,
                    "LocalValidationSetPartial",
                    StringComparison.OrdinalIgnoreCase)
                    ? (OpenVisionLanguageService.T("Recipe.BatchRunOption.FormatBatchRunDetail.PartialResult") + " ")
                    : string.Empty;
                return partial
                    + (judgmentFailures == 0
                        ? OpenVisionLanguageService.T("Recipe.BatchRunOption.FormatBatchRunDetail.NoMisclassifications")
                        : (OpenVisionLanguageService.T("Recipe.BatchRunOption.FormatBatchRunDetail.JudgmentFailures") + " ")
                            + judgmentFailures.ToString(CultureInfo.InvariantCulture)
                            + " ("
                            + (OpenVisionLanguageService.T("Recipe.BatchRunOption.FormatBatchRunDetail.FalseAccept") + " ")
                            + falseAccepts.ToString(CultureInfo.InvariantCulture)
                            + ", "
                            + (OpenVisionLanguageService.T("Recipe.BatchRunOption.FormatBatchRunDetail.FalseReject") + " ")
                            + falseRejects.ToString(CultureInfo.InvariantCulture)
                            + ", "
                            + (OpenVisionLanguageService.T("Recipe.BatchRunOption.FormatBatchRunDetail.ExecutionError") + " ")
                            + executionErrors.ToString(CultureInfo.InvariantCulture)
                            + ")");
            }

            if (summary.FailCount <= 0)
            {
                return OpenVisionLanguageService.T("Recipe.BatchRunOption.FormatBatchRunDetail.AllSamplesPassed");
            }

            List<VisionPipelineBatchSampleRunResult> failures = runSummary?.Results?
                .Where(result => result != null && !result.Success)
                .Take(2)
                .ToList() ?? new List<VisionPipelineBatchSampleRunResult>();

            if (failures.Count == 0)
            {
                return (OpenVisionLanguageService.T("Recipe.BatchRunOption.FormatBatchRunDetail.Fail") + " ")
                    + summary.FailCount.ToString(CultureInfo.InvariantCulture);
            }

            string failedSamples = string.Join(", ", failures.Select(FormatFailure));
            int remaining = Math.Max(0, summary.FailCount - failures.Count);
            if (remaining > 0)
            {
                failedSamples += " +" + remaining.ToString(CultureInfo.InvariantCulture);
            }

            return (OpenVisionLanguageService.T("Recipe.BatchRunOption.FormatBatchRunDetail.Failed") + " ") + failedSamples;
        }

        private static string FormatFailure(VisionPipelineBatchSampleRunResult result)
        {
            string sample = string.IsNullOrWhiteSpace(result.SampleName) ? "-" : result.SampleName.Trim();
            string step = string.IsNullOrWhiteSpace(result.FailedStep) ? string.Empty : " @ " + result.FailedStep.Trim();
            return sample + step;
        }

        private static IReadOnlyList<OpenVisionRecipeBatchSampleResultOption> BuildSampleResults(VisionPipelineBatchRunSummary runSummary)
        {
            Dictionary<int, VisionPipelineBatchReviewQueueEntry> queueByIndex = (runSummary?.ReviewQueue
                    ?? new List<VisionPipelineBatchReviewQueueEntry>())
                .Where(entry => entry != null)
                .GroupBy(entry => entry.ResultIndex)
                .ToDictionary(group => group.Key, group => group.First());
            List<OpenVisionRecipeBatchSampleResultOption> results = runSummary?.Results?
                .Select((result, index) => new { Result = result, Index = index })
                .Where(item => item.Result != null)
                .Select(item =>
                {
                    queueByIndex.TryGetValue(item.Index, out VisionPipelineBatchReviewQueueEntry entry);
                    return OpenVisionRecipeBatchSampleResultOption.Create(item.Result, entry?.Reasons);
                })
                .ToList() ?? new List<OpenVisionRecipeBatchSampleResultOption>();

            if (results.Count == 0)
            {
                results.Add(OpenVisionRecipeBatchSampleResultOption.CreateEmpty());
            }

            return results;
        }

        public static OpenVisionRecipeBatchRunOption CreateEmpty()
        {
            return new OpenVisionRecipeBatchRunOption(
                OpenVisionLanguageService.T("Recipe.BatchRunOption.CreateEmpty.NoSavedPairCheckRuns"),
                OpenVisionLanguageService.T("Recipe.BatchRunOption.CreateEmpty.RunAPairCheckTo"),
                string.Empty,
                new[] { OpenVisionRecipeBatchSampleResultOption.CreateEmpty() },
                new VisionPipelineBatchRunSummaryStorage.BatchRunStatistics(),
                new VisionPipelineBatchRunSummaryStorage.BatchStepTimingAnalysis(),
                null);
        }
    }

    public sealed class OpenVisionRecipeBatchRunComparisonRow
    {
        private OpenVisionRecipeBatchRunComparisonRow(
            string sampleName,
            string stateText,
            string previousText,
            string currentText,
            string failedStep,
            string sampleImagePath,
            string reviewText,
            bool isComparable,
            bool isRegression,
            bool isRecovered,
            bool isStillFailing)
        {
            SampleName = sampleName ?? string.Empty;
            StateText = string.IsNullOrWhiteSpace(stateText) ? "-" : stateText.Trim();
            PreviousText = string.IsNullOrWhiteSpace(previousText) ? "-" : previousText.Trim();
            CurrentText = string.IsNullOrWhiteSpace(currentText) ? "-" : currentText.Trim();
            FailedStep = failedStep ?? string.Empty;
            SampleImagePath = sampleImagePath ?? string.Empty;
            ReviewText = string.IsNullOrWhiteSpace(reviewText) ? "-" : reviewText.Trim();
            IsComparable = isComparable;
            IsRegression = isRegression;
            IsRecovered = isRecovered;
            IsStillFailing = isStillFailing;
        }

        public string SampleName { get; }

        public string StateText { get; }

        public string PreviousText { get; }

        public string CurrentText { get; }

        public string FailedStep { get; }

        public string SampleImagePath { get; }

        public string ReviewText { get; }

        public bool IsComparable { get; }

        public bool IsRegression { get; }

        public bool IsRecovered { get; }

        public bool IsStillFailing { get; }

        public string DisplayText => StateText + " | " + (string.IsNullOrWhiteSpace(SampleName) ? "-" : SampleName);

        public string DetailText => PreviousText + " -> " + CurrentText;

        public static OpenVisionRecipeBatchRunComparisonRow Create(
            string sampleName,
            VisionPipelineBatchSampleRunResult previous,
            VisionPipelineBatchSampleRunResult current)
        {
            if (previous == null && current == null)
            {
                return CreateEmpty();
            }

            bool previousExists = previous != null;
            bool currentExists = current != null;
            bool previousSuccess = ResolveComparisonSuccess(previous);
            bool currentSuccess = ResolveComparisonSuccess(current);
            string state;
            bool regression = false;
            bool recovered = false;
            bool stillFailing = false;

            if (!previousExists)
            {
                state = currentSuccess ? "NEW OK" : "NEW NG";
                regression = !currentSuccess;
            }
            else if (!currentExists)
            {
                state = "MISSING";
            }
            else if (previousSuccess && !currentSuccess)
            {
                state = "REGRESSION";
                regression = true;
            }
            else if (!previousSuccess && currentSuccess)
            {
                state = "RECOVERED";
                recovered = true;
            }
            else if (!previousSuccess && !currentSuccess)
            {
                state = "STILL NG";
                stillFailing = true;
            }
            else
            {
                state = "OK";
            }

            string failedStep = !string.IsNullOrWhiteSpace(current?.FailedStep)
                ? current.FailedStep
                : previous?.FailedStep ?? string.Empty;
            string sampleImagePath = !string.IsNullOrWhiteSpace(current?.ReportPath)
                ? current.ReportPath
                : previous?.ReportPath ?? string.Empty;
            string review = BuildReviewText(sampleName, state, previous, current, failedStep);

            return new OpenVisionRecipeBatchRunComparisonRow(
                sampleName,
                state,
                FormatResult(previous),
                FormatResult(current),
                failedStep,
                sampleImagePath,
                review,
                previousExists && currentExists,
                regression,
                recovered,
                stillFailing);
        }

        public static OpenVisionRecipeBatchRunComparisonRow CreateEmpty()
        {
            return new OpenVisionRecipeBatchRunComparisonRow(
                OpenVisionLanguageService.T("Recipe.BatchRunComparisonRow.CreateEmpty.NoComparisonResults"),
                "-",
                "-",
                "-",
                string.Empty,
                string.Empty,
                OpenVisionLanguageService.T("Recipe.BatchRunComparisonRow.CreateEmpty.NoBenchmarkComparisonResultIs"),
                false,
                false,
                false,
                false);
        }

        public static OpenVisionRecipeBatchRunComparisonRow CreateNoBaseline(string currentRun)
        {
            return new OpenVisionRecipeBatchRunComparisonRow(
                OpenVisionLanguageService.T("Recipe.BatchRunComparisonRow.CreateNoBaseline.NoBaselineRun"),
                "NO BASELINE",
                "-",
                string.IsNullOrWhiteSpace(currentRun) ? "-" : currentRun,
                string.Empty,
                string.Empty,
                OpenVisionLanguageService.T("Recipe.BatchRunComparisonRow.CreateNoBaseline.RunTheSameValidationSuite"),
                false,
                false,
                false,
                false);
        }

        private static string FormatResult(VisionPipelineBatchSampleRunResult result)
        {
            if (result == null)
            {
                return "-";
            }

            string status;
            if (OpenVisionRecipeBatchSampleResultOption.TryResolveExpectedSuccess(result, out bool expectedSuccess))
            {
                status = OpenVisionRecipeBatchSampleResultOption.FormatJudgmentText(expectedSuccess, result.Success)
                    + " ("
                    + (OpenVisionLanguageService.T("Recipe.BatchRunComparisonRow.FormatResult.Expected") + " ")
                    + (expectedSuccess ? "OK" : "NG")
                    + " → "
                    + (OpenVisionLanguageService.T("Recipe.BatchRunComparisonRow.FormatResult.Actual") + " ")
                    + (result.Success ? "OK" : "NG")
                    + ")";
            }
            else
            {
                status = result.Success ? "OK" : "NG";
            }

            if (!string.IsNullOrWhiteSpace(result.FailedStep))
            {
                status += " @ " + result.FailedStep.Trim();
            }

            return status;
        }

        private static bool ResolveComparisonSuccess(VisionPipelineBatchSampleRunResult result)
        {
            if (result == null)
            {
                return false;
            }

            return OpenVisionRecipeBatchSampleResultOption.TryResolveExpectedSuccess(result, out bool expectedSuccess)
                ? expectedSuccess == result.Success
                : result.Success;
        }

        private static string BuildReviewText(
            string sampleName,
            string state,
            VisionPipelineBatchSampleRunResult previous,
            VisionPipelineBatchSampleRunResult current,
            string failedStep)
        {
            string next;
            if (string.Equals(state, "REGRESSION", StringComparison.OrdinalIgnoreCase)
                || string.Equals(state, "NEW NG", StringComparison.OrdinalIgnoreCase))
            {
                next = OpenVisionLanguageService.T("Recipe.BatchRunComparisonRow.BuildReviewText.NewFailureReviewTheFailed");
            }
            else if (string.Equals(state, "STILL NG", StringComparison.OrdinalIgnoreCase))
            {
                next = OpenVisionLanguageService.T("Recipe.BatchRunComparisonRow.BuildReviewText.PersistentFailureCheckWhetherThe");
            }
            else if (string.Equals(state, "RECOVERED", StringComparison.OrdinalIgnoreCase))
            {
                next = OpenVisionLanguageService.T("Recipe.BatchRunComparisonRow.BuildReviewText.RecoveredSampleKeepTheChange");
            }
            else
            {
                next = OpenVisionLanguageService.T("Recipe.BatchRunComparisonRow.BuildReviewText.NoRegressionPrioritizeRegressionOr");
            }

            return (OpenVisionLanguageService.T("Recipe.SampleRunSummary.FormatSampleAndPipeline.Sample") + " ") + (string.IsNullOrWhiteSpace(sampleName) ? "-" : sampleName)
                + Environment.NewLine
                + "Diff: " + state
                + Environment.NewLine
                + (OpenVisionLanguageService.T("Recipe.BatchRunComparisonRow.BuildReviewText.Previous") + " ") + FormatResult(previous)
                + Environment.NewLine
                + (OpenVisionLanguageService.T("Recipe.BatchRunComparisonRow.BuildReviewText.Current") + " ") + FormatResult(current)
                + Environment.NewLine
                + (OpenVisionLanguageService.T("Recipe.SampleMatrixRow.ReviewText.FailedStep") + " ") + (string.IsNullOrWhiteSpace(failedStep) ? "-" : failedStep)
                + Environment.NewLine
                + (OpenVisionLanguageService.T("Recipe.SampleRunSummary.FromResult.Next") + " ") + next;
        }
    }

    public sealed class OpenVisionRecipeBatchSampleResultOption
    {
        private OpenVisionRecipeBatchSampleResultOption(
            string displayText,
            string detailText,
            string reviewText,
            bool success,
            bool executionCompleted,
            bool hasExpectedOutcome,
            bool expectedSuccess,
            bool judgmentCorrect,
            string failedStep,
            string sampleName,
            string reportPath,
            string sampleImagePath,
            string runReportPath,
            IReadOnlyList<string> reviewReasons)
        {
            DisplayText = displayText ?? string.Empty;
            DetailText = detailText ?? string.Empty;
            ReviewText = reviewText ?? string.Empty;
            Success = success;
            ExecutionCompleted = executionCompleted;
            HasExpectedOutcome = hasExpectedOutcome;
            ExpectedSuccess = expectedSuccess;
            JudgmentCorrect = judgmentCorrect;
            FailedStep = failedStep ?? string.Empty;
            SampleName = sampleName ?? string.Empty;
            ReportPath = reportPath ?? string.Empty;
            SampleImagePath = sampleImagePath ?? string.Empty;
            RunReportPath = runReportPath ?? string.Empty;
            ReviewReasons = reviewReasons ?? Array.Empty<string>();
            ReviewReasonsText = FormatReviewReasons(ReviewReasons, compact: true);
            ReviewReasonsToolTipText = FormatReviewReasons(ReviewReasons, compact: false);
        }

        public string DisplayText { get; }

        public string DetailText { get; }

        public string ReviewText { get; }

        public bool Success { get; }

        public bool ExecutionCompleted { get; }

        public bool HasExpectedOutcome { get; }

        public bool ExpectedSuccess { get; }

        public bool JudgmentCorrect { get; }

        public bool IsFalseAccept => ExecutionCompleted
            && HasExpectedOutcome
            && !JudgmentCorrect
            && !ExpectedSuccess
            && Success;

        public bool IsFalseReject => ExecutionCompleted
            && HasExpectedOutcome
            && !JudgmentCorrect
            && ExpectedSuccess
            && !Success;

        public string FailedStep { get; }

        public string SampleName { get; }

        public string ReportPath { get; }

        // ReportPath predates persisted per-sample run reports and can point to the source image.
        // Keep the explicit paths so a Run History row can reopen its stored drawing evidence.
        public string SampleImagePath { get; }

        public string RunReportPath { get; }

        public IReadOnlyList<string> ReviewReasons { get; }

        public bool IsInReviewQueue => ReviewReasons.Count > 0;

        public string ReviewReasonsText { get; }

        public string ReviewReasonsToolTipText { get; }

        internal static OpenVisionRecipeBatchSampleResultOption Create(
            VisionPipelineBatchSampleRunResult result,
            IReadOnlyList<string> reviewReasons = null)
        {
            if (result == null)
            {
                return CreateEmpty();
            }

            bool hasExpectedOutcome = TryResolveExpectedSuccess(result, out bool expectedSuccess);
            bool executionCompleted = VisionPipelineBatchOutcomeContract.IsExecutionCompleted(result);
            bool hasActualOutcome =
                VisionPipelineBatchOutcomeContract.TryResolveActualSuccess(result, out bool actualSuccess);
            bool displaySuccess = hasExpectedOutcome && hasActualOutcome
                ? actualSuccess
                : result.Success;
            bool judgmentCorrect = hasExpectedOutcome
                && VisionPipelineBatchOutcomeContract.ResolveJudgmentCorrect(result);
            string actualStatus = executionCompleted && hasActualOutcome
                ? (actualSuccess ? "OK" : "NG")
                : "ERROR";
            string judgment = !executionCompleted
                ? "ERROR"
                : hasExpectedOutcome
                    ? FormatJudgmentText(expectedSuccess, actualSuccess)
                    : (displaySuccess ? "OK" : "NG");
            string expectedActual = hasExpectedOutcome
                ? (OpenVisionLanguageService.T("Recipe.BatchSampleResultOption.Create.Expected") + " ")
                    + (expectedSuccess ? "OK" : "NG")
                    + " → "
                    + (OpenVisionLanguageService.T("Recipe.BatchSampleResultOption.Create.Actual") + " ")
                    + actualStatus
                    + " | "
                : string.Empty;
            string display = judgment
                + " | "
                + expectedActual
                + "["
                + (string.IsNullOrWhiteSpace(result.VariantId) ? "Default" : result.VariantId.Trim())
                + "] "
                + (string.IsNullOrWhiteSpace(result.SampleName) ? "-" : result.SampleName.Trim())
                + " | "
                + result.TotalMilliseconds.ToString("0.0", CultureInfo.InvariantCulture)
                + " ms";
            string detail = string.IsNullOrWhiteSpace(result.FailedStep)
                ? OpenVisionLanguageService.T("Recipe.BatchSampleResultOption.Create.NoFailedStep")
                : (OpenVisionLanguageService.T("Recipe.SampleMatrixRow.ReviewText.FailedStep") + " ") + result.FailedStep.Trim();
            if (!string.IsNullOrWhiteSpace(result.Message))
            {
                detail += " | " + result.Message.Trim();
            }

            if (!string.IsNullOrWhiteSpace(result.MetricText))
            {
                detail += " | " + result.MetricText.Trim();
            }

            if (!string.IsNullOrWhiteSpace(result.ExpectedMetricName))
            {
                detail += " | Expected "
                    + result.ExpectedMetricName.Trim()
                    + " ["
                    + (string.IsNullOrWhiteSpace(result.ExpectedMetricMinimum)
                        ? "-∞"
                        : result.ExpectedMetricMinimum.Trim())
                    + ".."
                    + (string.IsNullOrWhiteSpace(result.ExpectedMetricMaximum)
                        ? "+∞"
                        : result.ExpectedMetricMaximum.Trim())
                    + "]";
            }

            if (!string.IsNullOrWhiteSpace(result.FinalLayer))
            {
                detail += " | " + (OpenVisionLanguageService.T("Recipe.BatchSampleResultOption.Create.Final") + " ") + result.FinalLayer.Trim();
            }

            string review = !executionCompleted
                ? OpenVisionLanguageService.T("Recipe.BatchSampleResultOption.Create.ReviewExecutionDidNotComplete")
                : hasExpectedOutcome
                    ? BuildJudgmentReview(expectedSuccess, actualSuccess, result.FailedStep)
                    : result.Success
                    ? OpenVisionLanguageService.T("Recipe.BatchSampleResultOption.Create.ReviewPassedSelectAnNG")
                    : string.IsNullOrWhiteSpace(result.FailedStep)
                        ? OpenVisionLanguageService.T("Recipe.BatchSampleResultOption.Create.ReviewFailedButNoFailed")
                        : OpenVisionLanguageService.T("Recipe.BatchSampleResultOption.Create.ReviewFailedStepSelectedCheck");
            if (!string.IsNullOrWhiteSpace(result.MetricReviewText))
            {
                review += Environment.NewLine + result.MetricReviewText.Trim();
            }

            if (!string.IsNullOrWhiteSpace(result.ActionSummary))
            {
                review += Environment.NewLine + (OpenVisionLanguageService.T("Recipe.BatchSampleResultOption.Create.ActionSummary") + " ") + result.ActionSummary.Trim();
            }

            return new OpenVisionRecipeBatchSampleResultOption(
                display,
                detail,
                review,
                displaySuccess,
                executionCompleted,
                hasExpectedOutcome,
                expectedSuccess,
                judgmentCorrect,
                result.FailedStep,
                result.SampleName,
                string.IsNullOrWhiteSpace(result.ReportPath) ? result.SampleImagePath : result.ReportPath,
                result.SampleImagePath,
                result.RunReportPath,
                reviewReasons);
        }

        public static OpenVisionRecipeBatchSampleResultOption CreateEmpty()
        {
            return new OpenVisionRecipeBatchSampleResultOption(
                OpenVisionLanguageService.T("Recipe.BatchSampleResultOption.CreateEmpty.NoSampleResults"),
                OpenVisionLanguageService.T("Recipe.BatchSampleResultOption.CreateEmpty.SelectAPairCheckRun"),
                OpenVisionLanguageService.T("Recipe.BatchSampleResultOption.CreateEmpty.ReviewSelectASavedRun"),
                true,
                true,
                false,
                true,
                true,
                string.Empty,
                string.Empty,
                string.Empty,
                string.Empty,
                string.Empty,
                Array.Empty<string>());
        }

        private static string FormatReviewReasons(IReadOnlyList<string> reasons, bool compact)
        {
            if (reasons == null || reasons.Count == 0)
            {
                return string.Empty;
            }

            IEnumerable<string> visibleReasons = compact ? reasons.Take(3) : reasons;
            string suffix = compact && reasons.Count > 3
                ? " +" + (reasons.Count - 3).ToString(CultureInfo.InvariantCulture)
                : string.Empty;
            return (OpenVisionLanguageService.T("Recipe.BatchSampleResultOption.FormatReviewReasons.ReviewQueue") + " ")
                + string.Join(" · ", visibleReasons.Select(FormatReviewReason))
                + suffix;
        }

        private static string FormatReviewReason(string reason)
        {
            if (string.Equals(reason, "execution-error", StringComparison.Ordinal))
            {
                return OpenVisionLanguageService.T("Recipe.BatchSampleResultOption.FormatReviewReason.ExecutionError");
            }

            if (string.Equals(reason, "runtime-failure", StringComparison.Ordinal))
            {
                return OpenVisionLanguageService.T("Recipe.BatchSampleResultOption.FormatReviewReason.RuntimeFailure");
            }

            if (string.Equals(reason, "false-accept", StringComparison.Ordinal))
            {
                return OpenVisionLanguageService.T("Recipe.BatchSampleResultOption.FormatReviewReason.FalseAccept");
            }

            if (string.Equals(reason, "false-reject", StringComparison.Ordinal))
            {
                return OpenVisionLanguageService.T("Recipe.BatchSampleResultOption.FormatReviewReason.FalseReject");
            }

            if (string.Equals(reason, "evidence-gap", StringComparison.Ordinal))
            {
                return OpenVisionLanguageService.T("Recipe.BatchSampleResultOption.FormatReviewReason.DrawingEvidenceMissing");
            }

            if (reason?.StartsWith("metric-min:", StringComparison.Ordinal) == true)
            {
                return (OpenVisionLanguageService.T("Recipe.BatchSampleResultOption.FormatReviewReason.Minimum") + " ") + reason.Substring("metric-min:".Length);
            }

            if (reason?.StartsWith("metric-max:", StringComparison.Ordinal) == true)
            {
                return (OpenVisionLanguageService.T("Recipe.BatchSampleResultOption.FormatReviewReason.Maximum") + " ") + reason.Substring("metric-max:".Length);
            }

            if (reason?.StartsWith("hash-audit:", StringComparison.Ordinal) == true)
            {
                return (OpenVisionLanguageService.T("Recipe.BatchSampleResultOption.FormatReviewReason.HashAudit") + " ") + reason.Substring("hash-audit:".Length);
            }

            return reason ?? string.Empty;
        }

        internal static bool TryResolveExpectedSuccess(
            VisionPipelineBatchSampleRunResult result,
            out bool expectedSuccess)
        {
            return VisionPipelineBatchOutcomeContract.TryResolveExpectedSuccess(
                result,
                out expectedSuccess);
        }

        internal static string FormatJudgmentText(bool expectedSuccess, bool actualSuccess)
        {
            if (expectedSuccess)
            {
                return actualSuccess
                    ? OpenVisionLanguageService.T("Recipe.BatchSampleResultOption.FormatJudgmentText.CorrectAccept")
                    : OpenVisionLanguageService.T("Workbench.History.FalseReject");
            }

            return actualSuccess
                ? OpenVisionLanguageService.T("Workbench.History.FalseAccept")
                : OpenVisionLanguageService.T("Recipe.BatchSampleResultOption.FormatJudgmentText.CorrectReject");
        }

        private static string BuildJudgmentReview(
            bool expectedSuccess,
            bool actualSuccess,
            string failedStep)
        {
            if (expectedSuccess == actualSuccess)
            {
                return OpenVisionLanguageService.T("Recipe.BatchSampleResultOption.BuildJudgmentReview.ReviewExpectedOutcomeMatchesThe");
            }

            if (!expectedSuccess)
            {
                return OpenVisionLanguageService.T("Recipe.BatchSampleResultOption.BuildJudgmentReview.ReviewFalseAcceptExpectedNG");
            }

            return string.IsNullOrWhiteSpace(failedStep)
                ? OpenVisionLanguageService.T("Recipe.BatchSampleResultOption.BuildJudgmentReview.ReviewFalseRejectExpectedOK")
                : OpenVisionLanguageService.T("Recipe.BatchSampleResultOption.BuildJudgmentReview.ReviewFalseRejectReviewThe");
        }
    }

    public sealed class OpenVisionRecipeSampleOption
    {
        internal OpenVisionRecipeSampleOption(VisionPipelineSampleCatalogItem sample)
        {
            Sample = sample;
            SampleName = sample?.SampleName ?? string.Empty;
            PipelinePath = sample?.PipelineFullPath ?? string.Empty;
            DisplayText = FormatDisplayText(sample);
            DetailText = sample?.RecipeGuideText ?? string.Empty;
            AcceptanceSummaryText = FormatAcceptanceSummary(sample);
        }

        internal VisionPipelineSampleCatalogItem Sample { get; }

        public string SampleName { get; }

        public string PipelinePath { get; }

        public string DisplayText { get; }

        public string DetailText { get; }

        public string AcceptanceSummaryText { get; }

        private static string FormatDisplayText(VisionPipelineSampleCatalogItem sample)
        {
            if (sample == null)
            {
                return "-";
            }

            string source = string.IsNullOrWhiteSpace(sample.CatalogSourceId) ? "sample" : sample.CatalogSourceId;
            return "[" + source + "] " + sample.SampleName;
        }

        private static string FormatAcceptanceSummary(VisionPipelineSampleCatalogItem sample)
        {
            if (sample == null)
            {
                return "-";
            }

            List<string> lines = new List<string>
            {
                (OpenVisionLanguageService.T("Recipe.SampleRunSummary.FormatSampleAndPipeline.Sample") + " ") + Shorten(sample.SampleName, 48),
                (OpenVisionLanguageService.T("Recipe.SampleOption.FormatAcceptanceSummary.Mode") + " ") + (string.IsNullOrWhiteSpace(sample.ValidationMode) ? "-" : sample.ValidationMode.Trim()),
                (OpenVisionLanguageService.T("Recipe.SampleOption.FormatAcceptanceSummary.Expected") + " ") + (string.IsNullOrWhiteSpace(sample.ExpectedText) ? "-" : sample.ExpectedText)
            };

            if (sample.HasPair)
            {
                lines.Add((OpenVisionLanguageService.T("Recipe.SampleOption.FormatAcceptanceSummary.Pair") + " ") + sample.PairText);
            }

            string checkGuide = sample.CheckGuideText;
            if (!string.IsNullOrWhiteSpace(checkGuide) && checkGuide != "-")
            {
                lines.Add(checkGuide);
            }

            string fixGuide = sample.FixGuideText;
            if (!string.IsNullOrWhiteSpace(fixGuide) && fixGuide != "-")
            {
                lines.Add(fixGuide);
            }

            return string.Join(Environment.NewLine, lines);
        }

        private static string Shorten(string value, int maxLength)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return "-";
            }

            string text = value.Trim();
            if (text.Length <= maxLength)
            {
                return text;
            }

            return text.Substring(0, Math.Max(1, maxLength - 3)) + "...";
        }
    }
}
