using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace MayBi;

internal sealed class LibraryWidgetMetrics:StackPanel
{
    private readonly App? app;
    private readonly bool unavailable;
    private readonly MayDockLibraryWidget widget;
    private readonly List<(string Id,TextBlock Value,WidgetVectorMeter? Meter)> entries=[];
    internal static string[] Blocks(string kind)=>kind switch
    {"Monitoring"=>["cpu","ram"],"Network"=>["network","upload"],"Storage"=>["disk","disk-activity"],"Battery"=>["battery"],"Uptime"=>["uptime"],"Focus"=>["focus"],"Weather"=>["weather"],"Upcoming"=>["event","calendar-count"],_=>[]};
    internal static MayFinderEdgeDemand Demand(string kind)=>kind switch
    {"Monitoring"=>MayFinderEdgeDemand.Cpu|MayFinderEdgeDemand.Ram,"Network"=>MayFinderEdgeDemand.Network,"Storage"=>MayFinderEdgeDemand.Disk|MayFinderEdgeDemand.DiskActivity,_=>MayFinderEdgeDemand.None};
    // A null source is the catalog. Never touch sampling or OS battery state here.
    internal LibraryWidgetMetrics(App? app,MayDockLibraryWidget widget,bool unavailable=false)
    {
        this.app=app;
        this.widget=widget;
        this.unavailable=unavailable;
        VerticalAlignment=VerticalAlignment.Center;
        foreach(string id in Blocks(widget.Kind))
        {
            var spec=CustomWidgetCatalog.Blocks.First(block=>block.Id==id);
            bool stacked=id is "uptime" or "event";
            var row=new Grid{Margin=stacked?new(0,2,0,3):new(0,3,0,3)};
            var label=new Grid{VerticalAlignment=VerticalAlignment.Center};
            label.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
            label.ColumnDefinitions.Add(new(){Width=new(1,GridUnitType.Star)});
            WidgetVectorMeter? meter=null;
            bool ring=WidgetPresentation.IsMeter(id)&&widget.Presentation=="Ring";
            if(WidgetPresentation.IsMeter(id)&&widget.Presentation!="Numbers")
            {
                meter=new WidgetVectorMeter(ring){Margin=ring?new(0,0,6,0):new(0,0,0,4)};
            }
            var glyph=ring&&meter!=null?(FrameworkElement)meter:Icons.Create(spec.Icon,14,MayFinderAppearance.Ink);
            glyph.Margin=new(0,0,5,0);
            label.Children.Add(glyph);
            if(widget.ShowLabels)
            {
                var caption=UI.Caption(spec.Caption,11,MayFinderAppearance.Muted);
                caption.TextWrapping=TextWrapping.NoWrap;
                caption.TextTrimming=TextTrimming.CharacterEllipsis;
                caption.VerticalAlignment=VerticalAlignment.Center;
                Grid.SetColumn(caption,1);
                label.Children.Add(caption);
            }
            var value=UI.Text("—",widget.Width<200?11:13,WidgetPresentation.Tint(widget.Tint));
            value.TextTrimming=TextTrimming.CharacterEllipsis;
            value.TextWrapping=stacked?TextWrapping.Wrap:TextWrapping.NoWrap;
            value.VerticalAlignment=VerticalAlignment.Center;
            if(stacked)
            {
                row.RowDefinitions.Add(new(){Height=GridLength.Auto});
                row.RowDefinitions.Add(new(){Height=GridLength.Auto});
                value.Margin=new(0,2,0,0);
                Grid.SetRow(value,1);
            }
            else
            {
                row.ColumnDefinitions.Add(new(){Width=new(1,GridUnitType.Star)});
                row.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
                value.Margin=new(6,0,0,0);
                Grid.SetColumn(value,1);
            }
            row.Children.Add(label);
            row.Children.Add(value);
            Children.Add(row);
            if(meter!=null&&!ReferenceEquals(glyph,meter))Children.Add(meter);
            entries.Add((id,value,meter));
        }
    }
    internal void Refresh()
    {
        var paint=WidgetPresentation.Tint(widget.Tint);
        foreach(var (id,value,meter) in entries)
        {
            bool paused=app?.FinderWidgets?.GamePaused==true&&Demand(widget.Kind)!=MayFinderEdgeDemand.None;
            double? amount=app==null?SampleAmount(id,unavailable):CustomWidgetWindow.MetricValue(app,id);
            string text=app==null?SampleValue(id,amount,unavailable):paused?"—":CustomWidgetWindow.DisplayValue(app,id);
            if(value.Text!=text)
            {
                value.Text=text;
                value.ToolTip=text;
            }
            value.Foreground=paint;
            meter?.Update(paused?null:amount,paint);
        }
    }

    private static double? SampleAmount(string id,bool unavailable)=>unavailable?null:id switch
    {"cpu"=>23,"ram"=>31,"disk"=>68,"disk-activity"=>12,"battery"=>72,_=>null};

    private static string SampleValue(string id,double? amount,bool unavailable)=>id switch
    {
        "network"=>"↓ "+CustomWidgetWindow.Rate(unavailable?null:4.2*1048576),
        "upload"=>"↑ "+CustomWidgetWindow.Rate(unavailable?null:1.1*1048576),
        "uptime"=>unavailable?"—":CustomWidgetWindow.FormatUptime(TimeSpan.FromMinutes(134)),
        "focus"=>EventCountdownText.Format(unavailable?0:1499),
        "weather"=>unavailable?Localization.Text("No data"):"18°",
        "event"=>unavailable?Localization.Text("No upcoming events."):CustomWidgetWindow.FormatEvent(new DateTime(2026,11,30,10,0,0),Localization.Text("Project review")),
        "calendar-count"=>unavailable?"0":"3",
        _=>CustomWidgetWindow.Percent(amount)
    };
}
