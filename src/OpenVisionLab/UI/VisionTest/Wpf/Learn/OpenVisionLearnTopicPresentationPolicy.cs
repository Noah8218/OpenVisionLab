using System;

namespace OpenVisionLab
{
    [Flags]
    internal enum OpenVisionLearnTopicGuideUpdates
    {
        None = 0,
        Foundation = 1,
        MatChannel = 2,
        Brightness = 4,
        Filtering = 8,
        Morphology = 16,
        Blob = 32,
        Contour = 64,
        EdgeLine = 128,
        LineDistance = 256,
        LayerRecipe = 512,
        MetricsAcceptance = 1024,
        Arithmetic = 2048,
        Geometry = 4096,
        ColorHsv = 8192
    }

    internal readonly struct OpenVisionLearnTopicPresentation
    {
        public OpenVisionLearnTopicPresentation(
            OpenVisionLearnTopicMetadata topic,
            string subtitle,
            bool isPracticeWorkflowExpanded,
            OpenVisionLearnTopicGuideUpdates guideUpdates)
        {
            TopicIndex = topic.Index;
            Title = topic.Title;
            Subtitle = subtitle ?? string.Empty;
            PracticeText = topic.PracticeText;
            IsPracticeWorkflowExpanded = isPracticeWorkflowExpanded;
            GuideUpdates = guideUpdates;
        }

        public OpenVisionLearnTopicIndex TopicIndex { get; }

        public string Title { get; }

        public string Subtitle { get; }

        public string PracticeText { get; }

        public bool IsPracticeWorkflowExpanded { get; }

        public OpenVisionLearnTopicGuideUpdates GuideUpdates { get; }

        public bool ShowColorHsvTopic => TopicIndex == OpenVisionLearnTopicIndex.ColorHsv;

        public bool ShowLayerRecipeTopic => TopicIndex == OpenVisionLearnTopicIndex.LayerRecipe;

        public bool ShowMetricsAcceptanceTopic => TopicIndex == OpenVisionLearnTopicIndex.MetricsAcceptance;

        public bool ShowAnimationLegend => true;
    }

    /// <summary>
    /// Resolves Learn topic metadata into presentation state without owning WPF controls.
    /// The Window applies the state and keeps the existing topic View/Presenter owners.
    /// </summary>
    internal sealed class OpenVisionLearnTopicPresentationPolicy
    {
        public OpenVisionLearnTopicPresentation Resolve(int selectedTopicIndex)
        {
            OpenVisionLearnTopicMetadata topic = OpenVisionLearnTopicCatalog.Resolve(selectedTopicIndex);
            return new OpenVisionLearnTopicPresentation(
                topic,
                ResolveSubtitle(topic.Index),
                IsPracticeWorkflowExpanded(topic.Index),
                ResolveGuideUpdates(topic.Index));
        }

        private static string ResolveSubtitle(OpenVisionLearnTopicIndex topicIndex)
        {
            return topicIndex switch
            {
                OpenVisionLearnTopicIndex.Curriculum => OpenVisionLanguageService.T("Learn.OpenVisionLearnTopicPresentationPolicy.Text01"),
                OpenVisionLearnTopicIndex.BrightnessAndHistogram => OpenVisionLanguageService.T("Learn.OpenVisionLearnTopicPresentationPolicy.Text02"),
                OpenVisionLearnTopicIndex.Filtering => OpenVisionLanguageService.T("Learn.OpenVisionLearnTopicPresentationPolicy.Text03"),
                OpenVisionLearnTopicIndex.Morphology => OpenVisionLanguageService.T("Learn.OpenVisionLearnTopicPresentationPolicy.Text04"),
                OpenVisionLearnTopicIndex.Blob => OpenVisionLanguageService.T("Learn.OpenVisionLearnTopicPresentationPolicy.Text05"),
                OpenVisionLearnTopicIndex.Contour => OpenVisionLanguageService.T("Learn.OpenVisionLearnTopicPresentationPolicy.Text06"),
                OpenVisionLearnTopicIndex.EdgeDetection => OpenVisionLanguageService.T("Learn.OpenVisionLearnTopicPresentationPolicy.Text07"),
                OpenVisionLearnTopicIndex.LineDistance => OpenVisionLanguageService.T("Learn.OpenVisionLearnTopicPresentationPolicy.Text08"),
                OpenVisionLearnTopicIndex.Matching => OpenVisionLanguageService.T("Learn.OpenVisionLearnTopicPresentationPolicy.Text09"),
                OpenVisionLearnTopicIndex.FeatureMatching => OpenVisionLanguageService.T("Learn.OpenVisionLearnTopicPresentationPolicy.Text10"),
                OpenVisionLearnTopicIndex.LayerRecipe => OpenVisionLanguageService.T("Learn.OpenVisionLearnTopicPresentationPolicy.Text11"),
                OpenVisionLearnTopicIndex.MetricsAcceptance => OpenVisionLanguageService.T("Learn.OpenVisionLearnTopicPresentationPolicy.Text12"),
                OpenVisionLearnTopicIndex.Arithmetic => OpenVisionLanguageService.T("Learn.OpenVisionLearnTopicPresentationPolicy.Text13"),
                OpenVisionLearnTopicIndex.GeometryTransform => OpenVisionLanguageService.T("Learn.OpenVisionLearnTopicPresentationPolicy.Text14"),
                OpenVisionLearnTopicIndex.ColorHsv => OpenVisionLanguageService.T("Learn.OpenVisionLearnTopicPresentationPolicy.Text15"),
                OpenVisionLearnTopicIndex.EdgeBasedMatching => OpenVisionLanguageService.T("Learn.OpenVisionLearnTopicPresentationPolicy.Text16"),
                _ => OpenVisionLanguageService.T("Learn.OpenVisionLearnTopicPresentationPolicy.Text17")
            };
        }

        private static bool IsPracticeWorkflowExpanded(OpenVisionLearnTopicIndex topicIndex)
        {
            return topicIndex is not OpenVisionLearnTopicIndex.Blob
                and not OpenVisionLearnTopicIndex.Matching
                and not OpenVisionLearnTopicIndex.FeatureMatching
                and not OpenVisionLearnTopicIndex.EdgeBasedMatching
                and not OpenVisionLearnTopicIndex.MetricsAcceptance;
        }

        private static OpenVisionLearnTopicGuideUpdates ResolveGuideUpdates(OpenVisionLearnTopicIndex topicIndex)
        {
            return topicIndex switch
            {
                OpenVisionLearnTopicIndex.Curriculum => OpenVisionLearnTopicGuideUpdates.Foundation | OpenVisionLearnTopicGuideUpdates.MatChannel,
                OpenVisionLearnTopicIndex.BrightnessAndHistogram => OpenVisionLearnTopicGuideUpdates.Brightness,
                OpenVisionLearnTopicIndex.Filtering => OpenVisionLearnTopicGuideUpdates.Filtering,
                OpenVisionLearnTopicIndex.Morphology => OpenVisionLearnTopicGuideUpdates.Morphology,
                OpenVisionLearnTopicIndex.Blob => OpenVisionLearnTopicGuideUpdates.Blob,
                OpenVisionLearnTopicIndex.Contour => OpenVisionLearnTopicGuideUpdates.Contour,
                OpenVisionLearnTopicIndex.EdgeDetection => OpenVisionLearnTopicGuideUpdates.EdgeLine,
                OpenVisionLearnTopicIndex.LineDistance => OpenVisionLearnTopicGuideUpdates.LineDistance,
                OpenVisionLearnTopicIndex.LayerRecipe => OpenVisionLearnTopicGuideUpdates.LayerRecipe,
                OpenVisionLearnTopicIndex.MetricsAcceptance => OpenVisionLearnTopicGuideUpdates.MetricsAcceptance,
                OpenVisionLearnTopicIndex.Arithmetic => OpenVisionLearnTopicGuideUpdates.Arithmetic,
                OpenVisionLearnTopicIndex.GeometryTransform => OpenVisionLearnTopicGuideUpdates.Geometry,
                OpenVisionLearnTopicIndex.ColorHsv => OpenVisionLearnTopicGuideUpdates.ColorHsv,
                _ => OpenVisionLearnTopicGuideUpdates.None
            };
        }
    }
}
