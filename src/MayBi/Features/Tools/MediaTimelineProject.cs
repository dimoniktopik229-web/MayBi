using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace MayBi;

internal enum MediaTimelineKind { Video, Audio, Text }
internal enum MediaTimelineTransitionKind { Dissolve, FadeThroughBlack, WipeLeft }

internal sealed record MediaTimelineCrop(double Left = 0, double Top = 0, double Right = 0, double Bottom = 0);
internal sealed record MediaTimelineTransition(Guid NextId, MediaTimelineTransitionKind Kind, double DurationSeconds);

internal sealed record MediaTimelineItem(Guid Id, string Path, MediaTimelineKind Kind, double SourceSeconds,
    double InSeconds, double OutSeconds, double OffsetSeconds = 0, string Title = "", double Volume = 1,
    MediaClipEffectOptions? Effects = null, MediaTimelineCrop? Crop = null, MediaTimelineTransition? Transition = null)
{
    internal double DurationSeconds => OutSeconds - InSeconds;
    internal double PlaybackSeconds => DurationSeconds / (Effects?.Speed ?? 1);
}

// The message is the English key of the status line.
internal sealed class MediaTimelineLimitException(string message) : InvalidOperationException(message);

internal sealed class MediaTimelineProject
{
    internal const double MinimumDuration = .1;
    // The number of clips keeps drawing, preview and export quick, so it bounds what can be added. The size
    // bounds the file. Older versions could save more clips within that size, and those files must still open.
    internal const int MaximumItems = 1000, MaximumBytes = 2 * 1024 * 1024;
    private MediaTimelineItem[] items = [];
    private string? serialized;
    // Undo is bounded by memory and not by a number of steps. 64 MiB are hundreds of steps even when every one of
    // 1000 clips moves with each edit, and tens of thousands in a usual project. The oldest steps go first.
    internal const long MaximumHistoryBytes = 64L * 1024 * 1024;
    // One clip with its transition; paths, titles and effects are shared by all steps.
    private const int ItemBytes = 168;
    internal long HistoryLimit { get; init; } = MaximumHistoryBytes;
    internal long HistoryBytes { get; private set; }
    internal int UndoSteps => undo.Count;
    // Bytes: what a step alone keeps alive, compared with the step next to it.
    private readonly List<(MediaTimelineItem[] Items, long Bytes)> undo = [], redo = [];
    internal IReadOnlyList<MediaTimelineItem> Items => Array.AsReadOnly(items);
    internal bool CanUndo => undo.Count > 0;
    internal bool CanRedo => redo.Count > 0;
    internal double DurationSeconds => items.Length == 0 ? 0 : items.Max(i => i.OffsetSeconds + i.PlaybackSeconds);
    internal event Action? Changed;

    internal Guid Add(string path, MediaTimelineKind kind, double seconds) => Add(path, kind, seconds, 0);

    internal Guid Add(string path, MediaTimelineKind kind, double seconds, double offset)
    {
        if (kind == MediaTimelineKind.Text) throw new ArgumentException("Use AddText for captions.", nameof(kind));
        if (string.IsNullOrWhiteSpace(path) || !Enum.IsDefined(kind) || !double.IsFinite(seconds) || seconds < MinimumDuration || !double.IsFinite(offset) || offset < 0)
            throw new ArgumentException("Choose a media source lasting at least 0.1 seconds.");
        var item = new MediaTimelineItem(Guid.NewGuid(), path, kind, seconds, 0, seconds,
            kind == MediaTimelineKind.Video ? items.Where(i => i.Kind == MediaTimelineKind.Video).Sum(i => i.DurationSeconds) : offset);
        Commit([.. items, item]);
        return item.Id;
    }

    internal Guid AddText(string title, double offset, double seconds)
    {
        if (string.IsNullOrWhiteSpace(title) || !double.IsFinite(offset) || offset < 0 || !double.IsFinite(seconds) || seconds < MinimumDuration)
            throw new ArgumentException("A caption needs text, a nonnegative position and at least 0.1 seconds.");
        var item = new MediaTimelineItem(Guid.NewGuid(), "", MediaTimelineKind.Text, seconds, 0, seconds, offset, title);
        Commit([.. items, item]); return item.Id;
    }

    internal bool Split(Guid id, double sourceSeconds)
    {
        int index = Array.FindIndex(items, i => i.Id == id);
        if (index < 0 || !double.IsFinite(sourceSeconds)) return false;
        var item = items[index];
        if (sourceSeconds - item.InSeconds + 1e-9 < MinimumDuration || item.OutSeconds - sourceSeconds + 1e-9 < MinimumDuration) return false;
        var next = items.ToList();
        next[index] = item with { OutSeconds = sourceSeconds, Transition = null };
        next.Insert(index + 1, item with { Id = Guid.NewGuid(), InSeconds = sourceSeconds,
            OffsetSeconds = item.OffsetSeconds + (sourceSeconds - item.InSeconds) / (item.Effects?.Speed ?? 1) });
        Commit(next.ToArray()); return true;
    }

    internal bool Trim(Guid id, double inSeconds, double outSeconds)
    {
        int index = Array.FindIndex(items, i => i.Id == id);
        if (index < 0 || !double.IsFinite(inSeconds) || !double.IsFinite(outSeconds) || inSeconds < 0 ||
            outSeconds > items[index].SourceSeconds || outSeconds - inSeconds + 1e-9 < MinimumDuration) return false;
        return Replace(index, items[index] with { InSeconds = inSeconds, OutSeconds = outSeconds });
    }

    internal bool SetDuration(Guid id, double seconds)
    {
        int index = Array.FindIndex(items, i => i.Id == id);
        if (index < 0 || !double.IsFinite(seconds) || seconds < MinimumDuration) return false;
        var item = items[index];
        if (item.Kind != MediaTimelineKind.Text && (item.Kind != MediaTimelineKind.Video ||
            Path.GetExtension(item.Path).ToLowerInvariant() is not (".png" or ".jpg" or ".jpeg" or ".bmp" or ".tif" or ".tiff"))) return false;
        return Replace(index, item with { SourceSeconds = seconds, InSeconds = 0, OutSeconds = seconds });
    }

    internal bool SetEffects(Guid id, MediaClipEffectOptions? effects)
    {
        int index = Array.FindIndex(items, i => i.Id == id);
        if (index < 0 || items[index].Kind == MediaTimelineKind.Text || (effects != null && !ValidEffects(effects))) return false;
        var item = items[index] with { Effects = effects };
        return IsValid(item) && Replace(index, item);
    }

    internal bool SetCrop(Guid id, MediaTimelineCrop? crop)
    {
        int index = Array.FindIndex(items, i => i.Id == id);
        if (index < 0 || items[index].Kind != MediaTimelineKind.Video || (crop != null && !ValidCrop(crop))) return false;
        return Replace(index, items[index] with { Crop = crop });
    }

    internal bool SetTransition(Guid id, MediaTimelineTransitionKind? kind, double seconds)
    {
        int index = Array.FindIndex(items, i => i.Id == id);
        if (index < 0 || items[index].Kind != MediaTimelineKind.Video) return false;
        if (kind == null) return Replace(index, items[index] with { Transition = null });
        if (!Enum.IsDefined(kind.Value) || !double.IsFinite(seconds) || seconds <= 0) return false;
        int next = Array.FindIndex(items, index + 1, i => i.Kind == MediaTimelineKind.Video);
        if (next < 0) return false;
        var transition = new MediaTimelineTransition(items[next].Id, kind.Value,
            Math.Min(seconds, Math.Min(items[index].PlaybackSeconds, items[next].PlaybackSeconds) / 2));
        return Replace(index, items[index] with { Transition = transition });
    }

    internal bool Move(Guid id, int delta)
    {
        int index = Array.FindIndex(items, i => i.Id == id);
        if (index < 0 || delta == 0) return false;
        // Move within the selected track; audio and captions do not change the video order.
        var peers = items.Select((item, position) => (item, position)).Where(p => p.item.Kind == items[index].Kind).ToArray();
        int from = Array.FindIndex(peers, p => p.position == index);
        int to = (int)Math.Clamp((long)from + delta, 0, peers.Length - 1);
        if (from == to) return false;
        var next = items.ToList(); var item = next[index]; next.RemoveAt(index);
        next.Insert(peers[to].position, item); Commit(next.ToArray()); return true;
    }

    internal bool Remove(Guid id)
    {
        var next = items.Where(i => i.Id != id).ToArray();
        if (next.Length == items.Length) return false;
        Commit(next); return true;
    }

    internal bool Change(Guid id, double offset, double volume, string? title = null)
    {
        int index = Array.FindIndex(items, i => i.Id == id);
        if (index < 0 || !double.IsFinite(offset) || offset < 0 || !double.IsFinite(volume) || volume < 0 || volume > 1 ||
            (items[index].Kind == MediaTimelineKind.Text && title != null && string.IsNullOrWhiteSpace(title))) return false;
        var item = items[index] with { OffsetSeconds = offset, Volume = volume, Title = title ?? items[index].Title };
        if (item.Kind != MediaTimelineKind.Video) return Replace(index, item);
        var next = items.ToList(); next.RemoveAt(index);
        int target = next.FindIndex(i => i.Kind == MediaTimelineKind.Video && i.OffsetSeconds >= offset);
        next.Insert(target < 0 ? next.Count : target, item);
        if (items.SequenceEqual(next)) return false;
        Commit(next.ToArray()); return true;
    }

    internal bool Undo()
    {
        if (!CanUndo) return false;
        Step(undo, redo); return true;
    }
    internal bool Redo()
    {
        if (!CanRedo) return false;
        Step(redo, undo); return true;
    }
    private void Step(List<(MediaTimelineItem[] Items, long Bytes)> from, List<(MediaTimelineItem[] Items, long Bytes)> to)
    {
        var step = from[^1]; from.RemoveAt(from.Count - 1);
        to.Add((items, step.Bytes)); items = step.Items; serialized = null; Changed?.Invoke();
    }

    internal string Snapshot() => serialized ??= JsonSerializer.Serialize(items);
    internal static bool Fits(string document) => Encoding.UTF8.GetByteCount(document) <= MaximumBytes;
    // Null when the text is not a list of valid clips with their own identities. Files and snapshots are read by this one rule.
    internal static MediaTimelineItem[]? Read(string document) =>
        JsonSerializer.Deserialize<MediaTimelineItem[]>(document) is { } read && read.All(i => i != null && IsValid(i)) &&
        read.Select(i => i.Id).Distinct().Count() == read.Length ? read : null;
    internal bool Restore(string snapshot, bool clearHistory = false)
    {
        Commit(Read(snapshot) ?? throw new ArgumentException("Invalid timeline snapshot."), clearHistory, limited: false); return true;
    }
    internal static bool IsValid(MediaTimelineItem i) => Enum.IsDefined(i.Kind) && i.Id != Guid.Empty &&
        double.IsFinite(i.SourceSeconds) && double.IsFinite(i.InSeconds) && double.IsFinite(i.OutSeconds) &&
        double.IsFinite(i.OffsetSeconds) && double.IsFinite(i.Volume) && i.SourceSeconds >= MinimumDuration &&
        i.InSeconds >= 0 && i.OutSeconds <= i.SourceSeconds && i.DurationSeconds + 1e-9 >= MinimumDuration &&
        double.IsFinite(i.PlaybackSeconds) && double.IsFinite(i.OffsetSeconds + i.PlaybackSeconds) &&
        i.OffsetSeconds >= 0 && i.Volume >= 0 && i.Volume <= 1 &&
        (i.Effects == null || (i.Kind != MediaTimelineKind.Text && ValidEffects(i.Effects))) &&
        (i.Crop == null || (i.Kind == MediaTimelineKind.Video && ValidCrop(i.Crop))) &&
        (i.Transition == null || (i.Kind == MediaTimelineKind.Video && i.Transition.NextId != Guid.Empty &&
            i.Transition.NextId != i.Id && Enum.IsDefined(i.Transition.Kind) &&
            double.IsFinite(i.Transition.DurationSeconds) && i.Transition.DurationSeconds > 0)) &&
        (i.Kind == MediaTimelineKind.Text ? !string.IsNullOrWhiteSpace(i.Title) : !string.IsNullOrWhiteSpace(i.Path));
    private static bool ValidEffects(MediaClipEffectOptions o) =>
        o.Crop is "Original" or "16:9" or "9:16" or "1:1" && o.Color is "Original" or "Monochrome" or "Warm" or "Cool" &&
        In(o.Brightness, -.5, .5) && In(o.Contrast, .5, 2) && In(o.Saturation, 0, 2) && In(o.Speed, .25, 4) &&
        In(o.FadeIn, 0, 10) && In(o.FadeOut, 0, 10);
    private static bool ValidCrop(MediaTimelineCrop crop) =>
        In(crop.Left, 0, 1) && In(crop.Top, 0, 1) && In(crop.Right, 0, 1) && In(crop.Bottom, 0, 1) &&
        crop.Left + crop.Right < 1 && crop.Top + crop.Bottom < 1;
    private static bool In(double number, double minimum, double maximum) =>
        double.IsFinite(number) && number >= minimum && number <= maximum;
    private bool Replace(int index, MediaTimelineItem item)
    {
        if (items[index] == item) return false;
        var next = (MediaTimelineItem[])items.Clone(); next[index] = item; Commit(next); return true;
    }
    private void Commit(MediaTimelineItem[] next, bool clearHistory = false, bool limited = true)
    {
        // Checked before anything changes: a refused edit leaves the project and its undo steps as they were.
        if (limited && next.Length > items.Length && next.Length > MaximumItems)
            throw new MediaTimelineLimitException("A timeline holds up to 1000 clips. Remove some of them first.");
        int[] videoPositions = next.Select((item, index) => (item, index)).Where(p => p.item.Kind == MediaTimelineKind.Video).Select(p => p.index).ToArray();
        double offset = 0;
        for (int video = 0; video < videoPositions.Length; video++)
        {
            int i = videoPositions[video];
            var item = next[i];
            MediaTimelineTransition? transition = item.Transition;
            if (transition != null)
            {
                if (video + 1 >= videoPositions.Length || next[videoPositions[video + 1]].Id != transition.NextId) transition = null;
                else
                {
                    double longest = Math.Min(item.PlaybackSeconds, next[videoPositions[video + 1]].PlaybackSeconds) / 2;
                    if (transition.DurationSeconds > longest) transition = transition with { DurationSeconds = longest };
                }
            }
            // A clip that stays the same is the same object in every undo step.
            if (item.OffsetSeconds != offset || item.Transition != transition) next[i] = item with { OffsetSeconds = offset, Transition = transition };
            offset += item.PlaybackSeconds - (transition?.DurationSeconds ?? 0);
        }
        if (next.Any(i => !double.IsFinite(i.OffsetSeconds + i.PlaybackSeconds)))
            throw new ArgumentException("The timeline duration is outside the supported range.");
        string document = JsonSerializer.Serialize(next);
        // An edit that makes an oversized project smaller stays possible.
        if (limited && !Fits(document) && document.Length > Snapshot().Length)
            throw new MediaTimelineLimitException("This project exceeds the 2 MiB project limit.");
        HistoryBytes -= redo.Sum(step => step.Bytes); redo.Clear();
        if (clearHistory) { undo.Clear(); HistoryBytes = 0; }
        else Remember(next);
        items = next; serialized = document; Changed?.Invoke();
    }
    private void Remember(MediaTimelineItem[] next)
    {
        var kept = new HashSet<MediaTimelineItem>(next, ReferenceEqualityComparer.Instance);
        long bytes = 24 + (long)IntPtr.Size * items.Length + ItemBytes * (long)items.Count(item => !kept.Contains(item));
        undo.Add((items, bytes)); HistoryBytes += bytes;
        int old = 0;
        while (HistoryBytes > HistoryLimit && old < undo.Count - 1) HistoryBytes -= undo[old++].Bytes;
        undo.RemoveRange(0, old);
    }
}
