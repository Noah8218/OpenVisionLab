using OpenCvSharp;
using OpenVisionLab.Vision2D.Pipeline;
using OpenVisionLab.Vision2D.Tool;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using static OpenVisionLab.VisionPipelineStepLinks;

namespace OpenVisionLab
{
    internal static class VisionPipelineFeatureRoi
    {
        internal const string Source = "ROI_FEATURE_STEP";
        internal const string Feature = "ROI_FEATURE_NAME";
        internal static readonly string[] Offsets = { "ROI_OFFSET_X", "ROI_OFFSET_Y", "ROI_OFFSET_ANGLE" };
        internal static readonly string[] Display = { "VIEW_ARROW_X", "VIEW_ARROW_Y", "VIEW_LABEL_X", "VIEW_LABEL_Y" };
        internal static bool IsKey(string key) => Same(key, Source) || Same(key, Feature) || Offsets.Contains(key, StringComparer.OrdinalIgnoreCase);
        internal static bool IsDisplay(string key) => Display.Contains(key, StringComparer.OrdinalIgnoreCase);
        internal static bool Configured(VisionPipelineStep step) => step?.Parameters.Keys.Any(IsKey) == true;
        internal static bool Supports(VisionPipelineStep step) => !VisionPipelineFixtureFrameService.IsConsumer(step)
            && !VisionPipelineMatchRepeat.IsEnabled(step)
            && (Same(step.ToolType, "CaliperEdgePair") || (Same(step.ToolType, "RotatedCaliper")
                && !VisionPipelineCaliperProfilePairsTool.IsEnabled(step) && Read(step, "Shape").ToLowerInvariant() is "" or "line" or "0"));

        internal static IEnumerable<(string Step, string Feature)> Choices(VisionPipelineStep step, IReadOnlyList<VisionPipelineStep> earlier)
        {
            foreach (var source in earlier)
            {
                if (source?.Enabled != true || !Same(source.InputLayer, step.InputLayer) || string.IsNullOrWhiteSpace(source.Name)
                    || earlier.Count(a => a?.Enabled == true && Same(a.Name, source.Name)) != 1
                    || VisionPipelineLineFixtureService.FindSourceFrameOverwrite(source, earlier, step.InputLayer) != null) continue;
                foreach (var feature in VisionPipelineGeometryFeatureCatalog.GetDeclaredFeatures(source, earlier.TakeWhile(a => a != source).ToArray()))
                    yield return (source.Name, feature.FeatureName);
            }
        }

        internal static bool Number(string text, out double value) =>
            double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && double.IsFinite(value) && Math.Abs(value) <= int.MaxValue;
        internal static double Value(VisionPipelineStep step, string key) => Number(Read(step, key), out double value) ? value : 0;

        internal static void Validate(VisionPipelineStep step, IEnumerable<VisionPipelineStep> earlier, ICollection<string> errors)
        {
            if (Configured(step) && (!Supports(step) || step.Parameters.Keys.Count(IsKey) != 5
                || Offsets.Any(k => !Number(Read(step, k), out _))
                || !Choices(step, earlier.ToArray()).Any(c => Same(c.Step, Read(step, Source)) && Same(c.Feature, Read(step, Feature)))))
                errors.Add(step.Name + " · " + OpenVisionLanguageService.T("Workbench.Detail.BadFeature"));
            if (step.Parameters.Keys.Any(IsDisplay) && (!VisionPipelineGeometryMeasureService.IsGeometryMeasure(step.ToolType)
                || Display.Any(k => !Number(Read(step, k), out _))))
                errors.Add(step.Name + " · " + OpenVisionLanguageService.T("Workbench.Detail.BadNumber"));
        }

        internal static VisionPipelineFixtureApplication Prepare(VisionPipelineStep step, VisionPipelineRunResult run, VisionPipelineSourceFrameId input)
        {
            var sources = run.StepResults.Where(r => r.Step?.Enabled == true && Same(r.Step.Name, Read(step, Source))).Take(2).ToArray();
            if (sources.Length == 1 && !sources[0].Skipped && sources[0].AcceptancePassed && sources[0].ToolResult?.Success == true
                && VisionPipelineGeometryFeatureStore.UsesFrame(sources[0].ToolResult, input))
                return Transform(step, VisionPipelineGeometryFeatureStore.Get(sources[0].ToolResult), input);
            return Missing();
        }

        private static VisionPipelineFixtureApplication Missing() => new()
        {
            ErrorCode = VisionToolErrorCode.InvalidRoi,
            Message = OpenVisionLanguageService.T("Workbench.Detail.Missing")
        };

        internal static VisionPipelineFixtureApplication Transform(VisionPipelineStep step,
            IEnumerable<VisionPipelineGeometryFeatureResult> features, VisionPipelineSourceFrameId input)
        {
            var matches = features.Where(f => Same(f.SourceStep, Read(step, Source)) && Same(f.FeatureName, Read(step, Feature))
                && Same(f.CoordinateLayer, step.InputLayer)).Take(2).ToArray();
            if (matches.Length != 1 || Offsets.Any(k => !Number(Read(step, k), out _))) return Missing();
            var f = matches[0];
            double x = f.CenterX, y = f.CenterY, angle = 0;
            if (f.Kind == VisionPipelineGeometryKind.Segment)
            {
                if (f.X1 == f.X2 && f.Y1 == f.Y2) return Missing();
                x = (f.X1 + f.X2) / 2;
                y = (f.Y1 + f.Y2) / 2;
                angle = Math.Atan2(f.Y2 - f.Y1, f.X2 - f.X1);
            }
            double dx = Value(step, Offsets[0]), dy = Value(step, Offsets[1]);
            Point2d origin;
            if (Same(step.ToolType, "CaliperEdgePair"))
            {
                if (!VisionPipelineCaliperEdgePairTool.TryReadPoint(Read(step, "SectionCenter"), out origin)) return Missing();
            }
            else
            {
                var defaults = new Vision2D.Property.RotatedCaliperToolProperty();
                origin = new Point2d(Read(step, "CenterX").Length == 0 ? defaults.CenterX : Value(step, "CenterX"),
                    Read(step, "CenterY").Length == 0 ? defaults.CenterY : Value(step, "CenterY"));
            }
            // Image Y increases downwards. Fixture uses the opposite sign for positive rotation.
            var frame = new VisionPipelineFixtureFrame
            {
                Name = f.Identity, SourceLayer = input.Layer, MeasurementSource = input,
                ReferenceX = origin.X, ReferenceY = origin.Y,
                CurrentX = x + dx * Math.Cos(angle) - dy * Math.Sin(angle),
                CurrentY = y + dx * Math.Sin(angle) + dy * Math.Cos(angle),
                CurrentAngle = -(angle * 180 / Math.PI + Value(step, Offsets[2]))
            };
            if (!double.IsFinite(frame.CurrentX + frame.CurrentY + frame.CurrentAngle)
                || frame.CurrentX < 0 || frame.CurrentX >= f.ImageWidth || frame.CurrentY < 0 || frame.CurrentY >= f.ImageHeight) return Missing();
            return VisionPipelineFixtureFrameService.PrepareMeasurementRuntimeStep(step, frame, input);
        }
    }
}
