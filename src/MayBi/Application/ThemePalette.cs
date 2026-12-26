using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Windows.Media;

namespace MayBi;

internal enum ThemeSurface { Island, Capsules, Start, Dock, Settings, Menus }

public sealed partial class Settings
{
    public Dictionary<string, string> SurfaceAccents { get; set; } = new(StringComparer.Ordinal);
    public bool ThemeMigrated { get; set; }
}

internal static class ThemePalette
{
    private const string LegacyDefault = "#FFFFFF";
    private static readonly Color DefaultShared = (Color)ColorConverter.ConvertFromString(SettingsTheme.DefaultAccent);
    private static readonly Color LegacyShared = (Color)ColorConverter.ConvertFromString(SettingsTheme.LegacyDefaultAccent);
    // Profiles saved before the peach default keep the old lime; it still reads as the factory accent.
    private static bool IsFactoryShared(Color shared) => shared == DefaultShared || shared == LegacyShared;
    private static readonly ThemeSurface[] LegacySurfaces = [ThemeSurface.Island, ThemeSurface.Capsules, ThemeSurface.Dock];
    private static readonly ConcurrentDictionary<Color, SolidColorBrush> BrushesByColor = new();

    internal static Color Accent(ThemeSurface surface, Settings? settings = null)
    {
        settings ??= App.Current?.Settings;
        if (Own(surface, settings) is { } own) return Parse(own);

        // The old UI had two factory defaults. Keep the white surfaces white
        // until the shared color changes, without persisting any overrides.
        var shared = Shared(settings);
        return IsFactoryShared(shared) && surface is ThemeSurface.Island or ThemeSurface.Capsules or ThemeSurface.Dock
            ? Colors.White : shared;
    }

    internal static SolidColorBrush AccentBrush(ThemeSurface surface, Settings? settings = null) =>
        BrushesByColor.GetOrAdd(Accent(surface, settings), static color =>
        {
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            return brush;
        });

    // The color a part shows right now. While "Colors from music" runs, the
    // live parts of MayBi follow the song; drafts and previews never do.
    internal static Color LiveAccent(ThemeSurface surface, Settings? settings = null) =>
        TrackColorDriver.Brush(surface, settings) is { } live ? live.Color : Accent(surface, settings);

    internal static SolidColorBrush LiveAccentBrush(ThemeSurface surface, Settings? settings = null) =>
        TrackColorDriver.Brush(surface, settings) ?? AccentBrush(surface, settings);

    // Every progress line of the island and its capsules: one soft blue until the person picks an accent
    // for the island or turns on "Colors from music".
    internal static readonly SolidColorBrush ProgressBlue = FrozenBrush(Color.FromRgb(0x7F, 0xC4, 0xFF));
    internal static SolidColorBrush ProgressBrush(Settings settings) =>
        TrackColorDriver.Brush(ThemeSurface.Island, settings) ??
        (UsesDefault(ThemeSurface.Island, settings) ? ProgressBlue : AccentBrush(ThemeSurface.Island, settings));
    private static SolidColorBrush FrozenBrush(Color color) { var brush = new SolidColorBrush(color); brush.Freeze(); return brush; }

    internal static bool FollowsMusic(ThemeSurface surface, Settings? settings = null) =>
        TrackColorDriver.Brush(surface, settings) != null;

    internal static bool Follows(ThemeSurface surface, Settings settings) => Own(surface, settings) is null;

    internal static void SetOwn(ThemeSurface surface, Settings settings, string? hex)
    {
        if (!Enum.IsDefined(surface)) return;
        string name = surface.ToString();
        if (hex is null) settings.SurfaceAccents?.Remove(name);
        else if (IsRgb(hex)) (settings.SurfaceAccents ??= new(StringComparer.Ordinal))[name] = hex.ToUpperInvariant();
    }

    internal static bool UsesDefault(ThemeSurface surface, Settings settings) =>
        Follows(surface, settings) && IsFactoryShared(Shared(settings));

    internal static string Hex(ThemeSurface surface, Settings? settings = null)
    {
        var accent = Accent(surface, settings);
        return $"#{accent.R:X2}{accent.G:X2}{accent.B:X2}";
    }

    internal static void SetLegacyAccent(Settings settings, string hex)
    {
        if (!IsRgb(hex)) return;
        settings.Accent = hex;
        foreach (var surface in LegacySurfaces) SetOwn(surface, settings, hex);
    }

    internal static void Migrate(Settings settings)
    {
        if(!settings.NavigationIconsOffered){if(settings.PanelNavigationStyle=="Dots")settings.PanelNavigationStyle="Icons";settings.NavigationIconsOffered=true;}
        if(!settings.IslandRedesignApplied){settings.TwoStageHover=false;settings.AlbumAccent=false;settings.IslandRedesignApplied=true;}
        if (settings.ThemeMigrated) return;
        settings.SurfaceAccents = NormalizeOverrides(settings.SurfaceAccents);
        foreach (var (name, hex) in LegacyOverrides(settings.Accent, settings.UiAccent))
            settings.SurfaceAccents.TryAdd(name, hex);
        settings.ThemeMigrated = true;
    }

    // Old appearance imports carry the legacy pair without an override map.
    internal static void ImportLegacyAccent(Settings settings, string accent)
    {
        if (!IsRgb(accent)) return;
        var overrides = LegacyOverrides(accent, settings.UiAccent);
        foreach (var surface in LegacySurfaces) SetOwn(surface, settings, overrides.GetValueOrDefault(surface.ToString()));
    }

    internal static Dictionary<string, string> LegacyOverrides(string? accent, string? shared)
    {
        var overrides = new Dictionary<string, string>(StringComparer.Ordinal);
        if (IsRgb(accent) && !accent.Equals(LegacyDefault, StringComparison.OrdinalIgnoreCase) &&
            Parse(accent) != Parse(shared ?? SettingsTheme.DefaultAccent))
            foreach (var surface in LegacySurfaces) overrides.Add(surface.ToString(), accent.ToUpperInvariant());
        return overrides;
    }

    internal static Dictionary<string, string> NormalizeOverrides(Dictionary<string, string>? values)
    {
        var normalized = new Dictionary<string, string>(StringComparer.Ordinal);
        if (values is null) return normalized;
        foreach (var (name, hex) in values)
            if (IsSurfaceName(name) && IsRgb(hex))
                normalized[name] = hex.ToUpperInvariant();
        return normalized;
    }

    internal static bool IsSurfaceName(string name) => name is
        nameof(ThemeSurface.Island) or nameof(ThemeSurface.Capsules) or nameof(ThemeSurface.Start) or
        nameof(ThemeSurface.Dock) or nameof(ThemeSurface.Settings) or nameof(ThemeSurface.Menus);

    internal static bool IsRgb([System.Diagnostics.CodeAnalysis.NotNullWhen(true)] string? hex) =>
        hex is { Length: 7 } && Settings.ValidColor(hex);

    private static string? Own(ThemeSurface surface, Settings? settings)
    {
        string name = surface.ToString();
        return IsSurfaceName(name) && settings?.SurfaceAccents?.GetValueOrDefault(name) is { } hex && IsRgb(hex) ? hex : null;
    }

    internal static Color SharedAccent(Settings settings)=>Shared(settings);

    private static Color Shared(Settings? settings) => Parse(settings?.UiAccent ?? SettingsTheme.DefaultAccent);

    private static Color Parse(string hex)
    {
        // Older UiAccent values may include alpha. Existing interface chrome used the RGB channels.
        if (hex is { Length: 7 or 9 } && hex[0] == '#' &&
            uint.TryParse(hex.AsSpan(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out uint rgb))
            return Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
        return DefaultShared;
    }
}
