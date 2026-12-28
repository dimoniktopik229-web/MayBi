using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace MayBi;

public sealed partial class Settings
{
    public Dictionary<string, string> FileOperationPreviewOptions { get; set; } = new(StringComparer.Ordinal);
}

internal sealed class FileOperationPreviewSession : IDisposable
{
    private const string Resource = "MayBi.FileOperationPreview.x64";
    private const string Executable = "MayBi.FileOperationPreview.exe";
    private Process? process;

    internal static bool IsAvailable => RuntimeInformation.OSArchitecture == Architecture.X64 &&
        typeof(FileOperationPreviewSession).Assembly.GetManifestResourceInfo(Resource) != null;

    internal void Show(string profile, IReadOnlyDictionary<string, string> options)
    {
        if (process is null || process.HasExited)
        {
            Dispose();
            var info = new ProcessStartInfo(Extract(profile))
            {
                UseShellExecute = false,
                RedirectStandardInput = true,
                StandardInputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false)
            };
            process = Process.Start(info) ?? throw new IOException("The file operation preview did not start.");
        }
        Update(options);
    }

    internal void Update(IReadOnlyDictionary<string, string> options)
    {
        if (process is null || process.HasExited) return;
        var text = new StringBuilder();
        foreach (var (name, value) in options)
        {
            if (name is "preview.language" || name.Length > 100 || value is null || value.Length > 100 ||
                name.IndexOfAny(['\t', '\r', '\n', '\0']) >= 0 || value.IndexOfAny(['\t', '\r', '\n', '\0']) >= 0)
                continue;
            text.Append(name).Append('\t').Append(value).Append('\n');
        }
        text.Append("preview.language\t").Append(Localization.Language).Append("\napply\n");
        process.StandardInput.Write(text.ToString());
        process.StandardInput.Flush();
    }

    private static string Extract(string profile)
    {
        using var payload = typeof(FileOperationPreviewSession).Assembly.GetManifestResourceStream(Resource) ??
            throw new FileNotFoundException("Missing File Operation Styler preview.");
        if (payload.Length is < 512 or > 16 * 1024 * 1024)
            throw new BadImageFormatException("Invalid File Operation Styler preview size.");
        byte[] bytes = new byte[(int)payload.Length];
        payload.ReadExactly(bytes);

        byte[] hash = SHA256.HashData(bytes);
        string directory = Path.Combine(profile, "file-operation-preview");
        string version = Path.Combine(directory, Convert.ToHexString(hash));
        foreach (string folder in new[] { directory, version })
        {
            if ((Directory.CreateDirectory(folder).Attributes & FileAttributes.ReparsePoint) != 0)
                throw new IOException("The File Operation Styler preview path contains a link.");
        }

        string target = Path.Combine(version, Executable);
        if (!File.Exists(target))
        {
            string pending = Path.Combine(version, Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                using (var output = new FileStream(pending, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    output.Write(bytes);
                    output.Flush(flushToDisk: true);
                }
                try { File.Move(pending, target); }
                catch (IOException) when (File.Exists(target)) { }
            }
            finally { File.Delete(pending); }
        }

        if ((File.GetAttributes(target) & FileAttributes.ReparsePoint) != 0)
            throw new IOException("The File Operation Styler preview file points to a link.");
        using var existing = File.Open(target, FileMode.Open, FileAccess.Read, FileShare.Read);
        if (existing.Length != bytes.Length ||
            !CryptographicOperations.FixedTimeEquals(hash, SHA256.HashData(existing)))
            throw new InvalidDataException("The File Operation Styler preview checksum is invalid.");
        return target;
    }

    public void Dispose()
    {
        if (process is null) return;
        try { process.StandardInput.Close(); }
        catch (IOException) { }
        finally
        {
            process.Dispose();
            process = null;
        }
    }
}
