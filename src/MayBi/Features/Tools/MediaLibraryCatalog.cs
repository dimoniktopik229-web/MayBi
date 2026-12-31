using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;

namespace MayBi;

internal sealed record MediaLibraryItem(string Path, DateTimeOffset AddedAt, DateTimeOffset? PlayedAt)
{
    internal string Name => System.IO.Path.GetFileNameWithoutExtension(Path);
    internal bool IsAudio => LocalAudioQueue.IsAudio(Path);
    internal bool IsVideo => MediaLibraryCatalog.IsVideo(Path);
}

internal sealed record MediaLibraryPlaylist(Guid Id, string Name, IReadOnlyList<string> Paths);

// A catalog contains references only: removing an item never changes the source file.
internal sealed class MediaLibraryCatalog
{
    private const int SchemaVersion = 1;
    private const int MaxItems = 20000;
    private const int MaxPlaylists = 128;
    private const int MaxDocumentBytes = 16 * 1024 * 1024;
    private const int MaxScanEntries = 100000;
    private const int MaxScanDirectories = 10000;
    private const int MaxScanDepth = 64;
    // gate guards what is in memory and is never held while the disk or another process is waited for; writer comes first.
    private readonly object writer = new(), gate = new();
    // Plays that are not in the file yet, by path. They already count in memory.
    private readonly Dictionary<string, DateTimeOffset> played = new(StringComparer.OrdinalIgnoreCase);
    internal TimeSpan PlayedPatience { get; set; } = TimeSpan.FromSeconds(10);
    private Task writingPlayed = Task.CompletedTask;
    private bool playedRunning;
    private readonly string directory;
    private readonly string documentPath;
    private CatalogDocument current = new();
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private static readonly string[] VideoExtensions = [".mp4", ".m4v", ".wmv", ".avi", ".mov", ".mkv", ".webm"];

    internal MediaLibraryCatalog(string dataDirectory)
    {
        if (string.IsNullOrWhiteSpace(dataDirectory) || !Path.IsPathFullyQualified(dataDirectory))
            throw new ArgumentException("A full data directory is required.", nameof(dataDirectory));
        directory = Path.GetFullPath(dataDirectory);
        documentPath = Path.Combine(directory, "media-library.json");
        Refresh();
    }

    internal IReadOnlyList<MediaLibraryItem> Items
    {
        get { lock (gate) return Array.AsReadOnly(current.Items.ToArray()); }
    }

    internal IReadOnlyList<MediaLibraryPlaylist> Playlists
    {
        get
        {
            lock (gate)
                return Array.AsReadOnly(current.Playlists.Select(p =>
                    new MediaLibraryPlaylist(p.Id, p.Name, Array.AsReadOnly(p.Paths.ToArray()))).ToArray());
        }
    }

    internal IReadOnlyList<string> Queue
    {
        get { lock (gate) return Array.AsReadOnly(current.Queue.ToArray()); }
    }

    // Call when activating the workspace to pick up changes from another process.
    internal void Refresh()
    {
        lock (writer)
        {
            try
            {
                if (!Directory.Exists(directory)) { Publish(new()); return; }
                // Readers share the lease: Windows may otherwise refuse to rotate the previous
                // backup while another process is still reading that file after replacement.
                using var lease = AcquireLease(CancellationToken.None);
                Publish(ReadDocument());
            }
            catch (Exception ex) when (IsStorageFailure(ex)) { throw StorageError(); }
        }
    }

    // Manual import also accepts containers played through optional Windows codecs.
    internal static bool IsVideo(string path) =>
        VideoExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);

    internal void Add(IEnumerable<string> paths)
    {
        var added = PreparePaths(paths, requireExists: true);
        if (added.Count == 0) return;
        Mutate(document => AddItems(document, added));
    }

    // Starting and resuming must not wait for the disk: the time counts at once, and one background step writes it.
    // Plays that come while it waits join it. The task fails when the file could not be written for good.
    internal Task MarkPlayed(string path)
    {
        string? normalized = NormalizePath(path);
        if (normalized == null) return Task.CompletedTask;
        lock (gate)
        {
            played[normalized] = DateTimeOffset.UtcNow;
            ShowPlayed(current);
            if (playedRunning) return writingPlayed;
            playedRunning = true;
            return writingPlayed = Task.Run(WritePlayed);
        }
    }

    private async Task WritePlayed()
    {
        var elapsed = Stopwatch.StartNew();
        while (true)
        {
            lock (gate) if (played.Count == 0) { playedRunning = false; return; }
            // One try at a time: an edit from the window must not queue behind a long wait here.
            try { Mutate(_ => { }, patience: 0); }
            catch (Exception ex)
            {
                if (IsStorageFailure(ex) && elapsed.Elapsed < PlayedPatience) { await Task.Delay(100).ConfigureAwait(false); continue; }
                // What is not written stays noted: the next play or edit takes it along.
                lock (gate) playedRunning = false;
                throw;
            }
        }
    }

    // The last chance before the window goes away.
    internal void FinishPlayed()
    {
        lock (gate) if (played.Count == 0) return;
        Mutate(_ => { });
    }

    private void ShowPlayed(CatalogDocument document)
    {
        foreach (var (path, time) in played)
            if (document.Items.FindIndex(item => SamePath(item.Path, path)) is >= 0 and var index && !(document.Items[index].PlayedAt > time))
                document.Items[index] = document.Items[index] with { PlayedAt = time };
    }

    private void Publish(CatalogDocument document) { lock (gate) { ShowPlayed(document); current = document; } }

    internal void Remove(string path)
    {
        string? normalized = NormalizePath(path);
        if (normalized == null) return;
        Mutate(document =>
        {
            document.Items.RemoveAll(item => SamePath(item.Path, normalized));
            document.Queue.RemoveAll(item => SamePath(item, normalized));
            foreach (var playlist in document.Playlists) playlist.Paths.RemoveAll(item => SamePath(item, normalized));
        });
    }

    internal void SetQueue(IEnumerable<string> paths)
    {
        var queue = PreparePaths(paths, requireExists: false);
        Mutate(document =>
        {
            var known = document.Items.Select(item => item.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var accepted = queue.Where(path => known.Contains(path) || File.Exists(path)).ToList();
            AddItems(document, accepted);
            document.Queue = accepted;
        });
    }

    internal Guid CreatePlaylist(string name)
    {
        string normalized = PlaylistName(name);
        Guid id = Guid.NewGuid();
        Mutate(document =>
        {
            EnsureCapacity(document.Playlists.Count, 1, MaxPlaylists);
            document.Playlists.Add(new() { Id = id, Name = normalized });
        });
        return id;
    }

    internal void RenamePlaylist(Guid id, string name)
    {
        string normalized = PlaylistName(name);
        Mutate(document => FindPlaylist(document, id).Name = normalized);
    }

    internal void SetPlaylist(Guid id, IEnumerable<string> paths)
    {
        var chosen = PreparePaths(paths, requireExists: false);
        Mutate(document =>
        {
            var playlist = FindPlaylist(document, id);
            var known = document.Items.Select(item => item.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var accepted = chosen.Where(path => known.Contains(path) || File.Exists(path)).ToList();
            AddItems(document, accepted);
            playlist.Paths = accepted;
        });
    }

    internal void DeletePlaylist(Guid id) => Mutate(document => document.Playlists.RemoveAll(p => p.Id == id));

    // Only the explicitly supplied root is searched. Each yielded item is already persisted.
    // Cancellation retains completed batches; it never removes previous catalog entries.
    internal async IAsyncEnumerable<MediaLibraryItem> ScanFolder(string folder,
        [EnumeratorCancellation] CancellationToken cancellation = default)
    {
        if (string.IsNullOrWhiteSpace(folder) || !Path.IsPathFullyQualified(folder))
            throw new ArgumentException("A full folder path is required.", nameof(folder));
        string root;
        try { root = Path.GetFullPath(folder); }
        catch (Exception ex) when (IsStorageFailure(ex)) { throw new ArgumentException("The folder path is invalid.", nameof(folder)); }

        // The worker enumerates only the selected tree. A bounded channel keeps both enumeration
        // and disk writes off the UI thread without eagerly materializing the entire scan.
        var channel = System.Threading.Channels.Channel.CreateBounded<MediaLibraryItem>(128);
        using var stopped = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        var worker = Task.Run(async () =>
        {
            try
            {
                var batch = new List<string>(64);
                foreach (string path in EnumerateMedia(root, stopped.Token))
                {
                    batch.Add(path);
                    if (batch.Count < 64) continue;
                    await PublishBatch(batch, channel.Writer, stopped.Token).ConfigureAwait(false);
                    batch.Clear();
                }
                if (batch.Count > 0) await PublishBatch(batch, channel.Writer, stopped.Token).ConfigureAwait(false);
                channel.Writer.TryComplete();
            }
            catch (Exception ex) { channel.Writer.TryComplete(ex); }
        }, CancellationToken.None);
        try
        {
            await foreach (var item in channel.Reader.ReadAllAsync(cancellation).ConfigureAwait(false)) yield return item;
        }
        finally
        {
            stopped.Cancel();
            await worker.ConfigureAwait(false);
        }
    }

    private async Task PublishBatch(List<string> batch, System.Threading.Channels.ChannelWriter<MediaLibraryItem> writer,
        CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        Mutate(document => AddItems(document, batch), cancellation);
        var selected = batch.ToHashSet(StringComparer.OrdinalIgnoreCase);
        MediaLibraryItem[] items;
        lock (gate) items = current.Items.Where(item => selected.Contains(item.Path)).ToArray();
        foreach (var item in items) await writer.WriteAsync(item, cancellation).ConfigureAwait(false);
    }

    private static IEnumerable<string> EnumerateMedia(string root, CancellationToken cancellation)
    {
        var pending = new Stack<(string Path, int Depth)>();
        pending.Push((root, 0));
        int entries = 0, directories = 0;
        while (pending.Count > 0 && directories < MaxScanDirectories && entries < MaxScanEntries)
        {
            cancellation.ThrowIfCancellationRequested();
            var next = pending.Pop();
            IEnumerator<string>? enumerator = null;
            try
            {
                if ((File.GetAttributes(next.Path) & FileAttributes.ReparsePoint) != 0) continue;
                enumerator = Directory.EnumerateFileSystemEntries(next.Path).GetEnumerator();
                directories++;
            }
            catch (Exception ex) when (IsStorageFailure(ex)) { continue; }
            using (enumerator)
            {
                while (entries < MaxScanEntries)
                {
                    cancellation.ThrowIfCancellationRequested();
                    string path;
                    try
                    {
                        if (!enumerator.MoveNext()) break;
                        path = enumerator.Current;
                        entries++;
                    }
                    catch (Exception ex) when (IsStorageFailure(ex)) { break; }
                    FileAttributes attributes;
                    try { attributes = File.GetAttributes(path); }
                    catch (Exception ex) when (IsStorageFailure(ex)) { continue; }
                    if ((attributes & FileAttributes.ReparsePoint) != 0) continue;
                    if ((attributes & FileAttributes.Directory) != 0)
                    {
                        if (next.Depth < MaxScanDepth && pending.Count + directories < MaxScanDirectories)
                            pending.Push((path, next.Depth + 1));
                    }
                    else if (NormalizePath(path) is string media) yield return media;
                }
            }
        }
    }

    private void Mutate(Action<CatalogDocument> change, CancellationToken cancellation = default, int patience = 2000)
    {
        lock (writer)
        {
            try
            {
                cancellation.ThrowIfCancellationRequested();
                Directory.CreateDirectory(directory);
                using var lease = AcquireLease(cancellation, patience);
                var next = ReadDocument();
                KeyValuePair<string, DateTimeOffset>[] plays;
                lock (gate) plays = played.ToArray();
                // Before the change: a file that is being removed must not come back through its last play.
                foreach (var (path, time) in plays)
                    if (!next.Items.Exists(item => SamePath(item.Path, path)) && next.Items.Count < MaxItems && File.Exists(path)) next.Items.Add(new(path, time, time));
                lock (gate) ShowPlayed(next);
                change(next);
                WriteDocument(next);
                lock (gate) foreach (var play in plays) ((ICollection<KeyValuePair<string, DateTimeOffset>>)played).Remove(play);
                Publish(next);
            }
            catch (Exception ex) when (IsStorageFailure(ex)) { throw StorageError(); }
        }
    }

    private FileStream AcquireLease(CancellationToken cancellation, int patience = 2000)
    {
        var elapsed = Stopwatch.StartNew();
        string file = Path.Combine(directory, ".media-library.lock");
        while (true)
        {
            cancellation.ThrowIfCancellationRequested();
            try
            {
                CheckRegularFile(file);
                return new(file, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            }
            catch (IOException ex) when (ex is not CatalogStorageException && elapsed.ElapsedMilliseconds < patience)
            {
                if (cancellation.WaitHandle.WaitOne(25)) cancellation.ThrowIfCancellationRequested();
            }
        }
    }

    private CatalogDocument ReadDocument()
    {
        if (!CheckRegularFile(documentPath)) return new();
        // File.Replace needs write/delete sharing on readers too. Writers still hold the
        // separate exclusive lease, and an open reader continues seeing its original file.
        using var stream = new FileStream(documentPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        if (stream.Length > MaxDocumentBytes) throw StorageError();
        var document = JsonSerializer.Deserialize<CatalogDocument>(stream, JsonOptions);
        if (document == null || document.Version != SchemaVersion || document.Items == null ||
            document.Playlists == null || document.Queue == null || document.Items.Count > MaxItems ||
            document.Playlists.Count > MaxPlaylists || document.Queue.Count > MaxItems) throw StorageError();
        var known = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in document.Items)
            if (item == null || NormalizePath(item.Path) is not string path || !SamePath(path, item.Path) || !known.Add(path))
                throw StorageError();
        ValidateReferences(document.Queue, known);
        var ids = new HashSet<Guid>();
        foreach (var playlist in document.Playlists)
        {
            if (playlist == null || playlist.Id == Guid.Empty || !ids.Add(playlist.Id) ||
                string.IsNullOrWhiteSpace(playlist.Name) || playlist.Name.Length > 120 || playlist.Paths == null)
                throw StorageError();
            ValidateReferences(playlist.Paths, known);
        }
        return document;
    }

    private void WriteDocument(CatalogDocument document)
    {
        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(document, JsonOptions);
        if (bytes.Length > MaxDocumentBytes) throw StorageError();
        string temporary = documentPath + ".tmp-" + Guid.NewGuid().ToString("N");
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None, 8192, FileOptions.WriteThrough))
            {
                stream.Write(bytes);
                stream.Flush(true);
            }
            if (CheckRegularFile(documentPath))
            {
                string backup = documentPath + ".last-good.bak";
                CheckRegularFile(backup);
                File.Replace(temporary, documentPath, backup, true);
            }
            else File.Move(temporary, documentPath);
        }
        finally
        {
            try { File.Delete(temporary); }
            catch (Exception ex) when (IsStorageFailure(ex)) { }
        }
    }

    private static bool CheckRegularFile(string path)
    {
        try
        {
            if ((File.GetAttributes(path) & (FileAttributes.Directory | FileAttributes.ReparsePoint)) != 0)
                throw StorageError();
            return true;
        }
        catch (FileNotFoundException) { return false; }
        catch (DirectoryNotFoundException) { return false; }
    }

    private static void ValidateReferences(List<string> paths, HashSet<string> known)
    {
        if (paths.Count > MaxItems || paths.Any(path => path == null || !known.Contains(path)) ||
            paths.Distinct(StringComparer.OrdinalIgnoreCase).Count() != paths.Count) throw StorageError();
    }

    private static List<string> PreparePaths(IEnumerable<string> paths, bool requireExists)
    {
        ArgumentNullException.ThrowIfNull(paths);
        var result = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string path in paths)
        {
            string? normalized = NormalizePath(path);
            if (normalized == null || !seen.Add(normalized) || (requireExists && !File.Exists(normalized))) continue;
            EnsureCapacity(result.Count, 1, MaxItems);
            result.Add(normalized);
        }
        return result;
    }

    private static string? NormalizePath(string? path)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path) ||
                path.StartsWith(@"\\.\", StringComparison.Ordinal) || path.StartsWith(@"\\?\", StringComparison.Ordinal)) return null;
            string full = Path.GetFullPath(path);
            return LocalAudioQueue.IsAudio(full) || IsVideo(full) ? full : null;
        }
        catch (Exception ex) when (IsStorageFailure(ex)) { return null; }
    }

    private static void AddItems(CatalogDocument document, IEnumerable<string> paths)
    {
        var known = document.Items.Select(item => item.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (string path in paths)
        {
            if (!known.Add(path)) continue;
            EnsureCapacity(document.Items.Count, 1, MaxItems);
            document.Items.Add(new(path, DateTimeOffset.UtcNow, null));
        }
    }

    private static string PlaylistName(string name)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > 120)
            throw new ArgumentException("A playlist name between 1 and 120 characters is required.", nameof(name));
        return name.Trim();
    }

    private static PlaylistDocument FindPlaylist(CatalogDocument document, Guid id) =>
        document.Playlists.FirstOrDefault(playlist => playlist.Id == id) ??
            throw new InvalidOperationException("The playlist no longer exists. Refresh the library.");

    private static void EnsureCapacity(int count, int added, int maximum)
    {
        if (count + added > maximum) throw new InvalidOperationException("The media library limit has been reached.");
    }

    private static bool SamePath(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
    private static bool IsStorageFailure(Exception ex) => ex is IOException or UnauthorizedAccessException or JsonException or NotSupportedException or ArgumentException;
    private static CatalogStorageException StorageError() => new();

    private sealed class CatalogStorageException() : IOException(
        "The media library could not be read or saved safely. Its existing data has been preserved.");

    private sealed class CatalogDocument
    {
        public CatalogDocument() { }
        [JsonRequired] public int Version { get; set; } = SchemaVersion;
        [JsonRequired] public List<MediaLibraryItem> Items { get; set; } = new();
        [JsonRequired] public List<PlaylistDocument> Playlists { get; set; } = new();
        [JsonRequired] public List<string> Queue { get; set; } = new();
        [JsonExtensionData] public Dictionary<string, JsonElement>? AdditionalData { get; set; }
    }

    private sealed class PlaylistDocument
    {
        public PlaylistDocument() { }
        public Guid Id { get; set; }
        public string Name { get; set; } = "";
        public List<string> Paths { get; set; } = new();
        [JsonExtensionData] public Dictionary<string, JsonElement>? AdditionalData { get; set; }
    }
}
