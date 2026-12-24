using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Threading;

namespace MayBi;

// Which wallpaper comes next in the playlist. Kept apart from timers and screens so it can be tested.
internal static class WallpaperRotationPolicy
{
    // Images and videos play in MayBi on their own. Web wallpapers run their page's scripts, so they join
    // only after the user has put them on a screen once; a link was opened by the user when it was added. Scenes need Wallpaper Engine running, or, where the
    // user picked the scene for a playlist or a part of the day, MayBi's own scene player (sceneReady).
    internal static bool Playable(Settings settings,WallpaperEntry entry,bool engineReady,Func<string,bool>? exists=null,Func<WallpaperEntry,bool>? sceneReady=null)
    {
        bool WebApproved()=>settings.WallpaperAssignments.Concat(settings.WallpaperProfiles).Any(a=>a.EntryId==entry.Id&&a.NativeWebApproved);
        bool kind=entry.Kind is "Image" or "Video"||entry.Kind=="Web"&&(WallpaperLink.IsLink(entry)||WebApproved())||entry.Kind=="Engine"&&(engineReady||sceneReady?.Invoke(entry)==true);
        return kind&&(exists??WallpaperLibraryService.Available)(entry.Path);
    }

    internal static IReadOnlyList<WallpaperEntry> Pool(Settings settings,bool engineReady,Func<string,bool>? exists=null,Func<WallpaperEntry,bool>? sceneReady=null)
    {
        // A chosen playlist plays in its own order and never falls back to the rest of the library.
        if(settings.WallpaperPlaylists.FirstOrDefault(list=>list.Id==settings.WallpaperPlaylist) is {} playlist)
            return playlist.EntryIds.Select(id=>settings.WallpaperLibrary.FirstOrDefault(e=>e.Id==id)).OfType<WallpaperEntry>()
                .Where(e=>Playable(settings,e,engineReady,exists,sceneReady)).ToArray();
        var playable=settings.WallpaperLibrary.Where(e=>Playable(settings,e,engineReady,exists)).ToArray();
        if(settings.WallpaperRotateFavorites&&playable.Any(e=>e.Favorite))return playable.Where(e=>e.Favorite).ToArray();
        return playable;
    }

    internal static WallpaperEntry? Next(IReadOnlyList<WallpaperEntry> pool,string? currentId,bool shuffle,Random random)
    {
        if(pool.Count==0)return null;
        int at=IndexOf(pool,currentId);
        if(pool.Count==1)return at==0?null:pool[0];
        if(!shuffle)return pool[(at+1)%pool.Count];
        // Never the same wallpaper twice in a row.
        int pick=random.Next(at<0?pool.Count:pool.Count-1);
        if(at>=0&&pick>=at)pick++;
        return pool[pick];
    }

    // The one shown before this one if it is remembered, otherwise the one that stands before it in the list.
    internal static WallpaperEntry? Previous(IReadOnlyList<WallpaperEntry> pool,string? currentId,Stack<string> shown)
    {
        while(shown.TryPop(out string? id))
            if(id!=currentId&&IndexOf(pool,id) is >=0 and var known)return pool[known];
        if(pool.Count==0)return null;
        int at=IndexOf(pool,currentId);
        if(pool.Count==1)return at==0?null:pool[0];
        return pool[at<=0?pool.Count-1:at-1];
    }

    private static int IndexOf(IReadOnlyList<WallpaperEntry> pool,string? id)
    {
        for(int i=0;i<pool.Count;i++)if(pool[i].Id==id)return i;
        return -1;
    }

    // The part whose start passed most recently, so the hours may go around midnight in any order.
    internal static (string Part,string EntryId) DayPart(Settings settings,DateTime now)=>
        new[]
        {
            (Part:"Morning",Hour:settings.WallpaperMorningHour,EntryId:settings.WallpaperMorning),
            (Part:"Day",Hour:settings.WallpaperDayHour,EntryId:settings.WallpaperDay),
            (Part:"Evening",Hour:settings.WallpaperEveningHour,EntryId:settings.WallpaperEvening),
            (Part:"Night",Hour:settings.WallpaperNightHour,EntryId:settings.WallpaperNight)
        }.OrderBy(part=>(now.Hour-part.Hour+24)%24).Select(part=>(part.Part,part.EntryId)).First();

    // The new wallpaper keeps the look chosen for the screen where the kinds allow it.
    internal static (string Placement,double Speed) Look(WallpaperEntry entry,WallpaperAssignment? current)
    {
        string placement=current?.Placement??"Fill";
        if(!WallpaperPlacement.Choices.Contains(placement)||entry.Kind!="Image"&&placement is "Tile" or "Span")placement="Fill";
        return (placement,entry.Kind=="Video"?current?.Speed??1:1);
    }
}

// Real-app timer: every minute it checks whether a change is due and puts the new wallpaper
// on each screen that shows one from MayBi.
internal sealed class WallpaperRotation:IDisposable
{
    private readonly App app;
    private readonly WallpaperController manager;
    private readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromMinutes(1)};
    private readonly Random random=new();
    private readonly Dictionary<string,Stack<string>> shown=new(StringComparer.OrdinalIgnoreCase);
    private DateTime lastChange=DateTime.UtcNow;
    // The part of the day already on the screens. A wallpaper the user puts on by hand stays until the next part.
    private string appliedPart="";

    internal WallpaperRotation(App app,WallpaperController manager)
    {
        this.app=app;this.manager=manager;
        timer.Tick+=(_,_)=>Tick();
        timer.Start();
    }

    // Stops the changes until it is turned off again or MayBi restarts; the wallpaper itself keeps moving.
    internal bool Held {get;set;}
    internal DateTime NextChange=>lastChange.AddMinutes(app.Settings.WallpaperRotateMinutes);

    internal void SettingsChanged()
    {
        // Turning the playlist on starts the count from now instead of changing at once.
        if(!app.Settings.WallpaperRotate){lastChange=DateTime.UtcNow;appliedPart="";Held=false;}
        else if(app.Settings.WallpaperRotateMode!="DayParts")appliedPart="";
        // The wallpaper for this part of the day appears right after Apply, not a minute later.
        else Tick();
    }

    private void Tick()
    {
        var settings=app.Settings;
        if(Held||!settings.WallpaperRotate||!settings.WallpaperEnabled)return;
        if(settings.WallpaperRotatePauseGames&&(app.GameForegroundPaused||app.GameBoost?.Boost.Active==true))return;
        if(settings.WallpaperRotateMode=="DayParts"){ApplyDayPart();return;}
        if(DateTime.UtcNow<NextChange)return;
        Advance();
    }

    private void ApplyDayPart()
    {
        var settings=app.Settings;
        var (part,id)=WallpaperRotationPolicy.DayPart(settings,DateTime.Now);
        if(appliedPart==part+"|"+id)return;
        if(id.Length==0){appliedPart=part+"|";return;}
        var entry=settings.WallpaperLibrary.FirstOrDefault(e=>e.Id==id);
        // Not playable now (a scene before Wallpaper Engine has started, a file on a disk still to be connected): try again in a minute.
        if(entry==null||!WallpaperRotationPolicy.Playable(settings,entry,manager.EngineReady,sceneReady:manager.SceneReady))return;
        // Applying reports the new settings back here, so the part counts as done before it starts.
        appliedPart=part+"|"+id;
        Put((_,current)=>current?.EntryId==id?null:entry);
    }

    // Puts the next wallpaper on every screen that has a MayBi wallpaper (or the main screen if none has).
    internal bool Advance()=>Step(false);
    internal bool Back()=>Step(true);

    private bool Step(bool back)
    {
        lastChange=DateTime.UtcNow;
        var settings=app.Settings;
        var pool=WallpaperRotationPolicy.Pool(settings,manager.EngineReady,sceneReady:manager.SceneReady);
        return Put((monitor,current)=>
        {
            if(!shown.TryGetValue(monitor.Id,out var before))shown[monitor.Id]=before=new();
            if(back)return WallpaperRotationPolicy.Previous(pool,current?.EntryId,before);
            var next=WallpaperRotationPolicy.Next(pool,current?.EntryId,settings.WallpaperRotateShuffle,random);
            if(next!=null&&current!=null)
            {
                // Enough to step back through an evening; older ones are forgotten.
                if(before.Count>=100){var recent=before.Take(50).Reverse().ToArray();before.Clear();foreach(string id in recent)before.Push(id);}
                before.Push(current.EntryId);
            }
            return next;
        });
    }

    private bool Put(Func<WallpaperMonitor,WallpaperAssignment?,WallpaperEntry?> choose)
    {
        var settings=app.Settings;
        var monitors=manager.Monitors();
        var targets=monitors.Where(m=>settings.WallpaperAssignments.Any(a=>a.Monitor==m.Id)).ToArray();
        if(targets.Length==0)targets=monitors.Where(m=>m.Primary).Take(1).ToArray();
        bool changed=false;
        foreach(var monitor in targets)
        {
            var current=settings.WallpaperAssignments.FirstOrDefault(a=>a.Monitor==monitor.Id);
            var next=choose(monitor,current);
            if(next==null)continue;
            var (placement,speed)=WallpaperRotationPolicy.Look(next,current);
            bool tuned=next.Kind is "Image" or "Video";
            // Sites and scenes keep their own settings instead of the ones of the wallpaper before them.
            var own=tuned?current:manager.FindPreferences(next,new[]{monitor});
            try
            {
                if(next.Kind=="Engine"&&!manager.EngineReady)
                    manager.ApplyNativeScene(next,new[]{monitor},placement=="Tile"||placement=="Span"?"Fill":placement,settings.WallpaperSceneHostPath,settings.WallpaperSceneAssetsPath,
                        own?.Volume??0,own?.Brightness??1,own?.Blur??0,own?.Properties);
                else manager.Apply(next,new[]{monitor},placement,own?.Volume??current?.Volume??0,null,next.Kind=="Engine"?1:own?.Brightness??1,next.Kind=="Engine"?0:own?.Blur??0,speed);
                changed=true;
            }
            catch(Exception ex){app.Store.Log(ex);}
        }
        if(changed)app.Store.Save("settings",settings);
        return changed;
    }

    public void Dispose()=>timer.Stop();
}
