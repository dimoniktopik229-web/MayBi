using System;
using System.Linq;
using System.Text.Json;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Threading;
using System.Threading.Tasks;

namespace MayBi;

internal static class MonitoringPerformanceTests
{
    internal static void Run(Action<string,Action> test)
    {
        static void Assert(bool value,string reason="Unexpected monitoring policy"){if(!value)throw new Exception(reason);}
        test("Monitoring capacity and transfer values share the selected display decimal separator",()=>
        {
            var ru=System.Globalization.CultureInfo.GetCultureInfo("ru-RU");
            var en=System.Globalization.CultureInfo.GetCultureInfo("en-US");
            Assert(MayFinderRateText.Capacity(9.2*1073741824,ru).StartsWith("9,2 ",StringComparison.Ordinal));
            Assert(MayFinderRateText.Format(1536,ru).StartsWith("1,5 ",StringComparison.Ordinal));
            Assert(MayFinderRateText.Capacity(9.2*1073741824,en).StartsWith("9.2 ",StringComparison.Ordinal));
            Assert(MayFinderRateText.Format(1536,en).StartsWith("1.5 ",StringComparison.Ordinal));
            Assert(MayFinderRateText.Format(.25,ru).StartsWith("<1 ",StringComparison.Ordinal)&&MayFinderRateText.Format(null,ru)=="—");
        });
        test("Monitoring intervals preserve legacy timing and normalize invalid preferences",()=>
        {
            var s=JsonSerializer.Deserialize<Settings>("{\"Width\":333}")!;s.Normalize();
            Assert(s.Width==333&&s.MonitoringIntervalSeconds==2&&MonitoringPolicy.Interval(s,MonitoringStream.Cpu)==2&&MonitoringPolicy.Interval(s,MonitoringStream.Gpu)==10&&!s.EcoMode&&s.InterfaceRenderMode=="Automatic");
            s.MonitoringIntervalSeconds=3;s.MonitoringCpuIntervalSeconds=-1;s.MonitoringRamIntervalSeconds=10;s.MonitoringGpuIntervalSeconds=0;s.InterfaceRenderMode="invalid";s.Normalize();
            Assert(s.MonitoringIntervalSeconds==2&&s.MonitoringCpuIntervalSeconds==0&&s.MonitoringRamIntervalSeconds==10&&MonitoringPolicy.Interval(s,MonitoringStream.Gpu)==2&&s.InterfaceRenderMode=="Automatic");
            var restored=JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(s))!;Assert(restored.MonitoringRamIntervalSeconds==10&&restored.MonitoringGpuIntervalSeconds==0);
        });
        test("Monitoring shared schedule calls only due streams with global and independent overrides",()=>
        {
            var s=new Settings{MonitoringCpuIntervalSeconds=1,MonitoringRamIntervalSeconds=5,MonitoringNetworkIntervalSeconds=2,MonitoringDiskIntervalSeconds=10};var schedule=new MonitoringSchedule();
            var calls=new int[5];
            for(int second=0;second<=10;second++)
            {
                var due=schedule.Due(s,MonitoringStream.All,second*1000L);
                for(int i=0;i<calls.Length;i++)if((due&(MonitoringStream)(1<<i))!=0)calls[i]++;
                Assert(schedule.Due(s,MonitoringStream.All,second*1000L)==MonitoringStream.None,"Two consumers duplicated a sample");
            }
            Assert(calls.SequenceEqual(new[]{11,3,2,6,2}),"Unexpected fake collector counts: "+string.Join(",",calls));
        });
        test("Monitoring visibility stops heavy providers and interval edits take effect without another timer",()=>
        {
            var s=new Settings();var schedule=new MonitoringSchedule();
            Assert(schedule.Due(s,MonitoringStream.Network,0)==MonitoringStream.Network);
            Assert(schedule.Due(s,MonitoringStream.None,10000)==MonitoringStream.None);
            Assert(schedule.Due(s,MonitoringStream.Gpu,10000)==MonitoringStream.Gpu);
            Assert(schedule.Due(s,MonitoringStream.Gpu,11000)==MonitoringStream.None);
            s.MonitoringGpuIntervalSeconds=1;Assert(schedule.Due(s,MonitoringStream.Gpu,11000)==MonitoringStream.Gpu);
            s.MonitoringIntervalSeconds=5;Assert(schedule.Due(s,MonitoringStream.Network,11000)==MonitoringStream.Network);
            Assert(schedule.Due(s,MonitoringStream.Network,12000)==MonitoringStream.None);
            s.MonitoringIntervalSeconds=1;Assert(schedule.Due(s,MonitoringStream.Network,12000)==MonitoringStream.Network);
        });
        test("Monitoring visibility resumes a newly demanded stream without duplicating continuously demanded samples",()=>
        {
            var settings=new Settings{MonitoringIntervalSeconds=5};var schedule=new MonitoringSchedule();
            Assert(schedule.Due(settings,MonitoringStream.Cpu|MonitoringStream.Ram,0)==(MonitoringStream.Cpu|MonitoringStream.Ram));
            schedule.ObserveDemand(MonitoringStream.Ram);
            Assert(schedule.Due(settings,MonitoringStream.Cpu|MonitoringStream.Ram,300)==MonitoringStream.Cpu);
            Assert(schedule.Due(settings,MonitoringStream.Cpu|MonitoringStream.Ram,300)==MonitoringStream.None);
            Assert(schedule.Due(settings,MonitoringStream.Cpu|MonitoringStream.Ram,5000)==MonitoringStream.Ram);
        });
        test("Monitoring views subscribe only to relevant streams and respect enabled Start tiles",()=>
        {
            var settings=new Settings{MayFinderCpuEnabled=false,MayFinderRamEnabled=true,MayFinderGpuEnabled=false,MayFinderNetworkEnabled=false,MayFinderDiskActivityEnabled=true};
            Assert(MayFinderWidgets.StreamsForView(settings,"start")== (MonitoringStream.Ram|MonitoringStream.Disk));
            Assert(MayFinderWidgets.StreamsForView(settings,"widget-network")==MonitoringStream.Network);
            Assert(MayFinderWidgets.StreamsForView(settings,"widget-disk-activity")==MonitoringStream.Disk);
            Assert(MayFinderWidgets.StreamsForView(settings,"widgets")==MonitoringStream.None);
        });
        test("Monitoring detail cards and rows survive sampling, changed topology and unavailable readings",()=>
        {
            var panel=new StackPanel();var view=new MayFinderWidgets.MetricDetailView(panel);
            void Sample(string usage,double? percent,string? process,string? workingSet)
            {
                view.Begin();var overview=view.Section();overview.Caption("RAM",13,true);overview.Caption(usage,26,true);
                if(percent.HasValue){overview.Meter(percent.Value);overview.Caption("Available memory",12);}overview.End();
                if(process!=null)
                {
                    var rows=view.Section();rows.Caption("Processes",13,true);rows.Pair(process,workingSet!);rows.Pair("Second process","10 MB");rows.End();
                }
                view.End();
            }
            Sample("8 GB",50,"First process","4 MB");
            var card=(Border)panel.Children[0];var body=(StackPanel)card.Child;var heading=body.Children[0];var reading=(TextBlock)body.Children[1];var meter=(ProgressBar)body.Children[2];var processCard=(Border)panel.Children[1];var processes=(StackPanel)processCard.Child;var row=(Grid)processes.Children[1];var title=(TextBlock)row.Children[0];var value=(TextBlock)row.Children[1];
            Sample("9 GB",56,"Renamed process","5 MB");
            Assert(ReferenceEquals(card,panel.Children[0])&&ReferenceEquals(heading,body.Children[0])&&ReferenceEquals(reading,body.Children[1])&&ReferenceEquals(meter,body.Children[2])&&ReferenceEquals(processCard,panel.Children[1])&&ReferenceEquals(row,processes.Children[1]),"An ordinary sample replaced existing visual elements");
            Assert(reading.Text=="9 GB"&&meter.Value==56&&title.Text=="Renamed process"&&value.Text=="5 MB","Retained readings did not update");
            Sample("Unavailable",null,null,null);
            Assert(ReferenceEquals(card,panel.Children[0])&&body.Children.Count==2&&panel.Children.Count==1&&reading.Text=="Unavailable","Unavailable data left stale rows or rebuilt the overview");
            Sample("8 GB",50,"Restored process","4 MB");
            Assert(ReferenceEquals(card,panel.Children[0])&&body.Children.Count==4&&panel.Children.Count==2&&((ProgressBar)body.Children[2]).Value==50,"Fresh readings could not restore missing rows");
            view.Begin();var overview=view.Section();overview.Caption("RAM",13,true);overview.Caption("8 GB",26,true);overview.End();var reduced=view.Section();reduced.Caption("Processes",13,true);reduced.Caption("No process data",12);reduced.End();view.End();
            var reducedBody=(StackPanel)((Border)panel.Children[1]).Child;
            Assert(reducedBody.Children.Count==2&&reducedBody.Children[1] is TextBlock empty&&empty.Text=="No process data","A changed row shape left stale process details");
        });
        test("Monitoring game pause never closes a busy provider and drops results across rapid resume",()=>
        {
            using var started=new ManualResetEventSlim();using var finish=new ManualResetEventSlim();bool providerBusy=false;int releases=0;
            var gate=new MonitoringWorkGate(()=>{Assert(!providerBusy,"Pause tried to tear down the provider while its worker still held it");releases++;});
            Assert(gate.TryBegin(out int oldLease));
            var worker=Task.Run(()=>{providerBusy=true;started.Set();finish.Wait();providerBusy=false;});
            try
            {
                Assert(started.Wait(TimeSpan.FromSeconds(2)),"Synthetic provider did not start");
                gate.SetPaused(true);Assert(gate.Paused&&releases==0&&!gate.TryBegin(out _)&&!gate.CanPublish(oldLease),"Pause waited for or admitted a provider sample");
                gate.SetPaused(false);Assert(!gate.CanPublish(oldLease)&&!gate.TryBegin(out _)&&releases==0,"Rapid resume reused the pre-pause worker");
                finish.Set();worker.GetAwaiter().GetResult();gate.Complete();
                Assert(releases==1&&gate.TryBegin(out int freshLease)&&gate.CanPublish(freshLease),"Resumed worker did not get fresh provider state");
                gate.Complete();Assert(releases==1,"An ordinary completion repeatedly disposed its provider");
            }
            finally{finish.Set();worker.GetAwaiter().GetResult();}
        });
        test("Monitoring demand release defers closing a busy disk collector without invalidating other streams",()=>
        {
            int releases=0;var gate=new MonitoringWorkGate(()=>releases++);
            Assert(gate.TryBegin(out int lease));gate.RequestRelease();gate.RequestRelease();
            Assert(releases==0&&gate.CanPublish(lease));
            gate.Complete();Assert(releases==1&&!gate.Busy);
            gate.RequestRelease();Assert(releases==2);
        });
        test("Monitoring cache preserves network baselines across CPU ticks and CPU baselines across RAM ticks",()=>
        {
            var cache=new MonitoringSampleCache();
            var first=new MonitorSnapshot(1000,100,200,5,10,TimeSpan.Zero,null,null,false,[],[new("C:",4,10)],[],[]);
            cache.ApplySnapshot(MonitoringStream.Cpu|MonitoringStream.Ram|MonitoringStream.Disk,first);
            cache.ApplyNetwork(MonitoringStream.Network,[new("a","Ethernet",2000,1000)],["a"],1000,1000);
            var ram=first with{Timestamp=1500,Idle=999,CpuTotal=999,Available=4,Drives=[]};
            cache.ApplySnapshot(MonitoringStream.Ram,ram);
            Assert(cache.Snapshot!.Idle==100&&cache.Previous==null&&cache.Snapshot.Drives.Count==1);
            for(int second=2;second<=5;second++)
            {
                var cpu=first with{Timestamp=second*1000,Idle=100+40L*(second-1),CpuTotal=200L*second,Available=null,Total=null,Drives=[]};
                cache.ApplySnapshot(MonitoringStream.Cpu,cpu);
                cache.ApplyNetwork(MonitoringStream.Cpu,[],[],second*1000,1000);
                Assert(cache.NetworkTimestamp==1000&&cache.PriorNetworks["a"].Sent==1000&&cache.Snapshot!.Available==4&&SystemMonitor.Cpu(cache.Snapshot,cache.Previous)==80);
            }
            cache.ApplyNetwork(MonitoringStream.Network,[new("a","Ethernet",7000,3500)],["a"],6000,1000);
            Assert(cache.NetworkRates==(500d,1000d)&&cache.AdapterRates["a"]==(500d,1000d)&&cache.Sent==2500&&cache.Received==5000);
            var prior=cache.Previous;cache.ApplySnapshot(MonitoringStream.Ram,ram with{Available=3});
            cache.ApplyNetwork(MonitoringStream.Ram,[],[],7000,1000);
            Assert(ReferenceEquals(cache.Previous,prior)&&cache.Snapshot!.Available==3&&cache.Snapshot.CpuTotal==1000&&cache.NetworkTimestamp==6000&&cache.NetworkRates==(500d,1000d)&&cache.AdapterRates["a"]==(500d,1000d));
        });
        test("Monitoring detail polls clear failed process data and restarted observations cannot reuse stale baselines",()=>
        {
            var cache=new MonitoringSampleCache();
            var first=new MonitorSnapshot(1000,100,200,5,10,TimeSpan.Zero,null,null,false,[],[],[new("Fixture",1,4)],[]);
            cache.ApplySnapshot(MonitoringStream.Ram|MonitoringStream.Cpu,first,true);
            Assert(cache.Snapshot!.Processes.Count==1);
            cache.ApplySnapshot(MonitoringStream.Ram,first with{Processes=[]});
            Assert(cache.Snapshot!.Processes.Count==1,"Lightweight observation does not enumerate processes");
            cache.ApplySnapshot(MonitoringStream.Ram,first with{Processes=[]},true);
            Assert(cache.Snapshot!.Processes.Count==0,"A fresh empty detail observation must remove stale process rows");
            cache.ApplySnapshot(MonitoringStream.Cpu,first with{Idle=150,CpuTotal=400});
            Assert(SystemMonitor.Cpu(cache.Snapshot!,cache.Previous)==75);
            cache.ResetCpuObservation();cache.ApplySnapshot(MonitoringStream.Cpu,first with{Idle=180,CpuTotal=500});
            Assert(SystemMonitor.Cpu(cache.Snapshot!,cache.Previous)==null);
            cache.ApplyNetwork(MonitoringStream.Network,[new("a","Synthetic",20,10)],["a"],1000,1000);
            cache.ApplyNetwork(MonitoringStream.Network,[new("a","Synthetic",40,20)],["a"],2000,1000);
            cache.ResetNetworkObservation();Assert(cache.Sent==10&&cache.Received==20&&cache.NetworkRates==(null,null));
            cache.ApplyNetwork(MonitoringStream.Network,[new("a","Synthetic",80,40)],["a"],3000,1000);
            Assert(cache.NetworkRates==(null,null)&&cache.Sent==10&&cache.Received==20);
        });
        test("Monitoring rates use measured elapsed time after delayed polls",()=>
        {
            Assert(SystemMonitor.Rate(6000,1000,5)==1000&&SystemMonitor.Rate(6000,1000,10)==500&&SystemMonitor.Rate(1,1000,5)==null);
            var before=new MonitorSnapshot(1,100,200,null,null,TimeSpan.Zero,null,null,false,[],[],[],[]);
            var after=before with{Timestamp=10000,Idle=400,CpuTotal=1200};Assert(SystemMonitor.Cpu(after,before)==70);
        });
        test("Economy mode changes actual motion and native blur policy without changing saved appearance",()=>
        {
            var s=new Settings{SettingsMaterial="Native Acrylic",GlassStyle=true,EcoMode=true};
            try{Motion.Configure(s);Assert(!Motion.Enabled&&Motion.SimplifyEffects&&SettingsBackdrop.Requested(s)=="Solid"&&s.SettingsMaterial=="Native Acrylic"&&s.GlassStyle);}
            finally{Motion.Configure(new Settings());}
            Assert(!MonitoringPolicy.EffectsReduced(false,false)&&MonitoringPolicy.EffectsReduced(false,true)&&MonitoringPolicy.EffectsReduced(true,false));
            Assert(MonitoringPolicy.RenderModeFor("SoftwareOnly")==RenderMode.SoftwareOnly&&MonitoringPolicy.RenderModeFor("Automatic")==RenderMode.Default);
        });
    }
}
