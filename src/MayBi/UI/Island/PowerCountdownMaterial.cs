using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace MayBi;

internal sealed partial class PowerCountdownDrop
{
    private NativeSurfaceBackdrop? material;
    private NativeBackdropRecovery? materialRecovery;
    private Geometry? materialShape;
    private Matrix materialMatrix;
    private Size materialSize;
    private Point materialPosition;
    private double materialDpi;
    private double materialOpacity=-1;
    private bool materialAllowed;
    private Transform? materialSkinTransform;
    private static readonly DependencyPropertyDescriptor materialTransformDescriptor=DependencyPropertyDescriptor.FromProperty(RenderTransformProperty,typeof(PowerTimerSkin));
    private static readonly DependencyPropertyDescriptor materialOpacityDescriptor=DependencyPropertyDescriptor.FromProperty(OpacityProperty,typeof(System.Windows.Controls.Grid));
    private (string Style,SettingsBackdrop.Conditions Conditions)? materialPolicy,materialFailedPolicy;
    internal bool MaterialActive=>material?.MaterialActive==true;
    internal Brush MaterialFill=>((PowerTimerSkin)body.Children[0]).Fill;
    internal Brush MaterialInk=>time.Foreground;
    internal IntPtr MaterialHandle=>material?.Handle??IntPtr.Zero;
    internal string MaterialStatus {get;private set;}="Not initialized";

    private void InitializeMaterial()
    {
        FullscreenSurfaceVisibility.Register(this,()=>shape);
        materialRecovery=new NativeBackdropRecovery(Dispatcher,()=>{materialPolicy=null;materialFailedPolicy=null;RefreshMaterial();});
        var skin=(PowerTimerSkin)body.Children[0];
        materialSkinTransform=skin.RenderTransform;if(!materialSkinTransform.IsFrozen)materialSkinTransform.Changed+=RenderMaterial;
        scale.Changed+=RenderMaterial;
        materialTransformDescriptor.AddValueChanged(skin,MaterialTransformChanged);
        materialOpacityDescriptor.AddValueChanged(body,RenderMaterial);
        body.Loaded+=(_,_)=>RefreshMaterial();
        LocationChanged+=RenderMaterial;SizeChanged+=RenderMaterial;
        SourceInitialized+=(_,_)=>RefreshMaterial();
        IsVisibleChanged+=(_,_)=>
        {
            if(IsVisible)RefreshMaterial();else material?.Enabled(false);
        };
        Closed+=(_,_)=>
        {
            materialTransformDescriptor.RemoveValueChanged(skin,MaterialTransformChanged);
            materialOpacityDescriptor.RemoveValueChanged(body,RenderMaterial);
            if(materialSkinTransform is {IsFrozen:false})materialSkinTransform.Changed-=RenderMaterial;
            scale.Changed-=RenderMaterial;LocationChanged-=RenderMaterial;SizeChanged-=RenderMaterial;
            materialRecovery?.Dispose();material?.Dispose();material=null;
        };
    }

    private void MaterialTransformChanged(object? sender,EventArgs args)
    {
        if(materialSkinTransform is {IsFrozen:false})materialSkinTransform.Changed-=RenderMaterial;
        materialSkinTransform=((PowerTimerSkin)body.Children[0]).RenderTransform;
        if(!materialSkinTransform.IsFrozen)materialSkinTransform.Changed+=RenderMaterial;RenderMaterial(sender,args);
    }

    internal void RefreshMaterial()
    {
        time.Foreground=MayFinderAppearance.Ink;open.Foreground=MayFinderAppearance.Ink;
        ((PowerTimerSkin)body.Children[0]).Refresh();
        if(handle==IntPtr.Zero||disposed)return;
        string style=App.Current.Settings.MayFinderStyle;var conditions=SettingsBackdrop.ReadConditions();
        var policy=(style,conditions);
        if(materialPolicy!=policy&&materialFailedPolicy!=policy)
        {
            if(materialFailedPolicy!=null){materialFailedPolicy=null;materialRecovery?.Complete();}
            materialAllowed=style=="Glass"&&!conditions.HighContrast&&conditions.Transparency&&!conditions.EnergySaver&&!conditions.Remote&&OperatingSystem.IsWindowsVersionAtLeast(10,0,22000);
            try
            {
                if(materialAllowed&&material==null){material=new NativeSurfaceBackdrop(handle,MaterialCreationFailed,()=>materialRecovery?.Complete());materialShape=null;materialOpacity=-1;}
                MaterialStatus=materialAllowed?"Native Composition HostBackdrop clipped to the animated countdown lens; decorations retain their transparent margin.":style=="Glass"?"Shared translucent lens fallback: native backdrop unavailable or system transparency policy.":"Shared opaque "+style+" lens material.";
                materialPolicy=policy;if(!materialAllowed||material?.MaterialActive==true)materialRecovery?.Complete();
            }
            catch(Exception ex) when(ex is COMException or PlatformNotSupportedException or InvalidCastException or InvalidOperationException or ArgumentException)
            {materialPolicy=policy;MaterialCreationFailed(ex);}
        }
        RenderMaterial(this,EventArgs.Empty);
    }

    private void RenderMaterial(object? sender,EventArgs args)
    {
        try{RenderMaterialCore();}
        catch(Exception ex)when(ex is COMException or PlatformNotSupportedException or InvalidCastException or InvalidOperationException or ArgumentException){MaterialCreationFailed(ex);}
    }
    private void MaterialCreationFailed(Exception exception)
    {
        if(disposed)return;materialAllowed=false;materialFailedPolicy=materialPolicy;materialPolicy=null;
        var failed=material;material=null;failed?.Dispose();materialRecovery?.Failed();MaterialStatus="Shared translucent lens fallback after native composition failure: "+exception.Message;
    }
    private void RenderMaterialCore()
    {
        if(material==null)return;
        bool enabled=materialAllowed&&IsVisible&&!disposed;
        if(material.MaterialActive!=enabled)material.Enabled(enabled);
        if(!materialAllowed||!IsVisible||disposed||shape==Geometry.Empty||!body.IsLoaded)return;
        var skin=(PowerTimerSkin)body.Children[0];var transform=skin.TransformToAncestor(this);
        var origin=transform.Transform(new Point());var x=transform.Transform(new Point(1,0));var y=transform.Transform(new Point(0,1));
        var matrix=new Matrix(x.X-origin.X,x.Y-origin.Y,y.X-origin.X,y.Y-origin.Y,origin.X,origin.Y);
        if(!Native.GetWindowRect(handle,out var bounds))return;
        var size=new Size(bounds.Right-bounds.Left,bounds.Bottom-bounds.Top);double dpi=VisualTreeHelper.GetDpi(this).DpiScaleX;
        double opacity=body.Opacity*GlassTransparency.NativeOpacity();
        if(materialOpacity!=opacity){materialOpacity=opacity;material.Opacity(materialOpacity);}
        var position=new Point(bounds.Left,bounds.Top);
        if(materialPosition!=position){materialPosition=position;material.Sync();}
        if(ReferenceEquals(materialShape,shape)&&materialMatrix==matrix&&materialSize==size&&materialDpi==dpi)return;
        materialShape=shape;materialMatrix=matrix;materialSize=size;materialDpi=dpi;
        var contour=shape.Clone();contour.Transform=new MatrixTransform(matrix);contour.Freeze();
        // Only the backdrop host receives this coarse safety region. The WPF
        // HWND keeps its transparent margin for the existing stars and bubbles.
        var region=MayFinderGlass.GeometryRegion(contour,dpi);
        try{material.CopyRegion(region);}finally{DeleteMaterialRegion(region);}
        material.Update((int)size.Width,(int)size.Height,16,dpi,1,contour);
    }

    [DllImport("gdi32.dll",EntryPoint="DeleteObject")]private static extern bool DeleteMaterialRegion(IntPtr region);
}
