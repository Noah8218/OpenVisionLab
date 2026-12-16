using OpenVisionLab.Vision2D.Pipeline;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace OpenVisionLab
{
    internal sealed class VisionPipelinePropertyContext
    {
        public static VisionPipelinePropertyContext Empty { get; } = new VisionPipelinePropertyContext(null, 0);

        private readonly VisionPipeline pipeline;
        private readonly int currentStepIndex;
        private VisionPipelineStep[] geometryDraftEarlierSteps;

        public VisionPipelinePropertyContext(VisionPipeline pipeline, int currentStepIndex)
        {
            this.pipeline = pipeline;
            this.currentStepIndex = Math.Max(0, currentStepIndex);
        }

        public IEnumerable<string> GetCompatibleGeometryFeatureReferences(
            string inputLayer,
            GeometryMeasurementMode mode,
            bool sourceA,
            bool lineFixture = false,
            string draftName = null)
        {
            if (VisionPipelineGeometryMeasureService.UsesPointCollection(mode))
            {
                return sourceA ? GetPointCollectionSourceChoices(inputLayer, mode, draftName) : Array.Empty<string>();
            }
            if (VisionPipelineResultSeries.IsMode(mode))
            {
                if (!sourceA && mode != GeometryMeasurementMode.ResultSet) { return Array.Empty<string>(); }
                var available = GetGeometryDraftEarlierSteps();
                return GetCompatibleDraftSources(available, inputLayer, draftName ?? string.Empty)
                    .Where(step => step.Name.IndexOf('/') < 0)
                    .SelectMany(step => VisionPipelineResultSeries.Keys(step, mode, available).Select(key => step.Name + "/" + key));
            }
            if (mode == GeometryMeasurementMode.ScalarCalculation)
            {
                return GetCompatibleDraftSources(GetGeometryDraftEarlierSteps(), inputLayer, draftName ?? string.Empty)
                    .Where(step => step.Name.IndexOf('/') < 0)
                    .SelectMany(step => VisionPipelineScalarCalculation.Keys(step).Select(key => step.Name + "/" + key));
            }
            if (VisionPipelinePairedProfile.IsMode(mode))
            {
                return GetCompatibleDraftSources(GetGeometryDraftEarlierSteps(), inputLayer, draftName ?? string.Empty)
                    .Where(step => step.Name.IndexOf('/') < 0 && VisionPipelinePairedProfile.SupportsSource(step, mode))
                    .Select(step => step.Name + "/" + VisionPipelinePairedProfile.FeatureName(mode))
                    .OrderBy(reference => reference, StringComparer.OrdinalIgnoreCase);
            }

            VisionPipelineStep[] earlier = draftName == null ? GetEarlierEnabledSteps() : GetGeometryDraftEarlierSteps();
            IEnumerable<VisionPipelineStep> sources = draftName == null
                ? GetUnambiguousSources(earlier, inputLayer)
                : GetCompatibleDraftSources(earlier, inputLayer, draftName);
            if (lineFixture)
            {
                sources = sources.Where(VisionPipelineLineFixtureService.IsSupportedSource);
            }
            if (draftName == null && (lineFixture || VisionPipelineGeometryMeasureService.UsesObservedGeometry(mode)))
            {
                sources = sources.Where(source => VisionPipelineLineFixtureService.FindSourceFrameOverwrite(source, earlier, inputLayer) == null);
            }
            return VisionPipelineStepPropertyMapper.GetCompatibleGeometryFeatureReferences(sources, mode, sourceA,
                (source, feature) => !VisionPipelineGeometryFeatureCatalog.RequiresCurrentFrame(source, feature)
                    || (!source.InputDisplayOnly && !source.OutputDisplayOnly
                        && VisionPipelineLineFixtureService.FindSourceFrameOverwrite(source, earlier, inputLayer) == null), lineFixture ? null : earlier);
        }

        private static IEnumerable<VisionPipelineStep> GetCompatibleDraftSources(VisionPipelineStep[] earlier, string inputLayer, string draftName,
            bool allowDisplaySources = false)
        {
            inputLayer = inputLayer?.Trim();
            if (string.IsNullOrWhiteSpace(inputLayer) || earlier.Any(step =>
                (step.InputDisplayOnly || step.OutputDisplayOnly || (allowDisplaySources && VisionPipelineOverlayMergeService.IsMergeTool(step.ToolType)))
                && string.Equals(step.OutputLayer, inputLayer, StringComparison.OrdinalIgnoreCase)))
            {
                return Array.Empty<VisionPipelineStep>();
            }
            return GetUnambiguousSources(earlier, inputLayer).Where(source => (allowDisplaySources || (!source.InputDisplayOnly && !source.OutputDisplayOnly))
                && source.Name == source.Name.Trim() && !string.Equals(source.Name, draftName.Trim(), StringComparison.OrdinalIgnoreCase)
                && VisionPipelineLineFixtureService.FindSourceFrameOverwrite(source, earlier, inputLayer) == null);
        }

        private IEnumerable<string> GetPointCollectionSourceChoices(string inputLayer, GeometryMeasurementMode mode, string draftName) =>
            GetCompatibleDraftSources(GetGeometryDraftEarlierSteps(), inputLayer, draftName ?? string.Empty)
                .Where(step => step.Name.IndexOf('/') < 0 && !HasAmbiguousPointCollectionSource(step.Name))
                .SelectMany(step => VisionPipelinePointCollection.GetFeatureNames(step, mode).Select(feature => step.Name + "/" + feature))
                .OrderBy(reference => reference, StringComparer.OrdinalIgnoreCase);

        internal string GetPointCollectionSourceProblem(VisionPipelineStep step)
        {
            string source = step.Parameters.Keys.FirstOrDefault(key =>
                string.Equals(key, VisionPipelineGeometryMeasureService.SourceStepAParameter, StringComparison.OrdinalIgnoreCase));
            if (source != null && HasAmbiguousPointCollectionSource(step.Parameters[source]?.Trim()))
            {
                return OpenVisionLanguageService.T(VisionPipelineFeatureRowService.IsFeatureRow(step)
                    ? "Workbench.FeatureRow.AmbiguousSource" : "Workbench.GeometryMeasure.PointListAmbiguous");
            }
            if (pipeline == null) { return null; }
            var earlier = GetGeometryDraftEarlierSteps();
            return VisionPipelineGeometryMeasureService.GetPointCollectionSourceError(step, earlier)
                ?? VisionPipelineFeatureLayoutService.GetPoseError(step, earlier);
        }

        internal IEnumerable<string> GetLayoutPoseSources(string inputLayer) =>
            GetCompatibleDraftSources(GetGeometryDraftEarlierSteps(), inputLayer, string.Empty)
                .Where(VisionPipelineFeatureLayoutService.SupportsPose).Select(step => step.Name).Prepend(string.Empty);

        private bool HasAmbiguousPointCollectionSource(string name) =>
            !string.IsNullOrWhiteSpace(name) && pipeline?.Steps.Count(step =>
                string.Equals(step?.Name?.Trim(), name, StringComparison.OrdinalIgnoreCase)) > 1;

        internal VisionPipelineStep[] GetGeometryDraftEarlierSteps()
        {
            if (geometryDraftEarlierSteps != null) { return geometryDraftEarlierSteps; }
            var earlier = new VisionPipeline();
            earlier.Steps.AddRange(GetEarlierEnabledSteps().Select(VisionPipelineStepEditService.CopyStep));
            VisionPipelineNormalizer.NormalizeForRun(earlier);
            geometryDraftEarlierSteps = earlier.Steps.ToArray();
            return geometryDraftEarlierSteps;
        }

        internal string GetGeometryDraftSourceProblem(VisionPipelineStep step)
        {
            if (VisionPipelineGeometryMeasureService.UsesPointCollection(step)) { return GetPointCollectionSourceProblem(step); }
            if (VisionPipelineResultSeries.IsSeries(step))
            {
                return VisionPipelineResultSeries.Validate(step, GetGeometryDraftEarlierSteps());
            }
            if (VisionPipelineScalarCalculation.IsCalculation(step))
            {
                return VisionPipelineScalarCalculation.GetSourceError(step, GetGeometryDraftEarlierSteps());
            }
            bool lineFixture = VisionPipelineLineFixtureService.IsLineFixture(step.ToolType);
            GeometryMeasurementMode mode = GeometryMeasurementMode.LineLineIntersection;
            if (!lineFixture && !VisionPipelineGeometryMeasureService.TryGetMode(step, out mode))
            {
                return OpenVisionLanguageService.T("Workbench.GeometryMeasure.DraftSelectMode");
            }

            string a = Reference(VisionPipelineGeometryMeasureService.SourceStepAParameter, VisionPipelineGeometryMeasureService.SourceFeatureAParameter);
            string b = Reference(VisionPipelineGeometryMeasureService.SourceStepBParameter, VisionPipelineGeometryMeasureService.SourceFeatureBParameter);
            string problem = GetGeometryDraftSourceProblem(step.InputLayer, mode, step.Name, a, b, lineFixture);
            return problem ?? (lineFixture ? GetLineFixtureDraftFrameProblem(VisionPipelineFixtureFrameService.GetFrameName(step)) : null);

            string Reference(string stepKey, string featureKey)
            {
                string sourceStep = step.Parameters.GetValueOrDefault(stepKey);
                string feature = step.Parameters.GetValueOrDefault(featureKey);
                return string.IsNullOrWhiteSpace(sourceStep) || string.IsNullOrWhiteSpace(feature) ? string.Empty : sourceStep + "/" + feature;
            }
        }

        internal string GetGeometryDraftSourceProblem(string inputLayer, GeometryMeasurementMode mode, string draftName, string sourceA, string sourceB,
            bool lineFixture = false)
        {
            string prefix = lineFixture ? "Workbench.LineFixture." : "Workbench.GeometryMeasure.";
            string[] choicesA = GetCompatibleGeometryFeatureReferences(inputLayer, mode, true, lineFixture, draftName ?? string.Empty).ToArray();
            if (VisionPipelinePairedProfile.IsMode(mode))
            {
                return !string.IsNullOrWhiteSpace(sourceA) && !string.IsNullOrWhiteSpace(sourceB)
                    && !string.Equals(sourceA.Trim(), sourceB.Trim(), StringComparison.OrdinalIgnoreCase)
                    && choicesA.Contains(sourceA.Trim(), StringComparer.OrdinalIgnoreCase)
                    && choicesA.Contains(sourceB.Trim(), StringComparer.OrdinalIgnoreCase)
                    ? null : OpenVisionLanguageService.T("Workbench.GeometryMeasure.PairSource");
            }
            string[] choicesB = GetCompatibleGeometryFeatureReferences(inputLayer, mode, false, lineFixture, draftName ?? string.Empty).ToArray();
            bool hasA = !string.IsNullOrWhiteSpace(sourceA);
            bool hasB = !string.IsNullOrWhiteSpace(sourceB);
            if ((hasA && !choicesA.Contains(sourceA.Trim(), StringComparer.OrdinalIgnoreCase))
                || (hasB && !choicesB.Contains(sourceB.Trim(), StringComparer.OrdinalIgnoreCase)))
            {
                return OpenVisionLanguageService.T(prefix + "DraftUnavailableSource");
            }
            int minimum = lineFixture ? 2 : 1;
            if (choicesA.Length < minimum || choicesB.Length < minimum)
            {
                return OpenVisionLanguageService.T(prefix + "DraftNoSources");
            }
            if (!hasA || !hasB || (lineFixture && string.Equals(sourceA.Trim(), sourceB.Trim(), StringComparison.OrdinalIgnoreCase)))
            {
                return OpenVisionLanguageService.T(prefix + "DraftSelectSources");
            }
            return null;
        }

        internal string GetLineFixtureDraftFrameProblem(string frameName)
        {
            if (string.IsNullOrWhiteSpace(frameName)) { return OpenVisionLanguageService.T("Workbench.LineFixture.DraftFrameRequired"); }
            return GetDraftFrameConflict(frameName.Trim());
        }

        private string GetDraftFrameConflict(string name)
        {
            if (pipeline?.Steps.Any(step => step?.Enabled == true && VisionPipelineFixtureFrameService.IsProducer(step)
                && string.Equals(VisionPipelineFixtureFrameService.GetFrameName(step), name, StringComparison.OrdinalIgnoreCase)) == true)
            {
                return string.Format(CultureInfo.CurrentCulture, OpenVisionLanguageService.T("Workbench.LineFixture.DraftFrameDuplicate"), name);
            }
            return null;
        }

        public IEnumerable<string> GetCompatiblePointFeatureReferences()
        {
            return VisionPipelineStepPropertyMapper.GetCompatiblePointFeatureReferences(
                pipeline,
                currentStepIndex);
        }

        internal IEnumerable<string> GetCompatiblePointFixtureSourceReferences(string inputLayer, string draftName = null)
        {
            if (draftName != null)
            {
                return GetCompatibleGeometryFeatureReferences(inputLayer, GeometryMeasurementMode.PointPointDistance, true, draftName: draftName)
                    .Where(reference => !reference.Contains(';') && reference.IndexOf('/') == reference.LastIndexOf('/'));
            }

            VisionPipelineStep[] earlier = GetEarlierEnabledSteps();
            var sources = GetUnambiguousSources(earlier, inputLayer)
                .Where(source => source.Name == source.Name.Trim() && !source.Name.Contains('/') && !source.Name.Contains(';')
                    && VisionPipelineLineFixtureService.FindSourceFrameOverwrite(source, earlier, inputLayer) == null);
            return VisionPipelineStepPropertyMapper.GetCompatibleGeometryFeatureReferences(
                sources, GeometryMeasurementMode.PointPointDistance, true);
        }

        internal string GetPointFixtureDraftProblem(VisionPipelineStep step, bool validateInsertion = true)
        {
            string problem = VisionPipelinePointFixtureService.GetParameterError(step.Parameters);
            if (problem != null) { return problem; }

            var choices = GetCompatiblePointFixtureSourceReferences(step.InputLayer, step.Name ?? string.Empty)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            string[] sources = step.Parameters[VisionPipelinePointFixtureService.SourcePointsParameter].Split(';');
            if (sources.Any(source => !choices.Contains(string.Join("/", source.Split('/').Select(part => part.Trim())))))
            {
                return OpenVisionLanguageService.T("Workbench.PointFixture.DraftUnavailableSource");
            }
            if (!VisionPipelineFixtureFrameService.IsProducer(step)) { return null; }

            string name = VisionPipelineFixtureFrameService.GetFrameName(step);
            problem = GetDraftFrameConflict(name);
            if (problem != null || !validateInsertion) { return problem; }

            IEnumerable<VisionPipelineStep> consumers = (pipeline?.Steps ?? Enumerable.Empty<VisionPipelineStep>())
                .Where(candidate => candidate?.Enabled == true && VisionPipelineFixtureFrameService.IsConsumer(candidate)
                    && string.Equals(VisionPipelineFixtureFrameService.GetFrameName(candidate), name, StringComparison.OrdinalIgnoreCase));
            if (consumers.Any(candidate => pipeline.Steps.IndexOf(candidate) < currentStepIndex))
            {
                return OpenVisionLanguageService.T("Workbench.PointFixture.DraftBeforeConsumer");
            }
            bool hasWidth = HasPositiveSize(VisionPipelineFixtureFrameService.ReferenceImageWidthParameter);
            bool hasHeight = HasPositiveSize(VisionPipelineFixtureFrameService.ReferenceImageHeightParameter);
            if ((!hasWidth || !hasHeight) && consumers.Any(VisionPipelineFixtureFrameService.IsNormalizeImageConsumer))
            {
                return OpenVisionLanguageService.T("Workbench.PointFixture.DraftNormalizeSize");
            }
            return null;

            bool HasPositiveSize(string key) =>
                int.TryParse(step.Parameters.GetValueOrDefault(key), NumberStyles.Integer, CultureInfo.InvariantCulture, out int value)
                && value > 0;
        }

        internal string GetImportedSourceError(VisionPipelineStep step)
        {
            if (VisionPipelineGeometryMeasureService.UsesPointCollection(step)) { return GetPointCollectionSourceProblem(step); }
            if (VisionPipelineGeometryMeasureService.IsGeometryMeasure(step?.ToolType)
                && VisionPipelineGeometryMeasureService.TryGetMode(step, out GeometryMeasurementMode pairMode)
                && VisionPipelinePairedProfile.IsMode(pairMode))
            {
                return step.Enabled ? GetGeometryDraftSourceProblem(step) : null;
            }
            VisionPipelineStep[] earlier = GetEarlierEnabledSteps();
            string error = VisionPipelineValidator.GetImportedSourceError(step, earlier, currentStepIndex);
            if (error != null || step?.Enabled != true
                || !VisionPipelineGeometryMeasureService.IsGeometryMeasure(step.ToolType)
                || !VisionPipelineGeometryMeasureService.TryGetMode(step, out GeometryMeasurementMode mode)
                || !VisionPipelineGeometryMeasureService.UsesObservedGeometry(mode))
            {
                return error;
            }

            string sourceA = step.Parameters[VisionPipelineGeometryMeasureService.SourceStepAParameter];
            string sourceB = step.Parameters[VisionPipelineGeometryMeasureService.SourceStepBParameter];
            bool overwritten = earlier.Any(source =>
                (string.Equals(source.Name, sourceA, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(source.Name, sourceB, StringComparison.OrdinalIgnoreCase))
                && VisionPipelineLineFixtureService.FindSourceFrameOverwrite(source, earlier, step.InputLayer) != null);
            return overwritten ? OpenVisionLanguageService.T("Workbench.GeometryMeasure.WrongFrame") : null;
        }

        public IEnumerable<string> GetCompatibleMultiMatchSourceSteps(string inputLayer, string draftName = null)
        {
            IEnumerable<VisionPipelineStep> sources = draftName == null
                ? GetUnambiguousSources(GetEarlierEnabledSteps(), inputLayer)
                : GetCompatibleDraftSources(GetGeometryDraftEarlierSteps(), inputLayer, draftName);
            return sources
                .Where(candidate =>
                {
                    string type = VisionPipelineNormalizer.NormalizeToolType(
                        candidate.ToolType);
                    return type == "matching"
                        || type == "templatematching"
                        || type == "edgebasedmatching"
                        || type == "edgebasedtemplatematching"
                        || type == "edgetemplatematching";
                })
                .Where(candidate => int.TryParse(draftName == null ? candidate.Parameters.GetValueOrDefault("NUM_MATCH")
                        : candidate.Parameters.FirstOrDefault(pair => string.Equals(pair.Key, "NUM_MATCH", StringComparison.OrdinalIgnoreCase)).Value,
                    NumberStyles.Integer, CultureInfo.InvariantCulture, out int count) && count >= 2)
                .Select(candidate => candidate.Name)
                .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
                .ToArray();
        }

        internal string GetRepeatMatchSourceError(VisionPipelineStep step) =>
            VisionPipelineMatchRepeat.GetSourceError(step, GetGeometryDraftEarlierSteps());

        internal string GetMultiMatchDraftSourceProblem(VisionPipelineStep step) =>
            GetMultiMatchDraftSourceProblem(step.InputLayer, step.Name,
                step.Parameters.GetValueOrDefault(VisionPipelineMultiMatchMeanService.SourceStepParameter));

        internal string GetMultiMatchDraftSourceProblem(string inputLayer, string draftName, string source)
        {
            string[] choices = GetCompatibleMultiMatchSourceSteps(inputLayer, draftName ?? string.Empty).ToArray();
            if (!string.IsNullOrWhiteSpace(source))
            {
                return choices.Contains(source.Trim(), StringComparer.OrdinalIgnoreCase) ? null
                    : OpenVisionLanguageService.T("Workbench.MultiMatchMean.DraftUnavailableSource");
            }
            return OpenVisionLanguageService.T(choices.Length == 0 ? "Workbench.MultiMatchMean.DraftNoSources" : "Workbench.MultiMatchMean.DraftSelectSource");
        }

        internal IEnumerable<string> GetCompatibleOverlayDraftSourceSteps(string inputLayer, string draftName) =>
            GetCompatibleDraftSources(GetGeometryDraftEarlierSteps(), inputLayer, draftName ?? string.Empty, allowDisplaySources: true)
                .Select(step => step.Name).Where(IsOverlayChecklistSourceName);

        internal string GetOverlayDraftSourceProblem(string inputLayer, string draftName, string sourceSteps)
        {
            string[] choices = GetCompatibleOverlayDraftSourceSteps(inputLayer, draftName).ToArray();
            if (string.IsNullOrWhiteSpace(sourceSteps))
            {
                return OpenVisionLanguageService.T(choices.Length == 0
                    ? "Workbench.OverlayMerge.DraftNoSources" : "Workbench.OverlayMerge.DraftSelectSources");
            }
            return TryGetOverlayChecklistSources(sourceSteps, out string[] selected) && selected.All(name => choices.Contains(name, StringComparer.OrdinalIgnoreCase))
                ? null : OpenVisionLanguageService.T("Workbench.OverlayMerge.DraftUnavailableSource");
        }

        internal static bool TryGetOverlayChecklistSources(string sourceSteps, out string[] selected)
        {
            selected = string.IsNullOrWhiteSpace(sourceSteps) ? Array.Empty<string>() : sourceSteps.Split(';');
            return selected.Length > 0 && selected.All(IsOverlayChecklistSourceName)
                && selected.Distinct(StringComparer.OrdinalIgnoreCase).Count() == selected.Length;
        }

        private static bool IsOverlayChecklistSourceName(string name) =>
            !string.IsNullOrWhiteSpace(name) && name == name.Trim() && name.IndexOfAny(overlaySourceDelimiters) < 0;

        private static readonly char[] overlaySourceDelimiters = { ';', ',', '|', '\r', '\n' };

        internal IEnumerable<string> GetCompatibleMaskLayers(string inputLayer)
        {
            if (string.IsNullOrWhiteSpace(inputLayer)) { return Array.Empty<string>(); }

            Dictionary<string, LayerWrite> layers = GetEarlierLayerWrites();
            return layers.ContainsKey(inputLayer) ? Array.Empty<string>() : layers.Values
                .Where(layer => layer.IsMask && string.Equals(layer.MaskOriginal, inputLayer, StringComparison.OrdinalIgnoreCase))
                .Select(layer => layer.Name)
                .OrderBy(name => name, StringComparer.OrdinalIgnoreCase);
        }

        internal string GetMaskSourceError(VisionPipelineStep step)
        {
            if (pipeline == null || step?.Enabled != true) { return null; }
            string maskLayer = VisionPipelineGrayMeasurement.GetMaskLayer(step);
            if (maskLayer == null) { return null; }

            Dictionary<string, LayerWrite> layers = GetEarlierLayerWrites();
            layers.TryGetValue(maskLayer, out LayerWrite mask);
            if (mask?.DisplayOnlyProducer != null)
                return Format("Workbench.Validate.DisplayOnlyInput", step.Name, maskLayer, mask.DisplayOnlyProducer);
            if (mask?.IsMask != true)
                return Format("Workbench.MaskStatistics.MissingProducer", step.Name, maskLayer);
            if (layers.ContainsKey(step.InputLayer ?? string.Empty))
                return Format("Workbench.MaskStatistics.OriginalSourceOnly", step.Name, step.InputLayer);
            return !string.IsNullOrWhiteSpace(mask.MaskOriginal) && string.Equals(mask.MaskOriginal, step.InputLayer, StringComparison.OrdinalIgnoreCase)
                ? null : Format("PropertyGrid.GrayRegionStatistics.MaskLayer.SourceMismatch", maskLayer, step.InputLayer);

            static string Format(string key, params object[] args) =>
                string.Format(CultureInfo.CurrentCulture, OpenVisionLanguageService.T(key), args);
        }

        private Dictionary<string, LayerWrite> GetEarlierLayerWrites()
        {
            var earlier = new VisionPipeline();
            foreach (VisionPipelineStep step in GetEarlierEnabledSteps())
                earlier.Steps.Add(VisionPipelineStepEditService.CopyStep(step));
            VisionPipelineNormalizer.NormalizeForRun(earlier);

            var layers = new Dictionary<string, LayerWrite>(StringComparer.OrdinalIgnoreCase);
            foreach (VisionPipelineStep step in earlier.Steps)
            {
                if (string.IsNullOrWhiteSpace(step.OutputLayer)) { continue; }
                layers.TryGetValue(step.InputLayer ?? string.Empty, out LayerWrite input);
                layers.TryGetValue(step.OutputLayer, out LayerWrite output);
                // An ordinary write cannot clear a display-only role, and only a mask can carry its original through another step.
                string displayOnlyProducer = step.InputDisplayOnly || step.OutputDisplayOnly
                    ? step.Name ?? string.Empty : output?.DisplayOnlyProducer;
                bool isMask = displayOnlyProducer == null && input?.DisplayOnlyProducer == null
                    && VisionPipelineGrayMeasurement.ProducesMask(step, input?.IsMask == true);
                string maskOriginal = input == null ? step.InputLayer : input.MaskOriginal;
                layers[step.OutputLayer] = new LayerWrite(step.OutputLayer, isMask, isMask ? maskOriginal : null, displayOnlyProducer);
            }
            return layers;
        }

        private sealed record LayerWrite(string Name, bool IsMask, string MaskOriginal, string DisplayOnlyProducer);

        private VisionPipelineStep[] GetEarlierEnabledSteps() =>
            pipeline?.Steps?.Take(currentStepIndex).Where(candidate => candidate?.Enabled == true).ToArray()
            ?? Array.Empty<VisionPipelineStep>();

        private static IEnumerable<VisionPipelineStep> GetUnambiguousSources(IEnumerable<VisionPipelineStep> earlier, string inputLayer) =>
            // An enabled duplicate makes a reference ambiguous even on another layer or with another tool type.
            earlier.Where(candidate => !string.IsNullOrWhiteSpace(candidate.Name))
                .GroupBy(candidate => candidate.Name, StringComparer.OrdinalIgnoreCase)
                .Where(group => group.Count() == 1)
                .Select(group => group.Single())
                .Where(candidate => string.Equals(candidate.InputLayer, inputLayer, StringComparison.OrdinalIgnoreCase));
    }
}
