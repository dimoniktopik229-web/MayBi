using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
namespace MayBi;
internal static class UpdateTests
{
    private sealed class Fake(Func<HttpRequestMessage,CancellationToken,Task<HttpResponseMessage>> send):HttpMessageHandler
    {protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token)=>send(request,token);}
    private static string Release(string? version=null,string host="https://github.com/dimoniktopik229-web/MayBi",string name="MayBi-win-x64-Setup.exe"){version??=Stage3Diagnostics.Network.NextVersion(OfficialUpdates.InstalledVersion).ToString(3);return JsonSerializer.Serialize(new{tag_name="v"+version,html_url=host+"/releases/tag/v"+version,draft=false,prerelease=false,assets=new[]{new{name, browser_download_url=host+"/releases/download/v"+version+"/"+name,size=4},new{name="SHA256SUMS",browser_download_url=host+"/releases/download/v"+version+"/SHA256SUMS",size=100}}});}
    private static OfficialUpdates IsolatedUpdates(Store store,HttpMessageHandler? transport=null,Action<string,Version>? inspect=null)
        =>new(store,transport,inspect,Path.Combine(store.DirectoryPath,"updates"));
    internal static void Run(Action<string,Action> test)
    {
        static void Assert(bool pass){if(!pass)throw new Exception("Update fixture failed");}
        static void Reject(Action action){try{action();}catch(Exception ex) when(ex is System.Text.Json.JsonException or InvalidDataException or InvalidOperationException or UriFormatException or System.Collections.Generic.KeyNotFoundException){return;}throw new Exception("Invalid input accepted");}
        test("Updates accept newer stable and ignore equal/older releases",()=>{Assert(OfficialUpdates.Parse(Release("2.4.3"),new(2,4,2))?.Version==new Version(2,4,3));Assert(OfficialUpdates.Parse(Release("2.4.3"),new(2,4,3))==null && OfficialUpdates.Parse(Release("2.4.3"),new(3,0,0))==null);});
        test("Updates reject malformed host schema prerelease and wrong architecture assets",()=>
        {Reject(()=>OfficialUpdates.Parse("{}",new(2,4,2)));Reject(()=>OfficialUpdates.Parse(Release(host:"http://github.com/dimoniktopik229-web/MayBi"),new(2,4,2)));Reject(()=>OfficialUpdates.Parse(Release(host:"https://github.com.evil/dimoniktopik229-web/MayBi"),new(2,4,2)));Reject(()=>OfficialUpdates.Parse(Release(name:"MayBi-win-arm64-Setup.exe"),new(2,4,2)));Reject(()=>OfficialUpdates.Parse(Release().Replace("\"prerelease\":false","\"prerelease\":true"),new(2,4,2)));Reject(()=>OfficialUpdates.Parse(Release("2.4.3-beta"),new(2,4,2)));});
        test("Update diagnostic fixtures stay newer after release version bumps",()=>
        {
            foreach(var installed in new[]{new Version(2,4,3),new Version(2,5,0),new Version(3,0,0),OfficialUpdates.InstalledVersion})
            {
                using var network=new Stage3Diagnostics.Network(installed);using var client=new HttpClient(network);
                var release=OfficialUpdates.Parse(client.GetStringAsync(OfficialUpdates.Endpoint).GetAwaiter().GetResult(),installed);
                Assert(release!=null && release.Version==network.Version && release.Version>installed);
                string tag="v"+network.Version;Assert(release!.Tag==tag && release.Notes.AbsoluteUri==OfficialUpdates.Repository+"/releases/tag/"+tag && release.Setup.AbsoluteUri==OfficialUpdates.Repository+"/releases/download/"+tag+"/MayBi-win-x64-Setup.exe" && release.Checksums.AbsoluteUri==OfficialUpdates.Repository+"/releases/download/"+tag+"/SHA256SUMS");
            }
        });
        test("Pre-update preference backups restore with default update preference",()=>
        {
            string root=Path.Combine(Path.GetTempPath(),"MayBi-old-backup-"+Guid.NewGuid().ToString("N"));try{var store=new Store(root);string json=JsonSerializer.Serialize(new Settings{Width=333});var node=System.Text.Json.Nodes.JsonNode.Parse(json)!;node.AsObject().Remove("AutoCheckUpdates");File.WriteAllText(Path.Combine(root,"preference-backup.json"),node.ToJsonString());var settings=new Settings{AutoCheckUpdates=false};PreferenceReset.Restore(store,settings);Assert(settings.Width==333 && !settings.AutoCheckUpdates);}finally{Directory.Delete(root,true);}
        });
        test("Updates strict checksum parsing rejects duplicate missing and malformed hashes",()=>{string line=new string('A',64)+"  MayBi-win-x64-Setup.exe";Assert(OfficialUpdates.Checksum(line)==new string('A',64));Reject(()=>OfficialUpdates.Checksum(line+"\n"+line));Reject(()=>OfficialUpdates.Checksum("bad"));});
        void Fixture(string name,Action<Store> action)=>test(name,()=>{string path=Path.Combine(Path.GetTempPath(),"MayBi-update-test-"+Guid.NewGuid().ToString("N"));try{action(new Store(path));}finally{if(Directory.Exists(path))Directory.Delete(path,true);}});
        Fixture("MayBi blocks upstream update requests even when manually requested",store=>
        {
            foreach(string mode in new[]{"offline","timeout","rate","redirect"})
            {
                int calls=0;using var updates=IsolatedUpdates(store,new Fake((request,token)=>{calls++;if(mode=="offline")throw new HttpRequestException("offline");if(mode=="timeout")throw new TaskCanceledException();if(mode=="redirect")return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Found){Headers={Location=new Uri("https://evil.test/setup.exe")}});return Task.FromResult(new HttpResponseMessage(HttpStatusCode.TooManyRequests));}));
                updates.Check(true).GetAwaiter().GetResult();Assert(!updates.Busy && updates.Available==null && updates.VerifiedSetup==null && calls==0 && updates.Status==OfficialUpdates.DisabledMessage);
            }
        });
        test("Update helper fake installer waits verifies and surfaces failure without executing on timeout",()=>
        {
            int step=0;UpdateHandoff.Complete(()=>{Assert(step++==0);return true;},()=>Assert(step++==1),()=>{Assert(step++==2);return 0;});Assert(step==3);
            try{UpdateHandoff.Complete(()=>false,()=>throw new Exception("Must not verify"),()=>throw new Exception("Must not install"));throw new Exception("Timeout accepted");}catch(IOException){}
            try{UpdateHandoff.Complete(()=>true,()=>{},()=>7);throw new Exception("Failure accepted");}catch(IOException ex){Assert(ex.Message.Contains("7"));}
        });
        test("MayBi opens again after every failed update and restores files only when setup changed them",()=>
        {
            string Outcome(bool settled,bool changedBefore,Exception? restoreError=null,Exception? launchError=null)
            {
                string log="";bool changed=changedBefore;
                UpdateHandoff.ComeBack(settled,()=>changed,()=>{log+="restore ";if(restoreError!=null)throw restoreError;changed=false;},
                    ()=>{log+="launch ";if(launchError!=null)throw launchError;},()=>log+="discard ",_=>log+="logged ");
                return log.Trim();
            }
            Assert(Outcome(true,false)=="launch discard");                                                  // Windows prompt declined
            Assert(Outcome(true,true)=="restore launch discard");                                           // the new version did not start
            Assert(Outcome(true,true,new System.ComponentModel.Win32Exception(1223))=="restore logged launch"); // second prompt declined
            Assert(Outcome(false,true)=="launch");                                                          // setup is still running
            Assert(Outcome(true,true,new UpdateHandoff.RecoveryBlockedException("busy"))=="restore logged launch");
            Assert(Outcome(true,false,null,new IOException("launch"))=="launch logged discard");
        });
        test("Update waits for setup, reports its exit code and stops it only after the limit",()=>
        {
            static System.Diagnostics.Process Cmd(string arguments)=>System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd.exe",arguments){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true})!;
            using(var done=Cmd("/d /c exit 0"))UpdateHandoff.Await(done,TimeSpan.FromSeconds(30));
            using(var failed=Cmd("/d /c exit 7"))try{UpdateHandoff.Await(failed,TimeSpan.FromSeconds(30));throw new Exception("Failure accepted");}catch(IOException error){Assert(error.Message.Contains("7"));}
            using(var stuck=Cmd("/d")){try{UpdateHandoff.Await(stuck,TimeSpan.FromMilliseconds(300));throw new Exception("Timeout accepted");}catch(IOException error){Assert(error is not UpdateHandoff.RecoveryBlockedException);}Assert(stuck.HasExited);}
            Assert(UpdateHandoff.SetupLimit>InstallPrerequisites.Limit);
        });
        Fixture("Update closes only what still runs from the installed copy, after its grace time",store=>
        {
            string copy=Path.Combine(store.DirectoryPath,"MayBiCompanionFixture.exe");Directory.CreateDirectory(store.DirectoryPath);
            File.Copy(Path.Combine(Environment.SystemDirectory,"cmd.exe"),copy);
            using var companion=System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(copy,"/d"){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true})!;
            try
            {
                Assert(!UpdateHandoff.CloseCompanions(copy,false) && !companion.HasExited);
                Assert(UpdateHandoff.CloseCompanions(Path.Combine(store.DirectoryPath,"other","MayBiCompanionFixture.exe"),true) && !companion.HasExited);
                Assert(UpdateHandoff.CloseCompanions(copy,true) && companion.WaitForExit(5000) && UpdateHandoff.CloseCompanions(copy,false));
            }
            finally{if(!companion.HasExited){companion.Kill();companion.WaitForExit(5000);}}
        });
        test("Update sees an open MayBi media window of the same copy only",()=>
        {
            string copy=Path.Combine(Path.GetTempPath(),"MayBi-"+Guid.NewGuid().ToString("N"),"MayBi.exe");Assert(!LocalMediaRegistration.WindowOpen(copy));
            using(LocalMediaRegistration.HoldWindow(copy))Assert(LocalMediaRegistration.WindowOpen(copy.ToUpperInvariant()) && !LocalMediaRegistration.WindowOpen(copy+".other"));
            Assert(!LocalMediaRegistration.WindowOpen(copy));
        });
        test("Automatic update waits while nobody can answer the Windows prompt",()=>
        {
            var away=MayBiAutoUpdate.AwayAfter;
            Assert(MayBiAutoUpdate.CanStart(false,true,TimeSpan.Zero) && !MayBiAutoUpdate.CanStart(false,true,away));
            Assert(MayBiAutoUpdate.CanStart(false,false,TimeSpan.FromDays(2)) && !MayBiAutoUpdate.CanStart(true,false,TimeSpan.Zero));
        });
        test("Work that starts during any step of an update keeps MayBi open and ends the helper",()=>
        {
            // 0 is before the first step; 4 never comes, so the update goes on.
            for(int busyAfter=0;busyAfter<=4;busyAfter++)
            {
                int done=0,left=0,withdrawn=0,at=busyAfter;var gates=new TaskCompletionSource[]{new(),new(),new()};
                var steps=gates.Select(gate=>(Func<Task>)(async()=>{await gate.Task;done++;})).ToArray();
                var run=UpdateHandoff.Steps(()=>{if(done>=at)throw new UpdateHandoff.PostponedException();},()=>left++,()=>withdrawn++,steps);
                foreach(var gate in gates){Assert(left==0);gate.SetResult();}
                try{run.WaitAsync(TimeSpan.FromSeconds(10)).GetAwaiter().GetResult();Assert(at==4);}catch(UpdateHandoff.PostponedException){Assert(at<4);}
                Assert(done==Math.Min(at,3) && left==(at==4?1:0) && withdrawn==(at==4?0:1));
            }
            bool[] free=[true,false,false,false,false,false];bool May(bool[] s)=>MayBiAutoUpdate.MayRestart(s[0],s[1],s[2],s[3],s[4],s[5]);
            Assert(May(free));
            for(int i=0;i<free.Length;i++){var busy=free.ToArray();busy[i]=!busy[i];Assert(!May(busy));}
        });
        Fixture("An update that was only put off is tried again within the day and a failed one is not",store=>
        {
            Directory.CreateDirectory(store.DirectoryPath);string marker=Path.Combine(store.DirectoryPath,"attempt.txt");var version=new Version(2,26,8);
            bool Counted()=>MayBiAutoUpdate.Recent(marker,version,TimeSpan.FromHours(24),DateTimeOffset.UtcNow);
            void Attempt(Exception? error)=>MayBiAutoUpdate.Attempt(marker,version,()=>{Assert(Counted());return error==null?Task.CompletedTask:Task.FromException(error);}).GetAwaiter().GetResult();
            foreach(var later in new Exception[]{new UpdateHandoff.PostponedException(),new UpdateHandoff.OfferChangedException(),new UpdateHandoff.MediaWindowsOpenException()})
            {Attempt(later);Assert(!File.Exists(marker));}
            Assert(MayBiAutoUpdate.Mark(marker,new Version(2,26,7)));string before=File.ReadAllText(marker);
            Attempt(new UpdateHandoff.PostponedException());Assert(File.ReadAllText(marker)==before);
            try{Attempt(new IOException("copy"));throw new Exception("Failure hidden");}catch(IOException){}
            Assert(Counted());
            File.Delete(marker);Attempt(null);Assert(Counted());
        });
        Fixture("An unfinished update is recognised from its handoff and an installed one is not",store=>
        {
            Directory.CreateDirectory(store.DirectoryPath);string handoff=Path.Combine(store.DirectoryPath,"handoff.json");var installed=new Version(2,26,7);
            Assert(MayBiAutoUpdate.Unfinished(handoff,installed)==null);
            foreach(var (version,missed) in new[]{("2.26.8",true),("2.26.7",false),("",false)})
            {File.WriteAllText(handoff,JsonSerializer.Serialize(new UpdateHandoffData{Version=version}));Assert(MayBiAutoUpdate.Unfinished(handoff,installed)==(missed?new Version(2,26,8):null));}
            File.WriteAllText(handoff,"{");Assert(MayBiAutoUpdate.Unfinished(handoff,installed)==null);
        });
        test("Updates inspect actual published x64 file version and reject mismatch without executing it",()=>
        {OfficialUpdates.InspectSetup(Environment.ProcessPath!,OfficialUpdates.InstalledVersion);Reject(()=>OfficialUpdates.InspectSetup(Environment.ProcessPath!,new Version(99,0,0)));});
        test("Update duplicate install handoff is excluded until completion",()=>
        {try{Assert(UpdateHandoff.TryBegin() && !UpdateHandoff.TryBegin());}finally{UpdateHandoff.End();}try{Assert(UpdateHandoff.TryBegin());}finally{UpdateHandoff.End();}});
        test("Update helper rejects downgrade malformed version and arbitrary executable handoffs",()=>
        {
            var data=new UpdateHandoffData{ProcessId=42,StartedUtcTicks=DateTime.UtcNow.Ticks,InstalledPath=Path.Combine(Installer.InstallDirectory,"MayBi.exe"),Hash=new string('A',64),Version="99.0.0"};Assert(UpdateHandoff.Validate(data)==new Version(99,0,0));
            foreach(string version in new[]{"2.4.2","1.0.0","99.0.0-beta",""}){data.Version=version;try{UpdateHandoff.Validate(data);throw new Exception("Invalid handoff accepted");}catch(IOException){}}
            data.Version="99.0.0";data.InstalledPath=Path.Combine(Path.GetTempPath(),"other.exe");try{UpdateHandoff.Validate(data);throw new Exception("Arbitrary handoff accepted");}catch(IOException){}
        });
        test("Update handoff exact PID start time path portable guard and backup failure",()=>
        {
            string path=Path.Combine(Installer.InstallDirectory,"MayBi.exe");var data=new UpdateHandoffData{ProcessId=42,StartedUtcTicks=123,InstalledPath=path};Assert(UpdateHandoff.SameProcess(data,42,123,path));Assert(!UpdateHandoff.SameProcess(data,43,123,path) && !UpdateHandoff.SameProcess(data,42,124,path) && !OfficialUpdates.IsInstalled(Path.Combine(Path.GetTempPath(),"MayBi.exe")));int saves=0;try{UpdateHandoff.Flush(()=>saves++,()=>throw new IOException("backup failure"),()=>saves++);}catch(IOException){}Assert(saves==1);
        });
    }
}
