using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace MayBi;

internal static class SteamExplorerArtwork
{
    private static readonly EnumerationOptions SafeEnumeration = new()
    {
        IgnoreInaccessible = true,
        AttributesToSkip = FileAttributes.ReparsePoint
    };
    private static readonly EnumerationOptions CoverEnumeration = new()
    {
        IgnoreInaccessible = true,
        AttributesToSkip = FileAttributes.ReparsePoint,
        RecurseSubdirectories = true,
        MaxRecursionDepth = 2
    };

    internal static string? GameIcon(uint id, string gameDirectory, string outputDirectory,
        string[] roots, bool useCover)
    {
        string appId = id.ToString(CultureInfo.InvariantCulture);
        if (useCover)
        {
            foreach (string root in roots)
            {
                string? picture = FindCover(root, appId);
                if (picture is not null && WriteCoverIcon(picture, outputDirectory) is { } icon)
                    return icon;
            }
        }

        try { return FindExecutable(gameDirectory, 0) ?? FindExecutable(gameDirectory, 1); }
        catch (IOException) { return null; }
        catch (UnauthorizedAccessException) { return null; }
    }

    internal static string? NavigationIcon(string icon, string[] steamRoots)
    {
        if (icon.Length == 0)
        {
            string? steam = steamRoots.Select(root => Path.Combine(root, "steam.exe")).FirstOrDefault(File.Exists);
            return steam is not null && LocalIconPath(steam) ? steam + ",0" : null;
        }

        string value = Environment.ExpandEnvironmentVariables(icon).Trim();
        int comma = value.LastIndexOf(',');
        if (LocalIconPath(value.Trim('"')) && File.Exists(value.Trim('"')))
            return value.Trim('"') + ",0";
        string path = comma >= 0 ? value[..comma].Trim().Trim('"') : value.Trim('"');
        int index = 0;
        if (comma >= 0 && !int.TryParse(value.AsSpan(comma + 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out index))
            return null;
        return LocalIconPath(path) && File.Exists(path) ? path + "," + index.ToString(CultureInfo.InvariantCulture) : null;
    }

    private static string? FindCover(string root, string appId)
    {
        string cache = Path.Combine(root, "appcache", "librarycache");
        string game = Path.Combine(cache, appId);
        string[] candidates =
        [
            Path.Combine(cache, appId + "_library_600x900.jpg"),
            Path.Combine(game, "library_600x900.jpg"),
            Path.Combine(cache, appId + "_header.jpg"),
            Path.Combine(game, "header.jpg")
        ];
        string? obvious = candidates.FirstOrDefault(path => LocalPath(path) && File.Exists(path));
        if (obvious != null || !Directory.Exists(game) ||
            (File.GetAttributes(game) & FileAttributes.ReparsePoint) != 0)
            return obvious;
        return Directory.EnumerateFiles(game, "library_600x900*.jpg", CoverEnumeration).FirstOrDefault(LocalPath)
            ?? Directory.EnumerateFiles(game, "header*.jpg", CoverEnumeration).FirstOrDefault(LocalPath);
    }

    private static string? FindExecutable(string folder, int depth)
    {
        if (!LocalPath(folder) || (File.GetAttributes(folder) & FileAttributes.ReparsePoint) != 0)
            return null;
        var folders = depth == 0 ? [folder] : Directory.EnumerateDirectories(folder, "*", SafeEnumeration).Take(48);
        return folders.SelectMany(current => Directory.EnumerateFiles(current, "*.exe", SafeEnumeration).Take(128))
            .Where(path => LocalIconPath(path) && GoodExecutableName(Path.GetFileNameWithoutExtension(path)))
            .OrderByDescending(path => new FileInfo(path).Length).FirstOrDefault();
    }

    private static bool GoodExecutableName(string stem)
        => !new[] { "unins", "uninstall", "setup", "install", "crash", "redistribut", "vcredist", "dxsetup" }
            .Any(prefix => stem.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));

    private static bool LocalIconPath(string path) => LocalPath(path) &&
        new[] { ".exe", ".ico", ".dll" }.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);

    private static bool LocalPath(string path)
        => path.Length is >= 3 and <= 259 && char.IsAsciiLetter(path[0]) && path[1] == ':' &&
            path[2] is '\\' or '/' && path.IndexOfAny(['\r', '\n', '\0', '"', '%']) < 0;

    private static string? WriteCoverIcon(string picture, string outputDirectory)
    {
        try
        {
            var source = new FileInfo(picture);
            if (source.Length > 12 * 1024 * 1024 || (source.Attributes & FileAttributes.ReparsePoint) != 0)
                return null;

            // The WPF project includes Windows Forms and System.Drawing. A
            // PNG image in an ICO container supports a full-color 256 px icon.
            string cache = Path.Combine(outputDirectory, "CoverCache");
            Directory.CreateDirectory(cache);
            if ((File.GetAttributes(cache) & FileAttributes.ReparsePoint) != 0)
                return null;
            string key = picture + "|" + source.LastWriteTimeUtc.Ticks.ToString(CultureInfo.InvariantCulture) +
                "|" + source.Length.ToString(CultureInfo.InvariantCulture);
            string hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)).AsSpan(0, 12));
            string icon = Path.Combine(cache, "MayBi-" + hash + ".ico");
            if (!LocalIconPath(icon))
                return null;
            if (File.Exists(icon))
                return (File.GetAttributes(icon) & FileAttributes.ReparsePoint) == 0 ? icon : null;

            using var image = ReadCover(picture);
            if (image == null)
                return null;
            if (image.Width is < 1 or > 8192 || image.Height is < 1 or > 8192)
                return null;
            const int size = 256;
            double ratio = size / (double)Math.Max(image.Width, image.Height);
            int width = Math.Max(1, (int)Math.Round(image.Width * ratio));
            int height = Math.Max(1, (int)Math.Round(image.Height * ratio));
            using var canvas = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using (var graphics = Graphics.FromImage(canvas))
            {
                graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                graphics.DrawImage(image, (size - width) / 2, (size - height) / 2, width, height);
            }
            using var png = new MemoryStream();
            canvas.Save(png, ImageFormat.Png);
            string temp = Path.Combine(cache, Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                using (var file = new FileStream(temp, FileMode.CreateNew))
                using (var writer = new BinaryWriter(file))
                {
                    writer.Write((ushort)0); // Reserved.
                    writer.Write((ushort)1); // Icon.
                    writer.Write((ushort)1); // One image.
                    writer.Write(0); // 256 × 256, no palette.
                    writer.Write((ushort)1);
                    writer.Write((ushort)32);
                    writer.Write((int)png.Length);
                    writer.Write(22); // Beginning of the PNG.
                    writer.Write(png.GetBuffer(), 0, (int)png.Length);
                }
                File.Move(temp, icon);
            }
            finally { File.Delete(temp); }
            return icon;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or ExternalException)
        {
            return null;
        }
    }

    private static Image? ReadCover(string path)
    {
        try { return Image.FromFile(path); }
        catch (OutOfMemoryException) { return null; } // GDI+ uses this error for invalid image formats.
    }
}
