using OpenVisionLab.Vision2D.Pipeline;
using OpenVisionLab.Vision2D.Tool;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.Linq;
using System.Windows.Media.Imaging;
using static OpenVisionLab.VisionPipelineStepLinks;

namespace OpenVisionLab
{
    // Frozen thumbnails are for display only. The runner never reads them as source layers.
    public sealed record WorkbenchLink(int Key, string Value, string State, bool Executed);

    public sealed class OpenVisionStepPreview
    {
        public string Input { get; init; }
        public string Output { get; init; }
        public string TraceText { get; init; }
        public string Evidence { get; init; }
        public string Advice { get; init; }
        public string Status { get; init; }
        public string Title { get; init; }
        public string Summary { get; internal set; }
        public bool ShowReason { get; init; }
        public string Explanation => string.Join(Environment.NewLine, new[] { TraceText, Evidence, Advice }.Where(s => !string.IsNullOrWhiteSpace(s)));
        public IReadOnlyList<WorkbenchLink> Sources { get; init; }
        public IReadOnlyList<WorkbenchLink> Consumers { get; init; }
        public BitmapSource InputImage { get; internal set; }
        public BitmapSource OutputImage { get; internal set; }
        public bool HasInput => InputImage != null;
        public bool HasOutput => OutputImage != null;
        public bool HasSources => Sources.Count != 0;
        public bool HasConsumers => Consumers.Count != 0;
        public string this[string key] => OpenVisionLanguageService.T(key);

        internal static OpenVisionStepPreview Describe(IList<VisionPipelineStep> steps, int[][] links,
            int index, Func<int,VisionPipelineStepResultSummary> current)
        {
            var step = steps[index];
            var row = current(index);
            var trail = Dependencies(links, index).Select(current).Where(x => x != null).ToArray();
            bool ran = row?.Executed == true && !row.Skipped;
            bool empty = !ran || row.IsNoDetection || row.IsToolError;
            string outcome = empty ? row == null ? "—" : State(row) : row.OutputLayer;
            if (!empty)
            {
                var values = row.Metrics;
                if (values.TryGetValue("GeometryDistancePx", out var distance)) outcome = $"{distance:0.###} px";
                else if (values.TryGetValue("Layout.PresentCount", out var sites))
                    outcome = $"{sites:0} / {Read(step, "LayoutSitesPx").Split(';').Length}";
                else if (values.TryGetValue("ResultCount", out var count)) outcome = Format("Count",count);
                if (!row.Success && values.GetValueOrDefault("ResultCount") <= 0) outcome = Text("Unavailable");
            }

            if (WorkbenchRunEvidence.IsZero(row) && !VisionPipelineGeometryMeasureService.IsGeometryMeasure(step.ToolType))
                outcome = Format("Count", 0);

            string Ref(string side)
            {
                string name = Read(step,"SourceStep" + side);
                string feature = Read(step,"SourceFeature" + side);
                if (name.Length == 0) return "";
                int producer = Array.FindIndex(links[index], n => Same(steps[n].Name, name));
                string prefix = producer < 0 ? name : (links[index][producer] + 1).ToString("00", CultureInfo.InvariantCulture);
                return feature.Length == 0 ? name : prefix + "." + feature;
            }
            string source = string.Join(" ↔ ", new[] { Ref("A"),Ref("B") }.Where(v => v.Length > 0));
            if (source.Length == 0) source = step.InputLayer;
            if (Same(Read(step,"SourceStepA"),Read(step,"SourceStepB")) && Ref("B").Length > 0)
                source = Read(step,"SourceFeatureA") + " ↔ " + Read(step,"SourceFeatureB");
            WorkbenchLink Label(int i)
            {
                var result = current(i);
                return new WorkbenchLink(i, $"{i + 1:00} · {steps[i].Name}",
                    WorkbenchRunEvidence.Run(steps[i], result, false), result?.Executed == true && !result.Skipped);
            }
            string guidance = row?.Skipped == true && step.Enabled ? row.Message : trail.Any(x => x.IsNoDetection && MatchingEvidence(x).Length > 0)
                ? Text("Missing") : trail.FirstOrDefault(x => !x.Success && x.Executed)?.SuggestedFix;
            return new OpenVisionStepPreview
            {
                Title = $"{index+1:00} · {step.Name}",
                Input = source,
                Output = outcome,
                TraceText = Trace(steps, links, index, current),
                Evidence = string.Join(Environment.NewLine, trail.Select(MatchingEvidence).Where(v => v.Length > 0)),
                Advice = WorkbenchRunEvidence.IsZero(row) && MatchingEvidence(row).Length > 0 ? Text("EmptyMatch")
                    : string.Join(Environment.NewLine, new[] { ran && row.Success == false ? row.Message : null, guidance }.Where(v => !string.IsNullOrWhiteSpace(v))),
                ShowReason = row != null && (!row.Success || row.Skipped || row.IsAcceptanceNg || WorkbenchRunEvidence.IsZero(row)),
                Status = row == null ? "—" : State(row),
                Sources = links[index].Select(Label).ToArray(),
                Consumers = Enumerable.Range(index+1, steps.Count-index-1).Where(i => links[i].Contains(index)).Select(Label).ToArray()
            };
        }

        internal static BitmapSource Draw(Bitmap source, IEnumerable<VisionToolOverlay> overlays, RectangleF? roi = null)
        {
            if (source == null || source.Width <= 0 || source.Height <= 0) return null;
            var marks = overlays?.Where(o => o != null).Take(2048).ToArray() ?? Array.Empty<VisionToolOverlay>();
            var bounds = new RectangleF(0,0,source.Width,source.Height);
            RectangleF focus = roi ?? RectangleF.Empty;
            void Include(PointF p)
            {
                if (!bounds.Contains(p)) return;
                var site = new RectangleF(p.X, p.Y, 1, 1);
                focus = focus.IsEmpty ? site : RectangleF.Union(focus, site);
            }
            foreach (var mark in marks)
            {
                if (mark.Kind == VisionToolOverlayKind.Rectangle)
                {
                    Include(mark.Bounds.Location);
                    Include(new PointF(mark.Bounds.Right,mark.Bounds.Bottom));
                }
                else if (mark.Kind == VisionToolOverlayKind.Line) { Include(mark.Start); Include(mark.End); }
                else if (mark.Kind == VisionToolOverlayKind.Points) { foreach (var p in mark.Points) Include(p); }
                else Include(mark.Center);
            }
            if (!focus.IsEmpty)
            {
                float margin = Math.Max(34, Math.Max(focus.Width,focus.Height) * .20f);
                focus.Inflate(margin, margin);
                // Keep surrounding features visible when the measurement is vertical or a single point.
                float desiredWidth = Math.Max(240, focus.Height * 1.55f);
                float desiredHeight = Math.Max(150, focus.Width * .60f);
                focus.Inflate(Math.Max(0,desiredWidth-focus.Width)/2, Math.Max(0,desiredHeight-focus.Height)/2);
                focus = RectangleF.Intersect(bounds,focus);
                if (!focus.IsEmpty) bounds = focus;
            }

            const int width = 384, height = 236;
            using var canvas = new Bitmap(width,height,PixelFormat.Format32bppPArgb);
            using (var g = Graphics.FromImage(canvas))
            {
                g.Clear(Color.FromArgb(10,15,22));
                g.InterpolationMode = InterpolationMode.HighQualityBilinear;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                float scale = Math.Min(width / bounds.Width, height / bounds.Height);
                float x = (width - scale * bounds.Width) / 2, y = (height - scale * bounds.Height) / 2;
                PointF Map(PointF p) => new(x + (p.X - bounds.Left) * scale, y + (p.Y - bounds.Top) * scale);
                g.DrawImage(source,new RectangleF(x,y,bounds.Width * scale,bounds.Height * scale),bounds,GraphicsUnit.Pixel);
                using var green = new Pen(Color.FromArgb(77,255,204),3);
                using var blue = new Pen(Color.FromArgb(62,198,255),3) { DashStyle = DashStyle.Dash };
                using var gold = new Pen(Color.FromArgb(255,209,62),4);
                using var outline = new Pen(Color.FromArgb(192,0,20,28),7);
                if (roi.HasValue && !roi.Value.IsEmpty)
                {
                    PointF o = Map(roi.Value.Location);
                    g.DrawRectangle(blue,o.X,o.Y,roi.Value.Width * scale,roi.Value.Height * scale);
                }
                void PointMark(PointF point)
                {
                    PointF p = Map(point);
                    g.DrawEllipse(outline,p.X-9,p.Y-9,18,18);
                    g.DrawEllipse(green,p.X-9,p.Y-9,18,18);
                }
                foreach (var mark in marks)
                {
                    if (mark.Kind == VisionToolOverlayKind.Line)
                    {
                        g.DrawLine(outline, Map(mark.Start), Map(mark.End));
                        g.DrawLine(gold, Map(mark.Start), Map(mark.End));
                    }
                    else if (mark.Kind == VisionToolOverlayKind.Rectangle)
                    {
                        var p = Map(mark.Bounds.Location);
                        g.DrawRectangle(green,p.X,p.Y,mark.Bounds.Width*scale,mark.Bounds.Height*scale);
                    }
                    else if (mark.Kind == VisionToolOverlayKind.Points)
                    {
                        foreach (var p in mark.Points) { var v=Map(p); g.FillEllipse(Brushes.Aquamarine,v.X-2,v.Y-2,4,4); }
                    }
                    else
                    {
                        PointMark(mark.Center);
                        if (mark.Label?.StartsWith("Site", StringComparison.Ordinal) == true && marks.Length <= 10)
                        {
                            var pos = Map(mark.Center);
                            using var font = new Font("Segoe UI", 21F, FontStyle.Bold, GraphicsUnit.Pixel);
                            var label = mark.Label.Substring(4);
                            var size = g.MeasureString(label, font);
                            var at = new PointF(Math.Clamp(pos.X + 10F, 0F, width - Math.Min(size.Width,width)), Math.Clamp(pos.Y - 32F, 0F, height - size.Height));
                            g.FillRectangle(Brushes.Black, at.X, at.Y, size.Width, size.Height);
                            g.DrawString(label, font, Brushes.Aquamarine, at);
                        }
                    }
                }
            }
            var data = canvas.LockBits(new Rectangle(0,0,width,height), ImageLockMode.ReadOnly, canvas.PixelFormat);
            try
            {
                var result = BitmapSource.Create(width,height,96,96,System.Windows.Media.PixelFormats.Pbgra32,null,
                    data.Scan0,data.Stride * height,data.Stride);
                result.Freeze();
                return result;
            }
            finally { canvas.UnlockBits(data); }
        }
    }
}