using System;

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
    }

    private static void Assert(bool condition)
    {
        if(!condition)throw new InvalidOperationException("Unexpected display brightness conversion.");
    }
}
