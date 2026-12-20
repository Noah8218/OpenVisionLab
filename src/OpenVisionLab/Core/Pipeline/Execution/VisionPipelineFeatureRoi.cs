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
        internal const string WidthMargin = "ROI_WIDTH_MARGIN_PX";
        internal const string HeightMargin = "ROI_HEIGHT_MARGIN_PX";
        internal static readonly string[] Display = { "VIEW_ARROW_X", "VIEW_ARROW_Y", "VIEW_LABEL_X", "VIEW_LABEL_Y" };
        internal static bool IsKey(string key) => Same(key, Source) || Same(key, Feature) || Offsets.Contains(key, StringComparer.OrdinalIgnoreCase)
            || Same(key, WidthMargin) || Same(key, HeightMargin);
        internal static bool IsDisplay(string key) => Display.Contains(key, StringComparer.OrdinalIgnoreCase);
        internal static bool Configured(VisionPipelineStep step) => step?.Parameters.Keys.Any(IsKey) == true;
        internal static bool IsArea(VisionPipelineStep step) => Same(step?.ToolType, "Mean") || Same(step?.ToolType, "Blob");
        internal static bool Supports(VisionPipelineStep step) => !VisionPipelineFixtureFrameService.IsConsumer(step)
            && !VisionPipelineMatchRepeat.IsEnabled(step)
            && (IsArea(step) || Same(step.ToolType, "CaliperEdgePair") || (Same(step.ToolType, "RotatedCaliper")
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
            string error = ValidateSettings(step, earlier.ToArray());
            if (error != null) errors.Add(step.Name + " · " + error);
            if (step.Parameters.Keys.Any(IsDisplay) && (!VisionPipelineGeometryMeasureService.IsGeometryMeasure(step.ToolType)
                || Display.Any(k => !Number(Read(step, k), out _))))
                errors.Add(step.Name + " · " + OpenVisionLanguageService.T("Workbench.Detail.BadNumber"));
        }

        internal static string ValidateSettings(VisionPipelineStep step, IReadOnlyList<VisionPipelineStep> earlier)
        {
            if (!Configured(step)) return null;
            string sourceName = Read(step, Source);
            string featureName = Read(step, Feature);
            var keys = step.Parameters.Keys.Where(IsKey).ToArray();
            if (!Supports(step) || keys.Distinct(StringComparer.OrdinalIgnoreCase).Count() != keys.Length
                || Offsets.Any(k => !Number(Read(step, k), out _))
                || !Choices(step, earlier).Any(c => Same(c.Step, sourceName) && Same(c.Feature, featureName)))
                return OpenVisionLanguageService.T("Workbench.Detail.BadFeature");

            var sizeKeys = keys.Where(k => Same(k, WidthMargin) || Same(k, HeightMargin)).ToArray();
            var source = earlier.Single(s => s?.Enabled == true && Same(s.Name, sourceName));
            if (sizeKeys.Length > 0 && (!IsArea(step) || !CanSize(source, featureName)
                || sizeKeys.Any(k => !Number(Read(step, k), out double margin) || margin < 0)))
                return OpenVisionLanguageService.T("Workbench.Region.BadSize");
            if (IsArea(step) && (!HasBaseRectangle(step) || Value(step, Offsets[2]) != 0))
                return OpenVisionLanguageService.T("Workbench.Region.NeedRectangle");
            return null;
        }

        internal static bool CanSize(VisionPipelineStep step, string name) =>
            Same(step?.ToolType, "Blob") && Same(name, "Center")
            || VisionPipelineGeometryFeatureCatalog.GetDeclaredFeatures(step).Any(f =>
                Same(f.FeatureName, name) && f.Kind is VisionPipelineGeometryKind.Circle or VisionPipelineGeometryKind.Segment);

        private static bool HasBaseRectangle(VisionPipelineStep step)
        {
            Rect roi = VisionPipelineAppToolFactory.GetRect(step.Parameters, "CvROI", default);
            return bool.TryParse(Read(step, "USE_ROI"), out bool enabled) && enabled
                && !Same(Read(step, "USE_MULTI_ROI"), "true") && roi.Width > 0 && roi.Height > 0;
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
            if (IsArea(step)) return TransformArea(step, f, input);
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

        private static VisionPipelineFixtureApplication TransformArea(VisionPipelineStep step,
            VisionPipelineGeometryFeatureResult feature, VisionPipelineSourceFrameId input)
        {
            if (!HasBaseRectangle(step) || Value(step, Offsets[2]) != 0) return Missing();
            Rect saved = VisionPipelineAppToolFactory.GetRect(step.Parameters, "CvROI", default);
            double diameter = 2 * feature.RadiusPx;
            double lengthX = feature.X2 - feature.X1;
            double lengthY = feature.Y2 - feature.Y1;
            double length = Math.Sqrt(lengthX * lengthX + lengthY * lengthY);
            double Measure(double? bounds) => feature.Kind switch
            {
                VisionPipelineGeometryKind.Circle => diameter,
                VisionPipelineGeometryKind.Segment => length,
                _ => bounds ?? double.NaN
            };

            double Dimension(string key, double detected, int fallback)
            {
                if (!step.Parameters.Keys.Any(k => Same(k, key))) return fallback;
                return Number(Read(step, key), out double margin) && margin >= 0 && detected > 0
                    ? Math.Round(detected + 2 * margin, MidpointRounding.AwayFromZero)
                    : double.NaN;
            }

            double width = Dimension(WidthMargin, Measure(feature.BoundsWidthPx), saved.Width);
            double height = Dimension(HeightMargin, Measure(feature.BoundsHeightPx), saved.Height);
            double centerX = feature.CenterX + Value(step, Offsets[0]);
            double centerY = feature.CenterY + Value(step, Offsets[1]);
            // Geometry uses pixel centers and CvROI uses integer pixel edges.
            double left = Math.Round(centerX - (width - 1) / 2, MidpointRounding.AwayFromZero);
            double top = Math.Round(centerY - (height - 1) / 2, MidpointRounding.AwayFromZero);
            if (!double.IsFinite(left + top + width + height) || width < 1 || height < 1
                || centerX < 0 || centerY < 0 || centerX >= feature.ImageWidth || centerY >= feature.ImageHeight
                || left < 0 || top < 0 || left + width > feature.ImageWidth || top + height > feature.ImageHeight)
                return new VisionPipelineFixtureApplication
                {
                    ErrorCode = VisionToolErrorCode.InvalidRoi,
                    Message = OpenVisionLanguageService.T("Workbench.Region.InvalidRuntime")
                };

            Rect roi = new((int)left, (int)top, (int)width, (int)height);
            VisionPipelineStep runtime = VisionPipelineStepEditService.CopyStep(step);
            foreach (string key in runtime.Parameters.Keys.Where(k => IsKey(k) || Same(k, "CvROI")).ToArray())
                runtime.Parameters.Remove(key);
            runtime.Parameters["CvROI"] = FormattableString.Invariant($"{roi.X},{roi.Y},{roi.Width},{roi.Height}");
            return new VisionPipelineFixtureApplication
            {
                Success = true, Applied = true, RuntimeStep = runtime, EffectiveRoi = roi, HasEffectiveRoi = true,
                Frame = new VisionPipelineFixtureFrame
                {
                    Name = feature.Identity, SourceLayer = input.Layer, MeasurementSource = input,
                    ReferenceX = saved.X + (saved.Width - 1) / 2D, ReferenceY = saved.Y + (saved.Height - 1) / 2D,
                    CurrentX = centerX, CurrentY = centerY
                }
            };
        }
    }
}
