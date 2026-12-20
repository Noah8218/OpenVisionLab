using OpenVisionLab.Vision2D.Pipeline;
using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;

namespace OpenVisionLab
{
    public sealed class WorkbenchExample
    {
        private const string Media = "pack://application:,,,/OpenVisionLab;component/UI/Menu/Wpf/StartGuide/Media/";
        private readonly int threshold;
        private readonly string detector;
        private readonly int expectedCount;
        private readonly Func<VisionPipelineStep[]> photoSteps;
        private readonly string photoAttribution;
        private readonly string[] photoTools;

        internal static WorkbenchExample Contacts { get; } = new("Contacts", 160, "Blob", 4);
        internal static WorkbenchExample Shapes { get; } = new("Shapes", 150, "Contour", 3);
        internal static WorkbenchExample PcbSolder { get; } = new("PcbSolder", ["Filter", "EdgeDetection"],
            () => [
                Step("Filter", "Main", "Denoised", ("FilterType", "MedianBlur"), ("MedianKernelSize", "3")),
                Edges("Denoised", "SolderEdges", "45", "135")
            ],
            VisACredit + "\npcb1/Data/Images/Normal/0011.JPG · JPG → PNG");
        internal static WorkbenchExample CapsuleShell { get; } = new("CapsuleShell", ["HSV", "Contour"],
            () => [
                Step("HSV", "Main", "CapsuleMask", ("HueMin", "27"), ("HueMax", "90"),
                    ("SaturationMin", "160"), ("SaturationMax", "255"), ("ValueMin", "85"), ("ValueMax", "255")),
                Step("Contour", "CapsuleMask", "ShellContour", ("DetectMode", "External"), ("MIN_AREA", "4000"), ("USE_DRAW_IMAGE", "true"))
            ],
            VisACredit + "\ncapsules/Data/Images/Normal/013.JPG · JPG → PNG");
        internal static WorkbenchExample MechanicalPart { get; } = new("MechanicalPart", ["EdgeDetection"],
            () =>
            {
                var edges = Edges("Main", "PartEdges", "35", "100");
                edges.Parameters["USE_ROI"] = "true";
                edges.Parameters["CvROI"] = "155,90,420,365";
                return [edges];
            },
            "T-LESS (2017) · Tomáš Hodaň, Pavel Haluza, Štěpán Obdržálek, Jiří Matas, Manolis Lourakis, Xenophon Zabulis\n" +
            "test_primesense/000001/rgb/000001.png\nhttps://cmp.felk.cvut.cz/t-less/ · https://creativecommons.org/licenses/by/4.0/");

        private const string VisACredit = "Visual Anomaly (VisA, 2022) · Yang Zou, Jongheon Jeong, Latha Pemula, Dongqing Zhang, Onkar Dabeer\n" +
            "https://registry.opendata.aws/visa/ · https://creativecommons.org/licenses/by/4.0/";

        private WorkbenchExample(string id, int threshold, string detector, int expectedCount)
        {
            Id = id;
            this.threshold = threshold;
            this.detector = detector;
            this.expectedCount = expectedCount;
        }

        private WorkbenchExample(string id, string[] tools, Func<VisionPipelineStep[]> steps, string attribution)
        {
            Id = id;
            photoTools = tools;
            photoSteps = steps;
            photoAttribution = attribution;
        }

        public string Id { get; }
        public string Title => Text("Title");
        public string Route => string.Join(" → ", (photoTools ?? new[] { "Threshold", detector }).Select(
            tool => OpenVisionLanguageService.T(OpenVisionShellCommandCatalog.DisplayNameKey(tool))));
        public string Outcome => Text("Outcome");
        public string Attribution => photoAttribution;
        public bool HasAttribution => photoAttribution != null;
        public Uri InputImage => Illustration(string.Empty);
        public Uri MaskImage => Illustration("-mask");
        public Uri ResultImage => Illustration("-result");
        internal Uri Illustration(string suffix) => new(Media + Id + suffix + ".png");

        internal VisionPipeline CreatePipeline()
        {
            if (photoSteps == null) return CreateSyntheticPipeline();
            var pipeline = new VisionPipeline { Name = Id };
            foreach (var step in photoSteps()) pipeline.Steps.Add(step);
            return pipeline;
        }

        private VisionPipeline CreateSyntheticPipeline() => new()
        {
            Name = Id,
            Steps =
            {
                new VisionPipelineStep
                {
                    Name = "Threshold",
                    ToolType = "Threshold",
                    InputLayer = "Main",
                    OutputLayer = "Mask",
                    Parameters =
                    {
                        ["Threshold"] = threshold.ToString(CultureInfo.InvariantCulture),
                        ["MaxValue"] = "255",
                        ["ThresholdType"] = "Binary"
                    }
                },
                DetectionStep()
            }
        };

        private static VisionPipelineStep Edges(string input, string output, string low, string high) =>
            Step("EdgeDetection", input, output, ("EdgeType", "Canny"), ("CannyThresholdLow", low), ("CannyThresholdHigh", high),
                ("CannyApertureSize", "3"), ("UseL2Gradient", "true"));

        private static VisionPipelineStep Step(string tool, string input, string output, params (string Key, string Value)[] parameters)
        {
            var step = new VisionPipelineStep { Name = tool, ToolType = tool, InputLayer = input, OutputLayer = output };
            foreach (var parameter in parameters) step.Parameters.Add(parameter.Key, parameter.Value);
            return step;
        }

        internal string PrepareImage(string recipeName)
        {
            using Stream source = Application.GetResourceStream(InputImage)?.Stream
                ?? throw new FileNotFoundException(Id + ".png");
            string path = Path.Combine(RecipeWorkspaceService.GetRecipeWorkspaceDirectory(recipeName), Id + ".png");
            using (FileStream copy = new(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                source.CopyTo(copy);
            }
            OpenVisionWorkspaceImageAdmission.EnsureWithinPixelLimit(path);
            return path;
        }

        private VisionPipelineStep DetectionStep()
        {
            var step = new VisionPipelineStep
            {
                Name = detector,
                ToolType = detector,
                InputLayer = "Mask",
                OutputLayer = detector == "Blob" ? "Blobs" : "Contours",
                UseAcceptance = true,
                AcceptanceMetricName = VisionPipelineKnownMetrics.ResultCount,
                UseAcceptanceMetricMinimum = true,
                UseAcceptanceMetricMaximum = true,
                AcceptanceMetricMinimum = expectedCount,
                AcceptanceMetricMaximum = expectedCount
            };
            if (detector == "Blob")
            {
                step.Parameters["USE_ROI"] = "true";
                step.Parameters["CvROI"] = "30,70,420,148";
            }
            else
            {
                step.Parameters["DetectMode"] = "External";
                step.Parameters["USE_DRAW_IMAGE"] = "true";
            }
            return step;
        }

        private string Text(string key) => OpenVisionLanguageService.T($"Workbench.Start.Example.{Id}.{key}");
    }
}
