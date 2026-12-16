using OpenVisionLab.Mvvm;
using OpenVisionLab.Vision2D.Pipeline;
using OpenVisionLab.Vision2D.Tool;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Input;
using static OpenVisionLab.VisionPipelineStepLinks;
using Roi = OpenVisionLab.VisionPipelineFeatureRoi;

namespace OpenVisionLab
{
    public sealed class WorkbenchViewerDetail : ObservableObject
    {
        private readonly OpenVisionWorkbenchToolViewModel owner;
        private string identity;
        private Choice choice;
        private string warning = "";

        internal WorkbenchViewerDetail(OpenVisionWorkbenchToolViewModel owner)
        {
            this.owner = owner;
            ApplyCommand = new RelayCommand(Apply, () => owner.IsStepEditing && owner.CanEditParameters);
        }

        public sealed record Choice(string Step, string Feature, string Title);
        public bool HasRoi { get; private set; }
        public bool HasDimension { get; private set; }
        public bool Available => HasDimension || HasRoi;
        public List<Choice> Choices { get; private set; }
        public Choice Selected { get => choice; set { if (value != null) SetProperty(ref choice, value); } }
        public string X { get; set; }
        public string Y { get; set; }
        public string Angle { get; set; }
        public string LabelX { get; set; }
        public string LabelY { get; set; }
        public string Warning { get => warning; private set => SetProperty(ref warning, value); }
        public ICommand ApplyCommand { get; }

        internal void Reload(VisionPipelineStep step)
        {
            bool roi = step != null && (Roi.Supports(step) || Roi.Configured(step));
            bool dimension = step != null && VisionPipelineGeometryMeasureService.IsGeometryMeasure(step.ToolType)
                && VisionPipelineGeometryMeasureService.TryGetMode(step, out var mode) && mode is GeometryMeasurementMode.PointPointDistance
                    or GeometryMeasurementMode.PointLineDistance or GeometryMeasurementMode.LineLineDistance or GeometryMeasurementMode.SegmentSegmentDistance
                    or GeometryMeasurementMode.PointLineProjection or GeometryMeasurementMode.PointCircleProjection or GeometryMeasurementMode.PointArcProjection;
            string name = OpenVisionLanguageService.T("Workbench.Detail.Fixed");
            var choices = new List<Choice> { new("", "", name) };
            if (roi) choices.AddRange(Roi.Choices(step, owner.RepeatEarlier).Select(c => new Choice(c.Step, c.Feature, c.Step + " / " + c.Feature)));
            string id = step == null ? "" : owner.TeachingStepIndex + "|" + step.Name + "|" + step.ToolType + "|" + dimension + "|" + step.InputLayer
                + "|" + string.Join("|", choices) + "|" + string.Join("|", step.Parameters.Where(k => Roi.IsKey(k.Key) || Roi.IsDisplay(k.Key)));
            if (identity == id) return;
            identity = id;
            HasRoi = roi;
            HasDimension = dimension;
            Choices = choices;
            choice = choices.FirstOrDefault(c => Same(c.Step, Read(step, Roi.Source)) && Same(c.Feature, Read(step, Roi.Feature)));
            Warning = "";
            if (choice == null)
            {
                choices.Add(choice = new Choice(Read(step, Roi.Source), Read(step, Roi.Feature), Read(step, Roi.Source) + " / " + Read(step, Roi.Feature)));
                Warning = OpenVisionLanguageService.T("Workbench.Detail.BadFeature");
            }
            string Field(string key) => Read(step, key).Length == 0 ? "0" : Read(step, key);
            X = Field(roi ? Roi.Offsets[0] : Roi.Display[0]);
            Y = Field(roi ? Roi.Offsets[1] : Roi.Display[1]);
            Angle = Field(Roi.Offsets[2]);
            LabelX = Field(Roi.Display[2]);
            LabelY = Field(Roi.Display[3]);
            OnPropertyChanged(string.Empty);
        }

        private void Apply()
        {
            string[] fields = HasRoi ? new[] { X, Y, Angle } : new[] { X, Y, LabelX, LabelY };
            bool clear = HasRoi && Selected.Step.Length == 0;
            if (!clear && fields.Any(value => !Roi.Number(value, out _)))
            {
                Warning = OpenVisionLanguageService.T("Workbench.Detail.BadNumber");
                return;
            }
            if (HasRoi && !clear && (!Roi.Supports(owner.CurrentStep)
                || !Roi.Choices(owner.CurrentStep, owner.RepeatEarlier).Any(c => Same(c.Step, Selected.Step) && Same(c.Feature, Selected.Feature))))
            {
                Warning = OpenVisionLanguageService.T("Workbench.Detail.BadFeature");
                return;
            }
            Warning = "";
            identity = null;
            owner.EditViewerSettings(step =>
            {
                foreach (string key in step.Parameters.Keys.Where(k => Roi.IsKey(k) || Roi.IsDisplay(k)).ToArray()) step.Parameters.Remove(key);
                if (clear || (HasDimension && fields.All(v => double.Parse(v, CultureInfo.InvariantCulture) == 0))) return;
                if (HasRoi)
                {
                    step.Parameters[Roi.Source] = Selected.Step;
                    step.Parameters[Roi.Feature] = Selected.Feature;
                }
                for (int i = 0; i < fields.Length; i++) step.Parameters[(HasRoi ? Roi.Offsets : Roi.Display)[i]] = fields[i].Trim();
            }, displayOnly: HasDimension);
        }

        internal void Preview(List<OpenVisionMainPaneOverlay> overlays, VisionPipelineStep step)
        {
            var source = owner.GetRepeatSource(Read(step, Roi.Source), out _);
            if (source == null || !Roi.Supports(step) || !Roi.Choices(step, owner.RepeatEarlier)
                .Any(c => Same(c.Step, Read(step, Roi.Source)) && Same(c.Feature, Read(step, Roi.Feature)))) return;
            var pose = Roi.Transform(step, source.GeometryFeatures, new VisionPipelineSourceFrameId(Guid.Empty, step.InputLayer, 0));
            if (!pose.Success) return;
            var settings = pose.RuntimeStep;
            foreach (string prefix in Same(step.ToolType, "CaliperEdgePair") ? new[] { "Left.", "Right." } : new[] { "" })
            {
                double Field(string key, double fallback = 0) => Roi.Number(Read(settings, prefix + key), out double v) ? v : fallback;
                var defaults = new Vision2D.Property.RotatedCaliperToolProperty();
                double angle = Field("AngleDegrees") * Math.PI / 180;
                double dx = ((Field("StationCount", defaults.StationCount) - 1) * Field("StationPitch", defaults.StationPitch)
                    + Field("TangentWidth", defaults.TangentWidth)) / 2;
                double dy = Field("ScanLength", defaults.ScanLength) / 2;
                PointF Map(double x, double y) => new((float)(Field("CenterX") + x * Math.Cos(angle) - y * Math.Sin(angle)),
                    (float)(Field("CenterY") + x * Math.Sin(angle) + y * Math.Cos(angle)));
                var corners = new[] { Map(-dx, -dy), Map(dx, -dy), Map(dx, dy), Map(-dx, dy) };
                for (int i = 0; i < 4; i++) overlays.Add(new(new VisionToolOverlay
                {
                    Kind = VisionToolOverlayKind.Line, Start = corners[i], End = corners[(i+1)%4], Label = i == 0 ? "ROI · " + pose.Frame.Name : ""
                }, true, false, IsProjection: true));
            }
        }
    }
}
