using OpenVisionLab.Core;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace OpenVisionLab
{
    internal enum WorkspaceImageProblem
    {
        /// <summary>파일에서 알 수 있는 문제가 없습니다. 실제 디코드는 이어서 시도합니다.</summary>
        None,
        /// <summary>가로×세로 픽셀 수가 작업공간 상한을 넘습니다.</summary>
        TooLarge,
        /// <summary>JPEG가 끝 표식까지 저장되지 않았습니다.</summary>
        TruncatedJpeg,
        /// <summary>경로가 Windows 이미지 라이브러리가 열 수 있는 길이를 넘습니다.</summary>
        PathTooLong,
        /// <summary>위 경우가 아니며 원인을 알 수 없는 불러오기 실패입니다.</summary>
        Unreadable
    }

    /// <summary>
    /// 작업공간에 이미지를 올리기 전에 파일 헤더·구조만으로 열 수 없거나 열면 안 되는 이미지를 걸러 냅니다.
    /// 디코드 전에 판단하므로 초대형 이미지가 UI 스레드와 메모리를 쓰기 전에 거절할 수 있습니다.
    /// </summary>
    internal static class OpenVisionWorkspaceImageAdmission
    {
        // 실측: 18792×19859(373 MP) 한 장을 열면 개인 메모리가 약 7.4 GB까지 늘고 UI 스레드가 11초 이상 멈췄다.
        // 12288×12288(151 MP) 설비 이미지는 계속 열 수 있도록 상한을 200 MP로 둔다.
        internal const long MaxPixels = 200_000_000;

        /// <summary>디코드 전에 알 수 있는 문제만 검사합니다(경로 길이, 헤더 크기, JPEG 끝 표식).</summary>
        internal static WorkspaceImageProblem Check(string path, out int width, out int height)
        {
            width = 0;
            height = 0;
            // 작업공간은 GDI+(System.Drawing.Bitmap)로 이미지를 열고, GDI+는 MAX_PATH 이상 경로를 열지 못합니다. WPF 미리보기는
            // 긴 경로도 읽을 수 있어서, 여기서 막지 않으면 목록에는 오르지만 선택하면 열리지 않는 항목이 생깁니다.
            if (OpenVisionImageFileCheck.IsPathAtOrOverWindowsLimit(path)) { return WorkspaceImageProblem.PathTooLong; }
            (int Width, int Height)? size = OpenVisionBitmapImagePreviewFactory.TryReadPixelSizeFromHeader(path);
            if (size.HasValue)
            {
                width = size.Value.Width;
                height = size.Value.Height;
                if ((long)width * height > MaxPixels) { return WorkspaceImageProblem.TooLarge; }
            }

            return OpenVisionImageFileCheck.IsTruncatedJpegFile(path) ? WorkspaceImageProblem.TruncatedJpeg : WorkspaceImageProblem.None;
        }

        /// <summary>불러오기가 실패한 뒤 실패한 경로의 원인을 분류합니다. 검사에 걸리지 않은 실패는 원인을 알 수 없는 실패입니다.</summary>
        internal static WorkspaceImageProblem Classify(string path, out int width, out int height)
        {
            WorkspaceImageProblem problem = Check(path, out width, out height);
            return problem != WorkspaceImageProblem.None ? problem : WorkspaceImageProblem.Unreadable;
        }

        /// <summary>실패한 경로를 원인별로 묶어 사용자에게 보여 줄 문구를 만듭니다.</summary>
        internal static string FormatFailures(IEnumerable<string> paths, bool english)
        {
            List<string> sections = new();
            foreach (IGrouping<WorkspaceImageProblem, string> group in paths
                .Where(path => !string.IsNullOrWhiteSpace(path))
                .Select(path => (Path: path, Problem: Classify(path, out int w, out int h), W: w, H: h))
                .GroupBy(item => item.Problem, item => Describe(item.Path, item.Problem, item.W, item.H)))
            {
                sections.Add(Header(group.Key, english) + "\n" + string.Join("\n", group));
            }
            return string.Join("\n\n", sections);
        }

        private static string Header(WorkspaceImageProblem problem, bool english) => problem switch
        {
            WorkspaceImageProblem.TooLarge => english
                ? string.Format(CultureInfo.CurrentCulture, "The image is too large to open (limit {0:N0} megapixels):", MaxPixels / 1_000_000)
                : string.Format(CultureInfo.CurrentCulture, "이미지가 너무 커서 열지 않았습니다(최대 {0:N0}메가픽셀):", MaxPixels / 1_000_000),
            WorkspaceImageProblem.TruncatedJpeg => english
                ? "The JPEG file was not saved to its end (damaged or incomplete). Copy the file again:"
                : "JPEG 파일이 끝까지 저장되지 않았습니다(손상 또는 복사 중단). 파일을 다시 복사해 주세요:",
            WorkspaceImageProblem.PathTooLong => english
                ? string.Format(CultureInfo.CurrentCulture, "The path has {0} or more characters, which the Windows image libraries cannot open. Move the file to a shorter folder path:", OpenVisionImageFileCheck.WindowsPathLimit)
                : string.Format(CultureInfo.CurrentCulture, "경로가 {0}자 이상이라 Windows 이미지 라이브러리가 열 수 없습니다. 더 짧은 폴더 경로로 옮겨 주세요:", OpenVisionImageFileCheck.WindowsPathLimit),
            _ => english
                ? "Image could not be loaded. The file format or image dimensions may be unsupported:"
                : "이미지를 불러올 수 없습니다. 파일 형식 또는 이미지 크기가 지원되지 않을 수 있습니다:"
        };

        private static string Describe(string path, WorkspaceImageProblem problem, int width, int height) => problem switch
        {
            WorkspaceImageProblem.TooLarge => string.Format(CultureInfo.CurrentCulture, "{0} ({1:N0}×{2:N0}, {3:N1} MP)", path, width, height, (double)width * height / 1_000_000d),
            WorkspaceImageProblem.PathTooLong => string.Format(CultureInfo.CurrentCulture, "{0} ({1})", path, path.Length),
            _ => path
        };
    }
}
