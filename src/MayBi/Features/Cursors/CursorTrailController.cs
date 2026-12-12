using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace MayBi;

// Draws the cursor trail over every display. The pointer itself is never touched and no mouse hook
// is installed, so the trail can't slow the pointer down: the position is read on MayBi's own clock.
// While the pointer moves, frames follow the display's refresh (capped by the chosen smoothness);
// once the trail has faded the drawing stops and a cheap 25 ms check waits for the next move.
// Each display gets one transparent, click-through window that is drawn only where the trail is.
internal sealed class CursorTrailController:IDisposable
{
    private readonly App app;
    private readonly CursorTrailEngine engine;
    private readonly List<CursorTrailWindow> windows=new();
    private readonly DispatcherTimer idle=new(DispatcherPriority.Input){Interval=TimeSpan.FromMilliseconds(25)};
    private readonly DispatcherTimer policy=new(DispatcherPriority.Background){Interval=TimeSpan.FromSeconds(1)};
    private readonly Stopwatch clock=Stopwatch.StartNew();
    private bool rendering,disposed,leftDown,rightDown,hidden=true;
    private double lastFrame=double.NegativeInfinity,lastTopmost;
    private Native.POINT lastPointer;

    internal CursorTrailController(App app)
    {
        this.app=app;
        engine=new CursorTrailEngine(Look());
        idle.Tick+=(_,_)=>Poll();
        policy.Tick+=(_,_)=>CheckPolicy();
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged+=DisplaysChanged;
        SettingsChanged();
    }

    // Why nothing is drawn right now ("" while drawing): Off, Contrast, Motion, Game, Fullscreen or Battery.
    internal string PauseReason {get;private set;}="Off";
    internal int WindowCount=>windows.Count;

    private CursorTrailLook Look()=>CursorTrailLook.From(app.Settings,CursorController.Accent(app.Settings));

    internal void SettingsChanged()
    {
        if(disposed)return;
        if(!app.Settings.CursorTrailEnabled){Stop("Off");Close();return;}
        engine.Look=Look();
        foreach(var window in windows)window.HideFromCapture(app.Settings.CursorTrailHideFromCapture);
        policy.Start();
        CheckPolicy();
    }

    private void DisplaysChanged(object? sender,EventArgs e)=>app.Dispatcher.BeginInvoke(()=>
    {
        if(disposed||windows.Count==0)return;
        Close();engine.Clear();SettingsChanged();
    });

    private void Build()
    {
        foreach(var screen in System.Windows.Forms.Screen.AllScreens)
        {
            try{var window=new CursorTrailWindow(screen.Bounds,engine);window.HideFromCapture(app.Settings.CursorTrailHideFromCapture);windows.Add(window);}
            catch(Exception ex){app.Store.Log(ex);}
        }
    }

    private void CheckPolicy()
    {
        if(disposed)return;
        var settings=app.Settings;
        string reason=!settings.CursorTrailEnabled?"Off":
            Accessibility.HighContrast?"Contrast":
            !Motion.Enabled?"Motion":
            settings.CursorTrailPauseGames&&(app.GameForegroundPaused||settings.GameBoostEnabled||app.GameBoost?.Boost.Active==true)?"Game":
            settings.CursorTrailPauseFullscreen&&FullscreenForeground()?"Fullscreen":
            settings.CursorTrailPauseBattery&&SystemParameters.PowerLineStatus==PowerLineStatus.Offline?"Battery":"";
        if(reason.Length>0){Stop(reason);return;}
        PauseReason="";
        if(windows.Count==0)Build();
        foreach(var window in windows)window.Show(true);
        if(!rendering)idle.Start();
    }

    private void Stop(string reason)
    {
        PauseReason=reason;
        idle.Stop();StopRendering();
        engine.Clear();hidden=true;
        foreach(var window in windows)window.Show(false);
    }

    // Reads the pointer and buttons; returns false when the pointer is hidden (games, video, typing).
    private bool Read(double now)
    {
        var info=new Native.CURSORINFO{Size=Marshal.SizeOf<Native.CURSORINFO>()};
        bool visible=Native.GetCursorInfo(ref info)&&(info.Flags&1)!=0;
        if(!visible){if(!hidden)engine.Lift();hidden=true;return false;}
        var pointer=info.Position;
        double scale=Scale(pointer);
        if(hidden||pointer.X!=lastPointer.X||pointer.Y!=lastPointer.Y)
        {
            if(hidden)engine.Lift();
            engine.Move(new Point(pointer.X,pointer.Y),now,scale);
            hidden=false;lastPointer=pointer;
        }
        bool swapped=Native.GetSystemMetrics(23)!=0;
        bool left=(Native.GetAsyncKeyState(0x01)&0x8000)!=0,right=(Native.GetAsyncKeyState(0x02)&0x8000)!=0;
        if(left&&!leftDown)engine.Click(new Point(pointer.X,pointer.Y),now,scale,swapped);
        if(right&&!rightDown)engine.Click(new Point(pointer.X,pointer.Y),now,scale,!swapped);
        leftDown=left;rightDown=right;
        return true;
    }

    private void Poll()
    {
        if(disposed||PauseReason.Length>0)return;
        double now=clock.Elapsed.TotalSeconds;
        var before=lastPointer;bool wasHidden=hidden;
        Read(now);
        if(engine.Active&&(wasHidden!=hidden||before.X!=lastPointer.X||before.Y!=lastPointer.Y||engine.WaveCount>0))StartRendering();
    }

    private void StartRendering()
    {
        if(rendering)return;
        rendering=true;idle.Stop();
        CompositionTarget.Rendering+=Frame;
    }

    private void StopRendering()
    {
        if(!rendering)return;
        rendering=false;
        CompositionTarget.Rendering-=Frame;
    }

    private void Frame(object? sender,EventArgs e)
    {
        if(disposed)return;
        double now=clock.Elapsed.TotalSeconds;
        // Slightly early is fine: a 60 fps cap must not skip every other frame of a 60 Hz display.
        if(now-lastFrame<1.0/app.Settings.CursorTrailFrameRate*.8)return;
        lastFrame=now;
        Read(now);
        engine.Step(now);
        var bounds=engine.Bounds();
        foreach(var window in windows)window.Draw(bounds,now);
        if(now-lastTopmost>2){lastTopmost=now;foreach(var window in windows)window.KeepOnTop();}
        if(!engine.Active){StopRendering();if(PauseReason.Length==0)idle.Start();}
    }

    private readonly Dictionary<IntPtr,double> scales=new();
    private double Scale(Native.POINT pointer)
    {
        IntPtr monitor=Native.MonitorFromPoint(pointer,2);
        if(scales.TryGetValue(monitor,out double scale))return scale;
        scale=Native.GetDpiForMonitor(monitor,0,out uint x,out _)==0&&x>0?x/96.0:1;
        if(scales.Count>16)scales.Clear();
        scales[monitor]=scale;
        return scale;
    }

    // A window that covers its whole display (a game, a video, a presentation), but not the desktop or the taskbar.
    private bool FullscreenForeground()
    {
        IntPtr window=Native.GetForegroundWindow();
        if(window==IntPtr.Zero||!Native.GetWindowRect(window,out var rect))return false;
        var name=new System.Text.StringBuilder(64);Native.GetClassName(window,name,64);
        string type=name.ToString();
        if(type is "Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd")return false;
        Native.GetWindowThreadProcessId(window,out uint process);
        if(process==(uint)Environment.ProcessId)return false;
        IntPtr monitor=Native.MonitorFromWindow(window,2);
        var info=new Native.MONITORINFO{Size=Marshal.SizeOf<Native.MONITORINFO>()};
        if(!Native.GetMonitorInfo(monitor,ref info))return false;
        var screen=info.Monitor;
        return rect.Left<=screen.Left&&rect.Top<=screen.Top&&rect.Right>=screen.Right&&rect.Bottom>=screen.Bottom;
    }

    private void Close()
    {
        StopRendering();idle.Stop();
        foreach(var window in windows){try{window.Close();}catch{}}
        windows.Clear();scales.Clear();
    }

    public void Dispose()
    {
        if(disposed)return;
        Close();disposed=true;policy.Stop();
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged-=DisplaysChanged;
    }

    internal static class Native
    {
        [StructLayout(LayoutKind.Sequential)]internal struct POINT{internal int X,Y;}
        [StructLayout(LayoutKind.Sequential)]internal struct RECT{internal int Left,Top,Right,Bottom;}
        [StructLayout(LayoutKind.Sequential)]internal struct CURSORINFO{internal int Size;internal int Flags;internal IntPtr Cursor;internal POINT Position;}
        [StructLayout(LayoutKind.Sequential)]internal struct MONITORINFO{internal int Size;internal RECT Monitor;internal RECT Work;internal int Flags;}
        [DllImport("user32.dll")]internal static extern bool GetCursorInfo(ref CURSORINFO info);
        [DllImport("user32.dll")]internal static extern short GetAsyncKeyState(int key);
        [DllImport("user32.dll")]internal static extern int GetSystemMetrics(int index);
        [DllImport("user32.dll")]internal static extern IntPtr MonitorFromPoint(POINT point,uint flags);
        [DllImport("user32.dll")]internal static extern IntPtr MonitorFromWindow(IntPtr window,uint flags);
        [DllImport("user32.dll")]internal static extern bool GetMonitorInfo(IntPtr monitor,ref MONITORINFO info);
        [DllImport("shcore.dll")]internal static extern int GetDpiForMonitor(IntPtr monitor,int type,out uint x,out uint y);
        [DllImport("user32.dll")]internal static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")]internal static extern bool GetWindowRect(IntPtr window,out RECT rectangle);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]internal static extern int GetClassName(IntPtr window,System.Text.StringBuilder name,int length);
        [DllImport("user32.dll")]internal static extern uint GetWindowThreadProcessId(IntPtr window,out uint process);
        [DllImport("user32.dll")]internal static extern int GetWindowLong(IntPtr window,int index);
        [DllImport("user32.dll")]internal static extern int SetWindowLong(IntPtr window,int index,int value);
        [DllImport("user32.dll")]internal static extern bool SetWindowPos(IntPtr window,IntPtr after,int x,int y,int width,int height,uint flags);
        [DllImport("user32.dll")]internal static extern bool SetWindowDisplayAffinity(IntPtr window,uint affinity);
    }
}

// A transparent window over one display. It only draws the part of the trail that is on its display,
// and shifts and scales the trail from screen pixels to its own DPI.
internal sealed class CursorTrailWindow:Window
{
    private readonly System.Drawing.Rectangle bounds;
    private readonly CursorTrailSurface surface;
    private IntPtr handle;
    private bool capture;

    internal CursorTrailWindow(System.Drawing.Rectangle bounds,CursorTrailEngine engine)
    {
        this.bounds=bounds;
        Title="MayBi cursor trail";WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;AllowsTransparency=true;
        Background=Brushes.Transparent;ShowInTaskbar=false;ShowActivated=false;Topmost=true;Focusable=false;IsHitTestVisible=false;
        WindowStartupLocation=WindowStartupLocation.Manual;Left=-32000;Top=-32000;Width=1;Height=1;
        surface=new CursorTrailSurface(engine,bounds.Left,bounds.Top);Content=surface;
        SourceInitialized+=(_,_)=>
        {
            handle=new WindowInteropHelper(this).Handle;
            int extended=CursorTrailController.Native.GetWindowLong(handle,-20);
            // Click-through, layered, never activated, absent from Alt+Tab.
            CursorTrailController.Native.SetWindowLong(handle,-20,extended|0x20|0x80000|0x08000000|0x80);
            Place();
            ApplyCapture();
        };
        DpiChanged+=(_,_)=>Dispatcher.BeginInvoke(new Action(Place),DispatcherPriority.Background);
    }

    private void Place()
    {
        if(handle==IntPtr.Zero)return;
        CursorTrailController.Native.SetWindowPos(handle,new IntPtr(-1),bounds.Left,bounds.Top,bounds.Width,bounds.Height,0x0010);
    }

    internal void KeepOnTop()
    {
        if(handle==IntPtr.Zero||!IsVisible)return;
        CursorTrailController.Native.SetWindowPos(handle,new IntPtr(-1),0,0,0,0,0x0001|0x0002|0x0010);
    }

    // Leaves the trail out of screenshots, recordings and screen sharing (Windows 10 2004 and later).
    internal void HideFromCapture(bool value){capture=value;ApplyCapture();}
    private void ApplyCapture()
    {
        if(handle==IntPtr.Zero)return;
        try{CursorTrailController.Native.SetWindowDisplayAffinity(handle,capture?0x11u:0u);}catch{}
    }

    internal void Show(bool value)
    {
        if(value){if(!IsVisible){Show();Place();}}
        else{surface.Clear();if(IsVisible)Hide();}
    }

    internal void Draw(Rect trail,double now)
    {
        var screen=new Rect(bounds.Left,bounds.Top,bounds.Width,bounds.Height);
        bool here=!trail.IsEmpty&&trail.IntersectsWith(screen);
        surface.Draw(here,now);
    }
}

internal sealed class CursorTrailSurface:FrameworkElement
{
    private readonly CursorTrailEngine engine;
    private readonly double left,top;
    private bool drawn,wanted;
    private double now;

    internal CursorTrailSurface(CursorTrailEngine engine,double left,double top)
    {
        this.engine=engine;this.left=left;this.top=top;
        IsHitTestVisible=false;Focusable=false;
        RenderOptions.SetEdgeMode(this,EdgeMode.Unspecified);
    }

    internal void Draw(bool here,double time)
    {
        // A display the trail never touched stays untouched; one it just left is cleared once.
        if(!here&&!drawn)return;
        wanted=here;now=time;InvalidateVisual();
    }

    internal void Clear(){if(!drawn)return;wanted=false;InvalidateVisual();}

    protected override void OnRender(DrawingContext dc)
    {
        drawn=wanted;
        if(!wanted)return;
        var dpi=VisualTreeHelper.GetDpi(this);
        var matrix=Matrix.Identity;matrix.Translate(-left,-top);matrix.Scale(1/dpi.DpiScaleX,1/dpi.DpiScaleY);
        dc.PushTransform(new MatrixTransform(matrix));
        engine.Render(dc,now);
        dc.Pop();
    }
}
