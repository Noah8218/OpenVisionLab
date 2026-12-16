using OpenVisionLab.Vision2D.Tool;
using OpenCvSharp;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.Runtime.InteropServices;

namespace OpenVisionLab
{
    internal sealed class VisionPipelineNormalizeImageTool : IVisionTool
    {
        private readonly IDictionary<string, string> parameters;

        public VisionPipelineNormalizeImageTool(string name, IDictionary<string, string> parameters)
        {
            Name = string.IsNullOrWhiteSpace(name) ? "NormalizeImage" : name;
            this.parameters = parameters ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }

        public string Name { get; }

        public VisionToolResult Execute(Mat source)
        {
            Stopwatch stopwatch = Stopwatch.StartNew();
            if (source == null || source.Empty())
            {
                stopwatch.Stop();
                return VisionToolResult.Failed(
                    VisionToolErrorCode.InputImageInvalid,
                    "NormalizeImage input image is empty.",
                    stopwatch.Elapsed);
            }

            if (!TryGetRequiredDouble(VisionPipelineFixtureFrameService.RuntimeReferenceXParameter, out double referenceX)
                || !TryGetRequiredDouble(VisionPipelineFixtureFrameService.RuntimeReferenceYParameter, out double referenceY)
                || !TryGetRequiredDouble(VisionPipelineFixtureFrameService.RuntimeCurrentXParameter, out double currentX)
                || !TryGetRequiredDouble(VisionPipelineFixtureFrameService.RuntimeCurrentYParameter, out double currentY)
                || !TryGetRequiredDouble(VisionPipelineFixtureFrameService.RuntimeAngleDeltaParameter, out double angleDelta)
                || !TryGetRequiredDouble(VisionPipelineFixtureFrameService.RuntimeScaleRatioParameter, out double scaleRatio)
                || scaleRatio <= 0d)
            {
                stopwatch.Stop();
                return VisionToolResult.Failed(
                    VisionToolErrorCode.InvalidParameter,
                    "NormalizeImage requires a valid runtime fixture center, angle delta, and positive scale ratio.",
                    stopwatch.Elapsed);
            }

            int referenceWidth = GetInt(VisionPipelineFixtureFrameService.ReferenceImageWidthParameter, 0);
            int referenceHeight = GetInt(VisionPipelineFixtureFrameService.ReferenceImageHeightParameter, 0);
            if (referenceWidth <= 0 || referenceHeight <= 0)
            {
                stopwatch.Stop();
                return VisionToolResult.Failed(
                    VisionToolErrorCode.InvalidParameter,
                    "NormalizeImage requires positive taught reference image dimensions.",
                    stopwatch.Elapsed);
            }

            if (source.Width != referenceWidth || source.Height != referenceHeight)
            {
                stopwatch.Stop();
                return VisionToolResult.Failed(
                    VisionToolErrorCode.InvalidParameter,
                    $"NormalizeImage source size {source.Width}x{source.Height} does not match the taught reference size {referenceWidth}x{referenceHeight}.",
                    stopwatch.Elapsed);
            }

            double minimumValidPixelRatio = GetDouble(
                VisionPipelineFixtureFrameService.MinimumValidPixelRatioParameter,
                VisionPipelineFixtureFrameService.DefaultMinimumValidPixelRatio);
            if (!IsFinite(minimumValidPixelRatio)
                || minimumValidPixelRatio <= 0d
                || minimumValidPixelRatio > 1d)
            {
                stopwatch.Stop();
                return VisionToolResult.Failed(
                    VisionToolErrorCode.InvalidParameter,
                    $"NormalizeImage requires 0 < {VisionPipelineFixtureFrameService.MinimumValidPixelRatioParameter} <= 1.",
                    stopwatch.Elapsed);
            }

            string interpolationText = GetString("Interpolation", nameof(InterpolationFlags.Linear));
            if (!Enum.TryParse(interpolationText, true, out InterpolationFlags interpolation)
                || interpolation is not (InterpolationFlags.Nearest or InterpolationFlags.Linear or InterpolationFlags.Area
                    or InterpolationFlags.Cubic or InterpolationFlags.Lanczos4))
            {
                stopwatch.Stop();
                return VisionToolResult.Failed(VisionToolErrorCode.InvalidParameter,
                    "NormalizeImage Interpolation must be Nearest, Linear, Area, Cubic, or Lanczos4 without warp flags.",
                    stopwatch.Elapsed);
            }

            try
            {
                using Mat matrix = CreateMatrix(currentX, currentY, referenceX, referenceY, angleDelta, scaleRatio);

                BorderTypes borderType = GetEnum("BorderType", BorderTypes.Constant);
                VisionPipelineNormalizedSourceFootprint footprint = VisionPipelineNormalizedSourceFootprint.Create(
                    matrix, source.Width, source.Height, interpolation);
                Mat resultImage = new Mat();
                Cv2.WarpAffine(
                    source,
                    resultImage,
                    matrix,
                    new OpenCvSharp.Size(referenceWidth, referenceHeight),
                    interpolation,
                    borderType,
                    Scalar.All(0));

                using Mat sourceMask = new Mat(source.Size(), MatType.CV_8UC1, Scalar.White);
                using Mat validMask = new Mat();
                Cv2.WarpAffine(
                    sourceMask,
                    validMask,
                    matrix,
                    new OpenCvSharp.Size(referenceWidth, referenceHeight),
                    InterpolationFlags.Nearest,
                    BorderTypes.Constant,
                    Scalar.Black);

                double validPixelRatio = Cv2.CountNonZero(validMask) / (double)(referenceWidth * referenceHeight);
                Rect validBounds = ResolveValidBounds(validMask, referenceWidth, referenceHeight);
                Dictionary<string, double> metrics = CreateMetrics(
                    source,
                    resultImage,
                    referenceWidth,
                    referenceHeight,
                    validPixelRatio,
                    currentX,
                    currentY,
                    -angleDelta,
                    1d / scaleRatio);
                List<VisionToolOverlay> overlays = CreateOverlays(
                    validBounds,
                    referenceX,
                    referenceY,
                    referenceWidth,
                    referenceHeight,
                    validPixelRatio);

                stopwatch.Stop();
                if (!IsFinite(validPixelRatio) || validPixelRatio < minimumValidPixelRatio)
                {
                    // 운영자가 정한 유효 픽셀 비율 게이트 미달은 실행 오류가 아니라 NG입니다.
                    // 정규화한 이미지(resultImage)와 비율·유효 영역을 NG 결과에 넘겨 어느 부분이 비었는지 보이게 합니다.
                    // resultImage의 해제 책임은 NG 결과로 넘어갑니다.
                    VisionToolResult ng = VisionPipelineJudgment.Ng(
                        $"NormalizeImage valid-pixel ratio {validPixelRatio:0.###} is below the required {minimumValidPixelRatio:0.###}.",
                        stopwatch.Elapsed,
                        resultImage);
                    foreach (KeyValuePair<string, double> metric in metrics)
                    {
                        ng.Metrics[metric.Key] = metric.Value;
                    }

                    ng.Overlays.AddRange(overlays);
                    return ng;
                }

                return new NormalizedResult(resultImage, stopwatch.Elapsed, metrics, overlays, footprint);
            }
            catch (Exception ex)
            {
                stopwatch.Stop();
                return VisionToolResult.Failed(
                    VisionToolErrorCode.OpenCvExecutionFailed,
                    "NormalizeImage inverse similarity transform failed. " + ex.Message,
                    stopwatch.Elapsed,
                    ex);
            }
        }

        internal static Mat CreateMatrix(double currentX, double currentY, double referenceX, double referenceY,
            double angleDelta, double scaleRatio)
        {
            Mat matrix = Cv2.GetRotationMatrix2D(new Point2f((float)currentX, (float)currentY), -angleDelta, 1d / scaleRatio);
            matrix.Set(0, 2, matrix.At<double>(0, 2) + referenceX - currentX);
            matrix.Set(1, 2, matrix.At<double>(1, 2) + referenceY - currentY);
            return matrix;
        }

        internal sealed class NormalizedResult : VisionToolResult
        {
            internal NormalizedResult(Mat image, TimeSpan elapsed, Dictionary<string, double> metrics,
                List<VisionToolOverlay> overlays, VisionPipelineNormalizedSourceFootprint footprint)
            {
                Success = true;
                ResultImage = image;
                Elapsed = elapsed;
                foreach (KeyValuePair<string, double> metric in metrics)
                {
                    Metrics.Add(metric.Key, metric.Value);
                }

                Overlays.AddRange(overlays);
                Footprint = footprint;
            }

            internal VisionPipelineNormalizedSourceFootprint Footprint { get; }
        }

        private static Dictionary<string, double> CreateMetrics(
            Mat source,
            Mat result,
            int referenceWidth,
            int referenceHeight,
            double validPixelRatio,
            double currentX,
            double currentY,
            double correctionAngle,
            double correctionScale)
        {
            return new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase)
            {
                [VisionPipelineKnownMetrics.SourceImageWidth] = source.Width,
                [VisionPipelineKnownMetrics.SourceImageHeight] = source.Height,
                [VisionPipelineKnownMetrics.SourceImageChannels] = source.Channels(),
                [VisionPipelineKnownMetrics.ResultImageWidth] = result.Width,
                [VisionPipelineKnownMetrics.ResultImageHeight] = result.Height,
                [VisionPipelineKnownMetrics.ResultImageChannels] = result.Channels(),
                [VisionPipelineKnownMetrics.FixtureReferenceImageWidth] = referenceWidth,
                [VisionPipelineKnownMetrics.FixtureReferenceImageHeight] = referenceHeight,
                [VisionPipelineKnownMetrics.FixtureNormalizedImageWidth] = result.Width,
                [VisionPipelineKnownMetrics.FixtureNormalizedImageHeight] = result.Height,
                [VisionPipelineKnownMetrics.FixtureValidPixelRatio] = validPixelRatio,
                [VisionPipelineKnownMetrics.FixtureAppliedCenterX] = currentX,
                [VisionPipelineKnownMetrics.FixtureAppliedCenterY] = currentY,
                [VisionPipelineKnownMetrics.FixtureAppliedAngle] = correctionAngle,
                [VisionPipelineKnownMetrics.FixtureAppliedScaleRatio] = correctionScale
            };
        }

        private static List<VisionToolOverlay> CreateOverlays(
            Rect validBounds,
            double referenceX,
            double referenceY,
            int width,
            int height,
            double validPixelRatio)
        {
            float centerX = (float)Math.Clamp(referenceX, 0d, Math.Max(0d, width - 1d));
            float centerY = (float)Math.Clamp(referenceY, 0d, Math.Max(0d, height - 1d));
            float axisHalfLength = Math.Max(12f, Math.Min(width, height) * 0.06f);
            return new List<VisionToolOverlay>
            {
                new VisionToolOverlay
                {
                    Kind = VisionToolOverlayKind.Rectangle,
                    Label = $"Valid normalized pixels {validPixelRatio:P1}",
                    Bounds = new RectangleF(validBounds.X, validBounds.Y, validBounds.Width, validBounds.Height),
                    Center = new PointF(
                        validBounds.X + validBounds.Width / 2f,
                        validBounds.Y + validBounds.Height / 2f)
                },
                new VisionToolOverlay
                {
                    Kind = VisionToolOverlayKind.Line,
                    Label = "Reference X axis",
                    Start = new PointF(Math.Max(0f, centerX - axisHalfLength), centerY),
                    End = new PointF(Math.Min(width - 1f, centerX + axisHalfLength), centerY)
                },
                new VisionToolOverlay
                {
                    Kind = VisionToolOverlayKind.Line,
                    Label = "Reference Y axis",
                    Start = new PointF(centerX, Math.Max(0f, centerY - axisHalfLength)),
                    End = new PointF(centerX, Math.Min(height - 1f, centerY + axisHalfLength))
                },
                new VisionToolOverlay
                {
                    Kind = VisionToolOverlayKind.Point,
                    Label = "Reference center",
                    Center = new PointF(centerX, centerY)
                }
            };
        }

        private static Rect ResolveValidBounds(Mat validMask, int width, int height)
        {
            if (validMask == null
                || validMask.Empty()
                || validMask.Type() != MatType.CV_8UC1
                || validMask.Width != width
                || validMask.Height != height)
            {
                throw new InvalidOperationException(
                    "NormalizeImage valid-pixel mask must be a non-empty 8-bit single-channel image with the taught reference size.");
            }

            int left = width;
            int top = height;
            int right = -1;
            int bottom = -1;
            byte[] rowPixels = new byte[width];
            for (int y = 0; y < height; y++)
            {
                Marshal.Copy(validMask.Ptr(y), rowPixels, 0, width);
                for (int x = 0; x < width; x++)
                {
                    if (rowPixels[x] == 0)
                    {
                        continue;
                    }

                    left = Math.Min(left, x);
                    top = Math.Min(top, y);
                    right = Math.Max(right, x);
                    bottom = Math.Max(bottom, y);
                }
            }

            return right < left || bottom < top
                ? new Rect(0, 0, width, height)
                : new Rect(left, top, right - left + 1, bottom - top + 1);
        }

        private bool TryGetRequiredDouble(string key, out double value)
        {
            value = GetDouble(key, double.NaN);
            return IsFinite(value);
        }

        private string GetString(string key, string defaultValue = "")
        {
            foreach (KeyValuePair<string, string> parameter in parameters)
            {
                if (string.Equals(parameter.Key, key, StringComparison.OrdinalIgnoreCase))
                {
                    return string.IsNullOrWhiteSpace(parameter.Value) ? defaultValue : parameter.Value.Trim();
                }
            }

            return defaultValue;
        }

        private int GetInt(string key, int defaultValue)
        {
            return int.TryParse(GetString(key), NumberStyles.Integer, CultureInfo.InvariantCulture, out int value)
                ? value
                : defaultValue;
        }

        private double GetDouble(string key, double defaultValue)
        {
            return double.TryParse(GetString(key), NumberStyles.Float, CultureInfo.InvariantCulture, out double value)
                ? value
                : defaultValue;
        }

        private TEnum GetEnum<TEnum>(string key, TEnum defaultValue) where TEnum : struct
        {
            return Enum.TryParse(GetString(key), true, out TEnum value) ? value : defaultValue;
        }

        private static bool IsFinite(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }
    }
}
