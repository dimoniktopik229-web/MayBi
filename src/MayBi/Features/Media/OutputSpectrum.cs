using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Threading;
using NAudio.CoreAudioApi;
using NAudio.Dsp;
using NAudio.Wave;

namespace MayBi;

// Real log-spaced FFT bands. Only output samples are inspected, in memory.
internal sealed class SpectrumTransform
{
    private const int Size=4096;
    // Bands retain measured dB headroom. The compact renderer applies sensitivity
    // in dB before the perceptual curve, rather than squeezing all bars upward.
    internal const double FloorDb=-66,RangeDb=63;
    private readonly float[][] ring;
    private readonly int[] nonzero;
    private readonly int channels;
    private readonly Complex[] fft=new Complex[Size];
    private static readonly float[] window=Enumerable.Range(0,Size).Select(i=>(float)(.5-.5*Math.Cos(2*Math.PI*i/(Size-1)))).ToArray();
    private readonly int[] firstBin=new int[25],lastBin=new int[25];
    private readonly int stride;
    private readonly bool referenceProcessSilence;
    private int cursor,filled,since;
    internal readonly float[] Bands=new float[25];
    internal long Sequence {get;private set;}
    internal long TransformPasses {get;private set;}
    internal SpectrumTransform(int rate,int channels=1,bool referenceProcessSilence=false)
    {
        this.channels=Math.Clamp(channels,1,32);ring=Enumerable.Range(0,this.channels).Select(_=>new float[Size]).ToArray();
        nonzero=new int[this.channels];stride=(int)Math.Ceiling(rate/60d);this.referenceProcessSilence=referenceProcessSilence;
        for(int band=0;band<25;band++)
        {
            double low=40*Math.Pow(400,band/25d),high=40*Math.Pow(400,(band+1)/25d);
            firstBin[band]=Math.Clamp((int)Math.Floor(low*Size/rate),1,Size/2-1);
            lastBin[band]=Math.Clamp((int)Math.Ceiling(high*Size/rate),firstBin[band]+1,Size/2);
        }
    }
    internal void Add(float sample){Span<float> frame=stackalloc float[1];frame[0]=sample;AddFrame(frame);}
    internal void AddFrame(ReadOnlySpan<float> samples)
    {
        for(int c=0;c<channels;c++)
        {
            float sample=c<samples.Length?samples[c]:0;sample=float.IsFinite(sample)?Math.Clamp(sample,-1,1):0;
            var channel=ring[c];float previous=channel[cursor];
            if((previous==0)!=(sample==0))nonzero[c]+=sample==0?-1:1;
            channel[cursor]=sample;
        }
        cursor=(cursor+1)&(Size-1);filled=Math.Min(Size,filled+1);since++;
        if(filled<Size || since<stride)return;since=0;
        Span<double> power=stackalloc double[25];power.Clear();
        for(int c=0;c<channels;c++)
        {
            // An entirely zero channel has exactly zero spectral energy.
            // Keep the original channel-count normalization and sample cadence.
            if(!referenceProcessSilence && nonzero[c]==0)continue;
            var channel=ring[c];int first=Size-cursor;
            for(int i=0;i<first;i++){fft[i].X=channel[cursor+i]*window[i];fft[i].Y=0;}
            for(int i=first;i<Size;i++){fft[i].X=channel[i-first]*window[i];fft[i].Y=0;}
            FastFourierTransform.FFT(true,12,fft);
            TransformPasses++;
            for(int band=0;band<25;band++)
                for(int i=firstBin[band];i<lastBin[band];i++)power[band]+=(fft[i].X*fft[i].X+fft[i].Y*fft[i].Y)/channels;
        }
        for(int band=0;band<25;band++)
        {
            double db=10*Math.Log10(Math.Max(1e-18,power[band]));
            Bands[band]=(float)Math.Clamp((db-FloorDb)/RangeDb,0,1);
        }
        Sequence++;
    }
}

// One shared capture per matching output, regardless of visible consumer count.
// Demand expires after the last waveform stops reading, including hidden windows.
internal sealed class OutputSpectrum : IDisposable
{
    internal static bool HasDueOutput(IEnumerable<string> outputs,IReadOnlyDictionary<string,(int Failures,long Retry)> backoff,long now)
    {
        int count=0;
        foreach(string id in outputs)
        {
            if(++count>4)break;
            if(!backoff.TryGetValue(id,out var wait)||now>=wait.Retry)return true;
        }
        return false;
    }
    // The UI reads only the last completely processed FFT. The capture thread
    // publishes a fixed-size snapshot instead of holding the UI lock through
    // conversion and multi-channel FFT processing.
    internal sealed class PublishedBands
    {
        private readonly object sync=new();
        private readonly float[] bands=new float[25];
        private long sequence,updated;
        internal long Sequence{get{lock(sync)return sequence;}}
        internal long Updated{get{lock(sync)return updated;}}
        internal void Publish(SpectrumTransform transform,long now)
        {
            long next=transform.Sequence;if(next==0)return;
            lock(sync){if(next!=sequence){transform.Bands.CopyTo(bands,0);sequence=next;}updated=now;}
        }
        internal bool Merge(float[] target,long now)
        {
            lock(sync){if(sequence==0 || now-updated>200)return false;for(int i=0;i<25;i++)target[i]=Math.Max(target[i],bands[i]);return true;}
        }
    }
    private sealed class Stream : IDisposable
    {
        private readonly MMDevice device;
        private readonly WasapiLoopbackCapture capture;
        private readonly SpectrumTransform transform;
        private readonly object captureSync=new();
        private readonly PublishedBands published=new();
        private readonly int bytes,channels;
        private readonly bool floating;
        private long lastReceive;
        private readonly long created=Environment.TickCount64;
        internal Exception? Failure {get;private set;}
        internal long Sequence=>published.Sequence;
        internal Stream(string id)
        {
            // Shared-mode loopback of the endpoint's own mix format; no exclusive access is requested.
            using var enumerator=new MMDeviceEnumerator();device=enumerator.GetDevice(id);
            try
            {
                capture=new WasapiLoopbackCapture(device);var format=capture.WaveFormat;
                bytes=format.BitsPerSample/8;channels=format.Channels;
                floating=format.Encoding==WaveFormatEncoding.IeeeFloat || format is WaveFormatExtensible ext && ext.SubFormat==new Guid("00000003-0000-0010-8000-00aa00389b71");
                if(!AudioCaptureDiagnostics.SupportedFormat(format.BitsPerSample,channels,floating))throw new NotSupportedException("Unsupported output sample format.");
                transform=new(format.SampleRate,channels);capture.DataAvailable+=Receive;capture.RecordingStopped+=Stopped;capture.StartRecording();
            }
            catch{try{capture?.Dispose();}catch{}device.Dispose();throw;}
        }
        private void Stopped(object? sender,StoppedEventArgs e){Failure=e.Exception??new InvalidOperationException("Output capture stopped unexpectedly.");}
        // A capture that silently stops delivering (seen after device or format changes) is replaced.
        internal bool Quiet(long now)=>now-Math.Max(Math.Max(created,published.Updated),System.Threading.Interlocked.Read(ref lastReceive))>AudioCaptureDiagnostics.StallMs;
        private void Receive(object? sender,WaveInEventArgs e)
        {
            if(e.BytesRecorded>0)System.Threading.Interlocked.Exchange(ref lastReceive,Environment.TickCount64);
            lock(captureSync)
            {
                Span<float> frame=stackalloc float[channels];
                for(int offset=0;offset+bytes*channels<=e.BytesRecorded;offset+=bytes*channels)
                {
                    for(int channel=0;channel<channels;channel++)
                    {
                        int p=offset+channel*bytes;float value=floating?BitConverter.ToSingle(e.Buffer,p):bytes switch
                        {2=>BitConverter.ToInt16(e.Buffer,p)/32768f,3=>((e.Buffer[p]|e.Buffer[p+1]<<8|e.Buffer[p+2]<<16)<<8)/2147483648f,_=>BitConverter.ToInt32(e.Buffer,p)/2147483648f};
                        frame[channel]=value;
                    }
                    transform.AddFrame(frame);
                }
                published.Publish(transform,Environment.TickCount64);
            }
        }
        internal bool Merge(float[] target,long now)=>published.Merge(target,now);
        public void Dispose(){capture.DataAvailable-=Receive;capture.RecordingStopped-=Stopped;try{capture.StopRecording();}catch{}capture.Dispose();device.Dispose();}
    }
    private readonly Dictionary<string,Stream> streams=new(StringComparer.Ordinal);
    private readonly Dictionary<string,(int Failures,long Retry)> backoff=new(StringComparer.Ordinal);
    private readonly DispatcherTimer expiry=new(){Interval=TimeSpan.FromMilliseconds(400)};
    private readonly Action<string,Exception?>? report;
    private long lastDemand,lastDiscovery;
    private string source="";
    private string? reported;
    internal int Count=>streams.Count;
    internal bool Available{get{foreach(var stream in streams.Values)if(stream.Failure==null)return true;return false;}}
    internal long Sequence{get{long sequence=0;foreach(var stream in streams.Values)sequence+=stream.Sequence;return sequence;}}
    // Last capture problem in plain words; cleared once bands arrive again.
    internal string? Status {get;private set;}
    internal OutputSpectrum(Action<string,Exception?>? report=null){this.report=report;expiry.Tick+=(_,_)=>{if(Environment.TickCount64-lastDemand>650)Stop();};}
    internal bool Read(string media,IEnumerable<string> outputs,float[] target,bool audible=false)
    {
        long now=Environment.TickCount64;lastDemand=now;
        if(source!=media){Stop();source=media;lastDiscovery=0;}
        List<KeyValuePair<string,Stream>>? failed=null;
        foreach(var pair in streams)if(pair.Value.Failure!=null)(failed??=new()).Add(pair);
        if(failed!=null)foreach(var item in failed){Fail(item.Key,item.Value.Failure!,now);item.Value.Dispose();streams.Remove(item.Key);}
        // Loopback delivers nothing for an idle output, so only all-quiet captures during audible playback count as stalled.
        bool allQuiet=audible && streams.Count>0;
        if(allQuiet)foreach(var stream in streams.Values)if(!stream.Quiet(now)){allQuiet=false;break;}
        if(allQuiet)
            foreach(var quiet in streams.ToArray()){Fail(quiet.Key,new TimeoutException("Loopback capture delivered no samples."),now);quiet.Value.Dispose();streams.Remove(quiet.Key);}
        // No active capture during a retry backoff must not rebuild the desired
        // endpoint set sixty times per second. New endpoints still start at once.
        if(streams.Count==0?HasDueOutput(outputs,backoff,now):now-lastDiscovery>2000)
        {
            lastDiscovery=now;var wanted=outputs.Take(4).ToHashSet(StringComparer.Ordinal);
            foreach(string id in streams.Keys.Where(id=>!wanted.Contains(id)).ToArray()){streams[id].Dispose();streams.Remove(id);}
            foreach(string id in wanted.Where(id=>!streams.ContainsKey(id) && !(backoff.TryGetValue(id,out var wait) && now<wait.Retry)))
                try{streams.Add(id,new Stream(id));}catch(Exception ex){Fail(id,ex,now);}
        }
        if(!expiry.IsEnabled)expiry.Start();Array.Clear(target);bool ready=false;
        foreach(var stream in streams){if(stream.Value.Merge(target,now)){ready=true;backoff.Remove(stream.Key);}}
        if(ready)Status=reported=null;
        return ready;
    }
    private void Fail(string id,Exception error,long now)
    {
        int failures=(backoff.TryGetValue(id,out var previous)?previous.Failures:0)+1;
        backoff[id]=(failures,now+AudioCaptureDiagnostics.RetryDelay(failures));
        Status=AudioCaptureDiagnostics.Describe(error);
        if(Status==reported)return;reported=Status;
        try{report?.Invoke(Status,error);}catch { /* A diagnostic sink must not stop the waveform fallback. */ }
    }
    internal void Stop(){expiry.Stop();foreach(var stream in streams.Values)stream.Dispose();streams.Clear();}
    public void Dispose()=>Stop();
}

public sealed partial class AudioService
{
    private readonly HashSet<string> mediaOutputs=new(StringComparer.Ordinal);
    private OutputSpectrum? outputSpectrum;
    private readonly float[] spectrumBands=new float[25];
    internal float[]? MediaSpectrum {get;private set;}
    internal int SpectrumCaptureCount=>outputSpectrum?.Count??0;
    internal long SpectrumTransformSequence=>outputSpectrum?.Sequence??0;
    private bool spectrumEnabled=true;
    internal bool SpectrumEnabled
    {get=>spectrumEnabled;set{if(spectrumEnabled==value)return;spectrumEnabled=value;if(!value){outputSpectrum?.Stop();MediaSpectrum=null;}}}
    private void SampleSpectrum(string? source)
    {
        if(!spectrumEnabled || DiagnosticPeak!=null || MediaMeterMuted || string.IsNullOrEmpty(source) || mediaOutputs.Count==0)
        {outputSpectrum?.Stop();MediaSpectrum=null;return;}
        outputSpectrum??=new(ReportSpectrumFailure);bool ready=outputSpectrum.Read(source,mediaOutputs,spectrumBands,CurrentMediaPeak>.02f);
        MediaSpectrum=SpectrumPresentation.Resolve(ready,outputSpectrum.Available,spectrumBands);
    }
}
