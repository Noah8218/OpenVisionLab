using OpenCvSharp;
using OpenVisionLab.Vision2D.Pipeline;
using OpenVisionLab.Vision2D.Result;
using OpenVisionLab.Vision2D.Tool;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace OpenVisionLab
{
    internal sealed record VisionPlanarFrameIdentity(
        string CameraId, string OpticalFrameId, string DomainId, string PlaneId)
    {
        internal bool IsComplete => !string.IsNullOrWhiteSpace(CameraId)
            && !string.IsNullOrWhiteSpace(OpticalFrameId)
            && !string.IsNullOrWhiteSpace(DomainId)
            && !string.IsNullOrWhiteSpace(PlaneId);
    }

    internal sealed record VisionApprovedPlanarCalibration(
        string Id, VisionPlanarFrameIdentity Frame, PlanarPixelCalibration Mapping);

    internal sealed record VisionBoundNativeAcquisition(
        string AcquisitionId, string FrameId, string Layer, VisionPlanarFrameIdentity Frame, string PixelSha256);

    // An approved host supplies calibration and acquisition metadata independently. This is not a recipe input.
    internal sealed record VisionPlanarMeasurementBinding(
        string StepName, string RequestedCalibrationId, VisionApprovedPlanarCalibration Approved,
        VisionBoundNativeAcquisition Acquisition);

    internal sealed class VisionPipelinePlanarMeasurementRun
    {
        private const string ScalarScaleParameter = "PIXELPERMM";
        private const string SourceHashDomain = "OpenVisionLab.NativePixels.v1";
        private readonly VisionPlanarMeasurementBinding binding;
        private readonly string sourceLayer;
        private readonly string invalidBinding;
        private readonly Dictionary<VisionToolResult, VisionPipelineSourceFrameId> producerFrames = new();
        private VisionToolResult refusedResult;
        private string refusalMessage;

        internal VisionPipelinePlanarMeasurementRun(
            VisionPlanarMeasurementBinding binding, string sourceLayer, Mat sourceSnapshot)
        {
            this.binding = binding;
            this.sourceLayer = sourceLayer;
            invalidBinding = Validate(sourceSnapshot);
        }

        internal static string FindTargetError(VisionPipeline pipeline, VisionPlanarMeasurementBinding binding)
        {
            if (string.IsNullOrWhiteSpace(binding.StepName))
            {
                return OpenVisionLanguageService.T("Workbench.PlanarMeasurement.TargetNameRequired");
            }

            VisionPipelineStep[] matches = pipeline.Steps.Where(step => step?.Enabled == true
                    && string.Equals(step.Name, binding.StepName, StringComparison.OrdinalIgnoreCase))
                .Take(2).ToArray();
            if (matches.Length != 1)
            {
                return TargetError(matches.Length == 0 ? "Workbench.PlanarMeasurement.TargetMissing"
                    : "Workbench.PlanarMeasurement.TargetAmbiguous");
            }

            VisionPipelineStep target = matches[0];
            if (!VisionPipelineGeometryMeasureService.IsGeometryMeasure(target.ToolType)
                || !target.Parameters.TryGetValue(VisionPipelineGeometryMeasureService.ModeParameter, out string mode)
                || !Enum.TryParse(mode, true, out GeometryMeasurementMode measurementMode)
                || measurementMode != GeometryMeasurementMode.PointLineDistance)
            {
                return TargetError("Workbench.PlanarMeasurement.TargetUnsupported");
            }

            return null;

            string TargetError(string key) => string.Format(CultureInfo.CurrentCulture,
                OpenVisionLanguageService.T(key), binding.StepName);
        }

        internal bool AppliesTo(VisionPipelineStep step) =>
            step != null && VisionPipelineGeometryMeasureService.IsGeometryMeasure(step.ToolType)
            && string.Equals(step.Name, binding.StepName, StringComparison.OrdinalIgnoreCase);

        internal void RecordAcceptedSource(VisionToolResult result, VisionPipelineSourceFrameId frame)
        {
            producerFrames.Add(result, frame);
        }

        // The planar path cannot fall back to an authored scalar if a binding is refused.
        internal static VisionPipelineStep WithoutScalarScale(VisionPipelineStep step)
        {
            string[] scalarKeys = step.Parameters.Keys
                .Where(key => string.Equals(key, ScalarScaleParameter, StringComparison.OrdinalIgnoreCase))
                .ToArray();
            if (scalarKeys.Length == 0) { return step; }

            VisionPipelineStep copy = VisionPipelineStepEditService.CopyStep(step);
            foreach (string key in scalarKeys) { copy.Parameters.Remove(key); }
            return copy;
        }

        internal string PublishDistance(
            VisionPipelineStep step, GeometryMeasurementMode mode, VisionPipelineSourceFrameId frame,
            VisionPipelineGeometryFeatureResult point, VisionPipelineGeometryFeatureResult line,
            VisionToolResult pointProducer, VisionToolResult lineProducer, VisionToolResult result)
        {
            if (invalidBinding != null) { return Refused(invalidBinding); }
            if (mode != GeometryMeasurementMode.PointLineDistance)
                return Refused("the bound step is not PointLineDistance");
            if (step.Parameters.Keys.Any(key => string.Equals(key, ScalarScaleParameter, StringComparison.OrdinalIgnoreCase)))
                return Refused("the bound step also specifies PIXELPERMM");
            if (frame.WriteStep != 0 || !string.Equals(frame.Layer, sourceLayer, StringComparison.OrdinalIgnoreCase)
                || !UsesFrame(pointProducer, frame) || !UsesFrame(lineProducer, frame))
            {
                return Refused("the consumer and both producers must use the same current native input frame");
            }

            if (!string.Equals(line.FeatureName, "Segment", StringComparison.Ordinal) || lineProducer.LineGauges == null)
                return Refused("a LineGauge Segment with retained subpixel support is required");
            LineGaugeSubpixelEvidence[] candidates = lineProducer.LineGauges
                .Select(observation => observation.SubpixelEvidence)
                .Where(evidence => evidence?.HasFit == true)
                .Take(2).ToArray();
            if (candidates.Length != 1 || candidates[0].SampleCount < 3 || candidates[0].SampleCount != line.SupportCount)
                return Refused("the selected line has no unique retained subpixel support");

            PlanarPixelCalibration calibration = binding.Approved.Mapping;
            var pointStatus = calibration.MapToMillimeters(new Point2d(point.CenterX, point.CenterY), out Point2d? mappedPoint);
            if (pointStatus != PlanarCalibrationStatus.Measured || !mappedPoint.HasValue)
                return Refused($"point A was rejected by the calibrated domain ({pointStatus})");

            var sourceSupport = candidates[0].Points;
            var mappedSupport = new Point2d[sourceSupport.Count];
            for (int i = 0; i < sourceSupport.Count; i++)
            {
                var supportStatus = calibration.MapToMillimeters(sourceSupport[i], out Point2d? mapped);
                if (supportStatus != PlanarCalibrationStatus.Measured || !mapped.HasValue)
                    return Refused($"line support was rejected by the calibrated domain ({supportStatus})");

                mappedSupport[i] = mapped.Value;
            }

            var fit = OrthogonalLineFit.Evaluate(mappedSupport);
            var projection = fit.Line?.Project(mappedPoint.Value);
            if (fit.Status != OrthogonalLineFitStatus.Fitted || !projection.HasValue || projection.Value.OutsideObservedSegment
                || !double.IsFinite(projection.Value.SignedDistance))
            {
                return Refused("the projected foot cannot be measured within the mapped line support");
            }

            var footStatus = calibration.MapToPixels(projection.Value.Foot, out Point2d? _);
            if (footStatus != PlanarCalibrationStatus.Measured)
                return Refused($"the projected foot was rejected by the calibrated domain ({footStatus})");

            result.Metrics[VisionPipelineKnownMetrics.GeometryDistanceMm] = Math.Abs(projection.Value.SignedDistance);
            return $"Planar calibration '{binding.Approved.Id}' applied.";

            string Refused(string reason)
            {
                refusedResult = result;
                refusalMessage = $"Planar measurement unavailable: {reason}.";
                return refusalMessage;
            }
        }

        internal string GetRefusal(VisionToolResult result) => ReferenceEquals(refusedResult, result) ? refusalMessage : null;

        private bool UsesFrame(VisionToolResult result, VisionPipelineSourceFrameId frame) =>
            result != null && producerFrames.TryGetValue(result, out VisionPipelineSourceFrameId recorded)
            && recorded.Matches(frame);

        private string Validate(Mat sourceSnapshot)
        {
            VisionApprovedPlanarCalibration approved = binding.Approved;
            VisionBoundNativeAcquisition acquisition = binding.Acquisition;
            if (approved?.Mapping == null || string.IsNullOrWhiteSpace(binding.RequestedCalibrationId)
                || !string.Equals(binding.RequestedCalibrationId, approved.Id, StringComparison.Ordinal))
                return "the approved calibration ID does not match the requested revision";

            if (approved.Frame?.IsComplete != true || acquisition?.Frame?.IsComplete != true
                || approved.Frame != acquisition.Frame)
                return "camera, optical frame, pixel domain or working plane does not match the approved calibration";

            if (string.IsNullOrWhiteSpace(acquisition.AcquisitionId) || string.IsNullOrWhiteSpace(acquisition.FrameId)
                || !string.Equals(acquisition.Layer, sourceLayer, StringComparison.OrdinalIgnoreCase))
                return "the native acquisition identity or input layer does not match this run";

            if (sourceSnapshot == null || sourceSnapshot.Size() != approved.Mapping.ImageSize)
                return "native image dimensions do not match the approved calibration";

            string actualHash = ComputeNativePixelSha256(sourceSnapshot);
            if (actualHash == null || !string.Equals(acquisition.PixelSha256, actualHash, StringComparison.OrdinalIgnoreCase))
                return "the exact native pixel hash does not match the identified acquisition";

            return null;
        }

        // Hashes decoded native pixels, not an encoded image file. The type and dimensions are included,
        // and each row contributes exactly its logical bytes, independent of the source's stride.
        internal static string ComputeNativePixelSha256(Mat input)
        {
            if (input == null || input.Empty() || input.Dims != 2 || input.Depth() != MatType.CV_8U)
                return null;

            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            string header = FormattableString.Invariant($"{SourceHashDomain}|{input.Type()}|{input.Width}|{input.Height}\n");
            hash.AppendData(Encoding.ASCII.GetBytes(header));
            var row = new byte[checked(input.Width * input.ElemSize())];
            for (int i = 0; i < input.Height; i++)
            {
                Marshal.Copy(input.Ptr(i), row, 0, row.Length);
                hash.AppendData(row);
            }

            return Convert.ToHexString(hash.GetHashAndReset());
        }
    }
}
