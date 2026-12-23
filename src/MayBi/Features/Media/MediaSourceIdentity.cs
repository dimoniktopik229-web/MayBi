using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace MayBi;

internal sealed record MediaProcessIdentity(int Pid,int ParentPid,string ExecutablePath,string? AppId);
internal sealed record MediaWindowIdentity(int Pid,string AppId);

// A discovery-local identity snapshot. PeakCache renews discovery every two seconds;
// no process or window inspection runs in the render loop, and a new media source
// cannot inherit the previous source's process mapping.
internal sealed class MediaSourceIdentity
{
    private readonly string source;
    private readonly Func<int,MediaProcessIdentity?> readProcess;
    private readonly Func<IReadOnlySet<int>,IEnumerable<MediaWindowIdentity>> readWindows;
    private readonly Dictionary<int,MediaProcessIdentity?> processes=new();
    internal MediaSourceIdentity(string source,Func<int,MediaProcessIdentity?> readProcess,Func<IReadOnlySet<int>,IEnumerable<MediaWindowIdentity>> readWindows)
    {this.source=source;this.readProcess=readProcess;this.readWindows=readWindows;}
    internal static MediaSourceIdentity Create(string source)
    {var native=new NativeSnapshot();return new(source,native.ReadProcess,native.ReadWindows);}
    internal static IReadOnlyDictionary<int,int> ProcessParents()=>NativeSnapshot.ReadParents();
    private MediaProcessIdentity? Process(int pid)
    {
        if(!processes.TryGetValue(pid,out var identity))processes[pid]=identity=readProcess(pid);
        return identity?.Pid==pid?identity:null;
    }
    internal bool Matches(int pid)
    {
        var candidate=Process(pid);if(candidate==null || string.IsNullOrWhiteSpace(source))return false;
        if(string.Equals(source,candidate.AppId,StringComparison.OrdinalIgnoreCase))return true;
        if(!Path.IsPathFullyQualified(candidate.ExecutablePath))return false;
        var ancestors=new HashSet<int>();var owners=new HashSet<int>();var current=candidate;
        for(int depth=0;current!=null && depth<32 && ancestors.Add(current.Pid);depth++)
        {
            if(string.Equals(candidate.ExecutablePath,current.ExecutablePath,StringComparison.OrdinalIgnoreCase))owners.Add(current.Pid);
            current=current.ParentPid>0?Process(current.ParentPid):null;
        }
        foreach(var window in readWindows(owners))
        {
            if(!ancestors.Contains(window.Pid) || !string.Equals(source,window.AppId,StringComparison.OrdinalIgnoreCase))continue;
            var owner=Process(window.Pid);
            // The exact window owner must be this audio process or its ancestor,
            // and its full executable path must agree. Same-name installs and
            // sibling browser profiles never become matches by path alone.
            if(owner!=null && string.Equals(candidate.ExecutablePath,owner.ExecutablePath,StringComparison.OrdinalIgnoreCase))return true;
        }
        return false;
    }

    private sealed class NativeSnapshot
    {
        private Dictionary<int,int>? parents;
        private List<(IntPtr Window,int Pid)>? windows;
        private readonly Dictionary<IntPtr,string?> windowIds=new();
        internal MediaProcessIdentity? ReadProcess(int pid)
        {
            IntPtr handle=OpenProcess(0x1000,false,(uint)pid);if(handle==IntPtr.Zero)return null;
            try
            {
                var path=new StringBuilder(32768);uint size=(uint)path.Capacity;
                string executable=QueryFullProcessImageName(handle,0,path,ref size)?path.ToString():"";
                uint length=0;string? appId=null;
                if(GetApplicationUserModelId(handle,ref length,null)==122 && length is >0 and <=2048)
                {var id=new StringBuilder((int)length);if(GetApplicationUserModelId(handle,ref length,id)==0)appId=id.ToString();}
                parents??=ReadParents();parents.TryGetValue(pid,out int parent);
                return new(pid,parent,executable,appId);
            }
            finally{CloseHandle(handle);}
        }
        internal IEnumerable<MediaWindowIdentity> ReadWindows(IReadOnlySet<int> allowed)
        {
            if(windows==null)
            {
                windows=new();EnumWindows((window,_)=>{GetWindowThreadProcessId(window,out uint pid);if(pid<=int.MaxValue)windows.Add((window,(int)pid));return windows.Count<4096;},IntPtr.Zero);
            }
            foreach(var window in windows)
            {
                if(!allowed.Contains(window.Pid))continue;
                GetWindowThreadProcessId(window.Window,out uint currentPid);if(currentPid!=window.Pid)continue;
                if(!windowIds.TryGetValue(window.Window,out string? id))windowIds[window.Window]=id=WindowAppId(window.Window);
                if(!string.IsNullOrWhiteSpace(id))yield return new(window.Pid,id);
            }
        }
        internal static Dictionary<int,int> ReadParents()
        {
            var result=new Dictionary<int,int>();IntPtr snapshot=CreateToolhelp32Snapshot(2,0);
            if(snapshot==IntPtr.Zero || snapshot==new IntPtr(-1))return result;
            try
            {
                var entry=new ProcessEntry{Size=(uint)Marshal.SizeOf<ProcessEntry>()};
                if(Process32First(snapshot,ref entry))do
                {if(entry.Pid<=int.MaxValue && entry.ParentPid<=int.MaxValue)result[(int)entry.Pid]=(int)entry.ParentPid;}
                while(result.Count<65536 && Process32Next(snapshot,ref entry));
            }
            finally{CloseHandle(snapshot);}
            return result;
        }
        private static string? WindowAppId(IntPtr window)
        {
            IPropertyStore? store=null;
            try
            {
                var iid=typeof(IPropertyStore).GUID;
                if(SHGetPropertyStoreForWindow(window,ref iid,out store)!=0 || store==null)return null;
                var key=new PropertyKey{Format=new("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"),Id=5};
                if(store.GetValue(ref key,out var value)!=0)return null;
                try{return value.Type==31 && value.Pointer!=IntPtr.Zero?Marshal.PtrToStringUni(value.Pointer):null;}
                finally{PropVariantClear(ref value);}
            }
            catch(COMException){return null;}
            finally{if(store!=null)Marshal.FinalReleaseComObject(store);}
        }
    }
    private delegate bool EnumWindow(IntPtr window,IntPtr param);
    [DllImport("user32.dll")]private static extern bool EnumWindows(EnumWindow callback,IntPtr param);
    [DllImport("user32.dll")]private static extern uint GetWindowThreadProcessId(IntPtr window,out uint pid);
    [DllImport("kernel32.dll")]private static extern IntPtr OpenProcess(uint access,bool inherit,uint pid);
    [DllImport("kernel32.dll")]private static extern bool CloseHandle(IntPtr handle);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]private static extern bool QueryFullProcessImageName(IntPtr process,uint flags,StringBuilder path,ref uint length);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]private static extern int GetApplicationUserModelId(IntPtr process,ref uint length,StringBuilder? appId);
    [DllImport("kernel32.dll")]private static extern IntPtr CreateToolhelp32Snapshot(uint flags,uint pid);
    [DllImport("kernel32.dll",EntryPoint="Process32FirstW",CharSet=CharSet.Unicode)]private static extern bool Process32First(IntPtr snapshot,ref ProcessEntry entry);
    [DllImport("kernel32.dll",EntryPoint="Process32NextW",CharSet=CharSet.Unicode)]private static extern bool Process32Next(IntPtr snapshot,ref ProcessEntry entry);
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]private struct ProcessEntry
    {
        internal uint Size,Usage,Pid;internal IntPtr Heap;internal uint Module,Threads,ParentPid;internal int Priority;internal uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=260)]internal string Executable;
    }
    [DllImport("shell32.dll",PreserveSig=true)]private static extern int SHGetPropertyStoreForWindow(IntPtr window,ref Guid iid,[MarshalAs(UnmanagedType.Interface)]out IPropertyStore? store);
    [DllImport("ole32.dll")]private static extern int PropVariantClear(ref PropVariant value);
    [StructLayout(LayoutKind.Sequential)]private struct PropertyKey{internal Guid Format;internal uint Id;}
    [StructLayout(LayoutKind.Explicit,Size=24)]private struct PropVariant{[FieldOffset(0)]internal ushort Type;[FieldOffset(8)]internal IntPtr Pointer;}
    [ComImport,Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]private interface IPropertyStore
    {
        [PreserveSig]int GetCount(out uint count);
        [PreserveSig]int GetAt(uint index,out PropertyKey key);
        [PreserveSig]int GetValue(ref PropertyKey key,out PropVariant value);
        [PreserveSig]int SetValue(ref PropertyKey key,ref PropVariant value);
        [PreserveSig]int Commit();
    }
}
