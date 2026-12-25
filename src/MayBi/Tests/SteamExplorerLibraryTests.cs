using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Microsoft.Win32;

namespace MayBi;

internal static class SteamExplorerLibraryTests
{
    internal static void Run(Action<string, Action> test)
    {
        test("Steam Explorer uses the canonical path of an authorized junctioned profile", () =>
        {
            using var fixture = new WallpaperTests.Fixture();
            string destination = Directory.CreateDirectory(Path.Combine(fixture.Directory, "Destination")).FullName;
            string profile = Path.Combine(fixture.Directory, "MayBi");
            CreateJunction(profile, destination);
            try
            {
                var result = SteamExplorerLibrary.RefreshIntegration(profile, [], SteamExplorerOptions.FromSettings(new Settings()),
                    DateTimeOffset.UtcNow);
                string steamFolder = Path.Combine(destination, "Steam Explorer", "Library", "Steam");
                if (!result.FolderPath.Equals(steamFolder, StringComparison.OrdinalIgnoreCase) ||
                    !SteamExplorerLibrary.IsIntegrationFolder(profile, steamFolder))
                    throw new InvalidOperationException("The canonical folder is not available through the junctioned profile.");
                SteamExplorerLibrary.RemoveIntegrationShortcuts(profile);
                if (!SteamExplorerLibrary.Refresh(profile, []).FolderPath.Equals(Path.Combine(destination, "Steam Games"),
                    StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("The original Steam shortcuts folder did not use the canonical profile.");
            }
            finally { Directory.Delete(profile); }
        });

        test("Steam Explorer refuses a redirected child of the authorized profile", () =>
        {
            using var fixture = new WallpaperTests.Fixture();
            string profile = Directory.CreateDirectory(Path.Combine(fixture.Directory, "MayBi")).FullName;
            string redirect = Directory.CreateDirectory(Path.Combine(fixture.Directory, "Unrelated")).FullName;
            string steam = Path.Combine(profile, "Steam Explorer");
            CreateJunction(steam, redirect);
            try
            {
                ExpectIoException(() => SteamExplorerLibrary.RefreshIntegration(profile, [],
                    SteamExplorerOptions.FromSettings(new Settings()), DateTimeOffset.UtcNow));
                ExpectIoException(() => SteamExplorerLibrary.RemoveIntegrationShortcuts(profile));
                if (Directory.EnumerateFileSystemEntries(redirect).Any())
                    throw new InvalidOperationException("Steam Explorer changed the target of an unauthorized reparse point.");
            }
            finally { Directory.Delete(steam); }
        });

        test("Steam Explorer registration rolls back owned values and preserves later changes", () =>
        {
            var registry = new MemoryRegistry();
            var registration = new SteamExplorerRegistration(registry);
            var top = SteamExplorerRegistration.BuildPlan(@"C:\Test\Steam", "Steam", "top", null);
            var bottom = SteamExplorerRegistration.BuildPlan(@"C:\Test\Games", "Games", "bottom", null);
            if (!registration.Enable(top) || registration.Enable(top) || !registration.Enable(bottom))
                throw new InvalidOperationException("Expected initial registration, idempotence, and layout update.");
            if (registration.RegisteredTargetFolder() != @"C:\Test\Games")
                throw new InvalidOperationException("The Open action would not reach the registered folder.");
            var pin = bottom.Single(value => value.Name == "System.IsPinnedToNameSpaceTree");
            var foreign = ExplorerRoutingValue.From(0, RegistryValueKind.DWord);
            registry.WriteValue(pin.Path, pin.Name, foreign);
            if (registration.RegisteredTargetFolder() is not null || !registration.Disable() ||
                registration.Disable() || registry.ReadValue(pin.Path, pin.Name) != foreign ||
                bottom.Where(value => value != pin).Any(value => registry.ReadValue(value.Path, value.Name).Exists))
                throw new InvalidOperationException("Disable did not remove only the registered MayBi values.");
        });

        test("Steam Explorer registration rolls back an interrupted write and refuses a preexisting GUID", () =>
        {
            var registry = new MemoryRegistry();
            var registration = new SteamExplorerRegistration(registry);
            var plan = SteamExplorerRegistration.BuildPlan(@"C:\Test\Steam", "Steam", "aboveThisPC", null);
            registry.FailOnceOn = plan[4].Path;
            ExpectIoException(() => registration.Enable(plan));
            if (plan.Any(value => registry.ReadValue(value.Path, value.Name).Exists) || registration.Disable())
                throw new InvalidOperationException("Failed registration left active values or a stale journal.");
            registry.WriteValue(plan[0].Path, "Other", ExplorerRoutingValue.From(7, RegistryValueKind.DWord));
            ExpectIoException(() => registration.Enable(plan));
            if (!registry.ReadValue(plan[0].Path, "Other").Exists)
                throw new InvalidOperationException("Registration modified a preexisting namespace key.");
        });

        test("Steam Explorer smart collections follow installed games and draft display options", () =>
        {
            using var fixture = new WallpaperTests.Fixture();
            string steam = Directory.CreateDirectory(Path.Combine(fixture.Directory, "Steam")).FullName;
            string store = Directory.CreateDirectory(Path.Combine(fixture.Directory, "MayBi")).FullName;
            DateTimeOffset now = DateTimeOffset.FromUnixTimeSeconds(1_800_000_000);
            Manifest(steam, "4", "Recent", "Game A", 4, metadata: $"""
                "LastPlayed" "{now.AddDays(-3).ToUnixTimeSeconds()}"
                "SizeOnDisk" "250"
                """);
            Manifest(steam, "5", "New", "Game B", 6, metadata: """
                "SizeOnDisk" "500"
                """);
            Manifest(steam, "6", "Excluded", "Game C", 4);
            var settings = new Settings
            {
                SteamExplorerLayout = "games",
                SteamExplorerShowStale = false,
                SteamExplorerBiggestCount = 1,
                SteamExplorerExcludedAppIds = "6"
            };
            var result = SteamExplorerLibrary.RefreshIntegration(store, [steam],
                SteamExplorerOptions.FromSettings(settings), now);
            var directories = Directory.GetDirectories(Path.Combine(result.FolderPath, "Steam"));
            if (result.GameCount != 2 || directories.Length != 4 ||
                directories.Count(path => Directory.GetFiles(path, "*.url").Length == 1) != 4)
                throw new InvalidOperationException("Expected recent, never played, largest and update collections.");
            settings.SteamExplorerShowRecent = false;
            var next = SteamExplorerLibrary.RefreshIntegration(store, [steam],
                SteamExplorerOptions.FromSettings(settings), now);
            if (Directory.GetDirectories(Path.Combine(next.FolderPath, "Steam")).Length != 3)
                throw new InvalidOperationException("Disabled collection was not removed.");
        });

        test("Steam Explorer library scans both libraries and writes only sanitized Steam shortcuts", () =>
        {
            using var fixture = new WallpaperTests.Fixture();
            string first = Directory.CreateDirectory(Path.Combine(fixture.Directory, "Steam")).FullName;
            string second = Directory.CreateDirectory(Path.Combine(fixture.Directory, "Steam library")).FullName;
            string store = Directory.CreateDirectory(Path.Combine(fixture.Directory, "MayBi")).FullName;
            Manifest(first, "4", "A: B", "Game A", 4);
            Manifest(second, "5", "CON.title", "Game B", 6);
            Manifest(second, "6", "Download", "Game C", 2);
            Manifest(second, "7", "Stale", "Missing game", 4);
            Directory.Delete(Path.Combine(second, "steamapps", "common", "Missing game"));
            Manifest(second, "8", "Unexpected id", "Game D", 4, "9");
            File.WriteAllText(Path.Combine(first, "steamapps", "libraryfolders.vdf"),
                "\"libraryfolders\" { \"1\" { \"path\" \"" + second.Replace("\\", "\\\\") + "\" } }");

            var result = SteamExplorerLibrary.Refresh(store, [first]);
            if (result.GameCount != 2 || !result.FolderPath.StartsWith(store + Path.DirectorySeparatorChar))
                throw new InvalidOperationException("Expected two installed Steam apps under the MayBi store.");
            string[] shortcuts = Directory.GetFiles(result.FolderPath, "*.url");
            if (shortcuts.Length != 2 ||
                !shortcuts.Any(path => File.ReadAllText(path).Contains("URL=steam://rungameid/4\r\n", StringComparison.Ordinal)) ||
                !shortcuts.Any(path => File.ReadAllText(path).Contains("URL=steam://rungameid/5\r\n", StringComparison.Ordinal)))
                throw new InvalidOperationException("Shortcut URL or filtering was incorrect.");
        });

        test("Steam Explorer library refresh drops generated stale links and preserves user files", () =>
        {
            using var fixture = new WallpaperTests.Fixture();
            string steam = Directory.CreateDirectory(Path.Combine(fixture.Directory, "Steam")).FullName;
            string store = Directory.CreateDirectory(Path.Combine(fixture.Directory, "MayBi")).FullName;
            Manifest(steam, "4", "My Game", "Game A", 4);
            Manifest(steam, "5", "Old Game", "Game B", 4);
            var result = SteamExplorerLibrary.Refresh(store, [steam]);
            string userFile = Path.Combine(result.FolderPath, "My Game [4].url");
            const string userContent = "[InternetShortcut]\r\nURL=https://example.com\r\n";
            File.WriteAllText(userFile, userContent);
            File.Delete(Path.Combine(steam, "steamapps", "appmanifest_5.acf"));
            string custom = Path.Combine(result.FolderPath, "notes.txt");
            File.WriteAllText(custom, "keep");

            var refreshed = SteamExplorerLibrary.Refresh(store, [steam]);
            if (refreshed.GameCount != 1 || Directory.GetFiles(result.FolderPath, "*.url").Length != 2 ||
                File.ReadAllText(userFile) != userContent || File.ReadAllText(custom) != "keep")
                throw new InvalidOperationException("Refresh lost a game, overwrote a user file, or kept a stale generated link.");
        });
    }

    private static void ExpectIoException(Action action)
    {
        try { action(); }
        catch (IOException) { return; }
        throw new InvalidOperationException("Expected the registration to fail without changing other values.");
    }

    private static void CreateJunction(string path, string target)
    {
        var process = new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System),
            "WindowsPowerShell", "v1.0", "powershell.exe"))
        {
            CreateNoWindow = true,
            UseShellExecute = false,
            RedirectStandardError = true
        };
        process.ArgumentList.Add("-NoProfile");
        process.ArgumentList.Add("-NonInteractive");
        process.ArgumentList.Add("-Command");
        process.ArgumentList.Add("New-Item -ItemType Junction -Path $env:MAYBI_TEST_JUNCTION -Target $env:MAYBI_TEST_JUNCTION_TARGET -ErrorAction Stop | Out-Null");
        process.Environment["MAYBI_TEST_JUNCTION"] = path;
        process.Environment["MAYBI_TEST_JUNCTION_TARGET"] = target;
        using var child = Process.Start(process) ?? throw new InvalidOperationException("Could not start the junction fixture.");
        string error = child.StandardError.ReadToEnd();
        child.WaitForExit();
        if (child.ExitCode != 0 || (File.GetAttributes(path) & FileAttributes.ReparsePoint) == 0)
            throw new InvalidOperationException("Could not create the junction fixture. " + error);
    }

    internal sealed class MemoryRegistry : IExplorerRoutingRegistry
    {
        private readonly Dictionary<(string Path, string Name), ExplorerRoutingValue> values = [];
        internal string? FailOnceOn { get; set; }

        public bool KeyExists(string path) => values.Keys.Any(key =>
            key.Path == path || key.Path.StartsWith(path + "\\", StringComparison.OrdinalIgnoreCase));
        public ExplorerRoutingValue ReadValue(string path, string name)
            => values.GetValueOrDefault((path, name), ExplorerRoutingValue.Missing);
        public void WriteValue(string path, string name, ExplorerRoutingValue value)
        {
            if (FailOnceOn == path)
            {
                FailOnceOn = null;
                throw new IOException("Synthetic registry write failure.");
            }
            values[(path, name)] = value;
        }
        public void DeleteValue(string path, string name) => values.Remove((path, name));
        public void DeleteKeyIfEmpty(string path) { }
        public void Flush() { }
    }

    private static void Manifest(string root, string id, string name, string directory, uint state,
        string? metadataId = null, string metadata = "")
    {
        string apps = Path.Combine(root, "steamapps");
        Directory.CreateDirectory(Path.Combine(apps, "common", directory));
        File.WriteAllText(Path.Combine(apps, $"appmanifest_{id}.acf"), $$"""
            "AppState"
            {
                "appid" "{{metadataId ?? id}}"
                "name" "{{name}}"
                "StateFlags" "{{state}}"
                "installdir" "{{directory}}"
                {{metadata}}
            }
            """);
    }
}
