using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace MayBi;

internal sealed record RunDialogEntry(string Text, DateTime? At = null);

internal sealed class RunDialogHistory
{
    private const int MaxEntries = 24;
    private const int MaxFileBytes = MaxEntries * RunDialogCommand.MaxLength * 6 + 4096;
    private readonly string? file;
    private readonly WindowsRunList? windows;
    private readonly List<RunDialogEntry> entries = [];
    internal IReadOnlyList<RunDialogEntry> Entries => entries;
    internal IReadOnlyList<string> Commands => entries.Select(entry => entry.Text).ToArray();

    internal RunDialogHistory(string? directory, IEnumerable<string>? samples = null, string file = "run-history.local.json", WindowsRunList? windows = null)
    {
        this.windows = windows;
        this.file = directory == null ? null : Path.Combine(directory, file);
        var saved = (samples ?? []).Select(text => new RunDialogEntry(text));
        if (this.file != null)
        {
            try { saved = Read(LocalHistoryStorage.Read<JsonElement>(this.file, MaxFileBytes)); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException) { }
        }
        entries.AddRange(saved.Where(entry => RunDialogCommand.ValidText(entry.Text)).DistinctBy(entry => entry.Text, StringComparer.Ordinal).Take(MaxEntries));
    }

    // What was started from the Windows window since the last time.
    internal void Join()
    {
        if (windows?.Commands() is not { Length: > 0 } commands) return;
        var joined = Join(entries, commands);
        entries.Clear();
        entries.AddRange(joined);
    }

    // Both lists run from the newest. Every command of MayBi also goes to Windows, so the order there is the true one,
    // unless Windows does not know the last command of MayBi.
    internal static RunDialogEntry[] Join(IReadOnlyList<RunDialogEntry> own, IReadOnlyList<string> windows)
    {
        var same = StringComparer.OrdinalIgnoreCase;
        var other = windows.Select(text => own.FirstOrDefault(entry => same.Equals(entry.Text, text)) ?? new RunDialogEntry(text));
        bool ownFirst = own.Count > 0 && !windows.Contains(own[0].Text, same);
        return (ownFirst ? own.Concat(other) : other.Concat(own)).DistinctBy(entry => entry.Text, same).Take(MaxEntries).ToArray();
    }

    // Older versions saved plain strings, without the time of the last start.
    private static RunDialogEntry[] Read(JsonElement saved) => saved.ValueKind != JsonValueKind.Array ? [] :
        saved.EnumerateArray().Select(item => item.ValueKind == JsonValueKind.String
            ? new RunDialogEntry(item.GetString() ?? "")
            : item.ValueKind == JsonValueKind.Object ? item.Deserialize<RunDialogEntry>() ?? new("") : new("")).ToArray();

    internal bool Update(string? command, DateTime? now = null)
    {
        bool cleared = true;
        if (command == null) { entries.Clear(); cleared = windows?.Clear() != false; }
        else if (RunDialogCommand.ValidText(command))
        {
            entries.RemoveAll(entry => entry.Text == command);
            entries.Insert(0, new(command, now ?? DateTime.Now));
            if (entries.Count > MaxEntries) entries.RemoveAt(MaxEntries);
            windows?.Add(command);
        }

        if (file == null) return cleared;
        try { LocalHistoryStorage.Write(file, entries); return cleared; }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { return false; }
    }
}
