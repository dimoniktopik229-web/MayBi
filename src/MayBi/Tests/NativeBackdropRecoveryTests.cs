using System;

namespace MayBi;

internal static class NativeBackdropRecoveryTests
{
    internal static void Run(Action<string,Action> test)
    {
        static void Assert(bool value,string message){if(!value)throw new Exception(message);}
        test("Native Glass recovery uses six finite backoff delays and then stops",()=>
        {
            int[] expected={500,1000,2000,4000,8000,15000};
            for(int attempt=0;attempt<expected.Length;attempt++)Assert(NativeBackdropRecovery.Delay(attempt)==expected[attempt],"Unexpected native retry delay.");
            Assert(NativeBackdropRecovery.Delay(-1)==0&&NativeBackdropRecovery.Delay(6)==0&&NativeBackdropRecovery.Delay(int.MaxValue)==0,"Native retries do not have a finite stopping point.");
        });
        test("Native Glass policy preserves transparency HC remote energy Eco and opaque safety blocks",()=>
        {
            var allowed=new SettingsBackdrop.Conditions(true,false,true,false,false);
            bool Resolve(SettingsBackdrop.Conditions value)=>MayFinderGlass.NativeAllowed("Glass",true,false,value,true);
            Assert(Resolve(allowed),"Eligible Glass was blocked.");
            Assert(!Resolve(allowed with{Transparency=false}),"Transparency-off enabled native material.");
            Assert(!Resolve(allowed with{HighContrast=true}),"High contrast enabled native material.");
            Assert(!Resolve(allowed with{Remote=true}),"Remote session enabled native material.");
            Assert(!Resolve(allowed with{EnergySaver=true}),"Energy saver enabled native material.");
            Assert(!MayFinderGlass.NativeAllowed("Glass",true,true,allowed,true),"Eco/software policy enabled native material.");
            Assert(!MayFinderGlass.NativeAllowed("Glass",false,false,allowed,true),"Nonlayered foreground enabled this capsule host.");
            Assert(!MayFinderGlass.NativeAllowed("Glass",true,false,allowed,false),"Unsupported OS enabled this capsule host.");
            foreach(string style in new[]{"Dark","Light","invalid"})Assert(!MayFinderGlass.NativeAllowed(style,true,false,allowed,true),"Opaque style enabled native Glass.");
        });
    }
}
