using OpenVisionLab.Vision2D;
using OpenVisionLab.Vision2D.Property;
using OpenVisionLab.Vision2D.Pipeline;
using OpenVisionLab.Vision2D.Tool;
using OpenCvSharp;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;

namespace OpenVisionLab
{
    internal static class OpenVisionNativeSimplePreprocessPreviewExecutor
    {
        // Preview execution is isolated from document creation so tool behavior can be changed without touching shell wiring.
        public static OpenVisionNativePreviewOperation CaptureEdgeDetectionPreview(SimplePreprocessToolWpfView view)
        {
            view.Dispatcher.VerifyAccess();
            EdgeDetectionToolProperty property = OpenVisionNativeSimplePreprocessPropertyFactory.CreateEdgeDetectionProperty(view);
            return new OpenVisionNativePreviewOperation(source => ExecuteEdgeDetectionPreview(source, property));
        }

        private static VisionToolResult ExecuteEdgeDetectionPreview(Mat source, EdgeDetectionToolProperty property)
        {
            using EdgeDetectionTool tool = new EdgeDetectionTool();
            tool.SetProperty(property);
            return tool.Execute(source);
        }

        public static OpenVisionNativePreviewOperation CaptureRotateScalePreview(SimplePreprocessToolWpfView view)
        {
            view.Dispatcher.VerifyAccess();
            RotateScaleToolProperty property = OpenVisionNativeSimplePreprocessPropertyFactory.CreateRotateScaleProperty(view);
            return new OpenVisionNativePreviewOperation(source => ExecuteRotateScalePreview(source, property));
        }

        private static VisionToolResult ExecuteRotateScalePreview(Mat source, RotateScaleToolProperty property)
        {
            VisionPipelineOutputAllocationPreflightResult allocationValidation =
                VisionPipelineOutputAllocationGuard.Validate(
                    VisionPipelineStepBuilder.FromRotateScaleProperty(
                        property,
                        "RotateScalePreview",
                        VisionRecipeRunner.DefaultInputLayer,
                        "Preview"),
                    source);
            if (!allocationValidation.Success)
            {
                return VisionToolResult.Failed(
                    allocationValidation.ErrorCode,
                    allocationValidation.Message,
                    TimeSpan.Zero,
                    null);
            }

            using RotateScaleTool tool = new RotateScaleTool();
            tool.SetProperty(property);
            return tool.Execute(source);
        }

        public static OpenVisionNativePreviewOperation CaptureMeanPreview(SimplePreprocessToolWpfView view) => CaptureMeanPreview(view, null);

        public static OpenVisionNativePreviewOperation CaptureMeanPreview(SimplePreprocessToolWpfView view, VisionPipelineStep workbenchStep)
        {
            view.Dispatcher.VerifyAccess();
            MeanProperty property = OpenVisionNativeSimplePreprocessPropertyFactory.CreateMeanProperty(view, workbenchStep);
            SimplePreprocessResultReview? review = null;
            return new OpenVisionNativePreviewOperation(
                source => ExecuteMeanPreview(source, property, out review),
                () => { if (review.HasValue) view.ShowResultReview(review.Value); },
                publishEvidenceOnFailure: true);
        }

        private static VisionToolResult ExecuteMeanPreview(Mat source, MeanProperty property, out SimplePreprocessResultReview? review)
        {
            review = null;
            using MeanTool tool = new MeanTool();
            tool.SetProperty(property);
            VisionToolResult result = tool.Execute(source);
            Mat visual = null;
            try
            {
                if (result == null || !result.Success)
                {
                    review = SimplePreprocessResultExplanation.CreateMean(
                        Array.Empty<OpenVisionLab.Vision2D.Result.MeanResult>(), property.MEAN_TYPES, property.MEAN_MIN, property.MEAN_MAX);
                    return result;
                }

                visual = result.ResultImage == null || result.ResultImage.Empty() ? source.Clone() : result.ResultImage.Clone();
                result.ResultImage?.Dispose();
                if (visual.Channels() == 1)
                {
                    using Mat gray = visual;
                    visual = new Mat();
                    Cv2.CvtColor(gray, visual, ColorConversionCodes.GRAY2BGR);
                }
                foreach (OpenVisionLab.Vision2D.Result.MeanResult meanResult in tool.results)
                {
                    Rectangle bounds = meanResult.Bounding;
                    if (bounds.Width <= 0 || bounds.Height <= 0)
                    {
                        continue;
                    }
                    Cv2.Rectangle(visual, new OpenCvSharp.Rect(bounds.X, bounds.Y, bounds.Width, bounds.Height), Scalar.Blue, 1);
                    Cv2.PutText(
                        visual,
                        "Mean " + meanResult.meanValue.ToString("0.0", CultureInfo.InvariantCulture),
                        new OpenCvSharp.Point(Math.Max(0, bounds.X + 8), Math.Max(18, bounds.Y + 18)),
                        HersheyFonts.HersheySimplex,
                        0.45,
                        Scalar.Blue,
                        1);
                }
                result.ResultImage = visual;
                visual = null;
                review = SimplePreprocessResultExplanation.CreateMean(tool.results, property.MEAN_TYPES, property.MEAN_MIN, property.MEAN_MAX);
                return result;
            }
            catch
            {
                visual?.Dispose();
                result?.Dispose();
                throw;
            }
        }

        public static OpenVisionNativePreviewOperation CaptureHsvPreview(SimplePreprocessToolWpfView view)
        {
            var (hueMin, hueMax, satMin, satMax, valMin, valMax) = ReadSortedHsvBounds(view);
            SimplePreprocessResultReview? review = null;
            return new OpenVisionNativePreviewOperation(
                source => ExecuteHsvPreview(source, hueMin, hueMax, satMin, satMax, valMin, valMax, out review),
                () => { if (review.HasValue) view.ShowResultReview(review.Value); });
        }

        internal static (int HueMin, int HueMax, int SatMin, int SatMax, int ValMin, int ValMax) ReadSortedHsvBounds(SimplePreprocessToolWpfView view)
        {
            view.Dispatcher.VerifyAccess();
            int hueMin = view.Parameters.GetInt("HueMin", 0);
            int hueMax = view.Parameters.GetInt("HueMax", 179);
            int satMin = view.Parameters.GetInt("SatMin", 0);
            int satMax = view.Parameters.GetInt("SatMax", 255);
            int valMin = view.Parameters.GetInt("ValMin", 0);
            int valMax = view.Parameters.GetInt("ValMax", 255);
            return (Math.Min(hueMin, hueMax), Math.Max(hueMin, hueMax),
                Math.Min(satMin, satMax), Math.Max(satMin, satMax), Math.Min(valMin, valMax), Math.Max(valMin, valMax));
        }

        internal static OpenVisionNativePreviewOperation CaptureHsvMaskPreview(SimplePreprocessToolWpfView view, VisionPipelineStep step)
        {
            view.Dispatcher.VerifyAccess();
            VisionHsvRangeValues range = VisionPipelineColorStatisticsAdapter.ReadLegacyHsvRange(step);
            VisionPipelineHsvMaskTool tool = new VisionPipelineHsvMaskTool(step.Name, new Dictionary<string, string>(step.Parameters));
            SimplePreprocessResultReview? review = null;
            return new OpenVisionNativePreviewOperation(
                source =>
                {
                    VisionToolResult result = tool.Execute(source);
                    if (result.Success)
                    {
                        review = SimplePreprocessResultExplanation.CreateHsv(
                            result.Metrics[VisionPipelineKnownMetrics.MaskPixelRatio] * 100D,
                            VisionHsvRangeValues.Parse(range.HueMin), VisionHsvRangeValues.Parse(range.HueMax),
                            VisionHsvRangeValues.Parse(range.SaturationMin), VisionHsvRangeValues.Parse(range.SaturationMax),
                            VisionHsvRangeValues.Parse(range.ValueMin), VisionHsvRangeValues.Parse(range.ValueMax));
                    }
                    return result;
                },
                () => { if (review.HasValue) view.ShowResultReview(review.Value); });
        }

        private static VisionToolResult ExecuteHsvPreview(Mat source, int hueMin, int hueMax, int satMin, int satMax, int valMin, int valMax, out SimplePreprocessResultReview? review)
        {
            review = null;
            Stopwatch stopwatch = Stopwatch.StartNew();
            using Mat hsv = ConvertToHsv(source);
            using Mat mask = new Mat();
            Mat preview = new Mat();
            try
            {
                Cv2.InRange(hsv, new Scalar(hueMin, satMin, valMin), new Scalar(hueMax, satMax, valMax), mask);
                Cv2.BitwiseAnd(source, source, preview, mask);
                review = SimplePreprocessResultExplanation.CreateHsv(mask, hueMin, hueMax, satMin, satMax, valMin, valMax);
                // 판정 조건(마스크 비율·픽셀 수)이 쓰는 지표입니다. 파이프라인 HSV 툴(VisionPipelineHsvMaskTool)과 같은 이름과 계산을 씁니다.
                double maskPixelCount = Cv2.CountNonZero(mask);
                double area = (double)mask.Width * mask.Height;
                Dictionary<string, double> metrics = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase)
                {
                    [VisionPipelineKnownMetrics.MaskPixelCount] = maskPixelCount,
                    [VisionPipelineKnownMetrics.MaskPixelRatio] = area > 0D ? maskPixelCount / area : 0D,
                    [VisionPipelineKnownMetrics.SourceImageWidth] = source.Width,
                    [VisionPipelineKnownMetrics.SourceImageHeight] = source.Height,
                    [VisionPipelineKnownMetrics.SourceImageChannels] = source.Channels(),
                    [VisionPipelineKnownMetrics.ResultImageWidth] = preview.Width,
                    [VisionPipelineKnownMetrics.ResultImageHeight] = preview.Height,
                    [VisionPipelineKnownMetrics.ResultImageChannels] = preview.Channels()
                };
                stopwatch.Stop();
                return VisionToolResult.Passed(preview, stopwatch.Elapsed, metrics);
            }
            catch
            {
                preview.Dispose();
                throw;
            }
        }

        public static OpenVisionNativePreviewOperation CaptureHistogramPreview(SimplePreprocessToolWpfView view)
        {
            view.Dispatcher.VerifyAccess();
            view.ClearSignalEvidence();
            HistogramPreviewType histogramType = view.Parameters.GetEnum("HistogramType", HistogramPreviewType.clahe);
            int tileSize = Math.Max(1, view.Parameters.GetInt("TilesGridSize", 3));
            double clipLimit = Math.Max(0d, view.Parameters.GetDouble("ClipLimit", 3));
            int alpha = view.Parameters.GetInt("Alpha", 0);
            int beta = view.Parameters.GetInt("Beta", 100);
            string inputLayer = view.SelectedInputLayer;
            string criteria = CreateHistogramCriteria(histogramType, clipLimit, tileSize, alpha, beta);
            SimplePreprocessResultReview? review = null;
            VisionToolSignalEvidence evidence = null;
            return new OpenVisionNativePreviewOperation(
                source => ExecuteHistogramPreview(source, histogramType, clipLimit, tileSize, alpha, beta, inputLayer, criteria, out review, out evidence),
                () =>
                {
                    if (review.HasValue) view.ShowResultReview(review.Value);
                    if (evidence != null) view.ShowSignalEvidence(evidence);
                });
        }

        private static VisionToolResult ExecuteHistogramPreview(
            Mat source, HistogramPreviewType histogramType, double clipLimit, int tileSize, int alpha, int beta,
            string inputLayer, string criteria, out SimplePreprocessResultReview? review, out VisionToolSignalEvidence evidence)
        {
            review = null;
            evidence = null;
            Stopwatch stopwatch = Stopwatch.StartNew();
            Mat result = source.Clone();
            try
            {
                switch (histogramType)
                {
                    case HistogramPreviewType.clahe:
                        using (CLAHE clahe = Cv2.CreateCLAHE())
                        {
                            clahe.ClipLimit = clipLimit;
                            clahe.TilesGridSize = new OpenCvSharp.Size(tileSize, tileSize);
                            clahe.Apply(result, result);
                        }
                        break;
                    case HistogramPreviewType.equalizeHist:
                        Cv2.EqualizeHist(result, result);
                        break;
                    case HistogramPreviewType.Normalize:
                        Cv2.Normalize(result, result, alpha, beta, NormTypes.MinMax);
                        break;
                }
                // 처리 시간은 보정 연산만 잽니다. 신호 검사기 증거 생성은 화면 표시용이라 넣지 않습니다.
                stopwatch.Stop();
                review = SimplePreprocessResultExplanation.CreateHistogram(source, result, histogramType, criteria);
                evidence = OpenVisionNativeHistogramSignalEvidenceFactory.Create(source, result, "Histogram/" + histogramType, inputLayer, criteria);
                return VisionToolResult.Passed(result, stopwatch.Elapsed);
            }
            catch
            {
                result.Dispose();
                throw;
            }
        }

        private static string CreateHistogramCriteria(HistogramPreviewType histogramType, double clipLimit, int tileSize, int alpha, int beta)
        {
            switch (histogramType)
            {
                case HistogramPreviewType.clahe:
                    return string.Format(
                        CultureInfo.CurrentCulture,
                        OpenVisionLanguageService.T("VisionTool.Residual.ClaheFormat"),
                        clipLimit,
                        tileSize);
                case HistogramPreviewType.Normalize:
                    return string.Format(
                        CultureInfo.CurrentCulture,
                        OpenVisionLanguageService.T("VisionTool.Residual.HistogramNormalizeFormat"),
                        alpha,
                        beta);
                default:
                    return OpenVisionLanguageService.T("VisionTool.Residual.GlobalEqualize");
            }
        }

        // 레이어 이미지(BitmapImageConverter.ToMat)는 OpenCV 기본 순서인 BGR(A)입니다. RGB로 보고 변환하면 빨강과 파랑의 Hue가 바뀝니다.
        private static Mat ConvertToHsv(Mat source)
        {
            Mat hsv = new Mat();
            try
            {
                if (source.Channels() == 1)
                {
                    using Mat bgr = new Mat();
                    Cv2.CvtColor(source, bgr, ColorConversionCodes.GRAY2BGR);
                    Cv2.CvtColor(bgr, hsv, ColorConversionCodes.BGR2HSV);
                    return hsv;
                }
                if (source.Channels() == 4)
                {
                    using Mat bgr = new Mat();
                    Cv2.CvtColor(source, bgr, ColorConversionCodes.BGRA2BGR);
                    Cv2.CvtColor(bgr, hsv, ColorConversionCodes.BGR2HSV);
                    return hsv;
                }
                Cv2.CvtColor(source, hsv, ColorConversionCodes.BGR2HSV);
                return hsv;
            }
            catch
            {
                hsv.Dispose();
                throw;
            }
        }
    }
}
