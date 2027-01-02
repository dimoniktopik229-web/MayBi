using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Forms=System.Windows.Forms;

namespace MayBi;

internal static class FullscreenWakePolicy
{
    internal static bool HoldsReveal(bool keyboardFocus,bool active,bool ownsForeground,bool mouseCapture,bool ownsCapture)=>keyboardFocus&&active&&ownsForeground||mouseCapture&&ownsCapture;
    // Edge discovery does not add an input HWND over video or games. Interior
    // floating cards keep their original, small rest rectangle as a wake area.
    internal static Rect Zone(Rect painted,Rect display,double scale)
    {
        if(painted.IsEmpty||display.IsEmpty)return Rect.Empty;
        // A window assigned to the nearest monitor by HWND may nevertheless be
        // completely outside it. Do not manufacture a one-pixel wake zone there.
        var intersection=Rect.Intersect(painted,display);
        if(intersection.IsEmpty||intersection.Width<=0||intersection.Height<=0)return Rect.Empty;
        double edge=Math.Max(2,3*scale),reach=64*scale;
        if(Math.Abs(painted.Top-display.Top)<=reach)return new(intersection.Left,display.Top,intersection.Width,Math.Min(edge,display.Height));
        if(Math.Abs(painted.Bottom-display.Bottom)<=reach)return new(intersection.Left,display.Bottom-Math.Min(edge,display.Height),intersection.Width,Math.Min(edge,display.Height));
        if(Math.Abs(painted.Left-display.Left)<=reach)return new(display.Left,intersection.Top,Math.Min(edge,display.Width),intersection.Height);
        if(Math.Abs(painted.Right-display.Right)<=reach)return new(display.Right-Math.Min(edge,display.Width),intersection.Top,Math.Min(edge,display.Width),intersection.Height);
        return intersection;
    }
}

// Fullscreen is a presentation mask, separate from all saved tuck/position
// preferences. DWM cloak removes both a registered WPF surface and its separate
// native HostBackdrop HWND. Settings, dialogs, capture pickers and foreign
// windows are never registered and never touched.
internal sealed class FullscreenSurfaceVisibility:IDisposable
{
    private sealed class Surface(Func<Geometry?>? contour)
    {internal Func<Geometry?>? Contour=contour;internal IntPtr Handle;}
    private static readonly ConditionalWeakTable<Window,Surface> surfaces=new();
    private static readonly Dictionary<IntPtr,IntPtr> backdrops=new();
    private static event Action? SurfaceChanged;
    private static FullscreenSurfaceVisibility? active;
    // A panel has got its window and is about to show, or its backdrop has come.
    internal static event Action<Window>? Opened;
    private readonly App app;
    private readonly bool isolated;
    private readonly Action request;
    private readonly DispatcherTimer pointer;
    private readonly HashSet<IntPtr> cloaked=[];
    private readonly HashSet<IntPtr> clickThroughAdded=[];
    private readonly Dictionary<Window,Rect> bounds=[];
    private readonly List<Rect> zones=[];
    // Stands for all displays at once, when the person hid everything MayBi draws.
    internal const string Everywhere="*";
    private string monitor="";
    private IntPtr rule;
    private long leaveAt,enteredAt;
    private Point lastPointer;
    private bool havePointer,disposed,applying;
    internal bool Revealed {get;private set;}
    internal IReadOnlyList<Rect> WakeZones=>zones;
    internal static void Register(Window window,Func<Geometry?>? contour=null)
    {
        if(surfaces.TryGetValue(window,out _))return;
        var state=new Surface(contour);surfaces.Add(window,state);
        window.SourceInitialized+=(_,_)=>{state.Handle=new WindowInteropHelper(window).Handle;SurfaceChanged?.Invoke();Opened?.Invoke(window);};
        window.IsVisibleChanged+=(_,_)=>SurfaceChanged?.Invoke();
        window.Closed+=(_,_)=>
        {
            active?.Forget(state.Handle);
            if(backdrops.TryGetValue(state.Handle,out var backdrop))active?.Forget(backdrop);
            active?.bounds.Remove(window);SurfaceChanged?.Invoke();
        };
    }
    internal static void RegisterBackdrop(IntPtr foreground,IntPtr backdrop)
    {
        if(!OwnWindow(foreground)||!OwnWindow(backdrop))return;
        backdrops[foreground]=backdrop;
        if(active?.cloaked.Contains(foreground)==true)active.SetCloaked(backdrop,true);
        if(Opened!=null&&HwndSource.FromHwnd(foreground)?.RootVisual is Window window)Opened(window);
    }
    internal static void UnregisterBackdrop(IntPtr foreground,IntPtr backdrop)
    {if(backdrops.GetValueOrDefault(foreground)==backdrop)backdrops.Remove(foreground);active?.Forget(backdrop);}
    internal FullscreenSurfaceVisibility(App app,bool isolated,Action request)
    {
        this.app=app;this.isolated=isolated;this.request=request;active=this;
        pointer=new(DispatcherPriority.Background,app.Dispatcher){Interval=TimeSpan.FromMilliseconds(80)};
        pointer.Tick+=(_,_)=>
        {
            if(Native.CursorPoint(out var point))TrackPointer(new(point.X,point.Y));
            Apply(VisibilityCoordinator.For(app).Current);
        };
        SurfaceChanged+=Changed;
    }
    internal void Prepare(string next,IntPtr nextRule)
    {
        if(monitor==next&&rule==nextRule)return;
        monitor=next;rule=nextRule;Revealed=false;leaveAt=enteredAt=0;havePointer=false;
        if(!isolated&&Native.CursorPoint(out var position)){lastPointer=new(position.X,position.Y);havePointer=true;}
        bounds.Clear();zones.Clear();
    }
    private void Changed()
    {
        if(disposed||applying||monitor.Length==0)return;
        Apply(VisibilityCoordinator.For(app).Current);
    }
    internal void Apply(VisibilitySnapshot snapshot)
    {
        if(disposed||applying)return;applying=true;
        try
        {
            // Ordinary foreground snapshots do not need a monitor lookup or
            // an allocation for the empty cloak set. Keep retrying failed
            // uncloaks until the tracked collection is actually empty.
            bool all=monitor==Everywhere;
            var screen=!snapshot.FullscreenManaged?null:all?Forms.Screen.PrimaryScreen:Forms.Screen.AllScreens.FirstOrDefault(item=>item.DeviceName==monitor);
            if(screen==null)
            {
                if(pointer.IsEnabled)pointer.Stop();if(cloaked.Count>0)foreach(var handle in cloaked.ToArray())SetCloaked(handle,false);
                bounds.Clear();zones.Clear();return;
            }
            var keep=new HashSet<IntPtr>();var present=new HashSet<Window>();var scales=new Dictionary<string,double>();zones.Clear();
            foreach(Window window in app.Windows.Cast<Window>().ToArray())
            {
                if(!window.IsVisible||!surfaces.TryGetValue(window,out var registration))continue;
                var handle=new WindowInteropHelper(window).Handle;
                if(handle==IntPtr.Zero)continue;
                var own=Forms.Screen.FromHandle(handle);if(!all&&own.DeviceName!=monitor)continue;
                var display=new Rect(own.Bounds.X,own.Bounds.Y,own.Bounds.Width,own.Bounds.Height);
                present.Add(window);var painted=PaintedBounds(window,registration);
                if(!snapshot.FullscreenRevealed&&window.IsMouseCaptureWithin)Mouse.Capture(null);
                if(!painted.IsEmpty)bounds[window]=painted;
                if(bounds.TryGetValue(window,out var rest))zones.Add(FullscreenWakePolicy.Zone(rest,display,scales.TryGetValue(own.DeviceName,out double scale)?scale:scales[own.DeviceName]=Native.Scale(own)));
                keep.Add(handle);
                bool hidden=!snapshot.FullscreenRevealed&&!(snapshot.Forced&&window is OverlayWindow{PassingNotice:true});
                SetCloaked(handle,hidden);
                if(backdrops.TryGetValue(handle,out var backdrop)){keep.Add(backdrop);SetCloaked(backdrop,hidden);}
            }
            foreach(var window in bounds.Keys.Where(window=>!present.Contains(window)).ToArray())bounds.Remove(window);
            foreach(var handle in cloaked.Where(handle=>!keep.Contains(handle)).ToArray())SetCloaked(handle,false);
            if(!isolated&&!pointer.IsEnabled)pointer.Start();
        }
        finally{applying=false;}
    }
    internal static IntPtr BackdropOf(IntPtr foreground)=>backdrops.GetValueOrDefault(foreground);
    // What the window paints, in pixels of the screen, without the clear room around it.
    internal static Rect Painted(Window window)=>surfaces.TryGetValue(window,out var registration)?PaintedBounds(window,registration):Rect.Empty;
    private static Rect PaintedBounds(Window window,Surface registration)
    {
        var local=registration.Contour?.Invoke()?.Bounds??new Rect(0,0,Math.Max(1,window.ActualWidth),Math.Max(1,window.ActualHeight));
        if(local.IsEmpty)local=new Rect(0,0,Math.Max(1,window.ActualWidth),Math.Max(1,window.ActualHeight));
        try{return new(window.PointToScreen(local.TopLeft),window.PointToScreen(local.BottomRight));}
        catch(InvalidOperationException){return Rect.Empty;}
    }
    internal void TrackPointer(Point point,bool immediate=false)
    {
        if(monitor.Length==0)return;
        long now=Environment.TickCount64;
        bool moved=!havePointer||point!=lastPointer;lastPointer=point;havePointer=true;
        bool wake=zones.Any(zone=>!zone.IsEmpty&&zone.Contains(point));
        if(!Revealed)
        {
            // Merely entering fullscreen with a stationary pointer on an old
            // control does not reveal it. Deliberate edge dwell does.
            if(!wake){enteredAt=0;return;}
            if(enteredAt==0){if(!moved&&!immediate)return;enteredAt=now;}
            if(!immediate&&now-enteredAt<160)return;
            Revealed=true;leaveAt=0;request();return;
        }
        var foreground=Native.GetForegroundWindow();var capture=GetCapture();
        bool engaged=wake||bounds.Any(entry=>
        {
            var area=entry.Value;area.Inflate(14,14);var window=entry.Key;var handle=new WindowInteropHelper(window).Handle;
            // WPF can retain logical keyboard focus after another process has
            // become active. Only real foreground editing or native capture
            // holds the reveal while the pointer leaves the overlay.
            bool ownsForeground=foreground==handle||IsChild(handle,foreground),ownsCapture=capture==handle||IsChild(handle,capture);
            return area.Contains(point)||FullscreenWakePolicy.HoldsReveal(window.IsKeyboardFocusWithin,window.IsActive,ownsForeground,window.IsMouseCaptureWithin,ownsCapture);
        });
        if(engaged){leaveAt=0;return;}
        if(leaveAt==0)leaveAt=now;
        if(!immediate&&now-leaveAt<450)return;
        Revealed=false;enteredAt=leaveAt=0;request();
    }
    internal bool IsCloaked(Window window)=>cloaked.Contains(new WindowInteropHelper(window).Handle);
    internal string FocusEvidence=>string.Join("; ",bounds.Keys.Select(window=>window.Title+":active="+window.IsActive+",keyboard="+window.IsKeyboardFocusWithin+",capture="+window.IsMouseCaptureWithin+",foreground="+(Native.GetForegroundWindow()==new WindowInteropHelper(window).Handle)));
    private void Forget(IntPtr handle){cloaked.Remove(handle);clickThroughAdded.Remove(handle);}
    private static bool OwnWindow(IntPtr handle)=>handle!=IntPtr.Zero&&IsWindow(handle)&&GetWindowThreadProcessId(handle,out uint owner)!=0&&owner==(uint)Environment.ProcessId;
    private void RestoreInput(IntPtr handle)
    {if(clickThroughAdded.Remove(handle)&&OwnWindow(handle))Native.SetWindowLong(handle,-20,Native.GetWindowLong(handle,-20)&~0x20);}
    private void SetCloaked(IntPtr handle,bool value)
    {
        if(!OwnWindow(handle)){Forget(handle);return;}
        if(cloaked.Contains(handle)!=value)
        {
            int enabled=value?1:0;
            // A rejected cloak must never turn a still-visible control into a
            // permanent click-through hole. Uncloak failures remain tracked so
            // the following foreground/pointer turn can retry.
            if(DwmSetWindowAttribute(handle,13,ref enabled,sizeof(int))!=0)return;
            if(value)cloaked.Add(handle);else cloaked.Remove(handle);
        }
        if(value)
        {
            int style=Native.GetWindowLong(handle,-20);
            if((style&0x20)==0){Native.SetWindowLong(handle,-20,style|0x20);clickThroughAdded.Add(handle);}
        }
        else RestoreInput(handle);
    }
    public void Dispose()
    {
        if(disposed)return;disposed=true;SurfaceChanged-=Changed;pointer.Stop();
        foreach(var handle in cloaked.ToArray())SetCloaked(handle,false);
        if(active==this)active=null;bounds.Clear();zones.Clear();
    }
    [DllImport("dwmapi.dll")]private static extern int DwmSetWindowAttribute(IntPtr hwnd,int attribute,ref int value,int size);
    [DllImport("user32.dll")]private static extern bool IsWindow(IntPtr hwnd);
    [DllImport("user32.dll")]private static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint process);
    [DllImport("user32.dll")]private static extern IntPtr GetCapture();
    [DllImport("user32.dll")]private static extern bool IsChild(IntPtr parent,IntPtr child);
}
