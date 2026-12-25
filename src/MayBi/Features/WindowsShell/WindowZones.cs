using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Drawing=System.Drawing;
using Forms=System.Windows.Forms;

namespace MayBi;

public sealed partial class Settings
{
    // Shift held while a window is dragged shows the zones; the window let go over one fills it.
    public bool WindowZonesEnabled {get;set;}=true;
    public string WindowZoneLayout {get;set;}="Main";
    // The person's own zones, in parts of the display's work area from 0 to 1. Used by the layout "Custom".
    public List<WindowZoneShape> WindowZones {get;set;}=[];
}
public sealed record WindowZoneShape(double X,double Y,double Width,double Height);

internal static class WindowZonePolicy
{
    internal const int Limit=8;
    internal const double Smallest=.1,Margin=16,Gap=10;
    internal static readonly (string Id,string Caption)[] Layouts=[("Main","One large and two small"),("Halves","Two halves"),("Thirds","Three columns"),("Quarters","Four quarters"),("Custom","My own zones")];
    internal static void Normalize(Settings s)
    {
        if(!Layouts.Any(layout=>layout.Id==s.WindowZoneLayout))s.WindowZoneLayout="Main";
        s.WindowZones=(s.WindowZones??[]).Where(Valid).Distinct().Take(Limit).ToList();
    }
    internal static bool Valid(WindowZoneShape? z)=>z!=null&&new[]{z.X,z.Y,z.Width,z.Height}.All(double.IsFinite)&&z.X>=0&&z.Y>=0&&z.Width>=Smallest&&z.Height>=Smallest&&z.X+z.Width<=1.0001&&z.Y+z.Height<=1.0001;
    internal static WindowZoneShape[] Shapes(Settings s,bool portrait)
    {
        if(s.WindowZoneLayout=="Custom"&&s.WindowZones.Count>0)return s.WindowZones.ToArray();
        WindowZoneShape[] shapes=s.WindowZoneLayout switch
        {
            "Halves"=>[new(0,0,.5,1),new(.5,0,.5,1)],
            "Thirds"=>[new(0,0,1/3d,1),new(1/3d,0,1/3d,1),new(2/3d,0,1/3d,1)],
            "Quarters"=>[new(0,0,.5,.5),new(.5,0,.5,.5),new(0,.5,.5,.5),new(.5,.5,.5,.5)],
            _=>[new(0,0,.5,1),new(.5,0,.5,.5),new(.5,.5,.5,.5)]
        };
        // On a display that stands upright the same layout is turned.
        return portrait?shapes.Select(z=>new WindowZoneShape(z.Y,z.X,z.Height,z.Width)).ToArray():shapes;
    }
    // In pixels of the display: a margin around, a narrower gap between neighbours.
    internal static Rect[] Place(Drawing.Rectangle work,WindowZoneShape[] shapes,double scale)
    {
        double margin=Margin*scale,half=Gap*scale/2,left=work.Left+margin,top=work.Top+margin,width=work.Width-2*margin,height=work.Height-2*margin;
        double Edge(double start,double length,double part,bool end)=>start+length*part+(part<=.0001||part>=.9999?0:end?-half:half);
        return shapes.Select(z=>
        {
            double x=Edge(left,width,z.X,false),y=Edge(top,height,z.Y,false);
            return new Rect(Math.Round(x),Math.Round(y),Math.Max(1,Math.Round(Edge(left,width,z.X+z.Width,true)-x)),Math.Max(1,Math.Round(Edge(top,height,z.Y+z.Height,true)-y)));
        }).ToArray();
    }
    // The gap belongs to the nearest zone, so the highlight does not blink between two of them. The smaller zone wins an overlap.
    internal static int At(IReadOnlyList<Rect> zones,Point p,double reach)
    {
        int best=-1;double area=double.MaxValue;
        for(int i=0;i<zones.Count;i++)
        {
            var near=zones[i];if(!near.Contains(p)&&zones.Any(z=>z.Contains(p)))continue;
            near.Inflate(reach,reach);if(!near.Contains(p))continue;
            double size=zones[i].Width*zones[i].Height;if(size<area){area=size;best=i;}
        }
        return best;
    }
}

internal sealed class WindowZoneController:IDisposable
{
    private const uint MoveSizeStart=0x000A,MoveSizeEnd=0x000B;
    private readonly App app;
    private readonly WinEventProc callback;
    private readonly DispatcherTimer timer=new(DispatcherPriority.Input){Interval=TimeSpan.FromMilliseconds(30)};
    private nint hook,dragged,placed;
    private long placedAt;
    private Native.Rect start;
    private WindowZoneOverlay? overlay;
    private bool cancelled,disposed;

    internal WindowZoneController(App app)
    {
        this.app=app;callback=OnEvent;timer.Tick+=(_,_)=>Follow();app.SettingsChanged+=Configure;Configure();
    }
    private void Configure()
    {
        if(disposed)return;
        if(app.Settings.WindowZonesEnabled){if(hook==0)hook=SetWinEventHook(MoveSizeStart,MoveSizeEnd,0,callback,0,0,2);}
        else{if(hook!=0)UnhookWinEvent(hook);hook=0;Stop();}
    }
    // Inertia after a drag must not carry away a window that has just been put into its zone.
    internal bool Took(nint window)=>window==dragged&&overlay is {Hot:>=0}||window==placed&&Environment.TickCount64-placedAt<600;

    private void OnEvent(nint source,uint kind,nint window,int obj,int child,uint thread,uint time)
    {
        if(disposed||obj!=0||child!=0||window==0)return;
        // An exception must never escape a native callback.
        try{if(kind==MoveSizeStart)Begin(window);else if(kind==MoveSizeEnd&&window==dragged)End();}
        catch(Exception ex){app.Store.Log(ex);Stop();}
    }
    private void Begin(nint window)
    {
        Stop();long style=Native.GetWindowLong(window,-16);
        // Only an ordinary window that can change its size fits into a zone.
        if((style&0x40000000)!=0||(style&0x00040000)==0||app.GameForegroundPaused||!Native.GetWindowRect(window,out start)||WindowRights.BlockedForMayBi(window))return;
        dragged=window;cancelled=false;timer.Start();
    }
    private void Follow()
    {
        if(dragged==0||!Native.GetWindowRect(dragged,out var now)){Stop();return;}
        if(Down(0x1B))cancelled=true;
        bool resizing=now.Right-now.Left!=start.Right-start.Left&&(now.Left==start.Left||now.Right==start.Right)||
            now.Bottom-now.Top!=start.Bottom-start.Top&&(now.Top==start.Top||now.Bottom==start.Bottom)&&now.Right-now.Left==start.Right-start.Left;
        if(cancelled||resizing||!Down(0x10)||!GetCursorPos(out var at)){overlay?.Leave();return;}
        overlay??=new();var screen=Forms.Screen.FromPoint(new(at.X,at.Y));
        overlay.Follow(app.Settings,screen,dragged,new(at.X,at.Y));
    }
    private void End()
    {
        Follow();nint window=dragged;var zone=overlay is {Hot:>=0} shown&&Down(0x10)&&!cancelled?shown.Target:(Rect?)null;
        if(zone is {} target)
        {
            placed=window;placedAt=Environment.TickCount64;
            // After the app has finished its own handling of the drop.
            app.Dispatcher.BeginInvoke(DispatcherPriority.Background,()=>
            {
                try{if(IsZoomed(window))ShowWindow(window,9);MayStageArrange.MoveTo(window,target);}catch(Exception ex){app.Store.Log(ex);}
            });
        }
        Stop();
    }
    private void Stop(){timer.Stop();dragged=0;overlay?.Leave();}
    private static bool Down(int key)=>(GetAsyncKeyState(key)&0x8000)!=0;
    public void Dispose()
    {
        if(disposed)return;disposed=true;app.SettingsChanged-=Configure;timer.Stop();if(hook!=0)UnhookWinEvent(hook);hook=0;overlay?.Close();
    }
    private delegate void WinEventProc(nint hook,uint kind,nint window,int obj,int child,uint thread,uint time);
    [DllImport("user32.dll")]private static extern nint SetWinEventHook(uint from,uint to,nint module,WinEventProc callback,uint process,uint thread,uint flags);
    [DllImport("user32.dll")]private static extern bool UnhookWinEvent(nint hook);
    [DllImport("user32.dll")]private static extern bool IsZoomed(nint window);
    [StructLayout(LayoutKind.Sequential)]private struct Spot{public int X,Y;}
    [DllImport("user32.dll")]private static extern bool GetCursorPos(out Spot point);
    [DllImport("user32.dll")]private static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")]private static extern bool ShowWindow(nint window,int command);
}

// The zones over one display (approved mockup wn-zone): frosted, thinly outlined, the one under the pointer in the accent.
// It lies right under the dragged window and never takes the pointer.
internal sealed class WindowZoneOverlay:Window
{
    private static readonly DependencyProperty ShownProperty=DependencyProperty.Register("Shown",typeof(double),typeof(WindowZoneOverlay),new PropertyMetadata(0d,(d,e)=>((WindowZoneOverlay)d).Fade((double)e.NewValue)));
    private readonly Canvas board=new();
    private readonly List<Border> cards=[];
    private Rect[] zones=[];
    private Geometry contour=Geometry.Empty;
    private string key="";
    private bool leaving=true;
    private nint hwnd;
    internal int Hot {get;private set;}=-1;
    internal Rect Target=>zones[Hot];
    internal FrameworkElement Board=>board;

    internal WindowZoneOverlay()
    {
        Title="MayBi";WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;AllowsTransparency=true;Background=Brushes.Transparent;ShowActivated=false;ShowInTaskbar=false;Focusable=false;IsHitTestVisible=false;
        WindowStartupLocation=WindowStartupLocation.Manual;Left=Top=-32000;Width=Height=1;Content=board;board.Opacity=0;
        MayFinderGlass.Attach(this,16,()=>contour,scaleBackdropWithThemeOpacity:false);MayFinderGlass.Style(this,"Glass");MayFinderGlass.Blur(this,.8);MayFinderGlass.Opacity(this,0);
        SourceInitialized+=(_,_)=>
        {
            hwnd=new WindowInteropHelper(this).Handle;Native.SetWindowLong(hwnd,-20,Native.GetWindowLong(hwnd,-20)|0x080000A0);
        };
    }
    internal void Follow(Settings settings,Forms.Screen screen,nint window,Point pointer)
    {
        var work=screen.WorkingArea;double scale=Native.Scale(screen);var shapes=WindowZonePolicy.Shapes(settings,work.Height>work.Width);
        string wanted=$"{screen.DeviceName}/{work}/{scale:R}/{string.Join('|',(object[])shapes)}";
        if(wanted!=key){key=wanted;zones=WindowZonePolicy.Place(work,shapes,scale);Build(work,scale);}
        if(!IsVisible)Show();
        Native.SetWindowPos(hwnd,window,work.X,work.Y,work.Width,work.Height,0x0010|0x0200);
        Highlight(WindowZonePolicy.At(zones,pointer,WindowZonePolicy.Margin*scale));
        if(leaving){leaving=false;Go(1,300);}
    }
    internal void Leave()
    {
        if(leaving)return;leaving=true;Hot=-1;Go(0,350);
    }
    private void Go(double to,int milliseconds)
    {
        if(!Motion.Enabled){BeginAnimation(ShownProperty,null);SetValue(ShownProperty,to);return;}
        BeginAnimation(ShownProperty,new DoubleAnimation(to,TimeSpan.FromMilliseconds(milliseconds)){EasingFunction=new QuarticEase{EasingMode=EasingMode.EaseOut}});
    }
    private void Fade(double value)
    {
        board.Opacity=value;MayFinderGlass.Opacity(this,value);
        if(leaving&&value<=0&&IsVisible){Hide();Paint(-1,false);}
    }
    internal void Build(Drawing.Rectangle work,double scale)
    {
        board.Children.Clear();cards.Clear();var shape=new GeometryGroup{FillRule=FillRule.Nonzero};
        foreach(var zone in zones)
        {
            var r=new Rect((zone.X-work.X)/scale,(zone.Y-work.Y)/scale,zone.Width/scale,zone.Height/scale);
            var card=new Border{Width=r.Width,Height=r.Height,CornerRadius=new(16),BorderThickness=new(2),Background=new SolidColorBrush(Rest(.12)),BorderBrush=new SolidColorBrush(Rest(.55))};
            Canvas.SetLeft(card,r.X);Canvas.SetTop(card,r.Y);board.Children.Add(card);cards.Add(card);shape.Children.Add(new RectangleGeometry(r,16,16));
        }
        var hint=Hint();hint.Measure(new(double.PositiveInfinity,double.PositiveInfinity));double top=work.Height/scale-hint.DesiredSize.Height-WindowZonePolicy.Margin+4;
        Canvas.SetLeft(hint,WindowZonePolicy.Margin);Canvas.SetTop(hint,top);board.Children.Add(hint);
        shape.Children.Add(new RectangleGeometry(new Rect(WindowZonePolicy.Margin,top,hint.DesiredSize.Width,hint.DesiredSize.Height),21,21));
        shape.Freeze();contour=shape;Hot=-1;MayFinderGlass.QueueShape(this);
    }
    internal void DiagnosticShow(Settings settings,Drawing.Rectangle work,int hot)
    {
        zones=WindowZonePolicy.Place(work,WindowZonePolicy.Shapes(settings,false),1);Build(work,1);board.Width=work.Width;board.Height=work.Height;board.Opacity=1;Paint(hot,false);
    }
    private static Color Rest(double alpha)=>Color.FromArgb((byte)Math.Round(alpha*255),255,255,255);
    private void Highlight(int index){if(index!=Hot)Paint(index,true);}
    private void Paint(int index,bool animate)
    {
        Hot=index;var accent=Accessibility.HighContrast?SystemColors.HighlightColor:ThemePalette.LiveAccent(ThemeSurface.Island);
        for(int i=0;i<cards.Count;i++)
        {
            bool on=i==index;
            Change((SolidColorBrush)cards[i].Background,on?Color.FromArgb(107,accent.R,accent.G,accent.B):Rest(.12));
            Change((SolidColorBrush)cards[i].BorderBrush,on?accent:Rest(.55));
            cards[i].BorderThickness=new(on?3:2);
        }
        void Change(SolidColorBrush brush,Color color)
        {
            if(animate&&Motion.Enabled)brush.BeginAnimation(SolidColorBrush.ColorProperty,new ColorAnimation(color,TimeSpan.FromMilliseconds(200)));
            else{brush.BeginAnimation(SolidColorBrush.ColorProperty,null);brush.Color=color;}
        }
    }
    private static Border Hint()
    {
        var row=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
        TextBlock Words(string text,bool bold)=>new(){Text=text,FontFamily=MayDockMenuLook.CardFont,FontSize=13,FontWeight=bold?FontWeights.Bold:FontWeights.Medium,Foreground=Brushes.White,VerticalAlignment=VerticalAlignment.Center};
        row.Children.Add(new Border{Child=Words("Shift",true),Background=UI.Brush("#29FFFFFF"),CornerRadius=new(7),Padding=new(8,3,8,3),Margin=new(0,0,9,0)});
        row.Children.Add(Words(Localization.Text("hold it and drag a window into a zone"),false));
        return new Border{Child=row,Height=42,CornerRadius=new(21),Padding=new(11,0,18,0),Background=UI.Brush("#D9221E1C"),BorderBrush=UI.Brush("#26FFFFFF"),BorderThickness=new(1)};
    }
}
