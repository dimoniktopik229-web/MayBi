using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace MayBi;

internal sealed record SteamExplorerLibraryResult(string FolderPath, int GameCount);

internal static partial class SteamExplorerLibrary
{
    private const string ShortcutPrefix = "[InternetShortcut]\r\nURL=steam://rungameid/";
    private const string ShortcutSuffix = "\r\n[MayBi]\r\nSteamExplorerLibrary=1\r\n";
    private const uint FullyInstalled = 4;
    private const uint SteamCommonRedistributables = 228980;
    private static readonly object RefreshGate = new();

    internal static SteamExplorerLibraryResult Refresh(string storeRoot, CancellationToken cancellation = default)
        => Refresh(storeRoot, WallpaperLibraryService.InstalledSteamRoots(), cancellation);

    internal static SteamExplorerLibraryResult Refresh(string storeRoot, IEnumerable<string> steamRoots,
        CancellationToken cancellation = default)
    {
        lock (RefreshGate)
        {
            var games = ReadInstalledGames(steamRoots, [SteamCommonRedistributables], cancellation);
            string folder = GetOutputFolder(storeRoot);
            var keep = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var game in games.OrderBy(item => item.AppId))
            {
                cancellation.ThrowIfCancellationRequested();
                string stem = $"{ShortcutName(game.Name)} [{game.AppId.ToString(CultureInfo.InvariantCulture)}]";
                string path = Path.Combine(folder, stem + ".url");
                if (!EnsureShortcut(path, game.AppId))
                {
                    path = Path.Combine(folder, stem + " (MayBi).url");
                    if (!EnsureShortcut(path, game.AppId))
                        continue;
                }
                keep.Add(path);
            }

            foreach (string path in Directory.EnumerateFiles(folder, "*.url"))
            {
                cancellation.ThrowIfCancellationRequested();
                if (!keep.Contains(path) && ReadOwnedShortcut(path).HasValue)
                    File.Delete(path);
            }
            return new(folder, keep.Count);
        }
    }

    private sealed record SteamGame(uint AppId, string Name, string InstallPath, long SizeOnDisk,
        long LastPlayed, long LastUpdated, bool UpdatePending);

    private static SteamGame[] ReadInstalledGames(IEnumerable<string> roots, HashSet<uint> exclusions, CancellationToken cancellation)
    {
        var games = new Dictionary<uint, SteamGame>();
        foreach (string root in WallpaperLibraryService.SteamLibraries(roots))
        {
            cancellation.ThrowIfCancellationRequested();
            string apps = Path.Combine(root, "steamapps");
            if (!Directory.Exists(apps))
                continue;

            // A disconnected or locked library is skipped instead of aborting the whole refresh.
            string[] manifests;
            try { manifests = Directory.GetFiles(apps, "appmanifest_*.acf"); }
            catch (IOException) { continue; }
            catch (UnauthorizedAccessException) { continue; }
            foreach (string manifest in manifests)
            {
                cancellation.ThrowIfCancellationRequested();
                string idText = Path.GetFileNameWithoutExtension(manifest)["appmanifest_".Length..];
                if (!TryAppId(idText, out uint id) || exclusions.Contains(id) || games.ContainsKey(id))
                    continue;
                try
                {
                    if (ReadInstalledGame(manifest, apps, id) is { } game)
                        games.Add(id, game);
                }
                catch (IOException) { /* Steam may be moving or replacing this manifest. */ }
                catch (UnauthorizedAccessException) { }
            }
        }
        return games.Values.ToArray();
    }

    private static SteamGame? ReadInstalledGame(string manifest, string apps, uint id)
    {
        using var file = new FileStream(manifest, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        long length = file.Length;
        if (length > 256 * 1024)
            return null;
        byte[] encoded = new byte[(int)length];
        file.ReadExactly(encoded);

        var fields = ReadAppState(Encoding.UTF8.GetString(encoded));
        if (!fields.TryGetValue("appid", out string? appId) || !TryAppId(appId, out uint actualId) || actualId != id ||
            !fields.TryGetValue("StateFlags", out string? state) || !TryAppId(state, out uint flags) || (flags & FullyInstalled) == 0 ||
            !fields.TryGetValue("name", out string? name) || string.IsNullOrWhiteSpace(name) ||
            !fields.TryGetValue("installdir", out string? directory) || string.IsNullOrWhiteSpace(directory) ||
            directory is "." or ".." || directory.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            return null;
        string installPath = Path.Combine(apps, "common", directory);
        return Directory.Exists(installPath)
            ? new(id, name, installPath, ReadSteamNumber(fields, "SizeOnDisk"),
                ReadSteamNumber(fields, "LastPlayed"), ReadSteamNumber(fields, "LastUpdated"), (flags & 2) != 0)
            : null;
    }

    private static long ReadSteamNumber(Dictionary<string, string> fields, string name)
        => fields.TryGetValue(name, out string? value) ? ReadSteamNumber(value) : 0;

    private static long ReadSteamNumber(string value)
        => long.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out long result) ? result : 0;

    private static Dictionary<string, string> ReadAppState(string manifest)
    {
        var fields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var tokens = VdfTokens().EnumerateMatches(manifest);
        string? key = null;
        int depth = 0;
        foreach (var match in tokens)
        {
            var token = manifest.AsSpan(match.Index, match.Length);
            switch (token[0])
            {
                case '/':
                    break;
                case '{':
                    if (depth == 0 && !string.Equals(key, "AppState", StringComparison.OrdinalIgnoreCase))
                        return fields;
                    depth++;
                    key = null;
                    break;
                case '}':
                    if (--depth <= 0)
                        return fields;
                    key = null;
                    break;
                case '"' when depth <= 1:
                    string value = token[1..^1].ToString().Replace("\\\"", "\"").Replace("\\\\", "\\");
                    if (key == null)
                        key = value;
                    else
                    {
                        fields.TryAdd(key, value);
                        key = null;
                    }
                    break;
            }
        }
        fields.Clear();
        return fields;
    }

    private static string GetOutputFolder(string storeRoot)
    {
        string root = SteamExplorerStoreDirectory.Resolve(storeRoot);
        return SteamOutputDirectory(root, "Steam Games");
    }

    private static void RejectReparsePoint(string path)
    {
        if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
            throw new IOException("The MayBi Steam shortcut folder cannot be a redirected folder.");
    }

    private static string ShortcutName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        string clean = string.Concat(name.Select(character =>
            char.IsControl(character) || char.GetUnicodeCategory(character) == UnicodeCategory.Format ||
            Array.IndexOf(invalid, character) >= 0 ? '_' : character)).Trim(' ', '.');
        if (clean.Length > 96)
            clean = clean[..(char.IsHighSurrogate(clean[95]) ? 95 : 96)].TrimEnd(' ', '.');
        if (clean.Length == 0)
            return "Steam";
        return ReservedWindowsName().IsMatch(clean) ? "_" + clean : clean;
    }

    private static bool EnsureShortcut(string path, uint id, string? iconPath = null)
    {
        string icon = iconPath == null ? "" : "\r\nIconFile=" + iconPath + "\r\nIconIndex=0";
        string content = ShortcutPrefix + id.ToString(CultureInfo.InvariantCulture) + icon + ShortcutSuffix;
        bool exists = File.Exists(path) || Directory.Exists(path);
        if (exists)
        {
            if (ReadOwnedShortcut(path) != id)
                return false;
            if (File.ReadAllText(path) == content)
                return true;
        }

        string temp = Path.Combine(Path.GetDirectoryName(path)!, $".maybi-steam-{Guid.NewGuid():N}.tmp");
        try
        {
            using (var file = new FileStream(temp, FileMode.CreateNew))
            using (var writer = new StreamWriter(file, iconPath == null ? new UTF8Encoding(false) : Encoding.Unicode))
                writer.Write(content);
            try
            {
                if (exists && ReadOwnedShortcut(path) != id)
                    return false;
                File.Move(temp, path, overwrite: exists);
                return true;
            }
            catch (IOException) when (File.Exists(path) || Directory.Exists(path))
            {
                return ReadOwnedShortcut(path) == id;
            }
        }
        finally
        {
            File.Delete(temp);
        }
    }

    private static uint? ReadOwnedShortcut(string path)
    {
        var file = new FileInfo(path);
        if (!file.Exists || file.Length > 4096 || (file.Attributes & FileAttributes.ReparsePoint) != 0)
            return null;
        string content = File.ReadAllText(path);
        if (!content.StartsWith(ShortcutPrefix, StringComparison.Ordinal) ||
            !content.EndsWith(ShortcutSuffix, StringComparison.Ordinal))
            return null;
        ReadOnlySpan<char> body = content.AsSpan(ShortcutPrefix.Length,
            content.Length - ShortcutPrefix.Length - ShortcutSuffix.Length);
        int iconStart = body.IndexOf("\r\nIconFile=", StringComparison.Ordinal);
        if (iconStart >= 0)
        {
            const string index = "\r\nIconIndex=0";
            ReadOnlySpan<char> icon = body[(iconStart + "\r\nIconFile=".Length)..];
            if (!icon.EndsWith(index, StringComparison.Ordinal) || icon[..^index.Length].IndexOfAny('\r', '\n') >= 0)
                return null;
            body = body[..iconStart];
        }
        return TryAppId(body, out uint id) ? id : null;
    }

    private static bool TryAppId(ReadOnlySpan<char> value, out uint id)
        => uint.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out id) && id != 0;

    [GeneratedRegex("""//[^\r\n]*|"(?:(?:\\.)|[^"\\])*"|[{}]""", RegexOptions.CultureInvariant)]
    private static partial Regex VdfTokens();

    [GeneratedRegex(@"^(?:CON|PRN|AUX|NUL|COM[1-9¹²³]|LPT[1-9¹²³])(?:[ .]|$)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ReservedWindowsName();
}
