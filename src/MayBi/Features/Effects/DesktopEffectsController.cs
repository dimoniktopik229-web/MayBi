using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace MayBi;

// One click-through window per display, kept just above the desktop and below every app window.
// Explorer's windows are only read, never changed. A display hides its effect while a window
// fills it, and every display hides on battery or during games when those switches are on.
internal sealed class DesktopEffectsController:IDisposable
{
    private readonly App app;
    private readonly IWallpaperDesktop desktop;
    private readonly Dictionary<string,DesktopEffectsWindow> windows=new(StringComparer.OrdinalIgnoreCase);
    private readonly DispatcherTimer timer=new(DispatcherPriority.Background){Interval=TimeSpan.FromSeconds(1.5)};
    private IReadOnlyList<WallpaperMonitor> monitors=[];
    private bool disposed;
    // Snow and rain on the tops of windows and the dock; only while that switch is on.
    internal DesktopSettle? Settle {get;private set;}

    internal DesktopEffectsController(App app,IWallpaperDesktop? desktop=null)
    {
        this.app=app;this.desktop=desktop??new WallpaperDesktop();
        timer.Tick+=(_,_)=>Tick();
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged+=DisplaysChanged;
        SystemParameters.StaticPropertyChanged+=ContrastChanged;
        SettingsChanged();
    }

    internal string PauseReason {get;private set;}="";
    internal int WindowCount=>windows.Count;
    internal IReadOnlyCollection<DesktopEffectsWindow> Windows=>windows.Values;
    internal void Refresh()=>Tick();

    // What is drawn now: the chosen effect, or the one the season or the weather picks.
    internal string Kind {get;private set;}="None";

    internal void SettingsChanged()
    {
        if(disposed)return;
        if(app.Settings.DesktopEffect=="None"||Accessibility.HighContrast){Close();Kind="None";PauseReason="Off";return;}
        timer.Start();Tick();
    }

    private DesktopEffectLayer.Look Look()=>DesktopEffectLayer.Look.From(app.Settings) with {Kind=Kind};

    private void DisplaysChanged(object? sender,EventArgs e)=>app.Dispatcher.BeginInvoke(()=>{if(disposed||windows.Count==0)return;Close();SettingsChanged();});

    // In high contrast nothing is left running that could notice its end.
    private void ContrastChanged(object? sender,System.ComponentModel.PropertyChangedEventArgs e)
    {if(e.PropertyName==nameof(SystemParameters.HighContrast))app.Dispatcher.BeginInvoke(SettingsChanged);}

    private void Build()
    {
        try{monitors=desktop.Monitors();}
        catch(Exception ex){app.Store.Log(ex);monitors=[];}
        // When the desktop API is unavailable, the screens Windows Forms reports are good enough.
        if(monitors.Count==0)
            monitors=System.Windows.Forms.Screen.AllScreens.Select((screen,index)=>new WallpaperMonitor(screen.DeviceName,screen.DeviceName,index,screen.Bounds,screen.Primary)).ToList();
        var look=Look();
        foreach(var monitor in monitors)
        {
            try{var window=new DesktopEffectsWindow(monitor.Bounds,look);windows[monitor.Id]=window;}
            catch(Exception ex){app.Store.Log(ex);}
        }
    }

    private void Tick()
    {
        if(disposed)return;
        var settings=app.Settings;
        if(settings.DesktopEffect=="None"||Accessibility.HighContrast){Close();return;}
        // Seasons and weather can change the effect while MayBi runs; an empty moment closes the windows.
        Kind=DesktopEffectPolicy.Resolve(settings,DateTimeOffset.UtcNow,DateTime.Now,app.Weather?.Saved(settings));
        if(!DesktopEffectLayer.Draws(Kind)){foreach(var window in windows.Values){try{window.Close();}catch{}}windows.Clear();StopSettle();PauseReason="Nothing to show";return;}
        if(windows.Count==0)Build();
        var look=Look();
        foreach(var window in windows.Values)window.Layer.Configure(look);
        string reason=!Motion.Enabled?"Motion":
            settings.DesktopEffectPauseBattery&&desktop.OnBattery?"Battery":
            settings.DesktopEffectPauseGames&&(app.GameForegroundPaused||app.GameBoost?.Boost.Active==true)?"Game":"";
        IReadOnlyDictionary<string,WallpaperCoverage> covered=new Dictionary<string,WallpaperCoverage>();
        if(reason.Length==0&&settings.DesktopEffectPauseCovered)
        {
            try{covered=desktop.CoverageForDisplays(monitors,settings.DesktopEffectPauseFullscreen,settings.DesktopEffectPauseMaximized);}
            catch(Exception ex){app.Store.Log(ex);}
        }
        PauseReason=reason;
        foreach(var (id,window) in windows)
        {
            bool show=reason.Length==0&&!(covered.TryGetValue(id,out var coverage)&&coverage.Covered);
            window.SetRunning(show);
        }
        if(!settings.DesktopEffectSettle||Kind is not ("Snow" or "Rain")){StopSettle();return;}
        var shown=monitors.Where(monitor=>windows.TryGetValue(monitor.Id,out var window)&&window.Running).Select(monitor=>new Rect(monitor.Bounds.X,monitor.Bounds.Y,monitor.Bounds.Width,monitor.Bounds.Height)).ToList();
        if(shown.Count==0)StopSettle();
        else (Settle??=new DesktopSettle(app)).Show(Kind=="Rain",settings.DesktopEffectIntensity/50.0,shown);
    }

    private void StopSettle(){Settle?.Dispose();Settle=null;}

    private void Close()
    {
        timer.Stop();StopSettle();
        foreach(var window in windows.Values){try{window.Close();}catch{}}
        windows.Clear();
    }

    public void Dispose()
    {
        if(disposed)return;disposed=true;
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged-=DisplaysChanged;
        SystemParameters.StaticPropertyChanged-=ContrastChanged;
        Close();
    }
}

internal sealed class DesktopEffectsWindow:Window
{
    internal DesktopEffectLayer Layer {get;}
    private readonly System.Drawing.Rectangle bounds;
    private IntPtr handle;
    private bool running;

    internal DesktopEffectsWindow(System.Drawing.Rectangle bounds,DesktopEffectLayer.Look look)
    {
        this.bounds=bounds;
        Title="MayBi desktop effects";WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;AllowsTransparency=true;
        Background=Brushes.Transparent;ShowInTaskbar=false;ShowActivated=false;Topmost=false;Focusable=false;IsHitTestVisible=false;
        WindowStartupLocation=WindowStartupLocation.Manual;Left=-32000;Top=-32000;Width=1;Height=1;
        Layer=new DesktopEffectLayer(look);Content=Layer;
        SourceInitialized+=(_,_)=>
        {
            handle=new WindowInteropHelper(this).Handle;
            // Click-through, never activated, absent from Alt+Tab and from MayBi's own window lists.
            int extended=Native.GetWindowLong(handle,ExStyle);
            Native.SetWindowLong(handle,ExStyle,extended|0x20|0x80000|0x08000000|0x80);
            Native.SetWindowPos(handle,IntPtr.Zero,bounds.Left,bounds.Top,bounds.Width,bounds.Height,0x0010|0x0004);
        };
    }

    internal bool Running=>running;
    internal IntPtr Handle=>handle;
    internal static IntPtr DesktopIconsHost()=>DesktopHost();
    internal static IntPtr WindowAbove(IntPtr window)=>Native.GetWindow(window,3);

    internal void SetRunning(bool value)
    {
        if(value)
        {
            if(!IsVisible)Show();
            KeepAboveDesktop();
            if(!running){running=true;Layer.Visibility=Visibility.Visible;Layer.Resume();}
        }
        else if(running||IsVisible)
        {
            running=false;Layer.Pause();Layer.Visibility=Visibility.Hidden;
            if(IsVisible)Hide();
        }
    }

    // Right above the window that holds the desktop icons: under every app, over the wallpaper.
    private void KeepAboveDesktop()
    {
        if(handle==IntPtr.Zero)return;
        // A display that changed scale can leave the window at the size Windows suggested; put it back.
        if(Native.GetWindowRect(handle,out var rect)&&(rect.Left!=bounds.Left||rect.Top!=bounds.Top||rect.Right!=bounds.Right||rect.Bottom!=bounds.Bottom))
            Native.SetWindowPos(handle,IntPtr.Zero,bounds.Left,bounds.Top,bounds.Width,bounds.Height,0x0010|0x0004);
        IntPtr host=DesktopHost();if(host==IntPtr.Zero)return;
        IntPtr above=Native.GetWindow(host,3);
        if(above==handle)return;
        // Placing a window after another puts it right below that one.
        Native.SetWindowPos(handle,above==IntPtr.Zero?IntPtr.Zero:above,0,0,0,0,0x0001|0x0002|0x0010);
    }

    private static IntPtr DesktopHost()
    {
        IntPtr progman=Native.FindWindow("Progman",null);
        if(progman!=IntPtr.Zero&&Native.FindWindowEx(progman,IntPtr.Zero,"SHELLDLL_DefView",null)!=IntPtr.Zero)return progman;
        IntPtr found=IntPtr.Zero;
        Native.EnumWindows((window,_)=>
        {
            if(Native.FindWindowEx(window,IntPtr.Zero,"SHELLDLL_DefView",null)==IntPtr.Zero)return true;
            found=window;return false;
        },IntPtr.Zero);
        return found!=IntPtr.Zero?found:progman;
    }

    private const int ExStyle=-20;
    private static class Native
    {
        internal delegate bool EnumProc(IntPtr window,IntPtr argument);
        [StructLayout(LayoutKind.Sequential)]internal struct RECT{internal int Left,Top,Right,Bottom;}
        [DllImport("user32.dll")]internal static extern bool GetWindowRect(IntPtr window,out RECT rectangle);
        [DllImport("user32.dll")]internal static extern int GetWindowLong(IntPtr window,int index);
        [DllImport("user32.dll")]internal static extern int SetWindowLong(IntPtr window,int index,int value);
        [DllImport("user32.dll")]internal static extern bool SetWindowPos(IntPtr window,IntPtr after,int x,int y,int width,int height,uint flags);
        [DllImport("user32.dll")]internal static extern IntPtr GetWindow(IntPtr window,uint command);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]internal static extern IntPtr FindWindow(string name,string? title);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]internal static extern IntPtr FindWindowEx(IntPtr parent,IntPtr after,string name,string? title);
        [DllImport("user32.dll")]internal static extern bool EnumWindows(EnumProc callback,IntPtr argument);
    }
}
