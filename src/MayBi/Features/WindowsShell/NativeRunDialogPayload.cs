using System;
using System.Buffers.Binary;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace MayBi;

internal static class NativeRunDialogPayload
{
    private const string Resource = "MayBi.NativeRunDialog.x64";

    internal static bool IsAvailable => RuntimeInformation.ProcessArchitecture == Architecture.X64 &&
        RuntimeInformation.OSArchitecture == Architecture.X64 &&
        typeof(NativeRunDialogPayload).Assembly.GetManifestResourceInfo(Resource) != null;

    internal static string Extract(string profile)
    {
        using var stream = typeof(NativeRunDialogPayload).Assembly.GetManifestResourceStream(Resource) ??
            throw new FileNotFoundException("Missing native Run dialog component.");
        if (stream.Length is < 512 or > 16 * 1024 * 1024)
            throw new BadImageFormatException("Invalid native Run dialog component size.");
        byte[] bytes = new byte[(int)stream.Length];
        stream.ReadExactly(bytes);
        int header = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(0x3c));
        if (!bytes.AsSpan(0, 2).SequenceEqual("MZ"u8) || header < 0x40 || header > bytes.Length - 24 ||
            !bytes.AsSpan(header, 4).SequenceEqual("PE\0\0"u8) ||
            BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(header + 4)) != 0x8664 ||
            (BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(header + 22)) & 0x2000) == 0)
            throw new BadImageFormatException("Native Run dialog styling requires the x64 library.");

        byte[] hash = SHA256.HashData(bytes);
        string root = Path.Combine(profile, "native-run-dialog");
        string directory = Path.Combine(root, Convert.ToHexString(hash));
        foreach (string folder in new[] { root, directory })
        {
            if ((Directory.CreateDirectory(folder).Attributes & FileAttributes.ReparsePoint) != 0)
                throw new IOException("Native Run dialog components cannot be loaded through a link.");
        }
        string path = Path.Combine(directory, "MayBi.NativeRunDialog.dll");
        if (!File.Exists(path))
        {
            string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllBytes(temporary, bytes);
                try { File.Move(temporary, path); }
                catch (IOException) when (File.Exists(path)) { }
            }
            finally { File.Delete(temporary); }
        }
        if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
            throw new IOException("Native Run dialog library points to a link.");
        using var actual = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        if (actual.Length != bytes.Length || !CryptographicOperations.FixedTimeEquals(SHA256.HashData(actual), hash))
            throw new InvalidDataException("Native Run dialog component checksum mismatch.");
        return path;
    }
}
