using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;

namespace MayBi;

// Colours of the media library and the timeline, from the approved mockup mk63-media: they take the chosen theme and
// accent and repaint while they are open. The picture and video area, clips and the photo viewer stay dark in every theme.
// The brushes are live: a control keeps its brush, only the colour in it changes, so nothing has to be built again.
internal static class MediaPalette
{
    internal static readonly SolidColorBrush Back = new(), Surface = new(), Chip = new(), Edge = new(), Track = new(),
        Ink = new(), Muted = new(), Error = new(),
        // The accent as a fill with what is written on it, as a thin line or icon on the window, and on the dark picture area.
        Accent = new(), AccentInk = new(), AccentLine = new(), AccentOnDark = new();
    // The picture area and what lies on pictures and clips.
    internal static readonly Brush Stage = UI.Brush("#161615"), Frame = UI.Brush("#0F0F0E"), StageTile = UI.Brush("#31302E"),
        StageEdge = UI.Brush("#3D3C39"), OnPicture = UI.Brush("#F6F3EE"), StageMuted = UI.Brush("#D4D1CC");
    private static readonly (SolidColorBrush Brush, string Dark, string Light)[] Neutral =
    [
        (Back, "#20201F", "#F5F3F0"), (Surface, "#272725", "#FFFFFF"), (Chip, "#31302E", "#EBE8E4"), (Edge, "#3D3C39", "#D9D5CF"),
        (Track, "#4A4945", "#CDC9C3"), (Ink, "#F6F3EE", "#1F1D1B"), (Muted, "#BCB9B2", "#66615A"), (Error, "#FFBDB5", "#B3261E")
    ];
    private static Settings? standalone;
    private static bool listening;
    private static readonly List<WeakReference<FrameworkElement>> scopes = [];
    // Colours that something sealed and that could not change any more. Only the checks ask.
    internal static string Sealed => string.Join(", ", Neutral.Where(entry => entry.Brush.IsFrozen).Select(entry => entry.Dark)) +
        string.Concat(new[] { Accent, AccentInk, AccentLine, AccentOnDark }.Where(brush => brush.IsFrozen).Select(brush => " accent " + brush.Color));
    // After the colours changed; for menus, which take their colours when they are built.
    internal static event Action? Changed;
    internal static bool Light { get; private set; }
    // The media library runs as a process of its own, without App. There it keeps its own copy of the settings.
    internal static Settings Settings => App.Current?.Settings ?? standalone ?? new Settings();

    internal static void Use(Settings settings)
    {
        standalone = settings;
        Refresh();
    }

    internal static void Refresh()
    {
        var settings = Settings;
        bool contrast = Accessibility.HighContrast;
        Light = !contrast && MayFinderAppearance.ResolveStyle(settings.MayFinderStyle, ThemeInk.ReadSystemLight()) == "Light";
        bool changed = false;
        void Set(SolidColorBrush brush, Color color)
        {
            if (brush.Color == color) return;
            brush.Color = color;
            changed = true;
        }
        if (contrast)
        {
            foreach (var brush in new[] { Back, Surface, Track }) Set(brush, SystemColors.WindowColor);
            Set(Chip, SystemColors.ControlColor);
            foreach (var brush in new[] { Edge, Ink, Muted, Error }) Set(brush, SystemColors.WindowTextColor);
            foreach (var brush in new[] { Accent, AccentLine, AccentOnDark }) Set(brush, SystemColors.HighlightColor);
            Set(AccentInk, SystemColors.HighlightTextColor);
        }
        else
        {
            foreach (var (brush, dark, light) in Neutral) Set(brush, UI.Brush(Light ? light : dark).Color);
            var accent = ThemePalette.Accent(ThemeSurface.Settings, settings);
            Set(AccentOnDark, accent);
            // As everywhere in MayBi: a pale accent can't be seen on a light surface and becomes ink there.
            var fill = Light && Shine(accent) > .7 ? Ink.Color : accent;
            Set(Accent, fill);
            Set(AccentInk, MarkOn(fill));
            Set(AccentLine, Light ? LineOnLight(fill) : fill);
        }
        if (!changed) return;
        for (int i = scopes.Count - 1; i >= 0; i--)
            if (scopes[i].TryGetTarget(out var scope)) Tokens(scope.Resources); else scopes.RemoveAt(i);
        Changed?.Invoke();
    }

    private static double Shine(Color c) => (.2126 * c.R + .7152 * c.G + .0722 * c.B) / 255;
    // What is written on the accent: its own very dark shade, or white.
    internal static Color MarkOn(Color fill) => Shine(fill) > .55
        ? Color.FromRgb((byte)(fill.R * .17), (byte)(fill.G * .165), (byte)(fill.B * .15)) : Colors.White;
    // The same hue, dark enough for a thin line on a white surface.
    internal static Color LineOnLight(Color accent)
    {
        var (h, s, l) = ThemeInk.ToHsl(accent);
        if (ThemeInk.Contrast(accent, Colors.White) >= 3.8) return accent;
        s = Math.Min(s, .555);
        var line = accent;
        while (l > 0 && ThemeInk.Contrast(line = ThemeInk.FromHsl(h, s, l, 255), Colors.White) < 3.8) l -= .01;
        return line;
    }

    // Template colours of the window: fields, sliders, switches, lists and their popups.
    internal static void Follow(Window window)
    {
        Listen();
        Refresh();
        Paint(window);
    }
    // Also for the editor inside the player, whose own window stays dark.
    internal static void Paint(FrameworkElement scope)
    {
        if (Accessibility.HighContrast) return;
        // The brushes are repainted here, so the general remapping of dark brushes has nothing to do.
        ThemeInk.SetTone(scope, Tone.Fixed);
        Tokens(scope.Resources);
        scopes.Add(new(scope));
    }
    // WPF may seal a brush that it takes from resources, so these are fixed copies, put in again after a change.
    private static void Tokens(ResourceDictionary colors)
    {
        void Put(SolidColorBrush brush, params string[] keys)
        {
            var copy = UI.Brush(Hex(brush));
            foreach (string key in keys) if (!ReferenceEquals(colors[key], copy)) colors[key] = copy;
        }
        Put(Ink, "Accent", "CheckedFill", "CheckLabel", "ProgressFill", "ControlText", "SelectionText", "PopupText", "PopupSelectionText",
            "ChipCheckedFill", "SettingsChoiceText", "SettingsChoiceActiveText", "SettingsChoiceMark");
        Put(Surface, "AccentText", "CheckedText", "ChipCheckedText", "PopupFill", "SettingsChoiceSurface", "SettingsChoiceMarkInk", "SwitchKnob");
        Put(Chip, "SelectionFill", "PopupSelectionFill", "SettingsChoiceSelected", "SettingsChoiceHover");
        Put(Edge, "ControlBorder", "PopupBorder", "SettingsChoiceBorder");
        Put(Track, "TrackFill", "ProgressTrack");
        Put(Muted, "ChipText", "SettingsChoiceOutline");
        Put(Back, "ControlFill");
    }

    // A menu is painted when it opens, by the same material as the other menus.
    internal static void Dress(ContextMenu menu)
    {
        var palette = new ContextMenuMaterial.Palette(Hex(Surface), Hex(Chip), Light ? "Light" : "Dark");
        ContextMenuMaterial.UsePalette(menu, palette);
        Submenus(menu.Items);
        void Submenus(ItemCollection items)
        {
            foreach (object item in items)
                if (item is MenuItem entry) { ContextMenuMaterial.UsePalette(entry, palette); Submenus(entry.Items); }
        }
    }
    private static string Hex(SolidColorBrush brush) => $"#{brush.Color.R:X2}{brush.Color.G:X2}{brush.Color.B:X2}";

    private static void Listen()
    {
        if (listening) return;
        listening = true;
        var dispatcher = Dispatcher.CurrentDispatcher;
        ThemeInk.Changed += Refresh;
        SystemEvents.UserPreferenceChanged += (_, e) =>
        {
            if (e.Category is UserPreferenceCategory.General or UserPreferenceCategory.Color or UserPreferenceCategory.VisualStyle) dispatcher.BeginInvoke(Refresh);
        };
    }

    // Follows the settings file of the running MayBi. "read" gives null while the file is only half written.
    internal static IDisposable Watch(string file, Func<Settings?> read, Action<Settings> apply)
    {
        var dispatcher = Dispatcher.CurrentDispatcher;
        int attempts = 0;
        var settle = new DispatcherTimer(DispatcherPriority.Background, dispatcher) { Interval = TimeSpan.FromMilliseconds(200) };
        settle.Tick += (_, _) =>
        {
            settle.Stop();
            if (read() is { } settings) apply(settings);
            else if (++attempts < 5) settle.Start();
        };
        void Saved() => dispatcher.BeginInvoke(() => { attempts = 0; settle.Stop(); settle.Start(); });
        var watcher = new FileSystemWatcher(Path.GetDirectoryName(file)!, Path.GetFileName(file)) { NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size };
        // MayBi replaces the file as a whole, which arrives as a rename.
        watcher.Changed += (_, _) => Saved();
        watcher.Created += (_, _) => Saved();
        watcher.Renamed += (_, _) => Saved();
        watcher.EnableRaisingEvents = true;
        return watcher;
    }
}
