using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
namespace MayBi;
// Downloads the verified installer for a published MayBi release and, when allowed, hands it to the update helper.
internal static class MayBiAutoUpdate
{
    private static int busy;
    private static UpdateHandoff.StagedSetup? staged;
    internal static bool Ready=>staged!=null;
    private static string AttemptPath(App app)=>Path.Combine(app.Store.DirectoryPath,"maybi-auto-update-attempt.txt");
    internal static async Task<UpdateHandoff.StagedSetup?> Stage(App app)
    {
        var feed=app.ReleaseFeed;var release=feed.Available;
        if(release?.Installer==null || feed.Identity==null)return null;
        if(staged!=null && staged.Version==release.Version && File.Exists(staged.Path))return staged;
        string path=await MayBiReleaseDownload.Download(feed.Identity,release,Path.Combine(app.Store.DirectoryPath,"release-downloads"),OfficialUpdates.VerifyFile,OfficialUpdates.InspectSetup);
        staged=new(path,release.Installer.Hash,release.Version);
        return staged;
    }
    // Called after a check finds a newer release. Never throws.
    internal static async Task Background(App app)
    {
        if(Interlocked.CompareExchange(ref busy,1,0)!=0)return;
        try
        {
            if(Environment.ProcessPath is not string exe || !OfficialUpdates.IsAutomaticInstallPath(exe))return; // portable or dev builds update manually
            var setup=await Stage(app);if(setup==null)return;
            app.Dispatcher.BeginInvoke(()=>app.PostNotice(new("updates",Localization.Text("Update ready to install"),Localization.Format("MayBi {0} is downloaded and verified.",setup.Version))));
            if(!app.Settings.AutoInstallMayBiUpdates || RecentlyAttempted(app,setup.Version))return;
            try{File.WriteAllText(AttemptPath(app),setup.Version.ToString(3)+"|"+DateTimeOffset.UtcNow.ToString("O",System.Globalization.CultureInfo.InvariantCulture));}catch(IOException){}catch(UnauthorizedAccessException){}
            await await app.Dispatcher.InvokeAsync(()=>UpdateHandoff.Prepare(app,false,setup));
        }
        catch(Exception ex){app.Store.Log(ex);}
        finally{Interlocked.Exchange(ref busy,0);}
    }
    // Stops an endless download/restart loop if the installer keeps failing for one version.
    private static bool RecentlyAttempted(App app,Version version)
    {
        try
        {
            string[] parts=File.ReadAllText(AttemptPath(app)).Split('|');
            return parts.Length==2 && parts[0]==version.ToString(3) && DateTimeOffset.TryParse(parts[1],System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.RoundtripKind,out var when) && DateTimeOffset.UtcNow-when<TimeSpan.FromHours(24);
        }
        catch(Exception){return false;}
    }
    // Manual "Install now" from Settings. Throws on failure so the caller can tell the user.
    internal static async Task InstallNow(App app)
    {
        await app.ReleaseFeed.Check(true);
        var setup=await Stage(app)??throw new IOException("No newer verified installer is available for this architecture.");
        await UpdateHandoff.Prepare(app,false,setup);
    }
}
