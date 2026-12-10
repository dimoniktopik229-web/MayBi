using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace MayBi;

internal static class SettingsPresetFileTests
{
    internal static void Run(Action<string, bool> check)
    {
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
        check("Preset file rejects invalid and oversized input without producing a snapshot",
            Encoding.UTF8.GetByteCount(invalidFiles[^1]) > 256 * 1024 && invalidFiles[^1].Length < 256 * 1024 &&
            invalidFiles.All(file => !SettingsPresetFile.TryRead(file, current, out var failedName, out var failedSnapshot) &&
                                     failedName.Length == 0 && failedSnapshot.Length == 0));
    }
}
