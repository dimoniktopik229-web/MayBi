using System;
using System.Collections.Generic;
using System.Linq;

namespace MayBi;

public sealed partial class Settings
{
    // Spark's small wardrobe. "Auto" follows holidays, then the weather, then the season;
    // "Manual" keeps the one accessory the person picked. AutoOff lists accessories that
    // automatic mode should never choose (comma separated ids, nothing personal).
    public bool PetSparkAccessories {get;set;}=true;
    public string PetSparkAccessoryMode {get;set;}="Auto";
    public string PetSparkAccessory {get;set;}="NewYear";
    public bool PetSparkAccessoryHolidays {get;set;}=true;
    public bool PetSparkAccessoryWeather {get;set;}=true;
    public bool PetSparkAccessorySeasons {get;set;}=true;
    public string PetSparkAccessoryAutoOff {get;set;}="";

    internal void NormalizeSparkAccessories()
    {
        PetSparkAccessoryMode=PetSparkAccessoryMode=="Manual"?"Manual":"Auto";
        PetSparkAccessory=SparkAccessories.Normalize(PetSparkAccessory);
        PetSparkAccessoryAutoOff=SparkAccessories.JoinOff(SparkAccessories.ParseOff(PetSparkAccessoryAutoOff));
    }

    internal void ResetSparkAccessories()
    {
        PetSparkAccessories=true;PetSparkAccessoryMode="Auto";PetSparkAccessory="NewYear";
        PetSparkAccessoryHolidays=PetSparkAccessoryWeather=PetSparkAccessorySeasons=true;PetSparkAccessoryAutoOff="";
    }
}

internal static class SparkAccessories
{
    internal static readonly string[] Ids=["NewYear","Winter","Snow","Rain","Sunglasses","Straw","Flower","Autumn","Witch","Heart","Party","Crown"];
    // Party hat and crown are only worn when picked by hand.
    internal static readonly string[] AutoIds=["NewYear","Heart","Witch","Snow","Rain","Winter","Sunglasses","Flower","Straw","Autumn"];
    internal static string Normalize(string? id)=>Array.IndexOf(Ids,id??"")>=0?id!:"NewYear";
    internal static string Caption(string id)=>id switch
    {
        "NewYear"=>"New Year hat","Winter"=>"Beanie and scarf","Snow"=>"Snow on top","Rain"=>"Rain hat",
        "Sunglasses"=>"Sunglasses","Straw"=>"Straw hat","Flower"=>"Spring flower","Autumn"=>"Beret and leaf",
        "Witch"=>"Witch hat","Heart"=>"Valentine heart","Party"=>"Party hat","Crown"=>"Crown",_=>id
    };
    // When automatic mode puts each accessory on, in a few words.
    internal static string When(string id)=>id switch
    {
        "NewYear"=>"20 December to 10 January","Heart"=>"14 February","Witch"=>"25 October to 1 November",
        "Snow"=>"When it snows","Rain"=>"When it rains","Winter"=>"In frost and in winter",
        "Sunglasses"=>"On hot sunny days","Flower"=>"In spring and on 8 March","Straw"=>"In summer","Autumn"=>"In autumn",_=>""
    };

    internal static HashSet<string> ParseOff(string? text)
    {
        var off=new HashSet<string>(StringComparer.Ordinal);
        foreach(var part in (text??"").Split(',',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries))
            if(Array.IndexOf(AutoIds,part)>=0)off.Add(part);
        return off;
    }
    internal static string JoinOff(IReadOnlySet<string> off)=>string.Join(",",AutoIds.Where(off.Contains));
    internal static bool AutoAllowed(Settings s,string id)=>!ParseOff(s.PetSparkAccessoryAutoOff).Contains(id);
    internal static void SetAutoAllowed(Settings s,string id,bool allowed)
    {
        var off=ParseOff(s.PetSparkAccessoryAutoOff);
        if(allowed)off.Remove(id);else if(Array.IndexOf(AutoIds,id)>=0)off.Add(id);
        s.PetSparkAccessoryAutoOff=JoinOff(off);
    }

    // Holidays come first, then a recent weather reading, then the season. Each rule
    // can be switched off, and so can each accessory; then the next rule speaks.
    internal static string? Resolve(Settings s,DateTime local,DateTimeOffset now,WeatherSnapshot? weather)
    {
        if(!s.PetSparkAccessories)return null;
        if(s.PetSparkAccessoryMode=="Manual")return Normalize(s.PetSparkAccessory);
        var off=ParseOff(s.PetSparkAccessoryAutoOff);
        string? Allowed(string? id)=>id!=null&&!off.Contains(id)?id:null;
        if(s.PetSparkAccessoryHolidays&&Allowed(Holiday(local)) is {} holiday)return holiday;
        if(s.PetSparkAccessoryWeather&&Allowed(FromWeather(weather,now)) is {} sky)return sky;
        if(s.PetSparkAccessorySeasons&&Allowed(Season(local,s.WeatherLatitude)) is {} season)return season;
        return null;
    }

    internal static string? Holiday(DateTime local)=>(local.Month,local.Day) switch
    {
        (12,>=20) or (1,<=10)=>"NewYear",
        (2,14)=>"Heart",
        (3,8)=>"Flower",
        (10,>=25) or (11,1)=>"Witch",
        _=>null
    };

    // Only a reading from the last six hours counts, like the desktop weather effect.
    internal static string? FromWeather(WeatherSnapshot? weather,DateTimeOffset now)
    {
        if(weather==null||now-weather.Updated>TimeSpan.FromHours(6))return null;
        double celsius=weather.Key.EndsWith("|Fahrenheit",StringComparison.Ordinal)?(weather.Temperature-32)/1.8:weather.Temperature;
        string sky=WeatherArtwork.ConditionAsset(weather.Code);
        if(sky=="snow")return "Snow";
        if(sky is "rain" or "storm")return "Rain";
        if(celsius<=0)return "Winter";
        if(sky=="sun"&&weather.Day&&celsius>=25)return "Sunglasses";
        return null;
    }

    // South of the equator the seasons are turned around, as for the desktop effect.
    internal static string Season(DateTime local,double? latitude)=>DesktopEffectPolicy.Season(local,latitude) switch
    {
        "Snow"=>"Winter","Sakura"=>"Flower","Fireflies"=>"Straw",_=>"Autumn"
    };
}
