using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Windows.UI.Notifications;
using Windows.UI.Notifications.Management;

namespace MayBi;

internal sealed record ExternalToast(uint Id,string App,string AppId,string Title,string Body,ExternalNotificationIdentity? Identity=null);

internal static class ExternalNotificationPolicy
{
    // MayBi's own tray balloons also land in Action Center; never mirror them back.
    internal static bool IsOwn(string app,string appId)=>new[]{app,appId}.Any(v=>v.Contains("MayBi",StringComparison.OrdinalIgnoreCase));
    internal static bool Allowed(Settings s,string app)=>!s.ExternalNotificationMuted.Contains(app,StringComparer.OrdinalIgnoreCase);
    internal static (string Title,string Body) Split(string app,IReadOnlyList<string> lines)
    {
        var text=lines.Select(l=>l.Trim()).Where(l=>l.Length>0).ToArray();
        return text.Length==0?(app,""):(text[0],string.Join(Environment.NewLine,text.Skip(1)));
    }
}

// Keep two reusable ID sets and visit each notification once. A quiet poll (including
// deletion-only snapshots) requires neither a new set nor a collection of fresh items.
internal sealed class ExternalNotificationSnapshot<T>(Func<T,uint> identity)
{
    private HashSet<uint> previous=new(),current=new();
    private bool hasBaseline;
    internal void Reset(){previous.Clear();current.Clear();hasBaseline=false;}
    internal IReadOnlyList<T> Observe(IEnumerable<T> items)
    {
        current.Clear();List<T>? fresh=null;
        foreach(var item in items)
        {
            uint id=identity(item);current.Add(id);
            if(hasBaseline&&!previous.Contains(id))(fresh??=new()).Add(item);
        }
        // Commit only after enumeration finishes: a failed Windows read can't erase the baseline.
        (previous,current)=(current,previous);hasBaseline=true;
        return fresh is null?Array.Empty<T>():fresh;
    }
}

// While Windows refuses to hand over notifications: ask less and less often, and write the
// same error once an hour instead of on every attempt.
internal sealed class ExternalNotificationRetry
{
    private int failures;
    private string logged="";
    private DateTimeOffset loggedAt;
    internal TimeSpan Delay=>TimeSpan.FromMilliseconds(Math.Min(60000,1500*Math.Pow(2,Math.Min(failures,6))));
    internal void Succeeded()=>failures=0;
    // True when this error is worth a line in the log.
    internal bool Failed(string error,DateTimeOffset now)
    {
        failures=Math.Min(failures+1,6);
        if(error==logged&&now-loggedAt<TimeSpan.FromHours(1))return false;
        logged=error;loggedAt=now;return true;
    }
}

// Unpackaged apps can read Action Center but cannot subscribe to its change event
// (0x80070490), so the watcher compares snapshots on a short timer while enabled.
internal sealed class ExternalNotificationWatcher : IDisposable
{
    private readonly DispatcherTimer timer=new(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(1500)};
    private readonly Action<Exception> log;
    private readonly ExternalNotificationSnapshot<UserNotification> seen=new(n=>n.Id);
    private readonly ExternalNotificationRetry retry=new();
    private bool polling;
    private int idle;
    // Every on and off has its number: an answer that Windows gives to an earlier one changes nothing.
    private int generation;
    private readonly Func<Task<bool>> allowed;
    private readonly Func<Task<IReadOnlyList<UserNotification>>> read;
    private void Pace(bool quiet){idle=quiet?Math.Min(idle+1,1000):0;var next=TimeSpan.FromMilliseconds(idle<20?1500:3000);if(timer.Interval!=next)timer.Interval=next;}
    internal string Status { get; private set; }="Off";
    internal event Action<DockSender[]>? CenterChanged;
    private DockSender[] center=[];
    private void PublishCenter(DockSender[] next)
    {
        if(center.SequenceEqual(next))return;
        center=next;CenterChanged?.Invoke(next);
    }
    private static DockSender? Sender(UserNotification item)
    {
        try
        {
            var info=item.AppInfo;
            string id=info?.AppUserModelId??"",name=info?.DisplayInfo?.DisplayName??"";
            if(ExternalNotificationPolicy.IsOwn(name,id))return null;
            return new(new(item.Id,id,item.CreationTime),name);
        }
        catch{return null;}
    }
    internal event Action<ExternalToast>? Arrived;
    internal event Action? StatusChanged;
    internal ExternalNotificationWatcher(Action<Exception> log,Func<Task<bool>>? allowed=null,Func<Task<IReadOnlyList<UserNotification>>>? read=null)
    {
        this.log=log;timer.Tick+=async(_,_)=>await Poll();
        this.allowed=allowed??(async()=>await AccessAsync()==UserNotificationListenerAccessStatus.Allowed);
        this.read=read??(async()=>await UserNotificationListener.Current.GetNotificationsAsync(NotificationKinds.Toast));
    }
    internal bool Running=>timer.IsEnabled;
    internal void Configure(bool enabled)
    {
        if(enabled==timer.IsEnabled)return;
        generation++;polling=false;
        seen.Reset();retry.Succeeded();Pace(false);
        if(enabled){timer.Start();_=Poll();}
        else{PublishCenter([]);timer.Stop();SetStatus("Off");}
    }
    private void SetStatus(string value){if(Status==value)return;Status=value;StatusChanged?.Invoke();}
    internal static async Task<UserNotificationListenerAccessStatus> AccessAsync()
    {
        // Windows can take a tenth of a second to answer, and this is asked again and again. Only the question to the person needs the interface.
        var access=await Task.Run(()=>UserNotificationListener.Current.GetAccessStatus());
        return access==UserNotificationListenerAccessStatus.Unspecified?await UserNotificationListener.Current.RequestAccessAsync():access;
    }
    private async Task Poll()
    {
        if(polling || !timer.IsEnabled)return;polling=true;
        int asked=generation;bool Late()=>asked!=generation;
        try
        {
            bool access=await allowed();if(Late())return;
            if(!access){PublishCenter([]);SetStatus("Blocked by Windows");seen.Reset();Pace(true);return;}
            var list=await read();if(Late())return;
            PublishCenter(list.Select(Sender).OfType<DockSender>().OrderBy(s=>s.Identity.Id).ToArray());
            var fresh=seen.Observe(list);SetStatus("On");retry.Succeeded();
            Pace(fresh.Count==0);
            if(fresh.Count==0)return;
            foreach(var item in fresh.OrderBy(n=>n.CreationTime))
            {
                var toast=Read(item);if(toast==null || ExternalNotificationPolicy.IsOwn(toast.App,toast.AppId))continue;
                await ExternalAppIcons.LoadAsync(item);if(Late())return;
                Arrived?.Invoke(toast);
            }
        }
        catch(Exception ex)
        {
            if(Late())return;
            PublishCenter([]);SetStatus("Unavailable");
            if(retry.Failed(ex.GetType().FullName+"|"+ex.HResult,DateTimeOffset.UtcNow))log(ex);
            timer.Interval=retry.Delay;
        }
        finally{if(!Late())polling=false;}
    }
    internal static ExternalToast? Read(UserNotification item)
    {
        try
        {
            string app="App",appId="";
            try{appId=item.AppInfo?.AppUserModelId??"";}catch{/* Identity and display metadata can fail independently. */}
            try{app=item.AppInfo?.DisplayInfo?.DisplayName is {Length:>0} name?name:"App";}catch{/* Some senders expose no display information. */}
            // UserNotification contains Notification.Visual, not the sender's
            // ToastNotification.Content XML. Windows exposes neither the original
            // inputs/actions nor an invocation endpoint through this listener.
            // Never infer reply commands or activation arguments from message text.
            var binding=item.Notification?.Visual?.GetBinding(KnownNotificationBindings.ToastGeneric);
            var lines=binding?.GetTextElements().Select(t=>t.Text??"").ToArray()??Array.Empty<string>();
            var (title,body)=ExternalNotificationPolicy.Split(app,lines);
            return new(item.Id,app,appId,title,body,new(item.Id,appId,item.CreationTime));
        }
        catch{return null;}
    }
    // Apps that currently have alerts in Action Center, for the per-app switches in Settings.
    internal static async Task<string[]> CurrentAppsAsync()
    {
        if(await AccessAsync()!=UserNotificationListenerAccessStatus.Allowed)return Array.Empty<string>();
        var list=await UserNotificationListener.Current.GetNotificationsAsync(NotificationKinds.Toast);
        return list.Select(Read).Where(t=>t!=null && !ExternalNotificationPolicy.IsOwn(t.App,t.AppId)).Select(t=>t!.App).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    }
    public void Dispose(){generation++;timer.Stop();}
}

// App logos for mirrored alerts, cached per sender for this session.
internal static class ExternalAppIcons
{
    private static readonly Dictionary<string,ImageSource?> cache=new(StringComparer.OrdinalIgnoreCase);
    private static readonly HashSet<string> fullBleed=new(StringComparer.OrdinalIgnoreCase);
    private static readonly HashSet<string> attemptedIds=new(StringComparer.OrdinalIgnoreCase),attemptedNotifications=new(StringComparer.OrdinalIgnoreCase);
    internal static ImageSource? Get(string? appId){if(string.IsNullOrEmpty(appId))return null;lock(cache)return cache.TryGetValue(appId,out var image)?image:null;}
    internal static bool FullBleed(string? appId){if(string.IsNullOrEmpty(appId))return false;lock(cache)return fullBleed.Contains(appId);}
    private static readonly Dictionary<string,Color?> tints=new(StringComparer.OrdinalIgnoreCase);
    // The main color of a logo, for the light on the alert. Grey logos have none.
    internal static Color? Tint(string? appId)
    {
        if(Get(appId) is not BitmapSource logo)return null;
        lock(cache)if(tints.TryGetValue(appId!,out var known))return known;
        var color=MainColor(logo);lock(cache)tints[appId!]=color;return color;
    }
    internal static Color? MainColor(BitmapSource logo)
    {
        var converted=new FormatConvertedBitmap(logo,PixelFormats.Bgra32,null,0);
        int width=converted.PixelWidth,height=converted.PixelHeight;var pixels=new byte[width*height*4];converted.CopyPixels(pixels,width*4,0);
        double r=0,g=0,b=0,weight=0;
        for(int i=0;i<pixels.Length;i+=4)
        {
            int high=Math.Max(pixels[i],Math.Max(pixels[i+1],pixels[i+2])),low=Math.Min(pixels[i],Math.Min(pixels[i+1],pixels[i+2]));
            double w=(high-low)/255d*(pixels[i+3]/255d);if(w<.18)continue;
            b+=pixels[i]*w;g+=pixels[i+1]*w;r+=pixels[i+2]*w;weight+=w;
        }
        if(weight<width*height*.02)return null;
        // Dark logos are lifted, or their light would not be seen on the island.
        double peak=Math.Max(r,Math.Max(g,b))/weight,lift=peak<200?200/Math.Max(1,peak):1;
        return Color.FromRgb((byte)Math.Min(255,r/weight*lift),(byte)Math.Min(255,g/weight*lift),(byte)Math.Min(255,b/weight*lift));
    }
    // Opaque corners mean the logo already has its own background plate.
    internal static bool OpaqueCorner(BitmapSource bitmap)
    {
        var converted=new FormatConvertedBitmap(bitmap,PixelFormats.Bgra32,null,0);var pixel=new byte[4];
        int x=Math.Min(2,converted.PixelWidth-1),y=Math.Min(2,converted.PixelHeight-1);converted.CopyPixels(new System.Windows.Int32Rect(x,y,1,1),pixel,4,0);
        return pixel[3]>200;
    }
    internal static void DiagnosticIcon(string appId,ImageSource image){if(!appId.StartsWith("Synthetic.",StringComparison.Ordinal))throw new ArgumentException(nameof(appId));lock(cache)cache[appId]=image;}
    internal static async Task<bool> LoadByIdAsync(string? appId)
    {
        if(string.IsNullOrWhiteSpace(appId))return false;lock(cache)if(Get(appId)!=null||!attemptedIds.Add(appId))return false;
        ImageSource? image=null;
        try{var info=Windows.ApplicationModel.AppInfo.GetFromAppUserModelId(appId);var logo=info.DisplayInfo.GetLogo(new Windows.Foundation.Size(96,96));using var stream=await logo.OpenReadAsync();using var input=stream.AsStreamForRead();using var memory=new MemoryStream();await input.CopyToAsync(memory);memory.Position=0;var bitmap=new BitmapImage();bitmap.BeginInit();bitmap.CacheOption=BitmapCacheOption.OnLoad;bitmap.StreamSource=memory;bitmap.DecodePixelWidth=96;bitmap.EndInit();image=DisplayThumbnail.Detach(bitmap);if(OpaqueCorner((BitmapSource)image))lock(cache)fullBleed.Add(appId);}catch{}
        image??=await RegisteredIcon(appId);
        image??=await AppIconCache.NotificationIcon(appId);
        return Store(appId,image);
    }
    internal static async Task LoadAsync(UserNotification item)
    {
        string appId;try{appId=item.AppInfo?.AppUserModelId??"";}catch{return;}
        if(appId.Length==0)return;lock(cache)if(Get(appId)!=null||!attemptedNotifications.Add(appId))return;
        ImageSource? image=null;
        try
        {
            var logo=item.AppInfo!.DisplayInfo.GetLogo(new Windows.Foundation.Size(96,96));
            using var stream=await logo.OpenReadAsync();
            using var source=stream.AsStreamForRead();using var copy=new MemoryStream();await source.CopyToAsync(copy);copy.Position=0;
            var bitmap=new BitmapImage();bitmap.BeginInit();bitmap.CacheOption=BitmapCacheOption.OnLoad;bitmap.DecodePixelWidth=96;bitmap.StreamSource=copy;bitmap.EndInit();image=DisplayThumbnail.Detach(bitmap);
        }
        catch{/* Desktop/system senders may expose their icon only through registration. */}
        if(!Store(appId,image))await LoadByIdAsync(appId);
    }
    private static bool Store(string appId,ImageSource? image)
    {
        if(image==null)return false;
        bool plate=image is BitmapSource source&&OpaqueCorner(source);
        // Many logos carry wide empty margins and showed as a speck in a dark circle.
        if(!plate&&image is BitmapSource glyph)image=Trim(glyph);
        lock(cache){cache[appId]=image;if(plate)fullBleed.Add(appId);}return true;
    }
    // The visible part of a logo, kept square so it is not stretched.
    internal static BitmapSource Trim(BitmapSource bitmap)
    {
        var converted=new FormatConvertedBitmap(bitmap,PixelFormats.Bgra32,null,0);
        int width=converted.PixelWidth,height=converted.PixelHeight;var pixels=new byte[width*height*4];converted.CopyPixels(pixels,width*4,0);
        int left=width,top=height,right=-1,bottom=-1;
        for(int y=0;y<height;y++)
            for(int x=0;x<width;x++)
                if(pixels[(y*width+x)*4+3]>24){left=Math.Min(left,x);right=Math.Max(right,x);top=Math.Min(top,y);bottom=Math.Max(bottom,y);}
        if(right<0)return bitmap;
        int side=Math.Min(Math.Max(right-left+1,bottom-top+1),Math.Min(width,height));
        if(side>=Math.Min(width,height))return bitmap;
        int cropX=Math.Clamp((left+right+1-side)/2,0,width-side),cropY=Math.Clamp((top+bottom+1-side)/2,0,height-side);
        var cropped=new CroppedBitmap(converted,new System.Windows.Int32Rect(cropX,cropY,side,side));cropped.Freeze();return cropped;
    }
    private static async Task<ImageSource?> RegisteredIcon(string appId)
    {
        if(!AppIconCache.NotificationIdentity(appId))return null;
        // Windows Security and other desktop senders register their actual logo here.
        // Read only metadata; never inspect messages or invoke the registered app.
        string? path=null;
        try
        {
            using var registration=Microsoft.Win32.Registry.ClassesRoot.OpenSubKey("AppUserModelId\\"+appId);
            path=registration?.GetValue("IconUri") as string;
            if(string.IsNullOrWhiteSpace(path))return null;
            path=Environment.ExpandEnvironmentVariables(path);
            if(Uri.TryCreate(path,UriKind.Absolute,out var uri)&&uri.IsFile)path=uri.LocalPath;
            if(!Path.IsPathFullyQualified(path)||path.StartsWith(@"\\")||!File.Exists(path))return null;
            if(new[]{".png",".jpg",".jpeg",".bmp",".ico",".tif",".tiff"}.Contains(Path.GetExtension(path),StringComparer.OrdinalIgnoreCase))
            {
                using var file=File.OpenRead(path);var bitmap=new BitmapImage();bitmap.BeginInit();bitmap.CacheOption=BitmapCacheOption.OnLoad;bitmap.DecodePixelWidth=96;bitmap.StreamSource=file;bitmap.EndInit();return DisplayThumbnail.Detach(bitmap);
            }
        }
        catch{return null;}
        return path==null?null:await AppIconCache.NotificationFileIcon(path);
    }
}

internal static class ExternalAppLauncher
{
    // Start-menu apps (packaged and most desktop apps) open through their AppUserModelID.
    internal static bool Open(string? appId)
    {
        if(string.IsNullOrWhiteSpace(appId))return false;
        try{var info=new System.Diagnostics.ProcessStartInfo("explorer.exe"){UseShellExecute=false};info.ArgumentList.Add("shell:AppsFolder\\"+appId);System.Diagnostics.Process.Start(info);return true;}
        catch{return false;}
    }
}
