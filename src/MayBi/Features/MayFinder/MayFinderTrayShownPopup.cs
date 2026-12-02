using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace MayBi;

// Some native frameworks expose popup SHOW/HIDE rather than WinEvent menu events.
// These adapters describe the two observed protocols, never an app-wide exemption.
internal static class MayFinderTrayShownPopupPolicy
{
    internal static bool Qt(string ownerClass,string popupClass,bool sameOwnerThread,long style)
    {
        const string suffix="TrayIconMessageWindowClass";
        return sameOwnerThread&&Popup(style)&&ownerClass.StartsWith("Qt",StringComparison.Ordinal)&&ownerClass.EndsWith(suffix,StringComparison.Ordinal)&&
            popupClass==ownerClass[..^suffix.Length]+"QWindowPopupSaveBits";
    }
    internal static bool Steam(string ownerClass,string popupClass,bool verifiedChild,bool sameHostThread,string hostClass,long hostStyle,long style)
        =>ownerClass=="vguiPopupWindow"&&popupClass=="SDL_app"&&verifiedChild&&sameHostThread&&hostClass=="SDL_app"&&(hostStyle&0xd0000000L)==0&&Popup(style);
    internal static bool Popup(long style)=>(style&0x80000000L)!=0&&(style&0x40000000L)==0;
    internal static bool Fresh(long age,bool hasRoot)=>age>=0&&age<32000&&(hasRoot||age<2000);
    internal static bool SteamChild(string ownerPath,string childPath,uint ownerPid,uint parentPid,long ownerCreated,long childCreated)
    {
        if(ownerPid==0||parentPid!=ownerPid||ownerCreated==0||childCreated<ownerCreated||!Path.GetFileName(ownerPath).Equals("steam.exe",StringComparison.OrdinalIgnoreCase))return false;
        string? directory=Path.GetDirectoryName(ownerPath);if(string.IsNullOrEmpty(directory))return false;
        return childPath.Equals(Path.Combine(directory,"bin","cef","cef.win64","steamwebhelper.exe"),StringComparison.OrdinalIgnoreCase);
    }
}

internal sealed class MayFinderTraySteamChildren:IDisposable
{
    private readonly Dictionary<uint,IntPtr> processes=new();
    internal IEnumerable<uint> Pids=>processes.Keys;
    internal bool Current(uint pid)=>processes.TryGetValue(pid,out var handle)&&WaitForSingleObject(handle,0)==258;
    internal MayFinderTraySteamChildren(uint ownerPid,long ownerCreated,IntPtr ownerProcess,string ownerClass)
    {
        if(ownerClass!="vguiPopupWindow")return;
        string ownerPath=PathOf(ownerProcess);if(!Path.GetFileName(ownerPath).Equals("steam.exe",StringComparison.OrdinalIgnoreCase))return;
        var snapshot=CreateToolhelp32Snapshot(2,0);if(snapshot==IntPtr.Zero||snapshot==new IntPtr(-1))return;
        try
        {
            var entry=new ProcessEntry{Size=(uint)Marshal.SizeOf<ProcessEntry>()};int count=0;
            if(Process32First(snapshot,ref entry))do
            {
                if(++count>65536)break;
                if(entry.ParentPid!=ownerPid||!entry.Executable.Equals("steamwebhelper.exe",StringComparison.OrdinalIgnoreCase))continue;
                var handle=OpenProcess(0x101000,false,entry.Pid);if(handle==IntPtr.Zero)continue;
                if(GetProcessTimes(handle,out long created,out _,out _,out _)&&WaitForSingleObject(handle,0)==258&&MayFinderTrayShownPopupPolicy.SteamChild(ownerPath,PathOf(handle),ownerPid,entry.ParentPid,ownerCreated,created))processes.Add(entry.Pid,handle);
                else CloseHandle(handle);
            }while(Process32Next(snapshot,ref entry));
        }
        finally{CloseHandle(snapshot);}
    }
    private static string PathOf(IntPtr process){var path=new StringBuilder(32768);int size=path.Capacity;return QueryFullProcessImageName(process,0,path,ref size)?path.ToString():"";}
    public void Dispose(){foreach(var handle in processes.Values)CloseHandle(handle);processes.Clear();}
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]private struct ProcessEntry
    {
        internal uint Size,Usage,Pid;internal IntPtr Heap;internal uint Module,Threads,ParentPid;internal int Priority;internal uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=260)]internal string Executable;
    }
    [DllImport("kernel32.dll")]private static extern IntPtr CreateToolhelp32Snapshot(uint flags,uint pid);
    [DllImport("kernel32.dll",EntryPoint="Process32FirstW",CharSet=CharSet.Unicode)]private static extern bool Process32First(IntPtr snapshot,ref ProcessEntry entry);
    [DllImport("kernel32.dll",EntryPoint="Process32NextW",CharSet=CharSet.Unicode)]private static extern bool Process32Next(IntPtr snapshot,ref ProcessEntry entry);
    [DllImport("kernel32.dll")]private static extern IntPtr OpenProcess(uint access,bool inherit,uint pid);
    [DllImport("kernel32.dll")]private static extern bool GetProcessTimes(IntPtr process,out long created,out long exited,out long kernel,out long user);
    [DllImport("kernel32.dll")]private static extern uint WaitForSingleObject(IntPtr handle,uint milliseconds);
    [DllImport("kernel32.dll")]private static extern bool CloseHandle(IntPtr handle);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]private static extern bool QueryFullProcessImageName(IntPtr process,uint flags,StringBuilder path,ref int size);
}
