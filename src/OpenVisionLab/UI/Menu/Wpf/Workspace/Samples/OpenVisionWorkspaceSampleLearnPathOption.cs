using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace OpenVisionLab
{
    internal sealed class OpenVisionWorkspaceSampleLearnPathOption
    {
        private OpenVisionWorkspaceSampleLearnPathOption(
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
            return OpenVisionWorkspaceSampleLearnPathClassifier.Matches(Id, sample);
        }

        public static IReadOnlyList<OpenVisionWorkspaceSampleLearnPathOption> Create(
            IReadOnlyList<VisionPipelineSampleCatalogItem> samples)
        {
            IReadOnlyList<VisionPipelineSampleCatalogItem> source = samples ?? Array.Empty<VisionPipelineSampleCatalogItem>();
            List<OpenVisionWorkspaceSampleLearnPathOption> options = new List<OpenVisionWorkspaceSampleLearnPathOption>
            {
                new OpenVisionWorkspaceSampleLearnPathOption(
                    "all",
                    OpenVisionLanguageService.T("Workspace.SampleLearnPath.All"),
                    OpenVisionLanguageService.T("Workspace.SampleLearnPath.AllDescription"),
                    source.Count)
            };

            AddIfNotEmpty(options, source, "preprocess", OpenVisionLanguageService.T("Workspace.SampleLearnPath.Preprocess"), OpenVisionLanguageService.T("Workspace.SampleLearnPath.PreprocessDescription"));
            AddIfNotEmpty(options, source, "threshold", OpenVisionLanguageService.T("Workspace.SampleLearnPath.Threshold"), OpenVisionLanguageService.T("Workspace.SampleLearnPath.ThresholdDescription"));
            AddIfNotEmpty(options, source, "filter", OpenVisionLanguageService.T("Workspace.SampleLearnPath.Filter"), OpenVisionLanguageService.T("Workspace.SampleLearnPath.FilterDescription"));
            AddIfNotEmpty(options, source, "morphology", OpenVisionLanguageService.T("Workspace.SampleLearnPath.Morphology"), OpenVisionLanguageService.T("Workspace.SampleLearnPath.MorphologyDescription"));
            AddIfNotEmpty(options, source, "edge-detection", OpenVisionLanguageService.T("Workspace.SampleLearnPath.EdgeDetection"), OpenVisionLanguageService.T("Workspace.SampleLearnPath.EdgeDetectionDescription"));
            AddIfNotEmpty(options, source, "geometry", OpenVisionLanguageService.T("Workspace.SampleLearnPath.Geometry"), OpenVisionLanguageService.T("Workspace.SampleLearnPath.GeometryDescription"));
            AddIfNotEmpty(options, source, "matching", OpenVisionLanguageService.T("Workspace.SampleLearnPath.Matching"), OpenVisionLanguageService.T("Workspace.SampleLearnPath.MatchingDescription"));
            AddIfNotEmpty(options, source, "template-matching", OpenVisionLanguageService.T("Workspace.SampleLearnPath.Template"), OpenVisionLanguageService.T("Workspace.SampleLearnPath.TemplateDescription"));
            AddIfNotEmpty(options, source, "edge-matching", OpenVisionLanguageService.T("Workspace.SampleLearnPath.Edge"), OpenVisionLanguageService.T("Workspace.SampleLearnPath.EdgeDescription"));
            AddIfNotEmpty(options, source, "feature-matching", OpenVisionLanguageService.T("Workspace.SampleLearnPath.Feature"), OpenVisionLanguageService.T("Workspace.SampleLearnPath.FeatureDescription"));
            AddIfNotEmpty(options, source, "blob", OpenVisionLanguageService.T("Workspace.SampleLearnPath.Blob"), OpenVisionLanguageService.T("Workspace.SampleLearnPath.BlobDescription"));
            AddIfNotEmpty(options, source, "contour", OpenVisionLanguageService.T("Workspace.SampleLearnPath.Contour"), OpenVisionLanguageService.T("Workspace.SampleLearnPath.ContourDescription"));
            AddIfNotEmpty(options, source, "line", OpenVisionLanguageService.T("Workspace.SampleLearnPath.Line"), OpenVisionLanguageService.T("Workspace.SampleLearnPath.LineDescription"));
            AddIfNotEmpty(options, source, "mean", OpenVisionLanguageService.T("Workspace.SampleLearnPath.Mean"), OpenVisionLanguageService.T("Workspace.SampleLearnPath.MeanDescription"));
            AddIfNotEmpty(options, source, "color-hsv", OpenVisionLanguageService.T("Workspace.SampleLearnPath.Hsv"), OpenVisionLanguageService.T("Workspace.SampleLearnPath.HsvDescription"));
            AddIfNotEmpty(options, source, "pair", OpenVisionLanguageService.T("Workspace.SampleLearnPath.Pair"), OpenVisionLanguageService.T("Workspace.SampleLearnPath.PairDescription"));

            return options;
        }

        private static void AddIfNotEmpty(
            ICollection<OpenVisionWorkspaceSampleLearnPathOption> options,
            IReadOnlyList<VisionPipelineSampleCatalogItem> samples,
            string id,
            string displayName,
            string description)
        {
            int count = samples.Count(sample => OpenVisionWorkspaceSampleLearnPathClassifier.Matches(id, sample));
            if (count <= 0)
            {
                return;
            }

            options.Add(new OpenVisionWorkspaceSampleLearnPathOption(id, displayName, description, count));
        }

    }

    internal static class OpenVisionWorkspaceSampleLearnPathClassifier
    {
        public static bool Matches(string learnPathId, VisionPipelineSampleCatalogItem sample)
        {
            if (sample == null)
            {
                return false;
            }

            string id = string.IsNullOrWhiteSpace(learnPathId) ? "all" : learnPathId.Trim();
            if (string.Equals(id, "all", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            string flow = sample.ToolFlowText ?? string.Empty;
            string category = sample.Category ?? string.Empty;
            string name = sample.SampleName ?? string.Empty;
            string goal = sample.Goal ?? string.Empty;

            if (string.Equals(id, "matching", StringComparison.OrdinalIgnoreCase))
            {
                return ContainsAny(flow, category, string.Empty, string.Empty, "Matching", "FeatureMatching", "EdgeBased", "Template matching", "Feature matching");
            }

            if (string.Equals(id, "template-matching", StringComparison.OrdinalIgnoreCase))
            {
                return ContainsAny(flow, category, name, goal, "TemplateMatching", "Template Matching", "Image Matching")
                    || (ContainsAny(flow, category, name, goal, "Matching")
                        && !ContainsAny(flow, category, name, goal, "Feature", "EdgeBased", "Edge Based"));
            }

            if (string.Equals(id, "edge-matching", StringComparison.OrdinalIgnoreCase))
            {
                return ContainsAny(flow, category, name, goal, "EdgeBased", "Edge Based", "EdgeBasedMatching");
            }

            if (string.Equals(id, "feature-matching", StringComparison.OrdinalIgnoreCase))
            {
                return ContainsAny(flow, category, name, goal, "FeatureMatching", "Feature Matching", "Feature");
            }

            if (string.Equals(id, "preprocess", StringComparison.OrdinalIgnoreCase))
            {
                return ContainsAny(flow, string.Empty, string.Empty, string.Empty, "Threshold", "Filter", "Morphology", "EdgeDetection")
                    || ContainsAny(category, name, goal, string.Empty, "Preprocess", "Binary", "Clean");
            }

            if (string.Equals(id, "threshold", StringComparison.OrdinalIgnoreCase))
            {
                return ContainsAny(category, name, string.Empty, string.Empty, "Threshold");
            }

            if (string.Equals(id, "filter", StringComparison.OrdinalIgnoreCase))
            {
                return ContainsAny(category, name, string.Empty, string.Empty, "Filter");
            }

            if (string.Equals(id, "morphology", StringComparison.OrdinalIgnoreCase))
            {
                return ContainsAny(category, name, string.Empty, string.Empty, "Morphology");
            }

            if (string.Equals(id, "edge-detection", StringComparison.OrdinalIgnoreCase))
            {
                return ContainsAny(category, name, string.Empty, string.Empty, "EdgeDetection");
            }

            if (string.Equals(id, "geometry", StringComparison.OrdinalIgnoreCase))
            {
                return ContainsAny(flow, category, name, goal, "RotateScale", "RotateAndScale", "Resize");
            }

            if (string.Equals(id, "blob", StringComparison.OrdinalIgnoreCase))
            {
                return ContainsAny(category, name, string.Empty, string.Empty, "Blob");
            }

            if (string.Equals(id, "contour", StringComparison.OrdinalIgnoreCase))
            {
                return ContainsAny(category, name, string.Empty, string.Empty, "Contour");
            }

            if (string.Equals(id, "line", StringComparison.OrdinalIgnoreCase))
            {
                return ContainsAny(category, name, string.Empty, string.Empty, "Line");
            }

            if (string.Equals(id, "mean", StringComparison.OrdinalIgnoreCase))
            {
                return ContainsAny(flow, category, name, goal, "Mean", "Brightness", "Histogram");
            }

            if (string.Equals(id, "color-hsv", StringComparison.OrdinalIgnoreCase))
            {
                return ContainsAny(flow, category, name, goal, "HSV", "Color range", "ColorPatch", "Color Patch");
            }

            if (string.Equals(id, "pair", StringComparison.OrdinalIgnoreCase))
            {
                return sample.HasPair;
            }

            return true;
        }

        private static bool ContainsAny(
            string first,
            string second,
            string third,
            string fourth,
            params string[] tokens)
        {
            foreach (string token in tokens)
            {
                if (Contains(first, token)
                    || Contains(second, token)
                    || Contains(third, token)
                    || Contains(fourth, token))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool Contains(string text, string token)
        {
            return !string.IsNullOrWhiteSpace(text)
                && !string.IsNullOrWhiteSpace(token)
                && text.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
