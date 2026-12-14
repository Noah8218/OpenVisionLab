using OpenCvSharp;
using OpenVisionLab.Vision2D.Pipeline;
using OpenVisionLab.Vision2D.Result;
using OpenVisionLab.Vision2D.Tool;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using DrawingPointF = System.Drawing.PointF;

namespace OpenVisionLab
{
    public sealed class VisionPipelineContourRefinementChain
    {
        internal VisionPipelineContourRefinementChain(int objectIndex, IReadOnlyList<ContourRefinementSample> samples)
        {
            ObjectIndex = objectIndex;
            Samples = samples;
        }

        /// <summary>One-based index of the accepted SDK ContourResult.</summary>
        public int ObjectIndex { get; }
        public IReadOnlyList<ContourRefinementSample> Samples { get; }
    }

    internal static class VisionPipelineContourRefinement
    {
        internal const string SourceLayerParameter = "RefineSourceLayer";
        internal const string SearchHalfWidthParameter = "RefineSearchHalfWidthPx";
        internal const string ConvertColorParameter = "RefineConvertColorToGray";
        private const int MaximumPoints = 100000;
        private const int MaximumScanSamples = 2000000;
        private const string ResourcePrefix = "Workbench.ContourRefinement.";
        private static readonly ConditionalWeakTable<VisionToolResult, IReadOnlyList<VisionPipelineContourRefinementChain>>
            Evidence = new();

        internal static string GetSourceLayer(VisionPipelineStep step)
        {
            if (VisionPipelineNormalizer.NormalizeToolType(step?.ToolType) != "contour")
            {
                return null;
            }

            string source = GetParameter(step, SourceLayerParameter)?.Trim();
            return string.IsNullOrEmpty(source) ? null : source;
        }

        internal static string GetSettingsError(VisionPipelineStep step)
        {
            if (GetSourceLayer(step) == null)
            {
                return null;
            }

            if (step.InputDisplayOnly)
            {
                return Text("DisplayOnly");
            }

            if (!double.TryParse(GetParameter(step, SearchHalfWidthParameter), NumberStyles.Float,
                CultureInfo.InvariantCulture, out double width) || !double.IsFinite(width) || width < 1 || width > 32)
            {
                return Text("SearchWidth");
            }

            string convert = GetParameter(step, ConvertColorParameter);
            if (convert != null && !bool.TryParse(convert, out _))
            {
                return Text("ColorOption");
            }

            string retrieval = GetParameter(step, "DetectMode");
            if (retrieval != null && (!Enum.TryParse(retrieval, true, out RetrievalModes mode)
                || mode is not (RetrievalModes.External or RetrievalModes.CComp)))
            {
                return Text("Retrieval");
            }

            if (!Enum.TryParse(GetParameter(step, "ApproximationModes"), true, out ContourApproximationModes approximation)
                || approximation != ContourApproximationModes.ApproxNone)
            {
                return Text("Approximation");
            }

            string polygon = GetParameter(step, "USE_APPROXPOLYDP");
            return polygon != null && (!bool.TryParse(polygon, out bool approximate) || approximate)
                ? Text("Polygon")
                : null;
        }

        internal static string GetSourceError(VisionPipelineStep step, string primarySourceLayer, bool sourceWasWritten)
        {
            string source = GetSourceLayer(step);
            return source != null && (sourceWasWritten || !string.Equals(source, primarySourceLayer, StringComparison.OrdinalIgnoreCase))
                ? Text("OriginalSource", source, primarySourceLayer)
                : null;
        }

        internal static string MissingMask(string layer) => Text("MissingMask", layer);
        internal static string SourceMismatch(string mask, string source) => Text("SourceMismatch", mask, source);
        internal static string InvalidMask(string mask, string source) => Text("InvalidMask", mask, source);
        internal static string InvalidSource(string source) => Text("InvalidSource", source);

        internal static bool IsCompatibleMask(Mat mask, Mat source)
        {
            if (!VisionPipelineGrayMeasurement.IsValidMask(mask, source))
            {
                return false;
            }

            // A binary threshold may use an active value other than 255.
            Cv2.MinMaxLoc(mask, out double minimum, out double maximum, out _, out _, mask);
            return minimum == maximum;
        }

        internal static bool TryPrepareGraySource(VisionPipelineStep step, Mat source, out Mat converted)
        {
            bool convert = bool.TryParse(GetParameter(step, ConvertColorParameter), out bool color) && color;
            return VisionPipelineGrayMeasurement.TryConvertInput(source, convert, out converted);
        }

        internal static IReadOnlyList<VisionPipelineContourRefinementChain> GetEvidence(VisionToolResult result) =>
            result != null && Evidence.TryGetValue(result, out var chains)
                ? chains
                : Array.Empty<VisionPipelineContourRefinementChain>();

        internal static string Capture(
            VisionPipelineStep step, Mat source, ContourTool tool, VisionToolResult result, CancellationToken cancellationToken)
        {
            double width = double.Parse(GetParameter(step, SearchHalfWidthParameter), NumberStyles.Float, CultureInfo.InvariantCulture);
            int samplesPerPoint = Math.Max(5, (int)Math.Ceiling(2 * width) + 1);
            int allowedPoints = Math.Min(MaximumPoints, MaximumScanSamples / samplesPerPoint);
            int total = 0;
            foreach (ContourResult contour in tool.results)
            {
                cancellationToken.ThrowIfCancellationRequested();
                Point[] points = contour.Contours;
                if (points.Length < 3 || (points.Length == 3 && points[0].Equals(points[2])))
                {
                    return Text("ShortChain", contour.Index);
                }

                if (points.Length > allowedPoints - total)
                {
                    return Text("WorkLimit", allowedPoints);
                }

                total += points.Length;
            }

            var chains = new List<VisionPipelineContourRefinementChain>(tool.results.Count);
            var overlays = new List<VisionToolOverlay>(tool.results.Count);
            var counts = new Dictionary<ContourRefinementStatus, int>();
            foreach (ContourResult contour in tool.results)
            {
                cancellationToken.ThrowIfCancellationRequested();
                Point2d[] points = Array.ConvertAll(contour.Contours, point => new Point2d(point.X, point.Y));
                IReadOnlyList<ContourRefinementSample> samples = ContourRefinement.Refine(source, points, false, width, cancellationToken);
                chains.Add(new VisionPipelineContourRefinementChain(contour.Index, samples));
                var overlay = new VisionToolOverlay
                {
                    Kind = VisionToolOverlayKind.Points,
                    Label = Text("PointOverlay", contour.Index)
                };
                foreach (ContourRefinementSample sample in samples)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    counts.TryGetValue(sample.Status, out int count);
                    counts[sample.Status] = count + 1;
                    if (sample.Status == ContourRefinementStatus.Refined && sample.RefinedPoint is Point2d point)
                    {
                        overlay.Points.Add(new DrawingPointF((float)point.X, (float)point.Y));
                    }
                }

                if (overlay.Points.Count > 0)
                {
                    overlays.Add(overlay);
                }
            }

            cancellationToken.ThrowIfCancellationRequested();
            counts.TryGetValue(ContourRefinementStatus.Refined, out int refined);
            result.Metrics[VisionPipelineKnownMetrics.ContourRefinedPointCount] = refined;
            result.Metrics[VisionPipelineKnownMetrics.ContourExcludedPointCount] = total - refined;
            foreach (var count in counts.Where(pair => pair.Key != ContourRefinementStatus.Refined))
            {
                result.Metrics[$"Contour.{count.Key}PointCount"] = count.Value;
            }

            foreach (VisionToolOverlay overlay in overlays)
            {
                result.Overlays.Add(overlay);
            }

            Evidence.Add(result, chains.AsReadOnly());
            if (refined == 0)
            {
                VisionPipelineJudgment.MarkNg(result, Text("NoRefinedPoints"));
            }

            return null;
        }

        private static string GetParameter(VisionPipelineStep step, string key)
        {
            var parameter = step.Parameters.FirstOrDefault(item => string.Equals(item.Key, key, StringComparison.OrdinalIgnoreCase));
            return parameter.Key == null ? null : parameter.Value ?? string.Empty;
        }

        private static string Text(string key, params object[] args)
        {
            string value = OpenVisionLanguageService.T(ResourcePrefix + key);
            return args.Length == 0 ? value : string.Format(CultureInfo.CurrentCulture, value, args);
        }
    }
}
