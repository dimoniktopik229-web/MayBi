using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.ServiceProcess;
using System.Threading;
using System.Threading.Tasks;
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
    // One entry for every copy that closed, so a program that ran twice stands here twice.
    public List<string> ClosedApps {get;set;}=new();
    // Copies of those programs that asked about unsaved work and kept running; files of earlier versions have none.
    public List<GameBoostApp> StayedApps {get;set;}=new();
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

// One running copy of a program. The start time tells it from a later process with the same id.
public sealed record GameBoostApp(string Name,string Path,int Id,long Started);

// The Windows side of game mode, kept behind an interface so checks never touch the real system.
internal interface IGameBoostSystem
{
    int? ReadDword(string key,string name);
    void WriteDword(string key,string name,int? value);
    string? ActivePowerScheme();
    bool SetPowerScheme(string scheme);
    bool ServiceRunning(string name);
    bool StopService(string name);
    // True once the service runs again or has nothing to come back to; false or an exception leaves it for the next try.
    bool StartService(string name);
    // Every copy with a window, each on its own.
    IReadOnlyList<GameBoostApp> RunningApps(IEnumerable<string> names);
    // True once this copy is off the screen, false when it asks something and stays, null when it was gone before it was asked.
    bool? CloseApp(GameBoostApp app);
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
    // What earlier sessions changed and Windows has not confirmed as put back yet. It stays in the file next to
    // the running session's journal until then, so quitting, a crash or a new game never loses it.
    private GameBoostJournal owed=new();
    // Slow steps finish on a worker and strike their own entry off, also while the interface waits in Settle.
    private readonly object gate=new();
    internal bool Active=>journal!=null;
    // How many things the running session changed, counted from its journal.
    internal int Changes=>journal is {} j?j.Registry.Count+j.StoppedServices.Count+j.ClosedApps.Count+(j.PowerScheme!=null?1:0)
        +(j.OneDrivePath!=null?1:0)+(j.GamePriority!=null?1:0)+(j.Mouse!=null?1:0)+(j.ClientAnimation!=null||j.WindowAnimation!=null?1:0):0;
    // What the last session did or could not do, for the settings page.
    internal IReadOnlyList<string> Notes=>notes;
    private readonly List<string> notes=new();
    // Stopping a Windows service can take up to ten seconds and clearing standby memory a few more.
    // With background on, those steps run one after another on a worker so the screen never freezes;
    // their results come back on the thread that made the GameBoost. Checks run them inline.
    private readonly bool background;
    private readonly SynchronizationContext? home;
    private Task slow=Task.CompletedTask;

    internal GameBoost(IGameBoostSystem system,Func<GameBoostJournal?> load,Action<GameBoostJournal?> save,bool background=false)
    {
        this.system=system;this.load=load;this.save=save;this.background=background;
        home=background?SynchronizationContext.Current:null;
    }

    // Runs a slow Windows step after the ones queued before it, then reports back where the GameBoost lives.
    private void Slow(Func<bool> work,Action<bool>? done=null)
    {
        bool Run()=>Attempt(work);
        if(!background){bool ok=Run();done?.Invoke(ok);return;}
        slow=slow.ContinueWith(previous=>
        {
            bool ok=Run();
            if(done==null)return;
            if(home!=null)home.Post(state=>done(ok),null);else done(ok);
        },CancellationToken.None,TaskContinuationOptions.None,TaskScheduler.Default);
    }

    private static bool Attempt(Func<bool> step){try{return step();}catch(Exception ex) when(ex is not OutOfMemoryException){Trace.WriteLine(ex);return false;}}
    private static bool Attempt(Action step)=>Attempt(()=>{step();return true;});

    // Waits for queued service steps, so services stopped for a game are started again before MayBi exits.
    internal bool Settle(TimeSpan limit)
    {
        try{return slow.Wait(limit);}catch(AggregateException){return true;}
    }

    // A journal left by a session that never ended (crash, power cut) is played back first.
    internal void Recover()
    {
        if(load() is {} left)owed=left;
        PutBack();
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
            Write(()=>{journal.ClientAnimation=system.ClientAnimation;journal.WindowAnimation=system.WindowAnimation;});
            system.ClientAnimation=false;system.WindowAnimation=0;system.BroadcastTheme();
        }
        if(s.GameBoostNoPointerPrecision&&system.Mouse is {Length:3} mouse&&mouse[2]!=0)
        {
            Write(()=>journal.Mouse=mouse);system.Mouse=[0,0,0];
        }
        if(s.GameBoostHighPerformancePower&&system.ActivePowerScheme() is {} scheme&&!scheme.Equals(HighPerformance,StringComparison.OrdinalIgnoreCase))
        {
            Write(()=>journal.PowerScheme=scheme);
            if(!system.SetPowerScheme(HighPerformance)){Write(()=>journal.PowerScheme=null);notes.Add("This PC has no High performance power plan.");}
        }
        if(s.GameBoostHighPriority&&gameProcess>0)
        {
            // A game started as administrator (often one with anti-cheat) cannot be read or changed from a normal-rights MayBi.
            long started=system.Started(gameProcess);
            if(system.Priority(gameProcess,started) is {} priority)
            {
                if(BelowHigh(priority))
                {
                    Write(()=>{journal.GameProcess=gameProcess;journal.GameStarted=started;journal.GamePriority=priority;});
                    system.SetPriority(gameProcess,started,HighPriority);
                }
            }
            else if(!system.Elevated)notes.Add("The game runs as administrator, so its priority needs administrator rights too.");
        }
        if(s.GameBoostPauseIndexing)Stop("WSearch");
        if(s.GameBoostPauseUpdates)Stop("wuauserv");
        if(s.GameBoostPauseOneDrive&&system.OneDrive() is {} oneDrive)
        {
            Write(()=>journal.OneDrivePath=oneDrive);system.StopOneDrive(oneDrive);
        }
        if(s.GameBoostCloseApps)
        {
            string? game=gameProcess>0?GameName(gameProcess):null;
            foreach(var app in system.RunningApps(s.GameBoostApps.Where(n=>GameBoostPolicy.MayClose(n,game))))
            {
                // A copy with unsaved work asks its own question and stays open: it is not closed, and nothing is opened for it later.
                var session=journal;
                Write(()=>session.ClosedApps.Add(app.Path));
                Slow(()=>
                {
                    bool? closed=false;
                    try{closed=system.CloseApp(app);}
                    finally
                    {
                        // The game may be over by now; what its session closed is then owed.
                        if(closed!=true)Write(()=>
                        {
                            var held=journal==session?session:owed;
                            held.ClosedApps.Remove(app.Path);if(closed==false)held.StayedApps.Add(app);
                        });
                    }
                    return closed!=false;
                },ok=>{if(!ok&&journal==session&&!notes.Contains(StillOpen))notes.Add(StillOpen);});
            }
        }
        if(s.GameBoostTrimStandby)
        {
            if(!system.Elevated)notes.Add("Clearing standby memory needs administrator rights.");
            else{var session=journal;Slow(system.TrimStandby,ok=>{if(!ok&&journal==session)notes.Add("Could not clear standby memory.");});}
        }
        Persist();
    }

    internal const int HighPriority=(int)ProcessPriorityClass.High;
    // Windows' codes for these classes do not rise with the class (BelowNormal is 16384), so they are named, never compared.
    internal static bool BelowHigh(int priority)=>(ProcessPriorityClass)priority is ProcessPriorityClass.Idle or ProcessPriorityClass.BelowNormal or ProcessPriorityClass.Normal or ProcessPriorityClass.AboveNormal;
    internal const string StillOpen="An app asks about unsaved work, so it stays open.";

    private static string? GameName(int process)
    {
        try{using var p=Process.GetProcessById(process);return p.ProcessName;}catch(Exception ex) when(ex is ArgumentException or InvalidOperationException or Win32Exception){return null;}
    }

    private void Set(string key,string name,int value)
    {
        int? was=system.ReadDword(key,name);
        if(was==value)return;
        Write(()=>journal!.Registry.Add(new(key,name,was)));
        system.WriteDword(key,name,value);
    }

    private void Stop(string service)
    {
        if(!system.ServiceRunning(service))return;
        bool search=service=="WSearch";
        if(!system.Elevated){notes.Add(search?"Pausing search indexing needs administrator rights.":"Pausing Windows Update needs administrator rights.");return;}
        // Written down before the stop is asked for, so a crash mid-stop still starts the service again.
        var session=journal!;
        Write(()=>session.StoppedServices.Add(service));
        // A stop that ran out of time is still on its way in Windows: a service that no longer runs counts as stopped, so it is started again.
        Slow(()=>Attempt(()=>system.StopService(service))||!system.ServiceRunning(service),ok=>
        {
            if(ok||journal!=session)return;
            Write(()=>session.StoppedServices.Remove(service));
            notes.Add(search?"Could not pause search indexing.":"Could not pause Windows Update.");
        });
    }

    // Everything goes back in reverse order; one failing step never stops the rest.
    internal void Restore()
    {
        if(journal is not {} done)return;
        lock(gate){owed=Merge(owed,done);journal=null;}
        PutBack();
    }

    // Works through what is owed. Only a confirmed step is struck off and saved; the rest stays for the next try.
    private void PutBack()
    {
        GameBoostJournal left;lock(gate)left=Merge(owed,new());
        // Opening waits behind a close still in progress.
        foreach(string path in Enumerable.Reverse(left.ClosedApps).Distinct(StringComparer.OrdinalIgnoreCase))Slow(()=>
        {
            bool Same(string other)=>other.Equals(path,StringComparison.OrdinalIgnoreCase);
            int closed;lock(gate)closed=owed.ClosedApps.Count(Same);
            if(closed==0)return true;   // an earlier try has opened it meanwhile
            var running=system.RunningApps([Path.GetFileNameWithoutExtension(path)]);
            // Copies that are on the screen again need no other one. A copy that never closed is not one of those.
            int missing;lock(gate)missing=closed-running.Count(app=>Same(app.Path)&&!owed.StayedApps.Any(stayed=>stayed.Id==app.Id&&stayed.Started==app.Started));
            for(int count=closed;count>0;count--)
            {
                if(count<=missing)system.OpenApp(path);
                Write(()=>owed.ClosedApps.RemoveAt(owed.ClosedApps.FindIndex(Same)));
            }
            return true;
        });
        bool oneDrive=left.OneDrivePath is not {} client||Attempt(()=>system.OpenApp(client,"/background"));
        // Starting waits behind any stop still in progress, so a short game never leaves a service off.
        foreach(string service in Enumerable.Reverse(left.StoppedServices))Slow(()=>
        {
            lock(gate)if(!owed.StoppedServices.Contains(service))return true;
            if(!system.StartService(service))return false;
            Write(()=>owed.StoppedServices.Remove(service));return true;
        });
        if(left.GamePriority is {} priority)Attempt(()=>system.SetPriority(left.GameProcess,left.GameStarted,priority));
        bool power=left.PowerScheme is not {} scheme||Attempt(()=>system.SetPowerScheme(scheme));
        bool mouse=left.Mouse is not {} pointer||Attempt(()=>system.Mouse=pointer);
        bool theme=left.Registry.Any(r=>r.Key==ThemeKey)||left.ClientAnimation!=null||left.WindowAnimation!=null;
        bool clientAnimation=left.ClientAnimation is not {} controls||Attempt(()=>system.ClientAnimation=controls);
        bool windowAnimation=left.WindowAnimation is not {} windows||Attempt(()=>system.WindowAnimation=windows);
        var values=Enumerable.Reverse(left.Registry).Where(value=>Attempt(()=>system.WriteDword(value.Key,value.Name,value.Value))).ToArray();
        if(theme)Attempt(system.BroadcastTheme);
        Write(()=>
        {
            owed.GamePriority=null;   // a priority ends with its game, there is nothing to try again later
            if(oneDrive)owed.OneDrivePath=null;
            if(power)owed.PowerScheme=null;
            if(mouse)owed.Mouse=null;
            if(clientAnimation)owed.ClientAnimation=null;
            if(windowAnimation)owed.WindowAnimation=null;
            owed.Registry.RemoveAll(values.Contains);
        });
    }

    // What two sessions leave to put back, the older one first. A value the newer session wrote down is how things
    // stood before its game, so it wins; only the animations are written down without a look at who switched them off.
    private static GameBoostJournal Merge(GameBoostJournal older,GameBoostJournal newer)
    {
        var game=newer.GamePriority!=null?newer:older;
        var again=newer.ClosedApps.ToList();
        List<string> closed=[..older.ClosedApps.Where(path=>!again.Remove(path)),..newer.ClosedApps];
        return new()
        {
            Registry=[..older.Registry.Where(o=>!newer.Registry.Any(n=>n.Key==o.Key&&n.Name==o.Name)),..newer.Registry],
            StoppedServices=[..older.StoppedServices.Union(newer.StoppedServices)],
            ClosedApps=closed,StayedApps=[..older.StayedApps.Union(newer.StayedApps).Where(app=>closed.Contains(app.Path))],
            PowerScheme=newer.PowerScheme??older.PowerScheme,OneDrivePath=newer.OneDrivePath??older.OneDrivePath,Mouse=newer.Mouse??older.Mouse,
            ClientAnimation=older.ClientAnimation??newer.ClientAnimation,WindowAnimation=older.WindowAnimation??newer.WindowAnimation,
            GameProcess=game.GameProcess,GameStarted=game.GameStarted,GamePriority=game.GamePriority
        };
    }

    private void Write(Action change){lock(gate){change();Persist();}}
    private void Persist(){lock(gate){var all=Merge(owed,journal??new());save(journal==null&&all.Empty?null:all);}}

    public void Dispose()=>Restore();
}

// One game session as the settings page and the island show it. Ended is null while it runs.
internal sealed record GameBoostSession(string Game,string? Reason,DateTimeOffset Started,DateTimeOffset? Ended,int Changes,IReadOnlyList<string> Notes);

// Watches the foreground: a recognised game (or one from "My games") starts a session after a short
// settle, and the session ends a little after the game leaves the front or the mode turns off.
// Fullscreen video and other fullscreen apps only hide MayBi; they never start the boosts.
internal sealed class GameBoostRuntime:IDisposable
{
    // The running session, or the last one after it ended.
    internal GameBoostSession? Session {get;private set;}
    internal event Action? SessionChanged;
    private readonly Dictionary<IntPtr,(uint Id,string? Name)> names=new();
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
            journal=>app.Store.Save(JournalFile,journal??new GameBoostJournal()),background:true);
        Boost.Recover();
        visibility=VisibilityCoordinator.For(app);
        app.SettingsChanged+=SettingsChanged;
        app.Exit+=Exited;
        settle.Tick+=Settled;
        leave.Tick+=Left;
        Watch();
    }

    private readonly VisibilityCoordinator visibility;
    private bool watching;

    // The foreground is followed only while game mode is on; switched off, nothing stays subscribed.
    private void Watch()
    {
        bool want=!disposed&&app.Settings.GameBoostEnabled;
        if(want==watching)return;
        watching=want;
        if(want){visibility.Changed+=Changed;Changed(visibility.Current);}
        else{visibility.Changed-=Changed;settle.Stop();pending=null;names.Clear();}
    }

    private void Exited(object? sender,System.Windows.ExitEventArgs e)=>Dispose();
    private void Settled(object? sender,EventArgs e){settle.Stop();if(pending is {} snapshot&&Playing(snapshot))Start(snapshot);pending=null;}
    private void Left(object? sender,EventArgs e){leave.Stop();if(!Playing(visibility.Current))End();}

    private const string JournalFile="game-boost-restore";
    internal bool HoldsMayBiStill=>Boost.Active&&app.Settings.GameBoostStopMayBiMotion;

    private bool Playing(VisibilitySnapshot snapshot)
    {
        if(!app.Settings.GameBoostEnabled)return false;
        string? process=ProcessName(snapshot.ExternalForeground);
        // snapshot.Game is the recogniser's verdict; FullscreenManaged (video, slides) only hides MayBi.
        return GameBoostPolicy.Starts(app.Settings,snapshot.Eligible&&snapshot.Game,process);
    }

    // The process behind a window, remembered per window so the 3 s and 8 s checks stay cheap.
    private string? ProcessName(IntPtr window)
    {
        if(window==IntPtr.Zero)return null;
        GetWindowThreadProcessId(window,out uint id);
        if(id==0)return null;
        if(names.TryGetValue(window,out var known)&&known.Id==id)return known.Name;
        string? name=null;
        try{using var p=Process.GetProcessById((int)id);name=p.ProcessName;}
        catch(Exception ex) when(ex is ArgumentException or InvalidOperationException or Win32Exception){}
        if(names.Count>32)names.Clear();
        names[window]=(id,name);
        return name;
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
        if(disposed)return;
        if(!app.Settings.GameBoostEnabled&&Boost.Active){leave.Stop();End();}
        Watch();
    }

    private void End()
    {
        bool was=Boost.Active;
        int changes=Boost.Changes;
        var notes=Boost.Notes.ToList();
        Boost.Restore();
        app.SetGameForegroundPaused(app.Settings.VideoModeEnabled||visibility.Current.PauseBackgroundWork);
        if(!was||Session is not {Ended:null} running)return;
        var ended=running with{Ended=DateTimeOffset.Now,Changes=changes,Notes=notes};
        Session=ended;
        Raise();
        // The island hides while the game is in front, so the summary waits until the game is gone.
        if(app.Settings.GameBoostIslandNotice)app.PostNotice(new("game",Localization.Text("Game mode is off"),Summary(ended),null,"MayBi"));
    }

    private void Raise(){try{SessionChanged?.Invoke();}catch(Exception ex) when(ex is not OutOfMemoryException){Trace.WriteLine(ex);}}

    // "Witcher 3 · 42 min · put back 7 changes", plus anything that was skipped.
    internal static string Summary(GameBoostSession session)
    {
        var parts=new List<string>{session.Game};
        if(session.Ended is {} end)parts.Add(Duration(end-session.Started));
        parts.Add(session.Changes>0?string.Format(Localization.Text("put back {0} changes"),session.Changes):Localization.Text("nothing to put back"));
        string text=string.Join(" · ",parts);
        if(session.Notes.Count>0)text+=". "+string.Join(" ",session.Notes.Select(note=>Localization.Text(note)));
        return text;
    }

    internal static string Duration(TimeSpan time)=>time.TotalMinutes<1?Localization.Text("under a minute")
        :time.TotalHours<1?string.Format(Localization.Text("{0} min"),(int)time.TotalMinutes)
        :string.Format(Localization.Text("{0} h {1} min"),(int)time.TotalHours,time.Minutes);

    // How the game was recognised, as a sentence for the settings page.
    internal static string Explain(string? reason)=>reason switch
    {
        "Steam library"=>"Found in your Steam library",
        "Ubisoft library"=>"Found in your Ubisoft library",
        "Epic Games library"=>"Found in your Epic Games library",
        "GOG library"=>"Found in your GOG library",
        "EA library"=>"Found in your EA library",
        "Xbox library"=>"Found in your Xbox library",
        "Riot Games library"=>"Found in your Riot Games library",
        "Known game"=>"A game MayBi knows",
        "Minecraft"=>"Recognised Minecraft",
        "Xbox Game Bar list"=>"Windows lists it as a game",
        "Game engine"=>"Runs on a game engine",
        "Fullscreen Direct3D"=>"Runs in exclusive fullscreen",
        "Game SDK"=>"Uses a game store library",
        "Anti-cheat"=>"Protected by anti-cheat",
        "My games"=>"In your games list",
        _=>"Recognised as a game"
    };

    [DllImport("user32.dll",CharSet=CharSet.Unicode)]private static extern int GetWindowText(IntPtr window,System.Text.StringBuilder text,int max);

    private string GameTitle(IntPtr window,string? process)
    {
        var text=new System.Text.StringBuilder(128);
        string title=window!=IntPtr.Zero&&GetWindowText(window,text,text.Capacity)>0?text.ToString().Trim():"";
        if(title.Length is >0 and <=48)return title;
        return process??Localization.Text("Game");
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]private static extern uint GetWindowThreadProcessId(IntPtr window,out uint process);

    private void Start(VisibilitySnapshot snapshot)
    {
        IntPtr window=snapshot.RuleWindow!=IntPtr.Zero?snapshot.RuleWindow:snapshot.ExternalForeground;
        GetWindowThreadProcessId(window,out uint process);
        Boost.Begin(app.Settings,(int)process);
        if(app.Settings.GameBoostStopMayBiMotion)app.SetGameForegroundPaused(true);
        string? name=ProcessName(snapshot.ExternalForeground);
        string? reason=name!=null&&app.Settings.GameBoostGames.Contains(name,StringComparer.OrdinalIgnoreCase)?"My games"
            :VisibilityCoordinator.For(app).GameReason(window)??VisibilityCoordinator.For(app).GameReason(snapshot.ExternalForeground);
        Session=new(GameTitle(snapshot.ExternalForeground,name),reason,DateTimeOffset.Now,null,Boost.Changes,Boost.Notes.ToList());
        Raise();
    }

    public void Dispose()
    {
        if(disposed)return;disposed=true;
        settle.Stop();leave.Stop();
        settle.Tick-=Settled;leave.Tick-=Left;
        app.SettingsChanged-=SettingsChanged;app.Exit-=Exited;
        if(watching){visibility.Changed-=Changed;watching=false;}
        pending=null;names.Clear();
        SessionChanged=null;
        Boost.Restore();
        // Exit is the one moment worth a short wait: a paused service must be running again before MayBi is gone.
        Boost.Settle(TimeSpan.FromSeconds(12));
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

    public bool StartService(string name)
    {
        var limit=TimeSpan.FromSeconds(10);
        using var service=new ServiceController(name);
        try
        {
            if(service.StartType==ServiceStartMode.Disabled)return true;   // switched off by the person meanwhile
            // Windows refuses to start a service that is still on its way down.
            if(service.Status==ServiceControllerStatus.StopPending)service.WaitForStatus(ServiceControllerStatus.Stopped,limit);
            if(service.Status==ServiceControllerStatus.Stopped)service.Start();
            service.WaitForStatus(ServiceControllerStatus.Running,limit);
            return true;
        }
        catch(InvalidOperationException ex) when(ex.InnerException is Win32Exception{NativeErrorCode:1060}){return true;}   // no such service any more
    }

    public IReadOnlyList<GameBoostApp> RunningApps(IEnumerable<string> names)
    {
        var found=new List<GameBoostApp>();
        foreach(string name in names)
            foreach(var process in Process.GetProcessesByName(name))
                using(process)
                {
                    try{if(process.MainWindowHandle!=IntPtr.Zero&&process.MainModule?.FileName is {} path)found.Add(new(name,path,process.Id,process.StartTime.ToFileTimeUtc()));}
                    catch(Exception ex) when(ex is Win32Exception or InvalidOperationException){}
                }
        return found;
    }

    // Closing asks the app to close its window, as the user would; nothing is killed.
    // True only when the window is really gone: closed, or hidden to the tray.
    public bool? CloseApp(GameBoostApp app)
    {
        const int CloseWaitMs=5000;
        try
        {
            using var process=Process.GetProcessById(app.Id);
            if(process.StartTime.ToFileTimeUtc()!=app.Started||process.MainWindowHandle==IntPtr.Zero)return null;
            if(!process.CloseMainWindow())return false;
            if(process.WaitForExit(CloseWaitMs))return true;
            process.Refresh();return process.MainWindowHandle==IntPtr.Zero;
        }
        catch(Exception ex) when(ex is ArgumentException or InvalidOperationException){return null;}   // no such process any more
        catch(Win32Exception){return false;}
    }

    public void OpenApp(string path,string arguments="")
    {
        if(!File.Exists(path))return;
        try{Process.Start(new ProcessStartInfo(path,arguments){UseShellExecute=true})?.Dispose();}
        catch(Win32Exception ex) when(ex.NativeErrorCode==1223){}   // the person said no to the Windows prompt: do not ask again at every start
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
        try{using var p=Process.GetProcessById(process);return started==0||p.StartTime.ToFileTimeUtc()!=started?null:(int)p.PriorityClass;}
        catch(Exception ex) when(ex is ArgumentException or InvalidOperationException or Win32Exception){return null;}
    }

    public void SetPriority(int process,long started,int priority)
    {
        try{using var p=Process.GetProcessById(process);if(started!=0&&p.StartTime.ToFileTimeUtc()==started)p.PriorityClass=(ProcessPriorityClass)priority;}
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
