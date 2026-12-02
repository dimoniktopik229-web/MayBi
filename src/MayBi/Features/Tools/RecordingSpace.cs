using System;
using System.IO;
using System.Runtime.InteropServices;

namespace MayBi;

internal readonly record struct RecordingSpaceSample(double ActiveSeconds,long? FreeBytes,long? BytesWritten);
internal readonly record struct RecordingSpaceStatus(long? FreeBytes,double? SecondsBeforeReserve,bool Warn)
{
    internal string Caption=>FreeBytes is {} free?Localization.Format("Free recording space: {0}",FormatBytes(free)):Localization.Text("Recording disk space unavailable");
    internal string CompactCaption=>FreeBytes is {} free?Localization.Format("{0} free",FormatBytes(free)):Localization.Text("Recording");
    internal string Detail=>SecondsBeforeReserve is {} seconds?Caption+" · "+Localization.Format("About {0} before reserve",Countdown.FormatSeconds(seconds)):Caption;
    private static string FormatBytes(long bytes)=>bytes>=1024*RecordingSpaceTracker.Mebibyte?
        Localization.Format("{0:0.0} GiB",bytes/(1024d*RecordingSpaceTracker.Mebibyte)):
        Localization.Format("{0:0} MiB",bytes/(double)RecordingSpaceTracker.Mebibyte);
}

internal sealed class RecordingSpaceTracker
{
    internal const long Mebibyte=1024L*1024;
    private long? previousBytes;
    private double previousTime,lastGrowth,bytesPerSecond;
    private int growthSamples;

    internal RecordingSpaceStatus Observe(RecordingSpaceSample sample,bool paused,int reserveMb,int warningMinutes)
    {
        if(!paused)ObserveGrowth(sample);
        if(sample.FreeBytes is not {} free||free<0)return default;
        long reserve=Math.Clamp(reserveMb,128,4096)*Mebibyte;
        double? estimate=null;
        if(!paused&&growthSamples>=2&&bytesPerSecond>0)
        {
            double seconds=Math.Max(0,free-reserve)/bytesPerSecond;
            if(double.IsFinite(seconds)&&seconds<TimeSpan.MaxValue.TotalSeconds/2)estimate=Math.Floor(seconds);
        }
        return new(free,estimate,free<=reserve||estimate<=Math.Clamp(warningMinutes,1,15)*60);
    }

    private void ObserveGrowth(RecordingSpaceSample sample)
    {
        double now=sample.ActiveSeconds;
        if(sample.BytesWritten is not {} bytes||bytes<0||!double.IsFinite(now)||now<0)
        {previousBytes=null;growthSamples=0;bytesPerSecond=0;return;}
        if(previousBytes is not {} before||bytes<before||now<previousTime)
        {previousBytes=bytes;previousTime=lastGrowth=now;growthSamples=0;bytesPerSecond=0;return;}
        if(bytes>before&&now-previousTime>=1)
        {
            double current=(bytes-before)/(now-previousTime);
            bytesPerSecond=growthSamples==0?current:bytesPerSecond*.65+current*.35;
            growthSamples=Math.Min(2,growthSamples+1);
            previousBytes=bytes;previousTime=lastGrowth=now;
        }
        else if(now-lastGrowth>=6)
        {
            // A muxer can buffer video or hold an unchanged file for a while.
            previousBytes=bytes;previousTime=now;growthSamples=0;bytesPerSecond=0;
        }
    }
}

internal static class RecordingSpaceProbe
{
    internal static RecordingSpaceSample Read(string outputPath,Func<double> activeSeconds)
    {
        long? free=null,bytes=null;
        try
        {
            // Read the destination directory, not the drive letter. A junction,
            // mount point or selected share can lead to another volume or quota.
            string? folder=Path.GetDirectoryName(outputPath);
            if(!string.IsNullOrEmpty(folder))
            {
                if(folder.StartsWith(@"\\",StringComparison.Ordinal)&&!Path.EndsInDirectorySeparator(folder))folder+=Path.DirectorySeparatorChar;
                if(GetDiskFreeSpaceEx(folder,out ulong available,out _,out _)&&available<=long.MaxValue)free=(long)available;
            }
            var file=new FileInfo(outputPath);if(file.Exists)bytes=file.Length;
        }
        catch(Exception error) when(error is IOException or UnauthorizedAccessException or ArgumentException){ }
        return new(activeSeconds(),free,bytes);
    }

    [DllImport("kernel32.dll",EntryPoint="GetDiskFreeSpaceExW",CharSet=CharSet.Unicode,SetLastError=true,ExactSpelling=true)]
    [return:MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetDiskFreeSpaceEx(string path,out ulong available,out ulong total,out ulong free);
}
