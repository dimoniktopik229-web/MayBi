using System;
using System.IO;
using System.Runtime.InteropServices;
[assembly:DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
namespace MayBi;
// A native AOT entry point: there is no application/UI/setup dispatcher or CLR
// plugin/startup-hook loader in the protected executable.
internal static class Program
{
    private static int Main(string[] args)
    {
        bool service=NetworkCounterServiceHost.ArgumentsValid(args);
        bool helper=AdminWindowHelper.TryParse(args,out uint caller,out long pipe);
        if(!service&&!helper&&!NetworkCounterWorker.TryParse(args,NetworkCounterProtection.ProtectedSwitch,out _))return 2;
        if(!string.Equals(Path.GetFullPath(Environment.ProcessPath??""),Path.GetFullPath(NetworkCounterProtection.WorkerPath),StringComparison.OrdinalIgnoreCase)||
            !NetworkCounterProtection.TryRead(out var configuration)||configuration==null)return 2;
        if(service)return NetworkCounterServiceHost.Run();
        if(helper)return AdminWindowHelper.Run(caller,pipe,configuration);
        if(!NetworkCounterWorker.TryParse(args,NetworkCounterProtection.ProtectedSwitch,out var request))return 2;
        return NetworkCounterWorker.Run(request,new(configuration.ClientPath,configuration.UserSid));
    }
}
// Shared names for the protected worker's handshake with its configured client.
internal static class NetworkCounterAccess
{
    internal const string WorkerSwitch="--network-counter-worker";
    internal static string EventName(int pid,string nonce,string purpose)=>"Local\\MayBi.NetworkCounters."+pid+"."+nonce+"."+purpose;
}
