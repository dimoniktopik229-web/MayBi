using System.IO;

namespace MayBi;

internal enum StartupServiceState { Ready, Missing, DifferentOwner, DifferentUser, Stopped, AccessDenied, Unavailable }

internal static class StartupServiceAvailability
{
    internal static string Message(StartupServiceState state)=>state switch
    {
        StartupServiceState.Ready=>"The MayBi startup service is running and available for this Windows account.",
        StartupServiceState.Missing=>"The MayBi startup service is not installed. Prepare the service setup files or choose another startup method. Your draft is still available.",
        StartupServiceState.DifferentOwner=>"The startup service registration belongs to another installation. Ask an administrator to review it or choose another startup method. Your draft is still available.",
        StartupServiceState.DifferentUser=>"The MayBi startup service is installed for another Windows account. Ask an administrator to review it or choose another startup method. Your draft is still available.",
        StartupServiceState.Stopped=>"The MayBi startup service is not running. Ask an administrator to start it, refresh its status, then apply again. Your draft is still available.",
        StartupServiceState.AccessDenied=>"Windows denied access to the MayBi startup service status. Ask an administrator to check the service permissions or choose another startup method. Your draft is still available.",
        _=>"Could not check the MayBi startup service. Ask an administrator to check it or choose another startup method. Your draft is still available."
    };
}

internal sealed class StartupServiceUnavailableException(StartupServiceState state):IOException(StartupServiceAvailability.Message(state))
{
    internal StartupServiceState State {get;}=state;
}
