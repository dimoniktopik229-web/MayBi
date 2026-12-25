using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace MayBi;

// The mark of a window kept on top (approved mockup wn-pin): a round pin over its top right corner that opens into
// "On top of all" under the pointer; a click there unpins the window.
internal sealed class WindowPinMark:Grid
{
    internal const double Side=42,Shade=17;
    // In a title bar there is less room than over a corner.
    internal const double Inside=32/Side;
    private static readonly Geometry pin=Geometry.Parse("M13.33 2.62a2 2 0 0 0-3.2.52L8.38 6.6a1.5 1.5 0 0 1-.78.72L4 8.75a1 1 0 0 0-.33 1.64l2.61 2.6L3 16.3v.7h.7L7 13.72l2.61 2.6a1 1 0 0 0 1.64-.33l1.43-3.59q.22-.53.72-.78l3.46-1.73a2 2 0 0 0 .52-3.2z");
    private readonly Border pill=new(){Height=Side,Width=Side,CornerRadius=new(Side/2),HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Top,
        Background=UI.Brush("#F2221E1C"),BorderBrush=UI.Brush("#26FFFFFF"),BorderThickness=new(1),
        Effect=new DropShadowEffect{Color=Colors.Black,Opacity=.4,BlurRadius=14,ShadowDepth=5,Direction=270}};
    private readonly Border disc=new(){Width=32,Height=32,CornerRadius=new(16),HorizontalAlignment=HorizontalAlignment.Right,Margin=new(0,0,4,0)};
    private readonly System.Windows.Shapes.Path glyph=new(){Data=pin,Width=20,Height=20,Stretch=Stretch.None};
    private readonly TextBlock label=new(){FontFamily=MayDockMenuLook.CardFont,FontSize=16,FontWeight=FontWeights.Bold,Foreground=Brushes.White,Opacity=0,
        VerticalAlignment=VerticalAlignment.Center,TextWrapping=TextWrapping.NoWrap};
    internal double OpenWidth{get;}
    internal bool Open{get;private set;}
    internal WindowPinMark()
    {
        label.Text=Localization.Text("On top of all");label.Measure(new(double.PositiveInfinity,double.PositiveInfinity));
        OpenWidth=Math.Ceiling(label.DesiredSize.Width+Side+20);
        disc.Child=new Viewbox{Width=17,Height=17,Child=glyph,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
        // The words are laid out at their full width, so the opening pill uncovers them instead of squeezing them.
        var words=new Canvas{ClipToBounds=true,Margin=new(0,0,Side-2,0)};Canvas.SetRight(label,7);Canvas.SetTop(label,Math.Round((Side-2-label.DesiredSize.Height)/2));words.Children.Add(label);
        var inside=new Grid();inside.Children.Add(words);inside.Children.Add(disc);pill.Child=inside;
        Margin=new(Shade);Width=OpenWidth;Height=Side;HorizontalAlignment=HorizontalAlignment.Right;VerticalAlignment=VerticalAlignment.Top;Children.Add(pill);
        Cursor=System.Windows.Input.Cursors.Hand;
    }
    internal void Paint(Color color)
    {
        if(disc.Background is SolidColorBrush now&&now.Color==color)return;
        disc.Background=new SolidColorBrush(color);
        glyph.Fill=.299*color.R+.587*color.G+.114*color.B>130?UI.Brush("#2B160C"):Brushes.White;
    }
    private static readonly Transform smaller=Smaller();
    private static Transform Smaller(){var scale=new ScaleTransform(Inside,Inside);scale.Freeze();return scale;}
    internal void Fit(bool inside){var wanted=inside?smaller:Transform.Identity;if(!ReferenceEquals(LayoutTransform,wanted))LayoutTransform=wanted;}
    internal void SetOpen(bool open)
    {
        if(Open==open)return;Open=open;
        double from=pill.ActualWidth>0?pill.ActualWidth:Side,to=open?OpenWidth:Side;pill.BeginAnimation(WidthProperty,null);pill.Width=to;
        if(Motion.Enabled)pill.BeginAnimation(WidthProperty,new System.Windows.Media.Animation.DoubleAnimation(from,to,TimeSpan.FromMilliseconds(open?400:350)){EasingFunction=new System.Windows.Media.Animation.QuarticEase{EasingMode=System.Windows.Media.Animation.EasingMode.EaseOut},FillBehavior=System.Windows.Media.Animation.FillBehavior.Stop});
        Motion.Fade(label,open?1:0,open?240:120,open?120:0);
    }
}

internal sealed class WindowPinBadge:Window
{
    private readonly WindowPinMark mark=new();
    private nint hwnd;
    private bool through=true,pressed;
    internal WindowPinBadge(Action unpin)
    {
        Title="MayBi";AllowsTransparency=true;WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;ShowActivated=false;ShowInTaskbar=false;Focusable=false;
        Background=Brushes.Transparent;Content=mark;Left=Top=-32000;Width=mark.OpenWidth+2*WindowPinMark.Shade;Height=WindowPinMark.Side+2*WindowPinMark.Shade;
        SourceInitialized+=(_,_)=>
        {
            hwnd=new WindowInteropHelper(this).Handle;
            Native.SetWindowLong(hwnd,-20,Native.GetWindowLong(hwnd,-20)|0x080000A0);
        };
        mark.MouseLeftButtonDown+=(_,e)=>{pressed=true;e.Handled=true;};
        mark.MouseLeave+=(_,_)=>pressed=false;
        mark.MouseLeftButtonUp+=(_,e)=>{e.Handled=true;if(pressed){pressed=false;unpin();}};
    }

    // Where the round pin goes, in pixels: over the corner as in the mockup, 13 from the side and 10 deep into the window;
    // when there is no room above the window (maximized or at the top of the screen), inside the title bar, left of its buttons.
    internal static (int Right,int Top,bool Inside) Place(Native.Rect frame,int workTop,double scale)
    {
        int above=frame.Top-(int)Math.Round((WindowPinMark.Side-10)*scale);
        return above>=workTop?(frame.Right-(int)Math.Round(13*scale),above,false):(frame.Right-(int)Math.Round(150*scale),Math.Max(frame.Top,workTop),true);
    }
    // The closed pin opens from its part above the window only: the part over the title bar belongs to the window's buttons.
    internal static bool Under(int x,int y,int right,int top,int frameTop,bool inside,bool open,double openWidth,double scale)
    {
        double size=scale*(inside?WindowPinMark.Inside:1),side=WindowPinMark.Side*size;
        return x>=right-(open?openWidth*size:side)&&x<right&&y>=top&&y<(open||inside?top+side:frameTop);
    }
    internal bool Opened=>mark.Open;
    internal static bool Covers(Native.Rect frame,System.Drawing.Rectangle screen)=>
        frame.Left<=screen.Left&&frame.Top<=screen.Top&&frame.Right>=screen.Right&&frame.Bottom>=screen.Bottom;

    internal void Follow(nint target,Color color,bool hidden)
    {
        var screen=System.Windows.Forms.Screen.FromHandle(target);
        if(hidden||Native.IsIconic(target)||!Native.IsWindowVisible(target)||DwmGetWindowAttribute(target,14,out int cloaked,4)==0&&cloaked!=0||
            DwmGetWindowAttribute(target,9,out Native.Rect frame,Marshal.SizeOf<Native.Rect>())!=0&&!Native.GetWindowRect(target,out frame)||Covers(frame,screen.Bounds))
        {if(IsVisible){Hide();mark.SetOpen(false);Through(true);}return;}
        mark.Paint(color);if(!IsVisible)Show();
        double scale=Native.Scale(screen);var (right,top,inside)=Place(frame,screen.WorkingArea.Top,scale);mark.Fit(inside);
        int shade=(int)Math.Round(WindowPinMark.Shade*scale),width=(int)Math.Ceiling(Width*scale),height=(int)Math.Ceiling(Height*scale);
        // Just above its own window: whatever covers that window covers the pin too.
        nint before=GetWindow(target,3);bool ordered=before==hwnd;
        Native.SetWindowPos(hwnd,ordered?0:before,right+shade-width,top-shade,width,height,0x0010|0x0200|(ordered?0x0004u:0));
        // The closed pin lets every click through, so the pointer is asked for instead of waiting for its messages.
        // Only the open one, with its words read, takes the click that unpins.
        if(!GetCursorPos(out var at))return;
        mark.SetOpen(Under(at.X,at.Y,right,top,frame.Top,inside,mark.Open,mark.OpenWidth,scale));Through(!mark.Open);
    }
    private void Through(bool on)
    {
        if(through==on||hwnd==0)return;through=on;
        int style=Native.GetWindowLong(hwnd,-20);Native.SetWindowLong(hwnd,-20,on?style|0x20:style&~0x20);
    }
    [StructLayout(LayoutKind.Sequential)]private struct Spot{public int X,Y;}
    [DllImport("user32.dll")]private static extern bool GetCursorPos(out Spot point);
    [DllImport("user32.dll")]private static extern nint GetWindow(nint window,uint relation);
    [DllImport("dwmapi.dll")]private static extern int DwmGetWindowAttribute(nint window,int attribute,out int value,int size);
    [DllImport("dwmapi.dll")]private static extern int DwmGetWindowAttribute(nint window,int attribute,out Native.Rect value,int size);
}
