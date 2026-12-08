using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.ServiceProcess;
using System.Windows.Threading;
using Microsoft.Win32;

namespace MayBi;

// What a game session changed, written to disk before each change so that a crash or a power cut
// still leaves enough to put Windows back on the next start.
public sealed class GameBoostJournal
{
    public List<GameBoostRegistryValue> Registry {get;set;}=new();
    public string? PowerScheme {get;set;}
    public List<string> StoppedServices {get;set;}=new();
    public List<string> ClosedApps {get;set;}=new();
    public string? OneDrivePath {get;set;}
    public int GameProcess {get;set;}
    public long GameStarted {get;set;}
    public int? GamePriority {get;set;}
    public bool? ClientAnimation {get;set;}
    public int? WindowAnimation {get;set;}
    public int[]? Mouse {get;set;}
    public bool Empty=>Registry.Count==0&&PowerScheme==null&&StoppedServices.Count==0&&ClosedApps.Count==0&&OneDrivePath==null
        &&GamePriority==null&&ClientAnimation==null&&WindowAnimation==null&&Mouse==null;
}

// One registry value as it was: Value null means it did not exist and is deleted again.
public sealed record GameBoostRegistryValue(string Key,string Name,int? Value);

// The Windows side of game mode, kept behind an interface so checks never touch the real system.
internal interface IGameBoostSystem
{
    int? ReadDword(string key,string name);
    void WriteDword(string key,string name,int? value);
    string? ActivePowerScheme();
    bool SetPowerScheme(string scheme);
    bool ServiceRunning(string name);
    bool StopService(string name);
    void StartService(string name);
    IReadOnlyList<(string Name,string Path)> RunningApps(IEnumerable<string> names);
    bool CloseApp(string name);
    void OpenApp(string path,string arguments="");
    string? OneDrive();
    void StopOneDrive(string path);
    int? Priority(int process,long started);
    void SetPriority(int process,long started,int priority);
    long Started(int process);
    bool TrimStandby();
    bool? ClientAnimation {get;set;}
    int? WindowAnimation {get;set;}
    int[]? Mouse {get;set;}
    void BroadcastTheme();
    bool Elevated {get;}
}

internal sealed class GameBoost:IDisposable
{
    internal const string GameBarKey=@"Software\Microsoft\GameBar",GameConfigKey=@"System\GameConfigStore",
        CaptureKey=@"Software\Microsoft\Windows\CurrentVersion\GameDVR",ToastKey=@"Software\Microsoft\Windows\CurrentVersion\PushNotifications",
        ThemeKey=@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    internal const string HighPerformance="8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c";
    
    private readonly IGameBoostSystem system;
    private readonly Func<GameBoostJournal?> load;
    private readonly Action<GameBoostJournal?> save;
    private GameBoostJournal? journal;
    internal bool Active=>journal!=null;
    // What the last session did or could not do, for the settings page.
    internal IReadOnlyList<string> Notes=>notes;
    private readonly List<string> notes=new();

    internal GameBoost(IGameBoostSystem system,Func<GameBoostJournal?> load,Action<GameBoostJournal?> save)
    {
        this.system=system;this.load=load;this.save=save;
    }

    // A journal left by a session that never ended (crash, power cut) is played back first.
    internal void Recover()
    {
        if(load() is {} left&&!left.Empty){journal=left;Restore();}
        else save(null);
    }

    internal void Begin(Settings s,int gameProcess)
    {
        if(journal!=null)return;
        notes.Clear();
        journal=new GameBoostJournal();
        Persist();
        if(s.GameBoostWindowsGameMode)Set(GameBarKey,"AutoGameModeEnabled",1);
        if(s.GameBoostNoBackgroundRecording){Set(GameConfigKey,"GameDVR_Enabled",0);Set(CaptureKey,"AppCaptureEnabled",0);}
        if(s.GameBoostDoNotDisturb)Set(ToastKey,"ToastEnabled",0);
        if(s.GameBoostNoTransparency)
        {
            Set(ThemeKey,"EnableTransparency",0);
            journal.ClientAnimation=system.ClientAnimation;journal.WindowAnimation=system.WindowAnimation;Persist();
            system.ClientAnimation=false;system.WindowAnimation=0;system.BroadcastTheme();
        }
        if(s.GameBoostNoPointerPrecision&&system.Mouse is {Length:3} mouse&&mouse[2]!=0)
        {
            journal.Mouse=mouse;Persist();system.Mouse=[0,0,0];
        }
        if(s.GameBoostHighPerformancePower&&system.ActivePowerScheme() is {} scheme&&!scheme.Equals(HighPerformance,StringComparison.OrdinalIgnoreCase))
        {
            journal.PowerScheme=scheme;Persist();
            if(!system.SetPowerScheme(HighPerformance)){journal.PowerScheme=null;Persist();notes.Add("This PC has no High performance power plan.");}
        }
        if(s.GameBoostHighPriority&&gameProcess>0&&system.Priority(gameProcess,system.Started(gameProcess)) is {} priority&&priority<HighPriority)
        {
            journal.GameProcess=gameProcess;journal.GameStarted=system.Started(gameProcess);journal.GamePriority=priority;Persist();
            system.SetPriority(gameProcess,journal.GameStarted,HighPriority);
        }
        if(s.GameBoostPauseIndexing)Stop("WSearch");
        if(s.GameBoostPauseUpdates)Stop("wuauserv");
        if(s.GameBoostPauseOneDrive&&system.OneDrive() is {} oneDrive)
        {
            journal.OneDrivePath=oneDrive;Persist();system.StopOneDrive(oneDrive);
        }
        if(s.GameBoostCloseApps)
        {
            string? game=gameProcess>0?GameName(gameProcess):null;
            foreach(var (name,path) in system.RunningApps(s.GameBoostApps.Where(n=>GameBoostPolicy.MayClose(n,game))))
                if(system.CloseApp(name)){journal.ClosedApps.Add(path);Persist();}
        }
        if(s.GameBoostTrimStandby&&!system.TrimStandby())notes.Add("Clearing standby memory needs administrator rights.");
        Persist();
    }

    internal const int HighPriority=128;

    private static string? GameName(int process)
    {
        try{using var p=Process.GetProcessById(process);return p.ProcessName;}catch(Exception ex) when(ex is ArgumentException or InvalidOperationException or Win32Exception){return null;}
    }

    private void Set(string key,string name,int value)
    {
        int? was=system.ReadDword(key,name);
        if(was==value)return;
        journal!.Registry.Add(new(key,name,was));Persist();
        system.WriteDword(key,name,value);
    }

    private void Stop(string service)
    {
        if(!system.ServiceRunning(service))return;
        if(!system.Elevated){notes.Add(service=="WSearch"?"Pausing search indexing needs administrator rights.":"Pausing Windows Update needs administrator rights.");return;}
        journal!.StoppedServices.Add(service);Persist();
        if(!system.StopService(service)){journal.StoppedServices.Remove(service);Persist();}
    }

    // Everything goes back in reverse order; one failing step never stops the rest.
    internal void Restore()
    {
        if(journal is not {} done)return;
        void Try(Action step){try{step();}catch(Exception ex) when(ex is not OutOfMemoryException){Trace.WriteLine(ex);}}
        foreach(string path in Enumerable.Reverse(done.ClosedApps))Try(()=>system.OpenApp(path));
        if(done.OneDrivePath is {} oneDrive)Try(()=>system.OpenApp(oneDrive,"/background"));
        foreach(string service in Enumerable.Reverse(done.StoppedServices))Try(()=>system.StartService(service));
        if(done.GamePriority is {} priority)Try(()=>system.SetPriority(done.GameProcess,done.GameStarted,priority));
        if(done.PowerScheme is {} scheme)Try(()=>system.SetPowerScheme(scheme));
        if(done.Mouse is {} mouse)Try(()=>system.Mouse=mouse);
        bool theme=done.Registry.Any(r=>r.Key==ThemeKey)||done.ClientAnimation!=null||done.WindowAnimation!=null;
        if(done.ClientAnimation is {} client)Try(()=>system.ClientAnimation=client);
        if(done.WindowAnimation is {} window)Try(()=>system.WindowAnimation=window);
        foreach(var value in Enumerable.Reverse(done.Registry))Try(()=>system.WriteDword(value.Key,value.Name,value.Value));
        if(theme)Try(system.BroadcastTheme);
        journal=null;
        save(null);
    }

    private void Persist()=>save(journal);

    public void Dispose()=>Restore();
}

// Watches the foreground: a game (or any fullscreen app MayBi hides for) starts a session after a
// short settle, and the session ends a little after the game leaves the front or the mode turns off.
internal sealed class GameBoostRuntime:IDisposable
{
    private readonly App app;
    internal readonly GameBoost Boost;
    private readonly DispatcherTimer settle=new(){Interval=TimeSpan.FromSeconds(3)};
    private readonly DispatcherTimer leave=new(){Interval=TimeSpan.FromSeconds(8)};
    private VisibilitySnapshot? pending;
    private bool disposed;

    internal GameBoostRuntime(App app)
    {
        this.app=app;
        Boost=new GameBoost(new WindowsGameBoostSystem(),()=>app.Store.Load<GameBoostJournal>(JournalFile),
            journal=>app.Store.Save(JournalFile,journal??new GameBoostJournal()));
        Boost.Recover();
        var visibility=VisibilityCoordinator.For(app);
        visibility.Changed+=Changed;
        app.SettingsChanged+=SettingsChanged;
        app.Exit+=(_,_)=>Dispose();
        settle.Tick+=(_,_)=>{settle.Stop();if(pending is {} snapshot&&Playing(snapshot))Start(snapshot);};
        leave.Tick+=(_,_)=>{leave.Stop();if(!Playing(VisibilityCoordinator.For(app).Current))End();};
    }

    private const string JournalFile="game-boost-restore";
    internal bool HoldsMayBiStill=>Boost.Active&&app.Settings.GameBoostStopMayBiMotion;

    private bool Playing(VisibilitySnapshot snapshot)
    {
        if(!app.Settings.GameBoostEnabled)return false;
        string? process=null;
        if(app.Settings.GameBoostGames.Count>0&&snapshot.ExternalForeground!=IntPtr.Zero)
        {
            GetWindowThreadProcessId(snapshot.ExternalForeground,out uint id);
            try{using var p=System.Diagnostics.Process.GetProcessById((int)id);process=p.ProcessName;}
            catch(Exception ex) when(ex is ArgumentException or InvalidOperationException){}
        }
        return GameBoostPolicy.Starts(app.Settings,snapshot.Eligible&&(snapshot.Game||snapshot.FullscreenManaged),process);
    }

    private void Changed(VisibilitySnapshot snapshot)
    {
        if(disposed)return;
        if(Playing(snapshot))
        {
            leave.Stop();
            if(!Boost.Active){pending=snapshot;if(!settle.IsEnabled)settle.Start();}
        }
        else
        {
            settle.Stop();
            if(Boost.Active&&!leave.IsEnabled)leave.Start();
        }
    }

    private void SettingsChanged()
    {
        if(!app.Settings.GameBoostEnabled&&Boost.Active){leave.Stop();End();}
    }

    private void End()
    {
        Boost.Restore();
        app.SetGameForegroundPaused(app.Settings.VideoModeEnabled||VisibilityCoordinator.For(app).Current.PauseBackgroundWork);
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]private static extern uint GetWindowThreadProcessId(IntPtr window,out uint process);

    private void Start(VisibilitySnapshot snapshot)
    {
        GetWindowThreadProcessId(snapshot.RuleWindow!=IntPtr.Zero?snapshot.RuleWindow:snapshot.ExternalForeground,out uint process);
        Boost.Begin(app.Settings,(int)process);
        if(app.Settings.GameBoostStopMayBiMotion)app.SetGameForegroundPaused(true);
    }

    public void Dispose()
    {
        if(disposed)return;disposed=true;
        settle.Stop();leave.Stop();
        Boost.Restore();
    }
}

internal sealed class WindowsGameBoostSystem:IGameBoostSystem
{
    public int? ReadDword(string key,string name)
    {
        using var k=Registry.CurrentUser.OpenSubKey(key);
        return k?.GetValue(name) is int value?value:null;
    }

    public void WriteDword(string key,string name,int? value)
    {
        using var k=Registry.CurrentUser.CreateSubKey(key,true);
        if(value is {} v)k.SetValue(name,v,RegistryValueKind.DWord);
        else k.DeleteValue(name,false);
    }

    [DllImport("powrprof.dll")]private static extern uint PowerGetActiveScheme(IntPtr root,out IntPtr scheme);
    [DllImport("powrprof.dll")]private static extern uint PowerSetActiveScheme(IntPtr root,ref Guid scheme);
    [DllImport("kernel32.dll")]private static extern IntPtr LocalFree(IntPtr memory);

    public string? ActivePowerScheme()
    {
        if(PowerGetActiveScheme(IntPtr.Zero,out var pointer)!=0||pointer==IntPtr.Zero)return null;
        try{return Marshal.PtrToStructure<Guid>(pointer).ToString();}finally{LocalFree(pointer);}
    }

    public bool SetPowerScheme(string scheme)=>Guid.TryParse(scheme,out var guid)&&PowerSetActiveScheme(IntPtr.Zero,ref guid)==0;

    public bool ServiceRunning(string name)
    {
        try{using var service=new ServiceController(name);return service.Status==ServiceControllerStatus.Running;}
        catch(Exception ex) when(ex is InvalidOperationException or Win32Exception){return false;}
    }

    public bool StopService(string name)
    {
        try
        {
            using var service=new ServiceController(name);
            if(!service.CanStop)return false;
            service.Stop();service.WaitForStatus(ServiceControllerStatus.Stopped,TimeSpan.FromSeconds(10));
            return true;
        }
        catch(Exception ex) when(ex is InvalidOperationException or Win32Exception or System.ServiceProcess.TimeoutException){return false;}
    }

    public void StartService(string name)
    {
        using var service=new ServiceController(name);
        if(service.Status is ServiceControllerStatus.Stopped or ServiceControllerStatus.StopPending)service.Start();
    }

    public IReadOnlyList<(string Name,string Path)> RunningApps(IEnumerable<string> names)
    {
        var found=new List<(string,string)>();
        foreach(string name in names)
            foreach(var process in Process.GetProcessesByName(name))
                using(process)
                {
                    try{if(process.MainWindowHandle!=IntPtr.Zero&&process.MainModule?.FileName is {} path){found.Add((name,path));break;}}
                    catch(Exception ex) when(ex is Win32Exception or InvalidOperationException){}
                }
        return found;
    }

    // Closing asks the app to close its window, as the user would; nothing is killed.
    public bool CloseApp(string name)
    {
        bool closed=false;
        foreach(var process in Process.GetProcessesByName(name))
            using(process)
            {
                try{if(process.MainWindowHandle!=IntPtr.Zero)closed|=process.CloseMainWindow();}
                catch(InvalidOperationException){}
            }
        return closed;
    }

    public void OpenApp(string path,string arguments="")
    {
        if(!File.Exists(path))return;
        Process.Start(new ProcessStartInfo(path,arguments){UseShellExecute=true})?.Dispose();
    }

    public string? OneDrive()
    {
        foreach(var process in Process.GetProcessesByName("OneDrive"))
            using(process)
            {
                try{if(process.MainModule?.FileName is {} path)return path;}
                catch(Exception ex) when(ex is Win32Exception or InvalidOperationException){}
            }
        return null;
    }

    public void StopOneDrive(string path)=>Process.Start(new ProcessStartInfo(path,"/shutdown"){UseShellExecute=true})?.Dispose();

    public long Started(int process)
    {
        try{using var p=Process.GetProcessById(process);return p.StartTime.ToFileTimeUtc();}
        catch(Exception ex) when(ex is ArgumentException or InvalidOperationException or Win32Exception){return 0;}
    }

    // The process must be the same one that started the session, not a later one with a reused id.
    public int? Priority(int process,long started)
    {
        try{using var p=Process.GetProcessById(process);return started!=0&&p.StartTime.ToFileTimeUtc()!=started?null:(int)p.PriorityClass;}
        catch(Exception ex) when(ex is ArgumentException or InvalidOperationException or Win32Exception){return null;}
    }

    public void SetPriority(int process,long started,int priority)
    {
        try{using var p=Process.GetProcessById(process);if(started==0||p.StartTime.ToFileTimeUtc()==started)p.PriorityClass=(ProcessPriorityClass)priority;}
        catch(Exception ex) when(ex is ArgumentException or InvalidOperationException or Win32Exception){}
    }

    [DllImport("ntdll.dll")]private static extern int NtSetSystemInformation(int infoClass,ref int info,int length);
    [DllImport("advapi32.dll",SetLastError=true)]private static extern bool OpenProcessToken(IntPtr process,uint access,out IntPtr token);
    [DllImport("advapi32.dll",SetLastError=true,CharSet=CharSet.Unicode)]private static extern bool LookupPrivilegeValue(string? system,string name,out long luid);
    [DllImport("advapi32.dll",SetLastError=true)]private static extern bool AdjustTokenPrivileges(IntPtr token,bool disableAll,ref TokenPrivilege state,int length,IntPtr previous,IntPtr returned);
    [DllImport("kernel32.dll")]private static extern bool CloseHandle(IntPtr handle);
    [StructLayout(LayoutKind.Sequential,Pack=4)]private struct TokenPrivilege{public int Count;public long Luid;public int Attributes;}

    // The standby list is cleared once, before play; Windows refills it as it needs.
    public bool TrimStandby()
    {
        if(!Elevated)return false;
        if(!OpenProcessToken(Process.GetCurrentProcess().Handle,0x28,out var token))return false;
        try
        {
            if(!LookupPrivilegeValue(null,"SeProfileSingleProcessPrivilege",out long luid))return false;
            var state=new TokenPrivilege{Count=1,Luid=luid,Attributes=2};
            if(!AdjustTokenPrivileges(token,false,ref state,0,IntPtr.Zero,IntPtr.Zero))return false;
            int command=4;
            return NtSetSystemInformation(80,ref command,sizeof(int))==0;
        }
        finally{CloseHandle(token);}
    }

    [DllImport("user32.dll",SetLastError=true)]private static extern bool SystemParametersInfo(uint action,uint param,ref int value,uint update);
    [DllImport("user32.dll",SetLastError=true)]private static extern bool SystemParametersInfo(uint action,uint param,int[] value,uint update);
    [DllImport("user32.dll",SetLastError=true)]private static extern bool SystemParametersInfo(uint action,uint param,ref AnimationInfo value,uint update);
    [DllImport("user32.dll",SetLastError=true)]private static extern bool SystemParametersInfo(uint action,uint param,IntPtr value,uint update);
    [StructLayout(LayoutKind.Sequential)]private struct AnimationInfo{public uint Size;public int MinAnimate;}
    // Changes are announced but not written to the user profile, so a crash leaves nothing behind after sign-in.
    private const uint Announce=2;

    public bool? ClientAnimation
    {
        get{int value=0;return SystemParametersInfo(0x1042,0,ref value,0)?value!=0:null;}
        set{if(value is {} on)SystemParametersInfo(0x1043,0,on?(IntPtr)1:IntPtr.Zero,Announce);}
    }

    public int? WindowAnimation
    {
        get{var info=new AnimationInfo{Size=(uint)Marshal.SizeOf<AnimationInfo>()};return SystemParametersInfo(0x48,info.Size,ref info,0)?info.MinAnimate:null;}
        set{if(value is {} on){var info=new AnimationInfo{Size=(uint)Marshal.SizeOf<AnimationInfo>(),MinAnimate=on};SystemParametersInfo(0x49,info.Size,ref info,Announce);}}
    }

    public int[]? Mouse
    {
        get{var values=new int[3];return SystemParametersInfo(0x3,0,values,0)?values:null;}
        set{if(value is {Length:3})SystemParametersInfo(0x4,0,value,Announce);}
    }

    [DllImport("user32.dll",CharSet=CharSet.Unicode)]private static extern IntPtr SendMessageTimeout(IntPtr window,uint message,IntPtr wParam,string lParam,uint flags,uint timeout,out IntPtr result);
    public void BroadcastTheme()=>SendMessageTimeout((IntPtr)0xFFFF,0x1A,IntPtr.Zero,"ImmersiveColorSet",2,1000,out _);

    public bool Elevated
    {
        get{using var identity=WindowsIdentity.GetCurrent();return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);}
    }
}
