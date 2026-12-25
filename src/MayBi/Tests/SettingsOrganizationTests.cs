using System;
using System.Linq;
using System.Text.Json;
namespace MayBi;
internal static class SettingsOrganizationTests
{
    internal static void Run(Action<string,Action> test)
    {
        void Assert(bool condition){if(!condition)throw new Exception("Settings organization invariant failed");}
        test("Capsules follow available monitor space, reset and reject invalid positions",()=>
        {
            var s=new Settings();
            s.CapsulePositions["left"]=[.25,1];
            s.CapsulePositions["right"]=[-1,.5];
            s.CapsulePositions["activity"]=[double.NaN];
            s.Normalize();
            var work=new System.Windows.Rect(-1920,40,1920,1040);
            var anchor=new System.Windows.Point(-1000,40);
            Assert(s.CapsulePositions.Count==1);
            Assert(CapsuleDrag.Resolve(s,"left",anchor,work,1800,1000)==new System.Windows.Point(-1470,1040));
            s.CapsulePositions.Clear();
            Assert(CapsuleDrag.Resolve(s,"left",anchor,work,1800,1000)==anchor);
        });
        test("Activity capsule settings normalize and every shape has sound geometry",()=>
        {
            var s=new Settings{CapsuleShape="?",TimerLook="?",CapsuleGap=double.NaN};s.Normalize();
            Assert(s.CapsuleShape=="Island"&&s.TimerLook=="Ring"&&s.CapsuleGap==8);
            s.CapsuleGap=400;s.Normalize();Assert(s.CapsuleGap==40);
            foreach(string shape in CapsuleForm.Shapes)
                foreach(double island in new[]{26d,41,72})
                    foreach(var form in new[]{CapsuleForm.Beside(shape,island),CapsuleForm.Free(shape,island)})
                    {
                        var corners=form.Corners(18);
                        Assert(form.Top>=0&&form.Top+form.Height<=island+.01&&form.Minimum<=form.Maximum&&corners.BottomLeft<=form.Height/2+18);
                    }
            Assert(CapsuleForm.Beside("Island",41).Contour&&!CapsuleForm.Free("Island",41).Contour);
            Assert(CapsuleForm.Free("Tab",41).Shape=="Pill"&&CapsuleForm.Free("Plate",41).Shape=="Plate");
        });
        test("Sidebar routes every settings category exactly once",()=>
        {
            var ids=SettingsWindow.SidebarDestinations();
            Assert(ids.Order().SequenceEqual(SettingsWindow.AuditCategories.Select(c=>c.Id).Order()));
        });
        test("A sandbox design replaces the saved one in a single step and leaves no scraps",()=>
        {
            string folder=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"MayBiSandbox-"+Guid.NewGuid().ToString("N")),file=System.IO.Path.Combine(folder,"design.json");
            try
            {
                new SandboxDesign{Angle=10}.Store(file);new SandboxDesign{Angle=20}.Store(file);
                Assert(SandboxDesign.Load(file).Angle==20&&System.IO.Directory.GetFiles(folder).Length==1);
            }
            finally{System.IO.Directory.Delete(folder,true);}
        });
        test("Sandbox designs clean up odd values and export a picture of the asked size",()=>
        {
            var odd=SandboxDesign.Normalize(new SandboxDesign{Background="Video",Colors=["#zzz"],Angle=900,Vignette=-5,Effect="Lava",Shapes=[new SandboxShape{Kind="Star"}]});
            Assert(odd.Background=="Gradient"&&odd.Colors.Count==3&&odd.Angle==360&&odd.Vignette==0&&odd.Effect=="None"&&odd.Shapes.Count==0);
            var design=SandboxDesign.Normalize(new());var wave=design.NewShape("Wave");Assert(wave.Y>=.68&&wave.X==.5);
            design.Shapes.Add(design.NewShape("Blob"));design.Shapes.Add(wave);
            string folder=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"maybi-sandbox-test-"+Guid.NewGuid().ToString("N"));
            try
            {
                string path=design.Export(folder,160,90,null);
                var frame=System.Windows.Media.Imaging.BitmapFrame.Create(new Uri(path),System.Windows.Media.Imaging.BitmapCreateOptions.None,System.Windows.Media.Imaging.BitmapCacheOption.OnLoad);
                Assert(frame.PixelWidth==160&&frame.PixelHeight==90);
            }
            finally{try{System.IO.Directory.Delete(folder,true);}catch{}}
        });
        test("MayBi cursors apply as a scheme and the previous scheme comes back exactly",()=>
        {
            string folder=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"maybi-cursor-test-"+Guid.NewGuid().ToString("N"));
            try
            {
                var target=new MemoryCursorTarget();
                target.Values["Arrow"]=@"%SystemRoot%\cursorsero_arrow.cur";target.Values[""]="Windows Default";target.Values[CursorScheme.SchemeSource]="2";
                var scheme=new CursorScheme(folder,target);var accent=System.Windows.Media.Color.FromRgb(90,140,220);
                var settings=new Settings();Assert(!scheme.Sync(settings,accent)&&target.Broadcasts==0);
                settings.CursorStyle="Rounded";settings.CursorPalette="Sakura";settings.CursorSize=48;
                Assert(scheme.Sync(settings,accent)&&target.Broadcasts==1&&scheme.HasBackup);
                Assert(CursorArt.Roles.All(role=>target.Values.TryGetValue(role.Role,out var file)&&System.IO.File.Exists(file)&&new System.IO.FileInfo(file!).Length>48*48*4));
                Assert(target.Values[CursorScheme.SchemeSource]=="1"&&target.Values[""]!.StartsWith("MayBi"));
                Assert(!scheme.Sync(settings,accent)&&target.Broadcasts==1);
                settings.CursorPalette="Neon";Assert(scheme.Sync(settings,accent)&&target.Broadcasts==2);
                settings.CursorStyle="Windows";Assert(scheme.Sync(settings,accent)&&!scheme.HasBackup);
                Assert(target.Values["Arrow"]==@"%SystemRoot%\cursorsero_arrow.cur"&&target.Values[""]=="Windows Default"&&target.Values[CursorScheme.SchemeSource]=="2"&&!target.Values.ContainsKey("Hand"));
                foreach(int size in new[]{16,20,31,48,128})
                {
                    var sample=new Settings{CursorStyle="North",CursorPalette="Peach",CursorSize=size};sample.Normalize();
                    Assert(sample.CursorSize==size&&sample.CursorStyle=="North"&&sample.CursorPalette=="Peach");
                    var bytes=CursorArt.CursorFile("Arrow",CursorArt.ShapeFor("North"),CursorArt.PaletteFor("Peach"),size,false,accent);
                    Assert(bytes[6]==size&&BitConverter.ToUInt16(bytes,10)==(int)Math.Round(size*4/32d));
                }
                var odd=new Settings{CursorStyle="Pixel",CursorPalette="Plaid",CursorSize=50};odd.Normalize();
                Assert(odd.CursorStyle=="Windows"&&odd.CursorPalette=="Glass"&&odd.CursorSize==50);
            }
            finally{try{System.IO.Directory.Delete(folder,true);}catch{}}
        });
        test("Seasonal and weather effects pick what is falling now",()=>
        {
            var winter=new DateTime(2026,12,9);var spring=new DateTime(2027,4,2);var summer=new DateTime(2027,7,15);var autumn=new DateTime(2027,10,1);
            Assert(DesktopEffectPolicy.Season(winter,55)=="Snow"&&DesktopEffectPolicy.Season(spring,55)=="Sakura"&&DesktopEffectPolicy.Season(summer,55)=="Fireflies"&&DesktopEffectPolicy.Season(autumn,55)=="Leaves");
            Assert(DesktopEffectPolicy.Season(summer,-33)=="Snow"&&DesktopEffectPolicy.Season(winter,-33)=="Fireflies");
            var now=DateTimeOffset.UtcNow;
            WeatherSnapshot Reading(int code,bool day)=>new(){Code=code,Day=day,Updated=now};
            Assert(DesktopEffectPolicy.Weather(Reading(73,true),now,winter,55)=="Snow"&&DesktopEffectPolicy.Weather(Reading(61,true),now,winter,55)=="Rain"&&DesktopEffectPolicy.Weather(Reading(95,false),now,winter,55)=="Rain");
            Assert(DesktopEffectPolicy.Weather(Reading(45,true),now,winter,55)=="Fog"&&DesktopEffectPolicy.Weather(Reading(0,false),now,winter,55)=="Stars"&&DesktopEffectPolicy.Weather(Reading(0,true),now,winter,55)=="None");
            var stale=Reading(61,true);stale.Updated=now.AddHours(-12);
            Assert(DesktopEffectPolicy.Weather(stale,now,autumn,55)=="Leaves"&&DesktopEffectPolicy.Weather(null,now,autumn,55)=="Leaves");
            Assert(DesktopEffectPolicy.Resolve(new Settings{DesktopEffect="Fog"},now,winter,null)=="Fog"&&DesktopEffectPolicy.Resolve(new Settings{DesktopEffect="Seasons"},now,winter,null)=="Snow");
        });
        test("Desktop effects are off by default, clamp their values and reset, undo and export together",()=>
        {
            var fresh=new Settings();Assert(fresh.DesktopEffect=="None");
            var odd=new Settings{DesktopEffect="Fireworks",DesktopEffectIntensity=900,DesktopEffectSpeed=1,DesktopEffectSize=-4,DesktopEffectWind=-300};odd.Normalize();
            Assert(odd.DesktopEffect=="None"&&odd.DesktopEffectIntensity==100&&odd.DesktopEffectSpeed==25&&odd.DesktopEffectSize==50&&odd.DesktopEffectWind==-100);
            Assert(fresh.DesktopEffectParticleStyle=="Soft"&&!fresh.DesktopEffectSettle);
            var strange=new Settings{DesktopEffectParticleStyle="Cartoon"};strange.Normalize();Assert(strange.DesktopEffectParticleStyle=="Soft");
            var deep=new Settings{DesktopEffectParticleStyle="Depth",DesktopEffectSettle=true};var copy=new Settings();
            CustomizationProfile.Import(CustomizationProfile.Export(deep),copy);Assert(copy.DesktopEffectParticleStyle=="Depth"&&copy.DesktopEffectSettle);
            var reset=PreferenceReset.ResetCandidate(deep,"Effects");Assert(reset.DesktopEffectParticleStyle=="Soft"&&!reset.DesktopEffectSettle);
            var undo=SettingsWindow.ChangedUndoValues(JsonSerializer.SerializeToElement(new Settings()),JsonSerializer.SerializeToElement(deep));
            Assert(undo.ContainsKey(nameof(Settings.DesktopEffectParticleStyle))&&undo.ContainsKey(nameof(Settings.DesktopEffectSettle)));
            // Only snow and rain have the finer looks, and "Classic" keeps the old ones.
            Assert(DesktopWeather.Draws(new("Snow",50,100,100,0,"Soft"))&&DesktopWeather.Draws(new("Rain",50,100,100,0,"Depth"))&&!DesktopWeather.Draws(new("Snow",50,100,100,0))&&!DesktopWeather.Draws(new("Fog",50,100,100,0,"Soft")));
            var live=new Settings{DesktopEffect="Sakura",DesktopEffectWind=40};
            Assert(PreferenceReset.ResetCandidate(live,"Effects").DesktopEffect=="None");
            var profile=new Settings();CustomizationProfile.Import(CustomizationProfile.Export(live),profile);Assert(profile.DesktopEffect=="Sakura"&&profile.DesktopEffectWind==40);
            Assert(SettingsWindow.ChangedUndoValues(JsonSerializer.SerializeToElement(new Settings()),JsonSerializer.SerializeToElement(live)).ContainsKey(nameof(Settings.DesktopEffect)));
        });
        test("Settings organization preserves every category and routes island options separately from Start",()=>
        {
            var ids=SettingsWindow.AuditCategories.Select(c=>c.Id).ToArray();
            string[] expected={"Home","Updates","Application","WindowsIntegration","SettingsWindowAppearance","Notifications","Performance","Appearance","IslandPet","Ambience","Motion","Layout","Visibility","Controls","Content","Audio","Clipboard","Weather","System","StartMenu","StartMenuAppearance","StartPet","Launch","MayDock","MayStage","MayFinder","Wallpapers","Colors","Effects","Cursors","Sounds","FrameGlow","Sandbox","AI","ActivityCapsules","CaptureTools","DesktopTools","SmartWarnings","ModeFeatures","WidgetBuilder","OrganizationTools"};
            Assert(ids.Length==ids.Distinct().Count() && ids.ToHashSet().SetEquals(expected));
            Assert(SettingsWindow.AuditSections("Updates").SequenceEqual(new[]{"MayBi updates","What’s new"}));
            Assert(Array.IndexOf(ids,"WindowsIntegration")==Array.IndexOf(ids,"Application")+1);
            Assert(SettingsWindow.AuditCategories.Single(c=>c.Id=="WindowsIntegration").Group=="App");
            Assert(SettingsWindow.AuditCategories.Single(c=>c.Id=="SettingsWindowAppearance").Group=="App");
            Assert(SettingsWindow.AuditCategories.Single(c=>c.Id=="StartMenuAppearance").Group=="MayBi Start"&&
                SettingsWindow.AuditSections("StartMenuAppearance").SequenceEqual(new[]{"Start background"}));
            Assert(SettingsWindow.AuditSections("SettingsWindowAppearance").SequenceEqual(new[]{"Settings material"})&&!SettingsWindow.AuditSections("Appearance").Contains("Settings material"));
            Assert(SettingsWindow.AuditSections("WindowsIntegration").SequenceEqual(new[]{"Windows File Explorer","Original Windows taskbars",
                "Desktop and Start","Windows volume keys","Windows media defaults","Windows appearance mods"}));
            Assert(!SettingsWindow.AuditSections("Application").Contains("Windows integration"));
            Assert(SettingsWindow.AuditCategories.Single(c=>c.Id=="WidgetBuilder").Group=="Desktop"&&SettingsWindow.AuditCategories.Single(c=>c.Id=="WidgetBuilder").Title=="Widgets");
            Assert(SettingsWindow.AuditSections("WidgetBuilder").Contains("Desktop widget starters")&&SettingsWindow.AuditSections("WidgetBuilder").Contains("Desktop monitoring widgets"));
            Assert(new[]{"ActivityCapsules","CaptureTools","DesktopTools","SmartWarnings","MayDock","MayStage"}.All(id=>SettingsWindow.AuditCategories.Single(c=>c.Id==id).Group=="Desktop"));
            Assert(new[]{"Appearance","Ambience","Motion","Layout","Visibility","Controls","Content","Audio","Clipboard","Weather","System"}.All(id=>SettingsWindow.AuditCategories.Single(c=>c.Id==id).Group=="Island"));
            Assert(SettingsWindow.AuditSections("StartMenu").Contains("Start monitoring") && !SettingsWindow.AuditSections("MayFinder").Contains("Start monitoring"));
            Assert(SettingsWindow.AuditCategories.Single(c=>c.Id=="IslandPet").Group=="Island" &&
                SettingsWindow.AuditSections("IslandPet").SequenceEqual(new[]{"Pet appearance"}) &&
                !SettingsWindow.AuditSections("Appearance").Contains("Pet appearance"));
            Assert(SettingsWindow.AuditCategories.Single(c=>c.Id=="StartPet").Group=="MayBi Start" &&
                SettingsWindow.AuditSections("StartPet").SequenceEqual(new[]{"Start mascot"}));
            Assert(SettingsWindow.AuditSections("Visibility").Contains("Floating widget visibility"));
            Assert(SettingsWindow.AuditSections("MayFinder").Contains("Left capsule") && SettingsWindow.AuditSections("MayFinder").Contains("Edge monitoring"));
            Assert(SettingsWindow.AuditSections("MayDock").SequenceEqual(new[]{"MayDock","Utility icons","Pinned items","Application library","Hot corners","Independent displays","Original Windows taskbars"}));
            Assert(SettingsWindow.AuditSections("MayStage").SequenceEqual(new[]{"Stage placement and visibility","Stage thumbnails","Always on top","Stage look","Window arranging","Stage groups","Independent displays","MayStage app rules"}));
            Assert(new[]{"Closed media display","Open player","Media sources","Lyrics","Visualizer","Live feedback","Volume mixer","Audio behavior"}
                .All(section=>SettingsWindow.AuditSections("Audio").Contains(section)));
            Assert(!SettingsWindow.AuditSections("MayFinder").Contains("MayStage"));
        });
        test("Settings search routes monitoring visibility to Start and pins and slot to Finder",()=>
        {
            var index=SettingsWindow.AuditSearchIndex();
            Assert(index.Single(i=>i.Control=="appearance-row:material").Category=="SettingsWindowAppearance");
            Assert(index.Single(i=>i.Control=="appearance-row:petAnimations").Category=="IslandPet");
            Assert(index.Where(i=>i.Control=="Start icon"||i.Control=="Little surprises").All(i=>i.Category=="StartPet"));
            Assert(index.Any(i=>i.Control=="Start icon" && i.Category=="StartPet"));
            Assert(index.Any(i=>i.Control=="Show CPU widget" && i.Category=="StartMenu"));
            Assert(index.Any(i=>i.Control=="Show disk activity widget" && i.Category=="StartMenu"));
            Assert(new[]{"StartBackgroundOpacity","StartBackgroundBlur"}.All(id=>index.Any(i=>i.Category=="StartMenuAppearance"&&i.Control==id)));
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
            foreach(string key in new[]{"PetLiveReactions","PetRareReactions","PetReactionChance","PetReactionCooldownSeconds","PowerTimerAppearance"})Assert(PreferenceReset.Categories["IslandPet"].Contains(key)&&!PreferenceReset.Categories["StartMenu"].Contains(key));
            foreach(string key in new[]{"MayFinderControlsAutoHide","MayFinderLeftCapsuleAutoHide","StartMenuAutoHide","MayFinderMonitoringAutoHide","MayFinderMonitoringAutoHideOverrides"})Assert(PreferenceReset.Categories["Visibility"].Contains(key));
            Assert(PreferenceReset.Categories["Appearance"].Contains("MayFinderStyle") && !PreferenceReset.Categories["MayFinder"].Contains("MayFinderStyle"));
            Assert(PreferenceReset.Categories.Values.SelectMany(x=>x).GroupBy(x=>x).All(g=>g.Count()==1));
        });
        test("MayDock and MayStage previews route to their actual controls and read the selected profile",()=>
        {
            var index=SettingsWindow.AuditSearchIndex();
            var previews=PanelSettingPreviews.All;
            Assert(previews.Select(entry=>(entry.Category,entry.Control)).Distinct().Count()==previews.Length);
            foreach(var entry in previews)
            {
                // The Windows key now lives in Windows integration. MayDock's
                // separate clearance preview still has an independent-display route.
                var (category,section,control)=entry.Key switch
                {
                    nameof(Settings.StartMenuWinKey)=>("WindowsIntegration","Desktop and Start","general-control:winStart"),
                    _=>(entry.Category,entry.Section,entry.Control)
                };
                Assert(index.Any(item=>item.Category==category&&item.Section==section&&item.Control==control));
            }
            Assert(!index.Any(item=>item.Category=="StartMenu"&&item.Control=="Win opens MayBi Start"));
            Assert(index.Any(item=>item.Category=="WindowsIntegration"&&item.Section=="Original Windows taskbars"&&
                item.Control=="general-control:dockTaskbar"));
            var shared=new Settings{MayStageEdge="Right",MayStageCompactStack=false,MayDockIndicatorStyle="Line"};
            var profile=MayDockDisplayProfilePolicy.GetOrCreate(shared,"fixture-active","Active display");
            profile.MayStageEdge="Left";
            profile.MayDockIndicatorStyle="Dot";
            shared.MayDockRespectTaskbar=true;
            profile.MayDockRespectTaskbar=false;
            Assert((string?)PanelSettingPreviews.Value(previews.Single(p=>p.Key=="MayStageEdge"),shared,profile)=="Left");
            Assert((string?)PanelSettingPreviews.Value(previews.Single(p=>p.Key=="MayDockIndicatorStyle"),shared,profile)=="Dot");
            Assert(PanelSettingPreviews.Value(previews.Single(p=>p.Key=="MayStageCompactStack"),shared,profile) is false);
            var clearance=previews.Single(p=>p.Key==nameof(Settings.MayDockRespectTaskbar));
            Assert(clearance.Category=="MayDock"&&clearance.Section=="MayDock");
            Assert(PanelSettingPreviews.Value(clearance,shared,shared) is true&&PanelSettingPreviews.Value(clearance,shared,profile) is false);
        });
        test("Panel reset affects only the named panel in every display profile",()=>
        {
            var settings=new Settings{MayDockDesignVersion=2,MayDockIndependentDisplays=true,MayDockEdge="Top",MayStageEdge="Left",MayStageShowWindowTitle=true};
            var first=MayDockDisplayProfilePolicy.GetOrCreate(settings,"fixture-a","Active display");
            var second=MayDockDisplayProfilePolicy.GetOrCreate(settings,"fixture-b","Disconnected display");
            first.MayDockIndicatorStyle="Dot";
            first.MayStagePreviewSize=250;
            second.MayDockEdge="Left";
            second.MayStagePreviewSize=160;
            var stage=PreferenceReset.ResetCandidate(settings,"MayStage");
            var stageDefaults=FactoryDefaults.Create();
            Assert(stage.MayDockIndependentDisplays&&stage.MayDockEdge=="Top"&&stage.MayStageEdge==stageDefaults.MayStageEdge);
            Assert(stage.MayDockDisplayProfiles.Select(profile=>profile.MonitorId).SequenceEqual(new[]{"fixture-a","fixture-b"}));
            Assert(stage.MayDockDisplayProfiles.All(profile=>profile.MayStagePreviewSize==new MayDockDisplayProfile().MayStagePreviewSize&&profile.MayStageMonitor==profile.MonitorId));
            Assert(stage.MayDockDisplayProfiles[0].MayDockIndicatorStyle=="Dot"&&stage.MayDockDisplayProfiles[1].MayDockEdge=="Left");
            var dock=PreferenceReset.ResetCandidate(settings,"MayDock");
            Assert(dock.MayDockIndependentDisplays&&dock.MayStageEdge=="Left"&&dock.MayStageShowWindowTitle);
            Assert(dock.MayDockDisplayProfiles[0].MayDockIndicatorStyle=="Line"&&dock.MayDockDisplayProfiles[0].MayStagePreviewSize==250&&dock.MayDockDisplayProfiles[1].MayStagePreviewSize==160);
            Assert(first.MayDockIndicatorStyle=="Dot"&&second.MayDockEdge=="Left");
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
