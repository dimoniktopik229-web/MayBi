using System;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

namespace MayBi;

// How much the recycle bins of all disks hold, and emptying them.
internal static class RecycleBin
{
    internal readonly record struct Contents(bool Known,long Bytes,long Count);
    // Its own shell thread: a full bin takes long to read or to empty and must
    // not hold back icons and the app list.
    internal static Task<Contents> ReadAsync()=>ShellWorker.Run("recycle bin",()=>
    {
        var info=new QueryInfo{Size=Marshal.SizeOf<QueryInfo>()};
        return SHQueryRecycleBin(null,ref info)==0?new Contents(true,Math.Max(0,info.Bytes),Math.Max(0,info.Count)):default;
    });
    // The card has asked already, so Windows does not ask again. Its progress
    // window stays for a long deletion.
    internal static Task<bool> EmptyAsync()=>ShellWorker.Run("recycle bin",()=>SHEmptyRecycleBin(IntPtr.Zero,null,1)==0);

    [StructLayout(LayoutKind.Sequential)]private struct QueryInfo{public int Size;public long Bytes,Count;}
    [DllImport("shell32.dll",CharSet=CharSet.Unicode)]private static extern int SHQueryRecycleBin(string? root,ref QueryInfo info);
    [DllImport("shell32.dll",CharSet=CharSet.Unicode)]private static extern int SHEmptyRecycleBin(IntPtr window,string? root,uint flags);
}
