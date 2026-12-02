using System;
using System.Collections.Generic;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Forms=System.Windows.Forms;

namespace MayBi;

internal sealed record MayFinderBrightnessResult(bool Supported,double? Value,string Status,string Display);

internal sealed partial class MayFinderSystem
{
    private readonly Settings? brightnessSettings;
    private readonly BrightnessWriteQueue brightnessWrites=new();
    internal MayFinderSystem(bool diagnostics,Settings settings):this(diagnostics){brightnessSettings=settings;}
    private string BrightnessDisplay(string? display)=>display??Native.ChooseScreen(brightnessSettings??App.Current.Settings).DeviceName;
    internal Task<MayFinderBrightnessResult> ReadBrightness(string? display=null)
    {
        if(Diagnostics)return Task.FromResult(new MayFinderBrightnessResult(true,65,"",display??"Diagnostic display"));
        string target=BrightnessDisplay(display);
        return Task.Run(()=>MayFinderBrightnessHardware.Read(target));
    }
    internal Task<bool> SetBrightness(double value,string? display=null)
    {
        if(Diagnostics || !double.IsFinite(value))return Task.FromResult(false);
        string target=BrightnessDisplay(display);
        return brightnessWrites.Enqueue(target,Math.Clamp(value,0,100),(device,level)=>
        {bool success=false;Write(()=>success=MayFinderBrightnessHardware.Set(device,level));return success;});
    }
}

// One finite worker, with the latest requested value per display. No native monitor
// handle survives an operation, and the UI never waits synchronously for DDC/CI.
internal sealed class BrightnessWriteQueue
{
    private sealed class Pending
    {internal double Value;internal Func<string,double,bool> Write=null!;internal readonly List<TaskCompletionSource<bool>> Waiters=new();}
    private readonly object sync=new();
    private readonly Dictionary<string,Pending> pending=new(StringComparer.OrdinalIgnoreCase);
    private readonly Func<long> clock;
    private readonly Func<int,Task> delay;
    private bool running;
    private long lastWrite=long.MinValue;
    internal BrightnessWriteQueue(Func<long>? clock=null,Func<int,Task>? delay=null)
    {this.clock=clock??(()=>Environment.TickCount64);this.delay=delay??(milliseconds=>Task.Delay(milliseconds));}
    internal Task<bool> Enqueue(string display,double value,Func<string,double,bool> write)
    {
        var waiter=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        lock(sync)
        {
            if(!pending.TryGetValue(display,out var request))pending[display]=request=new();
            request.Value=value;request.Write=write;request.Waiters.Add(waiter);
            if(!running){running=true;_=Task.Run(Drain);}
        }
        return waiter.Task;
    }
    private async Task Drain()
    {
        while(true)
        {
            // A timer is allowed to wake early relative to TickCount's clock.
            // Recheck the actual deadline before touching another monitor.
            while(lastWrite!=long.MinValue)
            {
                long remaining=100-(clock()-lastWrite);if(remaining<=0)break;
                await delay((int)Math.Min(100,remaining)).ConfigureAwait(false);
            }
            string display;Pending request;
            lock(sync)
            {
                if(pending.Count==0){running=false;return;}
                var next=pending.First();display=next.Key;request=next.Value;pending.Remove(display);
            }
            bool success=false;lastWrite=clock();
            try{success=request.Write(display,request.Value);}catch{ /* The UI reports unavailable; later gestures may retry. */ }
            foreach(var waiter in request.Waiters)waiter.TrySetResult(success);
        }
    }
}

internal static class BrightnessRange
{
    internal static double? Percent(uint min,uint current,uint max)=>max>min && current>=min && current<=max?100d*(current-min)/(max-min):null;
    internal static uint Value(double percent,uint min,uint max)=>max<=min || !double.IsFinite(percent)?min:(uint)Math.Round(min+(max-min)*Math.Clamp(percent,0,100)/100d);
    internal static string MonitorKey(string value,bool wmi=false)
    {
        string key=value.Replace('/', '\\').ToUpperInvariant();
        if(key.StartsWith("MONITOR\\",StringComparison.Ordinal))key="DISPLAY\\"+key[8..];
        int suffix=key.LastIndexOf('_');
        if(wmi && suffix>key.LastIndexOf('\\') && uint.TryParse(key[(suffix+1)..],out _))key=key[..suffix];
        return key;
    }
}

internal static class MayFinderBrightnessHardware
{
    private const string Unavailable="Brightness is unavailable for this display.";
    internal static MayFinderBrightnessResult Read(string display)=>Operate(display,null);
    internal static bool Set(string display,double percent)=>Operate(display,percent).Supported;
    private static MayFinderBrightnessResult Operate(string display,double? value)
    {
        var unavailable=new MayFinderBrightnessResult(false,null,Unavailable,display);
        try
        {
            var screen=Forms.Screen.AllScreens.FirstOrDefault(s=>string.Equals(s.DeviceName,display,StringComparison.OrdinalIgnoreCase));
            if(screen==null)return unavailable;
            var center=new Native.Point{X=screen.Bounds.Left+screen.Bounds.Width/2,Y=screen.Bounds.Top+screen.Bounds.Height/2};
            IntPtr monitor=Native.MonitorFromPoint(center,0);
            if(monitor!=IntPtr.Zero && GetNumberOfPhysicalMonitorsFromHMONITOR(monitor,out uint count) && count is >0 and <=16)
            {
                var physical=new PhysicalMonitor[count];
                bool acquired=GetPhysicalMonitorsFromHMONITOR(monitor,count,physical);
                try
                {
                    // A cloned logical display does not uniquely identify physical hardware.
                    if(acquired && count==1)
                    {
                        IntPtr handle=physical[0].Handle;
                        bool high=GetMonitorBrightness(handle,out uint min,out uint current,out uint max);
                        bool low=!high && GetVCPFeatureAndVCPFeatureReply(handle,0x10,out _,out current,out max);
                        if(low)min=0;
                        if((high || low) && BrightnessRange.Percent(min,current,max) is double percent)
                        {
                            if(value==null)return new(true,percent,"",display);
                            uint requested=BrightnessRange.Value(value.Value,min,max);
                            bool written=high?SetMonitorBrightness(handle,requested):SetVCPFeature(handle,0x10,requested);
                            return written?new(true,value.Value,"",display):unavailable;
                        }
                    }
                }
                finally{if(acquired)DestroyPhysicalMonitors(count,physical);}
            }
            // WMI is used only for an exact monitor instance associated with this
            // selected GDI display. Never write every internal panel on the machine.
            string[] identities=DisplayIdentities(display);
            if(identities.Length!=1)return unavailable;
            using var search=new ManagementObjectSearcher("root\\WMI",value==null?"SELECT * FROM WmiMonitorBrightness":"SELECT * FROM WmiMonitorBrightnessMethods");
            using var results=search.Get();
            foreach(ManagementObject item in results)
            {
                using(item)
                {
                    if(item["Active"] is not true || !string.Equals(BrightnessRange.MonitorKey(Convert.ToString(item["InstanceName"])??"",true),identities[0],StringComparison.Ordinal))continue;
                    if(value==null)return new(true,Convert.ToDouble(item["CurrentBrightness"]),"",display);
                    object result=item.InvokeMethod("WmiSetBrightness",new object[]{(uint)0,(byte)Math.Round(value.Value)});
                    return Convert.ToUInt32(result)==0?new(true,value.Value,"",display):unavailable;
                }
            }
        }
        catch(Exception ex) when(ex is ManagementException or COMException or InvalidOperationException or ArgumentException or UnauthorizedAccessException or System.ComponentModel.Win32Exception){ }
        return unavailable;
    }
    private static string[] DisplayIdentities(string display)
    {
        var identities=new List<string>();
        for(uint index=0;index<16;index++)
        {
            var device=new DisplayDevice{Size=Marshal.SizeOf<DisplayDevice>()};
            if(!EnumDisplayDevices(display,index,ref device,0))break;
            if((device.Flags&1)!=0 && !string.IsNullOrEmpty(device.Id))identities.Add(BrightnessRange.MonitorKey(device.Id));
        }
        return identities.Distinct(StringComparer.Ordinal).ToArray();
    }
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]private struct PhysicalMonitor
    {internal IntPtr Handle;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)]internal string Description;}
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]private struct DisplayDevice
    {
        internal int Size;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)]internal string Name;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)]internal string Description;internal uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)]internal string Id;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)]internal string Key;
    }
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]private static extern bool EnumDisplayDevices(string display,uint index,ref DisplayDevice device,uint flags);
    [DllImport("dxva2.dll",SetLastError=true)]private static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr monitor,out uint count);
    [DllImport("dxva2.dll",CharSet=CharSet.Unicode,SetLastError=true)]private static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr monitor,uint count,[Out]PhysicalMonitor[] physical);
    [DllImport("dxva2.dll",SetLastError=true)]private static extern bool DestroyPhysicalMonitors(uint count,[In]PhysicalMonitor[] physical);
    [DllImport("dxva2.dll",SetLastError=true)]private static extern bool GetMonitorBrightness(IntPtr monitor,out uint min,out uint current,out uint max);
    [DllImport("dxva2.dll",SetLastError=true)]private static extern bool SetMonitorBrightness(IntPtr monitor,uint value);
    [DllImport("dxva2.dll",SetLastError=true)]private static extern bool GetVCPFeatureAndVCPFeatureReply(IntPtr monitor,byte code,out uint type,out uint current,out uint max);
    [DllImport("dxva2.dll",SetLastError=true)]private static extern bool SetVCPFeature(IntPtr monitor,byte code,uint value);
}
