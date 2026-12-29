using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace MayBi;

// A preset is the person's own saved copy of every MayBi setting, kept beside settings.json.
public sealed class SettingsPreset
{
    public string Name {get;set;}="";
    public DateTime Saved {get;set;}
    public string Snapshot {get;set;}="";
    // An imported file. Only what it carries is changed, whatever else the person set since.
    public string Shared {get;set;}="";
}

public sealed class SettingsPresetLibrary
{
    public List<SettingsPreset> Presets {get;set;}=new();
    // The settings just before the last preset was put in, for "Back to before".
    public string? Before {get;set;}
}

internal static class SettingsPresetPolicy
{
    internal const string Document="settings-presets";
    internal const int Limit=24;
    internal const int NameLimit=48;
    internal static StringComparer NameComparer=>StringComparer.CurrentCultureIgnoreCase;
    // The preset scheduler and machine-specific choices belong to the current profile. So do the clipboard rules:
    // switching the history off or lowering its limit deletes saved items, pinned ones too.
    private static readonly HashSet<string> Kept=new(PreferenceReset.Categories["Clipboard"],StringComparer.Ordinal){"AutoStart","StartupMode","UiLanguage","SettingsShowAll","HomePinnedSettings",
        nameof(Settings.PresetScheduleEnabled),nameof(Settings.PresetScheduleRules),nameof(Settings.PresetScheduleLastAppliedRule)};

    internal static string Capture(Settings s)=>JsonSerializer.Serialize(s);

    internal static bool Apply(string snapshot,Settings target)
    {
        Settings? source;
        try{source=JsonSerializer.Deserialize<Settings>(snapshot);}catch(JsonException){return false;}
        if(source==null)return false;
        ThemePalette.Migrate(source);source.Normalize();
        foreach(var property in typeof(Settings).GetProperties())
            if(property.CanRead&&property.CanWrite&&property.GetIndexParameters().Length==0&&!Kept.Contains(property.Name))
                property.SetValue(target,property.GetValue(source));
        return true;
    }

    internal static string Snapshot(SettingsPreset preset,Settings current)=>
        !string.IsNullOrEmpty(preset.Shared)&&SettingsPresetFile.TryRead(preset.Shared,current,out _,out var overlaid)?overlaid:preset.Snapshot;

    internal static Settings? Read(string snapshot)
    {
        try{var s=JsonSerializer.Deserialize<Settings>(snapshot);if(s!=null){ThemePalette.Migrate(s);s.Normalize();}return s;}catch(JsonException){return null;}
    }

    // The areas of MayBi a preset would change compared with the current settings, in a fixed order.
    internal static readonly (string Area,string[] Prefixes)[] Areas=
    [
        ("Look & colors",["Theme","Accent","UiAccent","MayFinderStyle","Glass","Island","Surface","Corner","Font","Text","ContextMenu","Settings"]),
        ("Island",["Width","Height","Dock","Tuck","Hide","Always","Panel","Hover","Widgets","QuickAccess","Status"]),
        ("Music & sound",["Media","Waveform","Lyrics","Volume","Audio","Closed"]),
        ("MayDock",["MayDock"]),("MayStage",["MayStage","Stage"]),
        ("MayBi Start",["Start"]),("Notifications",["Notification","Quiet"]),
        ("Wallpapers",["Wallpaper"]),("Effects",["DesktopEffect"]),
        ("Game mode",["GameBoost","Gaming"]),("Performance",["Eco","Interface"]),
    ];

    internal static List<string> Changes(Settings preset,Settings current)
    {
        var areas=new List<string>();bool other=false;
        foreach(var property in typeof(Settings).GetProperties())
        {
            if(!property.CanRead||!property.CanWrite||property.GetIndexParameters().Length>0||Kept.Contains(property.Name))continue;
            if(JsonSerializer.Serialize(property.GetValue(preset))==JsonSerializer.Serialize(property.GetValue(current)))continue;
            var area=Areas.FirstOrDefault(a=>a.Prefixes.Any(prefix=>property.Name.StartsWith(prefix,StringComparison.Ordinal))).Area;
            if(area==null)other=true;else if(!areas.Contains(area))areas.Add(area);
        }
        areas.Sort((x,y)=>Array.FindIndex(Areas,a=>a.Area==x).CompareTo(Array.FindIndex(Areas,a=>a.Area==y)));
        if(other)areas.Add("Other");
        return areas;
    }

    // How many individual settings the preset would change.
    internal static int ChangeCount(Settings preset,Settings current)=>typeof(Settings).GetProperties().Count(property=>
        property.CanRead&&property.CanWrite&&property.GetIndexParameters().Length==0&&!Kept.Contains(property.Name)&&
        JsonSerializer.Serialize(property.GetValue(preset))!=JsonSerializer.Serialize(property.GetValue(current)));

    internal static SettingsPresetLibrary Normalize(SettingsPresetLibrary? library)
    {
        library??=new();
        library.Presets=(library.Presets??new()).Where(p=>p!=null&&!string.IsNullOrWhiteSpace(p.Name)&&!string.IsNullOrEmpty(p.Snapshot))
            .Select(p=>{p.Name=p.Name.Trim();if(p.Name.Length>NameLimit)p.Name=p.Name[..NameLimit];return p;})
            .DistinctBy(p=>p.Name,NameComparer).Take(Limit).ToList();
        return library;
    }

    // Saving under a name that exists replaces that preset.
    internal static bool Save(SettingsPresetLibrary library,string name,Settings s,DateTime now)
    {
        name=name.Trim();
        if(name.Length==0)return false;
        if(name.Length>NameLimit)name=name[..NameLimit];
        int at=library.Presets.FindIndex(p=>NameComparer.Equals(p.Name,name));
        var preset=new SettingsPreset{Name=name,Saved=now,Snapshot=Capture(s)};
        if(at>=0){library.Presets[at]=preset;return true;}
        if(library.Presets.Count>=Limit)return false;
        library.Presets.Insert(0,preset);
        return true;
    }
}
