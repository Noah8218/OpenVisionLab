using OpenVisionLab.Vision2D.Pipeline;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Media.Imaging;
using static OpenVisionLab.VisionPipelineStepLinks;

namespace OpenVisionLab
{
    public sealed class OpenVisionRouteChoice
    {
        public string Title { get; init; }
        public string Reason { get; init; }
        public BitmapSource Image { get; init; }
        public bool Available => string.IsNullOrEmpty(Reason);
        internal string Layer { get; init; }
        internal string Field { get; init; }
        internal string Reference { get; init; }
        internal string Tool { get; init; }
        internal int Index { get; init; }
        internal int SourceIndex { get; init; }
        internal int? TargetIndex { get; init; }
    }

    internal static class OpenVisionWorkbenchRoutes
    {
        internal static string DescribeRoute(IList<VisionPipelineStep> steps, int index)
        {
            var step = steps[index];
            if (step?.Enabled != true) return Text("RouteDisabled");
            var links = Resolve(steps);
            var inputs = links[index].Select(from => DescribeEdge(steps, from, index)).ToList();
            var input = step.InputLayer;
            if (!string.IsNullOrWhiteSpace(input) && Writer(steps, index, input) < 0)
                inputs.Insert(0, Format("RouteEdge", input, StepLabel(steps, index), Text("RouteImage")));
            return string.Join(Environment.NewLine, inputs);
        }

        private static string StepLabel(IList<VisionPipelineStep> steps, int index) => $"{index + 1:00} {steps[index].Name}";

        private static string DescribeEdge(IList<VisionPipelineStep> steps, int from, int to)
        {
            var target = steps[to];
            var source = steps[from];
            var details = new List<string>();
            if (!string.IsNullOrWhiteSpace(target.InputLayer) && Writer(steps, to, target.InputLayer) == from)
                details.Add(Format("RouteImageLayer", target.InputLayer));
            if (Same(Read(target, VisionPipelineRunCondition.Source), source.Name))
                details.Add(Format("RouteDecision", Read(target, VisionPipelineRunCondition.Decision)));
            foreach (string side in new[] { "A", "B" })
                if (Same(Read(target, "SourceStep" + side), source.Name))
                    details.Add(side + " · " + Read(target, "SourceFeature" + side));
            return Format("RouteEdge", StepLabel(steps, from), StepLabel(steps, to),
                details.Count == 0 ? Text("RouteDependency") : string.Join(" / ", details));
        }

        internal static string DescribeImpact(IList<VisionPipelineStep> steps, int index)
        {
            var links = Resolve(steps);
            var affected = new HashSet<int> { index };
            var branches = new List<string>();
            for (int i = index + 1; i < steps.Count; i++)
            {
                var sources = links[i].Where(affected.Contains).ToArray();
                if (sources.Length == 0) continue;
                affected.Add(i);
                branches.AddRange(sources.Select(from => DescribeEdge(steps, from, i)));
            }
            return string.Join(Environment.NewLine, branches);
        }

        internal static IEnumerable<OpenVisionRouteChoice> Inputs(VisionPipeline model, int index,
            IReadOnlyList<OpenVisionWorkbenchStepViewModel> rows, Func<string, int, int?> channels)
        {
            var step = model.Steps[index];
            if (step == null) yield break;
            var context = new VisionPipelinePropertyContext(model, index);
            if (VisionPipelineGeometryMeasureService.IsGeometryMeasure(step.ToolType) &&
                VisionPipelineGeometryMeasureService.TryGetMode(step, out var mode))
            {
                foreach (bool first in new[] { true, false })
                {
                    string side = first ? "A" : "B";
                    if (!first && VisionPipelineGeometryMeasureService.UsesSingleSource(step)) continue;
                    var list = context.GetCompatibleGeometryFeatureReferences(step.InputLayer, mode, first).ToArray();
                    foreach (string reference in list)
                    {
                        int split = reference.LastIndexOf('/');
                        if (split <= 0 || split >= reference.Length - 1) continue;
                        int producer = Enumerable.Range(0, index).FirstOrDefault(i => Same(model.Steps[i]?.Name, reference[..split]), -1);
                        if (producer < 0) continue;
                        yield return new OpenVisionRouteChoice
                        {
                            Index = index, SourceIndex = producer, Field = side, Reference = reference,
                            Title = side + "  ·  " + reference, Image = rows[producer].Preview?.OutputImage
                        };
                    }
                    if (VisionPipelineGeometryMeasureService.UsesPointCollection(mode)
                        || VisionPipelineResultSeries.IsMode(mode) || VisionPipelinePairedProfile.IsMode(mode)
                        || mode == GeometryMeasurementMode.ScalarCalculation) continue;
                    var earlier = model.Steps.Take(index).Where(candidate => candidate?.Enabled == true).ToArray();
                    var needed = VisionPipelineGeometryMeasureService.GetRequiredSourceKind(mode, first);
                    for (int i = 0; i < index; i++)
                    {
                        var source = model.Steps[i];
                        if (source?.Enabled != true || string.IsNullOrWhiteSpace(source.Name) || source.Name.Contains('/')
                            || earlier.Count(other => Same(other.Name, source.Name)) != 1) continue;
                        foreach (var feature in VisionPipelineGeometryFeatureCatalog.GetDeclaredFeatures(source, earlier))
                        {
                            string reference = source.Name + "/" + feature.FeatureName;
                            if (list.Contains(reference, StringComparer.OrdinalIgnoreCase)) continue;
                            string reason = source.InputDisplayOnly || source.OutputDisplayOnly ? Text("DisplayOnly")
                                : feature.Kind != needed ? Format("RouteTypeMismatch", GeometryKind(feature.Kind), GeometryKind(needed))
                                : !Same(source.InputLayer, step.InputLayer)
                                    ? Format("RouteFrameMismatch", source.InputLayer, step.InputLayer)
                                : VisionPipelineLineFixtureService.FindSourceFrameOverwrite(source, earlier, step.InputLayer) != null
                                    ? Format("RouteFrameOverwritten", step.InputLayer)
                                : null;
                            if (reason == null) continue;
                            yield return new OpenVisionRouteChoice
                            {
                                Index = index, SourceIndex = i, Field = side, Reference = reference,
                                Title = side + "  ·  " + reference, Image = rows[i].Preview?.OutputImage, Reason = reason
                            };
                        }
                    }
                }
                yield break;
            }
            for (int i = -1; i < index; i++)
            {
                var source = i < 0 ? null : model.Steps[i];
                if (i >= 0 && source?.Enabled != true) continue;
                string layer = i < 0 ? VisionRecipeRunner.DefaultInputLayer : source.OutputLayer;
                if (string.IsNullOrWhiteSpace(layer) || Writer(model.Steps, index, layer) != i) continue;
                yield return new OpenVisionRouteChoice
                {
                    Index = index, SourceIndex = i, Field = "Input", Layer = layer,
                    Title = i < 0 ? layer : $"{i + 1:00}  {source.Name}  ·  {layer}",
                    Image = i < 0 ? rows.FirstOrDefault(r => Same(r.Preview?.Input, layer))?.Preview?.InputImage : rows[i].Preview?.OutputImage,
                    Reason = Reject(source, step.ToolType, channels(layer, index))
                };
            }
        }

        internal static IEnumerable<OpenVisionRouteChoice> ExistingTargets(VisionPipeline model, int sourceIndex,
            IReadOnlyList<OpenVisionWorkbenchStepViewModel> rows, Func<string, int, int?> channels)
        {
            for (int targetIndex = sourceIndex + 1; targetIndex < model.Steps.Count; targetIndex++)
            {
                var target = model.Steps[targetIndex];
                if (target?.Enabled != true) continue;
                foreach (var source in Inputs(model, targetIndex, rows, channels)
                    .Where(choice => choice.SourceIndex == sourceIndex))
                {
                    string field = source.Field is "A" or "B" ? " · " + source.Field : string.Empty;
                    yield return new OpenVisionRouteChoice
                    {
                        Index = sourceIndex, SourceIndex = sourceIndex, TargetIndex = targetIndex,
                        Field = source.Field, Layer = source.Layer, Reference = source.Reference, Image = source.Image,
                        Title = $"{targetIndex + 1:00}  {target.Name}{field}", Reason = source.Reason
                    };
                }
            }
        }

        internal static IEnumerable<OpenVisionRouteChoice> GeometryOutputs(VisionPipeline model, int index, BitmapSource preview)
        {
            var step = model.Steps[index];
            if (!step.Enabled || string.IsNullOrWhiteSpace(step.Name) || step.Name.Contains('/') || step.OutputDisplayOnly) yield break;
            var earlier = model.Steps.Take(index).Where(s => s?.Enabled == true).ToArray();
            if (earlier.Any(other => Same(other.Name, step.Name))) yield break;
            foreach (var value in VisionPipelineGeometryFeatureCatalog.GetDeclaredFeatures(step, earlier))
            {
                string mode = value.Kind switch
                {
                    VisionPipelineGeometryKind.Point => nameof(GeometryMeasurementMode.PointPointDistance),
                    VisionPipelineGeometryKind.Segment => nameof(GeometryMeasurementMode.LineLineIntersection),
                    VisionPipelineGeometryKind.Circle => nameof(GeometryMeasurementMode.CircleCircleIntersection),
                    _ => null
                };
                if (mode == null) continue;
                yield return new OpenVisionRouteChoice
                {
                    Tool = "GeometryMeasure", Field = mode, Layer = step.InputLayer, Reference = step.Name + "/" + value.FeatureName,
                    Index = index, SourceIndex = index, Title = Text("Geometry") + "  ·  " + value.FeatureName, Image = preview
                };
            }
        }

        private static string GeometryKind(VisionPipelineGeometryKind kind) => kind switch
        {
            VisionPipelineGeometryKind.Point => Text("RoutePoint"),
            VisionPipelineGeometryKind.Segment => Text("RouteSegment"),
            VisionPipelineGeometryKind.Circle => Text("RouteCircle"),
            _ => kind.ToString()
        };

        internal static bool IsInPlaceImageTool(VisionPipelineStep step) =>
            VisionPipelineNormalizer.NormalizeToolType(step.ToolType) is "threshold" or "filter" or "morphology"
                or "edgedetection" or "edge" or "hsvrange" or "labcolorrange" or "hsv" or "hsvmask";

        internal static string Reject(VisionPipelineStep source, string tool, int? channels, bool inputChannels = false)
        {
            if (source?.OutputDisplayOnly == true || source?.InputDisplayOnly == true) return Text("DisplayOnly");
            string producer = VisionPipelineNormalizer.NormalizeToolType(source?.ToolType);
            if (producer == "mean") return Text("NoImage");
            if (channels == null || inputChannels)
            {
                channels = producer switch
                {
                    "threshold" or "edgedetection" or "edge" or "hsvrange" or "labcolorrange" or "hsv" or "hsvmask" => 1,
                    "morphology" or "filter" when inputChannels => channels,
                    _ => null
                };
            }
            string kind = VisionPipelineNormalizer.NormalizeToolType(tool);
            if (kind is "hsvrange" or "labcolorrange" or "hsv" && channels == 1)
                return Format("RouteNeedsColor", channels.Value);
            if (kind is "blob" or "contour" && channels is > 1)
                return Format("RouteNeedsMask", channels.Value);
            return string.Empty;
        }

        internal static void Apply(VisionPipelineStep target, OpenVisionRouteChoice choice)
        {
            if (choice.Field == "Input")
            {
                target.InputLayer = choice.Layer;
                foreach (string key in target.Parameters.Keys.Where(key => Same(key, VisionPipelineNormalizer.AllowBranchInputParameter)).ToArray())
                    target.Parameters.Remove(key);
                if (Same(choice.Layer, VisionRecipeRunner.DefaultInputLayer))
                    target.Parameters[VisionPipelineNormalizer.AllowBranchInputParameter] = "true";
            }
            else if (choice.Field is "A" or "B")
            {
                int split = choice.Reference.LastIndexOf('/');
                target.Parameters["SourceStep" + choice.Field] = choice.Reference[..split];
                target.Parameters["SourceFeature" + choice.Field] = choice.Reference[(split + 1)..];
            }
            else
            {
                foreach (string key in target.Parameters.Keys.Where(VisionPipelineRunCondition.IsKey).ToArray()) target.Parameters.Remove(key);
                if (!string.IsNullOrWhiteSpace(choice.Reference))
                {
                    target.Parameters[VisionPipelineRunCondition.Source] = choice.Reference;
                    target.Parameters[VisionPipelineRunCondition.Decision] = choice.Field;
                }
            }
        }
    }
}
