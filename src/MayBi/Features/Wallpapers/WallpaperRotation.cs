using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Threading;

namespace MayBi;

// Which wallpaper comes next in the playlist. Kept apart from timers and screens so it can be tested.
internal static class WallpaperRotationPolicy
{
    // Images and videos play in MayBi on their own. Web wallpapers run their page's scripts, so they join
    // only after the user has put them on a screen once. Wallpaper Engine scenes need it running.
    internal static IReadOnlyList<WallpaperEntry> Pool(Settings settings,bool engineReady,Func<string,bool>? exists=null)
    {
        exists??=File.Exists;
        bool WebApproved(WallpaperEntry e)=>settings.WallpaperAssignments.Concat(settings.WallpaperProfiles).Any(a=>a.EntryId==e.Id&&a.NativeWebApproved);
        var playable=settings.WallpaperLibrary.Where(e=>(e.Kind is "Image" or "Video"||e.Kind=="Web"&&WebApproved(e)||e.Kind=="Engine"&&engineReady)&&exists(e.Path)).ToArray();
        if(settings.WallpaperRotateFavorites&&playable.Any(e=>e.Favorite))return playable.Where(e=>e.Favorite).ToArray();
        return playable;
    }

    internal static WallpaperEntry? Next(IReadOnlyList<WallpaperEntry> pool,string? currentId,bool shuffle,Random random)
    {
        if(pool.Count==0)return null;
        int at=-1;
        for(int i=0;i<pool.Count;i++)if(pool[i].Id==currentId){at=i;break;}
        if(pool.Count==1)return at==0?null:pool[0];
        if(!shuffle)return pool[(at+1)%pool.Count];
        // Never the same wallpaper twice in a row.
        int pick=random.Next(at<0?pool.Count:pool.Count-1);
        if(at>=0&&pick>=at)pick++;
        return pool[pick];
    }

    // The new wallpaper keeps the look chosen for the screen where the kinds allow it.
    internal static (string Placement,double Speed) Look(WallpaperEntry entry,WallpaperAssignment? current)
    {
        string placement=current?.Placement??"Fill";
        if(!WallpaperPlacement.Choices.Contains(placement)||entry.Kind!="Image"&&placement is "Tile" or "Span")placement="Fill";
        return (placement,entry.Kind=="Video"?current?.Speed??1:1);
    }
}

// Real-app timer: every minute it checks whether the playlist is due and changes the wallpaper
// on each screen that shows one from MayBi.
internal sealed class WallpaperRotation:IDisposable
{
    private readonly App app;
    private readonly WallpaperController manager;
    private readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromMinutes(1)};
    private readonly Random random=new();
    private DateTime lastChange=DateTime.UtcNow;

    internal WallpaperRotation(App app,WallpaperController manager)
    {
        this.app=app;this.manager=manager;
        timer.Tick+=(_,_)=>Tick();
        timer.Start();
    }

    internal DateTime NextChange=>lastChange.AddMinutes(app.Settings.WallpaperRotateMinutes);

    internal void SettingsChanged()
    {
        // Turning the playlist on starts the count from now instead of changing at once.
        if(!app.Settings.WallpaperRotate)lastChange=DateTime.UtcNow;
    }

    private void Tick()
    {
        var settings=app.Settings;
        if(!settings.WallpaperRotate||!settings.WallpaperEnabled)return;
        if(settings.WallpaperRotatePauseGames&&(app.GameForegroundPaused||settings.GameBoostEnabled||app.GameBoost?.Boost.Active==true))return;
        if(DateTime.UtcNow<NextChange)return;
        Advance();
    }

    // Puts the next wallpaper on every screen that has a MayBi wallpaper (or the main screen if none has).
    internal bool Advance()
    {
        lastChange=DateTime.UtcNow;
        var settings=app.Settings;
        var pool=WallpaperRotationPolicy.Pool(settings,manager.EngineReady);
        var monitors=manager.Monitors();
        var targets=monitors.Where(m=>settings.WallpaperAssignments.Any(a=>a.Monitor==m.Id)).ToArray();
        if(targets.Length==0)targets=monitors.Where(m=>m.Primary).Take(1).ToArray();
        bool changed=false;
        foreach(var monitor in targets)
        {
            var current=settings.WallpaperAssignments.FirstOrDefault(a=>a.Monitor==monitor.Id);
            var next=WallpaperRotationPolicy.Next(pool,current?.EntryId,settings.WallpaperRotateShuffle,random);
            if(next==null)continue;
            var (placement,speed)=WallpaperRotationPolicy.Look(next,current);
            bool tuned=next.Kind is "Image" or "Video";
            try
            {
                manager.Apply(next,new[]{monitor},placement,current?.Volume??0,null,tuned?current?.Brightness??1:1,tuned?current?.Blur??0:0,speed);
                changed=true;
            }
            catch(Exception ex){app.Store.Log(ex);}
        }
        if(changed)app.Store.Save("settings",settings);
        return changed;
    }

    public void Dispose()=>timer.Stop();
}
