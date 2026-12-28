using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;

namespace MayBi;

internal static partial class SteamExplorerLibrary
{
    private const string IntegrationFolderName = "Steam Explorer";
    private const string ProviderFolderName = "Steam";
    private const string CollectionMarker = ".maybi-steam-collection";
    private const string CollectionMarkerValue = "MayBi Steam Explorer collection v1";

    internal static SteamExplorerLibraryResult RefreshIntegration(string storeRoot, IEnumerable<string> steamRoots,
        SteamExplorerOptions options, DateTimeOffset now, CancellationToken cancellation = default)
    {
        lock (RefreshGate)
        {
            string[] roots = steamRoots.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            var exclusions = new HashSet<uint>();
            foreach (string token in options.ExcludedAppIds.Split([',', ' ', ';', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
                if (TryAppId(token, out uint id))
                    exclusions.Add(id);

            var installed = ReadInstalledGames(roots, exclusions, cancellation);
            var accountStats = ReadMostRecentSteamAccount(roots);
            var games = installed.Select(game =>
            {
                accountStats.TryGetValue(game.AppId, out var stats);
                bool playedAtInstall = game.LastUpdated > 0 && Math.Abs(stats.LastPlayed - game.LastUpdated) <= 15 * 60;
                long played = playedAtInstall ? game.LastPlayed : Math.Max(game.LastPlayed, stats.LastPlayed);
                return new SteamGameWithStats(game, played, stats.Minutes);
            }).ToArray();

            string root = SteamExplorerStoreDirectory.Resolve(storeRoot);
            string generated = SteamOutputDirectory(root, IntegrationFolderName);
            string library = SteamOutputDirectory(generated, "Library");
            string steam = SteamOutputDirectory(library, ProviderFolderName);
            var icons = new Dictionary<uint, string?>();
            foreach (var game in games)
            {
                cancellation.ThrowIfCancellationRequested();
                icons.Add(game.Game.AppId, SteamExplorerArtwork.GameIcon(game.Game.AppId, game.Game.InstallPath,
                    generated, roots, options.IconStyle == "cover"));
            }

            int count = RefreshGeneratedShortcuts(steam, games, icons, cancellation);
            var collectionPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var (label, members) in SelectCollections(games, options, now))
            {
                string? folder = SteamCollectionFolder(steam, ShortcutName("★ " + label));
                if (folder is null)
                    continue;
                collectionPaths.Add(folder);
                RefreshGeneratedShortcuts(folder, members, icons, cancellation);
            }
            foreach (string folder in Directory.EnumerateDirectories(steam))
                if (!collectionPaths.Contains(folder))
                    RemoveGeneratedCollection(folder);

            return new(options.Layout == "games" ? library : steam, count);
        }
    }

    internal static void RemoveIntegrationShortcuts(string storeRoot)
    {
        lock (RefreshGate)
        {
            if (!Directory.Exists(storeRoot))
                return;
            string root = SteamExplorerStoreDirectory.Resolve(storeRoot);
            foreach (string segment in new[] { IntegrationFolderName, "Library", ProviderFolderName })
            {
                root = Path.Combine(root, segment);
                if (!IsExistingSteamDirectory(root))
                    return;
            }
            CleanGeneratedShortcuts(root, []);
            foreach (string folder in Directory.EnumerateDirectories(root))
                RemoveGeneratedCollection(folder);
        }
    }

    internal static string NodeDisplayName(SteamExplorerOptions options) => options.Layout != "games" ? "Steam"
        : string.IsNullOrWhiteSpace(options.GamesName) ? Localization.Text("Games") : options.GamesName;

    internal static bool IsIntegrationFolder(string storeRoot, string target)
    {
        string root = SteamExplorerStoreDirectory.Resolve(storeRoot);
        string dedicated = Path.Combine(root, IntegrationFolderName);
        string library = Path.Combine(dedicated, "Library");
        string steam = Path.Combine(library, ProviderFolderName);
        bool isLibrary = target.Equals(library, StringComparison.OrdinalIgnoreCase);
        return (isLibrary || target.Equals(steam, StringComparison.OrdinalIgnoreCase)) &&
            IsExistingSteamDirectory(dedicated) && IsExistingSteamDirectory(library) &&
            (isLibrary || IsExistingSteamDirectory(steam));
    }

    private sealed record SteamGameWithStats(SteamGame Game, long LastPlayed, long Minutes);
    private readonly record struct SteamLocalStats(long LastPlayed, long Minutes);

    private static IEnumerable<(string, SteamGameWithStats[])> SelectCollections(
        SteamGameWithStats[] games, SteamExplorerOptions options, DateTimeOffset now)
    {
        long nowSeconds = now.ToUnixTimeSeconds();
        long recentThreshold = now.AddDays(-options.RecentDays).ToUnixTimeSeconds();
        long staleThreshold = now.AddMonths(-options.StaleMonths).ToUnixTimeSeconds();
        var collectionChoices = new (bool Enabled, string Label, Func<IEnumerable<SteamGameWithStats>> Members)[]
        {
            (options.ShowRecent, Localization.Text("Recently played"),
                () => games.Where(game => game.LastPlayed >= recentThreshold && game.LastPlayed <= nowSeconds)),
            (options.ShowNeverPlayed, Localization.Text("Never played"),
                () => games.Where(game => game.LastPlayed == 0 && game.Minutes == 0)),
            (options.ShowStale, Localization.Format("Not played for {0} months", options.StaleMonths),
                () => games.Where(game => game.LastPlayed > 0 && game.LastPlayed < staleThreshold)),
            (options.ShowBiggest, Localization.Text("Largest games"),
                () => games.Where(game => game.Game.SizeOnDisk > 0).OrderByDescending(game => game.Game.SizeOnDisk)
                    .ThenBy(game => game.Game.AppId).Take(options.BiggestCount)),
            (options.ShowUpdates, Localization.Text("Update pending"),
                () => games.Where(game => game.Game.UpdatePending))
        };
        foreach (var (enabled, label, members) in collectionChoices)
            if (enabled && members().ToArray() is { Length: > 0 } items)
                yield return (label, items);
    }

    private static Dictionary<uint, SteamLocalStats> ReadMostRecentSteamAccount(string[] roots)
    {
        var statistics = new Dictionary<uint, SteamLocalStats>();
        var file = roots.Where(Directory.Exists).Select(root => Path.Combine(root, "userdata"))
            .Where(Directory.Exists).SelectMany(root => Directory.EnumerateDirectories(root).Take(256))
            .Where(account => TryAppId(Path.GetFileName(account), out _))
            .Select(account => new FileInfo(Path.Combine(account, "config", "localconfig.vdf")))
            .Where(candidate => candidate.Exists && candidate.Length <= 24 * 1024 * 1024)
            .OrderByDescending(candidate => candidate.LastWriteTimeUtc).FirstOrDefault();
        if (file is null)
            return statistics;

        string configuration;
        try { configuration = File.ReadAllText(file.FullName); }
        catch (IOException) { return statistics; }
        catch (UnauthorizedAccessException) { return statistics; }

        var parents = new List<string>();
        string? key = null;
        foreach (var match in VdfTokens().EnumerateMatches(configuration))
        {
            var token = configuration.AsSpan(match.Index, match.Length);
            switch (token[0])
            {
                case '/':
                    break;
                case '{':
                    if (parents.Count >= 64)
                        return statistics;
                    parents.Add(key ?? "");
                    key = null;
                    break;
                case '}':
                    if (parents.Count == 0)
                        return statistics;
                    parents.RemoveAt(parents.Count - 1);
                    key = null;
                    break;
                case '"':
                    string value = token[1..^1].ToString();
                    if (key is null)
                    {
                        key = value;
                        continue;
                    }
                    if (parents.Count >= 2 && parents[^2].Equals("apps", StringComparison.OrdinalIgnoreCase) &&
                        TryAppId(parents[^1], out uint id))
                    {
                        var stats = statistics.GetValueOrDefault(id);
                        if (key.Equals("LastPlayed", StringComparison.OrdinalIgnoreCase))
                            statistics[id] = stats with { LastPlayed = ReadSteamNumber(value) };
                        else if (key.Equals("Playtime", StringComparison.OrdinalIgnoreCase))
                            statistics[id] = stats with { Minutes = ReadSteamNumber(value) };
                    }
                    key = null;
                    break;
            }
        }
        return statistics;
    }

    private static int RefreshGeneratedShortcuts(string folder, SteamGameWithStats[] games,
        Dictionary<uint, string?> icons, CancellationToken cancellation)
    {
        var keep = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var names = games.GroupBy(game => ShortcutName(game.Game.Name), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.Count(), StringComparer.OrdinalIgnoreCase);
        foreach (var game in games.OrderBy(game => game.Game.AppId))
        {
            cancellation.ThrowIfCancellationRequested();
            uint id = game.Game.AppId;
            string stem = ShortcutName(game.Game.Name);
            if (names[stem] > 1)
                stem += " [" + id.ToString(CultureInfo.InvariantCulture) + "]";
            string path = Path.Combine(folder, stem + ".url");
            if (!EnsureShortcut(path, id, icons[id]))
            {
                path = Path.Combine(folder, stem + " (" + id.ToString(CultureInfo.InvariantCulture) + " MayBi).url");
                if (!EnsureShortcut(path, id, icons[id]))
                    continue;
            }
            if (game.LastPlayed is > 0 and <= 253402300799)
            {
                DateTime lastPlayed = DateTimeOffset.FromUnixTimeSeconds(game.LastPlayed).UtcDateTime;
                if (File.GetLastWriteTimeUtc(path) != lastPlayed)
                    File.SetLastWriteTimeUtc(path, lastPlayed);
            }
            DateTime installed = Directory.GetCreationTimeUtc(game.Game.InstallPath);
            if (installed.Year >= 1980 && File.GetCreationTimeUtc(path) != installed)
                File.SetCreationTimeUtc(path, installed);
            keep.Add(path);
        }
        CleanGeneratedShortcuts(folder, keep);
        return keep.Count;
    }

    private static void CleanGeneratedShortcuts(string folder, HashSet<string> keep)
    {
        foreach (string path in Directory.EnumerateFiles(folder, "*.url"))
            if (!keep.Contains(path) && ReadOwnedShortcut(path).HasValue)
                File.Delete(path);
    }

    private static string SteamOutputDirectory(string parent, string name)
    {
        string path = Path.Combine(parent, name);
        if (!IsExistingSteamDirectory(path))
        {
            Directory.CreateDirectory(path);
            RejectReparsePoint(path);
        }
        return path;
    }

    private static bool IsExistingSteamDirectory(string path)
    {
        try
        {
            var attributes = File.GetAttributes(path);
            if ((attributes & FileAttributes.ReparsePoint) != 0)
                throw new IOException("The MayBi Steam shortcut folder cannot be a redirected folder.");
            if ((attributes & FileAttributes.Directory) == 0)
                throw new IOException("The MayBi Steam shortcut path is not a directory.");
            return true;
        }
        catch (FileNotFoundException) { return false; }
        catch (DirectoryNotFoundException) { return false; }
    }

    private static string? SteamCollectionFolder(string parent, string name)
    {
        string path = Path.Combine(parent, name);
        if (Directory.Exists(path))
            return IsOwnedCollection(path) ? path : null;
        SteamOutputDirectory(parent, name);
        string marker = Path.Combine(path, CollectionMarker);
        using (var file = new FileStream(marker, FileMode.CreateNew))
        using (var writer = new StreamWriter(file))
            writer.Write(CollectionMarkerValue);
        File.SetAttributes(marker, FileAttributes.Hidden);
        return path;
    }

    private static bool IsOwnedCollection(string path)
    {
        if (!Path.GetFileName(path).StartsWith("★ ", StringComparison.Ordinal) ||
            (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
            return false;
        var marker = new FileInfo(Path.Combine(path, CollectionMarker));
        return marker.Exists && marker.Length == CollectionMarkerValue.Length &&
            (marker.Attributes & FileAttributes.ReparsePoint) == 0 && File.ReadAllText(marker.FullName) == CollectionMarkerValue;
    }

    private static void RemoveGeneratedCollection(string path)
    {
        if (!IsOwnedCollection(path))
            return;
        CleanGeneratedShortcuts(path, []);
        string marker = Path.Combine(path, CollectionMarker);
        if (Directory.EnumerateFileSystemEntries(path).All(entry => entry.Equals(marker, StringComparison.OrdinalIgnoreCase)))
        {
            File.Delete(marker);
            Directory.Delete(path);
        }
    }
}
