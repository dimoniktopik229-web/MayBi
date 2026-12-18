using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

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
        // Second line under the status: download size, progress in MB, or when MayBi last checked.
        var details=UI.Caption("",12,UI.Muted);details.Margin=new(0,2,0,0);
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
        var pause=Action("Pause download","Pause");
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
        var actions=new DockPanel{LastChildFill=false};
        var icons=new StackPanel{Orientation=Orientation.Horizontal};
        foreach(var b in new[]{checkIcon,downloadIcon,browse,releasePage}){b.Margin=new(8,12,0,0);icons.Children.Add(b);}
        DockPanel.SetDock(icons,Dock.Right);actions.Children.Add(icons);
        foreach(var button in new[]{install,download,check,pause}){DockPanel.SetDock(button,Dock.Left);actions.Children.Add(button);}

        bool working=false;
        string? actionStatus=null;
        int downloadPercent=-1;
        System.Threading.CancellationTokenSource? downloading=null;
        // An installer that the automatic update already downloaded is ready here too.
        UpdateHandoff.StagedSetup? downloaded=MayBiAutoUpdate.Ready(app);
        static string Megabytes(long bytes)=>Math.Max(1,(long)Math.Round(bytes/1048576.0)).ToString("N0",Localization.DisplayCulture);
        void Refresh()
        {
            var release=feed.Available;
            bool packageReady=release?.Installer!=null;
            bool sameDownload=downloaded!=null && downloaded.Version==release?.Version && downloaded.Hash==release?.Installer?.Hash && File.Exists(downloaded.Path);
            string status=actionStatus!=null?Localization.Text(actionStatus):Localization.Text(feed.Status);
            if(actionStatus==null && !feed.Busy && release!=null && !packageReady)
                status=Localization.Text("A release is available, but it has no verified installer for this architecture.");
            Accessibility.Announce(state,status);
            long size=release?.Installer?.Size??0;
            string detail=working && downloadPercent>=100?Localization.Text("Checking the installer…")
                :working && downloadPercent>=0 && size>0?Localization.Format("Downloaded {0} of {1} MB",Megabytes(size*downloadPercent/100),Megabytes(size))
                :!working && sameDownload?Localization.Text("The installer is downloaded and verified.")
                :!working && packageReady && size>0?Localization.Format("Download size: {0} MB",Megabytes(size))
                :!working && release==null && !feed.Busy && feed.LastChecked is {} checkedAt?Localization.Format("Last checked at {0}",checkedAt.ToLocalTime().ToString("t",Localization.DisplayCulture))
                :"";
            details.Text=detail;details.Visibility=detail.Length>0?Visibility.Visible:Visibility.Collapsed;
            pause.Visibility=working && downloading!=null && downloadPercent<100?Visibility.Visible:Visibility.Collapsed;
            pause.IsEnabled=downloading is {IsCancellationRequested:false};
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
            working=true;actionStatus="Downloading and verifying the MayBi installer…";downloadPercent=-1;
            using var cancel=new System.Threading.CancellationTokenSource();downloading=cancel;
            progressBar.Value=0;progressBar.Visibility=Visibility.Visible;Refresh();
            bool installing=false;
            try
            {
                downloaded=await MayBiAutoUpdate.Stage(app,new Progress<int>(percent=>{progressBar.Value=percent;if(percent!=downloadPercent){downloadPercent=percent;Refresh();}}),cancel.Token)
                    ??throw new IOException("No verified MayBi installer.");
                actionStatus="MayBi installer downloaded and verified.";
                if(apply)
                {
                    installing=true;downloading=null;
                    actionStatus="Installing the update and restarting MayBi…";Refresh();
                    await UpdateHandoff.Prepare(app,false,downloaded);
                }
            }
            catch(Exception error)
            {
                if(error is not OperationCanceledException)app.Store.Log(error);
                actionStatus=installing?"The update could not be installed. Your app is unchanged.":MayBiReleaseDownload.Describe(error);
            }
            finally{working=false;downloading=null;downloadPercent=-1;progressBar.Visibility=Visibility.Collapsed;Refresh();}
        }
        pause.Click+=(_,_)=>{downloading?.Cancel();Refresh();};
        download.Click+=async (_,_)=>await GetInstaller(false);
        downloadIcon.Click+=async (_,_)=>await GetInstaller(false);
        install.Click+=async (_,_)=>await GetInstaller(true);
        browse.Click+=(_,_)=>{if(downloaded!=null)ShortcutService.Open(new(){Target=Path.GetDirectoryName(downloaded.Path)!});};

        // v3 template: page tabs, a wide card in place of the preview, then rows with colored icons.
        automatic.Content=null;
        var badge=SettingsRowIcons.SectionBadge("MayBi updates",Icons.Create("refresh",16,Brushes.White));
        badge.LayoutTransform=new ScaleTransform(1.6,1.6);badge.VerticalAlignment=VerticalAlignment.Top;badge.Margin=new(0,2,18,0);
        version.Margin=new(0);
        var summary=new StackPanel();
        foreach(var part in new UIElement[]{version,state,details,progressBar,actions}){if(part is FrameworkElement{Parent:Panel old})old.Children.Remove(part);summary.Children.Add(part);}
        state.Margin=new(0,8,0,0);
        var heroBody=new DockPanel();DockPanel.SetDock(badge,Dock.Left);heroBody.Children.Add(badge);heroBody.Children.Add(summary);
        var glass=new Border{Child=heroBody,Padding=new(22,18,22,16),CornerRadius=new(16),MaxWidth=620,Margin=new(28,24,28,24),VerticalAlignment=VerticalAlignment.Center,
            Background=Accessibility.HighContrast?SystemColors.WindowBrush:UI.Brush("#E01C1C1E"),BorderBrush=UI.Brush("#26FFFFFF"),BorderThickness=new(1)};
        var hero=new Border{Child=glass,CornerRadius=new(14),BorderThickness=new(1),BorderBrush=PreviewCardRim,Background=PreviewCardWallpaper,MinHeight=236,Margin=new(0,0,0,14),ClipToBounds=true};
        UI.LocalizedName(hero,"MayBi updates");
        var rows=new StackPanel();
        rows.Children.Add(RowFrame(RowLayout(RowHeading(RowBadge("Update MayBi automatically"),RowTitle("Update MayBi automatically"),
            MayBiAutoUpdate.CanInstall?"Automatic installation restarts MayBi after verifying the download.":"This portable copy can download the installer here. Run it to install MayBi."),automatic)));
        var updatesTab=new StackPanel();updatesTab.Children.Add(hero);updatesTab.Children.Add(rows);
        var notesTab=new StackPanel{Visibility=Visibility.Collapsed};
        var notesTitle=RowTitle("What’s new");notesTitle.Margin=new(2,0,0,10);notesTab.Children.Add(notesTitle);notesTab.Children.Add(notes);
        var strip=new SettingsTabStrip();
        strip.Add("MayBi updates","updates-tab:main",()=>{updatesTab.Visibility=Visibility.Visible;notesTab.Visibility=Visibility.Collapsed;});
        strip.Add("What’s new","updates-tab:notes",()=>{updatesTab.Visibility=Visibility.Collapsed;notesTab.Visibility=Visibility.Visible;});
        strip.Select(0);
        pageTabsHost.Content=strip;
        bool opened=false;
        updatesTab.Loaded+=async (_,_)=>
        {
            feed.Changed+=Refresh;Refresh();
            if(feed.History.Count==0)_=feed.LoadHistory();
            if(opened || feed.Available!=null || feed.Busy || app.DiagnosticMode)return;
            opened=true;
            await feed.Check();
        };
        updatesTab.Unloaded+=(_,_)=>feed.Changed-=Refresh;
        page.Children.Add(updatesTab);
        page.Children.Add(notesTab);
        Refresh();
    }
}
