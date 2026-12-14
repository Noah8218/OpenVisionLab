using System;
using System.Collections.Generic;
using System.Linq;
using static OpenVisionLab.DEFINE;

namespace OpenVisionLab
{
    /// <summary>
    /// Learn window topic index map shared by OpenVisionLearnWindow and Tool Learn button entry points.
    /// Values map directly to OpenVisionLearnWindow topic switch indexes.
    /// Some tool areas intentionally share a topic (for example Mean and Histogram both use Brightness + histogram coverage).
    /// </summary>
    public enum OpenVisionLearnTopicIndex : int
    {
        Curriculum = 0,
        BrightnessAndHistogram = 1,
        Mean = BrightnessAndHistogram,
        Histogram = BrightnessAndHistogram,
        Threshold = 2,
        Filtering = 3,
        Morphology = 4,
        Blob = 5,
        Contour = 6,
        EdgeDetection = 7,
        LineDistance = 8,
        Matching = 9,
        FeatureMatching = 10,
        LayerRecipe = 11,
        EdgeBasedMatching = 12,
        MetricsAcceptance = 13,
        Arithmetic = 14,
        GeometryTransform = 15,
        ColorHsv = 16,
    }

    public sealed class OpenVisionLearnTopicMetadata
    {
        private readonly string title;
        private readonly string practiceText;
        private readonly string practiceTextKey;

        public OpenVisionLearnTopicMetadata(OpenVisionLearnTopicIndex index, string document, string practicePathId, string practiceText, string title = null)
        {
            Index = index;
            this.title = title;
            Document = document;
            PracticePathId = practicePathId;
            this.practiceText = practiceText;
        }

        internal static OpenVisionLearnTopicMetadata FromPracticeKey(
            OpenVisionLearnTopicIndex index, string document, string practicePathId, string practiceTextKey) =>
            new OpenVisionLearnTopicMetadata(index, document, practicePathId, practiceText: null, practiceTextKey: practiceTextKey);

        private OpenVisionLearnTopicMetadata(
            OpenVisionLearnTopicIndex index, string document, string practicePathId, string practiceText, string practiceTextKey, string title = null)
            : this(index, document, practicePathId, practiceText, title)
        {
            this.practiceTextKey = practiceTextKey;
        }

        private static string GetTopicTitle(OpenVisionLearnTopicIndex index)
        {
            return index switch
            {
                OpenVisionLearnTopicIndex.Curriculum => OpenVisionLanguageService.T("Learn.Topic.Curriculum.Title"),
                OpenVisionLearnTopicIndex.BrightnessAndHistogram => OpenVisionLanguageService.T("Learn.Topic.BrightnessAndHistogram.Title"),
                OpenVisionLearnTopicIndex.Threshold => OpenVisionLanguageService.T("Learn.Topic.Threshold.Title"),
                OpenVisionLearnTopicIndex.Filtering => OpenVisionLanguageService.T("Learn.Topic.Filtering.Title"),
                OpenVisionLearnTopicIndex.Morphology => OpenVisionLanguageService.T("Learn.Topic.Morphology.Title"),
                OpenVisionLearnTopicIndex.Blob => OpenVisionLanguageService.T("Learn.Topic.Blob.Title"),
                OpenVisionLearnTopicIndex.Contour => OpenVisionLanguageService.T("Learn.Topic.Contour.Title"),
                OpenVisionLearnTopicIndex.EdgeDetection => OpenVisionLanguageService.T("Learn.Topic.EdgeDetection.Title"),
                OpenVisionLearnTopicIndex.LineDistance => OpenVisionLanguageService.T("Learn.Topic.LineDistance.Title"),
                OpenVisionLearnTopicIndex.Matching => OpenVisionLanguageService.T("Learn.Topic.Matching.Title"),
                OpenVisionLearnTopicIndex.FeatureMatching => OpenVisionLanguageService.T("Learn.Topic.FeatureMatching.Title"),
                OpenVisionLearnTopicIndex.LayerRecipe => OpenVisionLanguageService.T("Learn.Topic.LayerRecipe.Title"),
                OpenVisionLearnTopicIndex.EdgeBasedMatching => OpenVisionLanguageService.T("Learn.Topic.EdgeBasedMatching.Title"),
                OpenVisionLearnTopicIndex.MetricsAcceptance => OpenVisionLanguageService.T("Learn.Topic.MetricsAcceptance.Title"),
                OpenVisionLearnTopicIndex.Arithmetic => OpenVisionLanguageService.T("Learn.Topic.Arithmetic.Title"),
                OpenVisionLearnTopicIndex.GeometryTransform => OpenVisionLanguageService.T("Learn.Topic.GeometryTransform.Title"),
                OpenVisionLearnTopicIndex.ColorHsv => OpenVisionLanguageService.T("Learn.Topic.ColorHsv.Title"),
                _ => index.ToString()
            };
        }

        public OpenVisionLearnTopicIndex Index { get; }

        public string Title => title ?? GetTopicTitle(Index);

        public string Document { get; }

        public string PracticePathId { get; }

        public string PracticeText => practiceTextKey == null ? practiceText : OpenVisionLanguageService.T(practiceTextKey);
    }

    public static class OpenVisionLearnTopicCatalog
    {
        private static readonly IReadOnlyList<OpenVisionLearnTopicMetadata> All = new List<OpenVisionLearnTopicMetadata>
        {
            OpenVisionLearnTopicMetadata.FromPracticeKey(OpenVisionLearnTopicIndex.Curriculum, "OPENVISIONLAB_LEARN_CURRICULUM.md", "all",
                "Learn.OpenVisionLearnTopics.Text01"),
            OpenVisionLearnTopicMetadata.FromPracticeKey(OpenVisionLearnTopicIndex.BrightnessAndHistogram, "LEARN_MEAN.md", "mean",
                "Learn.OpenVisionLearnTopics.Text02"),
            OpenVisionLearnTopicMetadata.FromPracticeKey(OpenVisionLearnTopicIndex.Threshold, "LEARN_THRESHOLD.md", "threshold",
                "Learn.OpenVisionLearnTopics.Text03"),
            OpenVisionLearnTopicMetadata.FromPracticeKey(OpenVisionLearnTopicIndex.Filtering, "LEARN_FILTER.md", "filter",
                "Learn.OpenVisionLearnTopics.Text04"),
            OpenVisionLearnTopicMetadata.FromPracticeKey(OpenVisionLearnTopicIndex.Morphology, "LEARN_MORPHOLOGY.md", "morphology",
                "Learn.OpenVisionLearnTopics.Text05"),
            OpenVisionLearnTopicMetadata.FromPracticeKey(OpenVisionLearnTopicIndex.Blob, "LEARN_BLOB.md", "blob",
                "Learn.OpenVisionLearnTopics.Text06"),
            OpenVisionLearnTopicMetadata.FromPracticeKey(OpenVisionLearnTopicIndex.Contour, "LEARN_CONTOUR.md", "contour",
                "Learn.OpenVisionLearnTopics.Text07"),
            OpenVisionLearnTopicMetadata.FromPracticeKey(OpenVisionLearnTopicIndex.EdgeDetection, "LEARN_EDGE_DETECTION.md", "edge-detection",
                "Learn.OpenVisionLearnTopics.Text08"),
            OpenVisionLearnTopicMetadata.FromPracticeKey(OpenVisionLearnTopicIndex.LineDistance, "LEARN_LINE.md", "line",
                "Learn.OpenVisionLearnTopics.Text09"),
            OpenVisionLearnTopicMetadata.FromPracticeKey(OpenVisionLearnTopicIndex.Matching, "LEARN_MATCHING.md", "template-matching",
                "Learn.OpenVisionLearnTopics.Text10"),
            OpenVisionLearnTopicMetadata.FromPracticeKey(OpenVisionLearnTopicIndex.FeatureMatching, "LEARN_FEATURE_MATCHING.md", "feature-matching",
                "Learn.OpenVisionLearnTopics.Text11"),
            OpenVisionLearnTopicMetadata.FromPracticeKey(OpenVisionLearnTopicIndex.LayerRecipe, "LEARN_PIPELINE_LAYER_ROUTING.md", "all",
                "Learn.OpenVisionLearnTopics.Text12"),
            OpenVisionLearnTopicMetadata.FromPracticeKey(OpenVisionLearnTopicIndex.EdgeBasedMatching, "LEARN_EDGE_BASED_MATCHING.md", "edge-matching",
                "Learn.OpenVisionLearnTopics.Text13"),
            OpenVisionLearnTopicMetadata.FromPracticeKey(OpenVisionLearnTopicIndex.MetricsAcceptance, "LEARN_METRICS_ACCEPTANCE.md", "all",
                "Learn.OpenVisionLearnTopics.Text14"),
            OpenVisionLearnTopicMetadata.FromPracticeKey(OpenVisionLearnTopicIndex.Arithmetic, "LEARN_ARITHMETIC.md", "preprocess",
                "Learn.OpenVisionLearnTopics.Text15"),
            OpenVisionLearnTopicMetadata.FromPracticeKey(OpenVisionLearnTopicIndex.GeometryTransform, "LEARN_GEOMETRY_TRANSFORM.md", "geometry",
                "Learn.OpenVisionLearnTopics.Text16"),
            OpenVisionLearnTopicMetadata.FromPracticeKey(OpenVisionLearnTopicIndex.ColorHsv, "LEARN_COLOR_HSV.md", "color-hsv",
                "Learn.OpenVisionLearnTopics.Text17")
        };

        public static IReadOnlyList<string> TopicTitles => All.Select(topic => topic.Title).ToArray();

        public static string ResolveTitle(int index)
        {
            return Resolve(index).Title;
        }

        public static OpenVisionLearnTopicMetadata Resolve(int index)
        {
            return Resolve((OpenVisionLearnTopicIndex)NormalizeTopicIndex(index));
        }

        public static OpenVisionLearnTopicMetadata Resolve(OpenVisionLearnTopicIndex index)
        {
            int idx = Math.Clamp((int)index, 0, All.Count - 1);
            OpenVisionLearnTopicMetadata topic = All[idx];
            return topic;
        }

        public static int NormalizeTopicIndex(int index)
        {
            int maxTopicIndex = (int)OpenVisionLearnTopicIndex.ColorHsv;
            return index >= (int)OpenVisionLearnTopicIndex.Curriculum && index <= maxTopicIndex ? index : (int)OpenVisionLearnTopicIndex.Threshold;
        }

        public static bool TryResolveForTool(VISION_MENU menu, out OpenVisionLearnTopicIndex topicIndex)
        {
            switch (menu)
            {
                case VISION_MENU.Morphology:
                    topicIndex = OpenVisionLearnTopicIndex.Morphology;
                    return true;
                case VISION_MENU.Filter:
                    topicIndex = OpenVisionLearnTopicIndex.Filtering;
                    return true;
                case VISION_MENU.Arithmetic:
                    topicIndex = OpenVisionLearnTopicIndex.Arithmetic;
                    return true;
                case VISION_MENU.EdgeDetection:
                    topicIndex = OpenVisionLearnTopicIndex.EdgeDetection;
                    return true;
                case VISION_MENU.Blob:
                    topicIndex = OpenVisionLearnTopicIndex.Blob;
                    return true;
                case VISION_MENU.Contour:
                    topicIndex = OpenVisionLearnTopicIndex.Contour;
                    return true;
                case VISION_MENU.Matching:
                    topicIndex = OpenVisionLearnTopicIndex.Matching;
                    return true;
                case VISION_MENU.EdgeBasedMatching:
                    topicIndex = OpenVisionLearnTopicIndex.EdgeBasedMatching;
                    return true;
                case VISION_MENU.Line:
                    topicIndex = OpenVisionLearnTopicIndex.LineDistance;
                    return true;
                case VISION_MENU.RotateAndScale:
                case VISION_MENU.AffineTransform:
                    topicIndex = OpenVisionLearnTopicIndex.GeometryTransform;
                    return true;
                case VISION_MENU.Histogram:
                    topicIndex = OpenVisionLearnTopicIndex.Histogram;
                    return true;
                case VISION_MENU.LocalSpotRange:
                case VISION_MENU.GrayRegionStatistics:
                case VISION_MENU.Mean:
                    topicIndex = OpenVisionLearnTopicIndex.Mean;
                    return true;
                case VISION_MENU.LabColorRange:
                case VISION_MENU.HsvRange:
                case VISION_MENU.HSV:
                    topicIndex = OpenVisionLearnTopicIndex.ColorHsv;
                    return true;
                case VISION_MENU.FeatureMatching:
                    topicIndex = OpenVisionLearnTopicIndex.FeatureMatching;
                    return true;
                case VISION_MENU.Pipeline:
                    topicIndex = OpenVisionLearnTopicIndex.LayerRecipe;
                    return true;
                case VISION_MENU.Threshold:
                    topicIndex = OpenVisionLearnTopicIndex.Threshold;
                    return true;
                default:
                    topicIndex = OpenVisionLearnTopicIndex.Curriculum;
                    return false;
            }
        }

        public static bool TryResolveForToolType(string toolType, out OpenVisionLearnTopicIndex topicIndex)
        {
            switch ((toolType ?? string.Empty).Trim().ToLowerInvariant())
            {
                case "threshold":
                    topicIndex = OpenVisionLearnTopicIndex.Threshold;
                    return true;
                case "filter":
                    topicIndex = OpenVisionLearnTopicIndex.Filtering;
                    return true;
                case "morphology":
                    topicIndex = OpenVisionLearnTopicIndex.Morphology;
                    return true;
                case "arithmetic":
                    topicIndex = OpenVisionLearnTopicIndex.Arithmetic;
                    return true;
                case "edgedetection":
                    topicIndex = OpenVisionLearnTopicIndex.EdgeDetection;
                    return true;
                case "blob":
                    topicIndex = OpenVisionLearnTopicIndex.Blob;
                    return true;
                case "contour":
                    topicIndex = OpenVisionLearnTopicIndex.Contour;
                    return true;
                case "line":
                case "linegauge":
                case "linedistance":
                case "linedistancegauge":
                case "lineintersection":
                case "lineintersectiongauge":
                    topicIndex = OpenVisionLearnTopicIndex.LineDistance;
                    return true;
                case "matching":
                case "templatematching":
                    topicIndex = OpenVisionLearnTopicIndex.Matching;
                    return true;
                case "edgebasedmatching":
                case "edgebasedtemplatematching":
                case "edgetemplatematching":
                    topicIndex = OpenVisionLearnTopicIndex.EdgeBasedMatching;
                    return true;
                case "feature":
                case "featurematching":
                case "sift":
                    topicIndex = OpenVisionLearnTopicIndex.FeatureMatching;
                    return true;
                case "localspotrange":
                case "grayregionstatistics":
                case "mean":
                case "histogram":
                    topicIndex = OpenVisionLearnTopicIndex.BrightnessAndHistogram;
                    return true;
                case "rotatescale":
                case "rotateandscale":
                case "affine":
                case "affinematrix":
                case "affinetransform":
                    topicIndex = OpenVisionLearnTopicIndex.GeometryTransform;
                    return true;
                case "labcolorrange":
                case "hsvrange":
                case "hsv":
                    topicIndex = OpenVisionLearnTopicIndex.ColorHsv;
                    return true;
                default:
                    topicIndex = OpenVisionLearnTopicIndex.Curriculum;
                    return false;
            }
        }
    }
}
