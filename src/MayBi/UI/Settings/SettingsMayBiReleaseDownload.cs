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
        // Mockup v3-33 (mk34-33-updates): the version card, how to update, and the version before this one.
        var feed=app.ReleaseFeed;
        var versionTitle=UI.Heading(Localization.Format("MayBi {0}",OfficialUpdates.InstalledVersion),24);versionTitle.FontWeight=FontWeights.SemiBold;
        var dot=new System.Windows.Shapes.Ellipse{Width=8,Height=8,Margin=new(0,0,8,0),VerticalAlignment=VerticalAlignment.Center};
        var state=UI.Caption("",12.5,UI.Muted);state.FontWeight=FontWeights.SemiBold;
        AutomationProperties.SetLiveSetting(state,AutomationLiveSetting.Polite);
        var stateLine=new DockPanel{Margin=new(0,4,0,0)};DockPanel.SetDock(dot,Dock.Left);stateLine.Children.Add(dot);stateLine.Children.Add(state);
        // Second line under the status: download size, progress in MB, or when MayBi last checked.
        var details=UI.Caption("",12,UI.Muted);details.Margin=new(0,4,0,0);
        var progressBar=new ProgressBar{Minimum=0,Maximum=100,Height=8,Margin=new(0,10,0,0),Visibility=Visibility.Collapsed};
        UI.LocalizedName(progressBar,"Update download progress");
        Button Action(string title,string caption,bool primary=false)
        {
            var button=UI.Button(Localization.Text(caption),()=>{},primary);
            UI.LocalizedName(button,title);button.Padding=new(18,7,18,8);button.MinHeight=38;button.Margin=new(8,0,0,0);button.Tag=new CornerRadius(10);
            return button;
        }
        var install=Action("Install update and restart","Install and restart",true);
        var check=Action("Check MayBi releases","Check now",true);
        var download=Action("Download MayBi update","Download update",true);
        var pause=Action("Pause download","Pause");
        var checkAgain=Action("Check MayBi releases again","Check now");
        var browse=Action("Open installer folder","Open folder¦updates");
        var releasePage=PagePill("Open releases",()=>{if(feed.ReleasePage is {} url)ShortcutService.Open(new(){Target=url.AbsoluteUri});});
        var news=new StackPanel();
        var notes=new ContentControl{Visibility=Visibility.Collapsed,Margin=new(0,12,0,0)};
        UI.LocalizedName(notes,"What’s new");
        var automatic=GeneralSwitch(Draft.AutoInstallMayBiUpdates,value=>Draft.AutoInstallMayBiUpdates=value);
        automatic.IsEnabled=MayBiAutoUpdate.CanInstall;
        UI.LocalizedName(automatic,"Update MayBi automatically");
        AutomationProperties.SetAutomationId(automatic,"updates-automatic");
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
                :!working && release==null && !feed.Busy && feed.LastChecked is {} checkedAt?Localization.Format(checkedAt.ToLocalTime().Date==DateTime.Today?"Checked today at {0}¦updates":"Last checked at {0}",checkedAt.ToLocalTime().ToString("t",Localization.DisplayCulture))
                // The settings shots have no real check to report.
                :app.DiagnosticMode && release==null?Localization.Format("Checked today at {0}¦updates","12:00")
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
            checkAgain.Visibility=packageReady?Visibility.Visible:Visibility.Collapsed;checkAgain.IsEnabled=check.IsEnabled;
            browse.IsEnabled=!working && sameDownload;browse.Visibility=sameDownload?Visibility.Visible:Visibility.Collapsed;
            releasePage.IsEnabled=feed.Enabled;
            bool latest=actionStatus==null && !feed.Busy && release==null && (feed.LastChecked!=null || app.DiagnosticMode);
            var tone=latest?UI.Brush("#5BE07F"):(Brush)UI.Muted;
            if(latest)state.Text=Localization.Text("Latest version¦updates");
            state.Foreground=tone;dot.Fill=tone;
            string signature=string.Join("|",feed.History.Select(h=>h.Version+":"+h.Notes.Length))+"|"+release?.Version;
            if(!Equals(notes.Tag,signature))
            {
                notes.Tag=signature;
                notes.Content=ReleaseHistoryView(feed);
                UpdateNews(news,feed);
            }
        }
        async System.Threading.Tasks.Task CheckNow(){actionStatus=null;await feed.Check(true);Refresh();}
        check.Click+=async (_,_)=>await CheckNow();
        checkAgain.Click+=async (_,_)=>await CheckNow();
        async System.Threading.Tasks.Task GetInstaller(bool apply)
        {
            if(working || (apply && !ConfirmDiscardUnapplied()))return;
            var mayRestart=ConfirmLaterChanges();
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
                    await UpdateHandoff.Prepare(app,mayRestart,false,downloaded);
                }
            }
            catch(Exception error)
            {
                if(error is not (OperationCanceledException or UpdateHandoff.PostponedException))app.Store.Log(error);
                // Kept open by the person's own answer: the installer simply stays ready.
                actionStatus=error.GetType()==typeof(UpdateHandoff.PostponedException)?"MayBi installer downloaded and verified.":error is UpdateHandoff.MediaWindowsOpenException?UpdateHandoff.MediaWindowsOpenException.Text:installing?"The update could not be installed. Your app is unchanged.":MayBiReleaseDownload.Describe(error);
            }
            finally{working=false;downloading=null;downloadPercent=-1;progressBar.Visibility=Visibility.Collapsed;Refresh();}
        }
        pause.Click+=(_,_)=>{downloading?.Cancel();Refresh();};
        download.Click+=async (_,_)=>await GetInstaller(false);
        install.Click+=async (_,_)=>await GetInstaller(true);
        browse.Click+=(_,_)=>{if(downloaded!=null)ShortcutService.Open(new(){Target=Path.GetDirectoryName(downloaded.Path)!});};

        var actions=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Right};
        foreach(var button in new[]{pause,browse,checkAgain,check,download,install})actions.Children.Add(button);
        var mark=CreateHomeBrandMark(88,88);mark.Margin=new(0,0,22,0);
        var text=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Children={versionTitle,stateLine,details,progressBar}};
        var head=new Grid();
        head.ColumnDefinitions.Add(new(){Width=GridLength.Auto});head.ColumnDefinitions.Add(new());head.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
        Grid.SetColumn(text,1);Grid.SetColumn(actions,2);
        head.Children.Add(mark);head.Children.Add(text);head.Children.Add(actions);

        var newsTitle=UI.Text(Localization.Text("What’s new").ToUpper(System.Globalization.CultureInfo.CurrentCulture),11,SettingsTheme.NeutralAccent);
        newsTitle.FontWeight=FontWeights.SemiBold;newsTitle.Margin=new(0,0,0,10);AutomationProperties.SetHeadingLevel(newsTitle,AutomationHeadingLevel.Level2);
        MayFinderAppearance.Preserve(newsTitle);
        var allChanges=PagePill("All changes¦updates",()=>notes.Visibility=notes.Visibility==Visibility.Visible?Visibility.Collapsed:Visibility.Visible);
        allChanges.VerticalAlignment=VerticalAlignment.Bottom;allChanges.HorizontalAlignment=HorizontalAlignment.Right;
        releasePage.Margin=new(0,0,8,0);releasePage.VerticalAlignment=VerticalAlignment.Bottom;
        allChanges.Margin=new(0);allChanges.Height=releasePage.Height=34;
        var links=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Bottom,Children={releasePage,allChanges}};
        var newsLine=new DockPanel();DockPanel.SetDock(links,Dock.Right);newsLine.Children.Add(links);
        newsLine.Children.Add(new StackPanel{Children={newsTitle,news}});
        var divider=new Border{Height=1,Background=SettingsTheme.LineSoft,Margin=new(0,20,0,22)};MayFinderAppearance.Preserve(divider);
        var newsBlock=new StackPanel{Children={newsLine,notes}};
        var whatsNew=new Border{Tag="What’s new",Child=new StackPanel{Children={divider,newsBlock}},Background=Brushes.Transparent};
        MayFinderAppearance.Preserve(whatsNew);
        var summary=PageCard(null,new StackPanel{Children={head,whatsNew}});

        var channel=StartChoice("Which versions to get¦updates",["Regular¦updates","Trial¦updates"],Draft.MayBiUpdateChannel=="Beta"?1:0,
            index=>Draft.MayBiUpdateChannel=index==1?"Beta":"Stable");
        var how=PageCard("How to update¦updates",
            CardRow("Update MayBi automatically",MayBiAutoUpdate.CanInstall?"Downloads and installs by itself, then MayBi restarts.":"This portable copy can download the installer here. Run it to install MayBi.",automatic),
            CardRow("Which versions to get¦updates","Trial versions come out earlier but can have errors.",channel));

        var page33=new StackPanel{Children={summary,how,PreviousVersionCard()}};
        var card=TaggedCard("MayBi updates",new Border{Child=page33});
        bool opened=false;
        card.Loaded+=async (_,_)=>
        {
            feed.Changed+=Refresh;Refresh();
            if(feed.History.Count==0)_=feed.LoadHistory();
            if(opened || feed.Available!=null || feed.Busy || app.DiagnosticMode)return;
            opened=true;
            await feed.Check();
        };
        card.Unloaded+=(_,_)=>feed.Changed-=Refresh;
        page.Children.Add(card);
        Refresh();
    }

    // Three lines of the newest release notes: the installed version, or the one on offer.
    // The filled marks of mockup 33: sparkle, game pad, wrench (Fluent 20 px).
    private static readonly string[] newsMarks=
    [
        "F1 M7.4 12.8a1.04 1.04 0 0 0 1.59-.51l.45-1.37a2.3 2.3 0 0 1 1.47-1.48l1.4-.45A1.04 1.04 0 0 0 12.25 7l-1.37-.45A2.3 2.3 0 0 1 9.4 5.08L8.95 3.7a1 1 0 0 0-.82-.68 1.04 1.04 0 0 0-1.15.7l-.46 1.4a2.3 2.3 0 0 1-1.44 1.45L3.7 7a1.04 1.04 0 0 0 .02 1.97l1.37.45a2.3 2.3 0 0 1 1.48 1.48l.46 1.4q.1.3.38.5m6.14 4.05a.8.8 0 0 0 1.22-.4l.25-.76a1.1 1.1 0 0 1 .68-.68l.77-.25a.8.8 0 0 0-.02-1.52l-.77-.25a1.1 1.1 0 0 1-.68-.68l-.25-.77a.8.8 0 0 0-1.52.01l-.24.76a1.1 1.1 0 0 1-.67.68l-.77.25a.8.8 0 0 0 0 1.52l.77.25a1.1 1.1 0 0 1 .68.68l.25.77q.09.25.3.4",
        "F1 M7.5 4a5.5 5.5 0 1 0 0 11h5a5.5 5.5 0 1 0 0-11zM6 7.5a.5.5 0 0 1 1 0V9h1.5a.5.5 0 0 1 0 1H7v1.5a.5.5 0 0 1-1 0V10H4.5a.5.5 0 0 1 0-1H6zm9 .5a1 1 0 1 1-2 0 1 1 0 0 1 2 0m-3 4a1 1 0 1 1 0-2 1 1 0 0 1 0 2",
        "F1 M13.5 2a4.5 4.5 0 0 0-4.42 5.36l-6.42 6.66a2.36 2.36 0 0 0 3.37 3.3l6.37-6.46a4.5 4.5 0 0 0 5.49-5.37.5.5 0 0 0-.84-.24L14.5 7.79 12.2 5.5l2.55-2.55a.5.5 0 0 0-.24-.84 5 5 0 0 0-1-.11",
    ];

    private void UpdateNews(StackPanel list,MayBiReleaseFeed feed)
    {
        list.Children.Clear();
        var installed=OfficialUpdates.InstalledVersion;
        string notes=feed.Available?.Notes??feed.History.FirstOrDefault(r=>r.Version==installed)?.Notes??"";
        var lines=notes.Replace("\r","").Split('\n').Select(line=>line.Trim()).Where(line=>line.Length>0 && line[0]!='#')
            .Select(line=>releaseNoteTarget.Replace(line.TrimStart('-','*','•',' '),"").Replace("**",""))
            // GitHub ends generated notes with a bare link to the list of commits; that is not news.
            .Where(line=>!line.StartsWith("Full Changelog",StringComparison.OrdinalIgnoreCase)&&!line.StartsWith("http",StringComparison.OrdinalIgnoreCase)).Take(3).ToList();
        if(lines.Count==0 && app.DiagnosticMode)
            lines=["Настройки в новом виде, с живым превью","Игровой режим сам выключается после игры","Программа больше не падает при выходе"];
        if(lines.Count==0)
        {
            list.Children.Add(UI.Caption("Release notes will appear here when an update is available.",12,UI.Muted));
            return;
        }
        for(int i=0;i<lines.Count;i++)
        {
            var icon=new System.Windows.Shapes.Path{Data=Geometry.Parse(newsMarks[i]),Fill=SettingsTheme.NeutralAccent,Width=16,Height=16,Stretch=Stretch.Uniform,Margin=new(0,1,11,0)};icon.VerticalAlignment=VerticalAlignment.Top;
            var text=UI.Text(lines[i],13.5,SettingsTheme.Bone);text.TextWrapping=TextWrapping.Wrap;
            var row=new DockPanel{Margin=new(0,i==0?0:10,16,0)};DockPanel.SetDock(icon,Dock.Left);row.Children.Add(icon);row.Children.Add(text);
            list.Children.Add(row);
        }
    }

    private Border PreviousVersionCard()
    {
        UpdateSnapshot? saved=null;
        if(!app.DiagnosticMode && MayBiAutoUpdate.CanInstall)
            try{if(UpdateRecovery.PreviousId() is {} id)saved=UpdateRecovery.Read(id,false);}
            catch(Exception error) when(error is IOException or UnauthorizedAccessException or System.Text.Json.JsonException){app.Store.Log(error);}
        if(app.DiagnosticMode)saved=new(){Version="2.26.6",Created=new DateTimeOffset(2026,12,18,12,0,0,TimeSpan.Zero)};
        const string name="Go back if the new one is not to your liking";
        const string help="Settings return to how they were before the update. It will not update by itself until you turn that on.";
        FrameworkElement content;
        if(saved==null)content=UI.Caption("Nothing to go back to yet. The previous version is kept when MayBi updates.",12,UI.Muted);
        else
        {
            var back=PagePill("Go back¦updates",async()=>
            {
                if(app.DiagnosticMode || !ConfirmDiscardUnapplied())return;
                var mayRestart=ConfirmLaterChanges();
                if(MessageBox.Show(this,Localization.Format("Go back to MayBi {0}? Settings return to how they were then.",saved.Version),Title,MessageBoxButton.OKCancel,MessageBoxImage.Question)!=MessageBoxResult.OK)return;
                try{await UpdateHandoff.Prepare(app,mayRestart,true);}
                catch(Exception error){app.Store.Log(error);status.Text=Localization.Text("Could not go back. Your app is unchanged.");}
            });
            AutomationProperties.SetAutomationId(back,"updates-go-back");
            var version=UI.Text(Localization.Format("MayBi {0}",saved.Version),13.5,SettingsTheme.Bone);version.FontWeight=FontWeights.SemiBold;
            var labels=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Children=
            {
                version,
                UI.Caption(Localization.Format("Installed until {0}",saved.Created.ToLocalTime().ToString("d MMMM",Localization.DisplayCulture)),12,UI.Muted)
            }};
            var clock=new System.Windows.Shapes.Path{Data=Geometry.Parse("F1 M10 4a6 6 0 1 1-6 5.78.75.75 0 1 0-1.5-.06V10A7.5 7.5 0 1 0 5 4.41V3.25a.75.75 0 0 0-1.5 0v3c0 .41.34.75.75.75h3a.75.75 0 0 0 0-1.5H6.03A6 6 0 0 1 10 4m.5 2.25a.75.75 0 0 0-1.5 0v4c0 .41.34.75.75.75h3a.75.75 0 0 0 0-1.5H10.5z"),Fill=Brushes.White,Width=16,Height=16,Stretch=Stretch.Uniform};
            var mark=new Border{Width=36,Height=36,CornerRadius=new(10),Background=UI.Brush("#5B6577"),Child=clock,Margin=new(0,0,12,0),VerticalAlignment=VerticalAlignment.Center};
            var line=new DockPanel();DockPanel.SetDock(back,Dock.Right);line.Children.Add(back);DockPanel.SetDock(mark,Dock.Left);line.Children.Add(mark);line.Children.Add(labels);
            var frame=new Border{Child=line,Padding=new(16,10,12,10),CornerRadius=new(12),Background=SettingsTheme.CardRaised,BorderBrush=SettingsTheme.LineSoft,BorderThickness=new(1)};
            MayFinderAppearance.Preserve(frame);
            content=frame;
        }
        return PageCard("Previous versions¦updates",CardBlock(name,help,content));
    }
}
