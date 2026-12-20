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
        private MaskChoice maskOperation;
        private string warning = "";
        private string maskRegions = "";
        private OpenCvSharp.Size? maskEditSize;

        internal WorkbenchViewerDetail(OpenVisionWorkbenchToolViewModel owner)
        {
            this.owner = owner;
            ApplyCommand = new RelayCommand(Apply, () => owner.IsStepEditing && owner.CanEditParameters);
            CancelCommand = new RelayCommand(Cancel, () => owner.IsStepEditing);
        }

        public sealed record Choice(string Step, string Feature, string Title);
        public bool HasRoi { get; private set; }
        public bool HasDimension { get; private set; }
        public bool HasArea { get; private set; }
        public bool HasCaliper => HasRoi && !HasArea;
        public string AnchorCaption => OpenVisionLanguageService.T(HasArea ? "Workbench.Region.Anchor" : "Workbench.Detail.Anchor");
        public bool HasOffsets => HasDimension || HasRoi;
        public bool HasMask { get; private set; }
        public bool Available => HasOffsets || HasMask;
        public bool CanSize => HasArea && Selected != null && owner.RepeatEarlier.Any(step =>
            Same(step?.Name, Selected.Step) && Roi.CanSize(step, Selected.Feature));
        public List<Choice> Choices { get; private set; }
        public Choice Selected
        {
            get => choice;
            set
            {
                if (value == null || !SetProperty(ref choice, value)) return;
                OnPropertyChanged(nameof(CanSize));
            }
        }
        public sealed record MaskChoice(string Key, string Title);
        public MaskChoice[] MaskOperations { get; private set; }
        public MaskChoice MaskOperation
        {
            get => maskOperation;
            set { if (value != null) SetProperty(ref maskOperation, value); }
        }
        public string MaskRegions { get => maskRegions; set => SetProperty(ref maskRegions, value); }
        internal bool CanEditMask => HasMask && owner.IsStepEditing && owner.CanEditParameters;
        internal object MaskEditOwner { get; private set; }
        internal bool MaskGesturePending { get; set; }

        internal bool BeginMaskEdit(object surface, OpenCvSharp.Size size)
        {
            if (!CanEditMask || MaskEditOwner != null) return false;
            string error = MaskError(MaskRegions, size);
            MaskWarning(error);
            if (error != null) return false;
            MaskEditOwner = surface;
            maskEditSize = size;
            OnPropertyChanged(nameof(MaskEditOwner));
            return true;
        }

        internal bool SetMaskDraft(string text, OpenCvSharp.Size size)
        {
            if (!CanEditMask || MaskEditOwner == null) return false;
            string error = MaskError(text, size);
            MaskWarning(error);
            if (error != null) return false;
            MaskRegions = text;
            return true;
        }

        internal void MaskWarning(string key) => Warning = key == null ? string.Empty : OpenVisionLanguageService.T(key);

        private string MaskError(string text, OpenCvSharp.Size? size)
        {
            if (string.IsNullOrWhiteSpace(text)) return null;
            if (!VisionPipelineRegionMask.TryRead(text, MaskOperation?.Key ?? "", out var polygons))
                return "Workbench.Region.BadGeometry";
            return size.HasValue && polygons.Any(polygon => !VisionPipelineRegionMask.Fits(polygon, size.Value))
                ? "Workbench.Region.Outside" : null;
        }

        public string WidthMargin { get; set; }
        public string HeightMargin { get; set; }
        public string X { get; set; }
        public string Y { get; set; }
        public string Angle { get; set; }
        public string LabelX { get; set; }
        public string LabelY { get; set; }
        public string Warning { get => warning; private set => SetProperty(ref warning, value); }
        public ICommand ApplyCommand { get; }
        public ICommand CancelCommand { get; }

        private void Cancel()
        {
            identity = null;
            Reload(owner.CurrentStep);
        }

        internal void Reload(VisionPipelineStep step)
        {
            bool roi = step != null && (Roi.Supports(step) || Roi.Configured(step));
            bool mask = VisionPipelineRegionMask.Supports(step);
            bool dimension = step != null && VisionPipelineGeometryMeasureService.IsGeometryMeasure(step.ToolType)
                && VisionPipelineGeometryMeasureService.TryGetMode(step, out var mode) && mode is GeometryMeasurementMode.PointPointDistance
                    or GeometryMeasurementMode.PointLineDistance or GeometryMeasurementMode.LineLineDistance or GeometryMeasurementMode.SegmentSegmentDistance
                    or GeometryMeasurementMode.PointLineProjection or GeometryMeasurementMode.PointCircleProjection or GeometryMeasurementMode.PointArcProjection;
            string name = OpenVisionLanguageService.T("Workbench.Detail.Fixed");
            var choices = new List<Choice> { new("", "", name) };
            if (roi) choices.AddRange(Roi.Choices(step, owner.RepeatEarlier).Select(c => new Choice(c.Step, c.Feature, c.Step + " / " + c.Feature)));
            string id = step == null ? "" : owner.TeachingStepIndex + "|" + step.Name + "|" + step.ToolType + "|" + dimension + "|" + step.InputLayer
                + "|" + string.Join("|", choices) + "|" + string.Join("|", step.Parameters.Where(k =>
                    Roi.IsKey(k.Key) || Roi.IsDisplay(k.Key) || VisionPipelineRegionMask.IsKey(k.Key)));
            if (identity == id) return;
            identity = id;
            MaskEditOwner = null;
            MaskGesturePending = false;
            maskEditSize = null;
            HasRoi = roi;
            HasArea = roi && Roi.IsArea(step);
            HasMask = mask;
            HasDimension = dimension;
            MaskOperations = VisionPipelineRegionMask.Operations.Select(key =>
                new MaskChoice(key, OpenVisionLanguageService.T("Workbench.Region." + key))).ToArray();
            maskOperation = MaskOperations.FirstOrDefault(c => Same(c.Key, Read(step, VisionPipelineRegionMask.Operation))) ?? MaskOperations[0];
            MaskRegions = Read(step, VisionPipelineRegionMask.Regions);
            WidthMargin = Read(step, Roi.WidthMargin);
            HeightMargin = Read(step, Roi.HeightMargin);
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
            if (HasMask)
            {
                ApplyMask();
                return;
            }

            string[] fields = HasRoi ? new[] { X, Y, HasArea ? "0" : Angle } : new[] { X, Y, LabelX, LabelY };
            bool clear = HasRoi && Selected.Step.Length == 0;
            if (!clear && fields.Any(value => !Roi.Number(value, out _)))
            {
                Warning = OpenVisionLanguageService.T("Workbench.Detail.BadNumber");
                return;
            }
            void Write(VisionPipelineStep step)
            {
                foreach (string key in step.Parameters.Keys.Where(k => Roi.IsKey(k) || Roi.IsDisplay(k)).ToArray()) step.Parameters.Remove(key);
                if (clear || (HasDimension && fields.All(v => double.Parse(v, CultureInfo.InvariantCulture) == 0))) return;
                if (HasRoi)
                {
                    step.Parameters[Roi.Source] = Selected.Step;
                    step.Parameters[Roi.Feature] = Selected.Feature;
                    if (CanSize && !string.IsNullOrWhiteSpace(WidthMargin)) step.Parameters[Roi.WidthMargin] = WidthMargin.Trim();
                    if (CanSize && !string.IsNullOrWhiteSpace(HeightMargin)) step.Parameters[Roi.HeightMargin] = HeightMargin.Trim();
                }
                for (int i = 0; i < fields.Length; i++) step.Parameters[(HasRoi ? Roi.Offsets : Roi.Display)[i]] = fields[i].Trim();
            }
            var candidate = owner.CurrentStep;
            if (candidate == null) return;
            Write(candidate);
            string error = Roi.ValidateSettings(candidate, owner.RepeatEarlier);
            if (error != null)
            {
                Warning = error;
                return;
            }

            Warning = "";
            identity = null;
            owner.EditViewerSettings(Write, displayOnly: HasDimension);
        }

        private void ApplyMask()
        {
            string text = MaskRegions?.Trim() ?? string.Empty;
            string operation = MaskOperation?.Key ?? "";
            string error = MaskGesturePending ? "Workbench.Region.DrawFinishFirst" : MaskError(text, maskEditSize);
            if (error != null)
            {
                MaskWarning(error);
                return;
            }

            Warning = "";
            identity = null;
            owner.EditViewerSettings(step =>
            {
                foreach (string key in step.Parameters.Keys.Where(VisionPipelineRegionMask.IsKey).ToArray()) step.Parameters.Remove(key);
                if (text.Length == 0) return;
                step.Parameters[VisionPipelineRegionMask.Regions] = text;
                step.Parameters[VisionPipelineRegionMask.Operation] = operation;
            });
        }

        internal void Preview(List<OpenVisionMainPaneOverlay> overlays, VisionPipelineStep step)
        {
            if (VisionPipelineRegionMask.Configured(step))
            {
                if (VisionPipelineRegionMask.TryRead(Read(step, VisionPipelineRegionMask.Regions), Read(step, VisionPipelineRegionMask.Operation), out var polygons))
                {
                    var lines = new List<VisionToolOverlay>();
                    VisionPipelineRegionMask.AddOverlays(lines, polygons);
                    overlays.AddRange(lines.Select(line => new OpenVisionMainPaneOverlay(line, true, false, IsProjection: true)));
                }
                return;
            }
            var source = owner.GetRepeatSource(Read(step, Roi.Source), out _);
            if (source == null || !Roi.Supports(step) || !Roi.Choices(step, owner.RepeatEarlier)
                .Any(c => Same(c.Step, Read(step, Roi.Source)) && Same(c.Feature, Read(step, Roi.Feature)))) return;
            var pose = Roi.Transform(step, source.GeometryFeatures, new VisionPipelineSourceFrameId(Guid.Empty, step.InputLayer, 0));
            if (!pose.Success) return;
            if (Roi.IsArea(step))
            {
                var rect = pose.EffectiveRoi;
                overlays.Add(new(new VisionToolOverlay { Kind = VisionToolOverlayKind.Rectangle,
                    Bounds = new RectangleF(rect.X, rect.Y, rect.Width, rect.Height), Label = pose.Frame.Name }, true, false, IsProjection: true));
                return;
            }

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
