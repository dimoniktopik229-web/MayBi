using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
namespace MayBi;
public sealed partial class SettingsWindow
{
    private void MonitoringPlacementSettings()
    {
        var s=Draft;var body=new StackPanel();
        body.Children.Add(UI.Caption("Mini-widget direction",12));
        var direction=new ComboBox{SelectedValuePath="Tag"};
        foreach(var option in new[]{(Id:"Vertical",Caption:"Vertical column"),(Id:"Horizontal",Caption:"Horizontal row")})
            direction.Items.Add(new ComboBoxItem{Tag=option.Id,Content=Localization.Text(option.Caption)});
        direction.SelectedValue=s.MayFinderMonitoringDirection;
        UI.LocalizedName(direction,"Mini-widget direction");
        direction.SelectionChanged+=(_,_)=>{if(direction.SelectedValue is string value){s.MayFinderMonitoringDirection=value;Save();}};
        body.Children.Add(direction);
        body.Children.Add(Check("Shared glass background",s.MayFinderMonitoringJoined,v=>s.MayFinderMonitoringJoined=v));
        body.Children.Add(UI.Caption("Arrange corner mini-widgets in one row or one column. A shared glass background works in either direction. Moved widgets keep their own positions. Changes take effect after Apply.",11,UI.Muted));
        body.Children.Add(Check("Move monitoring pins",s.MayFinderMonitoringMoveEnabled,v=>s.MayFinderMonitoringMoveEnabled=v));
        body.Children.Add(UI.Caption("Enable positioning to drag a monitoring pin. Turn it off to keep pins fixed and use clicks for details.",11,UI.Muted));
        body.Children.Add(Check("Snap monitoring pins to grid",s.MayFinderMonitoringSnapToGrid,v=>s.MayFinderMonitoringSnapToGrid=v));
        AddSlider(body,"Monitoring grid size",s.MayFinderMonitoringGridSize,8,64,v=>s.MayFinderMonitoringGridSize=(int)v," px",4);
        body.Children.Add(UI.CaptionButton("Reset monitoring positions",()=>{s.MayFinderMonitoringPositions.Clear();Save();}));
        body.Children.Add(UI.CaptionButton("Configure automatic hiding",()=>Navigate("Visibility")));
        page.Children.Add(Section("Monitoring placement",body));
    }
    private void FloatingVisibilitySettings()
    {
        var s=Draft;var body=new StackPanel();
        body.Children.Add(UI.Caption("Set automatic hiding separately for Start, capsules and monitoring pins.",11,UI.Muted));
        // Mockup v3-02 "Widgets": pick by picture what leaves together with the island.
        body.Children.Add(new System.Windows.Controls.Primitives.UniformGrid{Columns=4,Margin=new(0,8,-8,4),Children=
        {
            HideTile("Automatically hide MayBi Start","MayBi Start",StartScene(),s.StartMenuAutoHide,v=>s.StartMenuAutoHide=v),
            HideTile("Automatically hide MayFinder controls","MayFinder",CapsuleScene(false),s.MayFinderControlsAutoHide,v=>s.MayFinderControlsAutoHide=v),
            HideTile("Automatically hide the left capsule","Left capsule",CapsuleScene(true),s.MayFinderLeftCapsuleAutoHide,v=>s.MayFinderLeftCapsuleAutoHide=v),
            HideTile("Automatically hide monitoring pins","Monitoring",PinScene(),s.MayFinderMonitoringAutoHide,v=>s.MayFinderMonitoringAutoHide=v)
        }});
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
        body.Children.Add(new Expander{Header=Localization.Text("Per-widget overrides"),Content=overrides,Margin=new(0,8,0,0)});
        page.Children.Add(Section("Floating widget visibility",body));
    }
}
