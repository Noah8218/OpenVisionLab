using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace OpenVisionLab
{
    internal sealed class OpenVisionWorkspaceSampleFocusOption
    {
        private OpenVisionWorkspaceSampleFocusOption(
            string id,
            string displayName,
            string description,
            int sampleCount)
        {
            Id = id ?? string.Empty;
            DisplayName = displayName ?? string.Empty;
            Description = description ?? string.Empty;
            SampleCount = sampleCount;
        }

        public string Id { get; }
        public string DisplayName { get; }
        public string Description { get; }
        public int SampleCount { get; }

        public string SampleCountText => string.Format(
            CultureInfo.CurrentCulture,
            OpenVisionLanguageService.T("Workspace.SampleFocus.CountFormat"),
            SampleCount);

        public bool Matches(VisionPipelineSampleCatalogItem sample)
        {
            return Matches(Id, sample);
        }

        public static IReadOnlyList<OpenVisionWorkspaceSampleFocusOption> Create(
            IReadOnlyList<VisionPipelineSampleCatalogItem> samples)
        {
            IReadOnlyList<VisionPipelineSampleCatalogItem> source = samples ?? Array.Empty<VisionPipelineSampleCatalogItem>();
            List<OpenVisionWorkspaceSampleFocusOption> options = new List<OpenVisionWorkspaceSampleFocusOption>
            {
                new OpenVisionWorkspaceSampleFocusOption(
                    "all",
                    OpenVisionLanguageService.T("Workspace.SampleFocus.All"),
                    OpenVisionLanguageService.T("Workspace.SampleFocus.AllDescription"),
                    source.Count)
            };

            AddIfNotEmpty(options, source, "battery", OpenVisionLanguageService.T("Workspace.SampleFocus.Battery"), OpenVisionLanguageService.T("Workspace.SampleFocus.BatteryDescription"));
            AddIfNotEmpty(options, source, "display", OpenVisionLanguageService.T("Workspace.SampleFocus.Display"), OpenVisionLanguageService.T("Workspace.SampleFocus.DisplayDescription"));
            AddIfNotEmpty(options, source, "semiconductor", OpenVisionLanguageService.T("Workspace.SampleFocus.Semiconductor"), OpenVisionLanguageService.T("Workspace.SampleFocus.SemiconductorDescription"));
            AddIfNotEmpty(options, source, "field", OpenVisionLanguageService.T("Workspace.SampleFocus.Field"), OpenVisionLanguageService.T("Workspace.SampleFocus.FieldDescription"));
            AddIfNotEmpty(options, source, "matching", OpenVisionLanguageService.T("Workspace.SampleFocus.Matching"), OpenVisionLanguageService.T("Workspace.SampleFocus.MatchingDescription"));
            AddIfNotEmpty(options, source, "blob", OpenVisionLanguageService.T("Workspace.SampleFocus.Blob"), OpenVisionLanguageService.T("Workspace.SampleFocus.BlobDescription"));
            AddIfNotEmpty(options, source, "contour", OpenVisionLanguageService.T("Workspace.SampleFocus.Contour"), OpenVisionLanguageService.T("Workspace.SampleFocus.ContourDescription"));
            AddIfNotEmpty(options, source, "line", OpenVisionLanguageService.T("Workspace.SampleFocus.Measure"), OpenVisionLanguageService.T("Workspace.SampleFocus.MeasureDescription"));
            AddIfNotEmpty(options, source, "mean", OpenVisionLanguageService.T("Workspace.SampleFocus.Brightness"), OpenVisionLanguageService.T("Workspace.SampleFocus.BrightnessDescription"));

            return options;
        }

        public static bool Matches(string focusId, VisionPipelineSampleCatalogItem sample)
        {
            if (sample == null)
            {
                return false;
            }

            string id = string.IsNullOrWhiteSpace(focusId) ? "all" : focusId.Trim();
            if (string.Equals(id, "all", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            string category = sample.Category ?? string.Empty;
            string flow = sample.ToolFlowText ?? string.Empty;
            string name = sample.SampleName ?? string.Empty;
            string goal = sample.Goal ?? string.Empty;

            if (string.Equals(id, "battery", StringComparison.OrdinalIgnoreCase))
            {
                return ContainsAny(category, name, goal, "Secondary Battery", "Battery_");
            }

            if (string.Equals(id, "display", StringComparison.OrdinalIgnoreCase))
            {
                return ContainsAny(category, name, goal, "Display", "Display_");
            }

            if (string.Equals(id, "semiconductor", StringComparison.OrdinalIgnoreCase))
            {
                return ContainsAny(category, name, goal, "Semiconductor", "Semiconductor_");
            }

            if (string.Equals(id, "field", StringComparison.OrdinalIgnoreCase))
            {
                return string.Equals(sample.ValidationMode?.Trim(), "Explore", StringComparison.OrdinalIgnoreCase)
                    && ContainsAny(category, name, goal, "Product Field", "Field_", "field");
            }

            return OpenVisionWorkspaceSampleLearnPathClassifier.Matches(id, sample)
                || ContainsAny(flow, category, goal, id);
        }

        private static void AddIfNotEmpty(
            ICollection<OpenVisionWorkspaceSampleFocusOption> options,
            IReadOnlyList<VisionPipelineSampleCatalogItem> samples,
            string id,
            string displayName,
            string description)
        {
            int count = samples.Count(sample => Matches(id, sample));
            if (count <= 0)
            {
                return;
            }

            options.Add(new OpenVisionWorkspaceSampleFocusOption(id, displayName, description, count));
        }

        private static bool ContainsAny(string first, string second, string third, params string[] tokens)
        {
            return tokens.Any(token => Contains(first, token) || Contains(second, token) || Contains(third, token));
        }

        private static bool Contains(string text, string token)
        {
            return !string.IsNullOrWhiteSpace(text)
                && !string.IsNullOrWhiteSpace(token)
                && text.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0;
        }

    }
}
