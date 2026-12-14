using OpenCvSharp;
using OpenVisionLab.Vision2D;
using OpenVisionLab.Vision2D.Pipeline;
using OpenVisionLab.Vision2D.Result;
using OpenVisionLab.Vision2D.Tool;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Threading;

namespace OpenVisionLab
{
    internal sealed class VisionPipelineMeasurementRangeTool : ICancellableVisionTool
    {
        private const string MinimumParameter = "Minimum";
        private const string MaximumParameter = "Maximum";
        private const string ChannelOrderParameter = "ChannelOrder";
        private const string ExclusionRadiusParameter = "ExclusionRadiusPx";
        private const string BackgroundRadiusParameter = "BackgroundRadiusPx";
        private const string MinimumNeighborsParameter = "MinimumValidNeighbors";
        private static readonly string[] labParameters = { MinimumParameter, MaximumParameter, "ReferenceR", "ReferenceG", "ReferenceB", ChannelOrderParameter };
        private static readonly string[] spotParameters =
        {
            MinimumParameter, MaximumParameter, ExclusionRadiusParameter, BackgroundRadiusParameter, MinimumNeighborsParameter,
            VisionPipelineGrayMeasurement.ConvertColorToGray
        };

        private readonly bool isLab;
        private readonly float minimum;
        private readonly float maximum;
        private readonly LabColorD65 reference;
        private readonly ImageChannelOrder channelOrder;
        private readonly int exclusionRadius;
        private readonly int backgroundRadius;
        private readonly int minimumNeighbors;
        private readonly bool convertColorToGray;

        internal VisionPipelineMeasurementRangeTool(VisionPipelineStep step)
        {
            Name = step.Name;
            isLab = VisionPipelineNormalizer.NormalizeToolType(step.ToolType) == "labcolorrange";
            if (step.InputDisplayOnly || step.OutputDisplayOnly || step.Artifacts.Count != 0)
            {
                throw new ArgumentException(OpenVisionLanguageService.T("Workbench.Range.UnsupportedStepOptions"));
            }

            HashSet<string> allowed = new HashSet<string>(isLab ? labParameters : spotParameters, StringComparer.OrdinalIgnoreCase);
            Dictionary<string, string> parameters = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (KeyValuePair<string, string> parameter in step.Parameters)
            {
                if (VisionPipelineNormalizer.IsBranchInputParameter(parameter.Key))
                {
                    if (!bool.TryParse(parameter.Value, out _))
                    {
                        throw ParameterError("BooleanParameter", parameter.Key);
                    }
                    continue;
                }

                if (!allowed.Contains(parameter.Key)) { throw ParameterError("UnsupportedParameter", parameter.Key); }
                if (!parameters.TryAdd(parameter.Key, parameter.Value)) { throw ParameterError("DuplicateParameter", parameter.Key); }
            }

            minimum = ReadBound(parameters, MinimumParameter);
            maximum = ReadBound(parameters, MaximumParameter);
            if (minimum > maximum)
            {
                throw new ArgumentException(OpenVisionLanguageService.T("Workbench.Range.BoundOrder"));
            }
            if (isLab)
            {
                if (minimum < 0) { throw new ArgumentException(OpenVisionLanguageService.T("Workbench.Range.LabMinimum")); }
                reference = LabColorD65.FromSrgb(ReadByte(parameters, "ReferenceR"), ReadByte(parameters, "ReferenceG"), ReadByte(parameters, "ReferenceB"));
                parameters.TryGetValue(ChannelOrderParameter, out string order);
                if (string.Equals(order?.Trim(), "Bgr", StringComparison.OrdinalIgnoreCase))
                {
                    channelOrder = ImageChannelOrder.Bgr;
                }
                else if (string.Equals(order?.Trim(), "Rgb", StringComparison.OrdinalIgnoreCase))
                {
                    channelOrder = ImageChannelOrder.Rgb;
                }
                else
                {
                    throw new ArgumentException(OpenVisionLanguageService.T("Workbench.Range.ChannelOrder"));
                }
            }
            else
            {
                exclusionRadius = ReadInteger(parameters, ExclusionRadiusParameter, 0);
                backgroundRadius = ReadInteger(parameters, BackgroundRadiusParameter, 1);
                minimumNeighbors = ReadInteger(parameters, MinimumNeighborsParameter, 1);
                if (backgroundRadius <= exclusionRadius)
                {
                    throw new ArgumentException(OpenVisionLanguageService.T("Workbench.Range.RadiusOrder"));
                }
                if (parameters.TryGetValue(VisionPipelineGrayMeasurement.ConvertColorToGray, out string convert)
                    && !bool.TryParse(convert, out convertColorToGray))
                {
                    throw ParameterError("BooleanParameter", VisionPipelineGrayMeasurement.ConvertColorToGray);
                }
            }
        }

        public string Name { get; }

        internal static bool IsRangeTool(VisionPipelineStep step) =>
            VisionPipelineNormalizer.NormalizeToolType(step?.ToolType) is "labcolorrange" or "localspotrange";

        internal static string GetSourceError(VisionPipelineStep step, string sourceLayer, bool inputWasWritten)
        {
            if (!IsRangeTool(step) || (!inputWasWritten && string.Equals(step.InputLayer, sourceLayer, StringComparison.OrdinalIgnoreCase)))
            {
                return null;
            }

            return string.Format(CultureInfo.CurrentCulture, OpenVisionLanguageService.T("Workbench.Range.OriginalSource"),
                step.Name, sourceLayer, step.InputLayer);
        }

        public VisionToolResult Execute(Mat source) => Execute(source, CancellationToken.None);

        public VisionToolResult Execute(Mat source, CancellationToken cancellationToken)
        {
            Stopwatch stopwatch = Stopwatch.StartNew();
            cancellationToken.ThrowIfCancellationRequested();
            if (source == null || source.IsDisposed || source.Empty() || source.Dims != 2)
            {
                return FailInput(isLab ? "LabInput" : "SpotInput", stopwatch);
            }

            GrayMeasurementMap measurements;
            if (isLab)
            {
                if (source.Type() != MatType.CV_8UC3) { return FailInput("LabInput", stopwatch); }
                measurements = reference.MeasureDeltaE76(source, channelOrder, cancellationToken: cancellationToken);
            }
            else
            {
                if (!VisionPipelineGrayMeasurement.TryConvertInput(source, convertColorToGray, out Mat converted))
                {
                    return FailInput("SpotInput", stopwatch);
                }

                using (converted)
                {
                    measurements = LocalSpotInspection.MeasureResponse(converted ?? source, exclusionRadius, backgroundRadius,
                        minimumNeighbors, cancellationToken: cancellationToken).Response;
                }
            }

            using Mat validMask = measurements.CreateValidMask();
            cancellationToken.ThrowIfCancellationRequested();
            int validCount = Cv2.CountNonZero(validMask);
            if (validCount == 0) { return FailInput("NoValidPixels", stopwatch); }

            Mat mask = measurements.CreateRangeMask(minimum, maximum);
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                var metrics = new Dictionary<string, double>
                {
                    [VisionPipelineKnownMetrics.RangeValidPixelCount] = validCount,
                    [VisionPipelineKnownMetrics.RangeSelectedPixelCount] = Cv2.CountNonZero(mask)
                };
                return VisionToolResult.Passed(mask, stopwatch.Elapsed, metrics);
            }
            catch
            {
                mask.Dispose();
                throw;
            }
        }

        private static float ReadBound(Dictionary<string, string> parameters, string key)
        {
            if (!parameters.TryGetValue(key, out string value)
                || !float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float result)
                || !float.IsFinite(result))
            {
                throw ParameterError("FiniteParameter", key);
            }
            return result;
        }

        private static byte ReadByte(Dictionary<string, string> parameters, string key)
        {
            if (!parameters.TryGetValue(key, out string value)
                || !byte.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out byte result))
            {
                throw ParameterError("ByteParameter", key);
            }
            return result;
        }

        private static int ReadInteger(Dictionary<string, string> parameters, string key, int minimumValue)
        {
            if (!parameters.TryGetValue(key, out string value)
                || !int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int result)
                || result < minimumValue)
            {
                throw ParameterError("IntegerParameter", key, minimumValue);
            }
            return result;
        }

        private static ArgumentException ParameterError(string messageKey, params object[] args) =>
            new ArgumentException(string.Format(CultureInfo.CurrentCulture, OpenVisionLanguageService.T("Workbench.Range." + messageKey), args));

        private static VisionToolResult FailInput(string messageKey, Stopwatch stopwatch) =>
            VisionToolResult.Failed(VisionToolErrorCode.InputImageInvalid, OpenVisionLanguageService.T("Workbench.Range." + messageKey), stopwatch.Elapsed);
    }
}
