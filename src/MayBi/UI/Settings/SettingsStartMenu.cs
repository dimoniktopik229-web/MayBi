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
        NetworkServiceSettings();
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
        var s=Draft;var body=new StackPanel();
        body.Children.Add(Check("Enable MayBi Start",s.StartMenuEnabled,value=>s.StartMenuEnabled=value));
        body.Children.Add(WindowsIntegrationLink("winStart"));
        body.Children.Add(UI.Caption("Win → MayBi · Ctrl+Win → Windows. Other Win shortcuts keep working. Turn this off to restore the normal Windows key.",11,UI.Muted));
        body.Children.Add(Check("Show Phone Link beside Start",s.StartMenuPhonePanel,value=>s.StartMenuPhonePanel=value));
        body.Children.Add(Check("Ask for a second click before shutting down",s.StartPowerConfirm,value=>s.StartPowerConfirm=value));
        var tryStart=UI.CaptionButton("Try MayBi Start",app.OpenStartMenu,true);
        MayFinderAppearance.Preserve(tryStart);
        tryStart.Loaded+=(_,_)=>tryStart.Foreground=WallpaperButtonInk(tryStart.Background);
        body.Children.Add(tryStart);
        var appearance=UI.CaptionButton("Start appearance",()=>Navigate(StartMenuAppearanceCategory));
        AutomationProperties.SetAutomationId(appearance,"StartMenuAppearanceLink");body.Children.Add(appearance);
        page.Children.Add(Section("MayBi Start",body));

        var sections=new StackPanel();
        sections.Children.Add(StartContentOptions());
        sections.Children.Add(UI.Caption("Manage pinned apps in Shortcuts. Search also finds Notes, Timer, Calendar, Clipboard and File shelf.",12,UI.Muted));
        sections.Children.Add(UI.CaptionButton("Manage pinned apps",()=>Navigate("Launch")));
        page.Children.Add(Section("Start sections",sections));

        var placement=new StackPanel();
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
        page.Children.Add(Section("Start position",placement));

        var search=new StackPanel();search.Children.Add(UI.Caption("Search engine",12,UI.Muted));
        var engine=new ComboBox{ItemsSource=StartWebSearch.Engines,SelectedItem=s.StartSearchEngine};UI.LocalizedName(engine,"Start search engine");
        engine.SelectionChanged+=(_,_)=>{if(engine.SelectedItem is string selected){s.StartSearchEngine=selected;Save();}};search.Children.Add(engine);
        search.Children.Add(UI.Caption("Browser",12,UI.Muted));
        var browser=new ComboBox{ItemsSource=new[]{Localization.Text("System default")}.Concat(s.StartBrowsers.Select(b=>b.Name)).ToArray(),SelectedIndex=s.StartBrowsers.FindIndex(b=>b.Path==s.StartSearchBrowser)+1};UI.LocalizedName(browser,"Start search browser");
        browser.SelectionChanged+=(_,_)=>{if(browser.SelectedIndex>=0){s.StartSearchBrowser=browser.SelectedIndex==0?"":s.StartBrowsers[browser.SelectedIndex-1].Path;Save();}};search.Children.Add(browser);
        search.Children.Add(UI.CaptionButton("Add browser…",()=>
        {
            var picker=new Microsoft.Win32.OpenFileDialog{Filter="Applications|*.exe",Title=Localization.Text("Choose your browser")};if(picker.ShowDialog(this)!=true)return;
            if(!s.StartBrowsers.Any(b=>b.Path.Equals(picker.FileName,StringComparison.OrdinalIgnoreCase)))s.StartBrowsers.Add(new(){Name=Path.GetFileNameWithoutExtension(picker.FileName),Path=picker.FileName});
            s.StartSearchBrowser=picker.FileName;Save();Navigate("StartMenu");
        }));
        search.Children.Add(UI.CaptionButton("Remove selected browser",()=>{if(browser.SelectedIndex<=0)return;s.StartBrowsers.RemoveAt(browser.SelectedIndex-1);s.StartSearchBrowser="";Save();Navigate("StartMenu");}));
        search.Children.Add(UI.Caption("Enter opens the first match. Ctrl+Enter searches the web. Text is sent to the browser only when you choose web search.",11,UI.Muted));
        search.Children.Add(Check("Search files with Everything",s.StartSearchEverything,value=>s.StartSearchEverything=value));
        search.Children.Add(UI.Caption("Everything must be running to return files. MayBi includes the official ES search helper.",11,UI.Muted));
        search.Children.Add(UI.Text(s.StartEverythingPath.Length>0?s.StartEverythingPath:Localization.Text("Everything.exe not selected"),11,UI.Muted));
        search.Children.Add(UI.CaptionButton("Choose Everything.exe…",()=>{var picker=new Microsoft.Win32.OpenFileDialog{Filter="Everything|Everything.exe|Applications|*.exe"};if(picker.ShowDialog(this)!=true)return;s.StartEverythingPath=picker.FileName;Save();Navigate("StartMenu");}));
        search.Children.Add(UI.CaptionButton("Start Everything",()=>
        {
            if(!File.Exists(s.StartEverythingPath)){MessageBox.Show(this,Localization.Text("Choose Everything.exe first."),Localization.Text("Everything"));return;}
            try{var info=new ProcessStartInfo(s.StartEverythingPath){UseShellExecute=true};info.ArgumentList.Add("-startup");Process.Start(info);}catch(Exception ex){app.Store.Log(ex);MessageBox.Show(this,Localization.Text("Everything search unavailable.")+"\n"+ex.Message,Localization.Text("Everything"));}
        }));
        search.Children.Add(UI.CaptionButton("Download Everything",()=>Process.Start(new ProcessStartInfo("https://www.voidtools.com/downloads/"){UseShellExecute=true})));
        page.Children.Add(Section("Start search",search));

        StartMonitoringSettings();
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
