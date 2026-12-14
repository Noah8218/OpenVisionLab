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

        public VisionPipelinePropertyContext(VisionPipeline pipeline, int currentStepIndex)
        {
            this.pipeline = pipeline;
            this.currentStepIndex = Math.Max(0, currentStepIndex);
        }

        public IEnumerable<string> GetCompatibleGeometryFeatureReferences(
            string inputLayer,
            GeometryMeasurementMode mode,
            bool sourceA,
            bool lineFixture = false)
        {
            VisionPipelineStep[] earlier = GetEarlierEnabledSteps();
            IEnumerable<VisionPipelineStep> sources = GetUnambiguousSources(earlier, inputLayer);
            if (lineFixture)
            {
                sources = sources.Where(VisionPipelineLineFixtureService.IsSupportedSource);
            }
            if (lineFixture || VisionPipelineGeometryMeasureService.UsesObservedGeometry(mode))
            {
                sources = sources.Where(source => VisionPipelineLineFixtureService.FindSourceFrameOverwrite(source, earlier, inputLayer) == null);
            }
            return VisionPipelineStepPropertyMapper.GetCompatibleGeometryFeatureReferences(sources, mode, sourceA);
        }

        public IEnumerable<string> GetCompatiblePointFeatureReferences()
        {
            return VisionPipelineStepPropertyMapper.GetCompatiblePointFeatureReferences(
                pipeline,
                currentStepIndex);
        }

        internal IEnumerable<string> GetCompatiblePointFixtureSourceReferences(string inputLayer)
        {
            VisionPipelineStep[] earlier = GetEarlierEnabledSteps();
            var sources = GetUnambiguousSources(earlier, inputLayer)
                .Where(source => source.Name == source.Name.Trim() && !source.Name.Contains('/') && !source.Name.Contains(';')
                    && VisionPipelineLineFixtureService.FindSourceFrameOverwrite(source, earlier, inputLayer) == null);
            return VisionPipelineStepPropertyMapper.GetCompatibleGeometryFeatureReferences(
                sources, GeometryMeasurementMode.PointPointDistance, true);
        }

        internal string GetImportedSourceError(VisionPipelineStep step)
        {
            VisionPipelineStep[] earlier = GetEarlierEnabledSteps();
            string error = VisionPipelineValidator.GetImportedSourceError(step, earlier, currentStepIndex);
            if (error != null || step?.Enabled != true
                || !VisionPipelineGeometryMeasureService.IsGeometryMeasure(step.ToolType)
                || !step.Parameters.TryGetValue(VisionPipelineGeometryMeasureService.ModeParameter, out string value)
                || !Enum.TryParse(value, true, out GeometryMeasurementMode mode)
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

        public IEnumerable<string> GetCompatibleMultiMatchSourceSteps(string inputLayer)
        {
            return GetUnambiguousSources(GetEarlierEnabledSteps(), inputLayer)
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
                .Where(candidate => candidate.Parameters != null
                    && candidate.Parameters.TryGetValue("NUM_MATCH", out string value)
                    && int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int count)
                    && count >= 2)
                .Select(candidate => candidate.Name)
                .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
                .ToArray();
        }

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
