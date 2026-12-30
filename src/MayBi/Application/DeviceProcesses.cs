using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;

namespace MayBi;

// Tells whether the program behind an open camera or microphone record can still be using the device.
// Called on a pool thread, and only for records that Windows still shows as open.
internal static class DeviceProcesses
{
    internal static bool Alive(DeviceUsage usage)
    {
        long boot=DateTime.UtcNow.ToFileTimeUtc()-Environment.TickCount64*TimeSpan.TicksPerMillisecond;
        try{return PrivacyDotPolicy.Alive(usage.Start,boot,Starts(usage.Key));}
        catch(Exception ex) when(ex is InvalidOperationException or Win32Exception or NotSupportedException){return true;}
    }

    // Null when the record names no program that can be looked for: a Store app has only its package here, and a
    // file that is no longer at its path may have been moved while it runs.
    private static List<long?>? Starts(string key)
    {
        if(new DeviceUser("",false,false,key).Executable is not {} path)return null;
        var starts=new List<long?>();
        foreach(var process in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(path)))
            using(process)
            {
                long? started=null;
                try{started=process.StartTime.ToFileTimeUtc();}
                catch(InvalidOperationException){continue;} // It ended between the two calls.
                catch(Exception ex) when(ex is Win32Exception or NotSupportedException){}
                starts.Add(started);
            }
        return starts.Count==0&&!File.Exists(path)?null:starts;
    }
}
