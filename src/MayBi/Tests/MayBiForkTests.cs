using System;
using System.IO;
using System.Net.Http;
using System.Net;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace MayBi;

internal static class MayBiForkTests
{
    private sealed class RejectNetwork : HttpMessageHandler
    {
        internal int Calls;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token)
        {Calls++;throw new Exception("The disabled updater attempted network access.");}
    }

    internal static void Run(Action<string,Action> test)
    {
        static void Assert(bool pass){if(!pass)throw new Exception("MayBi fork assertion failed.");}
        void Fixture(string name,Action<string> action)=>test(name,()=>
        {
            string root=Path.Combine(Path.GetTempPath(),"MayBi-fork-test-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try{action(root);}finally{Directory.Delete(root,true);}
        });
        Fixture("MayBi default profile never imports or changes other applications' data",root=>
        {
            foreach(string name in new[]{"OtherApp","LumaIsland"})
            {Directory.CreateDirectory(Path.Combine(root,name));File.WriteAllText(Path.Combine(root,name,"settings.json"),"{\"Width\":301}");}
            var store=new Store(null,root);
            Assert(store.DirectoryPath==Path.Combine(root,"MayBi") && store.Warning==null);
            var settings=store.Load<Settings>("settings");Assert(settings.Width==400);
            settings.Width=333;store.Save("settings",settings);
            Assert(new Store(null,root).Load<Settings>("settings").Width==333);
            foreach(string name in new[]{"OtherApp","LumaIsland"})
                Assert(File.ReadAllText(Path.Combine(root,name,"settings.json"))=="{\"Width\":301}" && Directory.GetFiles(Path.Combine(root,name)).Length==1);
        });
        Fixture("MayBi blocks automatic manual and download update requests without network or staging files",root=>
        {
            var store=new Store(root);var network=new RejectNetwork();
            using var updates=new OfficialUpdates(store,network,stagingDirectory:Path.Combine(root,"updates"));
            updates.Check(false,true,true).GetAwaiter().GetResult();
            updates.Check(true,true,true).GetAwaiter().GetResult();
            updates.Download().GetAwaiter().GetResult();
            Assert(network.Calls==0 && !updates.Busy && updates.Available==null && updates.VerifiedSetup==null);
            Assert(updates.Status==OfficialUpdates.DisabledMessage && !File.Exists(Path.Combine(root,"update-state.json")) && !Directory.Exists(Path.Combine(root,"updates")));
        });
        test("MayBi imported update preferences remain disabled",()=>
        {
            var settings=new Settings{AutoCheckUpdates=true,AutoDownloadUpdates=true};settings.Normalize();
            Assert(!settings.AutoCheckUpdates && !settings.AutoDownloadUpdates && !OfficialUpdates.Enabled);
        });
        Fixture("MayBi announces each release once, keeps notes on network failure and retries manually",root=>
        {
            var identity=MayBiReleaseIdentity.TryCreate("dimoniktopik229-web/MayBi-Releases")!;
            using var feed=new MayBiReleaseFeed(identity,new(2,26,1),Path.Combine(root,"check"),new ReleaseNetwork(identity));
            int notices=0;feed.UpdateAvailable+=_=>notices++;
            for(int i=0;i<3;i++)feed.Check(true).GetAwaiter().GetResult();
            Assert(notices==1 && feed.Available?.Version==new Version(2,26,2));
            Assert(feed.Available?.Notes=="## Wallpapers\n- Fixed rotation.");
            Assert(feed.Available?.Installer?.Size==42);
            Assert(feed.Status=="Could not check MayBi releases. Try again later.");
        });
        Fixture("A release check answered after the channel changed offers nothing and asks again for the chosen channel",root=>
        {
            var identity=MayBiReleaseIdentity.TryCreate("dimoniktopik229-web/MayBi-Releases")!;
            var beta=new Version(3,0,1);var stable=new Version(3,0,0);
            foreach(bool toBeta in new[]{false,true})
            foreach(bool manual in new[]{false,true})
            foreach(bool honoursCancel in new[]{false,true})
            {
                var network=new ChannelNetwork(identity,honoursCancel);
                bool trial=!toBeta;
                using var feed=new MayBiReleaseFeed(identity,new(2,26,1),Path.Combine(root,"channel"),network){Trial=()=>trial};
                var notices=new System.Collections.Generic.List<Version>();var installs=new System.Collections.Generic.List<Version?>();
                feed.UpdateAvailable+=release=>notices.Add(release.Version);feed.BackgroundReleaseChecked+=()=>installs.Add(feed.Available?.Version);
                var late=feed.Check(manual);Assert(feed.Busy && network.Asked.Count==1);
                trial=toBeta;
                feed.Check(true).GetAwaiter().GetResult();          // what App does on a new channel
                network.First.TrySetResult();late.WaitAsync(TimeSpan.FromSeconds(10)).GetAwaiter().GetResult();
                var chosen=toBeta?beta:stable;
                Assert(network.Asked.Count==2 && network.Asked[1]==(toBeta?identity.HistoryEndpoint:identity.Endpoint));
                Assert(!feed.Busy && feed.Available?.Version==chosen && feed.LastChecked!=null);
                Assert(notices.Count==1 && notices[0]==chosen);
                Assert(manual?installs.Count==0:installs.Count==1 && installs[0]==chosen);
            }
        });
        Fixture("Switching the channel there and back during a check still ends with an answer",root=>
        {
            var identity=MayBiReleaseIdentity.TryCreate("dimoniktopik229-web/MayBi-Releases")!;
            var network=new ChannelNetwork(identity,true);bool trial=true;
            using var feed=new MayBiReleaseFeed(identity,new(2,26,1),Path.Combine(root,"twice"),network){Trial=()=>trial};
            var late=feed.Check();
            foreach(bool next in new[]{false,true}){trial=next;feed.Check(true).GetAwaiter().GetResult();}
            network.First.TrySetResult();late.WaitAsync(TimeSpan.FromSeconds(10)).GetAwaiter().GetResult();
            Assert(!feed.Busy && feed.Available?.Version==new Version(3,0,1) && network.Asked[^1]==identity.HistoryEndpoint);
        });
        Fixture("An offer goes away with its channel and a setup of the other channel is not handed over",root=>
        {
            var identity=MayBiReleaseIdentity.TryCreate("dimoniktopik229-web/MayBi-Releases")!;
            foreach(bool toBeta in new[]{false,true})
            {
                var network=new ChannelNetwork(identity,false);network.First.SetResult();
                bool trial=!toBeta;
                using var feed=new MayBiReleaseFeed(identity,new(2,26,1),Path.Combine(root,"offer"),network){Trial=()=>trial};
                feed.Check(true).GetAwaiter().GetResult();
                var old=feed.Available!;var staged=new UpdateHandoff.StagedSetup("setup.exe",old.Installer!.Hash,old.Version);
                Assert(MayBiAutoUpdate.Offered(feed.Available,staged));
                Assert(!MayBiAutoUpdate.Offered(old with{Installer=old.Installer with{Hash=new string('C',64)}},staged));   // the same version built again
                trial=toBeta;
                Assert(feed.Available==null && !MayBiAutoUpdate.Offered(feed.Available,staged));
                feed.Check().GetAwaiter().GetResult();               // the answer of the other channel does not hold this one back
                Assert(network.Asked.Count==2 && feed.Available?.Version==new Version(3,0,toBeta?1:0) && !MayBiAutoUpdate.Offered(feed.Available,staged));
            }
        });
        Fixture("A release check whose answer never finishes ends as timed out",root=>
        {
            var identity=MayBiReleaseIdentity.TryCreate("dimoniktopik229-web/MayBi-Releases")!;
            foreach(bool trial in new[]{false,true})
            {
                using var feed=new MayBiReleaseFeed(identity,new(2,26,1),Path.Combine(root,"stalled"),new StalledNetwork()){Trial=()=>trial,AnswerLimit=TimeSpan.FromMilliseconds(200)};
                feed.Check(true).WaitAsync(TimeSpan.FromSeconds(10)).GetAwaiter().GetResult();
                Assert(!feed.Busy && feed.Available==null && feed.LastChecked==null && feed.Status=="MayBi release check was cancelled or timed out.");
                feed.LoadHistory().WaitAsync(TimeSpan.FromSeconds(10)).GetAwaiter().GetResult();Assert(feed.History.Count==0);
            }
        });
        Fixture("MayBi downloads verified bytes and discards a failed installer without replacing the good file",root=>
        {
            var identity=MayBiReleaseIdentity.TryCreate(MayBiReleaseIdentity.DefaultRepository)!;
            var version=new Version(2,26,2);
            const string content="MayBi test bytes";
            byte[] payload=System.Text.Encoding.UTF8.GetBytes(content);
            string hash=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(payload));
            string url="https://github.com/"+identity.Repository+"/releases/";
            var release=new MayBiRelease(version,new Uri(url+"tag/v"+version))
            {Installer=new(new Uri(url+"download/v"+version+"/"+RuntimePlatform.SetupAsset),payload.Length,hash)};
            bool inspected=false;
            string saved=MayBiReleaseDownload.Download(identity,release,root,OfficialUpdates.VerifyFile,
                (path,found)=>inspected=found==version && File.ReadAllText(path)==content,new InstallerNetwork(payload)).GetAwaiter().GetResult();
            Assert(inspected && File.ReadAllText(saved)==content);
            payload[0]=0;
            try
            {
                MayBiReleaseDownload.Download(identity,release,root,OfficialUpdates.VerifyFile,
                    (_,_)=>throw new Exception("Unverified installer was inspected."),new InstallerNetwork(payload)).GetAwaiter().GetResult();
                throw new Exception("Corrupt installer was accepted.");
            }
            catch(InvalidDataException){}
            Assert(File.ReadAllText(saved)==content && Directory.GetFiles(root,"*.partial").Length==0);
        });
        Fixture("MayBi installer download stops when no bytes arrive and leaves no partial file",root=>
        {
            var identity=MayBiReleaseIdentity.TryCreate(MayBiReleaseIdentity.DefaultRepository)!;
            var version=new Version(2,26,2);
            string url="https://github.com/"+identity.Repository+"/releases/";
            var release=new MayBiRelease(version,new Uri(url+"tag/v"+version))
            {Installer=new(new Uri(url+"download/v"+version+"/"+RuntimePlatform.SetupAsset),1024,new string('A',64))};
            bool stopped=false;var clock=System.Diagnostics.Stopwatch.StartNew();
            // A silent connection is tried once more, then reported as dropped (not as a pause by the person).
            try{MayBiReleaseDownload.Download(identity,release,root,OfficialUpdates.VerifyFile,(_,_)=>{},new StalledNetwork(),stall:TimeSpan.FromMilliseconds(300),retryDelays:new[]{TimeSpan.Zero}).GetAwaiter().GetResult();}
            catch(MayBiReleaseDownload.InterruptedException error){stopped=MayBiReleaseDownload.Classify(error)==MayBiReleaseDownload.Problem.Interrupted;}
            Assert(stopped && clock.Elapsed<TimeSpan.FromSeconds(20) && Directory.GetFiles(root,"*.partial").Length==0);
            Assert(MayBiReleaseDownload.StallLimit>=TimeSpan.FromMinutes(1) && MayBiReleaseDownload.TotalLimit>=TimeSpan.FromHours(1));
        });
        Fixture("MayBi background update backs off per version after a failed download",root=>
        {
            string marker=Path.Combine(root,"failed.txt");var version=new Version(2,26,7);var now=DateTimeOffset.UtcNow;
            Assert(!MayBiAutoUpdate.Recent(marker,version,MayBiAutoUpdate.DownloadRetryDelay,now));
            Assert(MayBiAutoUpdate.Mark(marker,version));
            Assert(MayBiAutoUpdate.Recent(marker,version,MayBiAutoUpdate.DownloadRetryDelay,now));
            Assert(!MayBiAutoUpdate.Recent(marker,new Version(2,26,8),MayBiAutoUpdate.DownloadRetryDelay,now));
            Assert(!MayBiAutoUpdate.Recent(marker,version,MayBiAutoUpdate.DownloadRetryDelay,now+MayBiAutoUpdate.DownloadRetryDelay+TimeSpan.FromMinutes(1)));
        });
        test("MayBi update helper rejects invalid handoffs",()=>
        {
            Assert(UpdateHandoff.Run()==1);
            bool rejected=false;
            try{UpdateHandoff.RunInstaller("nonexistent.exe");}
            catch(Exception){rejected=true;}
            Assert(rejected);
        });
        test("MayBi assembly installation and uninstaller identities are separate",()=>
        {
            Assert(typeof(App).Assembly.GetName().Name=="MayBi");
            Assert(InstallPaths.RegistryKey.EndsWith("\\MayBi") && Path.GetFileName(InstallPaths.Default)=="MayBi");
            Assert(!Installer.Uninstaller.Contains("LumaIsland") && !Installer.Uninstaller.Contains("OtherApp") && Installer.Uninstaller.Contains("MayBi/Assistant/"));
        });
    }

    private sealed class ReleaseNetwork(MayBiReleaseIdentity identity) : HttpMessageHandler
    {
        private int calls;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token)
        {
            const string tag="v2.26.2";
            string page=identity.LatestPage.AbsoluteUri.Replace("/latest","/tag/"+tag,StringComparison.Ordinal);
            string url=page.Replace("/tag/","/download/",StringComparison.Ordinal)+"/"+RuntimePlatform.SetupAsset;
            return Task.FromResult(++calls==3?new HttpResponseMessage(HttpStatusCode.ServiceUnavailable):
                new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent(JsonSerializer.Serialize(new
                {
                    tag_name=tag,html_url=page,draft=false,prerelease=false,body="## Wallpapers\n- Fixed rotation.",
                    assets=new[]{new{name=RuntimePlatform.SetupAsset,browser_download_url=url,size=42,digest="sha256:"+new string('a',64)}}
                }))});
        }
    }

    // The list of releases ends with trial 3.0.1, the latest stable one is 3.0.0. The first answer waits.
    private sealed class ChannelNetwork(MayBiReleaseIdentity identity,bool honoursCancel) : HttpMessageHandler
    {
        internal readonly System.Collections.Generic.List<Uri> Asked=new();
        internal readonly TaskCompletionSource First=new(TaskCreationOptions.RunContinuationsAsynchronously);
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token)
        {
            Asked.Add(request.RequestUri!);
            if(Asked.Count==1)await (honoursCancel?First.Task.WaitAsync(token):First.Task).ConfigureAwait(false);
            object Release(string tag,bool prerelease)
            {
                string page=identity.LatestPage.AbsoluteUri.Replace("/latest","/tag/"+tag,StringComparison.Ordinal);
                return new{tag_name=tag,html_url=page,draft=false,prerelease,assets=new[]{new{name=RuntimePlatform.SetupAsset,
                    browser_download_url=page.Replace("/tag/","/download/",StringComparison.Ordinal)+"/"+RuntimePlatform.SetupAsset,size=42,digest="sha256:"+new string(prerelease?'b':'a',64)}}};
            }
            string json=request.RequestUri==identity.HistoryEndpoint?JsonSerializer.Serialize(new[]{Release("v3.0.1",true),Release("v3.0.0",false)}):JsonSerializer.Serialize(Release("v3.0.0",false));
            return new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent(json)};
        }
    }

    // Sends the headers at once and never a byte of the body.
    internal sealed class StalledNetwork : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token)
            =>Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){Content=new StreamContent(new Silent())});
        internal sealed class Silent : Stream
        {
            public override bool CanRead=>true;public override bool CanSeek=>false;public override bool CanWrite=>false;
            public override long Length=>throw new NotSupportedException();public override long Position{get=>0;set=>throw new NotSupportedException();}
            public override void Flush(){}
            public override int Read(byte[] buffer,int offset,int count)=>throw new NotSupportedException();
            public override async ValueTask<int> ReadAsync(Memory<byte> buffer,CancellationToken token=default){await Task.Delay(Timeout.Infinite,token);return 0;}
            public override Task<int> ReadAsync(byte[] buffer,int offset,int count,CancellationToken token)=>ReadAsync(buffer.AsMemory(offset,count),token).AsTask();
            public override long Seek(long offset,SeekOrigin origin)=>throw new NotSupportedException();
            public override void SetLength(long value)=>throw new NotSupportedException();
            public override void Write(byte[] buffer,int offset,int count)=>throw new NotSupportedException();
        }
    }

    private sealed class InstallerNetwork(byte[] content) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token)
            =>Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){Content=new ByteArrayContent(content)});
    }
}
