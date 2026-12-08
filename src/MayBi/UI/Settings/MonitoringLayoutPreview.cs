using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace MayBi;

// Uses the live pin renderer and rail policy, with synthetic readings only.
internal static class MonitoringLayoutPreview
{
    internal static FrameworkElement Create(Settings settings)
    {
        string[] ids=["cpu","ram","disk","network"];
        var sample=settings.CopyForPreview();
        sample.MayFinderMonitoringMoveEnabled=false;
        sample.MayFinderMonitoringMoveOverrides=new(StringComparer.Ordinal);
        var layout=MayFinderEdgePolicy.RailLayout(new(0,0,1280,720),"TopLeft",ids,
            id=>MayFinderMonitoringPlacement.Size(sample,id),sample.MayFinderMonitoringDirection,sample.MayFinderMonitoringJoined);
        var tray=new Canvas{Width=layout.Bounds.Width,Height=layout.Bounds.Height};
        AutomationProperties.SetAutomationId(tray,"MonitoringLayoutSample");
        if(sample.MayFinderMonitoringJoined)
        {
            var surface=MayFinderEdgeMonitoring.JoinedRailSurface(sample);
            surface.Width=tray.Width;surface.Height=tray.Height;
            AutomationProperties.SetAutomationId(surface,"MonitoringLayoutSampleBackdrop");
            tray.Children.Add(surface);
        }
        foreach(var pin in layout.Pins)
        {
            string caption=pin.Id switch{"cpu"=>"CPU","ram"=>"RAM","disk"=>"Disk C:",_=>"Network activity"};
            double percent=pin.Id switch{"cpu"=>23,"ram"=>31,"disk"=>68,_=>0};
            var tile=MayFinderEdgeMonitoring.PinPreview(sample,pin.Id,Localization.Text(caption),percent,131072,524288,sample.MayFinderMonitoringJoined);
            tile.IsHitTestVisible=false;tile.Focusable=false;
            AutomationProperties.SetAutomationId(tile,"MonitoringLayoutSamplePin:"+pin.Id);
            Canvas.SetLeft(tile,pin.Bounds.X);Canvas.SetTop(tile,pin.Bounds.Y);
            tray.Children.Add(tile);
        }
        var panel=new StackPanel();
        panel.Children.Add(new Border
        {
            Background=SettingsTheme.Card,BorderBrush=SettingsTheme.Line,BorderThickness=new(1),CornerRadius=new(12),
            Padding=new(22),Child=new Viewbox
            {
                Child=tray,Stretch=Stretch.Uniform,StretchDirection=StretchDirection.DownOnly,
                MaxHeight=260,HorizontalAlignment=HorizontalAlignment.Center
            }
        });
        panel.Children.Add(UI.Caption(sample.MayFinderMonitoringDirection=="Horizontal"?"Horizontal row":"Vertical column",12));
        panel.Children.Add(UI.Caption("Demonstration values. Layout changes take effect after Apply.",11,UI.Muted));
        return panel;
    }
}
