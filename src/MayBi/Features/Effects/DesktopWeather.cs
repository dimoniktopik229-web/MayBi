using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;

namespace MayBi;

// The two finer looks of snow and rain, "Soft" and "Depth" (approved mockup mk45-snow). The numbers below are
// the mockup's own, per 1000 x 600 units, and hold at the default sliders. Every flake and drop is one small
// picture on a retained drawing; the compositor moves whole layers, so nothing is redrawn per frame.
internal sealed class DesktopWeather:ContainerVisual
{
    // Loops: how many of these 8-second loops a flake needs to cross the screen (small, far flakes are slower). Radius and Sway in units.
    private const double Loop=8;
    internal readonly record struct Snow(int Count,double Loops,double Radius,double Alpha,double Sway,bool Blurred=false);
    // Passes: how often a drop crosses the screen in one loop. Slope: sideways share of the fall, to the left.
    internal readonly record struct Rain(int Count,double Passes,double Length,double Alpha,double Slope,double Width);

    internal static readonly Snow[] SoftSnow=[new(230,3,1.1,.55,4),new(120,2,2,.8,8),new(46,1,3.5,.9,13)];
    internal static readonly Snow[] DepthSnow=[new(380,4,.75,.42,3),new(200,3,1.25,.6,5),new(100,2,2.1,.82,9),new(40,1,3.6,.9,14),new(9,1,11,.34,20,true)];
    internal static readonly Rain[] SoftRain=[new(120,5,24,.24,.09,.9),new(80,7,42,.42,.1,1.3),new(32,9,74,.62,.11,2)];
    internal static readonly Rain[] DepthRain=[new(220,4,15,.17,.08,.8),new(120,6,28,.26,.09,1),new(70,8,46,.44,.1,1.4),new(28,10,80,.62,.11,2.1),new(5,12,150,.2,.12,5)];

    private sealed record Drift(TranslateTransform Target,DependencyProperty Property,double To,double Seconds);
    private sealed record Swing(TranslateTransform Target,double Reach,double Seconds,double Phase);
    private readonly List<Drift> drifts=new();
    private readonly List<Swing> swings=new();

    internal static bool Draws(DesktopEffectLayer.Look look)=>look.Style!="Classic"&&(look.Kind is "Snow" or "Rain");
    internal int ParticleCount {get;private set;}

    // Every picture ends in clear pixels, so smoothing the sides of each one would only cost work.
    internal DesktopWeather(){RenderOptions.SetBitmapScalingMode(this,BitmapScalingMode.Linear);RenderOptions.SetEdgeMode(this,EdgeMode.Aliased);}

    internal void Clear(){Stop();Children.Clear();drifts.Clear();swings.Clear();ParticleCount=0;}

    internal void Build(DesktopEffectLayer.Look look,double width,double height)
    {
        Clear();
        bool depth=look.Style=="Depth",snow=look.Kind=="Snow";
        // A small picture (a settings tile) gets half as many again, or it would look empty.
        double share=width*height/600000*(width<500?1.5:1)*look.Intensity/50.0,size=look.Size/100.0,speed=look.Speed/100.0,wind=look.Wind/100.0;
        var area=new Rect(0,0,width,height);
        if(!snow)Children.Add(Shade(new SolidColorBrush(Color.FromArgb(51,12,18,30)),area));
        int index=0;
        if(snow)foreach(var layer in depth?DepthSnow:SoftSnow)AddSnow(layer,index++,width,height,share,size,speed,wind);
        else foreach(var layer in depth?DepthRain:SoftRain)AddRain(layer,index++,width,height,share,size,speed,wind);
        if(depth)
        {
            var tone=snow?Color.FromRgb(225,232,245):Color.FromRgb(200,212,232);byte thick=(byte)(snow?66:51);
            Children.Add(Shade(new LinearGradientBrush(Color.FromArgb(0,tone.R,tone.G,tone.B),Color.FromArgb(thick,tone.R,tone.G,tone.B),90),new Rect(0,height*.55,width,height*.45)));
        }
    }

    private static DrawingVisual Shade(Brush brush,Rect area)
    {
        brush.Freeze();var visual=new DrawingVisual();
        using var dc=visual.RenderOpen();dc.DrawRectangle(brush,null,area);
        return visual;
    }

    private static int Amount(double count)=>(int)Math.Round(Math.Clamp(count,2,4000));

    private void AddSnow(Snow layer,int index,double width,double height,double share,double size,double speed,double wind)
    {
        double period=Loop*layer.Loops/speed,radius=layer.Radius*size,reach=2.2*radius*1.3;
        double sideways=wind*.55*height;
        var fall=Falling(period,width,height,sideways);
        // Eight groups: two tempos, four beats each, so neighbours never sway as one sheet.
        const int Groups=8;
        var contexts=new DrawingContext[Groups];var visuals=new DrawingVisual[Groups];
        for(int g=0;g<Groups;g++)
        {
            var sway=new TranslateTransform();swings.Add(new(sway,layer.Sway,g%2==0?Loop:Loop/2,(g/2)/4.0+index*.07));
            visuals[g]=new DrawingVisual{Transform=sway};contexts[g]=visuals[g].RenderOpen();fall.Children.Add(visuals[g]);
        }
        var flake=Flake(layer.Alpha,2.2*radius,layer.Blurred);
        var random=new Random(HashCode.Combine(5,index,(int)width,(int)height));
        int count=Amount(layer.Count*share);ParticleCount+=count;
        for(int i=0;i<count;i++)
        {
            double x=random.NextDouble()*width,y=random.NextDouble()*height,half=2.2*radius*(.7+random.NextDouble()*.6);
            foreach(var at in Copies(x,y,width,height,Math.Sign(sideways),reach+layer.Sway,reach))
                contexts[i%Groups].DrawImage(flake,new Rect(at.X-half,at.Y-half,half*2,half*2));
        }
        foreach(var context in contexts)context.Close();
    }

    private void AddRain(Rain layer,int index,double width,double height,double share,double size,double speed,double wind)
    {
        double period=Loop/layer.Passes/speed,slope=wind*.3-layer.Slope,length=layer.Length*size,thick=layer.Width*size;
        var fall=Falling(period,width,height,slope*height);
        var visual=new DrawingVisual();fall.Children.Add(visual);
        var streak=Streak(layer.Alpha,length,thick,out double pad);
        double angle=Math.Atan(slope)*180/Math.PI,stretch=Math.Sqrt(1+slope*slope);
        var random=new Random(HashCode.Combine(11,index,(int)width,(int)height));
        // The mockup spreads its drops a little past the picture on the right and above.
        int count=Amount(layer.Count*share/(1.15*(1+length/height)));ParticleCount+=count;
        using var dc=visual.RenderOpen();
        for(int i=0;i<count;i++)
        {
            double x=random.NextDouble()*width,y=random.NextDouble()*height,scale=.75+random.NextDouble()*.5;
            foreach(var at in Copies(x,y,width,height,Math.Sign(slope),length*1.25*Math.Abs(slope)+thick,length*1.25+thick))
            {
                var place=Matrix.Identity;place.Scale(1,scale*stretch);place.Rotate(-angle);place.Translate(at.X,at.Y);
                dc.PushTransform(new MatrixTransform(place));
                dc.DrawImage(streak,new Rect(-thick/2-pad,-thick/2-pad,thick+2*pad,length+thick+2*pad));
                dc.Pop();
            }
        }
    }

    private ContainerVisual Falling(double period,double width,double height,double sideways)
    {
        var move=new TranslateTransform();var layer=new ContainerVisual{Transform=move};Children.Add(layer);
        drifts.Add(new(move,TranslateTransform.YProperty,height,period));
        // The wind wraps on its own clock: one width at the speed the fall carries it sideways.
        if(sideways!=0)drifts.Add(new(move,TranslateTransform.XProperty,Math.Sign(sideways)*width,Math.Max(.5,period*width/Math.Abs(sideways))));
        return layer;
    }

    // Every place a particle has to stand so that the layer can slide one screen down (and one aside) and
    // start over without anything popping in at an edge.
    private static IEnumerable<Point> Copies(double x,double y,double width,double height,int side,double marginX,double marginY)
    {
        for(int column=-2;column<=2;column++)
        {
            double left=x+column*width,right=left+side*width;
            if(Math.Max(left,right)<-marginX||Math.Min(left,right)>width+marginX||side==0&&column!=0)continue;
            for(int row=-2;row<=0;row++)
            {
                double top=y+row*height;
                if(top+height<-marginY||top>height+marginY)continue;
                yield return new(left,top);
            }
        }
    }

    internal void Start()
    {
        foreach(var drift in drifts)
        {
            var animation=new DoubleAnimation(0,drift.To,TimeSpan.FromSeconds(drift.Seconds)){RepeatBehavior=RepeatBehavior.Forever};
            Timeline.SetDesiredFrameRate(animation,30);animation.Freeze();drift.Target.BeginAnimation(drift.Property,animation);
        }
        foreach(var swing in swings)
        {
            // Out and back with a sine ease is an exact sine wave; the head start sets the beat.
            var animation=new DoubleAnimation(-swing.Reach,swing.Reach,TimeSpan.FromSeconds(swing.Seconds/2))
                {AutoReverse=true,RepeatBehavior=RepeatBehavior.Forever,EasingFunction=new SineEase{EasingMode=EasingMode.EaseInOut},BeginTime=TimeSpan.FromSeconds(-swing.Seconds*(swing.Phase%1))};
            Timeline.SetDesiredFrameRate(animation,30);animation.Freeze();swing.Target.BeginAnimation(TranslateTransform.XProperty,animation);
        }
    }

    internal void Stop()
    {
        foreach(var drift in drifts)drift.Target.BeginAnimation(drift.Property,null);
        foreach(var swing in swings)swing.Target.BeginAnimation(TranslateTransform.XProperty,null);
    }

    // Stands still as it would look after this many seconds; for pictures.
    internal void Pose(double seconds)
    {
        Stop();
        foreach(var drift in drifts)drift.Target.SetValue(drift.Property,drift.To*(seconds/drift.Seconds%1));
        foreach(var swing in swings)swing.Target.X=-swing.Reach*Math.Cos(2*Math.PI*(seconds/swing.Seconds+swing.Phase));
    }

    // White with a soft edge: how solid it is from the middle to the rim.
    private static readonly (double At,double Alpha)[] SoftRim=[(0,.98),(.4,.9),(.62,.5),(.82,.13),(1,0)],BlurredRim=[(0,.8),(.5,.6),(.8,.2),(1,0)];
    internal static BitmapSource Flake(double alpha,double half,bool blurred=false)
    {
        int side=Math.Clamp((int)Math.Ceiling(half*4),6,160);double middle=side/2.0;
        var rim=blurred?BlurredRim:SoftRim;
        return Picture(side,side,(x,y)=>
        {
            double distance=Math.Sqrt((x-middle)*(x-middle)+(y-middle)*(y-middle))/middle;
            return (Colors.White,alpha*Along(rim,distance));
        });
    }

    // A drop, standing: a clear tail above, brightest at the round lower end. Twice as fine as it is shown.
    private static BitmapSource Streak(double alpha,double length,double thick,out double pad)
    {
        pad=1;double outer=thick/2+pad;
        int width=Math.Max(3,(int)Math.Ceiling(outer*4)),height=Math.Clamp((int)Math.Ceiling((length+outer*2)*2),4,1200);
        double scaleX=outer*2/width,scaleY=(length+outer*2)/height;
        Color tail=Color.FromRgb(215,228,250),body=Color.FromRgb(220,232,252),head=Color.FromRgb(240,246,255);
        return Picture(width,height,(px,py)=>
        {
            double x=px*scaleX-outer,y=py*scaleY-outer,along=Math.Clamp(y/length,0,1);
            double off=Math.Sqrt(x*x+Math.Pow(y-Math.Clamp(y,0,length),2)),cover=Math.Clamp((thick/2-off)*2+.5,0,1);
            var (from,to,mix,strength)=along<.75?(tail,body,along/.75,.7*along/.75):(body,head,(along-.75)/.25,.7+.3*(along-.75)/.25);
            byte Mix(byte a,byte b)=>(byte)Math.Round(a+(b-a)*mix);
            return (Color.FromRgb(Mix(from.R,to.R),Mix(from.G,to.G),Mix(from.B,to.B)),alpha*strength*cover);
        });
    }

    private static double Along((double At,double Alpha)[] stops,double at)
    {
        for(int i=1;i<stops.Length;i++)if(at<=stops[i].At)
        {
            var (from,to)=(stops[i-1],stops[i]);
            return from.Alpha+(to.Alpha-from.Alpha)*(at-from.At)/(to.At-from.At);
        }
        return 0;
    }

    private static BitmapSource Picture(int width,int height,Func<double,double,(Color Color,double Alpha)> pixel)
    {
        var data=new byte[width*height*4];
        for(int y=0,at=0;y<height;y++)for(int x=0;x<width;x++,at+=4)
        {
            var (color,alpha)=pixel(x+.5,y+.5);
            data[at]=(byte)Math.Round(color.B*alpha);data[at+1]=(byte)Math.Round(color.G*alpha);data[at+2]=(byte)Math.Round(color.R*alpha);data[at+3]=(byte)Math.Round(255*alpha);
        }
        var picture=BitmapSource.Create(width,height,96,96,PixelFormats.Pbgra32,null,data,width*4);picture.Freeze();return picture;
    }
}
