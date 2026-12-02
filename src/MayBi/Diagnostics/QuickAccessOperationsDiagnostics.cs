using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using NAudio.CoreAudioApi;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;
using Drawing=System.Drawing;

namespace MayBi;

// Real OS operations against generated content only. This is deliberately
// separate from the visual gallery, whose capture/audio guards remain intact.
internal static class QuickAccessOperationsDiagnostics
{
    internal static async Task Run(App app,OverlayWindow island,string directory,Action<string,bool> check)
    {
        if(!app.DiagnosticMode || !Environment.GetCommandLineArgs().Contains("--isolated-diagnostics"))throw new InvalidOperationException("Operation checks require isolated diagnostics.");
        Directory.CreateDirectory(directory);
        var evidence=new Dictionary<string,object>();var tools=app.Tools;var s=app.Settings;
        s.UiLanguage="ru";Localization.Configure(s);s.CompactLayout=true;s.ReduceMotion=true;s.HideFullscreen=s.HideMaximized=s.AlwaysTucked=false;
        s.NotificationDelivery="Off";s.QuietHours=false;s.QuickAccessTiles=QuickAccessCatalog.Defaults();s.FloatingNoteEnabled=true;s.FloatingNoteAutoHide=false;
        foreach(var widget in s.Widgets)widget.Enabled=widget.Id is "media" or "quick-access";
        app.ChangeSettings();island.Reveal(false);island.SelectPage(QuickAccessCatalog.PageId,false);await Settle();
        QuickAccessInlineHost Host()=>island.InlineQuickAccess??throw new InvalidOperationException("Missing inline quick access host.");
        T Find<T>(string identity) where T:DependencyObject=>Diagnostics.Descendants(Host()).OfType<T>().Single(element=>UI.Identity(element)==identity || UI.Identity(element)==Localization.Text(identity) || element is Button button && button.Content is string caption && caption==Localization.Text(identity));
        Button Button(string caption)=>Find<Button>(caption);
        void Click(Button button)=>button.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
        async Task Open(string route)
        {
            Host().Reset();await Settle();
            var button=Diagnostics.Descendants(Host()).OfType<Button>().Single(b=>AutomationProperties.GetAutomationId(b)=="quick-access-tile:"+route);
            Click(button);await Settle();
        }
        async Task Settle(){await Task.Delay(100);island.UpdateLayout();}
        async Task Probe(string name,Func<Task> operation)
        {
            try{await operation();}
            catch(Exception ex){check(name+": "+ex.GetType().Name+" — "+ex.Message,false);evidence[name]=new{error=ex.ToString()};}
            File.WriteAllText(Path.Combine(directory,"quick-access-operations.json"),JsonSerializer.Serialize(evidence,new JsonSerializerOptions{WriteIndented=true}));
        }

        await Probe("Recording controls",async()=>
        {
            await Open("tools-record");var context=Host().Navigation!;
            var fps=Find<ComboBox>("Recording frame rate");fps.SelectedIndex=s.CaptureRecordingFps==60?0:1;int selected=s.CaptureRecordingFps;
            await Task.Delay(800);await Settle();
            check("Real inline FPS selection persists without closing the recording page",Host().CurrentRoute=="tools-record" && context.IsCurrent && app.Store.Load<Settings>("settings").CaptureRecordingFps==selected);
            Click(Button("Start recording"));await Settle();
            check("Visual diagnostic recording action keeps its capture guard",Diagnostics.Descendants(Host()).OfType<TextBlock>().Any(t=>t.Text.Contains(Localization.Text("Capture is disabled in visual diagnostics."),StringComparison.Ordinal)));
            evidence["recording-ui"]=new{fps=selected,route=Host().CurrentRoute,context.IsCurrent};
        });

        await Probe("Native synthetic window recording",async()=>
        {
            var label=new TextBlock{Text="MayBi synthetic capture 0",FontSize=28,Foreground=Brushes.Black,Margin=new(24)};
            var pattern=new System.Windows.Controls.Primitives.UniformGrid{Rows=1,Columns=2,Height=160,Margin=new(24,0,24,24)};
            pattern.Children.Add(new Border{Background=Brushes.Cyan,Margin=new(8)});pattern.Children.Add(new Border{Background=Brushes.Magenta,Margin=new(8)});
            var body=new StackPanel{Background=Brushes.White};body.Children.Add(label);body.Children.Add(pattern);
            var window=new Window{Title="MayBi isolated synthetic recording",Width=640,Height=360,Content=body,Background=Brushes.White,Opacity=1,AllowsTransparency=false,ShowInTaskbar=true,ShowActivated=true,Topmost=true,WindowStartupLocation=WindowStartupLocation.CenterScreen,WindowStyle=WindowStyle.SingleBorderWindow};
            var recorder=new ScreenRecordingService();string path=Path.Combine(directory,"synthetic-window.mp4");
            try
            {
                window.Show();window.Activate();window.UpdateLayout();
                await window.Dispatcher.InvokeAsync(()=>window.UpdateLayout(),System.Windows.Threading.DispatcherPriority.Render);DwmFlush();await Task.Delay(800);
                StartVisualDiagnostics.Save(window,Path.Combine(directory,"synthetic-recording-source.png"));
                var handle=new WindowInteropHelper(window).Handle;Native.GetWindowRect(handle,out var bounds);
                GetWindowThreadProcessId(handle,out uint ownerProcess);int cloakResult=DwmGetWindowAttribute(handle,14,out int cloaked,4);
                bool visible=Native.IsWindowVisible(handle),iconic=Native.IsIconic(handle),owned=ownerProcess==Environment.ProcessId;
                int baselineCyan=0,baselineMagenta=0,baselineSamples=0;
                using(var baseline=new Drawing.Bitmap(Path.Combine(directory,"synthetic-recording-source.png")))
                {for(int y=0;y<baseline.Height;y+=3)for(int x=0;x<baseline.Width;x+=3){var c=baseline.GetPixel(x,y);baselineSamples++;if(c.R<120&&c.G>160&&c.B>160)baselineCyan++;if(c.R>160&&c.G<120&&c.B>160)baselineMagenta++;}}
                check("Synthetic recording source is rendered visible uncloaked and owned by the diagnostic process",visible && !iconic && owned && cloakResult==0 && cloaked==0 && baselineCyan>baselineSamples*.015 && baselineMagenta>baselineSamples*.015);
                evidence["recording-source"]=new{visible,iconic,owned,cloaked,cloakResult,window.IsActive,baselineCyanFraction=(double)baselineCyan/baselineSamples,baselineMagentaFraction=(double)baselineMagenta/baselineSamples};
                if(!visible || iconic || !owned || cloaked!=0)throw new InvalidOperationException("Synthetic recording HWND is not ready for safe capture.");
                var source=new CaptureSource(window.Title,null,handle,new Drawing.Rectangle(bounds.Left,bounds.Top,bounds.Right-bounds.Left,bounds.Bottom-bounds.Top));
                await recorder.Start(source,new CaptureRecordingOptions(true,30,false,false),path,CancellationToken.None);
                check("Native recorder starts only the owned synthetic HWND with both audio inputs off",recorder.IsRecording);
                for(int i=0;i<12;i++){label.Text="MayBi synthetic capture "+i;window.UpdateLayout();await Task.Delay(200);}
                await recorder.TogglePause();bool paused=recorder.IsPaused;await Task.Delay(180);await recorder.TogglePause();bool resumed=!recorder.IsPaused;
                label.Text="MayBi synthetic capture final";await Task.Delay(800);
                var result=await recorder.Stop();
                check("Native recording pause resume and stop release the owned output",paused && resumed && !recorder.IsRecording && result.Error==null);
                var file=await Windows.Storage.StorageFile.GetFileFromPathAsync(path);var shellVideo=await file.Properties.GetVideoPropertiesAsync();
                byte[] bytes=await File.ReadAllBytesAsync(path);
                bool header=bytes.Length>32 && Encoding.ASCII.GetString(bytes,4,4)=="ftyp";
                var clip=await Windows.Media.Editing.MediaClip.CreateFromFileAsync(file);var composition=new Windows.Media.Editing.MediaComposition();composition.Clips.Add(clip);
                // The optional shell property handler can return all zeroes on
                // a machine that still has a working Media Foundation decoder.
                // Read actual media properties from the clip opened by it.
                var video=clip.GetVideoEncodingProperties();var duration=clip.OriginalDuration;
                check("Windows media decoder opens a nonempty MP4 with video dimensions and positive duration",header && bytes.Length>1000 && video.Width>0 && video.Height>0 && duration.TotalMilliseconds>=500);
                var decoded=new List<object>();int confirmedFrames=0,startupConfirmedFrames=0;
                // The source is an opaque, already rendered diagnostic pattern.
                // Check the MP4's beginning explicitly; later good frames alone
                // cannot establish that startup capture is usable.
                var sampleTimes=new[]{.05,.25,.5,.9,duration.TotalSeconds*.55,duration.TotalSeconds*.85};
                foreach(double at in sampleTimes)
                {
                    using var frame=await composition.GetThumbnailAsync(TimeSpan.FromSeconds(at),320,180,Windows.Media.Editing.VideoFramePrecision.NearestFrame);
                    using var frameStream=frame.AsStreamForRead();using var frameImage=new Drawing.Bitmap(frameStream);
                    string framePath=Path.Combine(directory,"synthetic-recording-frame-"+at.ToString("0.000",System.Globalization.CultureInfo.InvariantCulture)+"s.png");frameImage.Save(framePath,Drawing.Imaging.ImageFormat.Png);
                    if(decoded.Count==0)frameImage.Save(Path.Combine(directory,"synthetic-recording-frame.png"),Drawing.Imaging.ImageFormat.Png);
                    int samples=0,bright=0,cyan=0,magenta=0;
                    for(int y=0;y<frameImage.Height;y+=3)for(int x=0;x<frameImage.Width;x+=3)
                    {var c=frameImage.GetPixel(x,y);samples++;if(c.R+c.G+c.B>300)bright++;if(c.R<120&&c.G>160&&c.B>160)cyan++;if(c.R>160&&c.G<120&&c.B>160)magenta++;}
                    bool content=frameImage.Width==320 && frameImage.Height==180 && bright>samples*.35 && cyan>samples*.015 && magenta>samples*.015;
                    if(content){if(decoded.Count<4)startupConfirmedFrames++;else confirmedFrames++;}
                    decoded.Add(new{atSeconds=at,frameImage.Width,frameImage.Height,brightFraction=(double)bright/samples,cyanFraction=(double)cyan/samples,magentaFraction=(double)magenta/samples,contentConfirmed=content,file=framePath});
                }
                check("Decoded MP4 starts with the rendered synthetic source at 0.05 0.25 0.5 and 0.9 seconds",startupConfirmedFrames==4);
                check("Decoded video really contains the synthetic cyan and magenta source in multiple frames",confirmedFrames>=2);
                composition.Clips.Clear();
                evidence["recording"]=new{file=path,bytes=bytes.Length,video.Width,video.Height,durationSeconds=duration.TotalSeconds,decodedFrames=decoded,confirmedFrames,startupConfirmedFrames,shellPropertyHandler=new{shellVideo.Width,shellVideo.Height,durationSeconds=shellVideo.Duration.TotalSeconds},recorder.UsedCompatibilityMode,paused,resumed,source="Owned opaque rendered active synthetic HWND only",systemAudio=false,microphone=false};
            }
            finally{if(recorder.IsRecording)try{await recorder.Stop();}catch{}recorder.Dispose();window.Close();}
        });

        await Probe("Native OCR",async()=>
        {
            using var image=new Drawing.Bitmap(1100,220);using(var graphics=Drawing.Graphics.FromImage(image))
            {graphics.Clear(Drawing.Color.White);using var font=new Drawing.Font("Arial",46,Drawing.FontStyle.Bold);graphics.DrawString("MAYBI TEST 12345",font,Drawing.Brushes.Black,new Drawing.PointF(32,65));}
            image.Save(Path.Combine(directory,"synthetic-ocr.png"),Drawing.Imaging.ImageFormat.Png);
            var languages=CaptureOcrService.Languages();string language=languages.FirstOrDefault(l=>l.Tag.StartsWith("en",StringComparison.OrdinalIgnoreCase))?.Tag??"auto";
            string text=await CaptureOcrService.Recognize(image,language,CancellationToken.None);
            File.WriteAllText(Path.Combine(directory,"synthetic-ocr.txt"),text);
            check("Windows OCR recognizes generated bitmap letters and digits without screen capture",text.Contains("MAYBI",StringComparison.OrdinalIgnoreCase) && text.Contains("12345",StringComparison.Ordinal));
            await Open("tools-ocr");Find<TextBox>("Recognized text").Text="Synthetic edited OCR text";Click(Button("Clear text"));await Settle();
            check("Real OCR editor and Clear action update the loaded inline editor",Find<TextBox>("Recognized text").Text.Length==0 && Host().CurrentRoute=="tools-ocr");
            Click(Button("Select text area…"));await Settle();
            check("Visual diagnostic OCR action keeps its screen capture guard",Diagnostics.Descendants(Host()).OfType<TextBlock>().Any(t=>t.Text==Localization.Text("Capture is disabled in visual diagnostics.")));
            evidence["ocr"]=new{text,language,installedLanguages=languages.Select(l=>l.Tag).ToArray(),source="Generated in-memory bitmap"};
        });

        await Probe("Floating note action lifecycle",async()=>
        {
            await Open("tools-note");var notes=tools.DesktopNotes;var before=notes.Document.Items.Select(n=>n.Id).ToHashSet();
            async Task<(FloatingNoteDocument State,long ElapsedMs)> WaitForNotes(Func<FloatingNoteDocument,bool> persisted)
            {
                // Production saves use a debounced Background dispatcher tick.
                // A fixed Delay resumes at a higher priority and can overtake
                // that tick after expensive layout. Await the actual disk state
                // while yielding below Background; never flush the service here.
                var elapsed=System.Diagnostics.Stopwatch.StartNew();using var deadline=new CancellationTokenSource(TimeSpan.FromSeconds(5));var state=app.Store.Load<FloatingNoteDocument>("floating-notes");
                while(!persisted(state) && elapsed.Elapsed<TimeSpan.FromSeconds(5))
                {
                    try
                    {
                        await Task.Delay(50,deadline.Token);
                        await app.Dispatcher.InvokeAsync(()=>{},System.Windows.Threading.DispatcherPriority.ContextIdle,deadline.Token);
                    }
                    catch(OperationCanceledException){break;}
                    state=app.Store.Load<FloatingNoteDocument>("floating-notes");
                }
                return(state,elapsed.ElapsedMilliseconds);
            }
            Click(Button("New floating note"));await Settle();var note=notes.Document.Items.Single(n=>!before.Contains(n.Id));
            try
            {
                var native=notes.Windows.Single(w=>w.NoteId==note.Id);var inline=Find<TextBox>("Note text");var context=Host().Navigation!;
                check("New floating note action creates a real visible owned desktop window",native.IsVisible && new WindowInteropHelper(native).Handle!=IntPtr.Zero);
                var editor=Diagnostics.Descendants(native).OfType<TextBox>().Single();editor.Text="MayBi synthetic note\nPersisted through the real editor.";
                var textSave=await WaitForNotes(state=>state.Items.Any(n=>n.Id==note.Id && n.Text==editor.Text));
                var saved=textSave.State.Items.FirstOrDefault(n=>n.Id==note.Id);
                check("Real floating editor debounce persists exact synthetic multiline text",saved?.Text==editor.Text && note.Text==editor.Text);
                check("External note edits update the existing inline editor without rebuilding its page",inline.Text==editor.Text && ReferenceEquals(inline,Find<TextBox>("Note text")) && ReferenceEquals(context,Host().Navigation));
                inline.Focus();inline.Select(6,9);int selectionStart=inline.SelectionStart,selectionLength=inline.SelectionLength;bool focused=inline.IsKeyboardFocused;
                var other=notes.Create();
                try
                {
                    await Settle();check("External note creation adds a live row while preserving the existing editor and selection",Diagnostics.Descendants(Host()).OfType<TextBox>().Count(t=>UI.Identity(t)=="Note text")==2 && inline.SelectionStart==selectionStart && inline.SelectionLength==selectionLength && (!focused || inline.IsKeyboardFocused));
                    var otherWindow=notes.Windows.Single(w=>w.NoteId==other.Id);Click(Diagnostics.Descendants(otherWindow).OfType<Button>().Single(b=>UI.Identity(b)=="Delete note"));await Settle();
                    check("External deletion removes only its row and preserves the remaining editor focus and selection",ReferenceEquals(inline,Find<TextBox>("Note text")) && inline.SelectionStart==selectionStart && inline.SelectionLength==selectionLength && (!focused || inline.IsKeyboardFocused) && ReferenceEquals(context,Host().Navigation));
                }
                finally{if(notes.Document.Items.Contains(other))notes.Delete(other);}
                var pin=Diagnostics.Descendants(native).OfType<Button>().Single(b=>UI.Identity(b)=="Keep note visible");Click(pin);
                var pinSave=await WaitForNotes(state=>state.Items.Any(n=>n.Id==note.Id && n.Pinned));
                bool persistedPin=pinSave.State.Items.Any(n=>n.Id==note.Id && n.Pinned);
                check("Real note pin action persists its state",note.Pinned && persistedPin);
                check("External pin action synchronizes the inline checkbox without losing the editor selection",Find<CheckBox>("Keep note visible").IsChecked==true && ReferenceEquals(inline,Find<TextBox>("Note text")) && inline.SelectionStart==selectionStart && inline.SelectionLength==selectionLength);
                bool visible=native.IsVisible,pinned=note.Pinned;
                Click(Diagnostics.Descendants(native).OfType<Button>().Single(b=>UI.Identity(b)=="Delete note"));
                var deleteSave=await WaitForNotes(state=>state.Items.All(n=>n.Id!=note.Id));
                bool persistedDelete=deleteSave.State.Items.All(n=>n.Id!=note.Id);
                check("Real note Delete closes the HWND and removes persisted document entry",!native.IsVisible && !notes.Windows.Any(w=>w.NoteId==note.Id) && persistedDelete);
                check("External deletion removes the stale inline editor and restores its empty state in place",!Diagnostics.Descendants(Host()).OfType<TextBox>().Any(t=>UI.Identity(t)=="Note text") && Diagnostics.Descendants(Host()).OfType<TextBlock>().Any(t=>t.Text==Localization.Text("No floating notes yet") && t.Visibility==Visibility.Visible) && ReferenceEquals(context,Host().Navigation));
                evidence["note"]=new{note.Id,text=saved?.Text,visible,pinned,persistedPin,persistedDelete,textSaveMs=textSave.ElapsedMs,pinSaveMs=pinSave.ElapsedMs,deleteSaveMs=deleteSave.ElapsedMs};
            }
            finally{if(notes.Document.Items.Contains(note))notes.Delete(note);}
        });

        await Probe("Event countdown actions",async()=>
        {
            await Open("tools-event");Find<TextBox>("Event name").Text="Synthetic event";Find<TextBox>("Time until event").Text="30";Find<ComboBox>("Event duration unit").SelectedIndex=0;
            Click(Button("Start event countdown"));await Settle();check("Real event Start persists and publishes the running countdown",tools.EventState.Countdown.Running && tools.ActivityRegistry.Ordered(s).Any(a=>a.Id=="event-countdown") && app.Store.Load<MayBiEventState>("tools-event").Name=="Synthetic event");
            Click(Button("Pause"));await Settle();check("Real event Pause freezes the countdown",!tools.EventState.Countdown.Running && tools.EventState.Countdown.Remaining(DateTimeOffset.UtcNow)>0);
            Click(Button("Resume"));await Settle();check("Real event Resume restarts the countdown",tools.EventState.Countdown.Running);
            // Diagnostics stop wall-clock timers. An elapsed start reaches the
            // exact production completion, notice and persistence code now.
            tools.StartEvent("Synthetic expired event",1,DateTimeOffset.UtcNow.AddSeconds(-2));
            check("Elapsed event reaches real completion and persists its pending acknowledgement",tools.EventState.CompletionPending && !tools.EventState.Countdown.Running && app.Store.Load<MayBiEventState>("tools-event").CompletionPending);
            evidence["event"]=new{expired=tools.EventState.CompletionPending,powerTimerArmed=app.PowerTimer.Due.HasValue};
            Click(Button("Cancel event"));await Settle();check("Real event Cancel removes the activity and pending completion",!tools.EventState.CompletionPending && tools.ActivityRegistry.Ordered(s).All(a=>a.Id!="event-countdown"));
        });

        await Probe("Native workspace positioning",async()=>
        {
            var window=new Window{Title="MayBi synthetic workspace position",Width=420,Height=240,Content=new TextBlock{Text="Synthetic workspace window",FontSize=24},ShowActivated=false};
            var service=new WorkspaceService(app.Store);SavedWorkspace? saved=null;
            try
            {
                window.Show();await Task.Delay(200);var handle=new WindowInteropHelper(window).Handle;
                var captured=WorkspaceService.Windows(hwnd=>hwnd==handle).Single();var entry=new WorkspaceApp{Path=captured.Path,Title=captured.Title};WorkspaceLayout.Capture(entry,captured.Normal,captured.Screen);
                saved=new SavedWorkspace{Name="Synthetic owned-window workspace",Apps=[entry]};service.Document.Items.Add(saved);service.Save();
                var loaded=app.Store.Load<WorkspaceDocument>("workspaces").Items.Single(w=>w.Id==saved.Id);
                var altered=new Rect(captured.Screen.Work.Left+32,captured.Screen.Work.Top+32,300,180);WorkspaceService.Place(handle,altered,false,captured.Screen);await Task.Delay(150);
                var restore=WorkspaceLayout.Restore(loaded.Apps.Single(),captured.Screen);bool placed=WorkspaceService.Place(handle,restore,false,captured.Screen);await Task.Delay(200);
                Native.GetWindowRect(handle,out var actual);bool matches=Math.Abs(actual.Left-restore.Left)<3 && Math.Abs(actual.Top-restore.Top)<3 && Math.Abs(actual.Right-actual.Left-restore.Width)<3 && Math.Abs(actual.Bottom-actual.Top-restore.Height)<3;
                check("Workspace native enumeration sees only the allowed owned synthetic HWND",captured.Handle==handle && captured.Title==window.Title);
                check("Persisted workspace geometry really restores the synthetic window through Win32",placed && matches);
                evidence["workspace"]=new{captured.Title,restored=matches,expected=restore,actual=new{actual.Left,actual.Top,actual.Right,actual.Bottom},scope="Native enumeration, document roundtrip, placement; external process launch intentionally excluded"};
            }
            finally{window.Close();if(saved!=null){service.Document.Items.Remove(saved);service.Save();}}
        });

        await Probe("Real phone loopback transfer",async()=>
        {
            byte[] payload=Encoding.UTF8.GetBytes("MayBi synthetic receiver payload\n"+new string('x',180000));string path=Path.Combine(directory,"synthetic-phone.txt");await File.WriteAllBytesAsync(path,payload);
            using var client=new HttpClient{Timeout=TimeSpan.FromSeconds(5)};using var transfer=new PhoneFileTransfer(path,TimeSpan.FromSeconds(20),true);
            using var invalid=await client.GetAsync(transfer.LoopbackUrl[..^1]+(transfer.LoopbackUrl[^1]=='a'?'b':'a'));
            using var traversal=await client.GetAsync($"http://127.0.0.1:{transfer.Port}/Windows/win.ini");
            string page=await client.GetStringAsync(transfer.LoopbackUrl);byte[] actual=await client.GetByteArrayAsync(transfer.LoopbackUrl+"/download");await Task.Delay(50);
            check("Actual phone HTTP listener rejects wrong capability and arbitrary paths",invalid.StatusCode==HttpStatusCode.NotFound && traversal.StatusCode==HttpStatusCode.NotFound);
            check("Actual phone receiver downloads exact generated bytes and reports completion",page.Contains("synthetic-phone.txt",StringComparison.Ordinal) && actual.SequenceEqual(payload) && transfer.Completed && transfer.Sent==payload.Length);
            transfer.Dispose();await Task.Delay(100);bool closed=false;try{await client.GetAsync(transfer.LoopbackUrl);}catch(HttpRequestException){closed=true;}
            check("Phone Cancel really closes the loopback listener",closed);
            using var expiry=new PhoneFileTransfer(path,TimeSpan.FromMilliseconds(100),true);await Task.Delay(250);bool expired=false;try{await client.GetAsync(expiry.LoopbackUrl);}catch(HttpRequestException){expired=true;}
            check("Phone expiry really closes the listener",expired);
            evidence["phone"]=new{sent=payload.Length,exactMatch=actual.SequenceEqual(payload),completed=transfer.Completed,closed,expired,binding="127.0.0.1 only; no LAN exposure"};
        });

        await Probe("Native selected-session ducking",async()=>
        {
            // A silent generated playback creates only this diagnostic process's
            // session. Never meter a microphone or change another process.
            using var output=new WaveOutEvent();output.Init(new SignalGenerator(44100,2){Gain=0}.ToWaveProvider());output.Play();await Task.Delay(350);
            using var enumerator=new MMDeviceEnumerator();using var device=enumerator.GetDefaultAudioEndpoint(DataFlow.Render,Role.Multimedia);
            var sessions=device.AudioSessionManager.Sessions;var allowed=new HashSet<string>();
            for(int i=0;i<sessions.Count;i++){using var session=sessions[i];if(session.GetProcessID==Environment.ProcessId)allowed.Add(session.GetSessionInstanceIdentifier);}
            var mixer=new AudioMixer();var own=mixer.Snapshot().Apps.Where(a=>a.Target.OutputId==device.ID && allowed.Contains(a.Target.SessionId)).ToArray();
            if(own.Length==0)throw new InvalidOperationException("No own silent playback session was exposed by Windows.");
            var target=own[0];double original=target.Volume;var policy=new DuckingPolicy();var levels=new List<double>();
            string? Write(MixerTarget id,double value)=>id==target.Target?mixer.Set(id,value,null):throw new InvalidOperationException("Foreign audio session rejected.");
            MixerSnapshot Snapshot()=>new([],mixer.Snapshot().Apps.Where(a=>a.Target==target.Target).ToArray(),[]);
            try
            {
                if(Write(target.Target,.8) is {} error)throw new InvalidOperationException(error);
                for(int i=0;i<5;i++){policy.Step(Snapshot(),.3,1000+i*100,[DuckingPolicy.AppKey(target)],.2,400,100,Write);levels.Add(Snapshot().Apps.Single().Volume);await Task.Delay(25);}
                check("Ducking actual Windows session volume descends smoothly to the configured level",levels.Count==5 && levels[0]<.8 && levels[0]>.2 && Math.Abs(levels[^1]-.2)<.02 && levels.Zip(levels.Skip(1),(a,b)=>b<=a+.001).All(v=>v));
                policy.Step(Snapshot(),0,2500,[DuckingPolicy.AppKey(target)],.2,100,100,Write);
                check("Synthetic silence restores the actual original session baseline",Math.Abs(Snapshot().Apps.Single().Volume-.8)<.02 && policy.HeldSessions==0);
                policy.Step(Snapshot(),.3,2600,[DuckingPolicy.AppKey(target)],.2,100,100,Write);policy.Restore(Snapshot(),Write);
                check("Ducking cancellation restores the actual selected session volume",Math.Abs(Snapshot().Apps.Single().Volume-.8)<.02 && policy.HeldSessions==0);
                evidence["ducking"]=new{levels,restored=Snapshot().Apps.Single().Volume,scope="Only diagnostic process session; generated peak values; no microphone access"};
            }
            finally{policy.Restore(Snapshot(),Write);Write(target.Target,original);output.Stop();}
        });

        await Probe("Other tools actions",async()=>
        {
            await Open("tools");Click(Diagnostics.Descendants(Host()).OfType<Button>().Single(b=>AutomationProperties.GetAutomationId(b)=="inline-tool-link:tools-warnings"));await Settle();
            var toggle=Find<CheckBox>("Low disk space");bool initial=s.SmartDiskWarnings;toggle.IsChecked=!initial;toggle.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));await Task.Delay(800);
            check("Real smart warning toggle updates and persists isolated settings inline",s.SmartDiskWarnings!=initial && app.Store.Load<Settings>("settings").SmartDiskWarnings==s.SmartDiskWarnings && Host().CurrentRoute=="tools-warnings");
            var cooldown=new SmartWarningCooldown();var now=DateTimeOffset.UtcNow;
            check("Warning reason cooldown suppresses repeats and later reopens",cooldown.Accept("synthetic:disk",now,TimeSpan.FromMinutes(1)) && !cooldown.Accept("synthetic:disk",now.AddSeconds(10),TimeSpan.FromMinutes(1)) && cooldown.Accept("synthetic:ram",now,TimeSpan.FromMinutes(1)) && cooldown.Accept("synthetic:disk",now.AddMinutes(2),TimeSpan.FromMinutes(1)));
            await Open("tools");Click(Diagnostics.Descendants(Host()).OfType<Button>().Single(b=>AutomationProperties.GetAutomationId(b)=="inline-tool-link:tools-activities"));await Settle();
            string kind=s.ActivityKindOrder[0];var enabled=Find<CheckBox>("Show "+MayBiTools.ActivityKindCaption(kind));bool was=s.ActivityEnabledKinds.Contains(kind);enabled.IsChecked=!was;enabled.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));await Task.Delay(800);
            check("Real activity visibility action persists the chosen kind inline",s.ActivityEnabledKinds.Contains(kind)!=was && app.Store.Load<Settings>("settings").ActivityEnabledKinds.Contains(kind)!=was && Host().CurrentRoute=="tools-activities");
            bool opened=false,canceled=false;var rows=new MayBiTools.ActivityRows();var activity=new MayBiActivity("fixture-event","Synthetic action","timer","00:01","Generated",()=>opened=true,()=>canceled=true,.5,1);rows.Update([activity]);
            var buttons=rows.Body.Children.OfType<Button>().ToArray();Click(buttons[0]);Click(buttons[1]);check("Real activity row Open and Cancel handlers invoke the current producer callbacks",opened && canceled);
            evidence["other"]=new{warningTogglePersisted=true,activityTogglePersisted=true,opened,canceled,warningObservation="Synthetic reason cooldown only; no private process enumeration or real resource warning injected"};
        });
        tools.CancelEvent();Host().Reset();await Settle();
        File.WriteAllText(Path.Combine(directory,"quick-access-operations-scope.txt"),"Native operations executed on generated content: HWND-only video without audio, bitmap-only OCR, note editor/save/pin/delete, event actions/completion, workspace enumeration/save/geometry/native placement, loopback-only file receiver, own-process silent audio session volume envelope. Workspace external launch, actual phone Wi-Fi receipt, microphone meter, physical screen/area selection and real machine warning sampling are deliberately untested. Visual diagnostic production capture guards remain enabled. No system power action or clipboard write performed.");
    }
    [DllImport("dwmapi.dll")] private static extern int DwmFlush();
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr window,int attribute,out int value,int size);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window,out uint processId);
}
