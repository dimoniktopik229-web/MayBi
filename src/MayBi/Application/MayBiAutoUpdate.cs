using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
namespace MayBi;
// Downloads the verified installer for a published MayBi release and, when allowed, hands it to the update helper.
internal static class MayBiAutoUpdate
{
    private static int busy;
    private static readonly SemaphoreSlim downloadGate=new(1,1);
    private static UpdateHandoff.StagedSetup? staged;
    internal static bool CanInstall=>Environment.ProcessPath is string path && OfficialUpdates.IsAutomaticInstallPath(path);
    private static string AttemptPath(App app)=>Path.Combine(app.Store.DirectoryPath,"maybi-auto-update-attempt.txt");
    private static string DownloadFailurePath(App app)=>Path.Combine(app.Store.DirectoryPath,"maybi-auto-update-download-failed.txt");
    // After a failed background download, wait this long before downloading the same version again.
    internal static readonly TimeSpan DownloadRetryDelay=TimeSpan.FromHours(6);
    internal static async Task<UpdateHandoff.StagedSetup?> Stage(App app,IProgress<int>? progress=null)
    {
        var feed=app.ReleaseFeed;var release=feed.Available;
        if(release?.Installer==null || feed.Identity==null)return null;
        await downloadGate.WaitAsync();
        try
        {
            if(staged!=null && staged.Version==release.Version && staged.Hash==release.Installer.Hash && File.Exists(staged.Path))
            {
                try
                {
                    var cached=staged;
                    await Task.Run(()=>OfficialUpdates.VerifyFile(cached.Path,cached.Hash));
                    return cached;
                }
                catch(Exception error) when(error is IOException or InvalidDataException){staged=null;}
            }
            string versionText=release.Version.ToString(3);long size=release.Installer.Size;
            void Island(int percent)=>app.Dispatcher.BeginInvoke(()=>app.Progress?.UpdateRelease(versionText,percent,size));
            Island(0);
            string path;
            try
            {
                path=await MayBiReleaseDownload.Download(feed.Identity,release,Path.Combine(app.Store.DirectoryPath,"release-downloads"),OfficialUpdates.VerifyFile,OfficialUpdates.InspectSetup,
                    progress:new Progress<int>(percent=>{Island(percent);progress?.Report(percent);}));
            }
            finally{Island(-1);}
            staged=new(path,release.Installer.Hash,release.Version);
            return staged;
        }
        finally{downloadGate.Release();}
    }
    // Called after a check finds a newer release. Never throws.
    internal static async Task Background(App app)
    {
        if(Interlocked.CompareExchange(ref busy,1,0)!=0)return;
        try
        {
            if(!CanInstall || !app.Settings.AutoInstallMayBiUpdates || app.ReleaseFeed.Available is not {} release
                || RecentlyAttempted(app,release.Version) || Recent(DownloadFailurePath(app),release.Version,DownloadRetryDelay,DateTimeOffset.UtcNow))return;
            UpdateHandoff.StagedSetup? setup;
            // A failed download is not retried every hour: each try can fetch hundreds of MB.
            try{setup=await Stage(app);}
            catch(Exception){Mark(DownloadFailurePath(app),release.Version);throw;}
            if(setup==null)return;
            if(!app.Settings.AutoInstallMayBiUpdates || app.Quitting || setup.Version!=app.ReleaseFeed.Available?.Version) return;
            if(!Mark(AttemptPath(app),setup.Version))return;   // without the marker a failing installer could loop
            await await app.Dispatcher.InvokeAsync(()=>UpdateHandoff.Prepare(app,false,setup));
        }
        catch(Exception ex){app.Store.Log(ex);}
        finally{Interlocked.Exchange(ref busy,0);}
    }
    // Stops an endless download/restart loop if the installer keeps failing for one version.
    private static bool RecentlyAttempted(App app,Version version)=>Recent(AttemptPath(app),version,TimeSpan.FromHours(24),DateTimeOffset.UtcNow);
    internal static bool Mark(string path,Version version)
    {
        try{File.WriteAllText(path,version.ToString(3)+"|"+DateTimeOffset.UtcNow.ToString("O",System.Globalization.CultureInfo.InvariantCulture));return true;}
        catch(Exception error) when(error is IOException or UnauthorizedAccessException){return false;}
    }
    internal static bool Recent(string path,Version version,TimeSpan window,DateTimeOffset now)
    {
        try
        {
            string[] parts=File.ReadAllText(path).Split('|');
            return parts.Length==2 && parts[0]==version.ToString(3) && DateTimeOffset.TryParse(parts[1],System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.RoundtripKind,out var when) && now-when<window;
        }
        catch(Exception){return false;}
    }
}
