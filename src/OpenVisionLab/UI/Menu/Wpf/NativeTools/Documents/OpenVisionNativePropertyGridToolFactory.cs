using OpenVisionLab.Vision2D.Property;
using OpenVisionLab.Vision2D.Tool;
using OpenCvSharp;
using OpenVisionLab.Core;
using OpenVisionLab.Composition;
using OpenVisionLab.Contracts;
using OpenVisionLab.Vision._1._Tools.OpenCV;
using System;
using System.Windows;

namespace OpenVisionLab
{
    internal static class OpenVisionNativePropertyGridToolFactory
    {
        // PropertyGrid tools stay model-driven: edit the property model and let the grid bridge create the UI.
        public static OpenVisionNativeToolDocument CreateBlob(IDisplayManager displayManager, bool forWorkbench = false)
        {
            BlobProperty property = OpenVisionToolOpenProfiler.Measure(
                "CreateBlobProperty",
                () => forWorkbench ? OpenVisionNativeToolPropertySessionStore.LoadExisting("Blob_1", new BlobProperty("Blob_1")) : OpenVisionNativeToolPropertySessionStore.GetRepositoryProperty(
                    "Blob_1",
                    repository => repository.Blobs,
                    () => new BlobProperty("Blob_1")));
            return CreatePropertyGridDocument(
                displayManager,
                "Blob",
                "Blob_Preview",
                property,
                item => VisionToolCompositionService.CreateBlobToolViewModel(item),
                presenter => new BlobToolWpfView(presenter),
                null,
                VisionToolAreaVerificationCriteriaText.CreateBlob,
                OpenVisionNativeToolPreviewExecutor.CaptureBlobPreview, forWorkbench);
        }

        public static OpenVisionNativeToolDocument CreateContour(IDisplayManager displayManager, bool forWorkbench = false)
        {
            ContourProperty property = OpenVisionToolOpenProfiler.Measure(
                "CreateContourProperty",
                () => forWorkbench ? OpenVisionNativeToolPropertySessionStore.LoadExisting("Contour_1", new ContourProperty("Contour_1")) : OpenVisionNativeToolPropertySessionStore.GetRepositoryProperty(
                    "Contour_1",
                    repository => repository.Contours,
                    () => new ContourProperty("Contour_1")));
            return CreatePropertyGridDocument(
                displayManager,
                "Contour",
                "Contour_Preview",
                property,
                item => VisionToolCompositionService.CreateContourToolViewModel(item),
                presenter => new ContourToolWpfView(presenter),
                null,
                VisionToolAreaVerificationCriteriaText.CreateContour,
                OpenVisionNativeToolPreviewExecutor.CaptureContourPreview, forWorkbench);
        }

        public static OpenVisionNativeToolDocument CreateAffineTransform(IDisplayManager displayManager, bool forWorkbench = false)
        {
            AffineTransformProperty property = OpenVisionToolOpenProfiler.Measure(
                "CreateAffineTransformProperty",
                () => forWorkbench ? OpenVisionNativeToolPropertySessionStore.LoadExisting("AffineTransform_1", new AffineTransformProperty("AffineTransform_1")) : OpenVisionNativeToolPropertySessionStore.GetOrLoad(
                    "AffineTransform_1",
                    () => new AffineTransformProperty("AffineTransform_1")));
            return CreatePropertyGridDocument(
                displayManager,
                "AffineTransform",
                "AffineTransform_Preview",
                property,
                item => VisionToolCompositionService.CreateAffineTransformToolViewModel(item),
                presenter => new AffineTransformToolWpfView(presenter),
                null,
                capturePreview: OpenVisionNativeToolPreviewExecutor.CaptureAffineTransformPreview, forWorkbench: forWorkbench);
        }

        public static OpenVisionNativeToolDocument CreateMatching(IDisplayManager displayManager, bool forWorkbench = false)
        {
            MatchingProperty property = OpenVisionToolOpenProfiler.Measure(
                "CreateMatchingProperty",
                () => forWorkbench ? LoadNativeProperty(new MatchingProperty("Matching_1")) : OpenVisionNativeToolPropertySessionStore.GetRepositoryProperty(
                    "Matching_1",
                    repository => repository.Matchings,
                    () => new MatchingProperty("Matching_1")));
            return CreateTemplatePropertyGridDocument(
                displayManager,
                "Matching",
                "Matching_Preview",
                property,
                item => VisionToolCompositionService.CreateMatchingToolViewModel(item),
                presenter => new MatchingToolWpfView(presenter),
                OpenVisionNativeToolPreviewExecutor.CaptureMatchingPreview, forWorkbench, () => property.ImageTemplate);
        }

        public static OpenVisionNativeToolDocument CreateEdgeBasedMatching(IDisplayManager displayManager, bool forWorkbench = false)
        {
            EdgeBasedMatchingProperty property = OpenVisionToolOpenProfiler.Measure(
                "CreateEdgeBasedMatchingProperty",
                () => forWorkbench ? LoadNativeProperty(new EdgeBasedMatchingProperty("EdgeBasedMatching_1")) : OpenVisionNativeToolPropertySessionStore.GetRepositoryProperty(
                    "EdgeBasedMatching_1",
                    repository => repository.EdgeBasedMatchings,
                    () => new EdgeBasedMatchingProperty("EdgeBasedMatching_1")));
            return CreateTemplatePropertyGridDocument(
                displayManager,
                "EdgeBasedMatching",
                "EdgeBasedMatching_Preview",
                property,
                item => VisionToolCompositionService.CreateEdgeBasedMatchingToolViewModel(item),
                presenter => new EdgeBasedMatchingToolWpfView(presenter),
                OpenVisionNativeToolPreviewExecutor.CaptureEdgeBasedMatchingPreview, forWorkbench, () => property.ImageTemplate);
        }

        public static OpenVisionNativeToolDocument CreateFeatureMatching(IDisplayManager displayManager, bool forWorkbench = false)
        {
            FeatureMatchingProperty property = OpenVisionToolOpenProfiler.Measure(
                "CreateFeatureMatchingProperty",
                () => forWorkbench ? LoadNativeProperty(new FeatureMatchingProperty("Feature_1")) : OpenVisionNativeToolPropertySessionStore.GetRepositoryProperty(
                    "Feature_1",
                    repository => repository.Features,
                    () => new FeatureMatchingProperty("Feature_1")));
            return CreateTemplatePropertyGridDocument(
                displayManager,
                "FeatureMatching",
                "FeatureMatching_Preview",
                property,
                item => VisionToolCompositionService.CreateFeatureMatchingToolViewModel(item),
                presenter => new FeatureMatchingToolWpfView(presenter),
                OpenVisionNativeToolPreviewExecutor.CaptureFeatureMatchingPreview, forWorkbench, () => property.ImageTemplate);
        }

        private static OpenVisionNativeToolDocument CreatePropertyGridDocument<TView, TProperty>(
            IDisplayManager displayManager,
            string toolName,
            string defaultOutputLayer,
            TProperty property,
            Func<TProperty, IPropertyGridToolViewModel<TProperty>> createViewModel,
            Func<VisionToolPropertyGridPresenter<TProperty>, TView> createView,
            Func<Mat, TView, VisionToolResult> executePreview,
            Func<TProperty, string> createDisplaySummary = null,
            Func<TView, OpenVisionNativePreviewOperation> capturePreview = null,
            bool forWorkbench = false)
            where TView : FrameworkElement, ISingleInputVisionToolWpfView
            where TProperty : OpenCvPropertyBase
        {
            IPropertyGridToolViewModel<TProperty> viewModel = OpenVisionToolOpenProfiler.Measure("CreatePropertyGridViewModel", () => createViewModel(property));
            VisionToolPropertyGridPresenter<TProperty> activePresenter = null;
            OpenVisionNativeToolDocument document = null;
            document = OpenVisionToolOpenProfiler.Measure(
                "CreatePropertyGridDocument",
                () => OpenVisionNativePropertyGridToolDocumentBuilder.Create(
                displayManager,
                new OpenVisionNativePropertyGridToolDescriptor<TView, TProperty>(
                    toolName,
                    defaultOutputLayer,
                    property,
                    viewModel.CreateProperty,
                    () => createDisplaySummary == null ? viewModel.Summary : createDisplaySummary(property),
                    presenter => { activePresenter = presenter; return createView(presenter); },
                    executePreview,
                    persistSelectedObject: () => document?.RecordParameterChange(() => OpenVisionNativeToolPropertySessionStore.Save(toolName, property)),
                    capturePreview: capturePreview)));
            ConfigureParameterState(document, property, forWorkbench, () => activePresenter.NotifyParametersRestored());
            return ApplyLoadFailureStatus(document, property.NAME);
        }

        private static OpenVisionNativeToolDocument CreateTemplatePropertyGridDocument<TView, TProperty>(
            IDisplayManager displayManager,
            string toolName,
            string defaultOutputLayer,
            TProperty property,
            Func<TProperty, ITemplateBackedPropertyGridToolViewModel<TProperty>> createViewModel,
            Func<VisionToolPropertyGridPresenter<TProperty>, TView> createView,
            Func<TView, Func<TProperty>, Func<string, Mat, System.Windows.Media.ImageSource, bool>, OpenVisionNativePreviewOperation> capturePreview,
            bool forWorkbench, Func<Mat> getTemplateImage)
            where TView : FrameworkElement, ISingleInputVisionToolWpfView
            where TProperty : OpenCvPropertyBase
        {
            ITemplateBackedPropertyGridToolViewModel<TProperty> viewModel = OpenVisionToolOpenProfiler.Measure("CreatePropertyGridViewModel", () => createViewModel(property));
            VisionToolPropertyGridPresenter<TProperty> activePresenter = null;
            OpenVisionNativeToolDocument document = null;
            document = OpenVisionToolOpenProfiler.Measure(
                "CreatePropertyGridDocument",
                () => OpenVisionNativePropertyGridToolDocumentBuilder.Create(
                displayManager,
                new OpenVisionNativePropertyGridToolDescriptor<TView, TProperty>(
                    toolName,
                    defaultOutputLayer,
                    property,
                    viewModel.CreateProperty,
                    () => viewModel.Summary,
                    presenter => { activePresenter = presenter; return createView(presenter); },
                    null,
                    getTemplateStatus: () => viewModel.TemplateStatus,
                    applyTemplatePathForTest: viewModel.ApplyTemplatePathForTest,
                    reloadTemplateIfPatternChanged: viewModel.ReloadTemplateIfPatternChanged,
                    persistSelectedObject: () => document?.RecordParameterChange(() => OpenVisionNativeToolPropertySessionStore.Save(toolName, property)),
                    capturePreview: view => capturePreview(
                        view,
                        forWorkbench ? viewModel.CaptureParameters : null,
                        forWorkbench ? document.CapturePreviewTemplateRefresh() : null))));
            ConfigureParameterState(document, property, forWorkbench, () => activePresenter.NotifyParametersRestored(), viewModel);
            Mat thumbnailSource = null;
            System.Windows.Media.ImageSource thumbnail = null;
            document.ConfigureTemplateState(() => viewModel.TemplateStatus, () =>
            {
                Mat image = getTemplateImage();
                if (ReferenceEquals(image, thumbnailSource)) { return thumbnail; }
                thumbnailSource = image;
                thumbnail = image == null || image.Empty() ? null : CreateTemplateThumbnail(image);
                return thumbnail;
            }, (path, image, preview) =>
            {
                viewModel.ApplyTemplateImage(path, image);
                thumbnailSource = image;
                thumbnail = preview;
            }, activePresenter.NotifyParametersRestored);
            return ApplyLoadFailureStatus(document, property.NAME);
        }

        internal static System.Windows.Media.ImageSource CreateTemplateThumbnail(Mat image)
        {
            using System.Drawing.Bitmap bitmap = OpenVisionLab.Common.BitmapImageConverter.ToBitmap(image);
            return OpenVisionBitmapImagePreviewFactory.Create(bitmap);
        }

        private static void ConfigureParameterState<TProperty>(OpenVisionNativeToolDocument document, TProperty property, bool forWorkbench, Action refreshPresentation,
            ITemplateBackedPropertyGridToolViewModel<TProperty> template = null) where TProperty : OpenCvPropertyBase
        {
            TProperty defaultProperty = (TProperty)Activator.CreateInstance(typeof(TProperty), property.NAME);
            byte[] defaults;
            try { defaults = VisionPipelineStepPropertyMapper.CaptureNativeParameters(defaultProperty); }
            finally { VisionPipelineStepPropertyMapper.ReleaseNativeParameterResources(defaultProperty); }
            void Refresh()
            {
                template?.ReloadTemplateIfPatternChanged("PATTERN_PATH");
                refreshPresentation();
            }
            document.ConfigureParameterState(forWorkbench,
                () => VisionPipelineStepPropertyMapper.CaptureNativeParameters(property),
                snapshot => { VisionPipelineStepPropertyMapper.RestoreNativeParameters((byte[])snapshot, property); Refresh(); },
                context =>
                {
                    VisionPipelineStepPropertyMapper.RestoreNativeParameters(defaults, property);
                    TProperty loaded = OpenVisionNativeToolPropertySessionStore.LoadExisting(property.NAME, property, context.Name);
                    try { return VisionPipelineStepPropertyMapper.CaptureNativeParameters(loaded); }
                    finally { if (!ReferenceEquals(loaded, property)) { VisionPipelineStepPropertyMapper.ReleaseNativeParameterResources(loaded); } }
                },
                step =>
                {
                    object source = VisionPipelineStepPropertyMapper.CreateProperty(step);
                    try { VisionPipelineStepPropertyMapper.ApplyNativeParameters(source, property); Refresh(); }
                    finally { VisionPipelineStepPropertyMapper.ReleaseNativeParameterResources(source); }
                },
                () => template == null || template.TemplateStatus.IsReady,
                captureStep: template == null ? null : (input, output) => VisionPipelineStepBuilder.FromProperty(template.CaptureParameters(), input, output),
                createDefaults: () => (byte[])defaults.Clone(),
                autoPreviewOptedIn: property is MatchingProperty matching ? () => matching.AUTO_PREVIEW : null);
        }

        private static TProperty LoadNativeProperty<TProperty>(TProperty defaults) where TProperty : OpenCvPropertyBase
        {
            TProperty loaded = OpenVisionNativeToolPropertySessionStore.LoadExisting(defaults.NAME, defaults);
            if (!ReferenceEquals(loaded, defaults)) { VisionPipelineStepPropertyMapper.ReleaseNativeParameterResources(defaults); }
            return loaded;
        }

        internal static OpenVisionNativeToolDocument ApplyLoadFailureStatus(
            OpenVisionNativeToolDocument document,
            params string[] propertyKeys)
        {
            if (document == null || propertyKeys == null)
            {
                return document;
            }

            foreach (string propertyKey in propertyKeys)
            {
                if (!OpenVisionNativeToolPropertySessionStore.TryGetLoadFailure(
                        propertyKey,
                        out OpenVisionNativeToolPropertyLoadFailure failure))
                {
                    continue;
                }

                string recipeName = string.IsNullOrWhiteSpace(failure.RecipeName)
                    ? OpenVisionLanguageService.T("VisionTool.Persistence.DefaultRecipe")
                    : failure.RecipeName;
                string errorMessage = string.IsNullOrWhiteSpace(failure.ErrorMessage)
                    ? OpenVisionLanguageService.T("VisionTool.Persistence.UnknownError")
                    : failure.ErrorMessage;
                string format;
                object[] arguments;
                if (failure.PreviousFileWasBackedUp)
                {
                    format = OpenVisionLanguageService.T("VisionTool.Persistence.LoadRecoveredInvalidFormat");
                    arguments = new object[]
                    {
                        failure.ToolName,
                        recipeName,
                        failure.BackupPath,
                        errorMessage
                    };
                }
                else
                {
                    format = OpenVisionLanguageService.T("VisionTool.Persistence.LoadFailedFormat");
                    arguments = new object[]
                    {
                        failure.ToolName,
                        recipeName,
                        errorMessage
                    };
                }

                document.SetPropertyPersistenceStatus(
                    string.Format(
                        System.Globalization.CultureInfo.CurrentCulture,
                        format,
                        arguments));
                break;
            }

            return document;
        }

    }
}
