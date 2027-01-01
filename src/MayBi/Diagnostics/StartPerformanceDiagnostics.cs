using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;

namespace MayBi;

internal static class StartPerformanceDiagnostics
{
    internal static async Task Run(App app,string directory,Action<string,bool> check)
    {
        app.Settings.StartMenuEnabled=app.Settings.StartMenuPhonePanel=true;app.Settings.ReduceMotion=false;app.Settings.StartMenuCorner="BottomRight";app.Settings.HideFullscreen=false;Motion.Configure(app.Settings);
        using var process=Process.GetCurrentProcess();var menu=new CornerStartWindow(app,true);
        menu.SetRecentFixture(new[]{new StartRecentItem("Synthetic recent document","C:/synthetic/document.txt","Downloaded",DateTime.Today)});
        menu.SetPhoneFixture(new(true,"Synthetic phone",IntPtr.Zero,Rect.Empty,""));
        try
        {
            menu.Show();await Task.Delay(300);menu.Open(false);await Task.Delay(500);menu.Collapse();await Task.Delay(350);
            int idlePaint=menu.PaintCount,idleShape=MayFinderGlass.ShapeUpdateCount(menu);var idlePosition=MayFinderGlass.NativePositionCounts(menu);
            var idleCpu=process.TotalProcessorTime;await Task.Delay(3000);double idleMs=(process.TotalProcessorTime-idleCpu).TotalMilliseconds;
            int idlePaintUpdates=menu.PaintCount-idlePaint,idleShapeUpdates=MayFinderGlass.ShapeUpdateCount(menu)-idleShape;var afterIdlePosition=MayFinderGlass.NativePositionCounts(menu);
            long allocated=GC.GetTotalAllocatedBytes(false);var cpu=process.TotalProcessorTime;var watch=Stopwatch.StartNew();
            var frames=new List<double>();TimeSpan? previous=null;
            void Frame(object? sender,EventArgs e){var time=((RenderingEventArgs)e).RenderingTime;if(previous is TimeSpan p&&time>p)frames.Add((time-p).TotalMilliseconds);previous=time;}
            CompositionTarget.Rendering+=Frame;
            try{for(int i=0;i<12;i++){menu.Open(false);await Task.Delay(400);menu.MoveCompanion(1);await Task.Delay(280);menu.MoveCompanion(-1);await Task.Delay(280);menu.Collapse();await Task.Delay(280);}}
            finally{CompositionTarget.Rendering-=Frame;}
            watch.Stop();double cpuMs=(process.TotalProcessorTime-cpu).TotalMilliseconds;var sorted=frames.OrderBy(x=>x).ToArray();
            var (corner,dock,run)=await Speed(app);
            File.WriteAllText(Path.Combine(directory,"start-performance.json"),JsonSerializer.Serialize(new{cycles=12,idleWindowMs=3000,idleCpuMs=idleMs,idlePaintUpdates,idleShapeUpdates,idleBackdropSyncRequests=afterIdlePosition.Requests-idlePosition.Requests,idleBackdropPositionUpdates=afterIdlePosition.Updates-idlePosition.Updates,activeWallMs=watch.Elapsed.TotalMilliseconds,activeCpuMs=cpuMs,managedAllocatedBytes=GC.GetTotalAllocatedBytes(false)-allocated,frameCount=frames.Count,frameP95Ms=sorted.Length==0?0:sorted[(int)((sorted.Length-1)*.95)],longFramesOver50Ms=frames.Count(x=>x>50),privateBytes=process.PrivateMemorySize64,corner,dock,run},new JsonSerializerOptions{WriteIndented=true}));
            check("Start performance scenario completes",!menu.IsOpen);
        }
        finally{menu.DisposeMenu();}
    }

    // How long the interface thread is held by one press, and how the frames of the opening follow each other.
    private sealed record Opening(double HeldMs,double FirstFrameMs,double TypeableMs,int Frames,double WorstFrameMs,double AverageFrameMs);
    private sealed record Typing(double AverageMs,double WorstMs,double[] Letters);
    private static async Task<(object Corner,object Dock,object Run)> Speed(App app)
    {
        string place=app.Settings.StartPlace;bool dockWasOn=app.Settings.MayDockEnabled;
        try
        {
            app.Settings.StartPlace="Corner";var corner=await Place();
            app.Settings.StartPlace="Dock";app.Settings.MayDockEnabled=true;var dock=await Place();
            return(corner,dock,await RunWindow());
        }
        finally{app.Settings.StartPlace=place;app.Settings.MayDockEnabled=dockWasOn;}

        async Task<object> Place()
        {
            var menu=new CornerStartWindow(app,true);
            menu.SetSearchFixture(Enumerable.Range(0,400).Select(i=>new InstalledApp($"Synthetic program {i} {(char)('a'+i%26)}","C:/synthetic/"+i+".lnk")).ToArray());
            try
            {
                // The same that MayBi gets ready by itself a few seconds after its start.
                menu.Show();await Task.Delay(1200);menu.WarmSearch();StartUniversalSearch.Warm();
                var openings=new List<Opening>();
                for(int i=0;i<4;i++)
                {
                    openings.Add(await Measure(()=>menu.Open(true),()=>menu.SearchBox.IsKeyboardFocusWithin));
                    if(i<3){menu.Collapse();await Task.Delay(500);}
                }
                var keys=new List<double>();
                foreach(string word in new[]{"program","settings","synthetic 12"})
                    for(int length=1;length<=word.Length;length++)
                    {
                        var key=Stopwatch.StartNew();menu.SearchBox.Text=word[..length];menu.UpdateLayout();keys.Add(key.Elapsed.TotalMilliseconds);await Task.Delay(30);
                    }
                var settings=Stopwatch.StartNew();for(int i=0;i<20;i++)StartUniversalSearch.Settings("program");double settingsMs=settings.Elapsed.TotalMilliseconds/20;
                return new{first=openings[0],next=openings.Skip(1).OrderBy(o=>o.HeldMs).ElementAt(1),settingsSearchMs=Math.Round(settingsMs,2),typing=new Typing(Math.Round(keys.Average(),2),Math.Round(keys.Max(),2),keys.Select(k=>Math.Round(k,1)).ToArray())};
            }
            finally{menu.DisposeMenu();await Task.Delay(300);}
        }
        async Task<object> RunWindow()
        {
            var openings=new List<Opening>();
            for(int i=0;i<4;i++)
            {
                openings.Add(await Measure(app.OpenRunDialog,()=>app.Windows.OfType<RunDialogWindow>().SingleOrDefault()?.IsKeyboardFocusWithin==true));
                foreach(var window in app.Windows.OfType<RunDialogWindow>().ToArray())window.Close();
                await Task.Delay(400);
            }
            // Where the time goes: the parts of the window, its native window, the first drawing.
            var clock=Stopwatch.StartNew();var parts=new RunDialogWindow(new RunDialogHistory(null,["notepad.exe"]),(_,_)=>Task.FromResult<string?>(null),live:false);
            double built=clock.Elapsed.TotalMilliseconds;clock.Restart();new System.Windows.Interop.WindowInteropHelper(parts).EnsureHandle();double native=clock.Elapsed.TotalMilliseconds;
            clock.Restart();parts.Show();parts.FocusCommand();double shown=clock.Elapsed.TotalMilliseconds;parts.Close();
            RunDialogWindow New()=>new(new RunDialogHistory(null,["notepad.exe"]),(_,_)=>Task.FromResult<string?>(null),live:false);
            void Lay(RunDialogWindow w){var pane=(FrameworkElement)w.Content;pane.Measure(new(RunDialogWindow.PaneWidth,double.PositiveInfinity));pane.Arrange(new(pane.DesiredSize));pane.UpdateLayout();}
            async Task<double[]> Try(Func<RunDialogWindow> ready,Action<RunDialogWindow> open)
            {
                var all=new List<double>();
                for(int i=0;i<6;i++)
                {
                    var w=ready();await Task.Delay(250);var t=Stopwatch.StartNew();open(w);w.FocusCommand();all.Add(Math.Round(t.Elapsed.TotalMilliseconds,1));
                    await Task.Delay(350);w.Close();await Task.Delay(200);
                }
                return all.ToArray();
            }
            var fresh=await Try(New,w=>w.Show());
            var laid=await Try(()=>{var w=New();Lay(w);return w;},w=>w.Show());
            var handled=await Try(()=>{var w=New();Lay(w);w.WindowStartupLocation=WindowStartupLocation.Manual;w.Left=300;w.Top=200;new System.Windows.Interop.WindowInteropHelper(w).EnsureHandle();return w;},w=>w.Show());
            var again=await Try(()=>{var w=New();w.Show();w.Hide();return w;},w=>w.Show());
            Console.WriteLine();System.IO.File.WriteAllText(System.IO.Path.Combine(AppContext.BaseDirectory,"run-variants.txt"),$"fresh {string.Join(" ",fresh)}\nlaid {string.Join(" ",laid)}\nhandled {string.Join(" ",handled)}\nagain {string.Join(" ",again)}");
            return new{first=openings[0],next=openings.Skip(1).OrderBy(o=>o.HeldMs).ElementAt(1),builtMs=Math.Round(built,1),nativeMs=Math.Round(native,1),shownMs=Math.Round(shown,1)};
        }
        static async Task<Opening> Measure(Action open,Func<bool> typeable)
        {
            var clock=Stopwatch.StartNew();var times=new List<double>();double ready=-1;
            void Frame(object? sender,EventArgs e){times.Add(clock.Elapsed.TotalMilliseconds);if(ready<0&&typeable())ready=clock.Elapsed.TotalMilliseconds;}
            CompositionTarget.Rendering+=Frame;double held;
            try{open();held=clock.Elapsed.TotalMilliseconds;if(typeable())ready=held;await Task.Delay(700);}
            finally{CompositionTarget.Rendering-=Frame;}
            var gaps=times.Where(t=>t<620).Zip(times.Where(t=>t<620).Skip(1),(a,b)=>b-a).ToArray();
            return new(Math.Round(held,1),Math.Round(times.FirstOrDefault(-1),1),Math.Round(ready,1),times.Count,Math.Round(gaps.DefaultIfEmpty().Max(),1),Math.Round(gaps.DefaultIfEmpty().Average(),1));
        }
    }
}
