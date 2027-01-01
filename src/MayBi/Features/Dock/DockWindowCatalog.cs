using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;

namespace MayBi;

internal sealed record DockWindow(IntPtr Handle,uint Pid,string Path,string Name,string Title,string Monitor,bool Minimized,string? AppId=null,int SourceWidth=0,int SourceHeight=0,long ProcessCreated=0)
{
    // An unreadable executable path (for example an elevated task window)
    // still has a real HWND/PID. Never group unrelated inaccessible apps as
    // "exe:" or invent a path that could later become a launch target.
    internal string Key=>string.IsNullOrWhiteSpace(Path)&&string.IsNullOrWhiteSpace(AppId)?$"window:{Pid}:{Handle}":DockPinPolicy.Key(Path,AppId);
    internal Shortcut Shortcut=>new(){Name=Name,Target=AppId!=null?"shell:AppsFolder\\"+AppId:Path,AppId=AppId};
}
internal sealed record DockEntry(string Id,Shortcut Shortcut,bool Pinned,DockWindow[] Windows);
internal sealed class DockProjection
{
    private readonly List<string> order=[];
    internal DockEntry[] Build(IReadOnlyList<Shortcut> pins,IReadOnlyDictionary<string,string> matches,IReadOnlyList<DockWindow> windows,bool showRunning)
    {
        // Match both identities without rebuilding their strings for every pin.
        var keyed=windows.Select(window=>(Window:window,Key:window.Key,ExecutableKey:DockPinPolicy.Key(window.Path))).ToArray();
        var result=new List<DockEntry>();var consumed=new HashSet<IntPtr>();
        foreach(var pin in pins)
        {
            string id=DockPinPolicy.Identity(pin);matches.TryGetValue(id,out var key);
            var running=key==null?[]:keyed.Where(w=>(w.Key.Equals(key,StringComparison.OrdinalIgnoreCase)||w.ExecutableKey.Equals(key,StringComparison.OrdinalIgnoreCase))&&
                consumed.Add(w.Window.Handle)).Select(w=>w.Window).ToArray();
            result.Add(new(id,pin,true,running));
        }
        var groups=keyed.Where(w=>!consumed.Contains(w.Window.Handle)).GroupBy(w=>w.Key,w=>w.Window,StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g=>g.Key,g=>g.ToArray(),StringComparer.OrdinalIgnoreCase);
        order.RemoveAll(id=>!groups.ContainsKey(id));foreach(var key in groups.Keys)if(!order.Contains(key,StringComparer.OrdinalIgnoreCase))order.Add(key);
        if(showRunning)foreach(var key in order){var group=groups[key];result.Add(new(key,group[0].Shortcut,false,group));}
        return result.ToArray();
    }
}
internal static class DockWindowCatalog
{
    // Version resources are disk/PE metadata, not window state. Reuse this
    // tiny bounded cache across foreground/catalog refreshes while still
    // resolving each current PID's executable path and window identity.
    private static readonly DockProductNameCache productNames=new(384,TimeSpan.FromMinutes(10));
    internal static DockWindow[] Read()
    {
        var result=new List<DockWindow>();var processes=new Dictionary<uint,(string Path,string Name)>();
        EnumWindows((hwnd,_)=>{
            if(result.Count>=256)return false;
            if(Describe(hwnd,processes) is {} window)result.Add(window);
            return true;
        },IntPtr.Zero);
        return result.ToArray();
    }
    // One window alone, for a change that concerns no other. Nothing when it does not belong on the list.
    internal static DockWindow? Read(IntPtr window)=>Describe(window,new());
    private static DockWindow? Describe(IntPtr hwnd,Dictionary<uint,(string Path,string Name)> processes)
    {
        try
        {
            if(!Native.IsWindowVisible(hwnd)||hwnd==Native.GetDesktopWindow()||hwnd==Native.GetShellWindow())return null;
            GetWindowThreadProcessId(hwnd,out uint pid);if(pid==0||pid==Environment.ProcessId)return null;
            int ex=Native.GetWindowLong(hwnd,-20);var owner=GetWindow(hwnd,4);
            if(!EligibleStyle(ex,owner!=IntPtr.Zero,owner!=IntPtr.Zero&&Native.IsWindowVisible(owner)))return null;
            if(DwmGetWindowAttribute(hwnd,14,out int cloaked,4)==0&&cloaked!=0)return null;
            var cls=new StringBuilder(128);GetClassName(hwnd,cls,cls.Capacity);
            string className=cls.ToString();
            if(className is "Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd" or "NotifyIconOverflowWindow")return null;
            var title=new StringBuilder(512);if(GetWindowText(hwnd,title,title.Capacity)<=0)return null;
            if(!processes.TryGetValue(pid,out var found))
            {
                var path=AudioMixer.LocalProcessImage(pid)??"";
                string productName;
                if(string.IsNullOrWhiteSpace(path))
                {
                    // ProcessName is presentation only. Failure to inspect
                    // protected process metadata must not erase its window.
                    try{using var process=Process.GetProcessById((int)pid);productName=process.ProcessName;}
                    catch{productName=title.ToString();}
                }
                else productName=productNames.Get(path,Environment.TickCount64,ReadProductName);
                found=(path,productName);processes[pid]=found;
            }
            var appId=ReadAppId(hwnd);
            // Legacy packaged apps expose their task window through a
            // frame-host process. Resolve the actual app child for grouping,
            // while retaining the top-level HWND/PID for safe activation.
            bool frameHosted=found.Path.EndsWith("ApplicationFrameHost.exe",StringComparison.OrdinalIgnoreCase);
            if(frameHosted)
            {
                EnumChildWindows(hwnd,(child,childArgument)=>
                {
                    var childClass=new StringBuilder(128);GetClassName(child,childClass,childClass.Capacity);
                    if(childClass.ToString()!="Windows.UI.Core.CoreWindow")return true;
                    GetWindowThreadProcessId(child,out uint childPid);var childPath=AudioMixer.LocalProcessImage(childPid);
                    if(string.IsNullOrWhiteSpace(childPath))return true;
                    found=(childPath,Path.GetFileNameWithoutExtension(childPath));appId??=ReadAppId(child);return false;
                },IntPtr.Zero);
            }
            string name=DisplayName(found.Path,found.Name,title.ToString());
            if(name.Equals("explorer",StringComparison.OrdinalIgnoreCase))name="File Explorer";
            if(frameHosted)name=title.ToString().Split(" - ")[0];
            bool minimized=Native.IsIconic(hwnd);var dimensions=WindowSize(hwnd,minimized);
            return new(hwnd,pid,found.Path,name,title.ToString(),System.Windows.Forms.Screen.FromHandle(hwnd).DeviceName,minimized,appId,dimensions.Width,dimensions.Height,DockProcessTermination.Capture(pid));
        }
        catch{return null;}
    }
    // Event-only fallback when a newly focused fullscreen application has not
    // appeared in the window catalog yet. No window caption or contents are read.
    internal static string? ForegroundProcessPath(IntPtr window)
    {
        if(window==IntPtr.Zero||!IsWindow(window)||GetWindowThreadProcessId(window,out uint pid)==0||pid==0||pid==Environment.ProcessId)return null;
        return AudioMixer.LocalProcessImage(pid);
    }
    private static string ReadProductName(string path)
    {
        try
        {
            var product=FileVersionInfo.GetVersionInfo(path).ProductName;
            if(!string.IsNullOrWhiteSpace(product)&&product.Length<100&&product!="Microsoft® Windows® Operating System")return product;
        }
        catch{}
        return Path.GetFileNameWithoutExtension(path);
    }
    // A regular task window can keep an invisible owner (common in desktop
    // frameworks). A visible owner's auxiliary popup is represented by its
    // task window unless the app explicitly requests its own taskbar entry.
    internal static bool EligibleStyle(int ex,bool owned,bool ownerVisible)=>(ex&(0x80|0x08000000))==0&&(!owned||!ownerVisible||(ex&0x40000)!=0);
    private static (int Width,int Height) WindowSize(IntPtr hwnd,bool minimized)
    {
        Native.GetWindowRect(hwnd,out var current);
        var placement=new Placement{Length=Marshal.SizeOf<Placement>()};
        bool known=minimized&&GetWindowPlacement(hwnd,ref placement);
        return SourceDimensions(current,placement.Normal,minimized,known);
    }
    internal static (int Width,int Height) SourceDimensions(Native.Rect current,Native.Rect normal,bool minimized,bool placementKnown)
    {
        var bounds=minimized&&placementKnown&&normal.Right>normal.Left&&normal.Bottom>normal.Top?normal:current;
        return (Math.Max(0,bounds.Right-bounds.Left),Math.Max(0,bounds.Bottom-bounds.Top));
    }
    // Some packages share build ProductName metadata between independently
    // named executables. An exact app-name caption is stronger evidence than
    // that package metadata; ordinary document/chat titles never rename apps.
    internal static string DisplayName(string path,string product,string caption)
    {
        string executable=Path.GetFileNameWithoutExtension(path);string title=caption.Trim();
        return !string.IsNullOrWhiteSpace(executable)&&title.Equals(executable,StringComparison.OrdinalIgnoreCase)?title:product;
    }
    private static string? ReadAppId(IntPtr hwnd)
    {
        IPropertyStore? store=null;PropVariant value=default;
        try
        {
            var iid=typeof(IPropertyStore).GUID;if(SHGetPropertyStoreForWindow(hwnd,ref iid,out store)!=0||store==null)return null;
            var key=new PropertyKey{Fmtid=new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"),Pid=5};
            if(store.GetValue(ref key,out value)!=0||value.Type!=31)return null;
            string? id=Marshal.PtrToStringUni(value.Pointer);return WindowsAppCatalog.ValidAppId(id)?id:null;
        }
        catch{return null;}
        finally{PropVariantClear(ref value);if(store!=null&&Marshal.IsComObject(store))Marshal.ReleaseComObject(store);}
    }
    // A desktop app's toast identity lives on its Start menu shortcut, and the shell can name the program behind it.
    internal static string? AppTarget(string appId)
    {
        IPropertyStore? store=null;PropVariant value=default;
        try
        {
            var iid=typeof(IPropertyStore).GUID;
            if(SHGetPropertyStoreFromParsingName("shell:AppsFolder\\"+appId,IntPtr.Zero,0,ref iid,out store)!=0||store==null)return null;
            var key=new PropertyKey{Fmtid=new Guid("B9B4B3FC-2B51-4A42-B5D8-324146AFCF25"),Pid=2};
            if(store.GetValue(ref key,out value)!=0||value.Type!=31)return null;
            string? path=Marshal.PtrToStringUni(value.Pointer);
            return path!=null&&Path.IsPathFullyQualified(path)&&path.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)?path:null;
        }
        catch{return null;}
        finally{PropVariantClear(ref value);if(store!=null&&Marshal.IsComObject(store))Marshal.ReleaseComObject(store);}
    }
    internal static bool Valid(DockWindow source)=>IsWindow(source.Handle)&&GetWindowThreadProcessId(source.Handle,out uint pid)!=0&&pid==source.Pid&&Native.IsWindowVisible(source.Handle);
    // Tooltips, menus and the parts inside a window are never on the list, yet most events are about them.
    internal static bool Listable(IntPtr window)
    {
        if(!Native.IsWindowVisible(window)||(Native.GetWindowLong(window,-16)&0x40000000)!=0)return false;
        var owner=GetWindow(window,4);
        return EligibleStyle(Native.GetWindowLong(window,-20),owner!=IntPtr.Zero,owner!=IntPtr.Zero&&Native.IsWindowVisible(owner));
    }
    // Above the other windows but without the focus: during a drag Windows leaves it with the program the file comes from.
    internal static void Raise(DockWindow source)
    {
        if(!Valid(source))return;
        if(Native.IsIconic(source.Handle))ShowWindowAsync(source.Handle,4);
        if((Native.GetWindowLong(source.Handle,-20)&8)!=0)return;
        foreach(int layer in new[]{-1,-2})Native.SetWindowPos(source.Handle,new(layer),0,0,0,0,0x4013);
    }
    internal static DockWindow? RefreshState(DockWindow source)
    {
        if(!Valid(source)||DwmGetWindowAttribute(source.Handle,14,out int cloaked,4)==0&&cloaked!=0)return null;
        bool minimized=Native.IsIconic(source.Handle);
        var dimensions=WindowSize(source.Handle,minimized);
        return source with{Minimized=minimized,Monitor=System.Windows.Forms.Screen.FromHandle(source.Handle).DeviceName,
            SourceWidth=dimensions.Width>0?dimensions.Width:source.SourceWidth,SourceHeight=dimensions.Height>0?dimensions.Height:source.SourceHeight};
    }
    internal static IntPtr ResolveTaskForeground(IReadOnlyList<DockWindow> windows,IntPtr foreground)
    {
        if(windows.Any(w=>w.Handle==foreground))return foreground;
        // A task's owned dialog can be foreground while its catalog task HWND
        // remains the preview source. Resolve only a real owner chain, never an
        // arbitrary other window from the same process.
        var seen=new HashSet<IntPtr>();var current=foreground;
        while(current!=IntPtr.Zero&&seen.Add(current)&&seen.Count<=16)
        {current=GetWindow(current,4);if(windows.Any(w=>w.Handle==current))return current;}
        return foreground;
    }
    internal static DockWindowIdentity Identity(IntPtr hwnd)
        =>hwnd!=IntPtr.Zero&&IsWindow(hwnd)&&GetWindowThreadProcessId(hwnd,out uint pid)!=0?new(hwnd,pid):default;
    internal static async Task<DockWindowActionResult> SelectAsync(DockWindow source,bool minimizeIfActive,DockWindowIdentity beforeActivation,Func<bool>? current=null,IntPtr pressSurface=default,bool minimizeOnly=false)
    {
        var result=await DockWindowActions.SelectAsync(source,minimizeIfActive,beforeActivation,new WindowActions(),current,pressSurface,minimizeOnly);
        if(result.Status!=DockWindowActionStatus.RestoreNotConfirmed||current?.Invoke()==false||!Valid(source)||!Native.IsIconic(source.Handle))return result;
        // Task Manager is a Windows single-instance system application. If
        // Windows denied restoring its restricted window, a normal launch
        // of the trusted system executable is the supported user action.
        // Do not elevate MayBi or treat a started process as success.
        try
        {
            using var process=Process.GetProcessById((int)source.Pid);
            var cls=new StringBuilder(128);GetClassName(source.Handle,cls,cls.Capacity);
            string systemPath=Path.Combine(Environment.SystemDirectory,"Taskmgr.exe");
            if(!IsSystemTaskManagerCandidate(process.ProcessName,cls.ToString(),source.Path,systemPath)||!File.Exists(systemPath)||!Valid(source)||current?.Invoke()==false)return result;
            using var launched=Process.Start(new ProcessStartInfo(systemPath){UseShellExecute=true,WindowStyle=ProcessWindowStyle.Normal});
            for(int i=0;i<12;i++)
            {
                if(current?.Invoke()==false||!Valid(source))return new(DockWindowActionStatus.Superseded,result.RestoreAccepted,result.ForegroundAccepted);
                if(!Native.IsIconic(source.Handle)&&Identity(Native.GetForegroundWindow()).Matches(source))
                    return new(DockWindowActionStatus.Activated,result.RestoreAccepted,true);
                await Task.Delay(50);
            }
        }
        catch{}
        return result;
    }
    internal static bool IsSystemTaskManagerCandidate(string processName,string windowClass,string? observedPath,string systemPath)=>
        processName.Equals("Taskmgr",StringComparison.OrdinalIgnoreCase)&&windowClass=="TaskManagerWindow"&&
        (string.IsNullOrWhiteSpace(observedPath)||observedPath.Equals(systemPath,StringComparison.OrdinalIgnoreCase));
    private sealed class WindowActions:IDockWindowActions
    {
        public bool Valid(DockWindow window)=>DockWindowCatalog.Valid(window);
        public bool Minimized(DockWindow window)=>Native.IsIconic(window.Handle);
        public DockWindowIdentity Foreground=>Identity(Native.GetForegroundWindow());
        public bool IsOwn(DockWindowIdentity window)=>window.Pid==Environment.ProcessId;
        public bool Restore(DockWindow window)=>ShowWindowAsync(window.Handle,9)||AdminWindowAccess.Restore(window.Handle);
        public bool Activate(DockWindow window)=>SetForegroundWindow(window.Handle);
        public bool Minimize(DockWindow window)=>ShowWindowAsync(window.Handle,6)||AdminWindowAccess.Minimize(window.Handle);
        public Task Delay(int milliseconds)=>Task.Delay(milliseconds);
    }
    internal static bool Minimize(DockWindow source)=>Valid(source)&&(ShowWindowAsync(source.Handle,6)||AdminWindowAccess.Minimize(source.Handle));
    internal static bool Close(DockWindow source)=>Valid(source)&&PostMessage(source.Handle,0x10,IntPtr.Zero,IntPtr.Zero);
    internal static bool Desktop(IntPtr hwnd)
    {
        if(hwnd==IntPtr.Zero||hwnd==Native.GetDesktopWindow()||hwnd==Native.GetShellWindow())return true;
        var cls=new StringBuilder(64);GetClassName(hwnd,cls,cls.Capacity);return cls.ToString() is "Progman" or "WorkerW";
    }
    [StructLayout(LayoutKind.Sequential)]private struct PropertyKey{public Guid Fmtid;public uint Pid;}
    [StructLayout(LayoutKind.Sequential)]private struct Placement{public int Length,Flags,ShowCmd;public Native.Point Min,Max;public Native.Rect Normal;}
    // PROPVARIANT uses an 8-byte header followed by a pointer-sized union.
    [StructLayout(LayoutKind.Explicit,Size=24)]private struct PropVariant{[FieldOffset(0)]public ushort Type;[FieldOffset(8)]public IntPtr Pointer;}
    [ComImport,Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPropertyStore
    {
        [PreserveSig]int GetCount(out uint count);
        [PreserveSig]int GetAt(uint index,out PropertyKey key);
        [PreserveSig]int GetValue(ref PropertyKey key,out PropVariant value);
    }
    private delegate bool WindowCallback(IntPtr hwnd,IntPtr param);
    [DllImport("user32.dll")]private static extern bool EnumWindows(WindowCallback callback,IntPtr param);
    [DllImport("user32.dll")]private static extern bool EnumChildWindows(IntPtr parent,WindowCallback callback,IntPtr param);
    [DllImport("user32.dll")]private static extern bool GetWindowPlacement(IntPtr hwnd,ref Placement placement);
    [DllImport("user32.dll")]private static extern IntPtr GetWindow(IntPtr hwnd,uint cmd);
    [DllImport("user32.dll")]private static extern bool IsWindow(IntPtr hwnd);
    [DllImport("user32.dll")]internal static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint pid);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]private static extern int GetWindowText(IntPtr hwnd,StringBuilder text,int max);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]private static extern int GetClassName(IntPtr hwnd,StringBuilder text,int max);
    [DllImport("user32.dll")]private static extern bool ShowWindowAsync(IntPtr hwnd,int cmd);
    [DllImport("user32.dll")]private static extern bool SetForegroundWindow(IntPtr hwnd);
    [DllImport("user32.dll")]private static extern bool PostMessage(IntPtr hwnd,uint msg,IntPtr wparam,IntPtr lparam);
    [DllImport("dwmapi.dll")]private static extern int DwmGetWindowAttribute(IntPtr hwnd,int attribute,out int value,int size);
    [DllImport("shell32.dll")]private static extern int SHGetPropertyStoreForWindow(IntPtr hwnd,ref Guid iid,[MarshalAs(UnmanagedType.Interface)]out IPropertyStore store);
    [DllImport("shell32.dll",CharSet=CharSet.Unicode)]private static extern int SHGetPropertyStoreFromParsingName(string path,IntPtr bind,int flags,ref Guid iid,[MarshalAs(UnmanagedType.Interface)]out IPropertyStore store);
    [DllImport("ole32.dll")]private static extern int PropVariantClear(ref PropVariant value);
}

internal readonly record struct DockWindowIdentity(IntPtr Handle,uint Pid)
{
    internal bool Matches(DockWindow window)=>Handle!=IntPtr.Zero&&Pid!=0&&Handle==window.Handle&&Pid==window.Pid;
}
// One physical Stage press, scoped to its own HWND rather than a shared or
// potentially stale surface activation. A live different window wins over a
// pre-activation sample; only this Stage or a temporary null foreground can
// be the focus handoff that the sample replaces.
internal readonly record struct DockWindowPress(IntPtr Surface,DockWindowIdentity Foreground)
{
    internal static DockWindowPress Capture(IntPtr surface,DockWindowIdentity live,DockWindowIdentity beforeActivation,DockWindowIdentity confirmedActivation=default)
    {
        if(live.Handle!=surface&&live.Handle!=IntPtr.Zero)return new(surface,live);
        // An immediately confirmed Stage-selected HWND is a fallback only
        // for our own nonactivating surface or the intermediate null foreground.
        // A different real sample at either point always outranks this state.
        return new(surface,beforeActivation.Handle==surface||beforeActivation.Handle==IntPtr.Zero?confirmedActivation:beforeActivation);
    }
}
internal enum DockWindowActionStatus { Activated,Minimized,Unavailable,RestoreNotConfirmed,ActivationNotConfirmed,MinimizeNotConfirmed,Superseded }
internal readonly record struct DockWindowActionResult(DockWindowActionStatus Status,bool RestoreAccepted=false,bool ForegroundAccepted=false,bool MinimizeAccepted=false)
{
    internal bool Succeeded=>Status is DockWindowActionStatus.Activated or DockWindowActionStatus.Minimized;
}
internal interface IDockWindowActions
{
    bool Valid(DockWindow window);
    bool Minimized(DockWindow window);
    DockWindowIdentity Foreground {get;}
    bool IsOwn(DockWindowIdentity window);
    bool Restore(DockWindow window);
    bool Activate(DockWindow window);
    bool Minimize(DockWindow window);
    Task Delay(int milliseconds);
}
internal static class DockWindowActions
{
    // The pre-activation identity comes from the same mouse gesture, before
    // WPF can take foreground. For Stage, only its surface or a temporary
    // absence of foreground may replace the captured identity. A fresh other
    // task window always wins, including another HWND of the same process.
    internal static bool ShouldMinimize(DockWindow window,bool toggle,bool minimized,DockWindowIdentity foreground,bool ownForeground,DockWindowIdentity beforeActivation,IntPtr pressSurface=default)
    {
        bool focusHandoff=pressSurface==IntPtr.Zero?ownForeground:foreground.Handle==pressSurface||foreground.Handle==IntPtr.Zero;
        return toggle&&!minimized&&(foreground.Matches(window)||focusHandoff&&beforeActivation.Matches(window));
    }
    internal static async Task<DockWindowActionResult> SelectAsync(DockWindow window,bool toggle,DockWindowIdentity beforeActivation,IDockWindowActions source,Func<bool>? current=null,IntPtr pressSurface=default,bool minimizeOnly=false)
    {
        if(!source.Valid(window))return new(DockWindowActionStatus.Unavailable);
        bool minimized=source.Minimized(window);var original=source.Foreground;
        bool minimize=ShouldMinimize(window,toggle,minimized,original,source.IsOwn(original),beforeActivation,pressSurface);
        // A chip represents the already active task, not an ordinary switch
        // card. If foreground changed before mouse-up, do nothing rather than
        // unexpectedly restoring or activating that now-inactive window.
        if(minimizeOnly&&!minimize)return new(DockWindowActionStatus.Superseded);
        if(current?.Invoke()==false)return new(DockWindowActionStatus.Superseded);
        bool restoreAccepted=false,foregroundAccepted=false,minimizeAccepted=false;
        if(minimize)
        {
            if(!source.Valid(window))return new(DockWindowActionStatus.Unavailable);
            minimizeAccepted=source.Minimize(window);
        }
        else
        {
            if(minimized)
            {
                if(!source.Valid(window))return new(DockWindowActionStatus.Unavailable);
                restoreAccepted=source.Restore(window);
            }
            if(!source.Valid(window))return new(DockWindowActionStatus.Unavailable,restoreAccepted);
            // Request foreground during the actual user gesture. Windows may
            // still refuse it; no input attachment or privilege workaround.
            foregroundAccepted=source.Activate(window);
        }
        bool retried=false;
        foreach(int delay in new[]{0,35,65,100,150})
        {
            if(delay!=0)await source.Delay(delay);
            if(current?.Invoke()==false)return new(DockWindowActionStatus.Superseded,restoreAccepted,foregroundAccepted,minimizeAccepted);
            if(!source.Valid(window))return new(DockWindowActionStatus.Unavailable,restoreAccepted,foregroundAccepted,minimizeAccepted);
            bool iconic=source.Minimized(window);var foreground=source.Foreground;
            if(minimize&&iconic)return new(DockWindowActionStatus.Minimized,MinimizeAccepted:minimizeAccepted);
            if(!minimize&&!iconic&&foreground.Matches(window))return new(DockWindowActionStatus.Activated,restoreAccepted,foregroundAccepted);
            // Do not steal foreground back if the user chose another app while
            // the target was processing its asynchronous restore request.
            if(!minimize&&delay!=0&&foreground!=original&&!foreground.Matches(window)&&!source.IsOwn(foreground))
                return new(DockWindowActionStatus.Superseded,restoreAccepted,foregroundAccepted);
            // ShowWindowAsync can still be queued when the initial foreground
            // call runs. Make one normal retry after restore/menu dismissal.
            if(!minimize&&!retried&&delay!=0&&!iconic)
            {
                if(!source.Valid(window))return new(DockWindowActionStatus.Unavailable,restoreAccepted,foregroundAccepted);
                retried=true;
                foregroundAccepted=source.Activate(window)||foregroundAccepted;
            }
        }
        return new(minimize?DockWindowActionStatus.MinimizeNotConfirmed:source.Minimized(window)?DockWindowActionStatus.RestoreNotConfirmed:DockWindowActionStatus.ActivationNotConfirmed,restoreAccepted,foregroundAccepted,minimizeAccepted);
    }
}

internal sealed class DockProductNameCache
{
    private readonly int capacity;
    private readonly long lifetime;
    private readonly object gate=new();
    private readonly Dictionary<string,(string Name,long Checked)> entries=new(StringComparer.OrdinalIgnoreCase);
    internal DockProductNameCache(int capacity,TimeSpan lifetime){this.capacity=Math.Max(1,capacity);this.lifetime=Math.Max(1,(long)lifetime.TotalMilliseconds);}
    internal string Get(string path,long now,Func<string,string> read)
    {
        lock(gate)
        {
            if(entries.TryGetValue(path,out var cached)&&now>=cached.Checked&&now-cached.Checked<lifetime)return cached.Name;
        }
        // No slow file metadata read beneath the cache lock.
        string value=read(path);
        lock(gate)
        {
            if(entries.Count>=capacity&&!entries.ContainsKey(path))
            {
                var oldest=entries.MinBy(pair=>pair.Value.Checked).Key;entries.Remove(oldest);
            }
            entries[path]=(value,now);
        }
        return value;
    }
}
