using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Automation;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using Point=System.Windows.Point;

namespace MayBi;

internal sealed record MayFinderTraySnapshot(IReadOnlyList<MayFinderTrayItem> Items,string? Status);
internal sealed record MayFinderTrayItem(string Id,string Title,string ExecutablePath,ImageSource? Icon,bool IsSystem,bool CanInvoke,bool CanContext,bool OpensApplication=false)
{
    internal MayFinderTrayBackend.IconIdentity Identity {get;init;}
    internal AutomationElement? NativeElement {get;init;}
    internal string? NativeName {get;init;}
    internal bool NativeOverflow {get;init;}
    internal long ContextGeneration {get;init;}
    internal IntPtr ApplicationWindow {get;init;}
    internal string? ApplicationUserModelId {get;init;}
}

// Registry entries are candidates, never proof that an application is in the tray.
// Shell_NotifyIconGetRect validates each actual GUID or owner HWND + icon UID.
// No Explorer memory reads, icon-preference writes, native-popup creation or app
// enumeration substitutes. IconSnapshot is Explorer's saved notification icon PNG.
internal static class MayFinderTrayBackend
{
    private static readonly object gate=new();
    private static Task<MayFinderTraySnapshot>? loading;
    private static readonly MayFinderTrayActionLane defaultActions=new(),contextActions=new(),accessibleMenus=new();
    private sealed record NativeAction(AutomationElement Element,bool Overflow);
    private static Task<Dictionary<string,NativeAction>>? discoveringActions;
    internal const string PartialActions="Tray actions are unavailable for some icons.";
    internal const string Unavailable="Windows tray icons are unavailable.";
    internal const string DiagnosticStatus="Tray actions are disabled in diagnostics.";

    internal static async Task<MayFinderTraySnapshot> Load(bool diagnostics)
    {
        if(diagnostics)return new(Array.Empty<MayFinderTrayItem>(),DiagnosticStatus);
        await TrayCaptureHost.StartReady(false);
        Task<MayFinderTraySnapshot> operation;
        lock(gate)
        {
            if(loading==null || loading.IsCompleted)
            {long deadline=Environment.TickCount64+1800;loading=Task.Run(()=>LoadCore(deadline));}
            operation=loading;
        }
        try{return await operation.WaitAsync(TimeSpan.FromSeconds(2));}
        catch{return new(Array.Empty<MayFinderTrayItem>(),Unavailable);}
        finally{lock(gate){if(ReferenceEquals(loading,operation) && operation.IsCompleted)loading=null;}}
    }

    internal static async Task<bool> Invoke(MayFinderTrayItem item,bool context,Point screenPoint,bool diagnostics,Action<TrayContextTarget>? contextReady=null)
    {
        if(diagnostics || !context&&!item.CanInvoke)return false;
        double px=Math.Round(screenPoint.X),py=Math.Round(screenPoint.Y);
        if(context&&(!double.IsFinite(px)||!double.IsFinite(py)||px<short.MinValue||px>short.MaxValue||py<short.MinValue||py>short.MaxValue))return false;
        long deadline=Environment.TickCount64+1800;
        // The accessible fallback gets its own budget: a slow or refused captured
        // attempt must not use up the time of the fallback that could still work.
        long fallbackBudget=1800,laneDeadline=deadline+fallbackBudget;
        // UIA may never return after a timeout. Retain its single worker, while
        // allowing a later gesture to use the independent captured protocol.
        return context?await contextActions.Run(laneDeadline,async()=>
            {
                TrayContextRejection rejection=TrayContextRejection.None;
                bool captured=await MayFinderTrayContext.Open(item,(int)px,(int)py,deadline,
                    identity=>TrayCaptureHost.TryGet(identity,out var target)?target:null,ProcessPath,
                    (target,x,y,until)=>
                    {
                        // This process received the click, so it is the one Windows
                        // lets hand foreground rights to the icon's owner directly.
                        AllowSetForegroundWindow(target.Process.Pid);
                        contextReady?.Invoke(target);return TrayCaptureHost.Context(item.Identity,target.Generation,x,y,until);
                    },rejected:reason=>rejection=reason);
                if(captured)return true;
                if(rejection!=TrayContextRejection.None)await TrayCaptureHost.ReportContextRejection(item.Identity,rejection);
                long accessibleDeadline=Math.Min(laneDeadline,Math.Max(deadline,Environment.TickCount64+fallbackBudget));
                TrayAccessibleMenuResult? accessibleResult=null;
                bool accessible=await accessibleMenus.Run(accessibleDeadline,()=>
                {
                    if(Environment.TickCount64>=accessibleDeadline||!IsRegistered(item.Identity))return Task.FromResult(false);
                    var result=MayFinderAccessibleTrayMenu.TryShow(item.Identity,accessibleDeadline);
                    System.Threading.Volatile.Write(ref accessibleResult,result);TrayCaptureHost.ReportAccessibleMenu(result);
                    return Task.FromResult(result.Succeeded);
                });
                if(System.Threading.Volatile.Read(ref accessibleResult)==null)TrayCaptureHost.ReportAccessibleMenu(new(TrayAccessibleMenuStage.WorkerBusyOrDeadline,unchecked((int)0x80131505),0,0));
                return accessible;
            }):await defaultActions.Run(deadline,()=>Task.FromResult(InvokeCore(item,deadline)));
    }

    private static MayFinderTraySnapshot LoadCore(long deadline)
    {
        try
        {
            using var settings=Registry.CurrentUser.OpenSubKey(@"Control Panel\NotifyIconSettings",false);
            if(settings==null)return new(Array.Empty<MayFinderTrayItem>(),null);
            Task<Dictionary<string,NativeAction>> actionTask;
            lock(gate)
            {
                if(discoveringActions==null || discoveringActions.IsCompleted)discoveringActions=Task.Run(()=>ExistingActions(deadline));
                actionTask=discoveringActions;
            }
            var owners=OwnerWindows(deadline);
            var items=new List<MayFinderTrayItem>();
            var identities=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach(string keyName in OrderedKeys(settings))
            {
                if(Environment.TickCount64>=deadline)break;
                using var key=settings.OpenSubKey(keyName,false);
                if(key==null)continue;
                string path=ResolvePath(key.GetValue("ExecutablePath") as string??"");
                IconIdentity identity=default;bool live=false;
                if(Guid.TryParse(key.GetValue("IconGuid") as string,out var guid) && guid!=Guid.Empty)
                {identity=new(IntPtr.Zero,0,guid);live=IsRegistered(identity);}
                else if(key.GetValue("UID") is int uid && owners.TryGetValue(path,out var windows))
                {
                    foreach(var window in windows)
                    {
                        if(Environment.TickCount64>=deadline)break;
                        identity=new(window,unchecked((uint)uid),Guid.Empty);
                        if(IsRegistered(identity)){live=true;break;}
                    }
                }
                if(!live || !identities.Add(identity.Key))continue;
                string title=key.GetValue("InitialTooltip") as string??"";
                if(string.IsNullOrWhiteSpace(title))title=Path.GetFileNameWithoutExtension(path);
                string windowsRoot=Environment.GetFolderPath(Environment.SpecialFolder.Windows).TrimEnd('\\')+"\\";
                bool system=path.StartsWith(windowsRoot,StringComparison.OrdinalIgnoreCase);
                owners.TryGetValue(path,out var appOwners);
                var appWindow=system?IntPtr.Zero:FindApplicationWindow(appOwners);
                string? appId=system?null:ApplicationId(appOwners);
                bool launchable=!system && appOwners is {Count:>0} && (appWindow!=IntPtr.Zero || appId!=null || (!path.Contains("\\WindowsApps\\",StringComparison.OrdinalIgnoreCase) && File.Exists(path)));
                items.Add(new(keyName,title,path,ReadSnapshot(key.GetValue("IconSnapshot") as byte[]),system,launchable,false,launchable){Identity=identity,ApplicationWindow=appWindow,ApplicationUserModelId=appId});
            }
            // Existing hidden UIA controls can provide genuine default actions.
            // Never invoke Chevron or show/recreate overflow just to obtain them.
            // Optional accessibility discovery must never hold genuine icon data
            // hostage to a stalled provider, or create a new stuck worker per load.
            var actions=actionTask.IsCompletedSuccessfully?actionTask.Result:new Dictionary<string,NativeAction>(StringComparer.Ordinal);
            var duplicateTitles=items.GroupBy(item=>item.Title,StringComparer.Ordinal).Where(group=>group.Count()!=1).Select(group=>group.Key).ToHashSet(StringComparer.Ordinal);
            for(int i=0;i<items.Count;i++)
            {
                var item=items[i];
                if(!duplicateTitles.Contains(item.Title) && actions.TryGetValue(item.Title,out var action))
                    items[i]=item with{CanInvoke=true,OpensApplication=false,NativeElement=action.Element,NativeName=item.Title,NativeOverflow=action.Overflow};
                if(TrayCaptureHost.TryGet(item.Identity,out var context))items[i]=items[i] with{CanContext=true,ContextGeneration=context.Generation};
            }
            TrayCaptureHost.ReportSnapshot(items.Count,items.Count(item=>item.CanContext));
            return new(items.ToArray(),items.Any(item=>!item.CanInvoke || !item.CanContext)?PartialActions:null);
        }
        catch(Exception ex)when(ex is System.Security.SecurityException or UnauthorizedAccessException or IOException or COMException or InvalidOperationException)
        {return new(Array.Empty<MayFinderTrayItem>(),Unavailable);}
    }

    private static bool InvokeCore(MayFinderTrayItem item,long deadline)
    {
        try
        {
            if(!IsRegistered(item.Identity) || Environment.TickCount64>=deadline)return false;
            if(item.OpensApplication)return OpenRegisteredApplication(item,deadline);
            if(item.NativeElement==null)return false;
            var current=item.NativeElement.Current;
            if(!current.IsEnabled || current.Name!=item.NativeName || !IsNotificationIconControl(current.ClassName,current.AutomationId,current.Name,item.NativeOverflow) || !item.NativeElement.TryGetCurrentPattern(InvokePattern.Pattern,out var pattern) || Environment.TickCount64>=deadline)return false;
            ((InvokePattern)pattern).Invoke();return true;
        }
        catch(ElementNotAvailableException){}catch(InvalidOperationException){}catch(COMException){}
        return false;
    }

    private static bool OpenRegisteredApplication(MayFinderTrayItem item,long deadline)
    {
        // This explicitly labelled fallback opens the real registered application;
        // it does not pretend to execute its notification icon's default action.
        if(item.IsSystem || Environment.TickCount64>=deadline)return false;
        var window=item.ApplicationWindow;
        if(window!=IntPtr.Zero && Native.IsWindowVisible(window))
        {
            GetWindowThreadProcessId(window,out uint pid);
            if(string.Equals(ProcessPath(pid),item.ExecutablePath,StringComparison.OrdinalIgnoreCase))
            {
                if(Native.IsIconic(window))ShowWindowAsync(window,9);
                return SetForegroundWindow(window);
            }
        }
        if(Environment.TickCount64>=deadline)return false;
        try
        {
            ProcessStartInfo start;
            if(item.ApplicationUserModelId is string appId)
            {start=new("explorer.exe"){UseShellExecute=true};start.ArgumentList.Add("shell:AppsFolder\\"+appId);}
            else
            {
                if(item.ExecutablePath.Contains("\\WindowsApps\\",StringComparison.OrdinalIgnoreCase) || !File.Exists(item.ExecutablePath))return false;
                start=new(item.ExecutablePath){UseShellExecute=true};
            }
            using var process=Process.Start(start);return true;
        }
        catch(Exception ex)when(ex is System.ComponentModel.Win32Exception or InvalidOperationException or IOException or UnauthorizedAccessException){return false;}
    }

    private static IntPtr FindApplicationWindow(List<IntPtr>? windows)
    {
        IntPtr result=IntPtr.Zero;long largest=0;
        if(windows==null)return result;
        foreach(var window in windows)
        {
            if(!Native.IsWindowVisible(window) || GetWindow(window,4)!=IntPtr.Zero || (Native.GetWindowLong(window,-20)&0x80)!=0 || !Native.GetWindowRect(window,out var rect))continue;
            long area=Math.Max(0,rect.Right-rect.Left)*(long)Math.Max(0,rect.Bottom-rect.Top);
            if(area>largest){largest=area;result=window;}
        }
        return result;
    }
    private static string? ApplicationId(List<IntPtr>? windows)
    {
        if(windows==null)return null;
        var checkedPids=new HashSet<uint>();
        foreach(var window in windows)
        {
            GetWindowThreadProcessId(window,out uint pid);
            if(!checkedPids.Add(pid))continue;
            var process=OpenProcess(0x1000,false,pid);
            if(process==IntPtr.Zero)continue;
            try
            {
                uint length=0;
                if(GetApplicationUserModelId(process,ref length,null)!=122 || length==0 || length>2048)continue;
                var id=new StringBuilder((int)length);
                if(GetApplicationUserModelId(process,ref length,id)==0 && id.Length>0)return id.ToString();
            }
            finally{CloseHandle(process);}
        }
        return null;
    }

    private static IEnumerable<string> OrderedKeys(RegistryKey settings)
    {
        var emitted=new HashSet<string>(StringComparer.Ordinal);
        if(settings.GetValue("UIOrderList") is byte[] order)
            for(int i=0;i+8<=order.Length;i+=8)
            {string id=BitConverter.ToUInt64(order,i).ToString(System.Globalization.CultureInfo.InvariantCulture);if(emitted.Add(id))yield return id;}
        foreach(string key in settings.GetSubKeyNames())if(emitted.Add(key))yield return key;
    }
    private static ImageSource? ReadSnapshot(byte[]? png)
    {
        if(png==null || png.Length==0 || png.Length>1048576)return null;
        try
        {
            using var stream=new MemoryStream(png,false);
            var frame=BitmapFrame.Create(stream,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
            if(frame.PixelWidth>512 || frame.PixelHeight>512)return null;
            frame.Freeze();return frame;
        }
        catch(Exception ex)when(ex is IOException or FileFormatException or NotSupportedException or ArgumentException or InvalidOperationException){return null;}
    }
    private static string ResolvePath(string path)
    {
        path=Environment.ExpandEnvironmentVariables(path);
        if(path.StartsWith('{'))
        {
            int end=path.IndexOf('}');
            if(end>0 && Guid.TryParse(path[..(end+1)],out var folder) && SHGetKnownFolderPath(ref folder,0,IntPtr.Zero,out var pointer)==0)
            {try{return (Marshal.PtrToStringUni(pointer)??"")+path[(end+1)..];}finally{Marshal.FreeCoTaskMem(pointer);}}
        }
        return path;
    }
    private static Dictionary<string,List<IntPtr>> OwnerWindows(long deadline)
    {
        var handles=new List<IntPtr>();
        EnumWindows((window,_)=>{handles.Add(window);return Environment.TickCount64<deadline;},IntPtr.Zero);
        IntPtr previous=IntPtr.Zero;
        for(int n=0;n<4096 && Environment.TickCount64<deadline;n++)
        {
            var window=FindWindowEx(new IntPtr(-3),previous,null,null);
            if(window==IntPtr.Zero)break;
            handles.Add(window);previous=window;
        }
        var paths=new Dictionary<uint,string>();var result=new Dictionary<string,List<IntPtr>>(StringComparer.OrdinalIgnoreCase);
        foreach(var window in handles)
        {
            if(Environment.TickCount64>=deadline)break;
            GetWindowThreadProcessId(window,out var pid);
            if(!paths.TryGetValue(pid,out string? path))paths[pid]=path=ProcessPath(pid);
            if(path.Length==0)continue;
            if(!result.TryGetValue(path,out var windows))result[path]=windows=new();
            windows.Add(window);
        }
        return result;
    }
    private static string ProcessPath(uint pid)
    {
        var process=OpenProcess(0x1000,false,pid);
        if(process==IntPtr.Zero)return "";
        try{var text=new StringBuilder(4096);int size=text.Capacity;return QueryFullProcessImageName(process,0,text,ref size)?text.ToString():"";}
        finally{CloseHandle(process);}
    }
    internal static bool IsNotificationIconControl(string className,string automationId,string name,bool inOverflow)
    {
        if(string.IsNullOrWhiteSpace(name))return false;
        if(automationId is "Chevron" or "SystemTrayChevron" || className=="SystemTray.ChevronIconView")return false;
        if(name is "Show hidden icons" or "Hidden icon menu" or "Показать скрытые значки" or "Отображать скрытые значки" or "Меню скрытых значков" or "Скрытые значки")return false;
        // Shared SystemTrayIcon IDs do not distinguish chevron, input, clock and
        // notification icons. NormalButton is safe only in the overflow subtree;
        // the taskbar's pinned app buttons are never notification icon controls.
        return className=="SystemTray.NotifyIconView" ||
            (inOverflow && className=="SystemTray.NormalButton" && automationId=="SystemTrayIcon");
    }
    private static Dictionary<string,NativeAction> ExistingActions(long deadline)
    {
        var roots=new List<(IntPtr Handle,bool Overflow)>();
        EnumWindows((window,_)=>
        {
            var name=new StringBuilder(128);GetClassName(window,name,name.Capacity);
            if(name.ToString() is "TopLevelWindowForOverflowXamlIsland" or "NotifyIconOverflowWindow" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd")
            {
                bool overflow=name.ToString() is "TopLevelWindowForOverflowXamlIsland" or "NotifyIconOverflowWindow";
                roots.Add((window,overflow));
                EnumChildWindows(window,(child,__)=>{var cls=new StringBuilder(128);GetClassName(child,cls,cls.Capacity);if(cls.ToString() is "Windows.UI.Composition.DesktopWindowContentBridge" or "Windows.UI.Input.InputSite.WindowClass")roots.Add((child,overflow));return Environment.TickCount64<deadline;},IntPtr.Zero);
            }
            return Environment.TickCount64<deadline;
        },IntPtr.Zero);
        var result=new Dictionary<string,NativeAction>(StringComparer.Ordinal);var duplicates=new HashSet<string>(StringComparer.Ordinal);
        foreach(var nativeRoot in roots)
        {
            if(Environment.TickCount64>=deadline)break;
            try
            {
                var root=AutomationElement.FromHandle(nativeRoot.Handle);
                foreach(AutomationElement element in root.FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Button)))
                {
                    if(Environment.TickCount64>=deadline)break;
                    var c=element.Current;
                    if(!c.IsEnabled || !IsNotificationIconControl(c.ClassName,c.AutomationId,c.Name,nativeRoot.Overflow) || !element.TryGetCurrentPattern(InvokePattern.Pattern,out _))continue;
                    if(result.TryGetValue(c.Name,out var previous) && !Automation.Compare(previous.Element,element))duplicates.Add(c.Name);
                    else result[c.Name]=new(element,nativeRoot.Overflow);
                }
            }
            catch(ElementNotAvailableException){}catch(InvalidOperationException){}catch(COMException){}
        }
        foreach(string duplicate in duplicates)result.Remove(duplicate);
        return result;
    }

    internal readonly record struct IconIdentity(IntPtr Window,uint Uid,Guid Guid)
    {internal string Key=>Guid!=System.Guid.Empty?Guid.ToString():$"{Window.ToInt64():X}:{Uid}";}
    private static bool IsRegistered(IconIdentity identity)
    {
        if(identity.Guid==Guid.Empty && identity.Window==IntPtr.Zero)return false;
        var native=new NotifyIconIdentifier{Size=(uint)Marshal.SizeOf<NotifyIconIdentifier>(),Window=identity.Window,Uid=identity.Uid,Guid=identity.Guid};
        return Shell_NotifyIconGetRect(ref native,out _)==0;
    }
    [StructLayout(LayoutKind.Sequential)]private struct NotifyIconIdentifier{internal uint Size;internal IntPtr Window;internal uint Uid;internal Guid Guid;}
    private delegate bool EnumProc(IntPtr window,IntPtr parameter);
    [DllImport("shell32.dll")]private static extern int Shell_NotifyIconGetRect(ref NotifyIconIdentifier icon,out Native.Rect rect);
    [DllImport("shell32.dll")]private static extern int SHGetKnownFolderPath(ref Guid folder,uint flags,IntPtr token,out IntPtr path);
    [DllImport("user32.dll")]private static extern bool EnumWindows(EnumProc callback,IntPtr parameter);
    [DllImport("user32.dll")]private static extern bool EnumChildWindows(IntPtr parent,EnumProc callback,IntPtr parameter);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]private static extern IntPtr FindWindowEx(IntPtr parent,IntPtr after,string? cls,string? title);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]private static extern int GetClassName(IntPtr window,StringBuilder text,int capacity);
    [DllImport("user32.dll")]private static extern uint GetWindowThreadProcessId(IntPtr window,out uint pid);
    [DllImport("user32.dll")]private static extern IntPtr GetWindow(IntPtr window,uint command);
    [DllImport("user32.dll")]private static extern bool SetForegroundWindow(IntPtr window);
    [DllImport("user32.dll")]private static extern bool AllowSetForegroundWindow(uint pid);
    [DllImport("user32.dll")]private static extern bool ShowWindowAsync(IntPtr window,int command);
    [DllImport("kernel32.dll")]private static extern IntPtr OpenProcess(uint access,bool inherit,uint pid);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]private static extern bool QueryFullProcessImageName(IntPtr process,uint flags,StringBuilder path,ref int size);
    [DllImport("kernel32.dll")]private static extern bool CloseHandle(IntPtr handle);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]private static extern int GetApplicationUserModelId(IntPtr process,ref uint length,StringBuilder? appId);
}
