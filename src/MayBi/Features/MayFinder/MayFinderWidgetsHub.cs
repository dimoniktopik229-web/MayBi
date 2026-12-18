using System;
using System.Collections.Generic;
using System.Linq;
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
        internal TextBlock? Shown;
    }

    // Mockup A: one card of readings, each row opens its panel; below it a single
    // "Show in Start" line that unfolds the switches when it is pressed.
    private void RenderHub(StackPanel panel)
    {
        if(panel.Tag is not HubView view)
        {
            view=new();panel.Tag=view;panel.Children.Clear();
            var list=new StackPanel();
            for(int index=0;index<HubKeys.Length;index++)
            {
                string key=HubKeys[index];
                var row=new Grid{Height=52};row.ColumnDefinitions.Add(new(){Width=new GridLength(34)});row.ColumnDefinitions.Add(new(){Width=new GridLength(12)});row.ColumnDefinitions.Add(new());row.ColumnDefinitions.Add(new(){Width=new GridLength(18)});
                var tone=NetworkTone(HubTone(key));
                var chip=new Border{Width=34,Height=34,CornerRadius=new(11),Background=Faded(tone,.18),VerticalAlignment=VerticalAlignment.Center};
                var code=NetworkText(HubCode(key),9);code.Foreground=tone;code.FontWeight=FontWeights.Bold;code.HorizontalAlignment=HorizontalAlignment.Center;code.VerticalAlignment=VerticalAlignment.Center;code.TextWrapping=TextWrapping.NoWrap;chip.Child=code;MayFinderAppearance.Preserve(chip);row.Children.Add(chip);
                var text=new StackPanel{VerticalAlignment=VerticalAlignment.Center};Grid.SetColumn(text,2);
                var name=NetworkText(HubName(key),12.5);name.FontWeight=FontWeights.Medium;name.TextWrapping=TextWrapping.NoWrap;name.TextTrimming=TextTrimming.CharacterEllipsis;text.Children.Add(name);
                var value=NetworkText("",11,true);value.Foreground=MayFinderAppearance.Muted;value.Margin=new(0,1,0,0);text.Children.Add(value);row.Children.Add(text);
                var chevron=Icons.Create("chevron-right",11,MayFinderAppearance.Muted);chevron.HorizontalAlignment=HorizontalAlignment.Right;chevron.VerticalAlignment=VerticalAlignment.Center;Grid.SetColumn(chevron,3);row.Children.Add(chevron);
                if(index<HubKeys.Length-1){var divider=new Border{Height=1,Background=Faded(MayFinderAppearance.Ink,.06),VerticalAlignment=VerticalAlignment.Bottom,Margin=new(0,0,-4,-1)};Grid.SetColumn(divider,2);Grid.SetColumnSpan(divider,2);row.Children.Add(divider);}
                var button=new Button{Content=row,Padding=new(8,0,8,0),Margin=new(0),Background=Brushes.Transparent,BorderThickness=new(0),HorizontalContentAlignment=HorizontalAlignment.Stretch,Cursor=System.Windows.Input.Cursors.Hand,Tag=new CornerRadius(12)};
                string target="widget-"+key;Motion.Button(button);button.Click+=(_,_)=>navigate(target,button);UI.Named(button,Label(key));
                System.Windows.Automation.AutomationProperties.SetAutomationId(button,"MonitoringHub:"+key);
                list.Children.Add(button);view.Values[key]=value;
            }
            var listCard=SectionCard(list,true);listCard.Padding=new(4,6,4,6);UI.LocalizedName(listCard,"Monitoring");panel.Children.Add(listCard);

            // The switches stay folded away; the line itself says which readings are in Start.
            var options=new StackPanel{Visibility=Visibility.Collapsed,Margin=new(0,2,0,0)};
            foreach(string option in HubKeys)
            {
                var k=option;var check=MayFinderPanels.CompactToggle(Label(k),Enabled(k),value=>{switch(k){case "cpu":app.Settings.MayFinderCpuEnabled=value;break;case "ram":app.Settings.MayFinderRamEnabled=value;break;case "gpu":app.Settings.MayFinderGpuEnabled=value;break;case "disk-activity":app.Settings.MayFinderDiskActivityEnabled=value;break;default:app.Settings.MayFinderNetworkEnabled=value;break;}app.ChangeSettings();});
                options.Children.Add(MayFinderPanels.ToggleLine(Label(k),check));
            }
            var traffic=MayFinderPanels.CompactToggle("Капсула слева от островка",app.Settings.MayFinderTrafficEnabled,value=>{app.Settings.MayFinderTrafficEnabled=value;app.ChangeSettings();});options.Children.Add(MayFinderPanels.ToggleLine("Капсула слева от островка",traffic));
            var optionsCard=SectionCard(options,false);optionsCard.Margin=new(0,4,0,0);optionsCard.Visibility=Visibility.Collapsed;

            var line=new Grid();line.ColumnDefinitions.Add(new(){Width=GridLength.Auto});line.ColumnDefinitions.Add(new());line.ColumnDefinitions.Add(new(){Width=new GridLength(16)});
            var caption=NetworkText("Показывать в Пуске",12);caption.FontWeight=FontWeights.Medium;caption.TextWrapping=TextWrapping.NoWrap;line.Children.Add(caption);
            var shown=NetworkText("",11);shown.Foreground=MayFinderAppearance.Muted;shown.TextWrapping=TextWrapping.NoWrap;shown.TextTrimming=TextTrimming.CharacterEllipsis;shown.HorizontalAlignment=HorizontalAlignment.Right;shown.Margin=new(12,0,4,0);Grid.SetColumn(shown,1);line.Children.Add(shown);
            var fold=Icons.Create("chevron-right",10,MayFinderAppearance.Muted);fold.HorizontalAlignment=HorizontalAlignment.Right;fold.VerticalAlignment=VerticalAlignment.Center;fold.RenderTransformOrigin=new Point(.5,.5);fold.RenderTransform=new RotateTransform(90);Grid.SetColumn(fold,2);line.Children.Add(fold);
            var toggle=new Button{Content=line,Padding=new(16,10,14,10),Margin=new(0,6,0,0),Background=Brushes.Transparent,BorderThickness=new(0),HorizontalContentAlignment=HorizontalAlignment.Stretch,Cursor=System.Windows.Input.Cursors.Hand,Tag=new CornerRadius(12)};
            Motion.Button(toggle);UI.Named(toggle,"Показывать в Пуске");System.Windows.Automation.AutomationProperties.SetAutomationId(toggle,"MonitoringHub:start");
            toggle.Click+=(_,_)=>
            {
                bool open=optionsCard.Visibility!=Visibility.Visible;
                optionsCard.Visibility=open?Visibility.Visible:Visibility.Collapsed;options.Visibility=optionsCard.Visibility;
                fold.RenderTransform=new RotateTransform(open?-90:90);
                System.Windows.Automation.AutomationProperties.SetItemStatus(toggle,open?"expanded":"collapsed");
            };
            panel.Children.Add(toggle);panel.Children.Add(optionsCard);view.Shown=shown;
        }
        foreach(var (key,value) in view.Values)Motion.Text(value,HubValue(key));
        if(view.Shown!=null)
        {
            var on=HubKeys.Where(k=>Enabled(k)).Select(HubShort).ToArray();
            Motion.Text(view.Shown,on.Length==HubKeys.Length?"все":on.Length>3?$"{on.Length} из {HubKeys.Length}":on.Length>0?string.Join(" · ",on):"ничего");
        }
    }
    private static string HubName(string key)=>key switch{"ram"=>"Память","disk-activity"=>"Диск",_=>Label(key)};
    private static string HubShort(string key)=>key switch{"cpu"=>"CPU","ram"=>"RAM","gpu"=>"GPU","network"=>"Интернет",_=>"Диск"};
    private string HubValue(string key)=>key switch
    {
        "network"=>diagnostics?"↓ 344 КБ/с":"↓ "+Rate(NetworkRates.Download),
        "disk-activity"=>DiskActivityValue(),
        "ram" when snapshot?.Total is ulong total&&snapshot.Available is ulong available&&total>0=>Bytes(total-available),
        _=>Value(key)
    };
    private static string HubCode(string key)=>key switch{"cpu"=>"CPU","ram"=>"RAM","gpu"=>"GPU","network"=>"NET",_=>"HDD"};
    private static string HubTone(string key)=>key switch{"cpu"=>"cpu","ram"=>"ram","gpu"=>"gpu","network"=>"down",_=>"disk"};
}
