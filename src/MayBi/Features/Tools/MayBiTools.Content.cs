using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.NetworkInformation;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;
using Forms=System.Windows.Forms;

namespace MayBi;

// Puts everything the person sent to the capsule (or a new kind sent to the island) into the activity list.
// Each source is read only while its kind has a place.
internal sealed partial class MayBiTools
{
    private readonly Dictionary<string,Action> contentOpen=new(StringComparer.Ordinal);
    private DispatcherTimer? lyricClock;
    private readonly object lyricConsumer=new();
    private bool lyricsHeld,readingNetwork,readingHeadphones,contentChanged;
    private DateTimeOffset networkAt,headphonesAt;
    private long networkBytes;
    private double? downloadSpeed;
    private int? headphonesLevel;
    private DeviceUser[] devicesInUse=[];
    internal bool WantsUsage=>ContentPlaces.Uses(App.Settings,"load");
    private static string ContentId(string kind)=>ContentPlaces.Prefix+kind;
    private Action Opens(string id,Action open)
    {
        // The same callback every second: a new one would look like a changed activity.
        if(!contentOpen.TryGetValue(id,out var known))contentOpen[id]=known=open;
        return known;
    }
    private void PutContent(string kind,string title,string icon,string value,string detail,Action open,double? progress=null)
    {string id=ContentId(kind);contentChanged|=ActivityRegistry.Publish(id,title,icon,value,detail,Opens(id,open),null,progress);}
    private void DropContent(string kind)=>contentChanged|=ActivityRegistry.Remove(ContentId(kind));

    internal void RefreshContent(DateTimeOffset now)
    {
        if(IsDisposed)return;
        contentChanged=false;var settings=App.Settings;
        bool Wanted(string kind){string place=ContentPlaces.Of(settings,kind);return place==ContentPlaces.Capsule||place==ContentPlaces.Island&&!ContentPlaces.DrawnByIsland(kind);}
        ClockContent("timer",App.Session.Timer,false,now);ClockContent("focus",App.Session.Focus,true,now);
        TransferContent("copy","File copying","copy");TransferContent("downloads","Downloads","downloads");
        if(Wanted("task")&&App.Productivity?.Tasks.FirstOrDefault(task=>!task.Done&&!string.IsNullOrWhiteSpace(task.Text)) is {} task)
            PutContent("task",Localization.Text("Nearest task"),"check",task.Text.Trim(),task.Text.Trim(),()=>App.OpenStartFeature("tasks"));
        else DropContent("task");
        if(Wanted("weather")&&App.Weather?.Saved(settings) is {} weather)
            PutContent("weather",Localization.Text("Weather"),"weather:"+weather.Code+":"+(weather.Day?1:0),Math.Round(weather.Temperature).ToString("0",System.Globalization.CultureInfo.InvariantCulture)+"°",settings.WeatherCity,()=>App.OpenStartFeature("weather"));
        else DropContent("weather");
        if(Wanted("battery")&&Forms.SystemInformation.PowerStatus is var power&&MayFinderWindow.BatteryLevel(power.BatteryChargeStatus,power.BatteryLifePercent) is {} charge)
            PutContent("battery",Localization.Text("Battery"),FormattableString.Invariant($"battery:{Math.Round(charge*100):0}"),Whole(charge*100),Localization.Text(power.PowerLineStatus==Forms.PowerLineStatus.Online?"Charging":"On battery"),()=>App.OpenStartFeature("battery"));
        else DropContent("battery");
        if(Wanted("headphones")){ReadHeadphones(now);if(headphonesLevel is {} level)PutContent("headphones",Localization.Text("Headphones"),"headphones",Whole(level),Localization.Text("Battery"),()=>OpenPage("sound"));else DropContent("headphones");}
        else{headphonesLevel=null;headphonesAt=default;DropContent("headphones");}
        if(Wanted("network")){ReadNetwork(now);PutContent("network",Localization.Text("Network speed"),"network-speed",MayFinderRateText.Format(downloadSpeed),Localization.Text("Download"),()=>OpenPage("widget-network"));}
        else{networkAt=default;downloadSpeed=null;DropContent("network");}
        if(Wanted("load"))
        {
            var (cpu,used,total)=App.Usage;double memory=total>0?used/total*100:0;
            PutContent("load",Localization.Text("Processor and memory"),FormattableString.Invariant($"load:{cpu:0}:{memory:0}"),$"{cpu:0} · {Whole(memory)}",Localization.Text("Processor and memory"),()=>App.OpenStartFeature("system"));
        }
        else DropContent("load");
        int unread=Wanted("messages")?App.Notifications.History.Count(entry=>!entry.Read&&entry.SnoozedUntil==null&&entry.Notice.Kind=="external"):0;
        if(unread>0)PutContent("messages",Localization.Text("New messages"),"chat",Localization.Format(unread%10==1&&unread%100!=11?"{0} new (one)":"{0} new (many)",unread),Localization.Text("New messages"),App.OpenNotifications);
        else DropContent("messages");
        if(ContentPlaces.Of(settings,"music")==ContentPlaces.Capsule&&App.Media.Available&&App.Media.Playing)
            PutContent("music",App.Media.Title,"media:"+(App.Media.Artwork is {} cover?RuntimeHelpers.GetHashCode(cover):0),App.Media.Title,App.Media.Artist,()=>App.OpenStartFeature("media"));
        else DropContent("music");
        RefreshLyricContent();
        if(devicesInUse.Length>0&&ContentPlaces.Of(settings,"mic")==ContentPlaces.Capsule)
        {
            bool camera=devicesInUse.Any(user=>user.Camera);
            PutContent("mic",Localization.Text(camera?devicesInUse.Any(user=>user.Microphone)?"Camera and microphone":"Camera":"Microphone"),camera?"settings-capture":"mic",Localization.Text(camera?"Camera is on":"Microphone is on"),string.Join(", ",devicesInUse.Select(user=>user.Name).Distinct()),()=>App.ShowSettings("Layout"));
        }
        else DropContent("mic");
        if(contentChanged)RaiseChanged();
    }
    private static string Whole(double percent)=>Localization.Format("{0:0}%",Math.Round(percent));

    // Pausing works from the capsule exactly like for a named timer.
    private readonly Dictionary<string,(Action Toggle,Action Cancel)> clockActions=new(StringComparer.Ordinal);
    private void ClockContent(string kind,Countdown clock,bool focus,DateTimeOffset now)
    {
        string id=ContentId("timer")+(focus?":focus":"");
        if(ContentPlaces.Of(App.Settings,"timer")!=ContentPlaces.Capsule||clock.Remaining(now)<=0){contentChanged|=ActivityRegistry.Remove(id);return;}
        if(!clockActions.TryGetValue(id,out var actions))
            clockActions[id]=actions=(()=>{var at=DateTimeOffset.UtcNow;App.ChangePetCountdown(clock,()=>{if(clock.Running)clock.Pause(at);else clock.Resume(at);});App.SaveSession();RefreshContent(at);},
                ()=>{App.ChangePetCountdown(clock,clock.Reset);App.SaveSession();RefreshContent(DateTimeOffset.UtcNow);});
        string title=IslandCountdownPolicy.Name(clock,focus);
        contentChanged|=ActivityRegistry.Publish(id,title,kind,(clock.Running?"":"Ⅱ ")+clock.Display(now),title,Opens(id,()=>App.OpenStartFeature(kind)),actions.Cancel,clock.Progress(now),new(clock.Deadline,clock.Running,actions.Toggle));
    }
    private void TransferContent(string kind,string title,string icon)
    {
        var operations=ContentPlaces.Transfers(App.Settings,App.Progress?.Operations??Array.Empty<ProgressOperation>(),ContentPlaces.Capsule).Where(operation=>ContentPlaces.KindOf(operation)==kind).ToArray();
        if(operations.Length==0){DropContent(kind);return;}
        var running=operations.Where(operation=>operation.State==ProgressOperationState.Running).ToArray();
        var (fraction,_)=ProgressText.Combined(running.Length>0?running:operations[..1]);
        string value=running.Length>0?fraction is {} done?ProgressText.Percent(done):Localization.Text("In progress"):Localization.Text(operations[0].State switch{ProgressOperationState.Paused=>"Paused",ProgressOperationState.Failed=>"Interrupted",ProgressOperationState.Cancelled=>"Cancelled",_=>"Done"});
        PutContent(kind,Localization.Text(title),icon,value,operations.Length==1?operations[0].Name:running.Length>0?Localization.Format("In progress: {0}",running.Length):Localization.Text(title),
            ()=>{if(App.Progress?.Operations.FirstOrDefault(operation=>ContentPlaces.KindOf(operation)==kind) is {} first)App.Island?.OpenProgressOperation(first);},fraction);
    }
    private void RefreshLyricContent()
    {
        bool wanted=ContentPlaces.Of(App.Settings,"lyrics")==ContentPlaces.Capsule&&App.Media.Available&&App.Media.Playing;
        if(!wanted)
        {
            if(lyricsHeld){lyricsHeld=false;App.Lyrics.Release(lyricConsumer);lyricClock?.Stop();}
            DropContent("lyrics");return;
        }
        if(!lyricsHeld)
        {
            lyricsHeld=true;App.Lyrics.Acquire(lyricConsumer);
            lyricClock??=new DispatcherTimer(TimeSpan.FromMilliseconds(200),DispatcherPriority.Background,(_,_)=>{contentChanged=false;PutLyric();if(contentChanged)RaiseChanged();},App.Dispatcher);
            lyricClock.Start();
        }
        App.Lyrics.UseSavedSource(App.Settings.LyricsSource);App.Lyrics.SetTextMode(App.Settings.LyricsTextMode);
        _=App.Lyrics.Load(App.Media.Title,App.Media.Artist,App.Media.Timeline().duration,true,LyricTiming.CanUse(App.Media),App.Media.Selected?.SourceAppUserModelId);
        PutLyric();
    }
    private void PutLyric()
    {
        if(IsDisposed||!lyricsHeld)return;
        var result=App.Lyrics.Current(App.Media);
        int index=result.State==LyricState.Found&&LyricTiming.CanUse(App.Media)?LyricTiming.VocalIndex(result.Lines,App.Media.Timeline().elapsed+App.Settings.LyricsOffset):-1;
        if(index<0)DropContent("lyrics");
        else PutContent("lyrics",Localization.Text("Lyrics"),"lyrics",result.Lines[index].Text,App.Media.Title,()=>App.OpenStartFeature("media"));
    }
    internal void DevicesInUse(DeviceUser[] users)
    {
        if(devicesInUse.SequenceEqual(users))return;
        devicesInUse=users;RefreshContent(DateTimeOffset.UtcNow);
    }
    // Received bytes of the adapters that lead to the internet, read off the UI thread.
    private async void ReadNetwork(DateTimeOffset now)
    {
        if(readingNetwork||now-networkAt<TimeSpan.FromSeconds(1.5)||App.GameForegroundPaused)return;
        readingNetwork=true;
        try
        {
            long bytes=await Task.Run(()=>NetworkInterface.GetAllNetworkInterfaces()
                .Where(adapter=>adapter.OperationalStatus==OperationalStatus.Up&&adapter.NetworkInterfaceType is not (NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel)&&adapter.GetIPProperties().GatewayAddresses.Count>0)
                .Sum(adapter=>adapter.GetIPStatistics().BytesReceived));
            var at=DateTimeOffset.UtcNow;double seconds=(at-networkAt).TotalSeconds;
            // The first reading, a long pause or a changed adapter only sets the starting point.
            downloadSpeed=networkAt!=default&&seconds is >0 and <10&&bytes>=networkBytes?(bytes-networkBytes)/seconds:null;
            networkBytes=bytes;networkAt=at;
        }
        catch(Exception error)when(error is NetworkInformationException or InvalidOperationException or PlatformNotSupportedException){downloadSpeed=null;networkAt=now;}
        finally{readingNetwork=false;}
    }
    private async void ReadHeadphones(DateTimeOffset now)
    {
        if(readingHeadphones||headphonesAt!=default&&now-headphonesAt<TimeSpan.FromMinutes(1)||App.GameForegroundPaused||App.DiagnosticMode)return;
        readingHeadphones=true;headphonesAt=now;
        try{using var limit=new CancellationTokenSource(TimeSpan.FromSeconds(12));headphonesLevel=await MayFinderSystem.HeadphonesBattery(limit.Token);}
        catch(Exception error)when(error is OperationCanceledException or System.Runtime.InteropServices.COMException or UnauthorizedAccessException){headphonesLevel=null;}
        catch(Exception error){headphonesLevel=null;App.Store.Log(error);}
        finally{readingHeadphones=false;}
    }
    private void DisposeContent(){lyricClock?.Stop();if(lyricsHeld){lyricsHeld=false;App.Lyrics.Release(lyricConsumer);}}
}
