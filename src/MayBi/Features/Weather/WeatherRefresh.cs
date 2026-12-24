using System;
using System.Linq;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
namespace MayBi;

// One schedule shared by the full page, hover glance and left weather capsule.
public sealed partial class App
{
    private DateTimeOffset weatherCheckedAt;
    [StructLayout(LayoutKind.Sequential)] private struct WeatherLastInputInfo{public uint Size;public uint Time;}
    [DllImport("user32.dll",EntryPoint="GetLastInputInfo")] private static extern bool GetWeatherLastInputInfo(ref WeatherLastInputInfo info);
    internal static bool WeatherInUse(Settings s)=>WeatherService.Key(s).Length>0 &&
        (s.ToolEnabled("weather") || s.HoverPeek && HoverPagePolicy.Pages(s).Contains("weather") || MayFinderSlotSettings.ActiveSource(s)=="Weather" || s.DesktopEffect=="Weather" || s.WeatherOnClosed || ContentPlaces.Uses(s,"weather") || s.WeatherRainWarning || s.PetScreenWeather && s.PetCharacter=="Spark" || s.WallpaperLiveLockEnabled && s.WallpaperLiveLockWeather && s.WallpaperLiveLockClock!="Classic");
    internal WeatherDemand WeatherNeed=>Weather.AnyVisible?WeatherDemand.Visible:WeatherInUse(Settings) && overlay?.UserHidden!=true?WeatherDemand.Background:WeatherDemand.None;
    internal static WeatherDemand WeatherPause(WeatherDemand need,bool hidden)=>hidden&&need==WeatherDemand.Background?WeatherDemand.None:need;
    private static bool WeatherUserAway(){var info=new WeatherLastInputInfo{Size=(uint)Marshal.SizeOf<WeatherLastInputInfo>()};return GetWeatherLastInputInfo(ref info) && unchecked((uint)Environment.TickCount-info.Time)>30u*60*1000;}
    private string warnedRain="";
    private void WarnAboutRain(DateTimeOffset now)
    {
        if(!Settings.WeatherRainWarning||Weather.Saved(Settings) is not {} data||RainWarning.Coming(data,now) is not {} hour)return;
        // Hours of one rainy day share a warning, so a wet afternoon says it once.
        string day=hour.Stamp.Length>=10?hour.Stamp.Substring(0,10):"";
        if(day==warnedRain)return;warnedRain=day;
        PostNotice(new("weather",Localization.Text("Rain within an hour"),Localization.Format("From {0}, take an umbrella",hour.Time)));
    }
    internal void WeatherTick(bool immediate=false)
    {
        if(diagnosticMode || Weather==null || quitting)return;var now=DateTimeOffset.UtcNow;
        if(!immediate && now>=weatherCheckedAt && now-weatherCheckedAt<TimeSpan.FromSeconds(15))return;weatherCheckedAt=now;
        // Nobody sees the island over a game or a film: no download until it is back, then an old forecast refreshes at once.
        var need=WeatherPause(WeatherNeed,overlay?.HiddenByFullscreen==true);
        try{Weather.Tick(Settings,need,now,WeatherUserAway(),NetworkInterface.GetIsNetworkAvailable);WarnAboutRain(now);}catch(Exception ex){Store.Log(ex);}
    }
}
