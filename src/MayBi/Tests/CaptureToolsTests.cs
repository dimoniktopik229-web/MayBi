using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;

namespace MayBi;

internal static class CaptureToolsTests
{
    private sealed class FailingOutput:MemoryStream
    {
        public override ValueTask DisposeAsync(){Dispose();return ValueTask.FromException(new IOException("Synthetic output close failure"));}
    }
    internal static void Run(Action<string, Action> test)
    {
        test("Capture region accepts reverse drag across negative monitor origins", () =>
        {
            var r = CaptureRegionPicker.Normalize(new(430, 280), new(-1200, -160));
            if (r != new Rectangle(-1200, -160, 1630, 440)) throw new Exception("Physical capture coordinates were changed.");
        });
        test("Recording preserves even source dimensions and bounds 720p without upscaling", () =>
        {
            if (ScreenRecordingService.OutputSize(3840, 2160, true) != new Size(1280, 720) || ScreenRecordingService.OutputSize(641, 481, false) != new Size(640, 480) || ScreenRecordingService.OutputSize(640, 480, true) != new Size(640, 480)) throw new Exception("Recording dimensions are invalid.");
        });
        test("OCR rejects oversized and empty selections before allocating or capturing", () =>
        {
            foreach (var area in new[] { new Rectangle(0, 0, 1, 100), new Rectangle(0, 0, 8000, 8000), new Rectangle(0, 0, 20000, 500) })
            {
                try { CaptureOcrService.ValidateArea(area); } catch (InvalidOperationException) { continue; }
                throw new Exception("Unsafe OCR area was accepted.");
            }
            CaptureOcrService.ValidateArea(new Rectangle(-1500, -300, 1200, 800));
        });
        test("Recording audio and automatic saving require explicit opt-in", () =>
        {
            var settings = new Settings();
            if (settings.CaptureRecordingSystemAudio || settings.CaptureRecordingMicrophone || settings.CaptureRecordingAutoSave || settings.CaptureRecordingFps != 30 || settings.CaptureRecordingCountdown != 3) throw new Exception("Capture defaults violate explicit consent.");
        });
        test("Recording preserves fixed FPS source dimensions and audio consent with native startup gating", () =>
        {
            var source=new CaptureSource("Synthetic display","Synthetic display",IntPtr.Zero,new Rectangle(-1920,0,1920,1080));
            foreach(bool hardware in new[]{true,false})
            foreach(int fps in new[]{30,60})
            foreach(bool systemAudio in new[]{false,true})
            foreach(bool microphone in new[]{false,true})
            {
                var options=ScreenRecordingService.CreateOptions(source,new CaptureRecordingOptions(false,fps,systemAudio,microphone),hardware);
                if(!options.VideoEncoderOptions.IsFixedFramerate || options.VideoEncoderOptions.Framerate!=fps || options.VideoEncoderOptions.IsHardwareEncodingEnabled!=hardware)
                    throw new Exception("Startup encoding changed the requested frame limit or hardware choice.");
                if(options.OutputOptions.OutputFrameSize.Width!=1920 || options.OutputOptions.OutputFrameSize.Height!=1080)
                    throw new Exception("Startup encoding changed the selected resolution.");
                var audioSources = options.AudioOptions.AudioSources;
                if (options.AudioOptions.IsAudioEnabled != (systemAudio || microphone) ||
                    audioSources.Count != (systemAudio ? 1 : 0) + (microphone ? 1 : 0) ||
                    audioSources.Any(audio => audio is ScreenRecorderLib.LoopbackAudioSource { DeviceName: "" }) != systemAudio ||
                    audioSources.Any(audio => audio is ScreenRecorderLib.CaptureAudioSource { DeviceName: "" }) != microphone)
                    throw new Exception("Startup encoding changed audio consent.");
                var selected=(ScreenRecorderLib.DisplayRecordingSource)options.SourceOptions.RecordingSources.Single();
                if(selected.DeviceName!=source.Display || selected.RecorderApi!=ScreenRecorderLib.RecorderApi.WindowsGraphicsCapture)
                    throw new Exception("Startup encoding changed the selected capture source.");
            }
        });
        test("Recording cleanup closes the owned output even when native release fails",()=>
        {
            var stream=new MemoryStream();bool reset=false;int releases=0;bool failed=false;
            try{ScreenRecordingService.ReleaseResources(()=>{releases++;return Task.FromException(new InvalidOperationException("Synthetic recorder failure"));},stream,()=>reset=true).GetAwaiter().GetResult();}
            catch(InvalidOperationException){failed=true;}
            if(!failed||!reset||stream.CanRead||releases!=1)throw new Exception("Native failure left the recording output or activity state alive.");
        });
        test("Recording cleanup resets activity state even when output close fails",()=>
        {
            var stream=new FailingOutput();bool reset=false,failed=false;
            try{ScreenRecordingService.ReleaseResources(()=>Task.CompletedTask,stream,()=>reset=true).GetAwaiter().GetResult();}
            catch(IOException){failed=true;}
            if(!failed||!reset||stream.CanRead)throw new Exception("Output-close failure left the recording activity state alive.");
        });
        test("Repeated recording Stop preserves the terminal failure after release",()=>
        {
            using var service=new ScreenRecordingService();
            var completed=new TaskCompletionSource<CaptureRecordingResult>(TaskCreationOptions.RunContinuationsAsynchronously);
            var expected=new CaptureRecordingResult("synthetic-recording.mp4","Synthetic encoder failure");
            completed.SetResult(expected);
            typeof(ScreenRecordingService).GetField("completion",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(service,completed);
            for(int i=0;i<2;i++)
                if(service.Stop().GetAwaiter().GetResult()!=expected)throw new Exception("Stopping a released recorder lost its terminal failure.");
        });
        test("Recording cleanup keeps the output alive until its native owner finishes",()=>
        {
            Task.Run(async()=>
            {
                var stream=new MemoryStream();bool reset=false;
                var released=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                var cleanup=ScreenRecordingService.ReleaseResources(()=>released.Task,stream,()=>reset=true);
                if(cleanup.IsCompleted||!stream.CanWrite||reset)throw new Exception("Output was closed before the native owner completed.");
                released.SetResult();await cleanup;
                if(stream.CanWrite||!reset)throw new Exception("Completed release left the recording output or state alive.");
            }).GetAwaiter().GetResult();
        });
    }
}
