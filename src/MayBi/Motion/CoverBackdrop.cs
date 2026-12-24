using System;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

// The cover itself as the background of the opened player: softened and darkened, so white text and controls
// stay readable on any picture.
internal static class CoverBackdrop
{
    private const int Side=96;
    // How much of the picture's own light stays, and the brightest the result may get (of 255):
    // the grey name of the artist must stay readable even on a white cover.
    internal const double Light=.55,Brightest=62;
    private static readonly ConditionalWeakTable<ImageSource,BitmapSource> prepared=new();
    internal static ImageSource? Of(ImageSource? cover)
    {
        if(cover==null||!(cover.Width>0&&cover.Height>0))return null;
        return prepared.GetValue(cover,Soften);
    }
    private static BitmapSource Soften(ImageSource cover)
    {
        var visual=new DrawingVisual();
        using(var drawing=visual.RenderOpen())
        {
            var square=new Rect(0,0,Side,Side);drawing.DrawRectangle(Brushes.Black,null,square);
            double scale=Side/Math.Min(cover.Width,cover.Height),width=cover.Width*scale,height=cover.Height*scale;
            drawing.DrawImage(cover,new Rect((Side-width)/2,(Side-height)/2,width,height));
        }
        var small=new RenderTargetBitmap(Side,Side,96,96,PixelFormats.Pbgra32);small.Render(visual);
        var pixels=new byte[Side*Side*4];small.CopyPixels(pixels,Side*4,0);
        // Three passes of a plain average come close to a gaussian blur.
        for(int pass=0;pass<3;pass++){pixels=Average(pixels,4,Side*4);pixels=Average(pixels,Side*4,4);}
        Darken(pixels);
        var result=BitmapSource.Create(Side,Side,96,96,PixelFormats.Bgr32,null,pixels,Side*4);result.Freeze();return result;
    }
    // One pass along lines: neighbours are step bytes apart, lines are line bytes apart.
    internal static byte[] Average(byte[] source,int step,int line)
    {
        const int reach=3;var result=new byte[source.Length];
        for(int row=0;row<Side;row++)for(int channel=0;channel<4;channel++)
        {
            int start=row*line+channel,sum=0;
            for(int i=-reach;i<=reach;i++)sum+=source[start+Math.Clamp(i,0,Side-1)*step];
            for(int i=0;i<Side;i++)
            {
                result[start+i*step]=(byte)((sum+reach)/(2*reach+1));
                sum+=source[start+Math.Min(i+reach+1,Side-1)*step]-source[start+Math.Max(i-reach,0)*step];
            }
        }
        return result;
    }
    internal static void Darken(byte[] pixels)
    {
        double peak=0;
        for(int i=0;i<pixels.Length;i+=4)peak=Math.Max(peak,.114*pixels[i]+.587*pixels[i+1]+.299*pixels[i+2]);
        double keep=Math.Min(Light,Brightest/Math.Max(1,peak));
        for(int i=0;i<pixels.Length;i++)if(i%4!=3)pixels[i]=(byte)Math.Round(pixels[i]*keep);
    }
}
