using System;
using System.Collections.Generic;
using System.Linq;

namespace MayBi;

internal static class FunctionIconCatalog
{
    internal static readonly (string Id,string Caption)[] Icons=[
        ("screen","Screen"),("file-text","Document"),("nav-launch","Grid"),("notes","Notes"),("nav-focus","Timer"),
        ("phone","Phone"),("volume","Sound"),("settings","Settings"),("clipboard","Clipboard"),("image","Image"),
        ("calendar","Calendar"),("folder","Folder"),("bell","Bell"),("search","Search"),("nav-media","Media")];
    internal static string Resolve(Settings? settings,string id,string fallback)
        => settings?.FunctionIcons.TryGetValue(id,out var icon)==true&&Icons.Any(x=>x.Id==icon)?icon:fallback;
    internal static string Default(QuickAccessEntry entry)=>entry.Id switch{"tools-ocr"=>"file-text","tools-workspaces"=>"nav-launch","tools-event"=>"nav-focus",_=>entry.Icon};
    internal static string Activity(Settings? settings,string id,string fallback)=>Resolve(settings,id switch
        {"record"=>"tools-record","event-countdown"=>"tools-event","workspace-restore"=>"tools-workspaces","phone-transfer"=>"tools-phone","maybi-url-download"=>"tools-downloads",_=>id},fallback);
    internal static int Signature(Settings settings)
    {
        var hash=new HashCode();foreach(var item in settings.FunctionIcons.OrderBy(x=>x.Key,StringComparer.Ordinal)){hash.Add(item.Key);hash.Add(item.Value);}return hash.ToHashCode();
    }
}
public sealed partial class Settings
{
    public Dictionary<string,string> FunctionIcons {get;set;}=new(StringComparer.Ordinal);
    private void NormalizeFunctionIcons()
    {
        FunctionIcons=(FunctionIcons??new()).Where(x=>QuickAccessCatalog.Find(x.Key)!=null&&FunctionIconCatalog.Icons.Any(icon=>icon.Id==x.Value))
            .ToDictionary(x=>x.Key,x=>x.Value,StringComparer.Ordinal);
    }
}
