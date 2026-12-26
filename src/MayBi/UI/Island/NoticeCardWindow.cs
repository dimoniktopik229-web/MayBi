using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace MayBi;

// An alert as its own card just below the island. It never takes the keyboard focus.
internal sealed class NoticeCardWindow:StableWindow
{
    private const double Shadow=28,Gap=10;
    private readonly DispatcherTimer timer=new();
    private readonly Grid host=new();
    private readonly Border plate;
    private readonly Canvas stack=new();
    private readonly TranslateTransform slide=new();
    private NoticeCard? card;
    internal long Revision {get;private set;}
    internal bool PointerOver=>IsVisible&&IsMouseOver;
    internal event Action? TimedOut;

    internal NoticeCardWindow(Window owner)
    {
        Owner=owner;Title=Localization.Text("MayBi notification");
        ShowActivated=false;ShowInTaskbar=false;Topmost=true;Focusable=false;WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;
        WindowStartupLocation=WindowStartupLocation.Manual;AllowsTransparency=true;Background=Brushes.Transparent;SizeToContent=SizeToContent.Height;
        FontFamily=IslandMockupStyle.Font;FontSize=13;IslandControlStyles.Apply(this);
        if(!Accessibility.HighContrast){Resources["ControlText"]=Brushes.White;Resources["SelectionText"]=Brushes.White;}
        plate=Plate();
        host.Margin=new(Shadow,Gap,Shadow,Shadow+8);host.RenderTransform=slide;host.Children.Add(stack);host.Children.Add(plate);Content=host;
        plate.SizeChanged+=(_,_)=>PlaceStack();
        SourceInitialized+=(_,_)=>{var handle=new WindowInteropHelper(this).Handle;Native.SetWindowLong(handle,-20,Native.GetWindowLong(handle,-20)|0x08000080);};
        MouseEnter+=(_,_)=>timer.Stop();MouseLeave+=(_,_)=>Restart();
        timer.Tick+=(_,_)=>{if(IsMouseOver)return;timer.Stop();TimedOut?.Invoke();};
        Closed+=(_,_)=>timer.Stop();
    }
    // The settings page draws its samples on the same plate.
    internal static Border Plate()
    {
        var fill=new LinearGradientBrush(Color.FromArgb(242,38,40,44),Color.FromArgb(242,26,27,30),90);fill.Freeze();
        return new()
        {
            CornerRadius=new(22),BorderThickness=new(1),BorderBrush=Accessibility.HighContrast?SystemColors.WindowTextBrush:UI.Brush("#1AFFFFFF"),
            Background=Accessibility.HighContrast?SystemColors.WindowBrush:fill,
            Effect=Motion.SimplifyEffects||Accessibility.HighContrast?null:new System.Windows.Media.Effects.DropShadowEffect{BlurRadius=26,ShadowDepth=8,Direction=270,Opacity=.42,Color=Colors.Black}
        };
    }
    internal void Present(NoticeCard next,long revision,double seconds,int waiting)
    {
        card=next;Revision=revision;
        double radius=next.Width<NoticeCard.Body?20:22;plate.CornerRadius=new(radius);
        next.Root.CornerRadius=new(radius-1);plate.Child=next.Root;
        Width=next.Width+2*Shadow;Waiting(waiting);
        timer.Interval=TimeSpan.FromSeconds(seconds);
        if(!IsVisible)Show();
        Restart();
        if(!Motion.Enabled)return;
        slide.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(-14,0,TimeSpan.FromMilliseconds(220)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}});
        host.Opacity=0;Motion.Fade(host,1,180);
    }
    internal void Waiting(int count){card?.Waiting(count);NoticeStack.Fill(stack,count);PlaceStack();}
    private void PlaceStack()=>NoticeStack.Place(stack,plate.ActualWidth,plate.ActualHeight);
    // The painted island in this window's units; below is false when the island sits at the bottom edge.
    internal void Place(double center,double edge,bool below)
    {
        Left=center-Width/2;
        Top=below?edge:edge-Math.Max(0,ActualHeight);
    }
    internal void Dismiss(){timer.Stop();Revision=0;card=null;plate.Child=null;if(IsVisible)Hide();}
    private void Restart(){timer.Stop();if(IsVisible)timer.Start();}
}

// The edges of the next cards under the one on show.
internal static class NoticeStack
{
    private const int Most=2;
    internal static void Fill(Canvas stack,int waiting)
    {
        int count=Math.Clamp(waiting,0,Most);
        if(stack.Children.Count==count)return;
        stack.Children.Clear();stack.IsHitTestVisible=false;
        for(int i=count-1;i>=0;i--)
            stack.Children.Add(new Border{Height=26,CornerRadius=new(0,0,20,20),BorderThickness=new(0,0,0,1),Tag=i,Opacity=.9-i*.25,
                Background=Accessibility.HighContrast?SystemColors.WindowBrush:UI.Brush("#212327"),BorderBrush=Accessibility.HighContrast?SystemColors.WindowTextBrush:UI.Brush("#1FFFFFFF")});
    }
    internal static void Place(Canvas stack,double width,double height,double left=0,double top=0)
    {
        foreach(Border edge in stack.Children)
        {
            int depth=(int)edge.Tag;
            edge.Width=Math.Max(0,width*(.78-depth*.06));
            Canvas.SetLeft(edge,left+(width-edge.Width)/2);Canvas.SetTop(edge,top+height-26+11+depth*7);
            // Only the part below the alert is drawn: a translucent island would show the rest through itself.
            edge.Clip=new RectangleGeometry(new Rect(0,15-depth*7,edge.Width,26));
        }
    }
}
