using OpenVisionLab.Vision2D.Pipeline;
using OpenVisionLab.ViewModels;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Linq;
using System.Windows.Input;

namespace OpenVisionLab
{
    public sealed partial class OpenVisionWorkbenchPipelineViewModel
    {
        public WorkbenchEditHistoryViewModel EditHistory { get; }
        public ICommand DisconnectRouteCommand { get; }

        private OpenVisionRouteChoice MainRoute => previewIndex < 0
            || VisionPipelineStepLinks.Same(PreviewDetail.Input, VisionRecipeRunner.DefaultInputLayer)
            ? null : InputRoutes.FirstOrDefault(route => route.Field == "Input" && route.Available &&
                VisionPipelineStepLinks.Same(route.Layer, VisionRecipeRunner.DefaultInputLayer));

        internal IReadOnlyList<OpenVisionRouteChoice> GetStepLinkChoices(int source, int target, long revision)
        {
            if (!CanEdit || renaming || revision != recipeRevision || source < 0 || source >= target || target >= pipeline.Steps.Count
                || pipeline.Steps[source]?.Enabled != true || pipeline.Steps[target]?.Enabled != true)
                return Array.Empty<OpenVisionRouteChoice>();

            var copy = CopyWorkingPipeline();
            if (validation.Success) VisionPipelineNormalizer.NormalizeForRun(copy);
            return OpenVisionWorkbenchRoutes.Inputs(copy, target, GetAvailableInputChannels)
                .Where(route => route.SourceIndex == source).ToArray();
        }

        internal bool ReviewStepLink(int source, int target, long revision, OpenVisionRouteChoice choice = null)
        {
            var candidate = FindStepLinkChoice(GetStepLinkChoices(source, target, revision), source, choice);
            if (candidate == null) return false;

            ShowPreview(target);
            if (!CanEdit || revision != recipeRevision || previewIndex != target) return false;
            // The existing Apply command requires the current preview's candidate instance.
            var current = FindStepLinkChoice(InputRoutes, source, candidate);
            if (current == null) return false;

            var draft = GetStep(target);
            if (current.Field == "Input" && VisionPipelineStepLinks.Same(PreviewDetail.Input, current.Layer)) return false;
            var original = SerializeStep(draft);
            OpenVisionWorkbenchRoutes.Apply(draft, current);
            if (original.SequenceEqual(SerializeStep(draft))) return false;
            var check = VisionPipelineStepEditService.Replace(pipeline, target, draft, SourceLayers());
            routeError = !string.IsNullOrEmpty(check.Error) ? check.Error : check.Validation?.Errors.FirstOrDefault() ?? string.Empty;
            if (routeError.Length != 0)
            {
                OnPropertyChanged(nameof(RouteError));
                return false;
            }
            if (current.Field == "Input")
            {
                ReviewRoute(current);
                return HasRouteReview;
            }

            string key = "SourceStep" + current.Field;
            string priorSource = VisionPipelineStepLinks.Read(pipeline.Steps[target], key);
            string priorFeature = VisionPipelineStepLinks.Read(pipeline.Steps[target], "SourceFeature" + current.Field);
            string prior = priorSource.Length == 0 || priorFeature.Length == 0
                ? this["Workbench.Flow.None"] : priorSource + "/" + priorFeature;
            VisionPipelineNormalizer.NormalizeForRun(check.Pipeline);
            string impact = OpenVisionWorkbenchRoutes.DescribeImpact(check.Pipeline.Steps, target);
            reviewedRoute = current;
            reviewedRouteRevision = revision;
            ProposedInputRoute = string.Format(CultureInfo.CurrentCulture, this["Workbench.Edit.InputChange"],
                draft.Name + " · " + current.Field, prior, current.Reference);
            ProposedRouteImpact = string.IsNullOrWhiteSpace(impact) ? this["Workbench.Edit.NoFollowers"] : impact;
            OnPropertyChanged(nameof(ProposedInputRoute));
            OnPropertyChanged(nameof(ProposedRouteImpact));
            OnPropertyChanged(nameof(HasRouteReview));
            return true;
        }

        private static OpenVisionRouteChoice FindStepLinkChoice(IEnumerable<OpenVisionRouteChoice> routes, int source,
            OpenVisionRouteChoice choice)
        {
            var matches = routes.Where(route => route.Available && route.SourceIndex == source
                && (choice == null || (choice.Available && choice.Index == route.Index && choice.SourceIndex == source
                    && choice.Field == route.Field && VisionPipelineStepLinks.Same(choice.Layer, route.Layer)
                    && VisionPipelineStepLinks.Same(choice.Reference, route.Reference)))).Take(2).ToArray();
            return matches.Length == 1 ? matches[0] : null;
        }

        internal bool CanRewireDrop(int index, VisionPipelineStep inserted)
        {
            if (index <= 0 || index >= pipeline.Steps.Count || inserted?.Enabled != true
                || string.IsNullOrWhiteSpace(inserted.OutputLayer)
                || inserted.InputDisplayOnly || inserted.OutputDisplayOnly) return false;
            var next = pipeline.Steps[index];
            if (next?.Enabled != true || next.InputDisplayOnly || next.OutputDisplayOnly
                || VisionPipelineMatchRepeat.IsEnabled(next)
                || VisionPipelineGeometryMeasureService.IsGeometryMeasure(next.ToolType)
                || VisionPipelineLineFixtureService.IsLineFixture(next.ToolType)) return false;
            var previous = pipeline.Steps[index - 1];
            if (previous?.Enabled != true || !OpenVisionWorkbenchRoutes.IsInPlaceImageTool(inserted)) return false;

            var normalized = CopyWorkingPipeline();
            VisionPipelineNormalizer.NormalizeLikelySequentialLinks(normalized);
            string previousOutput = previous.OutputLayer;
            string priorInput = normalized.Steps[index].InputLayer;
            if (string.IsNullOrWhiteSpace(previousOutput) || !VisionPipelineStepLinks.Same(priorInput, previousOutput)
                || !VisionPipelineStepLinks.Same(ResolveEffectiveInput(inserted, index), priorInput)) return false;

            int? channels = GetAvailableInputChannels(priorInput, index);
            return OpenVisionWorkbenchRoutes.Reject(previous, inserted.ToolType, channels).Length == 0
                && OpenVisionWorkbenchRoutes.Reject(inserted, next.ToolType, channels, inputChannels: true).Length == 0;
        }

        private VisionPipelineStepEditResult PrepareDropInsertion(VisionPipelineStepEditResult edit, int index,
            VisionPipelineStep inserted, bool rewire)
        {
            var draft = edit.Pipeline;
            if (rewire && !CanRewireDrop(index, inserted))
                return new VisionPipelineStepEditResult(draft, edit.Validation, index, index, this["Workbench.Edit.DropRewireUnavailable"]);

            if (rewire)
            {
                OpenVisionWorkbenchRoutes.Apply(draft.Steps[index + 1], new OpenVisionRouteChoice
                {
                    Field = "Input",
                    Layer = draft.Steps[index].OutputLayer
                });
            }
            else
            {
                var before = CopyWorkingPipeline();
                VisionPipelineNormalizer.NormalizeLikelySequentialLinks(before);
                var after = VisionPipelineStepEditService.Copy(draft);
                VisionPipelineNormalizer.NormalizeLikelySequentialLinks(after);
                for (int i = index; i < before.Steps.Count; i++)
                {
                    var original = before.Steps[i];
                    if (original?.Enabled != true || VisionPipelineStepLinks.Same(original.InputLayer, after.Steps[i + 1].InputLayer))
                        continue;
                    OpenVisionWorkbenchRoutes.Apply(draft.Steps[i + 1], new OpenVisionRouteChoice
                    {
                        Field = "Input",
                        Layer = original.InputLayer
                    });
                }
            }

            return new VisionPipelineStepEditResult(draft, VisionPipelineStepEditService.Validate(draft, SourceLayers()), index, index);
        }

        internal string EditCheckpointScope => string.IsNullOrWhiteSpace(recipeName) || string.IsNullOrWhiteSpace(pipelineName)
            ? null : Path.GetFullPath(RecipeWorkspaceService.ResolveVisionPipelinePath(recipeName, pipelineName));

        internal string EditCheckpointBaseline => Convert.ToHexString(SHA256.HashData(savedXml));

        internal bool IsEditCheckpointBaseCurrent(string scope)
        {
            return scope != null && string.Equals(scope, EditCheckpointScope, StringComparison.OrdinalIgnoreCase)
                && VisionPipelineStorage.TryLoadFromFile(scope, out var saved, out _)
                && savedXml.SequenceEqual(VisionPipelineExecutionPlan.SerializePipeline(saved));
        }

        internal string RestoreStoredEditCheckpoint(VisionPipeline restored)
        {
            var validation = VisionPipelineStepEditService.Validate(restored, SourceLayers());
            if (!validation.Success && restored.Steps.Count != 0) return validation.Errors[0];
            if (VisionPipelineExecutionPlan.SerializePipeline(pipeline).SequenceEqual(VisionPipelineExecutionPlan.SerializePipeline(restored)))
                return this["Workbench.Edit.NoChanges"];

            Edit(new VisionPipelineStepEditResult(restored, validation, 0, restored.Steps.Count == 0 ? -1 : 0),
                restored.Steps.Select(_ => Guid.NewGuid()).ToArray());
            return string.Empty;
        }

        internal IEnumerable<WorkbenchEditCheckpoint> BuildEditHistory()
        {
            var current = (Pipeline: pipeline, StepIds: stepIds.ToArray());
            int number = 0;
            foreach (var checkpoint in undo)
            {
                yield return new WorkbenchEditCheckpoint(checkpoint.Pipeline, ++number, false,
                    checkpoint.Pipeline, checkpoint.StepIds, current.Pipeline, current.StepIds);
                current = (checkpoint.Pipeline, checkpoint.StepIds);
            }
            current = (pipeline, stepIds.ToArray());
            number = 0;
            foreach (var checkpoint in redo)
            {
                yield return new WorkbenchEditCheckpoint(checkpoint.Pipeline, ++number, true,
                    current.Pipeline, current.StepIds, checkpoint.Pipeline, checkpoint.StepIds);
                current = (checkpoint.Pipeline, checkpoint.StepIds);
            }
        }

        internal void RestoreEditCheckpoint(WorkbenchEditCheckpoint checkpoint)
        {
            if (!CanEdit || checkpoint == null || !TryCommitPendingToolEdits()) return;
            var source = checkpoint.IsRedo ? redo : undo;
            if (ReferenceEquals(source.Skip(checkpoint.Distance - 1).FirstOrDefault().Pipeline, checkpoint.Pipeline))
                Restore(source, checkpoint.IsRedo ? undo : redo, checkpoint.Distance);
        }

        internal string[] BatchParameterKeys(int[] selection)
        {
            if (selection.Length < 2 || selection.Any(i => i < 0 || i >= pipeline.Steps.Count)) return Array.Empty<string>();
            var steps = selection.Select(i => pipeline.Steps[i]).ToArray();
            string tool = VisionPipelineNormalizer.NormalizeToolType(steps[0].ToolType);
            if (steps.Any(step => VisionPipelineNormalizer.NormalizeToolType(step.ToolType) != tool)) return Array.Empty<string>();
            return steps[0].Parameters.Keys.Where(key =>
                    !VisionPipelineRunCondition.IsKey(key) && !VisionPipelineFeatureRoi.IsKey(key) && !VisionPipelineParameterLinks.IsKey(key)
                    && !VisionPipelineStepLinks.Same(key, VisionPipelineNormalizer.AllowBranchInputParameter)
                    && VisionPipelineStepParameterSchema.TryGetParameterType(key, out Type type)
                    && (type.IsEnum || type == typeof(int) || type == typeof(double) || type == typeof(bool))
                    && steps.All(step => ParameterKey(step, key) != null))
                .OrderBy(key => key, StringComparer.OrdinalIgnoreCase).ToArray();
        }

        internal string ApplyBatchParameter(int[] selection, string key, string value)
        {
            if (!CanEdit || !TryCommitPendingToolEdits()
                || !BatchParameterKeys(selection).Contains(key, StringComparer.OrdinalIgnoreCase)) return this["Workbench.Edit.BatchSelect"];

            var draft = CopyWorkingPipeline();
            bool changed = false;
            foreach (int index in selection)
            {
                var step = draft.Steps[index];
                string actualKey = ParameterKey(step, key);
                if (!VisionPipelineStepParameterSchema.TryValidateValue(actualKey, value, out string error,
                    pinArrayGap: VisionPipelineNormalizer.NormalizeToolType(step.ToolType) == "pinarraygap"))
                    return error;
                if (VisionPipelineNormalizer.NormalizeToolType(step.ToolType) == "threshold"
                    && VisionPipelineStepLinks.Same(actualKey, "Threshold")
                    && double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double threshold)
                    && threshold != ThresholdToolViewModel.NormalizeBasicThreshold(threshold))
                    return this["Workbench.Edit.BatchThresholdRange"];
                if (step.Parameters[actualKey] == value) continue;
                step.Parameters[actualKey] = value;
                if (!step.Enabled)
                {
                    var settingsCheck = new VisionPipelineValidationResult();
                    VisionPipelineValidator.ValidateParameters(settingsCheck, $"{index + 1:00} {step.Name}",
                        VisionPipelineRunCondition.ToolSettings(step));
                    if (settingsCheck.Errors.Count > 0) return settingsCheck.Errors[0];
                }
                changed = true;
            }
            if (!changed) return this["Workbench.Edit.NoChanges"];
            var validation = VisionPipelineStepEditService.Validate(draft, SourceLayers());
            if (!validation.Success) return validation.Errors[0];
            Edit(new VisionPipelineStepEditResult(draft, validation, selection.Min(), selectedIndex));
            return string.Empty;
        }

        private static string ParameterKey(VisionPipelineStep step, string key) =>
            step.Parameters.Keys.FirstOrDefault(candidate => VisionPipelineStepLinks.Same(candidate, key));
    }
}
