using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Media;

namespace MayBi;

internal readonly record struct DeviceUsage(string Key,long Start,long Stop,bool Camera);
internal sealed record DeviceUser(string Name,bool Camera,bool Microphone,string Key)
{
    internal string? Executable
    {
        get
        {
            string path=Key.Replace('#','\\');
            if(path.StartsWith(@"NonPackaged\",StringComparison.OrdinalIgnoreCase))path=path[12..];
            return path.Length>3&&char.IsAsciiLetter(path[0])&&path[1]==':'&&path[2]=='\\'
                &&path.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)?path:null;
        }
    }
}

internal static class PrivacyDotPolicy
{
    internal static bool Watched(bool visible,bool hiddenByUser,bool covered,bool tucked)=>visible&&!hiddenByUser&&!covered&&!tucked;

    internal static string Name(string key)
    {
        string name=key.Replace('#','\\').Split('\\').Last();
        if(name.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))name=name[..^4];
        else
        {
            int suffix=name.LastIndexOf('_');
            if(suffix>0)name=name[..suffix];
            name=name.Split('.').Last();
        }
        return name.Equals("MayBi",StringComparison.OrdinalIgnoreCase)?"MayBi":name;
    }

    // Windows writes the stop time only when an app releases the device. An app that crashed
    // leaves an open record behind, so an open record also needs a live process (see alive).
    internal static DeviceUser[] Active(IEnumerable<DeviceUsage> samples,bool microphone,Func<DeviceUsage,bool>? alive=null)
        =>samples.Where(x=>x.Start>0&&x.Stop==0&&(x.Camera||microphone)&&!string.IsNullOrWhiteSpace(x.Key)&&(alive?.Invoke(x)??true))
            .GroupBy(x=>x.Key,StringComparer.OrdinalIgnoreCase)
            .Select(group=>new DeviceUser(Name(group.Key),group.Any(x=>x.Camera),group.Any(x=>!x.Camera),group.Key))
            .Where(x=>x.Name.Length>0).OrderBy(x=>x.Name,StringComparer.OrdinalIgnoreCase).ToArray();

    // Start times are UTC file times. A process whose start time is unknown counts as live:
    // the dot may stay on a little longer, but it never hides a device that is in use.
    private const long ClockSlack=5*TimeSpan.TicksPerSecond;
    internal static bool Alive(long usageStart,long bootTime,IReadOnlyCollection<long?>? processStarts)
    {
        if(usageStart<bootTime-ClockSlack)return false;
        return processStarts==null||processStarts.Any(start=>start is not long created||created<=usageStart+ClockSlack);
    }

    // The dots keep one place on the island in every state. They stand one above the
    // other: closed in the end padding, centred on the row, so they never cover the pet next to
    // it; open in the empty side margin.
    internal const double DotSize=10;
    internal static System.Windows.Point Place(double host,double surface,double closedHeight,bool notch,bool open,int dots)
    {
        double right=Math.Max(0,(host-surface)/2)+surface-(notch?16:6)-(open?8:3);
        return open?new(right-DotSize,Math.Max(0,closedHeight/2-DotSize/2)):new(right-DotSize,Math.Max(0,(closedHeight-DotSize*dots)/2));
    }

    // Camera green as in the glow presets; the microphone is red, the usual sign of a recording.
    internal static Color ColorFor(bool camera)
        =>camera?FrameGlowPresets.ParseColor(FrameGlowPresets.Find("Mint").Colors[0])!.Value:Color.FromRgb(0xFF,0x4D,0x4F);
}
