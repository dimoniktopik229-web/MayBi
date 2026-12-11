using System;
using System.Buffers.Binary;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;

namespace MayBi;

internal static class NativeSettingsStylerPayload
{
    private const string Resource = "MayBi.NativeSettingsStyler.x64";
    // ALL APPLICATION PACKAGES and ALL RESTRICTED APPLICATION PACKAGES. The packaged Settings app
    // cannot load a library from a folder that lacks an access entry for these groups.
    private static readonly string[] PackagedApplicationGroups = ["S-1-15-2-1", "S-1-15-2-2"];

    internal static bool IsAvailable => RuntimeInformation.ProcessArchitecture == Architecture.X64 &&
        RuntimeInformation.OSArchitecture == Architecture.X64 &&
        typeof(NativeSettingsStylerPayload).Assembly.GetManifestResourceInfo(Resource) != null;

    internal static string Extract(string profile)
    {
        using var stream = typeof(NativeSettingsStylerPayload).Assembly.GetManifestResourceStream(Resource) ??
            throw new FileNotFoundException("Missing native Settings styling component.");
        if (stream.Length is < 512 or > 32 * 1024 * 1024)
            throw new BadImageFormatException("Invalid native Settings styling component size.");
        byte[] bytes = new byte[(int)stream.Length];
        stream.ReadExactly(bytes);
        int header = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(0x3c));
        if (!bytes.AsSpan(0, 2).SequenceEqual("MZ"u8) || header < 0x40 || header > bytes.Length - 24 ||
            !bytes.AsSpan(header, 4).SequenceEqual("PE\0\0"u8) ||
            BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(header + 4)) != 0x8664 ||
            (BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(header + 22)) & 0x2000) == 0)
            throw new BadImageFormatException("Native Settings styling requires the x64 library.");

        byte[] hash = SHA256.HashData(bytes);
        string root = Path.Combine(profile, "native-settings-styler");
        string directory = Path.Combine(root, Convert.ToHexString(hash));
        foreach (string folder in new[] { root, directory })
        {
            if ((Directory.CreateDirectory(folder).Attributes & FileAttributes.ReparsePoint) != 0)
                throw new IOException("Native Settings styling components cannot be loaded through a link.");
        }
        // Only this component's own folder is opened to packaged applications, before the library
        // is written so that the file inherits the entries.
        GrantPackagedApplicationAccess(directory);
        string path = Path.Combine(directory, "MayBi.NativeSettingsStyler.dll");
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
            throw new IOException("Native Settings styling library points to a link.");
        using var actual = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        if (actual.Length != bytes.Length || !CryptographicOperations.FixedTimeEquals(SHA256.HashData(actual), hash))
            throw new InvalidDataException("Native Settings styling component checksum mismatch.");
        return path;
    }

    // Grants read and execute, inherited by the library, to the two package groups. Present entries are kept.
    internal static void GrantPackagedApplicationAccess(string directory)
    {
        const FileSystemRights rights = FileSystemRights.ReadAndExecute | FileSystemRights.Synchronize;
        const InheritanceFlags inheritance = InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit;
        var folder = new DirectoryInfo(directory);
        DirectorySecurity security = folder.GetAccessControl(AccessControlSections.Access);
        bool changed = false;
        foreach (string sid in PackagedApplicationGroups)
        {
            bool present = security.GetAccessRules(true, true, typeof(SecurityIdentifier))
                .OfType<FileSystemAccessRule>()
                .Any(rule => rule.IdentityReference.Value == sid && rule.AccessControlType == AccessControlType.Allow &&
                    (rule.FileSystemRights & rights) == rights && (rule.InheritanceFlags & inheritance) == inheritance);
            if (present) continue;
            security.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(sid), rights, inheritance,
                PropagationFlags.None, AccessControlType.Allow));
            changed = true;
        }
        if (changed) folder.SetAccessControl(security);
    }
}
