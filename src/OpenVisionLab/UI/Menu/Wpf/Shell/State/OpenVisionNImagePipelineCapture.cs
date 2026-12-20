using OpenVisionLab.Vision2D.Pipeline;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace OpenVisionLab
{
    internal static class OpenVisionNImagePipelineCapture
    {
        private static readonly StringComparer Names = StringComparer.OrdinalIgnoreCase;
        private const string Main = VisionRecipeRunner.DefaultInputLayer;

        internal static VisionPipeline Capture(VisionPipeline pipeline, VisionPipelineStep testStep, int beforeIndex, IEnumerable<string> sourceLayers)
        {
            if (testStep == null) { throw new ArgumentNullException(nameof(testStep)); }
            VisionPipeline frozen = VisionPipelineStepEditService.Copy(pipeline);
            var external = new HashSet<string>(sourceLayers, Names);
            // A missing writer must never fall back to a previous run's transient output.
            external.ExceptWith(frozen.Steps.Select(step => step?.OutputLayer));
            external.Add(Main);

            int position = Math.Clamp(beforeIndex, 0, frozen.Steps.Count);
            frozen.Steps.RemoveRange(position, frozen.Steps.Count - position);
            VisionPipelineStep target = VisionPipelineStepEditService.CopyStep(testStep);
            frozen.Steps.Add(target);
            VisionPipelineNormalizer.NormalizeForRun(frozen);

            var required = new bool[position + 1];
            var judgedSources = new HashSet<VisionPipelineStep>();
            required[position] = true;
            for (int index = position; index >= 0; index--)
            {
                if (!required[index] || !frozen.Steps[index].Enabled) { continue; }
                VisionPipelineStep consumer = frozen.Steps[index];
                if (VisionPipelineGrayMeasurement.GetMaskLayer(consumer) != null
                    && new VisionPipelinePropertyContext(frozen, index).GetMaskSourceError(consumer) is string maskError)
                {
                    throw new InvalidOperationException(maskError);
                }
                foreach ((string layer, bool mask) in ImageInputs(consumer))
                {
                    if (string.IsNullOrWhiteSpace(layer)) { throw DependencyError(consumer, "MissingLayer", layer); }
                    int producer = -1;
                    for (int earlier = index - 1; earlier >= 0; earlier--)
                    {
                        VisionPipelineStep candidate = frozen.Steps[earlier];
                        if (candidate?.Enabled == true && Names.Equals(candidate.OutputLayer, layer))
                        {
                            producer = earlier;
                            break;
                        }
                    }
                    if (producer >= 0) { required[producer] = true; }
                    else if (mask || !external.Contains(layer))
                    {
                        throw DependencyError(consumer, "MissingLayer", layer);
                    }
                }

                string refineSource = VisionPipelineContourRefinement.GetSourceLayer(consumer);
                if (refineSource != null)
                {
                    bool sourceWasWritten = frozen.Steps.Take(index)
                        .Any(step => step?.Enabled == true && Names.Equals(step.OutputLayer, refineSource));
                    string error = VisionPipelineContourRefinement.GetSourceError(consumer, Main, sourceWasWritten);
                    if (error != null) { throw DependencyError(consumer, "InvalidResult", error); }
                }

                int[] enabled = Enumerable.Range(0, index).Where(earlier => frozen.Steps[earlier]?.Enabled == true).ToArray();
                foreach (var clause in VisionPipelineRunCondition.Clauses(consumer))
                {
                    string gate = clause.Step;
                    int source = UniqueDependency(consumer, gate, enabled, candidate => Names.Equals(frozen.Steps[candidate].Name, gate), "Result");
                    required[source] = true;
                    judgedSources.Add(frozen.Steps[source]);
                }
                foreach (string name in ResultStepNames(consumer))
                {
                    int source = UniqueDependency(consumer, name, enabled, candidate => Names.Equals(frozen.Steps[candidate].Name, name), "Result");
                    required[source] = true;
                    if (VisionPipelineMatchRepeat.IsEnabled(consumer)) { judgedSources.Add(frozen.Steps[source]); }
                }
                if (VisionPipelineFixtureFrameService.IsConsumer(consumer))
                {
                    string frame = VisionPipelineFixtureFrameService.GetFrameName(consumer);
                    required[UniqueDependency(consumer, frame, enabled,
                        candidate => VisionPipelineFixtureFrameService.IsProducer(frozen.Steps[candidate])
                            && Names.Equals(VisionPipelineFixtureFrameService.GetFrameName(frozen.Steps[candidate]), frame), "Frame")] = true;
                }

                if (VisionPipelineOverlayMergeService.IsMergeTool(consumer.ToolType))
                {
                    IncludeOverlaySources(consumer, frozen.Steps, enabled, required);
                }
            }

            List<VisionPipelineStep> prefix = frozen.Steps.Take(position).Where((_, index) => required[index]).ToList();
            foreach (VisionPipelineStep producer in prefix)
            {
                // MultiMatchMean requires its aggregate gate even when a later step only displays its results.
                if (!VisionPipelineMultiMatchMeanService.IsMultiMatchMean(producer.ToolType)
                    && !VisionPipelineMatchRepeat.IsEnabled(producer) && !judgedSources.Contains(producer))
                {
                    producer.UseAcceptance = false;
                }
            }
            frozen.Steps.Clear();
            frozen.Steps.AddRange(prefix);
            string output = "NImageResult";
            while (prefix.Any(step => Names.Equals(step.OutputLayer, output))) { output += "_"; }
            target.OutputLayer = output;
            while (prefix.Any(step => Names.Equals(step.Name, target.Name))) { target.Name += "_"; }
            frozen.Steps.Add(target);
            return frozen;
        }

        internal static IReadOnlyList<string> ExternalInputLayers(VisionPipeline frozen)
        {
            var available = new HashSet<string>(Names) { Main };
            var external = new List<string>();
            foreach (VisionPipelineStep step in frozen.Steps.Where(step => step?.Enabled == true))
            {
                foreach ((string layer, bool mask) in ImageInputs(step))
                {
                    if (!mask && available.Add(layer)) { external.Add(layer); }
                }
                available.Add(step.OutputLayer);
            }
            return external;
        }

        private static IEnumerable<(string Layer, bool Mask)> ImageInputs(VisionPipelineStep step)
        {
            yield return (step.InputLayer, false);
            if (VisionPipelineArithmeticStep.RequiresInputLayerB(step))
            {
                yield return (VisionPipelineArithmeticStep.GetInputLayerB(step), false);
            }
            string mask = VisionPipelineGrayMeasurement.GetMaskLayer(step);
            if (mask != null) { yield return (mask, true); }
        }

        private static IEnumerable<string> ResultStepNames(VisionPipelineStep step)
        {
            foreach (string key in step.Parameters.Keys.Where(VisionPipelineParameterLinks.IsSourceKey)) yield return Parameter(step, key);
            if (VisionPipelineGeometryMeasureService.IsGeometryMeasure(step.ToolType))
            {
                yield return Parameter(step, VisionPipelineGeometryMeasureService.SourceStepAParameter);
                if (VisionPipelineGeometryMeasureService.TryGetMode(step, out var mode) && mode == GeometryMeasurementMode.FeatureLayout)
                {
                    string poseSource = Parameter(step, VisionPipelineFeatureLayoutService.PoseStepParameter);
                    if (!string.IsNullOrWhiteSpace(poseSource)) { yield return poseSource; }
                }
                if (!VisionPipelineGeometryMeasureService.UsesSingleSource(step))
                {
                    yield return Parameter(step, VisionPipelineGeometryMeasureService.SourceStepBParameter);
                }
            }
            else if (VisionPipelineLineFixtureService.IsLineFixture(step.ToolType))
            {
                yield return Parameter(step, VisionPipelineLineFixtureService.SourceStepAParameter);
                yield return Parameter(step, VisionPipelineLineFixtureService.SourceStepBParameter);
            }
            else if (VisionPipelineMatchRepeat.IsEnabled(step))
            {
                string reference = Parameter(step, VisionPipelineMatchRepeat.ReferenceStep);
                yield return string.IsNullOrWhiteSpace(reference)
                    ? Parameter(step, VisionPipelineMultiMatchMeanService.SourceStepParameter) : reference;
                string site = Parameter(step, VisionPipelineMatchRepeat.SiteStep);
                string mask = Parameter(step, VisionPipelineMatchRepeat.MaskStep);
                if (!string.IsNullOrWhiteSpace(site)) { yield return site; }
                if (!string.IsNullOrWhiteSpace(mask)) { yield return mask; }
            }
            else if (VisionPipelineMultiMatchMeanService.IsMultiMatchMean(step.ToolType))
            {
                yield return Parameter(step, VisionPipelineMultiMatchMeanService.SourceStepParameter);
            }
            else if (VisionPipelinePointFixtureService.IsPointFixture(step.ToolType))
            {
                string error = VisionPipelinePointFixtureService.GetParameterError(step.Parameters);
                if (error != null) { throw DependencyError(step, "InvalidResult", error); }
                foreach (string name in VisionPipelinePointFixtureService.GetSourceStepNames(step.Parameters)) { yield return name; }
            }
            else if (VisionPipelineAffinePointBindingService.IsDetectedPointConsumer(step))
            {
                foreach (string key in new[] { VisionPipelineAffinePointBindingService.SourcePoint1FeatureParameter,
                    VisionPipelineAffinePointBindingService.SourcePoint2FeatureParameter, VisionPipelineAffinePointBindingService.SourcePoint3FeatureParameter })
                {
                    string reference = Parameter(step, key);
                    if (!VisionPipelineAffinePointBindingService.TrySplitReference(reference, out string name, out _))
                    {
                        throw DependencyError(step, "MissingResult", reference);
                    }
                    yield return name;
                }
            }
        }

        private static void IncludeOverlaySources(VisionPipelineStep consumer, IReadOnlyList<VisionPipelineStep> steps, int[] enabled, bool[] required)
        {
            (string layerKey, HashSet<string> layers) = OverlayFilter(consumer, "SourceLayers");
            (string nameKey, HashSet<string> names) = OverlayFilter(consumer, "SourceSteps");
            foreach (string layer in layers)
            {
                if (!enabled.Any(index => Names.Equals(steps[index].OutputLayer, layer)))
                {
                    throw DependencyError(consumer, "MissingOverlayLayer", layer);
                }
            }
            foreach (string name in names)
            {
                UniqueDependency(consumer, name, enabled, index => Names.Equals(steps[index].Name, name), "Result");
            }
            int[] matches = enabled.Where(index => (layers.Count == 0 || layers.Contains(steps[index].OutputLayer))
                && (names.Count == 0 || names.Contains(steps[index].Name))).ToArray();
            if (matches.Length == 0 && layers.Count != 0 && names.Count != 0)
            {
                throw DependencyError(consumer, "NoOverlayMatch", string.Empty);
            }
            foreach (int match in matches) { required[match] = true; }

            // An explicit filter can also name results outside the intersection. The frozen copy
            // carries only matching filter entries so standalone validation can resolve each one.
            KeepMatchingFilterValues(layerKey, layers, matches.Select(index => steps[index].OutputLayer));
            KeepMatchingFilterValues(nameKey, names, matches.Select(index => steps[index].Name));

            void KeepMatchingFilterValues(string key, HashSet<string> filter, IEnumerable<string> matched)
            {
                int count = filter.Count;
                filter.IntersectWith(matched);
                if (filter.Count != count) { consumer.Parameters[key] = string.Join(";", filter); }
            }
        }

        private static int UniqueDependency(VisionPipelineStep consumer, string reference, int[] enabled, Func<int, bool> match, string kind)
        {
            int[] matches = string.IsNullOrWhiteSpace(reference) ? Array.Empty<int>() : enabled.Where(match).Take(2).ToArray();
            if (matches.Length == 1) { return matches[0]; }
            throw DependencyError(consumer, (matches.Length == 0 ? "Missing" : "Ambiguous") + kind, reference);
        }

        private static string Parameter(VisionPipelineStep step, string key) =>
            step.Parameters.TryGetValue(key, out string value) ? value?.Trim() ?? string.Empty : string.Empty;

        private static (string Key, HashSet<string> Values) OverlayFilter(VisionPipelineStep step, string key)
        {
            KeyValuePair<string, string> parameter = step.Parameters.FirstOrDefault(item => Names.Equals(item.Key, key));
            return (parameter.Key, (parameter.Value ?? string.Empty)
                .Split(new[] { ';', ',', '|', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .ToHashSet(Names));
        }

        private static InvalidOperationException DependencyError(VisionPipelineStep consumer, string message, string reference) =>
            new InvalidOperationException(string.Format(CultureInfo.CurrentCulture,
                OpenVisionLanguageService.T("Workbench.Tool.NImage." + message), consumer.Name, string.IsNullOrWhiteSpace(reference) ? "—" : reference));
    }
}
