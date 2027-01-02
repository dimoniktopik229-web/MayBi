using System;
using System.Collections.Generic;
using System.Linq;

namespace MayBi;

internal enum FindKind { Window, App, File, Setting, WindowsSetting, Tool, Action, Web, Clip, Ask }
internal sealed record FindRow(FindKind Kind,string Name,string Note,object? Target=null);
internal sealed record FindGroup(string Title,FindRow[] Rows);

// What the search beside Start answers. It asks the same sources as the search inside Start; only open windows and quick actions are added.
internal static class QuickFind
{
    internal const string All="All",Apps="Programs",Files="Files",Settings="Settings";
    internal static readonly string[] Filters=[All,Apps,Files,Settings];
    internal const int Few=2,Many=5,OpenWindows=3,Remembered=4;

    // A slider or a switch found by the first letters of any of its words; the ending of a longer word does not matter.
    internal static readonly (string Id,string Title,string Words)[] Actions=
    [
        ("volume","Volume","volume sound louder quieter громкость звук громче тише"),
        ("dark","Dark look¦find","dark black look theme тёмный темный чёрный черный вид тема"),
        ("brightness","Brightness","brightness screen brighter darker яркость экран светлее темнее"),
        ("bluetooth","Bluetooth","bluetooth headphones блютуз наушники"),
        ("wifi","Wi-Fi","wifi wi-fi network internet вайфай сеть интернет")
    ];
    internal static string? Action(string text)
    {
        string word=text.Trim().ToLowerInvariant();if(word.Length<2)return null;
        string? Match(string start){foreach(var (id,_,words) in Actions)if(words.Split(' ').Any(w=>w.StartsWith(start,StringComparison.Ordinal)))return id;return null;}
        // The word as it is wins over its beginning: "darker" is the brightness, "dark" the look.
        return Match(word)??(word.Length>4?Match(word[..^2]):null);
    }

    internal static FindRow[] Open(IReadOnlyList<DockWindow> windows)=>windows.Take(OpenWindows).Select(w=>new FindRow(FindKind.Window,w.Name,w.Title,w)).ToArray();

    // The copied texts, newest first; a password never gets here, because the history does not keep it.
    internal static FindRow[] Copied(IReadOnlyList<ClipItem>? clips,StartSearchQuery? query=null)=>(clips??[]).Where(c=>c.Kind=="text"&&c.Text.Trim().Length>0&&(query==null||query.Match(c.Text)))
        .Take(Few).Select(c=>new FindRow(FindKind.Clip,c.Label.Trim() is {Length:>120} long_?long_[..120]:c.Label.Trim(),Localization.Format("Copied {0}¦find",NotificationCenterText.Ago(DateTimeOffset.UtcNow,c.Timestamp).ToLower(Localization.DisplayCulture)),c)).ToArray();
    private static readonly string[] questions="как что где почему зачем когда кто сколько какой какая какие how what where why when who which can".Split(' ');
    internal static bool Question(string text)=>text.Contains('?')||text.Trim().Split(' ') is {Length:>1} words&&questions.Contains(words[0].ToLowerInvariant());

    internal static FindGroup[] Find(string text,string filter,Settings settings,IReadOnlyList<DockWindow> windows,IReadOnlyList<InstalledApp> installed,IReadOnlyList<string> files,IReadOnlyList<ClipItem>? clips=null,Func<int,WindowsSetting[]>? windowsSettings=null,Func<string,string?>? where=null)
    {
        text=text.Trim();if(text.Length==0)return [];
        var query=new StartSearchQuery(text);bool all=filter==All;int most=all?Few:Many;var groups=new List<FindGroup>();
        void Put(string title,string key,IEnumerable<FindRow> rows)
        {
            if(!all&&filter!=key)return;var shown=rows.Take(most).ToArray();if(shown.Length>0)groups.Add(new(title,shown));
        }
        bool ask=all&&settings.StartSearchAi,question=ask&&Question(text);var mayAi=new FindGroup("May Ai",[new(FindKind.Ask,text,Localization.Text("Ask May Ai¦find"))]);
        if(question)groups.Add(mayAi);
        if(all&&Action(text) is {} act)groups.Add(new("Do it now¦find",[new(FindKind.Action,Actions.First(a=>a.Id==act).Title,"",act)]));
        if(all&&Copied(clips,query) is {Length:>0} copied)groups.Add(new("You copied¦find",copied));
        // An open window comes before its program: going there is what the person usually wants.
        var open=windows.Where(w=>query.Match(w.Name+" "+w.Title)).OrderByDescending(w=>query.TitleRank(w.Name)).ToArray();
        var several=open.GroupBy(w=>w.Name,StringComparer.CurrentCultureIgnoreCase).Where(g=>g.Skip(1).Any()).Select(g=>g.Key).ToHashSet(StringComparer.CurrentCultureIgnoreCase);
        var opened=open.Where(w=>query.Match(w.Name)).Select(w=>w.Name).ToHashSet(StringComparer.CurrentCultureIgnoreCase);
        var apps=!settings.StartSearchApps?[]:StartAppSearch.Match(installed,query,settings.StartPreferredAppVariants,settings,where).Where(a=>!opened.Contains(a.Name));
        Put("Programs",Apps,open.Select(w=>new FindRow(FindKind.Window,w.Name,several.Contains(w.Name)||!opened.Contains(w.Name)?w.Title:Localization.Text("Open, go to the window¦find"),w))
            .Concat(apps.Select(a=>new FindRow(FindKind.App,a.Name,Localization.Text("Application"),a.ToShortcut()))));
        Put("Files",Files,files.Select(path=>new FindRow(FindKind.File,System.IO.Path.GetFileName(System.IO.Path.TrimEndingDirectorySeparator(path)) is {Length:>0} name?name:path,CornerStartWindow.ShortPlace(path),path)));
        var own=StartUniversalSearch.Settings(query);var system=windowsSettings?.Invoke(most)??[];bool systemLead=WindowsSettingsSearch.Lead(system,text,own,query);
        void PutSystem()=>Put("Windows settings",Settings,system.Select(item=>new FindRow(FindKind.WindowsSetting,item.Title,Localization.Text(item.Place),item)));
        if(systemLead)PutSystem();
        Put("MayBi settings",Settings,own.Select(item=>new FindRow(FindKind.Setting,Localization.Text(item.Title),SettingsWindow.SearchResultPath(item).Replace("  /  "," › "),item))
            .Concat(StartUniversalSearch.Actions(query).Select(tool=>new FindRow(FindKind.Tool,Localization.Text(tool.Title),Localization.Text("Open MayBi tool"),tool.Id))));
        if(!systemLead)PutSystem();
        if(ask&&!question)groups.Add(mayAi);
        if(all&&settings.StartSearchWeb)groups.Add(new("Internet",[new(FindKind.Web,text,Localization.Format("Search in {0}",settings.StartSearchEngine))]));
        return groups.ToArray();
    }
}
