using System;
using System.Windows.Media;

namespace MayBi;

public sealed partial class Settings
{
    // Spark in the Start corner: None (no hat), Island (the island's outfit) or Own.
    public string StartPetOutfit {get;set;}="None";
    public string StartPetAccessory {get;set;}="NewYear";
}
internal static class StartPetOutfit
{
    internal static readonly string[] Modes=["None","Island","Own"];
    internal static string Normalize(string? value)=>Array.IndexOf(Modes,value)>=0?value!:"None";
    internal static string? Resolve(Settings settings,DateTime local,DateTimeOffset now,WeatherSnapshot? weather)=>Normalize(settings.StartPetOutfit) switch
    {
        "Island"=>SparkAccessories.Resolve(settings,local,now,weather),
        "Own"=>SparkAccessories.Normalize(settings.StartPetAccessory),
        _=>null
    };
}
