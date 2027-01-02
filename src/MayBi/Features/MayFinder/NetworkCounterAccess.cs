using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO.MemoryMappedFiles;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

namespace MayBi;

// Driven by the widget's existing refresh, including when its panels are closed.
internal sealed class NetworkCounterBackgroundDemand(bool diagnostics,Func<bool> enabled,Action demand):IDisposable
{
    private bool disposed;
    internal void Refresh(){if(!disposed&&!diagnostics&&enabled())demand();}
    public void Dispose()=>disposed=true;
}

internal sealed class NetworkCounterAccess:IDisposable
{
    internal const string WorkerSwitch="--network-counter-worker";
    private readonly object gate=new();
    private readonly bool diagnostics;
    private readonly Func<ProcessStartInfo,Process?> launch;
    private readonly Func<bool> automaticEnabled;
    private EventWaitHandle? demand,stop,ready,error;
    private Process? worker;
    private MemoryMappedFile? identityMap;
    private bool automaticInspected,automaticSetupStarting;
    private long lastAutomaticAttempt,lastServiceInspect;
    private bool serviceInspecting;
    private NetworkCounterAutomaticState automatic=new(false,false,true,false,"Automatic traffic counting is not configured.");
    private bool starting,disposed,workerTrusted;
    private string status="";
    internal NetworkCounterAccess(bool diagnostics,Func<ProcessStartInfo,Process?>? launch=null,Func<bool>? automaticEnabled=null)
    {this.diagnostics=diagnostics;this.launch=launch??Process.Start;this.automaticEnabled=automaticEnabled??(()=>false);}
    internal NetworkCounterAutomaticState AutomaticState
    {
        get
        {
            if(diagnostics)return new(false,false,false,false,"Automatic setup is disabled in diagnostics.");
            lock(gate)
            {
                if(!automaticInspected){automaticInspected=true;automatic=automatic with{Starting=true};_=Task.Run(InspectAutomatic);}
                return automatic with{Ready=automatic.ServiceRunning||automatic.Installed&&Active,Starting=automatic.Starting||automaticSetupStarting,Status=!automatic.ServiceInstalled&&error?.WaitOne(0)==true?Status:automatic.Status};
            }
        }
    }
    private void InspectAutomatic()
    {
        try
        {
            bool supported=NetworkCounterSetup.Supported;var service=supported?NetworkCounterService.Inspect():new NetworkCounterServiceState(false,false);
            bool installed=service.Installed||supported&&NetworkCounterScheduler.Inspect();
            bool otherCopy=service.Installed&&supported&&NetworkCounterProtection.TryRead(out var configuration)&&(LaunchesOtherCopy(configuration!.ClientPath,Environment.ProcessPath)||NetworkCounterSetup.PayloadOutdated());
            lock(gate)automatic=new(installed,service.Running,supported&&!service.Installed,false,otherCopy?OtherCopyStatus:service.Installed?(service.Running?"MayBi service is running.":"MayBi service is installed but stopped."):installed?"Task fallback is configured. Install the MayBi service for Windows startup.":supported?"MayBi service is not installed.":"Automatic traffic counting is unavailable in this build."){ServiceInstalled=service.Installed,ServiceRunning=service.Running,ServiceLaunchesOtherCopy=otherCopy};
        }
        finally{lock(gate){lastServiceInspect=Environment.TickCount64;serviceInspecting=false;}}
    }
    internal const string OtherCopyStatus="MayBi service starts another MayBi copy at Windows logon. Update the service to start this copy.";
    internal static bool LaunchesOtherCopy(string configured,string? current)
    {
        if(string.IsNullOrEmpty(current))return false;
        try{return !string.Equals(System.IO.Path.GetFullPath(configured),System.IO.Path.GetFullPath(current),StringComparison.OrdinalIgnoreCase);}
        catch(Exception error)when(error is ArgumentException or NotSupportedException or System.IO.PathTooLongException){return false;}
    }
    internal Task<NetworkCounterSetupResult> RequestSetup()=>RequestAutomaticSetup(false);
    internal Task<NetworkCounterSetupResult> RequestRemove()=>RequestAutomaticSetup(true);
    private async Task<NetworkCounterSetupResult> RequestAutomaticSetup(bool remove)
    {
        lock(gate){if(disposed||diagnostics||automaticSetupStarting||!LaunchAllowed(diagnostics,Environment.GetCommandLineArgs()))return new(false,"Automatic setup is disabled in diagnostics.");automaticSetupStarting=true;}
        try
        {
            if(remove){lock(gate)stop?.Set();}
            var result=await NetworkCounterSetup.Request(remove);await Task.Run(InspectAutomatic);lock(gate){if(result.Success&&automatic.ServiceInstalled){stop?.Set();CloseHandles();}automatic=automatic with{Status=result.Status};}return result;
        }
        finally{lock(gate)automaticSetupStarting=false;}
    }
    internal static bool LaunchAllowed(bool diagnostics,string[] args)=>!diagnostics&&!Array.Exists(args,a=>a is "--isolated-diagnostics" or "--diagnostics" or "--self-test" or WorkerSwitch);
    internal bool Starting {get{lock(gate)return starting;}}
    internal bool Active {get{lock(gate)return automatic.ServiceRunning||workerTrusted&&WorkerAlive()&&ready?.WaitOne(0)==true&&error?.WaitOne(0)!=true;}}
    internal string Status
    {
        get{lock(gate){if(automatic.ServiceInstalled)return automatic.Status;if(error?.WaitOne(0)==true)return "Windows did not allow TCP counters. Speeds remain unavailable.";if(!starting&&worker!=null&&!WorkerAlive()&&status=="Waiting for TCP counters.")return "Traffic counting stopped. Allow access again for new connections.";return status;}}
    }
    private bool WorkerAlive(){try{return worker is {HasExited:false};}catch(InvalidOperationException){return false;}catch(Win32Exception){return false;}}
    internal void Demand()
    {
        lock(gate)
        {
            if(disposed)return;
            if(automatic.ServiceInstalled)
            {
                if(!serviceInspecting&&Environment.TickCount64-lastServiceInspect>=5000){serviceInspecting=true;_=Task.Run(InspectAutomatic);}
                return;
            }
            if(WorkerAlive()){demand?.Set();return;}
            if(diagnostics||!automaticEnabled()||!LaunchAllowed(diagnostics,Environment.GetCommandLineArgs()))return;
            if(!automaticInspected){automaticInspected=true;_=Task.Run(InspectAutomatic);return;}
            if(!automatic.Installed||starting||automaticSetupStarting||Environment.TickCount64-lastAutomaticAttempt<5000)return;
            starting=true;lastAutomaticAttempt=Environment.TickCount64;_=Task.Run(()=>RequestCore(true));
        }
    }
    internal Task<bool> Request()
    {
        lock(gate)
        {
            if(disposed||starting||!LaunchAllowed(diagnostics,Environment.GetCommandLineArgs()))return Task.FromResult(false);
            if(automatic.ServiceInstalled)return Task.FromResult(automatic.ServiceRunning);
            if(WorkerAlive()){demand?.Set();return Task.FromResult(Active);}
            starting=true;status="Confirm the Windows request to count traffic.";
        }
        return Task.Run(()=>RequestCore(false));
    }
    private bool RequestCore(bool scheduled)
    {
        try
        {
            string executable=Environment.ProcessPath??throw new InvalidOperationException("Executable is unavailable.");
            using var parent=Process.GetCurrentProcess();long created=parent.StartTime.ToUniversalTime().Ticks;
            string nonce=Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            lock(gate)
            {
                if(disposed)return false;CloseHandles();
                demand=Create(parent.Id,nonce,"Demand",EventResetMode.AutoReset);stop=Create(parent.Id,nonce,"Stop",EventResetMode.ManualReset);
                ready=Create(parent.Id,nonce,"Ready",EventResetMode.ManualReset);error=Create(parent.Id,nonce,"Error",EventResetMode.ManualReset);
                identityMap=NetworkCounterHandshake.Create(parent.Id,nonce);
                demand.Set();
            }
            if(scheduled)
            {
                if(!NetworkCounterScheduler.Run(new(parent.Id,created,nonce))){lock(gate){status="Automatic traffic counting setup was not verified. Existing settings were preserved.";automatic=automatic with{Installed=false,NeedsConsent=true,Status=status};}return false;}
            }
            else
            {
                var request=LaunchRequest(executable,parent.Id,created,nonce);
                if(!TryLaunch(request,launch,out var launched,out string failure)){lock(gate)status=failure;return false;}
                lock(gate){worker=launched;if(disposed){stop?.Set();return false;}if(worker==null){status="Could not start traffic counting.";return false;}}
            }
            EventWaitHandle? readyHandle;lock(gate)readyHandle=ready;
            bool accepted=readyHandle?.WaitOne(TimeSpan.FromSeconds(5))==true;
            if(accepted)
            {
                NetworkCounterIdentity? identity;lock(gate)identity=identityMap==null?null:NetworkCounterHandshake.Read(identityMap);
                accepted=identity.HasValue&&NetworkCounterWorker.VerifyIdentity(identity.Value,scheduled?NetworkCounterProtection.WorkerPath:executable,NetworkCounterScheduler.CurrentSid());
                if(accepted&&scheduled){lock(gate)worker=Process.GetProcessById(identity!.Value.Pid);}
            }
            lock(gate)
            {
                if(disposed)return false;
                workerTrusted=accepted;status=accepted?"Waiting for TCP counters.":"Traffic counting did not confirm startup. Counter access was not changed.";
                if(!accepted)stop?.Set();return accepted;
            }
        }
        catch(Win32Exception ex)
        {lock(gate)status=ex.NativeErrorCode==1223?Cancelled:"Could not start traffic counting. Counter access was not changed.";return false;}
        catch(Exception ex)when(ex is InvalidOperationException or UnauthorizedAccessException or System.IO.IOException or WaitHandleCannotBeOpenedException)
        {lock(gate)status="Traffic counting is unavailable. Application speeds are not measured.";return false;}
        finally{lock(gate){starting=false;if(disposed||worker==null)CloseHandles();}}
    }
    // The person said no in the administrator prompt.
    internal const string Cancelled="TCP counter access was cancelled. Application speeds are unavailable.";
    internal static bool TryLaunch(ProcessStartInfo info,Func<ProcessStartInfo,Process?> launcher,out Process? worker,out string failure)
    {
        worker=null;failure="Could not start traffic counting. Counter access was not changed.";
        try{worker=launcher(info);return worker!=null;}
        catch(Win32Exception ex){if(ex.NativeErrorCode==1223)failure=Cancelled;return false;}
        catch(Exception ex)when(ex is InvalidOperationException or UnauthorizedAccessException or System.IO.IOException){return false;}
    }
    internal static ProcessStartInfo LaunchRequest(string executable,int pid,long created,string nonce)
    {
        var info=new ProcessStartInfo(executable){UseShellExecute=true,Verb="runas",WindowStyle=ProcessWindowStyle.Hidden};
        info.ArgumentList.Add(WorkerSwitch);info.ArgumentList.Add(pid.ToString(CultureInfo.InvariantCulture));info.ArgumentList.Add(created.ToString(CultureInfo.InvariantCulture));info.ArgumentList.Add(nonce);return info;
    }
    internal static string EventName(int pid,string nonce,string purpose)=>"Local\\MayBi.NetworkCounters."+pid.ToString(CultureInfo.InvariantCulture)+"."+nonce+"."+purpose;
    private static EventWaitHandle Create(int pid,string nonce,string purpose,EventResetMode mode)
    {
        var value=new EventWaitHandle(false,mode,EventName(pid,nonce,purpose),out bool created);
        if(!created){value.Dispose();throw new InvalidOperationException("Counter rendezvous already exists.");}return value;
    }
    private void CloseHandles(){workerTrusted=false;demand?.Dispose();stop?.Dispose();ready?.Dispose();error?.Dispose();identityMap?.Dispose();identityMap=null;demand=stop=ready=error=null;worker?.Dispose();worker=null;}
    public void Dispose(){lock(gate){if(disposed)return;disposed=true;stop?.Set();if(!starting)CloseHandles();}}
}
