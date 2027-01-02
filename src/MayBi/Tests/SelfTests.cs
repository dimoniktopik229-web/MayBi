using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace MayBi;

internal static class SelfTests
{
    public static void Run(string[] args)
    {
        var checks=new List<string>();int failed=0;
        int reportAt=Array.IndexOf(args,"--report");string? progressPath=reportAt>=0 && reportAt+1<args.Length?args[reportAt+1]+".progress":null;
        int filterAt=Array.IndexOf(args,"--test-filter");string? filter=filterAt>=0 && filterAt+1<args.Length?args[filterAt+1]:null;
        void Test(string name,Action test)
        {if(filter!=null && !name.Contains(filter,StringComparison.OrdinalIgnoreCase))return;if(progressPath!=null)File.WriteAllText(progressPath,name);try{test();checks.Add("PASS  "+name);}catch(Exception ex){failed++;checks.Add("FAIL  "+name+": "+Describe(ex));}}
        // A plain failed check says why in its message; anything else also names its type, its causes and the place it came from.
        static string Describe(Exception ex)
        {
            if(ex.GetType()==typeof(Exception)&&ex.InnerException==null&&ex.Message.Length>0)return ex.Message;
            var text=new List<string>();
            for(Exception? cause=ex;cause!=null&&text.Count<6;cause=cause.InnerException)text.Add($"{cause.GetType().FullName} 0x{cause.HResult:X8} {cause.Message.ReplaceLineEndings(" ")}");
            string? place=ex.StackTrace is {} trace?string.Join(" ",trace.Split('\n').Take(4).Select(line=>line.Trim())):null;
            return string.Join(" <- ",text)+(place!=null?" "+place:"");
        }
        static void Assert(bool condition,string reason="Assertion failed") {if(!condition)throw new Exception(reason);}
        void Finish()
        {
            if(checks.Count==0){failed++;checks.Add("FAIL  No tests matched the requested filter.");}
            checks.Add($"RESULT: {checks.Count-failed} passed, {failed} failed");
            checks.AddRange(AssistantCaptureTests.Evidence);
            if(reportAt>=0 && reportAt+1<args.Length)File.WriteAllLines(args[reportAt+1],checks);
            Environment.ExitCode=failed==0?0:1;
        }
        // A fault outside a single test ends the run with a report, never with a Windows error dialog.
        AppDomain.CurrentDomain.UnhandledException+=(_,e)=>
        {
            try{failed++;checks.Add("FAIL  Self-test run aborted: "+e.ExceptionObject);Finish();}catch{}
            Environment.Exit(1);
        };
        WeatherRefreshTests.Run(Test);MediaPlaybackTests.Run(Test);
        AppearanceThemeTests.Run(Test);ClosedDockClockTests.Run(Test);
        ActivityToolsTests.Run(Test);QuickAccessSettingsTests.Run(Test);
        NativeBackdropRecoveryTests.Run(Test);
        PetCharactersTests.Run((name,pass)=>Test(name,()=>Assert(pass)));
        SparkAccessoriesTests.Run(Test);
        GameBoostTests.Run((name,pass)=>Test(name,()=>Assert(pass)));
        SettingsPresetFileTests.Run((name,pass)=>Test(name,()=>Assert(pass)));
        SetupShareLinkTests.Run((name,pass)=>Test(name,()=>Assert(pass)));
        PresetScheduleTests.Run(Test);CursorTrailTests.Run(Test);UiSoundTests.Run(Test);FrameGlowTests.Run(Test);DockAttentionTests.Run(Test);PrivacyDotTests.Run(Test);WindowPinTests.Run(Test);AdminWindowTests.Run(Test);FocusDimTests.Run(Test);SelectedTextTests.Run(Test);SetupTests.Run(Test);StartSplashTests.Run(Test);WindowMotionTests.Run(Test);
        CaptureToolsTests.Run(Test);
        LocalMediaEditTests.Run(Test); MediaWorkspaceTests.Run(Test); MediaTimelineProjectTests.Run(Test); BundledFFmpegTests.Run(Test); SceneHostPayloadTests.Run(Test);
        CaptureExpansionTests.Run(Test);CaptureExitTests.Run(Test);CustomWidgetTests.Run(Test);OrganizationFeatureTests.Run(Test);
        CustomWidgetBuilderPlacementTests.Run((name,pass)=>Test(name,()=>Assert(pass)));
        ModeFeaturesTests.Run((name,pass)=>Test(name,()=>Assert(pass)));
        DesktopToolsTests.Run((name,pass)=>Test(name,()=>Assert(pass)));
        MayFinderCapsuleSizingTests.Run(Test);
        SettingsOrganizationTests.Run(Test);
        WallpaperTests.Run(Test);
        WorkshopSceneRendererTests.Run(Test);
        SceneInputTests.Run(Test);
        ControllerTests.Run(Test);
        SteamWorkshopPublicCatalogTests.Run(Test);
        SteamExplorerLibraryTests.Run(Test);
        LocalMediaPortableTests.Run(Test);
        ShellContentTests.Run(Test);
        SlicedUpdateTests.Run(Test);
        MonitoringPerformanceTests.Run(Test);
        WpfOptimizationTests.Run(Test);
        RussianLocalizationTests.Run(Test);
        CornerStartTests.Run(Test);
        SurfaceMaterialTests.Run(Test);
        CompositionGeometryTests.Run(Test);
        MayFinderWidgetTests.Run((name,pass)=>Test(name,()=>Assert(pass)));
        MayFinderEdgeMonitoringTests.Run((name,pass)=>Test(name,()=>Assert(pass)));
        StartIntegrationTests.Run(Test);
        StartRecentTests.Run(Test);StartSectionsTests.Run(Test);StartPowerLogicTests.Run(Test);
        TrackColorTests.Run(Test);
        IslandStyleTests.Run(Test);
        DisplayBrightnessTests.Run(Test);CustomWidgetTasksTests.Run(Test);
        MayDockTests.Run(Test);
        DockGenieTests.Run(Test);
        DockAppGroupTests.Run(Test);
        MayDockLibraryTests.Run(Test);
        MayStageRefinementTests.Run(Test);MayStageUpgradeTests.Run(Test);
        MayDockDisplayProfileTests.Run(Test);
        DockLayoutTests.Run(Test);
        DockPersonalizationTests.Run(Test);
        DockQualityTests.Run(Test);
        DockCardsTests.Run(Test);
        StartPlaceTests.Run(Test);MayFinderStripTests.Run(Test);QuickFindTests.Run(Test);WindowsSettingsSearchTests.Run(Test);
        HotCornerTests.Run(Test);
        MayDockCategorizationTests.Run(Test);WindowZoneTests.Run(Test);
        WindowsShellTests.Run(Test);
        RunDialogTests.Run(Test);TrayMenuTests.Run(Test);QuickLookTests.Run(Test);
        SettingsStylerTests.Run(Test);
        MayFinderHideTests.Run(Test);
        ForegroundGameTests.Run(Test);
        VisibilitySyncTests.Run(Test);
        PetWindowReactionTests.Run((name,pass)=>Test(name,()=>Assert(pass)));
        ActionHintsTests.Run((name,pass)=>Test(name,()=>Assert(pass)));
        StartSparkChoreographyTests.Run((name,pass)=>Test(name,()=>Assert(pass)));
        MayFinderTrayShownPopupTests.Run(Test);
        MayFinderDisplayAudioTests.Run(Test);
        MayFinderWindowProjectionTests.Run(Test);
        if(Array.Exists(args,a=>a=="--capture-optimization-tests-only"))
        {AssistantCaptureTests.Run(Test);Finish();return;}
        Test("Factory preferences match the selected daily setup without personal content",()=>
        {
            var s=FactoryDefaults.Create();
            Assert(s.Width==400 && s.Height==41 && s.Radius==13 && s.PanelWidth==526 && s.PanelMaxHeight==417 && s.PanelScale==1.04 && s.HoverWidth==447 && s.HoverHeight==207);
            Assert(!s.GlassStyle && s.GlassStrength==.99 && s.CategoryStyle=="Dots" && s.LaunchStyle=="Icons" && s.Performance=="Maksimal" && s.AnimationMs==400 && s.WheelAction=="pages" && s.HideMaximized && s.TuckEdge==2);
            Assert(s.ClosedAmbient && s.AmbientScope=="Music only" && s.AmbientStrength==.2 && s.AmbientMotion=="Breathe" && s.WaveformSource=="Spectrum" && s.WaveformSensitivity==3);
            Assert(s.ClosedMediaIcon=="Artwork" && s.ClosedMediaContent=="Waveform" && !s.DetachablePreviews);
            Assert(HoverPagePolicy.Pages(s).SequenceEqual(s.Widgets.Where(w=>w.Enabled && w.Id!="system" && HoverPagePolicy.Ids.Contains(w.Id)).Select(w=>w.Id)));
            Assert(string.Join(",",s.Widgets.Select(w=>w.Id))=="media,volume,timer,focus,clock,weather,system,battery,shortcuts,stopwatch,files,notes,tasks,clips,calendar,awake,links,voice,power,quick-access" && s.Widgets.All(w=>w.Enabled!=(w.Id is "voice" or "power")));
            Assert(!s.AutoCheckUpdates && !s.AutoDownloadUpdates);
            Assert(s.ClipboardHistory && s.AutoStart && s.Monitor=="" && s.RecentColors.Count==0);
            Assert(s.LyricsEnabled && s.NotificationDelivery=="Both" && s.QuietHours && s.QuietStart==22 && s.QuietEnd==7 && s.NotificationSeconds==10);
            Assert(s.Shortcuts.Count==2 && s.Shortcuts[0].Target=="explorer.exe" && s.Shortcuts[1].Target=="ms-settings:");
            s.HoverViews[0].Enabled=false;s.Widgets.Clear();Assert(FactoryDefaults.Create().HoverViews[0].Enabled && FactoryDefaults.Create().Widgets.Count==20);
        });
        Test("App resources retain installer notices, theme and icon after source relocation",()=>
        {
            var assembly=typeof(App).Assembly;
            foreach(string name in new[]{"LICENSE","INTER-OFL.txt","NAudio-LICENSE.txt","LUCIDE-LICENSE.txt","FLUENT-ICONS-LICENSE.txt","CURSOR-SETS-LICENSES.txt","DOTNET-LICENSE.txt","DOTNET-ThirdPartyNotices.txt"})
            {using var notice=assembly.GetManifestResourceStream("MayBi."+name);Assert(notice is {Length:>0},"Missing embedded notice: "+name);}
            using var packed=assembly.GetManifestResourceStream("MayBi.g.resources");Assert(packed!=null,"Missing WPF resource bundle");
            using var reader=new System.Resources.ResourceReader(packed!);
            var keys=reader.Cast<System.Collections.DictionaryEntry>().Select(entry=>entry.Key.ToString()).ToArray();
            Assert(keys.Contains("theme.baml") && keys.Contains("assets/island.ico"),"WPF resource paths changed");
        });
        MinimalWidgetTests.Run(Test);ReactiveAmbientTests.Run(Test);PremiumExperienceTests.Run(Test);AssistantProviderTests.Run(Test);
        AssistantVoiceTests.Run(Test);
        AssistantSpeechRemovalTests.Run(Test);
        UxCompletionTests.Run(Test);
        AssistantCoreTests.Run(Test);AssistantHistoryTests.Run(Test);
        AssistantCaptureTests.Run(Test);
        Stage5Tests.Run((name,pass)=>Test("Stage5: "+name,()=>Assert(pass)));
        InteractionFeatureTests.Run((name,pass)=>Test(name,()=>Assert(pass)));
        WaveformMotionTests.Run((name,pass)=>Test(name,()=>Assert(pass)));
        DetachedPreviewTests.Run((name,pass)=>Test(name,()=>Assert(pass)));
        SmartClipboardTests.Run((name,pass)=>Test(name,()=>Assert(pass)));
        PerformanceTests.Run(Test);
        ReliabilityTests.Run(Test);
        LauncherTests.Run(Test);
        SettingsUxTests.Run(Test);
        SettingsDraftTests.Run(Test);
        SettingsWindowRegressionTests.Run(Test);
        HomePinnedSettingsTests.Run(Test);
        SettingsPreviewRoutingTests.Run(Test);
        InteractionHotfixTests.Run(Test);
        SettingsChromeHitTests.Run(Test);
        PersistenceTests.Run(Test);
        ProductionFoundationTests.Run(Test);
        UpdateTests.Run(Test);
        LockScreenInjectorTests.Run(Test);
        MayBiForkTests.Run(Test);
        InstallationInputTests.Run(Test);
        NotificationDownloadTests.Run(Test);ProgressActivityTests.Run(Test);
        Test("Customization profiles round-trip without personal data or startup changes",()=>
        {
            var original=new Settings{PanelWidth=520,PanelScale=1.1,Background="#182028",AutoStart=true,ClipboardHistory=true,Shortcuts=new(){new(){Name="Private",Target="https://private.example"}}};original.HoverViews.Reverse();var encoded=CustomizationProfile.Export(original);Assert(!encoded.Contains("Private") && !encoded.Contains("AutoStart") && !encoded.Contains("ClipboardHistory"));var target=new Settings();CustomizationProfile.Import(encoded,target);Assert(target.PanelWidth==520 && target.PanelScale==1.1 && target.Background=="#182028" && target.HoverViews[0].Id=="system" && !target.AutoStart && !target.ClipboardHistory && target.Shortcuts.Count==2);
        });
        Test("Partial customization profiles preserve omitted values and normalize supplied geometry",()=>
        {var target=new Settings{Width=331,Background="#182028"};CustomizationProfile.Import("{\"format\":\"luma.layout.v1\",\"values\":{\"PanelWidth\":99999,\"AutoStart\":true}}",target);Assert(target.PanelWidth==960 && target.Width==331 && target.Background=="#182028" && !target.AutoStart);});
        Test("Invalid customization profile does not mutate current preferences",()=>
        {var target=new Settings{Width=331};bool failed=false;try{CustomizationProfile.Import("{\"format\":\"luma.layout.v1\",\"values\":{}}",target);}catch{failed=true;}Assert(failed && target.Width==331);});
        Test("Layout settings repair non-finite geometry and preserve unique hover order",()=>
        {var s=new Settings{PanelWidth=double.NaN,PanelScale=9,HoverHeight=-1,SwipeDistance=0,HoverDelayMs=0,HoverViews=new(){new(){Id="notes",Enabled=false},new(){Id="notes"},new(){Id="unknown"}}};s.Normalize();Assert(s.PanelWidth==384 && s.PanelScale==1.25 && s.HoverHeight==184 && s.SwipeDistance==24 && s.HoverDelayMs==80 && s.HoverViews.Count==HoverPagePolicy.Ids.Length && s.HoverViews[0].Id=="notes" && !s.HoverViews[0].Enabled);});
        Test("Mixer includes paused sessions and rejects expired sessions",()=>Assert(AudioMixer.IsControllableSession(0) && AudioMixer.IsControllableSession(1) && !AudioMixer.IsControllableSession(2) && !AudioMixer.IsControllableSession(-1)));
        var now=new DateTimeOffset(2026,10,14,0,0,0,TimeSpan.Zero);
        Test("Timer keeps its absolute deadline while UI is closed",()=> {var c=new Countdown();c.Start(120,now);Assert(c.Remaining(now.AddSeconds(70))==50);});
        Test("Pause/resume preserves remaining time",()=> {var c=new Countdown();c.Start(120,now);c.Pause(now.AddSeconds(30));Assert(c.Remaining(now.AddHours(1))==90);c.Resume(now.AddHours(1));Assert(c.Remaining(now.AddHours(1).AddSeconds(20))==70);});
        Test("Pausing an elapsed countdown cannot erase its pending completion",()=> {var c=new Countdown();c.Start(1,now);c.Pause(now.AddSeconds(1));Assert(c.Running && c.Remaining(now.AddSeconds(1))==0);Assert(c.Complete(now.AddSeconds(2)) && !c.Complete(now.AddSeconds(3)) && !c.Running);});
        Test("Resuming a running countdown preserves its original deadline",()=> {var c=new Countdown();c.Start(90,now);c.Resume(now.AddSeconds(30));Assert(c.Deadline==now.AddSeconds(90) && c.Remaining(now.AddSeconds(30))==60);});
        Test("Continuous progress preserves duration across pause, restart and resume",()=> {var c=new Countdown();c.Start(120,now);Assert(Math.Abs(c.Progress(now.AddSeconds(30.5))-30.5/120)<.0001);c.Pause(now.AddSeconds(30));c=JsonSerializer.Deserialize<Countdown>(JsonSerializer.Serialize(c))!;Assert(c.Progress(now.AddHours(1))==.25);c.Resume(now.AddHours(1));Assert(c.Progress(now.AddHours(1).AddSeconds(30))==.5);});
        Test("Legacy sessions have bounded progress without a saved duration",()=> {var c=new Countdown{RemainingSeconds=60,Deadline=now.AddSeconds(30)};Assert(c.Progress(now)==.5 && c.Progress(now.AddHours(2))==1);});
        Test("Sleep past a deadline completes exactly once",()=> {var c=new Countdown();c.Start(60,now);Assert(c.Complete(now.AddHours(2)));Assert(!c.Complete(now.AddHours(3)));Assert(c.Remaining(now.AddHours(3))==0);});
        Test("Reset clears state",()=> {var c=new Countdown();c.Start(60,now,"work");c.Reset();Assert(!c.Running && c.RemainingSeconds==0 && c.Phase=="");});
        Test("Countdown display handles hours",()=> {var c=new Countdown();c.Start(3661,now);Assert(c.Display(now)=="1:01:01");});
        Test("Countdown display retains total hours at the 1440-minute timer limit",()=> {var c=new Countdown();c.Start(1440*60,now);Assert(c.Display(now)=="24:00:00" && c.Display(now.AddSeconds(.25))=="24:00:00" && c.Display(now.AddSeconds(1))=="23:59:59" && Countdown.FormatSeconds(172801)=="48:00:01");});
        Test("Settings normalize dimensions, colors, widgets, and durations",()=>
        {
            var s=new Settings{Width=900,Height=-4,Opacity=2,Accent="invalid",FocusMinutes=0,Widgets=new(){new(){Id="media"},new(){Id="media"},new(){Id="invalid"}}};s.Normalize();
            Assert(s.Width==600 && s.Height==28 && s.Opacity==1 && s.Accent=="#FFFFFF" && s.FocusMinutes==1);
            Assert(s.Widgets.Count==Settings.Names.Count-1 && s.Widgets.All(w=>w.Id!="tools") && s.Widgets.Select(w=>w.Id).Distinct().Count()==Settings.Names.Count-1);
        });
        Test("Hex colors reject malformed input",()=> {Assert(Settings.ValidColor("#abcDEF"));Assert(!Settings.ValidColor("red"));Assert(!Settings.ValidColor("#00000000"));Assert(!Settings.ValidColor(null));});
        Test("Enhancement settings validate unknown profiles and gestures",()=>{var s=new Settings{Performance="bad",WheelAction="bad",HotkeyKey="5",VolumeStep=999};s.Normalize();Assert(s.Performance=="Auto" && s.WheelAction=="volume" && s.HotkeyKey=="I" && s.VolumeStep==10 && !s.ClipboardHistory);});
        Test("Performance profiles adapt to battery, load and interaction",()=>{Assert(OverlayWindow.FrameLimitFor("Auto",180,true,false,20)==180);Assert(OverlayWindow.FrameLimitFor("Auto",180,false,false,20)==60);Assert(OverlayWindow.FrameLimitFor("Auto",180,true,true,20)==60);Assert(OverlayWindow.FrameLimitFor("Auto",180,true,false,90)==60);Assert(OverlayWindow.FrameLimitFor("Hemat",180,false,false,20)==30);Assert(OverlayWindow.FrameLimitFor("Maksimal",180,true,true,90)==180);});
        Test("Frame pacing preserves 60 Hz cadence on a 180 Hz callback stream",()=>{var p=new FramePacer();int accepted=0;for(int i=0;i<=180;i++)if(p.Accept(TimeSpan.FromSeconds(i/180d),60))accepted++;Assert(accepted is >=60 and <=62,$"Accepted {accepted}");});
        MediaExperienceTests.Run(Test);
        AutoTuckTests.Run((name,result)=>Test("Auto tuck: "+name,()=>Assert(result)));
        StartSectionTests.Run((name,result)=>Test("Start sections: "+name,()=>Assert(result)));
        MockupGapTests.Run((name,result)=>Test("Mockups: "+name,()=>Assert(result)));
        PageBehaviorTests.Run((name,result)=>Test("Page behaviour: "+name,()=>Assert(result)));
        PageFunctionTests.Run((name,result)=>Test("Page functions: "+name,()=>Assert(result)));
        MonitorSensorTests.Run((name,result)=>Test("Island sensors: "+name,()=>Assert(result)));
        NotificationCenterTests.Run((name,result)=>Test("Notification center: "+name,()=>Assert(result)));
        ExternalNotificationDismissTests.Run((name,result)=>Test("Notification dismiss: "+name,()=>Assert(result)));
        OwnedPopupTests.Run((name,result)=>Test("Island popups: "+name,()=>Assert(result)));
        PeekInteractionTests.Run((name,result)=>Test("Peek: "+name,()=>Assert(result)));
        AudioDeviceTests.Run((name,result)=>Test("Audio: "+name,()=>Assert(result)));
        AudioMixerTests.Run((name,result)=>Test("Mixer: "+name,()=>Assert(result)));
        SystemMonitorTests.Run((name,result)=>Test("Monitor: "+name,()=>Assert(result)));
        UtilityServiceTests.Run((name,result)=>Test("Utilities: "+name,()=>Assert(result)));
        Test("Local event editor parses exact dates and rejects invalid date input",()=>{var parsed=OverlayWindow.EventTime("2026-10-14","09:30",TimeZoneInfo.Utc);Assert(parsed==new DateTimeOffset(2026,10,14,9,30,0,TimeSpan.Zero));bool rejected=false;try{OverlayWindow.EventTime("2026-02-30","09:30",TimeZoneInfo.Utc);}catch(ArgumentException){rejected=true;}Assert(rejected);});
        ProductivityTests.Run((name,result)=>Test("Productivity: "+name,()=>Assert(result)));
        NamedTimerTests.Run(Test);
        Test("Notch has flared shoulders and transparent lower corners",()=>
        {
            var shape=IslandGeometry.Create(300,44,22,true);
            Assert(shape.FillContains(new System.Windows.Point(3,.1)));
            Assert(!shape.FillContains(new System.Windows.Point(3,20)));
            Assert(shape.FillContains(new System.Windows.Point(150,43)));
            Assert(!shape.FillContains(new System.Windows.Point(17,43)));
        });
        Test("Pill and notch share a symmetric closed contour",()=>
        {
            foreach(bool notch in new[]{true,false})
            {
                var shape=IslandGeometry.Create(300,44,22,notch);
                for(int x=1;x<150;x+=7)for(int y=1;y<44;y+=3)
                    Assert(shape.FillContains(new System.Windows.Point(x,y))==shape.FillContains(new System.Windows.Point(300-x,y)));
            }
        });
        var temp=Path.Combine(Path.GetTempPath(),"MayBi-tests-"+Guid.NewGuid().ToString("N"));
        try
        {
            var store=new Store(temp);
            Test("Legacy classic preferences retain panel size without rewriting the file",()=>
            {
                var file=Path.Combine(temp,"classic.json");const string json="{\"CompactLayout\":false,\"Background\":\"#182028\"}";File.WriteAllText(file,json);
                var read=store.Load<Settings>("classic");read.Normalize();Assert(!read.CompactLayout && read.PanelWidth==452 && read.PanelMaxHeight==634 && read.Background=="#182028");Assert(File.ReadAllText(file)==json);
            });
            Test("Legacy compact and unspecified layouts retain compact panel defaults",()=>
            {
                foreach(var json in new[]{"{\"CompactLayout\":true}","{}"})
                {File.WriteAllText(Path.Combine(temp,"compact.json"),json);var read=store.Load<Settings>("compact");Assert(read.CompactLayout && read.PanelWidth==384 && read.PanelMaxHeight==408);}
            });
            Test("Persisted classic panel dimensions migrate only missing keys",()=>
            {
                foreach(var sample in new[]{("{\"CompactLayout\":false,\"PanelWidth\":520,\"PanelMaxHeight\":700}",520d,700d),("{\"CompactLayout\":false,\"PanelWidth\":384}",384d,634d),("{\"CompactLayout\":false,\"PanelMaxHeight\":408}",452d,408d)})
                {File.WriteAllText(Path.Combine(temp,"dimensions.json"),sample.Item1);var read=store.Load<Settings>("dimensions");Assert(read.PanelWidth==sample.Item2 && read.PanelMaxHeight==sample.Item3);}
            });
            Test("New preferences retain compact defaults without creating a settings file",()=>
            {
                var fresh=FactoryDefaults.Create();var read=store.Load<Settings>("new-settings");Assert(fresh.PanelWidth==526 && fresh.PanelMaxHeight==417 && read.CompactLayout && read.PanelWidth==526 && read.PanelMaxHeight==417);Assert(!File.Exists(Path.Combine(temp,"new-settings.json")));
            });
            Test("Partial classic profile imports preserve current panel dimensions",()=>
            {
                var target=new Settings{PanelWidth=520,PanelMaxHeight=700};CustomizationProfile.Import("{\"format\":\"luma.layout.v1\",\"values\":{\"CompactLayout\":false}}",target);Assert(!target.CompactLayout && target.PanelWidth==520 && target.PanelMaxHeight==700);
            });
            Test("Preferences round-trip ordering, disabled widgets and shortcuts",()=>
            {
                var s=new Settings{Preset="Mac",Monitor="test-monitor"};s.Widgets.Reverse();s.Widgets[0].Enabled=false;s.Shortcuts.Add(new(){Name="Contoh",Target="https://example.com"});
                store.Save("settings",s);var read=store.Load<Settings>("settings");read.Normalize();Assert(read.Preset=="Mac" && read.Monitor=="test-monitor" && read.Widgets[0].Id==s.Widgets[0].Id && !read.Widgets[0].Enabled && read.Shortcuts.Count==3);
            });
            Test("Running and paused timers survive process restart",()=>
            {
                var state=new SessionState();state.Timer.Start(120,now);state.Focus.Start(1500,now,"work");state.Focus.Pause(now.AddSeconds(30));store.Save("session",state);
                var read=store.Load<SessionState>("session");Assert(read.Timer.Remaining(now.AddSeconds(90))==30 && read.Focus.RemainingSeconds==1470 && !read.Focus.Running && read.Focus.Phase=="work");
            });
            Test("Malformed settings are backed up before recovery",()=>
            {
                File.WriteAllText(Path.Combine(temp,"broken.json"),"{bad json");var s=store.Load<Settings>("broken");Assert(s.Width==400 && store.Warning!=null && Directory.GetFiles(temp,"broken.json.backup-*").Length>0);
            });
            Test("Broken shortcut produces actionable failure",()=>
            {
                bool threw=false;try{ShortcutService.Open(new(){Target=Path.Combine(temp,"missing.exe")});}catch(FileNotFoundException){threw=true;}Assert(threw);
            });
            Test("Unsupported shortcut URI is rejected",()=>
            {bool threw=false;try{ShortcutService.Open(new(){Target="javascript:alert(1)"});}catch(ArgumentException){threw=true;}Assert(threw);});
        }
        finally { if(Directory.Exists(temp))Directory.Delete(temp,true); }
        Finish();
    }
}
