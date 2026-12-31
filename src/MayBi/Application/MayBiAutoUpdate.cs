using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
namespace MayBi;
// Downloads the verified installer for a published MayBi release and, when allowed, hands it to the update helper.
internal static class MayBiAutoUpdate
{
    private static int busy;
    private static readonly SemaphoreSlim downloadGate=new(1,1);
    private static UpdateHandoff.StagedSetup? staged;
    private static Version? reportedFailure;
    internal static bool CanInstall=>Environment.ProcessPath is string path && OfficialUpdates.IsAutomaticInstallPath(path);
    private static string AttemptPath(App app)=>Path.Combine(app.Store.DirectoryPath,"maybi-auto-update-attempt.txt");
    private static string DownloadFailurePath(App app)=>Path.Combine(app.Store.DirectoryPath,"maybi-auto-update-download-failed.txt");
    private static string LastVersionPath(App app)=>Path.Combine(app.Store.DirectoryPath,"maybi-last-version.txt");
    internal static string DownloadFolder(App app)=>Path.Combine(app.Store.DirectoryPath,"release-downloads");
    // After a failed background download, wait this long before downloading the same version again.
    internal static readonly TimeSpan DownloadRetryDelay=TimeSpan.FromHours(6);
    // The installer already downloaded and verified in this session for the release on offer, if any.
    internal static UpdateHandoff.StagedSetup? Ready(App app)
        =>staged is {} setup && Offered(app.ReleaseFeed.Available,setup) && File.Exists(setup.Path)?setup:null;
    // Whether this setup is still the release on offer in the chosen channel: a download outlives a change of channel.
    internal static bool Offered(MayBiRelease? offer,UpdateHandoff.StagedSetup setup)=>offer!=null && setup.Version==offer.Version && setup.Hash==offer.Installer?.Hash;
    internal static async Task<UpdateHandoff.StagedSetup?> Stage(App app,IProgress<int>? progress=null,CancellationToken token=default)
    {
        var feed=app.ReleaseFeed;var release=feed.Available;
        if(release?.Installer==null || feed.Identity==null)return null;
        await downloadGate.WaitAsync(token);
        try
        {
            if(staged!=null && staged.Version==release.Version && staged.Hash==release.Installer.Hash && File.Exists(staged.Path))
            {
                try
                {
                    var cached=staged;
                    progress?.Report(100);
                    await Task.Run(()=>OfficialUpdates.VerifyFile(cached.Path,cached.Hash),token);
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
                path=await MayBiReleaseDownload.Download(feed.Identity,release,DownloadFolder(app),OfficialUpdates.VerifyFile,OfficialUpdates.InspectSetup,
                    token:token,progress:new Progress<int>(percent=>{Island(percent);progress?.Report(percent);}));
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
        Version? version=null;
        try
        {
            if(!CanInstall || !app.Settings.AutoInstallMayBiUpdates || app.ReleaseFeed.Available is not {} release
                || RecentlyAttempted(app,release.Version) || Recent(DownloadFailurePath(app),release.Version,DownloadRetryDelay,DateTimeOffset.UtcNow))return;
            version=release.Version;
            UpdateHandoff.StagedSetup? setup;
            // A failed download is not retried every hour: each try can fetch hundreds of MB.
            try{setup=await Stage(app);}
            catch(Exception){Mark(DownloadFailurePath(app),release.Version);throw;}
            if(setup==null)return;
            // The verified installer stays ready; the next hourly check tries again.
            if(!Offered(app.ReleaseFeed.Available,setup) || !await app.Dispatcher.InvokeAsync(()=>MayRestart(app)))return;
            string installed=Environment.ProcessPath!;
            if(!await Task.Run(()=>CanStart(LocalMediaRegistration.WindowOpen(installed),InstallPaths.NeedsElevation(Installer.InstallDirectory),IdleTime())))return;
            await await app.Dispatcher.InvokeAsync(()=>Attempt(AttemptPath(app),setup.Version,()=>UpdateHandoff.Prepare(app,()=>MayRestart(app),false,setup)));
        }
        catch(Exception ex)
        {
            app.Store.Log(ex);
            // Say once per version that the automatic update stopped, so it does not fail unnoticed.
            if(version!=null && reportedFailure!=version)
            {
                reportedFailure=version;var shown=version.ToString(3);
                _=app.Dispatcher.BeginInvoke(()=>app.PostNotice(new("updates",Localization.Text("Automatic update did not finish"),
                    Localization.Format("MayBi {0} could not be installed automatically. Open Updates to try again.",shown))));
            }
        }
        finally{Interlocked.Exchange(ref busy,0);}
    }
    // Restarting by itself in the middle of a game, a recording or unsaved work would interrupt the person.
    private static bool MayRestart(App app)=>MayRestart(app.Settings.AutoInstallMayBiUpdates,app.Quitting,app.GameForegroundPaused,
        app.ActiveSettingsWindow?.HasUnappliedChanges==true,app.Tools?.RecordingBusy==true,MediaTimelineWindow.AnyUnsavedChanges);
    internal static bool MayRestart(bool allowed,bool quitting,bool game,bool settingsDraft,bool recording,bool timeline)
        =>allowed && !quitting && !game && !settingsDraft && !recording && !timeline;
    // Counts as an attempt before it starts, because a failing installer could loop without the marker.
    // One that was only put off does not count: the next hourly check tries again.
    internal static async Task Attempt(string marker,Version version,Func<Task> install)
    {
        string? before=null;
        try{before=File.ReadAllText(marker);}catch(Exception error) when(error is IOException or UnauthorizedAccessException){}
        if(!Mark(marker,version))return;
        try{await install();}
        catch(UpdateHandoff.PostponedException)
        {
            try{if(before==null)File.Delete(marker);else File.WriteAllText(marker,before);}
            catch(Exception error) when(error is IOException or UnauthorizedAccessException){}
        }
    }
    // An open MayBi media window blocks setup, and the Windows approval prompt needs somebody to answer it.
    internal static readonly TimeSpan AwayAfter=TimeSpan.FromMinutes(5);
    internal static bool CanStart(bool mediaWindowOpen,bool needsApproval,TimeSpan idle)=>!mediaWindowOpen && (!needsApproval || idle<AwayAfter);
    [StructLayout(LayoutKind.Sequential)]private struct LastInput{internal uint Size,Time;}
    [DllImport("user32.dll")]private static extern bool GetLastInputInfo(ref LastInput input);
    private static TimeSpan IdleTime()
    {
        var input=new LastInput{Size=(uint)Marshal.SizeOf<LastInput>()};
        return GetLastInputInfo(ref input)?TimeSpan.FromMilliseconds(unchecked((uint)Environment.TickCount-input.Time)):TimeSpan.Zero;
    }
    // The version an interrupted update was going to install, if its handoff is still there.
    internal static Version? Unfinished(string handoff,Version installed)
    {
        try{return File.Exists(handoff) && Version.TryParse(JsonSerializer.Deserialize<UpdateHandoffData>(File.ReadAllText(handoff))?.Version,out var version) && version>installed?version:null;}
        catch(Exception error) when(error is IOException or UnauthorizedAccessException or JsonException){return null;}
    }
    // The helper, its copies of setup and of the old app, and the handoff are needed only while an update runs.
    private static async Task CleanHandoff()
    {
        static bool HelperRunning(){var found=Process.GetProcessesByName("MayBi-UpdateHelper");foreach(var process in found)process.Dispose();return found.Length>0;}
        // The helper that opened this MayBi is still finishing.
        for(int i=0;i<60 && HelperRunning();i++)await Task.Delay(TimeSpan.FromSeconds(5));
        if(!UpdateHandoff.TryBegin())return;   // a new update is being prepared from the same folder
        try
        {
            if(HelperRunning())return;
            foreach(string name in new[]{"handoff.json","MayBi-Setup.exe","MayBi-UpdateHelper.exe"})
                try{File.Delete(Path.Combine(UpdateHandoff.Folder,name));}catch(Exception error) when(error is IOException or UnauthorizedAccessException){}
        }
        finally{UpdateHandoff.End();}
    }
    // At startup: say once that MayBi was updated, and remove installers that are no longer needed.
    internal static void AfterStart(App app)
    {
        var installed=OfficialUpdates.InstalledVersion;
        try
        {
            string path=LastVersionPath(app);
            if(File.Exists(path) && Version.TryParse(File.ReadAllText(path).Trim(),out var previous) && previous<installed)
                app.PostNotice(new("updates",Localization.Text("MayBi updated"),Localization.Format("MayBi {0} is installed. See what's new in Updates.",installed.ToString(3))));
            File.WriteAllText(path,installed.ToString(3));
        }
        catch(Exception error) when(error is IOException or UnauthorizedAccessException){}
        if(Unfinished(Path.Combine(UpdateHandoff.Folder,"handoff.json"),installed) is {} missed)
        {
            // Also after an attempt by hand: the prompt that was just declined must not come back within the hour.
            Mark(AttemptPath(app),missed);
            app.PostNotice(new("updates",Localization.Text("The update did not finish"),Localization.Format("MayBi {0} was not installed. Open Updates to try again.",missed.ToString(3))));
        }
        string downloads=DownloadFolder(app);
        _=Task.Run(async()=>
        {
            try
            {
                MayBiReleaseDownload.Prune(downloads,installed);
                await CleanHandoff();
            }
            catch(Exception error){app.Store.Log(error);}
        });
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
