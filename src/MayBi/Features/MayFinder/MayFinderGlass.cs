using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace MayBi;

// A coarse HWND region bounds both surfaces; WPF and Composition retain the
// exact antialiased contour. Never let the binary region cut their soft pixels.
internal static class MayFinderGlass
{
    internal static readonly bool Measure=Array.Exists(Environment.GetCommandLineArgs(),argument=>argument=="--isolated-diagnostics");
    private sealed class State
    {
        internal string Status="Not initialized";
        internal double Radius;
        internal bool AllowNativeBackdrop=true;
        // A surface that does not follow the panel theme names its own material.
        internal string? Style;
        internal bool ScaleBackdropWithThemeOpacity=true;
        internal Func<Geometry>? Contour;
        internal HwndSource? Source;
        internal HwndSourceHook? Hook;
        internal int Width,Height,Dpi;
        internal Geometry? LastContour;
        internal Geometry? MaterialContour,LastMaterialContour;
        internal bool Updating,ShapeQueued,Moving;
        internal (int Width,int Height) MovingRegion;
        internal int ShapeUpdates;
        internal NativeSurfaceBackdrop? Backdrop;
        internal NativeBackdropRecovery? Recovery;
        internal int DiagnosticCreationFailures;
        internal int DiagnosticCommitFailures,DiagnosticCommitStalls;
        internal int DiagnosticCreationAttempts;
        internal double Reveal=1,LastReveal=-1,Opacity=1,Blur=1;
        internal double NativeOpacity=>Opacity*Blur*(ScaleBackdropWithThemeOpacity?GlassTransparency.NativeOpacity():1);
        internal (string Style,SettingsBackdrop.Conditions Conditions,bool Layered,bool Economy)? Applied;
        internal (string Style,SettingsBackdrop.Conditions Conditions,bool Layered,bool Economy)? Failed;
    }
    private static readonly ConditionalWeakTable<Window,State> states=new();
    internal static bool BackdropActive(Window window)=>states.TryGetValue(window,out var state)&&state.Backdrop?.MaterialActive==true;
    internal static IntPtr BackdropHandle(Window window)=>states.TryGetValue(window,out var state)?state.Backdrop?.Handle??IntPtr.Zero:IntPtr.Zero;
    internal static string Status(Window window)=>states.TryGetValue(window,out var state)?state.Status:"Not attached";
    internal static bool RecoveryPending(Window window)=>states.TryGetValue(window,out var state)&&state.Recovery?.Pending==true;
    internal static double DiagnosticBlur(Window window)=>Measure&&states.TryGetValue(window,out var state)?state.Blur:double.NaN;
    internal static double DiagnosticBackdropOpacity(Window window)
        =>Measure&&states.TryGetValue(window,out var state)&&state.Backdrop is {} backdrop?backdrop.CurrentOpacity:double.NaN;
    internal readonly record struct RecoverySnapshot(bool Pending,int ScheduledRetries,int TimerTicks,long LastTimerDelayMilliseconds,int CreationAttempts,string Status);
    internal static RecoverySnapshot RecoveryDetails(Window window)
        =>states.TryGetValue(window,out var state)?new(state.Recovery?.Pending==true,state.Recovery?.Attempts??0,state.Recovery?.TimerTickCount??0,state.Recovery?.LastTimerDelayMilliseconds??0,state.DiagnosticCreationAttempts,state.Status):default;
    internal static int CreationAttemptCount(Window window)=>states.TryGetValue(window,out var state)?state.DiagnosticCreationAttempts:0;
    internal static bool FirstCommitPending(Window window)=>states.TryGetValue(window,out var state)&&state.Backdrop?.FirstCommitPending==true;
    internal static bool NativeAllowed(string style,bool layered,bool simplified,SettingsBackdrop.Conditions conditions,bool supported)
        =>style=="Glass"&&layered&&!simplified&&!conditions.HighContrast&&conditions.Transparency&&!conditions.EnergySaver&&!conditions.Remote&&supported;
    internal static void DiagnosticAllowCreation(Window window)
    {
        if(!Measure)throw new InvalidOperationException("Native failure injection requires isolated diagnostics.");
        if(states.TryGetValue(window,out var state))state.DiagnosticCreationFailures=state.DiagnosticCommitFailures=state.DiagnosticCommitStalls=0;
    }
    internal static void DiagnosticRetryNow(Window window){if(states.TryGetValue(window,out var state))state.Recovery?.RetryNowForDiagnostics();}
    internal static void DiagnosticFailNextCreation(Window window,int failures=1)
    {
        if(!Measure)throw new InvalidOperationException("Native failure injection requires isolated diagnostics.");
        if(!states.TryGetValue(window,out var state))throw new InvalidOperationException("Attach the diagnostic window first.");
        ReleaseBackdrop(state);state.Applied=null;state.Failed=null;state.Recovery?.Complete();state.DiagnosticCreationFailures=failures;
    }
    internal static void DiagnosticFailNextCommit(Window window,bool stall=false,int failures=1)
    {
        if(!Measure)throw new InvalidOperationException("Native commit injection requires isolated diagnostics.");
        if(!states.TryGetValue(window,out var state))throw new InvalidOperationException("Attach the diagnostic window first.");
        ReleaseBackdrop(state);state.Applied=null;state.Failed=null;state.Recovery?.Complete();
        if(stall)state.DiagnosticCommitStalls+=failures;else state.DiagnosticCommitFailures+=failures;
    }
    private static void ReleaseBackdrop(State state){var backdrop=state.Backdrop;state.Backdrop=null;backdrop?.Dispose();}
    internal static int ShapeUpdateCount(Window window)=>states.TryGetValue(window,out var state)?state.ShapeUpdates:0;
    internal static (int Requests,int Updates) NativePositionCounts(Window window)=>states.TryGetValue(window,out var state)&&state.Backdrop is {} backdrop?(backdrop.SyncRequests,backdrop.PositionUpdates):default;
    internal static void QueueShape(Window window)
    {
        if(!states.TryGetValue(window,out var state)||state.ShapeQueued)return;
        state.ShapeQueued=true;
        window.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Render,()=>{state.ShapeQueued=false;if(window.IsVisible)Shape(window);});
    }
    internal static void SetMaterialContour(Window window,Geometry contour)
    {
        if(!states.TryGetValue(window,out var state)||ReferenceEquals(state.MaterialContour,contour))return;
        state.MaterialContour=contour;QueueShape(window);
    }
    internal static void Attach(Window window,double radius=22,Func<Geometry>? contour=null,bool allowNativeBackdrop=true,bool scaleBackdropWithThemeOpacity=true)
    {
        if(states.TryGetValue(window,out _))return;
        FullscreenSurfaceVisibility.Register(window,()=>Contour(window));
        var state=new State{Radius=radius,Contour=contour,AllowNativeBackdrop=allowNativeBackdrop,ScaleBackdropWithThemeOpacity=scaleBackdropWithThemeOpacity};states.Add(window,state);
        state.Recovery=new NativeBackdropRecovery(window.Dispatcher,()=>{state.Applied=null;state.Failed=null;Apply(window);});
        // Call before SourceInitialized. Layered acrylic is deliberately rejected,
        // rather than reporting an accepted API request as rendered glass.
        window.SourceInitialized+=(_,_)=>
        {
            var handle=new WindowInteropHelper(window).Handle;state.Source=HwndSource.FromHwnd(handle);
            if(state.Source?.CompositionTarget is {} target)target.BackgroundColor=Colors.Transparent;
            state.Hook=(IntPtr hwnd,int message,IntPtr wp,IntPtr lp,ref bool handled)=>
            {
                if(message==0x46 && lp!=IntPtr.Zero)
                {
                    var position=Marshal.PtrToStructure<WindowPosition>(lp);
                    if((position.Flags&1)==0)Shape(window,position.Width,position.Height);
                }
                if(message is 0x47 or 0x5 or 0x18){Shape(window);state.Backdrop?.Sync();}
                if(message==0x2E0)window.Dispatcher.BeginInvoke(new Action(()=>{Shape(window);Apply(window);}));
                if(message is 0x31E or 0x31A or 0x1A)
                {
                    // DWM restart invalidates an otherwise unchanged policy key.
                    if(message==0x31E)ReleaseBackdrop(state);
                    state.Recovery.Invalidate();
                }
                if(message==0x84)
                {
                    long packed=lp.ToInt64();var point=window.PointFromScreen(new Point((short)(packed&0xffff),(short)((packed>>16)&0xffff)));
                    if(!Contains(window,point)){handled=true;return new IntPtr(-1);}
                }
                return IntPtr.Zero;
            };
            state.Source?.AddHook(state.Hook);Shape(window);Apply(window);
        };
        window.SizeChanged+=(_,_)=>Shape(window);
        window.Closed+=(_,_)=>{state.Recovery.Dispose();if(state.Hook!=null)state.Source?.RemoveHook(state.Hook);ReleaseBackdrop(state);};
        if(new WindowInteropHelper(window).Handle!=IntPtr.Zero)Apply(window);
    }
    internal static void Apply(Window window)
    {
        if(!states.TryGetValue(window,out var state))return;
        IntPtr handle=new WindowInteropHelper(window).Handle;if(handle==IntPtr.Zero)return;
        Shape(window);
        string style=state.Style??App.Current.Settings.MayFinderStyle;bool glass=style=="Glass"&&!Motion.SimplifyEffects;
        var conditions=SettingsBackdrop.ReadConditions() with{HighContrast=Accessibility.HighContrast};
        state.Backdrop?.Opacity(state.NativeOpacity);
        var key=(style,conditions,window.AllowsTransparency,Motion.SimplifyEffects);if(state.Applied==key||state.Failed==key)return;
        // Only the scheduled retry or a changed policy may leave failed state;
        // one-second activity/monitor refreshes must not bypass the backoff.
        if(state.Failed!=null){state.Failed=null;state.Recovery?.Complete();}
        bool host=OperatingSystem.IsWindowsVersionAtLeast(10,0,22000);
        bool enabled=state.AllowNativeBackdrop&&state.Blur>0&&NativeAllowed(style,window.AllowsTransparency,Motion.SimplifyEffects,conditions,host);
        try
        {
            if(enabled&&state.Backdrop==null)
            {
                if(Measure)state.DiagnosticCreationAttempts++;
                if(state.DiagnosticCreationFailures>0){state.DiagnosticCreationFailures--;throw new COMException("Synthetic startup compositor not ready.",unchecked((int)0x80004005));}
                bool failCommit=state.DiagnosticCommitFailures>0,stallCommit=state.DiagnosticCommitStalls>0;
                if(failCommit)state.DiagnosticCommitFailures--;if(stallCommit)state.DiagnosticCommitStalls--;
                state.Backdrop=new NativeSurfaceBackdrop(handle,exception=>NativeCommitFailed(state,exception),()=>state.Recovery?.Complete(),failCommit,stallCommit);
            }
            state.Backdrop?.Opacity(state.NativeOpacity);
            state.Backdrop?.Update(state.Width,state.Height,state.Radius,state.Dpi/96d,state.Reveal,state.MaterialContour??state.Contour?.Invoke());
            state.Backdrop?.Enabled(enabled);
            state.Status=enabled?"Native blur via separately clipped Composition HostBackdrop HWND behind layered WPF content; desktop composition requires visual verification.":glass?"Retained translucent readability fallback: host backdrop unavailable or system transparency policy.":"Opaque "+style+" material; native backdrop disabled.";
            state.Applied=key;if(!enabled||state.Backdrop?.MaterialActive==true)state.Recovery?.Complete();
        }
        catch(Exception ex) when(ex is COMException or PlatformNotSupportedException or InvalidCastException or InvalidOperationException or ArgumentException)
        {
            // Cache only completed applications. A transient failure must never
            // latch a capsule into fallback while other startup windows recover.
            state.Applied=null;state.Failed=key;ReleaseBackdrop(state);
            if(enabled)state.Recovery?.Failed();else state.Recovery?.Complete();
            state.Status="Retained translucent readability fallback: "+ex.Message;
        }
        window.Background=Brushes.Transparent;
    }
    private static void NativeCommitFailed(State state,Exception exception)
    {
        var policy=state.Applied;state.Applied=null;state.Failed=policy;ReleaseBackdrop(state);
        if(policy is {} key&&NativeAllowed(key.Style,key.Layered,key.Economy,key.Conditions,OperatingSystem.IsWindowsVersionAtLeast(10,0,22000)))state.Recovery?.Failed();else state.Recovery?.Complete();
        state.Status="Retained translucent readability fallback after initial composition commit failure: "+exception.Message;
    }
    internal static void Reveal(Window window,double progress)
    {
        if(!states.TryGetValue(window,out var state))return;state.Reveal=Math.Clamp(progress,0,1);Shape(window);
    }
    internal static void Opacity(Window window,double opacity)
    {if(states.TryGetValue(window,out var state)){state.Opacity=Math.Clamp(opacity,0,1);state.Backdrop?.Opacity(state.NativeOpacity);}}
    internal static void ScaleBackdropWithThemeOpacity(Window window,bool scale)
    {
        if(!states.TryGetValue(window,out var state)||state.ScaleBackdropWithThemeOpacity==scale)return;
        state.ScaleBackdropWithThemeOpacity=scale;state.Backdrop?.Opacity(state.NativeOpacity);
    }
    // HostBackdrop has a Windows-controlled blur radius. Blend the actual
    // blurred compositor layer over the original scene (not a desktop capture)
    // so 0% is entirely clear and 100% is the full native blur.
    internal static void Blur(Window window,double strength)
    {
        if(!states.TryGetValue(window,out var state))return;
        strength=double.IsFinite(strength)?Math.Clamp(strength,0,1):.25;if(Math.Abs(state.Blur-strength)<.001)return;
        bool crossing=(state.Blur<=0)!=(strength<=0);state.Blur=strength;
        state.Backdrop?.Opacity(state.NativeOpacity);
        if(crossing){state.Applied=null;state.Failed=null;state.Recovery?.Complete();Apply(window);}
    }
    internal static void Style(Window window,string? style)
    {
        if(states.TryGetValue(window,out var state))state.Style=style;
    }
    internal static void Radius(Window window,double radius)
    {
        if(!states.TryGetValue(window,out var state)||state.Radius==radius)return;
        // Forget the applied size so the window region is rebuilt with the new corners.
        state.Radius=radius;state.Width=0;Shape(window);
    }
    internal static void Shape(Window window,int width=0,int height=0)
    {
        if(!states.TryGetValue(window,out var state)||state.Updating)return;
        var handle=new WindowInteropHelper(window).Handle;if(handle==IntPtr.Zero)return;
        if(width<=0||height<=0){if(!Native.GetWindowRect(handle,out var rect))return;width=rect.Right-rect.Left;height=rect.Bottom-rect.Top;}
        width=Math.Max(1,width);height=Math.Max(1,height);int dpi=(int)GetDpiForWindow(handle);if(dpi<=0)dpi=96;
        var contour=state.Contour?.Invoke();
        var materialContour=state.MaterialContour??contour;
        bool sameRegion=width==state.Width&&height==state.Height&&dpi==state.Dpi&&ReferenceEquals(contour,state.LastContour)&&state.Reveal==state.LastReveal&&HasRegion(handle);
        if(sameRegion&&ReferenceEquals(materialContour,state.LastMaterialContour))return;
        state.Updating=true;
        try
        {
            if(!sameRegion&&state.Moving&&state.MovingRegion==(width,height))
            {
                state.Width=width;state.Height=height;state.Dpi=dpi;state.LastContour=contour;state.LastReveal=state.Reveal;
            }
            else if(!sameRegion)
            {
                state.MovingRegion=state.Moving?(width,height):default;
                var region=state.Moving?CreateRectRgn(0,0,width,height):contour==null?state.Reveal<=0?CreateRectRgn(0,0,0,0):RoundedRegion(width,Math.Max(1,(int)Math.Ceiling(height*state.Reveal)),state.Radius,dpi/96d):GeometryRegion(contour,dpi/96d);
                if(region==IntPtr.Zero)return;
                var boundsRegion=CreateRectRgn(0,0,width,height);
                try{CombineRgn(region,region,boundsRegion,1);}finally{DeleteObject(boundsRegion);}
                state.Backdrop?.CopyRegion(region);
                if(SetWindowRgn(handle,region,true)==0){DeleteObject(region);return;}
                if(Measure)state.ShapeUpdates++;state.Width=width;state.Height=height;state.Dpi=dpi;state.LastContour=contour;state.LastReveal=state.Reveal;
            }
            state.Backdrop?.Update(width,height,state.Radius,dpi/96d,state.Reveal,materialContour);
            state.LastMaterialContour=materialContour;
        }
        catch(Exception ex)when(ex is COMException or PlatformNotSupportedException or InvalidCastException or InvalidOperationException or ArgumentException)
        {
            // Device loss can first appear during a retained contour update.
            // Recover through the same policy gate as initial host creation.
            ReleaseBackdrop(state);state.Applied=null;state.Recovery?.Invalidate();
            state.Status="Retained translucent readability fallback after native composition failure: "+ex.Message;
        }
        finally{state.Updating=false;}
    }
    // While the outline grows or shrinks, the window keeps one region around all of it: a new one for every frame makes Windows
    // lay the window out again each time. The drawn edge and the clicks follow the outline itself meanwhile.
    internal static void Moving(Window window,bool moving)
    {
        if(!states.TryGetValue(window,out var state)||state.Moving==moving)return;
        state.Moving=moving;state.MovingRegion=default;state.Width=0;Shape(window);
    }
    private static bool HasRegion(IntPtr handle)
    {
        var region=CreateRectRgn(0,0,0,0);try{return GetWindowRgn(handle,region)>0;}finally{DeleteObject(region);}
    }
    // Two PHYSICAL pixels protect raster coverage at fractional DPI. The extra
    // region is transparent and never changes either renderer's actual shape.
    internal const int RegionSafetyPixels=2;
    internal static IntPtr RoundedRegion(int width,int height,double radius,double scale,bool protectAntialiasing=true)
    {
        var region=CreateRoundRectRgn(0,0,width,height,(int)Math.Round(radius*2*scale),(int)Math.Round(radius*2*scale));
        if(protectAntialiasing)ExpandRegion(region);var bounds=CreateRectRgn(0,0,width,height);
        try{CombineRgn(region,region,bounds,1);}finally{DeleteObject(bounds);}return region;
    }
    internal static IntPtr GeometryRegion(Geometry contour,double scale,bool protectAntialiasing=true)
    {
        var flattened=contour.GetFlattenedPathGeometry(.2/scale,ToleranceType.Absolute);
        var points=new List<NativePoint>();var counts=new List<int>();
        foreach(var figure in flattened.Figures)
        {
            if(!figure.IsFilled)continue;
            int start=points.Count;void Add(Point p){p=flattened.Transform?.Transform(p)??p;points.Add(new(){X=(int)Math.Round(p.X*scale),Y=(int)Math.Round(p.Y*scale)});}
            Add(figure.StartPoint);
            foreach(var segment in figure.Segments){if(segment is PolyLineSegment poly)foreach(var point in poly.Points)Add(point);else if(segment is LineSegment line)Add(line.Point);}
            if(points.Count-start>=3)counts.Add(points.Count-start);else points.RemoveRange(start,points.Count-start);
        }
        var region=counts.Count>0?CreatePolyPolygonRgn(points.ToArray(),counts.ToArray(),counts.Count,flattened.FillRule==FillRule.Nonzero?2:1):CreateRectRgn(0,0,0,0);
        if(protectAntialiasing)ExpandRegion(region);return region;
    }
    private static void ExpandRegion(IntPtr region)
    {
        if(region==IntPtr.Zero)return;
        var copy=CreateRectRgn(0,0,0,0);
        try
        {
            // Two separable unions produce the same 2px square dilation in
            // eight operations. Each pass offsets a fixed source, so the band
            // cannot grow cumulatively while the launcher is animated.
            CombineRgn(copy,region,IntPtr.Zero,5);
            for(int x=-RegionSafetyPixels;x<=RegionSafetyPixels;x++)
            {
                if(x==0)continue;OffsetRgn(copy,x,0);CombineRgn(region,region,copy,2);OffsetRgn(copy,-x,0);
            }
            CombineRgn(copy,region,IntPtr.Zero,5);
            for(int y=-RegionSafetyPixels;y<=RegionSafetyPixels;y++)
            {
                if(y==0)continue;OffsetRgn(copy,0,y);CombineRgn(region,region,copy,2);OffsetRgn(copy,0,-y);
            }
        }
        finally{DeleteObject(copy);}
    }
    // Windows lets a press through fully clear pixels, down to the glass window that lies below and does nothing with it. A surface that
    // fades away but is still there to be pressed fills its place with this, too faint to see.
    internal static readonly Brush Touch=Frozen(new SolidColorBrush(Color.FromArgb(1,0,0,0)));
    private static Brush Frozen(Brush brush){brush.Freeze();return brush;}
    internal static bool Contains(Window window,Point point)
    {
        if(!states.TryGetValue(window,out var state)||state.Dpi<=0)return false;
        return ExactContour(state).FillContains(point,.05,ToleranceType.Absolute);
    }
    internal static Geometry? Contour(Window window)=>states.TryGetValue(window,out var state)&&state.Dpi>0?ExactContour(state):null;
    private static Geometry ExactContour(State state)=>state.LastContour??new RectangleGeometry(new Rect(0,0,state.Width/(state.Dpi/96d),state.Height*state.Reveal/(state.Dpi/96d)),state.Radius,state.Radius);
    internal readonly record struct ShapeSnapshot(bool Valid,int Width,int Height,bool TopLeft,bool TopRight,bool BottomLeft,bool BottomRight,bool Center);
    internal static ShapeSnapshot Inspect(Window window)
    {
        var handle=new WindowInteropHelper(window).Handle;var region=CreateRectRgn(0,0,0,0);
        try
        {
            if(handle==IntPtr.Zero||GetWindowRgn(handle,region)<=0||!Native.GetWindowRect(handle,out var rect))return default;
            int width=rect.Right-rect.Left,height=rect.Bottom-rect.Top;
            bool tl=PtInRegion(region,0,0),tr=PtInRegion(region,width-1,0),bl=PtInRegion(region,0,height-1),br=PtInRegion(region,width-1,height-1),center=PtInRegion(region,width/2,height/2);
            bool rounded=states.TryGetValue(window,out var state)&&state.Contour==null;
            GetRgnBox(region,out var regionBounds);
            bool bounds=regionBounds.Left>=0&&regionBounds.Top>=0&&regionBounds.Right<=width&&regionBounds.Bottom<=height;
            return new(bounds&&(!rounded||(!tl&&!tr&&!bl&&!br&&center)),width,height,tl,tr,bl,br,center);
        }
        finally{DeleteObject(region);}
    }
    [StructLayout(LayoutKind.Sequential)]private struct WindowPosition{internal IntPtr Window,After;internal int X,Y,Width,Height,Flags;}
    [StructLayout(LayoutKind.Sequential)]private struct NativePoint{internal int X,Y;}
    [StructLayout(LayoutKind.Sequential)]internal struct NativeRect{internal int Left,Top,Right,Bottom;}
    [DllImport("user32.dll")]private static extern uint GetDpiForWindow(IntPtr window);
    [DllImport("gdi32.dll")]private static extern IntPtr CreateRoundRectRgn(int left,int top,int right,int bottom,int width,int height);
    [DllImport("gdi32.dll")]private static extern int CombineRgn(IntPtr destination,IntPtr first,IntPtr second,int mode);
    [DllImport("gdi32.dll")]private static extern int OffsetRgn(IntPtr region,int x,int y);
    [DllImport("gdi32.dll")]private static extern IntPtr CreateRectRgn(int left,int top,int right,int bottom);
    [DllImport("gdi32.dll")]private static extern IntPtr CreatePolyPolygonRgn(NativePoint[] points,int[] counts,int polygons,int mode);
    [DllImport("user32.dll")]private static extern int SetWindowRgn(IntPtr window,IntPtr region,bool redraw);
    [DllImport("user32.dll")]private static extern int GetWindowRgn(IntPtr window,IntPtr region);
    [DllImport("gdi32.dll")]internal static extern bool PtInRegion(IntPtr region,int x,int y);
    [DllImport("gdi32.dll")]internal static extern int GetRgnBox(IntPtr region,out NativeRect rect);
    [DllImport("gdi32.dll")]internal static extern bool DeleteObject(IntPtr obj);
}
