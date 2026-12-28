using System;
using System.IO;
using System.Security.Cryptography;

namespace MayBi;

internal static partial class ExplorerRoutingRegistration
{
    internal static bool TryEnable(string executable, out string error)
    {
        if (!File.Exists(executable)) { error = "The installed MayBi executable was not found."; return false; }
        return Execute(executable, EnsureExplorerLauncher, null, out error);
    }

    internal static void MaintainAfterInstall(string previousExecutable, string executable)
    {
        if (!Execute(executable, EnsureExplorerLauncher, previousExecutable, out string error))
            throw new IOException(error);
    }

    private static string EnsureExplorerLauncher()
    {
        string directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MayBi", "ExplorerIntegration");
        Directory.CreateDirectory(directory);
        if (File.GetAttributes(directory).HasFlag(FileAttributes.ReparsePoint))
            throw new IOException("The File Explorer launcher folder is a link.");
        // Provision the companion before refreshing the registered launcher.
        // Older builds without the optional resource retain direct dispatch.
        using (var selection = typeof(ExplorerRoutingRegistration).Assembly.GetManifestResourceStream("MayBi.ExplorerSelection"))
            if (selection != null) EnsurePayload(selection, Path.Combine(directory, "MayBi.ExplorerSelection.exe"));
        using var payload = typeof(ExplorerRoutingRegistration).Assembly.GetManifestResourceStream("MayBi.ExplorerLauncher")
            ?? throw new IOException("The File Explorer launcher is missing from this MayBi build.");
        string path = Path.Combine(directory, "MayBi.ExplorerLauncher.exe");
        EnsurePayload(payload, path);
        return path;
    }

    private static void EnsurePayload(Stream payload, string path)
    {
        string directory = Path.GetDirectoryName(path)!;
        if (File.Exists(path))
        {
            if (File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint))
                throw new IOException("The File Explorer launcher file is a link.");
            using var installed = File.OpenRead(path);
            if (SHA256.HashData(payload).AsSpan().SequenceEqual(SHA256.HashData(installed))) return;
            payload.Position = 0;
        }

        string staged = Path.Combine(directory, Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            using (var file = new FileStream(staged, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                payload.CopyTo(file);
                file.Flush(flushToDisk: true);
            }
            File.Move(staged, path, overwrite: true);
        }
        finally { File.Delete(staged); }
    }
}
