using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;

namespace MayBi;

internal sealed partial class MayBiTools
{
    private ForegroundUsageHistory foregroundUsage=null!;
    private long usageTick;
    private uint usagePid;
    private string usageApp="";
    private bool usageGame;
    [DllImport("user32.dll",EntryPoint="GetWindowThreadProcessId")]private static extern uint UsageWindowProcess(IntPtr window,out uint pid);
    private void InitializeForegroundUsage()
    {
        foregroundUsage=new(App.Store);App.Updated+=UsageUpdated;VisibilityCoordinator.For(App).Changed+=UsageVisibility;
    }
    private void DisposeForegroundUsage()
    {
        App.Updated-=UsageUpdated;VisibilityCoordinator.For(App).Changed-=UsageVisibility;UsageUpdated();foregroundUsage.Flush();
    }
    internal void SeedForegroundUsageFixture()
    {
        if(!App.DiagnosticMode)throw new InvalidOperationException("Synthetic app usage requires isolated diagnostics.");
        foregroundUsage.Configure(true,7,DateTimeOffset.Now);for(int i=0;i<36;i++)foregroundUsage.Add("SyntheticEditor",false,5,DateTimeOffset.Now);for(int i=0;i<24;i++)foregroundUsage.Add("SyntheticGame",true,5,DateTimeOffset.Now);foregroundUsage.Flush();
    }
    // Reuse the existing, explicitly enabled local usage history for library suggestions.
    internal ForegroundUsageBucket[] LibraryForegroundUsage()=>App.Settings.LocalAppUsageHistory&&foregroundUsage!=null
        ?System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Select(foregroundUsage.Buckets,b=>new ForegroundUsageBucket{App=b.App,Day=b.Day,Game=b.Game,Seconds=b.Seconds})):[];
    private void ConfigureForegroundUsage()
    {
        foregroundUsage.Configure(App.Settings.LocalAppUsageHistory,App.Settings.LocalActivityRetentionDays,DateTimeOffset.Now);
        usageTick=Environment.TickCount64;if(App.Settings.LocalAppUsageHistory)UsageVisibility(VisibilityCoordinator.For(App).Current);else{usageApp="";usagePid=0;}
    }
    private void UsageVisibility(VisibilitySnapshot snapshot)
    {
        if(!App.Settings.LocalAppUsageHistory||App.DiagnosticMode)return;UsageUpdated();
        uint pid=0;if(snapshot.ExternalForeground!=IntPtr.Zero&&snapshot.ExternalForeground==snapshot.Foreground)UsageWindowProcess(snapshot.Foreground,out pid);
        if(pid!=usagePid)
        {
            usagePid=pid;usageApp="";
            if(pid!=0&&pid!=Environment.ProcessId)try{using var process=Process.GetProcessById((int)pid);string label=process.ProcessName;if(ForegroundUsageHistory.SafeLabel(label))usageApp=label;}catch{}
        }
        usageGame=snapshot.Game;
    }
    private void UsageUpdated()
    {
        long now=Environment.TickCount64;double seconds=usageTick==0?0:(now-usageTick)/1000d;usageTick=now;
        if(App.DiagnosticMode||!App.Settings.LocalAppUsageHistory||usageApp.Length==0)return;
        foregroundUsage.Add(usageApp,usageGame,seconds,DateTimeOffset.Now);
    }
    private FrameworkElement ForegroundUsageView(bool compact)
    {
        var body=new StackPanel();body.Children.Add(DesktopCaption("Apps and games · foreground time",15));
        body.Children.Add(DesktopCaption("Optional local daily totals use process names only. No window titles, file paths or page contents. Foreground time can include idle time; background apps are not counted.",11,true));
        body.Children.Add(DesktopCheck("Keep local app usage totals",App.Settings.LocalAppUsageHistory,value=>{App.Settings.LocalAppUsageHistory=value;App.ChangeSettings();}));
        var period=new ComboBox{ItemsSource=new[]{Localization.Text("Today"),Localization.Text("Last 7 days")},SelectedIndex=0,Margin=new(0,6,0,6)};UI.LocalizedName(period,"App usage period");body.Children.Add(period);
        var list=new StackPanel();body.Children.Add(list);
        void Fill()
        {
            list.Children.Clear();var totals=foregroundUsage.Totals(period.SelectedIndex==1?7:1,DateTimeOffset.Now);
            foreach(var entry in totals)list.Children.Add(UI.Text(entry.App+(entry.Game?" · "+Localization.Text("Game"):"")+" · "+Localization.Format("{0:0} min",entry.Seconds/60),12,MayFinderAppearance.Ink));
            if(totals.Length==0)list.Children.Add(DesktopCaption("No app usage totals yet",11,true));
            if(foregroundUsage.Error.Length>0)list.Children.Add(DesktopCaption(foregroundUsage.Error,11,true));
        }
        period.SelectionChanged+=(_,_)=>Fill();body.Children.Add(SecondaryRow(compact,DesktopButton("Refresh app usage totals",Fill),DesktopButton("Clear app usage history",()=>{foregroundUsage.Clear();Fill();})));Fill();return DesktopCard(body);
    }
}
