using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Management;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

namespace MayBi;

// The level the widget shows. The device is slow, so its answers are matched to the change they were asked after:
// one that was asked before the last change says nothing about it.
internal sealed class BrightnessLevel(Func<int?> read,Action<int> write,TimeSpan settle)
{
    private readonly object gate=new();
    private int? level,pending;
    private bool? supported;
    private DateTime checkedAt;
    private bool reading,writing;
    private int version;

    internal string Value()
    {
        lock(gate)
        {
            if(!reading && !writing && DateTime.UtcNow-checkedAt>TimeSpan.FromSeconds(20))
            {
                reading=true;int asked=version;
                Task.Run(()=>
                {
                    int? now=Read();
                    lock(gate){reading=false;if(asked==version){level=now;supported=now!=null;checkedAt=DateTime.UtcNow;}}
                });
            }
            return supported==false?DisplayBrightness.Unsupported:level?.ToString()??"";
        }
    }

    internal void Set(int percent)
    {
        percent=Math.Clamp(percent,0,100);
        lock(gate)
        {
            level=percent;pending=percent;version++;
            if(writing)return;
            writing=true;
        }
        Task.Run(Write);
    }

    private async Task Write()
    {
        int asked;
        while(true)
        {
            int next;
            lock(gate)
            {
                if(pending==null){writing=false;checkedAt=DateTime.UtcNow;asked=version;break;}
                next=pending.Value;pending=null;
            }
            try{write(next);}catch(Exception ex) when(ex is not OutOfMemoryException){Trace.WriteLine(ex);}   // the read below tells whether the device is still there
        }
        await Task.Delay(settle);
        lock(gate)if(asked!=version)return;
        int? now=Read();
        lock(gate)
        {
            if(asked!=version)return;
            supported=now!=null;checkedAt=DateTime.UtcNow;
            // A monitor may still be on its way and name the old level or one between: the chosen one stays, and the next ordinary read has the last word.
            if(now is {} real && Math.Abs(real-level!.Value)<=1)level=real;
        }
    }

    private int? Read(){try{return read();}catch(Exception ex) when(ex is not OutOfMemoryException){Trace.WriteLine(ex);return null;}}
}

// Reads and sets screen brightness for the brightness widget: WMI for built-in
// panels, DDC/CI for external monitors. Both are slow, so all work is off the UI thread.
internal static class DisplayBrightness
{
    internal const string Unsupported="none";
    private static readonly BrightnessLevel Screen=new(()=>ReadWmi()??Monitors(null),percent=>{WriteWmi(percent);Monitors(percent);},TimeSpan.FromSeconds(1));

    // "" while the first read runs, "none" when no display can be controlled.
    internal static string Value()=>Screen.Value();
    internal static void Set(int percent)=>Screen.Set(percent);

    internal static int ToPercent(uint minimum,uint current,uint maximum)=>maximum<=minimum?0:(int)Math.Clamp(Math.Round((current-(double)minimum)*100/(maximum-minimum)),0,100);
    internal static uint FromPercent(uint minimum,int percent,uint maximum)=>maximum<=minimum?minimum:minimum+(uint)Math.Round((maximum-minimum)*Math.Clamp(percent,0,100)/100d);

    private static bool Wmi(Exception ex)=>ex is ManagementException or COMException or UnauthorizedAccessException;

    private static int? ReadWmi()
    {
        try
        {
            using var query=new ManagementObjectSearcher(@"root\WMI","SELECT CurrentBrightness FROM WmiMonitorBrightness");
            using var results=query.Get();
            foreach(ManagementObject item in results)using(item)return Math.Clamp(Convert.ToInt32(item["CurrentBrightness"]),0,100);
        }
        catch(Exception ex) when(Wmi(ex)){}
        return null;
    }

    private static void WriteWmi(int percent)
    {
        try
        {
            using var query=new ManagementObjectSearcher(@"root\WMI","SELECT * FROM WmiMonitorBrightnessMethods");
            using var results=query.Get();
            foreach(ManagementObject item in results)using(item)item.InvokeMethod("WmiSetBrightness",new object[]{1u,(byte)percent});
        }
        catch(Exception ex) when(Wmi(ex)){}
    }

    // Walks the external monitors: sets them when asked, and returns the first readable level.
    private static int? Monitors(int? set)
    {
        var screens=new List<IntPtr>();
        EnumDisplayMonitors(IntPtr.Zero,IntPtr.Zero,(screen,_,_,_)=>{screens.Add(screen);return true;},IntPtr.Zero);
        int? found=null;
        foreach(var screen in screens)
        {
            if(!GetNumberOfPhysicalMonitorsFromHMONITOR(screen,out uint count) || count==0)continue;
            var physical=new PhysicalMonitor[count];
            if(!GetPhysicalMonitorsFromHMONITOR(screen,count,physical))continue;
            try
            {
                foreach(var monitor in physical)
                {
                    if(!GetMonitorBrightness(monitor.Handle,out uint min,out uint now,out uint max))continue;
                    found??=set??ToPercent(min,now,max);
                    if(set is int percent)SetMonitorBrightness(monitor.Handle,FromPercent(min,percent,max));
                }
            }
            finally{DestroyPhysicalMonitors(count,physical);}
        }
        return found;
    }

    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    private struct PhysicalMonitor
    {
        public IntPtr Handle;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)]public string Description;
    }
    private delegate bool MonitorProc(IntPtr monitor,IntPtr dc,IntPtr rect,IntPtr data);
    [DllImport("user32.dll")]private static extern bool EnumDisplayMonitors(IntPtr dc,IntPtr clip,MonitorProc callback,IntPtr data);
    [DllImport("dxva2.dll")]private static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr monitor,out uint count);
    [DllImport("dxva2.dll",CharSet=CharSet.Unicode)]private static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr monitor,uint count,[Out]PhysicalMonitor[] monitors);
    [DllImport("dxva2.dll")]private static extern bool GetMonitorBrightness(IntPtr monitor,out uint minimum,out uint current,out uint maximum);
    [DllImport("dxva2.dll")]private static extern bool SetMonitorBrightness(IntPtr monitor,uint value);
    [DllImport("dxva2.dll")]private static extern bool DestroyPhysicalMonitors(uint count,[In]PhysicalMonitor[] monitors);
}
