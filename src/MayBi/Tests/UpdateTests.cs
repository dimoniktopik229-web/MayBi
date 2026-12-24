using System;
using System.IO;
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
