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

    internal static DeviceUser[] Active(IEnumerable<DeviceUsage> samples,bool microphone)
        =>samples.Where(x=>x.Start>0&&x.Stop==0&&(x.Camera||microphone)&&!string.IsNullOrWhiteSpace(x.Key))
            .GroupBy(x=>x.Key,StringComparer.OrdinalIgnoreCase)
            .Select(group=>new DeviceUser(Name(group.Key),group.Any(x=>x.Camera),group.Any(x=>!x.Camera),group.Key))
            .Where(x=>x.Name.Length>0).OrderBy(x=>x.Name,StringComparer.OrdinalIgnoreCase).ToArray();

    internal static Color ColorFor(bool camera)
        =>FrameGlowPresets.ParseColor(FrameGlowPresets.Find(camera?"Mint":"Sunset").Colors[0])!.Value;
}
