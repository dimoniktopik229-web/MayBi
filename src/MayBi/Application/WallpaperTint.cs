using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using Forms=System.Windows.Forms;

namespace MayBi;

// Average color and a preview-sized copy of the primary desktop wallpaper. The color
// feeds the "Wallpaper" glass palette; the image makes every Settings preview show
// the person's real desktop instead of stock artwork.
// Reading is done off the UI thread; the cached value is returned immediately.
internal static class WallpaperTint
{
    // Soft lilac fallback until the first read finishes or when no image is set.
    internal static readonly Color Fallback=Color.FromRgb(132,124,168);
    private static Color current=Fallback;
    private static ImageSource? image;
    private static string key="";
    private static bool reading,watching;
    private static DateTime checkedAt=DateTime.MinValue;
    internal static event Action? Changed;

    internal static Color Current
    {
        get
        {
            Watch();
            if(!reading&&DateTime.UtcNow-checkedAt>TimeSpan.FromSeconds(30))Refresh();
            return current;
        }
    }
    internal static string Hex=>current.ToString();
    // The desktop picture for previews, or null until it has been read (or when the
    // desktop is a plain color / unreadable file).
    internal static ImageSource? Image
    {
        get
        {
            Watch();
            if(!reading&&DateTime.UtcNow-checkedAt>TimeSpan.FromSeconds(30))Refresh();
            return image;
        }
    }

    private static bool followingWallpapers;
    private static void Watch()
    {
        // MayBi's own wallpaper can start after the first read, so the subscription is tried until it takes.
        if(!followingWallpapers&&Application.Current is App app&&app.Wallpapers is {} wallpapers)
        {
            followingWallpapers=true;
            wallpapers.Changed+=()=>Application.Current?.Dispatcher.BeginInvoke(Refresh);
        }
        if(watching||Application.Current is not App)return;
        watching=true;
        SystemEvents.UserPreferenceChanged+=(_,e)=>{if(e.Category is UserPreferenceCategory.Desktop or UserPreferenceCategory.General)Application.Current?.Dispatcher.BeginInvoke(Refresh);};
    }

    internal static void Refresh()
    {
        if(reading)return;
        Watch();
        reading=true;checkedAt=DateTime.UtcNow;
        var screen=Forms.Screen.PrimaryScreen;
        var dispatcher=Application.Current?.Dispatcher;
        // A MayBi video, scene or picture on the main screen is what the person sees, not the Windows desktop image.
        var live=LiveWallpaper();
        Task.Run(()=>
        {
            Color? color=null;string next="";BitmapSource? picture=null;
            try
            {
                if(live is {} own)
                {
                    next=own.Key;
                    if(next==key)return;
                    picture=own.Frame??LoadStill(own.Still);
                    if(picture!=null)color=Average(picture);else next="";
                }
                if(color==null&&screen!=null&&MayDockLibraryWallpaper.Read(screen) is {} source)
                {
                    // Slideshow and Spotlight rewrite the same file, so its timestamp is part of the key.
                    string stamp=MayDockLibraryWallpaper.LocalFile(source.Path)?File.GetLastWriteTimeUtc(source.Path).Ticks.ToString(System.Globalization.CultureInfo.InvariantCulture):"";
                    next=source.Path+"|"+stamp+"|"+source.Background;
                    if(next==key)return;
                    picture=MayDockLibraryWallpaper.LoadImage(source.Path,1280)?.Image;
                    color=picture!=null?Average(picture):Vivid(source.Background);
                }
            }
            catch(Exception ex) when(ex is InvalidOperationException or ArgumentException or NotSupportedException or IOException or UnauthorizedAccessException){color=null;}
            finally
            {
                dispatcher?.BeginInvoke(()=>
                {
                    reading=false;
                    if(color is not {} value||next==key)return;
                    key=next;image=picture;current=value;Changed?.Invoke();
                });
                if(dispatcher==null)reading=false;
            }
        });
    }

    // The main screen's MayBi wallpaper: its current frame when MayBi draws it, otherwise its picture or cover.
    private static (string Key,BitmapSource? Frame,string? Still)? LiveWallpaper()
    {
        try
        {
            if(Application.Current is not App app||app.Wallpapers is not {} wallpapers||!app.Settings.WallpaperEnabled)return null;
            LiveLockSurface? primary=null;
            foreach(var surface in wallpapers.LiveLockSurfaces())if(surface.Monitor.Primary){primary=surface;break;}
            if(primary?.Entry is not {} entry)return null;
            string id="maybi|"+entry.Id+"|"+entry.Path;
            // Already read: a scene's frame is as large as the screen, so it is not copied again every 30 seconds.
            if(id==key)return (id,null,null);
            BitmapSource? frame=null;
            if(primary.Live is BitmapSource shown&&shown.PixelWidth>0){frame=shown.Clone();frame.Freeze();}
            string? still=entry.Kind=="Image"&&File.Exists(entry.Path)?entry.Path:
                WallpaperLibraryService.HasCover(entry)&&!WallpaperLibraryService.IsAnimatedCover(entry.PreviewPath)?entry.PreviewPath:null;
            if(frame==null&&still==null)return null;
            return (id,frame,still);
        }
        catch(Exception ex) when(ex is InvalidOperationException or ArgumentException or IOException){return null;}
    }

    private static BitmapSource? LoadStill(string? path)
    {
        if(path==null)return null;
        try
        {
            var image=new BitmapImage();image.BeginInit();image.CacheOption=BitmapCacheOption.OnLoad;image.CreateOptions=BitmapCreateOptions.IgnoreColorProfile;
            image.DecodePixelWidth=1280;image.UriSource=new Uri(Path.GetFullPath(path));image.EndInit();image.Freeze();return image;
        }
        catch(Exception ex) when(ex is IOException or NotSupportedException or UriFormatException or UnauthorizedAccessException or InvalidOperationException or ArgumentException){return null;}
    }

    internal static Color Average(BitmapSource image)
    {
        var bgra=image.Format==PixelFormats.Bgra32?image:new FormatConvertedBitmap(image,PixelFormats.Bgra32,null,0);
        int width=bgra.PixelWidth,height=bgra.PixelHeight;
        if(width<=0||height<=0)return Fallback;
        int stride=width*4;var pixels=new byte[stride*height];
        bgra.CopyPixels(pixels,stride,0);
        double r=0,g=0,b=0,weight=0;
        int step=Math.Max(1,Math.Min(width,height)/96);
        for(int y=0;y<height;y+=step)
        for(int x=0;x<width;x+=step)
        {
            int i=y*stride+x*4;
            byte pb=pixels[i],pg=pixels[i+1],pr=pixels[i+2];
            // Saturated mid-tones say more about the mood of a picture than
            // blown highlights or crushed shadows, so they weigh more.
            int max=Math.Max(pr,Math.Max(pg,pb)),min=Math.Min(pr,Math.Min(pg,pb));
            double w=.25+(max-min)/255d;if(max<18||min>240)w*=.2;
            r+=pr*w;g+=pg*w;b+=pb*w;weight+=w;
        }
        if(weight<=0)return Fallback;
        return Vivid(Color.FromRgb((byte)(r/weight),(byte)(g/weight),(byte)(b/weight)));
    }

    // Average colors are muddy; lift chroma so the tint is visible on glass,
    // and keep lightness in a range that reads as a tint rather than a fill.
    internal static Color Vivid(Color color)
    {
        double gray=.2126*color.R+.7152*color.G+.0722*color.B;
        double lift=Math.Clamp(150-gray,-40,60);
        byte Channel(byte c)=>(byte)Math.Clamp(Math.Round(gray+lift+(c-gray)*1.6),0,255);
        return Color.FromRgb(Channel(color.R),Channel(color.G),Channel(color.B));
    }
}
