using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;

namespace MayBi;

// Situations where MayBi needs the person to do something. Each one becomes a hint in ActionHints:
// Spark shows "!" and a capsule next to the island explains what to do, with a button that does it.
// Other features can add their own with ActionHints.Update(id, hint) (see IslandActionHints.cs).
public partial class App
{
    private ActionHints? actionHints;
    private readonly Dictionary<string,string> actionHintFamilies=new(StringComparer.Ordinal);
    internal ActionHints ActionHints=>actionHints??=new(diagnosticMode?null:Path.Combine(Store.DirectoryPath,"action-hints-hidden.txt"));
    // A family has at most one hint at a time (for example one "update" hint for the newest version).
    internal void SetActionHint(string family,ActionHint? hint)
    {
        if(actionHintFamilies.TryGetValue(family,out var previous)&&previous!=hint?.Id){ActionHints.Update(previous,null);actionHintFamilies.Remove(family);}
        if(hint==null)return;
        actionHintFamilies[family]=hint.Id;ActionHints.Update(hint.Id,hint);
    }
    private void InitializeActionHints()
    {
        if(diagnosticMode)return;
        StallWatch.Start(Dispatcher,()=>overlay is {IsVisible:true}?"island "+(int)overlay.ActualWidth+"x"+(int)overlay.ActualHeight+(overlay.IsMouseOver?", pointer on it":""):"island hidden",Store.Note);
        ReleaseFeed.UpdateAvailable+=_=>Dispatcher.BeginInvoke(EvaluateUpdateHint);
        ReleaseFeed.BackgroundReleaseChecked+=()=>Dispatcher.BeginInvoke(EvaluateUpdateHint);
        Updates.DownloadReady+=()=>Dispatcher.BeginInvoke(EvaluateUpdateHint);
        SettingsChanged+=EvaluateWallpaperHints;
        EvaluateUpdateHint();_=EvaluateServiceHint();EvaluateWallpaperHints();
    }
    // Called from the one-second tick: wakes snoozed hints and re-checks the slow situations now and then.
    private void ActionHintsTick(int counter)
    {
        if(diagnosticMode)return;
        ActionHints.Tick(DateTimeOffset.UtcNow);
        if(counter%300==150){_=EvaluateServiceHint();EvaluateWallpaperHints();}
    }
    private void EvaluateUpdateHint()
    {
        try
        {
            var release=ReleaseFeed?.Available;
            if(release!=null)
            {
                string version=release.Version.ToString(3);
                SetActionHint("update",new("update:"+version,"downloads",Localization.Format("Update {0}",version),Localization.Text("A new MayBi version is out. Open the Updates section: you will see what changed and can update from there."),Localization.Text("Open updates"),()=>ShowSettings("Updates"),20));
            }
            else SetActionHint("update",null);
        }
        catch(Exception error){Store.Log(error);}
    }
    // The MayBi service starts another copy of MayBi at Windows logon: updating it needs one administrator prompt.
    private async Task EvaluateServiceHint()
    {
        try
        {
            if(!NetworkCounterSetup.Supported||Environment.ProcessPath==null)return;
            bool otherCopy=await Task.Run(()=>NetworkCounterService.Inspect().Installed&&NetworkCounterProtection.TryRead(out var configuration)&&configuration!=null&&NetworkCounterAccess.LaunchesOtherCopy(configuration.ClientPath,Environment.ProcessPath));
            SetActionHint("service",otherCopy?new("service-copy","restart",Localization.Text("Update service"),Localization.Text("The MayBi service starts another copy of MayBi at Windows startup. Press Update: Windows asks permission once, then the service starts this copy."),Localization.Text("Update now"),()=>_=UpdateServiceFromHint(),10,true):null);
        }
        catch(Exception error){Store.Log(error);}
    }
    private async Task UpdateServiceFromHint()
    {
        try
        {
            var result=await NetworkCounterSetup.Request(false);
            if(!result.Success)Notify(Localization.Text("Could not update the MayBi service"),Localization.Text(result.Status));
        }
        catch(Exception error){Store.Log(error);}
        await EvaluateServiceHint();EvaluateWallpaperHints();
    }
    private bool lockHintChecking;
    // Live wallpapers: the lock screen needs the MayBi service, and scene wallpapers need the scene engine.
    private void EvaluateWallpaperHints()
    {
        if(diagnosticMode)return;
        try
        {
            bool scenesNeedEngine=Settings.WallpaperEnabled&&Wallpapers!=null&&Wallpapers.ResolveSceneHost().Length==0
                &&Settings.WallpaperAssignments.Exists(a=>Settings.WallpaperLibrary.Exists(e=>e.Id==a.EntryId&&e.Kind=="Engine"));
            SetActionHint("scene-engine",scenesNeedEngine?new("scene-engine","gamepad",Localization.Text("Scene engine not found"),Localization.Text("Your scene wallpaper cannot play without the scene engine. Reinstall MayBi or choose the engine in Wallpapers."),Localization.Text("Open wallpapers"),()=>ShowSettings("Wallpapers"),15):null);
            if(!Settings.WallpaperLockModFeed){SetActionHint("lock-service",null);return;}
            if(lockHintChecking)return;
            lockHintChecking=true;_=CheckLockServiceHint();
        }
        catch(Exception error){Store.Log(error);}
    }
    private async Task CheckLockServiceHint()
    {
        try
        {
            bool needs=await Task.Run(LockScreenHostStatus.NeedsServiceUpdate);
            SetActionHint("lock-service",needs&&Settings.WallpaperLockModFeed?new("lock-service","lock",Localization.Text("Update service"),Localization.Text("The live wallpaper on the Windows lock screen needs an updated MayBi service. Press Update: Windows asks permission once."),Localization.Text("Update now"),()=>_=UpdateServiceFromHint(),12,true):null);
        }
        catch(Exception error){Store.Log(error);}
        finally{lockHintChecking=false;}
    }
}
