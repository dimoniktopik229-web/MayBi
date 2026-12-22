using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Win32.SafeHandles;

namespace MayBi;

// CoversScreen: the window fills its whole monitor (borderless or exclusive fullscreen).
// ExclusiveFullscreen: Windows itself reports a Direct3D fullscreen app in front.
// KnownToWindows: the executable is in the Xbox Game Bar list of games on this PC.
// AntiCheat: an EasyAntiCheat or BattlEye folder sits next to the executable, which only games ship.
internal sealed record ForegroundGameEvidence(string Executable,string Product,string Description,string WindowClass,string[] Modules,
    bool CoversScreen=false,bool ExclusiveFullscreen=false,bool KnownToWindows=false,bool AntiCheat=false);

internal static class ForegroundGamePolicy
{
    // Browsers, players and chat apps go fullscreen and draw with Direct3D too. They are never games.
    private static readonly HashSet<string> NotGames=new(StringComparer.OrdinalIgnoreCase)
    {
        "chrome","msedge","firefox","opera","brave","vivaldi","browser","yandex","arc","iexplore",
        "vlc","mpc-hc","mpc-hc64","mpc-be","mpc-be64","mpv","potplayer","potplayermini","potplayermini64","kmplayer","wmplayer","video.ui","microsoft.media.player",
        "discord","telegram","spotify","zoom","teams","ms-teams","obs64","obs32","explorer","applicationframehost","maybi"
    };
    // Launchers and their helpers live next to games but are ordinary windows.
    private static readonly HashSet<string> Launchers=new(StringComparer.OrdinalIgnoreCase)
    {
        "steam","steamwebhelper","ubisoftconnect","upc","epicgameslauncher","blender","wallpaper32","wallpaper64","unity","unrealeditor","ue4editor",
        "riotclientservices","riotclientux","riotclientuxrender","leagueclient","leagueclientux","leagueclientuxrender","battle.net","agent",
        "eadesktop","eabackgroundservice","origin","galaxyclient","gogalaxy","xboxpcapp","gamelaunchhelper","gamebar","gamingservices"
    };
    // Games outside the big libraries whose executable name alone is decisive.
    private static readonly HashSet<string> KnownGames=new(StringComparer.OrdinalIgnoreCase)
    {
        "worldoftanks","worldoftanks64","wow","wowclassic","overwatch","diablo iv","diabloimmortal","hearthstone","sc2_x64","sc2","heroesofthestorm_x64",
        "league of legends","minecraft.windows","cs2","dota2","gta5","gta5_enhanced","rdr2","eldenring","cyberpunk2077","witcher3","fortniteclient-win64-shipping"
    };

    internal static bool IsGame(ForegroundGameEvidence evidence,Func<string[]>? readModules=null)=>Reason(evidence,readModules)!=null;

    // Which library a path belongs to, for "recognised by" on the settings page.
    internal static string? Library(string path)
    {
        bool In(string segment)=>path.Contains(segment,StringComparison.OrdinalIgnoreCase);
        return In("\\steamapps\\common\\")?"Steam library":In("\\Ubisoft Game Launcher\\games\\")?"Ubisoft library":In("\\Epic Games\\")?"Epic Games library":
            In("\\GOG Galaxy\\Games\\")||In("\\GOG Games\\")?"GOG library":In("\\EA Games\\")||In("\\Origin Games\\")?"EA library":
            In("\\XboxGames\\")?"Xbox library":In("\\Riot Games\\")?"Riot Games library":null;
    }

    // Why the window is a game, or null when it is not. Native module enumeration is expensive even
    // on a worker, so it is asked for only when nothing cheaper settles the decision.
    internal static string? Reason(ForegroundGameEvidence evidence,Func<string[]>? readModules=null)
    {
        string path=evidence.Executable.Replace('/','\\'),name=Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
        // Game libraries also contain launchers and creative tools. They must
        // remain normal desktop applications even when they load Direct3D.
        if(Launchers.Contains(name)||NotGames.Contains(name)||
            name.Contains("launcher")||name.Contains("installer")||name.Contains("setup")||name.Contains("editor")||name.StartsWith("godot"))return null;
        string? library=Library(path);
        bool assassin=name.StartsWith("assassinscreed")||name is "acblackflag" or "ac4bfsp" or "ac4bfmp" or "acmirage" or "acvalhalla" or "acorigins" or "acodyssey";
        if(assassin || evidence.Product.Contains("Assassin",StringComparison.OrdinalIgnoreCase) || evidence.Description.Contains("Assassin's Creed",StringComparison.OrdinalIgnoreCase))return library??"Known game";
        // Standalone installations (Wargaming, Battle.net, Riot) do not load a Steam or Ubisoft
        // SDK. Their exact game executable is decisive even in windowed mode.
        if(KnownGames.Contains(name))return library??"Known game";
        // Minecraft Java runs in javaw with a GLFW or LWJGL window.
        if(name=="javaw"&&(evidence.WindowClass.StartsWith("GLFW",StringComparison.Ordinal)||evidence.WindowClass.Contains("LWJGL",StringComparison.Ordinal)))return "Minecraft";
        if(evidence.KnownToWindows)return "Xbox Game Bar list";
        // Games with anti-cheat (and games run as administrator) refuse to show their modules,
        // so the anti-cheat folder they install beside the executable stands in for them.
        if(evidence.AntiCheat&&!name.Contains("crash")&&!name.Contains("report"))return library??"Anti-cheat";
        if(evidence.WindowClass.Equals("UnrealWindow",StringComparison.Ordinal)&&!name.Contains("crash"))return library??"Game engine";
        if(library!=null&&(name.EndsWith("-win64-shipping",StringComparison.Ordinal)||evidence.CoversScreen||evidence.ExclusiveFullscreen))return library;
        if(evidence.ExclusiveFullscreen)return "Fullscreen Direct3D";
        var modules=readModules?.Invoke()??evidence.Modules;
        bool Module(string module)=>modules.Contains(module,StringComparer.OrdinalIgnoreCase);
        if(Module("UnityPlayer.dll")||Module("CrySystem.dll")||Module("CrySystem64.dll"))return library??"Game engine";
        if(Module("steam_api.dll")||Module("steam_api64.dll")||Module("uplay_r1_loader.dll")||Module("uplay_r1_loader64.dll")||
            Module("EOSSDK-Win64-Shipping.dll")||Module("EOSSDK-Win32-Shipping.dll")||Module("Galaxy.dll")||Module("Galaxy64.dll"))return library??"Game SDK";
        // A graphics API or a suggestive window title alone is not evidence.
        return null;
    }
}

// Games the Xbox Game Bar has recognised on this PC (HKCU\System\GameConfigStore\Children).
// Read on the detector worker and refreshed at most every five minutes.
internal static class GameBarGames
{
    private static readonly object gate=new();
    private static HashSet<string> paths=new(StringComparer.OrdinalIgnoreCase);
    private static long loaded=long.MinValue;
    internal static bool Contains(string path)
    {
        if(path.Length==0)return false;
        lock(gate)
        {
            long now=Environment.TickCount64;
            if(now-loaded>300000){loaded=now;paths=Read();}
            return paths.Contains(path);
        }
    }
    private static HashSet<string> Read()
    {
        var found=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            using var children=Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"System\GameConfigStore\Children");
            if(children==null)return found;
            foreach(string child in children.GetSubKeyNames().Take(2000))
            {
                using var key=children.OpenSubKey(child);
                if(key?.GetValue("MatchedExeFullPath") is string exe&&exe.Length>0)found.Add(exe.Replace('/','\\'));
            }
        }
        catch(Exception ex) when(ex is System.Security.SecurityException or IOException or UnauthorizedAccessException){}
        return found;
    }
}

// No file metadata, process/module enumeration, or directory traversal occurs
// on WPF's input thread. Only one probe runs at a time; a foreground switch
// supersedes its pending request. A cached live process handle prevents a
// recycled PID/HWND from reusing an earlier process's classification.
internal sealed record ForegroundGameProbeResult(bool Game,long Started=0,Func<bool>? Alive=null,Action? Release=null,string? Reason=null);
internal sealed class ForegroundGameDetector:IDisposable
{
    private sealed record Entry(uint Pid,long Checked,ForegroundGameProbeResult Result);
    private readonly Dictionary<IntPtr,Entry> cache=new();private readonly Action<Action> dispatch;private readonly Action changed;
    private readonly Func<IntPtr,uint,Task<ForegroundGameProbeResult>> read;private readonly Func<IntPtr,uint> processId;
    private readonly Action<TimeSpan,Action> delay;
    private IntPtr requested;private bool running,disposed;private int foregroundGeneration,retries;
    internal ForegroundGameDetector(Action<Action> dispatch,Action changed,Func<IntPtr,uint,Task<ForegroundGameProbeResult>>? read=null,Func<IntPtr,uint>? processId=null,Action<TimeSpan,Action>? delay=null)
    {
        this.dispatch=dispatch;this.changed=changed;this.read=read??((window,pid)=>Task.Run(()=>Read(window,pid)));
        this.processId=processId??(window=>{GetWindowThreadProcessId(window,out uint pid);return pid;});
        this.delay=delay??((duration,action)=>_=Delay(duration,action));
    }
    [DllImport("user32.dll")]private static extern uint GetWindowThreadProcessId(IntPtr window,out uint process);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]private static extern int GetClassName(IntPtr window,StringBuilder name,int length);
    [DllImport("kernel32.dll")]private static extern SafeProcessHandle OpenProcess(uint access,bool inherit,uint pid);
    [DllImport("kernel32.dll")]private static extern uint WaitForSingleObject(SafeProcessHandle process,uint milliseconds);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]private static extern bool QueryFullProcessImageName(SafeProcessHandle process,int flags,StringBuilder path,ref int size);
    [DllImport("kernel32.dll")]private static extern bool GetProcessTimes(SafeProcessHandle process,out long created,out long exited,out long kernel,out long user);
    // PROCESS_QUERY_LIMITED_INFORMATION | SYNCHRONIZE: Windows grants both even for games run as administrator
    // or guarded by anti-cheat, where the full rights needed for the main module are refused.
    private const uint Limited=0x1000|0x100000,Synchronize=0x100000;
    private static string? ImagePath(SafeProcessHandle process)
    {
        var path=new StringBuilder(1024);int size=path.Capacity;
        return QueryFullProcessImageName(process,0,path,ref size)&&size>0?path.ToString(0,size):null;
    }
    // Anti-cheat installs its own folder next to the game executable or one level up.
    private static bool AntiCheatNear(string path)
    {
        try
        {
            string? folder=Path.GetDirectoryName(path);
            for(int level=0;level<2&&!string.IsNullOrEmpty(folder);level++,folder=Path.GetDirectoryName(folder))
                foreach(string name in AntiCheatFolders)if(Directory.Exists(Path.Combine(folder,name)))return true;
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException){}
        return false;
    }
    private static readonly string[] AntiCheatFolders=["EasyAntiCheat","EasyAntiCheat_EOS","BattlEye"];
    // When the process hides its modules, the libraries shipped beside the executable tell the same story.
    internal static string[] ShippedModules(string path)
    {
        try
        {
            string? folder=Path.GetDirectoryName(path);
            if(string.IsNullOrEmpty(folder)||!Directory.Exists(folder))return [];
            return Directory.EnumerateFiles(folder,"*.dll").Take(600).Select(file=>Path.GetFileName(file)).ToArray();
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException){return [];}
    }
    [DllImport("user32.dll")]private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")]private static extern bool GetWindowRect(IntPtr window,out WindowRect rect);
    [DllImport("shell32.dll")]private static extern int SHQueryUserNotificationState(out int state);
    [StructLayout(LayoutKind.Sequential)]private struct WindowRect{public int Left,Top,Right,Bottom;}
    // The window fills its whole monitor, whether borderless or exclusive.
    private static bool CoversScreen(IntPtr window)
    {
        if(!GetWindowRect(window,out var rect))return false;
        var bounds=System.Windows.Forms.Screen.FromHandle(window).Bounds;
        return rect.Left<=bounds.Left&&rect.Top<=bounds.Top&&rect.Right>=bounds.Right&&rect.Bottom>=bounds.Bottom;
    }
    // Windows reports QUNS_RUNNING_D3D_FULL_SCREEN (3) while an exclusive Direct3D app is in front.
    private static bool ExclusiveFullscreen(IntPtr window)=>GetForegroundWindow()==window&&SHQueryUserNotificationState(out int state)==0&&state==3;
    internal bool IsGame(IntPtr window)
    {
        if(disposed)return false;
        if(requested!=window){requested=window;foregroundGeneration++;retries=2;}
        if(window==IntPtr.Zero)return false;uint pid=processId(window);if(pid==0)return false;
        long now=Environment.TickCount64;bool known=cache.TryGetValue(window,out var entry)&&entry.Pid==pid&&(entry.Result.Alive?.Invoke()??!entry.Result.Game);
        if(!known||now-entry!.Checked>=Recheck(entry.Result))Probe(window,pid);
        return known&&entry!.Result.Game;
    }
    // Why the last probe of this window counted it as a game ("Steam library", "Game engine"...), or null.
    internal string? Reason(IntPtr window)=>!disposed&&cache.TryGetValue(window,out var entry)&&entry.Result.Game?entry.Result.Reason:null;
    // A non-game verdict enumerates the process modules. Late-loading SDKs appear
    // while a process is young; after two minutes the verdict is checked less often.
    private static int Recheck(ForegroundGameProbeResult result)=>result.Game||result.Started>0&&DateTime.UtcNow.Ticks-result.Started>TimeSpan.TicksPerMinute*2?30000:5000;
    private async void Probe(IntPtr window,uint pid)
    {
        if(running||disposed)return;running=true;
        ForegroundGameProbeResult result;
        try{result=await read(window,pid).ConfigureAwait(false);}catch(Exception){result=new(false);}
        if(disposed){result.Release?.Invoke();return;}
        dispatch(()=>
        {
            running=false;if(disposed){result.Release?.Invoke();return;}
            if(cache.Count>=48){foreach(var old in cache.Values)old.Result.Release?.Invoke();cache.Clear();}
            if(cache.Remove(window,out var previous))previous.Result.Release?.Invoke();
            cache[window]=new(pid,Environment.TickCount64,result);changed();
            if(requested==window&&!result.Game&&retries>0)
            {
                retries--;int generation=foregroundGeneration;
                delay(TimeSpan.FromSeconds(2),()=>{if(!disposed&&requested==window&&foregroundGeneration==generation)Probe(window,processId(window));});
            }
            else if(requested!=window&&requested!=IntPtr.Zero){uint next=processId(requested);if(next!=0)Probe(requested,next);}
        });
    }
    private async Task Delay(TimeSpan duration,Action action)
    {await Task.Delay(duration).ConfigureAwait(false);if(!disposed)dispatch(()=>{if(!disposed)action();});}
    private static ForegroundGameProbeResult Read(IntPtr window,uint pid)
    {
        long started=0;string? reason=null;SafeProcessHandle? identity=null;
        try
        {
            identity=OpenProcess(Limited,false,pid);
            if(identity.IsInvalid){identity.Dispose();identity=OpenProcess(Synchronize,false,pid);}
            if(identity.IsInvalid){identity.Dispose();identity=null;}
            using var process=Process.GetProcessById((int)pid);
            try{started=process.StartTime.ToUniversalTime().Ticks;}
            catch(System.ComponentModel.Win32Exception){if(identity!=null&&GetProcessTimes(identity,out long created,out _,out _,out _))started=DateTime.FromFileTimeUtc(created).Ticks;}
            string path="";FileVersionInfo? version=null;bool hidden=false;
            try{var main=process.MainModule;path=main?.FileName??"";version=main?.FileVersionInfo;}
            catch(System.ComponentModel.Win32Exception){hidden=true;}
            // Denied: the game runs as administrator or its anti-cheat guards it. The path still comes
            // from the limited handle and the version from the file on disk.
            if(path.Length==0&&identity!=null&&ImagePath(identity) is {} image){path=image;hidden=true;}
            if(version==null&&path.Length>0)
                try{version=FileVersionInfo.GetVersionInfo(path);}catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException){}
            var cls=new StringBuilder(128);GetClassName(window,cls,cls.Capacity);
            string[] ReadModules()
            {
                string[] loaded;
                try{loaded=hidden?[]:process.Modules.Cast<ProcessModule>().Select(module=>module.ModuleName).ToArray();}catch(System.ComponentModel.Win32Exception){loaded=[];}
                return loaded.Length>0?loaded:ShippedModules(path);
            }
            reason=ForegroundGamePolicy.Reason(new(path,version?.ProductName??"",version?.FileDescription??"",cls.ToString(),[],
                CoversScreen(window),ExclusiveFullscreen(window),GameBarGames.Contains(path),path.Length>0&&AntiCheatNear(path)),ReadModules);
        }
        catch(Exception error) when(error is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception or NotSupportedException or IOException or UnauthorizedAccessException){ }
        var handle=identity;bool game=reason!=null;
        return new(game&&handle!=null,started,handle==null?null:()=>!handle.IsClosed&&WaitForSingleObject(handle,0)==0x102,handle==null?null:handle.Dispose,game?reason:null);
    }
    public void Dispose(){disposed=true;foreach(var entry in cache.Values)entry.Result.Release?.Invoke();cache.Clear();requested=IntPtr.Zero;}
}
