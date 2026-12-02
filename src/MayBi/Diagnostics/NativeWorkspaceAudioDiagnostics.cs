using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using NAudio.CoreAudioApi;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;
using Drawing=System.Drawing;

namespace MayBi;

// Explicit opt-in native checks. Audio consent is kept separate from the
// ordinary visual/operations galleries. Only generated windows are captured.
internal static class NativeWorkspaceAudioDiagnostics
{
    private const string FixtureTitle="MayBi synthetic workspace restore fixture";
    private const double ToneHz=659.25;
    internal static async Task Run(App app,string directory,Action<string,bool> check)
    {
        var args=Environment.GetCommandLineArgs();
        if(!app.DiagnosticMode || !args.Contains("--isolated-diagnostics"))throw new InvalidOperationException("Native checks require an isolated profile.");
        Directory.CreateDirectory(directory);var evidence=new Dictionary<string,object>();
        void Save()=>File.WriteAllText(Path.Combine(directory,"native-workspace-audio.json"),JsonSerializer.Serialize(evidence,new JsonSerializerOptions{WriteIndented=true}));
        async Task Probe(string name,Func<Task> action)
        {try{await action();}catch(Exception ex){check(name+": "+ex.Message,false);evidence[name]=new{error=ex.ToString()};}finally{Save();}}

        int fixtureAt=Array.IndexOf(args,"--workspace-fixture-exe");
        if(fixtureAt>=0 && fixtureAt+1<args.Length)
            await Probe("Workspace production restore",()=>Workspace(app,directory,args[fixtureAt+1],check,evidence));
        if(args.Contains("--allow-system-audio-fixture"))
            await Probe("System audio recording",()=>Recording(directory,false,check,evidence));
        int repeatAt=Array.IndexOf(args,"--repeat-recordings");
        if(repeatAt>=0)
        {
            if(repeatAt+1>=args.Length || !int.TryParse(args[repeatAt+1],out int repeat) || repeat<2 || repeat>10)
                throw new ArgumentException("Repeat count must be 2–10.");
            bool microphone=args.Contains("--allow-microphone-fixture");
            if(!microphone && !args.Contains("--allow-system-audio-fixture"))
                throw new InvalidOperationException("Repeated audio fixtures require explicit audio consent.");
            for(int i=1;i<=repeat;i++)
            {
                string name=$"repeat-{i:00}-{(microphone?"mixed":"system")}";
                int fps=i%2==0?60:30;
                bool pause=i%2==0;
                await Probe(name,()=>Recording(directory,microphone,check,evidence,name,true,fps,pause));
            }
        }
        else if(args.Contains("--allow-microphone-fixture"))
            await Probe("System and microphone recording",()=>Recording(directory,true,check,evidence));
        File.WriteAllText(Path.Combine(directory,"native-workspace-audio-scope.txt"),
            "Only a dedicated synthetic executable under this diagnostic directory is restored or closed. Recording targets this process's generated HWND. System audio uses the default output; close unrelated playback before running. Microphone opens only with --allow-microphone-fixture for the short authorized test phrase. Tone detection and decoded audio levels are objective checks; speech meaning and perceptual quality require listening to the resulting MP4. No personal documents, clipboard or power actions are used.");
        Save();
    }

    private static async Task Workspace(App app,string directory,string selected,Action<string,bool> check,Dictionary<string,object> evidence)
    {
        string exe=Path.GetFullPath(selected),root=Path.GetFullPath(directory).TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar;
        if(!exe.StartsWith(root,StringComparison.OrdinalIgnoreCase) || !Path.GetFileName(exe).Equals("MayBi.WorkspaceRestoreFixture.exe",StringComparison.OrdinalIgnoreCase) || !File.Exists(exe))
            throw new InvalidOperationException("Build the dedicated WorkspaceRestoreFixture executable inside this diagnostic output directory.");
        if(WorkspaceService.Windows().Any(w=>SamePath(w.Path,exe)))throw new InvalidOperationException("A fixture with this exact executable path is already running; use a fresh output directory.");
        var service=new WorkspaceService(app.Store);SavedWorkspace? saved=null;Process? first=null;var owned=new HashSet<int>();
        bool Allowed(WorkspaceService.WindowInfo w)=>SamePath(w.Path,exe) && w.Title==FixtureTitle;
        async Task<WorkspaceService.WindowInfo> WaitWindow()
        {
            var deadline=DateTime.UtcNow.AddSeconds(10);
            while(DateTime.UtcNow<deadline){var item=WorkspaceService.Windows().SingleOrDefault(Allowed);if(item!=null){GetWindowThreadProcessId(item.Handle,out uint pid);owned.Add((int)pid);return item;}await Task.Delay(100);}
            throw new TimeoutException("Dedicated workspace fixture did not expose its expected window.");
        }
        async Task CloseOwned(int pid)
        {
            using var process=Process.GetProcessById(pid);
            if(!SamePath(AudioMixer.LocalProcessImage((uint)pid)??"",exe))throw new InvalidOperationException("Fixture process identity changed; refusing cleanup.");
            process.CloseMainWindow();try{await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(3));}catch(TimeoutException){process.Kill();await process.WaitForExitAsync();}
        }
        try
        {
            first=Process.Start(new ProcessStartInfo(exe){UseShellExecute=false})??throw new InvalidOperationException("Fixture launch failed.");owned.Add(first.Id);
            var source=await WaitWindow();var screen=source.Screen;
            var original=new Rect(screen.Work.Left+screen.Work.Width*.17,screen.Work.Top+screen.Work.Height*.2,screen.Work.Width*.47,screen.Work.Height*.45);
            if(!WorkspaceService.Place(source.Handle,original,false,screen))throw new InvalidOperationException("Cannot position owned fixture.");await Task.Delay(250);
            source=WorkspaceService.Windows().Single(Allowed);
            var entry=new WorkspaceApp{Path=exe,Title=source.Title};WorkspaceLayout.Capture(entry,source.Normal,source.Screen);
            saved=new SavedWorkspace{Name="Synthetic external process restore",Apps=[entry]};service.Document.Items.Add(saved);service.Save();
            var loaded=app.Store.Load<WorkspaceDocument>("workspaces").Items.Single(w=>w.Id==saved.Id);var expected=WorkspaceLayout.Restore(loaded.Apps.Single(),screen);
            WorkspaceService.Place(source.Handle,new Rect(screen.Work.Left+16,screen.Work.Top+16,300,180),false,screen);await Task.Delay(150);
            int progress=0,total=0;var existing=await service.Restore(loaded,CancellationToken.None,(done,count)=>{progress=done;total=count;});await Task.Delay(250);
            var afterExisting=WorkspaceService.Windows().Single(Allowed);bool existingBounds=Near(afterExisting.Normal,expected);
            check("Production WorkspaceService.Restore matches dedicated external executable and restores saved bounds",existing.Restored==1 && existing.Launched==0 && existing.Failed==0 && existingBounds && progress==1 && total==1);
            await CloseOwned(first.Id);owned.Remove(first.Id);
            var relaunched=await service.Restore(loaded,CancellationToken.None);var afterLaunch=await WaitWindow();await Task.Delay(250);afterLaunch=WorkspaceService.Windows().Single(Allowed);
            bool launchBounds=Near(afterLaunch.Normal,expected);
            check("Production workspace restore launches the missing synthetic executable and positions its new window",relaunched.Restored==1 && relaunched.Launched==1 && relaunched.Failed==0 && launchBounds && afterLaunch.Handle!=IntPtr.Zero);
            loaded.Apps[0].Maximized=true;var maximized=await service.Restore(loaded,CancellationToken.None);await Task.Delay(300);var afterMax=WorkspaceService.Windows().Single(Allowed);
            check("Production workspace restore applies maximized state to the dedicated external fixture",maximized.Restored==1 && maximized.Launched==0 && maximized.Failed==0 && afterMax.Maximized && Near(afterMax.Normal,expected));
            evidence["workspace"]=new{executable=exe,title=FixtureTitle,existing=new{existing.Restored,existing.Launched,existing.Failed,boundsMatch=existingBounds},relaunch=new{relaunched.Restored,relaunched.Launched,relaunched.Failed,boundsMatch=launchBounds},maximized=new{maximized.Restored,maximized.Launched,maximized.Failed,afterMax.Maximized},expected,afterExisting=afterExisting.Normal,afterLaunch=afterLaunch.Normal,afterMax=afterMax.Normal,progress,total};
        }
        finally
        {
            foreach(int pid in owned)try{await CloseOwned(pid);}catch(ArgumentException){};
            first?.Dispose();if(saved!=null){service.Document.Items.Remove(saved);service.Save();}
        }
    }

    private static async Task Recording(string directory,bool microphone,Action<string,bool> check,Dictionary<string,object> evidence,string? label=null,bool repeated=false,int fps=30,bool pause=false)
    {
        string name=label??(microphone?"combined-audio":"system-audio"),path=Path.Combine(directory,name+".mp4");
        var text=new TextBlock{Text="MayBi: подготовка теста звука",FontSize=26,Foreground=Brushes.Black,TextWrapping=TextWrapping.Wrap,Margin=new(24)};
        var body=new StackPanel{Background=Brushes.White};body.Children.Add(text);
        var pattern=new System.Windows.Controls.Primitives.UniformGrid{Columns=2,Height=130,Margin=new(24)};
        pattern.Children.Add(new Border{Background=Brushes.Cyan});pattern.Children.Add(new Border{Background=Brushes.Magenta});body.Children.Add(pattern);
        var window=new Window{Title="MayBi synthetic audio recording",Width=640,Height=360,Content=body,Background=Brushes.White,Topmost=true,ShowActivated=true,WindowStartupLocation=WindowStartupLocation.CenterScreen};
        using var recorder=new ScreenRecordingService { DiagnosticNativeLogPath = Path.Combine(directory,name+"-native.log") };using var enumerator=new MMDeviceEnumerator();
        using var outputDevice=enumerator.GetDefaultAudioEndpoint(DataFlow.Render,Role.Multimedia);
        using var toneOutput=new WasapiOut(outputDevice,AudioClientShareMode.Shared,true,100);
        var generator=new SignalGenerator(48000,2){Gain=0,Frequency=ToneHz,Type=SignalGeneratorType.Sin};toneOutput.Init(generator.ToWaveProvider());
        var phases=new List<object>();
        void Marker(string phase)
        {var marker=new{recording=name,phase,utc=DateTimeOffset.UtcNow,elapsedSeconds=recorder.Elapsed.TotalSeconds,microphone};phases.Add(marker);File.WriteAllText(Path.Combine(directory,"recording-fixture-state.json"),JsonSerializer.Serialize(marker));}
        try
        {
            window.Show();window.Activate();window.UpdateLayout();await window.Dispatcher.InvokeAsync(window.UpdateLayout,System.Windows.Threading.DispatcherPriority.Render);DwmFlush();await Task.Delay(700);
            Marker("countdown");for(int i=repeated?1:5;i>0;i--){text.Text=(repeated?name+" · ":"")+"Тест звука начнётся через "+i+" с";await Task.Delay(1000);}
            var handle=new WindowInteropHelper(window).Handle;GetWindowThreadProcessId(handle,out uint pid);if(pid!=Environment.ProcessId)throw new InvalidOperationException("Recording source ownership mismatch.");
            Native.GetWindowRect(handle,out var bounds);var source=new CaptureSource(window.Title,null,handle,new Drawing.Rectangle(bounds.Left,bounds.Top,bounds.Right-bounds.Left,bounds.Bottom-bounds.Top));
            await recorder.Start(source,new CaptureRecordingOptions(true,fps,true,microphone),path,CancellationToken.None);Marker("recording-started");toneOutput.Play();await Task.Delay(1000);
            if(pause){await recorder.TogglePause();bool paused=recorder.IsPaused;Marker("paused");await Task.Delay(350);await recorder.TogglePause();check(name+": pause and resume are responsive",paused && !recorder.IsPaused);Marker("resumed");}
            text.Text=(repeated?name+" · ":"")+"Системный звук: тестовый тон";Marker("system-tone");double toneStart=recorder.Elapsed.TotalSeconds;generator.Gain=.12;await Task.Delay(repeated?2300:3000);generator.Gain=0;double toneEnd=recorder.Elapsed.TotalSeconds;Marker("system-tone-ended");
            await Task.Delay(repeated?450:1000);double microphoneStart=recorder.Elapsed.TotalSeconds;
            if(microphone){text.Text=repeated?"Тест микрофона: можно молчать":"Скажите: МайБи, проверка микрофона, один два три";Marker(repeated?"microphone-test":"say-test-phrase-now");await Task.Delay(repeated?1500:6500);}
            else {text.Text="Тест системного звука завершён";await Task.Delay(700);}
            double microphoneEnd=recorder.Elapsed.TotalSeconds;Marker("stopping");var stopClock=Stopwatch.StartNew();var result=await recorder.Stop();stopClock.Stop();toneOutput.Stop();Marker("finished");
            check(name+": native recorder starts, stops and releases MP4 without error",result.Error==null && !recorder.IsRecording && File.Exists(path) && new FileInfo(path).Length>1000);
            var stats=await Task.Run(()=>AnalyzeAudio(path,toneStart+.3,toneEnd-.3,microphoneStart+.3,microphoneEnd-.3));
            bool tonePresent=stats.Tone.Peak>.005 && stats.Tone.ToneAmplitude>.002 && stats.Tone.ToneAmplitude>stats.Tone.ControlAmplitude*3;
            check(name+": decoded MP4 audio track contains the generated system tone at 659.25 Hz",stats.DurationSeconds>3 && tonePresent);
            if(microphone && !repeated)check("Combined recording contains measurable microphone-phase audio after generated playback stops",stats.Microphone.Peak>.005 && stats.Microphone.Rms>.0005);
            if(repeated)check(name+": finalization completes within 10 seconds",stopClock.Elapsed.TotalSeconds<10);
            var file=await Windows.Storage.StorageFile.GetFileFromPathAsync(path);var clip=await Windows.Media.Editing.MediaClip.CreateFromFileAsync(file);var composition=new Windows.Media.Editing.MediaComposition();composition.Clips.Add(clip);
            var video=clip.GetVideoEncodingProperties();using(var frame=await composition.GetThumbnailAsync(TimeSpan.FromSeconds(2),320,180,Windows.Media.Editing.VideoFramePrecision.NearestFrame))
            {using var stream=frame.AsStreamForRead();using var image=new Drawing.Bitmap(stream);image.Save(Path.Combine(directory,name+"-frame.png"),Drawing.Imaging.ImageFormat.Png);int cyan=0,magenta=0,samples=0;for(int y=0;y<image.Height;y+=3)for(int x=0;x<image.Width;x+=3){samples++;var c=image.GetPixel(x,y);if(c.R<120&&c.G>160&&c.B>160)cyan++;if(c.R>160&&c.G<120&&c.B>160)magenta++;}check(name+": decoded video contains the generated cyan and magenta fixture",cyan>samples*.015 && magenta>samples*.015);}
            composition.Clips.Clear();
            evidence[name]=new{file=path,bytes=new FileInfo(path).Length,systemAudio=true,microphone,fps,pause,stopSeconds=stopClock.Elapsed.TotalSeconds,outputDevice=outputDevice.FriendlyName,stats,video.Width,video.Height,phases,recorder.UsedCompatibilityMode,speechVerification=microphone?(repeated?"Microphone stream enabled; silence is permitted in repeated checks.":"Audio energy is measured; listen to the MP4 to verify the exact synthetic phrase and perceptual quality."):"Microphone was never opened."};
        }
        finally{generator.Gain=0;toneOutput.Stop();if(recorder.IsRecording)await recorder.Stop();window.Close();}
    }

    private sealed record Segment(double Peak,double Rms,double ToneAmplitude,double ControlAmplitude,int Samples);
    private sealed record AudioStats(double DurationSeconds,int SampleRate,int Channels,Segment Tone,Segment Microphone);
    private static AudioStats AnalyzeAudio(string path,double toneStart,double toneEnd,double micStart,double micEnd)
    {
        using var reader=new MediaFoundationReader(path);var input=reader.ToSampleProvider();int rate=input.WaveFormat.SampleRate,channels=input.WaveFormat.Channels;var buffer=new float[rate*channels];
        long frame=0;Energy tone=new(),mic=new();int count;
        while((count=input.Read(buffer,0,buffer.Length))>0)for(int i=0;i+channels<=count;i+=channels,frame++)
        {double value=0;for(int c=0;c<channels;c++)value+=buffer[i+c];value/=channels;double seconds=(double)frame/rate;if(seconds>=toneStart&&seconds<=toneEnd)tone.Add(value,seconds);if(seconds>=micStart&&seconds<=micEnd)mic.Add(value,seconds);}
        return new((double)frame/rate,rate,channels,tone.Result(),mic.Result());
    }
    private sealed class Energy
    {
        private double peak,sum,sin,cos,controlSin,controlCos;private int samples;
        internal void Add(double value,double seconds){samples++;peak=Math.Max(peak,Math.Abs(value));sum+=value*value;sin+=value*Math.Sin(2*Math.PI*ToneHz*seconds);cos+=value*Math.Cos(2*Math.PI*ToneHz*seconds);controlSin+=value*Math.Sin(2*Math.PI*917*seconds);controlCos+=value*Math.Cos(2*Math.PI*917*seconds);}
        internal Segment Result()=>new(peak,samples==0?0:Math.Sqrt(sum/samples),samples==0?0:2*Math.Sqrt(sin*sin+cos*cos)/samples,samples==0?0:2*Math.Sqrt(controlSin*controlSin+controlCos*controlCos)/samples,samples);
    }
    private static bool SamePath(string a,string b)=>string.Equals(Path.GetFullPath(a),Path.GetFullPath(b),StringComparison.OrdinalIgnoreCase);
    private static bool Near(Rect a,Rect b)=>Math.Abs(a.Left-b.Left)<4&&Math.Abs(a.Top-b.Top)<4&&Math.Abs(a.Width-b.Width)<4&&Math.Abs(a.Height-b.Height)<4;
    [DllImport("user32.dll")]private static extern uint GetWindowThreadProcessId(IntPtr window,out uint processId);
    [DllImport("dwmapi.dll")]private static extern int DwmFlush();
}
