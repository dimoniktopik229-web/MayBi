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
        test("An open record of a crashed app does not keep the dot on, and doubt never hides a device",()=>
        {
            long second=TimeSpan.TicksPerSecond,boot=1000*second,start=2000*second;
            DeviceUsage[] data=[new(@"C:#Programs#Call.exe",start,0,true),new(@"C:#Programs#Gone.exe",start,0,false),new(@"C:#Programs#Done.exe",start,start+1,true)];
            var asked=new System.Collections.Generic.List<string>();
            Assert(PrivacyDotPolicy.Active(data,true,x=>{asked.Add(x.Key);return x.Key.Contains("Call");}).Single().Name=="Call");
            Assert(asked.Count==2);
            Assert(PrivacyDotPolicy.Alive(start,boot,[1500*second])&&PrivacyDotPolicy.Alive(start,boot,[2100*second,1500*second]));
            Assert(!PrivacyDotPolicy.Alive(start,boot,[])&&!PrivacyDotPolicy.Alive(start,boot,[2100*second]));
            Assert(PrivacyDotPolicy.Alive(start,boot,null)&&PrivacyDotPolicy.Alive(start,boot,[2100*second,null]));
            Assert(!PrivacyDotPolicy.Alive(900*second,boot,null)&&PrivacyDotPolicy.Alive(970*second,boot,null));
        });
        test("The running program counts as live, a closed one does not, and unknown ones do",()=>
        {
            string idle=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"maybi-idle-"+Guid.NewGuid().ToString("N")+".exe");System.IO.File.WriteAllText(idle,"");
            try
            {
                long now=DateTime.UtcNow.ToFileTimeUtc();DeviceUsage Record(string path)=>new(path.Replace('\\','#'),now,0,true);
                Assert(DeviceProcesses.Alive(Record(Environment.ProcessPath!)));
                Assert(!DeviceProcesses.Alive(Record(idle)));
                Assert(DeviceProcesses.Alive(Record(idle+".moved.exe"))&&DeviceProcesses.Alive(Record("Vendor.Meeting_1234567890abc"))&&DeviceProcesses.Alive(Record(@"\\Device\Unknown")));
            }
            finally{System.IO.File.Delete(idle);}
        });
        test("A change in the registry is told at once, also deeper down and more than once",()=>
        {
            string path=@"Software\MayBi\SelfTest-"+Guid.NewGuid().ToString("N");
            try
            {
                using var key=Microsoft.Win32.Registry.CurrentUser.CreateSubKey(path+@"\webcam\App");
                using var told=new System.Threading.AutoResetEvent(false);
                using var signal=new RegistrySignal(path,()=>told.Set());
                Assert(signal.Working);
                key.SetValue("LastUsedTimeStop",0L);Assert(told.WaitOne(3000));
                // Several notices may come for one change, so the second change waits until they are over.
                while(told.WaitOne(200)){}
                key.SetValue("LastUsedTimeStop",5L);Assert(told.WaitOne(3000));
            }
            finally{Microsoft.Win32.Registry.CurrentUser.DeleteSubKeyTree(path,throwOnMissingSubKey:false);}
            using var missing=new RegistrySignal(path,()=>{});Assert(!missing.Working);
        });
        test("Camera is green and microphone orange",()=>
        {
            var green=PrivacyDotPolicy.ColorFor(true);var orange=PrivacyDotPolicy.ColorFor(false);
            Assert(green.G>green.R&&green.G>green.B&&orange.R>orange.G&&orange.G>orange.B);
        });
    }
}
