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
        test("A recording takes the chosen name only after it has run",()=>
        {
            string root=Path.Combine(Path.GetTempPath(),"MayBi-recording-name-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
            try
            {
                string path=Path.Combine(root,"video.mp4");File.WriteAllText(path,"old");
                string Written(string content){string written=ScreenRecordingService.UnfinishedPath(path);File.WriteAllText(written,content);return written;}
                void Need(bool value,string what){if(!value)throw new Exception(what);}
                string failedStart=Written("partial");
                Need(ScreenRecordingService.KeepRecording(failedStart,path,false,false)==(RecordingKept.Nothing,path)&&!File.Exists(failedStart)&&File.ReadAllText(path)=="old","A failed start touched the old video.");
                string broken=Written("broken");
                Need(ScreenRecordingService.KeepRecording(broken,path,true,false)==(RecordingKept.Temporary,broken)&&File.ReadAllText(path)=="old"&&File.ReadAllText(broken)=="broken","A broken recording replaced the old video.");
                string good=Written("new");
                Need(ScreenRecordingService.KeepRecording(good,path,true,true)==(RecordingKept.Published,path)&&!File.Exists(good)&&File.ReadAllText(path)=="new","The finished video did not get its name.");
            }
            finally{Directory.Delete(root,true);}
        });
        test("A recording without new content is an error and leaves the old video and its bookmarks alone",()=>
        {
            void Need(bool value,string what){if(!value)throw new Exception(what);}
            // Everything Stop does after the recorder reported success, with the recorder itself left out.
            (CaptureRecordingResult Result,string Written) Finish(string path,string? content,bool openTarget=false,string? recorderError=null)
            {
                using var service=new ScreenRecordingService();string written=ScreenRecordingService.UnfinishedPath(path);
                void Set(string field,object? value)=>typeof(ScreenRecordingService).GetField(field,BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(service,value);
                var stream=new FileStream(written,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.ReadWrite|FileShare.Delete);
                if(content!=null)stream.Write(System.Text.Encoding.UTF8.GetBytes(content));
                var completed=new TaskCompletionSource<CaptureRecordingResult>();completed.SetResult(new(path,recorderError));
                Set("output",stream);Set("completion",completed);Set("outputPath",path);Set("recorded",true);
                typeof(ScreenRecordingService).GetProperty("WritingPath",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(service,written);
                if(content==null){stream.Dispose();File.Delete(written);}
                using(openTarget?new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read):null)
                    ((Task)typeof(ScreenRecordingService).GetMethod("Release",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(service,null)!).GetAwaiter().GetResult();
                var result=service.Stop().GetAwaiter().GetResult();
                Need(service.Stop().GetAwaiter().GetResult()==result,"A second Stop told something else.");
                return (result,written);
            }
            string root=Path.Combine(Path.GetTempPath(),"MayBi-recording-result-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
            try
            {
                string path=Path.Combine(root,"video.mp4");File.WriteAllText(path,"old");RecordingBookmarks.Save(path,[new(100,"Old")]);
                byte[] marks=File.ReadAllBytes(RecordingBookmarks.Sidecar(path));
                void OldKept(string what)=>Need(File.ReadAllText(path)=="old"&&File.ReadAllBytes(RecordingBookmarks.Sidecar(path)).AsSpan().SequenceEqual(marks),what);
                var (gone,goneFile)=Finish(path,null);
                Need(gone.Error?.Length>0&&!gone.HasVideo&&!File.Exists(goneFile),"A missing recording counted as saved.");OldKept("A missing recording touched the old video.");
                var (empty,emptyFile)=Finish(path,"");
                Need(empty.Error?.Length>0&&!empty.HasVideo&&!File.Exists(emptyFile),"An empty recording counted as saved.");OldKept("An empty recording touched the old video.");
                var (failed,failedFile)=Finish(path,"broken",recorderError:"Synthetic encoder failure");
                Need(failed.Error=="Synthetic encoder failure"&&!failed.HasVideo&&failed.Path==failedFile&&File.ReadAllText(failedFile)=="broken","A failed recording lost its reason or its file.");OldKept("A failed recording touched the old video.");
                var (held,heldFile)=Finish(path,"held",openTarget:true);
                Need(held.HasVideo&&held.Path==heldFile&&held.Error!.EndsWith(heldFile,StringComparison.Ordinal)&&File.ReadAllText(heldFile)=="held","A video that could not take its name was not named with its real path.");OldKept("A refused name touched the old video.");
                var (good,goodFile)=Finish(path,"new");
                Need(good is {Error:null,HasVideo:true}&&good.Path==path&&!File.Exists(goodFile)&&File.ReadAllText(path)=="new","A finished recording was not published.");
                using var unused=new ScreenRecordingService();var none=unused.Stop().GetAwaiter().GetResult();
                Need(none.Error?.Length>0&&!none.HasVideo,"A service that never recorded reported a saved video.");
            }
            finally{Directory.Delete(root,true);}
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
        test("Recording sets copy their values, remember changes and return to the original",()=>
        {
            void Need(bool value,string what){if(!value)throw new Exception(what);}
            var s=new Settings();s.Normalize();
            Need(s.CapturePreset==""&&CapturePresets.All(s).Select(p=>p.Id).SequenceEqual(new[]{"Game","Call","Light","Gif"}),"ready sets");
            Need(CapturePresets.Select(s,"Call")&&CapturePresets.Height(s)==1080&&s.CaptureRecordingFps==30&&s.CaptureRecordingMicrophone&&s.CaptureSourceKind=="Area","call");
            Need(CapturePresets.Select(s,"Light")&&CapturePresets.Height(s)==720&&s.CaptureRecording720p&&!s.CaptureRecordingMicrophone&&!s.CaptureRecordingSystemAudio,"light");
            s.CaptureRecordingFps=60;Need(CapturePresets.Select(s,"Gif")&&MayBiTools.Gif(s)&&s.CaptureGifFps==15&&s.CaptureRecordingFps==60&&CapturePresets.Height(s)==720,"gif");
            Need(CapturePresets.Select(s,"Light")&&!MayBiTools.Gif(s)&&s.CaptureRecordingFps==30,"back to video");
            s.CaptureRecordingFps=24;CapturePresets.Keep(s,"  Small  ");s.Normalize();
            Need(s.CaptureRecordingFps==24&&CapturePresets.Selected(s) is {Name:"Small",Fps:24},"kept change");
            CapturePresets.Select(s,"Game");CapturePresets.Select(s,"Light");Need(s.CaptureRecordingFps==24,"change survives a switch");
            CapturePresets.Remove(s,"Light");Need(s.CapturePreset=="Light"&&s.CaptureRecordingFps==30&&s.CapturePresets.Count==0,"original values");
            for(int i=0;i<CapturePresets.OwnLimit;i++)Need(CapturePresets.Add(s,"Set "+i)!=null,"own set");
            Need(CapturePresets.Add(s)==null&&CapturePresets.Selected(s)?.Name=="Set 11","limit");
            CapturePresets.Remove(s,s.CapturePreset);Need(s.CapturePreset==""&&CapturePresets.All(s).Length==15,"deleted own set");
            var odd=new Settings{CapturePreset="gone",CapturePresets=[new(){Id="Game",Fps=500,Height=3,Quality=1,Source="Moon"},new(){Id="Game"},null!],CaptureSourceKind="?",CaptureHotkeyKey="7",CaptureMicrophoneMode="?",CaptureMicrophoneVolume=900};odd.Normalize();
            Need(odd.CapturePreset==""&&odd.CapturePresets is [{Fps:30,Height:0,Quality:30,Source:"Display"}]&&odd.CaptureSourceKind=="Display"&&odd.CaptureHotkeyKey=="R"&&odd.CaptureMicrophoneMode=="Manual"&&odd.CaptureMicrophoneVolume==100,"damaged values");
            Need(HotkeyPolicy.ConflictTarget(new Settings(),"Recording")==null,"free shortcut");
        });
        test("Recording passes the cursor, 24 frames and the microphone volume to the recorder",()=>
        {
            var source=new CaptureSource("Fixture","fixture-display",IntPtr.Zero,new System.Drawing.Rectangle(0,0,1920,1080));
            var quiet=ScreenRecordingService.CreateOptions(source,new(false,24,false,true,Pointer:false,MicrophoneVolume:70),false);
            var voice=quiet.AudioOptions.AudioSources.OfType<ScreenRecorderLib.CaptureAudioSource>().Single();
            if(quiet.VideoEncoderOptions.Framerate!=24||quiet.MouseOptions.IsMousePointerEnabled!=false||quiet.MouseOptions.IsMouseClicksDetected!=false||Math.Abs(voice.Volume-.7f)>.001)throw new Exception("Recording choices were ignored.");
            var auto=ScreenRecordingService.CreateOptions(source,new(false,30,false,true,MicrophoneAuto:true,MicrophoneVolume:10),false);
            if(auto.MouseOptions.IsMouseClicksDetected!=true||auto.AudioOptions.AudioSources.OfType<ScreenRecorderLib.CaptureAudioSource>().Single().Volume!=1)throw new Exception("Automatic volume must start from the full level.");
        });
        test("Automatic microphone volume evens a voice and ignores silence",()=>
        {
            var gain=new MicrophoneGain();for(int i=0;i<20;i++)gain.Next(.001f);
            if(gain.Value!=1)throw new Exception("Silence moved the volume.");
            if(gain.Next(1)>.51f)throw new Exception("A loud voice was not turned down at once.");
            for(int i=0;i<200;i++)gain.Next(.25f);
            if(gain.Value is <1.8f or >2f)throw new Exception("A quiet voice was not raised.");
            float before=gain.Value;gain.Next(float.NaN);if(gain.Value!=before)throw new Exception("A broken sample moved the volume.");
        });
    }
}
