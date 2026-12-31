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
    internal LocalActivityJournal LocalJournal=>localJournal;
    internal void InitializeOrganizationFeatures()
    {
        localJournal=new(App.Store);RecentDownloads=new(App.Store);InitializeForegroundUsage();App.SettingsChanged+=OrganizationSettingsChanged;UrlDownloads.Changed+=UrlDownloadChanged;
        OrganizationSettingsChanged();
    }
    internal void DisposeOrganizationFeatures()
    {
        App.SettingsChanged-=OrganizationSettingsChanged;
        UrlDownloads.Changed-=UrlDownloadChanged;UrlDownloads.Dispose();
        DisposeForegroundUsage();
    }
    private void OrganizationSettingsChanged()
    {
        App.Settings.NormalizeOrganizationFeatures();
        ConfigureForegroundUsage();
        localJournal.Configure(App.Settings.LocalActivityHistory,App.Settings.LocalActivityRetentionDays,DateTimeOffset.UtcNow);
        App.Notifications.ConfigureHistory(App.Store.DirectoryPath,App.Settings.PersistNotificationHistory,App.Settings.NotificationHistoryRetentionDays,DateTimeOffset.UtcNow);
    }
    internal void RecordLocalActivity(string kind)
    {
        if(IsDisposed)return;
        if(!App.Dispatcher.CheckAccess()){App.Dispatcher.BeginInvoke(()=>RecordLocalActivity(kind));return;}
        if(localJournal==null)return;localJournal.Record(kind,DateTimeOffset.UtcNow);RaiseChanged();
    }
    internal FrameworkElement? OrganizationFeaturesPage(string id,ToolPageNavigation? navigation=null)=>id switch
    {
        "tools-downloads"=>UrlDownloadControls(navigation),"tools-history"=>LocalHistoryPage(navigation),"tools-pc-health"=>PcHealthPage(navigation),_=>null
    };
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
        body.Children.Add(UI.Text(App.Settings.LocalActivityRetentionDays==0?Localization.Text("Retention: always · up to 300 events"):Localization.Format("Retention: {0} days · up to 300 events",App.Settings.LocalActivityRetentionDays),11,MayFinderAppearance.Muted));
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
        // The panel around this page already says "PC status".
        var body=new StackPanel();
        var about=DesktopCaption("Uses MayBi's shared monitor. A single sample does not identify the cause of a slowdown. Temperatures depend on available sensors.",11,true);about.Margin=new(0,3,0,10);body.Children.Add(about);
        if(App.FinderWidgets is {} widgets)
        {
            body.Children.Add(widgets.BuildHealthView());
            var status=DesktopCaption("Export contains CPU, memory and disk totals only. Process names and personal files are excluded.",11,true);status.Margin=new(0,10,0,3);body.Children.Add(status);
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
