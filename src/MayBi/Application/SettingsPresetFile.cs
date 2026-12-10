using System;
using System.Collections.Generic;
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
        nameof(Settings.MayFinderStyle), nameof(Settings.SettingsMaterial), nameof(Settings.ContextMenuStyle),
        nameof(Settings.GlassStyle), nameof(Settings.GlassStrength), nameof(Settings.GlassOpacity),
        nameof(Settings.GlassPalette), nameof(Settings.GlassTintColor), nameof(Settings.GlassTintStrength),
        nameof(Settings.MayFinderLeftCapsuleWidth), nameof(Settings.MayFinderLeftCapsuleHeight),
        nameof(Settings.MayFinderRightCapsuleEnabled), nameof(Settings.MayFinderRightCapsuleWidth), nameof(Settings.MayFinderRightCapsuleHeight),
        nameof(Settings.MayFinderMonitoringDirection), nameof(Settings.MayFinderMonitoringJoined),
        nameof(Settings.PanelAutoHeight), nameof(Settings.PanelWidth), nameof(Settings.PanelMaxHeight),
        nameof(Settings.PanelPadding), nameof(Settings.PanelScale), nameof(Settings.SectionGap), nameof(Settings.CompactLayout),
        nameof(Settings.HoverWidth), nameof(Settings.HoverHeight), nameof(Settings.HoverViews), nameof(Settings.HoverFollowsWidgets),
        nameof(Settings.PanelNavigationStyle), nameof(Settings.LaunchStyle), nameof(Settings.FunctionIcons), nameof(Settings.StatusTabEnabled),
        nameof(Settings.AlwaysTucked), nameof(Settings.TuckEdge), nameof(Settings.ClosedClockPosition),
        nameof(Settings.Clock24Hour), nameof(Settings.ClockSeconds), nameof(Settings.ShowDate),
        nameof(Settings.ClosedMediaIcon), nameof(Settings.ClosedMediaContent), nameof(Settings.BoldMediaTitle), nameof(Settings.BoldHeadings),
        nameof(Settings.AlbumAccent), nameof(Settings.CoverAmbient), nameof(Settings.ClosedAmbient),
        nameof(Settings.AmbientStrength), nameof(Settings.AmbientSpread), nameof(Settings.AmbientMotion), nameof(Settings.AmbientScope),
        nameof(Settings.AmbientWidgets), nameof(Settings.AmbientColorSource), nameof(Settings.AmbientCustomColor), nameof(Settings.AmbientSecondaryColor),
        nameof(Settings.AmbientPalette), nameof(Settings.AmbientDirection), nameof(Settings.AmbientHeight), nameof(Settings.AmbientBalance),
        nameof(Settings.AmbientSoftness), nameof(Settings.AmbientAudioResponse), nameof(Settings.AmbientSensitivity),
        nameof(Settings.InteractionMotion), nameof(Settings.AnimationMs), nameof(Settings.ReduceMotion),
        nameof(Settings.FollowMonitorAnimation), nameof(Settings.FollowMonitorDuration),
        nameof(Settings.WaveformIdleMotion), nameof(Settings.LyricsAnimation), nameof(Settings.VolumeIndicatorStyle),
        nameof(Settings.DesktopEffect), nameof(Settings.DesktopEffectIntensity), nameof(Settings.DesktopEffectSpeed),
        nameof(Settings.DesktopEffectSize), nameof(Settings.DesktopEffectWind),
        nameof(Settings.PetCharacter), nameof(Settings.PetBodyColor), nameof(Settings.PetEditorHat), nameof(Settings.PetEditorMood),
        nameof(Settings.PetEditorReduceMotion), nameof(Settings.PetSparkFollowPointer), nameof(Settings.PetSparkIdleMotion),
        nameof(Settings.PowerTimerAppearance), nameof(Settings.StartRecommendedRows),
    }, name => typeof(Settings).GetProperty(name)!);

    internal static string Export(string name, Settings settings)
    {
        var appearance = new Settings();
        var included = new List<PropertyInfo>();
        foreach (var property in SharedProperties)
        {
            var value = property.GetValue(settings);
            if (value is double number && !double.IsFinite(number)) continue;

            var json = JsonSerializer.SerializeToElement(value, property.PropertyType);
            if (!TryFilterValue(property, json, out var filtered)) continue;

            // Copy collections before Normalize, which may change their contents.
            property.SetValue(appearance, filtered.Deserialize(property.PropertyType));
            included.Add(property);
        }

        // Validate built-in choices and IDs before serializing any appearance text.
        appearance.Normalize();
        var values = new Dictionary<string, object?>();
        foreach (var property in included)
            values.Add(property.Name, property.GetValue(appearance));

        return JsonSerializer.Serialize(new { format = Format, name = NormalizeName(name), values });
    }

    internal static bool TryRead(string text, Settings current, out string name, out string snapshot)
    {
        name = snapshot = "";
        if (string.IsNullOrEmpty(text) || text.Length > MaxBytes || Encoding.UTF8.GetByteCount(text) > MaxBytes)
            return false;

        var overlay = new Dictionary<PropertyInfo, object?>();
        string fileName;
        try
        {
            using var document = JsonDocument.Parse(text);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object ||
                !root.TryGetProperty("format", out var format) || format.ValueKind != JsonValueKind.String || !format.ValueEquals(Format) ||
                !root.TryGetProperty("values", out var values) || values.ValueKind != JsonValueKind.Object)
                return false;

            foreach (var property in SharedProperties)
            {
                if (!values.TryGetProperty(property.Name, out var json) || !TryFilterValue(property, json, out var filtered)) continue;

                var value = filtered.Deserialize(property.PropertyType);
                if (value is double number && !double.IsFinite(number)) return false;
                overlay.Add(property, value);
            }

            if (overlay.Count == 0) return false;
            fileName = NormalizeName(root.TryGetProperty("name", out var title) && title.ValueKind == JsonValueKind.String
                ? title.GetString() : null);
        }
        catch (JsonException) { return false; }
        catch (InvalidOperationException) { return false; } // Invalid Unicode escapes in JSON strings.

        var candidate = JsonSerializer.Deserialize<Settings>(SettingsPresetPolicy.Capture(current))!;
        foreach (var (property, value) in overlay)
            property.SetValue(candidate, value);
        if (!overlay.Keys.Any(property => property.Name == nameof(Settings.SurfaceAccents)) &&
            overlay.Keys.Any(property => property.Name == nameof(Settings.Accent)))
            ThemePalette.ImportLegacyAccent(candidate, candidate.Accent);
        candidate.ThemeMigrated = true;

        candidate.Normalize();
        snapshot = SettingsPresetPolicy.Capture(candidate);
        name = fileName;
        return true;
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
