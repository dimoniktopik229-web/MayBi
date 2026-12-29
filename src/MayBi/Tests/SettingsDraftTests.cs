using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace MayBi;

internal static class SettingsDraftTests
{
    private static void Assert(bool condition, string explanation)
    {
        if (!condition) throw new InvalidOperationException(explanation);
    }

    internal static void Run(Action<string, Action> test)
    {
        test("A wallpaper rotation while Settings are open survives Apply of unrelated edits",()=>
        {
            var live=new Settings{Width=228};
            // Assignments only stay for wallpapers that are in the library.
            foreach(string id in new[]{"sunrise","forest","ocean"})live.WallpaperLibrary.Add(new WallpaperEntry{Id=id,Name=id,Path=@"C:\Wallpapers\"+id+".jpg"});
            live.WallpaperAssignments.Add(new WallpaperAssignment{Monitor="DISPLAY1",EntryId="sunrise",Brightness=.8});
            live.Normalize();
            var draft=new SettingsDraft(live);
            // The playlist moves on while the window is open: it changes the live settings directly.
            live.WallpaperAssignments[0].EntryId="forest";
            draft.Working.Width=300;
            Assert(draft.ApplyTo(live)&&live.Width==300&&live.WallpaperAssignments.Single().EntryId=="forest",
                "Apply put back the wallpaper that was showing when Settings opened.");
            // Editing the same screen's look in Settings keeps the rotated wallpaper too.
            var second=new SettingsDraft(live);
            live.WallpaperAssignments[0].EntryId="ocean";
            second.Working.WallpaperAssignments[0].Brightness=.5;
            Assert(second.ApplyTo(live)&&live.WallpaperAssignments.Single().EntryId=="ocean"&&live.WallpaperAssignments.Single().Brightness==.5,
                "Editing a screen's brightness reverted the rotated wallpaper.");
        });
        test("Trying a preset or going back changes the saved return point only together with an apply",()=>
        {
            string folder=Path.Combine(Path.GetTempPath(),"MayBi-return-point-"+Guid.NewGuid().ToString("N"));
            try
            {
                var store=new Store(folder);const string document=SettingsPresetPolicy.Document;
                string settingsFile=Path.Combine(folder,"settings.json"),presetsFile=Path.Combine(folder,document+".json");
                var live=new Settings{Width=300};live.Normalize();store.Save("settings",live);
                var night=new Settings{Width=340};night.Normalize();var oldest=new Settings{Width=260};oldest.Normalize();
                var preset=new SettingsPreset{Name="Night",Snapshot=SettingsPresetPolicy.Capture(night)};
                store.Save(document,new SettingsPresetLibrary{Presets=[preset],Before=SettingsPresetPolicy.Capture(oldest)});
                string settingsBefore=File.ReadAllText(settingsFile),presetsBefore=File.ReadAllText(presetsFile);
                var draft=new SettingsDraft(live);
                SettingsPresetLibrary Saved()=>SettingsPresetPolicy.Normalize(new Store(folder).Load<SettingsPresetLibrary>(document));
                int? Back(SettingsPresetLibrary library)=>SettingsPresetPolicy.ReturnPoint(library,draft) is {} snapshot?(int)SettingsPresetPolicy.Read(snapshot)!.Width:null;
                bool Apply(Action? save=null)=>draft.ApplyTo(live,candidate=>SettingsPresetPolicy.CommitReturnPoint(store,draft.ReturnPoint,save??(()=>store.Save("settings",candidate))));
                bool Refused(Action? save=null){try{Apply(save);return false;}catch(IOException){return true;}catch(UnauthorizedAccessException){return true;}}
                void Same(string step)=>Assert(File.ReadAllText(settingsFile)==settingsBefore&&File.ReadAllText(presetsFile)==presetsBefore&&live.Width==300,"The saved documents changed: "+step);

                Assert(SettingsPresetPolicy.PutInDraft(preset,draft)&&draft.Working.Width==340&&Back(Saved())==300,"The preset or the way back is missing in the draft.");Same("a preset was tried");
                draft.ResetFrom(live);Same("Cancel after a preset");Assert(Back(Saved())==260,"Cancel lost the saved return point.");
                Assert(SettingsPresetPolicy.PutBackInDraft(Saved(),draft)&&draft.Working.Width==260&&Back(Saved())==null,"Back to before did not reach the draft.");Same("back was tried");
                draft.ResetFrom(live);Same("Cancel after back");Assert(Back(Saved())==260,"Cancel after going back lost the saved return point.");

                // Either write can fail; both documents stay, and so does the draft with its way back.
                SettingsPresetPolicy.PutInDraft(preset,draft);
                foreach(string held in new[]{settingsFile,presetsFile})
                    using(new FileStream(held,FileMode.Open,FileAccess.Read,FileShare.Read))Assert(Refused(),"A refused write was reported as an apply.");
                Same("a write was refused");Assert(draft.Working.Width==340&&Back(Saved())==300,"A failed apply lost the draft.");
                // Even the way back cannot be restored: the first error is the one that is reported.
                FileStream? stuck=null;string reason="";
                try{Apply(()=>{stuck=new FileStream(presetsFile,FileMode.Open,FileAccess.Read,FileShare.Read);throw new IOException("synthetic refusal");});}
                catch(IOException error){reason=error.Message;}finally{stuck?.Dispose();}
                Assert(reason=="synthetic refusal"&&live.Width==300,"The reason of the failure was replaced.");
                File.WriteAllText(presetsFile,presetsBefore);

                Assert(Apply()&&live.Width==340&&new Store(folder).Load<Settings>("settings").Width==340&&draft.ReturnPoint==null&&Back(Saved())==300&&Saved().Presets.Count==1,"Apply did not save the preset with its return point.");
                Assert(SettingsPresetPolicy.PutBackInDraft(Saved(),draft)&&Apply()&&live.Width==300&&Back(Saved())==null,"Applying the way back did not use it up.");
                draft.Working.Width=310;string untouched=File.ReadAllText(presetsFile);
                Assert(Apply()&&File.ReadAllText(presetsFile)==untouched,"An ordinary apply rewrote the presets.");
            }
            finally{Directory.Delete(folder,true);}
        });
        test("Settings content scale clamps finite values and resets non-finite values",()=>
        {
            var settings=new Settings();
            Assert(settings.SettingsContentScale==1,"Unexpected default Settings scale.");
            foreach(var (input,expected) in new[]{(.5,.65),(.65,.65),(1.12,1.12),(1.5,1.5),(2d,1.5),
                (double.NaN,1d),(double.NegativeInfinity,1d),(double.PositiveInfinity,1d)})
            {
                settings.SettingsContentScale=input;
                settings.Normalize();
                Assert(settings.SettingsContentScale==expected,$"Unexpected normalized Settings scale for {input}.");
            }
        });
        test("Settings content scale stays in the draft until Apply and Cancel restores the saved scale",()=>
        {
            var live=new Settings{SettingsContentScale=.9};
            live.Normalize();
            var draft=new SettingsDraft(live);
            draft.Working.SettingsContentScale=1.15;
            Assert(draft.IsDirty && live.SettingsContentScale==.9,"Preview changed live settings.");
            string saved="";
            Assert(draft.ApplyTo(live,value=>saved=JsonSerializer.Serialize(value)) && !draft.IsDirty &&
                live.SettingsContentScale==1.15 && JsonSerializer.Deserialize<Settings>(saved)!.SettingsContentScale==1.15,
                "Apply did not persist the draft scale.");
            draft.Working.SettingsContentScale=.65;
            draft.ResetFrom(live);
            Assert(!draft.IsDirty && draft.Working.SettingsContentScale==1.15,"Cancel lost the applied scale.");
        });
        test("Each independently editable switch survives Apply and JSON reload",()=>
        {
            var baseline=new Settings();baseline.Normalize();
            string json=JsonSerializer.Serialize(baseline);
            var failures=new List<string>();
            foreach(var property in typeof(Settings).GetProperties().Where(p=>p.PropertyType==typeof(bool)&&p.SetMethod?.IsPublic==true&&p.GetMethod?.IsPublic==true))
            {
                var live=JsonSerializer.Deserialize<Settings>(json)!;
                var draft=new SettingsDraft(live);
                bool value=!(bool)property.GetValue(live)!;
                property.SetValue(draft.Working,value);
                var expected=JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(draft.Working))!;
                expected.Normalize();
                if(!Equals(property.GetValue(expected),value))continue; // dependent or non-persistent
                draft.ApplyTo(live);
                var reloaded=JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(live))!;
                reloaded.Normalize();
                if(!Equals(property.GetValue(reloaded),value))failures.Add(property.Name);
            }
            Assert(failures.Count==0,string.Join(", ",failures));
        });
        test("Startup service prerequisite failure keeps the complete settings draft without touching registrations",()=>
        {
            var live=new Settings{AutoStart=true,StartupMode="Registry",Width=228};live.Normalize();
            var draft=new SettingsDraft(live);draft.Working.StartupMode="Service";draft.Working.Width=333;
            var registration=new UnavailableStartupRegistration();bool saved=false,failed=false;
            try{draft.ApplyTo(live,candidate=>StartupTransition.Apply(registration,candidate.AutoStart,candidate.StartupMode,()=>saved=true));}
            catch(StartupServiceUnavailableException error){failed=error.State==StartupServiceState.Missing;}
            Assert(failed&&!saved&&!registration.Touched,"Unavailable service reached persistence, mutation or rollback.");
            Assert(live.StartupMode=="Registry"&&live.AutoStart&&live.Width==228,"Service failure partially applied other settings.");
            Assert(draft.IsDirty&&draft.Working.StartupMode=="Service"&&draft.Working.Width==333,"The failed apply discarded the user's draft.");
        });
        test("Quick setup preserves mixed Dock states, remembers Finder content and stages modules as one draft",()=>
        {
            var live=new Settings
            {
                StartMenuEnabled=true, MayDockEnabled=true, MayDockLibraryEnabled=false,
                MayStageEnabled=true, MayFinderTrafficEnabled=true, MayFinderLeftSlot="Weather"
            };
            live.Normalize();
            var settings=new SettingsDraft(live);
            var pending=new SettingsDraft(settings.Working);
            var choices=new DesktopSetupChoices(pending.Working);
            Assert(!choices.Enabled("dock"),"The partially enabled pair was presented as both enabled.");
            choices.Stage(pending.Working);
            Assert(!pending.IsDirty,"Opening and finishing without changes altered the mixed pair.");
            choices.Set("start",false);
            choices.Set("dock",true);
            choices.Set("stage",false);
            choices.Set("finder",false);
            choices.Stage(pending.Working);
            settings.Working.Width=333;
            Assert(pending.ApplyTo(settings.Working) && settings.Working.Width==333 &&
                settings.Working.MayDockEnabled && settings.Working.MayDockLibraryEnabled,
                "Adding setup to the draft lost another edit or missed a paired setting.");
            Assert(live.StartMenuEnabled && !live.MayDockLibraryEnabled && live.MayStageEnabled &&
                MayFinderSlotSettings.ActiveSource(live)=="Weather","Staging changed live settings.");
            settings.ResetFrom(live);
            Assert(!settings.IsDirty && settings.Working.StartMenuEnabled && !settings.Working.MayDockLibraryEnabled,
                "Discard did not restore the previous setup.");
            choices.Stage(settings.Working);
            string serialized="";
            Assert(settings.ApplyTo(live,value=>serialized=JsonSerializer.Serialize(value))&&
                !live.StartMenuEnabled && live.MayDockLibraryEnabled && !live.MayStageEnabled,
                "Apply did not commit the module choices together.");
            var saved=JsonSerializer.Deserialize<Settings>(serialized)!;
            Assert(MayFinderSlotSettings.ActiveSource(saved)=="Hidden" && saved.MayFinderLeftSlot=="Weather",
                "The hidden Finder capsule lost its last source when serialized.");
            choices=new(saved);
            choices.Set("finder",true);
            choices.Stage(saved);
            Assert(MayFinderSlotSettings.ActiveSource(saved)=="Weather","Reenabling Finder did not restore its source.");
            saved.MayFinderLeftSlot="Hidden";
            choices=new(saved);
            choices.Set("finder",true);
            choices.Stage(saved);
            Assert(MayFinderSlotSettings.ActiveSource(saved)=="Network","An earlier hidden Finder source did not fall back to network.");
        });

        test("Quick setup closes enabled Dock and Stage in independent profiles and preserves their layout",()=>
        {
            var settings=new Settings
            {
                MayDockIndependentDisplays=true,
                MayDockEnabled=true,MayDockLibraryEnabled=true,MayStageEnabled=true,
                MayDockDisplayProfiles=[new(){MonitorId="synthetic",MayDockEnabled=true,MayStageEnabled=true,MayDockEdge="Right",MayStageEdge="Right"}]
            };
            settings.Normalize();
            var modal=new SettingsDraft(settings);
            var choices=new DesktopSetupChoices(modal.Working);
            choices.Set("dock",false);
            choices.Set("stage",false);
            choices.Stage(modal.Working);
            Assert(settings.MayDockDisplayProfiles.Single().MayDockEnabled&&settings.MayDockDisplayProfiles.Single().MayStageEnabled,
                "Quick setup changed an independent panel in the live profile before Apply.");
            Assert(modal.ApplyTo(settings) && !settings.MayDockEnabled && !settings.MayDockLibraryEnabled && !settings.MayStageEnabled,
                "The two module switches did not disable the global settings.");
            var display=settings.MayDockDisplayProfiles.Single();
            Assert(!display.MayDockEnabled&&!display.MayStageEnabled&&display.MayDockEdge=="Right"&&display.MayStageEdge=="Right",
                "Applying left an independent panel enabled or changed its position.");
        });

        test("File manager choice is draft-only, applies each provider and survives routing restore", () =>
        {
            var live = JsonSerializer.Deserialize<Settings>("{}")!;
            live.Normalize();
            Assert(!live.ExplorerReplacementEnabled, "An older profile enabled system routing.");
            foreach (string provider in new[] { "MayFiles", "Files", "Explorer" })
            {
                string previous = live.FileManagerProvider;
                var draft = new SettingsDraft(live);
                draft.Working.FileManagerProvider = provider;
                draft.Working.ExplorerReplacementEnabled = true;
                Assert(live.FileManagerProvider == previous && !live.ExplorerReplacementEnabled,
                    "Editing the draft changed the live provider or system routing.");
                var cancelled = new SettingsDraft(live);
                Assert(cancelled.Working.FileManagerProvider == previous && !cancelled.Working.ExplorerReplacementEnabled,
                    "Discarding the draft did not preserve saved settings.");
                Assert(draft.ApplyTo(live) && live.FileManagerProvider == provider && live.ExplorerReplacementEnabled,
                    "Applying did not save both provider and system opt-in.");
                double pendingWidth = live.Width + 1;
                draft.Working.Width = pendingWidth;
                live.ExplorerReplacementEnabled = false;
                draft.AcceptExplorerReplacementDisabled();
                Assert(draft.ApplyTo(live) && !live.ExplorerReplacementEnabled && live.FileManagerProvider == provider && live.Width == pendingWidth,
                    "Restoring Windows lost the provider, another edit, or left a pending opt-in.");
            }
        });

        test("File Explorer styling is opt-in for older preferences and applies through the draft", () =>
        {
            var live = JsonSerializer.Deserialize<Settings>("{}")!;
            live.Normalize();
            var draft = new SettingsDraft(live);
            Assert(!live.ExplorerStyleEnabled, "An older profile opted into File Explorer styling.");
            draft.Working.ExplorerStyleEnabled = true;
            Assert(draft.IsDirty && !live.ExplorerStyleEnabled, "Editing the draft enabled styling immediately.");
            bool persisted = false;
            Assert(draft.ApplyTo(live, candidate => persisted = candidate.ExplorerStyleEnabled) &&
                persisted && live.ExplorerStyleEnabled, "Applying the draft did not persist the opt-in.");
        });

        test("File Explorer styling restore keeps unrelated draft edits and cannot be undone by Apply", () =>
        {
            foreach (bool savedEnabled in new[] { false, true })
            {
                var live = new Settings { ExplorerStyleEnabled = savedEnabled };
                live.Normalize();
                var draft = new SettingsDraft(live);
                draft.Working.Width = 333;
                draft.Working.ExplorerStyleEnabled = true;
                live.ExplorerStyleEnabled = false;
                draft.AcceptExplorerStyleDisabled();
                Assert(draft.IsDirty && draft.Working.Width == 333 && !draft.Working.ExplorerStyleEnabled,
                    "Restore did not retain only the unrelated draft edit.");
                draft.Working.Width = live.Width;
                Assert(!draft.IsDirty, "Restore left the committed preference out of sync with the draft.");
                draft.Working.Width = 333;
                Assert(draft.ApplyTo(live) && !live.ExplorerStyleEnabled && live.Width == 333,
                    "Applying another edit re-enabled File Explorer styling or discarded the edit.");
            }
        });

        test("Volume indicator selection survives Apply, disk reload and a new settings draft", () =>
        {
            string directory=Path.Combine(Path.GetTempPath(),"maybi-volume-draft-"+Guid.NewGuid().ToString("N"));
            try
            {
                var store=new Store(directory);
                var live=new Settings();live.Normalize();
                foreach(string style in new[]{"Seam","Glass","Ring","Vertical","Wave"})
                {
                    var draft=new SettingsDraft(live);
                    draft.Working.VolumeIndicatorStyle=style;
                    draft.Working.ReplaceSystemVolumeKeys=true;
                    draft.ApplyTo(live,value=>store.Save("settings",value));
                    // The first default choice may be unchanged; persist it as a normal existing profile.
                    store.Save("settings",live);
                    live=store.Load<Settings>("settings");live.Normalize();
                    var reopened=new SettingsDraft(live);
                    Assert(live.VolumeIndicatorStyle==style&&reopened.Working.VolumeIndicatorStyle==style&&!reopened.IsDirty,
                        "The selected indicator changed after reopening settings.");
                    reopened.Working.VolumeIndicatorStyle=style=="Wave"?"Ring":"Wave";
                    reopened.ResetFrom(live);
                    Assert(reopened.Working.VolumeIndicatorStyle==style&&live.ReplaceSystemVolumeKeys,
                        "Discard changed the persisted style or volume-key preference.");
                }
            }
            finally{if(Directory.Exists(directory))Directory.Delete(directory,true);}
        });

        test("Volume styling migrates old profiles and resets without enabling global volume keys", () =>
        {
            var older=System.Text.Json.JsonSerializer.Deserialize<Settings>("{}")!;older.Normalize();
            Assert(older.VolumeIndicatorStyle=="Seam"&&!older.ReplaceSystemVolumeKeys,"Old preferences gained an invalid style or enabled key replacement.");
            older.VolumeIndicatorStyle="unknown";older.Normalize();
            Assert(older.VolumeIndicatorStyle=="Seam","An invalid imported style was not normalized.");
            var edited=new Settings{VolumeIndicatorStyle="Vertical",ReplaceSystemVolumeKeys=true,BrightnessFeedback=false};
            var imported=new Settings();CustomizationProfile.Import(CustomizationProfile.Export(edited),imported);
            Assert(imported.VolumeIndicatorStyle=="Vertical"&&!imported.ReplaceSystemVolumeKeys,"A layout lost its style or enabled global volume keys.");
            var reset=PreferenceReset.ResetCandidate(edited,"Audio");
            Assert(reset.VolumeIndicatorStyle=="Seam"&&!reset.ReplaceSystemVolumeKeys&&reset.BrightnessFeedback,"Audio reset missed an indicator preference.");
        });

        test("Settings draft isolates mutable collections and restores them on discard", () =>
        {
            var live = new Settings { Width = 228, Shortcuts = [new() { Name = "Original", Target = "sample.exe" }] };
            live.Normalize();
            var draft = new SettingsDraft(live);
            var editor = draft.Working;
            Assert(!draft.IsDirty, "Opening settings created an edit.");
            editor.Width = 333;
            editor.Shortcuts[0].Name = "Edited";
            Assert(draft.IsDirty && live.Width == 228 && live.Shortcuts[0].Name == "Original", "A draft edit reached live settings.");
            draft.ResetFrom(live);
            Assert(ReferenceEquals(editor, draft.Working) && !draft.IsDirty, "Discard replaced the draft editor object or left edits pending.");
            Assert(editor.Width == 228 && editor.Shortcuts[0].Name == "Original", "Discard kept staged edits.");
        });

        test("Applying settings preserves newer values and disjoint edits in a display profile", () =>
        {
            var live = new Settings { Width = 228, MayDockDisplayProfiles = [new() { MonitorId = "test-screen", MayStagePreviewSize = 200 }] };
            live.Normalize();
            var draft = new SettingsDraft(live);
            draft.Working.Width = 333;
            draft.Working.MayDockDisplayProfiles[0].MayStagePreviewSize = 240;
            draft.Working.FunctionIcons["tools-ocr"] = "folder";
            live.MayDockDisplayProfiles[0].MayDockIconSize = 60;
            live.MayDockDisplayProfiles.Add(new() { MonitorId = "other-screen", MayDockIconSize = 54 });
            live.FunctionIcons["tools-event"] = "bell";
            live.Top = 42;
            Assert(draft.ApplyTo(live), "Apply reported that there were no changes.");
            var profile = live.MayDockDisplayProfiles.Single(p => p.MonitorId == "test-screen");
            Assert(profile.MayStagePreviewSize == 240 && profile.MayDockIconSize == 60, "The profile lost one of its independent changes.");
            Assert(live.Width == 333 && live.Top == 42 && live.MayDockDisplayProfiles.Count == 2, "Apply overwrote other live preferences.");
            Assert(live.FunctionIcons.GetValueOrDefault("tools-ocr") == "folder" && live.FunctionIcons.GetValueOrDefault("tools-event") == "bell", "Apply replaced the entire icon map.");
            Assert(!draft.IsDirty && draft.Working.Top == 42, "Apply did not rebase the editor on live changes.");
        });

        test("Adding a shortcut in Settings preserves a shortcut added elsewhere before Apply", () =>
        {
            var live = new Settings { Shortcuts = [new() { Name = "Original", Target = "explorer.exe" }] };
            live.Normalize();
            var draft = new SettingsDraft(live);
            draft.Working.Shortcuts.Add(new() { Name = "Draft", Target = "https://example.org" });
            live.Shortcuts.Add(new() { Name = "External", Target = "https://example.net" });
            Assert(draft.ApplyTo(live), "There was no shortcut change to apply.");
            Assert(live.Shortcuts.Select(item => item.Name).SequenceEqual(["Original", "External", "Draft"]), "Apply dropped or moved another shortcut.");
        });

        test("A settings write failure leaves live values unchanged and the edit available to retry", () =>
        {
            var live = new Settings { Width = 228 };
            live.Normalize();
            var draft = new SettingsDraft(live);
            draft.Working.Width = 333;
            try { draft.ApplyTo(live, _ => throw new IOException("Simulated storage error")); }
            catch (IOException) { }
            Assert(live.Width == 228 && draft.IsDirty && draft.Working.Width == 333, "The failed write changed live values or lost the edit.");
            Assert(draft.ApplyTo(live) && live.Width == 333 && !draft.IsDirty, "Retry did not publish the draft.");
        });

        test("An item removed while Settings are open stays removed when its old draft edit is applied",()=>
        {
            Shortcut Pin(string name)=>new(){Name=name,Target=@"C:\Samples\"+name+".exe"};
            var live=new Settings{Shortcuts=[Pin("One"),Pin("Two"),Pin("Three"),Pin("Four")],
                MayDockPins=[Pin("Dock"),Pin("Kept")],MayDockDisplayProfiles=[new(){MonitorId="first"},new(){MonitorId="second"}],
                LocalModeRules=[new(){Id="work",Name="Work"},new(){Id="home",Name="Home"}],
                LocalAudioProfiles=[new(){Id="desk",Name="Desk"}]};
            foreach(string id in new[]{"sunrise","forest"})live.WallpaperLibrary.Add(new WallpaperEntry{Id=id,Name=id,Path=@"C:\Wallpapers\"+id+".jpg"});
            live.WallpaperAssignments=[new(){Monitor="DISPLAY1",EntryId="sunrise"},new(){Monitor="DISPLAY2",EntryId="sunrise"}];
            live.Normalize();
            var draft=new SettingsDraft(live);var edited=draft.Working;
            // Moved into a folder, renamed and dragged to the front; a new pin beside them.
            edited.Shortcuts[1].Folder="Work";edited.Shortcuts[2].Name="Renamed";
            var moved=edited.Shortcuts[2];edited.Shortcuts.RemoveAt(2);edited.Shortcuts.Insert(0,moved);
            edited.Shortcuts.Insert(3,Pin("New"));
            edited.MayDockPins[0].Name="Dock 2";edited.MayDockDisplayProfiles[1].MayDockIconSize=60;edited.LocalModeRules[0].Name="Office";edited.LocalAudioProfiles[0].Name="Table";
            edited.WallpaperAssignments[0].Brightness=.5;edited.WallpaperAssignments[1].EntryId="forest";
            // Meanwhile each of them is removed where it lives.
            live.Shortcuts.RemoveAll(item=>item.Name is "Two" or "Three");live.Shortcuts.Add(Pin("Later"));
            live.MayDockPins.RemoveAt(0);live.MayDockDisplayProfiles.RemoveAt(1);live.LocalModeRules.RemoveAt(0);live.LocalAudioProfiles.Clear();live.WallpaperAssignments.Clear();
            Assert(draft.ApplyTo(live),"There was nothing to apply.");
            string pins=string.Join(" ",live.Shortcuts.Select(item=>item.Name));
            Assert(pins=="One New Four Later","A removed pin came back or its neighbours were lost: "+pins);
            Assert(live.MayDockPins.Single().Name=="Kept" && live.MayDockDisplayProfiles.Single().MonitorId=="first" && live.LocalModeRules.Single().Id=="home" && live.LocalAudioProfiles.Count==0,"A removed dock item, display, rule or audio profile came back.");
            Assert(live.WallpaperAssignments.Single() is {Monitor:"DISPLAY2",EntryId:"forest"},"A stopped wallpaper came back, or the newly chosen one was lost.");
            Assert(!draft.IsDirty && draft.Working.Shortcuts.Count==4,"The draft was not brought up to date.");
        });

        test("Dragging a slider there and back compares the draft once per frame and ends at zero",()=>
        {
            var live=new Settings();live.Normalize();var draft=new SettingsDraft(live);double start=live.Width;
            int checks=0,count=-1;
            var check=new DraftCheck(()=>{checks++;count=draft.Changes().Count();});
            int before=draft.Readings;var clock=System.Diagnostics.Stopwatch.StartNew();int reports=0;
            void Frame(int milliseconds)
            {
                var frame=new System.Windows.Threading.DispatcherFrame();
                var timer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(milliseconds)};
                timer.Tick+=(_,_)=>{timer.Stop();frame.Continue=false;};timer.Start();System.Windows.Threading.Dispatcher.PushFrame(frame);
            }
            draft.Working.Width=start+1;bool atOnce=check.Request();
            Assert(atOnce&&count==1,"The first change was not counted at once.");reports++;
            for(int step=2;step<=180;step++)
            {
                draft.Working.Width=start+(step<=90?step:180-step);check.Request();reports++;
                if(step%6==0)Frame(1);
            }
            double lasted=clock.Elapsed.TotalMilliseconds;
            Frame(120);
            Console.WriteLine($"{reports} reports, {checks} checks, {draft.Readings-before} readings in {lasted:0} ms");
            Assert(checks==draft.Readings-before,"One check read the draft more than once.");
            Assert(checks<=lasted/16+3&&checks<reports/2,"The draft was compared more than once per frame: "+checks);
            Assert(count==0&&!draft.IsDirty,"The counter stayed after the slider went back.");
            // Apply does not wait for the end of the frame.
            draft.Working.Width=start+5;check.Request();draft.Working.Width=start+6;Assert(!check.Request(),"The second report was not put off.");
            draft.Working.Width=start;check.Finish();Assert(count==0,"Apply went on with an outdated count.");
        });
    }
    private sealed class UnavailableStartupRegistration:IStartupRegistration
    {
        internal bool Touched;
        public void Validate(bool enabled,string mode)=>throw new StartupServiceUnavailableException(StartupServiceState.Missing);
        public object Capture(){Touched=true;return new object();}
        public void Change(bool enabled,string mode)=>Touched=true;
        public void Restore(object snapshot)=>Touched=true;
    }
}
