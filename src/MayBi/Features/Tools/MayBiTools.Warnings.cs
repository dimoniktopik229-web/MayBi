using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
namespace MayBi;

internal sealed class SmartWarningCooldown
{
    private readonly Dictionary<string,DateTimeOffset> last=new(StringComparer.Ordinal);
    internal bool Accept(string reason,DateTimeOffset now,TimeSpan cooldown){if(last.TryGetValue(reason,out var at)&&now-at<cooldown)return false;last[reason]=now;return true;}
}
// Polling happens asynchronously. Keep the configuration identity for each
// scan so a completion from before a settings change cannot deliver notices.
internal sealed record SmartWarningOptions(bool Disks,bool Ram,bool Hungs,double DiskThreshold,int RamThreshold,int HungSeconds,int CooldownMinutes)
{
    internal bool Enabled=>Disks||Ram||Hungs;
    internal static SmartWarningOptions Read(Settings s)=>new(s.SmartDiskWarnings,s.SmartRamWarnings,s.SmartHungWarnings,s.SmartDiskFreeGb,s.SmartRamPercent,s.SmartHungSeconds,s.SmartWarningCooldownMinutes);
}
internal sealed class SmartWarningScanState
{
    internal SmartWarningOptions? Options {get;private set;}
    // True means the previous hung-process observation window is no longer valid.
    internal bool Configure(Settings settings)
    {
        var next=SmartWarningOptions.Read(settings);
        if(next==Options)return false;
        bool resetHung=Options==null||next.Hungs!=Options.Hungs||next.HungSeconds!=Options.HungSeconds;
        Options=next;
        return resetHung;
    }
    internal bool IsCurrent(SmartWarningOptions scan)=>ReferenceEquals(scan,Options);
}
internal static class SmartWarningNumberEdit
{
    internal static string Commit(string text,Func<double> value,double minimum,double maximum,Action<double> set)
    {
        if(double.TryParse(text,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out var parsed)&&parsed>=minimum&&parsed<=maximum&&parsed!=value())set(parsed);
        // Read the accepted setting again rather than the entry value from when
        // the page was opened, including after normalizing whole-number fields.
        return value().ToString(System.Globalization.CultureInfo.InvariantCulture);
    }
}
internal sealed partial class MayBiTools
{
    private readonly DispatcherTimer warningTick=new(){Interval=TimeSpan.FromSeconds(15)};
    private readonly SmartWarningCooldown warningCooldown=new();
    private readonly SmartWarningScanState warningScan=new();
    private readonly Dictionary<int,DateTimeOffset> hungSince=new();
    private bool warningsBusy;
    private void InitializeWarningTools(){warningTick.Tick+=(_,_)=>PollWarnings();App.SettingsChanged+=ConfigureWarnings;ConfigureWarnings();}
    private void ConfigureWarnings()
    {
        if(warningScan.Configure(App.Settings))hungSince.Clear();
        if(!App.DiagnosticMode&&warningScan.Options?.Enabled==true)warningTick.Start();else warningTick.Stop();
    }
    private async void PollWarnings()
    {
        if(warningsBusy||IsDisposed||App.DiagnosticMode||App.GameForegroundPaused||warningScan.Options is not {Enabled:true} options)return;warningsBusy=true;
        bool disks=options.Disks,hungs=options.Hungs,ram=options.Ram;double diskThreshold=options.DiskThreshold;int ramThreshold=options.RamThreshold,hungSeconds=options.HungSeconds;var now=DateTimeOffset.UtcNow;var cached=App.FinderWidgets?.LatestMonitoringSnapshot;
        try
        {
            var observed=await Task.Run(()=>
            {
                var warnings=new List<(string Reason,string Title,string Detail)>();var hung=new List<int>();
                if(disks)foreach(var drive in DriveInfo.GetDrives())try{if(drive.DriveType!=DriveType.Fixed||!drive.IsReady)continue;double gb=drive.AvailableFreeSpace/1073741824d;if(gb<diskThreshold)warnings.Add(("disk:"+drive.Name,Localization.Format("Low space on disk {0}",drive.Name.TrimEnd('\\')),Localization.Format("{0} left",ProgressText.Bytes(drive.AvailableFreeSpace))));}catch(IOException){}catch(UnauthorizedAccessException){}
                if(ram&&cached is {Total:>0,Available:{} available}&&cached.Total is {} total){double used=100d*(total-available)/total;if(used>=ramThreshold)warnings.Add(("ram","Memory almost full",""));}
                if(hungs)
                {
                    // One pass over visible, unowned top-level windows instead of materializing every process.
                    uint self=(uint)Environment.ProcessId;var seen=new HashSet<uint>();
                    EnumWindows((window,_)=>{try{if(IsWindowVisible(window)&&GetWindow(window,4)==IntPtr.Zero){GetWindowThreadProcessId(window,out uint pid);if(pid!=0&&pid!=self&&!seen.Contains(pid)&&IsHungAppWindow(window)){seen.Add(pid);hung.Add((int)pid);}}}catch{}return true;},IntPtr.Zero);
                }
                return (warnings,hung);
            });
            if(IsDisposed||App.GameForegroundPaused||!warningScan.IsCurrent(options))return;
            foreach(int id in hungSince.Keys.Except(observed.hung).ToArray())hungSince.Remove(id);
            foreach(int id in observed.hung){if(!hungSince.TryGetValue(id,out var since)){hungSince[id]=now;continue;}if((now-since).TotalSeconds<hungSeconds)continue;try{using var process=Process.GetProcessById(id);observed.warnings.Add(("hung:"+id,Localization.Format("“{0}” is not responding",AppTitle(process)),Localization.Format("For {0} already",ProgressText.TimeWords(Math.Floor((now-since).TotalSeconds)))));}catch(ArgumentException){}}
            foreach(var item in observed.warnings)
            {
                if(!warningCooldown.Accept(item.Reason,now,TimeSpan.FromMinutes(options.CooldownMinutes)))continue;
                // The list of programs is read only when the warning is really shown.
                string detail=item.Reason=="ram"?await Task.Run(LargestApp):item.Detail;
                if(IsDisposed)return;
                InsideNotice("smart-warning",item.Title,detail,item.Reason);
            }
        }
        catch(Exception ex){if(!IsDisposed)App.Store.Log(ex);}
        finally{warningsBusy=false;}
    }
    private static string AppTitle(Process process)
    {
        try{if(process.MainModule?.FileVersionInfo.FileDescription is {} name&&!string.IsNullOrWhiteSpace(name))return name.Trim();}
        catch(Exception ex) when(ex is System.ComponentModel.Win32Exception or InvalidOperationException or NotSupportedException or IOException){/* Protected programs keep their process name. */}
        return process.ProcessName;
    }
    private static string LargestApp()
    {
        var groups=new Dictionary<string,(long Bytes,Process Sample)>(StringComparer.OrdinalIgnoreCase);var all=Process.GetProcesses();
        try
        {
            foreach(var process in all)
                try{long bytes=process.WorkingSet64;groups[process.ProcessName]=groups.TryGetValue(process.ProcessName,out var sum)?(sum.Bytes+bytes,sum.Sample):(bytes,process);}
                catch(InvalidOperationException){}
            if(groups.Count==0)return "";
            var largest=groups.Values.MaxBy(group=>group.Bytes);
            return Localization.Format("{0} takes the most: {1}",AppTitle(largest.Sample),ProgressText.Bytes(largest.Bytes));
        }
        finally{foreach(var process in all)process.Dispose();}
    }
    internal FrameworkElement WarningsPage(ToolPageNavigation? navigation=null,Settings? draft=null,Action? stage=null)
    {
        var s=draft??App.Settings;Action save=stage??App.ChangeSettings;var p=new StackPanel();p.Children.Add(ToolText("Warnings appear inside the island. The cooldown applies separately to each reason.",11,true));
        CheckBox Toggle(string caption,bool value,Action<bool> set){var check=new CheckBox{Content=Localization.Text(caption),IsChecked=value,Margin=new(0,7,0,7),VerticalAlignment=VerticalAlignment.Center};UI.Named(check,caption);check.Click+=(_,_)=>{set(check.IsChecked==true);save();};return check;}
        FrameworkElement Number(string caption,Func<double> value,double minimum,double maximum,Action<double> set){var input=UI.Input(caption,value().ToString(System.Globalization.CultureInfo.InvariantCulture),"");input.LostKeyboardFocus+=(_,_)=>input.Text=SmartWarningNumberEdit.Commit(input.Text,value,minimum,maximum,parsed=>{set(parsed);save();});return SecondaryField(caption,input);}
        bool compact=navigation!=null;
        p.Children.Add(SecondaryRow(compact,Toggle("Low disk space",s.SmartDiskWarnings,v=>s.SmartDiskWarnings=v),Number("Free space below, GB",()=>s.SmartDiskFreeGb,1,1000,v=>s.SmartDiskFreeGb=v)));
        p.Children.Add(SecondaryRow(compact,Toggle("Memory almost full",s.SmartRamWarnings,v=>s.SmartRamWarnings=v),Number("Memory usage above, %",()=>s.SmartRamPercent,30,99,v=>s.SmartRamPercent=(int)v)));
        p.Children.Add(SecondaryRow(compact,Toggle("App not responding",s.SmartHungWarnings,v=>s.SmartHungWarnings=v),Number("Not responding, seconds",()=>s.SmartHungSeconds,5,300,v=>s.SmartHungSeconds=(int)v)));
        p.Children.Add(Number("Warning cooldown, minutes",()=>s.SmartWarningCooldownMinutes,1,1440,v=>s.SmartWarningCooldownMinutes=(int)v));
        p.Children.Add(ToolText("Checks run every 15 seconds without expensive UI polling. Repeated reasons stay quiet until the cooldown ends.",10,true));return p;
    }
    private void DisposeWarningTools(){warningTick.Stop();App.SettingsChanged-=ConfigureWarnings;Sensors.Dispose();}
    [DllImport("user32.dll")]private static extern bool IsHungAppWindow(IntPtr window);
    private delegate bool WarningEnumProc(IntPtr window,IntPtr state);
    [DllImport("user32.dll")]private static extern bool EnumWindows(WarningEnumProc callback,IntPtr state);
    [DllImport("user32.dll")]private static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")]private static extern IntPtr GetWindow(IntPtr window,uint command);
}
