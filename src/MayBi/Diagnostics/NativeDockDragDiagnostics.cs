using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;

namespace MayBi;

internal static class NativeDockDragDiagnostics
{
    internal static void Run(App app,string directory,Action<string,bool> check)
    {
        if(!app.DiagnosticMode||!Environment.GetCommandLineArgs().Contains("--isolated-diagnostics"))throw new InvalidOperationException("Native drag fixture requires isolated diagnostics.");
        var display=System.Windows.Forms.Screen.PrimaryScreen??System.Windows.Forms.Screen.AllScreens[0];
        var bounds=display.Bounds;int baseX=bounds.Left+bounds.Width/2,baseY=bounds.Top+bounds.Height/2;
        var observations=new ConcurrentQueue<(long Stamp,Native.Point Expected,IntPtr Hwnd,bool Exact,bool NonActivating)>();
        int index=0;var pixels=new byte[32*32*4];
        for(int y=3;y<29;y++)for(int x=3;x<29;x++){int p=(y*32+x)*4;pixels[p]=82;pixels[p+1]=154;pixels[p+2]=174;pixels[p+3]=230;}
        IntPtr handle=IntPtr.Zero;
        using(var ghost=NativeDockDragGhost.Start(pixels,32,32,32,32,new Point(.5,.5),[new(bounds,1,120)],new(){X=baseX,Y=baseY},
            ()=>new Native.Point{X=baseX+Interlocked.Increment(ref index),Y=baseY},(stamp,pos,hwnd)=>
            {
                bool exact=Native.GetWindowRect(hwnd,out var r)&&r.Left==pos.X&&r.Top==pos.Y&&r.Right-r.Left==32&&r.Bottom-r.Top==32;
                observations.Enqueue((stamp,pos,hwnd,exact,Native.GetForegroundWindow()!=hwnd));
            }))
        {
            check("Native drag starts a real, independent per-pixel-alpha presentation surface",ghost!=null);
            if(ghost==null)return;
            // Deliberately stall the WPF UI thread using synthetic input; the
            // presentation worker should keep moving at the configured rate.
            Thread.Sleep(200);
            var samples=observations.ToArray();handle=samples.FirstOrDefault().Hwnd;
            var times=samples.Zip(samples.Skip(1),(a,b)=>Stopwatch.GetElapsedTime(a.Stamp,b.Stamp).TotalMilliseconds).ToArray();
            check("Native drag continues sampling more than 20 Hz while the WPF dispatcher is busy",samples.Length>=12&&times.Length>0&&times.Average()<20);
            check("Drag surface follows every synthetic coordinate exactly without stealing foreground",samples.Length>=12&&samples.All(s=>s.Exact&&s.NonActivating)&&samples.Zip(samples.Skip(1),(a,b)=>b.Expected.X-a.Expected.X).All(d=>d==1));
            check("Drag surface is visible, click-through, tool-only, layered and nonactivating",handle!=IntPtr.Zero&&Native.IsWindowVisible(handle)&&(Native.GetWindowLong(handle,-20)&0x080800A8)==0x080800A8);
            File.WriteAllText(Path.Combine(directory,"native-drag-frame-evidence.txt"),$"Synthetic 120 Hz pointer, WPF blocked 200 ms\nFrames={samples.Length}\nMean interval={times.DefaultIfEmpty(0).Average():F2}ms\nMax interval={times.DefaultIfEmpty(0).Max():F2}ms\nExact coordinates={samples.Count(s=>s.Exact)}\n\nNo desktop pixels or input recorded.");
        }
        check("Native drag cancellation releases its window before returning",handle!=IntPtr.Zero&&!Native.GetWindowRect(handle,out _));
    }
}
