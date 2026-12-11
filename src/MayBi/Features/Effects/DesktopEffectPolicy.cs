using System;

namespace MayBi;

// Which effect to draw right now. A chosen effect is drawn as is; "Seasons" follows the calendar
// (the south of the equator gets its own seasons) and "Weather" follows MayBi's last weather reading.
internal static class DesktopEffectPolicy
{
    internal static string Season(DateTime local,double? latitude)
    {
        int month=local.Month;
        if(latitude<0)month=(month+5)%12+1;
        return month switch{12 or 1 or 2=>"Snow",3 or 4 or 5=>"Sakura",6 or 7 or 8=>"Fireflies",_=>"Leaves"};
    }

    // Snow and rain fall as they do outside, fog stays fog, a clear night shows stars; a dry day shows nothing.
    // Without a recent reading the season stands in, so the desktop is never left guessing.
    internal static string Weather(WeatherSnapshot? weather,DateTimeOffset now,DateTime local,double? latitude)
    {
        if(weather==null||now-weather.Updated>TimeSpan.FromHours(6))return Season(local,latitude);
        return WeatherArtwork.ConditionAsset(weather.Code) switch
        {
            "snow"=>"Snow",
            "rain" or "storm"=>"Rain",
            "fog"=>"Fog",
            "sun" when !weather.Day=>"Stars",
            _=>"None"
        };
    }

    internal static string Resolve(Settings settings,DateTimeOffset now,DateTime local,WeatherSnapshot? weather)=>settings.DesktopEffect switch
    {
        "Seasons"=>Season(local,settings.WeatherLatitude),
        "Weather"=>Weather(weather,now,local,settings.WeatherLatitude),
        var kind when DesktopEffectLayer.Draws(kind)=>kind,
        _=>"None"
    };
}
