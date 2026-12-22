using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace MayBi;

internal readonly record struct ForcedHideEvidence(string Executable,bool Fullscreen,bool Game,bool MediaPlaying,string MediaSource);

internal static class ForcedHidePolicy
{
    internal static readonly string[] Kinds=["FullscreenVideo","WindowPlayer","TabVideo","Games"];
    private static readonly string[] Browsers=["chrome","msedge","firefox","opera","brave","vivaldi","browser","yandex","arc"];
    private static readonly HashSet<string> Players=new(StringComparer.OrdinalIgnoreCase)
    {"vlc","mpc-hc","mpc-hc64","mpc-be","mpc-be64","mpv","potplayer","potplayermini","potplayermini64","kmplayer","wmplayer","video.ui","microsoft.media.player"};

    internal static HashSet<string> ParseKinds(string? text)=>(text??"").Split(',',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries)
        .Where(part=>Array.IndexOf(Kinds,part)>=0).ToHashSet(StringComparer.Ordinal);
    internal static string JoinKinds(IReadOnlySet<string> kinds)=>string.Join(",",Kinds.Where(kinds.Contains));

    private static string Name(string executable)=>Path.GetFileNameWithoutExtension(executable.Replace('/','\\').Split('\\')[^1]).ToLowerInvariant();

    // Windows does not say whether a browser tab plays video or only sound,
    // so any playing browser media counts as video here.
    internal static bool Applies(string mode,string kinds,ForcedHideEvidence e)
    {
        if(mode=="Fullscreen")return e.Fullscreen;
        if(mode!="Media")return false;
        var chosen=ParseKinds(kinds);string name=Name(e.Executable);
        bool player=Players.Contains(name),browser=Browsers.Contains(name);
        bool browserPlaying=browser&&e.MediaPlaying&&Browsers.Any(item=>e.MediaSource.Contains(item,StringComparison.OrdinalIgnoreCase));
        return chosen.Contains("Games")&&e.Game||
            chosen.Contains("FullscreenVideo")&&e.Fullscreen&&!e.Game&&(player||browserPlaying)||
            chosen.Contains("WindowPlayer")&&player&&e.MediaPlaying||
            chosen.Contains("TabVideo")&&browserPlaying;
    }

    internal static bool ListedApp(IReadOnlyCollection<string> list,string executable)
    {
        if(list.Count==0||executable.Length==0)return false;
        string path=executable.Replace('/','\\'),file=path.Split('\\')[^1];
        return list.Any(item=>{var entry=item.Replace('/','\\');
            return string.Equals(entry,entry.Contains('\\')?path:file,StringComparison.OrdinalIgnoreCase);});
    }
}

// The executable behind a window, remembered for the last window asked about.
internal static class WindowProcess
{
    private static IntPtr lastWindow;private static uint lastProcess;private static string lastPath="";
    internal static string Executable(IntPtr window)
    {
        if(window==IntPtr.Zero||GetWindowThreadProcessId(window,out uint process)==0||process==0)return "";
        if(window==lastWindow&&process==lastProcess)return lastPath;
        string path="";var handle=OpenProcess(0x1000,false,process);
        if(handle!=IntPtr.Zero)
        {
            try{var buffer=new StringBuilder(32768);int size=buffer.Capacity;if(QueryFullProcessImageName(handle,0,buffer,ref size))path=buffer.ToString();}
            finally{CloseHandle(handle);}
        }
        lastWindow=window;lastProcess=process;return lastPath=path;
    }
    [DllImport("user32.dll")]private static extern uint GetWindowThreadProcessId(IntPtr window,out uint process);
    [DllImport("kernel32.dll")]private static extern IntPtr OpenProcess(uint access,bool inherit,uint process);
    [DllImport("kernel32.dll")]private static extern bool CloseHandle(IntPtr handle);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]private static extern bool QueryFullProcessImageName(IntPtr process,uint flags,StringBuilder path,ref int size);
}
