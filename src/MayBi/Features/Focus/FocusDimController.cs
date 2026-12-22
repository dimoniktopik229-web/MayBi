using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace MayBi;

// Focus dimming. Each display gets a soft, click-through shade that sits in the window stack
// directly under the active window (under its top owner, so its dialogs stay bright too).
// Everything behind it is shaded; the taskbar, the island, menus and other always-on-top windows
// stay above it and are never dimmed. When another window becomes active, a second shade fades
// in under it while the first fades out, so the light moves smoothly instead of jumping.
// Nothing is drawn per frame: the shade is one solid color whose alpha Windows blends.
internal sealed class FocusDimController:IDisposable
{
    private const int HotkeyId=0x4644;
    private readonly App app;
    private readonly List<FocusDimDisplay> displays=new();
    private readonly DispatcherTimer poll=new(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(400)};
    private readonly Native.WinEventDelegate windowEvent;
    private IntPtr eventHook,target,rebuiltFor;
    private HwndSource? hotkeySource;
    private bool hotkeyRegistered,disposed,refreshQueued;
    private string hotkeyConfiguration="",hotkeyError="";
    private Guid? snoozedRun;

    internal FocusDimController(App app)
    {
        this.app=app;
        windowEvent=WindowEvent;
        poll.Tick+=(_,_)=>Refresh();
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged+=DisplaysChanged;
        app.Updated+=Updated;
        SettingsChanged();
    }

    // Why the shade is not showing now ("" while it shows): Off, Game or Fullscreen.
    internal string PauseReason {get;private set;}="Off";
    // Dimming is switched on (by hand or by a running focus session), even if a game pauses it.
    internal bool IsOn=>FocusDimPolicy.Wanted(app.Settings,app.Session.Focus,snoozedRun,DateTimeOffset.UtcNow);
    internal int DisplayCount=>displays.Count;
    internal bool HotkeyRegistered=>hotkeyRegistered;
    internal string HotkeyStatus=>!app.Settings.FocusDimHotkeyEnabled?"Shortcut is disabled."
        :hotkeyError.Length>0?hotkeyError:hotkeyRegistered?"Windows registered this shortcut.":"Windows registration is unavailable.";

    internal void SettingsChanged()
    {
        if(disposed)return;
        ConfigureHotkey();
        foreach(var display in displays)display.HideFromCapture(app.Settings.FocusDimHideFromCapture);
        Refresh();
    }

    // The shortcut, the island button and the Settings button all land here.
    internal void Toggle()
    {
        if(disposed)return;
        var s=app.Settings;var now=DateTimeOffset.UtcNow;var focus=app.Session.Focus;
        if(FocusDimPolicy.Wanted(s,focus,snoozedRun,now))
        {
            // Switching off during a focus session keeps it off until the next session.
            if(s.FocusDimWithTimer&&FocusDimPolicy.FocusWork(focus,now))snoozedRun=focus.RunId;
            if(s.FocusDimEnabled){s.FocusDimEnabled=false;app.ChangeSettings();}
            else{Refresh();app.PublishUpdate(RuntimeChange.Countdown);}
        }
        // Switched off for this session earlier: switching on again only lifts that, the session keeps leading.
        else if(s.FocusDimWithTimer&&FocusDimPolicy.FocusWork(focus,now)&&snoozedRun==focus.RunId){snoozedRun=null;Refresh();app.PublishUpdate(RuntimeChange.Countdown);}
        else{snoozedRun=null;s.FocusDimEnabled=true;app.ChangeSettings();}
    }

    private void Updated()
    {
        if(disposed||(app.CurrentUpdate&(RuntimeChange.Countdown|RuntimeChange.Settings))==0)return;
        QueueRefresh();
    }

    private void QueueRefresh()
    {
        if(refreshQueued||disposed)return;
        refreshQueued=true;
        app.Dispatcher.BeginInvoke(DispatcherPriority.Input,new Action(()=>{refreshQueued=false;Refresh();}));
    }

    private void DisplaysChanged(object? sender,EventArgs e)=>app.Dispatcher.BeginInvoke(()=>
    {
        if(disposed)return;
        Close();target=IntPtr.Zero;rebuiltFor=IntPtr.Zero;Refresh();
    });

    private void Refresh()
    {
        if(disposed)return;
        var s=app.Settings;
        // The poll also notices a focus session starting or ending when no event says so.
        if(s.FocusDimEnabled||s.FocusDimWithTimer)poll.Start();else poll.Stop();
        if(!FocusDimPolicy.Wanted(s,app.Session.Focus,snoozedRun,DateTimeOffset.UtcNow)){Stop("Off");return;}
        bool game=app.GameForegroundPaused||app.GameBoost?.Boost.Active==true;
        string reason=FocusDimPolicy.PauseReason(s,game,s.FocusDimPauseFullscreen&&FullscreenForeground());
        // Paused for a game or fullscreen: a window event still wakes the dim at once, so the poll can slow down.
        if(reason.Length>0){Pace(TimeSpan.FromSeconds(2));Stop(reason);return;}
        Pace(TimeSpan.FromMilliseconds(400));
        PauseReason="";
        Hook();
        if(displays.Count==0)Build();
        IntPtr next=Resolve(out var kind);
        if(kind==FocusTargetKind.Hold)next=Usable(target)?target:IntPtr.Zero;
        else if(kind==FocusTargetKind.Desktop)next=IntPtr.Zero;
        Apply(next);
    }

    private void Pace(TimeSpan interval){if(poll.Interval!=interval)poll.Interval=interval;}

    // The window that should stay bright: the active window's top owner.
    private IntPtr Resolve(out FocusTargetKind kind)
    {
        kind=FocusTargetKind.Hold;
        IntPtr foreground=Native.GetForegroundWindow();
        if(foreground==IntPtr.Zero)return IntPtr.Zero;
        foreach(var display in displays)if(display.Owns(foreground))return IntPtr.Zero;
        kind=FocusDimPolicy.Classify(ClassName(foreground));
        if(kind!=FocusTargetKind.Window)return IntPtr.Zero;
        // Climb to the highest owner that is on screen: a dialog keeps its main window bright,
        // but a hidden helper owner (some apps park one) is skipped.
        IntPtr root=foreground;
        for(int i=0;i<16;i++)
        {
            IntPtr owner=Native.GetWindow(root,4);
            if(owner==IntPtr.Zero||!Native.IsWindowVisible(owner)||Native.IsIconic(owner))break;
            root=owner;
        }
        Native.GetWindowThreadProcessId(root,out uint process);
        // MayBi's own floating surfaces (the island, MayFinder) keep the shade where it is.
        if(process==(uint)Environment.ProcessId&&Topmost(root)){kind=FocusTargetKind.Hold;return IntPtr.Zero;}
        if(!Usable(root)){kind=FocusTargetKind.Desktop;return IntPtr.Zero;}
        return root;
    }

    private static bool Usable(IntPtr window)
    {
        if(window==IntPtr.Zero||!Native.IsWindow(window)||!Native.IsWindowVisible(window)||Native.IsIconic(window))return false;
        return !(Native.DwmGetWindowAttribute(window,14,out int cloaked,sizeof(int))==0&&cloaked!=0);
    }

    private static bool Topmost(IntPtr window)=>(Native.GetWindowLong(window,-20)&0x8)!=0;

    private static string ClassName(IntPtr window)
    {
        var name=new StringBuilder(96);
        return Native.GetClassName(window,name,name.Capacity)>0?name.ToString():"";
    }

    private void Apply(IntPtr next)
    {
        var s=app.Settings;
        int fade=FocusDimPolicy.FadeMs(s,Motion.Enabled);
        byte alpha=FocusDimPolicy.Alpha(s.FocusDimStrength);
        var color=FocusDimPolicy.ShadeColor(s.FocusDimStyle,CursorController.Accent(s));
        IntPtr monitor=next==IntPtr.Zero?IntPtr.Zero:Native.MonitorFromWindow(next,2);
        // A display that appeared without a display-change event (woken from sleep, plugged in late)
        // has no shade yet: build the set again so the dim follows the window there.
        if(monitor!=IntPtr.Zero&&!displays.Exists(display=>display.Monitor==monitor)&&!rebuiltFor.Equals(monitor))
        {
            rebuiltFor=monitor;Close();Build();
        }
        bool topmost=next!=IntPtr.Zero&&Topmost(next);
        target=next;
        foreach(var display in displays)
        {
            bool here=next!=IntPtr.Zero&&(s.FocusDimAllDisplays||display.Monitor==monitor);
            try{display.Show(here?next:IntPtr.Zero,topmost,alpha,color,fade);}
            catch(Exception ex){app.Store.Log(ex);}
        }
    }

    private void Stop(string reason)
    {
        PauseReason=reason;target=IntPtr.Zero;
        int fade=FocusDimPolicy.FadeMs(app.Settings,Motion.Enabled);
        foreach(var display in displays)display.Show(IntPtr.Zero,false,0,Colors.Black,fade);
        if(reason=="Off")Unhook();
    }

    private void Build()
    {
        foreach(var screen in System.Windows.Forms.Screen.AllScreens)
        {
            try{displays.Add(new FocusDimDisplay(screen.Bounds,app.Settings.FocusDimHideFromCapture));}
            catch(Exception ex){app.Store.Log(ex);}
        }
    }

    private void Close()
    {
        foreach(var display in displays){try{display.Close();}catch{}}
        displays.Clear();
    }

    // Foreground changes and minimize/restore arrive at once; the poll covers everything else.
    private void Hook()
    {
        if(eventHook!=IntPtr.Zero)return;
        eventHook=Native.SetWinEventHook(0x0003,0x0017,IntPtr.Zero,windowEvent,0,0,0);
    }

    private void Unhook()
    {
        if(eventHook==IntPtr.Zero)return;
        Native.UnhookWinEvent(eventHook);eventHook=IntPtr.Zero;
    }

    private void WindowEvent(IntPtr hook,uint type,IntPtr window,int objectId,int childId,uint thread,uint time)
    {
        if(type is 0x0003 or 0x0016 or 0x0017)QueueRefresh();
    }

    // A window that covers its whole display (a game, a video, a presentation), but not the desktop or the taskbar.
    private static bool FullscreenForeground()
    {
        IntPtr window=Native.GetForegroundWindow();
        if(window==IntPtr.Zero||!Native.GetWindowRect(window,out var rect))return false;
        if(FocusDimPolicy.Classify(ClassName(window))!=FocusTargetKind.Window)return false;
        Native.GetWindowThreadProcessId(window,out uint process);
        if(process==(uint)Environment.ProcessId)return false;
        IntPtr monitor=Native.MonitorFromWindow(window,2);
        var info=new Native.MONITORINFO{Size=Marshal.SizeOf<Native.MONITORINFO>()};
        if(!Native.GetMonitorInfo(monitor,ref info))return false;
        var screen=info.Monitor;
        return rect.Left<=screen.Left&&rect.Top<=screen.Top&&rect.Right>=screen.Right&&rect.Bottom>=screen.Bottom;
    }

    private void ConfigureHotkey()
    {
        if(app.DiagnosticMode)return;
        var s=app.Settings;
        bool conflict=HotkeyPolicy.ConflictTarget(s,"FocusDim")!=null;
        string next=s.FocusDimHotkeyEnabled+"|"+s.FocusDimHotkeyModifiers+"|"+s.FocusDimHotkeyKey+"|"+conflict;
        if(next==hotkeyConfiguration)return;
        hotkeyConfiguration=next;hotkeyError="";
        UnregisterHotkey();
        if(!s.FocusDimHotkeyEnabled)return;
        if(conflict){hotkeyError="Focus dimming shortcut conflicts with another MayBi shortcut. Choose another combination.";return;}
        try
        {
            // A message-only window is enough for WM_HOTKEY and never shows.
            hotkeySource??=new HwndSource(new HwndSourceParameters("MayBi.FocusDimShortcut"){ParentWindow=new IntPtr(-3),Width=0,Height=0});
            hotkeySource.AddHook(HotkeyMessage);
            hotkeyRegistered=Native.RegisterHotKey(hotkeySource.Handle,HotkeyId,WindowsShellHotkeyPolicy.Modifiers(s.FocusDimHotkeyModifiers)|0x4000,(uint)s.FocusDimHotkeyKey[0]);
            if(!hotkeyRegistered)hotkeyError="Focus dimming shortcut is in use by another app. Choose another combination.";
        }
        catch(Exception ex){hotkeyRegistered=false;hotkeyError="Focus dimming shortcut could not be registered.";app.Store.Log(ex);}
    }

    private IntPtr HotkeyMessage(IntPtr hwnd,int message,IntPtr wParam,IntPtr lParam,ref bool handled)
    {
        if(disposed||message!=0x0312||wParam.ToInt32()!=HotkeyId)return IntPtr.Zero;
        handled=true;
        app.Dispatcher.BeginInvoke(DispatcherPriority.Input,new Action(()=>{try{Toggle();}catch(Exception ex){app.Store.Log(ex);}}));
        return IntPtr.Zero;
    }

    private void UnregisterHotkey()
    {
        if(hotkeyRegistered&&hotkeySource!=null)Native.UnregisterHotKey(hotkeySource.Handle,HotkeyId);
        hotkeyRegistered=false;
        hotkeySource?.RemoveHook(HotkeyMessage);
    }

    public void Dispose()
    {
        if(disposed)return;
        disposed=true;
        poll.Stop();Unhook();Close();
        UnregisterHotkey();hotkeySource?.Dispose();hotkeySource=null;
        app.Updated-=Updated;
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged-=DisplaysChanged;
    }

    internal static class Native
    {
        internal delegate void WinEventDelegate(IntPtr hook,uint type,IntPtr window,int objectId,int childId,uint thread,uint time);
        [StructLayout(LayoutKind.Sequential)]internal struct POINT{internal int X,Y;}
        [StructLayout(LayoutKind.Sequential)]internal struct RECT{internal int Left,Top,Right,Bottom;}
        [StructLayout(LayoutKind.Sequential)]internal struct MONITORINFO{internal int Size;internal RECT Monitor;internal RECT Work;internal int Flags;}
        [DllImport("user32.dll")]internal static extern IntPtr SetWinEventHook(uint min,uint max,IntPtr module,WinEventDelegate callback,uint process,uint thread,uint flags);
        [DllImport("user32.dll")]internal static extern bool UnhookWinEvent(IntPtr hook);
        [DllImport("user32.dll")]internal static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")]internal static extern IntPtr GetWindow(IntPtr window,uint command);
        [DllImport("user32.dll")]internal static extern bool IsWindow(IntPtr window);
        [DllImport("user32.dll")]internal static extern bool IsWindowVisible(IntPtr window);
        [DllImport("user32.dll")]internal static extern bool IsIconic(IntPtr window);
        [DllImport("user32.dll")]internal static extern bool GetWindowRect(IntPtr window,out RECT rectangle);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]internal static extern int GetClassName(IntPtr window,StringBuilder name,int length);
        [DllImport("user32.dll")]internal static extern uint GetWindowThreadProcessId(IntPtr window,out uint process);
        [DllImport("user32.dll")]internal static extern IntPtr MonitorFromWindow(IntPtr window,uint flags);
        [DllImport("user32.dll")]internal static extern IntPtr MonitorFromPoint(POINT point,uint flags);
        [DllImport("user32.dll")]internal static extern bool GetMonitorInfo(IntPtr monitor,ref MONITORINFO info);
        [DllImport("user32.dll")]internal static extern int GetWindowLong(IntPtr window,int index);
        [DllImport("user32.dll")]internal static extern int SetWindowLong(IntPtr window,int index,int value);
        [DllImport("user32.dll")]internal static extern bool SetWindowPos(IntPtr window,IntPtr after,int x,int y,int width,int height,uint flags);
        [DllImport("user32.dll")]internal static extern bool SetLayeredWindowAttributes(IntPtr window,uint key,byte alpha,uint flags);
        [DllImport("user32.dll")]internal static extern bool SetWindowDisplayAffinity(IntPtr window,uint affinity);
        [DllImport("user32.dll",SetLastError=true)]internal static extern bool RegisterHotKey(IntPtr window,int id,uint modifiers,uint key);
        [DllImport("user32.dll")]internal static extern bool UnregisterHotKey(IntPtr window,int id);
        [DllImport("dwmapi.dll")]internal static extern int DwmGetWindowAttribute(IntPtr window,int attribute,out int value,int size);
    }
}

// One display: two shades that take turns, so a switch is a crossfade.
internal sealed class FocusDimDisplay
{
    private readonly FocusDimShade[] shades=new FocusDimShade[2];
    private readonly System.Drawing.Rectangle bounds;
    private int current;
    private IntPtr below;

    internal FocusDimDisplay(System.Drawing.Rectangle bounds,bool hideFromCapture)
    {
        this.bounds=bounds;
        center=new FocusDimController.Native.POINT{X=bounds.Left+bounds.Width/2,Y=bounds.Top+bounds.Height/2};
        for(int i=0;i<2;i++)shades[i]=new FocusDimShade(bounds,hideFromCapture);
    }

    private readonly FocusDimController.Native.POINT center;
    // Asked each time: Windows can give a display a new handle (sleep, a driver reset) without telling MayBi.
    // MONITOR_DEFAULTTONULL, so a display that is gone matches no window.
    internal IntPtr Monitor=>FocusDimController.Native.MonitorFromPoint(center,0);

    internal bool Owns(IntPtr window)=>shades[0].Handle==window||shades[1].Handle==window;

    internal void HideFromCapture(bool value){foreach(var shade in shades)shade.HideFromCapture(value);}

    // next == Zero fades this display's shade away.
    internal void Show(IntPtr next,bool topmost,byte alpha,Color color,int fade)
    {
        if(next==IntPtr.Zero)
        {
            foreach(var shade in shades)shade.FadeTo(0,fade);
            below=IntPtr.Zero;return;
        }
        var active=shades[current];
        if(below!=IntPtr.Zero&&below!=next)
        {
            // The light moves: the old shade fades out where it is, the other one fades in under the new window.
            var old=active;current^=1;active=shades[current];
            old.FadeTo(0,fade);
        }
        active.Color=color;
        active.PlaceBelow(next,topmost);
        active.FadeTo(alpha,below==next?Math.Min(fade,160):fade);
        below=next;
    }

    internal void Close(){foreach(var shade in shades)shade.Close();}
}

// A borderless, click-through window filled with one color. Windows blends it with a constant
// alpha (a layered window), so a fade is just a few alpha changes and nothing is redrawn.
internal sealed class FocusDimShade:Window
{
    private readonly System.Drawing.Rectangle bounds;
    private readonly Stopwatch clock=new();
    private bool capture,animating;
    private double from,to,duration;
    private byte alpha;

    internal FocusDimShade(System.Drawing.Rectangle bounds,bool hideFromCapture)
    {
        this.bounds=bounds;capture=hideFromCapture;
        Title="MayBi focus dimming";WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;
        Background=Brushes.Black;ShowInTaskbar=false;ShowActivated=false;Topmost=false;Focusable=false;IsHitTestVisible=false;
        WindowStartupLocation=WindowStartupLocation.Manual;Left=-32000;Top=-32000;Width=1;Height=1;
        SourceInitialized+=(_,_)=>
        {
            Handle=new WindowInteropHelper(this).Handle;
            int extended=FocusDimController.Native.GetWindowLong(Handle,-20);
            // Layered, click-through, never activated, absent from Alt+Tab.
            FocusDimController.Native.SetWindowLong(Handle,-20,extended|0x80000|0x20|0x08000000|0x80);
            FocusDimController.Native.SetLayeredWindowAttributes(Handle,0,alpha,2);
            Place();ApplyCapture();
        };
        DpiChanged+=(_,_)=>Dispatcher.BeginInvoke(new Action(Place),DispatcherPriority.Background);
    }

    internal IntPtr Handle {get;private set;}

    internal Color Color
    {
        set{if(Background is SolidColorBrush brush&&brush.Color==value)return;var fill=new SolidColorBrush(value);fill.Freeze();Background=fill;}
    }

    private void Place()
    {
        if(Handle==IntPtr.Zero)return;
        // No z-order change here: the stack position is set by PlaceBelow.
        FocusDimController.Native.SetWindowPos(Handle,IntPtr.Zero,bounds.Left,bounds.Top,bounds.Width,bounds.Height,0x0010|0x0004);
    }

    // Puts the shade right under the window that stays bright. An always-on-top window gets the
    // shade at the top of the normal windows instead, so the shade itself never becomes always-on-top.
    internal void PlaceBelow(IntPtr window,bool topmost)
    {
        if(!IsVisible)
        {
            SetAlpha(0);
            Show();Place();
        }
        if(Handle==IntPtr.Zero)return;
        // SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_NOOWNERZORDER
        FocusDimController.Native.SetWindowPos(Handle,topmost?IntPtr.Zero:window,0,0,0,0,0x0002|0x0001|0x0010|0x0200);
    }

    internal void HideFromCapture(bool value){capture=value;ApplyCapture();}
    private void ApplyCapture()
    {
        if(Handle==IntPtr.Zero)return;
        try{FocusDimController.Native.SetWindowDisplayAffinity(Handle,capture?0x11u:0u);}catch{}
    }

    private void SetAlpha(byte value)
    {
        alpha=value;
        if(Handle!=IntPtr.Zero)FocusDimController.Native.SetLayeredWindowAttributes(Handle,0,value,2);
    }

    internal void FadeTo(byte value,int milliseconds)
    {
        if(!IsVisible&&value==0)return;
        // Already on its way there: let the running fade finish instead of restarting it.
        if(animating&&Math.Abs(to-value)<1)return;
        from=alpha;to=value;duration=Math.Max(0,milliseconds);
        if(duration<=0||Math.Abs(from-to)<1){Finish();return;}
        clock.Restart();
        if(!animating){animating=true;CompositionTarget.Rendering+=Step;}
    }

    private void Step(object? sender,EventArgs e)
    {
        double t=Math.Clamp(clock.Elapsed.TotalMilliseconds/duration,0,1);
        // Ease out: the change is quick at first and settles softly.
        double eased=1-Math.Pow(1-t,3);
        SetAlpha((byte)Math.Round(from+(to-from)*eased));
        if(t>=1)Finish();
    }

    private void Finish()
    {
        if(animating){animating=false;CompositionTarget.Rendering-=Step;}
        SetAlpha((byte)Math.Round(to));
        if(alpha==0&&IsVisible)Hide();
    }

    internal new void Close()
    {
        if(animating){animating=false;CompositionTarget.Rendering-=Step;}
        try{base.Close();}catch{}
    }
}
