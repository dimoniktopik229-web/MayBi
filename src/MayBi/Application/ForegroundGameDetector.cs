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

internal sealed record ForegroundGameEvidence(string Executable,string Product,string Description,string WindowClass,string[] Modules);

internal static class ForegroundGamePolicy
{
    // Native module enumeration is expensive even on a worker. Ask for it
    // only when the executable, metadata and class cannot settle the decision.
    internal static bool IsGame(ForegroundGameEvidence evidence,Func<string[]>? readModules=null)
    {
        string path=evidence.Executable.Replace('/','\\'),name=Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
        // Game libraries also contain launchers and creative tools. They must
        // remain normal desktop applications even when they load Direct3D.
        if(name is "steam" or "steamwebhelper" or "ubisoftconnect" or "upc" or "epicgameslauncher" or "blender" or "obs64" or "obs32" or "wallpaper32" or "wallpaper64" or "unity" or "unrealeditor" or "ue4editor" ||
            name.Contains("launcher")||name.Contains("installer")||name.Contains("setup")||name.Contains("editor")||name.StartsWith("godot"))return false;
        bool Library(string segment)=>path.Contains(segment,StringComparison.OrdinalIgnoreCase);
        bool library=Library("\\steamapps\\common\\")||Library("\\Ubisoft Game Launcher\\games\\")||Library("\\Epic Games\\");
        bool assassin=name.StartsWith("assassinscreed")||name is "acblackflag" or "ac4bfsp" or "ac4bfmp" or "acmirage" or "acvalhalla" or "acorigins" or "acodyssey";
        if(assassin || evidence.Product.Contains("Assassin",StringComparison.OrdinalIgnoreCase) || evidence.Description.Contains("Assassin's Creed",StringComparison.OrdinalIgnoreCase))return true;
        // Standalone Wargaming installations do not load a Steam or Ubisoft
        // SDK. Their exact game executable is decisive even in windowed mode.
        if(name is "worldoftanks" or "worldoftanks64")return true;
        if(evidence.WindowClass.Equals("UnrealWindow",StringComparison.Ordinal)&&!name.Contains("crash")||library&&name.EndsWith("-win64-shipping",StringComparison.Ordinal))return true;
        var modules=readModules?.Invoke()??evidence.Modules;
        bool Module(string module)=>modules.Contains(module,StringComparer.OrdinalIgnoreCase);
        bool engine=Module("UnityPlayer.dll")||Module("CrySystem.dll")||Module("CrySystem64.dll");
        bool gameClient=Module("steam_api.dll")||Module("steam_api64.dll")||Module("uplay_r1_loader.dll")||Module("uplay_r1_loader64.dll")||Module("EOSSDK-Win64-Shipping.dll");
        // A graphics API or a suggestive window title alone is not evidence.
        return engine||gameClient;
    }
}

// No file metadata, process/module enumeration, or directory traversal occurs
// on WPF's input thread. Only one probe runs at a time; a foreground switch
// supersedes its pending request. A cached live process handle prevents a
// recycled PID/HWND from reusing an earlier process's classification.
internal sealed record ForegroundGameProbeResult(bool Game,long Started=0,Func<bool>? Alive=null,Action? Release=null);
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
    internal bool IsGame(IntPtr window)
    {
        if(disposed)return false;
        if(requested!=window){requested=window;foregroundGeneration++;retries=2;}
        if(window==IntPtr.Zero)return false;uint pid=processId(window);if(pid==0)return false;
        long now=Environment.TickCount64;bool known=cache.TryGetValue(window,out var entry)&&entry.Pid==pid&&(entry.Result.Alive?.Invoke()??!entry.Result.Game);
        if(!known||now-entry!.Checked>=Recheck(entry.Result))Probe(window,pid);
        return known&&entry!.Result.Game;
    }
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
        long started=0;bool game=false;SafeProcessHandle? identity=null;
        try
        {
            identity=OpenProcess(0x100000,false,pid);if(identity.IsInvalid){identity.Dispose();identity=null;}
            using var process=Process.GetProcessById((int)pid);started=process.StartTime.ToUniversalTime().Ticks;
            var main=process.MainModule;string path=main?.FileName??"";var version=main?.FileVersionInfo;
            var cls=new StringBuilder(128);GetClassName(window,cls,cls.Capacity);
            string[] ReadModules(){try{return process.Modules.Cast<ProcessModule>().Select(module=>module.ModuleName).ToArray();}catch(System.ComponentModel.Win32Exception){return [];}}
            game=ForegroundGamePolicy.IsGame(new(path,version?.ProductName??"",version?.FileDescription??"",cls.ToString(),[]),ReadModules);
        }
        catch(Exception error) when(error is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception or NotSupportedException or IOException or UnauthorizedAccessException){ }
        var handle=identity;
        return new(game&&handle!=null,started,handle==null?null:()=>!handle.IsClosed&&WaitForSingleObject(handle,0)==0x102,handle==null?null:handle.Dispose);
    }
    public void Dispose(){disposed=true;foreach(var entry in cache.Values)entry.Result.Release?.Invoke();cache.Clear();requested=IntPtr.Zero;}
}
