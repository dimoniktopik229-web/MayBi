using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Win32;

namespace MayBi;

internal sealed class LocalMediaAssociation(IExplorerRoutingRegistry registry, string executable, IReadOnlyList<string> extensions)
{
    internal const string ApplicationName = "MayBi Media";
    internal const string ProgId = "MayBi.Media";
    private const string RegisteredApplications = @"Software\RegisteredApplications";
    private const string MediaKey = @"Software\MayBi\Media";
    private const string PreviousDefaults = MediaKey + @"\PreviousDefaults";
    private const string SnapshotInitialized = "Initialized";
    private const string Capabilities = MediaKey + @"\Capabilities";
    private const string FileAssociations = Capabilities + @"\FileAssociations";
    private const string Description = "MayBi local photos, audio and video";
    private const string Type = @"Software\Classes\" + ProgId;
    private const string DefaultIcon = Type + @"\DefaultIcon";
    private const string Shell = Type + @"\shell";
    private const string Open = Shell + @"\open";
    private const string OpenCommand = Open + @"\command";

    private static string Icon(string path) => "\"" + path + "\",0";
    private static string Command(string path) => "\"" + path + "\" --open-media \"%1\"";
    private static ExplorerRoutingValue Value(string data) => ExplorerRoutingValue.From(data, RegistryValueKind.String);

    internal bool HasCandidate() => registry.ReadValue(RegisteredApplications, ApplicationName) == Value(Capabilities);

    // The copy of MayBi that Windows starts for media files, or null when nothing readable is registered.
    internal string? Owner() => Quoted(OpenCommand, "") ?? Quoted(Capabilities, "ApplicationIcon");

    private string? Quoted(string path, string name)
    {
        var value = registry.ReadValue(path, name);
        string text = value.Exists && value.Kind == RegistryValueKind.String ? value.ToObject() as string ?? "" : "";
        int end = text.Length > 1 && text[0] == '"' ? text.IndexOf('"', 1) : -1;
        return end > 1 ? text[1..end] : null;
    }

    internal bool HasPreviousDefaultsSnapshot() => registry.ReadValue(PreviousDefaults, SnapshotInitialized) == Value("1");

    internal void RememberPreviousDefaults(Func<string, string?> readDefault, bool fillMissingOnly = false)
    {
        foreach (string extension in extensions)
        {
            if (fillMissingOnly && PreviousDefault(extension) != null) continue;
            string? previous = ExternalProgId(readDefault(extension));
            if (previous != null) registry.WriteValue(PreviousDefaults, extension, Value(previous));
        }
        registry.WriteValue(PreviousDefaults, SnapshotInitialized, Value("1"));
    }

    internal string? PreviousDefault(string extension)
    {
        var value = registry.ReadValue(PreviousDefaults, extension);
        return value.Exists && value.Kind == RegistryValueKind.String
            ? ExternalProgId(value.ToObject() as string) : null;
    }

    internal static string? ExternalProgId(string? progId)
    {
        const string applications = @"Applications\";
        if (string.IsNullOrWhiteSpace(progId) || progId.Length > 255 ||
            string.Equals(progId, ProgId, StringComparison.OrdinalIgnoreCase)) return null;
        string name = progId.StartsWith(applications, StringComparison.OrdinalIgnoreCase) ? progId[applications.Length..] : progId;
        return name.Length > 0 && name[0] != '.' &&
            !string.Equals(name, "MayBi.exe", StringComparison.OrdinalIgnoreCase) &&
            name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0 ? progId : null;
    }

    internal bool IsRegistered() =>
        HasCandidate() &&
        registry.ReadValue(Capabilities, "ApplicationName") == Value(ApplicationName) &&
        registry.ReadValue(Capabilities, "ApplicationDescription") == Value(Description) &&
        registry.ReadValue(Capabilities, "ApplicationIcon") == Value(Icon(executable)) &&
        registry.ReadValue(OpenCommand, "") == Value(Command(executable)) &&
        extensions.All(extension => registry.ReadValue(FileAssociations, extension) == Value(ProgId));

    internal void Register()
    {
        EnsureAvailable(RegisteredApplications, ApplicationName, Capabilities);
        EnsureAvailable(Capabilities, "ApplicationIcon", Icon(executable));
        EnsureAvailable(OpenCommand, "", Command(executable));

        WriteIfMissing(OpenCommand, "", Command(executable));
        WriteIfMissing(Type, "", ApplicationName);
        WriteIfMissing(DefaultIcon, "", Icon(executable));
        WriteIfMissing(Capabilities, "ApplicationIcon", Icon(executable));
        WriteIfMissing(Capabilities, "ApplicationName", ApplicationName);
        WriteIfMissing(Capabilities, "ApplicationDescription", Description);
        foreach (string extension in extensions) WriteIfMissing(FileAssociations, extension, ProgId);
        WriteIfMissing(RegisteredApplications, ApplicationName, Capabilities);
    }

    internal void WithdrawCandidate()
    {
        if (registry.ReadValue(Capabilities, "ApplicationIcon") != Value(Icon(executable))) return;

        DeleteIfOwned(RegisteredApplications, ApplicationName, Capabilities);
        foreach (string extension in extensions) DeleteIfOwned(FileAssociations, extension, ProgId);
        DeleteIfOwned(Capabilities, "ApplicationName", ApplicationName);
        DeleteIfOwned(Capabilities, "ApplicationDescription", Description);
        DeleteIfOwned(Capabilities, "ApplicationIcon", Icon(executable));
        registry.DeleteKeyIfEmpty(FileAssociations);
        registry.DeleteKeyIfEmpty(Capabilities);
        registry.DeleteKeyIfEmpty(MediaKey);

        // The installed ProgID remains resolvable while Windows may still use it.
    }

    internal void Remove()
    {
        WithdrawCandidate();
        if (registry.ReadValue(OpenCommand, "") != Value(Command(executable))) return;

        DeleteIfOwned(Type, "", ApplicationName);
        DeleteIfOwned(DefaultIcon, "", Icon(executable));
        DeleteIfOwned(OpenCommand, "", Command(executable));
        registry.DeleteKeyIfEmpty(OpenCommand);
        registry.DeleteKeyIfEmpty(Open);
        registry.DeleteKeyIfEmpty(Shell);
        registry.DeleteKeyIfEmpty(DefaultIcon);
        registry.DeleteKeyIfEmpty(Type);
        foreach (string extension in extensions) registry.DeleteValue(PreviousDefaults, extension);
        DeleteIfOwned(PreviousDefaults, SnapshotInitialized, "1");
        registry.DeleteKeyIfEmpty(PreviousDefaults);
        registry.DeleteKeyIfEmpty(MediaKey);
    }

    internal void Repoint(string previousExecutable)
    {
        if (string.Equals(previousExecutable, executable, StringComparison.OrdinalIgnoreCase)) return;

        ReplaceIfOwned(Capabilities, "ApplicationIcon", Icon(previousExecutable), Icon(executable));
        if (registry.ReadValue(OpenCommand, "") != Value(Command(previousExecutable))) return;
        ReplaceIfOwned(DefaultIcon, "", Icon(previousExecutable), Icon(executable));
        ReplaceIfOwned(OpenCommand, "", Command(previousExecutable), Command(executable));
    }

    private void EnsureAvailable(string path, string name, string expected)
    {
        var current = registry.ReadValue(path, name);
        if (current.Exists && current != Value(expected)) throw new IOException("The MayBi media registration is owned by another installation.");
    }

    private void WriteIfMissing(string path, string name, string value)
    {
        if (!registry.ReadValue(path, name).Exists) registry.WriteValue(path, name, Value(value));
    }

    private void DeleteIfOwned(string path, string name, string expected)
    {
        if (registry.ReadValue(path, name) == Value(expected)) registry.DeleteValue(path, name);
    }

    private void ReplaceIfOwned(string path, string name, string previous, string current)
    {
        if (registry.ReadValue(path, name) == Value(previous)) registry.WriteValue(path, name, Value(current));
    }
}
