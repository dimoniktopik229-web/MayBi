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
            File.WriteAllText(Path.Combine(directory,"start-performance.json"),JsonSerializer.Serialize(new{cycles=12,idleWindowMs=3000,idleCpuMs=idleMs,idlePaintUpdates,idleShapeUpdates,idleBackdropSyncRequests=afterIdlePosition.Requests-idlePosition.Requests,idleBackdropPositionUpdates=afterIdlePosition.Updates-idlePosition.Updates,activeWallMs=watch.Elapsed.TotalMilliseconds,activeCpuMs=cpuMs,managedAllocatedBytes=GC.GetTotalAllocatedBytes(false)-allocated,frameCount=frames.Count,frameP95Ms=sorted.Length==0?0:sorted[(int)((sorted.Length-1)*.95)],longFramesOver50Ms=frames.Count(x=>x>50),privateBytes=process.PrivateMemorySize64},new JsonSerializerOptions{WriteIndented=true}));
            check("Start performance scenario completes",!menu.IsOpen);
        }
        finally{menu.DisposeMenu();}
    }
}
