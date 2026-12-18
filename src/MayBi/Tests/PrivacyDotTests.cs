using System;
using System.Linq;
namespace MayBi;

internal static class PrivacyDotTests
{
    internal static void Run(Action<string,Action> test)
    {
        void Assert(bool ok){if(!ok)throw new Exception("Privacy indicator invariant");}
        test("ConsentStore packages, desktop paths, paired devices and opt out",()=>
        {
            DeviceUsage[] data=[new("Vendor.Meeting_ab12",100,0,true),new("Vendor.Meeting_ab12",105,0,false),
                new(@"NonPackaged\C:#Programs#MAYBI.exe",200,0,false),new("Old",30,31,true),new("Idle",0,0,true)];
            var active=PrivacyDotPolicy.Active(data,true);
            Assert(active.Length==2&&active.Contains(new DeviceUser("Meeting",true,true,data[0].Key))&&active.Contains(new DeviceUser("MayBi",false,true,data[2].Key)));
            Assert(PrivacyDotPolicy.Active(data,false).Single()==new DeviceUser("Meeting",true,false,data[0].Key));
            Assert(active.Single(x=>x.Name=="MayBi").Executable==@"C:\Programs\MAYBI.exe");
            Assert(active.Single(x=>x.Name=="Meeting").Executable==null);
            Assert(PrivacyDotPolicy.Active([],true).Length==0);
        });
        test("Camera is green and microphone orange",()=>
        {
            var green=PrivacyDotPolicy.ColorFor(true);var orange=PrivacyDotPolicy.ColorFor(false);
            Assert(green.G>green.R&&green.G>green.B&&orange.R>orange.G&&orange.G>orange.B);
        });
    }
}
