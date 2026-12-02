using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace MayBi;

// Only the decorative surface is supersampled. Children (especially text and
// editors) stay in the native WPF visual tree and keep their own pixel grid.
internal sealed class AppearanceContourBorder : Border
{
    // 2× BGRA32 costs 16 bytes per physical surface pixel. Large expanded
    // groups use the corrected native vector instead of an unbounded texture.
    private const double MaxCachedPhysicalPixels=96_000;
    private BitmapSource? surface;
    private Size surfaceSize;
    private DpiScale surfaceDpi;
    private bool updatePending;

    internal AppearanceContourBorder()
    {
        RenderOptions.SetBitmapScalingMode(this,BitmapScalingMode.Linear);
    }

    protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if(e.Property==BackgroundProperty||e.Property==BorderBrushProperty||
           e.Property==BorderThicknessProperty||e.Property==CornerRadiusProperty)
        {
            surface=null;
            QueueSurface();
        }
    }

    protected override Size ArrangeOverride(Size arrangeSize)
    {
        var result=base.ArrangeOverride(arrangeSize);
        PrepareSurface(arrangeSize);
        return result;
    }

    private void QueueSurface()
    {
        if(updatePending||!IsLoaded||!CanCache(RenderSize,VisualTreeHelper.GetDpi(this)))return;
        updatePending=true;
        _=Dispatcher.BeginInvoke(DispatcherPriority.Render,()=>
        {
            updatePending=false;
            PrepareSurface(RenderSize);
            InvalidateVisual();
        });
    }

    protected override void OnRender(DrawingContext context)
    {
        var radius=CornerRadius;
        var edge=BorderThickness;
        if(Accessibility.HighContrast||radius.TopLeft!=radius.TopRight||radius.TopLeft!=radius.BottomLeft||
           radius.TopLeft!=radius.BottomRight||edge.Left!=edge.Right||edge.Left!=edge.Top||edge.Left!=edge.Bottom)
        {
            base.OnRender(context);return;
        }
        if(RenderSize.Width<=0||RenderSize.Height<=0)return;
        var dpi=VisualTreeHelper.GetDpi(this);
        if(!CanCache(RenderSize,dpi))
        {
            surface=null;DrawSurface(context,RenderSize);return;
        }
        if(surface==null||surfaceSize!=RenderSize||surfaceDpi.DpiScaleX!=dpi.DpiScaleX||surfaceDpi.DpiScaleY!=dpi.DpiScaleY)
        {
            // Never render another visual from inside WPF's render callback.
            // A freshly changed brush uses its native surface for this frame.
            DrawSurface(context,RenderSize);QueueSurface();return;
        }
        // Match the bitmap's physical bounds instead of squeezing a ceil'ed
        // texture into a fractional size, which would soften straight sides.
        context.DrawImage(surface,new Rect(0,0,surface.PixelWidth/(dpi.DpiScaleX*2),surface.PixelHeight/(dpi.DpiScaleY*2)));
    }

    private void PrepareSurface(Size size)
    {
        var dpi=VisualTreeHelper.GetDpi(this);
        if(!CanCache(size,dpi)){surface=null;return;}
        if(surface==null||surfaceSize!=size||surfaceDpi.DpiScaleX!=dpi.DpiScaleX||surfaceDpi.DpiScaleY!=dpi.DpiScaleY)
        {
            // Two samples per physical pixel soften curved coverage without
            // blurring the native text or allocating again while scrolling.
            const double sampling=2;
            int width=Math.Max(1,(int)Math.Ceiling(size.Width*dpi.DpiScaleX*sampling));
            int height=Math.Max(1,(int)Math.Ceiling(size.Height*dpi.DpiScaleY*sampling));
            var visual=new DrawingVisual();
            using(var drawing=visual.RenderOpen())DrawSurface(drawing,size);
            var bitmap=new RenderTargetBitmap(width,height,96*dpi.DpiScaleX*sampling,96*dpi.DpiScaleY*sampling,PixelFormats.Pbgra32);
            bitmap.Render(visual);bitmap.Freeze();surface=bitmap;surfaceSize=size;surfaceDpi=dpi;
        }
    }

    private bool CanCache(Size size,DpiScale dpi)=>!Accessibility.HighContrast&&size.Width>0&&size.Height>0&&
        size.Width*dpi.DpiScaleX*size.Height*dpi.DpiScaleY<=MaxCachedPhysicalPixels;

    private void DrawSurface(DrawingContext drawing,Size size)
    {
        double half=BorderThickness.Left/2;
        var bounds=new Rect(half,half,Math.Max(0,size.Width-BorderThickness.Left),Math.Max(0,size.Height-BorderThickness.Top));
        double corner=Math.Max(0,Math.Min(CornerRadius.TopLeft,Math.Min(size.Width,size.Height)/2)-half);
        var pen=BorderBrush==null||BorderThickness.Left<=0?null:new Pen(BorderBrush,BorderThickness.Left);
        drawing.DrawRoundedRectangle(Background,pen,bounds,corner,corner);
    }
}
