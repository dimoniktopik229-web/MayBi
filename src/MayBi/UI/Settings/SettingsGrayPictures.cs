using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace MayBi;

// Mockup mk34-dep: the picture of a switched-off tile is black and white and stays readable; only its caption fades.
public sealed partial class SettingsWindow
{
    private sealed class GrayPicture:Adorner
    {
        private readonly ImageSource picture;
        internal GrayPicture(UIElement art,ImageSource picture):base(art){this.picture=picture;IsHitTestVisible=false;}
        protected override void OnRender(DrawingContext drawing)
        {
            drawing.PushOpacity(.8);drawing.DrawImage(picture,new(AdornedElement.RenderSize));drawing.Pop();
        }
    }

    // Returns false when the area holds no picture tiles, so that the caller fades it as a whole.
    private bool GrayPictures(FrameworkElement area,bool met)
    {
        var arts=SettingTree(area).Prepend(area).OfType<ContentControl>()
            .Select(tile=>tile.Content is Panel {Children.Count:>1} parts?parts.Children[0] as FrameworkElement:null)
            .OfType<FrameworkElement>().ToList();
        if(arts.Count==0)return false;
        foreach(var art in arts)
        {
            void Paint()
            {
                var layer=AdornerLayer.GetAdornerLayer(art);
                foreach(var old in layer?.GetAdorners(art)?.OfType<GrayPicture>().ToArray()??[]){layer!.Remove(old);art.Opacity=1;}
                if(layer==null||art.ActualWidth<1||art.ActualHeight<1)return;
                if(!area.IsEnabled){layer.Add(new GrayPicture(art,Grayscale(art)));art.Opacity=0;}
            }
            // After layout: the picture has its size then, and the caller has set the area's state.
            art.Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle,Paint);
            if(!met&&!art.IsLoaded)
            {
                void Later(object sender,RoutedEventArgs e){art.Loaded-=Later;art.Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle,Paint);}
                art.Loaded+=Later;
            }
        }
        return true;
    }

    private static BitmapSource Grayscale(FrameworkElement art)
    {
        var size=new Size(art.ActualWidth,art.ActualHeight);
        var dpi=VisualTreeHelper.GetDpi(art);
        var visual=new DrawingVisual();
        using(var drawing=visual.RenderOpen())drawing.DrawRectangle(new VisualBrush(art){Stretch=Stretch.Fill},null,new(size));
        var bitmap=new RenderTargetBitmap(Math.Max(1,(int)Math.Ceiling(size.Width*dpi.DpiScaleX)),Math.Max(1,(int)Math.Ceiling(size.Height*dpi.DpiScaleY)),
            96*dpi.DpiScaleX,96*dpi.DpiScaleY,PixelFormats.Pbgra32);
        bitmap.Render(visual);
        int stride=bitmap.PixelWidth*4;
        var pixels=new byte[stride*bitmap.PixelHeight];
        bitmap.CopyPixels(pixels,stride,0);
        // Premultiplied colours keep their alpha: the rounded corners stay as they were.
        for(int i=0;i<pixels.Length;i+=4)pixels[i]=pixels[i+1]=pixels[i+2]=(byte)((pixels[i]*29+pixels[i+1]*150+pixels[i+2]*77)>>8);
        return BitmapSource.Create(bitmap.PixelWidth,bitmap.PixelHeight,bitmap.DpiX,bitmap.DpiY,PixelFormats.Pbgra32,null,pixels,stride);
    }
}
