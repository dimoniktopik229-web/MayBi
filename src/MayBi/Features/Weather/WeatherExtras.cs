using System;
using System.Linq;

namespace MayBi;

public sealed partial class Settings
{
    // Icon and degrees on the closed island, next to the clock.
    public bool WeatherOnClosed {get;set;}
    // One notice about an hour before rain starts.
    public bool WeatherRainWarning {get;set;}
}
internal static class RainWarning
{
    private static bool Wet(int code)=>WeatherArtwork.ConditionAsset(code) is "rain" or "storm";
    // The first wet hour starting within the next hour and a quarter, if it is dry now.
    internal static WeatherHour? Coming(WeatherSnapshot data,DateTimeOffset now)
    {
        if(Wet(data.Code))return null;
        var local=now.UtcDateTime.AddSeconds(data.UtcOffsetSeconds);
        return data.Hours.FirstOrDefault(h=>WeatherSchedule.LocalStamp(h.Stamp) is {} at&&at>local&&at-local<=TimeSpan.FromMinutes(75)&&(Wet(h.Code)||h.RainChance>=70));
    }
}
