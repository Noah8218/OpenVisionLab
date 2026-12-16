using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Windows.Media;

namespace OpenVisionLab
{
    internal sealed class WorkbenchOverlayAppearanceStore
    {
        private readonly string root;
        private readonly Dictionary<string, WorkbenchViewerOverlayAppearance> cache = new(StringComparer.OrdinalIgnoreCase);

        internal WorkbenchOverlayAppearanceStore(string root) => this.root = root;

        internal WorkbenchViewerOverlayAppearance Read(string scope)
        {
            if (scope == null) return null;
            if (cache.TryGetValue(scope, out var appearance)) return appearance;
            try
            {
                using FileStream file = File.OpenRead(PathFor(scope));
                var saved = JsonSerializer.Deserialize<StoredAppearance>(file);
                if (saved is { Width: >= 1 and <= 8, Opacity: >= .1 and <= 1, Order: >= -10 and <= 10 })
                {
                    Color? color = saved.Argb is uint argb
                        ? Color.FromArgb((byte)(argb >> 24), (byte)(argb >> 16), (byte)(argb >> 8), (byte)argb) : null;
                    appearance = new(color, saved.Width, saved.Opacity, saved.Order);
                }
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
            {
                // An unavailable or malformed display preference falls back to the theme.
            }
            cache[scope] = appearance;
            return appearance;
        }

        internal bool TryWrite(string scope, WorkbenchViewerOverlayAppearance appearance)
        {
            if (scope == null) return false;
            string path = PathFor(scope);
            string temporary = null;
            try
            {
                if (appearance == null)
                {
                    try { File.Delete(path); }
                    catch (DirectoryNotFoundException) { }
                }
                else
                {
                    Directory.CreateDirectory(root);
                    temporary = Path.Combine(root, Guid.NewGuid().ToString("N") + ".tmp");
                    uint? argb = appearance.Color is Color color
                        ? (uint)color.A << 24 | (uint)color.R << 16 | (uint)color.G << 8 | color.B : null;
                    using (FileStream file = new(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    {
                        JsonSerializer.Serialize(file, new StoredAppearance(argb, appearance.Width, appearance.Opacity, appearance.Order));
                        file.Flush(flushToDisk: true);
                    }
                    File.Move(temporary, path, overwrite: true);
                    temporary = null;
                }
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                if (temporary != null)
                {
                    try { File.Delete(temporary); }
                    catch (Exception cleanupError) when (cleanupError is IOException or UnauthorizedAccessException) { }
                }
                return false;
            }
            cache[scope] = appearance;
            return true;
        }

        private string PathFor(string scope) => Path.Combine(root,
            Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(scope.ToUpperInvariant()))) + ".json");

        private sealed record StoredAppearance(uint? Argb, double Width, double Opacity, int Order);
    }
}
