using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;

namespace MayBi;

internal static class DesktopToolsTests
{
    internal static void Run(Action<string,bool> check)
    {
        FloatingNoteZoneTests.Run(check);
        DesktopIconLayoutTests.Run(check);
        var left=new DesktopScreen("stable-left","DISPLAY2",new(-2560,0,2560,1400),new(-2560,0,2560,1440),1.5);
        var main=new DesktopScreen("stable-main","DISPLAY1",new(0,40,1920,1040),new(0,0,1920,1080),1,true);
        var saved=new WorkspaceApp{Monitor=left.Id,X=.5,Y=.2,Width=.4,Height=.6,Maximized=true};
        var onLeft=WorkspaceLayout.Restore(saved,left);
        check("Workspace synthetic second monitor preserves negative origin",onLeft.Left<0&&left.Work.Contains(onLeft));
        var captured=new WorkspaceApp();WorkspaceLayout.Capture(captured,onLeft,left);
        var roundTrip=WorkspaceLayout.Restore(captured,left);
        check("Workspace relative physical bounds survive mixed DPI round trip",Close(onLeft,roundTrip));
        var fallback=WorkspaceLayout.Target(saved.Monitor,new[]{main});var onMain=WorkspaceLayout.Restore(saved,fallback);
        check("Disconnected display falls back to primary without offscreen window",fallback.Id==main.Id&&main.Work.Contains(onMain));
        saved.X=-99;saved.Y=99;saved.Width=999;saved.Height=999;
        check("Workspace corrupt or obsolete geometry clamps to work area",main.Work.Contains(WorkspaceLayout.Restore(saved,main)));
        saved.Width=double.NaN;check("Nonfinite workspace geometry returns safe work area",WorkspaceLayout.Restore(saved,main)==main.Work);
        check("Workspace launch rejects shell commands and UNC",!WorkspaceService.SafeLaunch("cmd.exe /c calc")&&!WorkspaceService.SafeLaunch("javascript:alert(1)")&&!WorkspaceService.SafeLaunch("file:///C:/Windows/System32/cmd.exe")&&!WorkspaceService.SafeLaunch("\\\\server\\app.exe"));
        check("User chosen supported URI is accepted without shell arguments",WorkspaceService.SafeLaunch("https://example.org/path?q=a%20b")&&WorkspaceService.SafeLaunch("spotify:album:test"));
        ShortcutMatching(check);
        var changingWorkspace=new SavedWorkspace{Apps=Enumerable.Range(0,45).Select(i=>new WorkspaceApp{Path="Synthetic"+i+".exe",Title="Window "+i,Monitor=left.Id,X=.2,Y=.3,Width=.4,Height=.5,Maximized=true}).ToList()};
        var restoreItems=WorkspaceService.RestoreItems(changingWorkspace);changingWorkspace.Apps[0].Path="Changed.exe";changingWorkspace.Apps[0].X=.9;changingWorkspace.Apps.Clear();
        check("Workspace restore snapshots at most forty apps before background work",restoreItems.Length==40&&restoreItems[0].Path=="Synthetic0.exe"&&restoreItems[^1].Path=="Synthetic39.exe");
        var first=new WorkspaceService.WindowInfo(new IntPtr(1),"C:\\fixture.exe","First window",main.Work,false,main);
        var second=new WorkspaceService.WindowInfo(new IntPtr(2),"C:\\fixture.exe","Second window",main.Work,false,main);
        check("Workspace restores the exact saved title and does not reuse consumed handles",
            WorkspaceService.PickWindow([first,second],"C:\\FIXTURE.EXE","Second window",new HashSet<IntPtr>())==second&&
            WorkspaceService.PickWindow([first,second],"C:\\fixture.exe","Second window",new HashSet<IntPtr>{second.Handle})==first);
        check("Editing workspace during restore preserves captured geometry and launch identity",restoreItems[0].X==.2&&restoreItems[0].Y==.3&&restoreItems[0].Width==.4&&restoreItems[0].Height==.5&&restoreItems[0].Monitor==left.Id&&restoreItems[0].Title=="Window 0"&&restoreItems[0].Maximized);
        var note=MayFinderMonitoringPlacement.Restore(left.Work,left.Scale,FloatingNoteWindow.NoteSize,new(){Monitor=left.Id,X=.9,Y=.7});
        check("Floating note uses bounded negative-origin mixed-DPI placement",left.Work.Contains(note));
        var edge=MayFinderMonitoringHide.Plan(left.Bounds,new(-2560,400,420,315),1.5,FloatingNoteWindow.NoteSize);
        var center=MayFinderMonitoringHide.Plan(main.Bounds,new(600,400,280,210),1,FloatingNoteWindow.NoteSize);
        check("Floating note reuses physical-edge tuck and complete center fade",edge.Mode==MonitoringPinHideMode.Left&&center.Mode==MonitoringPinHideMode.Fade);
        var snapped=MayFinderMonitoringPlacement.ClampAndSnap(main.Work,1,FloatingNoteWindow.NoteSize,new(23,70),true,16);
        check("Floating note grid shares monitoring widget step",snapped.X==16&&snapped.Y==72);
        Ducking(check);
        var refresh=new DesktopAppRefreshState();
        var offscreen=refresh.Begin();
        check("Ducking app list ignores results before the page is loaded",!refresh.CanApply(offscreen));
        refresh.Load();var earlier=refresh.Begin();var latest=refresh.Begin();
        check("Ducking app list accepts only its most recent requested snapshot",!refresh.CanApply(earlier)&&refresh.CanApply(latest));
        refresh.Unload();
        check("Ducking app list ignores a snapshot after the page unloads",!refresh.CanApply(latest));
        refresh.Load();var reloaded=refresh.Begin();
        check("Ducking app list does not revive old snapshots after reloading the same visual",!refresh.CanApply(latest)&&refresh.CanApply(reloaded));
        try{Task.Run(()=>PhoneLoopback(check)).GetAwaiter().GetResult();}catch(Exception ex){check("Phone loopback fixture: "+ex.GetType().Name,false);}
    }
    private static bool Close(Rect a,Rect b)=>Math.Abs(a.X-b.X)<.01&&Math.Abs(a.Y-b.Y)<.01&&Math.Abs(a.Width-b.Width)<.01&&Math.Abs(a.Height-b.Height)<.01;
    private static void ShortcutMatching(Action<string,bool> check)
    {
        string folder=Path.Combine(Path.GetTempPath(),"MayBi-workspace-link-fixture-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(folder);
        string target=Path.Combine(folder,"SyntheticTarget.exe"),shortcut=Path.Combine(folder,"Synthetic.lnk");File.WriteAllBytes(target,[77,90]);
        try
        {
            var result=ShellWorker.Run(()=>
            {
                object? shell=null,link=null;
                try
                {
                    shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")!);link=((dynamic)shell!).CreateShortcut(shortcut);
                    ((dynamic)link).TargetPath=target;((dynamic)link).Arguments="--synthetic-fixture \"text with spaces\"";((dynamic)link).Save();
                    string? matched=WorkspaceService.MatchExecutable(shortcut);
                    return(Matched:matched,Arguments:(string)((dynamic)link).Arguments,Read:WorkspaceService.ShortcutArguments(shortcut));
                }
                finally{ShellWorker.Release(link);ShellWorker.Release(shell);}
            }).GetAwaiter().GetResult();
            check("Workspace native shortcut read resolves its selected local executable for HWND matching, and its arguments",string.Equals(result.Matched,target,StringComparison.OrdinalIgnoreCase)&&result.Read==result.Arguments);
            var start=WorkspaceService.LaunchInfo(shortcut);
            check("Workspace launches original chosen shortcut without reconstructing its arguments",start.FileName==shortcut&&start.UseShellExecute&&start.Arguments.Length==0&&start.ArgumentList.Count==0&&result.Arguments=="--synthetic-fixture \"text with spaces\"");
            check("Workspace shortcut target policy rejects UNC and unsupported target types",WorkspaceService.MatchExecutable(shortcut,_=>"\\\\server\\app.exe")==null&&WorkspaceService.MatchExecutable(shortcut,_=>"//server/app.exe")==null&&WorkspaceService.MatchExecutable(shortcut,_=>"https://example.org/")==null&&WorkspaceService.MatchExecutable(shortcut,_=>Path.Combine(folder,"missing.exe"))==null);
        }
        catch(Exception ex){check("Workspace shortcut fixture: "+ex.GetType().Name,false);}
        finally{if(Path.GetFullPath(folder).StartsWith(Path.GetFullPath(Path.GetTempPath()),StringComparison.OrdinalIgnoreCase))Directory.Delete(folder,true);}
    }
    private sealed class FakeAudio:IDuckingAudio
    {
        internal readonly List<MixerItem> Apps=[];internal readonly List<(MixerTarget,double)> Writes=[];
        internal bool ListFails,WriteFails;
        public MixerSnapshot Snapshot()=>ListFails?new([],[],["Audio unavailable"]):new([],Apps.ToArray(),[]);
        public double CapturePeak()=>0;
        public string? Set(MixerTarget target,double volume){if(WriteFails)return "busy";int i=Apps.FindIndex(a=>a.Target==target);if(i<0)return "gone";Apps[i]=Apps[i] with{Volume=volume};Writes.Add((target,volume));return null;}
    }
    private static void Ducking(Action<string,bool> check)
    {
        var music=new MixerItem(new(MixerScope.Apps,"speakers","music"),"Music","Speakers",.8,false,"C:\\fixture\\music.exe");
        var other=new MixerItem(new(MixerScope.Apps,"speakers","call"),"Call","Speakers",.7,false,"C:\\fixture\\call.exe");
        var quiet=new MixerItem(new(MixerScope.Apps,"speakers","quiet"),"Quiet","Speakers",.1,false,"C:\\fixture\\quiet.exe");
        var fake=new FakeAudio();fake.Apps.AddRange([music,other,quiet]);var policy=new DuckingPolicy();string[] selected=[music.ProcessPath!,quiet.ProcessPath!];
        check("Silence does not list the programs that play sound",!policy.NeedsSessions(0,50)&&policy.NeedsSessions(.1,50));
        policy.Step(fake.Snapshot(),.1,100,selected,.2,400,100,fake.Set);
        check("Ducking keeps watching while music is turned down",policy.NeedsSessions(0,5000));
        check("Ducking first transition is smooth and touches only selected session",fake.Writes.Count==1&&fake.Writes[0].Item1==music.Target&&Math.Abs(fake.Apps[0].Volume-.6)<.001&&fake.Apps[1].Volume==.7);
        for(int n=1;n<=4;n++)policy.Step(fake.Snapshot(),.1,100+n*100,selected,.2,400,100,fake.Set);
        check("Ducking lowers baseline 80 percent to absolute target 20 percent",Math.Abs(fake.Apps[0].Volume-.2)<.001);
        check("Ducking never raises a selected session already below the target",Math.Abs(fake.Apps[2].Volume-.1)<.001&&fake.Writes.All(w=>w.Item1!=quiet.Target));
        // User halves the already ducked session: restoration must retain their adjustment.
        fake.Apps[0]=fake.Apps[0] with{Volume=.1};policy.Step(fake.Snapshot(),.1,600,selected,.2,400,100,fake.Set);
        check("Ducking does not fight a manual edit during the current speech burst",Math.Abs(fake.Apps[0].Volume-.1)<.001);
        policy.Restore(fake.Snapshot(),fake.Set);
        check("Ducking restore respects manual session volume changes",Math.Abs(fake.Apps[0].Volume-.4)<.001&&fake.Apps[1].Volume==.7);
        policy.Step(fake.Snapshot(),.1,1000,selected,.2,100,100,fake.Set);
        policy.Step(fake.Snapshot(),0,2000,selected,.2,100,100,fake.Set);
        check("Quiet microphone restores saved volume",Math.Abs(fake.Apps[0].Volume-.4)<.001&&policy.HeldSessions==0);
        policy.Step(fake.Snapshot(),.1,2100,selected,.2,100,100,fake.Set);
        policy.Step(fake.Snapshot(),.1,2200,[],.2,100,100,fake.Set);
        check("Deselecting app restores only its own session",Math.Abs(fake.Apps[0].Volume-.4)<.001&&fake.Writes.All(w=>w.Item1.Scope==MixerScope.Apps&&w.Item1==music.Target));
        policy.Step(fake.Snapshot(),.1,2300,selected,.2,100,100,fake.Set);fake.Apps.Clear();policy.Restore(fake.Snapshot(),fake.Set);
        check("Device loss or ended session releases ducking state",policy.HeldSessions==0);
        DuckingErrors(check);
    }
    private static void DuckingErrors(Action<string,bool> check)
    {
        var music=new MixerItem(new(MixerScope.Apps,"speakers","music"),"Music","Speakers",.8,false,"C:\\fixture\\music.exe");string[] selected=[music.ProcessPath!];
        long now=0;
        void Step(DuckingPolicy policy,FakeAudio audio,double peak,int passes=1){for(int n=0;n<passes;n++){now+=100;policy.Step(audio.Snapshot(),peak,now,selected,.2,400,100,audio.Set);}}
        (DuckingPolicy Policy,FakeAudio Audio) Ducked(){var audio=new FakeAudio();audio.Apps.Add(music);var policy=new DuckingPolicy();now+=5000;Step(policy,audio,.1,5);return (policy,audio);}
        bool At(FakeAudio audio,double volume)=>Math.Abs(audio.Apps[0].Volume-volume)<.001;
        var (lost,mixer)=Ducked();bool low=At(mixer,.2);
        mixer.ListFails=true;Step(lost,mixer,0,20);bool kept=lost.NeedsSessions(0,now+60000);
        mixer.ListFails=false;Step(lost,mixer,0,20);
        check("A mixer error does not leave the music quiet",low&&kept&&At(mixer,.8)&&lost.HeldSessions==0);
        (lost,mixer)=Ducked();mixer.WriteFails=true;Step(lost,mixer,0,20);kept=lost.HeldSessions==1&&At(mixer,.2);
        mixer.WriteFails=false;Step(lost,mixer,0,20);
        check("A failed volume write keeps the original level for the next try",kept&&At(mixer,.8)&&lost.HeldSessions==0);
        (lost,mixer)=Ducked();
        string? Late(MixerTarget target,double volume){mixer.Set(target,volume);return "busy";}
        for(int n=0;n<12;n++){now+=100;lost.Step(mixer.Snapshot(),0,now,selected,.2,400,100,Late);}
        Step(lost,mixer,0,5);
        check("A write that reports an error but arrives is not taken for a change by the person",At(mixer,.8)&&lost.HeldSessions==0);
        (lost,mixer)=Ducked();mixer.ListFails=true;bool waits=!lost.Restore(mixer.Snapshot(),mixer.Set)&&At(mixer,.2);
        mixer.ListFails=false;mixer.WriteFails=true;waits&=!lost.Restore(mixer.Snapshot(),mixer.Set);
        mixer.WriteFails=false;
        check("Turning ducking off tries again until the original level is back",waits&&lost.Restore(mixer.Snapshot(),mixer.Set)&&At(mixer,.8)&&lost.HeldSessions==0);
        (lost,mixer)=Ducked();mixer.ListFails=true;Step(lost,mixer,0,5);mixer.ListFails=false;
        mixer.Apps[0]=music with{Target=music.Target with{SessionId="music again"},Volume=.3};Step(lost,mixer,0,5);
        check("A new session never gets the level of the one before it",At(mixer,.3)&&lost.HeldSessions==0);
        foreach(double chosen in new[]{.5,.8})
        {
            (lost,mixer)=Ducked();mixer.ListFails=true;Step(lost,mixer,0,5);mixer.ListFails=false;
            mixer.Apps[0]=mixer.Apps[0] with{Volume=chosen};Step(lost,mixer,0,5);
            check("A level the person sets while the mixer is away stays: "+chosen.ToString(System.Globalization.CultureInfo.InvariantCulture),At(mixer,chosen)&&lost.HeldSessions==0);
        }
        (lost,mixer)=Ducked();mixer.ListFails=true;Step(lost,mixer,0,DuckingPolicy.MissLimit);bool still=lost.HeldSessions==1;Step(lost,mixer,0);
        check("A session that stays out of reach is given up after a limit",still&&lost.HeldSessions==0&&!lost.NeedsSessions(0,now+60000));
    }
    private static async Task PhoneLoopback(Action<string,bool> check)
    {
        // The phone pages follow the UI language; these assertions check the Russian page.
        Localization.Configure(new Settings{UiLanguage="ru"});
        try{await PhoneLoopbackCore(check);}
        finally{Localization.Configure(new Settings());}
    }
    private static async Task PhoneLoopbackCore(Action<string,bool> check)
    {
        string folder=Path.Combine(Path.GetTempPath(),"MayBi-phone-fixture-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(folder);string path=Path.Combine(folder,"synthetic.txt");
        byte[] payload=Encoding.UTF8.GetBytes("MayBi isolated synthetic transfer fixture — no user files.");await File.WriteAllBytesAsync(path,payload);
        try
        {
            using var client=new HttpClient{Timeout=TimeSpan.FromSeconds(5)};using var transfer=new PhoneFileTransfer(path,TimeSpan.FromSeconds(30),true);
            var invalid=await client.GetAsync(new Uri(transfer.LoopbackUrl[..^1]+(transfer.LoopbackUrl[^1]=='a'?'b':'a')));
            check("Phone capability rejects wrong token",invalid.StatusCode==HttpStatusCode.NotFound);invalid.Dispose();
            var traversal=await client.GetAsync($"http://127.0.0.1:{transfer.Port}/Windows/win.ini");check("Phone receiver cannot request arbitrary file paths",traversal.StatusCode==HttpStatusCode.NotFound);traversal.Dispose();
            using var pageResponse=await client.GetAsync(transfer.LoopbackUrl);string page=await pageResponse.Content.ReadAsStringAsync();
            check("Phone receiver exposes selected synthetic filename, size and explicit browser download",page.Contains("synthetic.txt",StringComparison.Ordinal)&&page.Contains($"href=\"{new Uri(transfer.LoopbackUrl).AbsolutePath}/download\"",StringComparison.Ordinal)&&page.Contains($"{payload.Length} Б",StringComparison.Ordinal)&&page.Contains("загрузках браузера",StringComparison.Ordinal)&&!page.Contains("<script",StringComparison.OrdinalIgnoreCase));
            check("Phone receiver page blocks remote content and referrers",pageResponse.Headers.TryGetValues("Content-Security-Policy",out var policies)&&policies.Any(p=>p.Contains("default-src 'none'",StringComparison.Ordinal))&&pageResponse.Headers.TryGetValues("Referrer-Policy",out var referrers)&&referrers.Contains("no-referrer"));
            string encodedPage=PhoneTransferPages.Download("unsafe<file>&.txt",0,"/fixture/download",DateTimeOffset.Now);
            check("Phone receiver page encodes untrusted names as text",encodedPage.Contains("unsafe&lt;file&gt;&amp;.txt",StringComparison.Ordinal)&&!encodedPage.Contains("unsafe<file>&.txt",StringComparison.Ordinal));
            byte[] received=await client.GetByteArrayAsync(transfer.LoopbackUrl+"/download");
            for(int i=0;i<10&&!transfer.Completed;i++)await Task.Delay(10);
            check("Phone loopback serves exact selected payload with completed progress",received.SequenceEqual(payload)&&transfer.Sent==payload.Length&&transfer.Completed&&transfer.IsActive);
            transfer.Dispose();await Task.Delay(100);
            bool canceled=false;try{await client.GetAsync(transfer.LoopbackUrl);}catch(HttpRequestException){canceled=true;}check("Phone cancel closes listener",canceled&&!transfer.IsActive);
            using var expires=new PhoneFileTransfer(path,TimeSpan.FromMilliseconds(100),true);bool expired=false;
            // The expiry timer can run late on a loaded machine, so wait for the listener to close instead of a fixed delay.
            for(var waited=System.Diagnostics.Stopwatch.StartNew();!expired&&waited.Elapsed<TimeSpan.FromSeconds(10);)
            {await Task.Delay(100);try{using var _=await client.GetAsync(expires.LoopbackUrl);}catch(HttpRequestException){expired=true;}}
            check("Phone receiver expiry closes listener",expired&&!expires.IsActive);
            await PhoneDownloadInterruption(folder,check);
        }
        finally{try{Directory.Delete(folder,true);}catch{}}
    }

    private static async Task PhoneDownloadInterruption(string folder,Action<string,bool> check)
    {
        string path=Path.Combine(folder,"interruption-fixture.bin");
        using(var file=File.Create(path))file.SetLength(32*1024*1024);
        using var transfer=new PhoneFileTransfer(path,TimeSpan.FromSeconds(30),true);
        async Task Interrupt(bool cancelSharing)
        {
            var started=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var interrupted=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            void Changed()
            {
                if(transfer.State==PhoneDownloadState.Sending)started.TrySetResult(true);
                else if(transfer.State==PhoneDownloadState.Interrupted)interrupted.TrySetResult(true);
            }
            transfer.Changed+=Changed;
            try
            {
                using var phone=new TcpClient{ReceiveBufferSize=1024};
                await phone.ConnectAsync(IPAddress.Loopback,transfer.Port);
                var stream=phone.GetStream();string route=new Uri(transfer.LoopbackUrl).AbsolutePath+"/download";
                await stream.WriteAsync(Encoding.ASCII.GetBytes($"GET {route} HTTP/1.1\r\nHost: localhost\r\nConnection: close\r\n\r\n"));
                await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
                if(cancelSharing)transfer.Dispose();
                else{phone.LingerState=new LingerOption(true,0);phone.Close();}
                await interrupted.Task.WaitAsync(TimeSpan.FromSeconds(5));
                check(cancelSharing?"Stopping an active download ends transfer and listener":"Disconnected phone ends progress but leaves the sharing link available",!transfer.Completed&&transfer.State==PhoneDownloadState.Interrupted&&transfer.IsActive!=cancelSharing);
            }
            finally{transfer.Changed-=Changed;}
        }
        await Interrupt(false);
        await Interrupt(true);
    }
}
