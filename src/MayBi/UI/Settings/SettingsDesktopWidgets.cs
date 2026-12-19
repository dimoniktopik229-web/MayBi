using System;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace MayBi;

public sealed partial class SettingsWindow
{
    // The historical CustomIslandWidgets collection already drives independent
    // desktop windows. Reuse it, its editor and its existing draft transaction.
    private Border DesktopWidgetStarters(Settings settings,Action<CustomWidgetDefinition> select,out Action refresh)
    {
        var body=new StackPanel();
        // v3 rows: icon, name and what the widget shows; Edit and the switch on the right.
        // The wide preview above the tabs shows the selected widget, so rows carry no thumbnails.
        var note=UI.Caption("Desktop widgets are separate from island tabs. Changes stay in the draft until Apply.",12,SettingsTheme.Quiet);
        note.Margin=new(RowTextInset+2,0,0,4);note.TextWrapping=TextWrapping.Wrap;body.Children.Add(note);
        var toggles=new System.Collections.Generic.List<CheckBox>();
        void Limit()
        {
            foreach(var toggle in toggles)
                if(toggle.Tag is string id)toggle.IsEnabled=FindDesktopStarter(settings,id)!=null||settings.CustomIslandWidgets.Count<12;
        }
        foreach(var template in WidgetTemplates.Where(item=>item.Blocks.Length>0))
        {
            var existing=FindDesktopStarter(settings,template.Id);
            var enabled=new CheckBox{IsChecked=existing?.Enabled==true,VerticalAlignment=VerticalAlignment.Center,IsEnabled=existing!=null||settings.CustomIslandWidgets.Count<12};
            UI.LocalizedName(enabled,template.Name);
            AutomationProperties.SetAutomationId(enabled,"desktop-widget-starter:"+template.Id);
            enabled.Click+=(_,_)=>
            {
                var widget=FindDesktopStarter(settings,template.Id);
                if(widget==null)
                {
                    if(settings.CustomIslandWidgets.Count>=12){enabled.IsChecked=false;return;}
                    widget=CreateDesktopStarter(template.Id);settings.CustomIslandWidgets.Add(widget);
                }
                widget.Enabled=enabled.IsChecked==true;select(widget);
                Limit();
            };
            enabled.Tag=template.Id;toggles.Add(enabled);
            var edit=GeneralAction("Edit widget","Edit widget",()=>
            {
                var widget=FindDesktopStarter(settings,template.Id);
                if(widget==null)
                {
                    if(settings.CustomIslandWidgets.Count>=12)return;
                    widget=CreateDesktopStarter(template.Id);settings.CustomIslandWidgets.Add(widget);
                    widget.Enabled=false;
                }
                select(widget);enabled.IsChecked=widget.Enabled;
            });
            AutomationProperties.SetAutomationId(edit,"desktop-widget-edit:"+template.Id);
            edit.Margin=new(0,0,14,0);edit.VerticalAlignment=VerticalAlignment.Center;
            var controls=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
            controls.Children.Add(edit);controls.Children.Add(enabled);
            string icon=template.Icon;
            body.Children.Add(RowFrame(RowLayout(RowHeading(RowBadge(template.Name,()=>Icons.Create(icon,16,Accessibility.HighContrast?SystemColors.WindowTextBrush:Brushes.White)),
                RowTitle(template.Name),template.Description),controls)));
        }
        refresh=()=>
        {
            foreach(var toggle in toggles)
                if(toggle.Tag is string id)toggle.IsChecked=FindDesktopStarter(settings,id)?.Enabled==true;
            Limit();
        };
        return Section("Desktop widget starters",body);
    }
    internal static CustomWidgetDefinition CreateDesktopStarter(string id)
    {
        var template=WidgetTemplates.Single(item=>item.Id==id&&item.Blocks.Length>0);
        return new(){Id=DesktopStarterId(id),Name=Localization.Text(template.Name),Blocks=template.Blocks.ToList(),Tint=template.Tint,
            Width=template.Width,HeaderIcon=template.Icon,MetricFill=template.Fill,Presentation=template.Meter,
            ClickAction=template.Action,ShowWhen="Always",Enabled=true};
    }
    internal static CustomWidgetDefinition? FindDesktopStarter(Settings settings,string id)
        =>settings.CustomIslandWidgets.FirstOrDefault(widget=>widget.Id==DesktopStarterId(id));

    private static string DesktopStarterId(string id)
        =>new Guid(SHA256.HashData(Encoding.UTF8.GetBytes("MayBi.DesktopWidgetStarter:"+id)).AsSpan(0,16)).ToString("N");
    private Border DesktopMonitoringWidgets(Settings settings)
    {
        var body=new StackPanel();
        body.Children.Add(UI.Caption("Compact desktop monitors use the existing MayFinder pins. Enable them here, then arrange them on your screens.",12,SettingsTheme.Quiet));
        foreach(var item in new (string Id,string Title,bool Value,Action<bool> Set)[]{
            ("cpu","Pin CPU",settings.MayFinderEdgeCpuEnabled,v=>settings.MayFinderEdgeCpuEnabled=v),
            ("ram","Pin RAM",settings.MayFinderEdgeRamEnabled,v=>settings.MayFinderEdgeRamEnabled=v),
            ("gpu","Pin GPU",settings.MayFinderEdgeGpuEnabled,v=>settings.MayFinderEdgeGpuEnabled=v),
            ("network","Pin network",settings.MayFinderEdgeNetworkEnabled,v=>settings.MayFinderEdgeNetworkEnabled=v),
            ("disk-activity","Pin disk activity",settings.MayFinderEdgeDiskActivityEnabled,v=>settings.MayFinderEdgeDiskActivityEnabled=v)})
        {
            var row=new DockPanel{Margin=new(0,4,0,4)};
            var sample=MayFinderEdgeMonitoring.PinPreview(settings,item.Id,item.Id=="network"?"1.2 MB/s":"42%",42,1200000,2400000);
            sample.IsHitTestVisible=false;sample.Margin=new(0,0,10,0);DockPanel.SetDock(sample,Dock.Right);row.Children.Add(sample);
            var toggle=Check(item.Title,item.Value,item.Set);AutomationProperties.SetAutomationId(toggle,"desktop-monitor:"+item.Id);row.Children.Add(toggle);body.Children.Add(row);
        }
        foreach(string drive in MayFinderDrivePins.Available().Concat(new[]{"C:"}).Concat(MayFinderDrivePins.Selected(settings)).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            string id=drive;var toggle=Check(Localization.Format("Pin disk {0}",id),MayFinderDrivePins.Enabled(settings,id),value=>MayFinderDrivePins.Set(settings,id,value));
            AutomationProperties.SetAutomationId(toggle,"desktop-monitor:disk:"+id);body.Children.Add(toggle);
        }
        body.Children.Add(Check("Move monitoring pins",settings.MayFinderMonitoringMoveEnabled,v=>settings.MayFinderMonitoringMoveEnabled=v));
        body.Children.Add(Check("Snap monitoring pins to grid",settings.MayFinderMonitoringSnapToGrid,v=>settings.MayFinderMonitoringSnapToGrid=v));
        body.Children.Add(Check("Automatically hide monitoring pins",settings.MayFinderMonitoringAutoHide,v=>settings.MayFinderMonitoringAutoHide=v));
        var advanced=UI.CaptionButton("Monitoring appearance and intervals",()=>Navigate("MayFinder"));
        AutomationProperties.SetAutomationId(advanced,"desktop-monitor-settings");body.Children.Add(advanced);
        return Section("Desktop monitoring widgets",body);
    }
}
