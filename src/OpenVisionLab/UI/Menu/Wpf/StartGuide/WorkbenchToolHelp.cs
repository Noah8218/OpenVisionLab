using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows.Media.Imaging;

namespace OpenVisionLab
{
    public sealed class WorkbenchToolHelp
    {
        private const string Prefix = "Workbench.ToolHelp.";
        private readonly OpenVisionShellNavItem item;
        private readonly string stepTitle;

        internal WorkbenchToolHelp(OpenVisionShellNavItem item, OpenVisionStepPreview current)
        {
            this.item = item;
            stepTitle = current?.Title;
            ShowsCurrentStep = current?.InputImage != null && current.OutputImage != null;
            Before = ShowsCurrentStep ? current.InputImage : Load(ExampleBefore);
            After = ShowsCurrentStep ? current.OutputImage : Load(ExampleAfter);
        }

        public string Title => item.Title;
        public string InputOutput => Text(item.CommandId + ".Flow");
        public string Controls => Text(item.CommandId + ".Controls");
        public string Effect => item.CommandId switch
        {
            "Threshold" => Guide("Threshold.Value"),
            "Filter" => Guide("Filter.Type"),
            "Morphology" => Guide("Morphology.Operator"),
            "RotateAndScale" => Guide("RotateScale.Angle"),
            "Blob" => Guide("Object.MinArea"),
            "Contour" => Guide("Contour.RetrievalMode"),
            _ => string.Empty
        };
        public bool HasEffect => Effect.Length > 0;
        private WorkbenchExample Sample => item.CommandId == "Contour" ? WorkbenchExample.Shapes : WorkbenchExample.Contacts;
        public bool HasIllustration => Before != null && After != null;
        public bool ShowsCurrentStep { get; }
        public BitmapSource Before { get; }
        public BitmapSource After { get; }
        private Uri ExampleBefore => item.CommandId switch
        {
            "Threshold" => Sample.InputImage,
            "Blob" or "Contour" or "Morphology" => Sample.MaskImage,
            "RotateAndScale" => WorkbenchExample.Shapes.InputImage,
            "Filter" or "EdgeDetection" or "HSV" or "Line" or "Arithmetic" => HelpImage(false),
            _ => null
        };
        private Uri ExampleAfter => item.CommandId switch
        {
            "Threshold" => Sample.MaskImage,
            "Blob" or "Contour" => Sample.ResultImage,
            "Morphology" => Sample.Illustration("-dilate"),
            "RotateAndScale" => WorkbenchExample.Shapes.Illustration("-rotate90"),
            "Filter" or "EdgeDetection" or "HSV" or "Line" or "Arithmetic" => HelpImage(true),
            _ => null
        };
        public string IllustrationText => ShowsCurrentStep
            ? string.Format(CultureInfo.CurrentCulture, Text("CurrentStepFormat"), stepTitle)
            : Text(item.CommandId switch
            {
                "Threshold" => "IllustrationThreshold",
                "Morphology" => "IllustrationDilate",
                "RotateAndScale" => "IllustrationRotate",
                "Filter" or "EdgeDetection" or "HSV" or "Line" or "Arithmetic" => "IllustrationExecuted",
                _ => "Illustration"
            });
        public string MissingIllustrationText => HasIllustration ? string.Empty : Text("NoImagePair");
        public bool HasLearn => OpenVisionLearnTopicCatalog.TryResolveForTool(item.Menu, out _);
        public IReadOnlyList<KeyValuePair<string, string>> Connections => item.CommandId switch
        {
            "Threshold" => new[] { Group("Detect", "MaskToDetection"), Group("Refine", "MaskToMorphology") },
            "Morphology" or "HSV" or "HsvRange" or "LabColorRange" or "LocalSpotRange" or "EdgeDetection" =>
                new[] { Group("Detect", "MaskToDetection") },
            "Blob" => new[] { Group("Measure", "BlobToGeometry"), Group("Judge", "CountToVerdict") },
            "Contour" => new[] { Group("Measure", "ContourToGeometry"), Group("Judge", "CountToVerdict") },
            "Matching" or "EdgeBasedMatching" => new[] { Group("Measure", "MatchToRepeat"), Group("Judge", "MeasurementToVerdict") },
            "FeatureMatching" => new[] { Group("Judge", "MeasurementToVerdict") },
            "Line" or "RotatedCaliper" => new[] { Group("Locate", "LineToFixture"), Group("Judge", "MeasurementToVerdict") },
            "CircleGauge" or "Corner" or "CaliperEdgePair" or "CaliperPairTrack" or "GeometryMeasure" or "Mean"
                or "GrayRegionStatistics" or "MultiMatchMean" or "PinArrayGap" =>
                new[] { Group("Judge", "MeasurementToVerdict") },
            "OverlayMerge" => new[] { Group("Review", "ReviewOverlay") },
            "Histogram" => new[] { Group("Review", "HistogramToThreshold") },
            "QrCode" => new[] { Group("Review", "ReadCodeResult") },
            _ => new[] { Group("Process", "ImageToInspection") }
        };

        private static string Text(string key) => OpenVisionLanguageService.T(Prefix + key);

        private static BitmapImage Load(Uri uri) => uri == null ? null : new BitmapImage(uri);
        private Uri HelpImage(bool result) =>
            new($"pack://application:,,,/OpenVisionLab;component/UI/Menu/Wpf/StartGuide/Media/Help-{item.CommandId}{(result ? "-result" : "")}.png");
        private static string Guide(string id)
        {
            string key = "VisionTool.ParameterGuide." + id + ".Impact";
            string text = OpenVisionLanguageService.T(key);
            return text == key ? string.Empty : text;
        }

        private static KeyValuePair<string, string> Group(string title, string example) =>
            new(Text("Group." + title), Text("Connection." + example));
    }
}
