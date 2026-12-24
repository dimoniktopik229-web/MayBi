using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace MayBi;

// How the closed island shows volume and brightness: the thin line below ("Line", drawn by the transfer line itself),
// a thicker bar in the middle, the whole island filling with colour, or separate steps.
internal static class IslandFeedbackLook
{
    internal const string Line="Line",Middle="Middle",Fill="Fill",Ticks="Ticks";
    internal static readonly string[] All={Line,Middle,Fill,Ticks};
    internal static string Normalize(string? look)=>Array.IndexOf(All,look)>=0?look!:Line;
    // The coloured island would hide text in high contrast, so the plain line stays there.
    internal static string For(Settings settings)=>Accessibility.HighContrast?Line:Normalize(settings.IslandVolumeLook);
}

internal sealed class IslandFeedbackMeter : FrameworkElement
{
    // The number keeps one place for one, two and three digits, so the bar never changes its length.
    internal const double IconGap=28.5,NumberPlace=45;
    private const double BarHeight=6,TickWidth=5,TickHeight=14,TickPitch=12.83;
    private static readonly DependencyProperty ShownProperty=DependencyProperty.Register("Shown",typeof(double),typeof(IslandFeedbackMeter),new FrameworkPropertyMetadata(0d,FrameworkPropertyMetadataOptions.AffectsRender));
    private static readonly Brush track=Frozen(Color.FromArgb(0x26,255,255,255));
    private string look=IslandFeedbackLook.Line;
    private Rect body;
    private Color accent;
    private double target=-1;
    internal IslandFeedbackMeter(){IsHitTestVisible=false;Visibility=Visibility.Collapsed;}
    internal double Shown=>(double)GetValue(ShownProperty);
    internal string Look=>look;
    // body is the closed island with its shoulders for "Fill", and the space between icon and number for the others.
    internal void Show(string look,Rect body,Color accent,double level)
    {
        level=double.IsFinite(level)?Math.Clamp(level,0,1):0;
        bool appears=Visibility!=Visibility.Visible||this.look!=look;
        if(appears||this.body!=body||this.accent!=accent){this.look=look;this.body=body;this.accent=accent;InvalidateVisual();}
        Visibility=Visibility.Visible;
        if(level==target&&!appears)return;
        double from=Shown;target=level;BeginAnimation(ShownProperty,null);SetValue(ShownProperty,level);
        if(!appears&&IsVisible&&Motion.Enabled)BeginAnimation(ShownProperty,new DoubleAnimation(from,level,TimeSpan.FromMilliseconds(180)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop});
    }
    internal void Hide(){if(Visibility==Visibility.Collapsed)return;Visibility=Visibility.Collapsed;target=-1;}
    internal static int Ticks(double width)=>Math.Max(6,(int)Math.Round((width-TickWidth)/TickPitch)+1);
    internal static int LitTicks(double level,int count)=>level<=0?0:Math.Clamp((int)Math.Round(level*count),1,count);
    protected override void OnRender(DrawingContext drawing)
    {
        if(body.Width<=0||body.Height<=0)return;
        double level=Shown;var ink=Frozen(accent);
        if(look==IslandFeedbackLook.Fill)
        {
            if(level<=0)return;
            Color Shade(double light)=>Color.FromArgb(158,Dim(accent.R,light),Dim(accent.G,light),Dim(accent.B,light));
            var brush=new LinearGradientBrush(Shade(1),Shade(.775),90);brush.Freeze();
            drawing.DrawRectangle(brush,null,new Rect(body.X,body.Y,body.Width*level,body.Height));return;
        }
        double middle=body.Y+body.Height/2;
        if(look==IslandFeedbackLook.Ticks)
        {
            int count=Ticks(body.Width),lit=LitTicks(level,count);double step=(body.Width-TickWidth)/(count-1);
            for(int i=0;i<count;i++)drawing.DrawRoundedRectangle(i<lit?ink:track,null,new Rect(body.X+i*step,middle-TickHeight/2,TickWidth,TickHeight),TickWidth/2,TickWidth/2);
            return;
        }
        var bar=new Rect(body.X,middle-BarHeight/2,body.Width,BarHeight);
        drawing.DrawRoundedRectangle(track,null,bar,BarHeight/2,BarHeight/2);
        if(level>0)drawing.DrawRoundedRectangle(ink,null,new Rect(bar.X,bar.Y,Math.Max(BarHeight,bar.Width*level),BarHeight),BarHeight/2,BarHeight/2);
    }
    // A deeper tone of the accent: white text stays readable on it.
    private static byte Dim(byte value,double light)=>(byte)Math.Round(Math.Max(0,value-36)*light);
    private static Brush Frozen(Color color){var brush=new SolidColorBrush(color);brush.Freeze();return brush;}
}
