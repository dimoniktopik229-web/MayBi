using System;
using System.IO;
using Microsoft.Win32;

namespace MayBi;

// One line for Settings: is MayBi's lock screen module ready on this PC?
internal static class LockScreenHostStatus
{
    // True when the person wants the real lock screen animation but the MayBi service is missing or outdated.
    // Reads the service and files, so call it off the UI thread.
    internal static bool NeedsServiceUpdate()
    {
        try{var service=NetworkCounterService.Inspect();return !service.Installed||!File.Exists(LockScreenInjector.DllPath)||NetworkCounterSetup.PayloadOutdated();}
        catch(Exception error)when(error is IOException or UnauthorizedAccessException or System.Security.SecurityException or InvalidOperationException){return false;}
    }
    internal static string Describe()
    {
        try
        {
            var service=NetworkCounterService.Inspect();
            if(!service.Installed)return Localization.Text("The MayBi service is not installed. Press Install or update MayBi service; Windows asks for permission once.");
            if(!File.Exists(LockScreenInjector.DllPath)||NetworkCounterSetup.PayloadOutdated())return Localization.Text("The MayBi service needs an update for the live lock screen. Press Install or update MayBi service.");
            if(!service.Running)return Localization.Text("The MayBi service is installed but stopped.");
            using var key=Registry.LocalMachine.OpenSubKey(LockScreenInjector.MachineKey);
            if(key?.GetValue("Disabled") is int disabled&&disabled!=0)return Localization.Text("Turned off after the lock screen failed twice. Turn the switch off and on to try again.");
            using var status=Registry.LocalMachine.OpenSubKey(LockScreenInjector.MachineKey+"\\Status");
            string last=status?.GetValue("LastLoad") as string??"";
            return last.Length>0?Localization.Format("Ready. Last loaded into the lock screen: {0}",last.Length>=19?last[..19]:last):Localization.Text("Ready. Lock the PC (Win+L) to see it.");
        }
        catch(Exception error)when(error is IOException or UnauthorizedAccessException or System.Security.SecurityException or InvalidOperationException)
        {return Localization.Text("Could not read the MayBi service state.");}
    }
}
