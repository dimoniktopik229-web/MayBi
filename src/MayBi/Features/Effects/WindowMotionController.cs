using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

namespace MayBi;

// Soft windows on the desktop. Windows tells MayBi when a window drag starts and ends (an
// out-of-process event hook: nothing is loaded into other apps and the hook can't slow input down).
// While a window is dragged, MayBi reads its position once a frame to learn how fast it moves.
// When it is let go, the engine works out a short motion and MayBi moves the window itself with
// asynchronous SetWindowPos calls, so a busy or frozen app can never stall MayBi.
// The motion stops at once when anything else moves or resizes the window, when you grab it
// again, or when Windows snaps or maximizes it. Resizes, maximized and full-screen windows,
// MayBi's own windows and the desktop shell are left alone.
internal sealed class WindowMotionController:IDisposable
{
    private const uint MoveSizeStart=0x000A,MoveSizeEnd=0x000B,OutOfContext=0x0000,SkipOwnProcess=0x0002;
    private const uint NoSize=0x0001,NoZOrder=0x0004,NoActivate=0x0010,NoOwnerZOrder=0x0200,AsyncWindowPos=0x4000;
    private readonly App app;
    private readonly WinEventProc callback;
    private readonly Stopwatch clock=Stopwatch.StartNew();
    private readonly DispatcherTimer policy=new(DispatcherPriority.Background){Interval=TimeSpan.FromSeconds(2)};
    private IntPtr hook;
    private bool rendering,disposed;
    private double lastFrame;

    // The drag being watched.
    private IntPtr dragged;
    private Native.RECT dragStart;
    private readonly List<(double Time,int X,int Y)> samples=new();
    private double lastChange,dragBegan;

    // The window being moved.
    private IntPtr moving;
    private WindowMotionEngine? engine;
    private int baseX,baseY,width,height,lastX,lastY,previousX,previousY,stalled;
    private (IntPtr Window,Native.RECT Rect,Vector Velocity,Vector Travel,double At)? pending;

    internal WindowMotionController(App app)
    {
        this.app=app;
        callback=OnWinEvent;
        policy.Tick+=(_,_)=>RefreshPause();
        SettingsChanged();
    }

    // Why windows don't move right now ("" while active): Off, Contrast, Motion, Game, Fullscreen or Battery.
    internal string PauseReason {get;private set;}="Off";
    // Why the last dragged window was left alone ("" when it moved): Administrator.
    internal string SkipReason {get;private set;}="";
    private bool rightsNoticeShown;
    internal bool Animating=>engine!=null;

    internal void SettingsChanged()
    {
        if(disposed)return;
        if(app.Settings.WindowMotionEnabled)
        {
            if(hook==IntPtr.Zero)
            {
                hook=Native.SetWinEventHook(MoveSizeStart,MoveSizeEnd,IntPtr.Zero,callback,0,0,OutOfContext|SkipOwnProcess);
                if(hook==IntPtr.Zero)app.Store.Log(new InvalidOperationException("Soft windows could not watch window drags."));
            }
            policy.Start();
        }
        else
        {
            Unhook();policy.Stop();
            CancelDrag();Settle();
        }
        RefreshPause();
    }

    private string Reason()
    {
        var settings=app.Settings;
        return !settings.WindowMotionEnabled?"Off":
            Accessibility.HighContrast?"Contrast":
            !Motion.Enabled?"Motion":
            Sign(settings,VisibilityCoordinator.For(app).Current is {Eligible:true,Game:true}||app.GameBoost?.Boost.Active==true,
                FullscreenForeground.Now(),settings.VideoModeEnabled||app.GameBoost?.HoldsMayBiStill==true) is {Length:>0} sign?sign:
            settings.WindowMotionPauseBattery&&SystemParameters.PowerLineStatus==PowerLineStatus.Offline?"Battery":"";
    }

    // Each switch answers to its own sign: a game, also in a window, and a program on the whole screen, also a film.
    // "still" is the person's wish that MayBi keeps quiet (video mode, a game boost); either switch follows it.
    internal static string Sign(Settings settings,bool game,bool fullscreen,bool still)=>
        settings.WindowMotionPauseGames&&(game||still)?"Game":settings.WindowMotionPauseFullscreen&&(fullscreen||still)?"Fullscreen":"";

    private void RefreshPause()
    {
        if(disposed)return;
        PauseReason=Reason();
        if(PauseReason.Length>0){CancelDrag();Settle();}
    }

    private void OnWinEvent(IntPtr winEventHook,uint eventType,IntPtr window,int objectId,int childId,uint thread,uint time)
    {
        if(disposed||objectId!=0||childId!=0||window==IntPtr.Zero)return;
        try
        {
            if(eventType==MoveSizeStart)DragStarted(window);
            else if(eventType==MoveSizeEnd&&window==dragged)DragEnded(window);
        }
        catch(Exception ex){app.Store.Log(ex);CancelDrag();Stop();}
    }

    private void DragStarted(IntPtr window)
    {
        // Grabbing a moving window again hands it straight back to the pointer.
        if(window==moving)Stop();
        if(pending?.Window==window)pending=null;
        CancelDrag();
        PauseReason=Reason();
        if(PauseReason.Length>0||!Eligible(window)||!Native.GetWindowRect(window,out var rect))return;
        // Windows does not let a normal-rights app move an administrator window. Say so once, instead of failing quietly.
        if(!AdminWindowAccess.Reaches(window)){SkipReason="Administrator";ExplainRights();return;}
        SkipReason="";
        dragged=window;dragStart=rect;
        double now=clock.Elapsed.TotalSeconds;
        samples.Clear();samples.Add((now,rect.Left,rect.Top));lastChange=dragBegan=now;
        StartRendering();
    }

    private void DragEnded(IntPtr window)
    {
        double now=clock.Elapsed.TotalSeconds;
        Sample(now);
        var start=dragStart;
        dragged=IntPtr.Zero;
        if(!Native.GetWindowRect(window,out var end))return;
        if(app.Zones?.Took(window)==true)return;
        // A resize, a snap or a maximize changes the size: those keep Windows' own result.
        if(end.Right-end.Left!=start.Right-start.Left||end.Bottom-end.Top!=start.Bottom-start.Top)return;
        if(Native.IsZoomed(window)||Native.IsIconic(window))return;
        var travel=new Vector(end.Left-start.Left,end.Top-start.Top);
        var velocity=ReleaseVelocity(now);
        if(travel.Length<3&&velocity.Length<1)return;
        if(moving!=IntPtr.Zero)Settle();
        // Windows may still snap the window right after the drag ends, so wait a moment and look again.
        pending=(window,end,velocity,travel,now+.035);
        StartRendering();
    }

    // The speed over the last moments of the drag; zero when the pointer had stopped before letting go.
    private Vector ReleaseVelocity(double now)
    {
        if(samples.Count<2||now-lastChange>.07)return new Vector();
        var last=samples[^1];
        var first=last;
        for(int i=samples.Count-1;i>=0;i--){if(last.Time-samples[i].Time>.1)break;first=samples[i];}
        double seconds=last.Time-first.Time;
        if(seconds<.012)return new Vector();
        return new Vector(last.X-first.X,last.Y-first.Y)/seconds;
    }

    private void Sample(double now)
    {
        if(dragged==IntPtr.Zero||!Native.GetWindowRect(dragged,out var rect))return;
        if(samples.Count>0&&(rect.Left!=samples[^1].X||rect.Top!=samples[^1].Y))lastChange=now;
        samples.Add((now,rect.Left,rect.Top));
        if(samples.Count>24)samples.RemoveRange(0,samples.Count-24);
    }

    private void Begin(IntPtr window,Native.RECT end,Vector velocity,Vector travel)
    {
        if(!Native.IsWindow(window)||!Native.GetWindowRect(window,out var now))return;
        if(now.Left!=end.Left||now.Top!=end.Top||now.Right!=end.Right||now.Bottom!=end.Bottom)return;
        if(Native.IsZoomed(window)||Native.IsIconic(window)||Reason().Length>0)return;
        var frame=VisibleFrame(window,now);
        var monitor=Native.MonitorFromRect(ref frame,2);
        var info=new Native.MONITORINFO{Size=Marshal.SizeOf<Native.MONITORINFO>()};
        if(!Native.GetMonitorInfo(monitor,ref info))return;
        double scale=Native.GetDpiForMonitor(monitor,0,out uint dpi,out _)==0&&dpi>0?dpi/96.0:1;
        var monitorRect=ToRect(info.Monitor);
        var frameRect=ToRect(frame);
        // A window that fills its display (a borderless game, a video) stays put.
        if(frameRect.Width>=monitorRect.Width-2&&frameRect.Height>=monitorRect.Height-2)return;
        var tuning=WindowMotionTuning.From(app.Settings);
        var neighbours=tuning.Style=="Magnet"?DesktopWindows(window,monitorRect).ConvertAll(found=>found.Frame):null;
        var motion=WindowMotionEngine.Start(tuning,new WindowMotionDrop(frameRect,velocity,travel,ToRect(info.Work),neighbours,scale));
        if(motion==null)return;
        moving=window;engine=motion;
        baseX=lastX=previousX=now.Left;baseY=lastY=previousY=now.Top;
        width=now.Right-now.Left;height=now.Bottom-now.Top;stalled=0;
        StartRendering();
    }

    private static Rect ToRect(Native.RECT rect)=>new(rect.Left,rect.Top,Math.Max(0,rect.Right-rect.Left),Math.Max(0,rect.Bottom-rect.Top));

    // The frame you see: Windows 10 and 11 add invisible resize borders around most windows.
    private static Native.RECT VisibleFrame(IntPtr window,Native.RECT fallback)
    {
        try{if(Native.DwmGetWindowAttribute(window,9,out Native.RECT frame,Marshal.SizeOf<Native.RECT>())==0&&frame.Right>frame.Left&&frame.Bottom>frame.Top)return frame;}
        catch{}
        return fallback;
    }

    // Visible, normal windows on a display with the frame you see, front to back: for Magnet and settled snow.
    internal static List<(IntPtr Window,Rect Frame)> DesktopWindows(IntPtr except,Rect display)
    {
        var found=new List<(IntPtr Window,Rect Frame)>();
        Native.EnumWindows((window,_)=>
        {
            if(found.Count>=48)return false;
            if(window==except||!Native.IsWindowVisible(window)||Native.IsIconic(window)||Native.IsZoomed(window))return true;
            if(Native.GetAncestor(window,2)!=window)return true;
            int extended=Native.GetWindowLong(window,-20);
            if((extended&0x80)!=0||(extended&0x08000000)!=0)return true;
            if(Native.DwmGetWindowAttribute(window,14,out int cloaked,sizeof(int))==0&&cloaked!=0)return true;
            if(Shell(window))return true;
            if(!Native.GetWindowRect(window,out var outer))return true;
            var frame=ToRect(VisibleFrame(window,outer));
            if(frame.Width<80||frame.Height<60||!frame.IntersectsWith(display))return true;
            if(frame.Width>=display.Width-2&&frame.Height>=display.Height-2)return true;
            found.Add((window,frame));
            return true;
        },IntPtr.Zero);
        return found;
    }

    private void ExplainRights()
    {
        if(rightsNoticeShown)return;
        rightsNoticeShown=true;
        app.PostNotice(new("smart-warning",Localization.Text("Soft windows can't move this window"),
            Localization.Text("It runs as administrator and MayBi does not, so Windows keeps MayBi from moving it. Run MayBi as administrator to include such windows.")));
    }

    private static bool Shell(IntPtr window)
    {
        var name=new StringBuilder(64);Native.GetClassName(window,name,64);
        return name.ToString() is "Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd" or "Windows.UI.Core.CoreWindow" or "XamlExplorerHostIslandWindow" or "TopLevelWindowForOverflowXamlIsland";
    }

    private static bool Eligible(IntPtr window)
    {
        if(!Native.IsWindowVisible(window)||Native.IsIconic(window)||Native.IsZoomed(window))return false;
        if(Native.GetAncestor(window,2)!=window)return false;
        if(Native.IsHungAppWindow(window)||Shell(window))return false;
        Native.GetWindowThreadProcessId(window,out uint process);
        return process!=(uint)Environment.ProcessId;
    }

    private void StartRendering()
    {
        if(rendering)return;
        rendering=true;lastFrame=clock.Elapsed.TotalSeconds;
        CompositionTarget.Rendering+=Frame;
    }

    private void StopRenderingIfIdle()
    {
        if(!rendering||dragged!=IntPtr.Zero||engine!=null||pending!=null)return;
        rendering=false;
        CompositionTarget.Rendering-=Frame;
    }

    private void Frame(object? sender,EventArgs e)
    {
        if(disposed)return;
        double now=clock.Elapsed.TotalSeconds;
        double seconds=Math.Clamp(now-lastFrame,0,.05);
        lastFrame=now;
        try
        {
            if(dragged!=IntPtr.Zero)
            {
                // The drag ended without telling us (the window closed) or never ends: stop watching it.
                if(!Native.IsWindow(dragged)||now-dragBegan>180)CancelDrag();
                else Sample(now);
            }
            if(pending is {} wait&&now>=wait.At){pending=null;Begin(wait.Window,wait.Rect,wait.Velocity,wait.Travel);}
            if(engine!=null)Animate(seconds);
        }
        catch(Exception ex){app.Store.Log(ex);Stop();CancelDrag();}
        StopRenderingIfIdle();
    }

    private void Animate(double seconds)
    {
        if(engine==null)return;
        if(!Native.IsWindow(moving)||!Native.GetWindowRect(moving,out var rect)){Stop();return;}
        // Someone else moved, resized, snapped or minimized it: their move wins.
        bool resized=rect.Right-rect.Left!=width||rect.Bottom-rect.Top!=height;
        bool ours=Math.Abs(rect.Left-lastX)<=2&&Math.Abs(rect.Top-lastY)<=2||Math.Abs(rect.Left-previousX)<=2&&Math.Abs(rect.Top-previousY)<=2;
        if(resized||Native.IsZoomed(moving)||Native.IsIconic(moving)){Stop();return;}
        if(!ours){if(++stalled>3){Stop();return;}}else stalled=0;
        engine.Step(seconds);
        int x=baseX+(int)Math.Round(engine.Offset.X),y=baseY+(int)Math.Round(engine.Offset.Y);
        if(x!=lastX||y!=lastY)
        {
            // Asynchronous: the window's own thread applies the move, so a slow app can't hold MayBi up.
            if(!Shift(moving,x,y)){Stop();return;}
            previousX=lastX;previousY=lastY;lastX=x;lastY=y;
        }
        if(engine.Done){engine=null;moving=IntPtr.Zero;}
    }

    private static bool Shift(IntPtr window,int x,int y)=>Native.SetWindowPos(window,IntPtr.Zero,x,y,0,0,NoSize|NoZOrder|NoActivate|NoOwnerZOrder|AsyncWindowPos)||AdminWindowAccess.Move(window,x,y);

    // Puts a moving window straight where its motion would rest and stops.
    private void Settle()
    {
        if(engine!=null&&moving!=IntPtr.Zero&&Native.IsWindow(moving)&&Native.GetWindowRect(moving,out var rect)&&
           rect.Right-rect.Left==width&&rect.Bottom-rect.Top==height&&!Native.IsZoomed(moving)&&!Native.IsIconic(moving))
        {
            engine.Finish();
            int x=baseX+(int)Math.Round(engine.Rest.X),y=baseY+(int)Math.Round(engine.Rest.Y);
            if(x!=rect.Left||y!=rect.Top)Shift(moving,x,y);
        }
        Stop();
    }

    // Leaves the window where it is now.
    private void Stop()
    {
        engine=null;moving=IntPtr.Zero;pending=null;
        StopRenderingIfIdle();
    }

    private void CancelDrag()
    {
        dragged=IntPtr.Zero;samples.Clear();
        StopRenderingIfIdle();
    }

    private void Unhook()
    {
        if(hook!=IntPtr.Zero){Native.UnhookWinEvent(hook);hook=IntPtr.Zero;}
    }

    public void Dispose()
    {
        if(disposed)return;
        Settle();CancelDrag();
        disposed=true;
        Unhook();policy.Stop();
        if(rendering){rendering=false;CompositionTarget.Rendering-=Frame;}
        GC.KeepAlive(callback);
    }

    private delegate void WinEventProc(IntPtr hook,uint eventType,IntPtr window,int objectId,int childId,uint thread,uint time);
    private delegate bool EnumWindowsProc(IntPtr window,IntPtr parameter);

    private static class Native
    {
        [StructLayout(LayoutKind.Sequential)]internal struct RECT{internal int Left,Top,Right,Bottom;}
        [StructLayout(LayoutKind.Sequential)]internal struct MONITORINFO{internal int Size;internal RECT Monitor;internal RECT Work;internal int Flags;}
        [DllImport("user32.dll")]internal static extern IntPtr SetWinEventHook(uint eventMin,uint eventMax,IntPtr module,WinEventProc callback,uint process,uint thread,uint flags);
        [DllImport("user32.dll")]internal static extern bool UnhookWinEvent(IntPtr hook);
        [DllImport("user32.dll")]internal static extern bool GetWindowRect(IntPtr window,out RECT rectangle);
        [DllImport("user32.dll")]internal static extern bool SetWindowPos(IntPtr window,IntPtr after,int x,int y,int width,int height,uint flags);
        [DllImport("user32.dll")]internal static extern bool IsWindow(IntPtr window);
        [DllImport("user32.dll")]internal static extern bool IsWindowVisible(IntPtr window);
        [DllImport("user32.dll")]internal static extern bool IsIconic(IntPtr window);
        [DllImport("user32.dll")]internal static extern bool IsZoomed(IntPtr window);
        [DllImport("user32.dll")]internal static extern bool IsHungAppWindow(IntPtr window);
        [DllImport("user32.dll")]internal static extern IntPtr GetAncestor(IntPtr window,uint flags);
        [DllImport("user32.dll")]internal static extern int GetWindowLong(IntPtr window,int index);
        [DllImport("user32.dll")]internal static extern uint GetWindowThreadProcessId(IntPtr window,out uint process);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]internal static extern int GetClassName(IntPtr window,StringBuilder name,int length);
        [DllImport("user32.dll")]internal static extern bool EnumWindows(EnumWindowsProc callback,IntPtr parameter);
        [DllImport("user32.dll")]internal static extern IntPtr MonitorFromRect(ref RECT rectangle,uint flags);
        [DllImport("user32.dll")]internal static extern bool GetMonitorInfo(IntPtr monitor,ref MONITORINFO info);
        [DllImport("shcore.dll")]internal static extern int GetDpiForMonitor(IntPtr monitor,int type,out uint x,out uint y);
        [DllImport("dwmapi.dll")]internal static extern int DwmGetWindowAttribute(IntPtr window,int attribute,out RECT value,int size);
        [DllImport("dwmapi.dll")]internal static extern int DwmGetWindowAttribute(IntPtr window,int attribute,out int value,int size);
    }
}
