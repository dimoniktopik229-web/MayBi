using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace MayBi;

// Decides when the computer is too busy for a live wallpaper. A short spike changes nothing: the load
// has to stay high to pause, and clearly lower for longer to resume, so playback doesn't flicker.
internal sealed class WallpaperBusyPolicy
{
    internal static readonly TimeSpan PauseAfter=TimeSpan.FromSeconds(6),ResumeAfter=TimeSpan.FromSeconds(12);
    internal const double ResumeMargin=15;
    private DateTime? since;
    internal bool Busy {get;private set;}

    internal bool Update(double? load,int threshold,DateTime now)
    {
        if(threshold<=0){Reset();return false;}
        if(load is not {} value)return Busy;
        bool crossing=Busy?value<threshold-ResumeMargin:value>=threshold;
        if(!crossing)since=null;
        else if((since??=now) is var start&&now-start>=(Busy?ResumeAfter:PauseAfter)){Busy=!Busy;since=null;}
        return Busy;
    }
    internal void Reset(){Busy=false;since=null;}
}

// The higher of total CPU and busiest GPU use, measured off the UI thread at most every two seconds.
internal sealed class WallpaperLoadSampler
{
    [DllImport("kernel32.dll")] private static extern bool GetSystemTimes(out long idle,out long kernel,out long user);
    private long lastIdle,lastTotal,sampledAt=long.MinValue/2;
    private int sampling;
    private double latest=double.NaN;

    internal double? Read()
    {
        if(Environment.TickCount64-sampledAt>=2000&&Interlocked.Exchange(ref sampling,1)==0)
        {
            sampledAt=Environment.TickCount64;
            _=Task.Run(()=>
            {
                try{Volatile.Write(ref latest,Sample());}
                catch(Exception ex) when(ex is InvalidOperationException or COMException or UnauthorizedAccessException){}
                finally{Volatile.Write(ref sampling,0);}
            });
        }
        double value=Volatile.Read(ref latest);
        return double.IsNaN(value)?null:value;
    }

    private double Sample()
    {
        double cpu=double.NaN;
        if(GetSystemTimes(out long idle,out long kernel,out long user))
        {
            long total=kernel+user,delta=total-lastTotal;
            if(lastTotal!=0&&delta>0)cpu=Math.Clamp(100.0*(delta-(idle-lastIdle))/delta,0,100);
            lastIdle=idle;lastTotal=total;
        }
        var gpus=HardwareMonitor.Capture(HardwareReadDetail.Usage).Gpus.Where(g=>g.Utilization.HasValue).ToArray();
        double gpu=gpus.Length>0?gpus.Max(g=>g.Utilization!.Value):double.NaN;
        if(double.IsNaN(cpu))return gpu;
        return double.IsNaN(gpu)?cpu:Math.Max(cpu,gpu);
    }
}
