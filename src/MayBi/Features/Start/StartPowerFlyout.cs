using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace MayBi;

internal static class StartPowerFlyoutContour
{
    internal static Geometry Create(Rect box,Point anchor,bool above,bool pointer=true)
    {
        double radius=Math.Min(pointer?22:CornerStartLayout.OpenRadius,Math.Min(box.Width,box.Height)/2);
        double half=Math.Min(18,Math.Max(0,(box.Width-2*radius)/2));
        // Not Math.Clamp: in a narrow box both limits are the same point and rounding can put them in the wrong order.
        double center=Math.Min(Math.Max(anchor.X,box.Left+radius+half),box.Right-radius-half);
        bool tail=pointer&&half>0&&(above?anchor.Y>box.Bottom:anchor.Y<box.Top);
        double left=center-half,right=center+half,k=radius*.5522847498;
        var contour=new StreamGeometry();using(var c=contour.Open())
        {
            c.BeginFigure(new(box.Left+radius,box.Top),true,true);
            if(tail&&!above)
            {
                c.LineTo(new(left,box.Top),true,false);
                c.BezierTo(new(left+half*.55,box.Top),new(anchor.X-3,anchor.Y),anchor,true,true);
                c.BezierTo(new(anchor.X+3,anchor.Y),new(right-half*.55,box.Top),new(right,box.Top),true,true);
            }
            c.LineTo(new(box.Right-radius,box.Top),true,false);
            c.BezierTo(new(box.Right-radius+k,box.Top),new(box.Right,box.Top+radius-k),new(box.Right,box.Top+radius),true,true);
            c.LineTo(new(box.Right,box.Bottom-radius),true,false);
            c.BezierTo(new(box.Right,box.Bottom-radius+k),new(box.Right-radius+k,box.Bottom),new(box.Right-radius,box.Bottom),true,true);
            if(tail&&above)
            {
                c.LineTo(new(right,box.Bottom),true,false);
                c.BezierTo(new(right-half*.55,box.Bottom),new(anchor.X+3,anchor.Y),anchor,true,true);
                c.BezierTo(new(anchor.X-3,anchor.Y),new(left+half*.55,box.Bottom),new(left,box.Bottom),true,true);
            }
            c.LineTo(new(box.Left+radius,box.Bottom),true,false);
            c.BezierTo(new(box.Left+radius-k,box.Bottom),new(box.Left,box.Bottom-radius+k),new(box.Left,box.Bottom-radius),true,true);
            c.LineTo(new(box.Left,box.Top+radius),true,false);
            c.BezierTo(new(box.Left,box.Top+radius-k),new(box.Left+radius-k,box.Top),new(box.Left+radius,box.Top),true,true);
        }
        contour.Freeze();return contour;
    }
}

internal sealed class StartPowerFlyout:Grid,IDisposable
{
    private bool disposed,closing,reflowing;
    private readonly bool denseFallback;
    private readonly Action? disposedAction;
    private static readonly Brush denseMaterial=DenseMaterial();
    private static Brush DenseMaterial(){var brush=new LinearGradientBrush(new GradientStopCollection{new(Color.FromArgb(250,52,56,68),0),new(Color.FromArgb(247,29,33,44),.45),new(Color.FromArgb(250,24,28,38),1)},new Point(0,0),new Point(.8,1));brush.Freeze();return brush;}
    private readonly StartPowerView view;
    internal StartPowerView PowerView=>view;
    private readonly Point anchor;
    private Rect bounds;
    private readonly double hostHeight;
    internal const double Edge=16;
    internal static double Top(double anchor,bool above,double height,double host)=>above?Math.Max(Edge,anchor-10-height):Math.Max(Edge,Math.Min(anchor+10,host-Edge-height));
    private readonly bool above;
    private readonly Path skin=new(){Fill=MayFinderAppearance.Surface,Stroke=MayFinderAppearance.Line,StrokeThickness=.8};
    // Shares the Start HWND backdrop; the flyout itself is a retained clipped shape.
    internal string GlassStatus=>denseFallback?"Dense retained readability fallback: graphics acceleration is unavailable.":MayFinderGlass.Status(Window.GetWindow(this)??throw new InvalidOperationException("Flyout has no host."));
    private readonly TranslateTransform shift=new();
    private static readonly DependencyProperty RevealProperty=DependencyProperty.Register("Reveal",typeof(double),typeof(StartPowerFlyout),new PropertyMetadata(0d,(d,_)=>((StartPowerFlyout)d).Paint()));
    internal StartPowerFlyout(StartPowerView view,Point anchor,Rect bounds,bool above=true,bool denseFallback=false,Action? disposedAction=null,double hostHeight=double.PositiveInfinity)
    {
        this.view=view;this.anchor=anchor;this.bounds=bounds;this.above=above;this.denseFallback=denseFallback;this.disposedAction=disposedAction;this.hostHeight=hostHeight;if(denseFallback)skin.Fill=GlassTransparency.Apply(denseMaterial,minimumAlpha:.65);
        Children.Add(skin);view.Width=bounds.Width;view.Height=bounds.Height;view.HorizontalAlignment=HorizontalAlignment.Left;view.VerticalAlignment=VerticalAlignment.Top;view.Margin=new(bounds.Left,bounds.Top,0,0);view.RenderTransform=shift;Children.Add(view);view.ContentChanged+=Reflow;Paint();
    }
    private void Reflow()
    {
        if(disposed||closing||reflowing)return;reflowing=true;
        try{double height=Math.Clamp(view.NaturalHeight(bounds.Width),1,Math.Max(1,hostHeight-2*Edge));bounds=new(bounds.Left,Top(anchor.Y,above,height,hostHeight),bounds.Width,height);view.Height=height;view.Margin=new(bounds.Left,bounds.Top,0,0);Paint();}
        finally{reflowing=false;}
    }
    private void Paint()
    {
        double p=(double)GetValue(RevealProperty);var start=new Rect(anchor.X-18,anchor.Y-18,36,36);
        var box=new Rect(start.X+(bounds.X-start.X)*p,start.Y+(bounds.Y-start.Y)*p,start.Width+(bounds.Width-start.Width)*p,start.Height+(bounds.Height-start.Height)*p);
        // One perimeter gives the card one fill and one outer highlight. It grows out of the power button.
        var geometry=StartPowerFlyoutContour.Create(box,anchor,above,pointer:false);Clip=geometry;skin.Data=geometry;if(p<.999)view.Opacity=0;view.IsHitTestVisible=p>.999;view.IsEnabled=p>.999&&!closing;shift.Y=(above?6:-6)*(1-p);
    }
    internal void Open()=>Animate(1,300,()=>
    {
        if(disposed||closing)return;view.IsEnabled=true;view.Focus();view.Opacity=1;
        if(Motion.Enabled){var fade=new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(120)){FillBehavior=FillBehavior.Stop};StartMotion.Pace(fade);view.BeginAnimation(OpacityProperty,fade);}
    });
    internal void Close(Action done){if(closing||disposed)return;closing=true;view.IsEnabled=false;if(Motion.Enabled&&view.Opacity>0)Motion.Fade(view,0,70,completed:()=>Animate(0,260,done));else{view.Opacity=0;Animate(0,260,done);}}
    private void Animate(double target,int milliseconds,Action? done)
    {
        double from=(double)GetValue(RevealProperty);BeginAnimation(RevealProperty,null);SetValue(RevealProperty,target);
        if(!Motion.Enabled){done?.Invoke();return;}
        view.CacheMode=new BitmapCache();
        var animation=new DoubleAnimation(from,target,TimeSpan.FromMilliseconds(milliseconds)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop};StartMotion.Pace(animation);animation.Completed+=(_,_)=>{if(disposed)return;view.CacheMode=null;done?.Invoke();};BeginAnimation(RevealProperty,animation);
    }
    public void Dispose(){if(disposed)return;disposed=true;view.ContentChanged-=Reflow;BeginAnimation(RevealProperty,null);view.BeginAnimation(OpacityProperty,null);view.CacheMode=null;view.Dispose();Children.Clear();disposedAction?.Invoke();}
}
