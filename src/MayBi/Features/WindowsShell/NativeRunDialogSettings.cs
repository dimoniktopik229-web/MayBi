using System;
using System.Globalization;

namespace MayBi;

public sealed partial class Settings
{
    public bool NativeRunDialogEnabled { get; set; }
    // Which window Win + R opens while the new Run is on: the restyled Windows one, or MayBi's own ("MayBi").
    public string RunDialogKind { get; set; } = "Windows";
    public string NativeRunDialogLayout { get; set; } = "classic";
    public string NativeRunDialogTheme { get; set; } = "windows_blur";
    public string NativeRunDialogWidth { get; set; } = "default";
    public string NativeRunDialogCustomBackground { get; set; } = "";
    public int NativeRunDialogCustomCornerRadius { get; set; } = -1;

    private void NormalizeNativeRunDialog()
    {
        var appearance = NativeRunDialogAppearance.From(this);
        if (RunDialogKind != "MayBi") RunDialogKind = "Windows";
        NativeRunDialogLayout = appearance.Layout;
        NativeRunDialogTheme = appearance.Theme;
        NativeRunDialogWidth = appearance.Width;
        NativeRunDialogCustomBackground = appearance.CustomBackground;
        NativeRunDialogCustomCornerRadius = appearance.CustomCornerRadius;
    }
}

internal readonly record struct NativeRunDialogAppearance(string Layout, string Theme, string Width,
    string CustomBackground, int CustomCornerRadius)
{
    internal static NativeRunDialogAppearance From(Settings settings)
    {
        string layout = settings.NativeRunDialogLayout is "pill" or "fluent" ? settings.NativeRunDialogLayout : "classic";
        string theme = settings.NativeRunDialogTheme is "liquid_glass" or "mica_alt" or "fluent_solid" or "classic_win11" or
            "midnight_oled" or "nord_frost" or "catppuccin_mocha" or "dracula_velvet" or "rose_pine" or "emerald_slate" or
            "warm_paper" or "custom" ? settings.NativeRunDialogTheme : "windows_blur";
        string width = settings.NativeRunDialogWidth is "narrow" or "wide" ? settings.NativeRunDialogWidth : "default";
        string background = settings.NativeRunDialogCustomBackground?.Trim() ?? "";
        if (background.Length == 7 && background[0] == '#' &&
            uint.TryParse(background.AsSpan(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out uint value))
            background = "#" + value.ToString("X6", CultureInfo.InvariantCulture);
        else
            background = "";
        return new(layout, theme, width, background, Math.Clamp(settings.NativeRunDialogCustomCornerRadius, -1, 28));
    }
}
