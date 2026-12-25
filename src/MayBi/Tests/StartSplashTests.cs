using System;

namespace MayBi;

internal static class StartSplashTests
{
    internal static void Run(Action<string,Action> test)
    {
        static void Assert(bool value,string reason){if(!value)throw new Exception(reason);}
        test("Start card: only when the person opened MayBi, not together with Windows or after an update",()=>
        {
            Assert(StartSplash.Wanted([])&&StartSplash.Wanted(["--settings"]),"It is not shown after opening MayBi by hand.");
            Assert(!StartSplash.Wanted(["--background"])&&!StartSplash.Wanted(["--background","--update-started","token"])&&!StartSplash.Wanted(["--isolated-diagnostics","--diagnostics","folder"]),"A quiet start shows it.");
        });
        test("Start card: the glass stays clear over a calm picture and thickens where the name would be lost",()=>
        {
            Assert(StartSplashPicture.Veil(.22,.4,false)==.22&&StartSplashPicture.Veil(.22,.7,true)==.22,"The lens is covered over an ordinary picture.");
            Assert(StartSplashPicture.Veil(.22,1,false)>=.6&&StartSplashPicture.Veil(.22,0,true)>=.6,"The name is lost over a page of the same colour.");
            Assert(StartSplashPicture.Veil(.6,1,false)<=.8,"The glass turns into a plate.");
        });
        test("Start card: the line waits for MayBi, ends full, and the card always goes away",()=>
        {
            var clock=new StartSplashClock();for(int i=0;i<300;i++)clock.Advance(1/60d,false);
            Assert(clock.Time==StartSplashClock.Hold&&Math.Abs(StartSplashPicture.Part(clock.Time)-.45)<.001&&!clock.Done,"The line does not wait.");
            double before=clock.Time;clock.Advance(1/60d,true);Assert(clock.Time>before&&clock.Time-before<.02,"The line jumps when MayBi is ready.");
            for(int i=0;i<120;i++)clock.Advance(1/60d,true);Assert(clock.Done&&StartSplashPicture.Part(clock.Time)==1,"The card stays after the start.");
            var slow=new StartSplashClock();slow.Advance(4,true);Assert(slow.Time<=StartSplashClock.Start+.05,"One slow frame skips the picture.");
            var stuck=new StartSplashClock();for(int i=0;i<60*40;i++)stuck.Advance(1/60d,false);Assert(stuck.Done,"A start that never ends keeps the card for ever.");
            var window=new StartSplashClock();for(int i=0;i<60;i++)window.Advance(1/60d,false);window.Advance(1/60d,true,true);Assert(window.Time>=StartSplashClock.Leave&&!window.Done,"The card stays over a window that has just opened.");
        });
    }
}
