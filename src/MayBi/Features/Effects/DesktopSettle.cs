using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace MayBi;

// Snow lies down on the tops of windows and the dock, raindrops break on them (approved mockup mk45-settle).
// Every top edge gets a small click-through window right above the window it belongs to, so windows in front
// cover the snow too. Other programs' windows are only read. A moved window drops its snow where it was and
// gathers new snow once it stands still.
internal sealed class DesktopSettle:IDisposable
{
    internal readonly record struct Target(IntPtr Window,int Piece,Rect Frame,double Radius,double Scale,bool Dock);
    private readonly record struct Key(IntPtr Window,int Piece);
    private readonly App app;
    private readonly Dictionary<Key,SettledEdgeWindow> edges=new();
    private readonly List<SettledEdgeWindow> falling=new();
    private readonly Dictionary<Key,(Rect Frame,double Since)> seen=new();
    private readonly HashSet<MayDockWindow> docks=new();
    private readonly Stopwatch clock=Stopwatch.StartNew();
    private readonly DispatcherTimer watch=new(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(400)};
    private readonly DispatcherTimer frames=new(DispatcherPriority.Render){Interval=TimeSpan.FromMilliseconds(33)};
    private readonly VisibilityCoordinator visibility;
    private bool rain,disposed;
    private double amount;
    private IReadOnlyList<Rect> displays=[];
    private IntPtr foreground;

    internal DesktopSettle(App app)
    {
        this.app=app;visibility=VisibilityCoordinator.For(app);
        visibility.Changed+=WindowsChanged;
        watch.Tick+=(_,_)=>Guard(Update);frames.Tick+=(_,_)=>Guard(Frame);
        watch.Start();
    }

    internal IReadOnlyCollection<SettledEdgeWindow> Edges=>edges.Values;
    internal int Falling=>falling.Count;

    // Displays where the effect runs now, in pixels.
    internal void Show(bool rain,double amount,IReadOnlyList<Rect> displays)
    {
        if(rain!=this.rain||Math.Abs(amount-this.amount)>.001)Clear();
        this.rain=rain;this.amount=amount;this.displays=displays;
        Guard(Update);
    }

    private void Guard(Action step){if(disposed)return;try{step();}catch(Exception ex){app.Store.Log(ex);}}

    // The window in front moved or changed: answer at once. The timer finds everything else.
    private void WindowsChanged(VisibilitySnapshot snapshot)
    {
        bool switched=snapshot.Foreground!=foreground;foreground=snapshot.Foreground;
        if(switched||edges.Any(edge=>edge.Key.Window==snapshot.RuleWindow&&!Near(edge.Value.Target.Frame,snapshot.Frame)))Guard(Update);
    }

    private static bool Near(Rect a,Rect b)=>Math.Abs(a.X-b.X)<=1&&Math.Abs(a.Y-b.Y)<=1&&Math.Abs(a.Width-b.Width)<=1;

    private List<Target> Targets()
    {
        var found=new List<Target>();
        foreach(var display in displays)
        {
            double scale=ScaleAt(display);
            foreach(var (window,frame) in WindowMotionController.DesktopWindows(IntPtr.Zero,display))
                // Each window once, on the display that holds the middle of its top edge, and only with room for snow above it.
                if(display.Contains(new Point(frame.X+frame.Width/2,frame.Y))&&frame.Top-display.Top>=14*scale)found.Add(new(window,0,frame,8,scale,false));
        }
        foreach(var session in app.DesktopDock?.Sessions??[])
        {
            if(session.Dock is not {} dock)continue;
            // The dock slides away on its own: its snow has to leave with it, not at the next look around.
            if(docks.Add(dock)){dock.LocationChanged+=DockMoved;dock.IsVisibleChanged+=DockVisible;}
            IntPtr handle=new WindowInteropHelper(dock).Handle;int piece=0;
            foreach(var (pixels,radius) in dock.RailPieces())
            {
                var display=displays.FirstOrDefault(d=>d.Contains(new Point(pixels.X+pixels.Width/2,pixels.Y+pixels.Height/2)),Rect.Empty);
                if(!display.IsEmpty&&pixels.Top-display.Top>=10*dock.Scale)found.Add(new(handle,piece,pixels,radius,dock.Scale,true));
                piece++;
            }
        }
        return found;
    }

    private void DockMoved(object? sender,EventArgs e)=>Guard(Update);
    private void DockVisible(object sender,DependencyPropertyChangedEventArgs e)=>Guard(Update);

    private static double ScaleAt(Rect display)
    {
        var monitor=Native.MonitorFromPoint(new(){X=(int)(display.X+display.Width/2),Y=(int)(display.Y+display.Height/2)},2);
        return Native.GetDpiForMonitor(monitor,0,out var x,out _)==0?x/96.0:1;
    }

    private void Update()
    {
        double now=clock.Elapsed.TotalSeconds;
        var targets=Targets();var current=targets.ToDictionary(target=>new Key(target.Window,target.Piece));
        foreach(var (key,edge) in edges.ToArray())
        {
            bool there=current.TryGetValue(key,out var target);
            if(there&&Near(target.Frame,edge.Target.Frame))continue;
            edges.Remove(key);
            // Moved: the snow falls off where the window was. Closed, minimized or a dock: it just goes.
            if(there&&!target.Dock&&!rain&&edge.Crumble(now))falling.Add(edge);else edge.Close();
        }
        foreach(var key in seen.Keys.Where(key=>!current.ContainsKey(key)).ToArray())seen.Remove(key);
        foreach(var (key,target) in current)
        {
            if(!seen.TryGetValue(key,out var last)||!Near(last.Frame,target.Frame))seen[key]=last=(target.Frame,now);
            if(!edges.ContainsKey(key)&&(target.Dock||now-last.Since>=.3))
            {
                var edge=new SettledEdgeWindow(target,rain,amount,now);edges[key]=edge;edge.Show();
            }
        }
        var ours=edges.Values.Select(edge=>edge.Handle).ToHashSet();
        foreach(var edge in edges.Values)edge.KeepAbove(ours);
        if(falling.Count>0||rain&&edges.Count>0){if(!frames.IsEnabled)frames.Start();}else frames.Stop();
    }

    private void Frame()
    {
        double now=clock.Elapsed.TotalSeconds;
        if(rain)foreach(var edge in edges.Values)edge.Edge.Splash(now);
        for(int i=falling.Count-1;i>=0;i--)if(!falling[i].Edge.Fall(now)){falling[i].Close();falling.RemoveAt(i);}
        if(falling.Count==0&&!(rain&&edges.Count>0))frames.Stop();
    }

    private void Clear()
    {
        frames.Stop();
        foreach(var edge in edges.Values.Concat(falling).ToArray())try{edge.Close();}catch(InvalidOperationException){}
        edges.Clear();falling.Clear();seen.Clear();
    }

    public void Dispose()
    {
        if(disposed)return;disposed=true;
        watch.Stop();visibility.Changed-=WindowsChanged;
        foreach(var dock in docks){dock.LocationChanged-=DockMoved;dock.IsVisibleChanged-=DockVisible;}
        docks.Clear();Clear();
    }
}

// What lies or breaks on one top edge. The edge runs at Above units from the top of this element,
// Side units in from both ends.
internal sealed class SettledEdge:FrameworkElement
{
    internal const double Side=32,Above=26,Below=16,FallBelow=270;
    private const double Growth=6.2,Loop=8,SplashTime=.42,FallTime=1.1;
    private readonly DrawingVisual cap=new(),live=new();
    private readonly ScaleTransform grow;
    private readonly double width,height,radius,amount;
    private readonly bool dock,rain;
    private readonly uint seed;
    private readonly double born;
    private double fallStart;
    private bool drawn;
    private readonly (double X,double At,double[] Dice)[] drops=[];
    private readonly (double X,double Up,double Spread,double Delay,double Radius)[] flakes=[];
    private static readonly BitmapSource Flake=DesktopWeather.Flake(1,8);

    internal SettledEdge(double width,double radius,bool dock,bool rain,double amount,uint seed,double now)
    {
        this.width=width;this.radius=radius;this.dock=dock;this.rain=rain;this.amount=amount;this.seed=seed;born=now;
        height=dock?9:13;grow=new(1,1,0,Above);
        IsHitTestVisible=false;Focusable=false;AddVisualChild(cap);AddVisualChild(live);
        var next=Dice(rain?41+seed:77+seed);
        if(rain)
        {
            // The mockup: 46 drops on a 396-unit window and 34 on a 404-unit dock in one loop.
            double inset=dock?18:10,span=Math.Max(1,width-inset*2);
            drops=new (double,double,double[])[Math.Clamp((int)Math.Round(span*(dock?34/404.0:46/396.0)*amount),1,1200)];
            for(int i=0;i<drops.Length;i++)drops[i]=(inset+next()*span,next()*Loop,[next(),next(),next(),next()]);
        }
        else
        {
            double span=Math.Max(1,width-28);
            if(!dock)flakes=new (double,double,double,double,double)[Math.Clamp((int)Math.Round(span*90/388),4,900)];
            for(int i=0;i<flakes.Length;i++)
            {
                double x=14+next()*span,spread=next(),delay=next()*.22,up=next()*10;
                flakes[i]=(x,up,spread,delay,3+next()*5);
            }
            DrawCap();
        }
    }

    protected override int VisualChildrenCount=>2;
    protected override Visual GetVisualChild(int index)=>index==0?cap:live;

    // The same small generator as in the mockup, so the ragged edge has its character.
    private static Func<double> Dice(uint seed)
    {
        uint state=seed;
        return ()=>
        {
            state+=0x6D2B79F5;uint t=(state^state>>15)*(1|state);t=t+(t^t>>7)*(61|t)^t;
            return (t^t>>14)/4294967296.0;
        };
    }

    private void DrawCap()
    {
        var next=Dice(seed);int steps=Math.Max(2,(int)Math.Round(width/26));double base_=Above;
        var points=new Point[steps+1];
        for(int i=0;i<=steps;i++)points[i]=new(radius*.55+(width-radius*1.1)*i/steps+Side,base_-height*(i==0||i==steps?.12:.62+next()*.5));
        var shape=new StreamGeometry();
        using(var pen=shape.Open())
        {
            pen.BeginFigure(new(points[0].X-3,base_+2),true,true);
            pen.QuadraticBezierTo(new(points[0].X-2,points[0].Y),points[0],false,true);
            for(int i=0;i<steps;i++)
            {
                double middle=(points[i].X+points[i+1].X)/2;
                pen.BezierTo(new(middle,points[i].Y),new(middle,points[i+1].Y),points[i+1],false,true);
            }
            pen.QuadraticBezierTo(new(points[steps].X+2,points[steps].Y),new(points[steps].X+3,base_+2),false,true);
            for(int i=steps;i>0;i--)
                pen.QuadraticBezierTo(new((points[i].X+points[i-1].X)/2,base_+2+height*.22*next()),new(points[i-1].X-(i==1?3:0),base_+1.5),false,true);
        }
        shape.Freeze();
        var snow=new LinearGradientBrush(Colors.White,Color.FromRgb(207,220,240),new Point(0,base_-height),new Point(0,base_+3)){MappingMode=BrushMappingMode.Absolute};snow.Freeze();
        using(var dc=cap.RenderOpen())dc.DrawGeometry(snow,null,shape);
        var shadow=new DropShadowEffect{BlurRadius=4,ShadowDepth=2,Direction=270,Opacity=.35,Color=Colors.Black};shadow.Freeze();
        cap.Effect=shadow;cap.Transform=grow;
    }

    // Snow on the dock is simply there; on a window it gathers.
    internal void Gather()
    {
        if(rain||dock)return;
        var animation=new DoubleAnimation(0,1,TimeSpan.FromSeconds(Growth));Timeline.SetDesiredFrameRate(animation,15);animation.Freeze();
        grow.BeginAnimation(ScaleTransform.ScaleYProperty,animation);
    }
    internal double Gathered=>grow.ScaleY;
    // For pictures: how much snow lies there, 0 to 1.
    internal void Pose(double gathered){grow.BeginAnimation(ScaleTransform.ScaleYProperty,null);grow.ScaleY=gathered;}

    // The snow slips off: false when there is not enough of it to see.
    internal bool Crumble(double now)
    {
        double gathered=grow.ScaleY;
        cap.Opacity=0;grow.BeginAnimation(ScaleTransform.ScaleYProperty,null);
        if(gathered*height<.5)return false;
        thickness=gathered;fallStart=now;Fall(now);return true;
    }
    private double thickness=1;

    internal bool Fall(double now)
    {
        double time=now-fallStart;
        using var dc=live.RenderOpen();
        if(time>=FallTime+.22)return false;
        // A thin layer drops fewer flakes.
        int count=(int)Math.Ceiling(flakes.Length*thickness);
        for(int i=0;i<count;i++)
        {
            var (x,up,spread,delay,size)=flakes[i];double z=time-delay,top=Above-up*thickness;
            if(z<=0){dc.DrawImage(Flake,new Rect(Side+x-7,top-7,14,14));continue;}
            if(z>=FallTime)continue;
            double y=top-20*z*spread+220*z*z;
            dc.PushOpacity(.9*(1-z/FallTime));
            dc.DrawImage(Flake,new Rect(Side+x+(spread-.5)*50*z-size,y-size,size*2,size*2));
            dc.Pop();
        }
        return true;
    }

    // Drops that hit the edge in the last moments: half a ring and four sparks each.
    internal void Splash(double now)
    {
        double time=(now-born)%Loop;bool any=false;
        foreach(var drop in drops)if((time-drop.At+Loop)%Loop<=SplashTime){any=true;break;}
        if(!any&&!drawn)return;
        drawn=any;
        using var dc=live.RenderOpen();
        foreach(var (x,at,dice) in drops)
        {
            double z=(time-at+Loop)%Loop;if(z>SplashTime)continue;
            double p=z/SplashTime,rx=2+9*p,ry=1+1.8*p;
            var ring=new StreamGeometry();
            using(var pen=ring.Open()){pen.BeginFigure(new(Side+x-rx,Above),false,false);pen.ArcTo(new(Side+x+rx,Above),new(rx,ry),0,false,SweepDirection.Clockwise,true,false);}
            ring.Freeze();
            dc.DrawGeometry(null,new Pen(new SolidColorBrush(Color.FromArgb((byte)(140*(1-p)),230,240,255)),1.2),ring);
            var spark=new SolidColorBrush(Color.FromArgb((byte)(230*(1-p)),236,243,255));
            for(int c=0;c<4;c++)
            {
                double vx=(c-1.5)*26*(.7+.6*dice[c]),vy=70+50*dice[3-c],size=1.5-.5*p;
                dc.DrawEllipse(spark,null,new Point(Side+x+vx*z,Above-vy*z+230*z*z),size,size);
            }
        }
    }
}

internal sealed class SettledEdgeWindow:Window
{
    private readonly bool rain;
    private bool tall;
    private IntPtr handle;
    internal DesktopSettle.Target Target {get;}
    internal SettledEdge Edge {get;}
    internal IntPtr Handle=>handle;

    internal SettledEdgeWindow(DesktopSettle.Target target,bool rain,double amount,double now)
    {
        Target=target;this.rain=rain;
        Title="MayBi settled snow";WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;AllowsTransparency=true;Background=Brushes.Transparent;
        ShowInTaskbar=false;ShowActivated=false;Focusable=false;IsHitTestVisible=false;
        WindowStartupLocation=WindowStartupLocation.Manual;Left=-32000;Top=-32000;Width=1;Height=1;
        Edge=new SettledEdge(target.Frame.Width/target.Scale,target.Radius,target.Dock,rain,amount,(uint)target.Window.ToInt64()+(uint)target.Piece,now);Content=Edge;
        SourceInitialized+=(_,_)=>
        {
            handle=new WindowInteropHelper(this).Handle;
            // Click-through, never activated, absent from Alt+Tab and from MayBi's own window lists.
            Native.SetWindowLong(handle,-20,Native.GetWindowLong(handle,-20)|0x20|0x80000|0x08000000|0x80);
            Place();
        };
        Loaded+=(_,_)=>Edge.Gather();
    }

    private (int X,int Y,int Width,int Height) Box()
    {
        double scale=Target.Scale,below=tall?SettledEdge.FallBelow:SettledEdge.Below;var frame=Target.Frame;
        return ((int)Math.Round(frame.X-SettledEdge.Side*scale),(int)Math.Round(frame.Y-SettledEdge.Above*scale),
            (int)Math.Ceiling(frame.Width+2*SettledEdge.Side*scale),(int)Math.Ceiling((SettledEdge.Above+below)*scale));
    }

    // A display with another scale makes Windows suggest its own size; ours is put back.
    private void Place()
    {
        var box=Box();
        if(Native.GetWindowRect(handle,out var now)&&now.Left==box.X&&now.Top==box.Y&&now.Right-now.Left==box.Width&&now.Bottom-now.Top==box.Height)return;
        Native.SetWindowPos(handle,IntPtr.Zero,box.X,box.Y,box.Width,box.Height,0x0010|0x0004);
    }

    internal bool Crumble(double now)
    {
        if(rain||!Edge.Crumble(now))return false;
        // Only now the flakes need room to fall.
        tall=true;Place();return true;
    }

    // Right above its window, under everything in front of that window. Our other edges may lie between.
    internal void KeepAbove(HashSet<IntPtr> ours)
    {
        if(handle==IntPtr.Zero)return;
        Place();
        IntPtr next=handle;
        for(int i=0;i<ours.Count+4;i++)
        {
            next=GetWindow(next,2);
            if(next==Target.Window)return;
            if(!ours.Contains(next)&&(next==IntPtr.Zero||Native.IsWindowVisible(next)))break;
        }
        IntPtr above=GetWindow(Target.Window,3);
        // Placing a window after another puts it right below that one; with nothing above, it goes to the top.
        if(above!=handle)Native.SetWindowPos(handle,above,0,0,0,0,0x0001|0x0002|0x0010);
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]private static extern IntPtr GetWindow(IntPtr window,uint command);
}
