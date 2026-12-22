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
}
