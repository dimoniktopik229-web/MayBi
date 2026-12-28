using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Win32;

namespace MayBi;

internal sealed record SteamExplorerRegistrySetting(string Path, string Name, ExplorerRoutingValue Value);
internal sealed record SteamExplorerRegistryJournal(SteamExplorerRegistrySetting[] Current, SteamExplorerRegistrySetting[]? Pending);

[JsonSerializable(typeof(SteamExplorerRegistryJournal))]
internal sealed partial class SteamExplorerRegistryJson : JsonSerializerContext;

internal sealed class SteamExplorerRegistration(IExplorerRoutingRegistry registry)
{
    internal const string FolderClass = "{1025100A-B056-41D0-9095-C2B7F3D86A61}";
    private const string ClassesPath = @"Software\Classes\CLSID\" + FolderClass;
    private const string ExplorerPath = @"Software\Microsoft\Windows\CurrentVersion\Explorer\";
    private const string NamespacePath = ExplorerPath + @"Desktop\NameSpace\" + FolderClass;
    private const string DesktopHidePath = ExplorerPath + @"HideDesktopIcons\NewStartPanel";
    private const string JournalPath = @"Software\MayBi\SteamExplorer";
    private const string JournalName = "Registration";

    // Public Windows Shell folder instance and navigation pane registration.
    // https://learn.microsoft.com/windows/win32/shell/integrate-cloud-storage
    internal static SteamExplorerRegistrySetting[] BuildPlan(string target, string label, string position, string? icon)
    {
        int sortOrder = position switch
        {
            "top" => 0xFF00,
            "bottom" => 0x7F7F,
            _ => 0x42
        };
        return
        [
            String(ClassesPath, "", label),
            Number(ClassesPath, "System.IsPinnedToNameSpaceTree", 1),
            Number(ClassesPath, "SortOrderIndex", sortOrder),
            icon == null
                ? Expand(ClassesPath + @"\DefaultIcon", "", @"%SystemRoot%\System32\imageres.dll,-3")
                : String(ClassesPath + @"\DefaultIcon", "", icon),
            Expand(ClassesPath + @"\InProcServer32", "", @"%SystemRoot%\System32\shell32.dll"),
            String(ClassesPath + @"\Instance", "CLSID", "{0E5AAE11-A475-4C5B-AB00-C66DE400274E}"),
            Number(ClassesPath + @"\Instance\InitPropertyBag", "Attributes", 0x11),
            String(ClassesPath + @"\Instance\InitPropertyBag", "TargetFolderPath", target),
            Number(ClassesPath + @"\ShellFolder", "FolderValueFlags", 0x28),
            Number(ClassesPath + @"\ShellFolder", "Attributes", unchecked((int)0xF080004D)),
            Number(DesktopHidePath, FolderClass, 1),
            String(NamespacePath, "", label)
        ];
    }

    internal bool Enable(SteamExplorerRegistrySetting[] plan)
    {
        var journal = Read();
        if (journal?.Pending is not null)
        {
            RestorePrevious(journal);
            journal = Read();
        }

        var previous = journal?.Current ?? [];
        if (previous.Length == 0 &&
            (registry.KeyExists(ClassesPath) || registry.KeyExists(NamespacePath) ||
             registry.ReadValue(DesktopHidePath, FolderClass).Exists))
            throw new IOException("The Steam folder registration is already in use.");

        if (previous.Any(setting => ReadValue(setting) != setting.Value))
            throw new IOException("The Steam folder registration changed outside MayBi.");
        if (previous.SequenceEqual(plan))
            return false;

        var transaction = new SteamExplorerRegistryJournal(previous, plan);
        Write(transaction);
        try
        {
            for (int index = 0; index < plan.Length; index++)
            {
                var setting = plan[index];
                var expected = previous.Length == 0 ? ExplorerRoutingValue.Missing : previous[index].Value;
                if (ReadValue(setting) != expected)
                    throw new IOException("The Steam folder registration changed during update.");
                if (expected != setting.Value)
                    registry.WriteValue(setting.Path, setting.Name, setting.Value);
            }
            registry.Flush();
            if (plan.Any(setting => ReadValue(setting) != setting.Value))
                throw new IOException("The Steam folder registration could not be verified.");
            Write(new(plan, null));
            return true;
        }
        catch (Exception registrationError)
        {
            try { RestorePrevious(transaction); }
            catch (Exception rollbackError) { throw new AggregateException(registrationError, rollbackError); }
            throw;
        }
    }

    internal bool Disable()
    {
        var journal = Read();
        if (journal is null)
            return false;

        var recorded = journal.Pending ?? journal.Current;
        for (int index = recorded.Length - 1; index >= 0; index--)
        {
            var setting = recorded[index];
            var actual = ReadValue(setting);
            if (actual == setting.Value || (journal.Current.Length != 0 && actual == journal.Current[index].Value))
                registry.DeleteValue(setting.Path, setting.Name);
        }
        FinishRemoval(recorded);
        return true;
    }

    internal string? RegisteredTargetFolder()
    {
        var journal = Read();
        if (journal is null || journal.Pending is not null || journal.Current.Any(setting => ReadValue(setting) != setting.Value))
            return null;
        return journal.Current.Single(setting => setting.Name == "TargetFolderPath").Value.ToObject() as string;
    }

    private void RestorePrevious(SteamExplorerRegistryJournal transaction)
    {
        var pending = transaction.Pending!;
        if (transaction.Current.Length == 0)
        {
            foreach (var setting in pending.Reverse())
                if (ReadValue(setting) == setting.Value)
                    registry.DeleteValue(setting.Path, setting.Name);
            FinishRemoval(pending);
            return;
        }

        for (int index = pending.Length - 1; index >= 0; index--)
        {
            var setting = pending[index];
            var previous = transaction.Current[index].Value;
            if (setting.Value != previous && ReadValue(setting) == setting.Value)
                registry.WriteValue(setting.Path, setting.Name, previous);
        }
        registry.Flush();
        Write(transaction with { Pending = null });
    }

    private void FinishRemoval(SteamExplorerRegistrySetting[] recorded)
    {
        foreach (string key in recorded.Select(setting => setting.Path).Distinct().Reverse())
            if (key != DesktopHidePath)
                registry.DeleteKeyIfEmpty(key);
        registry.Flush();
        registry.DeleteValue(JournalPath, JournalName);
        registry.DeleteKeyIfEmpty(JournalPath);
        registry.Flush();
    }

    private SteamExplorerRegistryJournal? Read()
    {
        var stored = registry.ReadValue(JournalPath, JournalName);
        if (!stored.Exists)
            return null;
        if (stored.Kind != RegistryValueKind.String || stored.ToObject() is not string json ||
            JsonSerializer.Deserialize(json, SteamExplorerRegistryJson.Default.SteamExplorerRegistryJournal) is not { } journal ||
            journal.Current is null || !ValidPlan(journal.Current, journal.Pending is not null) ||
            journal.Pending is not null && !ValidPlan(journal.Pending, allowEmpty: false))
            throw new IOException("The Steam folder registration record is invalid.");
        return journal;
    }

    private static bool ValidPlan(SteamExplorerRegistrySetting[] plan, bool allowEmpty)
    {
        if (allowEmpty && plan.Length == 0)
            return true;
        var shape = BuildPlan("", "", "aboveThisPC", null);
        return plan.Length == shape.Length && plan.Zip(shape).All(pair =>
            pair.First is { Value.Exists: true } && pair.First.Path == pair.Second.Path && pair.First.Name == pair.Second.Name &&
            (pair.First.Value.Kind == pair.Second.Value.Kind ||
             pair.First.Path == ClassesPath + @"\DefaultIcon" && pair.First.Value.Kind == RegistryValueKind.String));
    }

    private void Write(SteamExplorerRegistryJournal journal)
    {
        string json = JsonSerializer.Serialize(journal, SteamExplorerRegistryJson.Default.SteamExplorerRegistryJournal);
        registry.WriteValue(JournalPath, JournalName, ExplorerRoutingValue.From(json, RegistryValueKind.String));
        registry.Flush();
    }

    private ExplorerRoutingValue ReadValue(SteamExplorerRegistrySetting setting) => registry.ReadValue(setting.Path, setting.Name);
    private static SteamExplorerRegistrySetting String(string path, string name, string data) =>
        new(path, name, ExplorerRoutingValue.From(data, RegistryValueKind.String));
    private static SteamExplorerRegistrySetting Expand(string path, string name, string data) =>
        new(path, name, ExplorerRoutingValue.From(data, RegistryValueKind.ExpandString));
    private static SteamExplorerRegistrySetting Number(string path, string name, int data) =>
        new(path, name, ExplorerRoutingValue.From(data, RegistryValueKind.DWord));
}
