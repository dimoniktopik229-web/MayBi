using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace MayBi;

internal sealed partial class MayBiTools
{
    private LocalActivityJournal localJournal=null!;
    internal MayBiUrlDownload UrlDownloads {get;}=new();
    internal DownloadArrivalHistory DownloadHistory {get;}=new();
    private DownloadArrivals? observedDownloads;
    internal LocalActivityJournal LocalJournal=>localJournal;
    internal void InitializeOrganizationFeatures()
    {
        localJournal=new(App.Store);InitializeForegroundUsage();App.SettingsChanged+=OrganizationSettingsChanged;UrlDownloads.Changed+=UrlDownloadChanged;
        OrganizationSettingsChanged();
    }
    internal void DisposeOrganizationFeatures()
    {
        App.SettingsChanged-=OrganizationSettingsChanged;
        UrlDownloads.Changed-=UrlDownloadChanged;UrlDownloads.Dispose();
        DisposeForegroundUsage();
        if(observedDownloads!=null)observedDownloads.Arrived-=OrganizationDownloadArrived;
    }
    private void OrganizationSettingsChanged()
    {
        App.Settings.NormalizeOrganizationFeatures();
        ConfigureForegroundUsage();
        localJournal.Configure(App.Settings.LocalActivityHistory,App.Settings.LocalActivityRetentionDays,DateTimeOffset.UtcNow);
        App.Notifications.ConfigureHistory(App.Store.DirectoryPath,App.Settings.PersistNotificationHistory,App.Settings.NotificationHistoryRetentionDays,DateTimeOffset.UtcNow);
        if(!ReferenceEquals(observedDownloads,App.Downloads))
        {
            if(observedDownloads!=null)observedDownloads.Arrived-=OrganizationDownloadArrived;
            observedDownloads=App.Downloads;if(observedDownloads!=null)observedDownloads.Arrived+=OrganizationDownloadArrived;
        }
    }
    internal void RefreshOrganizationFeatures()=>OrganizationSettingsChanged();
    private void OrganizationDownloadArrived(string[] paths)
    {
        var source=observedDownloads;
        App.Dispatcher.BeginInvoke(()=>
        {
            if(IsDisposed||!App.Settings.DownloadsEnabled||source?.Running!=true||!ReferenceEquals(App.Downloads,source)||paths.Any(p=>!string.Equals(Path.GetDirectoryName(p),source.Folder,StringComparison.OrdinalIgnoreCase)))return;
            var fresh=paths.Where(path=>!DownloadHistory.Items.Any(item=>item.Path.Equals(path,StringComparison.OrdinalIgnoreCase))).ToArray();if(fresh.Length==0)return;
            DownloadHistory.Add(fresh,DateTimeOffset.UtcNow);RecordLocalActivity("download-arrived");RaiseChanged();
        });
    }
    internal void RecordLocalActivity(string kind)
    {
        if(IsDisposed)return;
        if(!App.Dispatcher.CheckAccess()){App.Dispatcher.BeginInvoke(()=>RecordLocalActivity(kind));return;}
        if(localJournal==null)return;localJournal.Record(kind,DateTimeOffset.UtcNow);RaiseChanged();
    }
    internal FrameworkElement? OrganizationFeaturesPage(string id,ToolPageNavigation? navigation=null)=>id switch
    {
        "tools-downloads"=>DownloadHistoryPage(navigation),"tools-history"=>LocalHistoryPage(navigation),"tools-pc-health"=>PcHealthPage(navigation),_=>null
    };
    private FrameworkElement DownloadHistoryPage(ToolPageNavigation? navigation)
    {
        var body=new StackPanel();body.Children.Add(UrlDownloadControls(navigation));body.Children.Add(DesktopCaption("Arrivals in the watched folder",15));
        body.Children.Add(DesktopCaption("Files detected during this MayBi session. Browser progress, speed and pause are unavailable.",11,true));
        body.Children.Add(UI.Text(App.Downloads?.Running==true?App.Downloads.Folder:Localization.Text("Folder monitoring is off or unavailable."),11,MayFinderAppearance.Muted));
        body.Children.Add(SecondaryRow(navigation!=null,DesktopButton("Download monitoring settings",()=>App.ShowSettings("Notifications")),DesktopButton("Refresh list",()=>Navigate(navigation,"tools-downloads"))));
        if(DownloadHistory.Items.Count==0)body.Children.Add(DesktopCaption("No new arrivals in this session",12,true));
        foreach(var entry in DownloadHistory.Items.ToArray())
        {
            string path=entry.Path;bool exists=File.Exists(path);var row=new StackPanel();
            row.Children.Add(UI.Text(Path.GetFileName(path),13,MayFinderAppearance.Ink));
            row.Children.Add(UI.Text(entry.At.ToLocalTime().ToString("g",Localization.DisplayCulture)+(exists?"":" · "+Localization.Text("File not found")),11,MayFinderAppearance.Muted));
            var open=DesktopButton("Open file",()=>OrganizationOpen(path,false));open.IsEnabled=exists;
            var show=DesktopButton("Show in folder",()=>OrganizationOpen(path,true));show.IsEnabled=exists;
            var shelf=DesktopButton("Add to file shelf",()=>{App.Productivity.AddFiles(new[]{path});Navigate(navigation,"tools-downloads");});shelf.IsEnabled=exists&&App.Productivity.Shelf.Count<40&&!App.Productivity.Shelf.Any(e=>e.Path.Equals(path,StringComparison.OrdinalIgnoreCase));
            row.Children.Add(SecondaryRow(navigation!=null,3,108,open,show,shelf));
            body.Children.Add(DesktopCard(row));
        }
        body.Children.Add(DesktopButton("Clear arrival list",()=>{DownloadHistory.Clear();Navigate(navigation,"tools-downloads");}));return body;
    }
    private void OrganizationOpen(string path,bool folder)
    {
        try
        {
            if (!File.Exists(path)) return;
            if (!folder) ShortcutService.Open(new() { Target = path });
            else if (!ExplorerLaunch.TryRevealConfiguredItem(path)) throw new IOException(Localization.Text("Could not show file"));
        }
        catch(Exception ex){App.Store.Log(ex);App.Notify(Localization.Text("Could not open file"),Localization.Text("The file may have moved or become unavailable."));}
    }
    private FrameworkElement LocalHistoryPage(ToolPageNavigation? navigation)
    {
        localJournal.Configure(App.Settings.LocalActivityHistory,App.Settings.LocalActivityRetentionDays,DateTimeOffset.UtcNow);
        var body=new StackPanel();body.Children.Add(ForegroundUsageView(navigation!=null));body.Children.Add(DesktopCaption("Local activity history",navigation==null?15:13));
        body.Children.Add(DesktopCaption("Only completed MayBi actions are recorded. File paths, note text, clipboard and recognized text are not included.",11,true));
        body.Children.Add(DesktopCheck("Keep local activity history",App.Settings.LocalActivityHistory,value=>{App.Settings.LocalActivityHistory=value;App.ChangeSettings();Navigate(navigation,"tools-history");}));
        body.Children.Add(UI.Text(Localization.Format("Retention: {0} days · up to 300 events",App.Settings.LocalActivityRetentionDays),11,MayFinderAppearance.Muted));
        var historySettings=DesktopButton("History settings",()=>App.ShowSettings("OrganizationTools"));
        var clearHistory=DesktopButton("Clear local activity history",()=>{localJournal.Clear();Navigate(navigation,"tools-history");});
        body.Children.Add(navigation==null?historySettings:SecondaryRow(true,historySettings,clearHistory));
        if(!App.Settings.LocalActivityHistory)body.Children.Add(DesktopCaption("Collection is paused. Clear history to erase saved events.",11,true));
        if(localJournal.Error.Length>0)body.Children.Add(DesktopCaption(localJournal.Error,11,true));
        foreach(var entry in localJournal.Items)
        {
            var row=new StackPanel();row.Children.Add(SecondaryRow(navigation!=null,DesktopCaption(LocalActivityJournal.Caption(entry.Kind)!,12),UI.Text(entry.At.ToLocalTime().ToString("g",Localization.DisplayCulture),11,MayFinderAppearance.Muted)));body.Children.Add(DesktopCard(row));
        }
        if(localJournal.Items.Count==0)body.Children.Add(DesktopCaption("No recorded MayBi actions",12,true));
        if(navigation==null)body.Children.Add(clearHistory);return body;
    }
    private FrameworkElement PcHealthPage(ToolPageNavigation? navigation)
    {
        var body=new StackPanel();if(navigation==null)body.Children.Add(DesktopCaption("PC status",15));
        body.Children.Add(DesktopCaption("Uses MayBi's shared monitor. A single sample does not identify the cause of a slowdown. Temperatures depend on available sensors.",11,true));
        if(App.FinderWidgets is {} widgets)
        {
            body.Children.Add(widgets.BuildHealthView());
            var status=DesktopCaption("Export contains CPU, memory and disk totals only. Process names and personal files are excluded.",11,true);body.Children.Add(status);
            body.Children.Add(DesktopButton("Export PC status…",()=>
            {
                using var lease=navigation?.SuspendForPicker();var picker=new Microsoft.Win32.SaveFileDialog{Title=Localization.Text("Export PC status"),Filter="JSON|*.json",FileName="MayBi-PC-status.json",DefaultExt=".json",AddExtension=true};
                if(picker.ShowDialog()!=true||navigation?.IsCurrent==false)return;
                try{File.WriteAllText(picker.FileName,widgets.HealthReport());status.Text=Localization.Text("PC status exported");}catch{status.Text=Localization.Text("Could not export PC status.");}
            }));
        }
        else body.Children.Add(DesktopCaption("System information unavailable.",12,true));
        body.Children.Add(DesktopCaption("MayBi diagnostics are separate from PC status.",11,true));
        body.Children.Add(DesktopButton("MayBi private diagnostics",()=>App.ShowSettings("Application")));return body;
    }
}
