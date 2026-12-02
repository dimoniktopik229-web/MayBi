using System;
using System.Buffers.Binary;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace MayBi;

internal readonly record struct MicrophoneProbeLevel(float Peak,bool Clipping)
{
    internal bool Quiet=>Peak<.01f;
    internal static MicrophoneProbeLevel Read(ReadOnlySpan<byte> samples,WaveFormat format)
    {
        bool floating=RecordingMicrophoneClip.IsFloat(format);
        int width=format.BitsPerSample/8;
        if(width is not (2 or 3 or 4)||floating&&width!=4)throw new NotSupportedException("Unsupported microphone sample format.");
        float peak=0;
        for(int index=0;index+width<=samples.Length;index+=width)
        {
            var sample=samples.Slice(index,width);
            float value=floating?BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(sample)):width switch
            {
                2=>BinaryPrimitives.ReadInt16LittleEndian(sample)/32768f,
                3=>((sample[0]|sample[1]<<8|sample[2]<<16)<<8)/2147483648f,
                _=>BinaryPrimitives.ReadInt32LittleEndian(sample)/2147483648f,
            };
            if(float.IsFinite(value))peak=Math.Max(peak,Math.Abs(value));
        }
        return new(Math.Clamp(peak,0,1),peak>=.9999f);
    }
}

internal sealed class RecordingMicrophoneClip : IDisposable
{
    private static readonly Guid pcm=new("00000001-0000-0010-8000-00AA00389B71"),ieeeFloat=new("00000003-0000-0010-8000-00AA00389B71");
    private readonly byte[] buffer;
    private bool erased;
    internal int Length {get;private set;}
    internal WaveFormat Format {get;}
    internal MicrophoneProbeLevel Peak {get;private set;}
    internal bool Full=>Length==buffer.Length;
    internal static bool IsFloat(WaveFormat format)=>format.Encoding==WaveFormatEncoding.IeeeFloat||format is WaveFormatExtensible ext&&ext.SubFormat==ieeeFloat;

    internal RecordingMicrophoneClip(WaveFormat format,int seconds)
    {
        bool isPcm=format.Encoding==WaveFormatEncoding.Pcm||format is WaveFormatExtensible ext&&ext.SubFormat==pcm;
        long maximum=(long)format.AverageBytesPerSecond*seconds;
        if(seconds is <1 or >8 || format.Channels is <1 or >16 || format.SampleRate<8000 ||
           maximum is <=0 or >16*1024*1024 || format.BlockAlign<=0 ||
           format.BlockAlign!=format.Channels*(format.BitsPerSample/8) ||
           !(IsFloat(format)&&format.BitsPerSample==32 || isPcm&&format.BitsPerSample is 16 or 24 or 32))
            throw new NotSupportedException("Unsupported microphone sample format.");
        Format=format;
        buffer=new byte[maximum-maximum%format.BlockAlign];
    }

    internal MicrophoneProbeLevel Append(ReadOnlySpan<byte> chunk)
    {
        if(erased)return default;
        int count=Math.Min(chunk.Length,buffer.Length-Length);
        count-=count%Format.BlockAlign;
        if(count==0)return default;
        var samples=chunk[..count];
        samples.CopyTo(buffer.AsSpan(Length));Length+=count;
        var level=MicrophoneProbeLevel.Read(samples,Format);
        Peak=new(Math.Max(Peak.Peak,level.Peak),Peak.Clipping||level.Clipping);
        return level;
    }
    internal WaveStream Open()=>new RawSourceWaveStream(new MemoryStream(buffer,0,Length,false),Format);
    public void Dispose(){erased=true;Array.Clear(buffer);Length=0;Peak=default;}
}

internal interface IRecordingMicrophoneAudio
{
    Task<RecordingMicrophoneClip> Capture(string endpoint,int seconds,Action<MicrophoneProbeLevel> level,CancellationToken token);
    Task Play(RecordingMicrophoneClip clip,CancellationToken token);
}

internal sealed class WasapiRecordingMicrophoneAudio : IRecordingMicrophoneAudio
{
    public Task<RecordingMicrophoneClip> Capture(string endpoint,int seconds,Action<MicrophoneProbeLevel> level,CancellationToken token)
        =>Task.Run(async()=>
        {
            token.ThrowIfCancellationRequested();
            using var enumerator=new MMDeviceEnumerator();
            using var device=endpoint.Length==0?enumerator.GetDefaultAudioEndpoint(DataFlow.Capture,Role.Multimedia):enumerator.GetDevice(endpoint);
            var capture=new WasapiCapture(device);
            RecordingMicrophoneClip? clip=null;
            bool keep=false;
            var stopped=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var full=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            void Receive(object? sender,WaveInEventArgs args)
            {
                var samples=args.Buffer.AsSpan(0,args.BytesRecorded);
                try
                {
                    if(token.IsCancellationRequested||clip==null)return;
                    level(clip.Append(samples));
                    if(clip.Full)full.TrySetResult();
                }
                finally{samples.Clear();}
            }
            void Stopped(object? sender,StoppedEventArgs args)
            {if(args.Exception is {} error)stopped.TrySetException(error);else stopped.TrySetResult();}
            capture.DataAvailable+=Receive;capture.RecordingStopped+=Stopped;
            try
            {
                clip=new RecordingMicrophoneClip(capture.WaveFormat,seconds);
                token.ThrowIfCancellationRequested();
                capture.StartRecording();
                var limit=Task.Delay(TimeSpan.FromSeconds(seconds),token);
                var ended=await Task.WhenAny(stopped.Task,full.Task,limit).ConfigureAwait(false);
                if(!ReferenceEquals(ended,stopped.Task))capture.StopRecording();
                await stopped.Task.WaitAsync(TimeSpan.FromSeconds(2)).ConfigureAwait(false);
                token.ThrowIfCancellationRequested();
                if(clip.Length==0)throw new IOException("The microphone returned no audio samples.");
                keep=true;
                return clip;
            }
            finally
            {
                capture.DataAvailable-=Receive;capture.RecordingStopped-=Stopped;
                // Disposal joins the device worker before erasing the buffer.
                try{capture.Dispose();}catch{keep=false;throw;}
                finally{if(!keep)clip?.Dispose();}
            }
        },token);

    public Task Play(RecordingMicrophoneClip clip,CancellationToken token)
        =>Task.Run(async()=>
        {
            token.ThrowIfCancellationRequested();
            using var stream=clip.Open();
            using var output=new WaveOutEvent();
            var stopped=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            output.PlaybackStopped+=(_,args)=>{if(args.Exception is {} error)stopped.TrySetException(error);else stopped.TrySetResult();};
            output.Init(stream);output.Play();
            try{await stopped.Task.WaitAsync(token).ConfigureAwait(false);}
            finally{output.Stop();}
        },token);
}

// Diagnostics use generated PCM. This adapter never opens an input or output endpoint.
internal sealed class SyntheticRecordingMicrophoneAudio : IRecordingMicrophoneAudio
{
    public async Task<RecordingMicrophoneClip> Capture(string endpoint,int seconds,Action<MicrophoneProbeLevel> level,CancellationToken token)
    {
        var clip=new RecordingMicrophoneClip(new WaveFormat(16000,16,1),seconds);
        var chunk=new byte[3200];
        try
        {
            foreach(short amplitude in new short[]{0,14000,short.MaxValue})
            {
                token.ThrowIfCancellationRequested();
                for(int offset=0;offset<chunk.Length;offset+=2)
                    BinaryPrimitives.WriteInt16LittleEndian(chunk.AsSpan(offset,2),(offset/2%32<16)?amplitude:(short)-amplitude);
                level(clip.Append(chunk));
                await Task.Delay(120,token).ConfigureAwait(false);
            }
            return clip;
        }
        catch{clip.Dispose();throw;}
        finally{Array.Clear(chunk);}
    }
    public Task Play(RecordingMicrophoneClip clip,CancellationToken token)=>Task.Delay(100,token);
}
