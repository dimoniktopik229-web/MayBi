using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;

namespace MayBi;

internal static class StageDragPresentationDiagnostics
{
    internal static async Task Run(App app,DockWindow source,Action<string,bool> check)
    {
        if(!app.DiagnosticMode||!Environment.GetCommandLineArgs().Contains("--isolated-diagnostics"))throw new InvalidOperationException("Stage drag diagnostics require synthetic isolated sources.");
        var frames=new ConcurrentQueue<(long Time,Native.Point Point,IntPtr Hwnd)>();
        var monitor=System.Windows.Forms.Screen.PrimaryScreen??System.Windows.Forms.Screen.AllScreens[0];
        int x=monitor.WorkingArea.Left+230,y=monitor.WorkingArea.Top+190;
        var grip=new Point(.82,.71);double width=160,height=90;
        var screens=new[]{new DockDragScreen(monitor.Bounds,1,120)};
        var foreground=Native.GetForegroundWindow();Native.GetWindowRect(source.Handle,out var before);
        var initial=new Native.Point{X=x,Y=y};
        using(var ghost=NativeStageDragGhost.Start(source,width,height,grip,screens,initial,
            diagnosticPointer:()=>new Native.Point{X=Volatile.Read(ref x),Y=Volatile.Read(ref y)},
            diagnosticFrame:(time,point,hwnd)=>frames.Enqueue((time,point,hwnd))))
        {
            if(ghost!=null)await Task.WhenAny(ghost.Ready,Task.Delay(2000));
            check("Stage drag creates a native DWM presentation for a synthetic source",ghost!=null&&ghost.Handle!=IntPtr.Zero);
            if(ghost==null)return;
            var first=frames.First();var expected=DockDragGeometry.Position(initial.X,initial.Y,160,90,grip);
            check("Stage drag first frame preserves the off-centre grab without snapping",first.Point.X==expected.X&&first.Point.Y==expected.Y);
            var movement=Task.Run(()=>{for(int i=0;i<10;i++){Interlocked.Add(ref x,7);Interlocked.Add(ref y,3);Thread.Sleep(10);}});
            // Deliberately stall only the isolated fixture's WPF dispatcher.
            // Native presentation must keep following during this interval.
            Thread.Sleep(150);await movement;
            var samples=frames.ToArray();
            check("Stage native drag keeps presenting while the WPF dispatcher is blocked",samples.Length>=5&&samples.Select(f=>f.Point.X).Distinct().Count()>=5);
            Native.GetWindowRect(source.Handle,out var after);
            check("Stage arranging moves only its preview and preserves source bounds and foreground",before.Left==after.Left&&before.Top==after.Top&&before.Right==after.Right&&before.Bottom==after.Bottom&&Native.GetForegroundWindow()==foreground);
            Native.GetWindowRect(ghost.Handle,out var previewBounds);var last=samples.Last();
            check("Stage drag native destination reaches the physical cursor grab position",previewBounds.Left==last.Point.X&&previewBounds.Top==last.Point.Y&&previewBounds.Right-previewBounds.Left==160);
        }
        await Task.Delay(45);int finalCount=frames.Count;await Task.Delay(45);
        check("Stage drag disposes its destination and stops all gesture frame work",frames.Count==finalCount&&frames.All(f=>!DockWindowCatalog.Valid(source with{Handle=f.Hwnd})));
        // A slow graphics driver: the start takes half a second and the button is up long before that.
        var clock=System.Diagnostics.Stopwatch.StartNew();
        var slow=NativeStageDragGhost.Start(source,width,height,grip,screens,initial,diagnosticPointer:()=>{Thread.Sleep(500);return initial;});
        slow?.Dispose();
        check("Stage drag neither starts nor ends by waiting for a slow live preview",slow!=null&&clock.ElapsedMilliseconds<150);
        check("A Stage live preview that comes after the release is never shown",slow!=null&&!await slow.Ready&&slow.Handle==IntPtr.Zero);
        int boundary=monitor.WorkingArea.Left+420;
        screens=[new(new System.Drawing.Rectangle(boundary-500,monitor.Bounds.Top,500,monitor.Bounds.Height),1,120),new(new System.Drawing.Rectangle(boundary,monitor.Bounds.Top,500,monitor.Bounds.Height),2,120)];
        x=boundary-5;y=monitor.WorkingArea.Top+190;
        using(var scaled=NativeStageDragGhost.Start(source,width,height,grip,screens,new(){X=x,Y=y},diagnosticPointer:()=>new Native.Point{X=Volatile.Read(ref x),Y=Volatile.Read(ref y)}))
        {
            if(scaled!=null)await Task.WhenAny(scaled.Ready,Task.Delay(2000));
            Volatile.Write(ref x,boundary+45);await Task.Delay(70);
            if(scaled!=null)
            {
                Native.GetWindowRect(scaled.Handle,out var bounds);var expected=DockDragGeometry.Position(x,y,320,180,grip);
                check("Stage drag simulated DPI crossing rescales its live destination and preserves grab",bounds.Left==expected.X&&bounds.Top==expected.Y&&bounds.Right-bounds.Left==320&&bounds.Bottom-bounds.Top==180);
            }
            else check("Stage drag simulated DPI crossing rescales its live destination and preserves grab",false);
        }
        var closing=new Window{Title="Synthetic closing drag source",Width=300,Height=180,ShowInTaskbar=false,ShowActivated=false,Background=UI.Brush("#375E71")};
        closing.Show();
        var closingEntry=source with{Handle=new System.Windows.Interop.WindowInteropHelper(closing).Handle};
        var cancelled=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        using(var vanished=NativeStageDragGhost.Start(closingEntry,width,height,grip,screens,new(){X=x,Y=y},cancelled:()=>cancelled.TrySetResult(true),diagnosticPointer:()=>new Native.Point{X=x,Y=y}))
        {
            if(vanished!=null)await Task.WhenAny(vanished.Ready,Task.Delay(2000));
            closing.Close();
            check("Stage drag cancels and destroys its destination when its exact source closes",vanished!=null&&await Task.WhenAny(cancelled.Task,Task.Delay(500))==cancelled.Task);
            await Task.Delay(30);
            check("Stage closed-source cancellation releases its DWM destination",vanished?.Handle==IntPtr.Zero);
        }
    }
}
