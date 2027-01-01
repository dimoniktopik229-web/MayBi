using System;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;

namespace MayBi;

// Where the capsule is at one moment, measured in its own width and height: Shift is negative towards the island,
// Drop is negative towards the screen edge. Content is how visible the icon and the text are.
internal readonly record struct CapsulePose(double Shift,double Drop,double ScaleX,double ScaleY,double Opacity,double Content);

// How an activity capsule appears beside the island and leaves again.
internal static class CapsuleMotion
{
    // Out: the island's own edge stretches and lets the capsule go. Drop: the same, but it tears off with a swing.
    internal static readonly string[] Kinds=["Out","Drop","Fall","Side","Grow","Spring","Fade","None"];
    internal const int DefaultMs=320,ShortestMs=80,LongestMs=600;
    internal static bool Pours(string kind)=>kind is "Out" or "Drop";
    private static readonly CapsulePose rest=new(0,0,1,1,1,1);
    private static double Out3(double t)=>1-Math.Pow(1-t,3);
    private static double Out4(double t)=>1-Math.Pow(1-t,4);
    // Moves through the listed moments, slowing down at each of them.
    private static double Through(double t,params (double At,double Value)[] stops)
    {
        for(int i=1;i<stops.Length;i++)
        {
            if(t>stops[i].At)continue;
            double part=(t-stops[i-1].At)/(stops[i].At-stops[i-1].At),smooth=part*part*(3-2*part);
            return stops[i-1].Value+(stops[i].Value-stops[i-1].Value)*smooth;
        }
        return stops[^1].Value;
    }
    internal static CapsulePose Pose(string kind,double time,bool leaving)
    {
        double t=Math.Clamp(time,0,1);
        if(leaving)
        {
            if(kind=="None")return rest with{Opacity=0,Content=0};
            double gone=Out3(t);
            return kind switch
            {
                "Drop"=>new(-.9*gone,0,1-.1*gone,1,1,Math.Clamp(1-t/.35,0,1)),
                "Fall" or "Spring"=>rest with{Drop=-1.1*gone},
                "Side"=>rest with{Shift=.7*gone,Opacity=1-gone},
                "Grow"=>rest with{ScaleX=1-gone,ScaleY=1-gone,Content=Math.Clamp(1-t/.4,0,1)},
                "Fade"=>rest with{Opacity=1-t},
                _=>rest with{Shift=-gone}
            };
        }
        if(t>=1)return rest;
        return kind switch
        {
            "Drop"=>new(Through(t,(0,-.9),(.46,-.16),(.79,.04),(1,0)),0,Through(t,(0,.9),(.46,1.12),(.79,.97),(1,1)),1,1,Math.Clamp((t-.5)/.36,0,1)),
            "Fall"=>rest with{Drop=-1.1*(1-Out4(t))},
            "Side"=>rest with{Shift=.7*(1-Out4(t)),Opacity=Out4(t)},
            "Grow"=>rest with{ScaleX=Out3(t),ScaleY=Out3(t),Content=Math.Clamp((t-.6)/.4,0,1)},
            "Spring"=>rest with{Drop=Through(t,(0,-1.1),(.34,0),(1,0)),ScaleY=Through(t,(0,1),(.34,1.22),(.56,.9),(.78,1.06),(1,1))},
            "Fade"=>rest with{Opacity=t},
            "None"=>rest,
            _=>rest with{Shift=-(1-Out3(t))}
        };
    }
    // The moment of the opposite movement that looks the same, so a change of mind does not jump.
    internal static double Turn(double time)=>1-Math.Cbrt(Math.Clamp(Out3(Math.Clamp(time,0,1)),0,1));

    // One outline for the island's edge and the capsule. Zero is the island's outer edge, its body ends one shoulder before it.
    // While both touch they are one body; then a notch climbs from below until only the screen edge joins them.
    internal static Geometry Joined(double x,double width,double height,double radius,double gap)
    {
        double s=Shoulder(height),r=Math.Min(radius,Math.Min(height-s,Math.Max(1,(width-2*s)/2)));
        double wall=-s,left=x+s,right=x+width,from=-(s+radius+6);
        var shape=new StreamGeometry();
        using(var path=shape.Open())
        {
            path.BeginFigure(new(from,0),true,true);
            path.LineTo(new(Math.Max(from,right),0),false,false);
            path.BezierTo(new(right-s*.552,0),new(right-s,s*.448),new(right-s,s),false,true);
            path.LineTo(new(right-s,height-r),false,true);
            path.BezierTo(new(right-s,height-r*.448),new(right-s-r*.552,height),new(right-s-r,height),false,true);
            if(left>wall+1)
            {
                double open=Math.Clamp((left-wall)/Math.Max(1,2*s+gap),0,1),rise=Math.Min(1,open*1.25),top=height-height*rise;
                double middle=(wall+left)/2,half=(left-wall)/2,round=Math.Min(r,height*rise),low=height-round,side=Math.Min(top+s,low),soft=Math.Min(top+s*.448,low);
                // Corners are never taller than the notch, so it opens as a smooth bay; a full notch has the island's own corner.
                double own=Math.Min(radius,height-s),corner=Math.Min(own,height*rise),end=height-corner,wallSide=Math.Min(top+s,end),wallSoft=Math.Min(top+s*.448,end);
                path.LineTo(new(left+round,height),false,true);
                path.BezierTo(new(left+round*.448,height),new(left,low+round*.552),new(left,side),false,true);
                path.BezierTo(new(left,soft),new(middle+half*.448,top),new(middle,top),false,true);
                path.BezierTo(new(middle-half*.448,top),new(wall,wallSoft),new(wall,wallSide),false,true);
                path.BezierTo(new(wall,end+corner*.552),new(wall-corner*.552,height),new(wall-corner,height),false,true);
            }
            path.LineTo(new(from,height),false,false);
        }
        shape.Freeze();return shape;
    }
    // The other shapes keep their own outline and are held by a neck that grows thinner until it breaks.
    internal static Geometry? Neck(double x,double top,double height,double gap,double island,double radius)
    {
        double wall=-Shoulder(island),open=(x-wall)/Math.Max(1,gap-wall),left=Math.Min(1,open*1.25);
        if(open<=0||left>=1)return null;
        double start=wall-2,end=x+height/2,middle=(start+end)/2,center=top+height/2,thick=height*(1-left);
        // Below, the neck holds on to the straight part of the island's side, above its round corner.
        double low=top+height,hold=Math.Min(low,island-Math.Min(radius,island-Shoulder(island)));
        double upper=top<=0?0:2*(center-thick/2)-top,lower=2*(top<=0?thick:center+thick/2)-(hold+low)/2;
        var neck=new StreamGeometry{FillRule=FillRule.Nonzero};
        using(var path=neck.Open())
        {
            path.BeginFigure(new(start,top),true,true);path.QuadraticBezierTo(new(middle,upper),new(end,top),false,true);
            path.LineTo(new(end,low),false,false);path.QuadraticBezierTo(new(middle,lower),new(start,hold),false,true);
        }
        neck.Freeze();return neck;
    }
    internal static double Shoulder(double height)=>Math.Min(IslandMockupStyle.Shoulder,height*.4);
}

// Draws one moment of the movement. The settings preview can set Time by itself; a real capsule plays it once.
internal sealed class CapsuleMotionView:FrameworkElement
{
    internal static readonly DependencyProperty TimeProperty=DependencyProperty.Register(nameof(Time),typeof(double),typeof(CapsuleMotionView),new FrameworkPropertyMetadata(0d,FrameworkPropertyMetadataOptions.AffectsRender));
    internal double Time{get=>(double)GetValue(TimeProperty);set=>SetValue(TimeProperty,value);}
    internal string Kind="Out";
    internal bool Leaving,Mirrored;
    internal IslandSurface? Paint;
    internal double PaintOpacity=1,Gap,Wide=102,IslandWidth=226,Radius=14;
    internal CapsuleForm Form=CapsuleForm.Beside("Island",32);
    internal ImageSource? Content;
    internal Brush? Light;
    // The island's outer top corner next to the capsule, in this element.
    internal Point Edge;
    internal CapsuleMotionView()=>IsHitTestVisible=false;
    protected override void OnRender(DrawingContext dc)
    {
        var pose=CapsuleMotion.Pose(Kind,Time,Leaving);if(pose.Opacity<=0||pose.ScaleX<=0||pose.ScaleY<=0)return;
        double width=Wide*pose.ScaleX,x=Gap+Wide*pose.Shift,height=Form.Height;
        // Stretching keeps the edge at the island, growing keeps the middle.
        if(Kind=="Grow")x+=(Wide-width)/2;
        bool pours=CapsuleMotion.Pours(Kind);
        dc.PushOpacity(pose.Opacity);
        dc.PushTransform(new MatrixTransform(Mirrored?-1:1,0,0,1,Edge.X,Edge.Y));
        if(pours)
        {
            // The island paints itself; a fifth of a pixel of overlap hides the seam between the two windows. More would show
            // as a dark line on a translucent island.
            double overlap=.2/VisualTreeHelper.GetDpi(this).DpiScaleX;
            var island=IslandGeometry.Create(IslandWidth,Form.IslandHeight,Radius,true,-IslandWidth-overlap);
            var free=new CombinedGeometry(GeometryCombineMode.Exclude,new RectangleGeometry(new Rect(-IslandWidth-10,0,IslandWidth+10+Math.Max(0,x+width)+10,Form.IslandHeight+10)),island);free.Freeze();
            dc.PushClip(free);
        }
        dc.PushOpacity(PaintOpacity);
        if(pours&&Form.Contour)Fill(dc,CapsuleMotion.Joined(x,width,height,Radius,Gap),new Rect(x,0,width,height));
        else
        {
            dc.PushTransform(new MatrixTransform(1,0,0,pose.ScaleY,x,Form.Top+height*pose.Drop));
            // Growing scales the finished capsule; a stretched drop is drawn anew, so its ends stay round.
            bool grows=Kind=="Grow";double drawn=grows?Wide:width;
            var shape=SurfaceBorder.Outline(drawn,height,Form.Corners(Radius),Form.Contour);
            if(grows)dc.PushTransform(new ScaleTransform(pose.ScaleX,1));
            if(pours&&CapsuleMotion.Neck(x,Form.Top,height,Gap,Form.IslandHeight,Radius) is {} neck)
            {
                var moved=neck.Clone();moved.Transform=new TranslateTransform(-x,-Form.Top);
                shape=Geometry.Combine(shape,moved,GeometryCombineMode.Union,null);shape.Freeze();
            }
            Fill(dc,shape,new Rect(0,0,drawn,height));
            if(grows)dc.Pop();
            dc.Pop();
        }
        dc.Pop();
        if(pours)dc.Pop();
        dc.Pop();
        if(Content!=null&&pose.Content>0)
        {
            double at=Mirrored?Edge.X-x-width:Edge.X+x;
            // The text comes out from behind the island's side, it never crosses the island.
            if(pours){double wall=CapsuleMotion.Shoulder(Form.IslandHeight);dc.PushClip(new RectangleGeometry(Mirrored?new Rect(at-Wide,Edge.Y,Math.Max(0,Edge.X+wall-at+Wide),Form.IslandHeight+10):new Rect(Edge.X-wall,Edge.Y,Math.Max(0,x+width+wall+Wide),Form.IslandHeight+10)));}
            dc.PushOpacity(pose.Content);dc.PushTransform(new MatrixTransform(pose.ScaleX,0,0,pose.ScaleY,at,Edge.Y+Form.Top+height*pose.Drop));
            dc.DrawImage(Content,new Rect(0,0,Wide,height));dc.Pop();dc.Pop();
            if(pours)dc.Pop();
        }
        dc.Pop();
    }
    private void Fill(DrawingContext dc,Geometry shape,Rect bounds)
    {
        if(LiquidGlass.Wanted("Capsules")){dc.PushOpacity(LiquidGlass.Tint);dc.DrawGeometry(Paint?.Fill??MayFinderAppearance.Capsule,null,shape);dc.Pop();}
        else if(Paint!=null)Paint.PaintBeside(dc,shape,bounds);
        else dc.DrawGeometry(MayFinderAppearance.Capsule,null,shape);
        if(Light!=null)dc.DrawGeometry(Light,null,shape);
    }
}

// A click-through window that covers the island's side and the capsule only while the capsule moves.
internal sealed class CapsuleStage:IDisposable
{
    private readonly StableWindow window;
    internal readonly CapsuleMotionView View=new();
    private int turn;
    internal bool Active{get;private set;}
    internal bool Leaving=>Active&&View.Leaving;
    internal CapsuleStage(Window owner)
    {
        window=new(){Owner=owner,Title="MayBi capsule motion",WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,AllowsTransparency=true,Background=Brushes.Transparent,ShowInTaskbar=false,ShowActivated=false,Topmost=true,IsHitTestVisible=false,Width=1,Height=1,Content=View};
        // Transparent for the mouse, never activated and not in Alt+Tab.
        window.SourceInitialized+=(_,_)=>{var handle=new WindowInteropHelper(window).Handle;Native.SetWindowLong(handle,-20,Native.GetWindowLong(handle,-20)|0x080000A0);};
    }
    internal static ImageSource? Picture(FrameworkElement? content,double width,double height)
    {
        if(content==null||width<=0||height<=0)return null;
        var dpi=VisualTreeHelper.GetDpi(content);
        var bitmap=new RenderTargetBitmap((int)Math.Ceiling(width*dpi.DpiScaleX),(int)Math.Ceiling(height*dpi.DpiScaleY),dpi.PixelsPerInchX,dpi.PixelsPerInchY,PixelFormats.Pbgra32);
        bitmap.Render(content);bitmap.Freeze();return bitmap;
    }
    // front is where the capsule stands at rest.
    internal void Follow(Rect island,Rect front,CapsuleForm form)
    {
        bool mirrored=front.Left<island.Left;double before=60,after=front.Width*.8+12;
        View.Mirrored=mirrored;View.Form=form;View.Wide=front.Width;View.IslandWidth=island.Width;
        View.Gap=mirrored?island.Left-front.Right:front.Left-island.Right;
        double width=before+Math.Max(0,View.Gap)+front.Width+after,left=mirrored?island.Left+before-width:island.Right-before;
        View.Edge=new(mirrored?width-before:before,0);
        if(window.Left!=left)window.Left=left;if(window.Top!=island.Top)window.Top=island.Top;
        double height=Math.Ceiling(form.IslandHeight*1.3)+6;
        if(window.Width!=width)window.Width=width;if(window.Height!=height)window.Height=height;
        View.InvalidateVisual();
    }
    internal void Play(string kind,bool leaving,double from,int milliseconds,Action done)
    {
        int mine=++turn;Active=true;View.Kind=kind;View.Leaving=leaving;
        View.BeginAnimation(CapsuleMotionView.TimeProperty,null);View.Time=from;View.InvalidateVisual();
        if(!window.IsVisible)window.Show();
        var play=new DoubleAnimation(from,1,TimeSpan.FromMilliseconds(Math.Max(1,milliseconds*(1-from))));
        Timeline.SetDesiredFrameRate(play,Math.Clamp(Motion.ActionFrameLimit,15,360));
        play.Completed+=(_,_)=>
        {
            if(mine!=turn||!Active)return;done();
            // The capsule itself needs one frame to appear before its double goes.
            window.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ContextIdle,()=>{if(mine==turn)Stop();});
        };
        View.BeginAnimation(CapsuleMotionView.TimeProperty,play);
    }
    internal void Stop(){turn++;Active=false;View.BeginAnimation(CapsuleMotionView.TimeProperty,null);if(window.IsVisible)window.Hide();View.Content=null;}
    public void Dispose(){Stop();window.Close();}
}
