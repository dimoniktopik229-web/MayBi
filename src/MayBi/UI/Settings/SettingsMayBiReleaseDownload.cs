using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace MayBi;

public sealed partial class SettingsWindow
{
    private void MayBiUpdatesPage()
    {
        var feed=app.ReleaseFeed;
        var version=new StackPanel{Margin=new(0,0,0,4)};
        var versionTitle=UI.Heading(Localization.Format("MayBi {0}",OfficialUpdates.InstalledVersion),22);versionTitle.FontWeight=FontWeights.SemiBold;
        version.Children.Add(versionTitle);
        version.Children.Add(UI.Caption(Localization.Format("Current version: MayBi {0} · {1}",OfficialUpdates.InstalledVersion,RuntimePlatform.Rid),12,UI.Muted));
        var state=UI.Caption("",13,UI.Muted);
        AutomationProperties.SetLiveSetting(state,AutomationLiveSetting.Polite);
        var progressBar=new ProgressBar{Minimum=0,Maximum=100,Height=8,Margin=new(0,10,0,0),Visibility=Visibility.Collapsed};
        UI.LocalizedName(progressBar,"Update download progress");
        Button Action(string title,string caption,bool primary=false)
        {
            var button=UI.Button(Localization.Text(caption),()=>{},primary);
            UI.LocalizedName(button,title);button.Padding=new(22,8,22,9);button.MinHeight=42;button.FontSize=14;button.Margin=new(0,12,10,0);button.Tag=new CornerRadius(21);
            return button;
        }
        var install=Action("Install update and restart","Install and restart",true);
        var check=Action("Check MayBi releases","Check now");
        var download=Action("Download MayBi update","Download update");
        // Secondary actions are small round icon buttons on the right; the main action above changes with the state.
        Button Small(string icon,string name,Action action){var b=Icons.Button(icon,name,action,false,34);b.Margin=new(0,12,0,0);return b;}
        var checkIcon=Small("reset","Check now",()=>{});
        var downloadIcon=Small("downloads","Download update",()=>{});
        var browse=Small("folder","Open installer folder",()=>{});
        var releasePage=Small("link","Open releases",()=>{if(feed.ReleasePage is {} url)ShortcutService.Open(new(){Target=url.AbsoluteUri});});
        var notes=new ContentControl();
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
        var actions=new DockPanel{LastChildFill=false};
        var icons=new StackPanel{Orientation=Orientation.Horizontal};
        foreach(var b in new[]{checkIcon,downloadIcon,browse,releasePage}){b.Margin=new(8,12,0,0);icons.Children.Add(b);}
        DockPanel.SetDock(icons,Dock.Right);actions.Children.Add(icons);
        foreach(var button in new[]{install,download,check}){DockPanel.SetDock(button,Dock.Left);actions.Children.Add(button);}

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
            bool canGet=packageReady && !feed.Busy && !working;
            check.IsEnabled=feed.Enabled && !feed.Busy && !working;
            download.IsEnabled=canGet;install.IsEnabled=canGet;
            bool showInstall=packageReady && MayBiAutoUpdate.CanInstall,showDownload=packageReady && !showInstall;
            install.Visibility=showInstall?Visibility.Visible:Visibility.Collapsed;
            download.Visibility=showDownload?Visibility.Visible:Visibility.Collapsed;
            check.Visibility=packageReady?Visibility.Collapsed:Visibility.Visible;
            checkIcon.Visibility=packageReady?Visibility.Visible:Visibility.Collapsed;checkIcon.IsEnabled=check.IsEnabled;
            downloadIcon.Visibility=showInstall?Visibility.Visible:Visibility.Collapsed;downloadIcon.IsEnabled=canGet;
            browse.IsEnabled=!working && sameDownload;browse.Visibility=sameDownload?Visibility.Visible:Visibility.Collapsed;
            releasePage.IsEnabled=feed.Enabled;
            string signature=string.Join("|",feed.History.Select(h=>h.Version+":"+h.Notes.Length))+"|"+release?.Version;
            if(!Equals(notes.Tag,signature))
            {
                notes.Tag=signature;
                notes.Content=ReleaseHistoryView(feed);
            }
        }
        async System.Threading.Tasks.Task CheckNow(){actionStatus=null;await feed.Check(true);Refresh();}
        check.Click+=async (_,_)=>await CheckNow();
        checkIcon.Click+=async (_,_)=>await CheckNow();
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
        downloadIcon.Click+=async (_,_)=>await GetInstaller(false);
        install.Click+=async (_,_)=>await GetInstaller(true);
        browse.Click+=(_,_)=>{if(downloaded!=null)ShortcutService.Open(new(){Target=Path.GetDirectoryName(downloaded.Path)!});};

        var overview=Section("MayBi updates",version,state,progressBar,actions,automatic,mode);
        bool opened=false;
        overview.Loaded+=async (_,_)=>
        {
            feed.Changed+=Refresh;Refresh();
            if(feed.History.Count==0)_=feed.LoadHistory();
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
