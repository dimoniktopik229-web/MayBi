using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace MayBi;

public enum SmartClipKind { Text, Link, Image, Color }

/// <summary>Derived presentation only: the original clipboard text and persisted kind are never changed.</summary>
public sealed record SmartClip(SmartClipKind Kind,string Hex="",string Rgb="",string CleanedLink="");

/// <summary>Another text form of a clip that the history may copy. Labels are English captions.</summary>
public readonly record struct ClipVariant(string Id,string Label,string Value);

/// <summary>Size of a text clip as people count it.</summary>
public readonly record struct ClipTextStats(int Characters,int Words,int Lines);

public static class SmartClipboard
{
    private static readonly Regex HexPattern=new(@"\A#(?:[0-9a-fA-F]{3}|[0-9a-fA-F]{6})\z",RegexOptions.CultureInvariant);
    private static readonly Regex RgbPattern=new(@"\Argb\(\s*([0-9]{1,3})\s*,\s*([0-9]{1,3})\s*,\s*([0-9]{1,3})\s*\)\z",RegexOptions.CultureInvariant|RegexOptions.IgnoreCase);
    public static string DescribeImage(ClipImageInfo info)
    {
        const int kib=1024,mib=kib*kib;
        var size=info.Bytes<mib
            ? Localization.Format("{0} KB",Math.Max(1,(info.Bytes+kib/2)/kib))
            : Localization.Format("{0} MB",(info.Bytes/(double)mib).ToString("F1",Localization.DisplayCulture));
        return $"{info.Width}×{info.Height} · {size}";
    }
    public static bool Matches(ClipItem item,string query,string filter)
    {
        if(filter=="pinned"&&!item.Pinned)return false;
        if(filter!="all"&&filter!="pinned"&&!string.Equals(Classify(item).Kind.ToString(),filter,StringComparison.OrdinalIgnoreCase))return false;
        var category=item.Category??"";var text=item.Text??"";
        foreach(var term in (query??"").Split(' ',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries))
            if(!text.Contains(term,StringComparison.OrdinalIgnoreCase)&&!category.Contains(term,StringComparison.OrdinalIgnoreCase))return false;
        return true;
    }
    public static SmartClip Classify(ClipItem item)
    {
        if(item.Kind=="image")return new(SmartClipKind.Image);
        var text=item.Text ?? "";
        int r,g,b;
        if(HexPattern.IsMatch(text))
        {
            var digits=text[1..];
            if(digits.Length==3)digits=$"{digits[0]}{digits[0]}{digits[1]}{digits[1]}{digits[2]}{digits[2]}";
            r=int.Parse(digits[..2],NumberStyles.HexNumber,CultureInfo.InvariantCulture);
            g=int.Parse(digits[2..4],NumberStyles.HexNumber,CultureInfo.InvariantCulture);
            b=int.Parse(digits[4..],NumberStyles.HexNumber,CultureInfo.InvariantCulture);
        }
        else
        {
            var rgb=RgbPattern.Match(text);
            if(!rgb.Success || !int.TryParse(rgb.Groups[1].Value,out r) || !int.TryParse(rgb.Groups[2].Value,out g) || !int.TryParse(rgb.Groups[3].Value,out b) || r>255 || g>255 || b>255)
            {
                // Only http(s) text can become a link; skip the throwing validator for ordinary text.
                var trimmed=text.AsSpan().Trim();
                if(trimmed.Length==0 || trimmed.Length>8192 || !trimmed.StartsWith("http",StringComparison.OrdinalIgnoreCase))return new(SmartClipKind.Text);
                try { return new(SmartClipKind.Link,CleanedLink:CleanLink.Clean(text)); }
                catch(ArgumentException) { return new(SmartClipKind.Text); }
                catch(UriFormatException) { return new(SmartClipKind.Text); }
            }
        }
        return new(SmartClipKind.Color,$"#{r:X2}{g:X2}{b:X2}",$"rgb({r}, {g}, {b})");
    }

    private static readonly Regex Spaces=new(@"\s+",RegexOptions.CultureInvariant);

    /// <summary>The text forms Copy may offer besides the original. Each differs from the source and from the others.</summary>
    public static IReadOnlyList<ClipVariant> Variants(ClipItem item)
    {
        var result=new List<ClipVariant>();var text=item.Text??"";var kind=Classify(item);
        void Add(string id,string label,string value){if(value.Length>0&&value!=text&&result.All(v=>v.Value!=value))result.Add(new(id,label,value));}
        switch(kind.Kind)
        {
            case SmartClipKind.Link:Add("clean","Copy cleaned link",kind.CleanedLink);break;
            case SmartClipKind.Color:Add("hex","Copy HEX",kind.Hex);Add("rgb","Copy RGB",kind.Rgb);break;
            case SmartClipKind.Text:
                Add("trim","Copy without extra spaces",text.Trim());
                Add("line","Copy as one line",Spaces.Replace(text," ").Trim());
                Add("upper","Copy in UPPERCASE",text.ToUpper(Localization.DisplayCulture));
                Add("lower","Copy in lowercase",text.ToLower(Localization.DisplayCulture));
                break;
        }
        return result;
    }
    /// <summary>True when <paramref name="value"/> is the clip itself or one of its offered variants.</summary>
    public static bool IsOfferedText(ClipItem item,string value)=>value==(item.Text??"")||Variants(item).Any(v=>v.Value==value);

    public static ClipTextStats Stats(string? text)
    {
        text??="";if(text.Length==0)return new(0,0,0);
        int characters=new StringInfo(text.Replace("\r\n","\n")).LengthInTextElements;
        int words=text.Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries).Length;
        int lines=text.Replace("\r\n","\n").Split('\n').Length;
        return new(characters,words,lines);
    }

    /// <summary>Host without "www." and the rest of a link, for a two-tone row. Empty host when the text is not an http(s) link.</summary>
    public static (string Host,string Tail) LinkParts(string? text)
    {
        if(!Uri.TryCreate((text??"").Trim(),UriKind.Absolute,out var uri)||(uri.Scheme!=Uri.UriSchemeHttp&&uri.Scheme!=Uri.UriSchemeHttps)||uri.Host.Length==0)return ("","");
        var host=uri.Host;if(host.StartsWith("www.",StringComparison.OrdinalIgnoreCase))host=host[4..];
        var rest=uri.PathAndQuery=="/"?"":uri.PathAndQuery;rest+=uri.Fragment;
        return (host,rest);
    }

    /// <summary>"pinned", "today", "yesterday", "week" or "earlier", the section a clip is listed under.</summary>
    public static string Section(ClipItem item,DateTime today)
    {
        if(item.Pinned)return "pinned";
        var day=item.Timestamp.ToLocalTime().Date;today=today.Date;
        if(day>=today)return "today";
        if(day==today.AddDays(-1))return "yesterday";
        if(day>today.AddDays(-7))return "week";
        return "earlier";
    }
    public static readonly string[] Sections={"pinned","today","yesterday","week","earlier"};
    public static string SectionTitle(string section)=>section switch{"pinned"=>"Pinned","today"=>"Today","yesterday"=>"Yesterday","week"=>"This week",_=>"Earlier"};

    /// <summary>Merged, ordered ranges of <paramref name="text"/> that match any search term, ignoring case.</summary>
    public static IReadOnlyList<(int Start,int Length)> Highlights(string? text,string? query)
    {
        var ranges=new List<(int Start,int End)>();text??="";
        if(text.Length==0)return Array.Empty<(int,int)>();
        foreach(var term in (query??"").Split(' ',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries).Distinct(StringComparer.OrdinalIgnoreCase))
            for(int at=text.IndexOf(term,StringComparison.OrdinalIgnoreCase);at>=0&&ranges.Count<64;at=text.IndexOf(term,at+term.Length,StringComparison.OrdinalIgnoreCase))ranges.Add((at,at+term.Length));
        if(ranges.Count==0)return Array.Empty<(int,int)>();
        ranges.Sort((a,b)=>a.Start.CompareTo(b.Start));
        var merged=new List<(int Start,int Length)>();int start=ranges[0].Start,end=ranges[0].End;
        foreach(var range in ranges.Skip(1)){if(range.Start<=end){end=Math.Max(end,range.End);continue;}merged.Add((start,end-start));start=range.Start;end=range.End;}
        merged.Add((start,end-start));return merged;
    }

    /// <summary>How many clips each filter would show, for the filter chips.</summary>
    public static int Count(IEnumerable<ClipItem> clips,string filter)=>clips.Count(c=>Matches(c,"",filter));
}
