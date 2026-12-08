using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace MayBi;

// The particles of one effect, drawn once and moved by the compositor: three depth layers, each a
// retained drawing tiled twice in each direction so the fall and the wind wrap without a seam.
// Nothing is redrawn per frame and the animations ask for 30 frames a second.
internal sealed class DesktopEffectLayer:FrameworkElement
{
    internal readonly record struct Look(string Kind,int Intensity,int Speed,int Size,int Wind)
    {
        internal static Look From(Settings settings)=>new(settings.DesktopEffect,settings.DesktopEffectIntensity,settings.DesktopEffectSpeed,settings.DesktopEffectSize,settings.DesktopEffectWind);
    }

    private static readonly double[] Depths={.55,.78,1};
    private readonly List<(DrawingVisual Visual,TranslateTransform Fall,TranslateTransform Sway,double Depth)> layers=new();
    private Look look;
    private bool running;
    // The preview card is a small desktop: particles keep their size relative to a 1080-line screen.
    private readonly double referenceHeight;

    internal DesktopEffectLayer(Look look,double referenceHeight=0)
    {
        this.look=look;this.referenceHeight=referenceHeight;
        IsHitTestVisible=false;Focusable=false;ClipToBounds=true;
        foreach(double depth in Depths)
        {
            var fall=new TranslateTransform();var sway=new TranslateTransform();
            var visual=new DrawingVisual{Transform=new TransformGroup{Children={sway,fall}}};
            layers.Add((visual,fall,sway,depth));AddVisualChild(visual);
        }
        SizeChanged+=(_,_)=>Rebuild();
        IsVisibleChanged+=(_,_)=>Rebuild();
        Unloaded+=(_,_)=>Stop();
        Loaded+=(_,_)=>Rebuild();
    }

    internal bool IsRunning=>running;
    internal Look Current=>look;
    internal int ParticleCount {get;private set;}

    internal void Configure(Look next)
    {
        if(next==look)return;
        look=next;Rebuild();
    }

    // Paused layers keep nothing animating; Resume draws and starts again.
    internal void Pause(){Stop();}
    internal void Resume(){Rebuild();}

    protected override int VisualChildrenCount=>layers.Count;
    protected override Visual GetVisualChild(int index)=>layers[index].Visual;

    private void Stop()
    {
        foreach(var (_,fall,sway,_) in layers)
        {
            fall.BeginAnimation(TranslateTransform.XProperty,null);fall.BeginAnimation(TranslateTransform.YProperty,null);
            sway.BeginAnimation(TranslateTransform.XProperty,null);fall.X=fall.Y=sway.X=0;
        }
        running=false;
    }

    private void Rebuild()
    {
        Stop();ParticleCount=0;
        double width=ActualWidth,height=ActualHeight;
        bool active=IsLoaded&&IsVisible&&width>0&&height>0&&look.Kind is "Snow" or "Rain" or "Sakura"&&!Accessibility.HighContrast;
        foreach(var layer in layers)
        {
            using var dc=layer.Visual.RenderOpen();
            if(active)Draw(dc,layer.Depth,width,height);
        }
        if(active&&Motion.Enabled)Start(width,height);
    }

    private double Scale(double height)=>referenceHeight>0?height/referenceHeight:1;

    // Seconds for one screen height, and how far the wind carries a particle in that time.
    private (double Period,double Drift) Travel(double depth,double height)
    {
        double basis=look.Kind switch{"Rain"=>1.15,"Sakura"=>15,_=>13};
        double period=basis/depth/(look.Speed/100.0);
        double carry=look.Kind switch{"Rain"=>.3,"Sakura"=>.9,_=>.55};
        return (period,look.Wind/100.0*carry*height);
    }

    private void Draw(DrawingContext dc,double depth,double width,double height)
    {
        // On the small card particles stay a little larger than true scale, so they still read as snow.
        double scale=Scale(height),size=look.Size/100.0*depth*(referenceHeight>0?Math.Max(.62,scale):1);
        double area=width*height/(1920.0*1080.0)/(scale*scale);
        double density=look.Kind switch{"Rain"=>140,"Sakura"=>34,_=>120};
        int count=(int)Math.Round(Math.Clamp(density*look.Intensity/100.0*area*(referenceHeight>0?1.4:1),3,900));
        ParticleCount+=count;
        var random=new Random(HashCode.Combine(look.Kind,(int)(depth*100),(int)width,(int)height));
        var (_,drift)=Travel(depth,height);
        double alpha=.38+.5*depth;
        Brush flake=Flake(alpha);Pen streak=Streak(alpha,size);
        // A rain streak points along its path: straight down plus the wind's share.
        double angle=Math.Atan2(drift,height);
        for(int index=0;index<count;index++)
        {
            double x=random.NextDouble()*width,y=random.NextDouble()*height;
            double jitter=.7+random.NextDouble()*.6,turn=random.NextDouble()*360;
            // Four copies: the visible tile, one above it for the fall, and both again one width aside for the wind.
            for(int column=0;column<(look.Wind==0?1:2);column++)
            for(int row=0;row<2;row++)
            {
                double cx=x-(look.Wind>0?column*width:-column*width),cy=y-row*height;
                switch(look.Kind)
                {
                    case "Rain":
                        double length=(18+14*depth)*jitter*size;
                        dc.DrawLine(streak,new Point(cx,cy),new Point(cx+Math.Sin(angle)*length,cy+Math.Cos(angle)*length));
                        break;
                    case "Sakura":
                        dc.PushTransform(new MatrixTransform(Petal(cx,cy,turn,size*jitter*1.5)));
                        dc.DrawGeometry(PetalFill(alpha),null,PetalShape);
                        dc.Pop();
                        break;
                    default:
                        double radius=(1.3+1.6*depth)*jitter*size;
                        dc.DrawEllipse(flake,null,new Point(cx,cy),radius,radius);
                        break;
                }
            }
        }
    }

    private void Start(double width,double height)
    {
        foreach(var (_,fall,sway,depth) in layers)
        {
            var (period,drift)=Travel(depth,height);
            Animate(fall,TranslateTransform.YProperty,0,height,period);
            if(look.Wind!=0)
            {
                // The wind wraps on its own clock: one width at the speed the fall carries it sideways.
                double seconds=Math.Max(.5,period*width/Math.Abs(drift));
                Animate(fall,TranslateTransform.XProperty,0,look.Wind>0?width:-width,seconds);
            }
            if(look.Kind!="Rain")
            {
                // Snow and petals sway a little, each depth on its own beat.
                double reach=(look.Kind=="Sakura"?26:9)*depth*Math.Max(.35,Scale(height));
                var swing=new DoubleAnimation(-reach,reach,TimeSpan.FromSeconds(2.6+depth*1.7))
                    {AutoReverse=true,RepeatBehavior=RepeatBehavior.Forever,EasingFunction=new SineEase{EasingMode=EasingMode.EaseInOut}};
                Timeline.SetDesiredFrameRate(swing,30);swing.Freeze();sway.BeginAnimation(TranslateTransform.XProperty,swing);
            }
        }
        running=true;
    }

    private static void Animate(TranslateTransform target,DependencyProperty property,double from,double to,double seconds)
    {
        var animation=new DoubleAnimation(from,to,TimeSpan.FromSeconds(Math.Max(.2,seconds))){RepeatBehavior=RepeatBehavior.Forever};
        Timeline.SetDesiredFrameRate(animation,30);animation.Freeze();
        target.BeginAnimation(property,animation);
    }

    private static Matrix Petal(double x,double y,double turn,double size)
    {
        var matrix=Matrix.Identity;matrix.Scale(size,size*(.75+.25*Math.Cos(turn)));matrix.Rotate(turn);matrix.Translate(x,y);
        return matrix;
    }

    private static readonly Geometry PetalShape=CreatePetal();
    private static Geometry CreatePetal()
    {
        // A cherry petal: a rounded drop, narrow at the stem.
        var geometry=Geometry.Parse("M0,-6 C3.6,-5.4 5.2,-1.4 4.2,2.2 C3.4,4.8 1.2,6 0,6.4 C-1.2,6 -3.4,4.8 -4.2,2.2 C-5.2,-1.4 -3.6,-5.4 0,-6 Z");
        geometry.Freeze();return geometry;
    }

    private static readonly Dictionary<int,Brush> brushes=new();
    private static Brush Cached(int key,Func<Brush> create)
    {
        if(!brushes.TryGetValue(key,out var brush)){brush=create();brush.Freeze();brushes[key]=brush;}
        return brush;
    }
    private static Brush Flake(double alpha)=>Cached(1000+(int)(alpha*100),()=>new RadialGradientBrush(new GradientStopCollection
    {
        new(Color.FromArgb((byte)(alpha*255),255,255,255),0),new(Color.FromArgb((byte)(alpha*215),240,247,255),.55),new(Color.FromArgb(0,235,244,255),1)
    }));
    private static Brush PetalFill(double alpha)=>Cached(2000+(int)(alpha*100),()=>new LinearGradientBrush(
        Color.FromArgb((byte)(alpha*240),255,214,226),Color.FromArgb((byte)(alpha*230),244,160,186),90));
    private static Pen Streak(double alpha,double size)
    {
        var pen=new Pen(Cached(3000+(int)(alpha*100),()=>new SolidColorBrush(Color.FromArgb((byte)(alpha*150),200,222,240))),Math.Max(.6,size*1.05))
            {StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
        pen.Freeze();return pen;
    }
}
