using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MayBi;

// The frame of a picture the person sent: the island's glass. With the lens on, the wallpaper bends at its rim;
// without it, or over another program's window, a light veil and the same bright edge remain.
internal sealed class GlassBubble:Border
{
    private readonly Brush veil,tint;
    private ScrollViewer? scroll;
    internal GlassBubble(Brush veil,Brush tint)
    {
        this.veil=veil;this.tint=tint;Background=Brushes.Transparent;
        Loaded+=(_,_)=>
        {
            DependencyObject? parent=this;while(parent!=null&&parent is not ScrollViewer)parent=VisualTreeHelper.GetParent(parent);
            if(scroll!=null)scroll.ScrollChanged-=Scrolled;
            scroll=parent as ScrollViewer;if(scroll!=null)scroll.ScrollChanged+=Scrolled;
        };
        Unloaded+=(_,_)=>{if(scroll!=null)scroll.ScrollChanged-=Scrolled;scroll=null;};
    }
    // The wallpaper stays where it is while the chat moves over it.
    private void Scrolled(object sender,ScrollChangedEventArgs e){if(LiquidGlass.Wanted("Island"))InvalidateVisual();}
    protected override void OnRender(DrawingContext dc)
    {
        if(ActualWidth<=0||ActualHeight<=0)return;
        var bounds=new Rect(RenderSize);var contour=Outline(bounds,CornerRadius);
        if(Accessibility.HighContrast){dc.DrawGeometry(SystemColors.WindowBrush,new Pen(SystemColors.WindowTextBrush,1),contour);return;}
        if(LiquidGlass.Wanted("Island"))
        {
            LiquidGlass.Track(this);
            if(LiquidGlass.Render(this,bounds,CornerRadius.TopLeft) is {} bent)
            {
                dc.PushClip(contour);dc.DrawImage(bent,bounds);dc.Pop();
                // The words under the picture need more of the tint than its frame.
                dc.PushOpacityMask(new LinearGradientBrush(Alpha(LiquidGlass.Tint),Alpha(Math.Max(.58,LiquidGlass.Tint)),90));
                dc.DrawGeometry(tint,null,contour);dc.Pop();
                LiquidGlass.DrawRim(dc,contour,bounds);return;
            }
        }
        dc.DrawGeometry(veil,null,contour);LiquidGlass.DrawRim(dc,contour,bounds);
    }
    private static Color Alpha(double value)=>Color.FromArgb((byte)Math.Round(Math.Clamp(value,0,1)*255),0,0,0);
    internal static Geometry Outline(Rect r,CornerRadius c)
    {
        var shape=new StreamGeometry();
        using(var draw=shape.Open())
        {
            void Corner(Point to,double radius)=>draw.ArcTo(to,new Size(radius,radius),0,false,SweepDirection.Clockwise,true,true);
            draw.BeginFigure(new(r.Left+c.TopLeft,r.Top),true,true);
            draw.LineTo(new(r.Right-c.TopRight,r.Top),true,true);Corner(new(r.Right,r.Top+c.TopRight),c.TopRight);
            draw.LineTo(new(r.Right,r.Bottom-c.BottomRight),true,true);Corner(new(r.Right-c.BottomRight,r.Bottom),c.BottomRight);
            draw.LineTo(new(r.Left+c.BottomLeft,r.Bottom),true,true);Corner(new(r.Left,r.Bottom-c.BottomLeft),c.BottomLeft);
            draw.LineTo(new(r.Left,r.Top+c.TopLeft),true,true);Corner(new(r.Left+c.TopLeft,r.Top),c.TopLeft);
        }
        shape.Freeze();return shape;
    }
}
