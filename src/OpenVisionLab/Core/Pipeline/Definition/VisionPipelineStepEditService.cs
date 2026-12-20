using OpenVisionLab.Vision2D.Pipeline;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Serialization;

namespace OpenVisionLab
{
    internal sealed class VisionPipelineStepEditResult
    {
        public VisionPipelineStepEditResult(VisionPipeline pipeline, VisionPipelineValidationResult validation, int affectedIndex, int selectedIndex, string error = "")
        {
            Pipeline = pipeline;
            Validation = validation;
            AffectedIndex = affectedIndex;
            SelectedIndex = selectedIndex;
            Error = error;
        }

        public VisionPipeline Pipeline { get; }
        public VisionPipelineValidationResult Validation { get; }
        public int AffectedIndex { get; }
        public int SelectedIndex { get; }
        public string Error { get; }
    }

    internal static class VisionPipelineStepEditService
    {
        internal static string CommonAcceptanceMetric(VisionPipeline pipeline, int[] selection)
        {
            if (selection.Length < 2 || selection.Any(index => index < 0 || index >= pipeline.Steps.Count)) return null;
            string metric = pipeline.Steps[selection[0]]?.AcceptanceMetricName;
            return selection.All(index => SupportsCommonMetric(pipeline.Steps[index], metric)) ? metric : null;
        }

        private static bool SupportsCommonMetric(VisionPipelineStep step, string metric)
        {
            if (step?.Enabled != true || !step.UseAcceptance || string.IsNullOrWhiteSpace(metric)
                || !VisionPipelineStepLinks.Same(step.AcceptanceMetricName, metric)) return false;
            if (VisionPipelineMatchRepeat.IsEnabled(step))
                return VisionPipelineMatchRepeat.GetAggregateMetricKeys(step).Contains(metric, StringComparer.OrdinalIgnoreCase);
            if (VisionPipelineGeometryMeasureService.IsGeometryMeasure(step.ToolType)
                && VisionPipelineGeometryMeasureService.TryGetMode(step, out var mode)
                && VisionPipelineKnownMetrics.GetProfileMetricNames(mode) is { } metrics)
                return metrics.Contains(metric, StringComparer.OrdinalIgnoreCase);
            return VisionPipelineKnownMetrics.IsKnownMetric(metric) && VisionPipelineKnownMetrics.IsMetricRecommendedForTool(step.ToolType, metric);
        }

        public static VisionPipelineStepEditResult Insert(VisionPipeline pipeline, int index, VisionPipelineStep step, IEnumerable<string> sourceLayers = null)
        {
            if (step == null) { throw new ArgumentNullException(nameof(step)); }
            VisionPipeline copy = Copy(pipeline);
            if (index < 0 || index > copy.Steps.Count) { throw new ArgumentOutOfRangeException(nameof(index)); }
            VisionPipelineStep inserted = CopyValue(step);
            VisionPipelineAppendService.EnsureUniqueStepName(copy, inserted);
            copy.Steps.Insert(index, inserted);
            return Complete(pipeline, copy, sourceLayers, index, index);
        }

        public static VisionPipelineStepEditResult Move(VisionPipeline pipeline, int index, int targetIndex, IEnumerable<string> sourceLayers = null)
        {
            VisionPipeline copy = Copy(pipeline);
            RequireIndex(copy, index);
            RequireIndex(copy, targetIndex);
            VisionPipelineStep step = copy.Steps[index];
            copy.Steps.RemoveAt(index);
            copy.Steps.Insert(targetIndex, step);
            return Complete(pipeline, copy, sourceLayers, Math.Min(index, targetIndex), targetIndex);
        }

        public static VisionPipelineStepEditResult Delete(VisionPipeline pipeline, int index, IEnumerable<string> sourceLayers = null)
        {
            VisionPipeline copy = Copy(pipeline);
            RequireIndex(copy, index);
            VisionPipelineStep producer = copy.Steps[index];
            string producerName = producer?.Name?.Trim();
            if (!string.IsNullOrEmpty(producerName) && copy.Steps.Any(s => s != null && !ReferenceEquals(s, producer)
                && s.Parameters.Keys.Any(key => VisionPipelineRunCondition.IsSourceKey(key) && ReferencesStep(s, key, producerName))))
                return Complete(pipeline, copy, sourceLayers, index, index, VisionPipelineStepLinks.Text("ConditionDelete"));
            if (!string.IsNullOrEmpty(producerName) && copy.Steps.Any(s => s != null && !ReferenceEquals(s, producer)
                && s.Parameters.Keys.Any(key => VisionPipelineParameterLinks.IsSourceKey(key) && ReferencesStep(s, key, producerName))))
                return Complete(pipeline, copy, sourceLayers, index, index, VisionPipelineParameterLinks.Text("DeleteSource"));
            VisionPipelineStep consumer = string.IsNullOrWhiteSpace(producerName) ? null
                : copy.Steps.FirstOrDefault(step => !ReferenceEquals(step, producer)
                    && (ReferencesStep(step, VisionPipelineFeatureRoi.Source, producerName)
                        || VisionPipelineGeometryMeasureService.UsesPointCollection(step)
                        && (ReferencesStep(step, VisionPipelineGeometryMeasureService.SourceStepAParameter, producerName)
                            || ReferencesStep(step, VisionPipelineFeatureLayoutService.PoseStepParameter, producerName))
                        || (VisionPipelinePairedProfile.IsPaired(step) || VisionPipelineScalarCalculation.IsCalculation(step) || VisionPipelineResultSeries.IsSeries(step))
                        && (ReferencesStep(step, VisionPipelineGeometryMeasureService.SourceStepAParameter, producerName)
                            || ReferencesStep(step, VisionPipelineGeometryMeasureService.SourceStepBParameter, producerName))
                        || VisionPipelineMatchRepeat.IsEnabled(step)
                        && VisionPipelineMatchRepeat.StepReferences.Any(key => ReferencesStep(step, key, producerName))));
            if (consumer != null)
            {
                string key = VisionPipelineFeatureRoi.Configured(consumer) ? "Workbench.Detail.Delete"
                    : VisionPipelineMatchRepeat.IsEnabled(consumer) ? "Workbench.Repeat.SourceDeleteBlocked"
                    : VisionPipelinePairedProfile.IsPaired(consumer) ? "Workbench.GeometryMeasure.PairSourceDeleteBlocked"
                    : VisionPipelineFeatureRowService.IsFeatureRow(consumer) ? "Workbench.FeatureRow.SourceDeleteBlocked"
                    : "Workbench.GeometryMeasure.PointListSourceDeleteBlocked";
                return Complete(pipeline, copy, sourceLayers, index, index, Format(key, producer.Name, consumer.Name));
            }

            copy.Steps.RemoveAt(index);
            return Complete(pipeline, copy, sourceLayers, index, Math.Min(index, copy.Steps.Count - 1));
        }

        public static VisionPipelineStepEditResult Duplicate(VisionPipeline pipeline, int index, IEnumerable<string> sourceLayers = null)
        {
            VisionPipeline copy = Copy(pipeline);
            RequireIndex(copy, index);
            VisionPipelineStep duplicated = CopyValue(copy.Steps[index]);
            VisionPipelineAppendService.EnsureUniqueStepName(copy, duplicated);
            duplicated.OutputLayer = CreateUniqueOutputLayer(copy, duplicated.OutputLayer);
            copy.Steps.Insert(index + 1, duplicated);
            return Complete(pipeline, copy, sourceLayers, index + 1, index + 1);
        }

        public static VisionPipelineStepEditResult Rename(VisionPipeline pipeline, int index, string name, IEnumerable<string> sourceLayers = null)
        {
            VisionPipeline copy = Copy(pipeline);
            RequireIndex(copy, index);
            VisionPipelineStep step = copy.Steps[index];
            copy.Steps.RemoveAt(index);
            step.Name = name;
            VisionPipelineAppendService.EnsureUniqueStepName(copy, step);
            copy.Steps.Insert(index, step);
            return CompleteReplacement(pipeline, copy, index, sourceLayers);
        }

        public static VisionPipelineStepEditResult SetEnabled(VisionPipeline pipeline, int index, bool enabled, IEnumerable<string> sourceLayers = null)
        {
            VisionPipeline copy = Copy(pipeline);
            RequireIndex(copy, index);
            copy.Steps[index].Enabled = enabled;
            return Complete(pipeline, copy, sourceLayers, index, index);
        }

        public static VisionPipelineStepEditResult Replace(VisionPipeline pipeline, int index, VisionPipelineStep step, IEnumerable<string> sourceLayers = null)
        {
            if (step == null) { throw new ArgumentNullException(nameof(step)); }
            VisionPipeline copy = Copy(pipeline);
            RequireIndex(copy, index);
            copy.Steps[index] = CopyStep(step);
            // Tool editors may rebuild their parameter set. Group membership belongs to the pipeline.
            var parameters = copy.Steps[index].Parameters;
            foreach (string key in parameters.Keys.Where(k => VisionPipelineStepLinks.Same(k, VisionPipelinePart.GroupKey)).ToArray())
                parameters.Remove(key);
            string group = VisionPipelineStepLinks.Read(pipeline.Steps[index], VisionPipelinePart.GroupKey);
            if (group.Length > 0) parameters[VisionPipelinePart.GroupKey] = group;
            return CompleteReplacement(pipeline, copy, index, sourceLayers);
        }

        private static VisionPipelineStepEditResult CompleteReplacement(VisionPipeline original, VisionPipeline draft, int index, IEnumerable<string> sourceLayers)
        {
            VisionPipelineStep before = original.Steps[index];
            VisionPipelineStep after = draft.Steps[index];
            bool layerChanged = !string.Equals(before.OutputLayer, after.OutputLayer, StringComparison.Ordinal);
            bool nameChanged = !string.Equals(before.Name, after.Name, StringComparison.Ordinal);
            if (!layerChanged && !nameChanged) { return Complete(original, draft, sourceLayers, index, index); }
            string[] inputs = sourceLayers?.ToArray();

            string error = string.Empty;
            if (layerChanged)
            {
                if (string.IsNullOrWhiteSpace(after.OutputLayer) || SameName(after.OutputLayer.Trim(), VisionRecipeRunner.DefaultInputLayer))
                {
                    error = OpenVisionLanguageService.T("Workbench.Validate.OutputInvalid");
                }
                else if (!SameName(before.OutputLayer, after.OutputLayer)
                    && (draft.Steps.Where((step, position) => position != index && step?.Enabled == true)
                        .Any(step => SameName(step.OutputLayer, after.OutputLayer))
                        || (inputs?.Any(layer => SameName(layer, after.OutputLayer)) == true)))
                {
                    error = Format("Workbench.Rename.LayerConflictFormat", after.OutputLayer);
                }
            }

            if (error.Length == 0 && nameChanged && (string.IsNullOrWhiteSpace(after.Name)
                || (!SameName(before.Name, after.Name) && draft.Steps.Where((step, position) => position != index)
                    .Any(step => SameName(step?.Name, after.Name)))))
            {
                error = OpenVisionLanguageService.T("Workbench.Rename.StepConflictFormat");
            }

            if (error.Length == 0) { error = RewriteReferences(original, draft, index, layerChanged, nameChanged); }
            return error.Length == 0 ? Complete(original, draft, inputs, index, index)
                : Complete(original, Copy(original), inputs, index, index, error);
        }

        private static string RewriteReferences(VisionPipeline original, VisionPipeline draft, int sourceIndex, bool layerChanged, bool nameChanged)
        {
            VisionPipelineStep before = original.Steps[sourceIndex];
            VisionPipelineStep after = draft.Steps[sourceIndex];
            string error = string.Empty;
            for (int index = sourceIndex + 1; index < draft.Steps.Count; index++)
            {
                VisionPipelineStep follower = draft.Steps[index];
                if (follower == null) { continue; }
                string toolType = VisionPipelineNormalizer.NormalizeToolType(follower.ToolType);
                if (layerChanged)
                {
                    follower.InputLayer = RewriteLayer(follower.InputLayer, nameof(follower.InputLayer));
                    if (VisionPipelineArithmeticStep.IsArithmetic(follower))
                    {
                        RewriteParameter(follower, VisionPipelineArithmeticStep.ParameterInputLayerB, (value, key) => RewriteLayer(value, key));
                    }
                    if (toolType == "grayregionstatistics")
                    {
                        RewriteParameter(follower, VisionPipelineGrayMeasurement.MaskLayerParameter,
                            (value, key) => RewriteToken(value, token => RewriteLayer(token, key, trim: true)));
                    }
                }

                if (nameChanged)
                {
                    foreach (string key in follower.Parameters.Keys.Where(VisionPipelineRunCondition.IsSourceKey).ToArray())
                        RewriteStepParameter(key);
                    RewriteStepParameter(VisionPipelineFeatureRoi.Source);
                    foreach (string key in follower.Parameters.Keys.Where(VisionPipelineParameterLinks.IsSourceKey).ToArray())
                        RewriteStepParameter(key);
                    if (toolType is "geometrymeasure" or "geometricmeasurement" || VisionPipelineLineFixtureService.IsLineFixture(follower.ToolType))
                    {
                        RewriteStepParameter(VisionPipelineGeometryMeasureService.SourceStepAParameter);
                        RewriteStepParameter(VisionPipelineGeometryMeasureService.SourceStepBParameter);
                        RewriteStepParameter(VisionPipelineFeatureLayoutService.PoseStepParameter);
                    }
                    if (VisionPipelineMatchRepeat.IsEnabled(follower))
                    {
                        foreach (string key in VisionPipelineMatchRepeat.StepReferences) { RewriteStepParameter(key); }
                    }
                    else if (VisionPipelineMultiMatchMeanService.IsMultiMatchMean(follower.ToolType))
                    {
                        RewriteStepParameter(VisionPipelineMultiMatchMeanService.SourceStepParameter);
                    }
                    if (VisionPipelinePointFixtureService.IsPointFixture(follower.ToolType))
                    {
                        RewriteParameter(follower, VisionPipelinePointFixtureService.SourcePointsParameter,
                            (value, key) => RewriteList(value, "(;)", token => RewriteFeature(token, key, pointFixture: true)));
                    }
                    if (VisionPipelineAffinePointBindingService.IsDetectedPointConsumer(follower))
                    {
                        RewriteParameter(follower, VisionPipelineAffinePointBindingService.SourcePoint1FeatureParameter, (value, key) => RewriteFeature(value, key, pointFixture: false));
                        RewriteParameter(follower, VisionPipelineAffinePointBindingService.SourcePoint2FeatureParameter, (value, key) => RewriteFeature(value, key, pointFixture: false));
                        RewriteParameter(follower, VisionPipelineAffinePointBindingService.SourcePoint3FeatureParameter, (value, key) => RewriteFeature(value, key, pointFixture: false));
                    }
                }

                if (VisionPipelineOverlayMergeService.IsMergeTool(follower.ToolType) && error.Length == 0)
                {
                    error = RewriteOverlayFilters(original, draft, sourceIndex, index, layerChanged, nameChanged);
                }
                if (error.Length > 0) { return error; }

                string RewriteLayer(string value, string key, bool trim = false)
                {
                    if (string.IsNullOrWhiteSpace(value) || SameName(value.Trim(), VisionRecipeRunner.DefaultInputLayer)) { return value; }
                    if (SameName(value, before.OutputLayer) && LastLayerWriter(original, index, value) == sourceIndex)
                    {
                        if (trim && after.OutputLayer != after.OutputLayer.Trim())
                        {
                            error = Format("Workbench.Rename.ReferenceSeparatorFormat", follower.Name, key);
                            return value;
                        }
                        if (LastLayerWriter(draft, index, after.OutputLayer) == sourceIndex) { return after.OutputLayer; }
                        error = Format("Workbench.Rename.ReferenceConflictFormat", follower.Name, key);
                    }
                    else if (SameName(value, after.OutputLayer) && LastLayerWriter(draft, index, value) == sourceIndex)
                    {
                        error = Format("Workbench.Rename.ReferenceConflictFormat", follower.Name, key);
                    }
                    return value;
                }

                void RewriteStepParameter(string key) => RewriteParameter(follower, key,
                    (value, parameter) => RewriteToken(value, token => RewriteStepName(token, parameter)));

                string RewriteStepName(string token, string key)
                {
                    if (before.Enabled && SameName(token, before.Name))
                    {
                        if (after.Enabled && !string.IsNullOrWhiteSpace(after.Name) && after.Name == after.Name.Trim()
                            && original.Steps.Take(index).Count(step => step?.Enabled == true && SameName(step.Name, token)) == 1)
                        {
                            return after.Name;
                        }
                        error = Format("Workbench.Rename.ReferenceConflictFormat", follower.Name, key);
                    }
                    else if (after.Enabled && SameName(token, after.Name))
                    {
                        error = Format("Workbench.Rename.ReferenceConflictFormat", follower.Name, key);
                    }
                    return token;
                }

                string RewriteFeature(string value, string key, bool pointFixture)
                {
                    int slash = value.LastIndexOf('/');
                    if (slash <= 0 || string.IsNullOrWhiteSpace(value.Substring(slash + 1))
                        || (pointFixture && value.IndexOf('/') != slash)) { return value; }
                    string rewritten = RewriteToken(value.Substring(0, slash), token => RewriteStepName(token, key));
                    if (pointFixture && !string.Equals(rewritten, value.Substring(0, slash), StringComparison.Ordinal)
                        && after.Name.IndexOfAny(new[] { '/', ';' }) >= 0)
                    {
                        error = Format("Workbench.Rename.ReferenceSeparatorFormat", follower.Name, key);
                    }
                    return rewritten + value.Substring(slash);
                }
            }
            return error;
        }

        private const string OverlaySeparatorPattern = "([;,|\r\n])";

        private static string RewriteOverlayFilters(VisionPipeline original, VisionPipeline draft, int sourceIndex, int followerIndex, bool layerChanged, bool nameChanged)
        {
            VisionPipelineStep before = original.Steps[sourceIndex];
            VisionPipelineStep after = draft.Steps[sourceIndex];
            VisionPipelineStep follower = draft.Steps[followerIndex];
            const string sourceLayers = "SourceLayers", sourceSteps = "SourceSteps";
            HashSet<string> layers = ReadOverlayFilter(follower, sourceLayers);
            HashSet<string> names = ReadOverlayFilter(follower, sourceSteps);
            if (layers.Count == 0 && names.Count == 0) { return string.Empty; }

            // OverlayMerge selects every matching earlier result. Its layer filter does not follow the last image writer.
            int[] selected = Selected(original, layers, names);
            if (selected.Contains(sourceIndex))
            {
                if (layerChanged && !SameName(before.OutputLayer?.Trim(), VisionRecipeRunner.DefaultInputLayer))
                {
                    string error = RewriteFilter(sourceLayers, layers, before.OutputLayer, after.OutputLayer, step => step.OutputLayer);
                    if (error.Length > 0) { return error; }
                }
                if (nameChanged)
                {
                    string error = RewriteFilter(sourceSteps, names, before.Name, after.Name, step => step.Name);
                    if (error.Length > 0) { return error; }
                }
            }

            return selected.SequenceEqual(Selected(draft, ReadOverlayFilter(follower, sourceLayers), ReadOverlayFilter(follower, sourceSteps)))
                ? string.Empty : Format("Workbench.Rename.ReferenceConflictFormat", follower.Name, layerChanged ? sourceLayers : sourceSteps);

            int[] Selected(VisionPipeline pipeline, HashSet<string> layerFilter, HashSet<string> nameFilter) => Enumerable.Range(0, followerIndex)
                .Where(index => pipeline.Steps[index] is VisionPipelineStep step && step.Enabled
                    && (layerFilter.Count == 0 || layerFilter.Contains(step.OutputLayer)) && (nameFilter.Count == 0 || nameFilter.Contains(step.Name)))
                .ToArray();

            string RewriteFilter(string key, HashSet<string> filter, string oldName, string newName, Func<VisionPipelineStep, string> name)
            {
                if (!filter.Contains(oldName)) { return string.Empty; }
                if (string.IsNullOrWhiteSpace(newName) || newName != newName.Trim() || Regex.IsMatch(newName, OverlaySeparatorPattern))
                {
                    return Format("Workbench.Rename.ReferenceSeparatorFormat", follower.Name, key);
                }
                if (!SameName(oldName, newName) && selected.Any(index => index != sourceIndex && SameName(name(original.Steps[index]), oldName)))
                {
                    return Format("Workbench.Rename.ReferenceConflictFormat", follower.Name, key);
                }
                RewriteParameter(follower, key, (value, _) => RewriteList(value, OverlaySeparatorPattern,
                    token => RewriteToken(token, text => SameName(text, oldName) ? newName : text)));
                return string.Empty;
            }
        }

        private static int LastLayerWriter(VisionPipeline pipeline, int beforeIndex, string layer)
        {
            for (int index = beforeIndex - 1; index >= 0; index--)
            {
                VisionPipelineStep step = pipeline.Steps[index];
                if (step?.Enabled == true && SameName(step.OutputLayer, layer)) { return index; }
            }
            return -1;
        }

        private static HashSet<string> ReadOverlayFilter(VisionPipelineStep step, string key)
        {
            string parameter = FindParameterKey(step, key);
            string value = parameter == null ? string.Empty : step.Parameters[parameter] ?? string.Empty;
            return Regex.Split(value, OverlaySeparatorPattern).Where((_, index) => index % 2 == 0)
                .Select(token => token.Trim()).Where(token => token.Length > 0).ToHashSet(StringComparer.OrdinalIgnoreCase);
        }

        private static bool ReferencesStep(VisionPipelineStep step, string sourceField, string name) =>
            FindParameterKey(step, sourceField) is string key && SameName(step.Parameters[key]?.Trim(), name);

        private static string FindParameterKey(VisionPipelineStep step, string key) => step.Parameters?.Keys.FirstOrDefault(item => SameName(item, key));

        private static void RewriteParameter(VisionPipelineStep step, string key, Func<string, string, string> rewrite)
        {
            string parameter = FindParameterKey(step, key);
            if (parameter != null && step.Parameters[parameter] is string value)
            {
                string updated = rewrite(value, key);
                if (!string.Equals(value, updated, StringComparison.Ordinal)) { step.Parameters[parameter] = updated; }
            }
        }

        private static string RewriteList(string value, string separatorPattern, Func<string, string> rewrite)
        {
            string[] tokens = Regex.Split(value, separatorPattern);
            for (int index = 0; index < tokens.Length; index += 2) { tokens[index] = rewrite(tokens[index]); }
            return string.Concat(tokens);
        }

        private static string RewriteToken(string value, Func<string, string> rewrite)
        {
            string token = value.Trim();
            if (token.Length == 0) { return value; }
            string replaced = rewrite(token);
            if (string.Equals(token, replaced, StringComparison.Ordinal)) { return value; }
            int start = value.Length - value.TrimStart().Length;
            return value.Substring(0, start) + replaced + value.Substring(start + token.Length);
        }

        private static bool SameName(string first, string second) => string.Equals(first, second, StringComparison.OrdinalIgnoreCase);

        private static string Format(string key, params object[] args) => string.Format(CultureInfo.CurrentCulture, OpenVisionLanguageService.T(key), args);

        public static VisionPipelineStep CopyStep(VisionPipelineStep step) => step == null ? null : CopyValue(step);

        public static VisionPipeline Copy(VisionPipeline pipeline)
        {
            if (pipeline == null) { throw new ArgumentNullException(nameof(pipeline)); }
            return CopyValue(pipeline);
        }

        public static VisionPipelineValidationResult Validate(VisionPipeline pipeline, IEnumerable<string> sourceLayers = null)
        {
            HashSet<string> outputs = new HashSet<string>(
                (pipeline?.Steps ?? new List<VisionPipelineStep>()).Where(step => step?.Enabled == true)
                    .Select(step => step.OutputLayer).Where(output => !string.IsNullOrWhiteSpace(output)),
                StringComparer.OrdinalIgnoreCase);
            IEnumerable<string> inputs = (sourceLayers ?? new[] { VisionRecipeRunner.DefaultInputLayer })
                .Where(layer => string.Equals(layer, VisionRecipeRunner.DefaultInputLayer, StringComparison.OrdinalIgnoreCase) || !outputs.Contains(layer));
            VisionPipelineValidationResult validation = VisionPipelineValidator.Validate(pipeline, inputs);
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int index = 0; index < (pipeline?.Steps?.Count ?? 0); index++)
            {
                VisionPipelineStep step = pipeline.Steps[index];
                if (step?.Enabled != true || string.IsNullOrWhiteSpace(step.OutputLayer)) { continue; }
                string label = $"Step {index + 1} '{step.Name}'";
                if (string.Equals(step.OutputLayer.Trim(), VisionRecipeRunner.DefaultInputLayer, StringComparison.OrdinalIgnoreCase))
                {
                    validation.Errors.Add($"{label}: output layer must not be Main.");
                }
                else if (!seen.Add(step.OutputLayer))
                {
                    validation.Errors.Add($"{label}: output layer '{step.OutputLayer}' duplicates an earlier step.");
                }
            }

            return validation;
        }

        private static VisionPipelineStepEditResult Complete(VisionPipeline original, VisionPipeline copy, IEnumerable<string> sourceLayers, int affectedIndex, int selectedIndex, string error = "")
        {
            HashSet<string> originalOutputs = new HashSet<string>(original.Steps.Where(step => step != null)
                .Select(step => step.OutputLayer).Where(output => !string.IsNullOrWhiteSpace(output)), StringComparer.OrdinalIgnoreCase);
            IEnumerable<string> inputs = (sourceLayers ?? new[] { VisionRecipeRunner.DefaultInputLayer })
                .Where(layer => string.Equals(layer, VisionRecipeRunner.DefaultInputLayer, StringComparison.OrdinalIgnoreCase) || !originalOutputs.Contains(layer));
            return new VisionPipelineStepEditResult(copy, Validate(copy, inputs), affectedIndex, selectedIndex, error);
        }

        // 복제본이 원본과 같은 출력 이름을 가지면 곧바로 "출력 이름 중복" 검증 오류가 되어 파이프라인 실행이 막힙니다.
        // 단계 이름과 같은 방식으로, 끝의 번호를 올려 겹치지 않는 이름을 붙입니다(Blob_1 → Blob_2, 번호가 없으면 _2).
        // 입력은 바꾸지 않으므로 복제본은 원본과 같은 입력을 읽고, 뒤 단계는 계속 원본의 출력을 읽습니다.
        private static string CreateUniqueOutputLayer(VisionPipeline pipeline, string output)
        {
            string name = output?.Trim() ?? string.Empty;
            if (name.Length == 0) { return output; }
            HashSet<string> used = new HashSet<string>(
                pipeline.Steps.Where(step => step != null).Select(step => step.OutputLayer?.Trim() ?? string.Empty),
                StringComparer.OrdinalIgnoreCase) { VisionRecipeRunner.DefaultInputLayer };
            if (!used.Contains(name)) { return name; }
            int separator = name.LastIndexOf('_');
            bool numbered = separator > 0 && separator < name.Length - 1 && name.Skip(separator + 1).All(char.IsDigit);
            string stem = numbered ? name.Substring(0, separator) : name;
            int number = numbered && int.TryParse(name.Substring(separator + 1), out int parsed) ? parsed : 1;
            string candidate;
            do { number++; candidate = stem + "_" + number.ToString(System.Globalization.CultureInfo.InvariantCulture); }
            while (used.Contains(candidate));
            return candidate;
        }

        private static void RequireIndex(VisionPipeline pipeline, int index)
        {
            if (index < 0 || index >= pipeline.Steps.Count) { throw new ArgumentOutOfRangeException(nameof(index)); }
            if (pipeline.Steps[index] == null) { throw new InvalidOperationException("The selected step is null."); }
        }

        // XmlSerializer를 만들 때마다 타입 매핑을 reflection으로 다시 계산합니다. 단계 복사는 이미지 전환과
        // 상태 갱신마다 여러 번 호출되므로 타입별로 한 번만 만들어 재사용합니다.
        // XmlSerializer의 Serialize/Deserialize는 여러 스레드에서 호출해도 안전합니다.
        private static class SerializerCache<T>
        {
            internal static readonly XmlSerializer Instance = new XmlSerializer(typeof(T));
        }

        private static T CopyValue<T>(T value)
        {
            XmlSerializer serializer = SerializerCache<T>.Instance;
            using MemoryStream stream = new MemoryStream();
            serializer.Serialize(stream, value);
            stream.Position = 0;
            return (T)serializer.Deserialize(stream);
        }
    }
}
