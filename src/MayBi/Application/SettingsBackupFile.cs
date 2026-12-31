using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace MayBi;

// Saves MayBi preferences to a file and loads them back, either all of them or
// one settings section. Only the preferences that "Reset" also knows about are
// written: notes, tasks, keys, history and other personal content never leave.
internal static class SettingsBackupFile
{
    internal const string Extension=".maybi-backup";
    internal const int MaxBytes=4*1024*1024;
    private const string Format="maybi.backup.v1";
    private static readonly JsonSerializerOptions Pretty=new(){WriteIndented=true};
    // Written by MayBi while it is used, not chosen: what was opened, shown or picked and when, and the dock layouts
    // that were replaced, with the apps in them. Such records stay on the computer they come from; a file made by
    // an older version may still hold them.
    private static readonly HashSet<string> LocalHistory=new(StringComparer.Ordinal)
    {
        nameof(Settings.MayDockLibraryUsage),nameof(Settings.MayDockLibraryAddedAt),nameof(Settings.WallpaperRecent),nameof(Settings.RecentColors),
        nameof(Settings.PresetScheduleLastAppliedRule),nameof(Settings.MayDockPreviousLayout),nameof(Settings.MayDockPreviousLibraryLayout),nameof(Settings.MayDockLibraryIconImportUndo),
    };

    internal static string Export(Settings settings,string? category)
    {
        if(category!=null&&!PreferenceReset.Categories.ContainsKey(category))throw new ArgumentException("Unknown settings section.",nameof(category));
        var values=new SortedDictionary<string,JsonElement>(StringComparer.Ordinal);
        foreach(string key in PreferenceReset.KeysFor(category).Where(key=>!LocalHistory.Contains(key)))
        {
            var property=typeof(Settings).GetProperty(key);
            if(property==null||!property.CanRead)continue;
            values[key]=JsonSerializer.SerializeToElement(property.GetValue(settings),property.PropertyType);
        }
        return JsonSerializer.Serialize(new SortedDictionary<string,object>(StringComparer.Ordinal)
        {
            ["format"]=Format,["scope"]=category??"All",["version"]=OfficialUpdates.InstalledVersion.ToString(),["values"]=values,
        },Pretty);
    }

    // Nothing is written that this version could not read back; a copy already there goes only after a complete new one.
    internal static void Write(string path,Settings settings,string? category)
    {
        string json=Export(settings,category);
        _=ImportCandidate(json,settings,out _);
        FreshTempFile.Replace(new MemoryStream(Encoding.UTF8.GetBytes(json),false),path);
    }

    internal static string Read(string path)
    {
        using var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
        RequireSize(file.Length);
        using var text=new StreamReader(file);
        return text.ReadToEnd();
    }

    private static void RequireSize(long bytes)
    {
        const double Megabyte=1024*1024;
        if(bytes>MaxBytes)throw new InvalidDataException(Localization.Format("The settings file takes {0} MB. MayBi reads files up to {1} MB.",
            (Math.Ceiling(bytes/Megabyte*10)/10).ToString("0.0",Localization.DisplayCulture),MaxBytes/Megabyte));
    }

    // The per-display panels belong to MayDock and MayStage alike, so they are no part of either section.
    internal const string DisplaysTitle="Independent displays";
    private static bool Imported(string key)=>!LocalHistory.Contains(key)&&typeof(Settings).GetProperty(key) is {CanRead:true,CanWrite:true}&&
        // MayBi finds these programs itself; a file never chooses them.
        key is not (nameof(Settings.WallpaperEnginePath) or nameof(Settings.WallpaperSceneHostPath) or nameof(Settings.StartEverythingPath));

    // What loading the candidate would change, by the keys that a file can carry. The category is a section, or DisplaysTitle.
    internal static List<(string Category,string Key)> Differences(Settings current,Settings candidate)
    {
        // The candidate is normalized, so that alone must not look like a change from the file.
        var before=PreferenceReset.CloneOf(current);before.Normalize();
        var sections=PreferenceReset.Categories.SelectMany(pair=>pair.Value.Select(key=>(Category:pair.Key,Key:key)))
            .Concat(PreferenceReset.KeysFor(null).Select(key=>(Category:DisplaysTitle,Key:key)));
        return sections.DistinctBy(item=>item.Key).Where(item=>Imported(item.Key)&&Value(before,item.Key)!=Value(candidate,item.Key)).ToList();
        static string Value(Settings settings,string key){var property=typeof(Settings).GetProperty(key)!;return JsonSerializer.Serialize(property.GetValue(settings),property.PropertyType);}
    }

    // Returns a changed copy; nothing is applied until the owner reviews it and presses Apply.
    internal static Settings ImportCandidate(string json,Settings target,out int applied)
    {
        RequireSize(Encoding.UTF8.GetByteCount(json));
        using var document=JsonDocument.Parse(json);
        var root=document.RootElement;
        if(root.ValueKind!=JsonValueKind.Object||!root.TryGetProperty("format",out var format)||format.GetString()!=Format
            ||!root.TryGetProperty("values",out var values)||values.ValueKind!=JsonValueKind.Object)
            throw new InvalidDataException("This is not a MayBi backup file.");
        var allowed=PreferenceReset.KeysFor(null).Concat(PreferenceReset.Categories.Values.SelectMany(v=>v)).ToHashSet(StringComparer.Ordinal);
        var candidate=PreferenceReset.CloneOf(target);
        applied=0;
        foreach(var entry in values.EnumerateObject())
        {
            if(!allowed.Contains(entry.Name)||LocalHistory.Contains(entry.Name))continue;
            var property=typeof(Settings).GetProperty(entry.Name);
            if(property==null||!property.CanWrite)continue;
            object? value;
            try{value=JsonSerializer.Deserialize(entry.Value.GetRawText(),property.PropertyType);}
            catch(JsonException){throw new InvalidDataException("The backup has an invalid value: "+entry.Name);}
            if(value==null&&Nullable.GetUnderlyingType(property.PropertyType)==null&&property.PropertyType.IsValueType)continue;
            property.SetValue(candidate,value);applied++;
        }
        if(applied==0)throw new InvalidDataException("The backup file has no MayBi preferences.");
        // MayBi starts these programs, so a file from someone else must not choose them.
        candidate.WallpaperEnginePath=target.WallpaperEnginePath;
        candidate.WallpaperSceneHostPath=target.WallpaperSceneHostPath;
        candidate.StartEverythingPath=EverythingLocator.Resolve(target.StartEverythingPath);
        KeepCornerPrograms(candidate,target);
        candidate.Normalize();
        return candidate;
    }

    // A screen corner can run any command, so a command from a file is not taken: that corner stays as it is here.
    private static void KeepCornerPrograms(Settings candidate,Settings target)
    {
        static string Keep(string? file,string here)=>file!=null&&HotCornerPolicy.Split(file) is ("Open",{Length:>0})?here:file!;
        candidate.HotCornerTopLeft=Keep(candidate.HotCornerTopLeft,target.HotCornerTopLeft);candidate.HotCornerTopRight=Keep(candidate.HotCornerTopRight,target.HotCornerTopRight);
        candidate.HotCornerBottomLeft=Keep(candidate.HotCornerBottomLeft,target.HotCornerBottomLeft);candidate.HotCornerBottomRight=Keep(candidate.HotCornerBottomRight,target.HotCornerBottomRight);
        candidate.HotCornerLeft=Keep(candidate.HotCornerLeft,target.HotCornerLeft);candidate.HotCornerRight=Keep(candidate.HotCornerRight,target.HotCornerRight);
        foreach(var (monitor,set) in candidate.HotCornerMonitors??new())
        {
            if(set==null)continue;
            // A display without corners of its own uses the common ones.
            var here=target.HotCornerMonitors.GetValueOrDefault(monitor)??new HotCornerSet
            {
                TopLeft=target.HotCornerTopLeft,TopRight=target.HotCornerTopRight,BottomLeft=target.HotCornerBottomLeft,BottomRight=target.HotCornerBottomRight,
                Left=target.HotCornerLeft,Right=target.HotCornerRight
            };
            set.TopLeft=Keep(set.TopLeft,here.TopLeft);set.TopRight=Keep(set.TopRight,here.TopRight);set.BottomLeft=Keep(set.BottomLeft,here.BottomLeft);
            set.BottomRight=Keep(set.BottomRight,here.BottomRight);set.Left=Keep(set.Left,here.Left);set.Right=Keep(set.Right,here.Right);
        }
    }
}
