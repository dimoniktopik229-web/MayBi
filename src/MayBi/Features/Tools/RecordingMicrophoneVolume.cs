using System;
using System.Threading.Tasks;
using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace MayBi;

// Keeps a voice even: turns it down at once when it gets loud, brings a quiet voice up slowly,
// and leaves the volume alone while nobody speaks so that noise is not raised.
internal sealed class MicrophoneGain
{
    internal const float Target=.5f,Silence=.02f,Minimum=.3f,Maximum=2f;
    private float voice;
    internal float Value {get;private set;}=1;
    internal float Next(float peak)
    {
        if(!float.IsFinite(peak)||peak<Silence)return Value;
        voice=peak>voice?peak:voice+(peak-voice)*.08f;
        float wanted=Math.Clamp(Target/voice,Minimum,Maximum);
        return Value=wanted<Value?wanted:Value+(wanted-Value)*.15f;
    }
}

// Listens to a microphone only to know how loud it is. Samples are measured and erased, never kept.
internal sealed class MicrophoneListener : IDisposable
{
    private readonly Action<float> level;
    private readonly Action<Exception> failed;
    private readonly object gate=new();
    private MMDevice? device;
    private WasapiCapture? capture;
    private bool disposed;

    // The level arrives on a background thread, about ten times a second.
    internal MicrophoneListener(string endpoint,Action<float> level,Action<Exception> failed)
    {
        this.level=level;this.failed=failed;
        Task.Run(()=>Start(endpoint));
    }
    private void Start(string endpoint)
    {
        try
        {
            using var enumerator=new MMDeviceEnumerator();
            lock(gate)
            {
                if(disposed)return;
                device=endpoint.Length==0?enumerator.GetDefaultAudioEndpoint(DataFlow.Capture,Role.Multimedia):enumerator.GetDevice(endpoint);
                capture=new WasapiCapture(device);
                capture.DataAvailable+=Receive;capture.RecordingStopped+=Stopped;
                capture.StartRecording();
            }
        }
        catch(Exception error){Release();failed(error);}
    }
    private void Receive(object? sender,WaveInEventArgs args)
    {
        var samples=args.Buffer.AsSpan(0,args.BytesRecorded);
        try{if(!disposed&&sender is WasapiCapture source)level(MicrophoneProbeLevel.Read(samples,source.WaveFormat).Peak);}
        // A callback must never throw into the audio thread; an unknown format simply shows no level.
        catch(Exception error) when(error is NotSupportedException or InvalidOperationException){}
        finally{samples.Clear();}
    }
    private void Stopped(object? sender,StoppedEventArgs args){if(!disposed&&args.Exception is {} error)failed(error);}
    private void Release()
    {
        WasapiCapture? old;MMDevice? source;
        lock(gate){old=capture;source=device;capture=null;device=null;}
        if(old!=null){old.DataAvailable-=Receive;old.RecordingStopped-=Stopped;try{old.Dispose();}catch(Exception){/* The device may already be unplugged. */}}
        source?.Dispose();
    }
    public void Dispose()
    {
        if(disposed)return;
        disposed=true;
        // Stopping waits for the audio thread, so it never happens on the caller's thread.
        Task.Run(Release);
    }
}
