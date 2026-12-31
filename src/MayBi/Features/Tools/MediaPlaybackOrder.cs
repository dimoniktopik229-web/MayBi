using System;
using System.Collections.Generic;
using System.Linq;

namespace MayBi;

// What plays before and after the current track. The order follows the list the playback was started from: the queue,
// one playlist, or a library page as it was shown. Changes of any other list leave it alone.
internal sealed class MediaPlaybackOrder(Random? random = null)
{
    internal enum Source { Page, Queue, Playlist }
    private readonly Random random = random ?? Random.Shared;
    private string[] list = [], order = [];
    // The current track after it was taken out of its list: it holds the place, plays to its end and is never chosen again.
    private string? removed;
    // Started from a search inside the queue or a playlist: tracks outside of that search do not join.
    private bool part, shuffle;
    private Source source;
    private Guid playlist;

    internal bool Started { get; private set; }

    internal void Start(Source from, Guid? id, IEnumerable<string> paths, string? first, bool part = false)
    {
        (source, playlist, this.part, removed, Started) = (from, id ?? Guid.Empty, part, null, true);
        list = paths.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        if (first != null && !list.Contains(first, StringComparer.OrdinalIgnoreCase)) list = [first, .. list];
        Arrange(first);
    }

    internal void Shuffle(bool on, string? current) { shuffle = on; Arrange(current); }

    private void Arrange(string? first)
    {
        order = list.ToArray();
        if (!shuffle) return;
        random.Shuffle(order);
        int index = Find(order, first);
        if (index > 0) (order[0], order[index]) = (order[index], order[0]);
    }

    // After every change of the catalog. A deleted playlist is an empty one: the current track ends, and nothing follows.
    internal void Follow(IReadOnlyList<string> queue, IEnumerable<MediaLibraryPlaylist> playlists, string? current)
    {
        if (source != Source.Page) Replace(source == Source.Queue ? queue : playlists.FirstOrDefault(item => item.Id == playlist)?.Paths ?? [], current);
    }

    // Removed from the whole library, so from every list.
    internal void Remove(string path, string? current) => Replace(list.Where(item => !Same(item, path) && !Same(item, removed)).ToArray(), current);

    private void Replace(IEnumerable<string> changed, string? current)
    {
        if (!Started) return;
        if (part) { var chosen = list.Where(item => !Same(item, removed)).ToHashSet(StringComparer.OrdinalIgnoreCase); changed = changed.Where(chosen.Contains); }
        var next = changed.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        removed = null;
        int place = Find(list, current);
        if (place >= 0 && Find(next, current) < 0)
        {
            var known = next.ToHashSet(StringComparer.OrdinalIgnoreCase);
            string? after = list.Skip(place + 1).FirstOrDefault(known.Contains), before = list.Take(place).LastOrDefault(known.Contains);
            next.Insert(after != null ? Find(next, after) : Find(next, before) + 1, current!);
            removed = current;
        }
        list = next.ToArray();
        if (!shuffle) { order = list.ToArray(); return; }
        // The shuffled rest stays as it was; new tracks join somewhere in it.
        var left = next.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var mixed = order.Where(left.Remove).ToList();
        int played = Find(mixed, current);
        foreach (string added in next.Where(left.Contains)) mixed.Insert(random.Next(played + 1, mixed.Count + 1), added);
        order = mixed.ToArray();
    }

    // The button and the end of a track ask the same question.
    internal string? Next(string? current, bool repeat, Func<string, bool> playable)
    {
        bool Fits(string path) => !Same(path, removed) && playable(path);
        return order.Skip(Find(order, current) + 1).FirstOrDefault(Fits) ?? (repeat ? order.FirstOrDefault(Fits) : null);
    }

    internal string? Previous(string? current, bool repeat, Func<string, bool> playable)
    {
        bool Fits(string path) => !Same(path, removed) && playable(path);
        int index = Find(order, current);
        return index > 0 ? order.Take(index).LastOrDefault(Fits) : repeat ? order.LastOrDefault(Fits) : null;
    }

    private static int Find(IReadOnlyList<string> paths, string? path)
    {
        for (int i = 0; i < paths.Count; i++) if (Same(paths[i], path)) return i;
        return -1;
    }
    private static bool Same(string path, string? other) => StringComparer.OrdinalIgnoreCase.Equals(path, other);
}
