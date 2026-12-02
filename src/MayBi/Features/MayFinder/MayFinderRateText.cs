using System;
using System.Globalization;
namespace MayBi;
internal static class MayFinderRateText
{
    internal static string Format(double? bytes,CultureInfo? culture=null)
    {
        if(bytes is not double value||!double.IsFinite(value)||value<0)return "—";
        if(value>0&&value<1)return "<1 "+Localization.Text("B/s");
        string[] units={"B/s","KB/s","MB/s","GB/s"};int unit=0;while(value>=1024&&unit<units.Length-1){value/=1024;unit++;}
        return value.ToString(value>=1000000?"0.##E+0":unit==0?"0":"0.#",culture??Localization.DisplayCulture)+" "+Localization.Text(units[unit]);
    }
    internal static string Capacity(double bytes,CultureInfo? culture=null)
    {
        if(!double.IsFinite(bytes)||bytes<0)return Localization.Text("Unavailable");
        string[] units={"B","KB","MB","GB","TB","PB"};int unit=0;
        while(bytes>=1024&&unit<units.Length-1){bytes/=1024;unit++;}
        return bytes.ToString(unit==0?"0":"0.#",culture??Localization.DisplayCulture)+" "+Localization.Text(units[unit]);
    }
}
