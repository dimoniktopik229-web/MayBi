using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace MayBi;

internal sealed class RunDialogHistory
{
    private const int MaxEntries = 24;
    private const int MaxFileBytes = MaxEntries * RunDialogCommand.MaxLength * 6 + 1024;
    private readonly string? file;
    private readonly List<string> commands = [];
    internal IReadOnlyList<string> Commands => commands;

    internal RunDialogHistory(string? directory, IEnumerable<string>? samples = null)
    {
        file = directory == null ? null : Path.Combine(directory, "run-history.local.json");
        if (file != null)
        {
            try { samples = LocalHistoryStorage.Read<string[]>(file, MaxFileBytes); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException) { }
        }
        commands.AddRange((samples ?? []).Where(RunDialogCommand.ValidText).Distinct(StringComparer.Ordinal).Take(MaxEntries));
    }

    internal bool Update(string? command)
    {
        if (command == null) commands.Clear();
        else if (RunDialogCommand.ValidText(command))
        {
            commands.Remove(command);
            commands.Insert(0, command);
            if (commands.Count > MaxEntries) commands.RemoveAt(MaxEntries);
        }

        if (file == null) return true;
        string temporary = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            if (File.Exists(file) && (File.GetAttributes(file) & FileAttributes.ReparsePoint) != 0) return false;
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                JsonSerializer.Serialize(stream, commands);
                stream.Flush(true);
            }
            File.Move(temporary, file, overwrite: true);
            return true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            try { File.Delete(temporary); }
            catch (Exception cleanupError) when (cleanupError is IOException or UnauthorizedAccessException) { }
            return false;
        }
    }
}
