using System;

namespace MayBi;

internal static class DiskActivityTests
{
    internal static void Run(Action<string,bool> test)
    {
        MayFinderSafeRemovalTests.Run(test);
        MonitoringRailLayoutTests.Run(test);
        test("Disk activity icon fill stays proportional without an artificial minimum or a numeric pin caption",MayFinderEdgePolicy.FillHeight(0)==0&&Math.Abs(MayFinderEdgePolicy.FillHeight(.075)-.027)<.000001&&Math.Abs(MayFinderEdgePolicy.FillHeight(67)-24.12)<.000001&&MayFinderEdgePolicy.FillHeight(100)==36&&MayFinderEdgePolicy.FillHeight(null)==0&&MayFinderEdgePolicy.FillHeight(101)==0);
        test("Disk activity valid PDH idle clock rounding is capped without accepting unavailable or corrupt counters",
            MayFinderDiskActivity.CounterValue(0,0,100.00126024007076,true)==100&&MayFinderDiskActivity.CounterValue(0,1,100,true)==100&&
            MayFinderDiskActivity.CounterValue(0xC0000BC6,0,0,true)==null&&MayFinderDiskActivity.CounterValue(0,0xC0000BBA,0,true)==null&&
            MayFinderDiskActivity.CounterValue(0,2,100.001,true)==null&&MayFinderDiskActivity.CounterValue(0,0,101,true)==null&&
            MayFinderDiskActivity.CounterValue(0,0,double.NaN,true)==null&&MayFinderDiskActivity.CounterValue(0,0,-1,true)==null);
        test("Disk activity large byte rates remain uncapped and measured zero remains distinct from no data",
            MayFinderDiskActivity.CounterValue(0,0,8000000,false)==8000000&&MayFinderDiskActivity.CounterValue(0,0,0,false)==0&&
            MayFinderDiskActivity.CounterValue(1,0,0,false)==null&&DiskActivityText.Percent(0)=="0%"&&DiskActivityText.Percent(null)=="—"&&
            DiskActivityText.Percent(.075).StartsWith("<",StringComparison.Ordinal)&&DiskActivityText.Percent(32)=="32%");
        var warmup=new DiskActivityWarmup();var schedule=new MonitoringSchedule();var settings=new Settings{MonitoringDiskIntervalSeconds=10};
        schedule.Due(settings,MonitoringStream.Disk,0);
        MonitoringStream Poll(bool wanted,long now)
        {
            if(warmup.Update(wanted,now))schedule.Request(MonitoringStream.Disk);
            var due=schedule.Due(settings,wanted?MonitoringStream.Disk:MonitoringStream.None,now);
            if((due&MonitoringStream.Disk)!=0)warmup.Sampled(now);return due;
        }
        test("Disk activity demand primes promptly despite an existing ten second capacity interval",Poll(true,500)==MonitoringStream.Disk&&warmup.Warming&&Poll(true,1000)==MonitoringStream.None&&Poll(true,1500)==MonitoringStream.Disk&&!warmup.Warming);
        test("Disk activity priming resumes the configured interval and never creates an extra poller",Poll(true,2500)==MonitoringStream.None&&Poll(true,11499)==MonitoringStream.None&&Poll(true,11500)==MonitoringStream.Disk);
        test("Disk activity hidden demand suspends priming and a later visible demand starts a fresh baseline",Poll(false,12000)==MonitoringStream.None&&!warmup.Warming&&Poll(true,12100)==MonitoringStream.Disk&&warmup.Warming);
    }
}
