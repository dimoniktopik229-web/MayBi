using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace MayBi;

internal static class SettingsDraftTests
{
    private static void Assert(bool condition, string explanation)
    {
        if (!condition) throw new InvalidOperationException(explanation);
    }

    internal static void Run(Action<string, Action> test)
    {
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
    }
}
