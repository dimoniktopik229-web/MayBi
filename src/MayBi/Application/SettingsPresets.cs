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
    // Machine-specific choices stay as they are on this PC.
    private static readonly HashSet<string> Kept=new(StringComparer.Ordinal){"AutoStart","StartupMode","UiLanguage","SettingsShowAll"};

    internal static string Capture(Settings s)=>JsonSerializer.Serialize(s);

    internal static bool Apply(string snapshot,Settings target)
    {
        Settings? source;
        try{source=JsonSerializer.Deserialize<Settings>(snapshot);}catch(JsonException){return false;}
        if(source==null)return false;
        source.Normalize();
        foreach(var property in typeof(Settings).GetProperties())
            if(property.CanRead&&property.CanWrite&&property.GetIndexParameters().Length==0&&!Kept.Contains(property.Name))
                property.SetValue(target,property.GetValue(source));
        return true;
    }

    internal static SettingsPresetLibrary Normalize(SettingsPresetLibrary? library)
    {
        library??=new();
        library.Presets=(library.Presets??new()).Where(p=>p!=null&&!string.IsNullOrWhiteSpace(p.Name)&&p.Snapshot.Length>0)
            .Select(p=>{p.Name=p.Name.Trim();if(p.Name.Length>48)p.Name=p.Name[..48];return p;})
            .DistinctBy(p=>p.Name,StringComparer.CurrentCultureIgnoreCase).Take(Limit).ToList();
        return library;
    }

    // Saving under a name that exists replaces that preset.
    internal static bool Save(SettingsPresetLibrary library,string name,Settings s,DateTime now)
    {
        name=name.Trim();
        if(name.Length==0)return false;
        if(name.Length>48)name=name[..48];
        int at=library.Presets.FindIndex(p=>p.Name.Equals(name,StringComparison.CurrentCultureIgnoreCase));
        var preset=new SettingsPreset{Name=name,Saved=now,Snapshot=Capture(s)};
        if(at>=0){library.Presets[at]=preset;return true;}
        if(library.Presets.Count>=Limit)return false;
        library.Presets.Insert(0,preset);
        return true;
    }
}
