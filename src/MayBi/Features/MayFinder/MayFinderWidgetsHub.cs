using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MayBi;

internal sealed partial class MayFinderWidgets
{
    private static readonly string[] HubKeys=["cpu","ram","gpu","network","disk-activity"];
    private sealed class HubView
    {
        internal readonly Dictionary<string,TextBlock> Values=new();
    }

    // One place for every reading: each row opens its panel, and the Start choices sit below.
    private void RenderHub(StackPanel panel)
    {
        if(panel.Tag is not HubView view)
        {
            view=new();panel.Tag=view;panel.Children.Clear();
            var list=new StackPanel();
            foreach(string key in HubKeys)
            {
                var row=new Grid{Height=40};row.ColumnDefinitions.Add(new(){Width=new GridLength(38)});row.ColumnDefinitions.Add(new(){Width=new GridLength(10)});row.ColumnDefinitions.Add(new());row.ColumnDefinitions.Add(new(){Width=new GridLength(8)});row.ColumnDefinitions.Add(new(){Width=GridLength.Auto});row.ColumnDefinitions.Add(new(){Width=new GridLength(18)});
                var tone=NetworkTone(HubTone(key));
                var chip=new Border{Height=22,CornerRadius=new(7),Background=Faded(tone,.16),VerticalAlignment=VerticalAlignment.Center};
                var code=NetworkText(HubCode(key),9.5);code.Foreground=tone;code.FontWeight=FontWeights.Bold;code.HorizontalAlignment=HorizontalAlignment.Center;code.VerticalAlignment=VerticalAlignment.Center;code.TextWrapping=TextWrapping.NoWrap;chip.Child=code;MayFinderAppearance.Preserve(chip);row.Children.Add(chip);
                var name=NetworkText(Label(key),12);name.FontWeight=FontWeights.SemiBold;name.TextWrapping=TextWrapping.NoWrap;name.TextTrimming=TextTrimming.CharacterEllipsis;name.VerticalAlignment=VerticalAlignment.Center;Grid.SetColumn(name,2);row.Children.Add(name);
                var value=NetworkText("",12,true);value.VerticalAlignment=VerticalAlignment.Center;value.HorizontalAlignment=HorizontalAlignment.Right;Grid.SetColumn(value,4);row.Children.Add(value);
                var chevron=Icons.Create("chevron-right",11,MayFinderAppearance.Muted);chevron.HorizontalAlignment=HorizontalAlignment.Right;chevron.VerticalAlignment=VerticalAlignment.Center;Grid.SetColumn(chevron,5);row.Children.Add(chevron);
                var button=new Button{Content=row,Padding=new(6,0,4,0),Margin=new(0,1,0,1),Background=Brushes.Transparent,BorderThickness=new(0),HorizontalContentAlignment=HorizontalAlignment.Stretch,Cursor=System.Windows.Input.Cursors.Hand,Tag=new CornerRadius(12)};
                string target="widget-"+key;Motion.Button(button);button.Click+=(_,_)=>navigate(target,button);UI.Named(button,Label(key));
                System.Windows.Automation.AutomationProperties.SetAutomationId(button,"MonitoringHub:"+key);
                list.Children.Add(button);view.Values[key]=value;
            }
            var listCard=MonitoringCard(list,first:true);listCard.Padding=new(6);UI.LocalizedName(listCard,"Monitoring");panel.Children.Add(listCard);

            var start=new StackPanel{Orientation=Orientation.Horizontal};
            var heading=NetworkText(Localization.Text("Show in Start"),11);
            heading.Margin=new(0,0,4,0);heading.FontWeight=FontWeights.SemiBold;heading.VerticalAlignment=VerticalAlignment.Center;
            start.Children.Add(heading);
            AddChoice("cpu","CPU",v=>app.Settings.MayFinderCpuEnabled=v);
            AddChoice("ram","RAM",v=>app.Settings.MayFinderRamEnabled=v);
            AddChoice("network",Localization.Text("Internet"),v=>app.Settings.MayFinderNetworkEnabled=v);
            var line=FitReading(start);line.Margin=new(4,7,4,0);panel.Children.Add(line);
            var note=NetworkText(Localization.Text("App traffic covers TCP IPv4 only. UDP, QUIC and IPv6 are excluded."),11);
            note.Foreground=MayFinderAppearance.Muted;note.Margin=new(4,6,4,0);panel.Children.Add(note);

            void AddChoice(string key,string caption,Action<bool> set)
            {
                var dot=NetworkText("·",12);dot.Foreground=MayFinderAppearance.Muted;
                dot.VerticalAlignment=VerticalAlignment.Center;start.Children.Add(dot);
                bool enabled=Enabled(key);
                var text=NetworkText(caption,11);text.TextWrapping=TextWrapping.NoWrap;
                text.FontWeight=enabled?FontWeights.SemiBold:FontWeights.Normal;
                text.Foreground=enabled?NetworkTone(HubTone(key)):MayFinderAppearance.Muted;
                if(enabled)text.TextDecorations=TextDecorations.Underline;
                MayFinderAppearance.Preserve(text);
                var button=new Button{Content=text,Background=Brushes.Transparent,BorderThickness=new(0),Margin=new(0),
                    Padding=new(4,0,4,0),MinWidth=0,MinHeight=28,Cursor=System.Windows.Input.Cursors.Hand};
                string name=Localization.Format("Show {0} in Start",caption);
                UI.Named(button,name);button.ToolTip=name;
                System.Windows.Automation.AutomationProperties.SetAutomationId(button,"StartChoice:"+key);
                System.Windows.Automation.AutomationProperties.SetItemStatus(button,Localization.Text(enabled?"On":"Off"));
                button.Click+=(_,_)=>{set(!Enabled(key));app.ChangeSettings();};
                Motion.Button(button);start.Children.Add(button);
            }
        }
        foreach(var (key,value) in view.Values)Motion.Text(value,HubValue(key));
    }
    private string HubValue(string key)=>key switch
    {
        "network"=>"↓ "+Rate(NetworkRates.Download),
        "disk-activity"=>DiskActivityValue(),
        "ram" when MemoryPercent is double percent=>$"{percent:0}%",
        _=>Value(key)
    };
    private static string HubCode(string key)=>key switch{"cpu"=>"CPU","ram"=>"RAM","gpu"=>"GPU","network"=>"NET",_=>"HDD"};
    private static string HubTone(string key)=>key switch{"cpu"=>"cpu","ram"=>"ram","gpu"=>"gpu","network"=>"down",_=>"disk"};
}
