using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows.Threading;

namespace MayBi;

// Explicit normal-run measurement. Observe existing demand only: no audio request,
// playback action, raw samples, media title, executable or application identifier.
internal static class WaveMeterReport
{
    internal static void Start(App app,OverlayWindow island,bool diagnostics,string[] args)
    {
        int at=Array.IndexOf(args,"--wave-meter-report");
        if(diagnostics || at<0 || at+1>=args.Length)return;
        string path;
        try{path=Path.GetFullPath(args[at+1]);}catch{return;}
        var rows=new List<object>();var clock=System.Diagnostics.Stopwatch.StartNew();
        int previousFrames=island.LiveFrames;long previousMeter=app.Audio.DiagnosticMeterReads,previousSpectrum=app.Audio.DiagnosticSpectrumSamples,previousTransforms=app.Audio.SpectrumTransformSequence,previousMs=0;
        var timer=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(100)};
        EventHandler? tick=null;
        void Finish()
        {
            timer.Stop();timer.Tick-=tick;
            var payload=new{utc=DateTimeOffset.UtcNow,durationMs=clock.ElapsedMilliseconds,process=Environment.ProcessId,rows};
            _=System.Threading.Tasks.Task.Run(()=>
            {try{Directory.CreateDirectory(Path.GetDirectoryName(path)!);File.WriteAllText(path,JsonSerializer.Serialize(payload,new JsonSerializerOptions{WriteIndented=true}));}catch{}});
        }
        tick=(_,_)=>
        {
            var audio=app.Audio;var bands=audio.MediaSpectrum;
            long ms=clock.ElapsedMilliseconds,transforms=audio.SpectrumTransformSequence;
            rows.Add(new{ms,intervalMs=ms-previousMs,playing=app.Media.Playing,live=app.Settings.LiveActivity,reduced=app.Settings.ReduceMotion,
                sensitivity=app.Settings.WaveformSensitivity,mediaWidget=island.WaveMediaEnabled,spectrumEnabled=audio.SpectrumEnabled,
                motion=Motion.Enabled,visible=island.IsVisible,tucked=island.IsTucked,closed=island.WaveClosedVisible,demand=island.WaveAudioDemand,
                work=island.WaveHasLiveWork,
                rendering=island.DisplaySynchronized,frames=island.LiveFrames,meterReads=audio.DiagnosticMeterReads,spectrumReads=audio.DiagnosticSpectrumSamples,
                framesDelta=island.LiveFrames-previousFrames,meterDelta=audio.DiagnosticMeterReads-previousMeter,spectrumDelta=audio.DiagnosticSpectrumSamples-previousSpectrum,
                transformsDelta=transforms>=previousTransforms?transforms-previousTransforms:0,transformReset=transforms<previousTransforms,
                sessions=audio.MediaMeterSessions,audible=audio.MediaAudibleSessions,muted=audio.MediaMeterMuted,defaultOutputFallback=audio.MediaMeterFallback,spectrumStatus=audio.SpectrumStatus,captures=audio.SpectrumCaptureCount,transforms,
                peak=audio.CurrentMediaPeak,bandsReady=bands!=null,bandMaximum=bands?.Max()??0,bandMean=bands?.Average()??0,
                barMaximum=island.WaveMaximumHeight});
            previousMs=ms;previousFrames=island.LiveFrames;previousMeter=audio.DiagnosticMeterReads;previousSpectrum=audio.DiagnosticSpectrumSamples;previousTransforms=transforms;
            if(clock.ElapsedMilliseconds>=10000 || rows.Count>=100)Finish();
        };
        timer.Tick+=tick;timer.Start();
    }
}
