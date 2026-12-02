using System;
using System.IO;

namespace MayBi;

internal static class CaptureSpaceTests
{
    internal static void Run(Action<string,Action> test)
    {
        const long mib=RecordingSpaceTracker.Mebibyte;
        static void Assert(bool condition){if(!condition)throw new InvalidOperationException("Recording space invariant failed.");}
        test("Recording space waits for measured file growth and subtracts the save reserve",()=>
        {
            var tracker=new RecordingSpaceTracker();
            Assert(tracker.Observe(new(0,1200*mib,0),false,512,2).SecondsBeforeReserve==null);
            Assert(tracker.Observe(new(3,1200*mib,6*mib),false,512,2).SecondsBeforeReserve==null);
            var estimate=tracker.Observe(new(6,1200*mib,12*mib),false,512,2);
            Assert(estimate.SecondsBeforeReserve==344&&!estimate.Warn);
            var warning=tracker.Observe(new(9,600*mib,18*mib),false,512,2);
            Assert(warning.SecondsBeforeReserve==44&&warning.Warn);
        });
        test("Recording space treats paused, buffered and unavailable readings honestly",()=>
        {
            var tracker=new RecordingSpaceTracker();
            tracker.Observe(new(0,10_000*mib,0),false,512,2);
            tracker.Observe(new(3,10_000*mib,6*mib),false,512,2);
            tracker.Observe(new(6,10_000*mib,12*mib),false,512,2);
            var paused=tracker.Observe(new(6,9000*mib,12*mib),true,512,2);
            Assert(paused.FreeBytes==9000*mib&&paused.SecondsBeforeReserve==null&&!paused.Warn);
            var stale=tracker.Observe(new(14,9000*mib,12*mib),false,512,2);
            Assert(stale.SecondsBeforeReserve==null&&!stale.Warn);
            var low=tracker.Observe(new(15,180*mib,null),false,512,2);
            Assert(low.FreeBytes==180*mib&&low.SecondsBeforeReserve==null&&low.Warn);
            Assert(tracker.Observe(new(18,null,null),false,512,2)==default);
        });
        test("Recording space probes the destination of a shared synthetic recording file",()=>
        {
            string path=Path.Combine(Path.GetTempPath(),"MayBi-space-fixture-"+Guid.NewGuid().ToString("N")+".mp4");
            try
            {
                using var output=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.Read);
                output.Write(new byte[4096]);output.Flush();
                var sample=RecordingSpaceProbe.Read(path,()=>9);
                Assert(sample.ActiveSeconds==9&&sample.BytesWritten==4096&&sample.FreeBytes is >=0);
            }
            finally{if(File.Exists(path))File.Delete(path);}
        });
    }
}
