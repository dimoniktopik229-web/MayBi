using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

namespace MayBi;

internal static class BundledFFmpeg
{
    internal const string Resource = "MayBi.FFmpeg.zip";
    private const long MaximumArchiveSize = 512L * 1024 * 1024;
    private const long MaximumExpandedSize = 1024L * 1024 * 1024;
    private static readonly SemaphoreSlim gate = new(1, 1);
    private static readonly Dictionary<string, VerifiedCache> verified = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Lazy<Task<Package?>> bundled = new(() => Task.Run(LoadResourceAsync));

    // The optional root lets portable callers and fixtures keep tools beside
    // their own data. No encoder preference, PATH lookup or download is involved.
    internal static async Task<string?> GetPathAsync(CancellationToken cancellation, string? isolatedCache = null)
    {
        cancellation.ThrowIfCancellationRequested();
        var package = await bundled.Value.WaitAsync(cancellation).ConfigureAwait(false);
        if (package == null) return null;
        string root = isolatedCache ?? DefaultCacheRoot();
        return await PrepareAsync(package, root, cancellation).ConfigureAwait(false);
    }

    private static string DefaultCacheRoot() =>
        Array.Exists(Environment.GetCommandLineArgs(), argument => string.Equals(argument, "--isolated-diagnostics", StringComparison.OrdinalIgnoreCase))
            ? Path.Combine(Path.GetTempPath(), "MayBi-test-native-tools", Environment.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture))
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MayBiNativeCache", "FFmpeg");

    private static async Task<Package?> LoadResourceAsync()
    {
        using var resource = typeof(BundledFFmpeg).Assembly.GetManifestResourceStream(Resource);
        if (resource == null) return null;
        return await ReadPackageAsync(() => typeof(BundledFFmpeg).Assembly.GetManifestResourceStream(Resource)
            ?? throw new FileNotFoundException("The bundled FFmpeg package is unavailable."), CancellationToken.None).ConfigureAwait(false);
    }

    private sealed record Entry(string ArchiveName, string RelativePath, long Length, byte[] Hash);
    private sealed record Package(string Hash, Entry[] Entries, HashSet<string> Directories, Func<Stream> Open);
    private readonly record struct FileStamp(long Length, DateTime Written, DateTime Created)
    {
        internal static FileStamp Read(string path)
        {
            var file = new FileInfo(path);
            return new(file.Length, file.LastWriteTimeUtc, file.CreationTimeUtc);
        }
    }

    private sealed class VerifiedCache(string root, string directory, Package package, FileStream[] files, FileStamp[] stamps) : IDisposable
    {
        internal string Root { get; } = root;
        internal string Path { get; } = System.IO.Path.Combine(directory, "ffmpeg.exe");
        internal bool IsCurrent()
        {
            ValidateTree(directory, package);
            for (int index = 0; index < package.Entries.Length; index++)
                if (FileStamp.Read(EntryPath(directory, package.Entries[index].RelativePath)) != stamps[index]) return false;
            return true;
        }
        public void Dispose() { foreach (var file in files) file.Dispose(); }
    }

    private static async Task<Package> ReadPackageAsync(Func<Stream> open, CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        using var resource = open();
        if (!resource.CanSeek || resource.Length is <= 0 or > MaximumArchiveSize)
            throw new InvalidDataException("The bundled FFmpeg archive has an invalid size.");
        string hash = Convert.ToHexString(await SHA256.HashDataAsync(resource, cancellation).ConfigureAwait(false));
        resource.Position = 0;
        using var archive = new ZipArchive(resource, ZipArchiveMode.Read, true);
        if (archive.Entries.Count is 0 or > 512) throw new InvalidDataException("The bundled FFmpeg archive has an invalid file count.");
        var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var directories = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var entries = new List<Entry>();
        long total = 0;
        foreach (var entry in archive.Entries)
        {
            cancellation.ThrowIfCancellationRequested();
            bool directory = entry.FullName.EndsWith('/') || entry.FullName.EndsWith('\\');
            string relative = SafeRelativePath(directory ? entry.FullName[..^1] : entry.FullName);
            if (!paths.Add(relative) || ((entry.ExternalAttributes >> 16) & 0xF000) == 0xA000 ||
                (entry.ExternalAttributes & (int)FileAttributes.ReparsePoint) != 0)
                throw new InvalidDataException("The bundled FFmpeg archive contains duplicate paths or links.");
            if (directory)
            {
                if (entry.Length != 0) throw new InvalidDataException("The bundled FFmpeg archive contains an invalid directory.");
                continue;
            }
            if (entry.Length < 0 || entry.Length > MaximumArchiveSize || (total += entry.Length) > MaximumExpandedSize)
                throw new InvalidDataException("The bundled FFmpeg archive expands beyond its size limit.");
            using var contents = entry.Open();
            entries.Add(new(entry.FullName, relative, entry.Length,
                await SHA256.HashDataAsync(contents, cancellation).ConfigureAwait(false)));
            string? parent = ParentRelativePath(relative);
            while (parent != null) { directories.Add(parent); parent = ParentRelativePath(parent); }
        }
        if (!entries.Any(entry => string.Equals(entry.RelativePath, "ffmpeg.exe", StringComparison.OrdinalIgnoreCase)))
            throw new InvalidDataException("The bundled FFmpeg archive does not contain ffmpeg.exe at its root.");
        if (entries.Any(entry => directories.Contains(entry.RelativePath)))
            throw new InvalidDataException("The bundled FFmpeg archive contains conflicting file and directory paths.");
        return new(hash, entries.ToArray(), directories, open);
    }

    private static string? ParentRelativePath(string path)
    {
        int slash = path.LastIndexOf('/');
        return slash < 0 ? null : path[..slash];
    }

    private static string SafeRelativePath(string path)
    {
        string relative = path.Replace('\\', '/');
        if (string.IsNullOrEmpty(relative) || relative.StartsWith('/') || relative.Length > 240)
            throw new InvalidDataException("The bundled FFmpeg archive contains an unsafe path.");
        foreach (string segment in relative.Split('/'))
        {
            if (segment.Length == 0 || segment is "." or ".." || segment.EndsWith('.') || segment.EndsWith(' ') ||
                segment.Any(value => value < 32 || "<>:\"|?*".Contains(value)))
                throw new InvalidDataException("The bundled FFmpeg archive contains an unsafe path.");
            string name = segment.Split('.')[0].ToUpperInvariant();
            if (name is "CON" or "PRN" or "AUX" or "NUL" ||
                name.Length == 4 && (name.StartsWith("COM", StringComparison.Ordinal) || name.StartsWith("LPT", StringComparison.Ordinal)) && "123456789¹²³".Contains(name[3]))
                throw new InvalidDataException("The bundled FFmpeg archive contains a reserved file name.");
        }
        return relative;
    }

    private static string EntryPath(string directory, string relative)
    {
        string path = System.IO.Path.GetFullPath(System.IO.Path.Combine(directory, relative.Replace('/', System.IO.Path.DirectorySeparatorChar)));
        if (!path.StartsWith(directory.TrimEnd(System.IO.Path.DirectorySeparatorChar) + System.IO.Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("The bundled FFmpeg archive escapes its cache directory.");
        return path;
    }

    private static async Task<string> PrepareAsync(Package package, string cacheRoot, CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        string root = System.IO.Path.GetFullPath(cacheRoot);
        string directory = System.IO.Path.Combine(root, package.Hash);
        await gate.WaitAsync(cancellation).ConfigureAwait(false);
        try
        {
            EnsureDirectory(root);
            if (verified.TryGetValue(directory, out var current))
            {
                try
                {
                    if (current.IsCurrent()) { cancellation.ThrowIfCancellationRequested(); return current.Path; }
                }
                catch { verified.Remove(directory); current.Dispose(); throw; }
                verified.Remove(directory);
                current.Dispose();
            }
            using var extractionLock = await LockAsync(root, package.Hash, cancellation).ConfigureAwait(false);
            if (!Directory.Exists(directory)) await ExtractAsync(package, root, directory, cancellation).ConfigureAwait(false);
            var cache = await VerifyAsync(root, directory, package, cancellation).ConfigureAwait(false);
            verified.Add(directory, cache);
            return cache.Path;
        }
        finally { gate.Release(); }
    }

    private static async Task<FileStream> LockAsync(string root, string hash, CancellationToken cancellation)
    {
        string path = System.IO.Path.Combine(root, "." + hash + ".lock");
        while (true)
        {
            cancellation.ThrowIfCancellationRequested();
            if (File.Exists(path) && (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                throw new InvalidDataException("The bundled FFmpeg extraction lock is a link.");
            try { return new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); }
            catch (IOException error) when ((error.HResult & 0xFFFF) is 32 or 33)
            { await Task.Delay(75, cancellation).ConfigureAwait(false); }
        }
    }

    private static async Task ExtractAsync(Package package, string root, string directory, CancellationToken cancellation)
    {
        string staged = System.IO.Path.Combine(root, "." + package.Hash + "." + Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            EnsureDirectory(staged);
            using var resource = package.Open();
            using var archive = new ZipArchive(resource, ZipArchiveMode.Read);
            foreach (var entry in package.Entries)
            {
                cancellation.ThrowIfCancellationRequested();
                string path = EntryPath(staged, entry.RelativePath);
                EnsureDirectory(System.IO.Path.GetDirectoryName(path)!);
                using var input = archive.GetEntry(entry.ArchiveName)?.Open()
                    ?? throw new InvalidDataException("The bundled FFmpeg archive changed during extraction.");
                using var output = new FileStream(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 81920, FileOptions.Asynchronous | FileOptions.SequentialScan);
                await input.CopyToAsync(output, cancellation).ConfigureAwait(false);
                await output.FlushAsync(cancellation).ConfigureAwait(false);
                output.Position = 0;
                byte[] actual = await SHA256.HashDataAsync(output, cancellation).ConfigureAwait(false);
                if (output.Length != entry.Length || !CryptographicOperations.FixedTimeEquals(entry.Hash, actual))
                    throw new InvalidDataException("The bundled FFmpeg file checksum does not match its package.");
                output.Flush(flushToDisk: true);
            }
            cancellation.ThrowIfCancellationRequested();
            ValidateTree(staged, package);
            Directory.Move(staged, directory);
        }
        finally { TryDeleteStage(staged); }
    }

    private static async Task<VerifiedCache> VerifyAsync(string root, string directory, Package package, CancellationToken cancellation)
    {
        ValidateTree(directory, package);
        var files = new List<FileStream>();
        var stamps = new List<FileStamp>();
        try
        {
            foreach (var entry in package.Entries)
            {
                cancellation.ThrowIfCancellationRequested();
                string path = EntryPath(directory, entry.RelativePath);
                var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, FileOptions.Asynchronous | FileOptions.SequentialScan);
                files.Add(file);
                byte[] actual = await SHA256.HashDataAsync(file, cancellation).ConfigureAwait(false);
                if (file.Length != entry.Length || !CryptographicOperations.FixedTimeEquals(entry.Hash, actual))
                    throw new InvalidDataException("The bundled FFmpeg cache failed its integrity check.");
                stamps.Add(FileStamp.Read(path));
            }
            ValidateTree(directory, package);
            // Retain handles without write/delete sharing. Stable files do not
            // need another full binary hash for every timeline preview.
            return new(root, directory, package, files.ToArray(), stamps.ToArray());
        }
        catch { foreach (var file in files) file.Dispose(); throw; }
    }

    private static void ValidateTree(string directory, Package package)
    {
        EnsureDirectory(directory);
        var expected = package.Entries.Select(entry => entry.RelativePath).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var pending = new Stack<string>();
        pending.Push(directory);
        while (pending.Count != 0)
        {
            string parent = pending.Pop();
            foreach (string path in Directory.EnumerateFileSystemEntries(parent))
            {
                var attributes = File.GetAttributes(path);
                string relative = System.IO.Path.GetRelativePath(directory, path).Replace('\\', '/');
                if ((attributes & FileAttributes.ReparsePoint) != 0)
                    throw new InvalidDataException("The bundled FFmpeg cache contains a link.");
                if ((attributes & FileAttributes.Directory) != 0)
                {
                    if (!package.Directories.Contains(relative)) throw new InvalidDataException("The bundled FFmpeg cache contains an unexpected directory.");
                    pending.Push(path);
                }
                else if (!expected.Remove(relative)) throw new InvalidDataException("The bundled FFmpeg cache contains an unexpected file.");
            }
        }
        if (expected.Count != 0) throw new InvalidDataException("The bundled FFmpeg cache is incomplete.");
    }

    private static void EnsureDirectory(string path)
    {
        string full = System.IO.Path.GetFullPath(path);
        string root = System.IO.Path.GetPathRoot(full) ?? throw new IOException("The bundled FFmpeg cache requires an absolute directory.");
        string current = root;
        foreach (string segment in full[root.Length..].Split(System.IO.Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries))
        {
            current = System.IO.Path.Combine(current, segment);
            if (!Directory.Exists(current)) Directory.CreateDirectory(current);
            if ((File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
                throw new InvalidDataException("The bundled FFmpeg cache directory is a link.");
        }
    }

    private static void TryDeleteStage(string path)
    {
        try
        {
            if (!Directory.Exists(path)) return;
            if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) == 0)
                foreach (string child in Directory.EnumerateFileSystemEntries(path))
                    if ((File.GetAttributes(child) & FileAttributes.Directory) != 0) TryDeleteStage(child);
                    else File.Delete(child);
            Directory.Delete(path);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    internal static async Task<string> PrepareForTestsAsync(byte[] archive, string root, CancellationToken cancellation)
    {
        byte[] contents = (byte[])archive.Clone();
        var package = await ReadPackageAsync(() => new MemoryStream(contents, false), cancellation).ConfigureAwait(false);
        return await PrepareAsync(package, root, cancellation).ConfigureAwait(false);
    }

    internal static void ReleaseForTests(string root)
    {
        string full = System.IO.Path.GetFullPath(root);
        gate.Wait();
        try
        {
            foreach (var pair in verified.Where(pair => string.Equals(pair.Value.Root, full, StringComparison.OrdinalIgnoreCase)).ToArray())
            { pair.Value.Dispose(); verified.Remove(pair.Key); }
        }
        finally { gate.Release(); }
    }
}
