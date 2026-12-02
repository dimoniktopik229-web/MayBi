using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace MayBi;

internal sealed record PhonePackageItem(string Path, string EntryName, long Bytes, DateTime LastWriteUtc);
internal sealed record PhonePackageSelection(PhonePackageItem[] Items, long TotalBytes);

internal static class PhoneFilePackage
{
    internal const long Mebibyte = 1024 * 1024;
    internal const long MaximumBytes = 512 * Mebibyte;

    internal static PhonePackageSelection Inspect(IEnumerable<string> paths)
    {
        string[] selected = paths.Select(Path.GetFullPath).Distinct(StringComparer.OrdinalIgnoreCase).Take(41).ToArray();
        if (selected.Length is < 2 or > 40) throw new InvalidOperationException("Select 2–40 files on the shelf for a package.");
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var items = new List<PhonePackageItem>(selected.Length);
        long total = 0;
        foreach (string path in selected)
        {
            var info = new FileInfo(path);
            if (!IsRegularFile(info)) throw new InvalidOperationException("Select existing files. Deselect folders and unavailable files.");
            if (info.Length > MaximumBytes - total) throw new InvalidOperationException("The selected files exceed the package limit.");
            string entryName = PhoneUploadSession.SafeName(info.Name);
            string uniqueName = entryName;
            for (int i = 2; !names.Add(uniqueName); i++)
                uniqueName = Path.GetFileNameWithoutExtension(entryName) + $" ({i})" + Path.GetExtension(entryName);
            items.Add(new(path, uniqueName, info.Length, info.LastWriteTimeUtc));
            total += info.Length;
        }
        return new(items.ToArray(), total);
    }

    internal static bool TryName(string name, out string? archive)
    {
        archive = null;
        string candidate = name.Trim().Normalize();
        if (!candidate.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)) candidate += ".zip";
        if (candidate.Length is < 5 or > 100 || candidate != PhoneUploadSession.SafeName(candidate)) return false;
        archive = candidate;
        return true;
    }

    internal static async Task<FileStream> Create(PhonePackageSelection selection, long limit, CancellationToken cancellation)
    {
        if (limit <= 0 || limit > MaximumBytes || selection.TotalBytes > limit) throw new InvalidOperationException("The selected files exceed the package limit.");
        cancellation.ThrowIfCancellationRequested();
        string path = Path.Combine(Path.GetTempPath(), "MayBi-phone-package-" + Guid.NewGuid().ToString("N") + ".zip");
        var output = new FileStream(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.Read | FileShare.Delete, 65536,
            FileOptions.Asynchronous | FileOptions.SequentialScan | FileOptions.DeleteOnClose);
        try
        {
            using (var zip = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true))
            {
                foreach (var item in selection.Items)
                {
                    cancellation.ThrowIfCancellationRequested();
                    var info = new FileInfo(item.Path);
                    if (!IsRegularFile(info)) throw new InvalidOperationException("A selected file changed. Review the selection again.");
                    await using var input = new FileStream(item.Path, FileMode.Open, FileAccess.Read, FileShare.Read, 65536, FileOptions.Asynchronous | FileOptions.SequentialScan);
                    if (input.Length != item.Bytes || File.GetLastWriteTimeUtc(item.Path) != item.LastWriteUtc)
                        throw new InvalidOperationException("A selected file changed. Review the selection again.");
                    var entry = zip.CreateEntry(item.EntryName, CompressionLevel.Fastest);
                    await using (var target = entry.Open()) await input.CopyToAsync(target, cancellation).ConfigureAwait(false);
                    if (output.Length > limit) throw new InvalidOperationException("The ZIP exceeds the selected package limit.");
                }
            }
            if (output.Length > limit) throw new InvalidOperationException("The ZIP exceeds the selected package limit.");
            cancellation.ThrowIfCancellationRequested();
            output.Position = 0;
            return output;
        }
        catch
        {
            await output.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }

    private static bool IsRegularFile(FileInfo info) => info.Exists && (info.Attributes & (FileAttributes.Directory | FileAttributes.ReparsePoint)) == 0;
}
