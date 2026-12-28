using System;
using System.Globalization;
namespace MayBi;

// Settings examples remain synthetic and never borrow the live service or write its cache.
internal static class WeatherPresentation
{
    internal static double FromCelsius(double value,string units)=>units=="Fahrenheit"?value*1.8+32:value;
    internal static string Temperature(double value,string units)=>value.ToString("0",Localization.DisplayCulture)+(units=="Fahrenheit"?"°F":"°C");
    internal static WeatherSnapshot Sample(Settings settings,DateTimeOffset now)
    {
        double Unit(double value)=>FromCelsius(value,settings.WeatherUnits);
        var local=now.ToLocalTime();
        var snapshot=new WeatherSnapshot{Key=WeatherService.Key(settings),Updated=now,Temperature=Unit(21),FeelsLike=Unit(21),High=Unit(23),Low=Unit(16),Day=true,Code=2,Wind=10,Humidity=42,RainChance=0,UtcOffsetSeconds=(int)local.Offset.TotalSeconds};
        var next=new DateTime(local.Year,local.Month,local.Day,local.Hour,0,0).AddHours(1);
        double[] temperatures=[22,23,23,22,21,20,19,18];
        for(int i=0;i<temperatures.Length;i++)
        {
            var hour=next.AddHours(i);
            snapshot.Hours.Add(new(){Time=hour.ToString("HH:mm",CultureInfo.InvariantCulture),Stamp=hour.ToString("yyyy-MM-dd'T'HH:mm",CultureInfo.InvariantCulture),Temperature=Unit(temperatures[i]),Code=2,Day=hour.Hour is >=6 and <19,RainChance=0});
        }
        return snapshot;
    }
}
