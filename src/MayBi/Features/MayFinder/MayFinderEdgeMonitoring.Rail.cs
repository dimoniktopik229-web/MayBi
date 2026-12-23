using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace MayBi;

internal sealed partial class MayFinderEdgeMonitoring
{
    private Border? railBackdrop;
    private Rect railBackdropBounds=Rect.Empty;
    private Geometry railBackdropContour=Geometry.Empty,pinHitContour=Geometry.Empty;
    private Geometry[] retainedPinContours=[];
    private bool railContourDirty,railMaterialSplit;

    internal static Border JoinedRailSurface(Settings settings)
    {
        var palette=MayFinderAppearance.For(settings);
        var surface=palette.Card(new Grid(),MayFinderEdgePolicy.JoinedRadius);
        if(palette.Style=="Glass"&&!Accessibility.HighContrast)
        {
            // Keep the glyph backing dark over both dark and white windows; the
            // separately composed part beneath it still transmits the real blur.
            surface.Tag="MayFinderPreserve";
            surface.Background=GlassTransparency.Apply(UI.Brush("#BA20262B"),settings,minimumAlpha:.72,preserveColor:true);
            if(surface is SurfaceBorder glass)glass.Reflections=false;
        }
        return surface;
    }

    private void CreateRailBackdrop()
    {
        railBackdrop=JoinedRailSurface(app.Settings);
        railBackdrop.HorizontalAlignment=HorizontalAlignment.Left;
        railBackdrop.VerticalAlignment=VerticalAlignment.Top;
        railBackdrop.IsHitTestVisible=false;railBackdrop.Focusable=false;
        railBackdrop.Visibility=Visibility.Collapsed;
        AutomationProperties.SetAutomationId(railBackdrop,"MonitoringRailBackdrop");
        root.Children.Add(railBackdrop);
        railBackdropBounds=Rect.Empty;railBackdropContour=Geometry.Empty;retainedPinContours=[];
        railContourDirty=true;
    }

    // The one native material HWND already belongs to the rail. Extend its
    // contour through the shared backing instead of putting another window
    // or another material over the pin glyphs and their local meters.
    private Geometry RefreshRailBackdrop()
    {
        Rect bounds=Rect.Empty;
        if(app.Settings.MayFinderMonitoringJoined)
            foreach(var pin in pins.Where(pin=>pin.Host==null&&!pin.Tucked&&!pin.GameSuppressed&&!pin.FullscreenMasked&&pin.Fade.Value>.000001))
                bounds.Union(new Rect(pin.RestOffset,PinSize(pin.Id)));
        if(!bounds.IsEmpty)bounds.Inflate(MayFinderEdgePolicy.JoinedPadding,MayFinderEdgePolicy.JoinedPadding);
        if(bounds==railBackdropBounds)return railBackdropContour;
        railBackdropBounds=bounds;
        if(railBackdrop!=null)
        {
            railBackdrop.Visibility=bounds.IsEmpty?Visibility.Collapsed:Visibility.Visible;
            if(!bounds.IsEmpty){railBackdrop.Margin=new(bounds.X,bounds.Y,0,0);railBackdrop.Width=bounds.Width;railBackdrop.Height=bounds.Height;}
        }
        if(bounds.IsEmpty)return Geometry.Empty;
        var geometry=new RectangleGeometry(bounds,MayFinderEdgePolicy.JoinedRadius,MayFinderEdgePolicy.JoinedRadius);geometry.Freeze();return geometry;
    }

    private static void SetRailSurface(Pin pin,bool joined)
    {
        if(pin.Tile||PinSurface(pin.Button) is not {} surface)return;
        if(joined){ClearJoinedPinSurface(pin.Button);return;}
        surface.Tag="MayFinderSurface";
        surface.Background=pin.SurfaceBackground;
        surface.BorderBrush=pin.SurfaceBorderBrush;
        // Keep the original content inset while removing only the paint.
        surface.BorderThickness=pin.SurfaceBorderThickness;
        if(surface is SurfaceBorder glass)glass.Reflections=true;
        if(surface.Child is Grid body)
            foreach(var outline in body.Children.OfType<Border>().Where(item=>AutomationProperties.GetAutomationId(item)=="MonitoringPinOutline"))
                outline.Visibility=Visibility.Visible;
    }

    private static void ClearJoinedPinSurface(Button button)
    {
        if(PinSurface(button) is not {} surface)return;
        // Prevent the theme walker from repainting this intentionally clear
        // child as an independent glass card on Loaded.
        surface.Tag="MayFinderPreserve";
        surface.Background=surface.BorderBrush=Brushes.Transparent;
        if(surface is SurfaceBorder glass)glass.Reflections=false;
        if(surface.Child is Grid body)
            foreach(var outline in body.Children.OfType<Border>().Where(item=>AutomationProperties.GetAutomationId(item)=="MonitoringPinOutline"))
                outline.Visibility=Visibility.Collapsed;
    }

    internal (bool Joined,Rect Bounds,string[] PinIds,Geometry Contour,Geometry HitContour) DiagnosticRailState()
    {
        if(!diagnostics)throw new InvalidOperationException("Rail state requires diagnostics.");
        return(app.Settings.MayFinderMonitoringJoined,railBackdropBounds,
            pins.Where(pin=>pin.Host==null&&!pin.Tucked&&!pin.GameSuppressed&&!pin.FullscreenMasked).Select(pin=>pin.Id).ToArray(),contour,pinHitContour);
    }
}
