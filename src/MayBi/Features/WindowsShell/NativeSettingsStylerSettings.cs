using System;

namespace MayBi;

public sealed partial class Settings
{
    public bool SettingsStylerEnabled { get; set; }
    public string SettingsStylerTheme { get; set; } = NativeSettingsStylerThemes.DefaultTitle;

    private void NormalizeNativeSettingsStyler()
    {
        SettingsStylerTheme = NativeSettingsStylerThemes.Normalize(SettingsStylerTheme);
    }
}

// The nine themes built into Windows 11 Settings Styler 1.2.1. The identifier is the value the
// author's mod compares with; the title is the stored and displayed name from author-presets.json.
internal static class NativeSettingsStylerThemes
{
    internal const string DefaultTitle = "Translucent Seamless";

    internal static readonly (string Id, string Title)[] All =
    [
        ("Densy", "Densy"),
        ("ClassicSearchBar", "ClassicSearchBar"),
        ("StoreFrame11", "StoreFrame11"),
        ("Blue", "Blue"),
        ("Translucent_Settings11", "Translucent Settings11"),
        ("WindowGlass", "WindowGlass"),
        ("OLED_variant_ModrinthGreen", "OLED (Modrinth Green)"),
        ("OLED_variant_SystemAscent", "OLED (System Ascent)"),
        ("Translucent_Seamless", DefaultTitle)
    ];

    // Accepts a stored title, or an author identifier from an edited file, and returns a known title.
    internal static string Normalize(string? value)
    {
        string trimmed = value?.Trim() ?? "";
        foreach (var (id, title) in All)
            if (string.Equals(trimmed, title, StringComparison.Ordinal) || string.Equals(trimmed, id, StringComparison.Ordinal))
                return title;
        return DefaultTitle;
    }

    internal static string IdOf(string? value)
    {
        string title = Normalize(value);
        foreach (var (id, known) in All)
            if (known == title) return id;
        return "Translucent_Seamless";
    }
}
