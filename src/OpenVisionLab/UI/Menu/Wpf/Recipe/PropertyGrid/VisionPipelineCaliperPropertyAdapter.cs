using OpenVisionLab.Vision2D.Pipeline;
using OpenVisionLab.Vision2D.Property;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Windows.Controls.WpfPropertyGrid;

namespace OpenVisionLab
{
    // Keep authored strings until Apply. An omitted SDK default must stay omitted after a no-op edit.
    [CategoryOrder("CaliperCandidates", 0)]
    [CategoryOrder("CaliperSection", 1)]
    [CategoryOrder("CaliperInput", 2)]
    [CategoryOrder("CaliperScan", 3)]
    [CategoryOrder("CaliperLeft", 4)]
    [CategoryOrder("CaliperRight", 5)]
    internal abstract class VisionPipelineCaliperPropertyAdapter
    {
        protected static readonly RotatedCaliperToolProperty Defaults = new RotatedCaliperToolProperty();
        private readonly VisionPipelineStep draft;

        private VisionPipelineCaliperPropertyAdapter(VisionPipelineStep source)
        {
            draft = VisionPipelineStepEditService.CopyStep(source);
        }

        [Category("CaliperInput"), PropertyOrder(0)]
        public bool CaliperGray
        {
            get => Flag(VisionPipelineGrayMeasurement.ConvertColorToGray);
            set => Set(VisionPipelineGrayMeasurement.ConvertColorToGray, value.ToString());
        }

        [Category("CaliperInput"), PropertyOrder(1)]
        public bool CaliperDiagnostics
        {
            get => Flag("UseDiagnosticOverlays");
            set => Set("UseDiagnosticOverlays", value.ToString());
        }

        [Category("CaliperInput"), PropertyOrder(2)]
        public bool CaliperFixture
        {
            get => Flag(VisionPipelineFixtureFrameService.ConsumeParameter);
            set => Set(VisionPipelineFixtureFrameService.ConsumeParameter, value.ToString());
        }

        [Category("CaliperInput"), PropertyOrder(3)]
        public string CaliperFrame
        {
            get => Get(VisionPipelineFixtureFrameService.FrameNameParameter);
            set => Set(VisionPipelineFixtureFrameService.FrameNameParameter, value);
        }

        [Category("CaliperInput"), PropertyOrder(4)]
        public bool CaliperBranch
        {
            get => Flag(VisionPipelineNormalizer.AllowBranchInputParameter);
            set => Set(VisionPipelineNormalizer.AllowBranchInputParameter, value.ToString());
        }

        internal static bool Supports(string toolType) =>
            VisionPipelineNormalizer.NormalizeToolType(toolType) is "rotatedcaliper" or "caliperedgepair";

        internal static VisionPipelineCaliperPropertyAdapter Create(VisionPipelineStep step) =>
            VisionPipelineNormalizer.NormalizeToolType(step.ToolType) == "caliperedgepair" ? new Pair(step) : new Single(step);

        internal VisionPipelineStep Capture() => VisionPipelineStepEditService.CopyStep(draft);

        internal static string ValidateForSave(VisionPipeline pipeline, VisionPipeline original)
        {
            bool usesFixture = false;
            foreach (VisionPipelineStep step in pipeline.Steps)
            {
                if (step == null || !Supports(step.ToolType)) { continue; }
                // The SDK enum reader also accepts numeric aliases and comma-separated values.
                // Preserve legacy XML on an unrelated save but accept only a named mode from this editor.
                if (VisionPipelineNormalizer.NormalizeToolType(step.ToolType) == "rotatedcaliper")
                {
                    string selection = step.Parameters.FirstOrDefault(p => string.Equals(p.Key, "Selection", StringComparison.OrdinalIgnoreCase)).Value;
                    if (selection != null && !Enum.GetNames<CaliperSelection>().Contains(selection.Trim(), StringComparer.OrdinalIgnoreCase))
                    {
                        VisionPipelineStep prior = original.Steps.FirstOrDefault(s => s.Name == step.Name && s.ToolType == step.ToolType);
                        if (prior == null || !prior.Parameters.Any(p => string.Equals(p.Key, "Selection", StringComparison.OrdinalIgnoreCase) && p.Value == selection))
                        {
                            return step.Name + " · " + OpenVisionLanguageService.T("Recipe.CaliperPropertyAdapter.ValidateForSave.EnterStrongestFirstOrLast");
                        }
                    }
                }

                try
                {
                    using IDisposable tool = VisionPipelineAppToolFactory.Create(step) as IDisposable;
                    usesFixture |= VisionPipelineFixtureFrameService.IsConsumer(step);
                }
                catch (ArgumentException error)
                {
                    return step.Name + " · " + error.Message;
                }
            }

            if (!usesFixture) { return string.Empty; }
            var errors = new List<string>();
            VisionPipelineFixtureFrameService.ValidatePipelineDefinition(pipeline, errors, null);
            return errors.FirstOrDefault() ?? string.Empty;
        }

        protected bool Flag(string key) => bool.TryParse(Get(key), out bool value) && value;

        protected string Key(string key) => draft.Parameters.Keys.FirstOrDefault(k => string.Equals(k, key, StringComparison.OrdinalIgnoreCase));

        protected string Get(string key, object fallback = null) =>
            draft.Parameters.TryGetValue(Key(key) ?? key, out string value) ? value : Convert.ToString(fallback, CultureInfo.InvariantCulture) ?? string.Empty;

        protected void Set(string key, string value) => draft.Parameters[Key(key) ?? key] = value ?? string.Empty;

        private sealed class Pair : VisionPipelineCaliperPropertyAdapter
        {
            internal Pair(VisionPipelineStep step) : base(step) { }

            [Category("CaliperCandidates"), PropertyOrder(0)]
            public string CaliperLeftModes
            {
                get => Candidates("Left.");
                set => SetCandidates("Left.", value);
            }

            [Category("CaliperCandidates"), PropertyOrder(1)]
            public string CaliperRightModes
            {
                get => Candidates("Right.");
                set => SetCandidates("Right.", value);
            }

            [Category("CaliperSection"), PropertyOrder(0)]
            public string CaliperSectionCenter
            {
                get => Get(VisionPipelineCaliperEdgePairTool.SectionCenterParameter);
                set => Set(VisionPipelineCaliperEdgePairTool.SectionCenterParameter, value);
            }

            [Category("CaliperSection"), PropertyOrder(1)]
            public string CaliperSectionDirection
            {
                get => Get(VisionPipelineCaliperEdgePairTool.SectionDirectionParameter);
                set => Set(VisionPipelineCaliperEdgePairTool.SectionDirectionParameter, value);
            }

            [Category("CaliperSection"), PropertyOrder(2)]
            public string CaliperParallel
            {
                get => Get(VisionPipelineCaliperEdgePairTool.MaximumParallelAngleParameter);
                set => Set(VisionPipelineCaliperEdgePairTool.MaximumParallelAngleParameter, value);
            }

            [Category("CaliperSection"), PropertyOrder(3)]
            public string CaliperSupport
            {
                get => Get(VisionPipelineCaliperEdgePairTool.MaximumSupportDistanceParameter);
                set => Set(VisionPipelineCaliperEdgePairTool.MaximumSupportDistanceParameter, value);
            }

            [Category("CaliperSection"), PropertyOrder(4)]
            public string CaliperEquivalent
            {
                get => Get(VisionPipelineCaliperEdgePairTool.EquivalentIntersectionParameter);
                set => Set(VisionPipelineCaliperEdgePairTool.EquivalentIntersectionParameter, value);
            }

            [Category("CaliperLeft"), PropertyOrder(0)]
            public string CaliperLeftCenterX
            {
                get => Get("Left.CenterX", Defaults.CenterX);
                set => Set("Left.CenterX", value);
            }

            [Category("CaliperLeft"), PropertyOrder(1)]
            public string CaliperLeftCenterY
            {
                get => Get("Left.CenterY", Defaults.CenterY);
                set => Set("Left.CenterY", value);
            }

            [Category("CaliperLeft"), PropertyOrder(2)]
            public string CaliperLeftAngleDegrees
            {
                get => Get("Left.AngleDegrees", Defaults.AngleDegrees);
                set => Set("Left.AngleDegrees", value);
            }

            [Category("CaliperLeft"), PropertyOrder(3)]
            public string CaliperLeftScanLength
            {
                get => Get("Left.ScanLength", Defaults.ScanLength);
                set => Set("Left.ScanLength", value);
            }

            [Category("CaliperLeft"), PropertyOrder(4)]
            public string CaliperLeftMinimumContrast
            {
                get => Get("Left.MinimumContrast", Defaults.MinimumContrast);
                set => Set("Left.MinimumContrast", value);
            }

            [Category("CaliperLeft"), PropertyOrder(5)]
            public string CaliperLeftMinimumPointCount
            {
                get => Get("Left.MinimumPointCount", Defaults.MinimumPointCount);
                set => Set("Left.MinimumPointCount", value);
            }

            [Category("CaliperLeft"), PropertyOrder(6)]
            public string CaliperLeftMaximumRmsResidual
            {
                get => Get("Left.MaximumRmsResidual", Defaults.MaximumRmsResidual);
                set => Set("Left.MaximumRmsResidual", value);
            }

            [Category("CaliperLeft"), PropertyOrder(7)]
            public string CaliperLeftMaximumResidual
            {
                get => Get("Left.MaximumResidual", Defaults.MaximumResidual);
                set => Set("Left.MaximumResidual", value);
            }

            [Category("CaliperRight"), PropertyOrder(0)]
            public string CaliperRightCenterX
            {
                get => Get("Right.CenterX", Defaults.CenterX);
                set => Set("Right.CenterX", value);
            }

            [Category("CaliperRight"), PropertyOrder(1)]
            public string CaliperRightCenterY
            {
                get => Get("Right.CenterY", Defaults.CenterY);
                set => Set("Right.CenterY", value);
            }

            [Category("CaliperRight"), PropertyOrder(2)]
            public string CaliperRightAngleDegrees
            {
                get => Get("Right.AngleDegrees", Defaults.AngleDegrees);
                set => Set("Right.AngleDegrees", value);
            }

            [Category("CaliperRight"), PropertyOrder(3)]
            public string CaliperRightScanLength
            {
                get => Get("Right.ScanLength", Defaults.ScanLength);
                set => Set("Right.ScanLength", value);
            }

            [Category("CaliperRight"), PropertyOrder(4)]
            public string CaliperRightMinimumContrast
            {
                get => Get("Right.MinimumContrast", Defaults.MinimumContrast);
                set => Set("Right.MinimumContrast", value);
            }

            [Category("CaliperRight"), PropertyOrder(5)]
            public string CaliperRightMinimumPointCount
            {
                get => Get("Right.MinimumPointCount", Defaults.MinimumPointCount);
                set => Set("Right.MinimumPointCount", value);
            }

            [Category("CaliperRight"), PropertyOrder(6)]
            public string CaliperRightMaximumRmsResidual
            {
                get => Get("Right.MaximumRmsResidual", Defaults.MaximumRmsResidual);
                set => Set("Right.MaximumRmsResidual", value);
            }

            [Category("CaliperRight"), PropertyOrder(7)]
            public string CaliperRightMaximumResidual
            {
                get => Get("Right.MaximumResidual", Defaults.MaximumResidual);
                set => Set("Right.MaximumResidual", value);
            }

            private string Candidates(string prefix) => Get(prefix + "Selections", Get(prefix + "Selection", Defaults.Selection));

            private void SetCandidates(string prefix, string value)
            {
                string single = Key(prefix + "Selection");
                string multiple = Key(prefix + "Selections");
                if (single != null && multiple == null && value?.Contains(',') == true)
                {
                    draft.Parameters.Remove(single);
                    multiple = single + "s";
                }
                Set(multiple ?? single ?? (prefix + "Selections"), value);
            }
        }

        private sealed class Single : VisionPipelineCaliperPropertyAdapter
        {
            internal Single(VisionPipelineStep step) : base(step) { }

            [Category("CaliperCandidates"), PropertyOrder(0)]
            public string CaliperMode
            {
                get => Get("Selection", Defaults.Selection);
                set => Set("Selection", value);
            }

            [Category("CaliperScan"), PropertyOrder(-1)]
            public bool CaliperQuality
            {
                get => Flag(nameof(Defaults.QualityGateEnabled));
                set => Set(nameof(Defaults.QualityGateEnabled), value.ToString());
            }

            [Category("CaliperScan"), PropertyOrder(0)]
            public string CaliperCenterX
            {
                get => Get("CenterX", Defaults.CenterX);
                set => Set("CenterX", value);
            }

            [Category("CaliperScan"), PropertyOrder(1)]
            public string CaliperCenterY
            {
                get => Get("CenterY", Defaults.CenterY);
                set => Set("CenterY", value);
            }

            [Category("CaliperScan"), PropertyOrder(2)]
            public string CaliperAngleDegrees
            {
                get => Get("AngleDegrees", Defaults.AngleDegrees);
                set => Set("AngleDegrees", value);
            }

            [Category("CaliperScan"), PropertyOrder(3)]
            public string CaliperScanLength
            {
                get => Get("ScanLength", Defaults.ScanLength);
                set => Set("ScanLength", value);
            }

            [Category("CaliperScan"), PropertyOrder(4)]
            public string CaliperMinimumContrast
            {
                get => Get("MinimumContrast", Defaults.MinimumContrast);
                set => Set("MinimumContrast", value);
            }

            [Category("CaliperScan"), PropertyOrder(5)]
            public string CaliperMinimumPointCount
            {
                get => Get("MinimumPointCount", Defaults.MinimumPointCount);
                set => Set("MinimumPointCount", value);
            }

            [Category("CaliperScan"), PropertyOrder(6)]
            public string CaliperMaximumRmsResidual
            {
                get => Get("MaximumRmsResidual", Defaults.MaximumRmsResidual);
                set => Set("MaximumRmsResidual", value);
            }

            [Category("CaliperScan"), PropertyOrder(7)]
            public string CaliperMaximumResidual
            {
                get => Get("MaximumResidual", Defaults.MaximumResidual);
                set => Set("MaximumResidual", value);
            }
        }
    }
}
