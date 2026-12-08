using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using Microsoft.Win32;

namespace MayBi;

internal sealed record ExplorerRoutingValue(bool Exists, RegistryValueKind Kind, string Data)
{
    internal static readonly ExplorerRoutingValue Missing = new(false, RegistryValueKind.None, "");
    internal static ExplorerRoutingValue From(object value, RegistryValueKind kind) => new(true, kind, kind switch
    {
        RegistryValueKind.String or RegistryValueKind.ExpandString => JsonSerializer.Serialize((string)value, ExplorerRoutingJson.Default.String),
        RegistryValueKind.MultiString => JsonSerializer.Serialize((string[])value, ExplorerRoutingJson.Default.StringArray),
        RegistryValueKind.Binary or RegistryValueKind.None => Convert.ToBase64String((byte[])value),
        RegistryValueKind.DWord => JsonSerializer.Serialize((int)value, ExplorerRoutingJson.Default.Int32),
        RegistryValueKind.QWord => JsonSerializer.Serialize((long)value, ExplorerRoutingJson.Default.Int64),
        _ => throw new InvalidDataException("Unsupported registry value kind: " + kind)
    });

    internal object ToObject() => !Exists ? throw new InvalidDataException("A missing value has no data.") : Kind switch
    {
        RegistryValueKind.String or RegistryValueKind.ExpandString => JsonSerializer.Deserialize(Data, ExplorerRoutingJson.Default.String)
            ?? throw new InvalidDataException("Missing registry string."),
        RegistryValueKind.MultiString => JsonSerializer.Deserialize(Data, ExplorerRoutingJson.Default.StringArray)
            ?? throw new InvalidDataException("Missing registry string array."),
        RegistryValueKind.Binary or RegistryValueKind.None => Convert.FromBase64String(Data),
        RegistryValueKind.DWord => JsonSerializer.Deserialize(Data, ExplorerRoutingJson.Default.Int32),
        RegistryValueKind.QWord => JsonSerializer.Deserialize(Data, ExplorerRoutingJson.Default.Int64),
        _ => throw new InvalidDataException("Unsupported registry value kind: " + Kind)
    };
}

// The storage boundary makes the transaction testable without touching the real
// user's associations. Registry values are read without expanding REG_EXPAND_SZ.
internal interface IExplorerRoutingRegistry
{
    bool KeyExists(string path);
    ExplorerRoutingValue ReadValue(string path, string name);
    void WriteValue(string path, string name, ExplorerRoutingValue value);
    void DeleteValue(string path, string name);
    void DeleteKeyIfEmpty(string path);
    void Flush();
}
internal sealed class ExplorerRoutingTransaction(IExplorerRoutingRegistry registry)
{
    internal const string JournalPath = @"Software\MayBi\ExplorerRouting";
    internal const string JournalName = "Transaction";
    private const string Classes = @"Software\Classes\";
    private const string WinE = @"CLSID\{52205fd8-5dfb-447d-801a-d0b52f2e83e1}\shell\opennewwindow\command";

    // Folder and the exact Win+E CLSID are verified against Files upstream:
    // https://github.com/files-community/Files/blob/main/src/Files.App/Assets/FilesOpenDialog/SetFilesAsDefault.reg
    // Directory/Drive are explicit overrides for ordinary filesystem objects.
    // This does not replace Explorer.exe, desktop/taskbar, file dialogs, virtual
    // namespace folders, explicit Explorer launches, or every shell verb.
    private static readonly string[] CommandPaths =
    [
        Classes + @"Folder\shell\open\command", Classes + @"Folder\shell\explore\command",
        Classes + @"Directory\shell\open\command", Classes + @"Directory\shell\explore\command",
        Classes + @"Drive\shell\open\command", Classes + @"Drive\shell\explore\command",
        Classes + WinE
    ];

    internal bool TryEnable(string executable, out string error, string? launcher = null)
    {
        error = "";
        ExplorerRoutingJournal? journal = null;
        try
        {
            executable = ValidateExecutable(executable);
            if (launcher != null) launcher = ValidateLauncher(executable, launcher);
            var previous = ReadJournal();
            if (previous != null)
            {
                if (StringComparer.OrdinalIgnoreCase.Equals(previous.Launcher, launcher) && AllInstalled(previous))
                {
                    if (StringComparer.OrdinalIgnoreCase.Equals(previous.Executable, executable)) return true;
                    if (launcher != null)
                    {
                        // A movable installation only changes the app behind the same shell handler.
                        WriteJournal(previous with { Executable = executable });
                        return true;
                    }
                }
                // Never discard an old backup, including one left by a crash.
                Restore(previous, refuseConflicts: true);
            }
            var values = BuildInstalled(launcher ?? executable).Select(row => row with
            {
                Original = registry.ReadValue(row.Path, row.Name)
            }).ToArray();
            foreach (var row in values)
                if (row.Original.Exists) _ = row.Original.ToObject();
            string[] missingKeys = AssociationKeys().Where(path => !registry.KeyExists(path)).ToArray();
            journal = new ExplorerRoutingJournal(launcher == null ? 1 : 2, executable, values, missingKeys, launcher);

            // Persist the full preimage before the first association write. A
            // crash at any later point leaves enough data for a safe retry.
            WriteJournal(journal);
            foreach (var row in journal.Values)
            {
                if (registry.ReadValue(row.Path, row.Name) != row.Original)
                    throw new IOException("An Explorer association changed during registration: " + row.Path);
                registry.WriteValue(row.Path, row.Name, row.Installed);
            }
            registry.Flush();
            if (!AllInstalled(journal))
                throw new IOException("An Explorer association changed during registration.");
            return true;
        }
        catch (Exception failure)
        {
            error = failure.Message;
            if (journal != null)
            {
                try { Restore(journal, refuseConflicts: false); }
                catch (Exception rollback) { error += " Recovery: " + rollback.Message; }
            }
            return false;
        }
    }

    internal bool TryDisable(out string error)
    {
        error = "";
        try
        {
            var journal = ReadJournal();
            if (journal != null) Restore(journal, refuseConflicts: true);
            return true;
        }
        catch (Exception failure) { error = failure.Message; return false; }
    }

    internal bool IsEnabled(string executable, bool requireLauncherPresent = false)
    {
        try
        {
            var journal = ReadJournal();
            return journal != null && StringComparer.OrdinalIgnoreCase.Equals(journal.Executable, ValidateExecutable(executable)) &&
                (!requireLauncherPresent || journal.Launcher == null || File.Exists(journal.Launcher)) && AllInstalled(journal);
        }
        catch { return false; }
    }

    internal bool ResolveSavedPreference(string executable, bool saved)
    {
        // Uninstall or command-line recovery can clear routing without opening the settings UI.
        // Keep a saved opt-in when a journal still exists, so conflicts remain visible.
        return registry.ReadValue(JournalPath, JournalName).Exists && (saved || IsEnabled(executable));
    }

    internal bool IsRegisteredFor(string executable, string previousExecutable)
    {
        var journal = ReadJournal();
        return journal != null && (StringComparer.OrdinalIgnoreCase.Equals(journal.Executable, executable) ||
            StringComparer.OrdinalIgnoreCase.Equals(journal.Executable, previousExecutable));
    }

    internal string? ResolveLauncherTarget(string launcher)
    {
        var journal = ReadJournal();
        return journal?.Launcher != null && StringComparer.OrdinalIgnoreCase.Equals(journal.Launcher, launcher)
            ? journal.Executable : null;
    }

    private bool AllInstalled(ExplorerRoutingJournal journal) =>
        journal.Values.All(row => registry.ReadValue(row.Path, row.Name) == row.Installed);

    private void WriteJournal(ExplorerRoutingJournal journal)
    {
        registry.WriteValue(JournalPath, JournalName, ExplorerRoutingValue.From(
            JsonSerializer.Serialize(journal, ExplorerRoutingJson.Default.ExplorerRoutingJournal), RegistryValueKind.String));
        registry.Flush();
    }

    private void Restore(ExplorerRoutingJournal journal, bool refuseConflicts)
    {
        // Preflight avoids an ordinary settings restore partially overwriting
        // other associations when another file manager has taken ownership.
        bool Compatible(ExplorerRoutingEntry row)
        {
            var current = registry.ReadValue(row.Path, row.Name);
            return current == row.Installed || current == row.Original;
        }
        if (refuseConflicts && journal.Values.Any(row => !Compatible(row)))
            throw new IOException("Explorer associations were changed by another application. The backup was retained; no associations were restored.");

        bool conflict = false;
        foreach (var row in journal.Values.Reverse())
        {
            var current = registry.ReadValue(row.Path, row.Name);
            if (current == row.Original) continue; // Already restored or never installed.
            if (current != row.Installed) { conflict = true; continue; }
            // Registry APIs offer no compare-and-swap. Recheck directly before
            // each write; a simultaneous third-party write remains a race.
            if (registry.ReadValue(row.Path, row.Name) != row.Installed) { conflict = true; continue; }
            if (row.Original.Exists) registry.WriteValue(row.Path, row.Name, row.Original);
            else registry.DeleteValue(row.Path, row.Name);
        }
        registry.Flush();
        if (conflict || journal.Values.Any(row => registry.ReadValue(row.Path, row.Name) != row.Original))
            throw new IOException("Some Explorer associations changed externally. Their values and the recovery backup were preserved.");
        foreach (string path in journal.MissingKeys.OrderByDescending(path => path.Length)) registry.DeleteKeyIfEmpty(path);
        registry.DeleteValue(JournalPath, JournalName);
        registry.Flush();
        registry.DeleteKeyIfEmpty(JournalPath);
    }

    private ExplorerRoutingJournal? ReadJournal()
    {
        var value = registry.ReadValue(JournalPath, JournalName);
        if (!value.Exists) return null;
        if (value.Kind != RegistryValueKind.String) throw new InvalidDataException("The Explorer recovery backup has an unsupported type.");
        var journal = JsonSerializer.Deserialize((string)value.ToObject(), ExplorerRoutingJson.Default.ExplorerRoutingJournal)
            ?? throw new InvalidDataException("The Explorer recovery backup is empty.");
        string executable = ValidateExecutable(journal.Executable);
        string command = (journal.Version, journal.Launcher) switch
        {
            (1, null) => executable,
            (2, string launcher) => ValidateLauncher(executable, launcher),
            _ => throw new InvalidDataException("The Explorer recovery backup version is unsupported.")
        };
        var expected = BuildInstalled(command);
        if (journal.Values == null || journal.MissingKeys == null ||
            journal.Values.Length != expected.Length ||
            journal.Values.Where((row, index) => row == null || row.Path != expected[index].Path ||
                row.Name != expected[index].Name || row.Installed != expected[index].Installed || row.Original == null).Any() ||
            journal.MissingKeys.Distinct(StringComparer.OrdinalIgnoreCase).Count() != journal.MissingKeys.Length ||
            journal.MissingKeys.Any(path => !AssociationKeys().Contains(path, StringComparer.OrdinalIgnoreCase)))
            throw new InvalidDataException("The Explorer recovery backup is invalid. It was preserved without changing associations.");
        foreach (var row in journal.Values)
            if (row.Original.Exists) _ = row.Original.ToObject();
            else if (row.Original != ExplorerRoutingValue.Missing) throw new InvalidDataException("Invalid absent registry value in recovery backup.");
        return journal;
    }

    private static ExplorerRoutingEntry[] BuildInstalled(string executable) => CommandPaths.SelectMany(path => new[]
    {
        new ExplorerRoutingEntry(path, "", ExplorerRoutingValue.Missing, ExplorerRoutingValue.From(
            "\"" + executable + "\" --open-folder-from-shell" + (path == Classes + WinE ? "" : " \"%1\""), RegistryValueKind.String)),
        new ExplorerRoutingEntry(path, "DelegateExecute", ExplorerRoutingValue.Missing, ExplorerRoutingValue.From("", RegistryValueKind.String))
    }).ToArray();

    private static IEnumerable<string> AssociationKeys() => CommandPaths.SelectMany(path =>
    {
        var parents = new List<string>();
        while (path.Contains('\\'))
        {
            parents.Add(path);
            path = path[..path.LastIndexOf('\\')];
        }
        return parents;
    }).Distinct(StringComparer.OrdinalIgnoreCase);

    private static string ValidateExecutable(string executable)
    {
        if (string.IsNullOrWhiteSpace(executable) || executable.IndexOfAny(['"', '\0', '\r', '\n']) >= 0 || !Path.IsPathFullyQualified(executable))
            throw new ArgumentException("MayBi requires an absolute executable path without command-line characters.");
        return Path.GetFullPath(executable);
    }

    private static string ValidateLauncher(string executable, string launcher)
    {
        launcher = ValidateExecutable(launcher);
        if (StringComparer.OrdinalIgnoreCase.Equals(executable, launcher))
            throw new ArgumentException("The Explorer launcher must be separate from MayBi.exe.");
        return launcher;
    }
}

internal sealed record ExplorerRoutingEntry(string Path, string Name, ExplorerRoutingValue Original, ExplorerRoutingValue Installed);
internal sealed record ExplorerRoutingJournal(int Version, string Executable, ExplorerRoutingEntry[] Values, string[] MissingKeys, string? Launcher = null);

[JsonSerializable(typeof(ExplorerRoutingJournal))]
[JsonSerializable(typeof(string[]))]
[JsonSerializable(typeof(long))]
internal sealed partial class ExplorerRoutingJson : JsonSerializerContext;

internal static partial class ExplorerRoutingRegistration
{
    internal static bool TryDisable(out string error) => Execute(null, null, null, out error);

    internal static bool ResolveSavedPreference(string executable, bool saved)
    {
        try { return new ExplorerRoutingTransaction(new UserExplorerRoutingRegistry()).ResolveSavedPreference(executable, saved); }
        catch { return saved; }
    }

    internal static bool IsEnabled(string executable)
    {
        try
        {
            using var mutex = new Mutex(false, @"Local\MayBi.ExplorerRoutingRegistration");
            bool held;
            try { held = mutex.WaitOne(TimeSpan.FromSeconds(5)); }
            catch (AbandonedMutexException) { held = true; }
            if (!held) return false;
            try { return new ExplorerRoutingTransaction(new UserExplorerRoutingRegistry()).IsEnabled(executable, requireLauncherPresent: true); }
            finally { mutex.ReleaseMutex(); }
        }
        catch { return false; }
    }

    private static bool Execute(string? executable, Func<string>? getLauncher, string? previousExecutable, out string error)
    {
        error = "";
        try
        {
            using var mutex = new Mutex(false, @"Local\MayBi.ExplorerRoutingRegistration");
            bool held;
            try { held = mutex.WaitOne(TimeSpan.FromSeconds(5)); }
            catch (AbandonedMutexException) { held = true; }
            if (!held) { error = "Another MayBi process is changing Explorer associations. Try again."; return false; }
            try
            {
                var registry = new UserExplorerRoutingRegistry();
                var transaction = new ExplorerRoutingTransaction(registry);
                bool enable = executable != null;
                if (enable && previousExecutable != null && !transaction.IsRegisteredFor(executable!, previousExecutable)) return true;
                string? launcher = getLauncher?.Invoke();
                bool needsNotification = enable
                    ? !StringComparer.OrdinalIgnoreCase.Equals(transaction.ResolveLauncherTarget(launcher!), executable) ||
                        !transaction.IsEnabled(executable!)
                    : registry.ReadValue(ExplorerRoutingTransaction.JournalPath, ExplorerRoutingTransaction.JournalName).Exists;
                bool applied = enable ? transaction.TryEnable(executable!, out error, launcher) : transaction.TryDisable(out error);
                if (applied && needsNotification)
                    SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero);
                return applied;
            }
            finally { mutex.ReleaseMutex(); }
        }
        catch (Exception failure) { error = failure.Message; return false; }
    }

    [DllImport("shell32.dll", ExactSpelling = true)]
    private static extern void SHChangeNotify(int eventId, uint flags, IntPtr first, IntPtr second);
}

internal sealed class UserExplorerRoutingRegistry : IExplorerRoutingRegistry
{
    public bool KeyExists(string path)
    {
        using var key = Registry.CurrentUser.OpenSubKey(path, writable: false);
        return key != null;
    }

    public ExplorerRoutingValue ReadValue(string path, string name)
    {
        using var key = Registry.CurrentUser.OpenSubKey(path, writable: false);
        if (key == null || !key.GetValueNames().Contains(name, StringComparer.OrdinalIgnoreCase)) return ExplorerRoutingValue.Missing;
        var value = key.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames)
            ?? throw new IOException("Could not read Explorer registry value: " + path);
        return ExplorerRoutingValue.From(value, key.GetValueKind(name));
    }

    public void WriteValue(string path, string name, ExplorerRoutingValue value)
    {
        using var key = Registry.CurrentUser.CreateSubKey(path, writable: true);
        key.SetValue(name, value.ToObject(), value.Kind);
    }

    public void DeleteValue(string path, string name)
    {
        using var key = Registry.CurrentUser.OpenSubKey(path, writable: true);
        key?.DeleteValue(name, throwOnMissingValue: false);
    }

    public void DeleteKeyIfEmpty(string path)
    {
        using (var key = Registry.CurrentUser.OpenSubKey(path, writable: false))
            if (key == null || key.ValueCount != 0 || key.SubKeyCount != 0) return;
        // DeleteSubKey refuses a newly added child. Registry APIs do not offer
        // atomic deletion conditioned on ValueCount; never delete a subtree.
        Registry.CurrentUser.DeleteSubKey(path, throwOnMissingSubKey: false);
    }

    public void Flush() => Registry.CurrentUser.Flush();
}
