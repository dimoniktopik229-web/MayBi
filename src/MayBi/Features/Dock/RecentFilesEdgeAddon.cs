using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;

namespace MayBi;

// Optional separately placed arrow. Uses the coordinator's existing visibility
// events; shell Recent is read only after a user opens the arrow.
internal sealed class RecentFilesEdgeAddon:StableWindow
{
    private readonly MayDockCoordinator coordinator;private readonly App app;private readonly IMayDockSurfaceSettings settings;
    private readonly Button button;private readonly Border shell;private ContextMenu? menu;private Rect positioned=Rect.Empty;private string edge="";private string appearanceKey="";
    internal RecentFilesEdgeAddon(MayDockCoordinator coordinator,App app,IMayDockSurfaceSettings settings)
    {
        this.coordinator=coordinator;this.app=app;this.settings=settings;Title=Localization.Text("Recent files");WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;AllowsTransparency=true;Background=Brushes.Transparent;ShowInTaskbar=false;ShowActivated=false;Topmost=true;WindowStartupLocation=WindowStartupLocation.Manual;
        button=UI.CaptionButton("Recent files",OpenFiles);button.MinWidth=0;button.MinHeight=0;button.Padding=new(3);button.Margin=new(0);button.BorderThickness=new(0);button.Background=Brushes.Transparent;
        shell=new SurfaceBorder{CornerRadius=new(12),Background=MayFinderAppearance.Capsule,BorderBrush=MayFinderAppearance.Line,BorderThickness=new(.7),Child=button};Content=shell;
        MayFinderGlass.Attach(this,12);SourceInitialized+=(_,_)=>{var hwnd=new WindowInteropHelper(this).Handle;Native.SetWindowLong(hwnd,-20,Native.GetWindowLong(hwnd,-20)|0x08000080);};
        button.PreviewMouseRightButtonUp+=(_,e)=>{ShowPlacementMenu();e.Handled=true;};
        Closed+=(_,_)=>{if(menu!=null)menu.IsOpen=false;menu=null;};
    }
    internal static PlacementMode Placement(string edge)=>edge switch{"Left"=>PlacementMode.Right,"Right"=>PlacementMode.Left,"Top"=>PlacementMode.Bottom,_=>PlacementMode.Top};
    private void ShowPlacementMenu()
    {
        var popup=new ContextMenu{PlacementTarget=button,Placement=Placement(edge)};
        void Add(string label,string target,string? side=null)
        {
            var item=new MenuItem{Header=Localization.Text(label),IsCheckable=true,IsChecked=settings.MayDockRecentAddonEdge==target&&(side==null||settings.MayDockRecentDockSide==side)};
            item.Click+=(_,_)=>{settings.MayDockRecentAddonEdge=target;if(side!=null)settings.MayDockRecentDockSide=side;app.ChangeSettings();};popup.Items.Add(item);
        }
        Add("Start of dock","Dock","Start");Add("End of dock","Dock","End");
        popup.Items.Add(new Separator());
        foreach(string target in DockPlacement.Edges)Add(target,target);
        button.ContextMenu=popup;popup.IsOpen=true;
    }
    internal static Rect Bounds(Rect work,string edge,double scale)
    {
        double w=(edge is "Left" or "Right"?28:46)*scale,h=(edge is "Left" or "Right"?46:28)*scale,gap=8*scale;
        return new(edge=="Left"?work.Left+gap:edge=="Right"?work.Right-w-gap:work.Left+(work.Width-w)*.31,
            edge=="Top"?work.Top+gap:edge=="Bottom"?work.Bottom-h-gap:work.Top+(work.Height-h)*.26,w,h);
    }
    internal void Reconcile(DockDisplaySnapshot display,VisibilitySnapshot snapshot,bool library)
    {
        string next=settings.MayDockRecentAddonEdge;var bounds=Bounds(display.WorkArea,next,display.Scale);
        bool hidden=library||DockPlacement.GameBlocked(snapshot,display.Id)||snapshot.FullscreenManaged&&snapshot.Monitor==display.Id&&!snapshot.FullscreenRevealed;
        if(hidden){if(menu!=null)menu.IsOpen=false;if(IsVisible)Hide();return;}
        if(next!=edge){edge=next;button.Content=RecentFilesArrowVisual.Create(edge,15,MayFinderAppearance.Ink);}
        Width=bounds.Width/display.Scale;Height=bounds.Height/display.Scale;string look=$"{MayFinderAppearance.EffectiveStyle}/{Accessibility.HighContrast}/{Motion.SimplifyEffects}/{GlassTransparency.Level(app.Settings)}/{GlassTransparency.PaletteKey(app.Settings)}";
        if(look!=appearanceKey){appearanceKey=look;shell.Background=MayFinderAppearance.Capsule;shell.BorderBrush=MayFinderAppearance.Line;MayFinderGlass.Apply(this);}
        if(!IsVisible)Show();if(positioned!=bounds){var handle=new WindowInteropHelper(this).EnsureHandle();Native.SetWindowPos(handle,new IntPtr(-1),(int)Math.Round(bounds.X),(int)Math.Round(bounds.Y),(int)Math.Round(bounds.Width),(int)Math.Round(bounds.Height),0x10);positioned=bounds;MayFinderGlass.Shape(this);}
    }
    private async void OpenFiles()
    {
        if(menu?.IsOpen==true){menu.IsOpen=false;return;}
        var popup=new ContextMenu{PlacementTarget=button,Placement=Placement(edge),MaxHeight=480,MinWidth=225,MaxWidth=350,Background=MayFinderAppearance.Surface,Foreground=MayFinderAppearance.Ink};menu=popup;
        var loading=new MenuItem{Header=Localization.Text("Loading recent files…"),IsEnabled=false};popup.Items.Add(loading);popup.Closed+=(_,_)=>{if(ReferenceEquals(menu,popup))menu=null;};popup.IsOpen=true;
        if(coordinator.Fixture){loading.Header=Localization.Text("No recent local files.");return;}
        try{var files=await DockRecentFiles.ReadAsync();if(!popup.IsOpen)return;popup.Items.Clear();if(files.Length==0)popup.Items.Add(new MenuItem{Header=Localization.Text("No recent local files."),IsEnabled=false});foreach(var file in files){var item=new MenuItem{Header=file.Name.Length>48?file.Name[..45]+"…":file.Name,ToolTip=file.Target,Icon=Icons.Create("file-text",14,MayFinderAppearance.Ink)};item.Click+=(_,_)=>coordinator.Open(file);popup.Items.Add(item);}}
        catch{if(popup.IsOpen)loading.Header=Localization.Text("Recent files could not be read.");}
    }
}

internal static class RecentFilesArrowVisual
{
    internal const double DepthFraction=.62;
    private static readonly Geometry Glyph=CreateGlyph();

    private static Geometry CreateGlyph()
    {
        var geometry=Geometry.Parse("M 3.5,6.5 L 7,3 L 10.5,6.5 M 7,3 L 7,9.2 M 4,11.1 L 10,11.1");
        geometry.Freeze();
        return geometry;
    }

    internal static FrameworkElement Create(string edge,double size,Brush ink)
    {
        var path=new Path
        {
            Data=Glyph,Width=14,Height=14,Stroke=ink,StrokeThickness=1.35,
            StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,StrokeLineJoin=PenLineJoin.Round
        };
        return new Viewbox
        {
            Child=path,Width=size,Height=size,IsHitTestVisible=false,
            RenderTransformOrigin=new(.5,.5),RenderTransform=new RotateTransform(edge switch{"Top"=>180,"Left"=>90,"Right"=>-90,_=>0})
        };
    }

    internal static Geometry Tail(bool horizontal,bool atStart,double axis,double cross,double length,double depth,double extension,double radius)
    {
        double join=axis+(atStart?extension:length-extension);
        double direction=atStart?-1:1;
        double overlap=Math.Min(12,(length-extension)/2);
        double tip=Math.Max(.5,extension-.5);
        double shoulder=Math.Min(5,tip/3);
        double inset=depth*(1-DepthFraction)/2;
        double corner=Math.Min(Math.Min(radius,6),Math.Min(depth*DepthFraction/2,(tip-shoulder)/2));
        Point At(double u,double v)=>horizontal?new(join+direction*u,cross+v):new(cross+v,join+direction*u);
        var shape=new StreamGeometry();
        using(var path=shape.Open())
        {
            path.BeginFigure(At(-overlap,inset/2),true,true);
            path.BezierTo(At(-overlap/3,inset/2),At(0,inset),At(shoulder,inset),true,true);
            path.LineTo(At(tip-corner,inset),true,true);
            path.QuadraticBezierTo(At(tip,inset),At(tip,inset+corner),true,true);
            path.LineTo(At(tip,depth-inset-corner),true,true);
            path.QuadraticBezierTo(At(tip,depth-inset),At(tip-corner,depth-inset),true,true);
            path.LineTo(At(shoulder,depth-inset),true,true);
            path.BezierTo(At(0,depth-inset),At(-overlap/3,depth-inset/2),At(-overlap,depth-inset/2),true,true);
        }
        shape.Freeze();
        return shape;
    }
}
