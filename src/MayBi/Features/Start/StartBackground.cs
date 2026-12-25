using System;
using System.IO;
using System.Security.Cryptography;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;

namespace MayBi;

internal static class StartBackground
{
    private static BitmapSource? standard;
    private static readonly object cacheGate=new();
    private static string cachedPath="";
    private static BitmapSource? cachedImage;
    private static BitmapSource? tonedSource,tonedImage;
    private static double tonedSaturation;
    internal static BitmapSource Standard=>standard??=LoadStandard();
    private static BitmapSource LoadStandard()
    {
        using var stream=Application.GetResourceStream(new Uri("pack://application:,,,/Assets/Start/start-leaves.png"))!.Stream;
        return DisplayThumbnail.Decode(stream,1200,allowUpscale:false);
    }
    internal static BitmapSource LoadFile(string path)
    {
        var info=new FileInfo(path);
        if(!info.Exists||info.Length is <=0 or >20971520)throw new InvalidDataException("Image must be between 1 byte and 20 MB.");
        using var stream=File.OpenRead(path);
        var header=BitmapDecoder.Create(stream,BitmapCreateOptions.DelayCreation,BitmapCacheOption.None);
        if(header is not (PngBitmapDecoder or JpegBitmapDecoder))throw new InvalidDataException("Choose a PNG or JPEG image.");
        int width=header.Frames[0].PixelWidth,height=header.Frames[0].PixelHeight;
        if(width<=0||height<=0||Math.Max(width,height)>32000||(long)width*height>40000000)throw new InvalidDataException("Image dimensions are too large.");
        stream.Position=0;var bitmap=DisplayThumbnail.Decode(stream,1200,allowUpscale:false);
        lock(cacheGate){cachedPath=path;cachedImage=bitmap;}return bitmap;
    }
    internal static string SaveImage(BitmapSource image,string root)
    {
        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(image));
        using var bytes=new MemoryStream();encoder.Save(bytes);var payload=bytes.ToArray();
        string folder=Path.Combine(root,"start-backgrounds");Directory.CreateDirectory(folder);
        string path=Path.Combine(folder,Convert.ToHexString(SHA256.HashData(payload))+".png");
        // Content-addressed images do not overwrite another selection. A failed
        // settings save leaves the previous image and registration untouched.
        if(!File.Exists(path))
        {
            string temporary=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{File.WriteAllBytes(temporary,payload);File.Move(temporary,path,false);}
            finally{if(File.Exists(temporary))File.Delete(temporary);}
        }
        lock(cacheGate){cachedPath=path;cachedImage=image;}return path;
    }
    internal static Grid Surface(Settings settings,ImageSource? source=null,bool fade=true)
    {
        var palette=MayFinderAppearance.For(settings);
        var surface=new Grid{Height=175,IsHitTestVisible=false,ClipToBounds=true,Tag="MayFinderPreserve"};
        if(Accessibility.HighContrast)return surface;
        if(source==null&&settings.StartBackgroundPath.Length>0)lock(cacheGate){if(settings.StartBackgroundPath==cachedPath)source=cachedImage;}
        // Photo effects stay below the independent readability scrim. Never
        // blur/fade the Start content or its surrounding system glass.
        double opacity=double.IsFinite(settings.StartBackgroundOpacity)?Math.Clamp(settings.StartBackgroundOpacity,0,100)/100:1;
        // Without the picture its scrims would only stain the glass.
        if(opacity<=0)return surface;
        double radius=double.IsFinite(settings.StartBackgroundBlur)?Math.Clamp(settings.StartBackgroundBlur,0,30):0;
        var photo=new Image{Source=Tone(source as BitmapSource??Standard,settings.StartBackgroundSaturation),Stretch=settings.StartBackgroundFit=="Contain"?Stretch.Uniform:Stretch.UniformToFill,Opacity=opacity};
        if(radius>0)
        {
            var blur=new BlurEffect{Radius=radius,KernelType=KernelType.Gaussian,RenderingBias=RenderingBias.Performance};blur.Freeze();photo.Effect=blur;
        }
        surface.Children.Add(photo);
        surface.Children.Add(new Border{Background=new SolidColorBrush(Color.FromArgb((byte)(Math.Clamp(settings.StartBackgroundDim,0,85)*2.55),0,0,0))});
        surface.Children.Add(new Border{Background=new LinearGradientBrush(new GradientStopCollection{
            new(Color.FromArgb(220,palette.Light?(byte)238:(byte)30,palette.Light?(byte)241:(byte)32,palette.Light?(byte)244:(byte)33),0),
            // Dark letters of the light look reach the right end too, so the picture stays pale there.
            new(palette.Light?Color.FromArgb(200,238,241,244):Color.FromArgb(135,30,32,33),.48),new(palette.Light?Color.FromArgb(185,238,241,244):Colors.Transparent,1)},new Point(0,.5),new Point(1,.5))});
        if(fade)surface.OpacityMask=new LinearGradientBrush(new GradientStopCollection{new(Colors.Black,0),new(Colors.Black,.48),new(Colors.Transparent,1)},new Point(.5,0),new Point(.5,1));
        return surface;
    }
    private static BitmapSource Tone(BitmapSource image,double saturation)
    {
        if(ReferenceEquals(image,tonedSource)&&saturation==tonedSaturation&&tonedImage!=null)return tonedImage;
        var rgba=new FormatConvertedBitmap(image,PixelFormats.Bgra32,null,0);int stride=rgba.PixelWidth*4;
        var pixels=new byte[stride*rgba.PixelHeight];rgba.CopyPixels(pixels,stride,0);double amount=Math.Clamp(saturation,0,200)/100;
        for(int i=0;i<pixels.Length;i+=4)
        {
            double gray=.0722*pixels[i]+.7152*pixels[i+1]+.2126*pixels[i+2];
            for(int channel=0;channel<3;channel++)pixels[i+channel]=(byte)Math.Clamp((gray+(pixels[i+channel]-gray)*amount)*1.25,0,255);
        }
        var result=BitmapSource.Create(rgba.PixelWidth,rgba.PixelHeight,96,96,PixelFormats.Bgra32,null,pixels,stride);result.Freeze();tonedSource=image;tonedSaturation=saturation;return tonedImage=result;
    }
}
