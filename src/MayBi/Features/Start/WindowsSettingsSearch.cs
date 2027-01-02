using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Xml.Linq;
using Microsoft.Win32;

namespace MayBi;

// One page of the Settings app or the Control Panel, or one setting on it, named by Windows in its own language.
internal sealed record WindowsSetting(string Title,string Place,string Target,string[] Phrases,bool Page)
{
    internal bool Modern=>Target.StartsWith("ms-settings:",StringComparison.OrdinalIgnoreCase);
    private readonly string[] titleWords=WindowsSettingsSearch.Words(Title),allWords=WindowsSettingsSearch.Words(Title+" "+string.Join(' ',Phrases));
    // The name decides before the other words people use for it, and a page before a setting on it.
    internal int Score(string text,string[] words)
    {
        string title=WindowsSettingsSearch.Plain(Title);
        int score=title==text?60:title.StartsWith(text,StringComparison.Ordinal)?Page?55:40:Begins(titleWords)?Page?45:30
            :Phrases.Contains(text)?25:Phrases.Any(phrase=>phrase.StartsWith(text,StringComparison.Ordinal))?15:Begins(allWords)?5:0;
        return score is >0 and <30&&Page?score+5:score;
        bool Begins(string[] known)=>words.All(word=>known.Any(one=>one.StartsWith(word,StringComparison.Ordinal)));
    }
    // The icon of the Settings app or of the Control Panel.
    internal Shortcut Face=>new(){Name=Title,Target=Modern?Target:Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System),"control.exe")};
    internal void Open()=>Process.Start(Start())?.Dispose();
    internal ProcessStartInfo Start()
    {
        if(Modern)return new(Target){UseShellExecute=true};
        string system=Environment.GetFolderPath(Environment.SpecialFolder.System);
        if(Target.StartsWith("Microsoft.",StringComparison.Ordinal))
        {
            var (name,page)=Target.Split('\\',2) is [var one,var two]?(one,two):(Target,"");
            return new(Path.Combine(system,"control.exe"),"/name "+name+(page.Length>0?" /page "+page:"")){UseShellExecute=true};
        }
        string command=Environment.ExpandEnvironmentVariables(Target);int end=command.IndexOf(".exe",StringComparison.OrdinalIgnoreCase)+4;
        return new(command[..end],command[end..].Trim()){UseShellExecute=true};
    }
}

// Windows keeps one list of its settings for its own search: every page, the words people type for it and where it opens.
// MayBi reads the same list, so its Start finds them under the names the person sees in Windows.
internal static partial class WindowsSettingsSearch
{
    private static WindowsSetting[] list=[];
    private static readonly TaskCompletionSource read=new(TaskCreationOptions.RunContinuationsAsynchronously);
    private static int started;

    /// <summary>Reads the list once, in the background: on a slow PC its names take two seconds.</summary>
    internal static Task Warm()
    {
        if(Interlocked.Exchange(ref started,1)!=0)return read.Task;
        new Thread(()=>{ProbeTrace.Add("settings read starts");var clock=System.Diagnostics.Stopwatch.StartNew();try{Volatile.Write(ref list,Load());}catch(Exception error){Trace.TraceWarning("The settings of Windows could not be read: "+error.Message);}finally{ProbeTrace.Add($"settings read after {clock.ElapsedMilliseconds} ms, {list.Length}");read.SetResult();}})
            {IsBackground=true,Priority=ThreadPriority.BelowNormal,Name="MayBi Windows settings"}.Start();return read.Task;
    }
    internal static WindowsSetting[] Find(string text,int most){Warm();return Find(Volatile.Read(ref list),text,most);}
    // Words typed in the other keyboard layout are found too, when as they are they mean nothing.
    internal static WindowsSetting[] Find(IReadOnlyList<WindowsSetting> settings,string text,int most)
        =>Named(settings,text,most) is {Length:>0} found?found:Named(settings,MayDockLibrarySearch.SwapLayout(text),most);
    private static WindowsSetting[] Named(IReadOnlyList<WindowsSetting> settings,string text,int most)
    {
        text=Plain(text.Trim());var words=Words(text);if(text.Length<2||words.Length==0)return [];
        // Several settings stand on one page; the best of them is enough to get there.
        return settings.Select(setting=>(Setting:setting,Score:setting.Score(text,words))).Where(found=>found.Score>0)
            .OrderByDescending(found=>found.Score).ThenBy(found=>found.Setting.Title.Length)
            .DistinctBy(found=>found.Setting.Target).DistinctBy(found=>found.Setting.Title).Take(most).Select(found=>found.Setting).ToArray();
    }
    // Enter opens the first row, so a page named like the question goes before settings of MayBi that only mention it.
    internal static bool Lead(WindowsSetting[] windows,string text,SettingsSearchItem[] own,StartSearchQuery query)
        =>windows.Length>0&&windows[0].Score(Plain(text.Trim()),Words(text))>=30&&own.All(item=>StartUniversalSearch.LocalizedTitleRank(item.Title,query)==0);
    internal static string Plain(string text)=>text.ToLowerInvariant().Replace('ё','е');
    // "Wi-Fi" is found by "wifi" as well as by "wi" and "fi".
    internal static string[] Words(string text)=>Word().Matches(Plain(text)).SelectMany(match=>match.Value.Contains('-')?match.Value.Split('-').Append(match.Value.Replace("-","")):[match.Value])
        .Where(word=>word.Length>0).Distinct().ToArray();
    [GeneratedRegex(@"\w+(-\w+)*")] private static partial Regex Word();

    private static WindowsSetting[] Load()
    {
        string folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"ImmersiveControlPanel","Settings");
        string? file=Directory.Exists(folder)?Directory.EnumerateFiles(folder,"AllSystemSettings*.xml").Order(StringComparer.OrdinalIgnoreCase).FirstOrDefault():null;
        if(file==null||Policy("NoControlPanel") is 1)return [];
        return Read(XDocument.Load(file),Text,Policy("SettingsPageVisibility") as string,RegistryValue);
    }
    internal static WindowsSetting[] Read(XDocument source,Func<string,string> text,string? visibility,Func<string,string?,object?> registry)
    {
        var entries=source.Root?.Elements("SearchableContent").ToArray()??[];
        string Value(XElement entry,string name)=>entry.Descendants(name).FirstOrDefault()?.Value.Trim()??"";
        string Name(XElement entry)=>text(Value(entry,"Description")).Trim();
        var pages=new Dictionary<string,string>();
        foreach(var entry in entries)if(Whole(entry)&&Value(entry,"PageID") is {Length:>0} id&&!pages.ContainsKey(id)&&Modern(entry)!=null)pages[id]=Name(entry);
        var found=new List<WindowsSetting>();
        foreach(var entry in entries)
        {
            string? target=Modern(entry)??Classic(entry);if(target==null)continue;
            string title=Name(entry);if(title.Length==0)continue;
            bool whole=Whole(entry);var phrases=(text(Value(entry,"HighKeywords"))+";"+text(Value(entry,"Keywords"))).Split(';',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries).Select(Plain).Distinct().ToArray();
            string place=!target.StartsWith("ms-settings:",StringComparison.Ordinal)?"Control Panel":!whole&&pages.TryGetValue(Value(entry,"PageID"),out string? page)&&page.Length>0?page:"Windows settings";
            found.Add(new(title,place,target,phrases,whole));
        }
        return found.ToArray();

        bool Whole(XElement entry)=>Value(entry,"GroupID").Length==0&&Value(entry,"SettingID").Length==0;
        string? Modern(XElement entry)
        {
            if(Value(entry,"DeepLink") is {Length:>0} link)return link.StartsWith("ms-settings:",StringComparison.OrdinalIgnoreCase)&&Shown([link[12..]],visibility)?link:null;
            // The names a page has in policies are its addresses too; the shortest is the page itself, the others are its parts.
            var names=Value(entry,"PolicyIds").Split(';',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries);
            if(names.Length==0||names.Any(name=>name.Contains("holographic",StringComparison.OrdinalIgnoreCase))||!Shown(names,visibility))return null;
            return "ms-settings:"+(names.FirstOrDefault(name=>name is "powersleep" or "regionlanguage")??names.Where(name=>name.Length>3).DefaultIfEmpty(names[0]).MinBy(name=>name.Length));
        }
        string? Classic(XElement entry)
        {
            string link=Value(entry,"DeepLink");
            if(Value(entry,"GroupID")=="(filtered)"||!Meets(Value(entry,"Condition"),registry))return null;
            bool program=link.StartsWith(@"%windir%\system32\",StringComparison.OrdinalIgnoreCase)||link.StartsWith(@"%SystemRoot%\system32\",StringComparison.OrdinalIgnoreCase);
            // The troubleshooters of msdt.exe are gone from new Windows.
            return link.StartsWith("Microsoft.",StringComparison.Ordinal)||program&&link.Contains(".exe",StringComparison.OrdinalIgnoreCase)&&!link.Contains("msdt.exe",StringComparison.OrdinalIgnoreCase)?link:null;
        }
    }
    // An organization can hide pages: "hide:about;bluetooth" or "showonly:display".
    internal static bool Shown(string[] names,string? visibility)
    {
        if(visibility?.Split(':',2) is not [var kind,var rest])return true;
        bool listed=rest.Split(';',StringSplitOptions.TrimEntries).Any(name=>names.Contains(name,StringComparer.OrdinalIgnoreCase));
        return kind.Trim().ToLowerInvariant() switch{"hide"=>!listed,"showonly"=>listed,_=>true};
    }
    // "shcond://v1#Name;1;..." stands beside what not every PC has; 1 turns the answer round. What MayBi cannot tell stays out.
    internal static bool Meets(string condition,Func<string,string?,object?> registry)
    {
        if(condition.Length==0)return true;
        var parts=condition[(condition.IndexOf('#')+1)..].Split(';');if(parts.Length<2)return false;
        string? Part(string name){int at=Array.IndexOf(parts,name);return at>=0&&at+1<parts.Length?parts[at+1]:null;}
        bool? answer=parts[0] switch
        {
            "IsServer"=>false,
            "RegkeyExists"=>Part("Regkey") is {} key&&registry(key,null)!=null,
            "RegvalExists"=>Part("Regkey") is {} key&&registry(key,Part("Regval")??"")!=null,
            "RegvalEquals"=>Part("Regkey") is {} key&&registry(key,Part("Regval")??"")?.ToString()==Part("RegvalExpected"),
            _=>null
        };
        return answer is {} yes&&yes!=(parts[1]=="1");
    }
    private static object? RegistryValue(string path,string? value)
    {
        try
        {
            if(path.Split('\\',2) is not ["HKEY_LOCAL_MACHINE",var inside])return null;
            using var key=Registry.LocalMachine.OpenSubKey(inside);return key!=null&&value==null?true:key?.GetValue(value);
        }
        catch(Exception error)when(error is System.Security.SecurityException or UnauthorizedAccessException or IOException){return null;}
    }
    private static object? Policy(string name)
    {
        const string place=@"Software\Microsoft\Windows\CurrentVersion\Policies\Explorer";
        foreach(var root in new[]{Registry.LocalMachine,Registry.CurrentUser})
            try{using var key=root.OpenSubKey(place);if(key?.GetValue(name) is {} value)return value;}
            catch(Exception error)when(error is System.Security.SecurityException or UnauthorizedAccessException or IOException){}
        return null;
    }
    // "@file,-number" and "@{...}" are names Windows keeps in its own files; "@@one@two" are several of them.
    private static string Text(string source)=>source.StartsWith("@@",StringComparison.Ordinal)
        ?string.Join(';',source.Split('@',StringSplitOptions.RemoveEmptyEntries).Select(one=>Resolve("@"+one))):Resolve(source);
    private static string Resolve(string source)
    {
        if(!source.StartsWith('@'))return source;
        var found=new StringBuilder(4096);return SHLoadIndirectString(source,found,found.Capacity,IntPtr.Zero)==0?found.ToString():"";
    }
    [DllImport("shlwapi.dll",CharSet=CharSet.Unicode)] private static extern int SHLoadIndirectString(string source,StringBuilder found,int room,IntPtr reserved);
}
