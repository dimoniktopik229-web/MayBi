using System;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;

namespace MayBi;

internal static class WallpaperAppearance
{
    internal static void Configure(Image image,double brightness,double blur)
    {
        image.Opacity=WallpaperRenderOptions.Brightness(brightness);
        double radius=WallpaperRenderOptions.Blur(blur);
        image.Effect=radius==0?null:new BlurEffect{Radius=radius,RenderingBias=RenderingBias.Performance};
    }

    // Windows owns static wallpapers. Corrections are a bounded MayBi cache
    // image; the selected original and its project are never overwritten.
    internal static string AdjustImage(string source,double brightness,double blur,string cache)
    {
        brightness=WallpaperRenderOptions.Brightness(brightness);blur=WallpaperRenderOptions.Blur(blur);
        if(brightness==1&&blur==0)return source;
        var file=new FileInfo(source);
        string identity=string.Join("|","v1",file.FullName,file.Length,file.LastWriteTimeUtc.Ticks,
            brightness.ToString("R",CultureInfo.InvariantCulture),blur.ToString("R",CultureInfo.InvariantCulture));
        string target=Path.Combine(cache,Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(identity)))+".png");
        if(File.Exists(target))return target;
        var bitmap=new BitmapImage();
        using(var stream=File.OpenRead(source))
        {
            var metadata=BitmapDecoder.Create(stream,BitmapCreateOptions.DelayCreation,BitmapCacheOption.None).Frames[0];
            int decodeWidth=Math.Max(1,(int)(metadata.PixelWidth*Math.Min(1,4096d/Math.Max(metadata.PixelWidth,metadata.PixelHeight))));
            stream.Position=0;
            bitmap.BeginInit();bitmap.CacheOption=BitmapCacheOption.OnLoad;bitmap.DecodePixelWidth=decodeWidth;bitmap.StreamSource=stream;bitmap.EndInit();bitmap.Freeze();
        }
        double scale=Math.Min(1,4096d/Math.Max(bitmap.PixelWidth,bitmap.PixelHeight));
        int width=Math.Max(1,(int)(bitmap.PixelWidth*scale)),height=Math.Max(1,(int)(bitmap.PixelHeight*scale));
        var image=new Image{Source=bitmap,Stretch=Stretch.Fill};Configure(image,brightness,blur);
        var root=new Border{Width=width,Height=height,Background=Brushes.Black,Child=image,ClipToBounds=true};
        root.Measure(new Size(width,height));root.Arrange(new Rect(0,0,width,height));root.UpdateLayout();
        var output=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);output.Render(root);
        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(output));
        Directory.CreateDirectory(cache);
        string temporary=target+"."+Guid.NewGuid().ToString("N")+".tmp";
        try
        {
            using(var stream=File.Create(temporary))encoder.Save(stream);
            File.Move(temporary,target,true);
        }
        finally{if(File.Exists(temporary))File.Delete(temporary);}
        return target;
    }
}
