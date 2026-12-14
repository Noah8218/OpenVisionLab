using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace OpenVisionLab
{
    internal sealed class OpenVisionWorkspaceSampleCatalogSourceOption
    {
        private OpenVisionWorkspaceSampleCatalogSourceOption(
            VisionPipelineSampleCatalogSourceKind sourceKind,
            string displayName,
            string description,
            int sampleCount)
        {
            SourceKind = sourceKind;
            DisplayName = displayName ?? string.Empty;
            Description = description ?? string.Empty;
            SampleCount = sampleCount;
        }

        public VisionPipelineSampleCatalogSourceKind SourceKind { get; }
        public string DisplayName { get; }
        public string Description { get; }
        public int SampleCount { get; }

        public string Id => SourceKind switch
        {
            VisionPipelineSampleCatalogSourceKind.Public => "public",
            VisionPipelineSampleCatalogSourceKind.LocalLegacy => "local-legacy",
            VisionPipelineSampleCatalogSourceKind.Product => "product",
            _ => "unknown"
        };

        public string SampleCountText => string.Format(
            CultureInfo.CurrentCulture,
            OpenVisionLanguageService.T("Workspace.SampleCatalog.CountFormat"),
            SampleCount);

        public bool Matches(VisionPipelineSampleCatalogItem sample)
        {
            return sample != null && sample.CatalogSourceKind == SourceKind;
        }

        public static IReadOnlyList<OpenVisionWorkspaceSampleCatalogSourceOption> Create(
            IReadOnlyList<VisionPipelineSampleCatalogItem> samples)
        {
            IReadOnlyList<VisionPipelineSampleCatalogItem> source = samples ?? Array.Empty<VisionPipelineSampleCatalogItem>();
            List<OpenVisionWorkspaceSampleCatalogSourceOption> options = new List<OpenVisionWorkspaceSampleCatalogSourceOption>();
            AddIfNotEmpty(
                options,
                source,
                VisionPipelineSampleCatalogSourceKind.Public,
                OpenVisionLanguageService.T("Workspace.SampleCatalog.Public"),
                OpenVisionLanguageService.T("Workspace.SampleCatalog.PublicDescription"));
            AddIfNotEmpty(
                options,
                source,
                VisionPipelineSampleCatalogSourceKind.Product,
                OpenVisionLanguageService.T("Workspace.SampleCatalog.Product"),
                OpenVisionLanguageService.T("Workspace.SampleCatalog.ProductDescription"));
            AddIfNotEmpty(
                options,
                source,
                VisionPipelineSampleCatalogSourceKind.LocalLegacy,
                OpenVisionLanguageService.T("Workspace.SampleCatalog.LocalLegacy"),
                OpenVisionLanguageService.T("Workspace.SampleCatalog.LocalLegacyDescription"));
            return options;
        }

        private static void AddIfNotEmpty(
            ICollection<OpenVisionWorkspaceSampleCatalogSourceOption> options,
            IReadOnlyList<VisionPipelineSampleCatalogItem> samples,
            VisionPipelineSampleCatalogSourceKind sourceKind,
            string displayName,
            string description)
        {
            int count = samples.Count(sample => sample != null && sample.CatalogSourceKind == sourceKind);
            if (count <= 0)
            {
                return;
            }

            options.Add(new OpenVisionWorkspaceSampleCatalogSourceOption(sourceKind, displayName, description, count));
        }

    }
}
