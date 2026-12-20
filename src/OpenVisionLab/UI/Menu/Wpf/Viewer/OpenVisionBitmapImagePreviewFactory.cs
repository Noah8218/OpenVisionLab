using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;

namespace OpenVisionLab
{
    internal static class OpenVisionBitmapImagePreviewFactory
    {
        private const int MaxPreviewDimension = 1024;

        public static BitmapSource Create(Bitmap image) => Create(image, MaxPreviewDimension);

        public static BitmapSource Create(Bitmap image, int maxDimension)
        {
            if (maxDimension <= 0) { throw new ArgumentOutOfRangeException(nameof(maxDimension)); }
            if (image == null)
            {
                return null;
            }

            int longest = Math.Max(image.Width, image.Height);
            if (longest <= maxDimension)
            {
                return CreateBitmapImage(image);
            }

            double scale = maxDimension / (double)longest;
            int width = Math.Max(1, (int)Math.Round(image.Width * scale));
            int height = Math.Max(1, (int)Math.Round(image.Height * scale));
            using Bitmap preview = new Bitmap(width, height);
            using (Graphics graphics = Graphics.FromImage(preview))
            {
                graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                graphics.DrawImage(image, new Rectangle(0, 0, width, height));
            }

            return CreateBitmapImage(preview);
        }

        public static BitmapSource CreateFromPath(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            {
                throw new FileNotFoundException("The packet overlay file is missing.", path);
            }

            return CreateBitmapSourceFromPath(path, decodePixelWidth: 0);
        }

        public static BitmapImage TryCreateFromPath(string path, int decodePixelWidth)
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            {
                return null;
            }

            try
            {
                return CreateBitmapSourceFromPath(path, decodePixelWidth);
            }
            catch
            {
                return null;
            }
        }

        public static BitmapImage TryCreateFromStream(Stream stream)
        {
            if (stream == null) { return null; }

            try
            {
                BitmapImage image = new BitmapImage();
                image.BeginInit();
                image.CacheOption = BitmapCacheOption.OnLoad;
                image.StreamSource = stream;
                image.EndInit();
                image.Freeze();
                return image;
            }
            catch
            {
                return null;
            }
        }

        public static Bitmap LoadBitmap(string path, string role)
        {
            try
            {
                using FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                using System.Drawing.Image decoded = System.Drawing.Image.FromStream(
                    stream,
                    useEmbeddedColorManagement: false,
                    validateImageData: true);
                return new Bitmap(decoded);
            }
            catch (Exception exception)
            {
                throw new InvalidOperationException(
                    (role ?? "Image") + " image could not be loaded: " + path,
                    exception);
            }
        }

        public static (int Width, int Height) ReadPixelSize(string path)
        {
            BitmapFrame frame = BitmapFrame.Create(
                new Uri(path, UriKind.Absolute),
                BitmapCreateOptions.DelayCreation,
                BitmapCacheOption.OnLoad);
            return (frame.PixelWidth, frame.PixelHeight);
        }

        // 헤더만 읽어 가로·세로를 돌려줍니다. 픽셀은 디코드하지 않으므로 이미지가 커도 시간·메모리가 거의 들지 않습니다.
        // 헤더를 읽지 못하면(손상, 지원하지 않는 형식, 경로 길이 초과) null입니다.
        public static (int Width, int Height)? TryReadPixelSizeFromHeader(string path)
        {
            try
            {
                using FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                BitmapFrame frame = BitmapFrame.Create(
                    stream,
                    BitmapCreateOptions.DelayCreation,
                    BitmapCacheOption.None);
                return (frame.PixelWidth, frame.PixelHeight);
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static BitmapSource CreateBitmapImage(Bitmap image)
        {
            IntPtr hBitmap = IntPtr.Zero;
            try
            {
                hBitmap = image.GetHbitmap();
                BitmapSource source = Imaging.CreateBitmapSourceFromHBitmap(
                    hBitmap,
                    IntPtr.Zero,
                    Int32Rect.Empty,
                    BitmapSizeOptions.FromEmptyOptions());
                source.Freeze();
                return source;
            }
            catch
            {
                return null;
            }
            finally
            {
                if (hBitmap != IntPtr.Zero)
                {
                    DeleteObject(hBitmap);
                }
            }
        }

        private static BitmapImage CreateBitmapSourceFromPath(string path, int decodePixelWidth)
        {
            BitmapImage image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            if (decodePixelWidth > 0)
            {
                image.DecodePixelWidth = decodePixelWidth;
            }

            using FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            image.StreamSource = stream;
            image.EndInit();
            image.Freeze();
            return image;
        }

        [DllImport("gdi32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool DeleteObject(IntPtr handle);
    }
}
