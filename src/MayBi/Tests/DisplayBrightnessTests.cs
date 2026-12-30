using System;
using System.Linq;
using System.Threading;

namespace MayBi;

internal static class DisplayBrightnessTests
{
    internal static void Run(Action<string,Action> test)
    {
        test("Display brightness converts and clamps a nonzero monitor range",()=>
        {
            Assert(DisplayBrightness.ToPercent(20,70,220)==25&&DisplayBrightness.FromPercent(20,25,220)==70);
            Assert(DisplayBrightness.ToPercent(20,19,220)==0&&DisplayBrightness.ToPercent(20,221,220)==100);
            Assert(DisplayBrightness.FromPercent(20,int.MinValue,220)==20&&DisplayBrightness.FromPercent(20,int.MaxValue,220)==220);
            Assert(DisplayBrightness.ToPercent(20,20,20)==0&&DisplayBrightness.FromPercent(20,50,20)==20);
            Assert(DisplayBrightness.ToPercent(20,20,10)==0&&DisplayBrightness.FromPercent(20,50,10)==20);
        });
        test("Display brightness converts the full unsigned monitor range without overflow",()=>
        {
            Assert(DisplayBrightness.FromPercent(0,100,uint.MaxValue)==uint.MaxValue);
            Assert(DisplayBrightness.FromPercent(0,50,uint.MaxValue)==2147483648u);
            Assert(DisplayBrightness.ToPercent(0,2147483648u,uint.MaxValue)==50);
        });
        test("A brightness read that began before a change never brings the old level back",()=>
        {
            var screen=new Screen{Level=30};using var held=new ManualResetEventSlim();screen.Hold=held;
            var shown=new BrightnessLevel(screen.Read,screen.Write,TimeSpan.Zero);
            Assert(shown.Value()=="");Until(()=>screen.Reads==1);
            foreach(int percent in new[]{40,80,65})shown.Set(percent);
            Until(()=>screen.Written.LastOrDefault()==65);
            held.Set();Until(()=>screen.Finished>=2);Thread.Sleep(50);
            Assert(shown.Value()=="65" && screen.Level==65);
        });
        test("Brightness keeps the chosen level while a monitor is still on its way and tells when it is gone",()=>
        {
            var screen=new Screen{Level=30};var shown=new BrightnessLevel(screen.Read,screen.Write,TimeSpan.Zero);
            shown.Value();Until(()=>shown.Value()=="30");
            screen.Lags=true;shown.Set(80);Until(()=>screen.Finished==2);Thread.Sleep(50);Assert(shown.Value()=="80");
            screen.Lags=false;screen.Rounds=1;shown.Set(50);Until(()=>shown.Value()=="51");
            screen.Gone=true;shown.Set(20);Until(()=>shown.Value()==DisplayBrightness.Unsupported);
            screen.Gone=false;screen.Rounds=0;shown.Set(60);Until(()=>shown.Value()=="60");
        });
    }

    private sealed class Screen
    {
        internal int Level,Reads,Finished,Rounds;internal bool Lags,Gone;internal ManualResetEventSlim? Hold;
        internal readonly System.Collections.Concurrent.ConcurrentQueue<int> Written=new();
        internal int? Read()
        {
            int now=Level;
            if(Interlocked.Increment(ref Reads)==1)Hold?.Wait(TimeSpan.FromSeconds(10));
            Interlocked.Increment(ref Finished);
            return Gone?throw new InvalidOperationException("Synthetic monitor failure"):now;
        }
        internal void Write(int percent){Written.Enqueue(percent);if(!Lags)Level=percent+Rounds;}
    }
    private static void Until(Func<bool> done){for(int i=0;i<500;i++){if(done())return;Thread.Sleep(10);}Assert(false);}
    private static void Assert(bool condition)
    {
        if(!condition)throw new InvalidOperationException("Unexpected display brightness conversion.");
    }
}
