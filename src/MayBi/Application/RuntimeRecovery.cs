using System;
using System.Linq;
using System.Net.NetworkInformation;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;
using Microsoft.Win32;

namespace MayBi;

public sealed partial class App
{
    [Flags] private enum RecoveryChange { None=0, Suspend=1, Session=2, Offline=4, Audio=8, Resume=16, Online=32, Display=64 }
    private readonly object recoveryGate=new();
    private RecoveryChange pendingRecovery;
    private bool recoverySubscribed,recoveryQueued,recoveryDisposed,recoveryRefreshing,recoveryRefreshAgain;
    private CancellationTokenSource? recoveryLifetime;
    private WallpaperLockFrameRecovery? lockScreenFrame;
    private bool lockFrameRestorePending,lockFrameMigrationAttempted;
    internal WallpaperLockFrameRecovery LockScreenFrame => lockScreenFrame ??= new(Store.DirectoryPath);
    internal string RecoveryStatus {get;private set;}="Ready";
    internal bool WindowsSessionLocked => timerLockedSince.HasValue;

    private void InitializeRuntimeRecovery()
    {
        if(diagnosticMode || recoverySubscribed || recoveryDisposed)return;
        recoveryLifetime=new();recoverySubscribed=true;
        SystemEvents.PowerModeChanged+=RuntimePowerChanged;
        SystemEvents.SessionSwitch+=RuntimeSessionChanged;
        NetworkChange.NetworkAvailabilityChanged+=RuntimeNetworkChanged;
        Audio.EndpointsChanged+=RuntimeAudioChanged;
        PrivateDiagnostics.SetServiceState(DiagnosticService.Recovery,DiagnosticServiceState.Ready);
        _ = RestoreLockScreenFrameAsync();
    }
    private void RuntimePowerChanged(object sender,PowerModeChangedEventArgs e)
    {if(e.Mode==PowerModes.Suspend)QueueRecovery(RecoveryChange.Suspend);else if(e.Mode==PowerModes.Resume)QueueRecovery(RecoveryChange.Resume);}
    private void RuntimeSessionChanged(object sender,SessionSwitchEventArgs e)
    {
        if(e.Reason is SessionSwitchReason.SessionLock or SessionSwitchReason.SessionUnlock)
        {
            var observedAt=DateTimeOffset.UtcNow;
            bool locked=e.Reason==SessionSwitchReason.SessionLock;
            // The recovery bitmask also handles suspend, monitor and audio changes.
            // Keep the actual lock/unlock events ordered and independent of that coalescing.
            if(!Dispatcher.HasShutdownStarted)Dispatcher.BeginInvoke(DispatcherPriority.Send,new Action(()=>
            {
                if(!recoveryDisposed&&!quitting&&!diagnosticMode)
                {
                    RecoverRuntimeStep(()=>ObserveTimerSessionTransition(locked,observedAt));
                    RecoverRuntimeStep(()=>Productivity?.TickTemporaryClipboard(observedAt,locked));
                }
            }));
        }
        if(e.Reason is SessionSwitchReason.SessionLock or SessionSwitchReason.SessionLogoff or SessionSwitchReason.ConsoleDisconnect or SessionSwitchReason.RemoteDisconnect)QueueRecovery(RecoveryChange.Session);
        else if(e.Reason is SessionSwitchReason.SessionUnlock or SessionSwitchReason.SessionLogon or SessionSwitchReason.ConsoleConnect or SessionSwitchReason.RemoteConnect)QueueRecovery(RecoveryChange.Resume);
    }
    private void RuntimeNetworkChanged(object? sender,NetworkAvailabilityEventArgs e)=>QueueRecovery(e.IsAvailable?RecoveryChange.Online:RecoveryChange.Offline);
    private void RuntimeAudioChanged()=>QueueRecovery(RecoveryChange.Audio);
    // Reuse OverlayWindow's existing display subscription; never rewrite the saved monitor choice.
    internal void RuntimeDisplayChanged()=>QueueRecovery(RecoveryChange.Display);
    private void QueueRecovery(RecoveryChange change)
    {
        lock(recoveryGate)
        {
            if(!recoverySubscribed || recoveryDisposed || Dispatcher.HasShutdownStarted)return;
            pendingRecovery|=change;if(recoveryQueued)return;recoveryQueued=true;
        }
        try{Dispatcher.BeginInvoke(DispatcherPriority.Send,new Action(ApplyRuntimeRecovery));}
        catch(InvalidOperationException){lock(recoveryGate){recoveryQueued=false;pendingRecovery=RecoveryChange.None;}}
    }
    private void ApplyRuntimeRecovery()
    {
        RecoveryChange change;
        lock(recoveryGate){change=pendingRecovery;pendingRecovery=RecoveryChange.None;recoveryQueued=false;}
        if(recoveryDisposed || quitting || diagnosticMode)return;
        try
        {
            bool interrupted=(change & (RecoveryChange.Suspend|RecoveryChange.Session|RecoveryChange.Offline|RecoveryChange.Audio))!=0;
            if(interrupted || (change.HasFlag(RecoveryChange.Display) && Assistant.Desktop.Sharing))
            {
                string reason=change.HasFlag(RecoveryChange.Suspend)?"Windows is suspending":change.HasFlag(RecoveryChange.Session)?"Windows session changed":change.HasFlag(RecoveryChange.Offline)?"Network connection lost":change.HasFlag(RecoveryChange.Audio)?"Audio devices changed":"Display configuration changed";
                bool active=Assistant.VoiceConnected || Assistant.WakeArmed || Assistant.Busy || Assistant.Desktop.Sharing;
                // Also invalidate EndVoice's pending wake continuation while its session is already closing.
                Assistant.PreventRecoveryRestart();
                if(active)
                {
                    Assistant.StopForRecovery(reason);
                    RecoveryStatus=reason+". Start voice, resume wake listening or retry your request when ready.";
                    PrivateDiagnostics.Record(DiagnosticStage.Recovery,DiagnosticCode.Cancelled);
                    PrivateDiagnostics.SetServiceState(DiagnosticService.Recovery,DiagnosticServiceState.Degraded);
                    Notify(Localization.Text("Session paused"),RecoveryStatus);
                }
            }
            if((change & (RecoveryChange.Resume|RecoveryChange.Online|RecoveryChange.Audio|RecoveryChange.Display))!=0)
            {
                if(change.HasFlag(RecoveryChange.Resume))
                {
                    _ = RestoreLockScreenFrameAsync();
                    RecoverRuntimeStep(CheckCountdowns);RecoverRuntimeStep(Audio.Read);
                    RecoverRuntimeStep(()=>
                    {
                        var now=DateTimeOffset.UtcNow;Awake.Tick(now);
                        if(Awake.Active)Awake.Start(Awake.Until.HasValue?Awake.Until.Value-now:null,Awake.KeepDisplayOn,now);
                    });
                    RecoverRuntimeStep(()=>overlay?.RefreshRuntimeDisplay());HardwareMonitor.ResetSampling();
                }
                if((change & (RecoveryChange.Resume|RecoveryChange.Online))!=0 && !change.HasFlag(RecoveryChange.Offline) && !change.HasFlag(RecoveryChange.Suspend) && !change.HasFlag(RecoveryChange.Session))
                {Weather.Nudge(DateTimeOffset.UtcNow);_=RefreshRuntimeCaches();}
                PublishUpdate(RuntimeChange.All);
            }
        }
        catch(Exception){PrivateDiagnostics.Record(DiagnosticStage.Recovery,DiagnosticCode.UnknownFailure);PrivateDiagnostics.SetServiceState(DiagnosticService.Recovery,DiagnosticServiceState.Degraded);RecoveryStatus="Some devices are unavailable. Check Windows settings, then explicitly retry.";}
    }
    private async Task RestoreLockScreenFrameAsync()
    {
        if (diagnosticMode || lockFrameRestorePending || !Settings.WallpaperRestoreLockScreenFrame || recoveryLifetime == null) return;
        lockFrameRestorePending=true;
        var token=recoveryLifetime.Token;
        try
        {
            // Let Windows finish loading the user's personalization after login or wake.
            await Task.Delay(TimeSpan.FromSeconds(3),token);
            if (!quitting && !WindowsSessionLocked && Settings.WallpaperRestoreLockScreenFrame)
            {
                if(LockScreenFrame.HasSelection)await LockScreenFrame.RestoreAsync(token);
                else if(!lockFrameMigrationAttempted)
                {
                    lockFrameMigrationAttempted=true;
                    await InitializeSavedLockProfileAsync(token);
                }
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception error) when (error is System.IO.IOException or UnauthorizedAccessException or InvalidOperationException or TimeoutException or System.Runtime.InteropServices.COMException)
        { Store.Log(error); }
        finally { lockFrameRestorePending=false; }
    }
    private async Task InitializeSavedLockProfileAsync(CancellationToken token)
    {
        // Older releases appended the last Windows selection after setting it.
        // Reuse its saved controls exactly once when there is no frame cache.
        if(Wallpapers is not {} controller||Settings.WallpaperLockProfiles.LastOrDefault() is not {} profile)return;
        var item=Settings.WallpaperLibrary.FirstOrDefault(entry=>entry.Id==profile.EntryId);
        if(WallpaperLockScreen.Source(item) is not {} source)return;
        var monitor=controller.Monitors().FirstOrDefault(item=>item.Primary)??controller.Monitors().FirstOrDefault();
        int width=monitor?.Bounds.Width??1920,height=monitor?.Bounds.Height??1080;
        string executable=source.Kind==WallpaperLockScreenSourceKind.SceneFrame?controller.ResolveSceneHost():"";
        string assets=source.Kind==WallpaperLockScreenSourceKind.SceneFrame?controller.ResolveSceneAssets():"";
        byte[] png=await WallpaperLockScreen.PrepareAsync(source,profile.FramePosition/100,token,
            executable,assets,profile.Properties,width,height);
        var appearance=new LockScreenAppearance(profile.Placement,profile.Brightness,profile.Blur);
        png=await WallpaperLockScreen.ComposeAsync(png,appearance,width,height,token);
        if(!quitting&&!WindowsSessionLocked&&Settings.WallpaperRestoreLockScreenFrame&&
            ReferenceEquals(profile,Settings.WallpaperLockProfiles.LastOrDefault()))
            await LockScreenFrame.InitializeSelectionAsync(png,token);
    }
    private void RecoverRuntimeStep(Action recover)
    {
        try{recover();}
        catch(Exception){PrivateDiagnostics.Record(DiagnosticStage.Recovery,DiagnosticCode.UnknownFailure);PrivateDiagnostics.SetServiceState(DiagnosticService.Recovery,DiagnosticServiceState.Degraded);RecoveryStatus="Some devices are unavailable. Check Windows settings, then explicitly retry.";}
    }
    private async Task RefreshRuntimeCaches()
    {
        if(recoveryRefreshing){recoveryRefreshAgain=true;return;}
        recoveryRefreshing=true;
        try
        {
            do
            {
                recoveryRefreshAgain=false;
                var token=recoveryLifetime?.Token??new CancellationToken(true);
                token.ThrowIfCancellationRequested();
                if(!Media.DiagnosticFixture)await Media.Refresh();
                token.ThrowIfCancellationRequested();
                // Weather follows its own demand-aware schedule, including one delayed retry after recovery.
                if(!recoveryDisposed){PublishUpdate(RuntimeChange.All);PrivateDiagnostics.Record(DiagnosticStage.Recovery,DiagnosticCode.Completed);}
            }while(recoveryRefreshAgain && !recoveryDisposed);
        }
        catch(OperationCanceledException){}
        catch(Exception){if(!recoveryDisposed){PrivateDiagnostics.Record(DiagnosticStage.Recovery,DiagnosticCode.UnknownFailure);PrivateDiagnostics.SetServiceState(DiagnosticService.Recovery,DiagnosticServiceState.Degraded);}}
        finally{recoveryRefreshing=false;}
    }
    private void DisposeRuntimeRecovery()
    {
        lock(recoveryGate){recoveryDisposed=true;pendingRecovery=RecoveryChange.None;}
        if(recoverySubscribed)
        {
            SystemEvents.PowerModeChanged-=RuntimePowerChanged;SystemEvents.SessionSwitch-=RuntimeSessionChanged;
            NetworkChange.NetworkAvailabilityChanged-=RuntimeNetworkChanged;Audio.EndpointsChanged-=RuntimeAudioChanged;
            recoverySubscribed=false;
        }
        recoveryLifetime?.Cancel();recoveryLifetime?.Dispose();recoveryLifetime=null;
    }
}

internal sealed partial class AssistantRuntime
{
    internal void PreventRecoveryRestart()=>wakeVersion++;
    internal void StopForRecovery(string reason)
    {
        StopSession();
        Status=reason+" · microphones and screen sharing off. Start voice or retry when ready.";
        WakeStatus=reason+" · wake microphone off. Resume wake listening explicitly when ready.";
        Notify();
    }
}
