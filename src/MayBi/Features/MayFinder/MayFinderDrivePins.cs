using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace MayBi;

internal static class MayFinderDrivePins
{
    internal static string? Normalize(string? id)
    {
        string value=(id??"").Trim().TrimEnd('\\').ToUpperInvariant();
        return value.Length==2&&value[0]>='A'&&value[0]<='Z'&&value[1]==':'?value:null;
    }
    internal static string[] Selected(Settings settings)=>
        (settings.MayFinderEdgeDriveIds??[]).Select(Normalize).Where(id=>id!=null&&id!="C:").Cast<string>()
        .Concat(settings.MayFinderEdgeDiskEnabled?["C:"]:[]).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(id=>id).ToArray();
    internal static bool Enabled(Settings settings,string id)=>Selected(settings).Contains(Normalize(id));
    internal static void Set(Settings settings,string id,bool enabled)
    {
        var normalized=Normalize(id);if(normalized==null)return;
        if(normalized=="C:"){settings.MayFinderEdgeDiskEnabled=enabled;return;}
        settings.MayFinderEdgeDriveIds??=[];
        settings.MayFinderEdgeDriveIds.RemoveAll(value=>Normalize(value)==normalized);
        if(enabled)settings.MayFinderEdgeDriveIds.Add(normalized);
    }
    internal static string[] Available()
    {
        var ids=new List<string>();
        try{foreach(var drive in DriveInfo.GetDrives())try{if(drive.DriveType==DriveType.Fixed&&drive.IsReady&&Normalize(drive.Name) is string id)ids.Add(id);}catch{}}
        catch{}
        return ids.OrderBy(id=>id).ToArray();
    }
    internal static string Panel(string drive)=>drive=="C:"?"widget-disk":"widget-disk:"+drive;
    internal static string? FromPanel(string panel)=>panel=="widget-disk"?"C:":panel.StartsWith("widget-disk:",StringComparison.Ordinal)?Normalize(panel[12..]):null;
    internal static string Caption(string drive)=>Localization.Format("Disk {0}",drive);
}
