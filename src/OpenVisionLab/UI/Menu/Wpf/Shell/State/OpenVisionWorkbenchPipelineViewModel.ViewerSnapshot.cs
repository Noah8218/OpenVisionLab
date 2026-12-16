using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenVisionLab
{
    public sealed partial class OpenVisionWorkbenchPipelineViewModel
    {
        internal string ViewerStepStorageKey(int index)
        {
            if (index < 0 || index >= pipeline.Steps.Count) return null;
            var step = pipeline.Steps[index];
            return step.Name + "\n" + VisionPipelineNormalizer.NormalizeToolType(step.ToolType);
        }

        internal string ApplyViewerSnapshot(IReadOnlyDictionary<Guid, WorkbenchViewerStepSettings> parameters)
        {
            string unavailable = this["Workbench.Command.ContextUnavailable"];
            if (!CanEdit || renaming || parameters.Count == 0 || CanCommitToolEdits?.Invoke() == false) return unavailable;
            var draft = CopyWorkingPipeline();
            int first = draft.Steps.Count;
            foreach (var entry in parameters)
            {
                int index = stepIds.IndexOf(entry.Key);
                if (index < 0 || index >= draft.Steps.Count) return unavailable;
                var step = draft.Steps[index];
                if (VisionPipelineNormalizer.NormalizeToolType(step.ToolType) != entry.Value.ToolType)
                    return this["Workbench.Pane.Inspect.SnapshotToolChanged"];
                var target = step.Parameters;
                var saved = entry.Value.Parameters;
                if (target.Count == saved.Count && target.All(pair =>
                    saved.TryGetValue(pair.Key, out string value) && pair.Value == value)) continue;
                target.Clear();
                foreach (var parameter in saved) target.Add(parameter.Key, parameter.Value);
                first = Math.Min(first, index);
            }
            if (first == draft.Steps.Count) return string.Empty;
            var validation = VisionPipelineStepEditService.Validate(draft, SourceLayers());
            if (!validation.Success) return validation.FormatErrors();
            Edit(new VisionPipelineStepEditResult(draft, validation, first, selectedIndex));
            return string.Empty;
        }
    }
}
