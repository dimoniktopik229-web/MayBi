using System;
using System.Buffers.Binary;
using System.IO;
using System.Security.Cryptography;

namespace MayBi;

internal static class ExplorerStylePayload
{
    private const string HostName = "MayBi.ExplorerStyle.exe";
    private const string LibraryName = "lvt_tap_x64.dll";
    private const string HostResource = "MayBi.ExplorerStyle.Host.x64";
    private const string LibraryResource = "MayBi.ExplorerStyle.Xaml.x64";
    private static readonly object Gate = new();

    internal static bool IsEmbedded
    {
        get
        {
            var assembly = typeof(ExplorerStylePayload).Assembly;
            return assembly.GetManifestResourceInfo(HostResource) != null &&
                   assembly.GetManifestResourceInfo(LibraryResource) != null;
        }
    }

    internal static string? Extract(App app)
    {
        if (!IsEmbedded) return null;
        var host = ReadEmbedded(HostResource, dll: false);
        var library = ReadEmbedded(LibraryResource, dll: true);
        byte[] manifest = new byte[64];
        host.Hash.CopyTo(manifest, 0);
        library.Hash.CopyTo(manifest, 32);

        string root = Path.Combine(app.Store.DirectoryPath, "explorer-style");
        string directory = Path.Combine(root, Convert.ToHexString(SHA256.HashData(manifest)));
        lock (Gate)
        {
            EnsureDirectory(root);
            EnsureDirectory(directory);
            WriteVerified(directory, LibraryName, library.Bytes, library.Hash);
            return WriteVerified(directory, HostName, host.Bytes, host.Hash);
        }
    }

    private static (byte[] Bytes, byte[] Hash) ReadEmbedded(string resource, bool dll)
    {
        using var stream = typeof(ExplorerStylePayload).Assembly.GetManifestResourceStream(resource) ??
            throw new FileNotFoundException("Missing Explorer style component.");
        if (stream.Length is < 512 or > 16 * 1024 * 1024)
            throw new BadImageFormatException("Invalid Explorer style component size.");
        byte[] bytes = new byte[(int)stream.Length];
        stream.ReadExactly(bytes);
        int header = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(0x3c));
        if (BinaryPrimitives.ReadUInt16LittleEndian(bytes) != 0x5a4d ||
            header < 0x40 || header > bytes.Length - 26)
            throw new BadImageFormatException("Invalid Explorer style component header.");
        ReadOnlySpan<byte> pe = bytes.AsSpan(header);
        const ushort imageFileDll = 0x2000;
        if (BinaryPrimitives.ReadUInt32LittleEndian(pe) != 0x4550 ||
            BinaryPrimitives.ReadUInt16LittleEndian(pe[4..]) != 0x8664 ||
            BinaryPrimitives.ReadUInt16LittleEndian(pe[24..]) != 0x20b ||
            ((BinaryPrimitives.ReadUInt16LittleEndian(pe[22..]) & imageFileDll) != 0) != dll)
            throw new BadImageFormatException("Explorer style requires a matching x64 host and library.");
        return (bytes, SHA256.HashData(bytes));
    }

    private static void EnsureDirectory(string path)
    {
        Directory.CreateDirectory(path);
        RefuseLink(path);
    }

    private static void RefuseLink(string path)
    {
        if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
            throw new IOException("Explorer style components cannot be loaded through a link.");
    }

    private static string WriteVerified(string directory, string name, byte[] bytes, byte[] hash)
    {
        string path = Path.Combine(directory, name);
        if (!File.Exists(path))
        {
            string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    output.Write(bytes);
                    output.Flush(flushToDisk: true);
                }
                try { File.Move(temporary, path, overwrite: false); }
                catch (IOException) when (File.Exists(path)) { }
            }
            finally
            {
                File.Delete(temporary);
            }
        }

        RefuseLink(path);
        using var existing = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        if (existing.Length != bytes.Length ||
            !CryptographicOperations.FixedTimeEquals(SHA256.HashData(existing), hash))
            throw new InvalidDataException("Explorer style component checksum mismatch.");
        return path;
    }
}
