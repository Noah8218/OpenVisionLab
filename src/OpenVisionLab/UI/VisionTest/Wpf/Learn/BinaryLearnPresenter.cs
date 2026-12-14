using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace OpenVisionLab
{
    /// <summary>Owns the fixed binary-region lessons and their decisions; existing simulation algorithms remain authoritative.</summary>
    internal sealed class BinaryLearnPresenter
    {
        internal enum CellKind { Background, Pending, Rejected, Candidate, Accepted, Region, Contour, Box }

        internal const int ContourAnimationStepCount = 3;
        private readonly int[] morphologySampleValues =
        {
            0, 0, 0, 0, 0,
            0, 255, 255, 255, 0,
            0, 255, 255, 255, 0,
            0, 255, 255, 255, 0,
            255, 0, 0, 0, 0
        };
        private readonly int[] blobSampleValues =
        {
            0, 0, 0, 0, 0, 0,
            0, 255, 255, 0, 255, 0,
            0, 255, 255, 0, 255, 255,
            0, 0, 0, 0, 255, 255,
            255, 0, 0, 0, 0, 0
        };
        private readonly int[] contourSampleValues =
        {
            0, 0, 0, 0, 0, 0, 0,
            0, 255, 255, 255, 255, 0, 0,
            0, 255, 255, 0, 255, 0, 0,
            0, 255, 255, 255, 255, 0, 0,
            0, 0, 0, 0, 0, 0, 255
        };
        private readonly int[] blobLabels;
        private readonly int[] blobAreas;
        private readonly int[] contourLabels;
        private readonly bool[] acceptedContourRegion;
        private readonly bool[] contourPixels;
        private readonly (int MinX, int MinY, int MaxX, int MaxY)? contourBounds;
        private bool[] morphologyResult;
        private string morphologyMode = "Erosion";
        private string contourMode = "Contour";
        private int blobMinimumArea = 3;

        internal BinaryLearnPresenter()
        {
            morphologyResult = OpenVisionLearnBinarySimulationModel.CalculateMorphology(morphologySampleValues, 5, 5, morphologyMode);
            (blobLabels, blobAreas) = OpenVisionLearnBinarySimulationModel.LabelConnectedBlobs(blobSampleValues, 6, 5);
            (int[] labels, int[] areas) = OpenVisionLearnBinarySimulationModel.LabelConnectedBlobs(contourSampleValues, 7, 5);
            contourLabels = labels;
            acceptedContourRegion = labels.Select(label => label > 0 && areas[label - 1] >= 4).ToArray();
            contourPixels = OpenVisionLearnBinarySimulationModel.FindContourPixels(acceptedContourRegion, 7, 5);
            contourBounds = OpenVisionLearnBinarySimulationModel.FindBounds(acceptedContourRegion, 7, 5);
            BlobAnimationStep = blobAreas.Length;
        }

        internal IReadOnlyList<int> MorphologySamples => morphologySampleValues;
        internal IReadOnlyList<int> BlobSamples => blobSampleValues;
        internal IReadOnlyList<int> ContourSamples => contourSampleValues;
        internal IReadOnlyList<bool> MorphologyResult => morphologyResult;
        internal IReadOnlyList<int> BlobLabels => blobLabels;
        internal IReadOnlyList<int> BlobAreas => blobAreas;
        internal int MorphologyAnimationStep { get; private set; } = 25;
        internal int BlobAnimationStep { get; private set; }
        internal int ContourAnimationStep { get; private set; } = ContourAnimationStepCount;
        internal bool IsMorphologyAnimationComplete => MorphologyAnimationStep >= morphologySampleValues.Length;
        internal bool IsBlobAnimationComplete => BlobAnimationStep >= blobAreas.Length;
        internal bool IsContourAnimationComplete => ContourAnimationStep >= ContourAnimationStepCount;
        internal int ActiveMorphologyCellIndex => MorphologyAnimationStep > 0 && !IsMorphologyAnimationComplete ? MorphologyAnimationStep - 1 : -1;
        internal int VisibleBlobCount => Math.Max(0, Math.Min(BlobAnimationStep, blobAreas.Length));
        internal int BlobCandidateCount => blobAreas.Length;
        internal int BlobMinimumArea => blobMinimumArea;
        internal int AcceptedBlobCount => blobAreas.Count(area => area >= blobMinimumArea);

        internal string MorphologyFormulaText => morphologyMode switch
        {
            "Dilation" => OpenVisionLanguageService.T("Learn.BinaryLearnPresenter.Text01"),
            "Opening" => OpenVisionLanguageService.T("Learn.BinaryLearnPresenter.Text02"),
            "Closing" => OpenVisionLanguageService.T("Learn.BinaryLearnPresenter.Text03"),
            _ => OpenVisionLanguageService.T("Learn.BinaryLearnPresenter.Text04")
        };

        internal string MorphologyMeaningText => morphologyMode switch
        {
            "Dilation" => OpenVisionLanguageService.T("Learn.BinaryLearnPresenter.Text05"),
            "Opening" => OpenVisionLanguageService.T("Learn.BinaryLearnPresenter.Text06"),
            "Closing" => OpenVisionLanguageService.T("Learn.BinaryLearnPresenter.Text07"),
            _ => OpenVisionLanguageService.T("Learn.BinaryLearnPresenter.Text08")
        };

        internal string MorphologyAnimationStatusText => ActiveMorphologyCellIndex >= 0
            ? string.Format(System.Globalization.CultureInfo.CurrentCulture, OpenVisionLanguageService.T("Learn.Binary.Morphology.CursorStatus"), ActiveMorphologyCellIndex % 5 + 1, ActiveMorphologyCellIndex / 5 + 1, MorphologyAnimationStep, morphologyResult.Length)
            : MorphologyAnimationStep == 0 ? OpenVisionLanguageService.T("Learn.BinaryLearnPresenter.Text10") : OpenVisionLanguageService.T("Learn.BinaryLearnPresenter.Text11");

        internal string BlobMinimumAreaText => blobMinimumArea.ToString(CultureInfo.InvariantCulture) + " px";
        internal string BlobFormulaText => "ResultCount = " + AcceptedBlobCount.ToString(CultureInfo.InvariantCulture)
            + " / Areas: " + string.Join(", ", blobAreas.Select((area, index) => ((char)('A' + index)).ToString() + "=" + area.ToString(CultureInfo.InvariantCulture)));
        internal string BlobMeaningText => OpenVisionLanguageService.T("Learn.BinaryLearnPresenter.Text12") + " "
            + blobMinimumArea.ToString(CultureInfo.InvariantCulture) + OpenVisionLanguageService.T("Learn.BinaryLearnPresenter.Text13");

        internal string BlobAnimationStatusText
        {
            get
            {
                int visibleCount = VisibleBlobCount;
                if (blobAreas.Length == 0)
                    return OpenVisionLanguageService.T("Learn.BinaryLearnPresenter.Text14");
                if (visibleCount == 0)
                    return OpenVisionLanguageService.T("Learn.BinaryLearnPresenter.Text15") + " " + blobAreas.Length.ToString(CultureInfo.InvariantCulture) + OpenVisionLanguageService.T("Learn.BinaryLearnPresenter.Text16");
                if (visibleCount >= blobAreas.Length)
                    return OpenVisionLanguageService.T("Learn.BinaryLearnPresenter.Text17") + " " + AcceptedBlobCount.ToString(CultureInfo.InvariantCulture) + OpenVisionLanguageService.T("Learn.BinaryLearnPresenter.Text18") + " " + blobAreas.Length.ToString(CultureInfo.InvariantCulture);
                int area = blobAreas[visibleCount - 1];
                return OpenVisionLanguageService.T("Learn.BinaryLearnPresenter.Text19") + " " + ((char)('A' + visibleCount - 1)).ToString() + OpenVisionLanguageService.T("Learn.BinaryLearnPresenter.Text20") + " " + area.ToString(CultureInfo.InvariantCulture)
                    + " px · " + (area >= blobMinimumArea ? OpenVisionLanguageService.T("Learn.BinaryLearnPresenter.Text21") : OpenVisionLanguageService.T("Learn.BinaryLearnPresenter.Text22")) + " · " + visibleCount.ToString(CultureInfo.InvariantCulture)
                    + " / " + blobAreas.Length.ToString(CultureInfo.InvariantCulture);
            }
        }

        internal string ContourFormulaText => contourMode switch
        {
            "Bounding box" when contourBounds.HasValue => "BoundingBox = x" + contourBounds.Value.MinX.ToString(CultureInfo.InvariantCulture)
                + ", y" + contourBounds.Value.MinY.ToString(CultureInfo.InvariantCulture)
                + ", w" + (contourBounds.Value.MaxX - contourBounds.Value.MinX + 1).ToString(CultureInfo.InvariantCulture)
                + ", h" + (contourBounds.Value.MaxY - contourBounds.Value.MinY + 1).ToString(CultureInfo.InvariantCulture),
            "Contour + box" => "Contour pixels = " + contourPixels.Count(item => item).ToString(CultureInfo.InvariantCulture) + ", with BoundingBox",
            _ => "Contour pixels = " + contourPixels.Count(item => item).ToString(CultureInfo.InvariantCulture)
        };

        internal string ContourMeaningText => contourMode switch
        {
            "Bounding box" => OpenVisionLanguageService.T("Learn.BinaryLearnPresenter.Text23"),
            "Contour + box" => OpenVisionLanguageService.T("Learn.BinaryLearnPresenter.Text24"),
            _ => OpenVisionLanguageService.T("Learn.BinaryLearnPresenter.Text25")
        };

        internal string ContourAnimationStatusText => ContourAnimationStep switch
        {
            0 => OpenVisionLanguageService.T("Learn.BinaryLearnPresenter.Text26"),
            1 => OpenVisionLanguageService.T("Learn.BinaryLearnPresenter.Text27"),
            2 => OpenVisionLanguageService.T("Learn.BinaryLearnPresenter.Text28"),
            _ => OpenVisionLanguageService.T("Learn.BinaryLearnPresenter.Text29") + " " + contourMode
        };

        // A Morphology topic/mode refresh shows the complete result; Blob and Contour refreshes retain their stage.
        internal void UpdateMorphology(string mode)
        {
            SynchronizeMorphologyMode(mode);
            MorphologyAnimationStep = morphologySampleValues.Length;
        }

        internal void SynchronizeMorphologyMode(string mode)
        {
            morphologyMode = mode;
            morphologyResult = OpenVisionLearnBinarySimulationModel.CalculateMorphology(morphologySampleValues, 5, 5, mode);
        }

        internal void UpdateBlob(double minimumArea) => blobMinimumArea = Math.Max(1, (int)Math.Round(minimumArea));
        internal void UpdateContour(string mode) => contourMode = mode;
        internal void CompleteContourAnimation() => ContourAnimationStep = ContourAnimationStepCount;
        internal void ResetMorphologyAnimation() => MorphologyAnimationStep = 0;
        internal void ResetBlobAnimation() => BlobAnimationStep = 0;
        internal void ResetContourAnimation() => ContourAnimationStep = 0;
        internal void AdvanceMorphologyAnimation() => MorphologyAnimationStep = IsMorphologyAnimationComplete ? 1 : MorphologyAnimationStep + 1;
        internal void AdvanceBlobAnimation() => BlobAnimationStep = blobAreas.Length == 0 ? 0 : IsBlobAnimationComplete ? 1 : BlobAnimationStep + 1;
        internal void AdvanceContourAnimation() => ContourAnimationStep = IsContourAnimationComplete ? 1 : ContourAnimationStep + 1;

        internal bool IsMorphologyCellProcessed(int index) => index < MorphologyAnimationStep;

        internal CellKind GetBlobCellKind(int index)
        {
            int label = blobLabels[index];
            if (label == 0) return CellKind.Background;
            if (label > VisibleBlobCount) return CellKind.Pending;
            if (blobAreas[label - 1] < blobMinimumArea) return CellKind.Rejected;
            return label == 1 ? CellKind.Candidate : CellKind.Accepted;
        }

        internal string GetBlobCellText(int index) => GetBlobCellKind(index) switch
        {
            CellKind.Background => "0",
            CellKind.Pending => ".",
            CellKind.Rejected => "x",
            _ => ((char)('A' + blobLabels[index] - 1)).ToString()
        };

        internal bool IsContourInputHighlighted(int index) => contourLabels[index] > 0 && ContourAnimationStep > 0;
        internal bool IsContourRegionAccepted(int index) => acceptedContourRegion[index];

        internal CellKind GetContourCellKind(int index)
        {
            if (ContourAnimationStep == 0) return CellKind.Background;
            if (contourLabels[index] > 0 && !acceptedContourRegion[index]) return CellKind.Rejected;
            if (!acceptedContourRegion[index]) return CellKind.Background;
            if (ContourAnimationStep == 1) return CellKind.Region;
            if (ContourAnimationStep == 2) return contourPixels[index] ? CellKind.Contour : CellKind.Region;

            bool drawContour = contourMode == "Contour" || contourMode == "Contour + box";
            bool drawBox = contourMode == "Bounding box" || contourMode == "Contour + box";
            bool isBox = contourBounds.HasValue && OpenVisionLearnBinarySimulationModel.IsOnBounds(index, 7, contourBounds.Value);
            if (contourMode == "Contour + box" && drawBox && isBox) return CellKind.Box;
            if (drawContour && contourPixels[index]) return CellKind.Contour;
            return drawBox && isBox ? CellKind.Box : CellKind.Region;
        }

        internal string GetContourCellText(int index) => GetContourCellKind(index) switch
        {
            CellKind.Background => "0",
            CellKind.Rejected => "x",
            CellKind.Contour => "C",
            CellKind.Box => "B",
            _ => "1"
        };

        internal static string MorphologyOpenedTitle => OpenVisionLanguageService.T("Learn.BinaryLearnPresenter.Text30");
        internal static string MorphologyOpenedDetail => OpenVisionLanguageService.T("Learn.BinaryLearnPresenter.Text31");
        internal static string BlobOpenedTitle => OpenVisionLanguageService.T("Learn.BinaryLearnPresenter.Text32");
        internal static string BlobOpenedDetail => OpenVisionLanguageService.T("Learn.BinaryLearnPresenter.Text33");
        internal static string ContourOpenedTitle => OpenVisionLanguageService.T("Learn.BinaryLearnPresenter.Text34");
        internal static string ContourOpenedDetail => OpenVisionLanguageService.T("Learn.BinaryLearnPresenter.Text35");
    }
}
