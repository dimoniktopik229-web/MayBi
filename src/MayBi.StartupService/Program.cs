using Microsoft.Win32;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.ServiceProcess;

if(args.Contains("--self-test")){StartupSessionPolicy.Tests();return;}
ServiceBase.Run(new MayBiStartupService());

internal sealed class MayBiStartupService : ServiceBase
{
    private const int TaskRunUseSessionId=0x4;
    private const int TaskRunUserSid=0x8;
    private const int MaxAttempts=13;
    private static readonly TimeSpan RetryDelay=TimeSpan.FromMilliseconds(2500);
    private readonly Dictionary<int,object> pending=[];
    private readonly HashSet<int> launched=[];
    private readonly object gate=new();

    internal MayBiStartupService(){ServiceName="MayBiStartup";CanHandleSessionChangeEvent=true;CanStop=true;AutoLog=true;}

    protected override void OnStart(string[] args)
    {
        // Catch an interactive console logon which completed before SCM started us.
        uint console=SessionIdentity.WTSGetActiveConsoleSessionId();
        if(console>0 && console<int.MaxValue)QueueLaunch((int)console,"ServiceStart");
    }

    protected override void OnStop()
    {
        lock(gate){pending.Clear();launched.Clear();}
    }

    protected override void OnSessionChange(SessionChangeDescription change)
    {
        if(change.Reason==SessionChangeReason.SessionLogoff)
        {
            lock(gate){pending.Remove(change.SessionId);launched.Remove(change.SessionId);}
            _=Task.Run(()=>Report("Received SessionLogoff notification.",100));
            return;
        }
        string? signal=StartupSessionPolicy.LaunchSignal(change.Reason);
        if(signal!=null)QueueLaunch(change.SessionId,signal);
    }

    private void QueueLaunch(int session,string signal)
    {
        if(session<=0)return;
        var request=new object();
        bool queued;
        lock(gate)queued=!launched.Contains(session) && pending.TryAdd(session,request);
        _=Task.Run(async ()=>{
            Report(queued?$"Received {signal} notification.":$"Received {signal} notification for a session already handled or in progress.",100);
            if(queued)await Launch(session,signal,request);
        });
    }

    // Called with gate held. A logoff can invalidate an old worker even if the
    // session ID is reused and a new worker has already been queued.
    private bool IsCurrent(int session,object request)=>pending.TryGetValue(session,out var active) && ReferenceEquals(active,request);

    private async Task Launch(int session,string signal,object request)
    {
        try
        {
            // The only machine configuration is written by the administrator beneath HKLM.
            // No command, assembly, DLL, or executable is loaded from the user's profile.
            using var config=Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\MayBiStartup\Parameters");
            string? sid=config?.GetValue("UserSid") as string;
            if(!StartupSessionPolicy.Allowed(session,sid))
            {
                Report($"{signal}: the service has no valid intended account.",104,EventLogEntryType.Warning);
                return;
            }

            StartupAttempt? previous=null;
            int previousError=0;
            for(int attempt=1;attempt<=MaxAttempts;attempt++)
            {
                lock(gate){if(!IsCurrent(session,request))return;}
                int errorCode=0;
                StartupAttempt result;
                try{result=LaunchOnce(session,sid!,request);}
                catch(COMException error){result=StartupAttempt.SchedulerUnavailable;errorCode=error.HResult;}
                catch(IOException error){result=StartupAttempt.WaitingForProfile;errorCode=error.HResult;}
                if(result==StartupAttempt.Canceled)return;
                if(!StartupSessionPolicy.ShouldRetry(result))
                {
                    Report($"{signal}: {result}.",result==StartupAttempt.Submitted?102:103,
                        result==StartupAttempt.InvalidTask?EventLogEntryType.Warning:EventLogEntryType.Information);
                    return;
                }
                string errorSuffix=errorCode==0?"":$" (0x{errorCode:X8})";
                if(attempt==MaxAttempts)
                {
                    Report($"{signal}: timed out after {MaxAttempts} attempts. Last state: {result}{errorSuffix}.",104,EventLogEntryType.Warning);
                    return;
                }
                if(previous!=result || previousError!=errorCode)
                    Report($"{signal}: retrying after {result}{errorSuffix}.",101);
                previous=result;
                previousError=errorCode;
                await Task.Delay(RetryDelay);
            }
        }
        catch(Exception error)
        {
            Report($"{signal}: launch aborted (0x{error.HResult:X8}).",104,EventLogEntryType.Warning);
        }
        finally
        {
            lock(gate){if(IsCurrent(session,request))pending.Remove(session);}
        }
    }

    private StartupAttempt LaunchOnce(int session,string sid,object request)
    {
        // On a new logon the session can exist before WTS can resolve its user.
        string? currentSid=SessionIdentity.UserSid(session);
        if(currentSid==null)return StartupAttempt.WaitingForIdentity;
        if(currentSid!=sid)return StartupAttempt.DifferentAccount;

        // Distinguish an unmounted hive from a user who has not opted in.
        var consent=ReadConsent(sid);
        if(consent!=StartupAttempt.Ready)return consent;

        object? scheduler=null,folder=null,task=null,definition=null,principal=null,running=null;
        try
        {
            scheduler=Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service")!);((dynamic)scheduler!).Connect();
            folder=((dynamic)scheduler).GetFolder(@"\MayBi");task=((dynamic)folder).GetTask("Startup-"+sid);
            definition=((dynamic)task).Definition;principal=((dynamic)definition).Principal;
            // Never run a replaced task under SYSTEM or an elevated principal.
            if(!StartupSessionPolicy.AllowedPrincipal(sid,(string)((dynamic)principal).UserId,(int)((dynamic)principal).LogonType,(int)((dynamic)principal).RunLevel))
                return StartupAttempt.InvalidTask;
            lock(gate)
            {
                if(!IsCurrent(session,request))return StartupAttempt.Canceled;
                // RunEx needs both flags when the explicit user is supplied as a SID.
                // InteractiveToken uses that signed-in user's token in the requested session.
                running=((dynamic)task).RunEx(null,TaskRunUseSessionId|TaskRunUserSid,session,sid);
                if(running==null)return StartupAttempt.SchedulerUnavailable;
                launched.Add(session);
                return StartupAttempt.Submitted;
            }
        }
        finally{Release(running);Release(principal);Release(definition);Release(task);Release(folder);Release(scheduler);}
    }

    private static StartupAttempt ReadConsent(string sid)
    {
        using var profile=Registry.Users.OpenSubKey(sid);
        using var optIn=profile?.OpenSubKey(@"Software\MayBi\Startup");
        return StartupSessionPolicy.Consent(profile!=null,optIn?.GetValue("Enabled"));
    }

    private void Report(string message,int eventId,EventLogEntryType type=EventLogEntryType.Information)
    {
        try{EventLog.WriteEntry(message,type,eventId);}
        catch(Exception error) when(error is InvalidOperationException or System.ComponentModel.Win32Exception or System.Security.SecurityException or UnauthorizedAccessException){}
    }

    private static void Release(object? item){if(item!=null && Marshal.IsComObject(item))Marshal.FinalReleaseComObject(item);}
}

internal enum StartupAttempt
{
    Ready, WaitingForIdentity, WaitingForProfile, SchedulerUnavailable, DifferentAccount,
    ConsentOff, InvalidTask, Canceled, Submitted
}

internal static class SessionIdentity
{
    [DllImport("kernel32.dll")] internal static extern uint WTSGetActiveConsoleSessionId();
    [DllImport("wtsapi32.dll",EntryPoint="WTSQuerySessionInformationW",CharSet=CharSet.Unicode,SetLastError=true)]
    [return:MarshalAs(UnmanagedType.Bool)] private static extern bool Query(IntPtr server,int session,int information,out IntPtr buffer,out int bytes);
    [DllImport("wtsapi32.dll")] private static extern void WTSFreeMemory(IntPtr buffer);
    private static string? Read(int session,int kind)
    {
        if(!Query(IntPtr.Zero,session,kind,out var buffer,out _))return null;
        try{return Marshal.PtrToStringUni(buffer);}finally{WTSFreeMemory(buffer);}
    }
    internal static string? UserSid(int session)
    {
        string? name=Read(session,5),domain=Read(session,7);
        if(string.IsNullOrWhiteSpace(name))return null;
        try{return ((System.Security.Principal.SecurityIdentifier)new System.Security.Principal.NTAccount(domain??"",name).Translate(typeof(System.Security.Principal.SecurityIdentifier))).Value;}
        catch(System.Security.Principal.IdentityNotMappedException){return null;}
    }
}
internal static class StartupSessionPolicy
{
    // Newer Windows versions can deliver this notification even though .NET's
    // SessionChangeReason enum does not name it.
    private const SessionChangeReason SessionDesktopReady=(SessionChangeReason)0xF;

    internal static string? LaunchSignal(SessionChangeReason reason)=>reason switch
    {
        SessionChangeReason.SessionLogon=>"SessionLogon",
        SessionChangeReason.ConsoleConnect=>"ConsoleConnect",
        SessionChangeReason.RemoteConnect=>"RemoteConnect",
        SessionDesktopReady=>"SessionDesktopReady",
        _=>null
    };

    internal static StartupAttempt Consent(bool profileLoaded,object? enabled)
    {
        if(!profileLoaded)return StartupAttempt.WaitingForProfile;
        return enabled is int value && value==1?StartupAttempt.Ready:StartupAttempt.ConsentOff;
    }

    internal static bool ShouldRetry(StartupAttempt attempt)=>attempt is
        StartupAttempt.WaitingForIdentity or StartupAttempt.WaitingForProfile or StartupAttempt.SchedulerUnavailable;

    internal static bool Allowed(int session,string? sid)=>session>0 && sid!=null && System.Text.RegularExpressions.Regex.IsMatch(sid,@"\AS-1-5-21-(?:[0-9]+-){3}[0-9]+\z");
    internal static bool AllowedPrincipal(string expectedSid,string? principalId,int logonType,int runLevel)
    {
        if(logonType!=3 || runLevel!=0 || string.IsNullOrWhiteSpace(principalId))return false;
        try
        {
            // Task Scheduler may expose the task's principal as an account name.
            var principalSid=principalId.StartsWith("S-",StringComparison.OrdinalIgnoreCase)
                ? new SecurityIdentifier(principalId)
                : (SecurityIdentifier)new NTAccount(principalId).Translate(typeof(SecurityIdentifier));
            return principalSid.Value==expectedSid;
        }
        catch(ArgumentException){return false;}
        catch(IdentityNotMappedException){return false;}
    }
    internal static void Tests()
    {
        if(Allowed(0,"S-1-5-21-1-2-3-1001") || Allowed(1,"S-1-5-18") || Allowed(1,null) || !Allowed(2,"S-1-5-21-1-2-3-1001"))throw new Exception("Session policy failed");
        const string sid="S-1-5-21-1-2-3-1001";
        if(!AllowedPrincipal(sid,sid,3,0) || AllowedPrincipal(sid,"S-1-5-18",3,0) || AllowedPrincipal(sid,sid,5,0) || AllowedPrincipal(sid,sid,3,1))throw new Exception("Principal policy failed");
        using var identity=WindowsIdentity.GetCurrent();
        string currentSid=identity.User?.Value??throw new Exception("Missing current Windows SID");
        if(!AllowedPrincipal(currentSid,identity.Name,3,0))
            throw new Exception("The account name must be accepted when it resolves to the expected SID");
        if(AllowedPrincipal(sid,identity.Name,3,0) ||
            AllowedPrincipal(sid,"S-1-5-invalid",3,0) ||
            AllowedPrincipal(sid,new string('x',513),3,0) ||
            AllowedPrincipal(sid,null,3,0))
            throw new Exception("Different and invalid task principals must be rejected");
        if(Consent(false,null)!=StartupAttempt.WaitingForProfile ||
            Consent(true,null)!=StartupAttempt.ConsentOff || Consent(true,"1")!=StartupAttempt.ConsentOff ||
            Consent(true,0)!=StartupAttempt.ConsentOff || Consent(true,1)!=StartupAttempt.Ready ||
            !ShouldRetry(StartupAttempt.WaitingForIdentity) || !ShouldRetry(StartupAttempt.WaitingForProfile) ||
            !ShouldRetry(StartupAttempt.SchedulerUnavailable) || ShouldRetry(StartupAttempt.DifferentAccount) ||
            ShouldRetry(StartupAttempt.ConsentOff))
            throw new Exception("Early logon is retried only for missing session, profile, or scheduler readiness");
        if(LaunchSignal(SessionChangeReason.SessionLogon)!="SessionLogon" ||
            LaunchSignal(SessionChangeReason.ConsoleConnect)!="ConsoleConnect" ||
            LaunchSignal(SessionChangeReason.RemoteConnect)!="RemoteConnect" ||
            LaunchSignal((SessionChangeReason)0xF)!="SessionDesktopReady" ||
            LaunchSignal(SessionChangeReason.SessionUnlock)!=null)
            throw new Exception("Startup session notification policy failed");
        Console.WriteLine("PASS: raw SID and matching account name accepted; session 0, SYSTEM, missing or invalid identity, different account, service logon and elevated task rejected. Session notifications and bounded-retry decisions verified. No service, task or registry was changed.");
    }
}
