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
    // Panels are dense near-black glass (mockups A and C2).
    internal static readonly Brush Glass=Freeze(new LinearGradientBrush(new GradientStopCollection
    {
        new(Color.FromArgb(206,30,32,38),0),new(Color.FromArgb(218,20,21,25),.62),new(Color.FromArgb(224,17,18,22),1)
    },new Point(0,0),new Point(1,1)));
    internal static readonly Brush GlassLens=Freeze(new LinearGradientBrush(new GradientStopCollection
    {
        new(Color.FromArgb(34,255,255,255),0),new(Color.FromArgb(36,16,22,28),.5),new(Color.FromArgb(48,14,18,24),1)
    },new Point(.5,0),new Point(.5,1)));
    internal static readonly Brush Dark=Freeze(new SolidColorBrush(Color.FromRgb(3,5,6)));
    internal static readonly Brush Light=Freeze(new SolidColorBrush(Colors.White));
    internal static readonly Brush GlassTile=Freeze(new SolidColorBrush(Color.FromArgb(22,255,255,255)));
    internal static readonly Brush GlassIsland=Freeze(new SolidColorBrush(Color.FromArgb(206,23,36,43)));
    // A soft glow under the top edge, where light enters the glass.
    internal static readonly Brush GlassReflection=Freeze(new RadialGradientBrush(new GradientStopCollection
    {
        new(Color.FromArgb(26,255,255,255),0),new(Color.FromArgb(9,255,255,255),.55),new(Colors.Transparent,1)
    }){Center=new Point(.5,0),GradientOrigin=new Point(.5,0),RadiusX=.9,RadiusY=.7});
    // A faint lift along the left and right edges, so the slab has sides.
    internal static readonly Brush GlassSideReflection=Freeze(new LinearGradientBrush(new GradientStopCollection
    {
        new(Color.FromArgb(16,255,255,255),0),new(Colors.Transparent,.12),new(Colors.Transparent,.88),new(Color.FromArgb(12,255,255,255),1)
    },new Point(0,.5),new Point(1,.5)));
    // The edge is a faint line, brightest at the top left (mockups A and C2).
    internal static readonly Brush Highlight=Freeze(new LinearGradientBrush(new GradientStopCollection
    {
        new(Color.FromArgb(46,255,255,255),0),new(Color.FromArgb(14,255,255,255),.3),new(Color.FromArgb(6,255,255,255),.72),new(Color.FromArgb(16,255,255,255),1)
    },new Point(0,0),new Point(.8,1)));
    // A fine grain, as frosted glass has, so large panels do not look like flat plastic.
    internal static readonly Brush Grain=Noise();
    private static Brush Noise()
    {
        const int size=96;var pixels=new byte[size*size*4];var random=new Random(7);
        for(int i=0;i<pixels.Length;i+=4){byte v=(byte)(random.Next(2)==0?0:255);pixels[i]=v;pixels[i+1]=v;pixels[i+2]=v;pixels[i+3]=(byte)random.Next(0,8);}
        var image=System.Windows.Media.Imaging.BitmapSource.Create(size,size,96,96,PixelFormats.Bgra32,null,pixels,size*4);image.Freeze();
        return Freeze(new ImageBrush(image){TileMode=TileMode.Tile,Viewport=new Rect(0,0,size,size),ViewportUnits=BrushMappingMode.Absolute,Stretch=Stretch.None});
    }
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
    // The grip sits inside the body, clear of the curved edge that starts at the shoulder.
    internal const double CapsuleGripX=CapsuleShoulderPadding+6;
    private bool capsule;
    internal bool Capsule
    {
        get=>capsule;
        set
        {
            if(capsule==value)return;capsule=value;
            if(!value&&Child!=null)Child.Clip=null;
            clippedContour=null;ClipCapsuleChild();InvalidateVisual();
        }
    }
    // A panel that hangs from the MayFinder strip: the outline of a capsule, the material of a panel.
    internal bool Hanging {get;set;}
    // The closed island this capsule hangs beside: while set, the capsule wears its paint instead of its own.
    internal Func<IslandSurface?>? Beside {get;set;}
    internal bool? GlassOverride {get;init;}
    // Which liquid-glass switch this surface follows; Settings previews and inline tools follow none.
    // Activity capsules are drawn as rounded cards, so they name their switch themselves.
    internal string? Liquid {get;set;}
    private string? LiquidKind=>GlassOverride!=null||InlineTool?null:Liquid??(Capsule?"Capsules":"Finder");
    private (double Width,double Height,double Radius,double Bottom,bool Capsule)? contourKey;
    private Geometry contour=Geometry.Empty;
    private Geometry? clippedContour;
    private Point clippedOrigin;
    private UIElement? clippedChild;
    // A MayFinder strip draws its own outline, which may run past the window or stop at the island.
    private Geometry? shape,edge;
    internal void SetShape(Geometry? fill,Geometry? outline){shape=fill;edge=outline;InvalidateVisual();}
    // How much of the material is left: 0 leaves only the content, for a clear MayFinder.
    private double material=1;
    internal double Material {get=>material;set{if(Math.Abs(material-value)<.001)return;material=value;InvalidateVisual();}}
    // A soft darkening from the top that keeps a clear strip readable over a motley wallpaper.
    private double shade;
    internal double Shade {get=>shade;set{if(Math.Abs(shade-value)<.001)return;shade=value;InvalidateVisual();}}
    internal Geometry Contour
    {
        get
        {
            if(shape!=null)return shape;
            var key=(Math.Max(1,ActualWidth),Math.Max(1,ActualHeight),CornerRadius.TopLeft,CornerRadius.BottomLeft,Capsule||Hanging);
            if(contourKey!=key)
            {
                contourKey=key;contour=Outline(key.Item1,key.Item2,CornerRadius,Capsule||Hanging);
            }
            return contour;
        }
    }
    internal static Geometry Outline(double width,double height,CornerRadius corners,bool capsule)
    {
        Geometry outline=capsule?IslandGeometry.Create(width,height,corners.TopLeft,true):corners.TopLeft==0&&corners.BottomLeft>0?HangingTab(width,height,corners.BottomLeft):new RectangleGeometry(new Rect(0,0,width,height),corners.TopLeft,corners.TopLeft);
        if(!outline.IsFrozen)outline.Freeze();return outline;
    }
    // Square at the screen edge above, round below.
    private static Geometry HangingTab(double width,double height,double radius)
    {
        radius=Math.Min(radius,Math.Min(width,height)/2);var tab=new StreamGeometry();var corner=new Size(radius,radius);
        using(var path=tab.Open())
        {
            path.BeginFigure(new(0,0),true,true);path.LineTo(new(width,0),true,false);path.LineTo(new(width,height-radius),true,false);
            path.ArcTo(new(width-radius,height),corner,0,false,SweepDirection.Clockwise,true,false);path.LineTo(new(radius,height),true,false);
            path.ArcTo(new(0,height-radius),corner,0,false,SweepDirection.Clockwise,true,false);
        }
        return tab;
    }
    private static readonly Point restGlint=new(.5,0);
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
    internal Brush? CapsuleLight=>capsuleLight;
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
        if(shape==null&&material>=1&&shade<=0){Paint(dc);return;}
        if(ActualWidth<=0||ActualHeight<=0)return;
        // One nearly clear layer keeps the whole surface under the pointer.
        dc.DrawGeometry(Touch,null,Contour);
        if(shade>0)
        {
            var dark=new LinearGradientBrush(Color.FromArgb((byte)(shade*150),0,0,0),Colors.Transparent,90);dark.Freeze();
            dc.DrawRectangle(dark,null,new Rect(0,0,ActualWidth,ActualHeight));
        }
        if(material<=.004)return;
        dc.PushOpacity(material);Paint(dc);dc.Pop();
    }
    private static readonly Brush Touch=UI.Brush("#01000000");
    private void Paint(DrawingContext dc)
    {
        bool glass=GlassOverride??(!InlineTool&&!Motion.SimplifyEffects&&!Accessibility.HighContrast&&App.Current?.Settings?.MayFinderStyle=="Glass");
        bool liquid=LiquidKind is {} wanted&&LiquidGlass.Wanted(wanted);
        if(!glass&&!liquid&&!Capsule&&!InsideStroke&&!grip&&capsuleLight==null&&Beside?.Invoke()==null){base.OnRender(dc);return;}
        if(ActualWidth<=0 || ActualHeight<=0)return;
        var contour=Contour;var island=Beside?.Invoke();
        if(LiquidKind is {} kind&&LiquidGlass.Wanted(kind))
        {
            LiquidGlass.Track(this);
            if(LiquidGlass.Render(this,new Rect(RenderSize),CornerRadius.TopLeft) is {} bent)
            {
                // Liquid glass: the sharp, bent wallpaper, a light veil of the usual tint for contrast, then the rim.
                var bounds=new Rect(0,0,ActualWidth,ActualHeight);
                dc.PushClip(contour);dc.DrawImage(bent,bounds);dc.Pop();
                dc.PushOpacity(LiquidGlass.Tint);dc.DrawGeometry(island?.Fill??Background,null,contour);dc.Pop();
                if(capsuleLight!=null)dc.DrawGeometry(capsuleLight,null,contour);
                // Capsules hang from the screen edge: no bright rim along the top, so they merge with the bezel.
                if(Capsule)dc.PushClip(new RectangleGeometry(new Rect(0,2,bounds.Width,Math.Max(0,bounds.Height-2))));
                LiquidGlass.DrawRim(dc,contour,bounds);
                if(Capsule)dc.Pop();
                return;
            }
        }
        if(island!=null)
        {
            island.PaintBeside(dc,contour,new Rect(0,0,ActualWidth,ActualHeight));
            if(edge!=null)DrawStripEdge(dc,contour);
            if(capsuleLight!=null)dc.DrawGeometry(capsuleLight,null,contour);
            return;
        }
        if(edge!=null)
        {
            dc.DrawGeometry(Background,null,contour);if(glass)dc.DrawGeometry(SurfaceMaterial.Grain,null,contour);
            DrawStripEdge(dc,contour);return;
        }
        // BorderThickness still reserves the original child inset. Glass paints
        // one continuous surface and one inset edge, without Border's extra rim.
        dc.DrawGeometry(Background,null,contour);
        if(glass)dc.DrawGeometry(SurfaceMaterial.Grain,null,contour);
        if(capsuleLight!=null)dc.DrawGeometry(capsuleLight,null,contour);
        if(grip)
        {
            dc.PushOpacity(IsMouseOver?1:.45);
            for(int i=-1;i<=1;i++)dc.DrawEllipse(MayFinderAppearance.Ink,null,new Point(Capsule?CapsuleGripX:6,ActualHeight/2+4*i),1,1);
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
    private void DrawStripEdge(DrawingContext dc,Geometry contour)
    {
        if(Accessibility.HighContrast){dc.PushClip(contour);dc.DrawGeometry(null,new Pen(SystemColors.WindowTextBrush,2),edge);dc.Pop();return;}
        dc.PushClip(contour);dc.DrawGeometry(null,new Pen(StripEdge,1.5),edge);dc.Pop();
    }
    private static readonly Brush StripEdge=UI.Brush("#2EFFFFFF");
    protected override HitTestResult? HitTestCore(PointHitTestParameters parameters)
        =>!Capsule?base.HitTestCore(parameters):Contour.FillContains(parameters.HitPoint,.05,ToleranceType.Absolute)?new PointHitTestResult(this,parameters.HitPoint):null;
}
