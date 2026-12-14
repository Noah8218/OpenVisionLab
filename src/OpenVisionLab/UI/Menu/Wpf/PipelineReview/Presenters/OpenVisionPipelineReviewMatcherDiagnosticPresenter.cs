using OpenVisionLab.Vision2D.Result;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace OpenVisionLab
{
    internal sealed class OpenVisionPipelineReviewMatcherDiagnosticRow
    {
        public string Section { get; init; } = string.Empty;
        public string Name { get; init; } = string.Empty;
        public string Value { get; init; } = string.Empty;
    }

    internal sealed class OpenVisionPipelineReviewMatcherDiagnosticState : IDisposable
    {
        public string State { get; init; } = string.Empty;
        public string SummaryText { get; init; } = string.Empty;
        public string EvidenceId { get; init; } = string.Empty;
        public int ModelPointCount { get; init; }
        public bool HasSelectedCandidate { get; init; }
        public bool HasStrongestSpatialAlternative { get; init; }
        public Bitmap ModelPreview { get; init; }
        public Bitmap CandidatePreview { get; init; }
        public IReadOnlyList<OpenVisionPipelineReviewMatcherDiagnosticRow> Rows { get; init; } =
            Array.Empty<OpenVisionPipelineReviewMatcherDiagnosticRow>();

        public void Dispose()
        {
            ModelPreview?.Dispose();
            CandidatePreview?.Dispose();
        }
    }

    internal static class OpenVisionPipelineReviewMatcherDiagnosticPresenter
    {
        public static OpenVisionPipelineReviewMatcherDiagnosticState Create(
            EdgeBasedMatchingDiagnosticEvidence evidence,
            IReadOnlyDictionary<string, double> metrics,
            Bitmap sourceImage,
            IReadOnlyList<MatchingPose> poses = null)
        {
            if (evidence == null)
            {
                return null;
            }

            IReadOnlyDictionary<string, double> retainedMetrics =
                metrics ?? new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
            IReadOnlyList<MatchingPose> retainedPoses = poses ?? Array.Empty<MatchingPose>();
            List<OpenVisionPipelineReviewMatcherDiagnosticRow> rows = CreateRows(evidence, retainedMetrics, retainedPoses);
            string evidenceId = CreateEvidenceId(evidence, retainedMetrics, sourceImage, retainedPoses);
            bool showRetainedMatches = retainedPoses.Count > 1 && string.Equals(evidence.State, "Success", StringComparison.OrdinalIgnoreCase);
            string selectedLabel = GetSelectedCandidateLabel(evidence.State).ToLowerInvariant();
            string selectedScore = FormatCandidateScore(evidence.SelectedCandidate, showUnit: true);
            string alternativeScore = FormatCandidateScore(evidence.StrongestSpatialAlternative, showUnit: true);
            string summary = showRetainedMatches
                ? string.Format(CultureInfo.CurrentCulture, OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.MultiSummaryFormat"),
                    evidence.State, retainedPoses.Count, selectedLabel, selectedScore, alternativeScore,
                    evidence.TemplateWidth, evidence.TemplateHeight, evidence.ModelPoints.Count)
                : string.Format(CultureInfo.CurrentCulture, OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.SummaryFormat"),
                    evidence.State, evidence.TemplateWidth, evidence.TemplateHeight, evidence.ModelPoints.Count,
                    selectedLabel, selectedScore, alternativeScore);

            return new OpenVisionPipelineReviewMatcherDiagnosticState
            {
                State = evidence.State ?? string.Empty,
                SummaryText = summary,
                EvidenceId = evidenceId,
                ModelPointCount = evidence.ModelPoints.Count,
                HasSelectedCandidate = evidence.SelectedCandidate != null,
                HasStrongestSpatialAlternative = evidence.StrongestSpatialAlternative != null,
                ModelPreview = CreateModelPreview(evidence),
                CandidatePreview = CreateCandidatePreview(sourceImage, evidence, showRetainedMatches ? retainedPoses : null),
                Rows = rows
            };
        }

        private static List<OpenVisionPipelineReviewMatcherDiagnosticRow> CreateRows(
            EdgeBasedMatchingDiagnosticEvidence evidence,
            IReadOnlyDictionary<string, double> metrics,
            IReadOnlyList<MatchingPose> poses)
        {
            List<OpenVisionPipelineReviewMatcherDiagnosticRow> rows = new List<OpenVisionPipelineReviewMatcherDiagnosticRow>();
            Add(rows, OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.Decision"), OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.State"), evidence.State);
            Add(rows, OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.Decision"), OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.Error"), string.IsNullOrWhiteSpace(evidence.ErrorCode) ? OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.NoneError") : evidence.ErrorCode);
            AddCandidateRows(rows, GetSelectedCandidateLabel(evidence.State), evidence.SelectedCandidate);
            AddCandidateRows(rows, OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.Alternative"), evidence.StrongestSpatialAlternative);
            Add(rows, OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.Decision"), OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.Exactreason"), evidence.Reason);
            Add(rows, OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.Search"), OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.SearchROI"), FormatRectangle(evidence.SearchRoi));
            foreach (MatchingPose pose in poses)
            {
                AddRetainedPoseRows(rows, pose);
            }

            AddMetric(rows, metrics, OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.Model"), OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.Rawedgepoints"), "Model.RawEdgePointCount", "0");
            AddMetric(rows, metrics, OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.Model"), OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.Retainededgepoints"), "Model.EdgePointCount", "0");
            AddMetric(rows, metrics, OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.Model"), OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.Pointsampleratio"), "Model.PointSampleRatio", "0.###");
            AddMetric(rows, metrics, OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.Model"), OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.Edgecoverage"), "Model.EdgeCoverageArea", "0.###");
            AddMetric(rows, metrics, OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.Model"), OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.Quadrantbalance"), "Model.QuadrantBalance", "0.###");
            AddMetric(rows, metrics, OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.Model"), OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.Scalesearchrisk"), "Model.ScaleSearchRisk", "0");

            AddMetric(rows, metrics, OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.Pyramid"), OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.Highestusablelevel"), "Model.Pyramid.HighestUsableLevel", "0");
            AddMetric(rows, metrics, OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.Pyramid"), OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.Estimatedlevels"), "Model.Pyramid.LevelCountEstimate", "0");
            for (int level = 0; level < 6; level++)
            {
                string prefix = "Model.Pyramid.Level" + level.ToString(CultureInfo.InvariantCulture);
                if (!metrics.ContainsKey(prefix + ".Width"))
                {
                    continue;
                }

                string value = string.Format(
                    CultureInfo.CurrentCulture,
                    OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.LevelEvidenceFormat"),
                    GetMetric(metrics, prefix + ".Width"),
                    GetMetric(metrics, prefix + ".Height"),
                    GetMetric(metrics, prefix + ".EdgePointCount"),
                    GetMetric(metrics, prefix + ".CoverageArea"),
                    GetMetric(metrics, prefix + ".Usable") > 0.5D ? OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.usable") : OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.notusable"));
                Add(rows, OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.Pyramid"), string.Format(CultureInfo.CurrentCulture, OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.LevelFormat"), level), value);
            }

            AddMetric(rows, metrics, OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.Candidates"), OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.Anglecandidates"), "Candidate.SearchAngleCount", "0");
            AddMetric(rows, metrics, OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.Candidates"), OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.Coarseanglecandidates"), "Candidate.CoarseAngleCount", "0");
            AddMetric(rows, metrics, OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.Candidates"), OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.Scalecandidates"), "Candidate.SearchScaleCount", "0");
            AddMetric(rows, metrics, OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.Candidates"), OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.Estimatedrawpositions"), "Candidate.EstimatedRawSearchPositions", "0");
            AddMetric(rows, metrics, OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.Candidates"), OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.Estimatedcoarsepositions"), "Candidate.EstimatedCoarseSearchPositions", "0");
            AddMetric(rows, metrics, OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.Candidates"), OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.Edgeseeds"), "Candidate.EdgeSeedCount", "0");
            AddMetric(rows, metrics, OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.Candidates"), OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.Pyramidproposalscale"), "Candidate.PyramidProposalScale", "0.###");
            AddMetric(rows, metrics, OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.Candidates"), OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.Pyramidproposalattempts"), "Candidate.PyramidProposalAttemptCount", "0");
            AddMetric(rows, metrics, OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.Candidates"), OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.Pyramidproposals"), "Candidate.PyramidProposalCandidateCount", "0");
            AddMetric(rows, metrics, OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.Candidates"), OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.Pyramidverified"), "Candidate.PyramidProposalVerifiedCount", "0");
            AddMetric(rows, metrics, OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.Candidates"), OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.Pyramidaccepted"), "Candidate.PyramidProposalAcceptedCount", "0");
            AddMetric(rows, metrics, OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.Candidates"), OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.Pyramidfallback"), "Candidate.PyramidProposalFallbackCount", "0");
            AddMetric(rows, metrics, OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.Candidates"), OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.Ambiguousalternatives"), "Candidate.AmbiguousAlternativeCount", "0");

            AddMetric(rows, metrics, OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.Unique"), OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.Enabled"), "UniqueMatch.Enabled", "0");
            AddMetric(rows, metrics, OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.Unique"), OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.Selectedscore"), "UniqueMatch.SelectedScore", "0.###");
            AddMetric(rows, metrics, OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.Unique"), OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.Strongestalternative"), "UniqueMatch.StrongestAlternativeScore", "0.###");
            AddMetric(rows, metrics, OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.Unique"), OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.Scoremargin"), "UniqueMatch.ScoreMargin", "0.###");
            AddMetric(rows, metrics, OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.Unique"), OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.Requiredmargin"), "UniqueMatch.MinimumScoreMargin", "0.###");
            AddMetric(rows, metrics, OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.Polarity"), OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.Allowglobalreversal"), "GlobalPolarity.AllowReversal", "0");
            AddMetric(rows, metrics, OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.Polarity"), OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.Selectedreversed"), "GlobalPolarity.Reversed", "0");
            AddMetric(rows, metrics, OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.Polarity"), OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.Sameresultcount"), "GlobalPolarity.SameCount", "0");
            AddMetric(rows, metrics, OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.Polarity"), OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.Reversedresultcount"), "GlobalPolarity.ReversedCount", "0");
            AddMetric(rows, metrics, OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.Unique"), OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.Plausiblealternatives"), "UniqueMatch.PlausibleAlternativeCount", "0");
            return rows;
        }

        private static void AddCandidateRows(
            ICollection<OpenVisionPipelineReviewMatcherDiagnosticRow> rows,
            string section,
            EdgeBasedMatchingCandidateDiagnostic candidate)
        {
            if (candidate == null)
            {
                Add(rows, section, OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.Candidate"), OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.Noneretained"));
                return;
            }

            Add(rows, section, OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.Score"), FormatCandidateScore(candidate));
            Add(
                rows,
                section,
                OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.Pose"),
                string.Format(
                    CultureInfo.CurrentCulture,
                    OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.PoseFormat"),
                    candidate.Center.X,
                    candidate.Center.Y,
                    candidate.Angle,
                    candidate.Scale));
            Add(rows, section, OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.Bounds"), FormatRectangle(candidate.Bounds));
        }

        private static void AddRetainedPoseRows(ICollection<OpenVisionPipelineReviewMatcherDiagnosticRow> rows, MatchingPose pose)
        {
            string section = string.Format(CultureInfo.CurrentCulture,
                OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Match.IndexFormat"), pose.Index);
            string searchRoi = pose.SearchRoi is OpenCvSharp.Rect roi
                ? FormatRectangle(new RectangleF(roi.X, roi.Y, roi.Width, roi.Height))
                : OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.none");
            Add(rows, section, OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.SearchROI"), searchRoi);
            if (pose.SearchRoiIndex.HasValue)
            {
                Add(rows, section, OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Match.RoiIndex"),
                    pose.SearchRoiIndex.Value.ToString(CultureInfo.CurrentCulture));
            }

            Add(rows, section, OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.Pose"),
                string.Format(CultureInfo.CurrentCulture, OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.PoseFormat"),
                    pose.Center.X, pose.Center.Y, pose.Angle, pose.Scale));
            Add(rows, section, OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Match.ReportedScore"), FormatPoseScore(pose.Score));
            Add(rows, section, OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Match.EdgeScore"), FormatPoseScore(pose.EdgeScore));
            Add(rows, section, OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Match.ImageScore"), FormatPoseScore(pose.ImageScore));
            Add(rows, section, OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Match.SelectionScore"), FormatPoseScore(pose.FinalScore));
            Add(rows, section, OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Match.ScoreMargin"), FormatPoseScore(pose.ScoreMargin));
            Add(rows, section, OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.Polarity"),
                OpenVisionLanguageService.T(pose.PolarityReversed
                    ? "PipelineReview.MatcherDiagnostics.Match.ReversedPolarity"
                    : "PipelineReview.MatcherDiagnostics.Match.SamePolarity"));
        }

        private static string FormatPoseScore(double? score)
        {
            return score.HasValue && double.IsFinite(score.Value)
                ? score.Value.ToString("0.###", CultureInfo.CurrentCulture)
                : OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.none");
        }

        private static void AddMetric(
            ICollection<OpenVisionPipelineReviewMatcherDiagnosticRow> rows,
            IReadOnlyDictionary<string, double> metrics,
            string section,
            string name,
            string key,
            string format)
        {
            if (metrics == null || !metrics.TryGetValue(key, out double value))
            {
                return;
            }

            Add(rows, section, name, value.ToString(format, CultureInfo.CurrentCulture));
        }

        private static void Add(
            ICollection<OpenVisionPipelineReviewMatcherDiagnosticRow> rows,
            string section,
            string name,
            string value)
        {
            rows.Add(new OpenVisionPipelineReviewMatcherDiagnosticRow
            {
                Section = section ?? string.Empty,
                Name = name ?? string.Empty,
                Value = value ?? string.Empty
            });
        }

        private static double GetMetric(IReadOnlyDictionary<string, double> metrics, string key)
        {
            return metrics != null && metrics.TryGetValue(key, out double value) ? value : 0D;
        }

        private static string FormatCandidateScore(EdgeBasedMatchingCandidateDiagnostic candidate, bool showUnit = false)
        {
            if (candidate == null || !double.IsFinite(candidate.Score))
            {
                return OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.none");
            }

            string score = FormatPoseScore(Math.Round(candidate.Score * 100D, 3));
            return showUnit ? score + "%" : score;
        }

        private static string FormatRectangle(RectangleF rectangle, IFormatProvider formatProvider = null)
        {
            return string.Format(
                formatProvider ?? CultureInfo.CurrentCulture,
                "{0:0.##}, {1:0.##}, {2:0.##}, {3:0.##}",
                rectangle.X,
                rectangle.Y,
                rectangle.Width,
                rectangle.Height);
        }

        private static Bitmap CreateModelPreview(EdgeBasedMatchingDiagnosticEvidence evidence)
        {
            const int width = 360;
            const int height = 260;
            Bitmap preview = new Bitmap(width, height, PixelFormat.Format24bppRgb);
            using Graphics graphics = Graphics.FromImage(preview);
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.Clear(Color.FromArgb(18, 32, 38));

            float margin = 26F;
            float sourceWidth = Math.Max(1F, evidence.TemplateWidth);
            float sourceHeight = Math.Max(1F, evidence.TemplateHeight);
            float scale = Math.Min((width - (margin * 2F)) / sourceWidth, (height - (margin * 2F)) / sourceHeight);
            float offsetX = (width - (sourceWidth * scale)) / 2F;
            float offsetY = (height - (sourceHeight * scale)) / 2F;
            using Pen framePen = new Pen(Color.FromArgb(110, 155, 178), 1F);
            using Pen axisPen = new Pen(Color.FromArgb(70, 126, 148), 1F)
            {
                DashStyle = DashStyle.Dash
            };
            graphics.DrawRectangle(framePen, offsetX, offsetY, sourceWidth * scale, sourceHeight * scale);
            graphics.DrawLine(
                axisPen,
                offsetX + (evidence.ModelCenter.X * scale),
                offsetY,
                offsetX + (evidence.ModelCenter.X * scale),
                offsetY + (sourceHeight * scale));
            graphics.DrawLine(
                axisPen,
                offsetX,
                offsetY + (evidence.ModelCenter.Y * scale),
                offsetX + (sourceWidth * scale),
                offsetY + (evidence.ModelCenter.Y * scale));
            using Brush pointBrush = new SolidBrush(Color.LimeGreen);
            float pointSize = Math.Max(2F, Math.Min(4F, scale * 0.9F));
            foreach (PointF point in evidence.ModelPoints)
            {
                float x = offsetX + (point.X * scale);
                float y = offsetY + (point.Y * scale);
                graphics.FillEllipse(pointBrush, x - (pointSize / 2F), y - (pointSize / 2F), pointSize, pointSize);
            }

            DrawCaption(
                graphics,
                string.Format(CultureInfo.CurrentCulture, OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.ModelFormat"), evidence.TemplateWidth, evidence.TemplateHeight, evidence.ModelPoints.Count),
                width,
                height);
            return preview;
        }

        private static Bitmap CreateCandidatePreview(Bitmap sourceImage, EdgeBasedMatchingDiagnosticEvidence evidence, IReadOnlyList<MatchingPose> retainedPoses)
        {
            Bitmap preview = sourceImage == null
                ? new Bitmap(640, 420, PixelFormat.Format24bppRgb)
                : new Bitmap(sourceImage);
            using Graphics graphics = Graphics.FromImage(preview);
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            if (sourceImage == null)
            {
                graphics.Clear(Color.FromArgb(18, 32, 38));
            }

            float thickness = Math.Max(2F, Math.Min(preview.Width, preview.Height) / 180F);
            using Pen roiPen = new Pen(Color.DeepSkyBlue, thickness)
            {
                DashStyle = DashStyle.Dash
            };
            graphics.DrawRectangle(
                roiPen,
                evidence.SearchRoi.X,
                evidence.SearchRoi.Y,
                evidence.SearchRoi.Width,
                evidence.SearchRoi.Height);
            DrawCandidate(
                graphics,
                evidence,
                evidence.StrongestSpatialAlternative,
                Color.Orange,
                OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.Alternative"),
                thickness);
            if (retainedPoses == null)
            {
                DrawCandidate(graphics, evidence, evidence.SelectedCandidate, Color.LimeGreen, GetSelectedCandidateLabel(evidence.State), thickness);
            }
            else
            {
                DrawRetainedCenters(graphics, retainedPoses, thickness);
            }

            return preview;
        }

        private static void DrawRetainedCenters(Graphics graphics, IReadOnlyList<MatchingPose> poses, float thickness)
        {
            RectangleF image = graphics.VisibleClipBounds;
            float arm = Math.Clamp(thickness * 1.5F, 3F, 6F);
            using Pen crossPen = new Pen(Color.LimeGreen, thickness);
            using Brush foreground = new SolidBrush(Color.LimeGreen);
            using Brush background = new SolidBrush(Color.FromArgb(230, 12, 28, 32));
            using Font font = new Font("Segoe UI", Math.Max(9F, thickness * 3F), FontStyle.Bold, GraphicsUnit.Pixel);
            List<RectangleF> occupiedLabels = new List<RectangleF>();
            foreach (MatchingPose pose in poses)
            {
                PointF center = new PointF(pose.Center.X, pose.Center.Y);
                if (!image.Contains(center)) { continue; }
                DrawCross(graphics, crossPen, center, arm);

                string id = pose.Index.ToString(CultureInfo.CurrentCulture);
                SizeF textSize = graphics.MeasureString(id, font);
                float w = textSize.Width + 2F;
                float h = textSize.Height;
                float gap = arm + 1F;
                RectangleF[] positions =
                {
                    new RectangleF(center.X + gap, center.Y - gap - h, w, h),
                    new RectangleF(center.X - gap - w, center.Y - gap - h, w, h),
                    new RectangleF(center.X + gap, center.Y + gap, w, h),
                    new RectangleF(center.X - gap - w, center.Y + gap, w, h)
                };
                foreach (RectangleF position in positions)
                {
                    if (!image.Contains(position) || occupiedLabels.Any(other => other.IntersectsWith(position))) { continue; }
                    graphics.FillRectangle(background, position);
                    graphics.DrawString(id, font, foreground, position.X + 1F, position.Y);
                    occupiedLabels.Add(position);
                    break;
                }
            }
        }

        private static void DrawCandidate(
            Graphics graphics,
            EdgeBasedMatchingDiagnosticEvidence evidence,
            EdgeBasedMatchingCandidateDiagnostic candidate,
            Color color,
            string label,
            float thickness)
        {
            if (candidate == null)
            {
                return;
            }

            using Pen boundsPen = new Pen(color, thickness);
            graphics.DrawRectangle(
                boundsPen,
                candidate.Bounds.X,
                candidate.Bounds.Y,
                candidate.Bounds.Width,
                candidate.Bounds.Height);
            DrawCross(graphics, boundsPen, candidate.Center, Math.Max(6F, thickness * 3F));

            double radians = candidate.Angle * Math.PI / 180D;
            double cos = Math.Cos(radians);
            double sin = Math.Sin(radians);
            float modelScale = (float)Math.Max(0.0001D, candidate.Scale);
            using Brush modelBrush = new SolidBrush(Color.FromArgb(190, color));
            foreach (PointF modelPoint in evidence.ModelPoints)
            {
                double localX = (modelPoint.X - evidence.ModelCenter.X) * modelScale;
                double localY = (modelPoint.Y - evidence.ModelCenter.Y) * modelScale;
                float x = candidate.Center.X + (float)((localX * cos) - (localY * sin));
                float y = candidate.Center.Y + (float)((localX * sin) + (localY * cos));
                graphics.FillEllipse(modelBrush, x - 1F, y - 1F, 2F, 2F);
            }

            using Font font = new Font("Segoe UI", Math.Max(9F, thickness * 3F), FontStyle.Bold, GraphicsUnit.Pixel);
            using Brush textBrush = new SolidBrush(color);
            SizeF size = graphics.MeasureString(label, font);
            RectangleF image = graphics.VisibleClipBounds;
            if (size.Width + 4F <= image.Width && size.Height + 4F <= image.Height)
            {
                float x = Math.Clamp(candidate.Bounds.X, 2F, image.Width - size.Width - 2F);
                float y = Math.Clamp(candidate.Bounds.Y - size.Height - 2F, 2F, image.Height - size.Height - 2F);
                graphics.DrawString(label, font, textBrush, x, y);
            }
        }

        private static void DrawCross(Graphics graphics, Pen pen, PointF point, float size)
        {
            graphics.DrawLine(pen, point.X - size, point.Y, point.X + size, point.Y);
            graphics.DrawLine(pen, point.X, point.Y - size, point.X, point.Y + size);
        }

        private static string GetSelectedCandidateLabel(string state)
        {
            if (string.Equals(state, "NoMatch", StringComparison.OrdinalIgnoreCase))
            {
                return OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.Bestobservedbelowgate");
            }

            if (string.Equals(state, "Ambiguous", StringComparison.OrdinalIgnoreCase))
            {
                return OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.Rejectedprimaryhypothesis");
            }

            return OpenVisionLanguageService.T("PipelineReview.MatcherDiagnostics.Label.Selected");
        }

        private static void DrawCaption(Graphics graphics, string text, int width, int height)
        {
            using Font font = new Font("Segoe UI", 10F, FontStyle.Bold, GraphicsUnit.Pixel);
            using Brush background = new SolidBrush(Color.FromArgb(205, 12, 28, 32));
            using Brush foreground = new SolidBrush(Color.White);
            SizeF size = graphics.MeasureString(text, font);
            float y = Math.Max(2F, height - size.Height - 8F);
            graphics.FillRectangle(background, 4F, y - 2F, Math.Min(width - 8F, size.Width + 8F), size.Height + 4F);
            graphics.DrawString(text, font, foreground, 8F, y);
        }

        private static string CreateEvidenceId(
            EdgeBasedMatchingDiagnosticEvidence evidence,
            IReadOnlyDictionary<string, double> metrics,
            Bitmap sourceImage,
            IReadOnlyList<MatchingPose> poses)
        {
            string canonical = string.Join(
                "|",
                "EdgeBasedMatchingDiagnostics",
                evidence.State ?? string.Empty,
                evidence.Reason ?? string.Empty,
                evidence.ErrorCode ?? string.Empty,
                FormatRectangle(evidence.SearchRoi, CultureInfo.InvariantCulture),
                evidence.TemplateWidth.ToString(CultureInfo.InvariantCulture),
                evidence.TemplateHeight.ToString(CultureInfo.InvariantCulture),
                string.Join(";", evidence.ModelPoints.Select(point => string.Format(
                    CultureInfo.InvariantCulture,
                    "{0:0.###},{1:0.###}",
                    point.X,
                    point.Y))),
                FormatCandidateCanonical(evidence.SelectedCandidate),
                FormatCandidateCanonical(evidence.StrongestSpatialAlternative),
                string.Join(
                    ";",
                    (metrics ?? new Dictionary<string, double>())
                        .Where(metric =>
                            metric.Key.StartsWith("Model.", StringComparison.Ordinal)
                            || metric.Key.StartsWith("Candidate.", StringComparison.Ordinal)
                            || metric.Key.StartsWith("UniqueMatch.", StringComparison.Ordinal))
                        .OrderBy(metric => metric.Key, StringComparer.Ordinal)
                        .Select(metric => string.Format(
                            CultureInfo.InvariantCulture,
                            "{0}={1:0.###############}",
                            metric.Key,
                            metric.Value))),
                ComputeBitmapSha256(sourceImage));
            if (poses.Count > 0)
            {
                canonical += "|" + string.Join(";", poses.Select(FormatPoseCanonical));
            }

            return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(canonical)));
        }

        private static string FormatPoseCanonical(MatchingPose pose)
        {
            string roi = pose.SearchRoi is OpenCvSharp.Rect bounds
                ? FormattableString.Invariant($"{bounds.X},{bounds.Y},{bounds.Width},{bounds.Height}")
                : string.Empty;
            return FormattableString.Invariant(
                $"{pose.Index},{pose.SearchRoiIndex},{roi},{pose.Center.X:R},{pose.Center.Y:R},{pose.Angle:R},{pose.Scale:R},{pose.Score:R},{pose.EdgeScore:R},{pose.ImageScore:R},{pose.FinalScore:R},{pose.ScoreMargin:R},{(pose.PolarityReversed ? 1 : 0)}");
        }

        private static string FormatCandidateCanonical(EdgeBasedMatchingCandidateDiagnostic candidate)
        {
            if (candidate == null)
            {
                return "none";
            }

            return string.Format(
                CultureInfo.InvariantCulture,
                "{0:0.###############},{1:0.###############},{2:0.###############},{3:0.###############},{4:0.###############},{5:0.###############},{6:0.###############},{7:0.###############},{8:0.###############}",
                candidate.Score,
                candidate.Angle,
                candidate.Scale,
                candidate.Center.X,
                candidate.Center.Y,
                candidate.Bounds.X,
                candidate.Bounds.Y,
                candidate.Bounds.Width,
                candidate.Bounds.Height);
        }

        private static string ComputeBitmapSha256(Bitmap image)
        {
            if (image == null)
            {
                return new string('0', 64);
            }

            using MemoryStream stream = new MemoryStream();
            image.Save(stream, ImageFormat.Png);
            return Convert.ToHexString(SHA256.HashData(stream.ToArray()));
        }
    }
}
