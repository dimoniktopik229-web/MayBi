using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace MayBi;

public sealed partial class SettingsWindow
{
    private void MonitoringIntervals()
    {
        var s=Draft;var body=new StackPanel();var inherited=new List<ComboBoxItem>();
        string Caption(int seconds)=>Localization.Format("{0} seconds",seconds);
        void InheritedCaptions(){foreach(var item in inherited)item.Content=Localization.Format("Use global ({0} s)",s.MonitoringIntervalSeconds);}
        FrameworkElement Choice(string name,int value,Action<int> set,bool inherit)
        {
            var choice=new ComboBox{SelectedValuePath="Tag",MinWidth=140,HorizontalAlignment=HorizontalAlignment.Stretch,Margin=new(0,0,0,12)};
            if(inherit){var item=new ComboBoxItem{Tag=0};choice.Items.Add(item);inherited.Add(item);}
            foreach(int seconds in MonitoringPolicy.Seconds)choice.Items.Add(new ComboBoxItem{Tag=seconds,Content=Caption(seconds)});
            choice.SelectedValue=value;UI.LocalizedName(choice,name);
            choice.SelectionChanged+=(_,_)=>{if(choice.SelectedValue is int selected){set(selected);InheritedCaptions();Save();}};
            var row=new StackPanel();row.Children.Add(UI.Caption(name,12,UI.Muted));row.Children.Add(choice);return row;
        }
        body.Children.Add(Choice("Global interval",s.MonitoringIntervalSeconds,v=>s.MonitoringIntervalSeconds=v,false));
        body.Children.Add(Choice("CPU interval",s.MonitoringCpuIntervalSeconds,v=>s.MonitoringCpuIntervalSeconds=v,true));
        body.Children.Add(Choice("RAM interval",s.MonitoringRamIntervalSeconds,v=>s.MonitoringRamIntervalSeconds=v,true));
        body.Children.Add(Choice("GPU interval",s.MonitoringGpuIntervalSeconds,v=>s.MonitoringGpuIntervalSeconds=v,true));
        body.Children.Add(Choice("Network interval",s.MonitoringNetworkIntervalSeconds,v=>s.MonitoringNetworkIntervalSeconds=v,true));
        body.Children.Add(Choice("Disk interval",s.MonitoringDiskIntervalSeconds,v=>s.MonitoringDiskIntervalSeconds=v,true));
        InheritedCaptions();body.Children.Add(UI.Caption("Start widgets, edge pins and detail panels share these intervals. Hardware is read only when needed; GPU defaults to 10 seconds.",11,UI.Muted));
        page.Children.Add(Section("Refresh frequency",body));
    }
}
