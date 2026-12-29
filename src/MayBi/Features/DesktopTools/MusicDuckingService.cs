using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NAudio.CoreAudioApi;

namespace MayBi;

internal interface IDuckingAudio
{
    MixerSnapshot Snapshot();
    double CapturePeak();
    string? Set(MixerTarget target,double volume);
}
internal sealed class CoreDuckingAudio:IDuckingAudio,IDisposable
{
    private readonly AudioMixer mixer=new();
    private MMDeviceEnumerator? enumerator;
    private MMDevice? capture;
    private long refreshed;
    public MixerSnapshot Snapshot()=>mixer.Snapshot();
    public string? Set(MixerTarget target,double volume)=>mixer.Set(target,volume,null);
    public double CapturePeak()
    {
        try
        {
            // Core Audio meters expose the current peak. No recorder, sample buffer,
            // transcription or microphone data persistence is created.
            if(capture==null||Environment.TickCount64-refreshed>3000)
            {capture?.Dispose();capture=null;enumerator??=new();capture=enumerator.GetDefaultAudioEndpoint(DataFlow.Capture,Role.Communications);refreshed=Environment.TickCount64;}
            return capture.State==DeviceState.Active?capture.AudioMeterInformation.MasterPeakValue:0;
        }
        catch{capture?.Dispose();capture=null;return 0;}
    }
    public void Dispose(){capture?.Dispose();enumerator?.Dispose();}
}

internal sealed class DuckingPolicy
{
    internal sealed class State(double volume)
    {
        internal double Base=volume,Last=volume,Factor=1;internal double? ManualTarget;
        // What the last failed write asked for: Windows may have taken it all the same.
        internal (double Volume,double Factor)? Sent;
        // Passes in a row in which the session could not be read or written.
        internal int Misses;
    }
    // A session is remembered through this many failed passes (30 seconds of listening), then it is given up.
    internal const int MissLimit=300;
    private readonly Dictionary<MixerTarget,State> states=[];
    private long lastVoice=long.MinValue;
    internal int HeldSessions=>states.Count;
    // Listing every program that plays sound is the costly part. In silence, with nothing turned down, it is not needed.
    internal bool NeedsSessions(double peak,long now)=>Speech(peak)||HeldSessions>0||Recent(now);
    private static bool Speech(double peak)=>peak>=.015;
    private bool Recent(long now)=>lastVoice!=long.MinValue&&now-lastVoice<800;
    internal static string AppKey(MixerItem app)=>app.ProcessPath??("name:"+app.Name);
    internal void Step(MixerSnapshot snapshot,double peak,long now,IReadOnlyCollection<string> selected,double duck,int transitionMs,int elapsedMs,Func<MixerTarget,double,string?> write)
    {
        if(Speech(peak))lastVoice=now;
        bool voice=Recent(now);
        var present=snapshot.Apps.DistinctBy(a=>a.Target).ToDictionary(a=>a.Target,a=>a);
        foreach(var item in snapshot.Apps.DistinctBy(a=>a.Target))
        {
            bool chosen=selected.Contains(AppKey(item),StringComparer.OrdinalIgnoreCase);
            if(!chosen&&!states.ContainsKey(item.Target))continue;
            if(!states.TryGetValue(item.Target,out var state))states[item.Target]=state=new(item.Volume);
            Accept(state,item.Volume);
            if(!voice)state.ManualTarget=null;
            // The slider is an absolute session-volume ceiling. Music already
            // below it stays at its original level. A manual mixer adjustment
            // during this speech burst becomes its temporary target and rebases
            // restoration proportionally, instead of fighting the user's edit.
            double target=chosen&&voice&&state.Base>0?Math.Clamp((state.ManualTarget??duck)/state.Base,0,1):1;
            double move=Math.Clamp((double)elapsedMs/Math.Max(100,transitionMs),0,1);
            double before=state.Factor;
            state.Factor+=Math.Clamp(target-state.Factor,-move,move);
            double desired=Math.Clamp(state.Base*state.Factor,0,1);
            if(Math.Abs(desired-item.Volume)>.001)
            {
                if(write(item.Target,desired)==null)state.Last=desired;
                else{state.Sent=(desired,state.Factor);state.Factor=before;state.Last=item.Volume;Miss(item.Target,state);continue;}
            }
            else state.Last=item.Volume;
            state.Misses=0;
            if(target==1&&state.Factor>=.999&&state.ManualTarget==null)states.Remove(item.Target);
        }
        foreach(var key in states.Keys.Where(k=>!present.ContainsKey(k)).ToArray())Absent(snapshot,key);
    }
    // A user or another mixer changed this session between our writes. Rebase proportionally instead of
    // overwriting their adjustment. A change made while the session was out of reach is their final level.
    private static void Accept(State state,double volume)
    {
        if(state.Sent is {} sent)
        {
            state.Sent=null;
            if(Math.Abs(volume-state.Last)>.018&&Math.Abs(volume-sent.Volume)<=.018)(state.Last,state.Factor)=sent;
        }
        if(Math.Abs(volume-state.Last)<=.018)return;
        if(state.Misses>0){state.Base=volume;state.Factor=1;}
        else state.Base=state.Factor>.04?Math.Clamp(volume/state.Factor,0,1):volume;
        state.ManualTarget=volume;
    }
    private void Miss(MixerTarget target,State state){if(++state.Misses>MissLimit)states.Remove(target);}
    // Only a complete list proves that a session has ended.
    private void Absent(MixerSnapshot snapshot,MixerTarget target){if(snapshot.Errors.Count==0)states.Remove(target);else Miss(target,states[target]);}
    // False while a session could not be put back: its level stays remembered for the next try.
    internal bool Restore(MixerSnapshot snapshot,Func<MixerTarget,double,string?> write)
    {
        lastVoice=long.MinValue;
        foreach(var (target,state) in states.ToArray())
        {
            if(snapshot.Apps.FirstOrDefault(a=>a.Target==target) is not {} item){Absent(snapshot,target);continue;}
            Accept(state,item.Volume);
            if(Math.Abs(state.Base-item.Volume)<=.001||write(target,state.Base)==null)states.Remove(target);
            else{state.Sent=(state.Base,1);Miss(target,state);}
        }
        return states.Count==0;
    }
}

internal sealed class MusicDuckingService:IDisposable
{
    private CancellationTokenSource? cancel;
    private Task? worker;
    // Outlives the workers, which run one after another: a level that one could not put back passes to the next.
    private readonly DuckingPolicy policy=new();
    private string signature="";
    private bool disposed;
    internal string Status {get;private set;}="Microphone ducking is off";
    internal event Action? Changed;
    internal void Configure(Settings settings)
    {
        if(disposed)return;
        string next=settings.MusicDuckingEnabled+"|"+settings.MusicDuckingPercent+"|"+settings.MusicDuckingTransitionMs+"|"+string.Join(";",settings.MusicDuckingApps);
        if(next==signature)return;signature=next;cancel?.Cancel();var previous=worker;var previousCancel=cancel;
        cancel=new();var token=cancel.Token;
        bool enabled=settings.MusicDuckingEnabled&&settings.MusicDuckingApps.Count>0;int percent=Math.Clamp(settings.MusicDuckingPercent,0,100),transition=Math.Clamp(settings.MusicDuckingTransitionMs,100,3000);string[] apps=settings.MusicDuckingApps.ToArray();
        worker=Task.Run(async()=>
        {
            if(previous!=null)try{await previous;}catch{}previousCancel?.Dispose();
            if(token.IsCancellationRequested)return;
            Status=enabled?"Listening for microphone activity":"Microphone ducking is off";Changed?.Invoke();
            if(!enabled&&policy.HeldSessions==0)return;
            using var audio=new CoreDuckingAudio();long last=Environment.TickCount64;bool busy=false;
            try
            {
                if(!enabled){while(!policy.Restore(audio.Snapshot(),audio.Set))await Task.Delay(500,token);return;}
                while(!token.IsCancellationRequested)
                {
                    try
                    {
                        long now=Environment.TickCount64;double peak=audio.CapturePeak();busy=policy.NeedsSessions(peak,now);
                        if(busy)policy.Step(audio.Snapshot(),peak,now,apps,percent/100d,transition,(int)Math.Clamp(now-last,1,300),audio.Set);
                        last=now;
                        string status=peak>=.015?"Microphone active · selected music is quieter":"Listening for microphone activity";
                        if(Status!=status){Status=status;Changed?.Invoke();}
                    }
                    catch(Exception ex) when(ex is not OperationCanceledException)
                    {
                        // A transient audio failure must not end the worker; report once, back off, retry.
                        bool first=Status!="Audio device unavailable";
                        if(first){try{PrivateDiagnostics.Record(DiagnosticStage.Application,PrivateDiagnostics.Classify(ex));}catch{}Status="Audio device unavailable";Changed?.Invoke();}
                        await Task.Delay(2000,token);last=Environment.TickCount64;continue;
                    }
                    await Task.Delay(busy?100:200,token);
                }
            }
            catch(OperationCanceledException){}
            catch{Status="Audio device unavailable";Changed?.Invoke();}
            finally{try{for(int i=0;i<8&&policy.HeldSessions>0&&!policy.Restore(audio.Snapshot(),audio.Set);i++)await Task.Delay(150);}catch{}}
        });
    }
    public void Dispose()
    {if(disposed)return;disposed=true;cancel?.Cancel();try{worker?.Wait(TimeSpan.FromSeconds(2));}catch{}cancel?.Dispose();}
}
