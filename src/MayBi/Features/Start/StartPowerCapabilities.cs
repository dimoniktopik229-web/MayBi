using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace MayBi;

internal readonly record struct StartPowerCapabilities(bool Sleep,bool Hibernate,bool UpdateShutdown=false,bool UpdateRestart=false)
{
    internal static StartPowerCapabilities Read()
    {
        // SYSTEM_POWER_CAPABILITIES prefix: BOOLEAN fields are native single bytes.
        var data=new byte[128];
        try{return (GetPwrCapabilities(data)?new StartPowerCapabilities(data[3]!=0||data[4]!=0||data[5]!=0||data[20]!=0,data[6]!=0&&data[8]!=0):new(false,false)).WithUpdates(StartPowerUpdates.Cached);}
        catch{return new StartPowerCapabilities(false,false).WithUpdates(StartPowerUpdates.Cached);}
    }
    internal StartPowerCapabilities WithUpdates(bool ready)=>this with{UpdateShutdown=ready,UpdateRestart=ready};
    internal IReadOnlyList<StartPowerAction> Actions()
    {
        var actions=new List<StartPowerAction>{StartPowerAction.Shutdown,StartPowerAction.Restart};
        if(Sleep)actions.Add(StartPowerAction.Sleep);if(Hibernate)actions.Add(StartPowerAction.Hibernate);
        if(UpdateShutdown)actions.Add(StartPowerAction.UpdateShutdown);if(UpdateRestart)actions.Add(StartPowerAction.UpdateRestart);return actions;
    }
    [DllImport("powrprof.dll",SetLastError=true)] [return:MarshalAs(UnmanagedType.U1)]
    private static extern bool GetPwrCapabilities([Out]byte[] capabilities);
}
