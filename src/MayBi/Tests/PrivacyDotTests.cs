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
        test("Devices are read only while the island is on screen",()=>
        {
            Assert(PrivacyDotPolicy.Watched(true,false,false,false));
            Assert(!PrivacyDotPolicy.Watched(false,false,false,false)&&!PrivacyDotPolicy.Watched(true,true,false,false));
            Assert(!PrivacyDotPolicy.Watched(true,false,true,false)&&!PrivacyDotPolicy.Watched(true,false,false,true));
        });
        test("An open record of a crashed app does not keep the dot on",()=>
        {
            long second=TimeSpan.TicksPerSecond,boot=1000*second,start=2000*second;
            DeviceUsage[] data=[new(@"C:#Programs#Call.exe",start,0,true),new(@"C:#Programs#Gone.exe",start,0,false)];
            Assert(PrivacyDotPolicy.Active(data,true,x=>x.Key.Contains("Call")).Single().Name=="Call");
            Assert(PrivacyDotPolicy.Alive(start,boot,[1500*second]));
            Assert(!PrivacyDotPolicy.Alive(start,boot,[]));
            Assert(!PrivacyDotPolicy.Alive(start,boot,[2100*second]));
            Assert(!PrivacyDotPolicy.Alive(900*second,boot,[950*second]));
            Assert(PrivacyDotPolicy.Alive(start,boot,[null]));
            Assert(PrivacyDotPolicy.Alive(start,boot,null));
        });
        test("Dots stay inside the island in every state and off the page content",()=>
        {
            foreach(bool notch in new[]{true,false})
            {
                var closed=PrivacyDotPolicy.Place(800,300,40,notch,false,2);double body=250+300-(notch?16:0);
                Assert(closed.X>250&&closed.X+10<body&&closed.X>=body-20&&closed.Y==10&&PrivacyDotPolicy.Place(800,300,40,notch,false,1).Y==15);
                var open=PrivacyDotPolicy.Place(800,700,40,notch,true,2);
                Assert(open.X+10<50+700-(notch?18:0)&&open.X>=50+700-36&&open.Y==15);
            }
        });
        test("The running test process counts as live and a missing one does not",()=>
        {
            long now=DateTime.UtcNow.ToFileTimeUtc();string own=Environment.ProcessPath!.Replace('\\','#');
            Assert(DeviceProcesses.Alive(new(own,now,0,true)));
            Assert(!DeviceProcesses.Alive(new(@"C:#Missing#maybi-no-such-app.exe",now,0,true)));
            Assert(!DeviceProcesses.Alive(new("MayBi.NoSuchPackage_1234567890abc",now,0,true)));
        });
        test("Camera is green and microphone red",()=>
        {
            var green=PrivacyDotPolicy.ColorFor(true);var red=PrivacyDotPolicy.ColorFor(false);
            Assert(green.G>green.R&&green.G>green.B&&red.R>200&&red.G<100&&red.B<100);
        });
    }
}
