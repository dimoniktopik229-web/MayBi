using System;
using System.Windows.Threading;
using Microsoft.Win32;

namespace MayBi;

// Startup can precede a usable desktop compositor. Retry failed native creation
// for a finite interval; successful and policy-blocked materials have no timer.
internal sealed class NativeBackdropRecovery:IDisposable
{
    private static readonly int[] delays={500,1000,2000,4000,8000,15000};
    private readonly Dispatcher dispatcher;
    private readonly Action refresh;
    private readonly DispatcherTimer timer;
    private bool disposed,queued;
    private int attempts;
    private long scheduledAt;
    internal bool Pending=>timer.IsEnabled;
    internal int Attempts=>attempts;
    internal int TimerTickCount {get;private set;}
    internal long LastTimerDelayMilliseconds {get;private set;}
    internal static int Delay(int attempt)=>attempt>=0&&attempt<delays.Length?delays[attempt]:0;
    internal NativeBackdropRecovery(Dispatcher dispatcher,Action refresh)
    {
        this.dispatcher=dispatcher;this.refresh=refresh;
        // A finite recovery attempt must not wait for UI idle: startup layout
        // and rendering can otherwise starve a Background-priority timer.
        timer=new DispatcherTimer(DispatcherPriority.Normal,dispatcher);
        timer.Tick+=Retry;
        SystemEvents.UserPreferenceChanged+=PreferencesChanged;
        SystemEvents.PowerModeChanged+=PowerChanged;
        SystemEvents.SessionSwitch+=SessionChanged;
    }
    internal void Failed()
    {
        if(disposed||timer.IsEnabled)return;
        int delay=Delay(attempts);if(delay==0)return;
        attempts++;scheduledAt=Environment.TickCount64;timer.Interval=TimeSpan.FromMilliseconds(delay);timer.Start();
    }
    internal void Complete(){timer.Stop();attempts=0;}
    internal void Invalidate()
    {
        if(disposed||dispatcher.HasShutdownStarted)return;
        if(!dispatcher.CheckAccess()){dispatcher.BeginInvoke(Invalidate);return;}
        if(queued)return;queued=true;Complete();
        dispatcher.BeginInvoke(DispatcherPriority.Loaded,()=>{queued=false;if(!disposed)refresh();});
    }
    private void Retry(object? sender,EventArgs args)
    {
        timer.Stop();
        if(ReferenceEquals(sender,timer)&&MayFinderGlass.Measure){TimerTickCount++;LastTimerDelayMilliseconds=Environment.TickCount64-scheduledAt;}
        if(!disposed)refresh();
    }
    internal void RetryNowForDiagnostics()
    {
        if(!MayFinderGlass.Measure)throw new InvalidOperationException("Recovery clock injection requires isolated diagnostics.");
        if(timer.IsEnabled)Retry(this,EventArgs.Empty);
    }
    private void PreferencesChanged(object sender,UserPreferenceChangedEventArgs args)=>Invalidate();
    private void PowerChanged(object sender,PowerModeChangedEventArgs args)=>Invalidate();
    private void SessionChanged(object sender,SessionSwitchEventArgs args)=>Invalidate();
    public void Dispose()
    {
        if(disposed)return;disposed=true;timer.Stop();timer.Tick-=Retry;
        SystemEvents.UserPreferenceChanged-=PreferencesChanged;
        SystemEvents.PowerModeChanged-=PowerChanged;
        SystemEvents.SessionSwitch-=SessionChanged;
    }
}
