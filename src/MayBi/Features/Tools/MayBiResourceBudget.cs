using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace MayBi;

public sealed class MayBiBudgetDocument
{
    public int CpuLimitPercent {get;set;}=2;
    public int WorkingSetLimitMiB {get;set;}=300;
    public int AveragingSeconds {get;set;}=15;
}

internal static class MayBiResourceBudget
{
    internal static double ProcessorPercent(TimeSpan start,TimeSpan end,double seconds,int processors)
        =>Math.Clamp((end-start).TotalSeconds/Math.Max(.001,seconds)/Math.Max(1,processors)*100,0,100);
}

internal sealed partial class MayBiTools
{
    private FrameworkElement ResourceBudgetPage()
    {
        const string storeKey="maybi-resource-budget";
        var prefs=App.Store.Load<MayBiBudgetDocument>(storeKey);
        int[] cpuOptions=[1,2,5,10],memoryOptions=[150,250,300,500,750,1024],periodOptions=[5,15,30];
        if(!cpuOptions.Contains(prefs.CpuLimitPercent))prefs.CpuLimitPercent=2;
        if(!memoryOptions.Contains(prefs.WorkingSetLimitMiB))prefs.WorkingSetLimitMiB=300;
        if(!periodOptions.Contains(prefs.AveragingSeconds))prefs.AveragingSeconds=15;
        var content=new StackPanel();
        content.Children.Add(UI.Caption("Measurements cover the main MayBi process. CPU is a share of all logical processors.",11,UI.Muted));
        var cpuLabel=UI.Text("",12);var memoryLabel=UI.Text("",12);
        var cpuMeter=new ProgressBar{Maximum=100,Height=5,Margin=new(0,4,0,7)};UI.LocalizedName(cpuMeter,"MayBi CPU use");
        var memoryMeter=new ProgressBar{Maximum=1,Height=5,Margin=new(0,4,0,7)};UI.LocalizedName(memoryMeter,"MayBi memory use");
        var meters=new StackPanel();meters.Children.Add(cpuLabel);meters.Children.Add(cpuMeter);meters.Children.Add(memoryLabel);meters.Children.Add(memoryMeter);
        content.Children.Add(new Border{Child=meters,Background=MayFinderAppearance.Tile,BorderBrush=MayFinderAppearance.Line,BorderThickness=new(1),Padding=new(10),CornerRadius=new(9),Margin=new(0,7,0,7)});
        var status=UI.Text("",11,UI.Muted);Accessibility.Live(status);
        var started=Stopwatch.StartNew();
        var samples=new Queue<(double Time,TimeSpan Cpu)>();
        bool saveFailed=false;
        void Sample()
        {
            if(App.DiagnosticMode)
            {Display(1.35,186);return;}
            try
            {
                using var process=Process.GetCurrentProcess();
                double timestamp=started.Elapsed.TotalSeconds;
                TimeSpan total=process.TotalProcessorTime;
                samples.Enqueue((timestamp,total));
                while(samples.Count>2&&timestamp-samples.ElementAt(1).Time>=prefs.AveragingSeconds)samples.Dequeue();
                var first=samples.Peek();double elapsed=timestamp-first.Time;
                Display(elapsed>=1?MayBiResourceBudget.ProcessorPercent(first.Cpu,total,elapsed,Environment.ProcessorCount):null,process.WorkingSet64/1048576d);
            }
            catch(Exception ex) when(ex is InvalidOperationException or System.ComponentModel.Win32Exception or ArgumentException)
            {cpuLabel.Text=memoryLabel.Text=Localization.Text("Process measurements unavailable.");}
        }
        void Display(double? cpu,double memory)
        {
            cpuLabel.Text=cpu.HasValue?Localization.Format("CPU {0:0.00}% · target {1}%",cpu.Value,prefs.CpuLimitPercent):Localization.Text("Measuring CPU…");
            cpuMeter.Maximum=Math.Max(prefs.CpuLimitPercent*2,cpu??1);cpuMeter.Value=cpu??0;
            memoryLabel.Text=Localization.Format("Working set {0:0} MiB · target {1} MiB",memory,prefs.WorkingSetLimitMiB);
            memoryMeter.Maximum=Math.Max(memory,prefs.WorkingSetLimitMiB);memoryMeter.Value=memory;
            string warning=cpu>prefs.CpuLimitPercent&&memory>prefs.WorkingSetLimitMiB?"CPU and memory are above your targets.":
                cpu>prefs.CpuLimitPercent?"CPU is above your target.":memory>prefs.WorkingSetLimitMiB?"Memory is above your target.":"";
            if(!saveFailed)status.Text=Localization.Text(warning);
        }
        void Setting(string caption,int[] values,int selected,string format,Action<int> changed)
        {
            content.Children.Add(UI.Caption(caption,11,UI.Muted));
            var picker=new ComboBox{ItemsSource=values.Select(value=>Localization.Format(format,value)).ToArray(),SelectedIndex=Array.IndexOf(values,selected)};
            UI.LocalizedName(picker,caption);
            picker.SelectionChanged+=(_,_)=>
            {
                if(picker.SelectedIndex<0)return;
                changed(values[picker.SelectedIndex]);
                try{App.Store.Save(storeKey,prefs);saveFailed=false;}
                catch(Exception ex){App.Store.Log(ex);saveFailed=true;status.Text=Localization.Text("Could not save resource targets.");}
                Sample();
            };
            content.Children.Add(picker);
        }
        Setting("CPU target",cpuOptions,prefs.CpuLimitPercent,"{0}%",value=>prefs.CpuLimitPercent=value);
        Setting("Memory target",memoryOptions,prefs.WorkingSetLimitMiB,"{0:0} MiB",value=>prefs.WorkingSetLimitMiB=value);
        Setting("CPU averaging interval",periodOptions,prefs.AveragingSeconds,"{0} sec",value=>{prefs.AveragingSeconds=value;samples.Clear();});
        content.Children.Add(status);
        var features=new StackPanel{Margin=new(0,8,0,0)};
        features.Children.Add(UI.Caption("Background features",12));
        var media=new CheckBox{Content=Localization.Text("Connect to music apps"),IsChecked=App.Settings.MediaIntegrationEnabled,Margin=new(0,5,0,5)};
        var downloads=new CheckBox{Content=Localization.Text("Watch for completed downloads"),IsChecked=App.Settings.DownloadsEnabled,Margin=new(0,4,0,5)};
        media.Click+=(_,_)=>{App.Settings.MediaIntegrationEnabled=media.IsChecked==true;App.ChangeSettings();};
        downloads.Click+=(_,_)=>{App.Settings.DownloadsEnabled=downloads.IsChecked==true;App.ChangeSettings();};
        features.Children.Add(media);features.Children.Add(downloads);
        features.Children.Add(UI.CaptionButton("More feature settings",()=>{if(!App.DiagnosticMode)App.ShowSettings("Content");}));
        content.Children.Add(features);
        var timer=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromSeconds(2)};timer.Tick+=(_,_)=>Sample();
        content.Loaded+=(_,_)=>{Sample();timer.Start();};content.Unloaded+=(_,_)=>{timer.Stop();samples.Clear();};
        return content;
    }
}
