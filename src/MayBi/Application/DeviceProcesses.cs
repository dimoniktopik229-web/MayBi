using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace MayBi;

// Tells whether the app behind an open camera or microphone record is still running.
// Called on a pool thread, and only for records that Windows still shows as open.
internal static class DeviceProcesses
{
    internal static bool Alive(DeviceUsage usage)
    {
        long boot=DateTime.UtcNow.ToFileTimeUtc()-Environment.TickCount64*TimeSpan.TicksPerMillisecond;
        try{return PrivacyDotPolicy.Alive(usage.Start,boot,Starts(usage.Key));}
        catch(Exception ex) when(ex is InvalidOperationException or Win32Exception or NotSupportedException){return true;}
    }

    // Null means the record cannot be matched to a process, so only its age is checked.
    private static List<long?>? Starts(string key)
    {
        string? path=new DeviceUser("",false,false,key).Executable;
        string? name=path==null?null:Path.GetFileNameWithoutExtension(path);
        if(name==null&&(key.Contains('#')||key.LastIndexOf('_')<=0))return null;
        var starts=new List<long?>();
        foreach(var process in name==null?Process.GetProcesses():Process.GetProcessesByName(name))
            using(process)
            {
                if(name==null&&!string.Equals(PackageFamily(process.Id),key,StringComparison.OrdinalIgnoreCase))continue;
                long? started=null;
                try{started=process.StartTime.ToFileTimeUtc();}
                catch(InvalidOperationException){continue;} // It exited between the two calls.
                catch(Exception ex) when(ex is Win32Exception or NotSupportedException){}
                starts.Add(started);
            }
        return starts;
    }

    private static string? PackageFamily(int pid)
    {
        var handle=OpenProcess(0x1000,false,(uint)pid);
        if(handle==IntPtr.Zero)return null;
        try
        {
            uint length=256;var text=new StringBuilder((int)length);
            return GetPackageFamilyName(handle,ref length,text)==0?text.ToString():null;
        }
        finally{CloseHandle(handle);}
    }

    [DllImport("kernel32.dll")]private static extern IntPtr OpenProcess(uint access,bool inherit,uint pid);
    [DllImport("kernel32.dll")]private static extern bool CloseHandle(IntPtr handle);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]private static extern int GetPackageFamilyName(IntPtr process,ref uint length,StringBuilder name);
}
