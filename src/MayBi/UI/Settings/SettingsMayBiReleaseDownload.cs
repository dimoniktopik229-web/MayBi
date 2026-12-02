using System;
using System.Collections.Generic;
using System.IO;
using System.Windows.Controls;
namespace MayBi;
public sealed partial class SettingsWindow
{
    private string? verifiedMayBiInstaller;
    private MayBiRelease? verifiedMayBiRelease;
    private bool mayBiInstallerDownloading;
    private void AddMayBiReleaseDownloadControls(Dictionary<string,Control> controls)
    {
        var download=GeneralAction("Download verified MayBi installer","Download installer",()=>{});
        var open=GeneralAction("Open downloaded MayBi installer folder","Open installer folder",()=>
        {
            try
            {
                if(verifiedMayBiInstaller==null || verifiedMayBiRelease?.Installer==null)return;
                OfficialUpdates.VerifyFile(verifiedMayBiInstaller,verifiedMayBiRelease.Installer.Hash);
                OfficialUpdates.InspectSetup(verifiedMayBiInstaller,verifiedMayBiRelease.Version);
                ShortcutService.Open(new(){Target=Path.GetDirectoryName(verifiedMayBiInstaller)!});
            }
            catch(Exception ex){app.Store.Log(ex);app.Notify(Localization.Text("MayBi updates"),Localization.Text("The downloaded installer could not be verified. Download it again."));}
        });
        open.IsEnabled=verifiedMayBiInstaller!=null;
        download.IsEnabled=app.ReleaseFeed.Enabled && !mayBiInstallerDownloading;
        download.Click+=async (_,_)=>
        {
            if(mayBiInstallerDownloading)return;
            mayBiInstallerDownloading=true;download.IsEnabled=false;open.IsEnabled=false;
            try
            {
                await app.ReleaseFeed.Check(true);
                var release=app.ReleaseFeed.Available;
                if(release?.Installer==null || app.ReleaseFeed.Identity==null)
                {
                    app.Notify(Localization.Text("MayBi updates"),Localization.Text("No newer verified installer is available for this architecture."));return;
                }
                verifiedMayBiInstaller=null;verifiedMayBiRelease=null;
                app.Notify(Localization.Text("MayBi updates"),Localization.Text("Downloading and verifying the MayBi installer…"));
                string path=await MayBiReleaseDownload.Download(app.ReleaseFeed.Identity,release,Path.Combine(app.Store.DirectoryPath,"release-downloads"),OfficialUpdates.VerifyFile,OfficialUpdates.InspectSetup);
                verifiedMayBiInstaller=path;verifiedMayBiRelease=release;open.IsEnabled=true;
                app.Notify(Localization.Text("MayBi updates"),Localization.Text("Installer verified. Open its folder, quit MayBi, then run the installer."));
            }
            catch(Exception ex){app.Store.Log(ex);app.Notify(Localization.Text("MayBi updates"),Localization.Text("Installer download or verification failed. Your app is unchanged."));}
            finally{mayBiInstallerDownloading=false;download.IsEnabled=app.ReleaseFeed.Enabled;}
        };
        controls["releaseDownload"]=download;controls["releaseInstallerFolder"]=open;
    }
}
