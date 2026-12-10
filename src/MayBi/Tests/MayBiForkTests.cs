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
        Fixture("MayBi default profile never imports or changes NabyScape and LumaIsland",root=>
        {
            foreach(string name in new[]{"NabyScape","LumaIsland"})
            {Directory.CreateDirectory(Path.Combine(root,name));File.WriteAllText(Path.Combine(root,name,"settings.json"),"{\"Width\":301}");}
            var store=new Store(null,root);
            Assert(store.DirectoryPath==Path.Combine(root,"MayBi") && store.Warning==null);
            var settings=store.Load<Settings>("settings");Assert(settings.Width==400);
            settings.Width=333;store.Save("settings",settings);
            Assert(new Store(null,root).Load<Settings>("settings").Width==333);
            foreach(string name in new[]{"NabyScape","LumaIsland"})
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
            Assert(!Installer.Uninstaller.Contains("LumaIsland") && !Installer.Uninstaller.Contains("NabyScape") && Installer.Uninstaller.Contains("MayBi/Assistant/"));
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

    private sealed class InstallerNetwork(byte[] content) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token)
            =>Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){Content=new ByteArrayContent(content)});
    }
}
