using System;
using System.Collections.Generic;
using System.Linq;

namespace MayBi;

public sealed record StartCommandAlias(string Phrase,string CommandId);

internal sealed record StartMayBiCommand(string Id,string Title,string Keywords);
// A render compares the same text against pinned, installed, settings and tool
// titles. Split once, preserving the exact untrimmed query for rank comparisons.
internal sealed class StartSearchQuery(string text)
{
    private readonly string[] words=text.Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries);
    internal string Text=>text;
    internal bool Match(string candidate)
    {
        foreach(string word in words)if(!candidate.Contains(word,StringComparison.CurrentCultureIgnoreCase))return false;
        return true;
    }
    // The same answer for long ready texts. Only the Turkish "i" needs the slow rules of a language for every letter.
    internal bool Finds(string candidate)
    {
        var rules=System.Globalization.CultureInfo.CurrentCulture.TwoLetterISOLanguageName is "tr" or "az"?StringComparison.CurrentCultureIgnoreCase:StringComparison.OrdinalIgnoreCase;
        foreach(string word in words)if(!candidate.Contains(word,rules))return false;
        return true;
    }
    internal int TitleRank(string title)=>title.Equals(text,StringComparison.CurrentCultureIgnoreCase)?3:title.StartsWith(text,StringComparison.CurrentCultureIgnoreCase)?2:Match(title)?1:0;
}
internal static class StartUniversalSearch
{
    // Every result maps to an existing MayBi page. Query text is never interpreted as a command line.
    internal static readonly StartMayBiCommand[] Commands=
    [new("files","File shelf","файлы полка добавить перетащить shelf files"),
     new("notifications","Notifications","уведомления сообщения история notifications"),
     new("timer","Timer","таймер минуты время timer"),new("focus","Focus","фокус работа перерыв focus"),
     new("tools-downloads","Downloads","загрузки история downloads"),new("tools-history","Local activity history","история действия журнал activity history"),
     new("tools-pc-health","PC status","диагностика компьютер процессор память диск pc status diagnostics")];
    internal static bool Match(string text,string query)=>new StartSearchQuery(query).Match(text);
    internal static int TitleRank(string title,string query)=>new StartSearchQuery(query).TitleRank(title);
    internal static int LocalizedTitleRank(string title,StartSearchQuery query)=>Math.Max(query.TitleRank(title),query.TitleRank(Localization.Text(title)));
    // The raw index contains only static category/control descriptors. Localized
    // captions are still resolved per match, never cached across language changes.
    private static readonly Lazy<SettingsSearchItem[]> SettingsIndex=new(SettingsWindow.BuildSettingsSearchIndex);
    internal static SettingsSearchItem[] Settings(string query)=>Settings(new StartSearchQuery(query));
    // Hundreds of settings are compared at every letter, so their words in the chosen language are put together once.
    private static (string Language,(SettingsSearchItem Item,string Words)[] Rows) spoken=("",[]);
    internal static SettingsSearchItem[] Settings(StartSearchQuery query)
    {
        if(spoken.Language!=Localization.Language)spoken=(Localization.Language,SettingsIndex.Value.Select(item=>(item,Localization.Text(item.Title)+" "+item.Title+" "+item.Keywords)).ToArray());
        // Words typed in the other keyboard layout are found too, when as they are they mean nothing.
        return Found(query) is {Length:>0} found?found:Found(new StartSearchQuery(MayDockLibrarySearch.SwapLayout(query.Text)));
        static SettingsSearchItem[] Found(StartSearchQuery query)=>spoken.Rows.Where(row=>query.Finds(row.Words)).Select(row=>row.Item)
            .OrderByDescending(item=>LocalizedTitleRank(item.Title,query))
            .DistinctBy(item=>item.Title).Take(5).ToArray();
    }
    /// <summary>Gets the list of settings ready before the first letter.</summary>
    internal static void Warm(){Settings(new StartSearchQuery("-"));WindowsSettingsSearch.Warm();}
    internal static StartMayBiCommand[] Actions(string query,IEnumerable<string>? visibleToolTitles=null)=>Actions(new StartSearchQuery(query),visibleToolTitles);
    internal static StartMayBiCommand[] Actions(StartSearchQuery query,IEnumerable<string>? visibleToolTitles=null)
    {
        var visible=new HashSet<string>(visibleToolTitles??Array.Empty<string>(),StringComparer.OrdinalIgnoreCase);
        return Destinations.Value
            .Where(item=>!visible.Contains(item.Title) && query.Match(Localization.Text(item.Title)+" "+item.Title+" "+item.Keywords))
            .OrderByDescending(item=>LocalizedTitleRank(item.Title,query)).DistinctBy(e=>e.Id).Take(5).ToArray();
    }
    private static readonly Lazy<StartMayBiCommand[]> Destinations=new(()=>Commands
        .Concat(MayBiTools.Entries.Select(e=>new StartMayBiCommand(e.Id,e.Title,e.Title)))
        .DistinctBy(entry=>entry.Id).ToArray());
    internal static IReadOnlyList<StartMayBiCommand> AliasDestinations()=>Destinations.Value;
    internal static List<StartCommandAlias> NormalizeAliases(IEnumerable<StartCommandAlias>? entries)=>(entries??[])
        .Where(entry=>entry!=null&&ValidAliasPhrase(entry.Phrase)&&Destinations.Value.Any(target=>target.Id==entry.CommandId))
        .Select(entry=>entry with{Phrase=entry.Phrase.Trim()})
        .DistinctBy(entry=>entry.Phrase,StringComparer.OrdinalIgnoreCase).Take(32).ToList();
    internal static bool ValidAliasPhrase(string? phrase)=>!string.IsNullOrWhiteSpace(phrase)&&phrase.Trim().Length<=64
        &&phrase.Any(char.IsLetter)&&!phrase.Any(char.IsControl);
    internal static StartMayBiCommand? MatchAlias(IEnumerable<StartCommandAlias> aliases,string query)
    {
        var alias=aliases.FirstOrDefault(item=>item.Phrase.Equals(query.Trim(),StringComparison.OrdinalIgnoreCase));
        return alias==null?null:Destinations.Value.FirstOrDefault(item=>item.Id==alias.CommandId);
    }
}
