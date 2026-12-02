using System;
using System.IO;
using System.Net.Http;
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
        test("MayBi update helper and installer entry points reject execution",()=>
        {
            Assert(UpdateHandoff.Run()==1);
            try{UpdateHandoff.RunInstaller("nonexistent.exe");throw new Exception("Updater installation was accepted.");}
            catch(IOException ex){Assert(ex.Message==OfficialUpdates.DisabledMessage);}
        });
        test("MayBi assembly installation and uninstaller identities are separate",()=>
        {
            Assert(typeof(App).Assembly.GetName().Name=="MayBi");
            Assert(InstallPaths.RegistryKey.EndsWith("\\MayBi") && Path.GetFileName(InstallPaths.Default)=="MayBi");
            Assert(!Installer.Uninstaller.Contains("LumaIsland") && !Installer.Uninstaller.Contains("NabyScape") && Installer.Uninstaller.Contains("MayBi/Assistant/"));
        });
    }
}
