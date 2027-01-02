using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;

namespace MayBi;

// Situations where MayBi needs the person to do something. Each one becomes a hint in ActionHints:
// Spark shows "!" and a card slides out of the island to say what to do, with a button that does it.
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
        // Changed also covers an offer that went away because the other channel was chosen.
        ReleaseFeed.Changed+=()=>Dispatcher.BeginInvoke(EvaluateUpdateHint);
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
                SetActionHint("update",new("update:"+version,"refresh",Localization.Text("A new MayBi is out"),Localization.Format("Version {0}",version),Localization.Text("Open updates"),()=>ShowSettings("Updates"),20));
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
            SetActionHint("service",otherCopy?ServiceHint("service-copy",Localization.Text("It starts another copy of the app"),10):null);
        }
        catch(Exception error){Store.Log(error);}
    }
    private ActionHint ServiceHint(string id,string reason,int priority)=>new(id,"refresh",Localization.Text("Update MayBi service"),reason,Localization.Text("Update now"),()=>_=UpdateServiceFromHint(id),priority,true,
        Localization.Text("Updating the service"),Localization.Text("Answer in the Windows window"),Localization.Text("The service was not updated"));
    private async Task UpdateServiceFromHint(string id)
    {
        string? failure;
        try
        {
            var result=await NetworkCounterSetup.Request(false);
            failure=result.Success?null:Localization.Text(result.Status==NetworkCounterAccess.Cancelled?"Windows gave no permission":result.Status);
        }
        catch(Exception error){Store.Log(error);failure=error.Message;}
        if(failure!=null){ActionHints.Finish(id,failure);return;}
        // The hint goes away before its card stops saying "updating", so the question does not flash up again.
        await EvaluateServiceHint();await CheckLockServiceHint();
        ActionHints.Finish(id);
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
            SetActionHint("scene-engine",scenesNeedEngine?new("scene-engine","gamepad",Localization.Text("Scene engine not found"),Localization.Text("Scene wallpapers do not play without it"),Localization.Text("Open wallpapers"),()=>ShowSettings("Wallpapers"),15):null);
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
            SetActionHint("lock-service",needs&&Settings.WallpaperLockModFeed?ServiceHint("lock-service",Localization.Text("Needed for the wallpaper on the lock screen"),12):null);
        }
        catch(Exception error){Store.Log(error);}
        finally{lockHintChecking=false;}
    }
}
