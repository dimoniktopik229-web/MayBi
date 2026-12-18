using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Threading;
using System.Windows.Threading;

namespace MayBi;

// "The island freezes when I point at it" cannot be seen from outside: when the interface thread stops
// answering for a moment, this writes one line to errors.log with the length of the pause.
internal static class StallWatch
{
    internal const int Threshold=400,Limit=30;
    private static Thread? thread;

    internal struct Interval
    {
        private int count;
        private long longest;
        private DispatcherPriority priority;
        private string? method;

        internal void Record(long ticks,DispatcherPriority level,DispatcherOperation? operation=null)
        {
            count++;
            if(ticks<=longest)return;
            longest=ticks;priority=level;method=Callback(operation);
        }
        internal readonly string Format(long milliseconds,string where)
        {
            string detail=count==0?"none":$"{Stopwatch.GetElapsedTime(0,longest).TotalMilliseconds:0.##} ms {priority}{method}";
            return $"Interface paused for {milliseconds} ms ({where}). {count} operations, longest {detail}.";
        }
    }

    // WPF has no public callback accessor. Inspect only a new longest operation, never its target or arguments.
    private static readonly FieldInfo? callback=typeof(DispatcherOperation).GetField("_method",BindingFlags.Instance|BindingFlags.NonPublic);
    private static string? Callback(DispatcherOperation? operation)
    {
        try
        {
            if(operation==null||callback?.GetValue(operation) is not Delegate action)return null;
            var method=action.Method;
            if(method.DeclaringType is not {} type || type.Assembly!=typeof(StallWatch).Assembly &&
                type.Assembly!=typeof(Dispatcher).Assembly && type.Assembly!=typeof(System.Windows.Media.Visual).Assembly &&
                type.Assembly!=typeof(System.Windows.FrameworkElement).Assembly)return null;
            return " "+type.Name+"."+method.Name;
        }
        catch{return null;}
    }

    internal static void Start(Dispatcher dispatcher,Func<string> situation,Action<string> note)
    {
        if(thread!=null)return;
        var starts=new Stack<long>();
        long since=0;
        Interval current=default;
        // A slow callback can already be running when the input probe is posted.
        void Started(object? sender,DispatcherHookEventArgs e)=>starts.Push(Stopwatch.GetTimestamp());
        void Completed(object? sender,DispatcherHookEventArgs e)
        {
            if(!starts.TryPop(out long start))return;
            long probe=Volatile.Read(ref since);
            if(probe!=0)current.Record(Stopwatch.GetTimestamp()-Math.Max(start,probe),e.Operation.Priority,e.Operation);
        }
        var hooks=dispatcher.Hooks;
        hooks.OperationStarted+=Started;hooks.OperationCompleted+=Completed;
        thread=new Thread(()=>
        {
            int written=0;
            using var answered=new ManualResetEventSlim();
            while(written<Limit&&!dispatcher.HasShutdownStarted)
            {
                Thread.Sleep(500);
                answered.Reset();long start=Stopwatch.GetTimestamp(),elapsed=0;string where="";Interval sample=default;
                Volatile.Write(ref since,start);
                dispatcher.BeginInvoke(DispatcherPriority.Input,new Action(()=>
                {
                    elapsed=(long)Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                    Volatile.Write(ref since,0);sample=current;current=default;
                    if(Counts(elapsed))
                    {
                        try{where=situation();}catch{}
                        if(written+1==Limit){hooks.OperationStarted-=Started;hooks.OperationCompleted-=Completed;}
                    }
                    answered.Set();
                }));
                while(!answered.Wait(1000))if(dispatcher.HasShutdownStarted)return;
                // Minutes mean the computer slept, not that the interface hung.
                if(!Counts(elapsed))continue;
                written++;note(sample.Format(elapsed,where));
            }
        }){IsBackground=true,Name="MayBi stall watch",Priority=ThreadPriority.BelowNormal};
        thread.Start();
    }
    internal static bool Counts(long milliseconds)=>milliseconds>=Threshold&&milliseconds<60_000;
}
