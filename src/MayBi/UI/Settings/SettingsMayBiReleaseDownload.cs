using System;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace MayBi;

public sealed partial class SettingsWindow
{
    private void MayBiUpdatesPage()
    {
        var feed=app.ReleaseFeed;
        var version=UI.Caption(Localization.Format("Current version: MayBi {0} · {1}",OfficialUpdates.InstalledVersion,RuntimePlatform.Rid),13);
        var state=UI.Caption("",13,UI.Muted);
        AutomationProperties.SetLiveSetting(state,AutomationLiveSetting.Polite);
        var progressBar=new ProgressBar{Minimum=0,Maximum=100,Height=5,Margin=new(0,8,0,0),Visibility=Visibility.Collapsed};
        UI.LocalizedName(progressBar,"Update download progress");
        var check=GeneralAction("Check MayBi releases","Check now",()=>{});
        var download=GeneralAction("Download MayBi update","Download update",()=>{});
        var install=GeneralAction("Install update and restart","Install and restart",()=>{});
        var browse=GeneralAction("Open downloaded MayBi installer folder","Open installer folder",()=>{});
        var releasePage=GeneralAction("MayBi releases on GitHub","Open releases",()=>
        {
            if(feed.ReleasePage is {} url)ShortcutService.Open(new(){Target=url.AbsoluteUri});
        });
        var notes=new ScrollViewer
        {
            VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,
            MaxHeight=360
        };
        UI.LocalizedName(notes,"What’s new");
        var automatic=GeneralSwitch(Draft.AutoInstallMayBiUpdates,value=>Draft.AutoInstallMayBiUpdates=value);
        automatic.Content=UI.Caption("Update MayBi automatically",12);
        automatic.Width=double.NaN;
        automatic.HorizontalAlignment=HorizontalAlignment.Left;
        automatic.IsEnabled=MayBiAutoUpdate.CanInstall;
        UI.LocalizedName(automatic,"Update MayBi automatically");
        var mode=UI.Caption(MayBiAutoUpdate.CanInstall
            ?"Automatic installation restarts MayBi after verifying the download."
            :"This portable copy can download the installer here. Run it to install MayBi.",12,UI.Muted);
        mode.Margin=new(0,4,0,0);
        var actions=new WrapPanel();
        foreach(var button in new[]{check,download,install,browse,releasePage})
        {
            button.Margin=new(0,8,8,0);
            actions.Children.Add(button);
        }

        bool working=false;
        string? actionStatus=null;
        UpdateHandoff.StagedSetup? downloaded=null;
        void Refresh()
        {
            var release=feed.Available;
            bool packageReady=release?.Installer!=null;
            bool sameDownload=downloaded!=null && downloaded.Version==release?.Version && downloaded.Hash==release?.Installer?.Hash && File.Exists(downloaded.Path);
            string status=actionStatus!=null?Localization.Text(actionStatus):Localization.Text(feed.Status);
            if(actionStatus==null && !feed.Busy && release!=null && !packageReady)
                status=Localization.Text("A release is available, but it has no verified installer for this architecture.");
            Accessibility.Announce(state,status);
            check.IsEnabled=feed.Enabled && !feed.Busy && !working;
            download.IsEnabled=packageReady && !feed.Busy && !working;
            install.IsEnabled=download.IsEnabled;
            install.Visibility=MayBiAutoUpdate.CanInstall?Visibility.Visible:Visibility.Collapsed;
            browse.IsEnabled=!working && sameDownload;
            releasePage.IsEnabled=feed.Enabled;
            string details=release==null
                ? Localization.Text("Release notes will appear here when an update is available.")
                : Localization.Format("MayBi {0}",release.Version)+"\n\n"+(string.IsNullOrWhiteSpace(release.Notes)
                    ? Localization.Text("The publisher did not include release notes.")
                    : release.Notes);
            if(!Equals(notes.Tag,details))
            {
                notes.Tag=details;
                notes.Content=AssistantMarkdown.Render(details);
            }
        }
        check.Click+=async (_,_)=>{actionStatus=null;await feed.Check(true);Refresh();};
        async System.Threading.Tasks.Task GetInstaller(bool apply)
        {
            if(working || (apply && !ConfirmDiscardUnapplied()))return;
            working=true;actionStatus="Downloading and verifying the MayBi installer…";
            progressBar.Value=0;progressBar.Visibility=Visibility.Visible;Refresh();
            try
            {
                downloaded=await MayBiAutoUpdate.Stage(app,new Progress<int>(percent=>progressBar.Value=percent))
                    ??throw new IOException("No verified MayBi installer.");
                actionStatus="MayBi installer downloaded and verified.";
                if(apply)
                {
                    actionStatus="Installing the update and restarting MayBi…";Refresh();
                    await UpdateHandoff.Prepare(app,false,downloaded);
                }
            }
            catch(Exception error)
            {
                app.Store.Log(error);
                actionStatus=apply?"The update could not be installed. Your app is unchanged."
                    :"Installer download or verification failed. Your app is unchanged.";
            }
            finally{working=false;progressBar.Visibility=Visibility.Collapsed;Refresh();}
        }
        download.Click+=async (_,_)=>await GetInstaller(false);
        install.Click+=async (_,_)=>await GetInstaller(true);
        browse.Click+=(_,_)=>{if(downloaded!=null)ShortcutService.Open(new(){Target=Path.GetDirectoryName(downloaded.Path)!});};

        var overview=Section("MayBi updates",version,state,progressBar,actions,automatic,mode);
        bool opened=false;
        overview.Loaded+=async (_,_)=>
        {
            feed.Changed+=Refresh;Refresh();
            if(opened || feed.Available!=null || feed.Busy || app.DiagnosticMode)return;
            opened=true;
            await feed.Check();
        };
        overview.Unloaded+=(_,_)=>feed.Changed-=Refresh;
        page.Children.Add(overview);
        page.Children.Add(Section("What’s new",notes));
        Refresh();
    }
}
