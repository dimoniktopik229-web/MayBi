using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace MayBi;

public sealed partial class Settings
{
    // Nothing is applied until the person presses Apply. These are MayBi's records,
    // never Wallpaper Engine's configuration or Workshop files.
    public bool WallpaperEnabled {get;set;}
    public string WallpaperQuality {get;set;}="Balanced";
    public int WallpaperFps {get;set;}=30;
    public string WallpaperSceneResolution {get;set;}="Display";
    public bool WallpaperShowTypeBadges {get;set;}=true;
    public bool WallpaperRememberManagerTab {get;set;}=true;
    public string WallpaperManagerHomeTab {get;set;}="collection";
    public List<WallpaperEntry> WallpaperLibrary {get;set;}=new();
    public List<WallpaperAssignment> WallpaperAssignments {get;set;}=new();
    public List<WallpaperAssignment> WallpaperProfiles {get;set;}=new();
    public List<WallpaperLockProfile> WallpaperLockProfiles {get;set;}=new();
    // The wallpapers that were on the screens last, newest first.
    public List<WallpaperRecent> WallpaperRecent {get;set;}=new();
    public bool WallpaperRestoreLockScreenFrame {get;set;}=true;
    public bool WallpaperPauseFullscreen {get;set;}=true;
    public bool WallpaperPauseMaximized {get;set;}=true;
    // Games in a window too, and the Gaming mode. A profile from before this switch follows its full-screen one.
    public bool WallpaperPauseGames {get=>wallpaperPauseGames??WallpaperPauseFullscreen;set=>wallpaperPauseGames=value;}
    private bool? wallpaperPauseGames;
    // Common volume of all wallpapers in percent, on top of each wallpaper's own.
    public int WallpaperVolume {get;set;}=100;
    // What wallpaper sound does while another program plays: Keep, Lower or Mute.
    public string WallpaperOtherAudio {get;set;}="Keep";
    public bool WallpaperPauseBattery {get;set;}
    // Freeze live wallpapers while CPU or GPU use stays above this percentage; 0 turns it off.
    public int WallpaperPauseBusy {get;set;}
    public bool WallpaperPauseLocked {get;set;}=true;
    public bool WallpaperPausePerMonitor {get;set;}=true;
    // Scenes that MayBi plays itself may react to the music (its sound, title and cover), and to the pointer and
    // clicks on the empty desktop. Turning the second off leaves the parallax of image wallpapers alone.
    public bool WallpaperSceneMusic {get;set;}=true;
    public bool WallpaperSceneMouse {get;set;}=true;
    // Parallax: image wallpapers follow the pointer in 3D. Off until the person turns it on.
    public bool WallpaperParallaxEnabled {get;set;}
    public string WallpaperParallaxStyle {get;set;}="Depth";
    public int WallpaperParallaxStrength {get;set;}=45;
    public int WallpaperParallaxSmoothness {get;set;}=60;
    public bool WallpaperParallaxInvert {get;set;}
    public bool WallpaperParallaxPauseBattery {get;set;}=true;
    // Live lock screen: MayBi's full-screen wallpaper and clock before Windows locks.
    public bool WallpaperLiveLockEnabled {get;set;}
    public int WallpaperLiveLockIdleMinutes {get;set;}=5;
    public bool WallpaperLiveLockSyncFrame {get;set;}=true;
    // The clock on MayBi's lock screen: "Classic" (semibold with a shadow), "Center" (thin and large), "Side" or
    // "Capsule" (music and its buttons under the clock). What stands beside it does not touch "Classic", except the date.
    public string WallpaperLiveLockClock {get;set;}="Center";
    public bool WallpaperLiveLockDate {get;set;}=true;
    public bool WallpaperLiveLockWeather {get;set;}=true;
    public bool WallpaperLiveLockMusic {get;set;}
    public bool WallpaperLiveLockEvent {get;set;}
    // "Press any key": "Fade" (leaves after three seconds), "Always" or "Hide".
    public string WallpaperLiveLockHint {get;set;}="Fade";
    internal static readonly string[] LiveLockClocks=["Classic","Center","Side","Capsule"],LiveLockHints=["Fade","Always","Hide"];
    // Feed the current wallpaper to MayBi's Windhawk lock screen mod (native/LockScreenMod). Off by default.
    public bool WallpaperLockModFeed {get;set;}
    public string WallpaperEnginePath {get;set;}="";
    public string WallpaperSceneHostPath {get;set;}="";
    public string WallpaperSceneAssetsPath {get;set;}="";
    internal static readonly int[] WallpaperBusyChoices=[0,70,85,95];
    public void NormalizeWallpapers()
    {
        if(!WallpaperRenderOptions.QualityChoices.Contains(WallpaperQuality))WallpaperQuality="Balanced";
        if(!WallpaperRenderOptions.FpsChoices.Contains(WallpaperFps))WallpaperFps=30;
        if(!WallpaperRenderOptions.ResolutionChoices.Contains(WallpaperSceneResolution))WallpaperSceneResolution="Display";
        if(WallpaperManagerHomeTab is not ("collection" or "workshop"))WallpaperManagerHomeTab="collection";
        WallpaperPauseGames=WallpaperPauseGames;
        WallpaperVolume=Math.Clamp(WallpaperVolume,0,100);
        if(!WallpaperAudioPolicy.Modes.Contains(WallpaperOtherAudio))WallpaperOtherAudio="Keep";
        if(Array.IndexOf(WallpaperBusyChoices,WallpaperPauseBusy)<0)WallpaperPauseBusy=0;
        if(!ParallaxOptions.Styles.Contains(WallpaperParallaxStyle))WallpaperParallaxStyle="Depth";
        WallpaperParallaxStrength=Math.Clamp(WallpaperParallaxStrength,5,100);WallpaperParallaxSmoothness=Math.Clamp(WallpaperParallaxSmoothness,0,100);
        if(!LiveLockClocks.Contains(WallpaperLiveLockClock))WallpaperLiveLockClock="Center";
        if(!LiveLockHints.Contains(WallpaperLiveLockHint))WallpaperLiveLockHint="Fade";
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
        WallpaperProfiles=(WallpaperProfiles??new()).Where(x=>x!=null&&WallpaperLibrary.Any(e=>e.Id==x.EntryId)&&!string.IsNullOrEmpty(x.Monitor)).DistinctBy(x=>(x.EntryId,x.Monitor.ToUpperInvariant())).Take(4000).ToList();
        var libraryIds=WallpaperLibrary.Select(entry=>entry.Id).ToHashSet(StringComparer.Ordinal);
        WallpaperLockProfiles=(WallpaperLockProfiles??new()).Where(profile=>profile!=null&&libraryIds.Contains(profile.EntryId))
            .DistinctBy(profile=>profile.EntryId).ToList();
        WallpaperRecent=(WallpaperRecent??new()).Where(item=>item!=null&&libraryIds.Contains(item.EntryId)).DistinctBy(item=>item.EntryId).Take(WallpaperRecentPolicy.Maximum).ToList();
        foreach(var profile in WallpaperLockProfiles)
        {
            if(profile.Placement is not ("Fill" or "Fit" or "Stretch"))profile.Placement="Fill";
            profile.Brightness=Math.Max(.3,WallpaperRenderOptions.Brightness(profile.Brightness));
            profile.Blur=WallpaperRenderOptions.Blur(profile.Blur);
            profile.FramePosition=double.IsFinite(profile.FramePosition)?Math.Clamp(profile.FramePosition,0,100):25;
            profile.Properties??=new();
        }
        foreach(var assignment in WallpaperAssignments.Concat(WallpaperProfiles))
        {
            if(!WallpaperPlacement.Choices.Contains(assignment.Placement))assignment.Placement="Fill";
            assignment.Volume=double.IsFinite(assignment.Volume)?Math.Clamp(assignment.Volume,0,1):0;
            assignment.Brightness=WallpaperRenderOptions.Brightness(assignment.Brightness);assignment.Blur=WallpaperRenderOptions.Blur(assignment.Blur);assignment.Speed=WallpaperRenderOptions.Speed(assignment.Speed);assignment.Properties??=new();
        }
        // History remembers controls, never an approval to start a renderer.
        foreach(var profile in WallpaperProfiles){profile.NativeWebApproved=false;profile.NativeSceneApproved=false;}
    }
}

public sealed class WallpaperRecent
{
    public string EntryId {get;set;}="";
    // When it was last on a screen, in UTC.
    public DateTime At {get;set;}
}

public sealed class WallpaperLockProfile
{
    public string EntryId {get;set;}="";
    public string Placement {get;set;}="Fill";
    public double Brightness {get;set;}=1;
    public double Blur {get;set;}
    public double FramePosition {get;set;}=25;
    public Dictionary<string,JsonElement> Properties {get;set;}=new();
}

public sealed class WallpaperEntry
{
    public string Id {get;set;}=Guid.NewGuid().ToString("N");
    public string Name {get;set;}="";
    // A file, or the web address of a wallpaper added from a link.
    public string Path {get;set;}="";
    public string Kind {get;set;}="Image";
    public string PreviewPath {get;set;}="";
    public string WorkshopId {get;set;}="";
    public string WorkshopSource {get;set;}="";
    // Optional: older libraries have neither field; they read as not favourite and older than any dated entry.
    public bool Favorite {get;set;}
    public DateTime? AddedAt {get;set;}
}

public sealed class WallpaperAssignment
{
    public string Monitor {get;set;}="";
    public string EntryId {get;set;}="";
    public string Placement {get;set;}="Fill";
    public double Volume {get;set;}
    public double Brightness {get;set;}=1;
    public double Blur {get;set;}
    public double Speed {get;set;}=1;
    public bool NativeWebApproved {get;set;}
    public bool NativeSceneApproved {get;set;}
    public Dictionary<string,System.Text.Json.JsonElement> Properties {get;set;}=new();
}

internal static class WallpaperPlacement
{
    internal static readonly string[] Choices={"Fill","Fit","Stretch","Center","Tile","Span"};
}
