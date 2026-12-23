using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace MayBi;

// The geometry of one capsule form beside an island of a given height. The paint, the letters and the ink are always
// the island's; only the outline, the place and the room for the content change.
internal sealed record CapsuleForm(string Shape,double IslandHeight,double Top,double Height,double Side,double LineInset)
{
    // Island: the island's own contour. Pill: round ends. Plate: almost square. Tab: hangs from the edge. Dot: the picture alone.
    internal static readonly string[] Shapes=["Island","Pill","Plate","Tab","Dot"];
    // How far from its place a moved capsule still returns to the island.
    internal const double SnapDistance=34;
    // Room for the content without the sides: the usual one, and the most a line of a song may take.
    // In the shortest capsule the time and both timer buttons still fit side by side, and every kind is equally wide.
    private const double Room=68,LongRoom=124,Shortest=102;
    internal bool Contour=>Shape=="Island";
    internal bool PictureOnly=>Shape=="Dot";
    internal double Minimum=>PictureOnly?Height:Math.Max(Shortest,Room+2*Side);
    internal double Maximum=>PictureOnly?Height:LongRoom+2*Side;
    internal CornerRadius Corners(double islandRadius)=>Shape switch
    {
        "Island"=>new(islandRadius),"Plate"=>new(8),"Tab"=>new(0,0,Math.Min(15,Height/2),Math.Min(15,Height/2)),_=>new(Height/2)
    };
    internal static CapsuleForm Beside(string shape,double island)=>shape switch
    {
        "Pill"=>new(shape,island,3,Math.Max(22,island-6),13,14),
        "Plate"=>new(shape,island,3,Math.Max(22,island-6),12,12),
        "Tab"=>new(shape,island,0,Math.Max(22,island-2),15,15),
        "Dot"=>new(shape,island,2,Math.Max(22,island-4),0,0),
        _=>new("Island",island,0,island,2*SurfaceBorder.CapsuleShoulderPadding,SurfaceBorder.CapsuleShoulderPadding+10)
    };
    // A row of the open list under the capsule.
    internal static readonly CapsuleForm Row=new("Pill",ActivityCapsuleSurface.CapsuleHeight,0,ActivityCapsuleSurface.CapsuleHeight,13,14);
    // Away from the edge nothing can hang, so the first and the fourth form become round.
    internal static CapsuleForm Free(string shape,double island)=>Beside(shape is "Plate" or "Dot"?shape:"Pill",island);
    // The distance is measured between the bodies: the island's contour brings its own shoulders.
    internal double Gap(double wanted)=>Contour?wanted-12:wanted;
}

// The share of the time that is left, as a ring that empties clockwise.
internal sealed class CapsuleRing:FrameworkElement
{
    internal const string Glyph="timer-ring";
    private Brush paint=Brushes.White;private double share=1;
    internal Brush Paint{set{if(ReferenceEquals(paint,value))return;paint=value;InvalidateVisual();}}
    internal double Share{set{double next=Math.Round(Math.Clamp(value,0,1),3);if(share==next)return;share=next;InvalidateVisual();}}
    internal CapsuleRing(){Width=Height=16;IsHitTestVisible=false;}
    protected override void OnRender(DrawingContext dc)
    {
        const double line=2.4;double side=Math.Min(ActualWidth,ActualHeight),radius=(side-line)/2;if(radius<=0)return;
        var center=new Point(ActualWidth/2,ActualHeight/2);
        dc.PushOpacity(.25);dc.DrawEllipse(null,new Pen(paint,line),center,radius,radius);dc.Pop();
        var pen=new Pen(paint,line){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
        if(share>=.995){dc.DrawEllipse(null,pen,center,radius,radius);return;}
        if(share<=0)return;
        double angle=share*Math.PI*2-Math.PI/2;var arc=new StreamGeometry();
        using(var path=arc.Open())
        {
            path.BeginFigure(new(center.X,center.Y-radius),false,false);
            path.ArcTo(new(center.X+radius*Math.Cos(angle),center.Y+radius*Math.Sin(angle)),new(radius,radius),0,share>.5,SweepDirection.Clockwise,true,false);
        }
        arc.Freeze();dc.DrawGeometry(null,pen,arc);
    }
}

// Water that sinks with the time. It stands behind the letters and is cut by the capsule's own outline.
internal sealed class CapsuleWater:FrameworkElement
{
    private Brush paint=Brushes.White;private double share=1;
    internal Func<Geometry>? Shape;
    internal Brush Paint{set{if(ReferenceEquals(paint,value))return;paint=value;InvalidateVisual();}}
    internal double Share{set{double next=Math.Round(Math.Clamp(value,0,1),3);if(share==next)return;share=next;InvalidateVisual();}}
    // It also fills the thin inset of the card, or a dark line would stay under the water.
    internal CapsuleWater(){IsHitTestVisible=false;Margin=new(-1);}
    protected override void OnRender(DrawingContext dc)
    {
        double width=ActualWidth,height=ActualHeight;if(width<=0||height<=0)return;
        bool shaped=false;
        // The outline is measured from the card, this element from the inside of its border.
        if(Shape?.Invoke() is {} outline&&VisualTreeHelper.GetParent(this) is Visual)
        {
            var card=Card();var origin=card==null?new Point():TranslatePoint(new Point(),card);
            var cut=outline.Clone();cut.Transform=new TranslateTransform(-origin.X,-origin.Y);cut.Freeze();dc.PushClip(cut);shaped=true;
        }
        double level=height*(1-share);
        dc.PushOpacity(.24);dc.DrawGeometry(paint,null,Wave(width,height,level-2.5,1.6,0));dc.Pop();
        dc.PushOpacity(.40);dc.DrawGeometry(paint,null,Wave(width,height,level,1.4,Math.PI*.8));dc.Pop();
        if(shaped)dc.Pop();
    }
    private UIElement? Card()
    {
        DependencyObject? at=this;while(at!=null&&at is not SurfaceBorder)at=VisualTreeHelper.GetParent(at);
        return at as UIElement;
    }
    private static Geometry Wave(double width,double height,double level,double rise,double phase)
    {
        var shape=new StreamGeometry();
        using(var path=shape.Open())
        {
            double Y(double x)=>level+rise*Math.Sin(phase+x/width*Math.PI*4);
            path.BeginFigure(new(0,height),true,true);
            for(double x=0;x<width;x+=3)path.LineTo(new(x,Y(x)),false,true);
            path.LineTo(new(width,Y(width)),false,true);path.LineTo(new(width,height),false,false);
        }
        shape.Freeze();return shape;
    }
}

internal static class CapsuleTimerPaint
{
    internal static readonly string[] Looks=["Ring","Drop","Line","Time"];
    private static (Color Color,Brush Brush)? line;
    private static readonly Effect glow=Frozen(new DropShadowEffect{Color=Color.FromRgb(0x7F,0xC4,0xFF),Opacity=.55,BlurRadius=6,ShadowDepth=0});
    internal static Effect Glow=>glow;
    private static Effect Frozen(Effect effect){effect.Freeze();return effect;}
    // From a deeper shade of the island's progress color to a lighter one.
    internal static Brush Line(Color color)
    {
        if(line is {} known&&known.Color==color)return known.Brush;
        byte Deep(byte channel)=>(byte)(channel*.72);byte Pale(byte channel)=>(byte)(channel+(255-channel)*.58);
        var brush=new LinearGradientBrush{StartPoint=new(0,0),EndPoint=new(1,0),GradientStops=
        {
            new(Color.FromRgb((byte)(color.R*.5),Deep(color.G),(byte)(color.B*.88)),0),new(color,.7),new(Color.FromRgb(Pale(color.R),Pale(color.G),Pale(color.B)),1)
        }};
        brush.Freeze();line=(color,brush);return brush;
    }
}
