using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;

namespace MayBi;

// The two finer looks of snow and rain, "Soft" and "Depth" (approved mockup mk45-snow). The numbers below are
// the mockup's own, per 1000 x 600 units, and hold at the default sliders. Small flakes and all drops
// come many to a picture (one picture each costs far more to draw), the near ones one by one; the compositor moves whole layers, so nothing is redrawn per frame.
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
        var random=new Random(HashCode.Combine(5,index,(int)width,(int)height));
        int count=Amount(layer.Count*share);ParticleCount+=count;int side=Math.Sign(sideways);
        double Half(Random any)=>2.2*radius*(.7+any.NextDouble()*.6);
        if(radius<3&&!layer.Blurred)
        {
            // The farthest flakes sway a few units, so a whole sheet may sway as one. Those in the middle
            // lie on two sheets with different beats.
            int sheets=layer.Radius<1.5?1:2,placed=0;
            for(int sheet=0;sheet<sheets;sheet++)
                Sheet(random,count/(double)sheets,width,height,side,reach,reach,layer.Sway,sheet*.5,
                    (canvas,any,x,y)=>canvas.Flake(x,y,Half(any),layer.Alpha),
                    (picture,place)=>contexts[placed++*3%Groups].DrawImage(picture,place));
        }
        else
        {
            var flake=Flake(layer.Alpha,2.2*radius,layer.Blurred);
            for(int i=0;i<count;i++)
            {
                double x=random.NextDouble()*width,y=random.NextDouble()*height,half=Half(random);
                foreach(var at in Copies(x,y,width,height,side,reach+layer.Sway,reach))
                    contexts[i%Groups].DrawImage(flake,new Rect(at.X-half,at.Y-half,half*2,half*2));
            }
        }
        foreach(var context in contexts)context.Close();
    }

    private void AddRain(Rain layer,int index,double width,double height,double share,double size,double speed,double wind)
    {
        double period=Loop/layer.Passes/speed,slope=wind*.3-layer.Slope,length=layer.Length*size,thick=layer.Width*size;
        var fall=Falling(period,width,height,slope*height);
        var visual=new DrawingVisual();fall.Children.Add(visual);
        var random=new Random(HashCode.Combine(11,index,(int)width,(int)height));
        // The mockup spreads its drops a little past the picture on the right and above.
        int count=Amount(layer.Count*share/(1.15*(1+length/height)));ParticleCount+=count;
        using var dc=visual.RenderOpen();
        double longest=length*1.25;
        Sheet(random,count,width,height,Math.Sign(slope),longest*Math.Abs(slope)/2+thick+1,longest/2+thick+1,0,0,
            (canvas,any,x,y)=>canvas.Drop(x,y,length*(.75+any.NextDouble()*.5),slope,thick,layer.Alpha),
            (picture,place)=>dc.DrawImage(picture,place));
    }

    // Spreads many particles over the screen as a few pictures side by side: each covers one cell and carries its
    // share of them, with room around for those at its rim. Six different pictures are enough not to see a pattern.
    private static void Sheet(Random random,double count,double width,double height,int side,double padX,double padY,double sway,double shift,
        Action<Canvas,Random,double,double> paint,Action<BitmapSource,Rect> draw)
    {
        int columns=Math.Max(1,(int)Math.Round(width/Cell)),rows=Math.Max(1,(int)Math.Round(height/Cell));
        double cellWidth=width/columns,cellHeight=height/rows,each=count/(columns*rows);
        var pictures=new BitmapSource[Math.Min(6,columns*rows)];
        for(int i=0;i<pictures.Length;i++)
        {
            var canvas=new Canvas(cellWidth+2*padX,cellHeight+2*padY);
            // The shares add up: 2.3 a cell is two in most and three in the others.
            int own=(int)Math.Floor(each*(i+1))-(int)Math.Floor(each*i);
            for(int n=0;n<own;n++)paint(canvas,random,padX+random.NextDouble()*cellWidth,padY+random.NextDouble()*cellHeight);
            pictures[i]=canvas.Picture();
        }
        double halfWidth=cellWidth/2+padX,halfHeight=cellHeight/2+padY;
        for(int row=0,at=0;row<rows;row++)for(int column=0;column<columns;column++,at++)
        {
            var picture=pictures[at<pictures.Length?at:random.Next(pictures.Length)];
            foreach(var middle in Copies((column+.5+shift)*cellWidth,(row+.5+shift)*cellHeight,width,height,side,halfWidth+sway,halfHeight))
                draw(picture,new Rect(middle.X-halfWidth,middle.Y-halfHeight,halfWidth*2,halfHeight*2));
        }
    }
    private const double Cell=240;

    // Pixels for one sheet, twice as fine as it is shown.
    private sealed class Canvas(double width,double height)
    {
        private readonly int columns=(int)Math.Ceiling(width*2),rows=(int)Math.Ceiling(height*2);
        private readonly double scaleX=Math.Ceiling(width*2)/width,scaleY=Math.Ceiling(height*2)/height;
        private byte[] data=new byte[(int)Math.Ceiling(width*2)*(int)Math.Ceiling(height*2)*4];

        internal void Flake(double x,double y,double half,double alpha)=>Paint(x-half,y-half,x+half,y+half,(px,py)=>
            (Colors.White,alpha*Along(SoftRim,Math.Sqrt((px-x)*(px-x)+(py-y)*(py-y))/half)));

        // A drop leaning along its path, its middle at x, y: a clear tail above, brightest at the round lower end.
        internal void Drop(double x,double y,double length,double slope,double thick,double alpha)
        {
            double lean=slope*length,full=length*length+lean*lean,startX=x-lean/2,startY=y-length/2,edge=thick/2+1;
            Paint(Math.Min(startX,startX+lean)-edge,startY-edge,Math.Max(startX,startX+lean)+edge,startY+length+edge,(px,py)=>
            {
                double along=Math.Clamp(((px-startX)*lean+(py-startY)*length)/full,0,1);
                double dx=px-startX-lean*along,dy=py-startY-length*along,cover=Math.Clamp((thick/2-Math.Sqrt(dx*dx+dy*dy))*2+.5,0,1);
                var (color,strength)=Streak(along);
                return(color,alpha*strength*cover);
            });
        }

        private void Paint(double left,double top,double right,double bottom,Func<double,double,(Color Color,double Alpha)> pixel)
        {
            int fromX=Math.Max(0,(int)(left*scaleX)),toX=Math.Min(columns-1,(int)(right*scaleX)),fromY=Math.Max(0,(int)(top*scaleY)),toY=Math.Min(rows-1,(int)(bottom*scaleY));
            for(int row=fromY;row<=toY;row++)for(int column=fromX;column<=toX;column++)
            {
                var (color,alpha)=pixel((column+.5)/scaleX,(row+.5)/scaleY);if(alpha<=0)continue;
                int at=(row*columns+column)*4;double rest=1-alpha;
                data[at]=(byte)Math.Round(color.B*alpha+data[at]*rest);data[at+1]=(byte)Math.Round(color.G*alpha+data[at+1]*rest);
                data[at+2]=(byte)Math.Round(color.R*alpha+data[at+2]*rest);data[at+3]=(byte)Math.Round(255*alpha+data[at+3]*rest);
            }
        }

        internal BitmapSource Picture()
        {
            var picture=BitmapSource.Create(columns,rows,96,96,PixelFormats.Pbgra32,null,data,columns*4);picture.Freeze();data=[];return picture;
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

    // Color and strength of a drop from its tail to its head.
    private static (Color Color,double Strength) Streak(double along)
    {
        Color tail=Color.FromRgb(215,228,250),body=Color.FromRgb(220,232,252),head=Color.FromRgb(240,246,255);
        var (from,to,mix,strength)=along<.75?(tail,body,along/.75,.7*along/.75):(body,head,(along-.75)/.25,.7+.3*(along-.75)/.25);
        byte Mix(byte a,byte b)=>(byte)Math.Round(a+(b-a)*mix);
        return(Color.FromRgb(Mix(from.R,to.R),Mix(from.G,to.G),Mix(from.B,to.B)),strength);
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
