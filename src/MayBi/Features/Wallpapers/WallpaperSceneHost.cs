using System;
using System.IO;
using System.Linq;
using System.Reflection.PortableExecutable;

namespace MayBi;

internal static class WallpaperSceneHost
{
    internal const string Executable = "MayBi.SceneHost.exe";
    internal const string DirectoryName = "SceneHost";
    private const string OwnershipMarker = ".maybi-scene-host";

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

    internal static void Install(string packageDirectory, string appDirectory)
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
                if (!IsIdentical(staging, destination))
                    throw new IOException("A different SceneHost component is already installed. Keep the existing component or choose another installation folder.");
                return;
            }
            Directory.Move(staging, destination);
        }
        finally { if (Directory.Exists(staging)) Directory.Delete(staging, recursive: true); }
    }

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
