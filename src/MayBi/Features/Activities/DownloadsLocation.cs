using System;
using System.IO;
using System.Runtime.InteropServices;

namespace MayBi;

// Shared shell-folder metadata for the Start shortcut and browser progress, not a watcher.
internal static class DownloadsLocation
{
    internal static bool FinalName(string path)
    {
        string name=Path.GetFileName(path);string ext=Path.GetExtension(name).ToLowerInvariant();
        return !name.StartsWith('.') && !name.StartsWith('~') && ext is not (".tmp" or ".temp" or ".part" or ".partial" or ".crdownload" or ".download" or ".opdownload");
    }
    internal static string KnownFolder()
    {
        var id=new Guid("374DE290-123F-4565-9164-39C4925E467B");IntPtr path=IntPtr.Zero;
        try{Marshal.ThrowExceptionForHR(SHGetKnownFolderPath(ref id,0,IntPtr.Zero,out path));return Marshal.PtrToStringUni(path)??throw new IOException("Downloads folder unavailable.");}
        finally{if(path!=IntPtr.Zero)Marshal.FreeCoTaskMem(path);}
    }
    [DllImport("shell32.dll")] private static extern int SHGetKnownFolderPath(ref Guid id,uint flags,IntPtr token,out IntPtr path);
}
