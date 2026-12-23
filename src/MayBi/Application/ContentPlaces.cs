using System;
using System.Collections.Generic;
using System.Linq;

namespace MayBi;

public sealed partial class Settings
{
    // Only what no other setting can say. Read and change places through ContentPlaces.Of and ContentPlaces.Set.
    public Dictionary<string,string> ContentPlaces {get;set;}=new();
}

// Every kind of content lives in one place: on the closed island, in the capsule beside it, or nowhere.
// Kinds that already had their own switch keep it as the truth, so the older pages and this one never disagree.
internal static class ContentPlaces
{
    internal const string Island="Island",Capsule="Capsule",Nowhere="Nowhere",Prefix="content-";
    internal static readonly string[] Kinds=["timer","power","event","task","copy","downloads","transfer","workspace","music","lyrics","record","mic","weather","battery","headphones","network","load","messages"];
    // These have had a capsule from the start; ActivityEnabledKinds is their switch.
    private static readonly string[] capsuleKinds=["record","event","power","workspace","transfer"];
    // The closed island draws these itself, so it never needs a published row for them.
    private static readonly string[] islandKinds=["timer","copy","downloads","music","lyrics","mic","weather"];
    // Always there while switched on, so on the island they give way to music.
    private static readonly string[] calmKinds=["task","battery","headphones","network","load","messages"];
    internal static bool DrawnByIsland(string kind)=>islandKinds.Contains(kind);
    internal static bool Calm(string kind)=>calmKinds.Contains(kind);

    internal static string Of(Settings settings,string kind)
    {
        string? chosen=settings.ContentPlaces.GetValueOrDefault(kind);
        if(capsuleKinds.Contains(kind))return settings.ActivityEnabledKinds.Contains(kind)?Capsule:chosen==Island?Island:Nowhere;
        return kind switch
        {
            "timer" or "copy" or "downloads"=>chosen??Island,
            "music"=>settings.ClosedMediaContent is "Title" or "Waveform"?Island:chosen??(settings.ClosedMediaContent=="None"?Nowhere:Island),
            // One switch rules lyrics everywhere.
            "lyrics"=>!settings.LyricsEnabled?Nowhere:settings.ClosedMediaContent=="Lyrics"?Island:chosen??Nowhere,
            "mic"=>settings.PrivacyDotEnabled?Island:chosen??Nowhere,
            "weather"=>settings.WeatherOnClosed?Island:chosen??Nowhere,
            _=>chosen??Nowhere
        };
    }
    internal static void Set(Settings settings,string kind,string place)
    {
        if(!Kinds.Contains(kind)||place is not (Island or Capsule or Nowhere))return;
        // One line of the closed island serves both music and lyrics.
        string music=Of(settings,"music"),lyrics=Of(settings,"lyrics");
        settings.ContentPlaces[kind]=place;
        if(capsuleKinds.Contains(kind))
        {
            settings.ActivityEnabledKinds.Remove(kind);
            if(place==Capsule)settings.ActivityEnabledKinds.Add(kind);
        }
        else switch(kind)
        {
            case "mic":settings.PrivacyDotEnabled=place==Island;break;
            case "weather":settings.WeatherOnClosed=place==Island;break;
            case "lyrics" or "music":
                if(kind=="music")music=place;else lyrics=place;
                settings.ContentPlaces["music"]=music;settings.ContentPlaces["lyrics"]=lyrics;
                if(kind=="lyrics"&&lyrics!=Nowhere)settings.LyricsEnabled=true;
                if(lyrics==Island){settings.ClosedMediaContent="Lyrics";}
                else if(music!=Island)settings.ClosedMediaContent="None";
                else if(settings.ClosedMediaContent is "None" or "Lyrics")settings.ClosedMediaContent="Title";
                break;
        }
        if(place==Capsule&&kind!="timer"&&!settings.ActivityKindOrder.Contains(kind))settings.ActivityKindOrder.Add(kind);
    }
    // Until the person decides, the main timer stays on the island and named timers in the capsule, as before.
    internal static bool TimerOnIsland(Settings settings)=>Of(settings,"timer")==Island;
    internal static bool NamedTimersInCapsule(Settings settings)=>settings.ContentPlaces.GetValueOrDefault("timer") is null or Capsule;
    internal static string KindOf(ProgressOperation operation)=>operation.Source==ProgressSource.Copy?"copy":"downloads";
    internal static IReadOnlyList<ProgressOperation> Transfers(Settings settings,IReadOnlyList<ProgressOperation> operations,string place)
    {
        if(operations.Count==0)return operations;
        string copy=Of(settings,"copy"),downloads=Of(settings,"downloads");
        if(copy==place&&downloads==place)return operations;
        return operations.Where(operation=>(KindOf(operation)=="copy"?copy:downloads)==place).ToArray();
    }
    internal static bool Uses(Settings settings,string kind)=>Of(settings,kind)!=Nowhere;
    internal static void Normalize(Settings settings)
    {
        settings.ContentPlaces??=new();
        foreach(var (kind,place) in settings.ContentPlaces.ToArray())
            if(!Kinds.Contains(kind)||place is not (Island or Capsule or Nowhere))settings.ContentPlaces.Remove(kind);
    }
}
