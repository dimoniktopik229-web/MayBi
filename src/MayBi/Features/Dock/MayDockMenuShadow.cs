using System;
using System.Windows;
using System.Windows.Media;

namespace MayBi;

// The soft shadow under a MayDock menu (mockup A: 10 px down, 18 px blur).
// It sits in the transparent margin around the menu surface and never under
// it, so the glass backdrop is not darkened. The blur is approximated with
// stacked rings whose alpha follows a Gaussian edge.
internal sealed class MayDockMenuShadow:FrameworkElement
{
    // Room around the menu surface for the shadow, in DIPs. MayDockMenu.xaml
    // repeats these numbers on MenuSurface and SubmenuSurface.
    internal static readonly Thickness Space=new(40,30,40,50);
    internal const double Drop=10,Blur=18;
    public static readonly DependencyProperty RoundingProperty=DependencyProperty.Register(
        nameof(Rounding),typeof(double),typeof(MayDockMenuShadow),new FrameworkPropertyMetadata(16d,FrameworkPropertyMetadataOptions.AffectsRender));
    public double Rounding{get=>(double)GetValue(RoundingProperty);set=>SetValue(RoundingProperty,value);}
    public static readonly DependencyProperty ShadowColorProperty=DependencyProperty.Register(
        nameof(ShadowColor),typeof(Color),typeof(MayDockMenuShadow),new FrameworkPropertyMetadata(Colors.Transparent,FrameworkPropertyMetadataOptions.AffectsRender));
    public Color ShadowColor{get=>(Color)GetValue(ShadowColorProperty);set=>SetValue(ShadowColorProperty,value);}
    public static readonly DependencyProperty SurfaceProperty=DependencyProperty.Register(
        nameof(Surface),typeof(Thickness),typeof(MayDockMenuShadow),new FrameworkPropertyMetadata(Space,FrameworkPropertyMetadataOptions.AffectsRender));
    // Where the menu surface sits inside this element.
    public Thickness Surface{get=>(Thickness)GetValue(SurfaceProperty);set=>SetValue(SurfaceProperty,value);}
    public MayDockMenuShadow(){IsHitTestVisible=false;Focusable=false;SnapsToDevicePixels=false;}

    protected override void OnRender(DrawingContext dc)
    {
        var color=ShadowColor;if(color.A==0)return;
        double Radius=Rounding;var s=Surface;double w=ActualWidth-s.Left-s.Right,h=ActualHeight-s.Top-s.Bottom;
        if(w<=Radius*2||h<=Radius*2)return;
        var menu=new Rect(s.Left,s.Top,w,h);
        var hole=new RectangleGeometry(menu,Radius,Radius);hole.Freeze();
        var shadow=menu;shadow.Offset(0,Drop);
        double strength=color.A/255d;const double step=2;
        double outer=Math.Min(Math.Min(s.Left,s.Right),Math.Min(s.Top+Drop,s.Bottom-Drop))-step;
        // Coverage at distance d outside the shadow edge is Gaussian; each ring
        // adds just enough alpha for the stack to reach it.
        double Target(double d)=>strength*0.5*Erfc(d/(Blur*Math.Sqrt(2)));
        for(double e=outer;e>=-Blur*1.4;e-=step)
        {
            double a=1-(1-Target(e))/(1-Target(e+step));
            if(a<=0.0005)continue;
            var r=shadow;r.Inflate(e,e);if(r.Width<=0||r.Height<=0)break;
            double radius=Math.Max(0,Radius+e);
            var ring=new CombinedGeometry(GeometryCombineMode.Exclude,new RectangleGeometry(r,radius,radius),hole);ring.Freeze();
            var brush=new SolidColorBrush(Color.FromArgb((byte)Math.Round(Math.Clamp(a,0,1)*255),color.R,color.G,color.B));brush.Freeze();
            dc.DrawGeometry(brush,null,ring);
        }
    }
    // Abramowitz and Stegun 7.1.26, good to about 1e-7.
    private static double Erfc(double x)
    {
        double z=Math.Abs(x),t=1/(1+0.3275911*z);
        double y=t*(0.254829592+t*(-0.284496736+t*(1.421413741+t*(-1.453152027+t*1.061405429))))*Math.Exp(-z*z);
        return x>=0?y:2-y;
    }
}
