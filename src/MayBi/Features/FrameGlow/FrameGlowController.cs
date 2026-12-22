using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace MayBi;

// Draws the ambient glow along the top edge of the island's display, around the island and, if chosen,
// around the capsules. One transparent, click-through window sits just under the island and covers only
// the strip the light needs. The shape is rebuilt only when the island or a capsule moves; a frame only
// shifts the colors and the brightness. With nothing moving (a still preset, reduced motion, battery),
// nothing is drawn after the first frame.
internal sealed class FrameGlowController:IDisposable
{
    private readonly App app;
    private readonly OverlayWindow island;
    private readonly MayFinderWindow? finder;
    private readonly FrameGlowScene scene=new();
    private readonly AmbientEnvelope envelope=new();
    private readonly DispatcherTimer policy=new(DispatcherPriority.Background){Interval=TimeSpan.FromSeconds(1)};
    private readonly DispatcherTimer watch=new(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(250)};
    private readonly Stopwatch clock=Stopwatch.StartNew();
    private FrameGlowWindow? window;
    private FrameGlowLook look;
    private bool rendering,disposed,dirty=true,drawQueued,still,listening;
    private double lastFrame=double.NegativeInfinity,lastTopmost;
    private string shapeKey="";
    private Rect area=Rect.Empty;

    internal FrameGlowController(App app,OverlayWindow island,MayFinderWindow? finder)
    {
        this.app=app;this.island=island;this.finder=finder;
        look=Look();
        policy.Tick+=(_,_)=>CheckPolicy();
        watch.Tick+=(_,_)=>Watch();
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged+=DisplaysChanged;
        SettingsChanged();
    }

    // Why nothing is drawn right now ("" while drawing): Off, Contrast, Game, Fullscreen, Hidden or Empty.
    internal string PauseReason {get;private set;}="Off";
    // True while the glow is shown but does not move (reduced motion, battery or a still preset).
    internal bool Still=>still;
    internal bool Shown=>window?.IsVisible==true;

    private FrameGlowLook Look()=>FrameGlowLook.From(app.Settings,ThemePalette.LiveAccent(ThemeSurface.Island,app.Settings),MusicColors());
    private CoverPalette MusicColors()
    {
        if(app.Settings.FrameGlowColorSource!="Music")return default;
        try{return app.Media.Playing?app.AmbientAudio.CoverColors:default;}catch{return default;}
    }

    internal void SettingsChanged()
    {
        if(disposed)return;
        if(!app.Settings.FrameGlowEnabled){Listen(false);Stop("Off");Close();return;}
        Listen(true);
        look=Look();dirty=true;shapeKey="";
        window?.HideFromCapture(app.Settings.FrameGlowHideFromCapture);
        policy.Start();watch.Start();
        CheckPolicy();
    }

    private void Listen(bool value)
    {
        if(listening==value)return;
        listening=value;
        if(value)
        {
            island.LocationChanged+=Moved;island.SizeChanged+=Moved;island.IsVisibleChanged+=Moved;
            island.FrameGlowContourChanged+=Changed;island.FrameGlowTuckChanged+=Moved;
            foreach(var capsule in Capsules()){capsule.LocationChanged+=Moved;capsule.SizeChanged+=Moved;capsule.IsVisibleChanged+=Moved;}
            app.Updated+=Updated;
        }
        else
        {
            island.LocationChanged-=Moved;island.SizeChanged-=Moved;island.IsVisibleChanged-=Moved;
            island.FrameGlowContourChanged-=Changed;island.FrameGlowTuckChanged-=Moved;
            foreach(var capsule in Capsules()){capsule.LocationChanged-=Moved;capsule.SizeChanged-=Moved;capsule.IsVisibleChanged-=Moved;}
            app.Updated-=Updated;
        }
    }

    private IEnumerable<Window> Capsules()
    {
        if(finder==null)yield break;
        yield return finder.TrafficWindow;yield return finder.ToolsWindow;
        if(finder.Activities?.FrontWindow is Window front)yield return front;
    }

    private void Moved(object? sender,EventArgs e)=>Changed();
    private void Moved(object? sender,SizeChangedEventArgs e)=>Changed();
    private void Moved(object? sender,DependencyPropertyChangedEventArgs e)=>Changed();
    private void Changed()
    {
        if(disposed||!app.Settings.FrameGlowEnabled)return;
        dirty=true;
        if(!rendering)QueueDraw();
    }

    // A new song or a new accent: the colors fade over.
    private void Updated()
    {
        if(disposed||(app.CurrentUpdate&RuntimeChange.Media)==0)return;
        RefreshColors();
    }

    private void RefreshColors()
    {
        var next=Look();
        if(System.Linq.Enumerable.SequenceEqual(next.Colors,look.Colors))return;
        bool rebuild=next.Repeat!=look.Repeat||next.Colors.Length!=look.Colors.Length;
        look=next;
        if(rebuild){dirty=true;shapeKey="";}
        else scene.SetColors(next.Colors);
        Resume();
    }

    private void DisplaysChanged(object? sender,EventArgs e)=>app.Dispatcher.BeginInvoke(()=>{if(disposed)return;Close();shapeKey="";dirty=true;CheckPolicy();});

    private void CheckPolicy()
    {
        if(disposed)return;
        var s=app.Settings;
        string reason=!s.FrameGlowEnabled?"Off":
            Accessibility.HighContrast?"Contrast":
            s.FrameGlowPauseGames&&(app.GameForegroundPaused||app.GameBoost?.Boost.Active==true||island.GameSuppressed)?"Game":
            s.FrameGlowPauseFullscreen&&FullscreenForeground()?"Fullscreen":
            s.FrameGlowExcludedApps.Count>0&&ForcedHidePolicy.ListedApp(s.FrameGlowExcludedApps,WindowProcess.Executable(GlowNative.GetForegroundWindow()))?"App":
            !island.FrameGlowVisible?"Hidden":
            !s.FrameGlowEdge&&!s.FrameGlowIsland&&!s.FrameGlowLeftCapsule&&!s.FrameGlowRightCapsule&&!s.FrameGlowActivities?"Empty":"";
        if(reason.Length>0){Stop(reason);return;}
        bool wasPaused=PauseReason.Length>0;
        PauseReason="";
        still=!Motion.Enabled||s.FrameGlowStillOnBattery&&SystemParameters.PowerLineStatus==PowerLineStatus.Offline;
        RefreshColors();
        if(wasPaused){dirty=true;shapeKey="";}
        Resume();
    }

    private bool MusicLive=>!still&&look.Music>0&&app.Media.Playing;
    private bool Moving=>!still&&(look.Motion!=FrameGlowMotion.Still||MusicLive);

    private void Resume()
    {
        if(disposed||PauseReason.Length>0)return;
        if(Moving||scene.Blending)StartRendering();
        else{StopRendering();QueueDraw();}
    }

    private void Stop(string reason)
    {
        PauseReason=reason;
        StopRendering();envelope.Reset();
        window?.Show(false);
    }

    private void QueueDraw()
    {
        if(drawQueued||disposed)return;
        drawQueued=true;
        app.Dispatcher.BeginInvoke(DispatcherPriority.Render,new Action(()=>{drawQueued=false;if(!rendering)Draw(clock.Elapsed.TotalSeconds);}));
    }

    private void StartRendering()
    {
        if(rendering)return;
        rendering=true;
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
        int rate=app.Settings.FrameGlowFrameRate;
        // A tall window (the island opened wide) costs more to redraw, so it moves at 30 frames at most.
        if(area.Width*area.Height>700_000)rate=Math.Min(rate,30);
        if(now-lastFrame<1.0/rate*.8)return;
        Draw(now);
        if(!Moving&&!scene.Blending)StopRendering();
    }

    private void Draw(double now)
    {
        if(disposed||PauseReason.Length>0)return;
        double dt=Math.Clamp(now-lastFrame,0,.25);lastFrame=now;
        if(dirty||rendering)Rebuild();
        if(window==null||scene.Empty)return;
        double? level=null;
        if(MusicLive)
        {
            try
            {
                app.Audio.MediaPeak(app.Media.Selected?.SourceAppUserModelId,includeSpectrum:false);
                var sample=app.Audio.MediaLevel;
                envelope.Sample(sample.Muted?0:sample.Peak,dt<=0?1/30.0:dt,"Balanced",1.4);
                level=envelope.Level;
            }
            catch(Exception ex){app.Store.Log(ex);level=null;}
        }
        else envelope.Reset();
        scene.Animate(now,level,still);
        window.Show(true);
        if(now-lastTopmost>2){lastTopmost=now;window.KeepUnder(IslandHandle);}
    }

    private IntPtr IslandHandle=>new WindowInteropHelper(island).Handle;

    // Reads where the island and the capsules are now; rebuilds the shape only when that changed.
    private void Rebuild()
    {
        dirty=false;
        IntPtr handle=IslandHandle;
        if(handle==IntPtr.Zero||!island.FrameGlowVisible){window?.Show(false);return;}
        var s=app.Settings;
        var monitor=Monitor(handle,out double scale);
        if(monitor.IsEmpty)return;
        var parts=new List<(Window Window,Func<Geometry> Outline)>();
        // A lit top edge always goes around everything that hangs from it, so it never runs through a capsule,
        // also one that appears later (the activity capsule). The switches choose the outlines when the edge is off.
        bool around=s.FrameGlowEdge;
        if(around||s.FrameGlowIsland)parts.Add((island,()=>island.VisibleContour));
        if(finder!=null)
        {
            if(around||s.FrameGlowLeftCapsule)parts.Add((finder.TrafficWindow,()=>MayFinderWindow.FrameGlowContour(finder.TrafficWindow)));
            if(around||s.FrameGlowRightCapsule)parts.Add((finder.ToolsWindow,()=>MayFinderWindow.FrameGlowContour(finder.ToolsWindow)));
            if((around||s.FrameGlowActivities)&&finder.Activities?.FrontWindow is Window front)
                parts.Add((front,()=>new RectangleGeometry(new Rect(0,0,Math.Max(1,front.ActualWidth),Math.Max(1,front.ActualHeight)),13,13)));
        }
        var key=new System.Text.StringBuilder();
        key.Append(monitor).Append('|').Append(scale).Append('|').Append(island.IsTucked).Append(island.TuckOffset.ToString("0.0")).Append('|').Append(island.Contour.Bounds);
        var placed=new List<(Window Window,Rect Pixels,Func<Geometry> Outline)>();
        foreach(var (part,outline) in parts)
        {
            if(!part.IsVisible||part.Opacity<.02)continue;
            var partHandle=new WindowInteropHelper(part).Handle;
            if(partHandle==IntPtr.Zero||!GlowNative.GetWindowRect(partHandle,out var r)||r.Right<=r.Left)continue;
            var pixels=new Rect(r.Left,r.Top,r.Right-r.Left,r.Bottom-r.Top);
            placed.Add((part,pixels,outline));
            key.Append('|').Append(pixels).Append(ReferenceEquals(part,island)?0:MayFinderWindow.FrameGlowSlide(part));
        }
        string next=key.ToString();
        if(next==shapeKey&&window!=null&&!scene.Empty)return;
        shapeKey=next;
        var outlines=new List<Geometry>();
        Rect islandPixels=Rect.Empty;
        foreach(var (part,pixels,outline) in placed)
        {
            try
            {
                var dpi=VisualTreeHelper.GetDpi(part);
                var screen=FrameGlowShape.ToScreen(outline(),pixels,dpi.DpiScaleX,dpi.DpiScaleY);
                outlines.Add(screen);
                if(ReferenceEquals(part,island))islandPixels=screen.Bounds;
            }
            catch(Exception ex){app.Store.Log(ex);}
        }
        if(islandPixels.IsEmpty&&GlowNative.GetWindowRect(handle,out var own))islandPixels=new Rect(own.Left,own.Top,own.Right-own.Left,Math.Max(1,own.Bottom-own.Top));
        double centerX=islandPixels.IsEmpty?monitor.Left+monitor.Width/2:islandPixels.Left+islandPixels.Width/2;
        var region=FrameGlowShape.Build(monitor,s.FrameGlowEdge,s.FrameGlowEdgeSpan/100.0,centerX,scale,outlines);
        if(region.IsEmpty()){scene.Build(region,Rect.Empty,scale,look,0);window?.Show(false);return;}
        double spread=look.Spread*scale*1.15+6*scale;
        double bottom=Math.Min(monitor.Bottom,Math.Max(monitor.Top,region.Bounds.Bottom));
        double needed=bottom-monitor.Top+spread;
        needed=Math.Max(needed+FrameGlowScene.FieldHeight(look,scale)*.5,s.FrameGlowEdge?FrameGlowScene.FieldHeight(look,scale):0);
        double height=Math.Ceiling(Math.Clamp(needed,spread,monitor.Height));
        // Small changes reuse the window so an opening island doesn't resize it every frame.
        if(!area.IsEmpty&&area.Left==monitor.Left&&area.Top==monitor.Top&&area.Width==monitor.Width&&height<=area.Height&&height>area.Height-48*scale)height=area.Height;
        area=new Rect(monitor.Left,monitor.Top,monitor.Width,height);
        double cometY=monitor.Top+(islandPixels.IsEmpty?0:Math.Max(0,Math.Min(islandPixels.Bottom,monitor.Top+80*scale)-monitor.Top)*.55);
        // The ribbon wraps the island's drawn outline even when the island's own halo is off.
        Rect wrap=Rect.Empty;
        if(s.FrameGlowEdge&&GlowNative.GetWindowRect(handle,out var shown))
        {
            var dpi=VisualTreeHelper.GetDpi(island);
            var drawn=FrameGlowShape.ToScreen(island.VisibleContour,new Rect(shown.Left,shown.Top,1,1),dpi.DpiScaleX,dpi.DpiScaleY);
            if(!drawn.IsEmpty())wrap=drawn.Bounds;
        }
        var band=s.FrameGlowEdge?FrameGlowShape.Band(monitor,s.FrameGlowEdgeSpan/100.0,centerX,scale,wrap,outlines):null;
        scene.Build(region,area,scale,look,cometY,band);
        if(window==null)
        {
            try{window=new FrameGlowWindow(scene);window.HideFromCapture(s.FrameGlowHideFromCapture);}
            catch(Exception ex){app.Store.Log(ex);window=null;return;}
        }
        window.Place(area,handle);
        window.Redraw();
    }

    private static Rect Monitor(IntPtr handle,out double scale)
    {
        scale=1;
        IntPtr monitor=GlowNative.MonitorFromWindow(handle,2);
        var info=new GlowNative.MONITORINFO{Size=Marshal.SizeOf<GlowNative.MONITORINFO>()};
        if(!GlowNative.GetMonitorInfo(monitor,ref info))return Rect.Empty;
        if(GlowNative.GetDpiForMonitor(monitor,0,out uint x,out _)==0&&x>0)scale=x/96.0;
        var r=info.Monitor;
        return new Rect(r.Left,r.Top,r.Right-r.Left,r.Bottom-r.Top);
    }

    // Catches what sends no event (a capsule sliding away, a tuck) and keeps the glow under the island.
    private void Watch()
    {
        if(disposed||PauseReason.Length>0||rendering)return;
        dirty=true;
        QueueDraw();
    }

    // A window that covers its whole display (a game, a video, a presentation), but not the desktop or the taskbar.
    private static bool FullscreenForeground()
    {
        IntPtr window=GlowNative.GetForegroundWindow();
        if(window==IntPtr.Zero||!GlowNative.GetWindowRect(window,out var rect))return false;
        var name=new System.Text.StringBuilder(64);GlowNative.GetClassName(window,name,64);
        string type=name.ToString();
        if(type is "Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd")return false;
        GlowNative.GetWindowThreadProcessId(window,out uint process);
        if(process==(uint)Environment.ProcessId)return false;
        IntPtr monitor=GlowNative.MonitorFromWindow(window,2);
        var info=new GlowNative.MONITORINFO{Size=Marshal.SizeOf<GlowNative.MONITORINFO>()};
        if(!GlowNative.GetMonitorInfo(monitor,ref info))return false;
        var screen=info.Monitor;
        return rect.Left<=screen.Left&&rect.Top<=screen.Top&&rect.Right>=screen.Right&&rect.Bottom>=screen.Bottom;
    }

    private void Close()
    {
        StopRendering();
        try{window?.Close();}catch{}
        window=null;area=Rect.Empty;shapeKey="";
    }

    public void Dispose()
    {
        if(disposed)return;
        Listen(false);Close();disposed=true;policy.Stop();watch.Stop();
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged-=DisplaysChanged;
    }
}

// The transparent window the glow lives in. It never takes clicks or focus and stays just under the island.
internal sealed class FrameGlowWindow:Window
{
    private readonly FrameGlowSurface surface;
    private IntPtr handle;
    private bool capture;
    private Rect area=Rect.Empty;
    private IntPtr under;

    internal FrameGlowWindow(FrameGlowScene scene)
    {
        Title="MayBi frame glow";WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;AllowsTransparency=true;
        Background=Brushes.Transparent;ShowInTaskbar=false;ShowActivated=false;Topmost=true;Focusable=false;IsHitTestVisible=false;
        WindowStartupLocation=WindowStartupLocation.Manual;Left=-32000;Top=-32000;Width=1;Height=1;
        surface=new FrameGlowSurface(scene);Content=surface;
        SourceInitialized+=(_,_)=>
        {
            handle=new WindowInteropHelper(this).Handle;
            int extended=GlowNative.GetWindowLong(handle,-20);
            // Click-through, layered, never activated, absent from Alt+Tab.
            GlowNative.SetWindowLong(handle,-20,extended|0x20|0x80000|0x08000000|0x80);
            Apply();ApplyCapture();
        };
        DpiChanged+=(_,_)=>Dispatcher.BeginInvoke(new Action(()=>{Apply();surface.InvalidateVisual();}),DispatcherPriority.Background);
    }

    internal void Place(Rect pixels,IntPtr island)
    {
        bool moved=pixels!=area;
        area=pixels;under=island;surface.Origin=pixels.TopLeft;
        if(moved)Apply();
    }

    private void Apply()
    {
        if(handle==IntPtr.Zero||area.IsEmpty)return;
        GlowNative.SetWindowPos(handle,under!=IntPtr.Zero?under:new IntPtr(-1),(int)area.Left,(int)area.Top,(int)Math.Ceiling(area.Width),(int)Math.Ceiling(area.Height),0x0010);
    }

    // Right under the island, so the island always stays on top of its own light.
    internal void KeepUnder(IntPtr island)
    {
        under=island;
        if(handle==IntPtr.Zero||!IsVisible)return;
        GlowNative.SetWindowPos(handle,island!=IntPtr.Zero?island:new IntPtr(-1),0,0,0,0,0x0001|0x0002|0x0010);
    }

    internal void HideFromCapture(bool value){capture=value;ApplyCapture();}
    private void ApplyCapture()
    {
        if(handle==IntPtr.Zero)return;
        try{GlowNative.SetWindowDisplayAffinity(handle,capture?0x11u:0u);}catch{}
    }

    internal void Show(bool value)
    {
        if(value){if(!IsVisible){Show();Apply();KeepUnder(under);}}
        else if(IsVisible)Hide();
    }

    internal void Redraw()=>surface.InvalidateVisual();
}

internal sealed class FrameGlowSurface:FrameworkElement
{
    private readonly FrameGlowScene scene;
    internal Point Origin {get;set;}

    internal FrameGlowSurface(FrameGlowScene scene)
    {
        this.scene=scene;
        IsHitTestVisible=false;Focusable=false;
    }

    protected override void OnRender(DrawingContext dc)
    {
        if(scene.Empty)return;
        var dpi=VisualTreeHelper.GetDpi(this);
        var matrix=Matrix.Identity;matrix.Translate(-Origin.X,-Origin.Y);matrix.Scale(1/dpi.DpiScaleX,1/dpi.DpiScaleY);
        dc.PushTransform(new MatrixTransform(matrix));
        dc.DrawDrawing(scene.Drawing);
        dc.Pop();
    }
}

internal static class GlowNative
{
    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]internal struct RECT{internal int Left,Top,Right,Bottom;}
    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]internal struct MONITORINFO{internal int Size;internal RECT Monitor;internal RECT Work;internal int Flags;}
    [System.Runtime.InteropServices.DllImport("user32.dll")]internal static extern IntPtr MonitorFromWindow(IntPtr window,uint flags);
    [System.Runtime.InteropServices.DllImport("user32.dll")]internal static extern bool GetMonitorInfo(IntPtr monitor,ref MONITORINFO info);
    [System.Runtime.InteropServices.DllImport("shcore.dll")]internal static extern int GetDpiForMonitor(IntPtr monitor,int type,out uint x,out uint y);
    [System.Runtime.InteropServices.DllImport("user32.dll")]internal static extern IntPtr GetForegroundWindow();
    [System.Runtime.InteropServices.DllImport("user32.dll")]internal static extern bool GetWindowRect(IntPtr window,out RECT rectangle);
    [System.Runtime.InteropServices.DllImport("user32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode)]internal static extern int GetClassName(IntPtr window,System.Text.StringBuilder name,int length);
    [System.Runtime.InteropServices.DllImport("user32.dll")]internal static extern uint GetWindowThreadProcessId(IntPtr window,out uint process);
    [System.Runtime.InteropServices.DllImport("user32.dll")]internal static extern int GetWindowLong(IntPtr window,int index);
    [System.Runtime.InteropServices.DllImport("user32.dll")]internal static extern int SetWindowLong(IntPtr window,int index,int value);
    [System.Runtime.InteropServices.DllImport("user32.dll")]internal static extern bool SetWindowPos(IntPtr window,IntPtr after,int x,int y,int width,int height,uint flags);
    [System.Runtime.InteropServices.DllImport("user32.dll")]internal static extern bool SetWindowDisplayAffinity(IntPtr window,uint affinity);
}
