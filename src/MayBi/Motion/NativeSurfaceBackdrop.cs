using System;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Interop;
using Windows.System;
using Windows.UI.Composition;
using Windows.UI.Composition.Desktop;
using WinRT;

namespace MayBi;

// Retained Windows compositor visual, clipped before it samples the host
// backdrop. Unlike ACCENT_POLICY, its blur cannot paint the HWND rectangle.
internal sealed class NativeSurfaceBackdrop:IDisposable
{
    internal static readonly bool ReferenceSyncForDiagnostics=MayFinderGlass.Measure&&Array.Exists(Environment.GetCommandLineArgs(),argument=>argument=="--benchmark-reference-backdrop");
    internal static long TotalSyncRequests {get;private set;}
    internal static long TotalPositionUpdates {get;private set;}
    private static DispatcherQueueController? queue;
    private static Compositor? compositor;
    private readonly Compositor renderer;
    private readonly Action<Exception>? creationFailed;
    private readonly Action? creationCompleted;
    private readonly CancellationTokenSource startupCancellation=new();
    private readonly bool diagnosticCommitFailure,diagnosticCommitStall;
    private readonly HwndSource host;
    private readonly IntPtr foreground,previousOwner;
    private bool enabled,disposed,firstCommitStarted,firstCommitReady;
    private bool syncing;
    private float retainedOpacity=1;
    private (int Left,int Top,int Width,int Height,bool Visible)? lastPosition;
    internal int SyncRequests {get;private set;}
    internal int PositionUpdates {get;private set;}
    internal IntPtr Handle=>host.Handle;
    internal bool MaterialActive=>enabled&&firstCommitReady&&visual.IsVisible;
    internal bool RequestedEnabled=>enabled;
    internal float CurrentOpacity=>retainedOpacity;
    internal bool FirstCommitPending=>firstCommitStarted&&!firstCommitReady&&!disposed;
    private (int Width,int Height,double Radius,double Scale,double Reveal)? lastGeometry;
    private System.Windows.Media.Geometry? lastContour;
    private readonly DesktopWindowTarget target;
    private readonly SpriteVisual visual;
    private readonly CompositionRoundedRectangleGeometry geometry;
    private readonly CompositionGeometricClip clip;
    private readonly CompositionBackdropBrush brush;
    private readonly CompositionPathGeometry pathGeometry;
    private CompositionGeometrySource? pathSource;
    internal NativeSurfaceBackdrop(IntPtr hwnd,Action<Exception> creationFailed,Action? creationCompleted=null,bool diagnosticCommitFailure=false,bool diagnosticCommitStall=false)
    {
        if((diagnosticCommitFailure||diagnosticCommitStall)&&!MayFinderGlass.Measure)throw new InvalidOperationException("Composition commit injection requires isolated diagnostics.");
        this.creationFailed=creationFailed;this.creationCompleted=creationCompleted;this.diagnosticCommitFailure=diagnosticCommitFailure;this.diagnosticCommitStall=diagnosticCommitStall;
        if(!OperatingSystem.IsWindowsVersionAtLeast(10,0,22000))throw new PlatformNotSupportedException("Host backdrop requires Windows 11.");
        Marshal.ThrowExceptionForHR(DwmIsCompositionEnabled(out bool composition));
        if(!composition)throw new COMException("Desktop composition is not ready.",unchecked((int)0x80263001));
        if(DispatcherQueue.GetForCurrentThread()==null)
        {
            var options=new QueueOptions{Size=Marshal.SizeOf<QueueOptions>(),ThreadType=2,Apartment=0};
            Marshal.ThrowExceptionForHR(CreateDispatcherQueueController(options,out var rawQueue));
            try{queue=MarshalInspectable<DispatcherQueueController>.FromAbi(rawQueue);}finally{Marshal.Release(rawQueue);}
        }
        renderer=compositor??=new Compositor();foreground=hwnd;
        try
        {
        Native.GetWindowRect(hwnd,out var rect);
        host=new HwndSource(new HwndSourceParameters("MayBi material backdrop")
        {
            WindowStyle=unchecked((int)0x88000000),ExtendedWindowStyle=0x082000A8,
            PositionX=rect.Left,PositionY=rect.Top,Width=Math.Max(1,rect.Right-rect.Left),Height=Math.Max(1,rect.Bottom-rect.Top)
        });
        if(host.CompositionTarget is {} compositionTarget)compositionTarget.BackgroundColor=System.Windows.Media.Colors.Transparent;
        var margins=new Margins{Left=-1,Right=-1,Top=-1,Bottom=-1};Marshal.ThrowExceptionForHR(DwmExtendFrameIntoClientArea(host.Handle,ref margins));
        int permit=1;Marshal.ThrowExceptionForHR(DwmSetWindowAttribute(host.Handle,17,ref permit,sizeof(int)));
        var interop=compositor.As<ICompositorDesktopInterop>();IntPtr rawTarget=IntPtr.Zero;
        try{interop.CreateDesktopWindowTarget(host.Handle,false,out rawTarget);target=MarshalInspectable<DesktopWindowTarget>.FromAbi(rawTarget);}finally{if(rawTarget!=IntPtr.Zero)Marshal.Release(rawTarget);}
        brush=compositor.CreateHostBackdropBrush();geometry=compositor.CreateRoundedRectangleGeometry();pathGeometry=compositor.CreatePathGeometry();clip=compositor.CreateGeometricClip(geometry);visual=compositor.CreateSpriteVisual();visual.Brush=brush;visual.BorderMode=CompositionBorderMode.Soft;visual.Clip=clip;target.Root=visual;
        previousOwner=GetOwner(hwnd);SetOwner(hwnd,host.Handle);
        FullscreenSurfaceVisibility.RegisterBackdrop(hwnd,host.Handle);
        var region=CreateRectRgn(0,0,0,0);try{if(GetWindowRgn(hwnd,region)>0)CopyRegion(region);}finally{DeleteObject(region);}
        }
        catch{Dispose();throw;}
    }
    internal void Update(int width,int height,double radius,double scale,double reveal,System.Windows.Media.Geometry? contour=null,bool synchronize=true)
    {
        var key=(width,height,radius,scale,reveal);
        if(lastGeometry==key&&ReferenceEquals(lastContour,contour)&&(contour==null||contour.IsFrozen)){if(synchronize)Sync();return;}
        visual.Size=new Vector2(width,height);
        if(contour==null)
        {
            geometry.Offset=Vector2.Zero;geometry.Size=new Vector2(width,(float)(height*reveal));geometry.CornerRadius=new Vector2((float)(radius*scale));clip.Geometry=geometry;
        }
        else if(contour is System.Windows.Media.RectangleGeometry rectangle&&(rectangle.Transform==null||rectangle.Transform.Value.IsIdentity))
        {
            var r=rectangle.Rect;geometry.Offset=new Vector2((float)(r.X*scale),(float)(r.Y*scale));geometry.Size=new Vector2((float)(r.Width*scale),(float)(r.Height*scale));geometry.CornerRadius=new Vector2((float)(rectangle.RadiusX*scale),(float)(rectangle.RadiusY*scale));clip.Geometry=geometry;
        }
        else
        {
            var source=CompositionGeometrySource.Create(contour,scale);
            try{pathGeometry.Path=source.CreateCompositionPath();clip.Geometry=pathGeometry;}
            catch{source.Dispose();throw;}
            var old=pathSource;pathSource=source;old?.Dispose();
        }
        lastGeometry=key;lastContour=contour;
        // A successful COM constructor does not mean the initial visual tree
        // has reached Composition. Keep the auxiliary HWND hidden until its
        // first geometry commit completes, with a finite device-loss timeout.
        if(!firstCommitStarted){firstCommitStarted=true;CommitInitialGeometry();}
        if(synchronize)Sync();
    }
    private async void CommitInitialGeometry()
    {
        // Even synthetic immediate failures must be observed after the caller
        // has stored this instance and its completed policy application.
        await Task.Yield();if(disposed)return;
        startupCancellation.CancelAfter(TimeSpan.FromMilliseconds(1500));
        try
        {
            if(diagnosticCommitFailure)throw new COMException("Synthetic initial composition commit failure.",unchecked((int)0x80004005));
            if(diagnosticCommitStall)await Task.Delay(Timeout.Infinite,startupCancellation.Token);
            else await renderer.RequestCommitAsync().AsTask(startupCancellation.Token);
            if(disposed)return;startupCancellation.CancelAfter(Timeout.Infinite);firstCommitReady=true;Sync();creationCompleted?.Invoke();
        }
        catch(Exception ex)when(ex is COMException or PlatformNotSupportedException or InvalidCastException or InvalidOperationException or ArgumentException or OperationCanceledException)
        {
            if(disposed)return;
            // Do not reuse a compositor whose initial commit failed or hung.
            // Existing targets retain their own renderer until their owner
            // receives the normal DWM/system notification and releases them.
            if(ReferenceEquals(compositor,renderer))compositor=null;
            enabled=false;try{visual.IsVisible=false;}catch(COMException){}catch(InvalidOperationException){}Sync();
            creationFailed?.Invoke(ex is OperationCanceledException?new TimeoutException("Initial native composition commit timed out.",ex):ex);
        }
    }
    internal void Enabled(bool value,bool synchronize=true){if(enabled!=value||visual.IsVisible!=value){enabled=value;visual.IsVisible=value;}if(synchronize)Sync();}
    internal void Opacity(double value)
    {
        float opacity=(float)Math.Clamp(value,0,1);
        if(disposed||retainedOpacity==opacity)return;
        visual.Opacity=opacity;retainedOpacity=opacity;
    }
    internal void Sync(Native.Rect? knownBounds=null)
    {
        if(MayFinderGlass.Measure){SyncRequests++;TotalSyncRequests++;}if(disposed||syncing)return;
        Native.Rect rect;if(knownBounds is {} bounds)rect=bounds;else if(!Native.GetWindowRect(foreground,out rect))return;
        var position=(rect.Left,rect.Top,Math.Max(1,rect.Right-rect.Left),Math.Max(1,rect.Bottom-rect.Top),enabled&&firstCommitReady&&Native.IsWindowVisible(foreground));
        if(ReferenceSyncForDiagnostics)
        {
            PositionUpdates++;TotalPositionUpdates++;
            Native.SetWindowPos(host.Handle,foreground,position.Left,position.Top,position.Item3,position.Item4,0x210u|(position.Item5?0x40u:0x80u));return;
        }
        // The WPF window is owned by this host, so Windows retains their order.
        // Reissuing identical native positions from WM_WINDOWPOSCHANGED can
        // recursively generate more owner position messages while both are idle.
        bool ordered=GetOwner(foreground)==host.Handle&&GetWindow(host.Handle,3)==foreground;
        bool sameTopmost=(Native.GetWindowLong(host.Handle,-20)&8)==(Native.GetWindowLong(foreground,-20)&8);
        if(lastPosition==position&&ordered&&sameTopmost)return;lastPosition=position;syncing=true;
        try{if(MayFinderGlass.Measure){PositionUpdates++;TotalPositionUpdates++;}if(!Native.SetWindowPos(host.Handle,foreground,position.Left,position.Top,position.Item3,position.Item4,0x210u|(position.Item5?0x40u:0x80u)))lastPosition=null;}
        finally{syncing=false;}
    }
    internal bool CopyRegion(IntPtr source)
    {
        // Copy only the coarse safety region. The compositor's retained clip
        // above owns the visible curve, including its fractional edge coverage.
        if(source==IntPtr.Zero)return false;
        var copy=CreateRectRgn(0,0,0,0);
        if(copy==IntPtr.Zero)return false;
        if(CombineRgn(copy,source,IntPtr.Zero,5)==0){DeleteObject(copy);return false;}
        if(SetWindowRgn(host.Handle,copy,true)==0){DeleteObject(copy);return false;}
        return true;
    }
    public void Dispose()
    {
        if(disposed)return;disposed=true;startupCancellation.Cancel();startupCancellation.Dispose();
        if(host!=null)FullscreenSurfaceVisibility.UnregisterBackdrop(foreground,host.Handle);
        // The constructor may fail after creating only some of these resources.
        // Release every acquired object and restore ownership even on that path.
        if(host!=null&&IsWindow(foreground)&&GetOwner(foreground)==host.Handle)SetOwner(foreground,previousOwner);
        try{if(target!=null)target.Root=null;}catch(COMException){}catch(InvalidOperationException){}
        Release(visual);Release(clip);Release(geometry);Release(pathGeometry);Release(pathSource);Release(brush);Release(target);Release(host);
    }
    private static void Release(IDisposable? resource)
    {try{resource?.Dispose();}catch(COMException){}catch(InvalidOperationException){}}
    private static IntPtr GetOwner(IntPtr hwnd)=>IntPtr.Size==8?GetWindowLongPtr(hwnd,-8):new IntPtr(Native.GetWindowLong(hwnd,-8));
    private static void SetOwner(IntPtr hwnd,IntPtr owner){if(IntPtr.Size==8)SetWindowLongPtr(hwnd,-8,owner);else Native.SetWindowLong(hwnd,-8,owner.ToInt32());}
    [StructLayout(LayoutKind.Sequential)]private struct Margins{internal int Left,Right,Top,Bottom;}
    [DllImport("dwmapi.dll")]private static extern int DwmExtendFrameIntoClientArea(IntPtr window,ref Margins margins);
    [DllImport("dwmapi.dll")]private static extern int DwmIsCompositionEnabled([MarshalAs(UnmanagedType.Bool)]out bool enabled);
    [DllImport("user32.dll")]private static extern bool IsWindow(IntPtr hwnd);
    [DllImport("user32.dll")]private static extern IntPtr GetWindow(IntPtr hwnd,uint command);
    [DllImport("user32.dll",EntryPoint="GetWindowLongPtrW")]private static extern IntPtr GetWindowLongPtr(IntPtr hwnd,int index);
    [DllImport("user32.dll",EntryPoint="SetWindowLongPtrW")]private static extern IntPtr SetWindowLongPtr(IntPtr hwnd,int index,IntPtr value);
    [DllImport("gdi32.dll")]private static extern IntPtr CreateRectRgn(int left,int top,int right,int bottom);
    [DllImport("gdi32.dll")]private static extern int CombineRgn(IntPtr destination,IntPtr first,IntPtr second,int mode);
    [DllImport("gdi32.dll")]private static extern bool DeleteObject(IntPtr value);
    [DllImport("user32.dll")]private static extern int SetWindowRgn(IntPtr window,IntPtr region,bool redraw);
    [DllImport("user32.dll")]private static extern int GetWindowRgn(IntPtr window,IntPtr region);
    [StructLayout(LayoutKind.Sequential)]private struct QueueOptions{internal int Size,ThreadType,Apartment;}
    [ComImport,Guid("29E691FA-4567-4DCA-B319-D0F207EB6807"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ICompositorDesktopInterop
    {
        void CreateDesktopWindowTarget(IntPtr window,[MarshalAs(UnmanagedType.Bool)]bool topmost,out IntPtr target);
        void EnsureOnThread(uint threadId);
    }
    [DllImport("CoreMessaging.dll")]private static extern int CreateDispatcherQueueController(QueueOptions options,out IntPtr controller);
    [DllImport("dwmapi.dll")]private static extern int DwmSetWindowAttribute(IntPtr window,int attribute,ref int value,int size);
}

