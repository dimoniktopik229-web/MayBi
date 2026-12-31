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
    private readonly List<RunDialogEntry> entries = [];
    internal IReadOnlyList<RunDialogEntry> Entries => entries;
    internal IReadOnlyList<string> Commands => entries.Select(entry => entry.Text).ToArray();

    internal RunDialogHistory(string? directory, IEnumerable<string>? samples = null, string file = "run-history.local.json")
    {
        this.file = directory == null ? null : Path.Combine(directory, file);
        var saved = (samples ?? []).Select(text => new RunDialogEntry(text));
        if (this.file != null)
        {
            try { saved = Read(LocalHistoryStorage.Read<JsonElement>(this.file, MaxFileBytes)); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException) { }
        }
        entries.AddRange(saved.Where(entry => RunDialogCommand.ValidText(entry.Text)).DistinctBy(entry => entry.Text, StringComparer.Ordinal).Take(MaxEntries));
    }

    // Older versions saved plain strings, without the time of the last start.
    private static RunDialogEntry[] Read(JsonElement saved) => saved.ValueKind != JsonValueKind.Array ? [] :
        saved.EnumerateArray().Select(item => item.ValueKind == JsonValueKind.String
            ? new RunDialogEntry(item.GetString() ?? "")
            : item.ValueKind == JsonValueKind.Object ? item.Deserialize<RunDialogEntry>() ?? new("") : new("")).ToArray();

    internal bool Update(string? command, DateTime? now = null)
    {
        if (command == null) entries.Clear();
        else if (RunDialogCommand.ValidText(command))
        {
            entries.RemoveAll(entry => entry.Text == command);
            entries.Insert(0, new(command, now ?? DateTime.Now));
            if (entries.Count > MaxEntries) entries.RemoveAt(MaxEntries);
        }

        if (file == null) return true;
        try { LocalHistoryStorage.Write(file, entries); return true; }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { return false; }
    }
}
