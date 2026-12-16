using OpenVisionLab.Vision2D.Pipeline;
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenVisionLab
{
    internal sealed class VisionPipelineNormalizationChange
    {
        public int StepIndex { get; set; }
        public VisionPipelineStep Step { get; set; }
        public string Kind { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        public List<VisionPipelineNormalizationPropertyChange> Properties { get; set; } = new List<VisionPipelineNormalizationPropertyChange>();
    }

    internal sealed class VisionPipelineNormalizationPropertyChange
    {
        public string PropertyName { get; set; } = string.Empty;
        public string OriginalValue { get; set; } = string.Empty;
        public string EffectiveValue { get; set; } = string.Empty;
    }

    internal static class VisionPipelineNormalizer
    {
        public const string AllowBranchInputParameter = "ALLOW_BRANCH_INPUT";
        internal const string AllowBranchInputAlias = "AllowBranchInput";

        public static IReadOnlyList<VisionPipelineNormalizationChange> NormalizeForRun(VisionPipeline pipeline)
        {
            IReadOnlyList<VisionPipelineNormalizationChange> linkChanges = NormalizeLikelySequentialLinks(pipeline);
            IReadOnlyList<VisionPipelineNormalizationChange> preprocessingChanges = NormalizeChainedInspectionPreprocessing(pipeline);
            return linkChanges
                .Concat(preprocessingChanges)
                .OrderBy(change => change.StepIndex)
                .ToList();
        }

        public static IReadOnlyList<VisionPipelineNormalizationChange> NormalizeChainedInspectionPreprocessing(VisionPipeline pipeline)
        {
            List<VisionPipelineNormalizationChange> changes = new List<VisionPipelineNormalizationChange>();
            if (pipeline?.Steps == null || pipeline.Steps.Count == 0)
            {
                return changes;
            }

            for (int i = 0; i < pipeline.Steps.Count; i++)
            {
                VisionPipelineNormalizationChange change = NormalizeChainedInspectionPreprocessing(pipeline, pipeline.Steps[i], i);
                if (change != null)
                {
                    changes.Add(change);
                }
            }

            return changes;
        }

        public static IReadOnlyList<VisionPipelineNormalizationChange> NormalizeLikelySequentialLinks(VisionPipeline pipeline)
        {
            List<VisionPipelineNormalizationChange> changes = new List<VisionPipelineNormalizationChange>();
            if (pipeline?.Steps == null || pipeline.Steps.Count == 0)
            {
                return changes;
            }

            for (int i = 1; i < pipeline.Steps.Count; i++)
            {
                VisionPipelineNormalizationChange change = NormalizeLikelySequentialLink(pipeline, pipeline.Steps[i], i);
                if (change != null)
                {
                    changes.Add(change);
                }
            }

            return changes;
        }

        public static VisionPipelineNormalizationChange NormalizeLikelySequentialLink(
            VisionPipeline pipeline,
            VisionPipelineStep step,
            int stepIndex)
        {
            if (pipeline == null
                || step == null
                || !step.Enabled
                || string.IsNullOrWhiteSpace(step.InputLayer)
                || IsBranchInputAllowed(step)
                || VisionPipelineMatchRepeat.IsEnabled(step)
                || VisionPipelineContourRefinement.GetSourceLayer(step) != null
                || !IsPrimarySourceLayer(step.InputLayer)
                || !TryGetPreviousEnabledStep(pipeline, stepIndex, out VisionPipelineStep previousStep)
                || string.IsNullOrWhiteSpace(previousStep?.OutputLayer))
            {
                return null;
            }

            string currentTool = NormalizeToolType(step.ToolType);
            if (!IsPreprocessingTool(previousStep) || !IsInspectionTool(currentTool))
            {
                return null;
            }

            string previousOutput = previousStep.OutputLayer.Trim();
            if (string.Equals(step.InputLayer.Trim(), previousOutput, StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            string oldInput = step.InputLayer.Trim();
            step.InputLayer = previousOutput;
            return new VisionPipelineNormalizationChange
            {
                StepIndex = stepIndex,
                Step = step,
                Kind = "CHAIN_LINK",
                Message = $"CHAIN LINK | {step.Name} | Input {oldInput} -> {previousOutput}. Previous preprocessing output is used as this inspection input.",
                Properties = new List<VisionPipelineNormalizationPropertyChange>
                {
                    new VisionPipelineNormalizationPropertyChange
                    {
                        PropertyName = "InputLayer",
                        OriginalValue = oldInput,
                        EffectiveValue = previousOutput
                    }
                }
            };
        }

        public static VisionPipelineNormalizationChange NormalizeChainedInspectionPreprocessing(
            VisionPipeline pipeline,
            VisionPipelineStep step,
            int stepIndex)
        {
            if (pipeline == null
                || step == null
                || !IsLinkedToPreviousEnabledOutput(pipeline, stepIndex, step.InputLayer)
                || !IsProcessedChainInput(pipeline, stepIndex, step.InputLayer))
            {
                return null;
            }

            string toolType = NormalizeToolType(step.ToolType);
            if (!IsOpenCvInspectionToolWithInternalThreshold(toolType))
            {
                return null;
            }

            List<VisionPipelineNormalizationPropertyChange> propertyChanges = new List<VisionPipelineNormalizationPropertyChange>();
            bool changed = false;
            changed |= SetParameterIfDifferent(step, "USE_THRESHOLD", "false", propertyChanges);
            changed |= SetParameterIfDifferent(step, "USE_ADAPTIVE_THRESHOLD", "false", propertyChanges);
            changed |= SetParameterIfDifferent(step, "USE_BITWISENOT", "false", propertyChanges);

            if (!changed)
            {
                return null;
            }

            return new VisionPipelineNormalizationChange
            {
                StepIndex = stepIndex,
                Step = step,
                Kind = "CHAIN_PREPROCESSING",
                Message = $"CHAIN AUTO | {step.Name} | Chained input uses a processed layer, so internal threshold/adaptive/invert preprocessing was disabled.",
                Properties = propertyChanges
            };
        }

        public static bool IsLinkedToPreviousEnabledOutput(VisionPipeline pipeline, int stepIndex, string inputLayer)
        {
            return TryGetPreviousEnabledOutput(pipeline, stepIndex, out string previousOutput)
                && !string.IsNullOrWhiteSpace(inputLayer)
                && string.Equals(inputLayer.Trim(), previousOutput, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>입력 레이어가 이진화·필터 같은 전처리 단계가 만든 영상인지 판단합니다.</summary>
        /// <remarks>
        /// 블롭·평균 밝기·매칭 같은 검출 툴은 결과 이미지로 입력 사본을 내보내므로, 그 출력은 처리된 영상이 아니라 검출 툴이 받은 영상입니다.
        /// 그래서 입력을 그대로 넘기는 단계를 거슬러 올라가 그 영상을 실제로 만든 단계를 찾고, 원본 레이어에 이르면 처리되지 않은 영상으로 봅니다.
        /// 이 구분 없이 블롭 → 컨투어의 컨투어 이진화를 끄면 회색조 원본에서 윤곽을 찾아 이미지 전체가 객체 1개가 됩니다.
        /// </remarks>
        public static bool IsProcessedChainInput(VisionPipeline pipeline, int stepIndex, string inputLayer)
        {
            string layer = inputLayer?.Trim() ?? string.Empty;
            int beforeIndex = stepIndex;
            while (TryFindLatestEnabledProducer(pipeline, beforeIndex, layer, out int producerIndex, out VisionPipelineStep producer))
            {
                if (!PassesInputThrough(producer))
                {
                    return true;
                }

                layer = producer.InputLayer?.Trim() ?? string.Empty;
                beforeIndex = producerIndex;
            }

            return false;
        }

        // SDK 검출 툴은 결과 이미지로 입력 사본을 돌려줍니다(BlobTool·MatchingTool·SiftTool·LineGaugeTool·MeanTool은 결과 이미지를 바꾸지 않고,
        // ContourTool·EdgeBasedTemplateMatchingTool·CornerTool은 입력 사본으로 바꿈). 앱 측정 툴(LineDistance, LineIntersection 등)은
        // 결과를 그린 이미지를 출력하므로 여기에 넣지 않습니다.
        private static readonly HashSet<string> PassThroughToolTypes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "blob", "contour", "matching", "templatematching", "edgebasedmatching", "edgebasedtemplatematching", "edgetemplatematching",
            "featurematching", "feature", "sift", "line", "linegauge", "mean", "corner", "qrcode"
        };

        /// <summary>출력 레이어가 입력 이미지 사본인 툴인지 확인합니다. <paramref name="step"/>은 <see cref="NormalizeToolType"/> 결과입니다.</summary>
        public static bool PassesInputThrough(VisionPipelineStep step) =>
            PassThroughToolTypes.Contains(NormalizeToolType(step?.ToolType)) && !IsBlobMaskOutput(step);

        private static bool TryFindLatestEnabledProducer(
            VisionPipeline pipeline,
            int beforeIndex,
            string layer,
            out int producerIndex,
            out VisionPipelineStep producer)
        {
            producerIndex = -1;
            producer = null;
            if (pipeline?.Steps == null || string.IsNullOrEmpty(layer))
            {
                return false;
            }

            for (int i = Math.Min(beforeIndex, pipeline.Steps.Count) - 1; i >= 0; i--)
            {
                VisionPipelineStep candidate = pipeline.Steps[i];
                if (candidate != null
                    && candidate.Enabled
                    && string.Equals(candidate.OutputLayer?.Trim(), layer, StringComparison.OrdinalIgnoreCase))
                {
                    producerIndex = i;
                    producer = candidate;
                    return true;
                }
            }

            return false;
        }

        public static bool TryGetPreviousEnabledOutput(VisionPipeline pipeline, int stepIndex, out string previousOutput)
        {
            previousOutput = string.Empty;
            if (!TryGetPreviousEnabledStep(pipeline, stepIndex, out VisionPipelineStep previousStep))
            {
                return false;
            }

            previousOutput = previousStep.OutputLayer.Trim();
            return true;
        }

        public static bool TryGetPreviousEnabledStep(VisionPipeline pipeline, int stepIndex, out VisionPipelineStep previousStep)
        {
            previousStep = null;
            if (pipeline?.Steps == null || stepIndex <= 0)
            {
                return false;
            }

            for (int i = stepIndex - 1; i >= 0; i--)
            {
                VisionPipelineStep candidate = pipeline.Steps[i];
                if (candidate == null || !candidate.Enabled || string.IsNullOrWhiteSpace(candidate.OutputLayer))
                {
                    continue;
                }

                previousStep = candidate;
                return true;
            }

            return false;
        }

        public static bool HasInternalPreprocessingEnabled(VisionPipelineStep step)
        {
            // 키가 없을 때의 값은 실행에 쓰는 속성 생성자 기본값과 같아야 한다. 이 판단을 쓰는 툴
            // (블롭·컨투어·라인 계열·형상 매칭·평균 밝기)은 모두 이진화가 꺼진 상태로 만들어진다.
            return GetBool(step, "USE_THRESHOLD", defaultValue: false)
                || GetBool(step, "USE_ADAPTIVE_THRESHOLD", defaultValue: false)
                || GetBool(step, "USE_BITWISENOT", defaultValue: false);
        }

        internal static bool IsBranchInputParameter(string key) =>
            string.Equals(key, AllowBranchInputParameter, StringComparison.OrdinalIgnoreCase)
            || string.Equals(key, AllowBranchInputAlias, StringComparison.OrdinalIgnoreCase);

        public static bool IsBranchInputAllowed(VisionPipelineStep step)
        {
            return step != null && step.Parameters.Any(parameter =>
                IsBranchInputParameter(parameter.Key) && bool.TryParse(parameter.Value, out bool allowed) && allowed);
        }

        public static bool IsOpenCvInspectionToolWithInternalThreshold(string normalizedToolType)
        {
            switch (normalizedToolType)
            {
                case "blob":
                case "contour":
                case "line":
                case "linegauge":
                case "linedistance":
                case "linedistancegauge":
                case "lineintersection":
                case "lineintersectiongauge":
                case "edgebasedmatching":
                case "edgebasedtemplatematching":
                case "edgetemplatematching":
                case "mean":
                    return true;
                default:
                    return false;
            }
        }

        internal static bool IsBlobMaskOutput(VisionPipelineStep step) =>
            NormalizeToolType(step?.ToolType) == "blob"
            && VisionPipelineStepParameterSchema.IsBlobOutputMaskEnabled(step.Parameters);

        public static bool IsPreprocessingTool(VisionPipelineStep step)
        {
            if (IsBlobMaskOutput(step)) return true;
            switch (NormalizeToolType(step?.ToolType))
            {
                case "threshold":
                case "morphology":
                case "filter":
                case "edgedetection":
                case "edge":
                case "hsv":
                case "hsvmask":
                case "hsvrange":
                case "labcolorrange":
                case "localspotrange":
                case "colorhsv":
                case "colormask":
                case "arithmetic":
                case "affine":
                case "affinematrix":
                case "affinetransform":
                    return true;
                default:
                    return false;
            }
        }

        public static bool IsInspectionTool(string normalizedToolType)
        {
            switch (normalizedToolType)
            {
                case "blob":
                case "contour":
                case "line":
                case "linegauge":
                case "linedistance":
                case "linedistancegauge":
                case "pinarraygap":
                case "adjacentpingap":
                case "curvebandprofile":
                case "darkbandcurve":
                case "outercornerintersection":
                case "brightobjectcorner":
                case "circlegauge":
                case "geometrymeasure":
                case "geometricmeasurement":
                case "linefixture":
                case "dualedgefixture":
                case "edgebasedmatching":
                case "edgebasedtemplatematching":
                case "edgetemplatematching":
                case "mean":
                    return true;
                default:
                    return false;
            }
        }

        private static bool IsPrimarySourceLayer(string inputLayer)
        {
            return string.Equals(inputLayer?.Trim(), "Main", StringComparison.OrdinalIgnoreCase);
        }

        public static string NormalizeToolType(string toolType)
        {
            string value = (toolType ?? string.Empty).Trim();
            if (value.EndsWith("Tool", StringComparison.OrdinalIgnoreCase))
            {
                value = value.Substring(0, value.Length - 4);
            }

            string normalized = value.Replace(" ", string.Empty).Replace("_", string.Empty).ToLowerInvariant();
            // The Vision2D descriptor keeps this spelling for older saved recipes.
            return normalized == "lineguage" ? "linegauge" : normalized;
        }

        private static bool SetParameterIfDifferent(
            VisionPipelineStep step,
            string key,
            string value,
            ICollection<VisionPipelineNormalizationPropertyChange> changes)
        {
            if (step == null || string.IsNullOrWhiteSpace(key))
            {
                return false;
            }

            step.Parameters.TryGetValue(key, out string currentValue);
            if (string.Equals(currentValue, value, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            step.Parameters[key] = value;
            changes?.Add(new VisionPipelineNormalizationPropertyChange
            {
                PropertyName = key,
                OriginalValue = currentValue ?? string.Empty,
                EffectiveValue = value
            });
            return true;
        }

        private static bool GetBool(VisionPipelineStep step, string key, bool defaultValue)
        {
            if (step == null || string.IsNullOrWhiteSpace(key))
            {
                return defaultValue;
            }

            return step.Parameters.TryGetValue(key, out string text)
                && bool.TryParse(text, out bool value)
                    ? value
                    : defaultValue;
        }
    }
}
