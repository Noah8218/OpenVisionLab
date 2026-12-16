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
    [CategoryOrder("Step", -1)]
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

        private VisionPipelineCaliperPropertyAdapter(VisionPipelineStep source, bool isDraft)
        {
            draft = VisionPipelineStepEditService.CopyStep(source);
            IsDraft = isDraft;
            if (!isDraft) { return; }

            if (VisionPipelineNormalizer.NormalizeToolType(draft.ToolType) == "caliperedgepair")
            {
                InitializeLine("Left.");
                InitializeLine("Right.");
            }
            else
            {
                InitializeLine(string.Empty);
            }
        }

        internal bool IsDraft { get; }

        [Category("Step"), PropertyOrder(-3), DisplayName("Step Name")]
        public string PipelineStepName { get => draft.Name; set => draft.Name = value; }

        [Category("Step"), PropertyOrder(-2), DisplayName("Input Layer")]
        [TypeConverter(typeof(VisionPipelineStepPropertyMapper.PipelineLayerNameConverter))]
        public string InputLayer { get => draft.InputLayer; set => draft.InputLayer = value; }

        [Category("Step"), PropertyOrder(-1), DisplayName("Output Layer")]
        [TypeConverter(typeof(VisionPipelineStepPropertyMapper.PipelineLayerNameConverter))]
        public string OutputLayer { get => draft.OutputLayer; set => draft.OutputLayer = value; }

        private void InitializeLine(string prefix)
        {
            Set(prefix + nameof(Defaults.Shape), nameof(CaliperShape.Line));
            Set(prefix + nameof(Defaults.QualityGateEnabled), bool.TrueString);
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

        internal static VisionPipelineCaliperPropertyAdapter Create(VisionPipelineStep step, bool isDraft = false) =>
            VisionPipelineNormalizer.NormalizeToolType(step.ToolType) == "caliperedgepair" ? new Pair(step, isDraft) : new Single(step, isDraft);

        internal VisionPipelineStep Capture() => VisionPipelineStepEditService.CopyStep(draft);

        internal static string ValidateForSave(VisionPipeline pipeline, VisionPipeline original)
        {
            bool usesFixture = false;
            foreach (VisionPipelineStep step in pipeline.Steps)
            {
                if (step == null || !Supports(step.ToolType)) { continue; }
                VisionPipelineStep prior = original.Steps.FirstOrDefault(s => s != null && s.Name == step.Name && s.ToolType == step.ToolType);
                string problem = GetSettingsProblem(step, prior);
                if (problem != null) { return step.Name + " · " + problem; }
                usesFixture |= VisionPipelineFixtureFrameService.IsConsumer(step);
            }

            if (!usesFixture) { return string.Empty; }
            var errors = new List<string>();
            VisionPipelineFixtureFrameService.ValidatePipelineDefinition(pipeline, errors, null);
            return errors.FirstOrDefault() ?? string.Empty;
        }

        internal string GetDraftProblem()
        {
            if (this is Pair)
            {
                if (!HasCenterAndPolarity("Left.") || !HasCenterAndPolarity("Right."))
                {
                    return OpenVisionLanguageService.T("Workbench.CaliperDraft.PairRequired");
                }
            }
            else
            {
                bool profilePairs = VisionPipelineCaliperProfilePairsTool.IsEnabled(draft);
                if (profilePairs)
                {
                    if (!IsFinite(Get(nameof(Defaults.CenterX))) || !IsFinite(Get(nameof(Defaults.CenterY))))
                    {
                        return OpenVisionLanguageService.T("Workbench.CaliperProfilePairs.CenterRequired");
                    }
                }
                else
                {
                    if (!HasCenterAndPolarity(string.Empty)) { return OpenVisionLanguageService.T("Workbench.CaliperDraft.SingleRequired"); }
                    if (!Flag(nameof(Defaults.QualityGateEnabled))) { return OpenVisionLanguageService.T("Workbench.CaliperDraft.QualityRequired"); }
                }
            }

            string problem = GetSettingsProblem(draft, prior: null);
            return problem == null ? null : OpenVisionPipelineReviewResultPresenter.FormatWorkbenchValidation(problem, draft);
        }

        private bool HasCenterAndPolarity(string prefix) =>
            IsFinite(Get(prefix + nameof(Defaults.CenterX))) && IsFinite(Get(prefix + nameof(Defaults.CenterY)))
            && ReadPolarity(prefix + nameof(Defaults.Polarity), null).HasValue;

        private static bool IsFinite(string value) =>
            double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double number) && double.IsFinite(number);

        private static string GetSettingsProblem(VisionPipelineStep step, VisionPipelineStep prior)
        {
            // Retain a legacy SDK selection alias until the operator edits that selection.
            if (VisionPipelineNormalizer.NormalizeToolType(step.ToolType) == "rotatedcaliper")
            {
                string selection = step.Parameters.FirstOrDefault(p => string.Equals(p.Key, "Selection", StringComparison.OrdinalIgnoreCase)).Value;
                if (!VisionPipelineCaliperProfilePairsTool.IsEnabled(step)
                    && selection != null && !Enum.GetNames<CaliperSelection>().Contains(selection.Trim(), StringComparer.OrdinalIgnoreCase)
                    && (prior == null || !prior.Parameters.Any(p => string.Equals(p.Key, "Selection", StringComparison.OrdinalIgnoreCase) && p.Value == selection)))
                {
                    return OpenVisionLanguageService.T("Recipe.CaliperPropertyAdapter.ValidateForSave.EnterStrongestFirstOrLast");
                }
            }

            try
            {
                using IDisposable tool = VisionPipelineAppToolFactory.Create(step) as IDisposable;
                return null;
            }
            catch (ArgumentException error)
            {
                return error.Message;
            }
        }

        private static string PolarityKey(CaliperPolarity value) => "Workbench.Caliper.Polarity." + value;

        private CaliperPolarity? ReadPolarity(string key, CaliperPolarity? fallback)
        {
            if (Enum.TryParse(Get(key), true, out CaliperPolarity value) && Enum.IsDefined(value)) { return value; }
            return Key(key) == null ? fallback : null;
        }

        protected string GetPolarity(string key, CaliperPolarity? fallback = null) =>
            ReadPolarity(key, fallback) is CaliperPolarity value ? OpenVisionLanguageService.T(PolarityKey(value)) : Get(key);

        protected void SetPolarity(string key, string text, CaliperPolarity? fallback = null)
        {
            if (string.IsNullOrEmpty(text)) { return; }
            foreach (CaliperPolarity value in Enum.GetValues<CaliperPolarity>())
            {
                OpenVisionLanguageService.TryGetEntry(PolarityKey(value), out string korean, out string english);
                if (!string.Equals(text, value.ToString(), StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(text, korean, StringComparison.Ordinal)
                    && !string.Equals(text, english, StringComparison.Ordinal)) { continue; }

                if (ReadPolarity(key, fallback) != value) { Set(key, value.ToString()); }
                return;
            }
        }

        internal static string[] GetPolarityOptions(string property = null) =>
            property == nameof(Single.CaliperProfilePairs)
                ? Enum.GetValues<VisionPipelineCaliperProfilePairsTool.ProfileMode>()
                    .Select(value => OpenVisionLanguageService.T(ProfileModeKey(value))).ToArray()
                : Enum.GetValues<CaliperPolarity>().Select(value => OpenVisionLanguageService.T(PolarityKey(value))).ToArray();

        private static string ProfileModeKey(VisionPipelineCaliperProfilePairsTool.ProfileMode mode) => "Workbench.CaliperProfilePairs." + mode;

        internal static bool IsProfileModeProperty(object property, string name) =>
            property is Single && name == nameof(Single.CaliperProfilePairs);

        internal static bool IsParameterVisible(object property, string name)
        {
            if (property is not Single caliper) { return true; }
            bool profilePairs = VisionPipelineCaliperProfilePairsTool.IsEnabled(caliper.draft);
            return name switch
            {
                nameof(Single.CaliperStationCount) or nameof(Single.CaliperScanSampleCount) => profilePairs,
                nameof(Single.CaliperPolarity) or nameof(Single.CaliperMode)
                    or nameof(Single.CaliperQuality) or nameof(Single.CaliperMinimumPointCount)
                    or nameof(Single.CaliperMaximumRmsResidual) or nameof(Single.CaliperMaximumResidual) => !profilePairs,
                _ => true
            };
        }

        internal IEnumerable<string> PolarityProperties => this is Pair
            ? new[] { nameof(Pair.CaliperLeftPolarity), nameof(Pair.CaliperRightPolarity) }
            : new[] { nameof(Single.CaliperPolarity), nameof(Single.CaliperProfilePairs) };

        protected bool Flag(string key) => bool.TryParse(Get(key), out bool value) && value;

        protected string Key(string key) => draft.Parameters.Keys.FirstOrDefault(k => string.Equals(k, key, StringComparison.OrdinalIgnoreCase));

        protected string Get(string key, object fallback = null) =>
            draft.Parameters.TryGetValue(Key(key) ?? key, out string value) ? value : Convert.ToString(fallback, CultureInfo.InvariantCulture) ?? string.Empty;

        protected void Set(string key, string value) => draft.Parameters[Key(key) ?? key] = value ?? string.Empty;

        private sealed class Pair : VisionPipelineCaliperPropertyAdapter
        {
            internal Pair(VisionPipelineStep step, bool isDraft) : base(step, isDraft) { }

            [Category("CaliperLeft"), PropertyOrder(8)]
            public string CaliperLeftPolarity
            {
                get => GetPolarity("Left.Polarity");
                set => SetPolarity("Left.Polarity", value);
            }

            [Category("CaliperRight"), PropertyOrder(8)]
            public string CaliperRightPolarity
            {
                get => GetPolarity("Right.Polarity");
                set => SetPolarity("Right.Polarity", value);
            }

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
                get => Get("Left.CenterX", IsDraft ? null : Defaults.CenterX);
                set => Set("Left.CenterX", value);
            }

            [Category("CaliperLeft"), PropertyOrder(1)]
            public string CaliperLeftCenterY
            {
                get => Get("Left.CenterY", IsDraft ? null : Defaults.CenterY);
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
                get => Get("Right.CenterX", IsDraft ? null : Defaults.CenterX);
                set => Set("Right.CenterX", value);
            }

            [Category("CaliperRight"), PropertyOrder(1)]
            public string CaliperRightCenterY
            {
                get => Get("Right.CenterY", IsDraft ? null : Defaults.CenterY);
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
            internal Single(VisionPipelineStep step, bool isDraft) : base(step, isDraft) { }

            [Category("CaliperInput"), PropertyOrder(5)]
            public string CaliperProfilePairs
            {
                get
                {
                    string raw = Get(VisionPipelineCaliperProfilePairsTool.ModeParameter);
                    return VisionPipelineCaliperProfilePairsTool.TryReadMode(raw, out var mode)
                        ? OpenVisionLanguageService.T(ProfileModeKey(mode)) : raw;
                }
                set
                {
                    foreach (var mode in Enum.GetValues<VisionPipelineCaliperProfilePairsTool.ProfileMode>())
                    {
                        OpenVisionLanguageService.TryGetEntry(ProfileModeKey(mode), out string korean, out string english);
                        if (!string.Equals(value, mode.ToString(), StringComparison.OrdinalIgnoreCase)
                            && !string.Equals(value, korean, StringComparison.Ordinal) && !string.Equals(value, english, StringComparison.Ordinal))
                        {
                            continue;
                        }
                        string key = VisionPipelineCaliperProfilePairsTool.ModeParameter;
                        if (!VisionPipelineCaliperProfilePairsTool.TryReadMode(Get(key), out var previous) || previous != mode)
                        {
                            Set(key, mode.ToString());
                        }
                        return;
                    }
                }
            }

            [Category("CaliperScan"), PropertyOrder(5)]
            public string CaliperStationCount
            {
                get => Get(nameof(Defaults.StationCount));
                set => Set(nameof(Defaults.StationCount), value);
            }

            [Category("CaliperScan"), PropertyOrder(6)]
            public string CaliperScanSampleCount
            {
                get => Get(nameof(Defaults.ScanSampleCount), Defaults.ScanSampleCount);
                set => Set(nameof(Defaults.ScanSampleCount), value);
            }

            [Category("CaliperScan"), PropertyOrder(8)]
            public string CaliperPolarity
            {
                get => GetPolarity("Polarity", IsDraft ? null : Defaults.Polarity);
                set => SetPolarity("Polarity", value, IsDraft ? null : Defaults.Polarity);
            }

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
                get => Get("CenterX", IsDraft ? null : Defaults.CenterX);
                set => Set("CenterX", value);
            }

            [Category("CaliperScan"), PropertyOrder(1)]
            public string CaliperCenterY
            {
                get => Get("CenterY", IsDraft ? null : Defaults.CenterY);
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
