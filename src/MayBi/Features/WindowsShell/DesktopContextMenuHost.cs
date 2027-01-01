using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Threading;

namespace MayBi;

internal sealed class DesktopContextMenuHost : IDisposable
{
    private const int MouseMove=0x0200, RightDown=0x0204, RightUp=0x0205;
    private const int ContextMenuMessage=0x007b;
    private readonly App app;
    private readonly Native.HookProc callback;
    private Dispatcher? input;
    private DispatcherTimer? settle;
    private IntPtr hook;
    private ScreenPoint pointer;
    private DesktopHit? owned;
    private DesktopHit? sample;
    private ContextMenu? menu;
    private bool probing;
    private int pointerVersion, disposed;
    private bool heard;
    private ScreenPoint checkedAt;
    private static int previewSearchInProgress;

    internal DesktopContextMenuHost(App app)
    {
        this.app=app;
        callback=Message;
        var thread=new Thread(InputLoop){IsBackground=true,Name="MayBi desktop context menu"};
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
    }

    private void InputLoop()
    {
        try
        {
            var dispatcher=Dispatcher.CurrentDispatcher;
            Volatile.Write(ref input,dispatcher);
            if(Volatile.Read(ref disposed)!=0)return;
            settle=new DispatcherTimer(DispatcherPriority.Background,dispatcher){Interval=TimeSpan.FromMilliseconds(30)};
            settle.Tick+=(_,_)=>{settle.Stop();Probe(pointer);};
            if(Native.GetCursorPos(out var initial)){pointer=new(initial.X,initial.Y);settle.Start();}
            hook=Native.SetWindowsHookEx(14,callback,Native.GetModuleHandle(null),0);
            if(hook==IntPtr.Zero)app.Store.Log(new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error()));
            // Windows silently removes a low-level hook that once answered too slowly, and installation can fail
            // at logon. The menu would then stay away until a restart, so a hook that missed the mouse is renewed.
            checkedAt=pointer;
            var keeper=new DispatcherTimer(DispatcherPriority.Background,dispatcher){Interval=TimeSpan.FromSeconds(15)};
            keeper.Tick+=(_,_)=>Keep();
            keeper.Start();
            if(Volatile.Read(ref disposed)==0)Dispatcher.Run();
            keeper.Stop();
        }
        catch(Exception error){app.Store.Log(error);}
        finally
        {
            settle?.Stop();
            if(hook!=IntPtr.Zero)Native.UnhookWindowsHookEx(hook);
            hook=IntPtr.Zero;Volatile.Write(ref input,null);
            GC.KeepAlive(callback);
        }
    }

    private void Keep()
    {
        try
        {
            if(Volatile.Read(ref disposed)!=0||!Native.GetCursorPos(out var now))return;
            var at=new ScreenPoint(now.X,now.Y);bool moved=at!=checkedAt;checkedAt=at;
            if(!heard)owned=null; // The release never came to a removed hook.
            bool renew=NeedsRenewal(hook!=IntPtr.Zero,heard,moved,owned!=null);heard=false;
            if(!renew)return;
            if(hook!=IntPtr.Zero)Native.UnhookWindowsHookEx(hook);
            hook=Native.SetWindowsHookEx(14,callback,Native.GetModuleHandle(null),0);
        }
        catch{/* The next check tries again; Windows' own menu keeps working meanwhile. */}
    }
    // A press the menu has taken is always finished by the same hook.
    internal static bool NeedsRenewal(bool installed,bool heard,bool moved,bool holdsPress)=>!holdsPress&&(!installed||moved&&!heard);

    private IntPtr Message(int code,IntPtr message,IntPtr data)
    {
        heard=true;
        if(code<0||Volatile.Read(ref disposed)!=0)return Native.CallNextHookEx(hook,code,message,data);
        int kind=message.ToInt32();
        if(kind is not (MouseMove or RightDown or RightUp))return Native.CallNextHookEx(hook,code,message,data);
        try
        {
            var mouse=Marshal.PtrToStructure<MouseData>(data);
            if((mouse.Flags&1)!=0)return Native.CallNextHookEx(hook,code,message,data);
            if(kind==MouseMove&&mouse.Point!=pointer)
            {
                pointer=mouse.Point;
                pointerVersion++;
                sample=null;
                settle?.Stop();settle?.Start();
            }
            else if(kind==RightDown)
            {
                owned=null;
                if((GetAsyncKeyState(0x10)&0x8000)!=0)return Native.CallNextHookEx(hook,code,message,data);
                if(FindTarget(mouse.Point) is {} target)
                {
                    var known=sample;
                    if(!target.ListView||known is { } hit&&hit.Point==target.Point&&hit.Window==target.Window)
                    {owned=target;return new(1);}
                    Probe(mouse.Point);
                }
            }
            else if(kind==RightUp&&owned is {} selected)
            {
                owned=null;
                if(Math.Abs(mouse.Point.X-selected.Point.X)<=3 && Math.Abs(mouse.Point.Y-selected.Point.Y)<=3 && !app.Dispatcher.HasShutdownStarted)
                    app.Dispatcher.BeginInvoke(DispatcherPriority.Input,()=>Open(selected));
                // The down was consumed; never deliver an isolated up to another window.
                return new(1);
            }
        }
        catch(Exception error){try{app.Store.Log(error);}catch{} /* A managed exception must never escape the hook; the event falls through to Windows. */}
        return Native.CallNextHookEx(hook,code,message,data);
    }

    private void Probe(ScreenPoint point)
    {
        if(probing||input is not {} dispatcher||FindTarget(point) is not {ListView:true} hit)return;
        probing=true;
        int version=pointerVersion;
        _=Task.Run(()=>
        {
            bool blank=false;
            try { blank=IsBlankDesktopPoint(hit); }
            finally
            {
                dispatcher.BeginInvoke(DispatcherPriority.Background,()=>
                {
                    probing=false;
                    if(version==pointerVersion&&point==pointer)sample=blank?hit:null;
                    else if(settle?.IsEnabled==false)Probe(pointer);
                });
            }
        });
    }

    private void Open(DesktopHit target)
    {
        if(disposed!=0)return;
        if(FindTarget(target.Point)?.Window!=target.Window)return;
        var point=new Point(target.Point.X,target.Point.Y);
        try
        {
            if(menu!=null)menu.IsOpen=false;
            menu=DesktopContextMenu.Show(app.Settings,point,
                refresh:RefreshShellDesktop,
                nativeOptions:()=>OpenWindowsMenu(target),
                reportError:error=>{app.Store.Log(error);app.Notify(Localization.Text("Could not run desktop command"),error.Message);},
                createFolder:()=>DesktopContextMenuCommands.AskName(CreateDesktopItem(folder:true),target.Window),
                createText:()=>DesktopContextMenuCommands.AskName(CreateDesktopItem(folder:false),target.Window),
                setIconSize:DesktopContextMenuCommands.SetIconSize,
                sortBy:DesktopContextMenuCommands.SortBy,
                toggleDesktopIcons:DesktopContextMenuCommands.ToggleIcons);
        }
        catch(Exception error)
        {
            app.Store.Log(error);
            OpenWindowsMenu(target);
        }
    }

    private static DesktopHit? FindTarget(ScreenPoint point)
    {
        IntPtr shell=Native.GetShellWindow();
        IntPtr window=WindowFromPoint(point);
        if(shell==IntPtr.Zero||window==IntPtr.Zero)return null;
        GetWindowThreadProcessId(shell,out uint shellProcess);
        GetWindowThreadProcessId(window,out uint owner);
        if(shellProcess==0||owner!=shellProcess)return null;
        IntPtr root=GetAncestor(window,2);
        if(root!=shell&&ClassName(root)!="WorkerW")return null;
        string name=ClassName(window);
        if(name is "Progman" or "WorkerW" or "SHELLDLL_DefView")return new(point,window,false);
        if(name=="SysListView32"&&ClassName(GetAncestor(window,1))=="SHELLDLL_DefView")
            return new(point,window,true);
        return null;
    }

    internal static async Task<bool> TryPreviewWindowsMenuAsync(Point origin, Func<bool> isCurrent)
    {
        if (!double.IsFinite(origin.X) || !double.IsFinite(origin.Y) ||
            Interlocked.CompareExchange(ref previewSearchInProgress, 1, 0) != 0)
            return false;

        var search = Task.Run(() =>
        {
            try { return FindPreviewTarget(origin); }
            finally { Volatile.Write(ref previewSearchInProgress, 0); }
        });

        DesktopHit? hit;
        try { hit = await search.WaitAsync(TimeSpan.FromSeconds(2)); }
        catch (TimeoutException) { return false; }
        return hit != null && isCurrent() && TryPostWindowsMenu(hit);
    }

    private static DesktopHit? FindPreviewTarget(Point origin)
    {
        var screens = System.Windows.Forms.Screen.AllScreens.OrderBy(screen =>
            screen.Bounds.Contains((int)origin.X, (int)origin.Y) ? 0 : 1);
        foreach (var screen in screens)
        {
            var area = screen.WorkingArea;
            foreach (var (x, y) in new (double X, double Y)[]
                     { (.92, .23), (.82, .45), (.94, .72), (.62, .65), (.48, .25), (.25, .82) })
            {
                var point = new ScreenPoint(area.Left + (int)(area.Width * x), area.Top + (int)(area.Height * y));
                if (FindTarget(point) is { } hit && IsBlankDesktopPoint(hit)) return hit;
            }
        }
        return null;
    }

    // Whether nothing but the desktop itself is there: no window, taskbar or icon.
    internal static bool IsBlankDesktop(int x,int y)=>FindTarget(new(x,y)) is { } hit && IsBlankDesktopPoint(hit);

    private static bool IsBlankDesktopPoint(DesktopHit hit)
    {
        if (!hit.ListView) return true;
        try
        {
            if (AutomationElement.FromPoint(new Point(hit.Point.X, hit.Point.Y)) is not { } element)
                return false;
            var current = element.Current;
            return current.NativeWindowHandle == hit.Window.ToInt64() &&
                current.ClassName == "SysListView32" && current.ControlType == ControlType.List;
        }
        catch (Exception error) when (error is ElementNotAvailableException or InvalidOperationException or COMException)
        {
            return false;
        }
    }

    private void OpenWindowsMenu(DesktopHit target) =>
        app.Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => TryPostWindowsMenu(target)));

    private static bool TryPostWindowsMenu(DesktopHit target)
    {
        // The shell interprets the original signed screen coordinates for its
        // own menu. No click, synthetic key or Explorer patch is needed.
        int x=target.Point.X,y=target.Point.Y;
        if(FindTarget(target.Point)?.Window!=target.Window||x is <short.MinValue or >short.MaxValue||y is <short.MinValue or >short.MaxValue)return false;
        int packed=unchecked((int)((uint)(ushort)x|((uint)(ushort)y<<16)));
        return PostMessage(target.Window,ContextMenuMessage,target.Window,new IntPtr(packed));
    }

    private static void RefreshShellDesktop()
    {
        string desktop=Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        if(!Directory.Exists(desktop))throw new DirectoryNotFoundException(Localization.Text("Desktop folder is unavailable."));
        SHChangeNotify(0x00001000,0x0005,desktop,IntPtr.Zero);
    }

    private static string CreateDesktopItem(bool folder)
    {
        string directory=Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        if(!Directory.Exists(directory))throw new DirectoryNotFoundException(Localization.Text("Desktop folder is unavailable."));
        string name=Localization.Text(folder?"New folder":"New text document");
        for(int i=1;i<1000;i++)
        {
            string stem=i==1?name:Localization.Format("{0} ({1})",name,i);
            string path=Path.Combine(directory,folder?stem:stem+".txt");
            if(folder)
            {
                if(CreateDirectory(path,IntPtr.Zero))return path;
                if(Marshal.GetLastWin32Error()==183)continue;
                throw new IOException(Localization.Text("Could not create the desktop item."));
            }
            try{using var file=new FileStream(path,FileMode.CreateNew);return path;}
            catch(IOException)when(File.Exists(path)||Directory.Exists(path)){}
        }
        throw new IOException(Localization.Text("Could not create the desktop item."));
    }

    public void Dispose()
    {
        if(Interlocked.Exchange(ref disposed,1)!=0)return;
        var dispatcher=Volatile.Read(ref input);
        if(dispatcher!=null&&!dispatcher.HasShutdownStarted)dispatcher.BeginInvokeShutdown(DispatcherPriority.Send);
        if(menu!=null)menu.IsOpen=false;
        menu=null;
    }

    private static string ClassName(IntPtr handle)
    {
        var name=new StringBuilder(96);
        return GetClassName(handle,name,name.Capacity)>0?name.ToString():"";
    }

    [StructLayout(LayoutKind.Sequential)]private readonly record struct ScreenPoint(int X,int Y);
    [StructLayout(LayoutKind.Sequential)]private readonly struct MouseData
    {
        internal readonly ScreenPoint Point;
        internal readonly uint MouseDataValue,Flags,Time;
        internal readonly UIntPtr Extra;
    }
    private sealed record DesktopHit(ScreenPoint Point,IntPtr Window,bool ListView);
    [DllImport("user32.dll")]private static extern IntPtr WindowFromPoint(ScreenPoint point);
    [DllImport("user32.dll")]private static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")]private static extern IntPtr GetAncestor(IntPtr window,uint flags);
    [DllImport("user32.dll")]private static extern uint GetWindowThreadProcessId(IntPtr window,out uint process);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]private static extern int GetClassName(IntPtr window,StringBuilder name,int length);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]private static extern bool PostMessage(IntPtr window,int message,IntPtr wparam,IntPtr lparam);
    [DllImport("shell32.dll",CharSet=CharSet.Unicode)]private static extern void SHChangeNotify(int eventId,uint flags,string item,IntPtr second);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]private static extern bool CreateDirectory(string path,IntPtr attributes);
}
