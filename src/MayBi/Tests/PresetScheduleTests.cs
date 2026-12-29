using System;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace MayBi;

internal static class PresetScheduleTests
{
    internal static void Run(Action<string, Action> test)
    {
        var day = new PresetScheduleRule("08:00", "Day");
        var night = new PresetScheduleRule("22:00", "Night");
        string[] names = ["Day", "Night"];

        test("Preset schedule uses the latest rule, including at its exact time", () =>
        {
            Assert(PresetSchedulePolicy.ActiveRule([night, day], new TimeOnly(8, 0), names) == day, "Expected Day at 08:00.");
            Assert(PresetSchedulePolicy.ActiveRule([night, day], new TimeOnly(21, 59, 59), names) == day, "Expected Day through 21:59.");
            Assert(PresetSchedulePolicy.ActiveRule([day, night], new TimeOnly(22, 0), names) == night, "Expected Night at 22:00.");
        });

        test("Preset schedule wraps before the first rule of the day", () =>
        {
            Assert(PresetSchedulePolicy.ActiveRule([night, day], TimeOnly.MinValue, names) == night, "Expected the previous evening's rule at midnight.");
            Assert(PresetSchedulePolicy.ActiveRule([day, night], new TimeOnly(7, 59), names) == night, "Expected Night before 08:00.");
        });

        test("Preset schedule ignores unknown preset names and uses the library name comparer", () =>
        {
            var missing = new PresetScheduleRule("12:00", "Deleted");
            Assert(PresetSchedulePolicy.ActiveRule([missing, day, night], new TimeOnly(13, 0), ["DAY", "Night"]) == day, "The missing preset obscured a valid rule.");
            Assert(PresetSchedulePolicy.ActiveRule([missing], TimeOnly.MinValue, names) == null, "A missing preset became active.");
            Assert(PresetSchedulePolicy.ActiveRule([], TimeOnly.MinValue, names) == null, "An empty schedule became active.");
        });

        test("Preset schedule normalizes invalid rows, duplicate times and the six-rule limit", () =>
        {
            var settings = new Settings
            {
                PresetScheduleRules = [null!, new("24:00", "Day"), new("8:00", "Day"), new("00:01", " "),
                    new(" 08:00 ", " Day "), new("08:00", "Other"), night,
                    new("09:00", "Day"), new("10:00", "Day"), new("11:00", "Day"), new("12:00", "Day"), new("13:00", "Day")]
            };
            settings.Normalize();
            Assert(settings.PresetScheduleRules.Select(rule => rule.Time).SequenceEqual(["08:00", "22:00", "09:00", "10:00", "11:00", "12:00"]), "Unexpected normalized rule times.");
            Assert(settings.PresetScheduleRules[0] == day, "Expected the first rule at 08:00.");
            var defaults = FactoryDefaults.Create();
            Assert(!defaults.PresetScheduleEnabled && defaults.PresetScheduleRules.Count == 0, "Scheduling should be off with no factory rules.");
        });

        test("A preset never changes the clipboard history or its rules", () =>
        {
            string folder = Path.Combine(Path.GetTempPath(), "MayBi-preset-clipboard-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                var current = new Settings { ClipboardHistory = true, ClipboardKeepCount = 100, ClipboardExcludedApps = ["synthetic-vault.exe"], ClipboardTemporaryMinutes = 30 };
                var preset = new Settings { Width = 333, ClipboardHistory = false, ClipboardKeepCount = 5, ClipboardKeepImages = false, ClipboardSkipPasswords = false, ClipboardTemporaryClearOnLock = false };
                preset.Normalize(); current.Normalize();
                Assert(SettingsPresetPolicy.Changes(preset, current).SequenceEqual(["Island"]) && SettingsPresetPolicy.ChangeCount(preset, current) == 1, "The card announces clipboard changes.");
                using (var service = new ProductivityService(new Store(folder), _ => { }, false))
                {
                    service.ApplyClipboardSettings(current); service.SetClipboardEnabled(current.ClipboardHistory);
                    for (int i = 0; i < 81; i++) Assert(service.IngestText("synthetic item " + i), "Could not fill the history.");
                    service.ToggleClipPin(service.Clips[^1].Id);
                    Assert(SettingsPresetPolicy.Apply(SettingsPresetPolicy.Capture(preset), current) && current.Width == 333, "The preset was not applied.");
                    service.ApplyClipboardSettings(current); service.SetClipboardEnabled(current.ClipboardHistory);
                }
                Assert(current.ClipboardHistory && current.ClipboardKeepCount == 100 && current.ClipboardKeepImages && current.ClipboardSkipPasswords && current.ClipboardTemporaryClearOnLock &&
                    current.ClipboardTemporaryMinutes == 30 && current.ClipboardExcludedApps.SequenceEqual(["synthetic-vault.exe"]), "The preset changed a clipboard rule.");
                using var reopened = new ProductivityService(new Store(folder), _ => { }, false);
                Assert(reopened.Clips.Count == 81 && reopened.Clips.Count(clip => clip.Pinned) == 1, "The preset deleted saved items.");
            }
            finally { Directory.Delete(folder, true); }
        });

        test("Preset schedule remembers the last applied rule across settings reload and restore", () =>
        {
            var current = new Settings
            {
                AutoStart = true, StartupMode = "Service", UiLanguage = "ru",
                PresetScheduleEnabled = true, PresetScheduleRules = [day, night], PresetScheduleLastAppliedRule = night
            };
            string before = SettingsPresetPolicy.Capture(current);
            Assert(SettingsPresetPolicy.Apply("{\"Width\":333}", current), "Could not apply a preset saved before scheduling existed.");
            Assert(current.Width == 333 && current.PresetScheduleEnabled && current.PresetScheduleRules.SequenceEqual([day, night]), "Preset application changed the schedule.");
            Assert(current.AutoStart && current.StartupMode == "Service" && current.UiLanguage == "ru", "Preset application changed startup or language.");
            Assert(SettingsPresetPolicy.Apply(before, current), "Could not restore the pre-preset settings.");

            var reloaded = JsonSerializer.Deserialize<Settings>(SettingsPresetPolicy.Capture(current))!;
            reloaded.Normalize();
            Assert(PresetSchedulePolicy.SameRule(new PresetScheduleRule("22:00", "NIGHT"), reloaded.PresetScheduleLastAppliedRule), "Reload lost the active rule marker.");
            reloaded.PresetScheduleEnabled = false;
            reloaded.Normalize();
            Assert(reloaded.PresetScheduleLastAppliedRule == null, "Disabling the schedule did not clear the active rule marker.");
        });
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
