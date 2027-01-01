using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;

namespace MayBi;

internal sealed class FramePacer
{
    private double next=-1,last=-1;private int previousCap;
    public bool Accept(TimeSpan time,int cap)
    {
        double now=time.TotalSeconds,interval=1d/Math.Clamp(cap,15,360);
        // WPF can publish duplicate timestamps and restart its render clock
        // (e.g. following display composition recovery). Do not pace against
        // a deadline from before the restart.
        if(now==last)return false;
        bool restarted=now<last;last=now;
        if(next<0 || restarted || previousCap!=cap || now>next+1){previousCap=cap;next=now+interval;return true;}
        if(now+.0007<next)return false;
        do{next+=interval;}while(next<=now+.0007);return true;
    }
    public void Reset(){next=last=-1;}
}
internal static class FrameTelemetry
{
    private static readonly Queue<double> samples=new();private static TimeSpan? last;
    private static long revision,statusRevision=-1;
    private static int statusCap;
    private static string cachedStatus="";
    internal static Action<double>? Observe;
    internal static void Sample(TimeSpan time){if(last.HasValue){double ms=(time-last.Value).TotalMilliseconds;if(ms>0 && ms<250){Observe?.Invoke(ms);samples.Enqueue(ms);while(samples.Count>240)samples.Dequeue();revision++;}}last=time;}
    internal static string Status
    {
        get
        {
            if(samples.Count<2)return "Waiting for animation activity…";
            int cap=Motion.FrameLimit;
            if(statusRevision==revision && statusCap==cap)return cachedStatus;
            var s=samples.OrderBy(x=>x).ToArray();double mean=s.Average(),p95=s[Math.Min(s.Length-1,(int)(s.Length*.95))];int late=s.Count(x=>x>1000d/cap*1.8);
            cachedStatus=$"{1000/mean:0} updates/s · p95 {p95:0.0} ms\n{late}/{s.Length} late intervals · cap {cap} FPS\nMeasured WPF render callbacks, not GPU presentation.";
            statusRevision=revision;statusCap=cap;return cachedStatus;
        }
    }
}
public sealed partial class OverlayWindow
{
    private uint refreshHz=60;
    private readonly FramePacer livePacer=new();
    internal bool NeedsAdaptiveCpuSample=>IsVisible && !IsTucked && app.Settings.Performance=="Auto" && (liveRendering || motion.Active);
    private void ConfigurePerformance()
    {
        if(refreshHz<2)refreshHz=60;
        bool battery=SystemInformation.PowerStatus.PowerLineStatus==PowerLineStatus.Offline;
        Motion.FrameLimit=FrameLimitFor(app.Settings.Performance,(int)refreshHz,expanded || peeking || motion.Active,battery,app.Usage.cpu);
        Motion.ActionFrameLimit=FrameLimitFor(app.Settings.Performance,(int)refreshHz,true,battery,app.Usage.cpu);
    }
    internal static int FrameLimitFor(string profile,int hz,bool interactive,bool battery,double cpu)
    {
        hz=Math.Clamp(hz,30,240);
        return profile switch{"Hemat"=>Math.Min(hz,interactive?60:30),"Maksimal"=>hz,_=>Math.Min(hz,battery || cpu>85?60:interactive?hz:60)};
    }
}
