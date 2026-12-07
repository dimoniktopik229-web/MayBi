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
