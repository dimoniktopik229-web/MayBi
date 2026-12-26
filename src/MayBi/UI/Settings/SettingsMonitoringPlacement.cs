using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
namespace MayBi;
public sealed partial class SettingsWindow
{
    private void FloatingVisibilitySettings()
    {
        var s=Draft;var body=new StackPanel();
        // Mockup v3-02 "Widgets": pick by picture what leaves together with the island.
        body.Children.Add(PageCard("What leaves with the island",CardBlock("Choose what to hide","Outlined parts leave, the rest stay in place.",new System.Windows.Controls.Primitives.UniformGrid{Columns=3,Children=
        {
            HideTile("Automatically hide MayBi Start","MayBi Start",HideArt.Start(),s.StartMenuAutoHide,v=>s.StartMenuAutoHide=v,"Over maximized windows"),
            HideTile("Automatically hide MayFinder controls","MayFinder",HideArt.Finder(),s.MayFinderControlsAutoHide||s.MayFinderLeftCapsuleAutoHide,v=>s.MayFinderControlsAutoHide=s.MayFinderLeftCapsuleAutoHide=v,"Network, language, alerts"),
            HideTile("Automatically hide monitoring pins","Monitoring",HideArt.Meters(),s.MayFinderMonitoringAutoHide,v=>s.MayFinderMonitoringAutoHide=v,"Processor, memory, graphics")
        }})));
        var overrides=new StackPanel();
        var pins=new List<(string Id,string Title)>{("cpu","CPU"),("ram","RAM"),("gpu","GPU"),("network","Network activity"),("disk-activity","Disk activity")};
        foreach(string drive in MayFinderDrivePins.Available().Concat(new[]{"C:"}).Concat(MayFinderDrivePins.Selected(s)).Distinct(StringComparer.OrdinalIgnoreCase))
            pins.Add((MayFinderMonitoringPlacement.PinIdForDrive(drive),MayFinderDrivePins.Caption(drive)));
        foreach(var pin in pins)
        {
            string id=pin.Id;overrides.Children.Add(UI.Caption(pin.Title,12,UI.Muted));
            var choice=new ComboBox{SelectedValuePath="Tag"};
            foreach(var option in new[]{(Id:"Default",Title:"Use general setting"),(Id:"Hide",Title:"Hide automatically"),(Id:"Show",Title:"Keep visible")})choice.Items.Add(new ComboBoxItem{Tag=option.Id,Content=Localization.Text(option.Title)});
            choice.SelectedValue=s.MayFinderMonitoringAutoHideOverrides.TryGetValue(id,out bool hide)?hide?"Hide":"Show":"Default";
            AutomationProperties.SetAutomationId(choice,"Monitoring auto-hide "+id);
            AutomationProperties.SetName(choice,Localization.Format("Automatic hiding: {0}",Localization.Text(pin.Title)));
            choice.SelectionChanged+=(_,_)=>{if(choice.SelectedValue is not string value)return;if(value=="Default")s.MayFinderMonitoringAutoHideOverrides.Remove(id);else s.MayFinderMonitoringAutoHideOverrides[id]=value=="Hide";Save();};overrides.Children.Add(choice);
        }
        body.Children.Add(RareSettings("Per-widget overrides","More rare settings: each widget separately",PageCard(null,overrides)));
        page.Children.Add(Section("Floating widget visibility",body));
    }
}
