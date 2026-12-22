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

    internal static readonly string[] PassKinds=["Calls","Alarms","Important","Downloads"];
    internal static HashSet<string> ParsePass(string? text)=>(text??"").Split(',',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries)
        .Where(part=>Array.IndexOf(PassKinds,part)>=0).ToHashSet(StringComparer.Ordinal);
    internal static string JoinPass(IReadOnlySet<string> kinds)=>string.Join(",",PassKinds.Where(kinds.Contains));

    // Windows does not mark a mirrored alert as a call, so a call is recognised by
    // a calling program together with the words such an alert carries.
    private static readonly string[] CallApps=["phone","yourphone","whatsapp","telegram","skype","teams","zoom","discord","viber","facetime"];
    private static readonly string[] CallWords=["incoming call","incoming video call","is calling","video call","voice call","входящий вызов","входящий звонок","видеозвонок","аудиозвонок","звонит"];

    // Whether an alert may arrive while MayBi is hidden. A test the person asked for always may.
    internal static bool Passes(Settings s,InternalNotice notice)
    {
        if(notice.Kind=="test")return true;
        var chosen=ParsePass(s.ForcedHidePass);
        bool external=notice.Kind=="external";
        string app=(notice.AppId??"")+" "+(notice.Source??""),text=notice.Title+" "+notice.Detail;
        bool Has(string value,string part)=>value.Contains(part,StringComparison.OrdinalIgnoreCase);
        return chosen.Contains("Alarms")&&(notice.Kind is "timer" or "focus"||external&&Has(app,"WindowsAlarms"))||
            chosen.Contains("Downloads")&&notice.Kind=="downloads"||
            chosen.Contains("Calls")&&external&&CallApps.Any(item=>Has(app,item))&&CallWords.Any(item=>Has(text,item))||
            chosen.Contains("Important")&&external&&s.ImportantPeople.Any(name=>Has(notice.Title,name));
    }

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

    internal static List<string> CleanApps(List<string>? list)=>
        (list??new()).Where(item=>!string.IsNullOrWhiteSpace(item)&&item.Length<=1024)
            .Select(item=>item.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Take(40).ToList();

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
