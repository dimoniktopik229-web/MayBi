using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Forms=System.Windows.Forms;

namespace MayBi;

internal static class PanelSpeedProbe
{
    internal static async Task Run(App app,OverlayWindow island,string directory,Action<string,bool> check)
    {
        var lines=new List<string>();var s=app.Settings;
        s.UiLanguage="ru";s.ReduceMotion=false;s.EcoMode=false;s.HideFullscreen=s.HideMaximized=false;
        s.MayDockEnabled=s.MayDockLibraryEnabled=true;s.MayDockLibraryInitialized=s.MayDockLibraryPersonalInitialized=true;s.MayDockLibraryMode="All";s.MayDockVisibility="Always";
        s.MayDockLibraryCatalog=Enumerable.Range(1,125).Select(i=>new Shortcut{Name=$"Программа {i:000}",Target=$@"C:\Fixture\App{i:000}.lnk"}).ToList();
        s.MayDockLibraryApps=s.MayDockLibraryCatalog.Take(65).ToList();s.MayDockPins=s.MayDockLibraryCatalog.Take(6).ToList();
        Localization.Configure(s);Motion.Configure(s);app.ChangeSettings();await Task.Delay(3000);
        using(var self=Process.GetCurrentProcess())
        {
            self.Refresh();long before=self.PrivateMemorySize64;
            if(Environment.GetCommandLineArgs().Contains("--code-ahead"))
            {
                (int Methods,int Failed,double Ms) made=default;double longest=0;var thread=new Thread(()=>made=CodeAhead.Run()){Priority=ThreadPriority.BelowNormal,IsBackground=true};thread.Start();
                while(thread.IsAlive){var w=Stopwatch.StartNew();await Task.Delay(1);longest=Math.Max(longest,w.Elapsed.TotalMilliseconds);}
                self.Refresh();lines.Add($"PROBE ahead: {made.Methods} methods, {made.Failed} failed, {made.Ms:0} ms, worst wait of the interface {longest:0} ms, memory +{(self.PrivateMemorySize64-before)/1048576.0:0.0} MB");
            }
            else lines.Add("PROBE not ahead");
        }
        var wanted=Environment.GetCommandLineArgs().Contains("--all-panels");
        async Task One(string name,Action open,Action close,int times=2,int settle=500)
        {
            var held=new List<double>();var worst=new List<double>();
            for(int i=0;i<times;i++)
            {
                try
                {
                    using var stop=new CancellationTokenSource();double longest=0;var ui=Dispatcher.CurrentDispatcher;
                    var watch=Task.Run(async()=>{while(!stop.IsCancellationRequested){var w=Stopwatch.StartNew();await ui.InvokeAsync(()=>{},DispatcherPriority.Input);longest=Math.Max(longest,w.Elapsed.TotalMilliseconds);await Task.Delay(4);}});
                    var clock=Stopwatch.StartNew();open();held.Add(clock.Elapsed.TotalMilliseconds);await Task.Delay(settle);worst.Add(longest);stop.Cancel();await watch;
                    close();await Task.Delay(350);
                }
                catch(Exception error){lines.Add("PROBE "+name+" FAILED "+error.GetType().Name+" "+error.Message.Replace('\n',' '));return;}
            }
            double Mid(IEnumerable<double> v){var a=v.OrderBy(x=>x).ToArray();return a.Length==0?-1:a[a.Length/2];}
            lines.Add($"PROBE {name,-34} first {held[0],6:0.0} next {Mid(held.Skip(1)),6:0.0}   worst wait first {worst[0],6:0.0} next {Mid(worst.Skip(1)),6:0.0}");
            File.WriteAllLines(Path.Combine(directory,"panels.txt"),lines);
        }
        var finder=app.MayFinder!;
        foreach(string id in new[]{"control","widgets","widget-network","tray","notifications","wifi","display","sound","tools"})
            await One("finder "+id,()=>finder.ShowPanel(id),finder.HidePanel);
        await One("island open",()=>island.Reveal(false),island.Collapse,settle:700);
        island.Collapse();await Task.Delay(500);
        using(var dock=new MayDockCoordinator(app,fixture:true))
        {
            dock.SetFixture([]);await Task.Delay(900);
            await One("dock library",()=>dock.OpenLibrary(),()=>dock.Library?.Close(),settle:900);
            var window=dock.Dock!;ContextMenu? menu=null;
            await One("dock menu",()=>{menu=window.BuildDockMenu();menu.PlacementTarget=(UIElement)window.Content;menu.IsOpen=true;},()=>menu!.IsOpen=false);
            var entry=new DockEntry("fixture",s.MayDockPins[0],true,[]);
            await One("dock icon menu",()=>{menu=window.BuildWindowMenu((FrameworkElement)window.Content,entry);menu.PlacementTarget=(UIElement)window.Content;menu.IsOpen=true;},()=>menu!.IsOpen=false);
        }
        ContextMenu? desk=null;
        await One("desktop menu",()=>desk=DesktopContextMenu.Show(s,new Point(400,300),refresh:()=>{},nativeOptions:()=>{},createFolder:()=>{},createText:()=>{},setIconSize:_=>{},sortBy:_=>{},toggleDesktopIcons:()=>{}),()=>desk!.IsOpen=false);
        TrayMenuHost? tray=null;
        await One("tray menu",()=>{tray=new TrayMenuHost(app.BuildTrayMenu());tray.Open();},()=>tray!.Close());
        var find=new QuickFindWindow(app,true);
        await One("search",()=>find.Open(null,false),()=>find.Collapse(false));
        await One("settings window",()=>app.ShowSettings(),()=>app.ActiveSettingsWindow?.Close(),2,900);
        check("Panels measured",true);
    }
}
