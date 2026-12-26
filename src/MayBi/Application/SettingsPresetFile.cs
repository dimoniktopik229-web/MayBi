using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.Json;

namespace MayBi;

internal static class SettingsPresetFile
{
    internal const string Extension = ".maybi-preset";
    private const string Format = "maybi.preset.v1";
    private const int MaxBytes = 256 * 1024;
    private const int MaxNameLength = 48;

    // Audited subset of CustomizationProfile.CustomizationKeys. String settings are
    // built-in choices or colors. Collections hold built-in page, widget or icon IDs.
    // Keep this explicit so new customization settings cannot be shared by accident.
    private static readonly PropertyInfo[] SharedProperties = Array.ConvertAll(new[]
    {
        nameof(Settings.Preset), nameof(Settings.Width), nameof(Settings.Height), nameof(Settings.Radius),
        nameof(Settings.Top), nameof(Settings.Horizontal), nameof(Settings.DockEdge), nameof(Settings.DockVertical), nameof(Settings.DockInset),
        nameof(Settings.Background), nameof(Settings.Accent), nameof(Settings.UiAccent), nameof(Settings.Opacity),
        nameof(Settings.SurfaceAccents),
        nameof(Settings.CollapsedSameColor), nameof(Settings.CollapsedBackground), nameof(Settings.CollapsedOpacity),
        nameof(Settings.MayFinderStyle), nameof(Settings.IslandStyle), nameof(Settings.SettingsMaterial), nameof(Settings.ContextMenuStyle),
        nameof(Settings.GlassStyle), nameof(Settings.GlassStrength), nameof(Settings.GlassOpacity),
        nameof(Settings.GlassPalette), nameof(Settings.GlassTintColor), nameof(Settings.GlassTintStrength),
        nameof(Settings.MayFinderLeftCapsuleWidth), nameof(Settings.MayFinderLeftCapsuleHeight),
        nameof(Settings.MayFinderRightCapsuleEnabled), nameof(Settings.MayFinderRightCapsuleWidth), nameof(Settings.MayFinderRightCapsuleHeight),
        nameof(Settings.MayFinderMonitoringDirection), nameof(Settings.MayFinderMonitoringJoined),
        nameof(Settings.PanelAutoHeight), nameof(Settings.PanelWidth), nameof(Settings.PanelMaxHeight),
        nameof(Settings.PanelPadding), nameof(Settings.PanelScale), nameof(Settings.SectionGap), nameof(Settings.CompactLayout),
        nameof(Settings.HoverWidth), nameof(Settings.HoverHeight), nameof(Settings.HoverViews), nameof(Settings.HoverFollowsWidgets),
        nameof(Settings.PanelNavigationStyle), nameof(Settings.LaunchStyle), nameof(Settings.FunctionIcons), nameof(Settings.StatusTabEnabled),
        nameof(Settings.AlwaysTucked), nameof(Settings.ForcedHideMode), nameof(Settings.ForcedHideKinds), nameof(Settings.ForcedHideSurfaces), nameof(Settings.ForcedHidePass), nameof(Settings.TuckEdge), nameof(Settings.ClosedClockPosition),
        nameof(Settings.Clock24Hour), nameof(Settings.ClockSeconds), nameof(Settings.ShowDate),
        nameof(Settings.ClosedMediaIcon), nameof(Settings.ClosedMediaContent), nameof(Settings.BoldMediaTitle), nameof(Settings.BoldHeadings),
        nameof(Settings.AlbumAccent), nameof(Settings.AlbumCoverBackdrop), nameof(Settings.CoverAmbient), nameof(Settings.ClosedAmbient),
        nameof(Settings.TrackColorsEnabled), nameof(Settings.TrackColorParts), nameof(Settings.TrackColorStrength), nameof(Settings.TrackColorSource), nameof(Settings.TrackColorStyle), nameof(Settings.TrackColorSpeed), nameof(Settings.TrackColorKeepWhenPaused),
        nameof(Settings.AmbientStrength), nameof(Settings.AmbientSpread), nameof(Settings.AmbientMotion), nameof(Settings.AmbientScope),
        nameof(Settings.AmbientWidgets), nameof(Settings.AmbientColorSource), nameof(Settings.AmbientCustomColor), nameof(Settings.AmbientSecondaryColor),
        nameof(Settings.AmbientPalette), nameof(Settings.AmbientDirection), nameof(Settings.AmbientHeight), nameof(Settings.AmbientBalance),
        nameof(Settings.AmbientSoftness), nameof(Settings.AmbientAudioResponse), nameof(Settings.AmbientSensitivity),
        nameof(Settings.InteractionMotion), nameof(Settings.AnimationMs), nameof(Settings.ReduceMotion),
        nameof(Settings.FollowMonitorAnimation), nameof(Settings.FollowMonitorDuration),
        nameof(Settings.WaveformIdleMotion), nameof(Settings.LyricsAnimation), nameof(Settings.VolumeIndicatorStyle), nameof(Settings.IslandVolumeLook),
        nameof(Settings.DesktopEffect), nameof(Settings.DesktopEffectIntensity), nameof(Settings.DesktopEffectSpeed),
        nameof(Settings.DesktopEffectSize), nameof(Settings.DesktopEffectWind), nameof(Settings.DesktopEffectParticleStyle), nameof(Settings.DesktopEffectSettle),
        nameof(Settings.PetCharacter), nameof(Settings.PetBodyColor), nameof(Settings.PetEditorHat), nameof(Settings.PetEditorMood), nameof(Settings.PetSleepEnabled), nameof(Settings.PetSleepStart), nameof(Settings.PetSleepEnd),
        nameof(Settings.PetEditorReduceMotion), nameof(Settings.PetSparkFollowPointer), nameof(Settings.PetEyesFollowEvents), nameof(Settings.PetScreenCounts), nameof(Settings.PetScreenWeather), nameof(Settings.PetScreenForecast), nameof(Settings.PetScreenWeatherOften), nameof(Settings.PetSparkIdleMotion),
        nameof(Settings.PetSparkAccessories), nameof(Settings.PetSparkAccessoryMode), nameof(Settings.PetSparkAccessory),
        nameof(Settings.PetSparkAccessoryHolidays), nameof(Settings.PetSparkAccessoryWeather), nameof(Settings.PetSparkAccessorySeasons),
        nameof(Settings.PetSparkAccessoryAutoOff),
        nameof(Settings.PowerTimerAppearance), nameof(Settings.StartRecommendedRows),
    }, name => typeof(Settings).GetProperty(name)!);

    // MayDock's look and motion travel in their own "dock" object, so an older MayBi
    // reading a newer file keeps its own dock. Only numbers, switches and built-in
    // choices; never pins, icons, names or the monitor (they are paths and personal).
    private static readonly PropertyInfo[] DockProperties = Array.ConvertAll(new[]
    {
        nameof(Settings.MayDockEdge), nameof(Settings.MayDockMagnify), nameof(Settings.MayDockLabelMode), nameof(Settings.MayDockMaterial),
        nameof(Settings.MayDockIconSize), nameof(Settings.MayDockMagnification), nameof(Settings.MayDockSpacing),
        nameof(Settings.MayDockOpacity), nameof(Settings.MayDockCornerRadius), nameof(Settings.MayDockIdleOpacity),
        nameof(Settings.MayDockIdleMonochrome), nameof(Settings.MayDockIdleRail),
        nameof(Settings.MayDockHoverAnimationMs), nameof(Settings.MayDockHideAnimationMs), nameof(Settings.MayDockIconStyle), nameof(Settings.MayDockIconColor),
        nameof(Settings.MayDockSegmented), nameof(Settings.MayDockSeparatorSize), nameof(Settings.MayDockWaveWidth),
        nameof(Settings.MayDockIndicatorStyle), nameof(Settings.MayDockIndicatorLength), nameof(Settings.MayDockIndicatorThickness),
        nameof(Settings.MayDockIndicatorOpacity), nameof(Settings.MayDockPinnedSizePercent),
        nameof(Settings.MayDockRunningSizePercent), nameof(Settings.MayDockUtilitySizePercent),
    }, name => typeof(Settings).GetProperty(name)!);

    private const int MaxWallpaperNameLength = 80;

    // compact: only what differs from MayBi's defaults, marked so that a reader fills
    // everything else with defaults. That keeps a share link short enough for a QR code
    // and still reproduces the sender's look exactly.
    internal static string Export(string name, Settings settings, bool compact = false)
    {
        var appearance = new Settings();
        var included = new List<PropertyInfo>();
        IMayDockSurfaceSettings dockSource = settings.MayDockIndependentDisplays && settings.MayDockDisplayProfiles.Count > 0
            ? settings.MayDockDisplayProfiles[0] : settings;
        foreach (var property in SharedProperties.Concat(DockProperties))
        {
            object? value = IsDock(property) ? DockValue(dockSource, property) : property.GetValue(settings);
            if (value is double number && !double.IsFinite(number)) continue;

            var json = JsonSerializer.SerializeToElement(value, property.PropertyType);
            if (!TryFilterValue(property, json, out var filtered)) continue;

            // Copy collections before Normalize, which may change their contents.
            property.SetValue(appearance, filtered.Deserialize(property.PropertyType));
            included.Add(property);
        }

        // Validate built-in choices and IDs before serializing any appearance text.
        appearance.Normalize();
        var defaults = compact ? Defaults() : null;
        var values = new Dictionary<string, object?>();
        var dock = new Dictionary<string, object?>();
        foreach (var property in included)
        {
            var value = property.GetValue(appearance);
            if (defaults != null && SameValue(property, value, property.GetValue(defaults))) continue;
            (IsDock(property) ? dock : values).Add(property.Name, value);
        }

        var document = new Dictionary<string, object?> { ["format"] = Format, ["name"] = NormalizeName(name) };
        if (compact) document["base"] = DefaultsBase;
        document["values"] = values;
        if (dock.Count > 0) document["dock"] = dock;
        if (CurrentWallpaper(settings) is { } wallpaper)
            document["wallpaper"] = new Dictionary<string, string> { ["name"] = wallpaper.Name, ["workshop"] = wallpaper.WorkshopId };
        return JsonSerializer.Serialize(document);
    }

    // The wallpaper itself is never copied: only a Steam Workshop item number, which the
    // friend can open or already has. A picture or video from someone's disk stays theirs.
    internal static SharedWallpaper? CurrentWallpaper(Settings settings)
    {
        if (!settings.WallpaperEnabled) return null;
        foreach (var assignment in settings.WallpaperAssignments)
        {
            var entry = settings.WallpaperLibrary.FirstOrDefault(item => item.Id == assignment.EntryId);
            if (entry is { WorkshopId.Length: > 0 } && WallpaperLibraryService.WorkshopId(entry.WorkshopId) == entry.WorkshopId)
                return new SharedWallpaper(CleanLabel(entry.Name, MaxWallpaperNameLength), entry.WorkshopId);
        }
        return null;
    }

    internal static bool TryRead(string text, Settings current, out string name, out string snapshot)
    {
        bool read = TryRead(text, current, out var setup);
        name = setup?.Name ?? "";
        snapshot = setup?.Snapshot ?? "";
        return read;
    }

    internal static bool TryRead(string text, Settings current, [NotNullWhen(true)] out SharedSetup? setup)
    {
        setup = null;
        if (string.IsNullOrEmpty(text) || text.Length > MaxBytes || Encoding.UTF8.GetByteCount(text) > MaxBytes)
            return false;

        var overlay = new Dictionary<PropertyInfo, object?>();
        string fileName;
        bool fromDefaults = false, dockIncluded = false;
        SharedWallpaper? wallpaper = null;
        try
        {
            using var document = JsonDocument.Parse(text);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object ||
                !root.TryGetProperty("format", out var format) || format.ValueKind != JsonValueKind.String || !format.ValueEquals(Format) ||
                !root.TryGetProperty("values", out var values) || values.ValueKind != JsonValueKind.Object)
                return false;

            // A base this MayBi does not understand could mean anything; refuse rather than guess.
            if (root.TryGetProperty("base", out var baseValue))
            {
                if (baseValue.ValueKind != JsonValueKind.String || !baseValue.ValueEquals(DefaultsBase)) return false;
                fromDefaults = true;
            }

            if (!ReadValues(values, SharedProperties, overlay)) return false;
            if (root.TryGetProperty("dock", out var dock))
            {
                if (dock.ValueKind != JsonValueKind.Object) return false;
                int before = overlay.Count;
                if (!ReadValues(dock, DockProperties, overlay)) return false;
                if (!dock.TryGetProperty(nameof(Settings.MayDockLabelMode), out _) &&
                    dock.TryGetProperty("MayDockShowNames", out var names) && names.ValueKind is JsonValueKind.True or JsonValueKind.False)
                    overlay[typeof(Settings).GetProperty(nameof(Settings.MayDockLabelMode))!] = names.GetBoolean() ? "Always" : "Never";
                dockIncluded = overlay.Count > before;
            }
            if (root.TryGetProperty("wallpaper", out var shared))
            {
                if (shared.ValueKind != JsonValueKind.Object) return false;
                wallpaper = ReadWallpaper(shared);
            }

            if (overlay.Count == 0 && !fromDefaults) return false;
            fileName = NormalizeName(root.TryGetProperty("name", out var title) && title.ValueKind == JsonValueKind.String
                ? title.GetString() : null);
        }
        catch (JsonException) { return false; }
        catch (InvalidOperationException) { return false; } // Invalid Unicode escapes in JSON strings.

        if (fromDefaults)
        {
            // Everything the sender left at MayBi's default is the default for the friend too.
            var defaults = Defaults();
            foreach (var property in SharedProperties.Concat(DockProperties))
                if (!overlay.ContainsKey(property)) overlay.Add(property, property.GetValue(defaults));
            dockIncluded = true;
        }

        var candidate = JsonSerializer.Deserialize<Settings>(SettingsPresetPolicy.Capture(current))!;
        foreach (var (property, value) in overlay)
            property.SetValue(candidate, value);
        if (!overlay.Keys.Any(property => property.Name == nameof(Settings.SurfaceAccents)) &&
            overlay.Keys.Any(property => property.Name == nameof(Settings.Accent)))
            ThemePalette.ImportLegacyAccent(candidate, candidate.Accent);
        candidate.ThemeMigrated = true;

        // A friend who keeps a separate dock on each display gets the shared dock on all of them.
        foreach (var profile in candidate.MayDockDisplayProfiles)
            foreach (var (property, value) in overlay)
                if (IsDock(property) && typeof(MayDockDisplayProfile).GetProperty(property.Name) is { CanWrite: true } target)
                    target.SetValue(profile, value);

        // Only a wallpaper already in the friend's own library is put on their screens.
        bool wallpaperFound = false, wallpaperApplied = false;
        if (wallpaper != null && candidate.WallpaperLibrary.FirstOrDefault(entry => entry.WorkshopId == wallpaper.WorkshopId) is { } owned)
        {
            wallpaperFound = true;
            if (candidate.WallpaperAssignments.Count > 0)
            {
                foreach (var assignment in candidate.WallpaperAssignments) assignment.EntryId = owned.Id;
                candidate.WallpaperEnabled = wallpaperApplied = true;
            }
        }

        candidate.Normalize();
        setup = new SharedSetup(fileName, SettingsPresetPolicy.Capture(candidate), dockIncluded, wallpaper, wallpaperFound, wallpaperApplied);
        return true;
    }

    private const string DefaultsBase = "defaults";

    private static Settings Defaults()
    {
        // The v1 "defaults" base predates peach. New links must write peach explicitly.
        var defaults = new Settings { UiAccent = SettingsTheme.LegacyDefaultAccent };
        defaults.Normalize();
        return defaults;
    }

    private static bool IsDock(PropertyInfo property) => Array.IndexOf(DockProperties, property) >= 0;

    private static object? DockValue(IMayDockSurfaceSettings source, PropertyInfo property) =>
        source is Settings settings ? property.GetValue(settings)
            : source.GetType().GetProperty(property.Name) is { } own ? own.GetValue(source) : property.GetValue(source);

    private static bool SameValue(PropertyInfo property, object? left, object? right) =>
        JsonSerializer.Serialize(left, property.PropertyType) == JsonSerializer.Serialize(right, property.PropertyType);

    private static bool ReadValues(JsonElement values, PropertyInfo[] allowed, Dictionary<PropertyInfo, object?> overlay)
    {
        foreach (var property in allowed)
        {
            if (!values.TryGetProperty(property.Name, out var json) || !TryFilterValue(property, json, out var filtered)) continue;

            var value = filtered.Deserialize(property.PropertyType);
            if (value is double number && !double.IsFinite(number)) return false;
            overlay.Add(property, value);
        }
        return true;
    }

    private static SharedWallpaper? ReadWallpaper(JsonElement shared)
    {
        if (!shared.TryGetProperty("workshop", out var workshop) || workshop.ValueKind != JsonValueKind.String) return null;
        string id = workshop.GetString()!;
        // Digits only: never a web address, path or Steam command.
        if (id.Length is 0 or > 20 || WallpaperLibraryService.WorkshopId(id) != id) return null;
        string label = shared.TryGetProperty("name", out var title) && title.ValueKind == JsonValueKind.String ? title.GetString()! : "";
        return new SharedWallpaper(CleanLabel(label, MaxWallpaperNameLength), id);
    }

    // Display text from someone else: no control or formatting characters, limited length.
    private static string CleanLabel(string? text, int limit)
    {
        var clean = new string((text ?? "").Where(c => !char.IsControl(c) && char.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.Format).ToArray()).Trim();
        if (clean.Length <= limit) return clean;
        int length = char.IsHighSurrogate(clean[limit - 1]) ? limit - 1 : limit;
        return clean[..length].TrimEnd();
    }

    private static string NormalizeName(string? name)
    {
        name = name?.Trim();
        if (string.IsNullOrEmpty(name)) return "Preset";
        if (name.Length <= MaxNameLength) return name;

        int length = char.IsHighSurrogate(name[MaxNameLength - 1]) ? MaxNameLength - 1 : MaxNameLength;
        return name[..length].TrimEnd();
    }

    private static bool TryFilterValue(PropertyInfo property, JsonElement value, out JsonElement filtered)
    {
        filtered = value;
        if (property.Name == nameof(Settings.SurfaceAccents))
        {
            if (value.ValueKind != JsonValueKind.Object) return false;
            var colors = new Dictionary<string, string>(StringComparer.Ordinal);
            bool hasEntries = false;
            foreach (var entry in value.EnumerateObject())
            {
                hasEntries = true;
                if (ThemePalette.IsSurfaceName(entry.Name) && entry.Value.ValueKind == JsonValueKind.String &&
                    entry.Value.GetString() is { } hex && ThemePalette.IsRgb(hex))
                    colors[entry.Name] = hex.ToUpperInvariant();
            }
            filtered = JsonSerializer.SerializeToElement(colors);
            return !hasEntries || colors.Count > 0;
        }
        if (!ContainsPathOrUrl(value)) return true;

        // Preserve safe entries in an ID list or icon map. If every entry was
        // removed, skip the setting so import retains the recipient's choice.
        if (value.ValueKind == JsonValueKind.Array)
        {
            var items = value.EnumerateArray().Where(item => !ContainsPathOrUrl(item)).ToArray();
            if (items.Length == 0) return false;
            filtered = JsonSerializer.SerializeToElement(items);
            return true;
        }
        if (value.ValueKind == JsonValueKind.Object)
        {
            var items = new Dictionary<string, JsonElement>();
            foreach (var item in value.EnumerateObject())
                if (!LooksLikePathOrUrl(item.Name) && !ContainsPathOrUrl(item.Value))
                    items[item.Name] = item.Value;
            if (items.Count == 0) return false;
            filtered = JsonSerializer.SerializeToElement(items);
            return true;
        }
        return false;
    }

    private static bool ContainsPathOrUrl(JsonElement value)
    {
        switch (value.ValueKind)
        {
            case JsonValueKind.String:
                return LooksLikePathOrUrl(value.GetString()!);
            case JsonValueKind.Array:
                foreach (var item in value.EnumerateArray())
                    if (ContainsPathOrUrl(item)) return true;
                break;
            case JsonValueKind.Object:
                foreach (var property in value.EnumerateObject())
                    if (LooksLikePathOrUrl(property.Name) || ContainsPathOrUrl(property.Value)) return true;
                break;
        }
        return false;
    }

    // The permitted appearance labels and IDs have no separators, URI schemes,
    // or dots. Dots also cover bare hostnames and filenames without a directory.
    private static bool LooksLikePathOrUrl(string text) => text.AsSpan().IndexOfAny("/\\:.".AsSpan()) >= 0;
}

internal sealed record SharedWallpaper(string Name, string WorkshopId);

// What a shared preset holds, for the preview shown before anything is applied.
internal sealed record SharedSetup(string Name, string Snapshot, bool Dock, SharedWallpaper? Wallpaper, bool WallpaperFound, bool WallpaperApplied);
