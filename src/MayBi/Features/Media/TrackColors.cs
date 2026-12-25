using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace MayBi;

// Repaints the chosen parts of MayBi in the colors of the playing song and
// fades them back to the person's own accent when the music stops.
// Each tinted part shares one animated brush, so a change of song is a single
// smooth color animation instead of a rebuild of the interface.
internal sealed class TrackColorDriver
{
    private static readonly ThemeSurface[] Surfaces = [ThemeSurface.Island, ThemeSurface.Capsules, ThemeSurface.Start, ThemeSurface.Dock, ThemeSurface.Menus];
    // A short gap between songs or a quick pause should not flash the old colors.
    private static readonly TimeSpan PauseGrace = TimeSpan.FromSeconds(1.6);

    internal static TrackColorDriver? Current { get; private set; }
    internal static event Action? EngagementChanged;
    // The island's accent goes to another colour; the brush itself is still on its way there.
    internal static event Action? AccentChanged;

    private readonly App app;
    private readonly Dictionary<ThemeSurface, SolidColorBrush> brushes = new();
    private readonly Dictionary<ThemeSurface, (Color Target, bool Release)> requests = new();
    private readonly Dictionary<ThemeSurface, int> versions = new();
    private readonly DispatcherTimer pauseCheck;
    private DateTime lastPlaying = DateTime.MinValue;
    private Color? wallpaperColor;
    private bool refreshing;

    internal Color? SongColor { get; private set; }

    internal TrackColorDriver(App app)
    {
        this.app = app;
        pauseCheck = new DispatcherTimer(DispatcherPriority.Background) { Interval = PauseGrace };
        pauseCheck.Tick += (_, _) => { pauseCheck.Stop(); Refresh(); };
        app.Updated += Updated;
        app.SettingsChanged += Refresh;
        Current = this;
        Refresh();
    }

    private void Updated()
    {
        if ((app.CurrentUpdate & (RuntimeChange.Media | RuntimeChange.Settings)) != 0) Refresh();
    }

    // The live brush of one part while it follows the song, or null when the part uses its own accent.
    internal static SolidColorBrush? Brush(ThemeSurface surface, Settings? settings)
    {
        var driver = Current;
        if (driver == null || settings != null && !ReferenceEquals(settings, driver.app.Settings)) return null;
        return driver.brushes.TryGetValue(surface, out var brush) && brush.CheckAccess() ? brush : null;
    }

    // Where the accent is going, for what has to choose its own colour by it.
    internal static Color TargetAccent(ThemeSurface surface, Settings? settings) =>
        Current is { } driver && driver.requests.TryGetValue(surface, out var next) ? next.Target : ThemePalette.Accent(surface, settings);

    internal void Refresh()
    {
        if (refreshing) return;
        refreshing = true;
        try { Apply(); }
        catch (Exception ex) { app.Store.Log(ex); }
        finally { refreshing = false; }
    }

    private void Apply()
    {
        var s = app.Settings;
        bool enabled = s.TrackColorsEnabled && !Accessibility.HighContrast;
        var media = app.Media;
        bool playing = media is { Available: true, Playing: true } && media.Artwork != null;
        var now = DateTime.UtcNow;
        if (playing) { lastPlaying = now; pauseCheck.Stop(); }
        bool recent = now - lastPlaying < PauseGrace;
        bool paused = media is { Available: true } && media.Artwork != null && !playing;
        bool wanted = enabled && (playing || paused && (s.TrackColorKeepWhenPaused || recent));
        if (enabled && paused && !s.TrackColorKeepWhenPaused && recent && !pauseCheck.IsEnabled) pauseCheck.Start();

        SongColor = wanted ? TrackColorPolicy.SongColor(s, app.AmbientAudio.CoverColors) : null;
        int duration = Motion.Enabled ? TrackColorPolicy.DurationMs(s.TrackColorSpeed) : 0;
        bool engagement = false;
        foreach (var surface in Surfaces)
        {
            var part = TrackColorPolicy.Part(surface)!;
            var accent = ThemePalette.Accent(surface, s);
            if (SongColor is { } song && TrackColorPolicy.Includes(s, part))
            {
                var target = TrackColorPolicy.Blend(accent, song, s.TrackColorStrength);
                if (!brushes.TryGetValue(surface, out var brush))
                {
                    brush = new SolidColorBrush(accent);
                    brushes[surface] = brush;
                    engagement = true;
                }
                Animate(surface, brush, target, duration, release: false);
            }
            else if (brushes.TryGetValue(surface, out var brush))
            {
                Animate(surface, brush, accent, duration, release: true);
            }
        }
        if (engagement) Publish();
        UpdateWallpaper(enabled && TrackColorPolicy.Includes(s, "Wallpaper") ? SongColor : null);
    }

    private void Animate(ThemeSurface surface, SolidColorBrush brush, Color target, int duration, bool release)
    {
        if (requests.TryGetValue(surface, out var last) && last == (target, release)) return;
        requests[surface] = (target, release);
        if (surface == ThemeSurface.Island) AccentChanged?.Invoke();
        int version = versions[surface] = versions.GetValueOrDefault(surface) + 1;
        if (duration <= 0 || brush.Color == target)
        {
            brush.BeginAnimation(SolidColorBrush.ColorProperty, null);
            brush.Color = target;
            if (release) Release(surface, version);
            return;
        }
        var animation = new ColorAnimation(target, TimeSpan.FromMilliseconds(duration))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut },
            FillBehavior = FillBehavior.HoldEnd
        };
        animation.Completed += (_, _) =>
        {
            if (versions.GetValueOrDefault(surface) != version) return;
            brush.BeginAnimation(SolidColorBrush.ColorProperty, null);
            brush.Color = target;
            if (release) Release(surface, version);
        };
        brush.BeginAnimation(SolidColorBrush.ColorProperty, animation, HandoffBehavior.SnapshotAndReplace);
    }

    private void Release(ThemeSurface surface, int version)
    {
        if (versions.GetValueOrDefault(surface) != version || !brushes.Remove(surface)) return;
        requests.Remove(surface);
        Publish();
    }

    // Shared resources point at the live brush while it runs, and back at the
    // person's own accent once the part is released.
    private void Publish()
    {
        if (Application.Current != null && !Accessibility.HighContrast)
        {
            var resources = Application.Current.Resources;
            resources["Accent"] = ThemePalette.LiveAccentBrush(ThemeSurface.Island, app.Settings);
            resources["MenuAccent"] = ThemePalette.LiveAccentBrush(ThemeSurface.Menus, app.Settings);
        }
        EngagementChanged?.Invoke();
        AccentChanged?.Invoke();
    }

    private void UpdateWallpaper(Color? color)
    {
        if (wallpaperColor == color) return;
        wallpaperColor = color;
        app.Wallpapers?.SetTrackScheme(color);
    }

    internal void Dispose()
    {
        app.Updated -= Updated;
        app.SettingsChanged -= Refresh;
        pauseCheck.Stop();
        foreach (var brush in brushes.Values) brush.BeginAnimation(SolidColorBrush.ColorProperty, null);
        brushes.Clear();
        if (ReferenceEquals(Current, this)) Current = null;
    }
}
