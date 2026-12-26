using System;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

internal static class PreviewArtwork
{
    private static readonly Lazy<ImageSource> coast=new(()=>Load("coast.jpg"));
    private static readonly Lazy<ImageSource> library=new(()=>Load("library.png"));
    private static readonly Lazy<ImageSource> recycle=new(()=>Load("recycle.png"));
    private static readonly Lazy<ImageSource> recycleFull=new(()=>Load("recycle-full.png"));
    private static readonly Lazy<ImageSource> gear=new(()=>Load("settings.png"));
    // The sleeve of the sample song: our own coast picture in the colours of a sunset, so that
    // previews of the player can show what takes its colours from the cover.
    private static readonly Lazy<ImageSource> songCover=new(()=>
    {
        var square=new DrawingVisual();
        using(var paint=square.RenderOpen())paint.DrawRectangle(new ImageBrush(coast.Value){Stretch=Stretch.UniformToFill},null,new(0,0,256,256));
        var drawn=new RenderTargetBitmap(256,256,96,96,PixelFormats.Pbgra32);drawn.Render(square);
        var pixels=new byte[256*256*4];drawn.CopyPixels(pixels,256*4,0);
        (double At,Color Ink)[] sunset=[(0,Color.FromRgb(16,22,52)),(.38,Color.FromRgb(70,52,112)),(.6,Color.FromRgb(196,82,104)),(.8,Color.FromRgb(244,148,82)),(1,Color.FromRgb(255,222,168))];
        for(int i=0;i<pixels.Length;i+=4)
        {
            double light=(.114*pixels[i]+.587*pixels[i+1]+.299*pixels[i+2])/255;
            int next=1;while(next<sunset.Length-1&&light>sunset[next].At)next++;
            var (from,dark)=sunset[next-1];var (to,pale)=sunset[next];
            double part=Math.Clamp((light-from)/(to-from),0,1);
            pixels[i]=(byte)(dark.B+(pale.B-dark.B)*part);
            pixels[i+1]=(byte)(dark.G+(pale.G-dark.G)*part);
            pixels[i+2]=(byte)(dark.R+(pale.R-dark.R)*part);
        }
        var cover=BitmapSource.Create(256,256,96,96,PixelFormats.Pbgra32,null,pixels,256*4);cover.Freeze();return cover;
    });
    internal static ImageSource SongCover=>songCover.Value;
    // Retain only the approved wallpaper. The phone housing is native vector paint.
    private static readonly Lazy<ImageSource> phoneScreen=new(()=>
    {
        var crop=new CroppedBitmap(Load("start-phone.png"),new System.Windows.Int32Rect(36,39,216,482));
        crop.Freeze();return crop;
    });

    // Previews show the person's own wallpaper when it can be read; the bundled
    // coast photo is the fallback (first open, plain-color desktop, diagnostics).
    // Isolated diagnostics use stock art unless a capture asks for the real desktop (--preview-real-wallpaper).
    internal static readonly bool RealWallpaperInDiagnostics=Array.Exists(Environment.GetCommandLineArgs(),a=>a=="--preview-real-wallpaper");
    internal static ImageSource Coast=>System.Windows.Application.Current is not App||MayFinderGlass.Measure&&!RealWallpaperInDiagnostics?coast.Value:WallpaperTint.Image??coast.Value;
    internal static ImageSource StartPhoneScreen=>phoneScreen.Value;

    internal static ImageSource? DockIcon(string id,bool full=false)=>id switch
    {
        "utility:library"=>library.Value,
        "utility:recycle"=>full?recycleFull.Value:recycle.Value,
        "utility:settings"=>gear.Value,
        _=>null
    };

    private static BitmapImage Load(string file)
    {
        var image=new BitmapImage();
        image.BeginInit();
        image.UriSource=new Uri($"pack://application:,,,/Assets/VisualPreviews/{file}");
        image.CacheOption=BitmapCacheOption.OnLoad;
        image.EndInit();
        image.Freeze();
        return image;
    }
}
