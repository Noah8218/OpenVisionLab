using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace OpenVisionLab
{
    internal sealed class OpenVisionWorkspaceSamplePairDecisionGuide
    {
        public static readonly OpenVisionWorkspaceSamplePairDecisionGuide Empty =
            new OpenVisionWorkspaceSamplePairDecisionGuide(false, string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, string.Empty);

        public OpenVisionWorkspaceSamplePairDecisionGuide(
            bool hasGuide,
            string summaryText,
            string metricText,
            string checklistText,
            string nextActionText,
            string workflowText,
            string pairReviewText)
        {
            HasGuide = hasGuide;
            SummaryText = summaryText ?? string.Empty;
            MetricText = metricText ?? string.Empty;
            ChecklistText = checklistText ?? string.Empty;
            NextActionText = nextActionText ?? string.Empty;
            WorkflowText = workflowText ?? string.Empty;
            PairReviewText = pairReviewText ?? string.Empty;
        }

        public bool HasGuide { get; }
        public string SummaryText { get; }
        public string MetricText { get; }
        public string ChecklistText { get; }
        public string NextActionText { get; }
        public string WorkflowText { get; }
        public string PairReviewText { get; }
    }

    internal static class OpenVisionWorkspaceSamplePairDecisionGuidePresenter
    {
        public static OpenVisionWorkspaceSamplePairDecisionGuide Create(
            VisionPipelineSampleCatalogItem selectedSample,
            IReadOnlyList<VisionPipelineSampleCatalogItem> pairSamples)
        {
            if (selectedSample == null || pairSamples == null || pairSamples.Count <= 1)
            {
                return OpenVisionWorkspaceSamplePairDecisionGuide.Empty;
            }

            List<VisionPipelineSampleCatalogItem> counterparts = ResolveCounterparts(selectedSample, pairSamples);
            if (counterparts.Count == 0)
            {
                return OpenVisionWorkspaceSamplePairDecisionGuide.Empty;
            }

            string group = string.IsNullOrWhiteSpace(selectedSample.PairGroup)
                ? OpenVisionLanguageService.T("Workspace.SamplePair.ThisPair")
                : selectedSample.PairGroup.Trim();
            string selectedRole = FormatRole(selectedSample);
            string counterpartRoles = string.Join(", ", counterparts.Take(2).Select(FormatRoleAndName));

            string summary = string.Format(
                CultureInfo.CurrentCulture,
                OpenVisionLanguageService.T("Workspace.SamplePair.SelectedReferenceFormat"),
                selectedRole,
                group);

            string metric = BuildMetricSeparationText(selectedSample, counterparts);
            string checklist = BuildValidationChecklistText(selectedSample, counterparts);
            string nextAction = BuildNextActionText(selectedSample, counterparts);
            string pairReview = BuildPairReviewText(selectedSample, counterparts);
            string workflow = string.Format(
                CultureInfo.CurrentCulture,
                OpenVisionLanguageService.T("Workspace.SamplePair.ReviewOrderFormat"),
                counterpartRoles);

            return new OpenVisionWorkspaceSamplePairDecisionGuide(true, summary, metric, checklist, nextAction, workflow, pairReview);
        }

        private static List<VisionPipelineSampleCatalogItem> ResolveCounterparts(
            VisionPipelineSampleCatalogItem selectedSample,
            IReadOnlyList<VisionPipelineSampleCatalogItem> pairSamples)
        {
            bool selectedIsOk = IsOkReference(selectedSample);
            bool selectedIsNg = IsNgReference(selectedSample);
            return pairSamples
                .Where(item => item != null && !ReferenceEquals(item, selectedSample))
                .Where(item =>
                    selectedIsOk
                        ? IsNgReference(item)
                        : selectedIsNg
                            ? IsOkReference(item)
                            : true)
                .OrderBy(item => IsOkReference(item) ? 0 : 1)
                .ThenBy(item => item.SampleName, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        private static string BuildMetricSeparationText(
            VisionPipelineSampleCatalogItem selectedSample,
            IReadOnlyList<VisionPipelineSampleCatalogItem> counterparts)
        {
            List<string> comparisons = new List<string>();
            foreach (VisionPipelineSampleCatalogItem counterpart in counterparts.Take(2))
            {
                Dictionary<string, VisionPipelineSampleExpectedMetric> selectedMetrics = selectedSample.ExpectedMetrics
                    .Where(metric => metric != null && !string.IsNullOrWhiteSpace(metric.Name))
                    .GroupBy(metric => metric.Name.Trim(), StringComparer.OrdinalIgnoreCase)
                    .ToDictionary(group => group.Key, group => group.First(), StringComparer.OrdinalIgnoreCase);
                Dictionary<string, VisionPipelineSampleExpectedMetric> counterpartMetrics = counterpart.ExpectedMetrics
                    .Where(metric => metric != null && !string.IsNullOrWhiteSpace(metric.Name))
                    .GroupBy(metric => metric.Name.Trim(), StringComparer.OrdinalIgnoreCase)
                    .ToDictionary(group => group.Key, group => group.First(), StringComparer.OrdinalIgnoreCase);

                List<string> commonNames = selectedMetrics.Keys
                    .Where(counterpartMetrics.ContainsKey)
                    .Take(3)
                    .ToList();

                if (commonNames.Count == 0)
                {
                    comparisons.Add(FormatReferenceRange(selectedSample) + " / " + FormatReferenceRange(counterpart));
                    continue;
                }

                foreach (string metricName in commonNames)
                {
                    comparisons.Add(string.Format(
                        CultureInfo.CurrentCulture,
                        "{0}: {1} {2} / {3} {4}",
                        FormatMetricName(metricName),
                        FormatRole(selectedSample),
                        FormatMetricRange(selectedMetrics[metricName]),
                        FormatRole(counterpart),
                        FormatMetricRange(counterpartMetrics[metricName])));
                }
            }

            if (comparisons.Count == 0)
            {
                return OpenVisionLanguageService.T("Workspace.SamplePair.CompareMetrics");
            }

            return OpenVisionLanguageService.T("Workspace.SamplePair.SeparatingMetricsPrefix") + " " + string.Join("; ", comparisons);
        }

        private static string BuildValidationChecklistText(
            VisionPipelineSampleCatalogItem selectedSample,
            IReadOnlyList<VisionPipelineSampleCatalogItem> counterparts)
        {
            List<string> metricNames = ResolveDecisionMetricNames(selectedSample, counterparts);
            string metrics = metricNames.Count == 0
                ? OpenVisionLanguageService.T("Workspace.SamplePair.ResultMetrics")
                : string.Join(", ", metricNames.Take(4).Select(FormatMetricName));
            string okReference = FormatReferenceList(new[] { selectedSample }.Concat(counterparts).Where(IsOkReference));
            string ngReference = FormatReferenceList(new[] { selectedSample }.Concat(counterparts).Where(IsNgReference));

            if (string.IsNullOrWhiteSpace(okReference))
            {
                okReference = OpenVisionLanguageService.T("Workspace.SamplePair.OkReference");
            }

            if (string.IsNullOrWhiteSpace(ngReference))
            {
                ngReference = OpenVisionLanguageService.T("Workspace.SamplePair.NgReference");
            }

            return string.Format(
                CultureInfo.CurrentCulture,
                OpenVisionLanguageService.T("Workspace.SamplePair.ChecklistFormat"),
                okReference,
                ngReference,
                metrics);
        }

        private static string BuildNextActionText(
            VisionPipelineSampleCatalogItem selectedSample,
            IReadOnlyList<VisionPipelineSampleCatalogItem> counterparts)
        {
            List<string> metricNames = ResolveDecisionMetricNames(selectedSample, counterparts);
            string metrics = metricNames.Count == 0
                ? OpenVisionLanguageService.T("Workspace.SamplePair.ResultMetrics")
                : string.Join(", ", metricNames.Take(4).Select(FormatMetricName));
            string counterpartReference = FormatReferenceList(counterparts);
            if (string.IsNullOrWhiteSpace(counterpartReference))
            {
                counterpartReference = OpenVisionLanguageService.T("Workspace.SamplePair.OppositeReference");
            }

            if (IsOkReference(selectedSample))
            {
                return string.Format(
                    CultureInfo.CurrentCulture,
                    OpenVisionLanguageService.T("Workspace.SamplePair.NextNgFormat"),
                    counterpartReference,
                    metrics);
            }

            if (IsNgReference(selectedSample))
            {
                return string.Format(
                    CultureInfo.CurrentCulture,
                    OpenVisionLanguageService.T("Workspace.SamplePair.NextOkFormat"),
                    counterpartReference,
                    metrics);
            }

            return OpenVisionLanguageService.T("Workspace.SamplePair.NextGeneric");
        }

        private static string BuildPairReviewText(
            VisionPipelineSampleCatalogItem selectedSample,
            IReadOnlyList<VisionPipelineSampleCatalogItem> counterparts)
        {
            string selectedReference = FormatRoleAndName(selectedSample);
            string counterpartReference = FormatReferenceList(counterparts);
            if (string.IsNullOrWhiteSpace(counterpartReference))
            {
                counterpartReference = OpenVisionLanguageService.T("Workspace.SamplePair.OppositeReference");
            }

            List<string> metricNames = ResolveDecisionMetricNames(selectedSample, counterparts);
            string metrics = metricNames.Count == 0
                ? OpenVisionLanguageService.T("Workspace.SamplePair.ResultMetrics")
                : string.Join(", ", metricNames.Take(4).Select(FormatMetricName));
            string group = string.IsNullOrWhiteSpace(selectedSample.PairGroup)
                ? OpenVisionLanguageService.T("Workspace.SamplePair.ThisPair")
                : selectedSample.PairGroup.Trim();

            return string.Format(
                CultureInfo.CurrentCulture,
                OpenVisionLanguageService.T("Workspace.SamplePair.SummaryFormat"),
                selectedReference,
                counterpartReference,
                group,
                metrics);
        }

        private static List<string> ResolveDecisionMetricNames(
            VisionPipelineSampleCatalogItem selectedSample,
            IReadOnlyList<VisionPipelineSampleCatalogItem> counterparts)
        {
            HashSet<string> selectedMetricNames = new HashSet<string>(
                selectedSample.ExpectedMetrics
                    .Where(metric => metric != null && !string.IsNullOrWhiteSpace(metric.Name))
                    .Select(metric => metric.Name.Trim()),
                StringComparer.OrdinalIgnoreCase);
            if (selectedMetricNames.Count == 0)
            {
                return new List<string>();
            }

            HashSet<string> counterpartMetricNames = new HashSet<string>(
                counterparts
                    .Where(item => item != null)
                    .SelectMany(item => item.ExpectedMetrics)
                    .Where(metric => metric != null && !string.IsNullOrWhiteSpace(metric.Name))
                    .Select(metric => metric.Name.Trim()),
                StringComparer.OrdinalIgnoreCase);

            List<string> commonNames = selectedMetricNames
                .Where(counterpartMetricNames.Contains)
                .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
                .ToList();
            return commonNames.Count > 0
                ? commonNames
                : selectedMetricNames.OrderBy(name => name, StringComparer.OrdinalIgnoreCase).ToList();
        }

        private static string FormatReferenceList(IEnumerable<VisionPipelineSampleCatalogItem> samples)
        {
            List<string> names = samples
                .Where(item => item != null)
                .Select(FormatRoleAndName)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Take(3)
                .ToList();
            return names.Count == 0 ? string.Empty : string.Join(", ", names);
        }

        private static string FormatReferenceRange(VisionPipelineSampleCatalogItem sample)
        {
            return string.Format(
                CultureInfo.CurrentCulture,
                "{0} {1}",
                FormatRole(sample),
                string.IsNullOrWhiteSpace(sample.ExpectedText) ? "-" : sample.ExpectedText);
        }

        private static string FormatMetricRange(VisionPipelineSampleExpectedMetric metric)
        {
            string minimum = metric.Minimum?.Trim() ?? string.Empty;
            string maximum = metric.Maximum?.Trim() ?? string.Empty;
            if (!string.IsNullOrWhiteSpace(minimum) && !string.IsNullOrWhiteSpace(maximum))
            {
                return string.Equals(minimum, maximum, StringComparison.OrdinalIgnoreCase)
                    ? minimum
                    : minimum + "~" + maximum;
            }

            if (!string.IsNullOrWhiteSpace(minimum))
            {
                return ">= " + minimum;
            }

            if (!string.IsNullOrWhiteSpace(maximum))
            {
                return "<= " + maximum;
            }

            return "-";
        }

        private static string FormatMetricName(string metricName)
        {
            string name = metricName?.Trim() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(name))
            {
                return "-";
            }

            string key = "PipelineReview.Metric." + name;
            string localized = OpenVisionLanguageService.T(key);
            return string.IsNullOrWhiteSpace(localized) || string.Equals(localized, key, StringComparison.Ordinal)
                ? VisionPipelineKnownMetrics.GetDisplayName(name)
                : localized;
        }

        private static string FormatRoleAndName(VisionPipelineSampleCatalogItem item)
        {
            return FormatRole(item) + " " + item.SampleName;
        }

        private static string FormatRole(VisionPipelineSampleCatalogItem item)
        {
            if (IsNgReference(item))
            {
                return OpenVisionLanguageService.T("Workbench.Status.Ng");
            }

            if (IsOkReference(item))
            {
                return OpenVisionLanguageService.T("Workbench.Status.Ok");
            }

            return OpenVisionLanguageService.T("Workspace.SamplePair.Reference");
        }

        private static bool IsOkReference(VisionPipelineSampleCatalogItem item)
        {
            return item != null
                && !item.ExpectsFailure
                && string.Equals(item.PairRole?.Trim(), "Good", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsNgReference(VisionPipelineSampleCatalogItem item)
        {
            return item != null
                && (item.ExpectsFailure
                    || string.Equals(item.PairRole?.Trim(), "Bad", StringComparison.OrdinalIgnoreCase));
        }

    }
}
