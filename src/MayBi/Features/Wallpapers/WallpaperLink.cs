using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Interop;
using MayBi.WallpaperWeb;

namespace MayBi;

// A wallpaper from a web address: a site or a video. Its library entry has the kind "Web" and keeps the address in Path.
internal static class WallpaperLink
{
    internal static bool IsLink(string? path)=>path!=null&&(path.StartsWith("https://",StringComparison.OrdinalIgnoreCase)||path.StartsWith("http://",StringComparison.OrdinalIgnoreCase));
    internal static bool IsLink(WallpaperEntry entry)=>IsLink(entry.Path);
    internal static bool IsVideo(WallpaperEntry entry)=>IsLink(entry)&&LinkPolicy.Parse(entry.Path) is {} link&&LinkPolicy.IsVideo(link);
    internal static Uri Parse(string? text)=>LinkPolicy.Parse(text)??throw new InvalidDataException(Localization.Text("Enter the address of a site or a video, for example site.com/page."));
}

// A linked page did not open or stopped answering.
internal sealed class WallpaperLinkException(string reason):IOException(Localization.Text(LinkPolicy.Temporary(reason)?"The site is not answering. Check the address and the internet connection.":
    reason switch{"Download"=>"This address downloads a file instead of showing a page.","Video"=>"This video cannot be played.",_=>"The site did not open. Check the address."}))
{
    // Chromium's reason, without the address: it goes to the log.
    internal string Reason=>reason;
    internal bool Temporary=>LinkPolicy.Temporary(reason);
    public override string ToString()=>base.ToString()+" ("+reason+")";
    internal static Exception From(string? message)=>message?.StartsWith(LinkPolicy.FailurePrefix,StringComparison.Ordinal)==true
        ?new WallpaperLinkException(message[LinkPolicy.FailurePrefix.Length..]):new InvalidOperationException(message);
}

// How a link looks as a wallpaper, before it is added to the library.
internal sealed record WallpaperLinkPreview(string Address,string Title,string PicturePath,bool Video)
{
    // The picture is taken a little after loading, when most pages have finished drawing.
    private static readonly TimeSpan Settle=TimeSpan.FromSeconds(2.5);

    // Opens the page in a window outside every screen, takes one picture and closes it. Call on the UI thread.
    internal static async Task<WallpaperLinkPreview> OpenAsync(Uri link,string folder,string data,System.Drawing.Size screen,CancellationToken cancellation=default)
    {
        cancellation.ThrowIfCancellationRequested();
        // The screen's shape, but no more than Full HD: the library reads covers of that size.
        double scale=Math.Min(1,Math.Min(1920d/Math.Max(1,Math.Max(screen.Width,screen.Height)),1080d/Math.Max(1,Math.Min(screen.Width,screen.Height))));
        var size=new System.Drawing.Size(Math.Max(320,(int)(screen.Width*scale)),Math.Max(240,(int)(screen.Height*scale)));
        using var window=new HwndSource(new HwndSourceParameters("MayBi link preview"){PositionX=-32000,PositionY=-32000,Width=size.Width,Height=size.Height,
            WindowStyle=unchecked((int)0x90000000),ExtendedWindowStyle=0x08000000|0x80|0x20});
        var failure=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var page=DesktopWebWallpaper.CreatePreview(link,data,new WallpaperMonitor("preview","",0,new(System.Drawing.Point.Empty,size),false),window.Handle,error=>failure.TrySetException(error));
        async Task Watch(Task step){await await Task.WhenAny(step,failure.Task);}
        await Watch(page.Opened.WaitAsync(cancellation));
        await Watch(Task.Delay(Settle,cancellation));
        Directory.CreateDirectory(folder);
        // A new name each time: the library remembers pictures by their path.
        string file=Path.Combine(folder,Guid.NewGuid().ToString("N")+".jpg");
        try
        {
            var capture=page.CaptureAsync(file,cancellation);
            await Watch(capture);
            string title=string.Concat((await capture).Where(c=>!char.IsControl(c))).Trim();
            if(title.Length>80)title=title[..80].TrimEnd()+"…";
            return new(link.AbsoluteUri,title.Length>0?title:link.Host,file,LinkPolicy.IsVideo(link));
        }
        catch{Discard(file);throw;}
    }

    // For "Cancel": the picture is not needed any more.
    internal void Discard()=>Discard(PicturePath);
    private static void Discard(string file){try{File.Delete(file);}catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){}}

    // Pictures of links that never reached the library, or left it.
    internal static void Clean(string folder,Settings settings)
    {
        try
        {
            if(!Directory.Exists(folder))return;
            var used=settings.WallpaperLibrary.Select(entry=>entry.PreviewPath).ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach(string file in Directory.EnumerateFiles(folder,"*.jpg"))
                if(!used.Contains(file)&&DateTime.UtcNow-File.GetLastWriteTimeUtc(file)>TimeSpan.FromDays(1))Discard(file);
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){}
    }
}
