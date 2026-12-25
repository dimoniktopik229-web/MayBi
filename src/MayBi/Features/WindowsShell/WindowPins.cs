using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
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
    internal static bool Allowed(bool? elevated,bool helper=false)=>elevated==false||helper;
    internal static Color ColorFor(Settings s,Color accent)=>FrameGlowPresets.ParseColor(s.PinnedWindowColor)??accent;
    internal static uint ColorRef(Color c)=>(uint)(c.R|(c.G<<8)|(c.B<<16));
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
    private readonly Dictionary<nint,PinOutline> outlines=[];
    // Windows lets nobody mark an administrator window, so MayBi only remembers those itself.
    private static readonly HashSet<DockWindowIdentity> administrator=[];
    // Saved pins of administrator windows, until the helper is ready.
    private List<SavedWindowPin> waiting=[];
    private readonly App app;

    internal WindowPins(App app)
    {
        this.app=app;
        timer.Interval=TimeSpan.FromMilliseconds(WindowBorderController.IsSupported?350:50);
        timer.Tick+=(_,_)=>Refresh();
        app.SettingsChanged+=Refresh;AdminWindowAccess.Changed+=HelperChanged;
    }
    private void HelperChanged()
    {
        if(AdminWindowAccess.State==AdminWindowState.Working)app.Dispatcher.BeginInvoke(()=>{if(waiting.Count>0)Restore(waiting);});
    }
    // An administrator window that the helper can reach right now.
    private static bool Helped(nint handle)=>WindowRights.BlockedForMayBi(handle)&&AdminWindowAccess.State==AdminWindowState.Working;

    private static DockWindowIdentity Id(DockWindow w)=>new(w.Handle,w.Pid);
    private static bool Valid(DockWindowIdentity id)=>DockWindowCatalog.Identity(id.Handle)==id&&(administrator.Contains(id)||GetProp(id.Handle,Tag)==owner);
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
            IsCheckable=true,IsChecked=pinned||external,IsEnabled=!external&&WindowPinPolicy.Allowed(elevated,Helped(window.Handle))};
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
        if(!DockWindowCatalog.Valid(window)||!WindowPinPolicy.Allowed(Elevated(id.Pid),Helped(h)))return;
        if(Pinned(window))Release(id,true);
        else
        {
            if(Top(h)||!Raise(id))return;
            timer.Start();Refresh();
        }
        Remember();
        app.DesktopDock?.RefreshPins();
    }

    private bool Raise(DockWindowIdentity id)
    {
        if(Helped(id.Handle))
        {
            if(!AdminWindowAccess.Topmost(id.Handle,true))return false;
            administrator.Add(id);justRaised[id]=Environment.TickCount64;
        }
        else
        {
            if(!SetProp(id.Handle,Tag,owner))return false;
            if(!Native.SetWindowPos(id.Handle,-1,0,0,0,0,0x0013)){RemoveProp(id.Handle,Tag);return false;}
        }
        return pins.Add(id);
    }
    // The helper leaves the request to the window itself, so give it a moment before looking.
    private readonly Dictionary<DockWindowIdentity,long> justRaised=[];
    private bool Settling(DockWindowIdentity id)
    {
        if(!justRaised.TryGetValue(id,out long at))return false;
        if(Environment.TickCount64-at<1500)return true;
        justRaised.Remove(id);return false;
    }

    private void Refresh()
    {
        if(pins.Empty)return;
        bool highlight=app.Settings.HighlightPinnedWindows&&!Accessibility.HighContrast;
        var color=WindowPinPolicy.ColorFor(app.Settings,ThemePalette.LiveAccent(ThemeSurface.Island,app.Settings));
        foreach(var id in pins.Snapshot())
        {
            nint h=id.Handle;
            bool alive=Valid(id);
            if(!alive||!Top(h)&&!Settling(id))
            {
                Release(id,false);Remember();app.DesktopDock?.RefreshPins();
                if(alive)app.Notify(Localization.Text("The window is no longer on top"),Localization.Format("{0} turned this off itself.",Title(h)));
                continue;
            }
            if(!highlight){ClearHighlight(id,true);continue;}
            if(app.WindowBorders is {} borders)borders.PinColor(id,WindowPinPolicy.ColorRef(color));
            else
            {
                if(!outlines.TryGetValue(h,out var outline))outlines[h]=outline=new();
                outline.Follow(h,color);
            }
        }
    }
    private static string Title(nint h){var text=new System.Text.StringBuilder(80);GetWindowText(h,text,text.Capacity);return text.Length>0?text.ToString():Localization.Text("The app");}
    // Kept in the session file, so pins come back after MayBi restarts. Closing MayBi itself does not forget them.
    private void Remember()
    {
        app.Session.WindowPins=pins.Snapshot().Select(id=>new SavedWindowPin(id.Handle,id.Pid,DockProcessTermination.Capture(id.Pid))).Concat(waiting).Distinct().ToList();
        app.SaveSession();
    }
    internal void Restore()
    {
        var saved=app.Session.WindowPins??[];if(saved.Count>0)Restore(saved);
    }
    private void Restore(List<SavedWindowPin> saved)
    {
        waiting=[];
        foreach(var pin in saved)
        {
            var id=new DockWindowIdentity((nint)pin.Handle,pin.Pid);
            if(pin.Created==0||DockWindowCatalog.Identity(id.Handle)!=id||DockProcessTermination.Capture(id.Pid)!=pin.Created)continue;
            if(app.Settings.AdminWindowsEnabled&&WindowRights.BlockedForMayBi(id.Handle)&&!Helped(id.Handle)){waiting.Add(pin);continue;}
            if(WindowPinPolicy.Allowed(Elevated(id.Pid),Helped(id.Handle)))Raise(id);
        }
        Remember();if(pins.Empty)return;
        timer.Start();Refresh();app.DesktopDock?.RefreshPins();
    }
    private void ClearHighlight(DockWindowIdentity id,bool valid)
    {
        app.WindowBorders?.UnpinColor(id,valid);
        if(outlines.Remove(id.Handle,out var outline))outline.Close();
    }
    private void Release(DockWindowIdentity id,bool lower)
    {
        bool valid=Valid(id);
        if(valid&&lower&&!Native.SetWindowPos(id.Handle,-2,0,0,0,0,0x0013)&&!AdminWindowAccess.Topmost(id.Handle,false))return;
        pins.Remove(id);ClearHighlight(id,valid);
        justRaised.Remove(id);
        if(!administrator.Remove(id)&&valid)RemoveProp(id.Handle,Tag);
        if(pins.Empty)timer.Stop();
    }
    public void Dispose()
    {
        timer.Stop();app.SettingsChanged-=Refresh;AdminWindowAccess.Changed-=HelperChanged;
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
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] private static extern int GetWindowText(nint h,System.Text.StringBuilder text,int count);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] private static extern nint GetProp(nint h,string key);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] private static extern bool SetProp(nint h,string key,nint value);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] private static extern nint RemoveProp(nint h,string key);
}

internal sealed class PinOutline:Window
{
    private readonly Border edge=new(){BorderThickness=new(2),Margin=new(4)};
    private nint hwnd;
    internal PinOutline()
    {
        Title=Localization.Text("Window highlight");AllowsTransparency=true;WindowStyle=WindowStyle.None;
        ResizeMode=ResizeMode.NoResize;ShowActivated=false;ShowInTaskbar=false;Focusable=false;IsHitTestVisible=false;
        Background=Brushes.Transparent;Content=edge;Left=Top=-32000;Width=Height=1;
        SourceInitialized+=(_,_)=>
        {
            hwnd=new WindowInteropHelper(this).Handle;
            Native.SetWindowLong(hwnd,-20,Native.GetWindowLong(hwnd,-20)|0x080000A0);
        };
    }

    internal void Follow(nint target,Color color)
    {
        if(Native.IsIconic(target)||!Native.IsWindowVisible(target)||!Native.GetWindowRect(target,out var r))
        {if(IsVisible)Hide();return;}
        if(edge.BorderBrush is not SolidColorBrush b||b.Color!=color)
        {
            edge.BorderBrush=new SolidColorBrush(color);
            edge.Effect=new System.Windows.Media.Effects.DropShadowEffect{Color=color,BlurRadius=7,ShadowDepth=0};
        }
        if(!IsVisible)Show();
        // Position immediately behind the target so unrelated windows above it remain unobscured.
        int inset=(int)Math.Ceiling(6*VisualTreeHelper.GetDpi(this).DpiScaleX);
        Native.SetWindowPos(hwnd,target,r.Left-inset,r.Top-inset,r.Right-r.Left+2*inset,r.Bottom-r.Top+2*inset,0x0010|0x0200);
    }
}
