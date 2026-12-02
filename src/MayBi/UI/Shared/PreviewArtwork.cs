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

    internal static ImageSource Coast=>coast.Value;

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
