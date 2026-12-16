using OpenVisionLab.Vision2D;
using OpenVisionLab.Vision2D.Property;
using OpenVisionLab.Vision2D.Tool;
using OpenCvSharp;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;

namespace OpenVisionLab
{
    internal sealed class VisionPipelineEdgeDetectionTool : IVisionTool
    {
        private readonly IDictionary<string, string> parameters;

        public VisionPipelineEdgeDetectionTool(string name, IDictionary<string, string> parameters)
        {
            Name = string.IsNullOrWhiteSpace(name) ? "EdgeDetection" : name;
            this.parameters = parameters ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }

        public string Name { get; }

        public VisionToolResult Execute(Mat source)
        {
            Stopwatch stopwatch = Stopwatch.StartNew();
            if (OpenCvHelper.IsImageEmpty(source))
            {
                stopwatch.Stop();
                return VisionToolResult.Failed(
                    VisionToolErrorCode.InputImageInvalid,
                    "EdgeDetection input image is empty.",
                    stopwatch.Elapsed);
            }

            Mat result = null;
            try
            {
                using Mat gray = ToGray(source);
                if (!TryResolveRoi(gray, out Rect roi))
                {
                    stopwatch.Stop();
                    return VisionToolResult.Failed(
                        VisionToolErrorCode.InvalidRoi,
                        "EdgeDetection requires USE_ROI=false or one valid in-image CvROI.",
                        stopwatch.Elapsed);
                }

                using Mat region = roi.Width > 0 ? new Mat(gray, roi) : null;
                // Isolate ROI borders from pixels outside the rectangle before filtering.
                using Mat cropped = region?.Clone();
                result = new Mat(gray.Size(), MatType.CV_8UC1, Scalar.Black);
                using Mat outputRegion = roi.Width > 0 ? new Mat(result, roi) : null;
                ExecuteEdge(cropped ?? gray, outputRegion ?? result);

                stopwatch.Stop();
                return VisionToolResult.Passed(result, stopwatch.Elapsed, CreateMetrics(source, result));
            }
            catch (Exception ex)
            {
                result?.Dispose();
                stopwatch.Stop();
                return VisionToolResult.Failed(
                    VisionToolErrorCode.OpenCvExecutionFailed,
                    "EdgeDetection failed. " + ex.Message,
                    stopwatch.Elapsed,
                    ex);
            }
        }

        private void ExecuteEdge(Mat gray, Mat edge)
        {
            // SDK 3.6.0 clips negative derivatives to zero. Recipes retain their absolute response.
            string edgeType = GetString("EdgeType", "Canny").Replace(" ", string.Empty);
            if (string.Equals(edgeType, "Sobel", StringComparison.OrdinalIgnoreCase))
            {
                ExecuteSobel(gray, edge);
                return;
            }

            if (string.Equals(edgeType, "Scharr", StringComparison.OrdinalIgnoreCase))
            {
                ExecuteScharr(gray, edge);
                return;
            }

            if (string.Equals(edgeType, "Laplacian", StringComparison.OrdinalIgnoreCase))
            {
                ExecuteLaplacian(gray, edge);
                return;
            }

            int low = Clamp(GetInt("CannyThresholdLow", GetInt("CANNY_LOW", 100)), 0, 255);
            int high = Clamp(GetInt("CannyThresholdHigh", GetInt("CANNY_HIGH", 200)), 0, 255);
            using EdgeDetectionTool tool = new EdgeDetectionTool();
            tool.SetProperty(new EdgeDetectionToolProperty
            {
                // OpenCV already sorted reversed thresholds in existing recipes.
                CannyThresholdLow = Math.Min(low, high),
                CannyThresholdHigh = Math.Max(low, high),
                CannyApertureSize = NormalizeOddKernel(GetInt("CannyApertureSize", GetInt("CANNY_APERTURE_SIZE", 3)), 3, 7),
                UseL2Gradient = GetBool("UseL2Gradient", GetBool("USE_L2_GRADIENT", true))
            });
            using VisionToolResult result = tool.Execute(gray);
            if (!result.Success)
            {
                throw result.Exception ?? new InvalidOperationException(result.Message);
            }

            result.ResultImage.CopyTo(edge);
        }

        private void ExecuteSobel(Mat gray, Mat edge)
        {
            using Mat gradient = new Mat();
            Cv2.Sobel(
                gray,
                gradient,
                MatType.CV_16S,
                Clamp(GetInt("SobelDegreeX", 1), 0, 9),
                Clamp(GetInt("SobelDegreeY", 0), 0, 9),
                NormalizeOddKernel(GetInt("SobelKernelSize", 3), 1, 31));

            Cv2.ConvertScaleAbs(gradient, edge);
        }

        private void ExecuteScharr(Mat gray, Mat edge)
        {
            using Mat gradient = new Mat();
            Cv2.Scharr(
                gray,
                gradient,
                MatType.CV_16S,
                Clamp(GetInt("ScharrDegreeX", 1), 0, 1),
                Clamp(GetInt("ScharrDegreeY", 0), 0, 1));

            Cv2.ConvertScaleAbs(gradient, edge);
        }

        private void ExecuteLaplacian(Mat gray, Mat edge)
        {
            using Mat gradient = new Mat();
            Cv2.Laplacian(
                gray,
                gradient,
                MatType.CV_16S,
                NormalizeOddKernel(GetInt("LaplacianKernelSize", 3), 1, 31));

            Cv2.ConvertScaleAbs(gradient, edge);
        }

        private static Dictionary<string, double> CreateMetrics(Mat source, Mat result)
        {
            return new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase)
            {
                [VisionPipelineKnownMetrics.EdgePointCount] = Cv2.CountNonZero(result),
                [VisionPipelineKnownMetrics.SourceImageWidth] = source.Width,
                [VisionPipelineKnownMetrics.SourceImageHeight] = source.Height,
                [VisionPipelineKnownMetrics.SourceImageChannels] = source.Channels(),
                [VisionPipelineKnownMetrics.ResultImageWidth] = result.Width,
                [VisionPipelineKnownMetrics.ResultImageHeight] = result.Height,
                [VisionPipelineKnownMetrics.ResultImageChannels] = result.Channels()
            };
        }

        private static Mat ToGray(Mat source)
        {
            Mat gray = new Mat();
            if (source.Channels() == 1)
            {
                source.CopyTo(gray);
            }
            else if (source.Channels() == 4)
            {
                Cv2.CvtColor(source, gray, ColorConversionCodes.BGRA2GRAY);
            }
            else
            {
                Cv2.CvtColor(source, gray, ColorConversionCodes.BGR2GRAY);
            }

            return gray;
        }

        private bool TryResolveRoi(Mat image, out Rect roi)
        {
            roi = default;
            if (!GetBool("USE_ROI", false))
            {
                return true;
            }

            string value = GetString("CvROI", string.Empty);
            string[] parts = value.Split(',');
            if (parts.Length != 4)
            {
                return false;
            }

            if (!int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int x)
                || !int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int y)
                || !int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out int width)
                || !int.TryParse(parts[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out int height))
            {
                return false;
            }

            long right = (long)x + width;
            long bottom = (long)y + height;
            if (x < 0 || y < 0 || width <= 0 || height <= 0 || right > image.Width || bottom > image.Height)
            {
                return false;
            }

            roi = new Rect(x, y, width, height);
            return true;
        }

        private string GetString(string key, string defaultValue)
        {
            foreach (KeyValuePair<string, string> item in parameters)
            {
                if (string.Equals(item.Key, key, StringComparison.OrdinalIgnoreCase))
                {
                    return string.IsNullOrWhiteSpace(item.Value) ? defaultValue : item.Value;
                }
            }

            return defaultValue;
        }

        private int GetInt(string key, int defaultValue)
        {
            return int.TryParse(GetString(key, string.Empty), NumberStyles.Integer, CultureInfo.InvariantCulture, out int value)
                ? value
                : defaultValue;
        }

        private bool GetBool(string key, bool defaultValue)
        {
            return bool.TryParse(GetString(key, string.Empty), out bool value) ? value : defaultValue;
        }

        private static int NormalizeOddKernel(int value, int min, int max)
        {
            int result = Clamp(value, min, max);
            return result % 2 == 0 ? Math.Max(min, result - 1) : result;
        }

        private static int Clamp(int value, int min, int max)
        {
            return Math.Max(min, Math.Min(max, value));
        }

    }
}
