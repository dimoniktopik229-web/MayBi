using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection.PortableExecutable;

namespace MayBi;

internal static class WallpaperSceneHost
{
    internal const string Executable = "MayBi.SceneHost.exe";
    internal const string DirectoryName = "SceneHost";
    private const string OwnershipMarker = ".maybi-scene-host";
    // The setup carries the companion as this resource when the build had a verified package.
    internal const string PayloadResource = "MayBi.SceneHost.zip";
    private const long MaximumPayloadSize = 768L * 1024 * 1024;
    private const int MaximumPayloadEntries = 4096;

    internal static string Resolve(string configuredPath, string appDirectory)
    {
        if (Path.IsPathFullyQualified(configuredPath) &&
            string.Equals(Path.GetFileName(configuredPath), Executable, StringComparison.OrdinalIgnoreCase) &&
            File.Exists(configuredPath)) return configuredPath;

        // Shipped with the app: in its own folder, or flat beside MayBi.exe.
        if(!Path.IsPathFullyQualified(appDirectory))return "";
        return new[] { Path.Combine(appDirectory, DirectoryName, Executable), Path.Combine(appDirectory, Executable) }
            .FirstOrDefault(File.Exists) ?? "";
    }

    // Installs the companion carried by the setup. A bundled companion replaces an older
    // component that MayBi installed itself, so updates bring the matching engine.
    internal static bool InstallBundled(Stream? payload, string appDirectory)
    {
        if (payload == null) return false;
        string extracted = Path.Combine(Path.GetTempPath(), "MayBi.SceneHost." + Guid.NewGuid().ToString("N"));
        try
        {
            ExtractPayload(payload, extracted);
            Install(extracted, appDirectory, replaceOwned: true);
            return true;
        }
        finally { if (Directory.Exists(extracted)) Directory.Delete(extracted, recursive: true); }
    }

    internal static void ExtractPayload(Stream payload, string destination)
    {
        string root = Path.GetFullPath(destination);
        if (Directory.Exists(root) || File.Exists(root)) throw new IOException("Use a new folder for the scene host package.");
        using var archive = new ZipArchive(payload, ZipArchiveMode.Read, leaveOpen: true);
        if (archive.Entries.Count is 0 or > MaximumPayloadEntries)
            throw new InvalidDataException("The bundled scene host package has an invalid number of files.");
        long total = 0;
        var names = new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
        Directory.CreateDirectory(root);
        foreach (var entry in archive.Entries)
        {
            string name = entry.FullName.Replace('\\', '/');
            if (name.EndsWith('/')) continue;
            if (name.Length == 0 || name.StartsWith('/') || name.Contains(':') ||
                name.Split('/').Any(part => part.Length == 0 || part == "." || part == ".."))
                throw new InvalidDataException("The bundled scene host package has an unsafe file name.");
            if (!names.Add(name)) throw new InvalidDataException("The bundled scene host package repeats a file.");
            total += entry.Length;
            if (entry.Length < 0 || total > MaximumPayloadSize)
                throw new InvalidDataException("The bundled scene host package is too large.");
            string target = Path.GetFullPath(Path.Combine(root, name));
            if (!IsWithin(root, target)) throw new InvalidDataException("The bundled scene host package has an unsafe file name.");
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            entry.ExtractToFile(target, overwrite: false);
        }
    }

    internal static void Install(string packageDirectory, string appDirectory) => Install(packageDirectory, appDirectory, replaceOwned: false);

    private static void Install(string packageDirectory, string appDirectory, bool replaceOwned)
    {
        var package = new DirectoryInfo(packageDirectory);
        string destination = Path.GetFullPath(Path.Combine(appDirectory, DirectoryName));
        if (!package.Exists || (package.Attributes & FileAttributes.ReparsePoint) != 0)
            throw new IOException("Choose a local MayBi scene host package folder.");
        string source = Path.TrimEndingDirectorySeparator(package.FullName);
        if (string.Equals(source, destination, StringComparison.OrdinalIgnoreCase)) return;
        if (IsWithin(source, destination) || IsWithin(destination, source))
            throw new IOException("The scene host package and its installation folder must be separate.");

        var files = package.GetFiles();
        foreach (string name in new[] { Executable, "avcodec-62.dll", "avformat-62.dll", "avutil-60.dll", "libc++.dll",
            "libunwind.dll", "swresample-6.dll", "swscale-9.dll", "LICENSE-GPL.txt", "THIRD-PARTY-NOTICES.md" })
            if (!files.Any(file => file.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
                throw new IOException("The MayBi scene host package is incomplete: " + name);
        using (var stream = File.OpenRead(Path.Combine(package.FullName, Executable)))
        using (var reader = new PEReader(stream))
            if ((ushort)reader.PEHeaders.CoffHeader.Machine != RuntimePlatform.PeMachine)
                throw new BadImageFormatException("The scene host package does not match the setup architecture.");

        string staging = destination + "." + Guid.NewGuid().ToString("N") + ".new";
        try
        {
            Directory.CreateDirectory(staging);
            CopyPackage(package, staging);
            var installedFiles = Directory.EnumerateFiles(staging, "*", SearchOption.AllDirectories)
                .Select(file => Path.GetRelativePath(staging, file)).ToArray();
            File.WriteAllLines(Path.Combine(staging, OwnershipMarker), installedFiles);
            // The companion is installed as one directory so its executable and DLLs always match.
            if (Directory.Exists(destination))
            {
                // Maintain an already deployed component when the same package is supplied again.
                if (IsIdentical(staging, destination)) return;
                if (!replaceOwned || !IsOwned(destination))
                    throw new IOException("A different SceneHost component is already installed. Keep the existing component or choose another installation folder.");
                Replace(staging, destination);
                return;
            }
            Directory.Move(staging, destination);
        }
        finally { if (Directory.Exists(staging)) Directory.Delete(staging, recursive: true); }
    }

    // Only a folder that MayBi created (it holds the ownership marker) is ever replaced.
    private static bool IsOwned(string destination) =>
        !File.GetAttributes(destination).HasFlag(FileAttributes.ReparsePoint) &&
        File.Exists(Path.Combine(destination, OwnershipMarker)) &&
        !File.GetAttributes(Path.Combine(destination, OwnershipMarker)).HasFlag(FileAttributes.ReparsePoint);

    private static void Replace(string staging, string destination)
    {
        // Leftovers from an earlier replacement that could not be deleted at the time.
        foreach (string leftover in Directory.EnumerateDirectories(Path.GetDirectoryName(destination)!).Where(IsRetired))
        {
            try { if (!File.GetAttributes(leftover).HasFlag(FileAttributes.ReparsePoint)) Directory.Delete(leftover, recursive: true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
        string retired = destination + "." + Guid.NewGuid().ToString("N") + ".old";
        // A running companion keeps its files open, so the move fails and the old component stays whole.
        Directory.Move(destination, retired);
        try { Directory.Move(staging, destination); }
        catch
        {
            Directory.Move(retired, destination);
            throw;
        }
        try { Directory.Delete(retired, recursive: true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    // Windows wildcards would also match "SceneHost" itself, so retired copies are matched by exact name.
    internal static bool IsRetired(string path) =>
        System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(path), "^" + DirectoryName + @"\.[0-9a-f]{32}\.old$");

    private static bool IsWithin(string parent, string child) =>
        child.StartsWith(Path.EndsInDirectorySeparator(parent) ? parent : parent + Path.DirectorySeparatorChar,
            StringComparison.OrdinalIgnoreCase);

    private static void CopyPackage(DirectoryInfo source, string destination)
    {
        foreach (var entry in source.EnumerateFileSystemInfos())
        {
            if ((entry.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new IOException("The scene host package contains a linked file or folder.");
            if (entry.Name.Equals(OwnershipMarker, StringComparison.OrdinalIgnoreCase)) continue;
            string target = Path.Combine(destination, entry.Name);
            if (entry is DirectoryInfo folder)
            {
                Directory.CreateDirectory(target);
                CopyPackage(folder, target);
            }
            else File.Copy(entry.FullName, target);
        }
    }

    private static bool IsIdentical(string staging, string destination)
    {
        if (File.GetAttributes(destination).HasFlag(FileAttributes.ReparsePoint)) return false;
        foreach (var entry in Directory.EnumerateFileSystemEntries(staging))
        {
            string name = Path.GetFileName(entry);
            if (name == OwnershipMarker) continue;
            string existing = Path.Combine(destination, name);
            if (!Path.Exists(existing) || File.GetAttributes(existing).HasFlag(FileAttributes.ReparsePoint)) return false;
            if (Directory.Exists(entry))
            {
                if (!Directory.Exists(existing) || !IsIdentical(entry, existing)) return false;
            }
            else
            {
                using var left = File.OpenRead(entry);
                using var right = File.OpenRead(existing);
                if (left.Length != right.Length || !System.Security.Cryptography.SHA256.HashData(left).AsSpan()
                    .SequenceEqual(System.Security.Cryptography.SHA256.HashData(right))) return false;
            }
        }
        return true;
    }
}
