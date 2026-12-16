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
                var code=NetworkText(HubCode(key),9.5);code.Foreground=tone;code.FontWeight=FontWeights.Bold;code.HorizontalAlignment=HorizontalAlignment.Center;code.VerticalAlignment=VerticalAlignment.Center;code.TextWrapping=TextWrapping.NoWrap;chip.Child=code;row.Children.Add(chip);
                var name=NetworkText(Label(key),12);name.FontWeight=FontWeights.SemiBold;name.TextWrapping=TextWrapping.NoWrap;name.TextTrimming=TextTrimming.CharacterEllipsis;name.VerticalAlignment=VerticalAlignment.Center;Grid.SetColumn(name,2);row.Children.Add(name);
                var value=NetworkText("",12,true);value.VerticalAlignment=VerticalAlignment.Center;value.HorizontalAlignment=HorizontalAlignment.Right;Grid.SetColumn(value,4);row.Children.Add(value);
                var chevron=Icons.Create("chevron-right",11,MayFinderAppearance.Muted);chevron.HorizontalAlignment=HorizontalAlignment.Right;chevron.VerticalAlignment=VerticalAlignment.Center;Grid.SetColumn(chevron,5);row.Children.Add(chevron);
                var button=new Button{Content=row,Padding=new(6,0,4,0),Margin=new(0,1,0,1),Background=Brushes.Transparent,BorderThickness=new(0),HorizontalContentAlignment=HorizontalAlignment.Stretch,Cursor=System.Windows.Input.Cursors.Hand,Tag=new CornerRadius(12)};
                string target="widget-"+key;Motion.Button(button);button.Click+=(_,_)=>navigate(target,button);UI.Named(button,Label(key));
                System.Windows.Automation.AutomationProperties.SetAutomationId(button,"MonitoringHub:"+key);
                list.Children.Add(button);view.Values[key]=value;
            }
            var listCard=DetailCard(list);listCard.Padding=new(6);UI.LocalizedName(listCard,"Monitoring");panel.Children.Add(listCard);

            var start=new StackPanel();var heading=NetworkText("Показывать в Пуске",12);heading.FontWeight=FontWeights.SemiBold;heading.Margin=new(0,0,0,4);start.Children.Add(heading);
            foreach(string option in HubKeys)
            {
                var k=option;var check=MayFinderPanels.CompactToggle(Label(k),Enabled(k),value=>{switch(k){case "cpu":app.Settings.MayFinderCpuEnabled=value;break;case "ram":app.Settings.MayFinderRamEnabled=value;break;case "gpu":app.Settings.MayFinderGpuEnabled=value;break;case "disk-activity":app.Settings.MayFinderDiskActivityEnabled=value;break;default:app.Settings.MayFinderNetworkEnabled=value;break;}app.ChangeSettings();});
                start.Children.Add(MayFinderPanels.ToggleLine(Label(k),check));
            }
            var traffic=MayFinderPanels.CompactToggle("Капсула слева от островка",app.Settings.MayFinderTrafficEnabled,value=>{app.Settings.MayFinderTrafficEnabled=value;app.ChangeSettings();});start.Children.Add(MayFinderPanels.ToggleLine("Капсула слева от островка",traffic));
            var startCard=Card(start);startCard.Background=MayFinderAppearance.Tile;startCard.Margin=new(0,8,0,0);panel.Children.Add(startCard);
        }
        foreach(var (key,value) in view.Values)Motion.Text(value,HubValue(key));
    }
    private string HubValue(string key)=>key switch
    {
        "network"=>diagnostics?"↓ 344 КБ/с":"↓ "+Rate(NetworkRates.Download),
        "disk-activity"=>DiskActivityValue(),
        "ram" when !diagnostics&&snapshot?.Total is ulong total&&snapshot.Available is ulong available&&total>0=>$"{100d*(total-available)/total:0}%",
        _=>Value(key)
    };
    private static string HubCode(string key)=>key switch{"cpu"=>"CPU","ram"=>"RAM","gpu"=>"GPU","network"=>"NET",_=>"HDD"};
    private static string HubTone(string key)=>key switch{"cpu"=>"cpu","ram"=>"ram","gpu"=>"gpu","network"=>"down",_=>"disk"};
}
