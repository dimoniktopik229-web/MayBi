using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace MayBi;
internal static class Stage3Diagnostics
{
    internal const string FixtureNotes="## Settings\n- Added the Updates page.\n\n## Island\n- Open release details from the update alert.";
    internal sealed class ReleaseNetwork(MayBiReleaseIdentity identity):HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token)
        {
            if(request.RequestUri!=identity.Endpoint)throw new InvalidOperationException("Unexpected release request.");
            string tag="v"+Network.NextVersion(OfficialUpdates.InstalledVersion),root="https://github.com/"+identity.Repository;
            string json=JsonSerializer.Serialize(new
            {
                tag_name=tag,html_url=root+"/releases/tag/"+tag,draft=false,prerelease=false,body=FixtureNotes,
                assets=new[]{new{name=RuntimePlatform.SetupAsset,browser_download_url=root+"/releases/download/"+tag+"/"+RuntimePlatform.SetupAsset,size=42,digest="sha256:"+new string('a',64)}}
            });
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent(json)});
        }
    }
    internal sealed class Network(Version? installed=null):HttpMessageHandler
    {
        internal int Calls;
        internal static Version NextVersion(Version installed)=>new(installed.Major,installed.Minor,checked(installed.Build+1));
        internal Version Version {get;}=NextVersion(installed??OfficialUpdates.InstalledVersion);
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token)
        {
            Calls++;string tag="v"+Version,url=OfficialUpdates.Repository;
            string json=JsonSerializer.Serialize(new{tag_name=tag,html_url=url+"/releases/tag/"+tag,draft=false,prerelease=false,assets=new[]{new{name="MayBi-win-x64-Setup.exe",browser_download_url=url+"/releases/download/"+tag+"/MayBi-win-x64-Setup.exe",size=4},new{name="SHA256SUMS",browser_download_url=url+"/releases/download/"+tag+"/SHA256SUMS",size=100}}});
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent(request.RequestUri==OfficialUpdates.Endpoint?json:"invalid fixture checksum")});
        }
    }
    internal static async Task Run(App app,string directory,Action<string,bool> check)
    {
        var window=new SettingsWindow(app);
        try
        {
            window.Show();
            typeof(SettingsWindow).GetMethod("Navigate",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(window,new object[]{"Application"});
            await Task.Delay(100);
            window.UpdateLayout();
            check("MayBi Settings window uses the fork identity",window.Title.StartsWith("MayBi",StringComparison.Ordinal));
            var brandTexts=Diagnostics.Descendants(window).OfType<TextBlock>().Select(t=>t.Text).ToArray();
            check("MayBi sidebar displays the renamed application",brandTexts.Contains("MayBi") && !brandTexts.Contains("NABY") && !brandTexts.Contains("SCAPE"));
            var buttons=Diagnostics.Descendants(window).OfType<Button>().Select(b=>AutomationProperties.GetName(b)).ToArray();
            foreach(string name in new[]{"Check for updates","Release notes","Download update","Install and restart","Restore previous version"})
                check("MayBi removes upstream update action: "+name,!buttons.Contains(name));
            check("MayBi exposes a separate release feed with no implicit upstream identity",
                app.ReleaseFeed.Enabled
                    ? app.ReleaseFeed.Identity is {} identity && identity.Endpoint.Host=="api.github.com" && identity.Endpoint!=OfficialUpdates.Endpoint
                    : app.ReleaseFeed.Identity==null&&app.ReleaseFeed.Status.Contains("not configured",StringComparison.Ordinal));
            await app.Updates.Check(true,true,true);await app.Updates.Download();
            check("MayBi manual update requests remain disabled",app.Updates.Status==OfficialUpdates.DisabledMessage && app.Updates.Available==null && app.Updates.VerifiedSetup==null && !app.Updates.Busy && !app.Quitting);
            check("MayBi diagnostics use an isolated profile",string.Equals(app.Store.DirectoryPath,Path.Combine(Path.GetFullPath(directory),"test-profile"),StringComparison.OrdinalIgnoreCase));
            app.Productivity.Note="MayBi isolated startup check";app.FlushPreferenceEditors();
            check("MayBi note persistence survives disabled update requests",app.Store.Load<ProductivityData>("productivity").Note=="MayBi isolated startup check");
            window.Hide();
            await app.ReleaseFeed.Check(true);
            await app.ReleaseFeed.Check(true);
            await Task.Delay(300);
            var island=(OverlayWindow)app.MainWindow;
            check("One release produces one island notification",app.Notifications.History.Count(n=>n.Notice.Kind=="updates")==1);
            island.OpenNotice(true);
            await Task.Delay(500);
            var open=Diagnostics.Descendants(island).OfType<Button>()
                .FirstOrDefault(button=>AutomationProperties.GetName(button)==Localization.Text("Open Updates"));
            check("Island update notification provides a direct Updates action",open!=null);
            if(open!=null)
            {
                Capture(island,"maybi-update-island");
                open.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                await Task.Delay(600);
                var updates=Application.Current.Windows.OfType<SettingsWindow>().FirstOrDefault(w=>w.IsVisible);
                check("Update action opens the actual Settings page with the release notes",
                    updates!=null && Diagnostics.Descendants(updates).OfType<TextBlock>()
                        .Any(label=>label.Inlines.OfType<Run>().Any(run=>run.Text.Contains("Added the Updates page.",StringComparison.Ordinal))));
                check("Published installer enables the in-app download action",
                    updates!=null && Diagnostics.Descendants(updates).OfType<Button>().Any(button=>button.IsEnabled && AutomationProperties.GetName(button)==Localization.Text("Download MayBi update")));
                if(updates!=null){Capture(updates,"maybi-update-settings");updates.Close();}
            }
        }
        finally{window.Close();}
        void Capture(FrameworkElement element,string name)
        {
            element.UpdateLayout();
            var bitmap=new RenderTargetBitmap((int)Math.Ceiling(element.ActualWidth),(int)Math.Ceiling(element.ActualHeight),96,96,PixelFormats.Pbgra32);
            bitmap.Render(element);
            var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using var file=File.Create(Path.Combine(directory,name+".png"));encoder.Save(file);
        }
    }
}
