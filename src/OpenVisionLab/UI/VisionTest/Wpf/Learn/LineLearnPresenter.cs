using System;
using System.Collections.Generic;
using System.Globalization;

namespace OpenVisionLab
{
    /// <summary>Owns the Line lessons' stages and presentation; the existing simulation model owns their calculations.</summary>
    internal sealed class LineLearnPresenter
    {
        internal const int AnimationStepCount = 3;
        private OpenVisionLearnLineSimulationModel.EdgeLineEvaluation edge = OpenVisionLearnLineSimulationModel.EvaluateEdgeLine(80);
        private OpenVisionLearnLineSimulationModel.LineDistanceEvaluation distance = OpenVisionLearnLineSimulationModel.EvaluateLineDistance(0.5);

        internal int EdgeLineAnimationStep { get; private set; } = AnimationStepCount;
        internal int LineDistanceAnimationStep { get; private set; } = AnimationStepCount;
        internal double EdgeThreshold { get; private set; } = 80;
        internal double LineDistanceRangeMaximum { get; private set; } = 0.5;
        internal IReadOnlyList<int> EdgeSampleValues => OpenVisionLearnLineSimulationModel.EdgeSampleValues;
        internal int DistanceSampleCount => OpenVisionLearnLineSimulationModel.DistanceLeftEdges.Count;
        internal bool IsEdgeLineAnimationComplete => EdgeLineAnimationStep >= AnimationStepCount;
        internal bool IsLineDistanceAnimationComplete => LineDistanceAnimationStep >= AnimationStepCount;
        internal string EdgeThresholdText => edge.Threshold.ToString(CultureInfo.InvariantCulture) + " GV";
        internal string EdgeLineFormulaText => "Edge = abs(right GV - left GV) >= "
            + edge.Threshold.ToString(CultureInfo.InvariantCulture) + ", LineRun = "
            + edge.BestRun.ToString(CultureInfo.InvariantCulture) + " px";
        internal string EdgeLineMeaningText => edge.BestRun >= 3
            ? OpenVisionLanguageService.T("Learn.LineLearnPresenter.Text01")
            : OpenVisionLanguageService.T("Learn.LineLearnPresenter.Text02");
        internal string EdgeLineAnimationStatusText => EdgeLineAnimationStep switch
        {
            0 => OpenVisionLanguageService.T("Learn.LineLearnPresenter.Text03"),
            1 => OpenVisionLanguageService.T("Learn.LineLearnPresenter.Text04"),
            2 => string.Format(CultureInfo.InvariantCulture, OpenVisionLanguageService.T("Learn.Line.Animation.EdgeThreshold"), edge.Threshold),
            _ => string.Format(CultureInfo.InvariantCulture, OpenVisionLanguageService.T("Learn.Line.Animation.LongestChain"), edge.BestRun)
        };
        internal string LineDistanceRangeMaximumText => LineDistanceRangeMaximum.ToString("0.00", CultureInfo.InvariantCulture) + " px";
        internal string LineDistanceFormulaText => "DistancePxAvg=" + distance.Average.ToString("0.0", CultureInfo.InvariantCulture)
            + ", DistancePxRange=" + distance.Range.ToString(CultureInfo.InvariantCulture)
            + ", DistanceMmAvg=" + distance.AverageMillimeters.ToString("0.000", CultureInfo.InvariantCulture)
            + ", DistanceMmRange=" + distance.RangeMillimeters.ToString("0.000", CultureInfo.InvariantCulture)
            + ", DistanceMmMax=" + distance.MaximumMillimeters.ToString("0.000", CultureInfo.InvariantCulture);
        internal string LineDistanceMeaningText => distance.RangePass
            ? OpenVisionLanguageService.T("Learn.LineLearnPresenter.Text05")
            : OpenVisionLanguageService.T("Learn.LineLearnPresenter.Text06");
        internal string LineDistanceAnimationStatusText => LineDistanceAnimationStep switch
        {
            0 => OpenVisionLanguageService.T("Learn.LineLearnPresenter.Text07"),
            1 => OpenVisionLanguageService.T("Learn.LineLearnPresenter.Text08"),
            2 => string.Format(CultureInfo.InvariantCulture, OpenVisionLanguageService.T("Learn.Line.Animation.AverageDistance"), distance.Average),
            _ => OpenVisionLanguageService.T("Learn.LineLearnPresenter.Text09") + " " + (distance.RangePass ? "OK" : "NG") + ", DistancePxRange = "
                + distance.Range.ToString(CultureInfo.InvariantCulture) + (distance.RangePass ? " <= " : " > ")
                + LineDistanceRangeMaximum.ToString("0.00", CultureInfo.InvariantCulture)
        };

        // Refreshing a topic retains its animation frame; only a manual parameter edit reveals the final frame.
        internal void UpdateEdgeThreshold(double value)
        {
            EdgeThreshold = value;
            edge = OpenVisionLearnLineSimulationModel.EvaluateEdgeLine(value);
        }

        internal void UpdateLineDistanceRangeMaximum(double value)
        {
            LineDistanceRangeMaximum = value;
            distance = OpenVisionLearnLineSimulationModel.EvaluateLineDistance(value);
        }

        internal void ResetEdgeLineAnimation() => EdgeLineAnimationStep = 0;
        internal void ResetLineDistanceAnimation() => LineDistanceAnimationStep = 0;
        internal void CompleteEdgeLineAnimation() => EdgeLineAnimationStep = AnimationStepCount;
        internal void CompleteLineDistanceAnimation() => LineDistanceAnimationStep = AnimationStepCount;
        internal void AdvanceEdgeLineAnimation() => EdgeLineAnimationStep = IsEdgeLineAnimationComplete ? 1 : EdgeLineAnimationStep + 1;
        internal void AdvanceLineDistanceAnimation() => LineDistanceAnimationStep = IsLineDistanceAnimationComplete ? 1 : LineDistanceAnimationStep + 1;

        internal LineLearnCell GetEdgeOutputCell(int index)
        {
            if (EdgeLineAnimationStep == 0)
                return new("-", LineLearnCellRole.Neutral);
            int shade = Math.Min(220, edge.Strengths[index] + 35);
            if (EdgeLineAnimationStep == 1 || !edge.Edges[index])
                return new(edge.Strengths[index].ToString(CultureInfo.InvariantCulture), LineLearnCellRole.Gray, shade);
            return IsLineCandidate(index)
                ? new("L", LineLearnCellRole.Pass)
                : new("E", LineLearnCellRole.Candidate);
        }

        internal LineLearnCellRole? GetEdgeInputHighlight(int index)
        {
            if (EdgeLineAnimationStep < 2 || !edge.Edges[index])
                return null;
            return IsLineCandidate(index) ? LineLearnCellRole.Pass : LineLearnCellRole.Candidate;
        }

        private bool IsLineCandidate(int index) => EdgeLineAnimationStep >= 3 && edge.Edges[index]
            && index % 5 == edge.BestColumn && edge.BestRun >= 3;

        internal LineLearnCell GetDistanceInputCell(int row, int column)
        {
            int left = OpenVisionLearnLineSimulationModel.DistanceLeftEdges[row];
            int right = OpenVisionLearnLineSimulationModel.DistanceRightEdges[row];
            if (column == left)
                return new("L", LineLearnCellRole.Candidate);
            if (column == right)
                return new("R", LineLearnCellRole.Pass);
            return column > left && column < right
                ? new("-", LineLearnCellRole.Gap)
                : new("0", LineLearnCellRole.Gray);
        }

        internal LineLearnCell GetDistanceOutputCell(int index) => LineDistanceAnimationStep switch
        {
            0 => new("-", LineLearnCellRole.Neutral),
            1 => new(distance.Distances[index].ToString(CultureInfo.InvariantCulture) + " px", LineLearnCellRole.Candidate),
            2 => new("avg " + distance.Average.ToString("0.0", CultureInfo.InvariantCulture), LineLearnCellRole.Candidate),
            _ => new(distance.Distances[index].ToString(CultureInfo.InvariantCulture) + " px",
                IsDistanceOutlier(index) ? LineLearnCellRole.Outlier : LineLearnCellRole.Pass)
        };

        internal LineLearnCellRole? GetDistanceInputHighlight(int index)
        {
            if (LineDistanceAnimationStep == 0)
                return null;
            return LineDistanceAnimationStep >= 3 && IsDistanceOutlier(index) ? LineLearnCellRole.Outlier : LineLearnCellRole.Candidate;
        }

        private bool IsDistanceOutlier(int index) => !distance.RangePass && distance.Distances[index] == distance.Maximum;

        internal static string EdgeDetectionToolTitle => OpenVisionLanguageService.T("Learn.LineLearnPresenter.Text10");
        internal static string EdgeDetectionToolDetail => OpenVisionLanguageService.T("Learn.LineLearnPresenter.Text11");
        internal static string EdgeLineToolTitle => OpenVisionLanguageService.T("Learn.LineLearnPresenter.Text12");
        internal static string EdgeLineToolDetail => OpenVisionLanguageService.T("Learn.LineLearnPresenter.Text13");
        internal static string LineDistanceToolTitle => OpenVisionLanguageService.T("Learn.LineLearnPresenter.Text14");
        internal static string LineDistanceToolDetail => OpenVisionLanguageService.T("Learn.LineLearnPresenter.Text15");
    }

    internal enum LineLearnCellRole { Gray, Neutral, Candidate, Pass, Gap, Outlier }

    internal readonly record struct LineLearnCell(string Text, LineLearnCellRole Role, int Gray = 0);
}
