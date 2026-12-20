using OpenVisionLab.Mvvm;
using OpenVisionLab.Vision2D.Pipeline;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Repeat = OpenVisionLab.VisionPipelineMatchRepeat;
using static OpenVisionLab.VisionPipelineMultiMatchMeanService;

namespace OpenVisionLab
{
    public sealed class OpenVisionWorkbenchMatchRepeatEditor : ObservableObject
    {
        internal const string EnabledKey = "RepeatMatches";
        internal const string MetricKey = "RepeatMetric";
        internal const string MinimumKey = "RepeatMinimum";
        internal const string MaximumKey = "RepeatMaximum";

        private readonly OpenVisionWorkbenchToolViewModel owner;
        private VisionPipelineStep step;
        private string problem = string.Empty;
        private VisionPipelineStepResultSummary previewSource;
        private BitmapSource previewImage;
        private IReadOnlyList<VisionPipelineStep> earlier = Array.Empty<VisionPipelineStep>();
        private IReadOnlyList<string> sources = Array.Empty<string>();

        internal OpenVisionWorkbenchMatchRepeatEditor(OpenVisionWorkbenchToolViewModel owner)
        {
            this.owner = owner;
        }

        public string this[string key] => owner[key];
        public bool Available => step != null && (VisionPipelineMatchRepeat.Supports(step) || Enabled);
        public bool CanEdit => Available && owner.CanEditParameters;
        public bool HasAggregateGate => Enabled && step.UseAcceptance;
        public string Problem => problem;
        public IReadOnlyList<string> Sources => sources;
        public IReadOnlyList<KeyValuePair<string, string>> Metrics => MetricKeys.Select(key =>
            new KeyValuePair<string, string>(key, OpenVisionPipelineReviewResultPresenter.WorkbenchMetricName(key))).ToArray();
        public string RunInstruction => this[VisionPipelineNormalizer.NormalizeToolType(step?.ToolType) == "rotatedcaliper"
            ? "Workbench.Repeat.CaliperFootprint" : UsesPoints ? "Workbench.Repeat.PointInstruction" : "Workbench.Repeat.RunInstruction"];
        public bool UsesPoints => Repeat.UsesPoints(step);
        public bool HasAdditionalMetrics => MetricKeys.Count > 1;
        public IReadOnlyList<KeyValuePair<string, string>> Placements => new KeyValuePair<string, string>[]
        {
            new("", this["Workbench.Repeat.MatchPose"]),
            new(VisionPipelinePointCollection.CentersFeature, this["Workbench.Repeat.Centers"]),
            new(VisionPipelinePointCollection.VerticesFeature, this["Workbench.Repeat.Vertices"]),
            new(VisionPipelinePointCollection.PointsFeature, this["Workbench.Repeat.Points"])
        };

        public IReadOnlyList<KeyValuePair<string, string>> AdditionalMetrics => Metrics.Where(item => !SameKey(item.Key, Metric))
            .Prepend(new KeyValuePair<string, string>("", this["Workbench.Repeat.None"])).ToArray();
        public string AdditionalMetric { get => Read(Repeat.AdditionalMetrics); set => Select(Repeat.AdditionalMetrics, value); }

        public string Placement
        {
            get => Read(Repeat.SourceFeature);
            set
            {
                if (value == null || !Enabled || !CanEdit || SameKey(Placement, value) || !Placements.Any(item => item.Key == value)) { return; }
                owner.EditRepeatMatches(target =>
                {
                    Write(target, Repeat.SourceFeature, value);
                    Remove(target, Repeat.FollowRotation);
                    if (!earlier.Any(source => SameKey(source.Name, SourceStep) && Repeat.CompatibleSource(target, source, earlier)))
                    {
                        Remove(target, SourceStepParameter);
                    }
                    if (!earlier.Any(source => SameKey(source.Name, Site) && Repeat.Compatible(target, source, Repeat.SiteStep)))
                    {
                        Remove(target, Repeat.SiteStep);
                    }
                });
            }
        }

        private IReadOnlyList<string> MetricKeys => VisionPipelineMatchRepeat.GetMeasurementKeys(step);

        public bool Enabled
        {
            get => VisionPipelineMatchRepeat.IsEnabled(step);
            set
            {
                if (!CanEdit || Enabled == value || (value && !VisionPipelineMatchRepeat.Supports(step))) { return; }
                owner.EditRepeatMatches(target =>
                {
                    if (value)
                    {
                        Write(target, EnabledKey, bool.TrueString);
                        if (Read(MetricKey).Length == 0) { Write(target, MetricKey, MetricKeys.First()); }
                    }
                    else
                    {
                        foreach (string key in target.Parameters.Keys.Where(VisionPipelineMatchRepeat.IsParameter).ToArray())
                        {
                            target.Parameters.Remove(key);
                        }
                    }
                });
            }
        }

        public bool Shared => Reference.Length > 0;
        public bool CanMask => VisionPipelineNormalizer.NormalizeToolType(step?.ToolType) is "blob" or "contour";
        public ImageSource Preview { get; private set; }
        public string PreviewText { get; private set; }
        public IReadOnlyList<KeyValuePair<string, string>> References => Options(Repeat.ReferenceStep);
        public IReadOnlyList<KeyValuePair<string, string>> Sites => Options(Repeat.SiteStep);
        public IReadOnlyList<KeyValuePair<string, string>> Masks => Options(Repeat.MaskStep);
        public string Reference { get => Read(Repeat.ReferenceStep); set => Select(Repeat.ReferenceStep, value); }
        public string Site { get => Read(Repeat.SiteStep); set => Select(Repeat.SiteStep, value); }
        public string Mask { get => Read(Repeat.MaskStep); set => Select(Repeat.MaskStep, value); }

        private IReadOnlyList<KeyValuePair<string, string>> Options(string key)
        {
            var target = key == Repeat.SiteStep && step != null ? Repeat.ResolvePose(step, earlier) : step;
            var choices = new List<KeyValuePair<string, string>>
            {
                new("", this[key == Repeat.ReferenceStep ? "Workbench.Repeat.SetHere" : "Workbench.Repeat.None"])
            };
            if (target == null) { return choices; }
            foreach (var group in earlier.GroupBy(s => s.Name, StringComparer.OrdinalIgnoreCase))
            {
                if (group.Count() == 1 && Repeat.Compatible(target, group.First(), key))
                {
                    choices.Add(new(group.Key, group.Key));
                }
            }
            return choices;
        }

        private void Select(string key, string value)
        {
            if (value == null || !Enabled || !CanEdit || SameKey(Read(key), value)) { return; }
            if (value.Length != 0) { Edit(key, value); return; }
            owner.EditRepeatMatches(target => Remove(target, key));
        }

        public string SourceStep
        {
            get => Read(SourceStepParameter);
            set
            {
                if (Sources.Contains(value, StringComparer.OrdinalIgnoreCase)) { Edit(SourceStepParameter, value); }
            }
        }

        public string Metric
        {
            get => Read(MetricKey, MetricKeys.FirstOrDefault() ?? string.Empty);
            set
            {
                if (!Enabled || !CanEdit || SameKey(value, Metric) || !MetricKeys.Contains(value, StringComparer.OrdinalIgnoreCase)) { return; }
                owner.EditRepeatMatches(target =>
                {
                    Write(target, MetricKey, value);
                    if (SameKey(value, AdditionalMetric)) { Remove(target, Repeat.AdditionalMetrics); }
                });
            }
        }

        public KeyValuePair<string, string>? SelectedMetric
        {
            get
            {
                string key = Metric;
                var item = Metrics.FirstOrDefault(candidate => SameKey(candidate.Key, key));
                return string.IsNullOrEmpty(item.Key) ? null : item;
            }
            set { if (value.HasValue) { Metric = value.Value.Key; } }
        }

        public string ReferenceX { get => Read(ReferenceXParameter); set => Edit(ReferenceXParameter, value); }
        public string ReferenceY { get => Read(ReferenceYParameter); set => Edit(ReferenceYParameter, value); }
        public string ReferenceAngle { get => Read(ReferenceAngleParameter); set => Edit(ReferenceAngleParameter, value); }
        public string ReferenceScale { get => Read(ReferenceScaleParameter, "1"); set => Edit(ReferenceScaleParameter, value); }
        public string ReferenceWidth { get => Read(ReferenceImageWidthParameter); set => Edit(ReferenceImageWidthParameter, value); }
        public string ReferenceHeight { get => Read(ReferenceImageHeightParameter); set => Edit(ReferenceImageHeightParameter, value); }
        public bool HasCustomRepeat => MinimumInstances != "1" || MaximumInstances != "8" || ValidPixelRatio != "0.5";
        public string MinimumInstances { get => Read(MinimumInstancesParameter, "1"); set => Edit(MinimumInstancesParameter, value); }
        public string MaximumInstances { get => Read(MaximumInstancesParameter, "8"); set => Edit(MaximumInstancesParameter, value); }
        public string ValidPixelRatio { get => Read(MinimumValidPixelRatioParameter, "0.5"); set => Edit(MinimumValidPixelRatioParameter, value); }
        public string MinimumPassCount { get => Read(MinimumPassCountParameter, "1"); set => Edit(MinimumPassCountParameter, value); }
        public string Minimum { get => Read(MinimumKey); set => Edit(MinimumKey, value); }
        public string Maximum { get => Read(MaximumKey); set => Edit(MaximumKey, value); }

        public bool RequireAll
        {
            get => bool.TryParse(Read(RequireAllParameter, bool.TrueString), out bool value) && value;
            set => Edit(RequireAllParameter, value.ToString(), bool.TrueString);
        }

        internal void Reload(VisionPipelineStep current)
        {
            step = current;
            problem = Enabled ? owner.GetRepeatMatchProblem(step) : string.Empty;
            earlier = Enabled ? owner.RepeatEarlier : Array.Empty<VisionPipelineStep>();
            if (step != null && Enabled)
            {
                IReadOnlyList<string> next = UsesPoints
                    ? earlier.GroupBy(item => item.Name, StringComparer.OrdinalIgnoreCase)
                        .Where(group => group.Count() == 1 && Repeat.CompatibleSource(step, group.First(), earlier))
                        .Select(group => group.Key).ToArray()
                    : owner.GetRepeatMatchSources(step);
                if (!sources.SequenceEqual(next, StringComparer.Ordinal)) { sources = next; }
            }
            else
            {
                sources = Array.Empty<string>();
            }
            RefreshPreview();
            OnPropertyChanged(string.Empty);
            OnPropertyChanged(nameof(Reference));
            OnPropertyChanged(nameof(Site));
            OnPropertyChanged(nameof(Mask));
            OnPropertyChanged(nameof(SelectedMetric));
            OnPropertyChanged(nameof(Placement));
            OnPropertyChanged(nameof(AdditionalMetric));
        }

        private void RefreshPreview()
        {
            Preview = null;
            PreviewText = string.Empty;
            var target = Enabled && string.IsNullOrEmpty(problem) ? Repeat.ResolvePose(step, earlier) : null;
            int index = -1;
            string source = target?.Parameters.FirstOrDefault(p => SameKey(p.Key, SourceStepParameter)).Value;
            var summary = source == null ? null : owner.GetRepeatSource(source, out index);
            if (summary != previewSource)
            {
                previewSource = summary;
                previewImage = summary == null ? null : owner.GetRepeatImage(index);
            }
            if (target == null) { return; }
            bool pointsMode = Repeat.UsesPoints(target);
            var placements = pointsMode ? summary?.PlacementPoints?.GetValueOrDefault(target.Parameters
                .FirstOrDefault(p => SameKey(p.Key, Repeat.SourceFeature)).Value ?? "") : null;
            var candidates = pointsMode && placements != null && previewImage != null
                ? Repeat.PointPlacements(target, new OpenCvSharp.Size(summary.ResultImageWidth, summary.ResultImageHeight), placements)
                : pointsMode ? null : summary?.MatchResults;
            if (previewImage == null || candidates?.Count is null or 0)
            {
                PreviewText = this[pointsMode ? "Workbench.Repeat.PointPreviewHelp" : "Workbench.Repeat.PreviewHelp"];
                return;
            }
            string Label(int candidate) => pointsMode ? placements[candidate].Key
                : candidate.ToString(System.Globalization.CultureInfo.InvariantCulture);
            var regions = Repeat.Preview(target, candidates);
            if (regions.Count == 0)
            {
                PreviewText = this["Workbench.Repeat.PreviewBlocked"];
                return;
            }
            var clipped = regions.Where(r => !r.Inside).Select(r => Label(r.Candidate)).ToArray();
            PreviewText = string.Format(this["Workbench.Repeat.PreviewSummary"], regions.Count - clipped.Length, clipped.Length,
                string.Join(", ", regions.Select(r => Label(r.Candidate))));
            if (clipped.Length > 0) { PreviewText += Environment.NewLine + string.Format(this["Workbench.Repeat.PreviewClipped"], string.Join(", ", clipped)); }

            var group = new DrawingGroup();
            var match = candidates[0];
            double scale = Math.Max(match.ImageWidth, match.ImageHeight) / 300d;
            using (var dc = group.Open())
            {
                var bounds = new System.Windows.Rect(0, 0, match.ImageWidth, match.ImageHeight);
                dc.PushClip(new RectangleGeometry(bounds));
                dc.DrawImage(previewImage, bounds);
                foreach (var region in regions)
                {
                    var points = region.Corners.Select(c => new System.Windows.Point(c.X, c.Y)).ToArray();
                    var outline = new StreamGeometry();
                    using (var path = outline.Open())
                    {
                        path.BeginFigure(points[0], false, true);
                        path.PolyLineTo(points.Skip(1).ToArray(), true, false);
                    }
                    dc.DrawGeometry(null, new Pen(Brushes.Black, 3 * scale), outline);
                    var pen = new Pen(region.Inside ? Brushes.Aqua : Brushes.OrangeRed, 1.8 * scale);
                    if (!region.Inside) { pen.DashStyle = DashStyles.Dash; }
                    dc.DrawGeometry(null, pen, outline);
                    var label = new FormattedText(Label(region.Candidate),
                        System.Globalization.CultureInfo.CurrentUICulture, System.Windows.FlowDirection.LeftToRight,
                        new Typeface("Segoe UI"), 11 * scale, Brushes.White, 1d);
                    double x = Math.Clamp(points.Max(point => point.X) + 2 * scale, 0, Math.Max(0, bounds.Width - label.Width - 4 * scale));
                    double y = Math.Clamp(points.Min(point => point.Y) - label.Height, 0, Math.Max(0, bounds.Height - label.Height));
                    dc.DrawRectangle(Brushes.Black, null, new System.Windows.Rect(x, y, label.Width + 4 * scale, label.Height));
                    dc.DrawText(label, new System.Windows.Point(x + 2 * scale, y));
                }
                dc.Pop();
            }
            Preview = new DrawingImage(group);
            Preview.Freeze();
        }

        private string Read(string key, string fallback = "") =>
            step?.Parameters.FirstOrDefault(entry => SameKey(entry.Key, key)).Value ?? fallback;

        private void Edit(string key, string value, string fallback = "")
        {
            value = value?.Trim() ?? string.Empty;
            if (!Enabled || !CanEdit || value == Read(key, fallback)) { return; }
            owner.EditRepeatMatches(target => Write(target, key, value));
        }

        private static void Write(VisionPipelineStep target, string key, string value)
        {
            string authoredKey = target.Parameters.Keys.FirstOrDefault(existing => SameKey(existing, key)) ?? key;
            target.Parameters[authoredKey] = value;
        }

        private static void Remove(VisionPipelineStep target, string key) =>
            target.Parameters.Remove(target.Parameters.Keys.FirstOrDefault(existing => SameKey(existing, key)) ?? key);

        private static bool SameKey(string first, string second) => string.Equals(first, second, StringComparison.OrdinalIgnoreCase);
    }
}
