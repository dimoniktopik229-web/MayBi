using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace MayBi;

internal static class SteamExplorerStoreDirectory
{
    internal static string Resolve(string storeRoot)
    {
        // The MayBi Store already chose and opened its own profile directory.
        // Resolve that boundary by handle, including junctions in its ancestors.
        // Paths created by Steam Explorer below this boundary are checked separately.
        const uint openExisting = 3;
        const uint backupSemantics = 0x02000000;
        using var directory = CreateFileW(Path.GetFullPath(storeRoot), 0,
            FileShare.ReadWrite | FileShare.Delete, IntPtr.Zero, openExisting, backupSemantics, IntPtr.Zero);
        if (directory.IsInvalid)
            throw NativeFailure("Could not open the MayBi profile directory.");

        // FILE_NAME_NORMALIZED | VOLUME_NAME_DOS. Explorer expects DOS or UNC paths.
        var path = new StringBuilder(512);
        uint length = GetFinalPathNameByHandleW(directory, path, (uint)path.Capacity, 0);
        if (length >= path.Capacity)
        {
            if (length > 32768)
                throw new PathTooLongException("The MayBi profile directory path is too long.");
            path.EnsureCapacity(checked((int)length));
            length = GetFinalPathNameByHandleW(directory, path, (uint)path.Capacity, 0);
        }
        if (length == 0 || length >= path.Capacity)
            throw NativeFailure("Could not resolve the MayBi profile directory.");

        string finalPath = path.ToString();
        if (finalPath.StartsWith(@"\\?\UNC\", StringComparison.OrdinalIgnoreCase))
            return @"\\" + finalPath[8..];
        if (finalPath.Length >= 7 && finalPath.StartsWith(@"\\?\", StringComparison.Ordinal) &&
            char.IsAsciiLetter(finalPath[4]) && finalPath[5] == ':' && finalPath[6] == '\\')
            return finalPath[4..];
        throw new IOException("The resolved MayBi profile has no Explorer-compatible path.");
    }

    private static IOException NativeFailure(string message)
        => new(message, new Win32Exception(Marshal.GetLastWin32Error()));

    [DllImport("kernel32.dll", ExactSpelling = true, CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateFileW(string path, uint access, FileShare share, IntPtr security,
        uint disposition, uint flags, IntPtr templateFile);

    [DllImport("kernel32.dll", ExactSpelling = true, CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern uint GetFinalPathNameByHandleW(SafeFileHandle handle, StringBuilder path, uint capacity, uint flags);
}
