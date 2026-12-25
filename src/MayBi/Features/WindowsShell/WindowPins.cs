using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace MayBi;

public sealed partial class SessionState
{
    public List<SavedWindowPin> WindowPins {get;set;}=new();
}
// A window keeps its handle, process number and process start time while it lives, also when MayBi restarts.
public sealed record SavedWindowPin(long Handle,uint Pid,long Created);

internal sealed class WindowPinPolicy
{
    private readonly HashSet<DockWindowIdentity> owned=[];
    internal static bool Allowed(bool? elevated)=>elevated==false;
    internal static Color ColorFor(Settings s,Color accent)=>FrameGlowPresets.ParseColor(s.PinnedWindowColor)??accent;
    internal bool Add(DockWindowIdentity id)=>owned.Add(id);
    internal bool Contains(DockWindowIdentity id)=>owned.Contains(id);
    internal bool Remove(DockWindowIdentity id)=>owned.Remove(id);
    internal DockWindowIdentity[] Snapshot()=>owned.ToArray();
    internal bool Empty=>owned.Count==0;
}

internal sealed class WindowPins:IDisposable
{
    private const string Tag="MayBi.WindowPin.Owner";
    private static readonly nint owner=Environment.ProcessId;
    private readonly WindowPinPolicy pins=new();
    private readonly DispatcherTimer timer=new(DispatcherPriority.Background);
    private readonly Dictionary<nint,WindowPinBadge> badges=[];
    private readonly App app;

    internal WindowPins(App app)
    {
        this.app=app;
        timer.Interval=TimeSpan.FromMilliseconds(100);windowMoved=OnWindowMoved;
        timer.Tick+=(_,_)=>Refresh();
        app.SettingsChanged+=Refresh;
    }

    private static DockWindowIdentity Id(DockWindow w)=>new(w.Handle,w.Pid);
    private static bool Valid(DockWindowIdentity id)=>DockWindowCatalog.Identity(id.Handle)==id&&GetProp(id.Handle,Tag)==owner;
    internal bool Pinned(DockWindow window)=>pins.Contains(Id(window))&&Valid(Id(window));
    private static bool Top(nint handle)=>(Native.GetWindowLong(handle,-20)&8)!=0;

    internal static Border Badge()=>new()
    {
        Child=Icons.Create("settings-pin",12,SettingsTheme.LimeInk),Background=SettingsTheme.Lime,
        Padding=new(1),CornerRadius=new(7),HorizontalAlignment=HorizontalAlignment.Left,
        VerticalAlignment=VerticalAlignment.Bottom,IsHitTestVisible=false,Visibility=Visibility.Collapsed
    };

    internal static MenuItem Item(App app,DockWindow window,bool named=false,Action? close=null)
    {
        var service=app.PinnedWindows;
        bool pinned=service?.Pinned(window)==true;
        bool? elevated=service!=null?Elevated(window.Pid):null;
        bool external=!pinned&&service!=null&&Top(window.Handle);
        var item=new MenuItem{Header=named?window.Title:Localization.Text("Always on top"),
            IsCheckable=true,IsChecked=pinned||external,IsEnabled=!external&&WindowPinPolicy.Allowed(elevated)};
        if(!item.IsEnabled)
        {
            item.ToolTip=Localization.Text(elevated==true?"Windows running as administrator cannot be pinned.":
                elevated==null?"MayBi cannot verify this window’s permissions.":"This window is already kept on top by another app.");
            ToolTipService.SetShowOnDisabled(item,true);
        }
        item.Click+=(_,_)=>{close?.Invoke();service?.Toggle(window);};
        return item;
    }

    private void Toggle(DockWindow window)
    {
        var id=Id(window);nint h=id.Handle;
        if(!DockWindowCatalog.Valid(window)||!WindowPinPolicy.Allowed(Elevated(id.Pid)))return;
        if(Pinned(window))Release(id,true);
        else
        {
            if(Top(h)||!SetProp(h,Tag,owner))return;
            if(!Native.SetWindowPos(h,-1,0,0,0,0,0x0013))
            {
                RemoveProp(h,Tag);return;
            }
            pins.Add(id);timer.Start();Refresh();
        }
        Remember();
        app.DesktopDock?.RefreshPins();
    }

    private void Refresh()
    {
        if(pins.Empty)return;
        color=Accessibility.HighContrast?SystemColors.HighlightColor:WindowPinPolicy.ColorFor(app.Settings,ThemePalette.LiveAccent(ThemeSurface.Island,app.Settings));
        foreach(var id in pins.Snapshot())
        {
            nint h=id.Handle;
            bool alive=Valid(id);
            if(!alive||!Top(h))
            {
                Release(id,false);Remember();app.DesktopDock?.RefreshPins();
                if(alive)app.Notify(Localization.Text("The window is no longer on top"),Localization.Format("{0} turned this off itself.",Title(h)));
                continue;
            }
            if(!app.Settings.HighlightPinnedWindows){RemoveBadge(id);continue;}
            if(!badges.TryGetValue(h,out var badge))
            {
                badges[h]=badge=new(()=>{Release(id,true);Remember();app.DesktopDock?.RefreshPins();});
                if(!hooks.ContainsKey(id.Pid))hooks[id.Pid]=SetWinEventHook(0x800B,0x800B,0,windowMoved,id.Pid,0,0);
            }
            badge.Follow(h,color,app.InterfaceHidden);
        }
    }
    // Moves arrive as they happen, so the pin does not trail behind a dragged window.
    private delegate void WinEventProc(nint hook,uint kind,nint window,int obj,int child,uint thread,uint time);
    private readonly WinEventProc windowMoved;
    private readonly Dictionary<uint,nint> hooks=[];
    private Color color;
    private void OnWindowMoved(nint hook,uint kind,nint window,int obj,int child,uint thread,uint time)
    {
        if(obj!=0||child!=0||!badges.TryGetValue(window,out var badge))return;
        // An exception must never escape a native callback.
        try{badge.Follow(window,color,app.InterfaceHidden);}catch(Exception ex){app.Store.Log(ex);}
    }
    private static string Title(nint h){var text=new System.Text.StringBuilder(80);GetWindowText(h,text,text.Capacity);return text.Length>0?text.ToString():Localization.Text("The app");}
    // Kept in the session file, so pins come back after MayBi restarts. Closing MayBi itself does not forget them.
    private void Remember()
    {
        app.Session.WindowPins=pins.Snapshot().Select(id=>new SavedWindowPin(id.Handle,id.Pid,DockProcessTermination.Capture(id.Pid))).ToList();
        app.SaveSession();
    }
    internal void Restore()
    {
        var saved=app.Session.WindowPins??[];if(saved.Count==0)return;
        foreach(var pin in saved)
        {
            var id=new DockWindowIdentity((nint)pin.Handle,pin.Pid);
            if(pin.Created==0||DockWindowCatalog.Identity(id.Handle)!=id||DockProcessTermination.Capture(id.Pid)!=pin.Created||!WindowPinPolicy.Allowed(Elevated(id.Pid)))continue;
            if(!SetProp(id.Handle,Tag,owner))continue;
            if(Native.SetWindowPos(id.Handle,-1,0,0,0,0,0x0013))pins.Add(id);else RemoveProp(id.Handle,Tag);
        }
        Remember();if(pins.Empty)return;
        timer.Start();Refresh();app.DesktopDock?.RefreshPins();
    }
    private void RemoveBadge(DockWindowIdentity id)
    {
        if(!badges.Remove(id.Handle,out var badge))return;
        badge.Close();
        if(!pins.Snapshot().Any(other=>other.Pid==id.Pid&&badges.ContainsKey(other.Handle))&&hooks.Remove(id.Pid,out var hook))UnhookWinEvent(hook);
    }
    private void Release(DockWindowIdentity id,bool lower)
    {
        bool valid=Valid(id);
        if(valid&&lower&&!Native.SetWindowPos(id.Handle,-2,0,0,0,0,0x0013))return;
        pins.Remove(id);RemoveBadge(id);
        if(valid)RemoveProp(id.Handle,Tag);
        if(pins.Empty)timer.Stop();
    }
    public void Dispose()
    {
        timer.Stop();app.SettingsChanged-=Refresh;
        foreach(var id in pins.Snapshot())Release(id,true);
    }

    private static bool? Elevated(uint pid)
    {
        nint process=OpenProcess(0x1000,false,pid);
        if(process==0)return null;
        try
        {
            if(!OpenProcessToken(process,8,out var token))return null;
            try{return GetTokenInformation(token,20,out int value,4,out _)?value!=0:null;}
            finally{CloseHandle(token);}
        }
        finally{CloseHandle(process);}
    }
    [DllImport("kernel32.dll")] private static extern nint OpenProcess(uint access,bool inherit,uint pid);
    [DllImport("kernel32.dll")] private static extern bool CloseHandle(nint handle);
    [DllImport("advapi32.dll")] private static extern bool OpenProcessToken(nint process,uint access,out nint token);
    [DllImport("advapi32.dll")] private static extern bool GetTokenInformation(nint token,int kind,out int value,int size,out int length);
    [DllImport("user32.dll")] private static extern nint SetWinEventHook(uint from,uint to,nint module,WinEventProc callback,uint process,uint thread,uint flags);
    [DllImport("user32.dll")] private static extern bool UnhookWinEvent(nint hook);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] private static extern int GetWindowText(nint h,System.Text.StringBuilder text,int count);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] private static extern nint GetProp(nint h,string key);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] private static extern bool SetProp(nint h,string key,nint value);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] private static extern nint RemoveProp(nint h,string key);
}
