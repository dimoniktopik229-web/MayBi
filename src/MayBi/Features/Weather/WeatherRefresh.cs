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
        (s.ToolEnabled("weather") || s.HoverPeek && HoverPagePolicy.Pages(s).Contains("weather") || MayFinderSlotSettings.ActiveSource(s)=="Weather" || s.DesktopEffect=="Weather");
    internal WeatherDemand WeatherNeed=>Weather.AnyVisible?WeatherDemand.Visible:WeatherInUse(Settings) && overlay?.UserHidden!=true?WeatherDemand.Background:WeatherDemand.None;
    private static bool WeatherUserAway(){var info=new WeatherLastInputInfo{Size=(uint)Marshal.SizeOf<WeatherLastInputInfo>()};return GetWeatherLastInputInfo(ref info) && unchecked((uint)Environment.TickCount-info.Time)>30u*60*1000;}
    internal void WeatherTick(bool immediate=false)
    {
        if(diagnosticMode || Weather==null || quitting)return;var now=DateTimeOffset.UtcNow;
        if(!immediate && now>=weatherCheckedAt && now-weatherCheckedAt<TimeSpan.FromSeconds(15))return;weatherCheckedAt=now;
        try{Weather.Tick(Settings,WeatherNeed,now,WeatherUserAway(),NetworkInterface.GetIsNetworkAvailable);}catch(Exception ex){Store.Log(ex);}
    }
}
