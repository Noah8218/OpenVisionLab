using OpenCvSharp;
using OpenVisionLab.Vision2D.Result;
using OpenVisionLab.Vision2D.Tool;
using System.Drawing;
using System.Runtime.CompilerServices;

namespace OpenVisionLab
{
    internal static class VisionPipelineQrObservation
    {
        private static readonly ConditionalWeakTable<VisionToolResult, StrongBox<VisionToolErrorCode>> readingCodes = new();

        internal static void Capture(VisionToolResult result)
        {
            // The Workbench translates completed observations into no detection or NG and normalizes the tool status.
            readingCodes.Add(result, new StrongBox<VisionToolErrorCode>(result.ErrorCode));
            if (result.ErrorCode is VisionToolErrorCode.QrCodeCountMismatch or VisionToolErrorCode.QrCodeDecodeFailed)
            {
                VisionPipelineJudgment.MarkNg(result, result.Message);
            }

            result.Overlays.Clear();
            foreach (QrCodeCandidate candidate in result.QrCodeReading.Candidates)
            {
                for (int corner = 0; corner < candidate.Corners.Count; corner++)
                {
                    Point2f start = candidate.Corners[corner];
                    Point2f end = candidate.Corners[(corner + 1) % candidate.Corners.Count];
                    result.Overlays.Add(new VisionToolOverlay
                    {
                        Kind = VisionToolOverlayKind.Line,
                        Start = new PointF(start.X, start.Y),
                        End = new PointF(end.X, end.Y)
                    });
                }
            }
        }

        internal static VisionToolErrorCode? GetReadingCode(VisionToolResult result) =>
            result != null && readingCodes.TryGetValue(result, out StrongBox<VisionToolErrorCode> code) ? code.Value : null;
    }
}
