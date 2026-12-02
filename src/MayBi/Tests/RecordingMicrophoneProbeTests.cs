using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using NAudio.Wave;

namespace MayBi;

internal static class RecordingMicrophoneProbeTests
{
    internal static void Run(Action<string,Action> test)
    {
        static void Assert(bool condition){if(!condition)throw new InvalidOperationException("Microphone probe invariant failed.");}
        test("Recording microphone probe measures silence, peak and clipping from synthetic PCM16, PCM24 and float",()=>
        {
            var pcm16=new WaveFormat(16000,16,1);
            Assert(MicrophoneProbeLevel.Read([0,0,25,0],pcm16).Quiet);
            var moderate=MicrophoneProbeLevel.Read([0,64],pcm16);
            Assert(Math.Abs(moderate.Peak-.5f)<.0001f&&!moderate.Quiet&&!moderate.Clipping);
            Assert(MicrophoneProbeLevel.Read([0,128],pcm16).Clipping);
            Assert(MicrophoneProbeLevel.Read([255,255,127],new WaveFormat(48000,24,1)).Clipping);
            byte[] typed=new byte[8];
            BinaryPrimitives.WriteInt32LittleEndian(typed,BitConverter.SingleToInt32Bits(float.NaN));
            BinaryPrimitives.WriteInt32LittleEndian(typed.AsSpan(4),BitConverter.SingleToInt32Bits(1.08f));
            var full=MicrophoneProbeLevel.Read(typed,WaveFormat.CreateIeeeFloatWaveFormat(48000,2));
            Assert(full.Peak==1&&full.Clipping);
        });
        test("Recording microphone probe bounds and erases its owned PCM buffer",()=>
        {
            var format=new WaveFormat(8000,16,2);
            using var clip=new RecordingMicrophoneClip(format,1);
            byte[] data=Enumerable.Repeat((byte)63,40001).ToArray();
            clip.Append(data);
            Assert(clip.Length==32000&&clip.Full);
            using var source=clip.Open();
            var output=new byte[8];
            Assert(source.Read(output,0,output.Length)==output.Length&&output.All(value=>value==63));
            clip.Dispose();source.Position=0;
            Assert(source.Read(output,0,output.Length)==output.Length&&output.All(value=>value==0)&&clip.Length==0);
            Assert(clip.Append(data)==default && clip.Length==0);
        });
        test("Recording microphone probe fixture supplies and plays only generated PCM and honors cancellation",()=>
        {
            IRecordingMicrophoneAudio audio=new SyntheticRecordingMicrophoneAudio();
            var levels=new List<MicrophoneProbeLevel>();
            using var clip=audio.Capture("synthetic-no-device",3,levels.Add,CancellationToken.None).GetAwaiter().GetResult();
            Assert(levels.Count==3&&levels[0].Quiet&&!levels[1].Quiet&&!levels[1].Clipping&&levels[2].Clipping&&clip.Peak.Clipping);
            Assert(clip.Length==9600&&clip.Format.SampleRate==16000);
            audio.Play(clip,CancellationToken.None).GetAwaiter().GetResult();
            using var cancel=new CancellationTokenSource();cancel.Cancel();
            try{audio.Capture("synthetic-no-device",3,_=>throw new InvalidOperationException("Capture started after cancellation."),cancel.Token).GetAwaiter().GetResult();}
            catch(OperationCanceledException){return;}
            throw new InvalidOperationException("Synthetic adapter ignored cancellation.");
        });
        test("Recording microphone probe validates duration and leaves recording consent off",()=>
        {
            var s=new Settings{CaptureMicrophoneProbeSeconds=75};s.NormalizeCaptureExpansion();
            Assert(s.CaptureMicrophoneProbeSeconds==3&&s.CaptureEraseMicrophoneProbeOnClose&&!s.CaptureRecordingMicrophone);
            s.CaptureMicrophoneProbeSeconds=8;s.CaptureEraseMicrophoneProbeOnClose=false;s.NormalizeCaptureExpansion();
            Assert(s.CaptureMicrophoneProbeSeconds==8&&!s.CaptureEraseMicrophoneProbeOnClose&&!s.CaptureRecordingMicrophone);
        });
    }
}
