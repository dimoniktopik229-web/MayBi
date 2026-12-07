using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace MayBi;

// Retained particles: the compositor moves one drawing; no timer or per-frame redraw.
internal sealed class WeatherAtmosphere : FrameworkElement
{
    private readonly DrawingVisual particles=new();
    private readonly TranslateTransform drift=new();
    private readonly string condition;
    private readonly bool compact;
    private bool reduceMotion;
    private Window? host;
    internal bool IsAnimated=>drift.HasAnimatedProperties;
    internal bool ReduceMotion
    {
        get=>reduceMotion;
        set{if(reduceMotion==value)return;reduceMotion=value;RefreshMotion();}
    }
    internal WeatherAtmosphere(int code,bool compact=false,bool reduceMotion=false)
    {
        condition=WeatherArtwork.ConditionAsset(code);this.compact=compact;this.reduceMotion=reduceMotion;
        IsHitTestVisible=false;Focusable=false;particles.Transform=drift;AddVisualChild(particles);
        Loaded+=(_,_)=>{host=Window.GetWindow(this);if(host!=null)host.StateChanged+=HostChanged;RefreshMotion();};
        Unloaded+=(_,_)=>{if(host!=null)host.StateChanged-=HostChanged;host=null;Stop();};
        IsVisibleChanged+=(_,_)=>RefreshMotion();
        SizeChanged+=(_,_)=>{Draw();RefreshMotion();};
    }
    protected override int VisualChildrenCount=>1;
    protected override Visual GetVisualChild(int index)=>index==0?particles:throw new ArgumentOutOfRangeException(nameof(index));
    private void HostChanged(object? sender,EventArgs e)=>RefreshMotion();
    private void Stop(){drift.BeginAnimation(TranslateTransform.XProperty,null);drift.BeginAnimation(TranslateTransform.YProperty,null);drift.X=0;drift.Y=0;}
    internal void RefreshMotion()
    {
        Stop();Opacity=Accessibility.HighContrast?0:1;
        if(!IsLoaded || !IsVisible || reduceMotion || Accessibility.HighContrast || !Motion.Enabled || host?.WindowState==WindowState.Minimized || ActualHeight<=0 || condition is not ("rain" or "snow" or "storm" or "fog"))return;
        bool fog=condition=="fog";
        var animation=new DoubleAnimation(fog?-12:0,fog?12:ActualHeight,TimeSpan.FromSeconds(fog?12:condition=="snow"?10:5))
        {AutoReverse=fog,RepeatBehavior=RepeatBehavior.Forever};
        if(fog)animation.EasingFunction=new SineEase{EasingMode=EasingMode.EaseInOut};
        Timeline.SetDesiredFrameRate(animation,Math.Min(Motion.FrameLimit,30));animation.Freeze();
        drift.BeginAnimation(fog?TranslateTransform.XProperty:TranslateTransform.YProperty,animation);
    }
    private void Draw()
    {
        double width=ActualWidth,height=ActualHeight;using var dc=particles.RenderOpen();
        if(width<=0 || height<=0)return;
        Clip=new RectangleGeometry(new Rect(0,0,width,height),compact?13:20,compact?13:20);
        if(Accessibility.HighContrast || condition is not ("rain" or "snow" or "storm" or "fog"))return;
        if(condition=="fog")
        {
            var mist=new RadialGradientBrush(Color.FromArgb(16,217,235,244),Colors.Transparent);mist.Freeze();
            for(int band=0;band<3;band++)dc.DrawEllipse(mist,null,new Point(width*(band%2==0?.63:.4),height*(.2+band*.26)),width*.68,Math.Max(12,height*.1));
            return;
        }
        bool snow=condition=="snow";int count=compact?8:snow?18:24;
        var ink=UI.Brush(snow?"#22EFF6FF":"#1BB4DFF0");var pen=new Pen(ink,.8){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};pen.Freeze();
        for(int index=0;index<count;index++)
        {
            double x=width*((index*37+13)%101)/101,y=height*((index*29+7)%97)/97;
            // Three identical tiles make the one-height translation wrap without a visible jump.
            for(int tile=-1;tile<=1;tile++)
            {
                double cy=y+height*tile;
                if(snow)dc.DrawEllipse(ink,null,new Point(x,cy),index%3==0?1.5:1,index%3==0?1.5:1);
                else dc.DrawLine(pen,new Point(x+2,cy),new Point(x-2,cy+(compact?12:20)));
            }
        }
    }
}
