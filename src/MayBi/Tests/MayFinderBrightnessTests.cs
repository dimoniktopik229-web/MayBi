using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace MayBi;
internal static class MayFinderBrightnessTests
{
    internal static void Run(Action<string,bool> test)
    {
        test("Brightness maps a hardware-specific range without assuming 0..100",BrightnessRange.Percent(20,70,220)==25 && BrightnessRange.Value(25,20,220)==70);
        test("Brightness refuses invalid zero or out-of-range hardware values",BrightnessRange.Percent(0,0,0)==null && BrightnessRange.Percent(20,19,100)==null && BrightnessRange.Percent(20,101,100)==null);
        test("Brightness clamps finite user levels to hardware limits",BrightnessRange.Value(-100,20,220)==20 && BrightnessRange.Value(200,20,220)==220);
        test("Brightness matches only the selected monitor's exact WMI instance",BrightnessRange.MonitorKey("MONITOR\\ABC123\\unique")==BrightnessRange.MonitorKey("DISPLAY\\abc123\\unique_0",true) && BrightnessRange.MonitorKey("MONITOR\\ABC123\\other")!=BrightnessRange.MonitorKey("DISPLAY\\abc123\\unique_0",true) && BrightnessRange.MonitorKey("MONITOR\\ABC123\\unique_1")!=BrightnessRange.MonitorKey("MONITOR\\ABC123\\unique_0"));
        var diagnostics=new MayFinderSystem(true);var fixture=diagnostics.ReadBrightness().GetAwaiter().GetResult();
        test("Brightness isolated diagnostics never discover displays or write hardware",fixture.Supported && fixture.Value==65 && !diagnostics.SetBrightness(90).GetAwaiter().GetResult() && diagnostics.NativeWriteCount==0);
        long time=1000;
        var queue=new BrightnessWriteQueue(()=>Interlocked.Read(ref time),milliseconds=>{Interlocked.Add(ref time,milliseconds);return Task.CompletedTask;});var writes=new ConcurrentQueue<(string Display,double Value,long At)>();
        using var entered=new ManualResetEventSlim();using var release=new ManualResetEventSlim();
        bool Write(string display,double value){writes.Enqueue((display,value,Interlocked.Read(ref time)));if(value==1){entered.Set();release.Wait(1000);}return true;}
        var first=queue.Enqueue("A",1,Write);bool started=entered.Wait(1000);
        var middle=queue.Enqueue("A",20,Write);var last=queue.Enqueue("A",83,Write);var other=queue.Enqueue("B",47,Write);release.Set();
        bool finished=Task.WaitAll([first,middle,last,other],3000);var captured=writes.ToArray();
        test("Brightness coalesces slider gestures to their latest target value",started && finished && captured.Count(w=>w.Display=="A")==2 && captured.Any(w=>w.Display=="A" && w.Value==83) && !captured.Any(w=>w.Value==20) && first.Result && middle.Result && last.Result);
        test("Brightness serializes distinct displays without changing their target",finished && captured.Single(w=>w.Display=="B").Value==47 && captured.Zip(captured.Skip(1)).All(pair=>pair.Second.At-pair.First.At>=100));
        long earlyTime=1000;int earlyWakes=0;var earlyWrites=new ConcurrentQueue<long>();
        var early=new BrightnessWriteQueue(()=>Interlocked.Read(ref earlyTime),milliseconds=>{Interlocked.Increment(ref earlyWakes);Interlocked.Add(ref earlyTime,Math.Min(40,milliseconds));return Task.CompletedTask;});
        bool EarlyWrite(string _,double __){earlyWrites.Enqueue(Interlocked.Read(ref earlyTime));return true;}
        var earlyA=early.Enqueue("A",10,EarlyWrite);var earlyB=early.Enqueue("B",20,EarlyWrite);
        bool earlyFinished=Task.WaitAll([earlyA,earlyB],3000);var earlyCaptured=earlyWrites.ToArray();
        test("Brightness waits until the true deadline after repeated early timer wakeups",earlyFinished && earlyCaptured.Length==2 && earlyCaptured[1]-earlyCaptured[0]>=100 && earlyWakes>=3);
        var failed=new BrightnessWriteQueue();
        bool rejected=!failed.Enqueue("A",50,(_,_)=>throw new InvalidOperationException()).GetAwaiter().GetResult();
        test("Brightness write failure is reported and does not poison future gestures",rejected && failed.Enqueue("A",60,(_,_)=>true).GetAwaiter().GetResult());
    }
}
