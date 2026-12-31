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

    // Windows writes the stop time only when an app lets go of the device. An app that crashed can leave an open
    // record behind, so an open record also needs a program that can be using it ("alive").
    internal static DeviceUser[] Active(IEnumerable<DeviceUsage> samples,bool microphone,Func<DeviceUsage,bool>? alive=null)
        =>samples.Where(x=>x.Start>0&&x.Stop==0&&(x.Camera||microphone)&&!string.IsNullOrWhiteSpace(x.Key)&&(alive?.Invoke(x)??true))
            .GroupBy(x=>x.Key,StringComparer.OrdinalIgnoreCase)
            .Select(group=>new DeviceUser(Name(group.Key),group.Any(x=>x.Camera),group.Any(x=>!x.Camera),group.Key))
            .Where(x=>x.Name.Length>0).OrderBy(x=>x.Name,StringComparer.OrdinalIgnoreCase).ToArray();

    // Start times are UTC file times. Null instead of the list, or of one start, means that Windows did not say: then
    // the device counts as in use, because a dot too long is better than a camera nobody is told about.
    private const long Slack=5*TimeSpan.TicksPerSecond;
    internal static bool Alive(long usageStart,long bootTime,IReadOnlyCollection<long?>? processStarts)
        =>usageStart>=bootTime-60*TimeSpan.TicksPerSecond&&(processStarts==null||processStarts.Any(start=>start is not {} created||created<=usageStart+Slack));

    internal static Color ColorFor(bool camera)
        =>FrameGlowPresets.ParseColor(FrameGlowPresets.Find(camera?"Mint":"Sunset").Colors[0])!.Value;
}
