using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MayBi;

// Retained, shaped WPF paint shared by the island, Start and MayFinder. Native
// blur belongs to the host HWND; this paint never captures the desktop.
internal static class SurfaceMaterial
{
    private static Brush Freeze(Brush brush){brush.Freeze();return brush;}
    internal static readonly Brush Glass=Freeze(new LinearGradientBrush(new GradientStopCollection
    {
        new(Color.FromArgb(35,255,255,255),0),new(Color.FromArgb(85,15,41,59),.62),new(Color.FromArgb(19,193,236,255),1)
    },new Point(0,0),new Point(1,1)));
    internal static readonly Brush GlassLens=Freeze(new LinearGradientBrush(new GradientStopCollection
    {
        new(Color.FromArgb(36,255,255,255),0),new(Color.FromArgb(32,16,42,56),.48),new(Color.FromArgb(18,255,255,255),1)
    },new Point(0,0),new Point(1,1)));
    internal static readonly Brush Dark=Freeze(new SolidColorBrush(Color.FromRgb(3,5,6)));
    internal static readonly Brush Light=Freeze(new SolidColorBrush(Colors.White));
    internal static readonly Brush GlassTile=Freeze(new SolidColorBrush(Color.FromArgb(53,21,45,61)));
    internal static readonly Brush GlassIsland=Freeze(new SolidColorBrush(Color.FromArgb(206,23,36,43)));
    internal static readonly Brush GlassReflection=Freeze(new RadialGradientBrush(new GradientStopCollection
    {
        new(Color.FromArgb(24,255,255,255),0),new(Color.FromArgb(9,255,255,255),.52),new(Colors.Transparent,1)
    }){Center=new Point(.2,0),GradientOrigin=new Point(.2,0),RadiusX=.85,RadiusY=.75});
    internal static readonly Brush GlassSideReflection=Freeze(new LinearGradientBrush(new GradientStopCollection
    {
        new(Color.FromArgb(28,255,255,255),0),new(Colors.Transparent,.2),new(Colors.Transparent,.78),new(Color.FromArgb(24,255,255,255),1)
    },new Point(0,0),new Point(1,.625)));
    internal static readonly Brush Highlight=Freeze(new LinearGradientBrush(new GradientStopCollection
    {
        new(Color.FromArgb(224,255,255,255),0),new(Color.FromArgb(55,255,255,255),.3),new(Color.FromArgb(26,255,255,255),.72),new(Color.FromArgb(80,255,255,255),1)
    },new Point(0,0),new Point(.8,1)));
    internal static Brush Resolve(string? style,bool highContrast=false)=>highContrast?SystemColors.WindowBrush:MayFinderAppearance.ResolveStyle(style,ThemeInk.SystemLight) switch{"Light"=>Light,"Dark"=>Dark,_=>Motion.SimplifyEffects?Dark:Glass};
    internal static void Edge(DrawingContext context,Geometry contour,double thickness=.75)
    {
        // The exact retained contour owns coverage; the HWND region is coarser.
        context.PushClip(contour);context.DrawGeometry(null,new Pen(Highlight,thickness*2),contour);context.Pop();
    }
}

internal sealed class SurfaceBorder:Border
{
    internal bool InlineTool {get;set;}
    // Local opt-in for a panel that needs the exact vector contour in opaque
    // themes too. Keep the standard Border renderer for all existing callers.
    internal bool InsideStroke {get;set;}
    internal bool Reflections {get;set;}=true;
    internal const double CapsuleShoulderPadding=14;
    internal bool Capsule {get;init;}
    internal bool? GlassOverride {get;init;}
    // Which liquid-glass switch this surface follows; Settings previews and inline tools follow none.
    // Activity capsules are drawn as rounded cards, so they name their switch themselves.
    internal string? Liquid {get;set;}
    // A surface that is one solid colour right now: no glass, rim or border (the network capsule).
    internal Func<bool>? Solid {get;set;}
    private string? LiquidKind=>GlassOverride!=null||InlineTool?null:Liquid??(Capsule?"Capsules":"Finder");
    private (double Width,double Height,double Radius,bool Capsule)? contourKey;
    private Geometry contour=Geometry.Empty;
    private Geometry? clippedContour;
    private Point clippedOrigin;
    private UIElement? clippedChild;
    internal Geometry Contour
    {
        get
        {
            var key=(Math.Max(1,ActualWidth),Math.Max(1,ActualHeight),CornerRadius.TopLeft,Capsule);
            if(contourKey!=key)
            {
                contourKey=key;contour=Capsule?IslandGeometry.Create(key.Item1,key.Item2,key.Item3,true):new RectangleGeometry(new Rect(0,0,key.Item1,key.Item2),key.Item3,key.Item3);
                if(!contour.IsFrozen)contour.Freeze();
            }
            return contour;
        }
    }
    private static readonly Point restGlint=new(.2,0);
    private RadialGradientBrush? glint;
    private Point lastPointer;
    private long lastGlint;
    private bool pointerSeen;
    private bool GlintEnabled=>Reflections&&GlassOverride==null&&!Accessibility.HighContrast&&App.Current?.Settings?.MayFinderStyle=="Glass"&&App.Current.Settings.ReduceMotion==false&&Motion.Enabled;
    internal Point GlintCenter=>glint?.Center??restGlint;
    internal SurfaceBorder()
    {
        MouseMove+=(_,e)=>TrackGlint(e.GetPosition(this),Environment.TickCount64);
        MouseLeave+=(_,_)=>ResetGlint();Unloaded+=(_,_)=>ResetGlint();
    }
    protected override void OnRenderSizeChanged(SizeChangedInfo info)
    {
        base.OnRenderSizeChanged(info);ClipCapsuleChild();
    }
    protected override Size ArrangeOverride(Size arrangeSize)
    {
        var result=base.ArrangeOverride(arrangeSize);ClipCapsuleChild();return result;
    }
    private void ClipCapsuleChild()
    {
        if(!Capsule||Child==null||ActualWidth<=0||ActualHeight<=0)return;
        var shape=Contour;var origin=Child.TranslatePoint(new Point(),this);
        if(ReferenceEquals(clippedContour,shape)&&ReferenceEquals(clippedChild,Child)&&clippedOrigin==origin)return;
        // Clip only the child subtree. The surface's own fill and inset edge keep
        // their original single antialiasing pass, while transparent child hit
        // boxes cannot receive input in the concave shoulder cutouts.
        var childClip=shape.Clone();childClip.Transform=new TranslateTransform(-origin.X,-origin.Y);childClip.Freeze();
        Child.Clip=childClip;clippedContour=shape;clippedOrigin=origin;clippedChild=Child;
    }
    internal bool TrackGlint(Point pointer,long timestamp)
    {
        if(!GlintEnabled||ActualWidth<=0||ActualHeight<=0){ResetGlint();return false;}
        if(pointerSeen&&(timestamp-lastGlint<34||(pointer-lastPointer).LengthSquared<4))return false;
        glint??=((RadialGradientBrush)SurfaceMaterial.GlassReflection).Clone();
        var center=new Point(Math.Clamp(pointer.X/ActualWidth,0,1),Math.Clamp(pointer.Y/ActualHeight,0,1));
        glint.Center=center;glint.GradientOrigin=center;lastPointer=pointer;lastGlint=timestamp;pointerSeen=true;
        // Repaint only accepted pointer events, including after a theme change
        // switches back from the frozen fallback. There is no idle render hook.
        InvalidateVisual();return true;
    }
    internal void ResetGlint()
    {
        pointerSeen=false;
        if(glint==null)return;glint.Center=restGlint;glint.GradientOrigin=restGlint;
    }
    private Brush? capsuleLight;
    private bool grip;
    internal void SetCapsuleLight(App app,bool draggable)
    {
        var settings=app.Settings;
        grip=draggable;capsuleLight=null;
        if(settings.CapsuleAmbient&&settings.CoverAmbient&&settings.AmbientStrength>0&&!settings.EcoMode&&!Accessibility.HighContrast)
        {
            var colors=AmbientPolicy.ColorsFor(settings,app.AmbientAudio?.CoverColors??default);
            var glow=new RadialGradientBrush(colors.Primary,Color.FromArgb(0,colors.Secondary.R,colors.Secondary.G,colors.Secondary.B))
            {
                Center=new(.35,1),GradientOrigin=new(.35,1),RadiusX=.55+settings.AmbientSpread*.45,RadiusY=1.25,
                Opacity=.65*settings.AmbientStrength
            };
            glow.Freeze();capsuleLight=glow;
        }
        InvalidateVisual();
    }
    protected override void OnRender(DrawingContext dc)
    {
        bool glass=GlassOverride??(!InlineTool&&!Motion.SimplifyEffects&&!Accessibility.HighContrast&&App.Current?.Settings?.MayFinderStyle=="Glass");
        bool liquid=LiquidKind is {} wanted&&LiquidGlass.Wanted(wanted);
        if(!glass&&!liquid&&!Capsule&&!InsideStroke&&!grip&&capsuleLight==null){base.OnRender(dc);return;}
        if(ActualWidth<=0 || ActualHeight<=0)return;
        var contour=Contour;
        if(Solid?.Invoke()==true){dc.DrawGeometry(UI.Brush("#141519"),null,contour);return;}
        if(LiquidKind is {} kind&&LiquidGlass.Wanted(kind))
        {
            LiquidGlass.Track(this);
            if(LiquidGlass.Render(this,new Rect(RenderSize),CornerRadius.TopLeft) is {} bent)
            {
                // Liquid glass: the sharp, bent wallpaper, a light veil of the usual tint for contrast, then the rim.
                var bounds=new Rect(0,0,ActualWidth,ActualHeight);
                dc.PushClip(contour);dc.DrawImage(bent,bounds);dc.Pop();
                dc.PushOpacity(LiquidGlass.Tint);dc.DrawGeometry(Background,null,contour);dc.Pop();
                if(capsuleLight!=null)dc.DrawGeometry(capsuleLight,null,contour);
                // Capsules hang from the screen edge: no bright rim along the top, so they merge with the bezel.
                if(Capsule)dc.PushClip(new RectangleGeometry(new Rect(0,2,bounds.Width,Math.Max(0,bounds.Height-2))));
                LiquidGlass.DrawRim(dc,contour,bounds);
                if(Capsule)dc.Pop();
                return;
            }
        }
        // BorderThickness still reserves the original child inset. Glass paints
        // one continuous surface and one inset edge, without Border's extra rim.
        dc.DrawGeometry(Background,null,contour);
        if(capsuleLight!=null)dc.DrawGeometry(capsuleLight,null,contour);
        if(grip)
        {
            dc.PushOpacity(IsMouseOver?1:.45);
            for(int i=-1;i<=1;i++)dc.DrawEllipse(MayFinderAppearance.Ink,null,new Point(Capsule?14:6,ActualHeight/2+4*i),1,1);
            dc.Pop();
        }
        if(!glass||!Reflections)
        {
            dc.PushClip(contour);if(Capsule)dc.PushClip(new RectangleGeometry(new Rect(0,2,ActualWidth,Math.Max(0,ActualHeight-2))));dc.DrawGeometry(null,new Pen(BorderBrush,BorderThickness.Left*2),contour);if(Capsule)dc.Pop();dc.Pop();return;
        }
        dc.PushClip(contour);
        dc.DrawRectangle(GlintEnabled?glint??SurfaceMaterial.GlassReflection:SurfaceMaterial.GlassReflection,null,new Rect(0,0,ActualWidth,ActualHeight));
        dc.DrawRectangle(SurfaceMaterial.GlassSideReflection,null,new Rect(0,0,ActualWidth,ActualHeight));dc.Pop();
        if(Capsule)dc.PushClip(new RectangleGeometry(new Rect(0,2,ActualWidth,Math.Max(0,ActualHeight-2))));
        SurfaceMaterial.Edge(dc,contour,.75);
        if(Capsule)dc.Pop();
    }
    protected override HitTestResult? HitTestCore(PointHitTestParameters parameters)
        =>!Capsule?base.HitTestCore(parameters):Contour.FillContains(parameters.HitPoint,.05,ToleranceType.Absolute)?new PointHitTestResult(this,parameters.HitPoint):null;
}
