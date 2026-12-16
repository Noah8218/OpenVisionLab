using OpenVisionLab.Vision2D.Pipeline;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Windows.Controls.WpfPropertyGrid;
using static OpenVisionLab.VisionPipelinePointFixtureService;

namespace OpenVisionLab
{
    [CategoryOrder("Step", -1), CategoryOrder("Measurement", 0), CategoryOrder("Fixture", 1)]
    internal class VisionPipelinePointFixtureProperty : VisionPipelineImportedStepProperty
    {
        protected VisionPipelinePropertyContext Context { get; set; }
        private readonly double? originalMaximumRms;
        private VisionPointFixtureRows pointPairs;
        private bool estimateScale;
        private bool estimateScaleEdited;
        private bool publishFrame;
        private bool publishFrameEdited;

        internal VisionPipelinePointFixtureProperty(VisionPipelineStep step, VisionPipelinePropertyContext context) : base(step)
        {
            Context = context;
            pointPairs = VisionPointFixtureRows.Parse(Read(SourcePointsParameter), Read(ReferencePointsParameter));
            estimateScale = ReadBool(EstimateScaleParameter);
            double maximumRms = ReadRequiredDouble(MaximumRmsPxParameter);
            originalMaximumRms = double.IsFinite(maximumRms) ? maximumRms : null;
            MaximumRmsPx = originalMaximumRms;
            publishFrame = ReadBool(VisionPipelineFixtureFrameService.PublishParameter);
            FrameName = Read(VisionPipelineFixtureFrameService.FrameNameParameter) ?? string.Empty;
        }

        [PropertyOrder(0), Category("Measurement"), DisplayName("Source points")]
        [Description("Enter 2 to 128 distinct points from earlier enabled steps as Step/Feature names separated by semicolons. Example: Left/Center;Right/Center.")]
        public virtual string SourcePoints
        {
            get => pointPairs.SourcePoints;
            set => pointPairs = VisionPointFixtureRows.Parse(value, ReferencePoints);
        }

        [PropertyOrder(1), Category("Measurement"), DisplayName("Reference points (px)")]
        [Description("Enter distinct x,y pixel coordinates in the same order as the source points. Separate pairs with semicolons and use a decimal point. Example: 96.229,191.651;244.953,191.903.")]
        public virtual string ReferencePoints
        {
            get => pointPairs.ReferencePoints;
            set => pointPairs = VisionPointFixtureRows.Parse(SourcePoints, value);
        }

        [Browsable(false)]
        public virtual VisionPointFixtureRows PointPairs
        {
            get => pointPairs;
            set => pointPairs = value;
        }

        [PropertyOrder(2), Category("Measurement"), DisplayName("Estimate scale")]
        [Description("Enable to fit scale together with rotation and translation. Disable to keep scale at 1.")]
        public bool EstimateScale
        {
            get => estimateScale;
            set { estimateScale = value; estimateScaleEdited = true; }
        }

        [PropertyOrder(3), Category("Measurement"), DisplayName("Maximum RMS error (px)")]
        [Description("Enter the largest allowed root-mean-square distance between fitted and measured points, in pixels. Enter 0 or more.")]
        public double? MaximumRmsPx { get; set; }

        [PropertyOrder(0), Category("Fixture"), DisplayName("Publish fixture frame")]
        [Description("Make the fitted frame available to later steps.")]
        public bool PublishFrame
        {
            get => publishFrame;
            set { publishFrame = value; publishFrameEdited = true; }
        }

        [PropertyOrder(1), Category("Fixture"), DisplayName("Fixture frame name")]
        [Description("Required when publishing the fixture frame. Use this name in later steps that need the frame.")]
        public string FrameName { get; set; }

        internal virtual IEnumerable<string> GetPointSourceChoices() => Context.GetCompatiblePointFixtureSourceReferences(EffectiveInputLayer);

        public override string GetValidationProblem()
        {
            VisionPipelineStep draft = Capture();
            return draft.Enabled && Context != VisionPipelinePropertyContext.Empty
                ? Context.GetImportedSourceError(draft)
                : GetParameterError(draft.Parameters);
        }

        protected override void WriteEdits(VisionPipelineStep step)
        {
            WriteChanged(step, SourcePointsParameter, Read(SourcePointsParameter) ?? string.Empty, SourcePoints);
            WriteChanged(step, ReferencePointsParameter, Read(ReferencePointsParameter) ?? string.Empty, ReferencePoints);
            if (estimateScaleEdited)
            {
                bool? original = bool.TryParse(Read(EstimateScaleParameter), out bool parsed) ? parsed : null;
                WriteChanged<bool?>(step, EstimateScaleParameter, original, EstimateScale);
            }
            WriteChanged(step, MaximumRmsPxParameter, originalMaximumRms, MaximumRmsPx);
            if (publishFrameEdited)
            {
                string originalText = Read(VisionPipelineFixtureFrameService.PublishParameter);
                bool? original = originalText == null ? false : bool.TryParse(originalText, out bool parsed) ? parsed : null;
                WriteChanged<bool?>(step, VisionPipelineFixtureFrameService.PublishParameter, original, PublishFrame);
            }
            WriteChanged(step, VisionPipelineFixtureFrameService.FrameNameParameter,
                Read(VisionPipelineFixtureFrameService.FrameNameParameter) ?? string.Empty, FrameName);
        }
    }

    internal sealed class VisionPipelinePointFixtureTableProperty : VisionPipelinePointFixtureProperty
    {
        internal VisionPipelinePointFixtureTableProperty(VisionPipelineStep step, VisionPipelinePropertyContext context) : base(step, context)
        {
        }

        internal bool IsDraft { get; private set; }

        [PropertyOrder(2), Category("Fixture"), DisplayName("Reference image width")]
        public int? ReferenceImageWidth { get; set; }

        [PropertyOrder(3), Category("Fixture"), DisplayName("Reference image height")]
        public int? ReferenceImageHeight { get; set; }

        internal void SetDraftContext(VisionPipelinePropertyContext context)
        {
            IsDraft = true;
            Context = context;
        }

        internal override IEnumerable<string> GetPointSourceChoices() => IsDraft
            ? Context.GetCompatiblePointFixtureSourceReferences(EffectiveInputLayer, PipelineStepName ?? string.Empty)
            : base.GetPointSourceChoices();

        [Browsable(false)]
        public override string SourcePoints
        {
            get => base.SourcePoints;
            set => base.SourcePoints = value;
        }

        [Browsable(false)]
        public override string ReferencePoints
        {
            get => base.ReferencePoints;
            set => base.ReferencePoints = value;
        }

        [Browsable(true), PropertyOrder(0), Category("Measurement"), DisplayName("Point pairs")]
        [Description("Pair each measured point with its reference X and Y in pixels.")]
        public override VisionPointFixtureRows PointPairs
        {
            get => base.PointPairs;
            set => base.PointPairs = value;
        }

        public override string GetValidationProblem()
        {
            if (IsDraft && GetPointSourceChoices().Take(VisionPointFixtureRows.MinimumRows).Count() < VisionPointFixtureRows.MinimumRows)
            {
                return Translate("Workbench.PointFixture.DraftNoSources");
            }

            IReadOnlyList<VisionPointFixtureRow> rows = PointPairs.Rows;
            if (rows.Count is < VisionPointFixtureRows.MinimumRows or > VisionPointFixtureRows.MaximumRows)
                return FormatTableError("RowCount", VisionPointFixtureRows.MinimumRows, VisionPointFixtureRows.MaximumRows);

            var sourceRows = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var referenceRows = new Dictionary<(double X, double Y), int>();
            for (int index = 0; index < rows.Count; index++)
            {
                VisionPointFixtureRow row = rows[index];
                int rowNumber = index + 1;
                if (string.IsNullOrWhiteSpace(row.Source))
                    return FormatTableError("SourceRequired", rowNumber);

                string[] sourceParts = row.Source.Split('/', StringSplitOptions.TrimEntries);
                if (sourceParts.Length != 2 || sourceParts[0].Length == 0 || sourceParts[1].Length == 0 || row.Source.Contains(';'))
                    return FormatTableError("InvalidSource", rowNumber);

                string source = $"{sourceParts[0]}/{sourceParts[1]}";
                if (!sourceRows.TryAdd(source, rowNumber))
                    return FormatTableError("DuplicateSource", rowNumber, sourceRows[source]);

                string error = GetCoordinateError(row.X, rowNumber, "X", out double x);
                if (error != null) { return error; }
                error = GetCoordinateError(row.Y, rowNumber, "Y", out double y);
                if (error != null) { return error; }

                var reference = (x, y);
                if (!referenceRows.TryAdd(reference, rowNumber))
                    return FormatTableError("DuplicateReference", rowNumber, referenceRows[reference]);
            }

            if (!IsDraft) { return base.GetValidationProblem(); }
            if ((ReferenceImageWidth.HasValue || ReferenceImageHeight.HasValue)
                && (ReferenceImageWidth is not > 0 || ReferenceImageHeight is not > 0))
            {
                return Translate("Workbench.PointFixture.DraftImageSize");
            }
            return Context.GetPointFixtureDraftProblem(Capture(), validateInsertion: false);
        }

        protected override void WriteEdits(VisionPipelineStep step)
        {
            base.WriteEdits(step);
            if (IsDraft && ReferenceImageWidth is > 0 && ReferenceImageHeight is > 0)
            {
                WriteChanged<int?>(step, VisionPipelineFixtureFrameService.ReferenceImageWidthParameter, null, ReferenceImageWidth);
                WriteChanged<int?>(step, VisionPipelineFixtureFrameService.ReferenceImageHeightParameter, null, ReferenceImageHeight);
            }
        }

        private static string GetCoordinateError(string text, int rowNumber, string axis, out double value)
        {
            value = default;
            if (string.IsNullOrWhiteSpace(text))
                return FormatTableError("CoordinateRequired", axis, rowNumber);

            return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && double.IsFinite(value)
                ? null : FormatTableError("InvalidCoordinate", axis, rowNumber);
        }

        private static string FormatTableError(string key, params object[] args) =>
            string.Format(CultureInfo.CurrentCulture, Translate("Workbench.PointFixtureTable." + key), args);
    }

    internal sealed record VisionPointFixtureRow(string Source, string X, string Y);

    internal sealed class VisionPointFixtureRows
    {
        internal const int MinimumRows = 2;
        internal const int MaximumRows = 128;

        internal VisionPointFixtureRows(IEnumerable<VisionPointFixtureRow> rows)
        {
            Rows = Array.AsReadOnly(rows.ToArray());
            SourcePoints = Join(Rows.Select(row => row.Source));
            ReferencePoints = Join(Rows.Select(row => row.Y == null ? row.X : $"{row.X},{row.Y}"));
        }

        public IReadOnlyList<VisionPointFixtureRow> Rows { get; }
        internal string SourcePoints { get; }
        internal string ReferencePoints { get; }

        internal static VisionPointFixtureRows Parse(string sources, string references)
        {
            string[] sourceTokens = sources?.Split(';') ?? Array.Empty<string>();
            string[] referenceTokens = references?.Split(';') ?? Array.Empty<string>();
            var rows = new VisionPointFixtureRow[Math.Max(sourceTokens.Length, referenceTokens.Length)];
            for (int index = 0; index < rows.Length; index++)
            {
                string source = index < sourceTokens.Length ? sourceTokens[index] : null;
                string reference = index < referenceTokens.Length ? referenceTokens[index] : null;
                // Split once. Extra commas, whitespace and malformed tokens stay editable in the draft.
                string[] coordinates = reference?.Split(',', 2) ?? Array.Empty<string>();
                rows[index] = new VisionPointFixtureRow(source, coordinates.FirstOrDefault(),
                    coordinates.Length == 2 ? coordinates[1] : null);
            }
            return new VisionPointFixtureRows(rows);
        }

        private static string Join(IEnumerable<string> cells) =>
            // A missing trailing cell means the imported lists had different lengths.
            string.Join(";", cells.Reverse().SkipWhile(cell => cell == null).Reverse());
    }
}
