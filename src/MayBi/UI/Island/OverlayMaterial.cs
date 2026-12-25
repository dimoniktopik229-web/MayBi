using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Interop;

namespace MayBi;

public sealed partial class OverlayWindow
{
    private NativeSurfaceBackdrop? islandMaterial;
    private NativeBackdropRecovery? islandMaterialRecovery;
    private HwndSource? islandMaterialSource;
    private HwndSourceHook? islandMaterialHook;
    private Geometry? islandMaterialShape;
    private Matrix islandMaterialMatrix;
    private Rect islandMaterialBoundary;
    private Size islandMaterialSize;
    private double islandMaterialDpi,islandMaterialOpacity=-1;
    private bool islandMaterialAllowed,islandMaterialDisposed,islandMaterialQueued,islandMaterialSyncQueued;
    private (string Style,SettingsBackdrop.Conditions Conditions,bool Economy)? islandMaterialPolicy,islandMaterialFailedPolicy;
    private static readonly DependencyPropertyDescriptor islandOpacityDescriptor=DependencyPropertyDescriptor.FromProperty(OpacityProperty,typeof(OverlayWindow));
    internal bool IslandMaterialActive=>islandMaterial?.MaterialActive==true&&Native.IsWindowVisible(islandMaterial.Handle);
    internal IntPtr IslandMaterialHandle=>islandMaterial?.Handle??IntPtr.Zero;
    internal string IslandMaterialStatus {get;private set;}="Not initialized";
    internal Geometry IslandMaterialContour {get;private set;}=Geometry.Empty;
    internal int IslandMaterialUpdates {get;private set;}
    internal int IslandMaterialSynchronizations {get;private set;}
    private Brush IslandMaterialFill=>IslandSkins.Active(app.Settings)?IslandSkins.Base(app.Settings.IslandStyle):ApplyGlobalIslandGlass(ModeContrastMaterial.Apply(app.Settings,Accessibility.HighContrast?SystemColors.WindowBrush:IslandPalette.CustomColors(app.Settings)?IslandPalette.Fill(app.Settings,ClosedAppearance):app.Settings.MayFinderStyle=="Glass"?(islandMaterialAllowed?SurfaceMaterial.GlassLens:SurfaceMaterial.GlassIsland):MayFinderAppearance.Island,modeBackdropLuminance));
    private Brush ApplyGlobalIslandGlass(Brush brush)=>IslandPalette.CustomColors(app.Settings)?brush:GlassTransparency.Apply(brush,app.Settings,.35);
    private double IslandMaterialDesiredOpacity=>Opacity*(ClosedAppearance?IslandPalette.CollapsedOpacity(app.Settings):1)*GlassTransparency.NativeOpacity(app.Settings);
    // Ambient colors and audio gain change the foreground paint, not the
    // native backdrop contour/position. The existing geometry, visibility,
    // window-message and recovery hooks synchronize those independently.
    private void RefreshIslandMaterialOpacity()
    {if(islandMaterial!=null && islandMaterialOpacity!=IslandMaterialDesiredOpacity)RenderIslandMaterial(this,EventArgs.Empty);}

    private void InitializeIslandMaterial()
    {
        InitializeModeContrast();
        islandMaterialRecovery=new NativeBackdropRecovery(Dispatcher,()=>{islandMaterialPolicy=null;islandMaterialFailedPolicy=null;RefreshIslandMaterial();});
        surface.ContourChanged+=IslandContourChanged;
        surface.Loaded+=IslandSurfaceLoaded;surface.Unloaded+=IslandSurfaceUnloaded;
        TrackColorDriver.EngagementChanged+=RefreshIslandSkin;TrackColorDriver.AccentChanged+=IslandAccentChanged;
        tuckSlide.Changed+=RenderIslandMaterial;
        dockBoundary.Changed+=RenderIslandMaterial;
        islandOpacityDescriptor.AddValueChanged(this,RenderIslandMaterial);
        LocationChanged+=RenderIslandMaterial;SizeChanged+=RenderIslandMaterial;
        SourceInitialized+=IslandMaterialInitialized;
        IsVisibleChanged+=IslandMaterialVisibilityChanged;DpiChanged+=IslandMaterialDpiChanged;
        Closed+=IslandMaterialClosed;
        RefreshIslandMaterial();
    }
    private void IslandContourChanged()=>RenderIslandMaterial(this,EventArgs.Empty);
    private void IslandSurfaceLoaded(object sender,RoutedEventArgs args){RefreshIslandMaterial();QueueModeContrastSample();}
    private void IslandSurfaceUnloaded(object sender,RoutedEventArgs args)=>islandMaterial?.Enabled(false);
    private void IslandMaterialInitialized(object? sender,EventArgs args)
    {
        islandMaterialSource=HwndSource.FromHwnd(hwnd);
        islandMaterialHook=(IntPtr window,int message,IntPtr wp,IntPtr lp,ref bool handled)=>
        {if(message is 0x31E or 0x31A or 0x1A)IslandMaterialWindowMessage(message,lp);return IntPtr.Zero;};
        islandMaterialSource?.AddHook(islandMaterialHook);RefreshIslandMaterial();
    }
    private void IslandMaterialVisibilityChanged(object sender,DependencyPropertyChangedEventArgs args)
    {if(IsVisible){RefreshIslandMaterial();QueueModeContrastSample();}else{islandMaterial?.Enabled(false);modeContrastDelay.Stop();}}
    private void IslandMaterialDpiChanged(object sender,DpiChangedEventArgs args)=>QueueIslandMaterial();
    private void IslandMaterialClosed(object? sender,EventArgs args)=>CleanupIslandMaterial();
    private void QueueIslandMaterial()
    {
        if(islandMaterialDisposed||Dispatcher.HasShutdownStarted)return;
        if(!Dispatcher.CheckAccess()){Dispatcher.BeginInvoke(QueueIslandMaterial);return;}
        if(islandMaterialQueued)return;islandMaterialQueued=true;
        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded,()=>
        {islandMaterialQueued=false;if(!islandMaterialDisposed)RefreshIslandMaterial();});
    }
    private void QueueIslandMaterialWindowSync()
    {
        if(islandMaterialDisposed||islandMaterialSyncQueued||Dispatcher.HasShutdownStarted)return;
        islandMaterialSyncQueued=true;
        // WPF's IsVisibleChanged precedes the HWND show operation. Synchronize
        // after WM_SHOWWINDOW/WINDOWPOSCHANGED completes, when WS_VISIBLE is final.
        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded,()=>
        {islandMaterialSyncQueued=false;if(!islandMaterialDisposed)RenderIslandMaterial(this,EventArgs.Empty);});
    }
    private void IslandMaterialWindowMessage(int message,IntPtr data)
    {
        if(message is 0x31E or 0x31A or 0x1A)
        {
            if(message==0x31E){var lost=islandMaterial;islandMaterial=null;lost?.Dispose();}
            islandMaterialRecovery?.Invalidate();return;
        }
        if(message==0x47&&data!=IntPtr.Zero)
        {
            int flags=Marshal.ReadInt32(data,2*IntPtr.Size+16);
            // Ignore pure z-order notifications from positioning the owned
            // backdrop itself; they must not create an idle synchronization loop.
            if((flags&0xc0)==0&&(flags&3)==3)return;
        }
        QueueIslandMaterialWindowSync();
    }
    private void RefreshIslandMaterial()
    {
        if(islandMaterialDisposed)return;
        // A ready-made island style is opaque: it needs no native backdrop behind it.
        string style=IslandSkins.Active(app.Settings)?"Style "+IslandSkins.Of(app.Settings):app.Settings.MayFinderStyle;var conditions=SettingsBackdrop.ReadConditions() with{HighContrast=Accessibility.HighContrast};
        // Native glass uses the shared lens; the unblurred fallback retains the
        // original readable tint. Neither changes the retained contour or content.
        var policy=(style,conditions,Motion.SimplifyEffects);
        if(hwnd!=IntPtr.Zero&&islandMaterialPolicy!=policy&&islandMaterialFailedPolicy!=policy)
        {
            if(islandMaterialFailedPolicy!=null){islandMaterialFailedPolicy=null;islandMaterialRecovery?.Complete();}
            islandMaterialAllowed=MayFinderGlass.NativeAllowed(style,true,Motion.SimplifyEffects,conditions,OperatingSystem.IsWindowsVersionAtLeast(10,0,22000));
            try
            {
                if(islandMaterialAllowed&&islandMaterial==null)
                {islandMaterial=new NativeSurfaceBackdrop(hwnd,IslandMaterialCreationFailed,()=>islandMaterialRecovery?.Complete());islandMaterialShape=null;islandMaterialOpacity=-1;}
                IslandMaterialStatus=islandMaterialAllowed?"Native HostBackdrop clipped to the original animated island contour.":style=="Glass"?"Readable glass tint fallback: system transparency policy or native backdrop unavailable.":"Opaque "+style+" island material.";
                islandMaterialPolicy=policy;if(!islandMaterialAllowed||islandMaterial?.MaterialActive==true)islandMaterialRecovery?.Complete();
            }
            catch(Exception ex)when(ex is COMException or PlatformNotSupportedException or InvalidCastException or InvalidOperationException or ArgumentException)
            {islandMaterialAllowed=false;islandMaterialPolicy=null;islandMaterialFailedPolicy=policy;islandMaterialRecovery?.Failed();IslandMaterialStatus="Readable glass tint fallback: "+ex.Message;}
        }
        RefreshIslandAppearance();RefreshIslandSkin();surface.Fill=IslandMaterialFill;RefreshVolumeFeedbackPalette();
        RenderIslandMaterial(this,EventArgs.Empty);
    }
    private void IslandMaterialCreationFailed(Exception exception)
    {
        if(islandMaterialDisposed)return;
        islandMaterialAllowed=false;islandMaterialFailedPolicy=islandMaterialPolicy;islandMaterialPolicy=null;
        var failed=islandMaterial;islandMaterial=null;failed?.Dispose();RefreshIslandAppearance();surface.Fill=IslandMaterialFill;RefreshVolumeFeedbackPalette();
        islandMaterialRecovery?.Failed();IslandMaterialStatus="Readable glass tint fallback after initial composition commit failure: "+exception.Message;
    }
    private void RenderIslandMaterial(object? sender,EventArgs args)
    {
        if(islandMaterial==null)return;
        try{var bounds=RenderIslandMaterialCore();if(islandMaterial!=null){islandMaterial.Sync(bounds);IslandMaterialSynchronizations++;}}
        catch(Exception ex)when(ex is COMException or PlatformNotSupportedException or InvalidCastException or InvalidOperationException or ArgumentException)
        {
            // Contour animation never recreates the host. A bounded background
            // retry or an explicit system change re-enters the native policy.
            islandMaterialAllowed=false;
            islandMaterialFailedPolicy=islandMaterialPolicy;
            islandMaterialPolicy=null;
            var failed=islandMaterial;islandMaterial=null;
            try{failed?.Enabled(false);}catch(COMException){}catch(InvalidOperationException){}
            try{failed?.Dispose();}catch(COMException){}catch(InvalidOperationException){}
            RefreshIslandAppearance();surface.Fill=IslandMaterialFill;RefreshVolumeFeedbackPalette();
            islandMaterialRecovery?.Failed();
            IslandMaterialStatus="Readable glass tint fallback after native composition failure: "+ex.Message;
        }
    }
    private Native.Rect? RenderIslandMaterialCore()
    {
        if(islandMaterial==null)return null;
        bool enabled=islandMaterialAllowed&&IsVisible&&!islandMaterialDisposed&&surface.IsLoaded&&surface.Contour!=Geometry.Empty&&!dockBoundary.Rect.IsEmpty;
        if(!enabled){if(islandMaterial.RequestedEnabled)islandMaterial.Enabled(false,false);return null;}
        var transform=surface.TransformToAncestor(this);
        var origin=transform.Transform(new Point());var x=transform.Transform(new Point(1,0));var y=transform.Transform(new Point(0,1));
        var matrix=new Matrix(x.X-origin.X,x.Y-origin.Y,y.X-origin.X,y.Y-origin.Y,origin.X,origin.Y);
        if(!Native.GetWindowRect(hwnd,out var bounds))return null;
        var size=new Size(Math.Max(1,bounds.Right-bounds.Left),Math.Max(1,bounds.Bottom-bounds.Top));
        double dpi=VisualTreeHelper.GetDpi(this).DpiScaleX;
        double materialOpacity=IslandMaterialDesiredOpacity;
        if(islandMaterialOpacity!=materialOpacity){islandMaterial.Opacity(materialOpacity);islandMaterialOpacity=materialOpacity;}
        bool changed=!ReferenceEquals(islandMaterialShape,surface.Contour)||islandMaterialMatrix!=matrix||islandMaterialBoundary!=dockBoundary.Rect||islandMaterialSize!=size||islandMaterialDpi!=dpi;
        if(changed)
        {
            var translated=surface.Contour.Clone();translated.Transform=new MatrixTransform(matrix);
            var contour=Geometry.Combine(translated,dockBoundary,GeometryCombineMode.Intersect,null);contour.Freeze();
            // Only the independent backdrop HWND gets a safety region. The island
            // HWND keeps its original transparent margin for the pet and particles.
            var region=MayFinderGlass.GeometryRegion(contour,dpi);
            try{if(!islandMaterial.CopyRegion(region))throw new InvalidOperationException("The island backdrop contour region could not be applied.");}finally{DeleteIslandMaterialRegion(region);}
            // Update the retained shape and enable state first, then perform
            // a single native placement check with the bounds already queried.
            islandMaterial.Update((int)size.Width,(int)size.Height,app.Settings.Radius,dpi,1,contour,synchronize:false);
            islandMaterialShape=surface.Contour;islandMaterialMatrix=matrix;islandMaterialBoundary=dockBoundary.Rect;islandMaterialSize=size;islandMaterialDpi=dpi;IslandMaterialContour=contour;
            IslandMaterialUpdates++;
        }
        if(!islandMaterial.RequestedEnabled)islandMaterial.Enabled(true,false);
        return bounds;
    }
    private void CleanupIslandMaterial()
    {
        if(islandMaterialDisposed)return;islandMaterialDisposed=true;
        CleanupModeContrast();
        surface.ContourChanged-=IslandContourChanged;tuckSlide.Changed-=RenderIslandMaterial;dockBoundary.Changed-=RenderIslandMaterial;
        surface.Loaded-=IslandSurfaceLoaded;surface.Unloaded-=IslandSurfaceUnloaded;TrackColorDriver.EngagementChanged-=RefreshIslandSkin;TrackColorDriver.AccentChanged-=IslandAccentChanged;
        islandOpacityDescriptor.RemoveValueChanged(this,RenderIslandMaterial);
        LocationChanged-=RenderIslandMaterial;SizeChanged-=RenderIslandMaterial;SourceInitialized-=IslandMaterialInitialized;
        IsVisibleChanged-=IslandMaterialVisibilityChanged;DpiChanged-=IslandMaterialDpiChanged;Closed-=IslandMaterialClosed;
        islandMaterialRecovery?.Dispose();
        if(islandMaterialHook!=null)islandMaterialSource?.RemoveHook(islandMaterialHook);
        islandMaterial?.Dispose();islandMaterial=null;
    }
    [DllImport("gdi32.dll",EntryPoint="DeleteObject")]private static extern bool DeleteIslandMaterialRegion(IntPtr region);
}
