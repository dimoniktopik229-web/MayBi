using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace MayBi;

internal enum RunKind { App, Notepad, Console, Folder, Link, Settings, File }

// Text goes into the field and is what gets started; Title is what the row shows.
internal sealed record RunSuggestion(string Text, string Title, string Detail, RunKind Kind);

// Everything the Run window can offer. Only names are compared while typing: folders and programs
// are read in the background, so a sleeping disk or a missing network share never holds the field.
internal sealed class RunSuggestions
{
    internal const int Limit = 5;
    private const StringComparison Ignore = StringComparison.OrdinalIgnoreCase;

    // English names, translated when shown.
    private static readonly (string Text, string Name, RunKind Kind)[] known =
    [
        ("notepad.exe", "Notepad", RunKind.Notepad), ("calc.exe", "Calculator", RunKind.App), ("mspaint.exe", "Paint", RunKind.App),
        ("cmd.exe", "Command Prompt", RunKind.Console), ("powershell.exe", "Windows PowerShell", RunKind.Console), ("wt.exe", "Windows Terminal", RunKind.Console),
        ("explorer.exe", "File Explorer", RunKind.Folder), ("taskmgr.exe", "Task Manager", RunKind.App), ("regedit.exe", "Registry Editor", RunKind.Settings),
        ("control.exe", "Control Panel", RunKind.Settings), ("winver.exe", "About Windows", RunKind.App), ("msconfig.exe", "System Configuration", RunKind.Settings),
        ("msinfo32.exe", "System Information", RunKind.App), ("dxdiag.exe", "DirectX Diagnostic Tool", RunKind.App), ("cleanmgr.exe", "Disk Cleanup", RunKind.App),
        ("snippingtool.exe", "Snipping Tool", RunKind.App), ("mstsc.exe", "Remote Desktop Connection", RunKind.App), ("resmon.exe", "Resource Monitor", RunKind.App),
        ("osk.exe", "On-Screen Keyboard", RunKind.App), ("magnify.exe", "Magnifier", RunKind.App), ("charmap.exe", "Character Map", RunKind.App),
        ("services.msc", "Services", RunKind.Settings), ("devmgmt.msc", "Device Manager", RunKind.Settings), ("diskmgmt.msc", "Disk Management", RunKind.Settings),
        ("compmgmt.msc", "Computer Management", RunKind.Settings), ("eventvwr.msc", "Event Viewer", RunKind.Settings), ("gpedit.msc", "Local Group Policy Editor", RunKind.Settings),
        ("taskschd.msc", "Task Scheduler", RunKind.Settings), ("appwiz.cpl", "Programs and Features", RunKind.Settings), ("ncpa.cpl", "Network Connections", RunKind.Settings),
        ("sysdm.cpl", "System Properties", RunKind.Settings), ("mmsys.cpl", "Sound", RunKind.Settings), ("main.cpl", "Mouse", RunKind.Settings),
        ("powercfg.cpl", "Power Options", RunKind.Settings), ("firewall.cpl", "Windows Firewall", RunKind.Settings), ("timedate.cpl", "Date and time", RunKind.Settings),
        ("ms-settings:", "Windows Settings", RunKind.Settings), ("ms-settings:display", "Display settings", RunKind.Settings), ("ms-settings:sound", "Sound settings", RunKind.Settings),
        ("ms-settings:network", "Network settings", RunKind.Settings), ("ms-settings:bluetooth", "Bluetooth settings", RunKind.Settings), ("ms-settings:windowsupdate", "Windows Update", RunKind.Settings),
        ("ms-settings:appsfeatures", "Installed apps", RunKind.Settings), ("shell:startup", "Startup folder", RunKind.Folder), ("shell:downloads", "Downloads", RunKind.Folder),
        ("shell:appsfolder", "All apps", RunKind.Folder), ("shell:recyclebinfolder", "Recycle Bin", RunKind.Folder), ("shell:fonts", "Fonts", RunKind.Folder),
        ("%TEMP%", "Temporary files", RunKind.Folder), ("%APPDATA%", "App data", RunKind.Folder), ("%LOCALAPPDATA%", "Local app data", RunKind.Folder),
        ("%USERPROFILE%", "User folder", RunKind.Folder), ("%PROGRAMFILES%", "Program files", RunKind.Folder)
    ];

    // Programs registered for Run by their installers, and every name reachable through PATH.
    internal sealed record Catalog(IReadOnlyDictionary<string, string> Apps, IReadOnlySet<string> Commands);
    private static Catalog? catalog;
    internal static Catalog? Loaded => Volatile.Read(ref catalog);
    internal static Task Load() => Task.Run(() =>
    {
        try { WindowsEnvironment.Refresh(); lock (read) Volatile.Write(ref catalog, new(ReadApps(), ReadCommands())); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or System.Security.SecurityException or ArgumentException) { }
    });

    // The list is read at every opening. What did not change on the disk since the last time is not read again.
    private static readonly Dictionary<string, (DateTime Changed, object Value)> read = new(StringComparer.OrdinalIgnoreCase);
    private static T Unchanged<T>(string path, DateTime changed, Func<T> look) where T : class
    {
        if (read.TryGetValue(path, out var known) && known.Changed == changed) return (T)known.Value;
        var value = look();
        read[path] = (changed, value);
        return value;
    }

    private static Dictionary<string, string> ReadApps()
    {
        var apps = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var root in new[] { Registry.CurrentUser, Registry.LocalMachine })
        {
            using var list = root.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\App Paths");
            foreach (string name in list?.GetSubKeyNames() ?? [])
            {
                if (!name.EndsWith(".exe", Ignore) || apps.ContainsKey(name)) continue;
                using var app = list!.OpenSubKey(name);
                string path = Environment.ExpandEnvironmentVariables(app?.GetValue(null) as string ?? "").Trim('"');
                if (path.Length == 0) continue;
                string title = "";
                try { if (File.Exists(path)) title = Unchanged(path, File.GetLastWriteTimeUtc(path), () => FileVersionInfo.GetVersionInfo(path).FileDescription?.Trim() ?? ""); }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException) { }
                apps[name] = title.Length > 0 ? title : Path.GetFileNameWithoutExtension(name);
            }
        }
        return apps;
    }

    private static HashSet<string> ReadCommands()
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string folder in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            try
            {
                if (folder.StartsWith(@"\\", StringComparison.Ordinal)) continue;
                string place = Environment.ExpandEnvironmentVariables(folder);
                // A folder carries the time its list of files last changed.
                names.UnionWith(Unchanged(place, Directory.GetLastWriteTimeUtc(place), () => Directory.EnumerateFiles(place)
                    .Where(file => Path.GetExtension(file).ToLowerInvariant() is ".exe" or ".com" or ".bat" or ".cmd" or ".msc" or ".cpl").Select(file => Path.GetFileName(file)).ToArray()));
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException) { }
        }
        return names;
    }

    // The programs of Windows that are called by this text: by the file, or by the name they have in English or in the language of MayBi.
    // "Installed" adds the programs that gave Windows a short name of their own: «winword», «msedge».
    internal static IEnumerable<(string File, string[] Names, bool ByFile, bool Exact)> Programs(string text, bool installed)
    {
        foreach (var (file, name, _) in known)
        {
            bool panel = file.EndsWith(".cpl", Ignore);
            if (!panel && !file.EndsWith(".exe", Ignore) && !file.EndsWith(".msc", Ignore)) continue;
            // «main.cpl» and the like are only meant when they are written out.
            bool exact = file.Equals(text, Ignore) || !panel && Path.GetFileNameWithoutExtension(file).Equals(text, Ignore);
            bool byFile = exact || !panel && text.Length >= 3 && file.StartsWith(text, Ignore);
            string[] names = [Localization.Text(name), name];
            if (byFile || text.Length >= 3 && names.Any(called => called.StartsWith(text, StringComparison.CurrentCultureIgnoreCase))) yield return (file, names, byFile, exact);
        }
        string own = text.EndsWith(".exe", Ignore) ? text : text + ".exe";
        if (installed && Loaded?.Apps.TryGetValue(own, out string? title) == true && !known.Any(item => item.Text.Equals(own, Ignore))) yield return (own, [title], true, true);
    }

    /// <summary>Where a program called by its file stands, as Windows would look for it, or null.</summary>
    internal static string? Where(string file)
    {
        string system = Environment.GetFolderPath(Environment.SpecialFolder.System);
        foreach (string folder in new[] { system, Environment.GetFolderPath(Environment.SpecialFolder.Windows), Path.Combine(system, @"WindowsPowerShell\v1.0"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\WindowsApps") })
            if (Path.Combine(folder, file) is var path && File.Exists(path)) return path;
        foreach (var root in new[] { Registry.CurrentUser, Registry.LocalMachine })
        {
            using var app = root.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\App Paths\" + file);
            if (Environment.ExpandEnvironmentVariables(app?.GetValue(null) as string ?? "").Trim('"') is { Length: > 0 } path && File.Exists(path)) return path;
        }
        return null;
    }

    // True when Windows can start the text as it is typed, so nothing may be offered in its place.
    internal static bool Complete(string input, IEnumerable<string> history, Catalog? loaded)
    {
        string text = input.Trim();
        if (text.Length == 0 || text[0] is '"' or '%' || RunDialogCommand.PathLike(text) || RunDialogCommand.IsProtocol(text) || loaded == null) return true;
        string target = text.Split(' ', 2)[0];
        if (target.Length != text.Length || history.Contains(text, StringComparer.OrdinalIgnoreCase)) return true;
        return Named(target) || Named(target + ".exe") || Named(target + ".cmd") || Named(target + ".bat") || Named(target + ".com");
        bool Named(string name) => loaded.Commands.Contains(name) || loaded.Apps.ContainsKey(name) || known.Any(item => item.Text.Equals(name, Ignore));
    }

    // The letters that matched, always from the beginning of a word: «note» finds notepad and D:\Notes, not «keynote».
    internal static int Match(string text, string query)
    {
        if (query.Length == 0) return -1;
        for (int at = text.IndexOf(query, Ignore); at >= 0; at = at + 1 < text.Length ? text.IndexOf(query, at + 1, Ignore) : -1)
            if (at == 0 || !char.IsLetterOrDigit(query[0]) || !char.IsLetterOrDigit(text[at - 1])) return at;
        return -1;
    }

    internal static RunSuggestion[] Find(string input, IEnumerable<RunDialogEntry> history, DateTime now, Catalog? loaded = null)
    {
        string query = input.Trim().TrimStart('"');
        if (query.Length == 0) return Recent(history, now, loaded).Take(Limit).ToArray();
        // Typed in the other keyboard layout, «сьв» offers cmd, but only when the letters as they are offer nothing.
        var offered = Offer(query);
        return offered.Length > 0 || query.Length < 3 ? offered : Offer(MayDockLibrarySearch.SwapLayout(query));
        RunSuggestion[] Offer(string query)
        {
            var candidates = Recent(history, now, loaded)
                .Concat(known.Select(item => new RunSuggestion(item.Text, Short(item.Text), Localization.Text(item.Name), item.Kind)))
                .Concat((loaded?.Apps ?? new Dictionary<string, string>()).OrderBy(app => app.Key, StringComparer.OrdinalIgnoreCase)
                    .Select(app => new RunSuggestion(app.Key, Short(app.Key), app.Value, RunKind.App)));
            return candidates.Where(item => !item.Text.Equals(input, StringComparison.Ordinal))
                .Select((item, order) => (Item: item, Order: order, Rank: Rank(item, query)))
                .Where(found => found.Rank < 3).OrderBy(found => found.Rank).ThenBy(found => found.Order).Select(found => found.Item)
                .DistinctBy(item => item.Text, StringComparer.OrdinalIgnoreCase).Take(Limit).ToArray();
        }
    }
    private static int Rank(RunSuggestion item, string query) => item.Text.TrimStart('"').StartsWith(query, Ignore) ? 0 : Match(item.Title, query) >= 0 ? 1 : Match(item.Detail, query) >= 0 ? 2 : 3;

    internal static IEnumerable<RunSuggestion> Recent(IEnumerable<RunDialogEntry> history, DateTime now, Catalog? loaded = null) => history.Select(entry => Describe(entry, now, loaded));

    private static string Short(string text) => text.EndsWith(".exe", Ignore) ? text[..^4] : text;

    private static RunSuggestion Describe(RunDialogEntry entry, DateTime now, Catalog? loaded)
    {
        string text = entry.Text;
        foreach (var item in known) if (item.Text.Equals(text, Ignore) || Short(item.Text).Equals(text, Ignore)) return new(text, Short(text), Localization.Text(item.Name), item.Kind);
        var kind = Kind(text);
        if (kind is RunKind.App or RunKind.Console or RunKind.Notepad)
        {
            string program = text.TrimStart('"').Split(['"', ' '], 2)[0];
            string file = program[(program.LastIndexOfAny(['\\', '/']) + 1)..];
            if (!file.EndsWith(".exe", Ignore)) file += ".exe";
            var match = known.FirstOrDefault(item => item.Text.Equals(file, Ignore));
            if (match.Text != null) return new(text, text, Localization.Text(match.Name), match.Kind);
            if (loaded?.Apps.TryGetValue(file, out string? app) == true) return new(text, Short(text), app, kind);
        }
        string name = Localization.Text(kind switch { RunKind.Folder => "Folder", RunKind.Link => "Link", RunKind.File => "File", RunKind.Settings => "Windows Settings", _ => "Command" });
        if (entry.At is not { } at) return new(text, text, name, kind);
        int days = (now.Date - at.Date).Days;
        string when = days <= 0 ? Localization.Text("today") : days == 1 ? Localization.Text("yesterday") : at.ToString("M", Localization.DisplayCulture);
        return new(text, text, Localization.Format(kind is RunKind.App or RunKind.Console ? "{0}, started {1}" : "{0}, opened {1}", name, when), kind);
    }

    // Judged by the text alone: looking at the disk could wake it up.
    internal static RunKind Kind(string text)
    {
        text = text.Trim();
        if (text.StartsWith("ms-settings:", Ignore)) return RunKind.Settings;
        if (text.StartsWith("shell:", Ignore) || text.StartsWith("::{", StringComparison.Ordinal)) return RunKind.Folder;
        if (RunDialogCommand.IsProtocol(text) || text.StartsWith("www.", Ignore)) return RunKind.Link;
        string path = text[0] == '"' ? text[1..].Split('"')[0] : text;
        string extension;
        try { extension = Path.GetExtension(path).ToLowerInvariant(); } catch (ArgumentException) { extension = ""; }
        if (extension is ".exe" or ".com") return RunKind.App;
        if (extension is ".cmd" or ".bat" or ".ps1") return RunKind.Console;
        if (extension is ".msc" or ".cpl") return RunKind.Settings;
        bool place = RunDialogCommand.PathLike(path) || path.StartsWith('%');
        return !place ? RunKind.App : extension.Length == 0 || extension.Contains(' ') ? RunKind.Folder : extension.StartsWith(".exe ", StringComparison.Ordinal) ? RunKind.App : RunKind.File;
    }

    // Folders and files that continue the path being typed. Runs in the background.
    internal static RunSuggestion[] Paths(string input)
    {
        string typed = input.Trim().Trim('"');
        int split = typed.LastIndexOfAny(['\\', '/']);
        if (split < 0) return [];
        string shown = typed[..(split + 1)], start = typed[(split + 1)..], folder = Environment.ExpandEnvironmentVariables(shown);
        if (!Path.IsPathRooted(folder) || folder is "\\" or "\\\\") return [];
        try
        {
            var options = new EnumerationOptions { IgnoreInaccessible = true, AttributesToSkip = FileAttributes.Hidden | FileAttributes.System, MatchType = MatchType.Simple, MatchCasing = MatchCasing.CaseInsensitive };
            string pattern = start.Replace("*", "").Replace("?", "") + "*";
            var folders = Directory.EnumerateDirectories(folder, pattern, options).Take(Limit).Select(path => Item(path, RunKind.Folder, "Folder")).ToArray();
            var files = folders.Length >= Limit ? [] : Directory.EnumerateFiles(folder, pattern, options).Take(Limit - folders.Length).Select(path => Item(path, null, "File")).ToArray();
            return [.. folders, .. files];
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or System.Security.SecurityException) { return []; }
        RunSuggestion Item(string path, RunKind? kind, string detail)
        {
            string text = shown + Path.GetFileName(path);
            return new(text.Contains(' ') ? "\"" + text + "\"" : text, text, Localization.Text(detail), kind ?? Kind(text));
        }
    }
}
