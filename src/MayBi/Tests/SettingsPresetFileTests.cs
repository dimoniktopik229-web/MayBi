using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Windows.Media;

namespace MayBi;

internal static class SettingsPresetFileTests
{
    internal static void Run(Action<string, bool> check)
    {
        TestThemePalette(check);
        var source = new Settings
        {
            Width = 333,
            Accent = "#12AB34",
            GlassPalette = "Warm",
            HoverViews = [new() { Id = "clock" }, new() { Id = "media", Enabled = false }],
            CaptureRecordingFolder = @"C:\Private\Recordings",
            CaptureMicrophoneEndpoint = "https://sender.example.test/capture",
            Monitor = "sender-display-id",
            MusicDuckingApps = ["sender-app"],
            Shortcuts = [new() { Name = "Private pin", Target = @"C:\Private\Program.exe" }],
        };
        var current = new Settings
        {
            Width = 200,
            CaptureRecordingFolder = @"D:\My recordings",
            CaptureMicrophoneEndpoint = "recipient-endpoint",
            Monitor = "recipient-display-id",
            UiLanguage = "en",
        };
        current.Normalize();
        string original = SettingsPresetPolicy.Capture(current);
        string exported = SettingsPresetFile.Export("  Night  ", source);
        using var document = JsonDocument.Parse(exported);
        var root = document.RootElement;
        var values = root.GetProperty("values");

        check("Preset file writes the versioned format and trims the name",
            SettingsPresetFile.Extension == ".maybi-preset" && root.GetProperty("format").GetString() == "maybi.preset.v1" &&
            root.GetProperty("name").GetString() == "Night");

        bool read = SettingsPresetFile.TryRead(exported, current, out string name, out string snapshot);
        var preset = SettingsPresetPolicy.Read(snapshot);
        check("Preset file round trips appearance through the existing snapshot policy",
            read && name == "Night" && preset is not null &&
            SettingsPresetPolicy.Changes(preset, current).Contains("Look & colors") &&
            SettingsPresetPolicy.Capture(current) == original && SettingsPresetPolicy.Apply(snapshot, current) &&
            current.Width == 333 && current.Accent == "#12AB34" && current.GlassPalette == "Warm" &&
            current.HoverViews[0].Id == "clock" && !current.HoverViews[1].Enabled &&
            current.CaptureRecordingFolder == @"D:\My recordings" && current.CaptureMicrophoneEndpoint == "recipient-endpoint" &&
            current.Monitor == "recipient-display-id" && current.UiLanguage == "en");

        var imported = new SettingsPreset { Name = "Night", Snapshot = snapshot, Shared = exported };
        var later = new Settings { Width = 200, CaptureRecordingFolder = @"E:\Chosen later" };
        later.Normalize();
        check("An imported preset keeps what the person changed after importing it",
            SettingsPresetPolicy.Apply(SettingsPresetPolicy.Snapshot(imported, later), later) &&
            later.Width == 333 && later.CaptureRecordingFolder == @"E:\Chosen later");

        check("Preset file excludes personal settings and their contents on export",
            values.EnumerateObject().All(property => CustomizationProfile.CustomizationKeys.Contains(property.Name)) &&
            new[] { "CaptureRecordingFolder", "CaptureMicrophoneEndpoint", "Monitor", "DisplayMode", "WallpaperLibrary",
                    "WallpaperAssignments", "MusicDuckingApps", "Shortcuts", "Tools", "RecentColors", "ClipboardHistory" }
                .All(key => !values.TryGetProperty(key, out _)) &&
            new[] { "Private", "sender.example.test", "sender-display-id", "sender-app" }.All(secret => !exported.Contains(secret)));

        source.Accent = @"C:\Private\accent.txt";
        source.GlassPalette = "sender-account";
        source.HoverViews.Add(new() { Id = "https://sender.example.test/widget" });
        using var unsafeExport = JsonDocument.Parse(SettingsPresetFile.Export("Night", source));
        values = unsafeExport.RootElement.GetProperty("values");
        check("Preset file drops path-like appearance settings on export and removes arbitrary appearance labels",
            !values.TryGetProperty("Accent", out _) && values.TryGetProperty("HoverViews", out var pages) &&
            pages[0].GetProperty("Id").GetString() == "clock" &&
            !unsafeExport.RootElement.GetRawText().Contains("sender.example.test") &&
            !unsafeExport.RootElement.GetRawText().Contains("sender-account"));

        const string overlay = """
            {"format":"maybi.preset.v1","name":" ","values":{
                "Width":99999,"width":1,"GlassPalette":"https://sender.example.test/palette",
                "Accent":"relative\\accent.txt","Background":"www.sender.example.test",
                "HoverViews":[{"Id":"\\\\sender\\share","Enabled":true}],
                "AmbientWidgets":["clock","file:///private/widget.txt"],
                "FunctionIcons":{"https://sender.example.test/key":"notes","tools-record":"notes"},
                "Monitor":"sender-display-id","AutoStart":true,
                "CaptureRecordingFolder":{"ignored":true},"CaptureMicrophoneEndpoint":"sender-endpoint"
            }}
            """;
        string beforeOverlay = SettingsPresetPolicy.Capture(current);
        bool overlaid = SettingsPresetFile.TryRead(overlay, current, out name, out snapshot);
        preset = overlaid ? JsonSerializer.Deserialize<Settings>(snapshot) : null;
        check("Preset file ignores foreign keys and unsafe strings when producing a normalized snapshot",
            overlaid && name == "Preset" && preset is not null && preset.Width == 600 &&
            preset.GlassPalette == current.GlassPalette && preset.Accent == current.Accent && preset.Background == current.Background &&
            preset.HoverViews[0].Id == "clock" && preset.AmbientWidgets.SequenceEqual(new[] { "clock" }) &&
            preset.FunctionIcons.Count == 1 && preset.FunctionIcons.GetValueOrDefault("tools-record") == "notes" &&
            preset.Monitor == current.Monitor && preset.AutoStart == current.AutoStart &&
            preset.CaptureRecordingFolder == current.CaptureRecordingFolder && preset.CaptureMicrophoneEndpoint == current.CaptureMicrophoneEndpoint &&
            SettingsPresetPolicy.Capture(current) == beforeOverlay);

        string longName = new('x', 80);
        check("Preset file limits names and uses a fallback for a blank name",
            SettingsPresetFile.TryRead(SettingsPresetFile.Export("  " + longName, source), current, out name, out _) &&
            name == longName[..48] &&
            SettingsPresetFile.TryRead(SettingsPresetFile.Export(" ", source), current, out name, out _) && name == "Preset");

        var invalidFiles = new List<string>
        {
            "", "{oops", "[]",
            """{"format":"maybi.preset.v2","values":{"Width":333}}""",
            """{"format":1,"values":{"Width":333}}""",
            """{"format":"maybi.preset.v1","values":[]}""",
            """{"format":"maybi.preset.v1","values":{}}""",
            """{"format":"maybi.preset.v1","values":{"Monitor":"display-id"}}""",
            """{"format":"maybi.preset.v1","values":{"Width":"wide"}}""",
            """{"format":"maybi.preset.v1","values":{"Width":1e999}}""",
            """{"format":"maybi.preset.v1","values":{"Accent":"\uD800"}}""",
            """{"format":"maybi.preset.v1","values":{"Accent":"file:///private/accent.txt"}}""",
            exported.PadRight(256 * 1024 + 1),
        };
        string multibyte = "{\"format\":\"maybi.preset.v1\",\"values\":{\"Width\":333},\"padding\":\"" +
            new string('\u00E9', 132_000) + "\"}";
        invalidFiles.Add(multibyte);
        check("Preset file accepts a valid file at the byte limit",
            SettingsPresetFile.TryRead(exported.PadRight(256 * 1024), current, out _, out _));
        invalidFiles.Add(exported[..^1]);
        invalidFiles.Add("""{"format":"maybi.preset.v1","values":{"HoverViews":[{"Id":true}],"Width":333}}""");
        invalidFiles.Add("""{"format":"maybi.preset.v1","values":{"HoverViews":[{"Id":"..\\private\\view.json"}],"FunctionIcons":{"tools-record":"file:///private/icon.png"},"SurfaceAccents":{"Start":"https://example.test/color"},"AutoStart":true}}""");
        string beforeRejection=SettingsPresetPolicy.Capture(current);
        check("Preset file rejects invalid and oversized input without producing a snapshot",
            Encoding.UTF8.GetByteCount(multibyte) > 256 * 1024 && multibyte.Length < 256 * 1024 &&
            invalidFiles.All(file => !SettingsPresetFile.TryRead(file, current, out var failedName, out var failedSnapshot) &&
                                     failedName.Length == 0 && failedSnapshot.Length == 0) &&
            SettingsPresetPolicy.Capture(current)==beforeRejection);
    }

    private static void TestThemePalette(Action<string, bool> check)
    {
        var defaults = FactoryDefaults.Create();
        check("Factory accents preserve white island surfaces and the peach interface",
            defaults.SurfaceAccents.Count == 0 && defaults.ThemeMigrated &&
            defaults.UiAccent == new Settings().UiAccent && defaults.UiAccent == SettingsTheme.DefaultAccent &&
            ThemePalette.Accent(ThemeSurface.Island, defaults) == Colors.White &&
            ThemePalette.Accent(ThemeSurface.Capsules, defaults) == Colors.White &&
            ThemePalette.Accent(ThemeSurface.Dock, defaults) == Colors.White &&
            ThemePalette.Accent(ThemeSurface.Settings, defaults) == Color.FromRgb(0xF2, 0xA0, 0x7C) &&
            ThemePalette.Accent(ThemeSurface.Menus, defaults) == ThemePalette.Accent(ThemeSurface.Settings, defaults));
        var legacy = new Settings { UiAccent = SettingsTheme.LegacyDefaultAccent };
        legacy.Normalize();
        check("A profile saved with the old lime default keeps it and still counts as untouched",
            legacy.UiAccent == SettingsTheme.LegacyDefaultAccent && ThemePalette.UsesDefault(ThemeSurface.Settings, legacy) &&
            ThemePalette.Accent(ThemeSurface.Island, legacy) == Colors.White &&
            ThemePalette.Accent(ThemeSurface.Start, legacy) == Color.FromRgb(0xC7, 0xFF, 0x91));

        defaults.UiAccent = "#123456";
        var shared = Color.FromRgb(0x12, 0x34, 0x56);
        check("Every surface follows an explicitly chosen shared accent",
            Enum.GetValues<ThemeSurface>().All(surface => ThemePalette.Follows(surface, defaults) &&
                ThemePalette.Accent(surface, defaults) == shared));
        ThemePalette.SetOwn(ThemeSurface.Start, defaults, "#aabbcc");
        var brush = ThemePalette.AccentBrush(ThemeSurface.Start, defaults);
        check("A surface override resolves to a cached frozen brush",
            !ThemePalette.Follows(ThemeSurface.Start, defaults) && brush.Color == Color.FromRgb(0xAA, 0xBB, 0xCC) &&
            brush.IsFrozen && ReferenceEquals(brush, ThemePalette.AccentBrush(ThemeSurface.Start, defaults)) &&
            ThemePalette.Accent(ThemeSurface.Dock, defaults) == shared);
        ThemePalette.SetOwn(ThemeSurface.Start, defaults, null);
        check("Clearing an override resumes following the shared accent",
            ThemePalette.Follows(ThemeSurface.Start, defaults) && ThemePalette.Accent(ThemeSurface.Start, defaults) == shared);

        var live = FactoryDefaults.Create();
        var draft = new SettingsDraft(live);
        ThemePalette.SetLegacyAccent(draft.Working, "#445566");
        check("The legacy color control previews on the draft and applies all three overrides",
            draft.IsDirty && live.Accent == "#FFFFFF" && live.SurfaceAccents.Count == 0 &&
            ThemePalette.Accent(ThemeSurface.Island, draft.Working) == Color.FromRgb(0x44, 0x55, 0x66) &&
            draft.ApplyTo(live) && live.Accent == "#445566" && live.SurfaceAccents.Count == 3 &&
            !ThemePalette.Follows(ThemeSurface.Capsules, live) && !ThemePalette.Follows(ThemeSurface.Dock, live));

        var untouched = new Settings();
        var matching = new Settings { Accent = "#123456", UiAccent = "#123456" };
        var sharedOnly = new Settings { UiAccent = "#123456" };
        ThemePalette.Migrate(untouched);
        ThemePalette.Migrate(matching);
        ThemePalette.Migrate(sharedOnly);
        check("Legacy defaults and matching accents leave every surface following",
            untouched.ThemeMigrated && untouched.SurfaceAccents.Count == 0 &&
            matching.SurfaceAccents.Count == 0 && sharedOnly.SurfaceAccents.Count == 0 &&
            ThemePalette.Accent(ThemeSurface.Island, untouched) == Colors.White &&
            ThemePalette.Accent(ThemeSurface.Island, sharedOnly) == shared);

        string directory = Path.Combine(Path.GetTempPath(), "MayBi-palette-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var store = new Store(directory, directory);
            File.WriteAllText(Path.Combine(directory, "settings.json"), """{"Accent":"#aabbcc","UiAccent":"#123456"}""");
            var migrated = store.Load<Settings>("settings");
            check("Loading legacy preferences migrates only the three legacy accents",
                migrated.ThemeMigrated && migrated.Accent == "#aabbcc" && migrated.SurfaceAccents.Count == 3 &&
                new[] { ThemeSurface.Island, ThemeSurface.Capsules, ThemeSurface.Dock }.All(surface =>
                    ThemePalette.Accent(surface, migrated) == Color.FromRgb(0xAA, 0xBB, 0xCC)));
            ThemePalette.SetOwn(ThemeSurface.Island, migrated, null);
            store.Save("settings", migrated);
            var reloaded = store.Load<Settings>("settings");
            check("Reloading a migrated profile respects a removed override",
                reloaded.ThemeMigrated && ThemePalette.Follows(ThemeSurface.Island, reloaded) &&
                ThemePalette.Accent(ThemeSurface.Island, reloaded) == shared && reloaded.SurfaceAccents.Count == 2);
        }
        finally { Directory.Delete(directory, true); }

        defaults.SurfaceAccents = new() { ["Start"] = "#aabbcc", ["Dock"] = "#000000\n",
            ["Island"] = "#AA112233", ["Unknown"] = "#123456", ["Menus"] = "https://example.test/key" };
        string exported = SettingsPresetFile.Export("Palette", defaults);
        var recipient = FactoryDefaults.Create();
        bool read = SettingsPresetFile.TryRead(exported, recipient, out _, out var snapshot);
        check("Preset files round trip only known surfaces and valid RGB colors",
            read && SettingsPresetPolicy.Apply(snapshot, recipient) && recipient.SurfaceAccents.Count == 1 &&
            recipient.SurfaceAccents.GetValueOrDefault("Start") == "#AABBCC" && !exported.Contains("example.test") &&
            recipient.UiAccent == defaults.UiAccent);
        defaults.Normalize();
        check("Settings normalization removes unknown and malformed overrides",
            defaults.SurfaceAccents.Count == 1 && defaults.SurfaceAccents.GetValueOrDefault("Start") == "#AABBCC");

        const string clear = """{"format":"maybi.preset.v1","values":{"SurfaceAccents":{}}}""";
        check("An empty preset override map clears the recipient's overrides",
            SettingsPresetFile.TryRead(clear, recipient, out _, out snapshot) &&
            SettingsPresetPolicy.Apply(snapshot, recipient) && recipient.SurfaceAccents.Count == 0);
    }
}
