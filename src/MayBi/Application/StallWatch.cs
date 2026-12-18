using System;
using System.Diagnostics;
using System.Threading;
using System.Windows.Threading;

namespace MayBi;

// "The island freezes when I point at it" cannot be seen from outside: when the interface thread stops
// answering for a moment, this writes one line to errors.log with the length of the pause.
internal static class StallWatch
{
    internal const int Threshold=400,Limit=30;
    private static Thread? thread;

    internal static void Start(Dispatcher dispatcher,Func<string> situation,Action<string> note)
    {
        if(thread!=null)return;
        thread=new Thread(()=>
        {
            int written=0;
            using var answered=new ManualResetEventSlim();
            while(written<Limit&&!dispatcher.HasShutdownStarted)
            {
                Thread.Sleep(500);
                answered.Reset();var clock=Stopwatch.StartNew();string where="";
                dispatcher.BeginInvoke(DispatcherPriority.Input,new Action(()=>{try{where=situation();}catch{}answered.Set();}));
                while(!answered.Wait(1000))if(dispatcher.HasShutdownStarted)return;
                // Minutes mean the computer slept, not that the interface hung.
                if(!Counts(clock.ElapsedMilliseconds))continue;
                written++;note($"Interface paused for {clock.ElapsedMilliseconds} ms ({where}).");
            }
        }){IsBackground=true,Name="MayBi stall watch",Priority=ThreadPriority.BelowNormal};
        thread.Start();
    }
    internal static bool Counts(long milliseconds)=>milliseconds>=Threshold&&milliseconds<60_000;
}
