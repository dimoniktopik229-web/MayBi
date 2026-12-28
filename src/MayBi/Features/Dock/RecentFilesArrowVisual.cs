using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace MayBi;

internal static class RecentFilesArrowVisual
{
    internal const double LipRise=7;
    internal const double LipReserve=LipRise+2;
    internal const double CornerLength=44;
    internal const double CornerDepth=36;
    internal const double CornerReserve=26;
    private static readonly Geometry Glyph=CreateGlyph();

    internal static double ReservedLength(string side,double available)
        =>side=="Corner"?Math.Min(CornerReserve,available*.24):0;

    private static Geometry CreateGlyph()
    {
        // revision-02 references use a fine open chevron, with no stem or tray.
        var geometry=Geometry.Parse("M 2,8.5 L 7,3.5 L 12,8.5");
        geometry.Freeze();
        return geometry;
    }

    internal static FrameworkElement Create(string edge,double size,Brush ink,ScaleTransform? hoverScale=null)
    {
        var path=new Path
        {
            Data=Glyph,Width=14,Height=14,Stroke=ink,StrokeThickness=1.25,
            StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,StrokeLineJoin=PenLineJoin.Round,
            RenderTransformOrigin=new(.5,.5),RenderTransform=hoverScale??Transform.Identity
        };
        return new Viewbox
        {
            Child=path,Width=size,Height=size,IsHitTestVisible=false,
            RenderTransformOrigin=new(.5,.5),RenderTransform=new RotateTransform(edge switch{"Top"=>180,"Left"=>90,"Right"=>-90,_=>0})
        };
    }

    internal static FrameworkElement CreateCorner(string edge,Brush ink,double radius,bool open=false,ScaleTransform? hoverScale=null)
    {
        var canvas=new Canvas{Width=CornerLength,Height=CornerDepth,IsHitTestVisible=false};
        canvas.Clip=new RectangleGeometry(new Rect(-radius-.5,.5,CornerLength+radius,CornerDepth+radius),radius,radius);
        canvas.Children.Add(new Path{Data=Geometry.Parse("M 0,0 L 44,0 L 44,36 Z"),Fill=ink,Opacity=.10});
        canvas.Children.Add(new Path{Data=Geometry.Parse("M 0,0 L 44,36"),Stroke=ink,StrokeThickness=.7,Opacity=.35});
        var glyph=Create(open?"Top":"Bottom",14,ink,hoverScale);
        Canvas.SetLeft(glyph,20);
        Canvas.SetTop(glyph,8);
        canvas.Children.Add(glyph);
        // Mirror the fold across the dock's inner edge and keep it at the
        // end of the row on all four edges.
        canvas.RenderTransform=edge switch
        {
            "Top"=>new MatrixTransform(1,0,0,-1,0,CornerDepth),
            "Left"=>new MatrixTransform(0,1,-1,0,CornerDepth,0),
            "Right"=>new MatrixTransform(0,1,1,0,0,0),
            _=>Transform.Identity
        };
        bool vertical=edge is "Left" or "Right";
        var host=new Canvas{Width=vertical?CornerDepth:CornerLength,Height=vertical?CornerLength:CornerDepth,IsHitTestVisible=false};
        host.Children.Add(canvas);
        return host;
    }

    internal static void SetHover(ScaleTransform scale,bool hovered)
    {
        if(!Motion.Enabled||Motion.Interaction=="Off")
        {
            scale.BeginAnimation(ScaleTransform.ScaleXProperty,null);
            scale.BeginAnimation(ScaleTransform.ScaleYProperty,null);
            scale.ScaleX=scale.ScaleY=1;
            return;
        }
        double next=hovered?(Motion.Interaction=="Expressive"?1.12:1.10):1;
        if((double)scale.GetAnimationBaseValue(ScaleTransform.ScaleXProperty)==next)return;
        Motion.To(scale,ScaleTransform.ScaleXProperty,next,160);
        Motion.To(scale,ScaleTransform.ScaleYProperty,next,160);
    }
}
