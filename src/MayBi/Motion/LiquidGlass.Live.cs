using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Forms=System.Windows.Forms;

namespace MayBi;

// The wallpaper MayBi itself shows on a display, as the lens needs it. Picture is null until the first frame.
internal sealed record LensWallpaper(string Id,ImageSource? Picture,string? Cover,string Placement,double Brightness);

// Over a MayBi video or scene the lens takes its colours from the wallpaper that is really playing, not from the
// Windows desktop picture hidden under it. The frame is kept small on purpose: a sharp frame would stand still
// in the glass while the wallpaper moves past it, soft colours just drift along with it.
internal static partial class LiquidGlass
{
    private const int LiveShrink=8;
    // Below this mean difference of a colour channel two frames look the same and nothing is repainted.
    private const double LiveThreshold=1.2;

    private sealed record LiveLens(string Id,Backdrop? Frame);
    private static readonly Dictionary<string,LiveLens> live=new(StringComparer.Ordinal);
    private static readonly HashSet<string> liveChecked=new(StringComparer.Ordinal);
    private static WallpaperController? liveSource;
    private static bool liveQueued;
    private static int liveTurn,liveNumber;

    // True when a MayBi wallpaper covers the display; frame is null while it has not drawn anything yet.
    private static bool Live(Forms.Screen screen,out Backdrop? frame)
    {
        frame=null;
        if(System.Windows.Application.Current is not App app||!app.Dispatcher.CheckAccess())return false;
        FollowWallpapers(app);
        if(liveChecked.Add(screen.DeviceName))ReadLive(app,screen);
        if(!live.TryGetValue(screen.DeviceName,out var known))return false;
        frame=known.Frame;return true;
    }

    private static void FollowWallpapers(App app)
    {
        if(app.Wallpapers is not {} wallpapers||ReferenceEquals(wallpapers,liveSource))return;
        liveSource=wallpapers;liveChecked.Clear();
        // Another wallpaper, or none: look at once instead of waiting for the next turn of the watch.
        wallpapers.Changed+=()=>
        {
            if(liveQueued)return;
            liveQueued=true;
            app.Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(()=>
            {
                liveQueued=false;bool changed=false;
                foreach(string name in liveChecked.ToArray())
                    if(Forms.Screen.AllScreens.FirstOrDefault(s=>s.DeviceName==name) is {} screen)changed|=ReadLive(app,screen);
                if(changed)Repaint();
            }));
        };
    }

    // Every second turn of the watch, and only for displays where a panel really shows the wallpaper.
    private static void WatchLive(IReadOnlyDictionary<string,List<UIElement>> open)
    {
        if(open.Count==0||++liveTurn%2!=0||System.Windows.Application.Current is not App app)return;
        foreach(var (name,panels) in open)
            if(live.ContainsKey(name)&&Forms.Screen.AllScreens.FirstOrDefault(s=>s.DeviceName==name) is {} screen&&ReadLive(app,screen))
                foreach(var panel in panels)panel.InvalidateVisual();
    }

    private static void ForgetLive(){live.Clear();liveChecked.Clear();}

    // Takes the current frame; true when panels on this display have to be drawn again.
    private static bool ReadLive(App app,Forms.Screen screen)
    {
        string name=screen.DeviceName;
        live.TryGetValue(name,out var before);
        try
        {
            if(app.Wallpapers?.LensPicture(screen.Bounds) is not {} wallpaper){live.Remove(name);return before!=null;}
            bool same=before?.Id==wallpaper.Id;
            var picture=wallpaper.Picture;
            if(picture==null&&wallpaper.Cover is {} cover)
            {
                // A cover does not move: once read it stays until the wallpaper changes.
                if(same&&before!.Frame!=null)return false;
                picture=MayDockLibraryWallpaper.LoadImage(cover,640)?.Image;
            }
            if(picture==null)
            {
                if(same)return false;
                live[name]=new(wallpaper.Id,null);return true;
            }
            var bounds=screen.Bounds;
            var (pixels,width,height)=LiveFrame(picture,wallpaper.Placement,wallpaper.Brightness,bounds.Width,bounds.Height);
            if(same&&before!.Frame is {} old&&old.Width==width&&old.Height==height)
            {
                if(Difference(old.Pixels,pixels)<LiveThreshold)return false;
                // Half way each time, so a cut in the video fades through the glass instead of blinking.
                pixels=Mix(old.Pixels,pixels);
            }
            live[name]=new(wallpaper.Id,new($"live|{++liveNumber}",pixels,width,height,new(0,0,bounds.Width,bounds.Height),
                new(bounds.X,bounds.Y,bounds.Width,bounds.Height),Colors.Black,"Stretch"));
            return true;
        }
        catch(Exception ex) when(ex is InvalidOperationException or ArgumentException or NotSupportedException or IOException or System.Runtime.InteropServices.COMException)
        {
            // The renderer can go away between two frames. Panels keep the last one until the next turn.
            return false;
        }
    }

    // The whole display as the wallpaper fills it, at an eighth of its size. It is drawn at a quarter first and
    // averaged, so single bright pixels of the wallpaper do not flicker in the glass.
    internal static (byte[] Pixels,int Width,int Height) LiveFrame(ImageSource picture,string placement,double brightness,int monitorWidth,int monitorHeight)
    {
        int width=Math.Max(1,monitorWidth/LiveShrink),height=Math.Max(1,monitorHeight/LiveShrink);
        int w=width*2,h=height*2;
        double x=(double)w/monitorWidth,y=(double)h/monitorHeight;
        var monitor=new Rect(0,0,monitorWidth,monitorHeight);
        var placed=MayDockLibraryWallpaper.ImageBounds(placement,new(picture.Width,picture.Height),monitor,monitor);
        var visual=new DrawingVisual();
        using(var dc=visual.RenderOpen())
        {
            var whole=new Rect(0,0,w,h);
            dc.DrawRectangle(Brushes.Black,null,whole);
            if(!placed.IsEmpty)
            {
                dc.PushClip(new RectangleGeometry(whole));dc.PushOpacity(Math.Clamp(brightness,0,1));
                dc.DrawImage(picture,new(placed.X*x,placed.Y*y,placed.Width*x,placed.Height*y));
                dc.Pop();dc.Pop();
            }
        }
        var target=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);target.Render(visual);
        var pixels=new byte[w*h*4];target.CopyPixels(pixels,w*4,0);
        return(Halve(pixels,width,height),width,height);
    }

    // Averages every two by two pixels of a picture that is twice as wide and high as asked.
    internal static byte[] Halve(byte[] source,int width,int height)
    {
        var result=new byte[width*height*4];int stride=width*8;
        for(int row=0;row<height;row++)
            for(int col=0;col<width;col++)
            {
                int from=row*2*stride+col*8,to=(row*width+col)*4;
                for(int c=0;c<3;c++)
                    result[to+c]=(byte)((source[from+c]+source[from+4+c]+source[from+stride+c]+source[from+stride+4+c]+2)/4);
                result[to+3]=255;
            }
        return result;
    }

    internal static double Difference(byte[] a,byte[] b)
    {
        if(a.Length!=b.Length||a.Length==0)return 255;
        long sum=0;for(int i=0;i<a.Length;i++)sum+=Math.Abs(a[i]-b[i]);
        return sum/(a.Length*.75);
    }

    internal static byte[] Mix(byte[] old,byte[] next)
    {
        var result=new byte[next.Length];
        for(int i=0;i<next.Length;i++)result[i]=(byte)((old[i]+next[i]+1)/2);
        return result;
    }

    // For the design check in CI: real panels over a given desktop picture and, when set, a playing wallpaper on top of it.
    private static Backdrop? pinnedDesktop,pinnedLive;
    internal static void Pin(BitmapSource? desktop,BitmapSource? playing,Rect monitor)
    {
        Backdrop Whole(BitmapSource image)
        {
            var bgra=new FormatConvertedBitmap(image,PixelFormats.Bgra32,null,0);
            int w=bgra.PixelWidth,h=bgra.PixelHeight;var pixels=new byte[w*h*4];bgra.CopyPixels(pixels,w*4,0);
            return new("pinned",pixels,w,h,new(0,0,monitor.Width,monitor.Height),monitor,Colors.Black,"Stretch");
        }
        pinnedDesktop=desktop==null?null:Whole(desktop);pinnedLive=null;
        if(playing!=null)
        {
            var (pixels,width,height)=LiveFrame(playing,"Fill",1,(int)monitor.Width,(int)monitor.Height);
            pinnedLive=new("pinned-live",pixels,width,height,new(0,0,monitor.Width,monitor.Height),monitor,Colors.Black,"Stretch");
        }
        generation++;RefreshAll();
    }

    // For the design check in CI: the lens over a playing wallpaper given as the picture of the whole monitor.
    internal static BitmapSource PreviewLiveBend(BitmapSource wallpaper,Rect area,double radius,double strength)
    {
        var (pixels,width,height)=LiveFrame(wallpaper,"Fill",1,wallpaper.PixelWidth,wallpaper.PixelHeight);
        var monitor=new Rect(0,0,wallpaper.PixelWidth,wallpaper.PixelHeight);
        return Bend(new("preview-live",pixels,width,height,monitor,monitor,Colors.Black,"Stretch"),area,radius,strength);
    }
}
