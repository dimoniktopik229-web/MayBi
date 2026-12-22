using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace MayBi;

internal static class PageFunctionTests
{
    internal static void Run(Action<string,bool> check)
    {
        Settings Read(string json)=>JsonSerializer.Deserialize<Settings>(json)!;
        var old=Read("{\"DesktopEffectPauseCovered\":false}");
        check("The old effect pause turns into both new ones",!old.DesktopEffectPauseFullscreen&&!old.DesktopEffectPauseMaximized);
        var split=new Settings{DesktopEffectPauseFullscreen=true,DesktopEffectPauseMaximized=false};
        var again=Read(JsonSerializer.Serialize(split));
        check("Separate effect pauses survive saving",again.DesktopEffectPauseFullscreen&&!again.DesktopEffectPauseMaximized);
        var target=new Settings();CustomizationProfile.Import(CustomizationProfile.Export(split),target);
        check("Separate effect pauses travel in a layout file",target.DesktopEffectPauseFullscreen&&!target.DesktopEffectPauseMaximized);

        var lists=new Settings{FrameGlowExcludedApps=new(){" vlc.exe ","VLC.EXE",""},ClipboardExcludedApps=null!,ClipboardKeepCount=9000};lists.Normalize();
        check("Program lists and the clipboard limit are cleaned",lists.FrameGlowExcludedApps.Count==1&&lists.FrameGlowExcludedApps[0]=="vlc.exe"&&lists.ClipboardExcludedApps.Count==0&&lists.ClipboardKeepCount==Settings.ClipboardKeepMaximum);
        check("Program lists stay out of layout files",!CustomizationProfile.Export(lists).Contains("vlc.exe"));
        var glow=PreferenceReset.ResetCandidate(lists,"FrameGlow");var clips=PreferenceReset.ResetCandidate(lists,"Clipboard");
        check("Reset clears the glow list and the clipboard limit",glow.FrameGlowExcludedApps.Count==0&&clips.ClipboardKeepCount==50);

        string folder=Path.Combine(Path.GetTempPath(),"MayBi-page-functions-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(folder);
        try
        {
            var backup=JsonNode.Parse(JsonSerializer.Serialize(new Settings()))!.AsObject();
            foreach(string key in new[]{"FrameGlowExcludedApps","ClipboardKeepCount","HideOverApps","StartSectionOrder"})backup.Remove(key);
            File.WriteAllText(Path.Combine(folder,"preference-backup.json"),backup.ToJsonString());
            var live=new Settings{ClipboardKeepCount=100};
            check("A backup from an older version still restores",PreferenceReset.RestoreCandidate(new Store(folder),live).ClipboardKeepCount==100);
        }
        finally{Directory.Delete(folder,true);}
    }
}
