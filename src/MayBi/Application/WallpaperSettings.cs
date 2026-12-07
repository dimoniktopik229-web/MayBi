using System;
using System.Collections.Generic;
using System.Linq;

namespace MayBi;

public sealed partial class Settings
{
    // Nothing is applied until the person presses Apply. These are MayBi's records,
    // never Wallpaper Engine's configuration or Workshop files.
    public bool WallpaperEnabled {get;set;}
    public List<WallpaperEntry> WallpaperLibrary {get;set;}=new();
    public List<WallpaperAssignment> WallpaperAssignments {get;set;}=new();
    public bool WallpaperPauseFullscreen {get;set;}=true;
    public bool WallpaperPauseMaximized {get;set;}=true;
    public bool WallpaperPauseBattery {get;set;}
    public bool WallpaperPausePerMonitor {get;set;}=true;
    public string WallpaperEnginePath {get;set;}="";
    public string WallpaperSceneHostPath {get;set;}="";
    public string WallpaperSceneAssetsPath {get;set;}="";
    // Live lock screen: MayBi's full-screen wallpaper and clock before Windows locks.
    public bool WallpaperLiveLockEnabled {get;set;}
    public int WallpaperLiveLockIdleMinutes {get;set;}=5;
    public bool WallpaperLiveLockSyncFrame {get;set;}=true;
    // Feed the current wallpaper to MayBi's Windhawk lock screen mod (native/LockScreenMod).
    public bool WallpaperLockModFeed {get;set;}
    public void NormalizeWallpapers()
    {
        WallpaperLiveLockIdleMinutes=LiveLockPolicy.NormalizeIdleMinutes(WallpaperLiveLockIdleMinutes);
        WallpaperEnginePath??="";WallpaperSceneHostPath??="";WallpaperSceneAssetsPath??="";
        WallpaperLibrary=(WallpaperLibrary??new()).Where(x=>x!=null&&!string.IsNullOrWhiteSpace(x.Path)).DistinctBy(x=>x.Path,StringComparer.OrdinalIgnoreCase).Take(1000).ToList();
        foreach(var entry in WallpaperLibrary)
        {
            entry.Id=string.IsNullOrWhiteSpace(entry.Id)?Guid.NewGuid().ToString("N"):entry.Id;entry.Name??="";entry.Kind=WallpaperLibraryService.Kind(entry.Path);entry.PreviewPath??="";
            entry.WorkshopId??="";entry.WorkshopSource=entry.WorkshopSource is "ProjectMedia" or "Cover" or "SceneMedia"?entry.WorkshopSource:"";
            // Existing imported video projects also become native videos. Preserve the
            // person's title, ID and display assignments; do not touch source projects.
            if(System.IO.Path.GetExtension(entry.Path).Equals(".json",StringComparison.OrdinalIgnoreCase)&&System.IO.File.Exists(entry.Path))
            {
                try{var resolved=WallpaperLibraryService.ReadProject(entry.Path);if(resolved.Kind is "Image" or "Video" or "Web"){entry.Path=resolved.Path;entry.Kind=resolved.Kind;entry.PreviewPath=resolved.PreviewPath;entry.WorkshopId=resolved.WorkshopId;entry.WorkshopSource=resolved.WorkshopSource;}}
                catch(Exception ex) when(ex is System.IO.IOException or System.Text.Json.JsonException or System.IO.InvalidDataException or UnauthorizedAccessException or ArgumentException){}
            }
        }
        WallpaperAssignments=(WallpaperAssignments??new()).Where(x=>x!=null&&WallpaperLibrary.Any(e=>e.Id==x.EntryId)&&!string.IsNullOrEmpty(x.Monitor)).DistinctBy(x=>x.Monitor,StringComparer.OrdinalIgnoreCase).Take(32).ToList();
        foreach(var assignment in WallpaperAssignments){if(!WallpaperPlacement.Choices.Contains(assignment.Placement))assignment.Placement="Fill";assignment.Volume=double.IsFinite(assignment.Volume)?Math.Clamp(assignment.Volume,0,1):0;assignment.Properties??=new();}
    }
}

public sealed class WallpaperEntry
{
    public string Id {get;set;}=Guid.NewGuid().ToString("N");
    public string Name {get;set;}="";
    public string Path {get;set;}="";
    public string Kind {get;set;}="Image";
    public string PreviewPath {get;set;}="";
    public string WorkshopId {get;set;}="";
    public string WorkshopSource {get;set;}="";
}

public sealed class WallpaperAssignment
{
    public string Monitor {get;set;}="";
    public string EntryId {get;set;}="";
    public string Placement {get;set;}="Fill";
    public double Volume {get;set;}
    public bool NativeWebApproved {get;set;}
    public bool NativeSceneApproved {get;set;}
    public Dictionary<string,System.Text.Json.JsonElement> Properties {get;set;}=new();
}

internal static class WallpaperPlacement
{
    internal static readonly string[] Choices={"Fill","Fit","Stretch","Center","Tile","Span"};
}
