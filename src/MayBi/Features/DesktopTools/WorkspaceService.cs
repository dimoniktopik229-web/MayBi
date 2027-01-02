using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using Forms=System.Windows.Forms;

namespace MayBi;

public sealed class WorkspaceDocument { public List<SavedWorkspace> Items {get;set;}=[]; }
public sealed class SavedWorkspace
{
    public string Id {get;set;}=Guid.NewGuid().ToString("N");
    public string Name {get;set;}="";
    public DateTimeOffset Saved {get;set;}
    public List<WorkspaceApp> Apps {get;set;}=[];
}
public sealed class WorkspaceApp
{
    public string Path {get;set;}="";
    public string Title {get;set;}="";
    public string Monitor {get;set;}="";
    public double X {get;set;}
    public double Y {get;set;}
    public double Width {get;set;}=.6;
    public double Height {get;set;}=.7;
    public bool Maximized {get;set;}
}
internal sealed record DesktopScreen(string Id,string Device,Rect Work,Rect Bounds,double Scale,bool Primary=false);
internal static class WorkspaceLayout
{
    internal static bool Finite(WorkspaceApp app)=>double.IsFinite(app.X)&&double.IsFinite(app.Y)&&double.IsFinite(app.Width)&&double.IsFinite(app.Height)&&app.Width>0&&app.Height>0;
    internal static Rect Restore(WorkspaceApp app,DesktopScreen screen)
    {
        var work=screen.Work;if(work.IsEmpty||!Finite(app))return work;
        double w=Math.Clamp(app.Width*work.Width,Math.Min(160*screen.Scale,work.Width),work.Width);
        double h=Math.Clamp(app.Height*work.Height,Math.Min(100*screen.Scale,work.Height),work.Height);
        return new(Math.Clamp(work.X+app.X*work.Width,work.Left,work.Right-w),Math.Clamp(work.Y+app.Y*work.Height,work.Top,work.Bottom-h),w,h);
    }
    internal static DesktopScreen Target(string id,IReadOnlyList<DesktopScreen> screens)=>screens.FirstOrDefault(s=>s.Id==id)??screens.FirstOrDefault(s=>s.Primary)??screens[0];
    internal static void Capture(WorkspaceApp app,Rect bounds,DesktopScreen screen)
    {app.Monitor=screen.Id;app.X=(bounds.X-screen.Work.X)/screen.Work.Width;app.Y=(bounds.Y-screen.Work.Y)/screen.Work.Height;app.Width=bounds.Width/screen.Work.Width;app.Height=bounds.Height/screen.Work.Height;}
}

internal sealed class WorkspaceService
{
    internal const int MaximumApps = 40;
    internal sealed record WindowInfo(IntPtr Handle,string Path,string Title,Rect Normal,bool Maximized,DesktopScreen Screen);
    private readonly Store store;
    internal WorkspaceDocument Document {get;}
    internal WorkspaceService(Store store){this.store=store;Document=store.Load<WorkspaceDocument>("workspaces");Document.Items??=[];}
    internal void Save()=>store.Save("workspaces",Document);
    internal SavedWorkspace Capture(string name)
    {
        var item=new SavedWorkspace{Name=name.Trim(),Saved=DateTimeOffset.Now};
        foreach(var window in Windows().Take(MaximumApps))
        {
            var app=new WorkspaceApp{Path=window.Path,Title=window.Title,Maximized=window.Maximized};WorkspaceLayout.Capture(app,window.Normal,window.Screen);item.Apps.Add(app);
        }
        Document.Items.Add(item);Save();return item;
    }
    internal static bool SafeLaunch(string path)
    {
        if(string.IsNullOrWhiteSpace(path)||path.Any(c=>char.IsControl(c)))return false;
        if(System.IO.Path.IsPathFullyQualified(path))return !path.StartsWith("\\\\",StringComparison.Ordinal)&&!path.StartsWith("//",StringComparison.Ordinal)&&new[]{".exe",".lnk"}.Contains(System.IO.Path.GetExtension(path),StringComparer.OrdinalIgnoreCase)&&File.Exists(path);
        return Uri.TryCreate(path,UriKind.Absolute,out var uri)&&new[]{"https","http","spotify","ms-settings","msteams","vscode"}.Contains(uri.Scheme,StringComparer.OrdinalIgnoreCase);
    }
    internal static string? MatchExecutable(string selected,Func<string,string?>? readShortcut=null)
    {
        if(!SafeLaunch(selected)||!Path.IsPathFullyQualified(selected))return null;
        string? target=Path.GetExtension(selected).Equals(".lnk",StringComparison.OrdinalIgnoreCase)?(readShortcut??ReadShortcut)(selected):selected;
        if(string.IsNullOrWhiteSpace(target))return null;target=Environment.ExpandEnvironmentVariables(target);
        return SafeLaunch(target)&&Path.IsPathFullyQualified(target)&&Path.GetExtension(target).Equals(".exe",StringComparison.OrdinalIgnoreCase)?Path.GetFullPath(target):null;
    }
    // No Resolve call: reading the saved local target never follows a
    // missing network destination or executes shortcut arguments.
    private static string? ReadShortcut(string path)=>Read(path,(link,text)=>link.GetPath(text,text.Capacity,IntPtr.Zero,4));
    internal static string? ShortcutArguments(string path)=>Read(path,(link,text)=>link.GetArguments(text,text.Capacity))?.Trim();
    private static string? Read(string path,Func<IShellLink,StringBuilder,int> look)
    {
        object? link=null;
        try
        {
            link=Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("00021401-0000-0000-C000-000000000046"))!);
            ((System.Runtime.InteropServices.ComTypes.IPersistFile)link!).Load(path,0);
            var text=new StringBuilder(32768);Marshal.ThrowExceptionForHR(look((IShellLink)link!,text));
            return text.ToString();
        }
        catch{return null;}
        finally{if(link!=null&&Marshal.IsComObject(link))Marshal.ReleaseComObject(link);}
    }
    internal static ProcessStartInfo LaunchInfo(string selected)=>SafeLaunch(selected)?new ProcessStartInfo(selected){UseShellExecute=true}:throw new ArgumentException("Choose a local application, shortcut or supported URI.");
    internal static WorkspaceApp[] RestoreItems(SavedWorkspace workspace)=>workspace.Apps.Take(MaximumApps).Select(app=>new WorkspaceApp{Path=app.Path,Title=app.Title,Monitor=app.Monitor,X=app.X,Y=app.Y,Width=app.Width,Height=app.Height,Maximized=app.Maximized}).ToArray();
    internal static WindowInfo? PickWindow(IEnumerable<WindowInfo> windows,string path,string title,ISet<IntPtr> used)
    {
        var matches=windows.Where(w=>!used.Contains(w.Handle)&&string.Equals(w.Path,path,StringComparison.OrdinalIgnoreCase)).ToArray();
        return matches.FirstOrDefault(w=>w.Title==title)??matches.FirstOrDefault();
    }
    internal async Task<(int Restored,int Launched,int Failed)> Restore(SavedWorkspace workspace,CancellationToken cancel,Action<int,int>? progress=null)
    {
        // The editor remains usable during restore. Its later edits apply to the
        // next restore rather than mutating this worker's enumeration or geometry.
        var items=RestoreItems(workspace);
        // Windows and screen metadata are taken on the worker; no process waits run on WPF's dispatcher.
        return await Task.Run(async()=>
        {
            int restored=0,launched=0,failed=0;var used=new HashSet<IntPtr>();var screens=Screens();
            var deadline=DateTime.UtcNow.AddSeconds(35);
            int done=0;
            foreach(var app in items)
            {
                cancel.ThrowIfCancellationRequested();
                try
                {
                if(DateTime.UtcNow>deadline){failed++;continue;}
                string? executable=MatchExecutable(app.Path);
                bool shortcut=Path.GetExtension(app.Path).Equals(".lnk",StringComparison.OrdinalIgnoreCase);
                if(shortcut&&executable==null){failed++;continue;}
                var window=PickWindow(Windows(),executable??app.Path,app.Title,used);
                if(window==null)
                {
                    if(!SafeLaunch(app.Path)){failed++;continue;}
                    try
                    {
                        using var process=Process.Start(LaunchInfo(app.Path));launched++;
                        // URI/shortcut targets may start an existing process; enumerate by saved executable path.
                        var until=DateTime.UtcNow.AddSeconds(8);
                        // URI launches do not identify a positionable local executable.
                        // Do not spend the remaining restore budget waiting for a URI to equal a process path.
                        if(executable!=null)
                            while(window==null&&DateTime.UtcNow<until&&DateTime.UtcNow<deadline)
                            {await Task.Delay(250,cancel);window=PickWindow(Windows(),executable,app.Title,used);}
                    }
                    catch(OperationCanceledException){throw;}
                    catch{failed++;continue;}
                }
                if(window==null){if(executable!=null)failed++;continue;}
                cancel.ThrowIfCancellationRequested();
                var target=WorkspaceLayout.Target(app.Monitor,screens);var rect=WorkspaceLayout.Restore(app,target);
                used.Add(window.Handle); // even a failed placement must not consume another app entry's attempt
                if(Place(window.Handle,rect,app.Maximized,target))restored++;else failed++;
                }
                catch(OperationCanceledException){throw;}
                catch{failed++;}
                finally{progress?.Invoke(++done,items.Length);}
            }
            return(restored,launched,failed);
        },cancel);
    }
    internal static IReadOnlyList<DesktopScreen> Screens()=>Forms.Screen.AllScreens.Select(s=>new DesktopScreen(StableId(s.DeviceName),s.DeviceName,new(s.WorkingArea.X,s.WorkingArea.Y,s.WorkingArea.Width,s.WorkingArea.Height),new(s.Bounds.X,s.Bounds.Y,s.Bounds.Width,s.Bounds.Height),Native.Scale(s),s.Primary)).ToArray();
    private static string StableId(string device)
    {
        var data=new DisplayDevice{Size=Marshal.SizeOf<DisplayDevice>()};
        return EnumDisplayDevices(device,0,ref data,1)&&!string.IsNullOrWhiteSpace(data.Id)?data.Id:device;
    }
    internal static IReadOnlyList<WindowInfo> Windows(Func<IntPtr,bool>? fixture=null)
    {
        var result=new List<WindowInfo>();var screens=Screens();
        EnumWindows((hwnd,_)=>
        {
            try
            {
                if(!Native.IsWindowVisible(hwnd)||GetWindow(hwnd,4)!=IntPtr.Zero)return true;
                GetWindowThreadProcessId(hwnd,out uint pid);
                if(fixture!=null?!fixture(hwnd):pid==Environment.ProcessId)return true;
                if((Native.GetWindowLong(hwnd,-20)&0x80)!=0)return true;
                if(DwmGetWindowAttribute(hwnd,14,out int cloaked,4)==0&&cloaked!=0)return true;
                var title=new StringBuilder(1024);GetWindowText(hwnd,title,title.Capacity);if(title.Length==0)return true;
                string? path=AudioMixer.LocalProcessImage(pid);
                // Packaged (UWP) apps are hosted by ApplicationFrameHost.exe; the real app owns a child CoreWindow in another process.
                if(path!=null&&Path.GetFileName(path).Equals("ApplicationFrameHost.exe",StringComparison.OrdinalIgnoreCase))
                {
                    uint realPid=0;uint hostPid=pid;
                    EnumChildWindows(hwnd,(child,state)=>{GetWindowThreadProcessId(child,out uint childPid);if(childPid!=0&&childPid!=hostPid){realPid=childPid;return false;}return true;},IntPtr.Zero);
                    path=realPid==0?null:AudioMixer.LocalProcessImage(realPid);
                }
                if(path==null||!SafeLaunch(path))return true;
                var placement=new Placement{Length=Marshal.SizeOf<Placement>()};if(!GetWindowPlacement(hwnd,ref placement))return true;
                // FromHandle uses the monitor before minimization, not the minimized
                // window's off-screen rectangle (-32000,-32000).
                var screen=Forms.Screen.FromHandle(hwnd);var target=screens.First(s=>s.Device==screen.DeviceName);
                // WINDOWPLACEMENT uses workspace coordinates for non-tool windows.
                var r=placement.Normal;var normal=new Rect(r.Left+target.Work.X-target.Bounds.X,r.Top+target.Work.Y-target.Bounds.Y,Math.Max(1,r.Right-r.Left),Math.Max(1,r.Bottom-r.Top));
                result.Add(new(hwnd,path,title.ToString(),normal,placement.Show==3,target));
            }
            catch{/* Protected or disappearing windows do not prevent saving other apps. */}
            return true;
        },IntPtr.Zero);return result;
    }
    internal static bool Place(IntPtr hwnd,Rect pixels,bool maximized,DesktopScreen screen)
    {
        var r=new Native.Rect{Left=(int)Math.Round(pixels.Left-screen.Work.X+screen.Bounds.X),Top=(int)Math.Round(pixels.Top-screen.Work.Y+screen.Bounds.Y),Right=(int)Math.Round(pixels.Right-screen.Work.X+screen.Bounds.X),Bottom=(int)Math.Round(pixels.Bottom-screen.Work.Y+screen.Bounds.Y)};
        var p=new Placement{Length=Marshal.SizeOf<Placement>()};if(!GetWindowPlacement(hwnd,ref p))return false;
        p.Normal=r;p.Show=maximized?3:1;p.Flags=4; // WPF never waits for another process's UI thread.
        bool ok=SetWindowPlacement(hwnd,ref p);
        if(!maximized)ok=Native.SetWindowPos(hwnd,IntPtr.Zero,(int)pixels.X,(int)pixels.Y,(int)pixels.Width,(int)pixels.Height,0x4014)&&ok;
        return ok||AdminWindowAccess.Restore(hwnd)&&AdminWindowAccess.Place(hwnd,(int)pixels.X,(int)pixels.Y,(int)pixels.Width,(int)pixels.Height)&&(!maximized||AdminWindowAccess.Maximize(hwnd));
    }
    [StructLayout(LayoutKind.Sequential)] private struct Placement {public int Length,Flags,Show;public Native.Point Min,Max;public Native.Rect Normal;}
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] private struct DisplayDevice {public int Size;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)]public string Name;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)]public string Label;public uint Flags;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)]public string Id;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)]public string Key;}
    private delegate bool EnumProc(IntPtr hwnd,IntPtr param);
    [DllImport("user32.dll")]private static extern bool EnumWindows(EnumProc callback,IntPtr param);
    [DllImport("user32.dll")]private static extern bool EnumChildWindows(IntPtr parent,EnumProc callback,IntPtr param);
    [DllImport("user32.dll")]private static extern IntPtr GetWindow(IntPtr hwnd,uint cmd);
    [DllImport("user32.dll")]private static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint pid);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]private static extern int GetWindowText(IntPtr hwnd,StringBuilder text,int max);
    [DllImport("user32.dll")]private static extern bool GetWindowPlacement(IntPtr hwnd,ref Placement p);
    [DllImport("user32.dll")]private static extern bool SetWindowPlacement(IntPtr hwnd,ref Placement p);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]private static extern bool EnumDisplayDevices(string name,uint index,ref DisplayDevice data,uint flags);
    [DllImport("dwmapi.dll")]private static extern int DwmGetWindowAttribute(IntPtr hwnd,int attribute,out int value,int size);
    [ComImport,Guid("000214F9-0000-0000-C000-000000000046"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellLink
    {[PreserveSig]int GetPath([Out,MarshalAs(UnmanagedType.LPWStr)]StringBuilder path,int size,IntPtr findData,uint flags);
     // The six entries between them are not called.
     void GetIDList();void SetIDList();void GetDescription();void SetDescription();void GetWorkingDirectory();void SetWorkingDirectory();
     [PreserveSig]int GetArguments([Out,MarshalAs(UnmanagedType.LPWStr)]StringBuilder arguments,int size);}
}
