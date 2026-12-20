using OpenVisionLab.Vision2D.Pipeline;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using static OpenVisionLab.VisionPipelineStepLinks;

namespace OpenVisionLab
{
    internal enum PartSource { Layer, Step, Frame, Point }

    public sealed class PartInput
    {
        internal PartInput(PartSource kind, string source, string[] choices)
        {
            Kind = kind;
            Source = source;
            Choices = choices;
            Selected = choices.FirstOrDefault(item => Same(item, source));
        }

        internal PartSource Kind { get; }
        internal string Source { get; }
        public string Caption => OpenVisionLanguageService.T("Workbench.Parts." + Kind) + " · " + Source;
        public string[] Choices { get; }
        public string Selected { get; set; }
    }

    // Keep an ordinary pipeline XML. Only references without an earlier producer in the selection need a new source.
    internal sealed class VisionPipelinePart
    {
        internal const string GroupKey = "WorkbenchGroup";
        private static readonly StringComparer Comparer = StringComparer.OrdinalIgnoreCase;
        private static readonly HashSet<string> StepKeys = new(Comparer)
        {
            "SourceStepA", "SourceStepB", "LayoutPoseStep", "ROI_FEATURE_STEP",
            "SOURCE_STEP", "RepeatSiteStep", "RepeatReferenceStep", "RepeatMaskStep"
        };
        private readonly VisionPipeline fragment;
        private readonly List<PartInput> inputs = new();

        internal VisionPipelinePart(VisionPipeline fragment, VisionPipeline target, IEnumerable<string> sourceLayers)
        {
            this.fragment = fragment;
            var active = target.Steps.Where(s => s.Enabled).ToArray();
            var layers = active.Where(s => !s.OutputDisplayOnly && !s.InputDisplayOnly
                && VisionPipelineNormalizer.NormalizeToolType(s.ToolType) != "mean")
                .Select(s => s.OutputLayer).Concat(sourceLayers).Append(VisionRecipeRunner.DefaultInputLayer);
            var names = active.Select(s => s.Name);
            var points = active.SelectMany((s, index) => VisionPipelineGeometryFeatureCatalog.GetDeclaredFeatures(s, active.Take(index).ToArray())
                .Where(f => f.Kind == VisionPipelineGeometryKind.Point).Select(f => s.Name + "/" + f.FeatureName));
            var frames = active.Where(VisionPipelineFixtureFrameService.IsProducer).Select(VisionPipelineFixtureFrameService.GetFrameName);
            var seen = new HashSet<string>(Comparer);
            var external = new HashSet<string>(Comparer);
            foreach (var step in fragment.Steps)
            {
                Visit(step, External, seen, write: false);
                seen.Add(Key(PartSource.Step, step.Name));
                seen.Add(Key(PartSource.Layer, step.OutputLayer));
                if (VisionPipelineFixtureFrameService.IsProducer(step))
                    seen.Add(Key(PartSource.Frame, VisionPipelineFixtureFrameService.GetFrameName(step)));
            }

            string External(PartSource kind, string name)
            {
                if (!seen.Contains(Key(kind, name)) && external.Add(Key(kind, name)))
                {
                    var choices = kind switch
                    {
                        PartSource.Layer => layers,
                        PartSource.Point => points,
                        PartSource.Frame => frames,
                        _ => names
                    };
                    inputs.Add(new PartInput(kind, name, choices.Where(v => !string.IsNullOrWhiteSpace(v)).Distinct(Comparer).ToArray()));
                }
                return name;
            }
        }

        internal IReadOnlyList<PartInput> Inputs => inputs;
        internal int Count => fragment.Steps.Count;

        internal static VisionPipeline Extract(VisionPipeline source, IEnumerable<int> indices)
        {
            var part = new VisionPipeline { Name = source.Name };
            // Resolve legacy implicit links while the original producers are still available.
            var linked = VisionPipelineStepEditService.Copy(source);
            VisionPipelineNormalizer.NormalizeLikelySequentialLinks(linked);
            foreach (int i in indices.Distinct().OrderBy(i => i)) part.Steps.Add(linked.Steps[i]);
            return part;
        }

        internal static VisionPipelineStepEditResult Group(VisionPipeline source, int[] indices, string name, int selected)
        {
            var draft = VisionPipelineStepEditService.Copy(source);
            foreach (int i in indices)
            {
                var parameters = draft.Steps[i].Parameters;
                foreach (string key in parameters.Keys.Where(k => Same(k, GroupKey)).ToArray()) parameters.Remove(key);
                if (name.Length > 0) parameters[GroupKey] = name;
            }
            return new VisionPipelineStepEditResult(draft, null, draft.Steps.Count, selected);
        }

        internal VisionPipelineStepEditResult Append(VisionPipeline target, IEnumerable<string> sourceLayers)
        {
            int start = target.Steps.Count;
            if (Count == 0 || inputs.Any(i => string.IsNullOrWhiteSpace(i.Selected) || !i.Choices.Contains(i.Selected, Comparer)))
                return Reject("Missing");
            var draft = VisionPipelineStepEditService.Copy(target);
            var part = VisionPipelineStepEditService.Copy(fragment);
            var layers = new HashSet<string>(target.Steps.Select(s => s.OutputLayer).Concat(sourceLayers), Comparer) { VisionRecipeRunner.DefaultInputLayer };
            var names = new HashSet<string>(target.Steps.Select(s => s.Name), Comparer);
            var frames = new HashSet<string>(target.Steps.Where(VisionPipelineFixtureFrameService.IsProducer)
                .Select(VisionPipelineFixtureFrameService.GetFrameName), Comparer);
            var groups = new HashSet<string>(target.Steps.Select(s => Read(s, GroupKey)), Comparer);
            var groupNames = new Dictionary<string, string>(Comparer);
            var links = inputs.ToDictionary(i => Key(i.Kind, i.Source), i => i.Selected, Comparer);
            var produced = new HashSet<string>(Comparer);
            foreach (var step in part.Steps)
            {
                Visit(step, (kind, value) => links[Key(kind, value)], produced, write: true);
                if (!Bind(PartSource.Step, step.Name, names, out var name)
                    || !Bind(PartSource.Layer, step.OutputLayer, layers, out var output)) return Reject("Ambiguous");
                step.Name = name;
                step.OutputLayer = output;
                if (VisionPipelineFixtureFrameService.IsProducer(step))
                {
                    if (!Bind(PartSource.Frame, VisionPipelineFixtureFrameService.GetFrameName(step), frames, out var frame))
                        return Reject("Ambiguous");
                    Set(step, VisionPipelineFixtureFrameService.FrameNameParameter, frame);
                }
                string group = Read(step, GroupKey);
                if (group.Length > 0)
                {
                    if (!groupNames.TryGetValue(group, out var mapped)) groupNames[group] = mapped = Reserve(groups, group);
                    Set(step, GroupKey, mapped);
                }
                draft.Steps.Add(step);
                // A copied Main input is deliberate, even after a preprocessing step in the destination.
                if (VisionPipelineNormalizer.NormalizeLikelySequentialLink(draft, step, draft.Steps.Count - 1) != null)
                {
                    step.InputLayer = VisionRecipeRunner.DefaultInputLayer;
                    Set(step, VisionPipelineNormalizer.AllowBranchInputParameter, "true");
                }
            }
            var validation = VisionPipelineStepEditService.Validate(draft, sourceLayers.Append(VisionRecipeRunner.DefaultInputLayer));
            return validation.Success ? new VisionPipelineStepEditResult(draft, validation, start, start)
                : new VisionPipelineStepEditResult(target, validation, start, -1, validation.Errors.First());

            bool Bind(PartSource kind, string value, HashSet<string> used, out string next)
            {
                next = value;
                if (string.IsNullOrWhiteSpace(value)) return true;
                string key = Key(kind, value);
                if (!produced.Add(key)) return false;
                next = links[key] = Reserve(used, value);
                return true;
            }

            VisionPipelineStepEditResult Reject(string key) =>
                new(target, null, start, -1, OpenVisionLanguageService.T("Workbench.Parts." + key));
        }

        private static string Key(PartSource kind, string value) => kind + "/" + value?.Trim();

        private static string Reserve(HashSet<string> used, string value)
        {
            string next = value;
            for (int i = 2; !used.Add(next.Trim()); i++) next = value.Trim() + "_" + i.ToString(CultureInfo.InvariantCulture);
            return next;
        }

        private static void Set(VisionPipelineStep step, string key, string value) =>
            step.Parameters[step.Parameters.Keys.FirstOrDefault(k => Same(k, key)) ?? key] = value;

        private static string PointFeature(VisionPipelineStep step, string key)
        {
            if (Same(key, "ROI_FEATURE_STEP")) return "ROI_FEATURE_NAME";
            if ((!Same(key, "SourceStepA") && !Same(key, "SourceStepB"))
                || !VisionPipelineGeometryMeasureService.IsGeometryMeasure(step.ToolType)
                || !VisionPipelineGeometryMeasureService.TryGetMode(step, out var mode)
                || VisionPipelineGeometryMeasureService.UsesPointCollection(mode)) return null;
            bool first = Same(key, "SourceStepA");
            return VisionPipelineGeometryMeasureService.GetRequiredSourceKind(mode, first) == VisionPipelineGeometryKind.Point
                ? first ? "SourceFeatureA" : "SourceFeatureB" : null;
        }

        private static void Visit(VisionPipelineStep step, Func<PartSource, string, string> map, HashSet<string> earlier, bool write)
        {
            string Remap(PartSource kind, string token) => string.IsNullOrWhiteSpace(token) ? token : map(kind, token.Trim());
            string Feature(string value)
            {
                int slash = value.LastIndexOf('/');
                if (slash <= 0) return value;
                string producer = value.Substring(0, slash);
                return earlier.Contains(Key(PartSource.Step, producer))
                    ? Remap(PartSource.Step, producer) + value.Substring(slash) : Remap(PartSource.Point, value);
            }
            string input = Remap(PartSource.Layer, step.InputLayer);
            if (write) step.InputLayer = input;
            foreach (string key in step.Parameters.Keys.ToArray())
            {
                string value = step.Parameters[key];
                if (string.IsNullOrWhiteSpace(value)) continue;
                string next;
                string pointKey = PointFeature(step, key);
                if (pointKey != null && Read(step, pointKey).Length > 0)
                {
                    string point = Feature(value.Trim() + "/" + Read(step, pointKey));
                    int slash = point.LastIndexOf('/');
                    next = point.Substring(0, slash);
                    if (write) Set(step, pointKey, point.Substring(slash + 1));
                }
                else if (StepKeys.Contains(key) || VisionPipelineRunCondition.IsSourceKey(key) || VisionPipelineParameterLinks.IsSourceKey(key)) next = Remap(PartSource.Step, value);
                else if (Same(key, VisionPipelineArithmeticStep.ParameterInputLayerB) || Same(key, VisionPipelineGrayMeasurement.MaskLayerParameter)
                    || Same(key, VisionPipelineContourRefinement.SourceLayerParameter)) next = Remap(PartSource.Layer, value);
                else if (Same(key, VisionPipelineFixtureFrameService.FrameNameParameter) && VisionPipelineFixtureFrameService.IsConsumer(step))
                    next = Remap(PartSource.Frame, value);
                else if (Same(key, VisionPipelinePointFixtureService.SourcePointsParameter) && VisionPipelinePointFixtureService.IsPointFixture(step.ToolType))
                    next = string.Join(";", value.Split(';').Select(Feature));
                else if (Same(key, VisionPipelineAffinePointBindingService.SourcePoint1FeatureParameter)
                    || Same(key, VisionPipelineAffinePointBindingService.SourcePoint2FeatureParameter)
                    || Same(key, VisionPipelineAffinePointBindingService.SourcePoint3FeatureParameter)) next = Feature(value);
                else if (Same(key, "SourceLayers") || Same(key, "SourceSteps"))
                    next = Regex.Replace(value, @"[^;,|\r\n]+", m => Remap(Same(key, "SourceLayers") ? PartSource.Layer : PartSource.Step, m.Value));
                else continue;
                if (write) step.Parameters[key] = next;
            }
        }
    }
}
