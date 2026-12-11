using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace MayBi;

// Ranks library search results so the first tile (and Enter) is the best match.
// Scores are only compared with each other; 0 means the item does not match.
internal static class MayDockLibrarySearch
{
    internal const int Exact=1000,Prefix=900,WordStart=800,Contains=600,AllWords=550,Initials=500,FileName=400;
    // A query typed with the wrong keyboard layout ranks just below the same match typed correctly.
    private const int SwappedPenalty=40;
    private const string Latin="qwertyuiop[]asdfghjkl;'zxcvbnm,.`";
    private const string Cyrillic="йцукенгшщзхъфывапролджэячсмитьбюё";

    internal static string Normalize(string? text)
    {
        if(string.IsNullOrWhiteSpace(text))return "";
        var lower=text.Trim().ToLower(CultureInfo.CurrentCulture).Replace('ё','е');
        // Collapse runs of whitespace so "visual  studio" still matches.
        return string.Join(' ',lower.Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries));
    }

    // Converts text typed in the other keyboard layout (ЙЦУКЕН and QWERTY).
    internal static string SwapLayout(string text)
    {
        var chars=text.ToCharArray();bool changed=false;
        for(int i=0;i<chars.Length;i++)
        {
            char c=char.ToLowerInvariant(chars[i]);
            int latin=Latin.IndexOf(c);if(latin>=0){chars[i]=Cyrillic[latin];changed=true;continue;}
            int cyrillic=Cyrillic.IndexOf(c);if(cyrillic>=0){chars[i]=Latin[cyrillic];changed=true;}
        }
        return changed?new string(chars):text;
    }

    internal static int Score(Settings s,Shortcut item,string query)
    {
        string q=Normalize(query);if(q.Length==0)return 1;
        string id=MayDockLibraryPolicy.Id(item);
        string personal=DockPersonalization.Name(s,id,item.Name);
        int best=Math.Max(ScoreText(personal,q),ScoreText(item.Name,q));
        best=Math.Max(best,ScoreFile(item,q));
        if(best>=Exact)return best;
        string swapped=Normalize(SwapLayout(q));
        if(swapped!=q)
        {
            int other=Math.Max(Math.Max(ScoreText(personal,swapped),ScoreText(item.Name,swapped)),ScoreFile(item,swapped));
            if(other>0)best=Math.Max(best,other-SwappedPenalty);
        }
        return best;
    }

    internal static int ScoreText(string? text,string normalizedQuery)
    {
        string t=Normalize(text),q=normalizedQuery;
        if(t.Length==0||q.Length==0)return 0;
        if(t==q)return Exact;
        if(t.StartsWith(q,StringComparison.Ordinal))return Prefix;
        var words=Words(text!);
        if(words.Any(w=>w.StartsWith(q,StringComparison.Ordinal)))return WordStart;
        if(t.Contains(q,StringComparison.Ordinal))return Contains;
        var parts=q.Split(' ',StringSplitOptions.RemoveEmptyEntries);
        if(parts.Length>1&&parts.All(p=>t.Contains(p,StringComparison.Ordinal)))return AllWords;
        if(q.Length>=2&&!q.Contains(' ')&&words.Count>=2&&string.Concat(words.Select(w=>w[0])).StartsWith(q,StringComparison.Ordinal))return Initials;
        return 0;
    }

    // "code" finds Visual Studio Code through Code.exe; packaged apps have no file name.
    private static int ScoreFile(Shortcut item,string q)
    {
        if(item.AppId!=null||q.Length<2||string.IsNullOrWhiteSpace(item.Target))return 0;
        string stem;
        try{stem=Path.GetFileNameWithoutExtension(Environment.ExpandEnvironmentVariables(item.Target.Trim()));}
        catch(ArgumentException){return 0;}
        string t=Normalize(stem);
        if(t.Length==0)return 0;
        if(t==q||t.StartsWith(q,StringComparison.Ordinal))return FileName+50;
        return t.Contains(q,StringComparison.Ordinal)&&q.Length>=3?FileName:0;
    }

    // Word starts, including CamelCase parts, so "ps" finds "PhotoShop" and "vs" "Visual Studio".
    internal static List<string> Words(string text)
    {
        var words=new List<string>();var current=new System.Text.StringBuilder();
        char previous='\0';
        foreach(char c in text.Trim())
        {
            if(!char.IsLetterOrDigit(c))
            {
                if(current.Length>0){words.Add(Normalize(current.ToString()));current.Clear();}
                previous=c;continue;
            }
            if(current.Length>0&&char.IsUpper(c)&&char.IsLower(previous)){words.Add(Normalize(current.ToString()));current.Clear();}
            current.Append(c);previous=c;
        }
        if(current.Length>0)words.Add(Normalize(current.ToString()));
        return words;
    }

    // The visible part of a name that matches the query, for highlighting.
    internal static (int Start,int Length)? Highlight(string name,string query)
    {
        string q=query.Trim();if(q.Length==0||string.IsNullOrEmpty(name))return null;
        foreach(var candidate in new[]{q,SwapLayout(q)})
        {
            int at=CultureInfo.CurrentCulture.CompareInfo.IndexOf(name,candidate,CompareOptions.IgnoreCase,out int length);
            if(at>=0&&length>0)return(at,length);
        }
        return null;
    }

    // Stable: equally good matches keep the caller's sort order unless one was opened more often.
    internal static IEnumerable<Shortcut> Rank(Settings s,IEnumerable<Shortcut> items,string query)
    {
        if(Normalize(query).Length==0)return items;
        return items.Select(item=>(Item:item,Score:Score(s,item,query))).Where(x=>x.Score>0)
            .OrderByDescending(x=>x.Score)
            .ThenByDescending(x=>s.MayDockLibraryUsage.TryGetValue(MayDockLibraryPolicy.Id(x.Item),out var usage)?usage.Count:0)
            .Select(x=>x.Item);
    }
}
