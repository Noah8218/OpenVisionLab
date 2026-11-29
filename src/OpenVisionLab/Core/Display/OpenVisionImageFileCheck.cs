using System;
using System.IO;

namespace OpenVisionLab.Core
{
    /// <summary>
    /// 이미지를 디코드하기 전에 파일 자체로 알 수 있는 문제를 검사합니다. 앱의 작업공간 열기와
    /// 러너가 같은 판단을 쓰도록 이미지 라이브러리에 의존하지 않고 파일 바이트만 읽습니다.
    /// </summary>
    public static class OpenVisionImageFileCheck
    {
        // Windows 이미지 라이브러리(GDI+, OpenCV imread)는 MAX_PATH(260, 끝 NUL 포함)를 넘는 경로를 열지 못합니다.
        public const int WindowsPathLimit = 260;

        public static bool IsPathAtOrOverWindowsLimit(string path)
        {
            if (string.IsNullOrEmpty(path)) { return false; }
            try { return Path.GetFullPath(path).Length >= WindowsPathLimit; }
            catch (Exception) { return path.Length >= WindowsPathLimit; }
        }

        /// <summary>확장자가 .jpg/.jpeg이고 끝 표식이 없는 파일이면 true입니다.</summary>
        public static bool IsTruncatedJpegFile(string path)
        {
            string extension = Path.GetExtension(path);
            return (string.Equals(extension, ".jpg", StringComparison.OrdinalIgnoreCase) || string.Equals(extension, ".jpeg", StringComparison.OrdinalIgnoreCase))
                && IsJpegTruncated(path);
        }

        /// <summary>
        /// 러너와 로그에 쓰는 영어 원인 문구입니다. 디코드 전 검사에 걸린 문제나 경로 길이 문제가 없으면 빈 문자열입니다.
        /// <paramref name="loadFailed"/>가 true일 때만 경로 길이를 원인으로 봅니다(경로가 길어도 열리는 환경이 있기 때문입니다).
        /// </summary>
        public static string DescribeProblem(string path, bool loadFailed)
        {
            if (IsTruncatedJpegFile(path)) { return "the JPEG file is truncated (end marker missing)"; }
            if (loadFailed && IsPathAtOrOverWindowsLimit(path))
            {
                return "the path has " + Path.GetFullPath(path).Length + " characters; Windows image libraries cannot open paths of "
                    + WindowsPathLimit + " or more characters";
            }
            return string.Empty;
        }

        /// <summary>
        /// JPEG 파일이 끝 표식(EOI, FF D9)까지 저장됐는지 확인합니다. 디코더(libjpeg, GDI+, WPF)는 중간에 잘린
        /// JPEG를 오류 없이 앞부분만 그린 이미지로 돌려주므로, 디코드 결과만으로는 손상을 알 수 없습니다.
        /// JPEG가 아니거나(첫 두 바이트가 FF D8이 아님) 파일을 읽을 수 없으면 false를 돌려 디코더에 판단을 맡깁니다.
        /// </summary>
        public static bool IsJpegTruncated(string path)
        {
            try
            {
                using FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 1, FileOptions.SequentialScan);
                JpegByteReader reader = new JpegByteReader(stream);
                if (reader.Next() != 0xFF || reader.Next() != 0xD8) { return false; }

                while (true)
                {
                    int value = reader.Next();
                    if (value < 0) { return true; }
                    if (value != 0xFF) { continue; }

                    int marker;
                    do { marker = reader.Next(); } while (marker == 0xFF);
                    if (marker < 0) { return true; }
                    if (marker == 0xD9) { return false; }
                    // 0x00은 엔트로피 데이터의 FF 이스케이프, D0~D7은 재시작 표식, 01·D8은 길이 없는 표식입니다.
                    if (marker == 0x00 || marker == 0x01 || (marker >= 0xD0 && marker <= 0xD8)) { continue; }

                    int high = reader.Next();
                    int low = reader.Next();
                    if (high < 0 || low < 0) { return true; }
                    int length = (high << 8) | low;
                    if (length < 2 || !reader.Skip(length - 2)) { return true; }
                }
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        private sealed class JpegByteReader
        {
            private readonly Stream stream;
            private readonly byte[] buffer = new byte[64 * 1024];
            private int position;
            private int count;

            public JpegByteReader(Stream stream) { this.stream = stream; }

            public int Next()
            {
                if (position >= count && !Fill()) { return -1; }
                return buffer[position++];
            }

            // 길이가 남은 바이트보다 크면 파일이 중간에서 끝난 것입니다.
            public bool Skip(int bytes)
            {
                while (bytes > 0)
                {
                    if (position >= count && !Fill()) { return false; }
                    int step = Math.Min(bytes, count - position);
                    position += step;
                    bytes -= step;
                }
                return true;
            }

            private bool Fill()
            {
                count = stream.Read(buffer, 0, buffer.Length);
                position = 0;
                return count > 0;
            }
        }
    }
}
