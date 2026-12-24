using System;
using System.Windows;
using System.Windows.Media;

namespace MayBi;

internal static class IslandGeometry
{
    // The shoulders are concave: the screen edge flows into the sides of the notch.
    // A rounded rectangle with two square corners cannot produce this contour.
    public static Geometry Create(double width,double height,double radius,bool notch,double offset=0)
    {
        width=Math.Max(1,width);height=Math.Max(1,height);
        if(!notch) {var pill=new RectangleGeometry(new Rect(offset,0,width,height),Math.Min(radius,height/2),Math.Min(radius,height/2));pill.Freeze();return pill;}
        // Wider, circular shoulders: the screen edge bends into the island with no visible corner.
        double shoulder=Math.Min(IslandMockupStyle.Shoulder,height*.4);
        // An opened island (preview or panel) has the softer mockup corners.
        if(height>=180)radius=Math.Max(radius,IslandMockupStyle.CornerRadius);
        double r=Math.Min(radius,Math.Min(height-shoulder,(width-2*shoulder)/2));
        var geometry=new StreamGeometry();
        using(var c=geometry.Open())
        {
            double left=offset+shoulder,right=offset+width-shoulder;
            c.BeginFigure(new Point(offset,0),true,true);
            c.LineTo(new Point(offset+width,0),true,false);
            c.BezierTo(new Point(offset+width-shoulder*.552,0),new Point(right,shoulder*.448),new Point(right,shoulder),true,false);
            c.LineTo(new Point(right,height-r),true,false);
            c.BezierTo(new Point(right,height-r*.448),new Point(right-r*.448,height),new Point(right-r,height),true,false);
            c.LineTo(new Point(left+r,height),true,false);
            c.BezierTo(new Point(left+r*.448,height),new Point(left,height-r*.448),new Point(left,height-r),true,false);
            c.LineTo(new Point(left,shoulder),true,false);
            c.BezierTo(new Point(left,shoulder*.448),new Point(offset+shoulder*.552,0),new Point(offset,0),true,false);
        }
        geometry.Freeze();return geometry;
    }
}

internal sealed partial class IslandSurface : FrameworkElement
{
    public static readonly DependencyProperty GlassLiftProperty=DependencyProperty.Register(nameof(GlassLift),typeof(double),typeof(IslandSurface),new FrameworkPropertyMetadata(0d,FrameworkPropertyMetadataOptions.AffectsRender));
    public double GlassLift {get=>(double)GetValue(GlassLiftProperty);set=>SetValue(GlassLiftProperty,value);}
    public bool GlassStyle {get;set;}=true;
    internal bool SharedMaterial {get;set;}
    private Brush? albumBrush;
    private Color albumTint;
    public Color AlbumTint {get=>albumTint;set{if(albumTint==value)return;albumTint=value;albumBrush=new RadialGradientBrush(value,Color.FromArgb(0,value.R,value.G,value.B)){Center=new(.1,.1),GradientOrigin=new(.1,.1),RadiusX=1,RadiusY=1};albumBrush.Freeze();InvalidateVisual();}}
    // The softened cover behind the opened player. It takes the place of the cover tint and of the ambient light.
    public static readonly DependencyProperty CoverLiftProperty=DependencyProperty.Register(nameof(CoverLift),typeof(double),typeof(IslandSurface),new FrameworkPropertyMetadata(1d,FrameworkPropertyMetadataOptions.AffectsRender));
    public double CoverLift {get=>(double)GetValue(CoverLiftProperty);set=>SetValue(CoverLiftProperty,value);}
    private ImageSource? albumCover,coverBackdrop;
    internal ImageSource? AlbumCover
    {
        get=>albumCover;
        set
        {
            if(ReferenceEquals(albumCover,value))return;
            bool appears=coverBackdrop==null;albumCover=value;coverBackdrop=CoverBackdrop.Of(value);
            BeginAnimation(CoverLiftProperty,null);
            if(appears&&coverBackdrop!=null&&Motion.Enabled&&IsVisible)BeginAnimation(CoverLiftProperty,new System.Windows.Media.Animation.DoubleAnimation(0,1,TimeSpan.FromMilliseconds(220)){FillBehavior=System.Windows.Media.Animation.FillBehavior.Stop});
            InvalidateVisual();
        }
    }
    private static readonly Brush coverShade=Frozen(new LinearGradientBrush(Color.FromArgb(0,0,0,0),Color.FromArgb(80,0,0,0),90));
    private void DrawCover(DrawingContext context,Rect area)
    {
        if(coverBackdrop==null||area.IsEmpty)return;
        double side=Math.Max(area.Width,area.Height);
        context.PushOpacity(CoverLift);context.DrawImage(coverBackdrop,new Rect(area.X+(area.Width-side)/2,area.Y+(area.Height-side)/2,side,side));
        // The small controls stand at the bottom, so it is a little darker there.
        context.DrawRectangle(coverShade,null,area);context.Pop();
    }
    private static readonly Brush openedFill=Frozen(new SolidColorBrush(Color.FromArgb(242,20,21,25)));
    // An opened island is nearly solid so text and controls read as in the mockup.
    private Brush Body=>SurfaceHeight>=180 && !MayFinderAppearance.Light?openedFill:Fill;
    private double lightX=.5,lightY=.25;
    private static readonly Brush glass=Frozen(new LinearGradientBrush(new GradientStopCollection{new(Color.FromRgb(18,19,23),0),new(Color.FromRgb(8,9,12),.46),new(Color.FromRgb(1,2,3),1)},new Point(0,0),new Point(.65,1)));
    internal static Brush GlassMaterial=>glass;
    public double GlassStrength {get;set;}=1;
    private string skin=IslandSkins.Classic;
    private Brush skinAccent=Brushes.White;
    // A ready-made island style. Classic keeps every original layer below.
    public string Skin {get=>skin;set{value=IslandSkins.Normalize(value);if(skin==value)return;skin=value;InvalidateVisual();}}
    // The live island accent ("Colors from music" animates this brush in place).
    public Brush SkinAccent {get=>skinAccent;set{value??=Brushes.White;if(ReferenceEquals(skinAccent,value))return;skinAccent=value;if(skin!=IslandSkins.Classic)InvalidateVisual();}}
    private Brush material=glass;
    private string materialColor="#000000";
    private (double Width,double Height,double Radius,bool Notch,double Offset)? contourKey;
    private int updateDepth;
    private bool refreshPending;
    internal void BeginUpdate()=>updateDepth++;
    internal void EndUpdate(){if(--updateDepth==0 && refreshPending){refreshPending=false;Refresh();}}
    internal static Brush Material(string color)
    {
        var c=((SolidColorBrush)UI.Brush(color)).Color;if(c==Colors.Black)return glass;
        Color Lift(byte amount)=>Color.FromArgb(c.A,(byte)Math.Min(255,c.R+amount),(byte)Math.Min(255,c.G+amount),(byte)Math.Min(255,c.B+amount));
        return Frozen(new LinearGradientBrush(new GradientStopCollection{new(Lift(18),0),new(Lift(8),.46),new(Lift(1),1)},new Point(0,0),new Point(.65,1)));
    }
    public void SetMaterial(string color,double strength){bool same=string.Equals(materialColor,color,StringComparison.OrdinalIgnoreCase);if(same && GlassStrength==strength)return;if(!same){material=Material(color);materialColor=color;}GlassStrength=strength;InvalidateVisual();}
    private static readonly Pen edge=new(Frozen(new LinearGradientBrush(new GradientStopCollection{new(Color.FromArgb(66,255,255,255),0),new(Color.FromArgb(9,255,255,255),.4),new(Color.FromArgb(34,255,255,255),1)},new Point(0,0),new Point(1,1))),.75);
    private readonly RadialGradientBrush reflection=new(){GradientStops=new(){new(Color.FromArgb(35,232,239,255),0),new(Color.FromArgb(0,232,239,255),1)},RadiusX=.85,RadiusY=.8,Center=new(.5,.25),GradientOrigin=new(.5,.25)};
    private static Brush Frozen(Brush brush){brush.Freeze();return brush;}
    public void Light(double x,double y){if(Math.Abs(lightX-x)+Math.Abs(lightY-y)<.001)return;lightX=x;lightY=y;reflection.Center=reflection.GradientOrigin=new Point(x,y);InvalidateVisual();}
    public static readonly DependencyProperty SurfaceWidthProperty=DependencyProperty.Register(nameof(SurfaceWidth),typeof(double),typeof(IslandSurface),new FrameworkPropertyMetadata(300d,FrameworkPropertyMetadataOptions.AffectsRender,Changed));
    public static readonly DependencyProperty SurfaceHeightProperty=DependencyProperty.Register(nameof(SurfaceHeight),typeof(double),typeof(IslandSurface),new FrameworkPropertyMetadata(44d,FrameworkPropertyMetadataOptions.AffectsRender,Changed));
    public double SurfaceWidth {get=>(double)GetValue(SurfaceWidthProperty);set=>SetValue(SurfaceWidthProperty,value);}
    public double SurfaceHeight {get=>(double)GetValue(SurfaceHeightProperty);set=>SetValue(SurfaceHeightProperty,value);}
    public double Radius {get;set;}=22;
    // The live island follows the liquid-glass switch; previews in Settings leave this empty.
    internal string? Liquid {get;set;}
    public bool Notch {get;set;}=true;
    // Text is being read on the island (a notice): it gets the dense body of an opened panel.
    public bool Reading {get=>reading;set{if(reading==value)return;reading=value;InvalidateVisual();}}
    private bool reading;
    public static readonly DependencyProperty FillProperty=DependencyProperty.Register(nameof(Fill),typeof(Brush),typeof(IslandSurface),new FrameworkPropertyMetadata(Brushes.Black,FrameworkPropertyMetadataOptions.AffectsRender));
    public Brush Fill {get=>(Brush)GetValue(FillProperty);set=>SetValue(FillProperty,value);}
    public Geometry Contour {get;private set;}=Geometry.Empty;
    public event Action? ContourChanged;
    private static void Changed(DependencyObject d,DependencyPropertyChangedEventArgs e)=>((IslandSurface)d).Refresh();
    protected override void OnRenderSizeChanged(SizeChangedInfo info) {base.OnRenderSizeChanged(info);Refresh();}
    public void Refresh()
    {
        if(updateDepth>0){refreshPending=true;return;}
        var key=(SurfaceWidth,SurfaceHeight,Radius,Notch,Math.Max(0,(ActualWidth-SurfaceWidth)/2));
        if(contourKey!=key){contourKey=key;Contour=IslandGeometry.Create(key.SurfaceWidth,key.SurfaceHeight,key.Radius,key.Notch,key.Item5);ContourChanged?.Invoke();}
        InvalidateVisual();
    }
    // Raised only when the look itself changes, never for size or pointer light.
    internal event Action? PaintChanged;
    private (Brush Fill,string Skin,Brush Accent,Brush? Album,bool Glass,double Strength)? paintKey;
    // The same body as the closed island on another shape, for a capsule beside it. The music glow stays on the island.
    internal void PaintBeside(DrawingContext context,Geometry shape,Rect bounds)
    {
        if(Accessibility.HighContrast){context.DrawGeometry(SystemColors.WindowBrush,new Pen(SystemColors.WindowTextBrush,1),shape);return;}
        if(skin!=IslandSkins.Classic){IslandSkins.Paint(context,skin,shape,bounds,true,0,skinAccent);return;}
        context.DrawGeometry(Fill,null,shape);
        if(!GlassStyle||Motion.SimplifyEffects)return;
        context.PushClip(shape);context.PushOpacity(.45*GlassStrength);
        if(!SharedMaterial)context.DrawGeometry(material,null,shape);
        context.Pop();context.Pop();
    }
    protected override void OnRender(DrawingContext context)
    {
        var painted=(Fill,skin,skinAccent,albumBrush,GlassStyle,GlassStrength);
        if(paintKey!=painted){paintKey=painted;if(PaintChanged!=null)Dispatcher.BeginInvoke(()=>PaintChanged?.Invoke());}
        if(Accessibility.HighContrast)
        {
            // The dock text uses WindowText; keep its painted material opaque and paired.
            context.DrawGeometry(SystemColors.WindowBrush,new Pen(SystemColors.WindowTextBrush,1),Contour);
            return;
        }
        if(skin!=IslandSkins.Classic)
        {
            var bounds=new Rect(Math.Max(0,(ActualWidth-SurfaceWidth)/2),0,SurfaceWidth,SurfaceHeight);
            IslandSkins.Paint(context,skin,Contour,bounds,Notch,GlassLift,skinAccent);
            context.PushClip(Contour);
            if(coverBackdrop!=null)DrawCover(context,bounds);
            else{if(albumBrush!=null && !Motion.SimplifyEffects)context.DrawRectangle(albumBrush,null,bounds);DrawAmbient(context);}
            context.Pop();
            return;
        }
        if(Liquid is {} kind&&LiquidGlass.Wanted(kind)&&!Contour.Bounds.IsEmpty)
        {
            LiquidGlass.Track(this);
            var area=Contour.Bounds;
            if(LiquidGlass.Render(this,area,Radius) is {} bent)
            {
                // Liquid glass: the sharp, bent wallpaper, a light veil of the island colour, the ambient light, then the rim.
                context.PushClip(Contour);context.DrawImage(bent,area);
                bool opened=Reading||SurfaceHeight>=180;context.PushOpacity(opened?Math.Max(LiquidGlass.Tint,.92):LiquidGlass.Tint);context.DrawGeometry(Body,null,Contour);
                if(albumBrush!=null&&coverBackdrop==null&&!Motion.SimplifyEffects)context.DrawRectangle(albumBrush,null,area);
                context.Pop();
                if(coverBackdrop!=null)DrawCover(context,area);else DrawAmbient(context);
                context.Pop();
                // An island joined to the screen edge has no outline at all.
                if(!Notch)LiquidGlass.DrawRim(context,Contour,area);
                return;
            }
        }
        context.DrawGeometry(Body,null,Contour);
        context.PushClip(Contour);
        DrawCover(context,new Rect(Math.Max(0,(ActualWidth-SurfaceWidth)/2),0,SurfaceWidth,SurfaceHeight));
        // Cover colours (off by default) tint the plain island too, not only the glass one.
        if(!GlassStyle && albumBrush!=null && coverBackdrop==null && !Motion.SimplifyEffects)context.DrawRectangle(albumBrush,null,new Rect(Math.Max(0,(ActualWidth-SurfaceWidth)/2),0,SurfaceWidth,SurfaceHeight));
        if(GlassStyle && !Motion.SimplifyEffects){context.PushOpacity((.45+.55*GlassLift)*GlassStrength);
        if(!SharedMaterial && coverBackdrop==null)context.DrawGeometry(material,null,Contour);
        var rect=new Rect(Math.Max(0,(ActualWidth-SurfaceWidth)/2),0,SurfaceWidth,SurfaceHeight);
        if(albumBrush!=null && coverBackdrop==null)context.DrawRectangle(albumBrush,null,rect);
        context.DrawRectangle(reflection,null,rect);
        // An island joined to the screen edge has no outline and no light line.
        if(!Notch){if(SharedMaterial)SurfaceMaterial.Edge(context,Contour);else context.DrawGeometry(null,edge,Contour);}
        context.Pop();}
        if(coverBackdrop==null)DrawAmbient(context);
        context.Pop();
    }
    protected override HitTestResult? HitTestCore(PointHitTestParameters parameters)
        =>Contour.FillContains(parameters.HitPoint)?new PointHitTestResult(this,parameters.HitPoint):null;
}
