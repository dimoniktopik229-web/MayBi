using System;
using System.Linq;
using System.IO;
using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Forms=System.Windows.Forms;

namespace MayBi;

public sealed partial class SettingsWindow
{
    private void MayFinderSettings()
    {
        var s=Draft;var body=new StackPanel();
        var finderStyle=new ComboBox{SelectedValuePath="Tag"};foreach(var choice in new[]{(Id:"Glass",Caption:"Liquid glass"),(Id:"Dark",Caption:"Black theme"),(Id:"Light",Caption:"White theme"),(Id:"System",Caption:"Follow Windows")})finderStyle.Items.Add(new ComboBoxItem{Tag=choice.Id,Content=Localization.Text(choice.Caption)});UI.LocalizedName(finderStyle,"MayFinder appearance");finderStyle.SelectedValue=s.MayFinderStyle;finderStyle.SelectionChanged+=(_,_)=>{if(finderStyle.SelectedValue is string value){s.MayFinderStyle=value;Save();}};body.Children.Add(finderStyle);

        var rightCapsule=Check("Show right capsule",s.MayFinderRightCapsuleEnabled,value=>s.MayFinderRightCapsuleEnabled=value);
        AutomationProperties.SetAutomationId(rightCapsule,"Show right capsule");
        AutomationProperties.SetHelpText(rightCapsule,Localization.Text("Show input language, system tray, notifications and quick controls beside the island."));
        body.Children.Add(rightCapsule);
        body.Children.Add(UI.Caption("Show input language, system tray, notifications and quick controls beside the island.",11,UI.Muted));
        page.Children.Add(Section("MayFinder appearance",body));
        FinderSlotSettings();
        FinderCapsuleSizingSettings();
        var edge=new StackPanel();
        edge.Children.Add(UI.Caption("Monitoring pins start beside MayBi Start. Enable positioning below to drag them anywhere on a display. Outside positioning mode, click a pin for details.",11,UI.Muted));
        edge.Children.Add(Check("Pin CPU",s.MayFinderEdgeCpuEnabled,v=>s.MayFinderEdgeCpuEnabled=v));
        edge.Children.Add(Check("Pin RAM",s.MayFinderEdgeRamEnabled,v=>s.MayFinderEdgeRamEnabled=v));
        edge.Children.Add(Check("Pin GPU",s.MayFinderEdgeGpuEnabled,v=>s.MayFinderEdgeGpuEnabled=v));
        edge.Children.Add(Check("Pin network",s.MayFinderEdgeNetworkEnabled,v=>s.MayFinderEdgeNetworkEnabled=v));
        foreach(string drive in MayFinderDrivePins.Available().Concat(new[]{"C:"}).Concat(MayFinderDrivePins.Selected(s)).Distinct(StringComparer.OrdinalIgnoreCase))
        {string id=drive;string caption=Localization.Format("Pin disk {0}",id);var toggle=Check(caption,MayFinderDrivePins.Enabled(s,id),v=>MayFinderDrivePins.Set(s,id,v));AutomationProperties.SetAutomationId(toggle,"Pin disk "+id);AutomationProperties.SetName(toggle,caption);edge.Children.Add(toggle);}
        edge.Children.Add(Check("Pin disk activity",s.MayFinderEdgeDiskActivityEnabled,v=>s.MayFinderEdgeDiskActivityEnabled=v));
        page.Children.Add(Section("Edge monitoring",edge));
        MonitoringPlacementSettings();
        MonitoringIntervals();
    }
    private void StartMenuSettings()
    {
        StartMonitoringSettings();
        var s=Draft;var body=new StackPanel();var placement=new StackPanel();var behavior=new StackPanel();
        body.Children.Add(Check("Enable MayBi Start",s.StartMenuEnabled,value=>s.StartMenuEnabled=value));
        var appearance=UI.CaptionButton("Start appearance",()=>Navigate(StartMenuAppearanceCategory));
        AutomationProperties.SetAutomationId(appearance,"StartMenuAppearanceLink");body.Children.Add(appearance);
        body.Children.Add(StartContentOptions());
        var sections=new StackPanel();
        sections.Children.Add(Check("Show greeting and date",s.StartShowGreeting,value=>s.StartShowGreeting=value));
        sections.Children.Add(Check("Show pinned apps",s.StartShowPinned,value=>s.StartShowPinned=value));
        sections.Children.Add(Check("Show tool row",s.StartShowTools,value=>s.StartShowTools=value));
        sections.Children.Add(Check("Hide empty sections",s.StartHideEmpty,value=>s.StartHideEmpty=value));
        sections.Children.Add(Check("Phone panel: open Phone Link button",s.StartPhoneOpenApp,value=>s.StartPhoneOpenApp=value));
        sections.Children.Add(Check("Phone panel: Windows phone settings button",s.StartPhoneWindowsSettings,value=>s.StartPhoneWindowsSettings=value));
        body.Children.Add(Section("Sections",sections));
        behavior.Children.Add(WindowsIntegrationLink("winStart"));
        behavior.Children.Add(UI.Caption("Win → MayBi · Ctrl+Win → Windows. Other Win shortcuts keep working. Turn this off to restore the normal Windows key.",11,UI.Muted));
        behavior.Children.Add(Check("Show Phone Link beside Start",s.StartMenuPhonePanel,value=>s.StartMenuPhonePanel=value));
        behavior.Children.Add(Check("Ask for a second click before shutting down",s.StartPowerConfirm,value=>s.StartPowerConfirm=value));
        placement.Children.Add(UI.Caption("Screen corner",12,UI.Muted));
        var corner=new ComboBox{SelectedValuePath="Tag"};
        string[] corners=["Bottom right","Bottom left","Top right","Top left"];
        for(int index=0;index<corners.Length;index++)
        {
            string id=CornerStartLayout.Corners[index];
            var option=new ComboBoxItem{Tag=id,Content=Localization.Text(corners[index])};
            AutomationProperties.SetAutomationId(option,"StartCornerOption."+id);
            corner.Items.Add(option);
        }
        corner.SelectedValue=s.StartMenuCorner;
        UI.LocalizedName(corner,"MayBi Start corner");
        AppearanceOptions.Decorate(corner,"desktop-start",s,CornerStartLayout.Corners);
        corner.SelectionChanged+=(_,_)=>{if(corner.SelectedValue is string id){s.StartMenuCorner=id;Save();}};
        placement.Children.Add(corner);
        placement.Children.Add(UI.Caption("Screen",12,UI.Muted));
        var screens=Forms.Screen.AllScreens;var monitor=new ComboBox{ItemTemplate=Localization.OptionTemplate,Tag=Array.FindIndex(screens,screen=>screen.Primary)+1};monitor.Items.Add("Primary display (automatic)");
        foreach(var screen in screens)monitor.Items.Add(screen.DeviceName+" · "+screen.Bounds.Width+" × "+screen.Bounds.Height);
        monitor.SelectedIndex=Array.FindIndex(screens,item=>item.DeviceName==s.StartMenuMonitor)+1;UI.LocalizedName(monitor,"MayBi Start display");
        AppearanceOptions.Decorate(monitor,"desktop-display",s);
        monitor.SelectionChanged+=(_,_)=>{if(monitor.SelectedIndex>=0){s.StartMenuMonitor=monitor.SelectedIndex==0?"":screens[monitor.SelectedIndex-1].DeviceName;Save();}};placement.Children.Add(monitor);
        placement.Children.Add(UI.Caption("MayBi Start sits at the corner of the work area. Click to open it. Esc or a click outside closes the menu.",12,UI.Muted));
        placement.Children.Add(UI.Caption("Drag the free edges or corner of the open Start to resize it.",12,UI.Muted));
        placement.Children.Add(UI.CaptionButton("Reset Start size",()=>{s.StartMenuWidth=s.StartMenuHeight=0;Save();Navigate("StartMenu");}));
        body.Children.Add(UI.Caption("Manage pinned apps in Shortcuts. Search also finds Notes, Timer, Calendar, Clipboard and File shelf.",12,UI.Muted));
        var tryStart=UI.CaptionButton("Try MayBi Start",app.OpenStartMenu,true);
        MayFinderAppearance.Preserve(tryStart);
        tryStart.Loaded+=(_,_)=>tryStart.Foreground=WallpaperButtonInk(tryStart.Background);
        body.Children.Add(tryStart);
        var pair=new Grid();pair.ColumnDefinitions.Add(new());pair.ColumnDefinitions.Add(new());pair.RowDefinitions.Add(new(){Height=GridLength.Auto});pair.RowDefinitions.Add(new(){Height=GridLength.Auto});
        Border Card(string title,UIElement child){var stack=new StackPanel();var label=UI.Caption(title,17);label.Margin=new(0,0,0,12);stack.Children.Add(label);stack.Children.Add(child);return new Border{Child=stack,Padding=new(16),Background=SettingsTheme.CardRaised,BorderBrush=SettingsTheme.Line,BorderThickness=new(1),CornerRadius=new(12),Margin=new(0,0,0,12)};}
        var positionCard=Card("Position & size",placement);var behaviorCard=Card("Behavior",behavior);pair.Children.Add(positionCard);pair.Children.Add(behaviorCard);
        void ArrangePair(){bool wide=pair.ActualWidth>=730;Grid.SetColumn(positionCard,0);Grid.SetColumnSpan(positionCard,wide?1:2);Grid.SetColumn(behaviorCard,wide?1:0);Grid.SetColumnSpan(behaviorCard,wide?1:2);Grid.SetRow(behaviorCard,wide?0:1);positionCard.Margin=new(0,0,wide?6:0,12);behaviorCard.Margin=new(wide?6:0,0,0,12);}
        pair.SizeChanged+=(_,_)=>ArrangePair();ArrangePair();body.Children.Add(pair);
        body.Children.Add(UI.CaptionButton("Manage pinned apps",()=>Navigate("Launch")));
        var searchSettings=new StackPanel();searchSettings.Children.Add(UI.Caption("Search engine",12,UI.Muted));
        var engine=new ComboBox{ItemsSource=StartWebSearch.Engines,SelectedItem=s.StartSearchEngine};UI.LocalizedName(engine,"Start search engine");
        engine.SelectionChanged+=(_,_)=>{if(engine.SelectedItem is string selected){s.StartSearchEngine=selected;Save();}};searchSettings.Children.Add(engine);
        searchSettings.Children.Add(UI.Caption("Browser",12,UI.Muted));
        var browser=new ComboBox{ItemsSource=new[]{Localization.Text("System default")}.Concat(s.StartBrowsers.Select(b=>b.Name)).ToArray(),SelectedIndex=s.StartBrowsers.FindIndex(b=>b.Path==s.StartSearchBrowser)+1};UI.LocalizedName(browser,"Start search browser");
        browser.SelectionChanged+=(_,_)=>{if(browser.SelectedIndex>=0){s.StartSearchBrowser=browser.SelectedIndex==0?"":s.StartBrowsers[browser.SelectedIndex-1].Path;Save();}};searchSettings.Children.Add(browser);
        searchSettings.Children.Add(UI.CaptionButton("Add browser…",()=>
        {
            var picker=new Microsoft.Win32.OpenFileDialog{Filter="Applications|*.exe",Title=Localization.Text("Choose your browser")};if(picker.ShowDialog(this)!=true)return;
            if(!s.StartBrowsers.Any(b=>b.Path.Equals(picker.FileName,StringComparison.OrdinalIgnoreCase)))s.StartBrowsers.Add(new(){Name=Path.GetFileNameWithoutExtension(picker.FileName),Path=picker.FileName});
            s.StartSearchBrowser=picker.FileName;Save();Navigate("StartMenu");
        }));
        searchSettings.Children.Add(UI.CaptionButton("Remove selected browser",()=>{if(browser.SelectedIndex<=0)return;s.StartBrowsers.RemoveAt(browser.SelectedIndex-1);s.StartSearchBrowser="";Save();Navigate("StartMenu");}));
        searchSettings.Children.Add(UI.Caption("Enter opens the first match. Ctrl+Enter searches the web. Text is sent to the browser only when you choose web search.",11,UI.Muted));
        searchSettings.Children.Add(Check("Search files with Everything",s.StartSearchEverything,value=>s.StartSearchEverything=value));
        searchSettings.Children.Add(UI.Caption("Everything must be running to return files. MayBi includes the official ES search helper.",11,UI.Muted));
        searchSettings.Children.Add(UI.Text(s.StartEverythingPath.Length>0?s.StartEverythingPath:Localization.Text("Everything.exe not selected"),11,UI.Muted));
        searchSettings.Children.Add(UI.CaptionButton("Choose Everything.exe…",()=>{var picker=new Microsoft.Win32.OpenFileDialog{Filter="Everything|Everything.exe|Applications|*.exe"};if(picker.ShowDialog(this)!=true)return;s.StartEverythingPath=picker.FileName;Save();Navigate("StartMenu");}));
        searchSettings.Children.Add(UI.CaptionButton("Start Everything",()=>
        {
            if(!File.Exists(s.StartEverythingPath)){MessageBox.Show(this,Localization.Text("Choose Everything.exe first."),Localization.Text("Everything"));return;}
            try{var info=new ProcessStartInfo(s.StartEverythingPath){UseShellExecute=true};info.ArgumentList.Add("-startup");Process.Start(info);}catch(Exception ex){app.Store.Log(ex);MessageBox.Show(this,Localization.Text("Everything search unavailable.")+"\n"+ex.Message,Localization.Text("Everything"));}
        }));
        searchSettings.Children.Add(UI.CaptionButton("Download Everything",()=>Process.Start(new ProcessStartInfo("https://www.voidtools.com/downloads/"){UseShellExecute=true})));
        body.Children.Add(new Expander{Header=Localization.Text("Apps, browsers and Everything"),Content=searchSettings,IsExpanded=false,Margin=new(0,12,0,12)});

        page.Children.Add(Section("MayBi Start",body));
        StartCommandAliasSettings();

    }
    private void StartMonitoringSettings()
    {
        var s=Draft;
        var monitoring=new StackPanel();
        monitoring.Children.Add(Check("Show CPU widget",s.MayFinderCpuEnabled,v=>s.MayFinderCpuEnabled=v));monitoring.Children.Add(Check("Show RAM widget",s.MayFinderRamEnabled,v=>s.MayFinderRamEnabled=v));monitoring.Children.Add(Check("Show GPU widget",s.MayFinderGpuEnabled,v=>s.MayFinderGpuEnabled=v));monitoring.Children.Add(Check("Show network widget",s.MayFinderNetworkEnabled,v=>s.MayFinderNetworkEnabled=v));
        monitoring.Children.Add(Check("Show disk activity widget",s.MayFinderDiskActivityEnabled,v=>s.MayFinderDiskActivityEnabled=v));
        monitoring.Children.Add(UI.Caption("Disk activity shows active time and read/write speed. Enable its switch to keep it in Start, or open its detail panel now.",11,UI.Muted));
        monitoring.Children.Add(UI.CaptionButton("Open disk activity",()=>app.MayFinder?.ShowPanel("widget-disk-activity")));
        page.Children.Add(Section("Start monitoring",monitoring,UI.Caption("Choose the monitoring widgets shown inside MayBi Start. Edge pins are configured in MayFinder.",11,UI.Muted)));
    }
}
