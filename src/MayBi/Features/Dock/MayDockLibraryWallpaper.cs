using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Forms=System.Windows.Forms;

namespace MayBi;

internal sealed record LibraryWallpaperSource(string Path,string Placement,Color Background,Rect Monitor,Rect Desktop,string Origin="Windows");

internal sealed record LibraryWallpaperRequest(Forms.Screen Monitor,string PreviousKey);
internal sealed record LibraryWallpaperResult(LibraryWallpaperSource? Source,string Key,BitmapSource? Image,Size Natural,bool Unchanged=false,bool Failed=false);

// UI-owned queue: a WIC decode cannot be interrupted safely, but newer requests
// replace the pending request and stale completions can never change the scene.
internal sealed class LatestWallpaperWork<TRequest,TResult>:IDisposable
{
    private readonly Func<TRequest,Task<TResult>> work;
    private readonly Action<TRequest,TResult> apply;
    private (TRequest Request,int Version)? pending;
    private int version;
    private bool running,disposed;
    private Task completion=Task.CompletedTask;
    internal Task WhenIdle=>completion;
    internal LatestWallpaperWork(Func<TRequest,Task<TResult>> work,Action<TRequest,TResult> apply)
    {this.work=work;this.apply=apply;}
    internal void Submit(TRequest request)
    {if(disposed)return;pending=(request,++version);if(!running)completion=Drain();}
    internal void Cancel(){version++;pending=null;}
    private async Task Drain()
    {
        running=true;
        try
        {
            while(!disposed&&pending is {} next)
            {
                pending=null;
                try
                {
                    var result=await work(next.Request);
                    if(!disposed&&next.Version==version)apply(next.Request,result);
                }
                catch(Exception){/* One failed request must not stop the queue from draining newer ones. */}
            }
        }
        finally{running=false;}
    }
    public void Dispose(){disposed=true;Cancel();}
}

// Reads wallpaper files, never the composed desktop. Explorer icons and other
// windows therefore cannot enter the library background.
internal static class MayDockLibraryWallpaper
{
    internal static Task<LibraryWallpaperResult> LoadAsync(LibraryWallpaperRequest request)=>Task.Run(()=>
    {
        var source=Read(request.Monitor);
        if(source==null)return new LibraryWallpaperResult(null,"",null,default,Failed:true);
        long modified=0,length=0;
        if(LocalFile(source.Path))
        {
            try{var info=new FileInfo(source.Path);modified=info.LastWriteTimeUtc.Ticks;length=info.Length;}
            catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){}
        }
        string key=$"{request.Monitor.DeviceName}|{source.Path}|{source.Placement}|{source.Monitor}|{source.Desktop}|{source.Background}|{modified}|{length}";
        if(key==request.PreviousKey)return new LibraryWallpaperResult(source,key,null,default,Unchanged:true);
        if(string.IsNullOrEmpty(source.Path))return new LibraryWallpaperResult(source,key,null,default);
        var loaded=LoadImage(source.Path,request.Monitor.Bounds.Width);
        return loaded is {} image?new LibraryWallpaperResult(source,key,image.Image,image.Natural):new LibraryWallpaperResult(source,key,null,default,Failed:true);
    });
    internal static LibraryWallpaperSource? Read(Forms.Screen screen)
    {
        IDesktopWallpaper? desktop=null;
        try
        {
            desktop=(IDesktopWallpaper)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("C2CF3110-460E-4FC1-B9D0-8A1C0C9CC4BD"))!)!;
            var bounds=screen.Bounds;
            string? monitor=null;
            for(uint i=0;i<desktop.GetMonitorDevicePathCount();i++)
            {
                string candidate=desktop.GetMonitorDevicePathAt(i);
                desktop.GetMonitorRECT(candidate,out var rect);
                if(rect.Left==bounds.Left&&rect.Top==bounds.Top&&rect.Right==bounds.Right&&rect.Bottom==bounds.Bottom)
                {monitor=candidate;break;}
            }
            if(monitor==null)return null;
            uint rgb=desktop.GetBackgroundColor();
            var background=Color.FromRgb((byte)rgb,(byte)(rgb>>8),(byte)(rgb>>16));
            var all=Forms.SystemInformation.VirtualScreen;
            return new(desktop.GetWallpaper(monitor),Position(desktop.GetPosition()),background,
                new(bounds.X,bounds.Y,bounds.Width,bounds.Height),new(all.X,all.Y,all.Width,all.Height));
        }
        catch(Exception ex) when(ex is COMException or InvalidCastException or ArgumentException or NotSupportedException)
        {return null;}
        // Windows gives one shared object to everybody who asks; each caller lets go only of its own hold.
        finally{if(desktop!=null)Marshal.ReleaseComObject(desktop);}
    }

    private static string Position(uint position)=>position switch
    {0=>"Center",1=>"Tile",2=>"Stretch",3=>"Fit",5=>"Span",_=>"Fill"};

    internal static bool LocalFile(string path)
    {
        try{return !string.IsNullOrWhiteSpace(path)&&System.IO.Path.IsPathFullyQualified(path)&&!path.StartsWith(@"\\",StringComparison.Ordinal)&&File.Exists(path);}
        catch(Exception ex) when(ex is ArgumentException or IOException or UnauthorizedAccessException or NotSupportedException){return false;}
    }

    internal static (BitmapSource Image,Size Natural)? LoadImage(string path,int decodeWidth)
    {
        if(!LocalFile(path))return null;
        try
        {
            using var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
            if(stream.Length>256L*1024*1024)return null;
            var decoder=BitmapDecoder.Create(stream,BitmapCreateOptions.DelayCreation,BitmapCacheOption.None);
            var first=decoder.Frames.FirstOrDefault();if(first==null)return null;
            var natural=new Size(first.PixelWidth,first.PixelHeight);
            if(natural.Width<=0||natural.Height<=0||natural.Width>100000||natural.Height>100000)return null;
            stream.Position=0;
            var bitmap=new BitmapImage();bitmap.BeginInit();bitmap.CacheOption=BitmapCacheOption.OnLoad;
            bitmap.DecodePixelWidth=Math.Max(1,Math.Min(Math.Clamp(decodeWidth,640,4096),(int)(8192*natural.Width/natural.Height)));
            bitmap.StreamSource=stream;bitmap.EndInit();bitmap.Freeze();
            return(bitmap,natural);
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException or FileFormatException or InvalidOperationException or COMException or OverflowException)
        {return null;}
    }

    // Destination is computed in monitor pixels, then scaled once into WPF DIPs.
    // Span uses the virtual-screen origin, including displays left/above primary.
    internal static Rect ImageBounds(string placement,Size image,Rect monitor,Rect desktop)
    {
        if(image.Width<=0||image.Height<=0||monitor.Width<=0||monitor.Height<=0)return Rect.Empty;
        Rect target=placement=="Span"&&!desktop.IsEmpty?desktop:monitor;
        if(placement=="Stretch")return new(0,0,monitor.Width,monitor.Height);
        double scale=placement switch
        {
            "Center" or "Tile"=>1,
            "Fit"=>Math.Min(target.Width/image.Width,target.Height/image.Height),
            _=>Math.Max(target.Width/image.Width,target.Height/image.Height)
        };
        double width=image.Width*scale,height=image.Height*scale;
        return new(target.X-monitor.X+(target.Width-width)/2,target.Y-monitor.Y+(target.Height-height)/2,width,height);
    }

    // IDesktopWallpaper ABI in Microsoft header order. No mutator is called.
    // https://learn.microsoft.com/windows/win32/api/shobjidl_core/nn-shobjidl_core-idesktopwallpaper
    [ComImport,Guid("B92B56A9-8B55-4E14-9A89-0199BBB6F93B"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDesktopWallpaper
    {
        void SetWallpaper([MarshalAs(UnmanagedType.LPWStr)]string monitor,[MarshalAs(UnmanagedType.LPWStr)]string wallpaper);
        [return:MarshalAs(UnmanagedType.LPWStr)]string GetWallpaper([MarshalAs(UnmanagedType.LPWStr)]string monitor);
        [return:MarshalAs(UnmanagedType.LPWStr)]string GetMonitorDevicePathAt(uint index);
        uint GetMonitorDevicePathCount();
        void GetMonitorRECT([MarshalAs(UnmanagedType.LPWStr)]string monitor,out MonitorRect rect);
        void SetBackgroundColor(uint color);uint GetBackgroundColor();void SetPosition(uint position);uint GetPosition();
    }
    [StructLayout(LayoutKind.Sequential)]private struct MonitorRect{internal int Left,Top,Right,Bottom;}
}

internal sealed class LibraryWallpaperImage:FrameworkElement
{
    private readonly LibraryWallpaperSource source;
    private readonly ImageSource image;
    private readonly Size natural;
    internal LibraryWallpaperImage(LibraryWallpaperSource source,ImageSource image,Size natural)
    {this.source=source;this.image=image;this.natural=natural;IsHitTestVisible=false;}
    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        if(ActualWidth<=0||ActualHeight<=0||source.Monitor.Width<=0||source.Monitor.Height<=0)return;
        dc.PushClip(new RectangleGeometry(new Rect(RenderSize)));
        double x=ActualWidth/source.Monitor.Width,y=ActualHeight/source.Monitor.Height;
        if(source.Placement=="Tile")
        {
            // Windows tiles are aligned to the virtual desktop, not to each monitor.
            var brush=new ImageBrush(image){TileMode=TileMode.Tile,Stretch=Stretch.Fill,ViewportUnits=BrushMappingMode.Absolute,
                Viewport=new((source.Desktop.X-source.Monitor.X)*x,(source.Desktop.Y-source.Monitor.Y)*y,natural.Width*x,natural.Height*y)};
            dc.DrawRectangle(brush,null,new Rect(RenderSize));
        }
        else
        {
            Rect pixels=MayDockLibraryWallpaper.ImageBounds(source.Placement,natural,source.Monitor,source.Desktop);
            if(!pixels.IsEmpty)dc.DrawImage(image,new(pixels.X*x,pixels.Y*y,pixels.Width*x,pixels.Height*y));
        }
        dc.Pop();
    }
}
