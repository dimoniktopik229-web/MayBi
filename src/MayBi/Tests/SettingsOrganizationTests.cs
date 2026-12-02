using System;
using System.Linq;
using System.Text.Json;
namespace MayBi;
internal static class SettingsOrganizationTests
{
    internal static void Run(Action<string,Action> test)
    {
        void Assert(bool condition){if(!condition)throw new Exception("Settings organization invariant failed");}
        test("Settings organization preserves every category and routes island options separately from Start",()=>
        {
            var ids=SettingsWindow.AuditCategories.Select(c=>c.Id).ToArray();
            string[] expected={"Home","Application","Notifications","Performance","Appearance","Ambience","Motion","Layout","Visibility","Controls","Content","Audio","Clipboard","Weather","System","StartMenu","Launch","MayDock","MayStage","MayFinder","Wallpapers","AI","ActivityCapsules","CaptureTools","DesktopTools","SmartWarnings","ModeFeatures","WidgetBuilder","OrganizationTools"};
            Assert(ids.Length==ids.Distinct().Count() && ids.ToHashSet().SetEquals(expected));
            Assert(new[]{"ActivityCapsules","CaptureTools","DesktopTools","SmartWarnings","MayDock","MayStage"}.All(id=>SettingsWindow.AuditCategories.Single(c=>c.Id==id).Group=="Desktop"));
            Assert(new[]{"Appearance","Ambience","Motion","Layout","Visibility","Controls","Content","Audio","Clipboard","Weather","System"}.All(id=>SettingsWindow.AuditCategories.Single(c=>c.Id==id).Group=="Island"));
            Assert(SettingsWindow.AuditSections("StartMenu").Contains("Start monitoring") && !SettingsWindow.AuditSections("MayFinder").Contains("Start monitoring"));
            Assert(SettingsWindow.AuditSections("Appearance").Contains("Pet appearance") && !SettingsWindow.AuditSections("StartMenu").Contains("Pet appearance"));
            Assert(SettingsWindow.AuditSections("Visibility").Contains("Floating widget visibility"));
            Assert(SettingsWindow.AuditSections("MayFinder").Contains("Left capsule") && SettingsWindow.AuditSections("MayFinder").Contains("Edge monitoring"));
            Assert(SettingsWindow.AuditSections("MayDock").SequenceEqual(new[]{"MayDock","Application library","Independent displays","Original Windows taskbars"}));
            Assert(SettingsWindow.AuditSections("MayStage").SequenceEqual(new[]{"Stage placement and visibility","Stage thumbnails","Stage groups","Independent displays","MayStage app rules"}));
            Assert(new[]{"Music on the island","Playback visualization","Windows sound","Closed media display","Media sources","Lyrics"}
                .All(section=>SettingsWindow.AuditSections("Audio").Contains(section)));
            Assert(!SettingsWindow.AuditSections("MayFinder").Contains("MayStage"));
        });
        test("Settings search routes monitoring visibility to Start and pins and slot to Finder",()=>
        {
            var index=SettingsWindow.AuditSearchIndex();
            Assert(index.Any(i=>i.Control=="Show CPU widget" && i.Category=="StartMenu"));
            Assert(index.Any(i=>i.Control=="Show disk activity widget" && i.Category=="StartMenu"));
            Assert(index.Any(i=>i.Control=="Left capsule content" && i.Category=="MayFinder"));
            Assert(index.Any(i=>i.Control=="Pin CPU" && i.Category=="MayFinder"));
            foreach(var item in index.Where(i=>i.Section.Length>0))Assert(SettingsWindow.AuditSections(item.Category).Contains(item.Section));
        });
        test("Left capsule preserves legacy network defaults and exposes independent working sources",()=>
        {
            var settings=JsonSerializer.Deserialize<Settings>("{\"MayFinderTrafficEnabled\":true}")!;
            Assert(MayFinderSlotSettings.ActiveSource(settings)=="Network");
            foreach(string source in MayFinderSlotSettings.Sources)
            {
                settings.MayFinderLeftSlot=source;settings.MayFinderTrafficEnabled=true;
                var restored=JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(settings))!;restored.Normalize();
                Assert(MayFinderSlotSettings.ActiveSource(restored)==source);
            }
            settings.MayFinderLeftSlot="unknown";Assert(MayFinderSlotSettings.ActiveSource(settings)=="Network");
            settings.MayFinderTrafficEnabled=false;Assert(MayFinderSlotSettings.ActiveSource(settings)=="Hidden");
        });
        test("Settings reset follows regrouped Start widgets and Finder pins without duplicate ownership",()=>
        {
            foreach(string key in new[]{"MayFinderCpuEnabled","MayFinderRamEnabled","MayFinderGpuEnabled","MayFinderNetworkEnabled","MayFinderDiskActivityEnabled"})
                Assert(PreferenceReset.Categories["StartMenu"].Contains(key) && !PreferenceReset.Categories["MayFinder"].Contains(key));
            Assert(PreferenceReset.Categories["MayFinder"].Contains("MayFinderLeftSlot") && PreferenceReset.Categories["MayFinder"].Contains("MayFinderEdgeDriveIds"));
            foreach(string key in new[]{"PetLiveReactions","PetRareReactions","PetReactionChance","PetReactionCooldownSeconds","PowerTimerAppearance"})Assert(PreferenceReset.Categories["Appearance"].Contains(key)&&!PreferenceReset.Categories["StartMenu"].Contains(key));
            foreach(string key in new[]{"MayFinderControlsAutoHide","MayFinderLeftCapsuleAutoHide","StartMenuAutoHide","MayFinderMonitoringAutoHide","MayFinderMonitoringAutoHideOverrides"})Assert(PreferenceReset.Categories["Visibility"].Contains(key));
            Assert(PreferenceReset.Categories["Appearance"].Contains("MayFinderStyle") && !PreferenceReset.Categories["MayFinder"].Contains("MayFinderStyle"));
            Assert(PreferenceReset.Categories.Values.SelectMany(x=>x).GroupBy(x=>x).All(g=>g.Count()==1));
        });
        test("MayDock and MayStage previews route to their actual controls and read the selected profile",()=>
        {
            var index=SettingsWindow.AuditSearchIndex();
            var previews=PanelSettingPreviews.All;
            Assert(previews.Select(entry=>(entry.Category,entry.Control)).Distinct().Count()==previews.Length);
            Assert(previews.All(entry=>index.Any(item=>item.Category==entry.Category&&item.Section==entry.Section&&item.Control==entry.Control)));
            var shared=new Settings{MayStageEdge="Right",MayStageCompactStack=false,MayDockRecentDockSide="End"};
            var profile=MayDockDisplayProfilePolicy.GetOrCreate(shared,"fixture-active","Active display");
            profile.MayStageEdge="Left";
            profile.MayDockRecentDockSide="Start";
            Assert((string?)PanelSettingPreviews.Value(previews.Single(p=>p.Key=="MayStageEdge"),shared,profile)=="Left");
            Assert((string?)PanelSettingPreviews.Value(previews.Single(p=>p.Key=="MayDockRecentDockSide"),shared,profile)=="Start");
            Assert(PanelSettingPreviews.Value(previews.Single(p=>p.Key=="MayStageCompactStack"),shared,profile) is false);
        });
        test("Panel reset affects only the named panel in every display profile",()=>
        {
            var settings=new Settings{MayDockDesignVersion=2,MayDockIndependentDisplays=true,MayDockEdge="Top",MayStageEdge="Left",MayStageShowWindowTitle=true};
            var first=MayDockDisplayProfilePolicy.GetOrCreate(settings,"fixture-a","Active display");
            var second=MayDockDisplayProfilePolicy.GetOrCreate(settings,"fixture-b","Disconnected display");
            first.MayDockRecentDockSide="Start";
            first.MayStagePreviewSize=250;
            second.MayDockEdge="Left";
            second.MayStagePreviewSize=160;
            var stage=PreferenceReset.ResetCandidate(settings,"MayStage");
            var stageDefaults=FactoryDefaults.Create();
            Assert(stage.MayDockIndependentDisplays&&stage.MayDockEdge=="Top"&&stage.MayStageEdge==stageDefaults.MayStageEdge);
            Assert(stage.MayDockDisplayProfiles.Select(profile=>profile.MonitorId).SequenceEqual(new[]{"fixture-a","fixture-b"}));
            Assert(stage.MayDockDisplayProfiles.All(profile=>profile.MayStagePreviewSize==new MayDockDisplayProfile().MayStagePreviewSize&&profile.MayStageMonitor==profile.MonitorId));
            Assert(stage.MayDockDisplayProfiles[0].MayDockRecentDockSide=="Start"&&stage.MayDockDisplayProfiles[1].MayDockEdge=="Left");
            var dock=PreferenceReset.ResetCandidate(settings,"MayDock");
            Assert(dock.MayDockIndependentDisplays&&dock.MayStageEdge=="Left"&&dock.MayStageShowWindowTitle);
            Assert(dock.MayDockDisplayProfiles[0].MayDockRecentDockSide=="End"&&dock.MayDockDisplayProfiles[0].MayStagePreviewSize==250&&dock.MayDockDisplayProfiles[1].MayStagePreviewSize==160);
            Assert(first.MayDockRecentDockSide=="Start"&&second.MayDockEdge=="Left");
        });
        test("MayFinder preview identities keep drive letters and preference ownership separate",()=>
        {
            var c=PanelSettingPreviews.FindDrive("MayFinder","Edge monitoring","Pin disk C:")!;
            var d=PanelSettingPreviews.FindDrive("MayFinder","Edge monitoring","Pin disk D:")!;
            Assert(c.Key=="MayFinderDisk:C:"&&d.Key=="MayFinderDisk:D:");
            Assert(PanelSettingPreviews.FindDrive("StartMenu","Start monitoring","Pin disk D:")==null);
            Assert(PanelSettingPreviews.FindDrive("MayFinder","Edge monitoring","Pin disk activity")==null);
            var settings=new Settings{MayFinderEdgeDiskEnabled=false};
            MayFinderDrivePins.Set(settings,"D:",true);
            Assert(PanelSettingPreviews.Value(c,settings,settings) is false&&PanelSettingPreviews.Value(d,settings,settings) is true);
            var start=PanelSettingPreviews.All.Single(p=>p.Key==nameof(Settings.MayFinderCpuEnabled));
            var finder=PanelSettingPreviews.All.Single(p=>p.Key==nameof(Settings.MayFinderEdgeCpuEnabled));
            Assert(start.Category=="StartMenu"&&finder.Category=="MayFinder");
        });
    }
}
