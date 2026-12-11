using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace MayBi;

internal static class SetupShareLinkTests
{
    internal static void Run(Action<string, bool> check)
    {
        var defaults = new Settings();
        defaults.Normalize();

        var workshop = new WallpaperEntry { Name = "Neon\u0007 City\u202E", Path = @"C:\Steam\workshop\431960\2101\preview.jpg", WorkshopId = "2101" };
        var sender = new Settings
        {
            Width = defaults.Width == 333 ? 334 : 333,
            Accent = "#12AB34",
            GlassPalette = "Warm",
            MayDockIconSize = defaults.MayDockIconSize == 60 ? 61 : 60,
            MayDockIndicatorStyle = "Dot",
            MayDockPins = [new() { Name = "Private pin", Target = @"C:\Private\Program.exe" }],
            CaptureRecordingFolder = @"C:\Private\Recordings",
            Monitor = "sender-display-id",
            WallpaperEnabled = true,
            WallpaperLibrary = [workshop],
            WallpaperAssignments = [new() { Monitor = "sender-left", EntryId = workshop.Id }],
        };
        sender.Normalize();

        string link = SetupShareLink.Create("  Night  ", sender);
        bool decoded = SetupShareLink.TryDecode(link, out string json);
        using (var document = decoded ? JsonDocument.Parse(json) : JsonDocument.Parse("{}"))
        {
            var root = document.RootElement;
            check("Setup link is a short maybi:// link made of safe characters",
                link.StartsWith(SetupShareLink.Prefix, StringComparison.Ordinal) &&
                link[SetupShareLink.Prefix.Length..].All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_') &&
                link.Length < CaptureQr.MaximumBytes && decoded);
            check("Setup link stores only what differs from the defaults and marks it",
                decoded && root.GetProperty("base").GetString() == "defaults" &&
                root.GetProperty("values").TryGetProperty("Width", out _) &&
                !root.GetProperty("values").TryGetProperty("ReduceMotion", out _) &&
                root.GetProperty("dock").GetProperty("MayDockIndicatorStyle").GetString() == "Dot" &&
                root.GetProperty("name").GetString() == "Night");
            check("Setup link carries a Workshop wallpaper only as a cleaned name and an item number",
                decoded && root.GetProperty("wallpaper").GetProperty("workshop").GetString() == "2101" &&
                root.GetProperty("wallpaper").GetProperty("name").GetString() == "Neon City" &&
                new[] { "Private", "sender-display-id", "sender-left", "preview.jpg", "Steam" }.All(secret => !json.Contains(secret)));
        }

        var owned = new WallpaperEntry { Name = "Мои Neon", Path = @"D:\Friend\Engine\2101\preview.jpg", WorkshopId = "2101" };
        var own = new WallpaperEntry { Name = "Own photo", Path = @"D:\Friend\Pictures\cat.jpg" };
        var friend = new Settings
        {
            Width = 200,
            ReduceMotion = !defaults.ReduceMotion,
            CaptureRecordingFolder = @"D:\Friend recordings",
            Monitor = "friend-display-id",
            UiLanguage = "ru",
            MayDockIndependentDisplays = true,
            MayDockDisplayProfiles = [new() { MonitorId = "friend-display" }],
            WallpaperEnabled = false,
            WallpaperLibrary = [owned, own],
            WallpaperAssignments = [new() { Monitor = "friend-left", EntryId = own.Id }],
        };
        friend.Normalize();
        string before = SettingsPresetPolicy.Capture(friend);
        bool read = SettingsPresetFile.TryRead(json, friend, out var setup);
        var preview = read ? SettingsPresetPolicy.Read(setup!.Snapshot) : null;
        check("A shared setup is read without touching the friend's settings",
            read && preview != null && SettingsPresetPolicy.Capture(friend) == before && setup!.Name == "Night" && setup.Dock);
        check("A shared setup reproduces the sender's look and resets what the sender left at the default",
            preview != null && preview.Width == sender.Width && preview.Accent == sender.Accent && preview.GlassPalette == sender.GlassPalette &&
            preview.ReduceMotion == defaults.ReduceMotion && preview.MayDockIconSize == sender.MayDockIconSize &&
            preview.MayDockIndicatorStyle == "Dot" && preview.MayDockDisplayProfiles.Single().MayDockIconSize == sender.MayDockIconSize);
        check("A shared setup keeps the friend's personal settings and dock pins",
            preview != null && preview.CaptureRecordingFolder == @"D:\Friend recordings" && preview.Monitor == "friend-display-id" &&
            preview.UiLanguage == "ru" && preview.MayDockPins.All(pin => !pin.Target.Contains("Private")));
        check("A Workshop wallpaper the friend already has goes on their screens",
            read && setup!.WallpaperFound && setup.WallpaperApplied && preview != null && preview.WallpaperEnabled &&
            preview.WallpaperAssignments.All(a => a.EntryId == owned.Id) && preview.WallpaperLibrary.Count == 2);

        var stranger = new Settings { WallpaperLibrary = [own], WallpaperAssignments = [new() { Monitor = "left", EntryId = own.Id }] };
        stranger.Normalize();
        bool strangerRead = SettingsPresetFile.TryRead(json, stranger, out var missing);
        var strangerPreview = strangerRead ? SettingsPresetPolicy.Read(missing!.Snapshot) : null;
        check("A Workshop wallpaper the friend lacks is only offered, never downloaded or assigned",
            strangerRead && missing!.Wallpaper?.WorkshopId == "2101" && !missing.WallpaperFound && !missing.WallpaperApplied &&
            strangerPreview != null && strangerPreview.WallpaperAssignments.Single().EntryId == own.Id);

        check("Pasted text finds the link inside a message and trims punctuation",
            SetupShareLink.TryExtract("Смотри: " + link + ", круто!", out var found) && found == link &&
            SetupShareLink.TryExtract("(" + link + ")", out found) && found == link &&
            SetupShareLink.TryExtract(link + "/", out found) && found == link &&
            !SetupShareLink.TryExtract("https://example.test/setup", out _) && !SetupShareLink.TryExtract(null, out _));

        string bomb;
        using (var packed = new MemoryStream())
        {
            using (var deflate = new DeflateStream(packed, CompressionLevel.SmallestSize, leaveOpen: true))
                deflate.Write(Encoding.UTF8.GetBytes(new string(' ', 400_000)));
            bomb = SetupShareLink.Prefix + Convert.ToBase64String(packed.ToArray()).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        }
        var invalid = new[]
        {
            "", SetupShareLink.Prefix, SetupShareLink.Prefix + "abc$def", SetupShareLink.Prefix + "AAAA",
            "maybi://setup/2/" + link[SetupShareLink.Prefix.Length..], "maybi://other/1/" + link[SetupShareLink.Prefix.Length..],
            link[..(link.Length / 2)], bomb, SetupShareLink.Prefix + new string('A', SetupShareLink.MaxLinkLength + 1),
        };
        check("Broken, foreign, oversized and expanding links are refused",
            invalid.All(text => !SetupShareLink.TryDecode(text, out var failed) || !SettingsPresetFile.TryRead(failed, friend, out _, out _)) &&
            !SetupShareLink.TryDecode(bomb, out _) && SettingsPresetPolicy.Capture(friend) == before);

        var badBase = SetupShareLink.Encode("""{"format":"maybi.preset.v1","base":"sender","values":{"Width":333}}""");
        var plainDefaults = SetupShareLink.Encode("""{"format":"maybi.preset.v1","base":"defaults","values":{}}""");
        var hostile = SetupShareLink.Encode("""
            {"format":"maybi.preset.v1","base":"defaults","values":{"Accent":"file:///C:/secret.txt"},
             "dock":{"MayDockIconSize":9999,"MayDockPins":[{"Name":"x","Target":"C:\\evil.exe"}],"MayDockEdge":"\\\\server\\share"},
             "wallpaper":{"name":"x","workshop":"123 -control stop"}}
            """);
        bool hostileRead = SetupShareLink.TryDecode(hostile, out var hostileJson) & SettingsPresetFile.TryRead(hostileJson, friend, out var hostileSetup);
        var hostilePreview = hostileRead ? SettingsPresetPolicy.Read(hostileSetup!.Snapshot) : null;
        check("An unknown base is refused and an empty defaults link resets the look to MayBi's defaults",
            SetupShareLink.TryDecode(badBase, out var badJson) && !SettingsPresetFile.TryRead(badJson, friend, out _, out _) &&
            SetupShareLink.TryDecode(plainDefaults, out var plainJson) && SettingsPresetFile.TryRead(plainJson, friend, out _, out var plainSnapshot) &&
            SettingsPresetPolicy.Read(plainSnapshot)?.Width == defaults.Width);
        check("Hostile link values are clamped or dropped, pins never travel, and a non-numeric Workshop item is ignored",
            hostilePreview != null && hostileSetup!.Wallpaper == null && hostilePreview.Accent == defaults.Accent &&
            hostilePreview.MayDockIconSize <= 76 && hostilePreview.MayDockEdge == defaults.MayDockEdge &&
            hostilePreview.MayDockPins.All(pin => !pin.Target.Contains("evil")));

        check("Only a maybi: argument is taken as a link, and the handler command quotes the link",
            SetupLinkInbox.Find(["--background", link]) == link && SetupLinkInbox.Find(["--settings"]) == null &&
            SetupLinkInbox.Find([SetupShareLink.Prefix + new string('A', SetupShareLink.MaxLinkLength)]) == null &&
            SetupLinkInbox.Command(@"C:\Program Files\MayBi\MayBi.exe") == "\"C:\\Program Files\\MayBi\\MayBi.exe\" \"%1\"" &&
            SetupLinkInbox.Target("\"C:\\Program Files\\MayBi\\MayBi.exe\" \"%1\"") == @"C:\Program Files\MayBi\MayBi.exe");
    }
}
