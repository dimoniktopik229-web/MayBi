using System;
namespace MayBi;
public sealed partial class OverlayWindow
{
    private readonly PetMoveBurst petMoves=new();
    private readonly PetReactionPolicy petReactionPolicy=new();
    private readonly PetEventSampler petEventSampler=new();
    private readonly PetDeferredDownload petDownloadCue=new();
    private PetCue? pendingSparkTimerCue;
    private long pendingSparkTimerUntil;
    private void InitializePetReactions(){InitializeSparkScreen();app.PetReaction+=PetCueArrived;app.Updated+=PetClockTick;app.SettingsChanged+=PetSettingsChanged;PetSettingsChanged();PreviewMouseDown+=(_,_)=>InterruptPetReaction();PreviewKeyDown+=(_,_)=>InterruptPetReaction();}
    internal void RefreshPetSleep()=>closedAssistant.Asleep=peekAssistant.Asleep=PetSleepPolicy.Asleep(app.Settings,DateTime.Now);
    private void PetSettingsChanged(){RefreshPetSleep();RefreshSparkScreen();closedAssistant.Character=peekAssistant.Character=app.Settings.PetCharacter;closedAssistant.ReduceMotion=peekAssistant.ReduceMotion=app.Settings.ReduceMotion;closedAssistant.ApplyPetSettings();peekAssistant.ApplyPetSettings();if(!app.Settings.PetLiveReactions||!app.Settings.PetRareReactions||app.Settings.PetReactionChance==0){petDownloadCue.Clear();InterruptPetReaction();}}
    internal void InterruptPetReaction(){StopIslandSparkWalk();closedAssistant.StopCountdownGesture();peekAssistant.StopCountdownGesture();powerCountdown?.StopDecorativeMotion();}
    private void PetCueArrived(PetCue cue)
    {
        if(!Dispatcher.CheckAccess()){Dispatcher.BeginInvoke(()=>PetCueArrived(cue));return;}
        if(cue==PetCue.Download){petDownloadCue.Queue(Environment.TickCount64);return;}
        bool timer=cue is PetCue.TimerStart or PetCue.TimerPause or PetCue.TimerResume or PetCue.TimerCancel or PetCue.TimerFinished;
        if(timer||cue is PetCue.Notification or PetCue.Menu or PetCue.Search or PetCue.AppLaunch)StopIslandSparkWalk();
        if(timer&&app.Settings.PetCharacter=="Spark")
        {
            pendingSparkTimerCue=null;
            if(!TryPetCue(cue)&&IsVisible&&!userHidden&&app.Settings.PetLiveReactions&&Motion.Enabled&&!app.WindowsSessionLocked)
            {
                // The pet can be hidden inside an open timer panel. Give the
                // latest action a brief chance to play when the face reappears.
                pendingSparkTimerCue=cue;pendingSparkTimerUntil=Environment.TickCount64+5000;
            }
            return;
        }
        TryPetCue(cue);
    }
    private bool TryPetCue(PetCue cue)
    {
        if (app.WindowsSessionLocked) return false;
        var orb=closedAssistant.IsVisible?closedAssistant:peekAssistant;
        if(cue==PetCue.Notification&&(orb.DownloadSceneActive||orb.TimerFinishSceneActive))return false;
        bool critical=observedPowerTimer?.Due is DateTimeOffset due&&(due-DateTimeOffset.UtcNow).TotalSeconds<=30;
        bool rare=PetReactionPolicy.Rare(cue),desktop=cue is PetCue.CpuPeak or PetCue.Download or PetCue.IdlePlay;
        bool window=cue is PetCue.WindowFocus or PetCue.WindowMaximized or PetCue.WindowRestored;
        bool allowed=(cue!=PetCue.IslandWalk||CanPlayIslandSparkWalk)&&IsVisible&&!userHidden&&!TuckRequested&&!dockEditing&&!critical&&(!window||observedPowerTimer?.Due==null)&&(desktop?orb.CanPlayDesktopCue:rare||window?orb.CanPlayAmbientCue:orb.CanPlayCountdownScene);
        if(!petReactionPolicy.Accept(cue,Environment.TickCount64,app.Settings,allowed))return false;
        if(cue==PetCue.IslandWalk)return TryPlayIslandSparkWalk();
        orb.PlayPetCue(cue);return true;
    }
    private void PetClockTick()
    {
        if(DiagnosticRun||(app.CurrentUpdate&RuntimeChange.Clock)==0)return;
        RefreshSparkScreen();
        if(pendingSparkTimerCue is PetCue pending &&
            (Environment.TickCount64>=pendingSparkTimerUntil||app.Settings.PetCharacter!="Spark"||!app.Settings.PetLiveReactions||!IsVisible||TryPetCue(pending)))
            pendingSparkTimerCue=null;
        bool priority=observedPowerTimer?.Due is System.DateTimeOffset due&&(due-System.DateTimeOffset.UtcNow).TotalSeconds<=30;
        bool petVisible=IsVisible&&!userHidden&&!TuckRequested&&!dockEditing&&!expanded&&!peeking&&!noticeShowing&&!FeedbackVisible&&compact.Opacity>=.99&&closedAssistant.IsVisible&&closedAssistant.CanPlayDesktopCue;
        if(petDownloadCue.Take(Environment.TickCount64,petVisible,priority))TryPetCue(PetCue.Download);
        foreach(var cue in petEventSampler.SampleDesktopSignals(app.Usage.cpu,app.Settings.PetLiveReactions?PetIdleInput.Seconds():0))TryPetCue(cue==PetCue.IdlePlay&&app.Settings.PetCharacter=="Spark"?PetCue.IslandWalk:cue);
        bool jailPlayed=false;foreach(var cue in petEventSampler.Sample(DateTime.Now,app.Media.Title,app.Media.Available&&app.Media.Playing&&app.Media.Title.Length>0,app.Settings.PetLiveReactions&&Motion.Enabled?PetIdleInput.Seconds():0))
        {
            if(cue==PetCue.Jail){jailPlayed=TryPetCue(cue);continue;}if(cue==PetCue.Minute&&jailPlayed)continue;
            if(cue is PetCue.Wake or PetCue.Stretch)InterruptPetReaction();
            // A long wake can stretch instead of immediately overwriting that
            // gesture with a second wake cue. Failed rarity still gets a wake.
            if(cue==PetCue.Stretch){if(!TryPetCue(cue))TryPetCue(PetCue.Wake);}
            else TryPetCue(cue);
        }
    }

    private void CleanupPetReactions(){CleanupSparkScreen();StopIslandSparkWalk();petDownloadCue.Clear();app.PetReaction-=PetCueArrived;app.Updated-=PetClockTick;app.SettingsChanged-=PetSettingsChanged;}
}
