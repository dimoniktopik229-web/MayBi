using System;
namespace MayBi;
public sealed partial class OverlayWindow
{
    private readonly PetMoveBurst petMoves=new();
    private readonly PetReactionPolicy petReactionPolicy=new();
    private readonly PetEventSampler petEventSampler=new();
    private readonly PetDeferredDownload petDownloadCue=new();
    private void InitializePetReactions(){app.PetReaction+=PetCueArrived;app.Updated+=PetClockTick;app.SettingsChanged+=PetSettingsChanged;PetSettingsChanged();PreviewMouseDown+=(_,_)=>InterruptPetReaction();PreviewKeyDown+=(_,_)=>InterruptPetReaction();}
    private void PetSettingsChanged(){closedAssistant.Character=peekAssistant.Character=app.Settings.PetCharacter;closedAssistant.ReduceMotion=peekAssistant.ReduceMotion=app.Settings.ReduceMotion;closedAssistant.ApplyPetSettings();peekAssistant.ApplyPetSettings();if(!app.Settings.PetLiveReactions||!app.Settings.PetRareReactions||app.Settings.PetReactionChance==0){petDownloadCue.Clear();InterruptPetReaction();}}
    internal void InterruptPetReaction(){closedAssistant.StopCountdownGesture();peekAssistant.StopCountdownGesture();powerCountdown?.StopDecorativeMotion();}
    private void PetCueArrived(PetCue cue)
    {
        if(!Dispatcher.CheckAccess()){Dispatcher.BeginInvoke(()=>PetCueArrived(cue));return;}
        if(cue==PetCue.Download){petDownloadCue.Queue(Environment.TickCount64);return;}
        TryPetCue(cue);
    }
    private bool TryPetCue(PetCue cue)
    {
        var orb=closedAssistant.IsVisible?closedAssistant:peekAssistant;
        if(cue==PetCue.Notification&&orb.DownloadSceneActive)return false;
        bool critical=observedPowerTimer?.Due is DateTimeOffset due&&(due-DateTimeOffset.UtcNow).TotalSeconds<=30;
        bool rare=PetReactionPolicy.Rare(cue),desktop=cue is PetCue.CpuPeak or PetCue.Download or PetCue.IdlePlay;
        bool allowed=IsVisible&&!userHidden&&!TuckRequested&&!dockEditing&&!critical&&(desktop?orb.CanPlayDesktopCue:rare?orb.CanPlayAmbientCue:orb.CanPlayCountdownScene);
        if(!petReactionPolicy.Accept(cue,Environment.TickCount64,app.Settings,allowed))return false;
        orb.PlayPetCue(cue);return true;
    }
    private void PetClockTick()
    {
        if(DiagnosticRun||(app.CurrentUpdate&RuntimeChange.Clock)==0)return;
        bool priority=observedPowerTimer?.Due is System.DateTimeOffset due&&(due-System.DateTimeOffset.UtcNow).TotalSeconds<=30;
        bool petVisible=IsVisible&&!userHidden&&!TuckRequested&&!dockEditing&&!expanded&&!peeking&&!noticeShowing&&!FeedbackVisible&&compact.Opacity>=.99&&closedAssistant.IsVisible&&closedAssistant.CanPlayDesktopCue;
        if(petDownloadCue.Take(Environment.TickCount64,petVisible,priority))TryPetCue(PetCue.Download);
        foreach(var cue in petEventSampler.SampleDesktopSignals(app.Usage.cpu,app.Settings.PetLiveReactions?PetIdleInput.Seconds():0))TryPetCue(cue);
        bool jailPlayed=false;foreach(var cue in petEventSampler.Sample(DateTime.Now,app.Media.Title,app.Media.Available&&app.Media.Playing,app.Settings.PetLiveReactions&&Motion.Enabled?PetIdleInput.Seconds():0))
        {
            if(cue==PetCue.Jail){jailPlayed=TryPetCue(cue);continue;}if(cue==PetCue.Minute&&jailPlayed)continue;
            if(cue is PetCue.Wake or PetCue.Stretch)InterruptPetReaction();
            // A long wake can stretch instead of immediately overwriting that
            // gesture with a second wake cue. Failed rarity still gets a wake.
            if(cue==PetCue.Stretch){if(!TryPetCue(cue))TryPetCue(PetCue.Wake);}
            else TryPetCue(cue);
        }
    }

    private void CleanupPetReactions(){petDownloadCue.Clear();app.PetReaction-=PetCueArrived;app.Updated-=PetClockTick;app.SettingsChanged-=PetSettingsChanged;}
}
