using System;
using System.Threading.Tasks;

namespace MayBi;

// An ordinary-privilege entry point. The existing setup request supplies this
// process's real PID/start time and invokes the fixed elevated installer role.
internal static class NetworkCounterServiceClient
{
    internal const string Switch="--install-maybi-service";
    internal const string RepairSwitch="--repair-maybi-service";
    internal static bool TryHandle(string[] args,out int exitCode,Func<NetworkCounterServiceState>? inspect=null,Func<Task<NetworkCounterSetupResult>>? request=null)
    {
        exitCode=2;
        if(!Array.Exists(args,value=>value.StartsWith(Switch,StringComparison.OrdinalIgnoreCase)||value.StartsWith(RepairSwitch,StringComparison.OrdinalIgnoreCase)))return false;
        if(args.Length!=1||args[0] is not (Switch or RepairSwitch))return true;
        try
        {
            var current=(inspect??NetworkCounterService.Inspect)();
            if(args[0]!=RepairSwitch&&current.Installed&&current.Running){exitCode=0;return true;}
            var result=(request??(()=>NetworkCounterSetup.Request(false)))().GetAwaiter().GetResult();
            exitCode=result.Success?0:3;
        }
        catch(Exception error)when(error is InvalidOperationException or System.ComponentModel.Win32Exception or UnauthorizedAccessException or System.IO.IOException or TimeoutException){exitCode=3;}
        return true;
    }
}
