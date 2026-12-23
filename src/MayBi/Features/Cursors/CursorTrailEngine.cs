using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

// The trail itself, with no window of its own: it is told where the pointer is and when a button
// goes down, moves its particles on a clock of its own and draws into any DrawingContext. Positions
// are world pixels (physical screen pixels for the real trail, DIPs for the settings preview), and
// every size is multiplied by the DPI factor of the display it was made on, so the trail looks the
// same on a 100 % and a 200 % screen. Everything is time-based, so 30, 60 and 120 frames a second
// draw the same trail, only more smoothly.
internal sealed class CursorTrailEngine
{
    private struct Sample {internal double X,Y,T,Scale;internal bool Start;}
    private struct Particle {internal double X,Y,VX,VY,Born,Life,Size,Rotation,Spin,Gravity,Drag,Grow,Scale,Seed;internal Color Color;internal TrailShape Shape;}
    private struct Wave {internal double X,Y,Born,Scale,Life,Delay;internal TrailClick Kind;internal bool Secondary;}

    internal const int MaxParticles=700;
    private const int MaxSamples=512;
    // A pointer that moves this far between two frames was moved by software (or crossed to a far
    // display); the trail breaks there instead of drawing a straight streak across the screen.
    private const double JumpDistance=900;

    private readonly List<Sample> samples=new();
    private readonly Particle[] particles=new Particle[MaxParticles];
    private int count;
    private readonly List<Wave> waves=new();
    private readonly Random random;
    private CursorTrailLook look;
    private double emitCarry,clock=double.NaN;
    private Point? last;
    private double lastTime;

    internal CursorTrailEngine(CursorTrailLook look,int seed=17){this.look=look;random=new Random(seed);}

    internal CursorTrailLook Look
    {
        get=>look;
        set{if(ReferenceEquals(value,look))return;look=value;brushes.Clear();}
    }

    internal int ParticleCount=>count;
    internal int SampleCount=>samples.Count;
    internal int WaveCount=>waves.Count;
    // Something is still on screen; when false the window can stop drawing until the pointer moves.
    internal bool Active=>samples.Count>0||count>0||waves.Count>0;

    internal void Clear(){samples.Clear();count=0;waves.Clear();last=null;emitCarry=0;}

    // The pointer stopped being followed (hidden, paused or jumped): the next move starts a new stroke.
    internal void Lift(){last=null;emitCarry=0;}

    internal void Move(Point point,double now,double scale)
    {
        if(!double.IsFinite(point.X)||!double.IsFinite(point.Y))return;
        scale=Math.Clamp(scale,.5,4);
        bool start=last==null;
        if(last is Point previous)
        {
            double dx=point.X-previous.X,dy=point.Y-previous.Y,distance=Math.Sqrt(dx*dx+dy*dy);
            if(distance<.35*scale)return;
            if(distance>JumpDistance*scale)start=true;
            else
            {
                double elapsed=Math.Max(1/240.0,now-lastTime);
                Emit(previous,point,lastTime,now,scale,distance,dx/elapsed,dy/elapsed);
            }
        }
        if(start)emitCarry=0;
        samples.Add(new Sample{X=point.X,Y=point.Y,T=now,Scale=scale,Start=start});
        if(samples.Count>MaxSamples)samples.RemoveRange(0,samples.Count-MaxSamples);
        last=point;lastTime=now;
        if(double.IsNaN(clock))clock=now;
    }

    // A button went down at the pointer. The secondary button uses the far end of the palette.
    internal void Click(Point point,double now,double scale,bool secondary)
    {
        if(look.Click==TrailClick.None||!double.IsFinite(point.X)||!double.IsFinite(point.Y))return;
        scale=Math.Clamp(scale,.5,4);
        if(double.IsNaN(clock))clock=now;
        switch(look.Click)
        {
            case TrailClick.Ring:waves.Add(new Wave{X=point.X,Y=point.Y,Born=now,Scale=scale,Life=.5,Kind=TrailClick.Ring,Secondary=secondary});break;
            case TrailClick.Pulse:waves.Add(new Wave{X=point.X,Y=point.Y,Born=now,Scale=scale,Life=.42,Kind=TrailClick.Pulse,Secondary=secondary});break;
            case TrailClick.Ripple:
                for(int ring=0;ring<3;ring++)waves.Add(new Wave{X=point.X,Y=point.Y,Born=now,Delay=ring*.09,Scale=scale,Life=.55,Kind=TrailClick.Ring,Secondary=secondary});
                break;
            case TrailClick.Burst:
                waves.Add(new Wave{X=point.X,Y=point.Y,Born=now,Scale=scale,Life=.2,Kind=TrailClick.Pulse,Secondary=secondary});
                var preset=look.Preset;
                var shape=preset.Kind==TrailKind.Particles?preset.Shape:preset.Kind==TrailKind.Comet?TrailShape.Twinkle:TrailShape.Spark;
                int pieces=(int)Math.Clamp(16*Math.Sqrt(look.Density),8,30);
                double size=Math.Max(3*look.Size,preset.Kind==TrailKind.Particles?look.Width*.8:look.Width*.6);
                for(int index=0;index<pieces;index++)
                {
                    double angle=(index+random.NextDouble()*.6)/pieces*Math.PI*2,speed=(300+random.NextDouble()*240)*scale*Math.Sqrt(look.Size);
                    var color=secondary?look.At(.75+random.NextDouble()*.25,now):look.At(random.NextDouble()*.6,now);
                    Spawn(point.X,point.Y,now,scale,Math.Cos(angle)*speed,Math.Sin(angle)*speed,shape,size*(.7+random.NextDouble()*.6),.38+random.NextDouble()*.25,
                        shape==TrailShape.Confetti||preset.Gravity>0?Math.Max(preset.Gravity,300):0,3.4,0,color);
                }
                break;
        }
    }

    // Moves particles and lets old parts of the trail go.
    internal void Step(double now)
    {
        double dt=double.IsNaN(clock)?0:Math.Clamp(now-clock,0,.1);clock=now;
        int kept=0;
        for(int index=0;index<count;index++)
        {
            var p=particles[index];
            if(now-p.Born>=p.Life)continue;
            if(dt>0)
            {
                p.VY+=p.Gravity*p.Scale*dt;
                double keep=Math.Exp(-p.Drag*dt);p.VX*=keep;p.VY*=keep;
                p.X+=p.VX*dt;p.Y+=p.VY*dt;p.Rotation+=p.Spin*dt;
            }
            particles[kept++]=p;
        }
        count=kept;
        // The oldest sample is kept while the next one is still young, so the tail can be cut
        // between them and shortens smoothly instead of in sample-sized jumps.
        double cutoff=now-look.Life;
        int old=0;
        while(old+1<samples.Count&&samples[old+1].T<=cutoff&&!samples[old+1].Start)old++;
        // A stroke that ended long ago goes as a whole.
        while(old<samples.Count&&samples[old].T<=cutoff&&(old+1>=samples.Count||samples[old+1].Start))old++;
        if(old>0)samples.RemoveRange(0,old);
        if(samples.Count>0&&!samples[0].Start){var first=samples[0];first.Start=true;samples[0]=first;}
        waves.RemoveAll(wave=>now-wave.Born>=wave.Delay+wave.Life);
    }

    private void Emit(Point from,Point to,double fromTime,double toTime,double scale,double distance,double vx,double vy)
    {
        var preset=look.Preset;
        if(preset.Kind is not (TrailKind.Particles or TrailKind.Comet))return;
        double spacing=Math.Max(2.5,preset.Spacing*scale*Math.Sqrt(look.Size)/Math.Max(.25,look.Density));
        emitCarry+=distance;
        int made=0;
        while(emitCarry>=spacing&&made<90)
        {
            emitCarry-=spacing;made++;
            double along=1-emitCarry/distance;
            double x=from.X+(to.X-from.X)*along,y=from.Y+(to.Y-from.Y)*along,born=fromTime+(toTime-fromTime)*along;
            if(preset.Kind==TrailKind.Comet)
            {
                double angle=random.NextDouble()*Math.PI*2,speed=preset.Speed*scale*(.3+random.NextDouble());
                Spawn(x+(random.NextDouble()-.5)*look.Width*scale,y+(random.NextDouble()-.5)*look.Width*scale,born,scale,Math.Cos(angle)*speed,Math.Sin(angle)*speed,
                    preset.Shape,Math.Max(2.5,look.Width*.42)*(.6+random.NextDouble()*.6),look.Life*(.8+random.NextDouble()*.8),0,preset.Drag,0,look.At(random.NextDouble()*.5,born));
                continue;
            }
            double size=look.Width*(.65+random.NextDouble()*.7);
            if(preset.Snap)
            {
                double grid=Math.Max(3,look.Width*1.15)*scale;
                x=Math.Round(x/grid)*grid;y=Math.Round(y/grid)*grid;size=look.Width;
            }
            else{double jitter=look.Width*.35*scale;x+=(random.NextDouble()-.5)*jitter;y+=(random.NextDouble()-.5)*jitter;}
            double direction=random.NextDouble()*Math.PI*2,push=preset.Speed*scale*(.35+random.NextDouble()*.65);
            Spawn(x,y,born,scale,Math.Cos(direction)*push+vx*preset.Inherit,Math.Sin(direction)*push+vy*preset.Inherit,preset.Shape,size,
                look.Life*(.7+random.NextDouble()*.6),preset.Gravity,preset.Drag,preset.Grow,look.Colors[random.Next(look.Colors.Length)]);
        }
    }

    private void Spawn(double x,double y,double born,double scale,double vx,double vy,TrailShape shape,double size,double life,double gravity,double drag,double grow,Color color)
    {
        if(count>=MaxParticles||life<=0)return;
        var preset=look.Preset;
        particles[count++]=new Particle
        {
            X=x,Y=y,VX=vx,VY=vy,Born=born,Life=life,Size=size*scale,Scale=scale,Gravity=gravity,Drag=drag,Grow=grow,Color=color,Shape=shape,
            Rotation=random.NextDouble()*360,Spin=(random.NextDouble()*2-1)*preset.Spin*57.3,Seed=random.NextDouble()*Math.PI*2
        };
    }

    // The area that holds everything drawn now, with room for glow; Empty when nothing is drawn.
    internal Rect Bounds()
    {
        double left=double.MaxValue,top=double.MaxValue,right=double.MinValue,bottom=double.MinValue;
        void Add(double x,double y,double reach)
        {
            left=Math.Min(left,x-reach);top=Math.Min(top,y-reach);right=Math.Max(right,x+reach);bottom=Math.Max(bottom,y+reach);
        }
        double ribbon=Math.Max(4,look.Width*(2+2*look.Preset.Glow));
        foreach(var sample in samples)Add(sample.X,sample.Y,ribbon*sample.Scale+8);
        for(int index=0;index<count;index++){var p=particles[index];Add(p.X,p.Y,p.Size*(2.5+Math.Max(0,p.Grow))+30*p.Scale);}
        foreach(var wave in waves)Add(wave.X,wave.Y,64*wave.Scale*look.Size);
        if(left==double.MaxValue)return Rect.Empty;
        return new Rect(left,top,right-left,bottom-top);
    }

    // ---- Drawing -------------------------------------------------------------------------------

    internal void Render(DrawingContext dc,double now)
    {
        if(look.Kind is TrailKind.Ribbon or TrailKind.Comet or TrailKind.Lightning)
        {
            var strokes=Strokes(now);
            if(look.Preset.Glow>0)foreach(var stroke in strokes)DrawStroke(dc,stroke,now,true);
            DrawParticles(dc,now);
            foreach(var stroke in strokes)DrawStroke(dc,stroke,now,false);
        }
        else DrawParticles(dc,now);
        DrawWaves(dc,now);
    }

    private readonly record struct PathPoint(double X,double Y,double U,double Scale);

    // Each stroke, newest point first, smoothed with a Catmull-Rom curve and cut at the tail.
    private List<List<PathPoint>> Strokes(double now)
    {
        var result=new List<List<PathPoint>>();
        double cutoff=now-look.Life;
        int end=samples.Count;
        while(end>0)
        {
            int begin=end-1;
            while(begin>0&&!samples[begin].Start)begin--;
            var raw=new List<PathPoint>();
            for(int index=end-1;index>=begin;index--)
            {
                var sample=samples[index];
                double age=(now-sample.T)/Math.Max(.01,look.Life);
                if(sample.T<cutoff)
                {
                    // Cut the tail where it is exactly as old as the trail is long.
                    if(raw.Count==0)break;
                    var newer=raw[^1];var newerSample=samples[index+1];
                    double span=newerSample.T-sample.T,share=span>0?(newerSample.T-cutoff)/span:0;
                    raw.Add(new(newer.X+(sample.X-newer.X)*share,newer.Y+(sample.Y-newer.Y)*share,1,sample.Scale));
                    break;
                }
                raw.Add(new(sample.X,sample.Y,Math.Clamp(age,0,1),sample.Scale));
            }
            if(raw.Count>=2)result.Add(Smooth(raw));
            end=begin;
        }
        return result;
    }

    private static List<PathPoint> Smooth(List<PathPoint> raw)
    {
        var smooth=new List<PathPoint>(raw.Count*3);
        for(int index=0;index<raw.Count-1;index++)
        {
            var p0=raw[Math.Max(0,index-1)];var p1=raw[index];var p2=raw[index+1];var p3=raw[Math.Min(raw.Count-1,index+2)];
            double length=Math.Sqrt((p2.X-p1.X)*(p2.X-p1.X)+(p2.Y-p1.Y)*(p2.Y-p1.Y));
            int steps=(int)Math.Clamp(length/(5*p1.Scale),1,12);
            for(int step=0;step<steps;step++)
            {
                double t=step/(double)steps,t2=t*t,t3=t2*t;
                double x=.5*(2*p1.X+(-p0.X+p2.X)*t+(2*p0.X-5*p1.X+4*p2.X-p3.X)*t2+(-p0.X+3*p1.X-3*p2.X+p3.X)*t3);
                double y=.5*(2*p1.Y+(-p0.Y+p2.Y)*t+(2*p0.Y-5*p1.Y+4*p2.Y-p3.Y)*t2+(-p0.Y+3*p1.Y-3*p2.Y+p3.Y)*t3);
                smooth.Add(new(x,y,p1.U+(p2.U-p1.U)*t,p1.Scale+(p2.Scale-p1.Scale)*t));
            }
        }
        smooth.Add(raw[^1]);
        return smooth;
    }

    private void DrawStroke(DrawingContext dc,List<PathPoint> path,double now,bool glow)
    {
        var head=path[0];
        // The fade runs from the head to the point farthest from it, so a curled trail still fades along its length.
        var far=path[^1];double farthest=0;
        foreach(var point in path)
        {
            double d=(point.X-head.X)*(point.X-head.X)+(point.Y-head.Y)*(point.Y-head.Y);
            if(d>farthest){farthest=d;far=point;}
        }
        double strength=glow?.22*Math.Min(1.4,look.Preset.Glow):1;
        Brush fill=Fade(new Point(head.X,head.Y),new Point(far.X,far.Y),Math.Sqrt(farthest),now,strength);
        double widen=glow?2.2+1.6*look.Preset.Glow:1;
        if(look.Kind==TrailKind.Lightning)
        {
            var jitter=new Random((int)(now/.045));
            var geometry=new StreamGeometry();
            using(var context=geometry.Open())
            {
                context.BeginFigure(new Point(head.X,head.Y),false,false);
                for(int index=1;index<path.Count;index++)
                {
                    var point=path[index];
                    var (nx,ny)=Normal(path,index);
                    double reach=(index==path.Count-1?0:(jitter.NextDouble()-.5)*2)*look.Width*point.Scale*(2.2+3*point.U);
                    context.LineTo(new Point(point.X+nx*reach,point.Y+ny*reach),true,true);
                }
            }
            geometry.Freeze();
            var pen=new Pen(fill,Math.Max(.8,look.Width*head.Scale*widen)){LineJoin=PenLineJoin.Round,StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
            dc.DrawGeometry(null,pen,geometry);
            return;
        }
        dc.DrawGeometry(fill,null,Ribbon(path,widen));
        if(!glow&&look.Kind==TrailKind.Comet&&now-samples[^1].T<look.Life*.6)
        {
            double radius=look.Width*head.Scale*1.5;
            var color=look.At(0,now);
            var core=new RadialGradientBrush(new GradientStopCollection
            {
                new(Color.FromArgb((byte)(look.Opacity*255),255,255,255),0),new(WithAlpha(color,look.Opacity*.85),.35),new(WithAlpha(color,0),1)
            });
            core.Freeze();
            dc.DrawEllipse(core,null,new Point(head.X,head.Y),radius,radius);
        }
    }

    private static (double X,double Y) Normal(List<PathPoint> path,int index)
    {
        var before=path[Math.Max(0,index-1)];var after=path[Math.Min(path.Count-1,index+1)];
        double tx=before.X-after.X,ty=before.Y-after.Y,length=Math.Sqrt(tx*tx+ty*ty);
        if(length<1e-6)return(0,1);
        return(-ty/length,tx/length);
    }

    // A tapering band: wide and round at the head, a point at the tail.
    private Geometry Ribbon(List<PathPoint> path,double widen)
    {
        int n=path.Count;
        var left=new Point[n];var right=new Point[n];
        for(int index=0;index<n;index++)
        {
            var point=path[index];var (nx,ny)=Normal(path,index);
            double half=Math.Max(.15,look.Width*point.Scale*widen*Math.Pow(1-point.U,.85)*.5);
            left[index]=new Point(point.X+nx*half,point.Y+ny*half);right[index]=new Point(point.X-nx*half,point.Y-ny*half);
        }
        var head=path[0];var (hx,hy)=Normal(path,0);
        double radius=Math.Max(.15,look.Width*head.Scale*widen*.5);
        // Forward is a quarter turn back from the normal.
        var front=new Point(head.X+hy*radius,head.Y-hx*radius);
        var geometry=new StreamGeometry{FillRule=FillRule.Nonzero};
        using(var context=geometry.Open())
        {
            context.BeginFigure(left[0],true,true);
            for(int index=1;index<n;index++)context.LineTo(left[index],false,false);
            for(int index=n-1;index>=0;index--)context.LineTo(right[index],false,false);
            context.ArcTo(front,new Size(radius,radius),0,false,SweepDirection.Clockwise,false,false);
            context.ArcTo(left[0],new Size(radius,radius),0,false,SweepDirection.Clockwise,false,false);
        }
        geometry.Freeze();
        return geometry;
    }

    private Brush Fade(Point head,Point tail,double length,double now,double strength)
    {
        if(length<2)
        {
            var solid=new SolidColorBrush(WithAlpha(look.At(0,now),look.Opacity*strength));solid.Freeze();return solid;
        }
        var stops=new GradientStopCollection(6);
        for(int index=0;index<=5;index++)
        {
            double u=index/5.0;
            stops.Add(new GradientStop(WithAlpha(look.At(u,now),look.Opacity*strength*Math.Pow(1-u,1.15)),u));
        }
        var brush=new LinearGradientBrush(stops,head,tail){MappingMode=BrushMappingMode.Absolute};
        brush.Freeze();
        return brush;
    }

    private static Color WithAlpha(Color color,double alpha)=>Color.FromArgb((byte)Math.Round(Math.Clamp(alpha,0,1)*255),color.R,color.G,color.B);

    private void DrawParticles(DrawingContext dc,double now)
    {
        for(int index=0;index<count;index++)
        {
            var p=particles[index];
            double age=Math.Clamp((now-p.Born)/p.Life,0,1);
            if(now<p.Born)continue;
            double alpha=look.Opacity*Math.Pow(1-age,1.35);
            if(p.Shape==TrailShape.Twinkle||p.Shape==TrailShape.Star)alpha*=.62+.38*Math.Sin(p.Seed+(now-p.Born)*18);
            if(alpha<=.01)continue;
            double radius=p.Grow!=0?p.Size*Math.Max(.08,1+p.Grow*age):p.Size*(1-.55*age);
            if(radius<=.05)continue;
            var center=new Point(p.X,p.Y);
            switch(p.Shape)
            {
                case TrailShape.Circle:dc.DrawEllipse(Solid(p.Color,alpha),null,center,radius*.5,radius*.5);break;
                case TrailShape.Glow:dc.DrawEllipse(Glow(p.Color,alpha),null,center,radius,radius);break;
                case TrailShape.Square:dc.DrawRectangle(Solid(p.Color,alpha),null,new Rect(p.X-radius*.5,p.Y-radius*.5,radius,radius));break;
                case TrailShape.Spark:
                {
                    double speed=Math.Sqrt(p.VX*p.VX+p.VY*p.VY),length=Math.Max(radius*1.6,speed*.04),thickness=Math.Max(.8,radius*.45);
                    double angle=Math.Atan2(p.VY,p.VX)*180/Math.PI;
                    var matrix=Matrix.Identity;matrix.Rotate(angle);matrix.Translate(p.X,p.Y);
                    dc.PushTransform(new MatrixTransform(matrix));
                    dc.DrawRoundedRectangle(Solid(p.Color,alpha),null,new Rect(-length,-thickness*.5,length,thickness),thickness*.5,thickness*.5);
                    dc.Pop();
                    break;
                }
                case TrailShape.Bubble:
                    Shape(dc,BubbleShape,Solid(p.Color,alpha*.18),RingPen(p.Color,alpha),p.X,p.Y,radius*.6,0,1);
                    dc.DrawEllipse(Solid(Colors.White,alpha*.8),null,new Point(p.X-radius*.22,p.Y-radius*.22),radius*.1,radius*.1);
                    break;
                case TrailShape.Confetti:
                    Shape(dc,ConfettiShape,Solid(p.Color,alpha),null,p.X,p.Y,radius*.55,p.Rotation,Math.Cos(p.Seed+(now-p.Born)*11));
                    break;
                default:
                    Shape(dc,p.Shape switch
                    {
                        TrailShape.Star=>StarShape,TrailShape.Twinkle=>TwinkleShape,TrailShape.Heart=>HeartShape,TrailShape.Petal=>PetalShape,_=>FlakeShape
                    },Solid(p.Color,alpha),null,p.X,p.Y,radius*.55,p.Shape==TrailShape.Heart?p.Rotation%40-20:p.Rotation,1);
                    break;
            }
        }
    }

    private static void Shape(DrawingContext dc,Geometry shape,Brush? fill,Pen? pen,double x,double y,double size,double rotation,double squash)
    {
        var matrix=Matrix.Identity;matrix.Scale(size,size*(Math.Abs(squash)<.08?.08*Math.Sign(squash==0?1:squash):squash));matrix.Rotate(rotation);matrix.Translate(x,y);
        dc.PushTransform(new MatrixTransform(matrix));
        dc.DrawGeometry(fill,pen,shape);
        dc.Pop();
    }

    private void DrawWaves(DrawingContext dc,double now)
    {
        foreach(var wave in waves)
        {
            double progress=(now-wave.Born-wave.Delay)/wave.Life;
            if(progress<0||progress>=1)continue;
            double eased=1-Math.Pow(1-progress,3),size=look.Size*wave.Scale;
            var color=look.At(wave.Secondary?1:0,now);
            if(wave.Kind==TrailClick.Pulse)
            {
                double radius=(7+24*eased)*size;
                dc.DrawEllipse(Glow(color,look.Opacity*(1-progress)),null,new Point(wave.X,wave.Y),radius,radius);
                continue;
            }
            double ring=(5+34*eased)*size,thickness=(3.4*(1-progress)+.7)*size;
            var pen=new Pen(Solid(color,look.Opacity*Math.Pow(1-progress,1.2)),thickness);pen.Freeze();
            dc.DrawEllipse(null,pen,new Point(wave.X,wave.Y),ring,ring);
        }
    }

    // Brushes and pens are shared between frames: alpha is rounded to 1/32 so a few dozen cover everything.
    private readonly Dictionary<long,Freezable> brushes=new();
    private static long Key(int kind,Color color,double alpha)=>((long)kind<<40)|((long)Math.Round(Math.Clamp(alpha,0,1)*32)<<24)|((long)color.R<<16)|((long)color.G<<8)|color.B;
    private Brush Solid(Color color,double alpha)
    {
        long key=Key(1,color,alpha);
        if(brushes.TryGetValue(key,out var cached))return (Brush)cached;
        var brush=new SolidColorBrush(WithAlpha(color,Math.Round(Math.Clamp(alpha,0,1)*32)/32));brush.Freeze();Remember(key,brush);return brush;
    }
    private Brush Glow(Color color,double alpha)
    {
        long key=Key(2,color,alpha);
        if(brushes.TryGetValue(key,out var cached))return (Brush)cached;
        double a=Math.Round(Math.Clamp(alpha,0,1)*32)/32;
        var brush=new RadialGradientBrush(new GradientStopCollection{new(WithAlpha(LookLighter(color),a),0),new(WithAlpha(color,a*.55),.45),new(WithAlpha(color,0),1)});
        brush.Freeze();Remember(key,brush);return brush;
    }
    private Pen RingPen(Color color,double alpha)
    {
        long key=Key(3,color,alpha);
        if(brushes.TryGetValue(key,out var cached))return (Pen)cached;
        var pen=new Pen(Solid(color,alpha),.16);pen.Freeze();Remember(key,pen);return pen;
    }
    private void Remember(long key,Freezable value){if(brushes.Count>4096)brushes.Clear();brushes[key]=value;}
    private static Color LookLighter(Color color)=>CursorTrailLook.Mix(color,Colors.White,.35);

    private static Geometry Frozen(string data){var geometry=Geometry.Parse(data);geometry.Freeze();return geometry;}
    private static readonly Geometry StarShape=Frozen("M0,-1 L0.24,-0.33 L0.95,-0.31 L0.39,0.13 L0.59,0.81 L0,0.41 L-0.59,0.81 L-0.39,0.13 L-0.95,-0.31 L-0.24,-0.33 Z");
    private static readonly Geometry TwinkleShape=Frozen("M0,-1 Q0.12,-0.12 1,0 Q0.12,0.12 0,1 Q-0.12,0.12 -1,0 Q-0.12,-0.12 0,-1 Z");
    private static readonly Geometry HeartShape=Frozen("M0,0.9 C-0.2,0.7 -1,0.2 -1,-0.32 C-1,-0.78 -0.48,-1 0,-0.56 C0.48,-1 1,-0.78 1,-0.32 C1,0.2 0.2,0.7 0,0.9 Z");
    private static readonly Geometry PetalShape=Frozen("M0,-1 C0.6,-0.9 0.85,-0.2 0.68,0.36 C0.55,0.8 0.2,1 0,1.06 C-0.2,1 -0.55,0.8 -0.68,0.36 C-0.85,-0.2 -0.6,-0.9 0,-1 Z");
    private static readonly Geometry FlakeShape=Frozen("M-0.08,-1 H0.08 V1 H-0.08 Z M-0.94,-0.42 L-0.86,-0.56 L0.94,0.42 L0.86,0.56 Z M-0.94,0.42 L-0.86,0.56 L0.94,-0.42 L0.86,-0.56 Z");
    private static readonly Geometry ConfettiShape=Frozen("M-1,-0.45 H1 V0.45 H-1 Z");
    private static readonly Geometry BubbleShape=new EllipseGeometry(new Point(0,0),1,1).GetAsFrozen() as Geometry??new EllipseGeometry();

    // ---- Pictures for preset tiles ----------------------------------------------------------------

    // The preset drawn along one quick S-shaped stroke that ends in a click, as a small picture.
    internal static BitmapSource Snapshot(CursorTrailLook look,int width,int height,double pixelScale=2,bool clicks=true)
    {
        var engine=new CursorTrailEngine(look,5);
        double duration=Math.Min(.45,Math.Max(.18,look.Life*.85)),frames=Math.Ceiling(duration*120);
        double now=0;
        for(int frame=0;frame<=frames;frame++)
        {
            now=frame/120.0;double s=frame/frames;
            double x=width*.12+width*.7*s,y=height*.5+Math.Sin(s*Math.PI*2)*height*.24;
            engine.Move(new Point(x,y),now,1);
            if(clicks && frame==(int)(frames*.7))engine.Click(new Point(x,y),now,1,false);
            engine.Step(now);
        }
        var visual=new DrawingVisual();
        using(var dc=visual.RenderOpen())engine.Render(dc,now);
        var bitmap=new RenderTargetBitmap((int)Math.Ceiling(width*pixelScale),(int)Math.Ceiling(height*pixelScale),96*pixelScale,96*pixelScale,PixelFormats.Pbgra32);
        bitmap.Render(visual);bitmap.Freeze();
        return bitmap;
    }
}
