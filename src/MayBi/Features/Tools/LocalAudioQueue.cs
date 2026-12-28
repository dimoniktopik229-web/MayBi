using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace MayBi;

internal sealed class LocalAudioQueue(string firstTrack)
{
    internal static readonly string[] Extensions = [".mp3", ".wav", ".wma", ".m4a", ".aac"];
    private static readonly string[] AdditionalPlaybackExtensions = [".flac", ".ogg", ".opus"];
    internal static bool IsAudio(string path)
    {
        string extension = Path.GetExtension(path);
        return Extensions.Contains(extension, StringComparer.OrdinalIgnoreCase) ||
            AdditionalPlaybackExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase);
    }

    private readonly List<string> paths = [firstTrack];
    internal IReadOnlyList<string> Paths => paths;
    internal int Index { get; private set; }
    internal string Current => paths[Index];

    internal void Append(IEnumerable<string> added)
    {
        foreach (string path in added)
        {
            if (IsAudio(path) && !paths.Contains(path, StringComparer.OrdinalIgnoreCase)) paths.Add(path);
        }
    }

    internal bool Select(int index)
    {
        if (index < 0 || index >= paths.Count) return false;
        Index = index;
        return true;
    }

    internal bool Move(int index, int direction)
    {
        int next = index + direction;
        if (index < 0 || index >= paths.Count || next < 0 || next >= paths.Count) return false;
        string current = Current;
        (paths[index], paths[next]) = (paths[next], paths[index]);
        Index = paths.IndexOf(current);
        return true;
    }

    internal bool Remove(int index)
    {
        if (paths.Count <= 1 || index < 0 || index >= paths.Count) return false;
        paths.RemoveAt(index);
        if (index < Index) Index--;
        Index = Math.Min(Index, paths.Count - 1);
        return true;
    }
}
