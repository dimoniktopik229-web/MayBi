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
    internal readonly record struct Look(string Kind,int Intensity,int Speed,int Size,int Wind,string Style="Classic")
    {
        internal static Look From(Settings settings)=>new(settings.DesktopEffect,settings.DesktopEffectIntensity,settings.DesktopEffectSpeed,settings.DesktopEffectSize,settings.DesktopEffectWind,settings.DesktopEffectParticleStyle);
    }

    private static readonly double[] Depths={.55,.78,1};
    private readonly List<(DrawingVisual Visual,TranslateTransform Fall,TranslateTransform Sway,double Depth)> layers=new();
    // The finer looks of snow and rain; the three layers above stay empty while it draws.
    private readonly DesktopWeather weather=new();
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
        AddVisualChild(weather);
        SizeChanged+=(_,_)=>Rebuild();
        IsVisibleChanged+=(_,_)=>Rebuild();
        Unloaded+=(_,_)=>Stop();
        Loaded+=(_,_)=>Rebuild();
    }

    internal bool IsRunning=>running;
    // A picture of the effect: drawn once and never moved.
    internal bool Still {get;init;}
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

    protected override int VisualChildrenCount=>layers.Count+1;
    protected override Visual GetVisualChild(int index)=>index<layers.Count?layers[index].Visual:weather;

    private readonly List<Brush> pulses=new();

    private void Stop()
    {
        foreach(var (_,fall,sway,_) in layers)
        {
            fall.BeginAnimation(TranslateTransform.XProperty,null);fall.BeginAnimation(TranslateTransform.YProperty,null);
            sway.BeginAnimation(TranslateTransform.XProperty,null);sway.BeginAnimation(TranslateTransform.YProperty,null);fall.X=fall.Y=sway.X=sway.Y=0;
        }
        foreach(var brush in pulses)brush.BeginAnimation(Brush.OpacityProperty,null);
        pulses.Clear();weather.Stop();
        running=false;
    }

    internal static bool Draws(string kind)=>kind is "Snow" or "Rain" or "Sakura" or "Leaves" or "Fireflies" or "Stars" or "Fog";
    // Falling kinds wrap down a screen height; fireflies rise; stars and fog stay at their height.
    private int Vertical=>look.Kind switch{"Fireflies"=>-1,"Stars" or "Fog"=>0,_=>1};
    // Fog always drifts sideways; the others only with wind; stars never move.
    private int Sideways=>look.Kind=="Stars"?0:look.Kind=="Fog"?(look.Wind<0?-1:1):Math.Sign(look.Wind);

    private void Rebuild()
    {
        Stop();ParticleCount=0;
        double width=ActualWidth,height=ActualHeight;
        bool active=IsLoaded&&IsVisible&&width>0&&height>0&&Draws(look.Kind)&&!Accessibility.HighContrast;
        bool fine=!Still&&DesktopWeather.Draws(look);
        if(active&&fine){weather.Build(look,width,height);ParticleCount=weather.ParticleCount;}else weather.Clear();
        foreach(var layer in layers)
        {
            using var dc=layer.Visual.RenderOpen();
            if(active&&!fine)Draw(dc,layer.Depth,width,height);
        }
        if(!active||!Motion.Enabled||Still)return;
        if(fine){weather.Start();running=true;}else Start(width,height);
    }

    private double Scale(double height)=>referenceHeight>0?height/referenceHeight:1;

    // Seconds for one screen height, and how far the wind carries a particle in that time.
    private (double Period,double Drift) Travel(double depth,double height)
    {
        double basis=look.Kind switch{"Rain"=>1.15,"Sakura"=>15,"Leaves"=>12,"Fireflies"=>48,"Fog"=>90,_=>13};
        double period=basis/depth/(look.Speed/100.0);
        double carry=look.Kind switch{"Rain"=>.3,"Sakura"=>.9,"Leaves"=>1.1,"Fog"=>1,_=>.55};
        double wind=look.Kind=="Fog"?Math.Max(.25,Math.Abs(look.Wind)/100.0):look.Wind/100.0;
        return (period,wind*carry*height);
    }

    private void Draw(DrawingContext dc,double depth,double width,double height)
    {
        // On the small card particles stay a little larger than true scale, so they still read as snow.
        double scale=Scale(height),size=look.Size/100.0*depth*(referenceHeight>0?Math.Max(.62,scale):1);
        double area=width*height/(1920.0*1080.0)/(scale*scale);
        double density=look.Kind switch{"Rain"=>140,"Sakura"=>34,"Leaves"=>18,"Fireflies"=>16,"Stars"=>150,"Fog"=>2.2,_=>120};
        int count=(int)Math.Round(Math.Clamp(density*look.Intensity/100.0*area*(referenceHeight>0?1.4:1),look.Kind=="Fog"?2:3,900));
        ParticleCount+=count;
        var random=new Random(HashCode.Combine(look.Kind,(int)(depth*100),(int)width,(int)height));
        var (_,drift)=Travel(depth,height);
        double alpha=.38+.5*depth;
        Brush flake=Flake(alpha);Pen streak=Streak(alpha,size);
        // Twinkling kinds get a brush of their own per depth, so its opacity can pulse without a redraw.
        Brush? pulse=look.Kind switch
        {
            "Stars"=>new SolidColorBrush(Color.FromArgb((byte)(alpha*255),246,248,255)),
            "Fireflies"=>new RadialGradientBrush(new GradientStopCollection{new(Color.FromArgb(255,255,250,190),0),new(Color.FromArgb(150,214,240,120),.3),new(Color.FromArgb(0,180,230,90),1)}),
            "Fog"=>new RadialGradientBrush(new GradientStopCollection{new(Color.FromArgb((byte)(34+30*depth),228,234,240),0),new(Color.FromArgb((byte)(16+14*depth),220,228,236),.55),new(Color.FromArgb(0,220,228,236),1)}),
            _=>null
        };
        if(pulse!=null)pulses.Add(pulse);
        // A rain streak points along its path: straight down plus the wind's share.
        double angle=Math.Atan2(drift,height);
        int rows=Vertical==0?1:2,columns=Sideways==0?1:2;
        for(int index=0;index<count;index++)
        {
            double x=random.NextDouble()*width,y=random.NextDouble()*height;
            // Stars gather toward the top of the sky.
            if(look.Kind=="Stars")y=Math.Pow(random.NextDouble(),1.7)*height;
            double jitter=.7+random.NextDouble()*.6,turn=random.NextDouble()*360,tone=random.NextDouble(),fogY=height*(.35+.6*random.NextDouble());
            // Up to four copies: the visible tile, one a height behind it for the fall, and both again a width aside for the wind.
            for(int column=0;column<columns;column++)
            for(int row=0;row<rows;row++)
            {
                double cx=x-Sideways*column*width,cy=y-Vertical*row*height;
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
                    case "Leaves":
                        dc.PushTransform(new MatrixTransform(Petal(cx,cy,turn,size*jitter*2.3)));
                        dc.DrawGeometry(LeafFill(alpha,tone),null,LeafShape);
                        dc.Pop();
                        break;
                    case "Fireflies":
                        double glow=(5+5*depth)*jitter*size;
                        dc.DrawEllipse(pulse,null,new Point(cx,cy),glow,glow);
                        break;
                    case "Stars":
                        double star=(.55+.9*depth)*jitter*Math.Max(.7,size);
                        dc.DrawEllipse(pulse,null,new Point(cx,cy),star,star);
                        break;
                    case "Fog":
                        double cloud=width*(.28+.22*jitter);
                        dc.DrawEllipse(pulse,null,new Point(cx,fogY),cloud,cloud*(.22+.1*depth));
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
            if(Vertical!=0)Animate(fall,TranslateTransform.YProperty,0,Vertical*height,period);
            if(Sideways!=0&&drift!=0)
            {
                // The wind wraps on its own clock: one width at the speed the fall carries it sideways.
                double seconds=Math.Max(.5,period*width/Math.Abs(drift));
                Animate(fall,TranslateTransform.XProperty,0,Sideways*width,seconds);
            }
            if(look.Kind is "Snow" or "Sakura" or "Leaves" or "Fireflies")
            {
                // Snow, petals, leaves and fireflies sway a little, each depth on its own beat.
                double reach=look.Kind switch{"Sakura"=>26,"Leaves"=>40,"Fireflies"=>34,_=>9}*depth*Math.Max(.35,Scale(height));
                Swing(sway,TranslateTransform.XProperty,reach,2.6+depth*1.7);
                if(look.Kind=="Fireflies")Swing(sway,TranslateTransform.YProperty,reach*.7,3.4+depth*2.1);
            }
        }
        // Stars and fireflies breathe: each depth fades in and out on its own slow beat.
        for(int i=0;i<pulses.Count;i++)
        {
            if(look.Kind=="Fog")continue;
            var breathe=new DoubleAnimation(look.Kind=="Stars"?.45:.15,1,TimeSpan.FromSeconds((look.Kind=="Stars"?2.2:1.6)+i*1.3))
                {AutoReverse=true,RepeatBehavior=RepeatBehavior.Forever,EasingFunction=new SineEase{EasingMode=EasingMode.EaseInOut}};
            Timeline.SetDesiredFrameRate(breathe,30);pulses[i].BeginAnimation(Brush.OpacityProperty,breathe);
        }
        running=true;
    }

    private static void Swing(TranslateTransform target,DependencyProperty property,double reach,double seconds)
    {
        var swing=new DoubleAnimation(-reach,reach,TimeSpan.FromSeconds(seconds))
            {AutoReverse=true,RepeatBehavior=RepeatBehavior.Forever,EasingFunction=new SineEase{EasingMode=EasingMode.EaseInOut}};
        Timeline.SetDesiredFrameRate(swing,30);swing.Freeze();target.BeginAnimation(property,swing);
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

    private static readonly Geometry LeafShape=CreateLeaf();
    private static Geometry CreateLeaf()
    {
        // A simple autumn leaf: pointed oval with a midrib.
        var geometry=Geometry.Parse("M0,-7 C4,-4.5 4.6,2 0,7 C-4.6,2 -4,-4.5 0,-7 Z");
        geometry.Freeze();return geometry;
    }
    private static Brush LeafFill(double alpha,double tone)
    {
        // Four autumn colors from gold to rust.
        int shade=(int)(tone*4);
        Color color=shade switch{0=>Color.FromRgb(232,170,62),1=>Color.FromRgb(214,116,48),2=>Color.FromRgb(178,72,40),_=>Color.FromRgb(196,150,70)};
        return Cached(4000+shade*100+(int)(alpha*100),()=>new SolidColorBrush(Color.FromArgb((byte)(alpha*235),color.R,color.G,color.B)));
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
