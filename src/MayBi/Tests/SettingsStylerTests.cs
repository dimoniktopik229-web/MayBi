using System;
using System.IO;
using System.Linq;
using System.Security.AccessControl;
using System.Text.Json;

namespace MayBi;

internal static class SettingsStylerTests
{
    internal static void Run(Action<string, Action> test)
    {
        static void Check(bool result) { if (!result) throw new InvalidOperationException("Unexpected Settings Styler result."); }

        test("Settings Styler is off by default and saves a known author theme", () =>
        {
            var defaults = new Settings();
            Check(!defaults.SettingsStylerEnabled && defaults.SettingsStylerTheme == "Translucent Seamless");
            var settings = new Settings { SettingsStylerEnabled = true, SettingsStylerTheme = "OLED (System Ascent)" };
            settings.Normalize();
            Check(settings.SettingsStylerEnabled && settings.SettingsStylerTheme == "OLED (System Ascent)");
        });
        test("Settings Styler rejects unknown, empty and null theme names", () =>
        {
            foreach (string? value in new string?[] { "unknown", "", "  ", null, "translucent seamless", "None" })
            {
                var settings = new Settings { SettingsStylerTheme = value! };
                settings.Normalize();
                Check(settings.SettingsStylerTheme == "Translucent Seamless");
            }
            var padded = new Settings { SettingsStylerTheme = " Densy " };
            padded.Normalize();
            Check(padded.SettingsStylerTheme == "Densy");
            var identifier = new Settings { SettingsStylerTheme = "Translucent_Settings11" };
            identifier.Normalize();
            Check(identifier.SettingsStylerTheme == "Translucent Settings11");
        });
        test("Settings Styler theme names map to the identifiers the author's mod compares with", () =>
        {
            Check(NativeSettingsStylerThemes.All.Length == 9);
            Check(NativeSettingsStylerThemes.IdOf("Translucent Seamless") == "Translucent_Seamless");
            Check(NativeSettingsStylerThemes.IdOf("OLED (Modrinth Green)") == "OLED_variant_ModrinthGreen");
            Check(NativeSettingsStylerThemes.IdOf("not a theme") == "Translucent_Seamless");
            using var stream = typeof(SettingsStylerTests).Assembly.GetManifestResourceStream("MayBi.NativeSettingsStyler.AuthorPresets")!;
            using var presets = JsonDocument.Parse(stream);
            var published = presets.RootElement.GetProperty("themes").EnumerateArray()
                .Select(theme => (theme.GetProperty("id").GetString(), theme.GetProperty("title").GetString())).ToArray();
            Check(published.SequenceEqual(NativeSettingsStylerThemes.All.Select(theme => ((string?)theme.Id, (string?)theme.Title))));
        });
        test("Settings Styler grants the package groups read access once and keeps other entries", () =>
        {
            string folder = Path.Combine(Path.GetTempPath(), "MayBi-settings-styler-fixture-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                NativeSettingsStylerPayload.GrantPackagedApplicationAccess(folder);
                NativeSettingsStylerPayload.GrantPackagedApplicationAccess(folder);
                var rules = new DirectoryInfo(folder).GetAccessControl(AccessControlSections.Access)
                    .GetAccessRules(true, false, typeof(System.Security.Principal.SecurityIdentifier))
                    .OfType<FileSystemAccessRule>().ToArray();
                foreach (string sid in new[] { "S-1-15-2-1", "S-1-15-2-2" })
                    Check(rules.Count(rule => rule.IdentityReference.Value == sid &&
                        rule.AccessControlType == AccessControlType.Allow &&
                        (rule.FileSystemRights & FileSystemRights.ReadAndExecute) == FileSystemRights.ReadAndExecute &&
                        rule.InheritanceFlags == (InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit)) == 1);
            }
            finally { Directory.Delete(folder, true); }
        });
    }
}
