using System;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

// How a corner or the middle of a side edge answers.
internal abstract class HotCornerAnswer:FrameworkElement
{
    internal abstract void Hold(int milliseconds);
    internal abstract void Fire(Action done);
    internal abstract void Leave(Action done);
}

// The drop (approved mockup hc-drop): glass swells out of the edge while the pointer waits, a ring around the icon of the
// action fills up, and when the action runs a wave goes over the screen. The glass is a lens over a still of the screen,
// taken a moment before the window with the drop appears, so it bends whatever lies there and not only the wallpaper.
internal sealed class HotCornerDrop:HotCornerAnswer
{
    internal const double Reach=230,SideHeight=380;
    private const double Radius=33;
    private readonly HotCorner corner;
    private readonly Color accent;
    private readonly Geometry icon;
    private readonly byte[]? behind;
    private readonly byte[] pixels;
    private readonly float[] distance;
    private readonly double scale,tint;
    private readonly int width,height;
    private readonly WriteableBitmap picture;
    private readonly Stopwatch clock=new();
    private double hold=.4,firedAt=double.NaN,leftAt=double.NaN,shown=double.NaN;
    private bool running;
    private Action? done;

    internal static Size Extent(HotCorner corner)=>new(Reach,HotCornerPolicy.Side(corner)?SideHeight:Reach);

    // "still" holds the pixels of the screen below the drop, or nothing when the screen cannot be read.
    internal HotCornerDrop(HotCorner corner,string action,Color accent,double scale,BitmapSource? still)
    {
        this.corner=corner;this.accent=accent;this.scale=scale;icon=HotCornerIcons.For(action);
        var size=Extent(corner);Width=size.Width;Height=size.Height;IsHitTestVisible=false;
        width=(int)Math.Ceiling(size.Width*scale);height=(int)Math.Ceiling(size.Height*scale);
        pixels=new byte[width*height*4];distance=new float[width*height];picture=new(width,height,96,96,PixelFormats.Pbgra32,null);
        if(still!=null&&still.PixelWidth==width&&still.PixelHeight==height)
        {
            behind=new byte[pixels.Length];new FormatConvertedBitmap(still,PixelFormats.Bgr32,null,0).CopyPixels(behind,width*4,0);
        }
        tint=behind==null?.7:Tint(behind,width,height,corner,scale);
    }

    internal override void Hold(int milliseconds){hold=Math.Max(120,milliseconds)/1000d;clock.Restart();Run();}
    internal override void Fire(Action done){this.done=done;firedAt=clock.Elapsed.TotalSeconds;Run();}
    internal override void Leave(Action done){this.done=done;leftAt=clock.Elapsed.TotalSeconds;Run();}
    internal void DiagnosticAt(double seconds,double holdSeconds,bool fired){hold=holdSeconds;firedAt=fired?holdSeconds:double.NaN;Draw(seconds);}

    private void Run()
    {
        if(!Motion.Enabled)
        {
            // Without motion the drop is simply there and simply gone.
            if(done is {} finished){done=null;finished();}else Draw(hold+2);
            return;
        }
        if(!running){running=true;CompositionTarget.Rendering+=Frame;}
        Draw(clock.Elapsed.TotalSeconds);
    }
    private void Stop(){if(running){running=false;CompositionTarget.Rendering-=Frame;}}
    private void Frame(object? sender,EventArgs e)
    {
        double now=clock.Elapsed.TotalSeconds;
        if(!double.IsNaN(leftAt)&&now-leftAt>.25||!double.IsNaN(firedAt)&&now-firedAt>1.1){Stop();var finished=done;done=null;finished?.Invoke();return;}
        // Full and at rest, for example while a click is awaited: nothing moves until it is let go or fired.
        if(double.IsNaN(leftAt)&&double.IsNaN(firedAt)&&now>hold+1.4){Stop();return;}
        Draw(now);
    }

    private static double Clamp(double x)=>Math.Clamp(x,0,1);
    private static double Smooth(double x){x=Clamp(x);return x*x*(3-2*x);}
    private static double Spring(double x)=>x>0?1-Math.Exp(-5.2*x)*Math.Cos(7.5*x):0;
    private static double Blend(double a,double b,double k){double h=Math.Max(k-Math.Abs(a-b),0)/k;return Math.Min(a,b)-h*h*k*.25;}

    // Everything that changes over time: how far the drop is out, its small bounce, the wave and the ring.
    internal readonly record struct Pose(double Out,double Bounce,double Wave,double Ring,double Ink);
    internal static Pose At(double now,double hold,double firedAt,double leftAt)
    {
        double wait=Clamp(now/hold),g=Smooth(wait)*.85+.15*Clamp(Spring(now/(hold*1.125))),back=0,bounce=0,wave=0;
        if(!double.IsNaN(firedAt))
        {
            double after=Math.Max(0,now-firedAt);back=Smooth((after-.65)/.45);wave=after;bounce=Math.Exp(-after*7)*Math.Sin(after*20)*.16;
        }
        if(!double.IsNaN(leftAt))back=Math.Max(back,Smooth((now-leftAt)/.25));
        g*=1-back;double ink=Smooth((g-.45)/.4);
        return new(g,bounce,wave,wait,ink*(1-back));
    }

    private Point Centre(double g)
    {
        bool side=HotCornerPolicy.Side(corner);double far=side?40:44,c=-Radius*1.15+(far+Radius*1.15)*g;
        return new(c,side?SideHeight/2:c);
    }
    private bool Right=>corner is HotCorner.TopRight or HotCorner.BottomRight or HotCorner.RightMiddle;
    private bool Bottom=>corner is HotCorner.BottomLeft or HotCorner.BottomRight;
    private Pose pose;

    private void Draw(double now)
    {
        if(now==shown)return;shown=now;pose=At(now,hold,firedAt,leftAt);
        Array.Clear(pixels);if(pose.Out>.004||pose.Wave is >0 and <1.1)Paint();
        picture.WritePixels(new(0,0,width,height),pixels,width*4,0);InvalidateVisual();
    }

    private void Paint()
    {
        double g=pose.Out,r=Radius*(.55+.45*g)*(1+pose.Bounce);var centre=Centre(g);bool side=HotCornerPolicy.Side(corner),right=Right,bottom=Bottom;
        double wallBlend=Math.Max(1,70*g*.55),neck=Math.Max(1,46*(.35+.65*g));
        double wave=pose.Wave is >0 and <1.1?pose.Wave/1.1:0,ring=r+wave*150,force=wave>0?Math.Pow(1-wave,1.5):0;
        // Distances first: the outline of the glass is where they pass zero, its direction is their slope.
        Parallel.For(0,height,row=>
        {
            double y=(row+.5)/scale;if(bottom)y=height/scale-y;
            for(int col=0;col<width;col++)
            {
                double x=(col+.5)/scale;if(right)x=width/scale-x;
                double wall=side?x+6:Blend(x+6,y+6,wallBlend),dx=x-centre.X,dy=y-centre.Y;
                distance[row*width+col]=(float)Blend(wall,Math.Sqrt(dx*dx+dy*dy)-r,neck);
            }
        });
        int drop=(int)Math.Round(4*scale);
        Parallel.For(0,height,row=>
        {
            double sy=(row+.5)/scale,y=bottom?height/scale-sy:sy;
            for(int col=0;col<width;col++)
            {
                double sx=(col+.5)/scale,x=right?width/scale-sx:sx,dx=x-centre.X,dy=y-centre.Y,far=Math.Sqrt(dx*dx+dy*dy);
                double red=0,green=0,blue=0,alpha=0;int at=row*width+col;
                if(force>0)
                {
                    double off=(far-ring)/8,body=Math.Exp(-off*off);
                    if(body>.01)
                    {
                        // Towards the outside in screen directions.
                        double ox=(right?-dx:dx)/(far+.001),oy=(bottom?-dy:dy)/(far+.001);
                        if(behind!=null)
                        {
                            double shift=Math.Sin((far-ring)/6)*body*force*7;alpha=Math.Min(1,body*force*3);
                            red=Read(sx+ox*shift,sy+oy*shift,2)*alpha;green=Read(sx+ox*shift,sy+oy*shift,1)*alpha;blue=Read(sx+ox*shift,sy+oy*shift,0)*alpha;
                        }
                        double line=Math.Exp(-Math.Pow((far-ring)/1.5,2)),light=Clamp((Math.Max(0,-(ox*.55+oy*.83))*.55+.38)*(line*.85+body*.10)*force);
                        red+=(255-red)*light;green+=(255-green)*light;blue+=(255-blue)*light;alpha+=(1-alpha)*light;
                    }
                }
                double inside=-distance[at],mask=0,nx=0,ny=0;
                if(g>.004)
                {
                    if(inside>-2)
                    {
                        nx=(distance[row*width+Math.Min(width-1,col+1)]-distance[row*width+Math.Max(0,col-1)])*scale/2;
                        ny=(distance[Math.Min(height-1,row+1)*width+col]-distance[Math.Max(0,row-1)*width+col])*scale/2;
                        double slope=Math.Sqrt(nx*nx+ny*ny)+1e-6;nx/=slope;ny/=slope;inside/=Math.Max(slope,.35);mask=Clamp(inside*scale+.5);
                    }
                    if(mask<1&&far<r+60)
                    {
                        // A soft shadow a little below; far from the drop the edge of the screen itself casts none.
                        double over=Math.Max(distance[Math.Max(0,row-drop)*width+col],Math.Sqrt(dx*dx+(dy-(bottom?-4:4))*(dy-(bottom?-4:4)))-r-14);
                        double dark=.42*g*(1-mask)/(1+Math.Exp(1.7*over/7));
                        red*=1-dark;green*=1-dark;blue*=1-dark;alpha+=(1-alpha)*dark;
                    }
                }
                if(mask>0)
                {
                    Glass(sx,sy,inside,nx,ny,out double gr,out double gg,out double gb,out double solid);
                    red=red*(1-mask)+gr*mask;green=green*(1-mask)+gg*mask;blue=blue*(1-mask)+gb*mask;alpha=alpha*(1-mask)+solid*mask;
                }
                if(alpha<=0)continue;
                int i=at*4;pixels[i]=(byte)Math.Clamp(blue,0,255*alpha);pixels[i+1]=(byte)Math.Clamp(green,0,255*alpha);pixels[i+2]=(byte)Math.Clamp(red,0,255*alpha);pixels[i+3]=(byte)Math.Round(255*alpha);
            }
        });
    }

    // One point of the glass, premultiplied: the lens of LiquidGlass with a rim of 20, a dark tint, and light on the edge from the top left.
    private void Glass(double x,double y,double inside,double nx,double ny,out double r,out double g,out double b,out double solid)
    {
        const double band=20,reach=.75,fringe=.045;
        double t=Clamp(1-Math.Max(0,inside)/band),f=t*t;solid=1;
        if(behind==null){r=g=b=0;solid=tint;}
        else
        {
            r=g=b=0;double foot=(1+reach*2*t)/3;
            for(int tap=0;tap<4;tap++)
            {
                double along=band*reach*f+((tap+.5)/4-.5)*foot,aside=(tap%2==0?-.7:.7)*1.56*f*.5,ox=-ny*aside,oy=nx*aside;
                r+=Read(x+nx*along*(1+fringe)+ox,y+ny*along*(1+fringe)+oy,2)/4;g+=Read(x+nx*along+ox,y+ny*along+oy,1)/4;b+=Read(x+nx*along*(1-fringe)+ox,y+ny*along*(1-fringe)+oy,0)/4;
            }
            double lift=1+f*(.03+.07*Math.Max(0,-ny)-.05*Math.Max(0,ny));r*=lift;g*=lift;b*=lift;
            double grey=.2126*r+.7152*g+.0722*b;r=grey+(r-grey)*1.12;g=grey+(g-grey)*1.12;b=grey+(b-grey)*1.12;
        }
        r=r*(1-tint)+23*tint;g=g*(1-tint)+20*tint;b=b*(1-tint)+19*tint;
        double lit=Math.Clamp(-nx*.55-ny*.83,-1,1),near=Math.Max(0,inside);
        double edge=Math.Exp(-Math.Pow((inside-.47)/.43,2))*(.10+.75*Math.Pow(Math.Max(0,lit),1.4)+.42*Math.Pow(Math.Max(0,-lit),1.6));
        double light=Clamp(edge+Math.Exp(-near/6)*Math.Max(0,lit)*.10);
        r+=(255-r)*light;g+=(255-g)*light;b+=(255-b)*light;solid+=(1-solid)*light;
    }
    private double Read(double x,double y,int channel)
    {
        double u=Math.Clamp(x*scale-.5,0,width-1.001),v=Math.Clamp(y*scale-.5,0,height-1.001);int left=(int)u,top=(int)v;double fx=u-left,fy=v-top;
        int i=(top*width+left)*4+channel,right=i+4,below=i+width*4;var from=behind!;
        return (from[i]*(1-fx)+from[right]*fx)*(1-fy)+(from[below]*(1-fx)+from[below+4]*fx)*fy;
    }
    // The white icon needs darker glass over a white page than over an evening sky.
    private static double Tint(byte[] from,int width,int height,HotCorner corner,double scale)
    {
        bool side=HotCornerPolicy.Side(corner),right=corner is HotCorner.TopRight or HotCorner.BottomRight or HotCorner.RightMiddle,bottom=corner is HotCorner.BottomLeft or HotCorner.BottomRight;
        double sum=0;int count=0;
        for(int dy=-24;dy<=24;dy+=6)for(int dx=-24;dx<=24;dx+=6)
        {
            double x=(side?40:44)+dx,y=(side?SideHeight/2:44)+dy;int col=(int)(x*scale),row=(int)(y*scale);if(right)col=width-1-col;if(bottom)row=height-1-row;
            if(col<0||row<0||col>=width||row>=height)continue;int i=(row*width+col)*4;sum+=.0722*from[i]+.7152*from[i+1]+.2126*from[i+2];count++;
        }
        return DropTint(count==0?0:sum/count/255);
    }
    internal static double DropTint(double light)=>.2+.45*Smooth((light-.6)/.35);

    protected override void OnRender(DrawingContext d)
    {
        d.DrawImage(picture,new Rect(RenderSize));
        if(pose.Ink<=0)return;
        var centre=Centre(pose.Out);if(Right)centre.X=ActualWidth-centre.X;if(Bottom)centre.Y=ActualHeight-centre.Y;
        double size=1+pose.Bounce,r=25.5*size-1.3;
        Pen Line(Color color,double alpha)=>new(new SolidColorBrush(Color.FromArgb((byte)Math.Round(255*Clamp(alpha)),color.R,color.G,color.B)),2.6){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
        d.DrawEllipse(null,Line(Colors.White,.18*pose.Ink),centre,r,r);
        if(pose.Ring>=.999)d.DrawEllipse(null,Line(accent,pose.Ink),centre,r,r);
        else if(pose.Ring>.002)
        {
            double turn=2*Math.PI*pose.Ring;var arc=new StreamGeometry();
            using(var draw=arc.Open()){draw.BeginFigure(new(centre.X,centre.Y-r),false,false);draw.ArcTo(new(centre.X+r*Math.Sin(turn),centre.Y-r*Math.Cos(turn)),new(r,r),0,pose.Ring>.5,SweepDirection.Clockwise,true,false);}
            d.DrawGeometry(null,Line(accent,pose.Ink),arc);
        }
        double side=26*(.7+.3*pose.Ink)*(1+pose.Bounce*1.5)/20;
        d.PushOpacity(pose.Ink);d.PushTransform(new MatrixTransform(side,0,0,side,centre.X-10*side,centre.Y-10*side));
        d.DrawGeometry(Brushes.White,null,icon);d.Pop();d.Pop();
    }
}
