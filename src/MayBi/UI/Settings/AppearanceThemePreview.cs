using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace MayBi;

// Shows the shared island material and playback controls over synthetic wallpaper.
// The example never opens an island window or binds to the current media session.
internal sealed class AppearanceThemePreview : Grid
{
    private static readonly Brush darkWallpaperShade = UI.Brush("#B0101825");
    private static readonly Brush mediaSecondaryInk = UI.Brush("#D4D9DF");
    private static readonly Action sampleAction = () => { };
    private readonly Grid desktop = new();
    private readonly Border stage;
    private readonly Border wallpaperShade = new() { Background = darkWallpaperShade };
    // The user's own dock and desktop pet, drawn from the draft, sit on the wallpaper.
    private readonly Border dockLayer = new() { IsHitTestVisible = false };
    private readonly Border petLayer = new()
    {
        IsHitTestVisible = false, Width = 46, Height = 46, Margin = new(16, 0, 0, 14),
        HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom
    };
    private readonly Grid frame = new() { MaxWidth = 510, VerticalAlignment = VerticalAlignment.Center };
    private readonly IslandSurface material = new() { SharedMaterial = true, GlassLift = 1 };
    private readonly Grid content = new() { Margin = new(23, 18, 23, 16) };
    private readonly Grid track;
    private readonly Border cover;
    private readonly TextBlock heading;
    private readonly Grid controls;
    private readonly Button playButton;
    private bool compact;
    private readonly Border deskLayer = new() { IsHitTestVisible = false };

    internal AppearanceThemePreview()
    {
        RowDefinitions.Add(new());
        RowDefinitions.Add(new() { Height = GridLength.Auto });
        stage = SettingsIllustrations.Rounded(desktop, 12);
        stage.BorderThickness = new(1);
        stage.BorderBrush = SettingsTheme.LineSoft;
        AutomationProperties.SetAutomationId(stage, "appearance-theme-wallpaper");
        Children.Add(stage);
        desktop.Children.Add(wallpaperShade);
        desktop.Children.Add(dockLayer);
        desktop.Children.Add(petLayer);
        desktop.Children.Add(frame);
        desktop.Children.Add(deskLayer);
        frame.Margin = new(12);
        frame.IsHitTestVisible = false;
        KeyboardNavigation.SetTabNavigation(frame, KeyboardNavigationMode.None);
        KeyboardNavigation.SetDirectionalNavigation(frame, KeyboardNavigationMode.None);
        frame.Children.Add(material);
        frame.Children.Add(new StackPanel { Children = { content } });
        material.ContourChanged += () => frame.Clip = material.Contour;
        frame.SizeChanged += (_, _) => SizeSample();
        content.SizeChanged += (_, _) => FitContents();
        AutomationProperties.SetAutomationId(frame, "appearance-theme-island");

        cover = new Border
        {
            Width = 64, Height = 64, Margin = new(0, 13, 13, 0), CornerRadius = new(9),
            Background = new ImageBrush(PreviewArtwork.Coast)
            {
                Stretch = Stretch.UniformToFill, Viewbox = new(.30, .42, .44, .58)
            }
        };
        var title = UI.Caption("Quiet road", 20);
        title.FontWeight = FontWeights.SemiBold;
        var artist = UI.Caption("North wind", 12, mediaSecondaryInk);
        artist.Margin = new(0, 3, 0, 0);
        title.TextWrapping = artist.TextWrapping = TextWrapping.NoWrap;
        title.TextTrimming = artist.TextTrimming = TextTrimming.CharacterEllipsis;
        track = IslandMediaPresentation.Track(cover, title, artist);
        track.VerticalAlignment = VerticalAlignment.Center;
        heading = UI.Caption("Now playing", 12, mediaSecondaryInk);
        heading.FontWeight = FontWeights.SemiBold;
        var (previous, play, next) = IslandMediaPresentation.Transport("pause", true, sampleAction, sampleAction, sampleAction);
        playButton = play;
        ThemeInk.SetTone(playButton, Tone.Fixed);
        foreach (var button in new[] { previous, play, next })
        {
            button.Focusable = false;
            button.Margin = new(0);
        }
        var playback = UI.Row(previous, play, next);
        playback.HorizontalAlignment = HorizontalAlignment.Center;
        var elapsed = UI.Text("1:18", 11, mediaSecondaryInk);
        var duration = UI.Text("3:04", 11, mediaSecondaryInk);
        var timeline = new DockPanel { Margin = new(0, 5, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        DockPanel.SetDock(duration, Dock.Right);
        timeline.Children.Add(duration);
        DockPanel.SetDock(elapsed, Dock.Left);
        timeline.Children.Add(elapsed);
        var progress = new ProgressBar
        {
            Maximum = 1, Value = .42, Height = 3, Margin = new(8, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center,
            Foreground = UI.Brush("#F0F0F0"), Background = UI.Brush("#45FFFFFF"), BorderThickness = new(0)
        };
        timeline.Children.Add(progress);
        controls = new Grid { VerticalAlignment = VerticalAlignment.Center, MinWidth = 124 };
        controls.RowDefinitions.Add(new() { Height = GridLength.Auto });
        controls.RowDefinitions.Add(new() { Height = GridLength.Auto });
        controls.Children.Add(playback);
        SetRow(timeline, 1);
        controls.Children.Add(timeline);

        content.RowDefinitions.Add(new() { Height = GridLength.Auto });
        content.RowDefinitions.Add(new() { Height = GridLength.Auto });
        content.RowDefinitions.Add(new() { Height = GridLength.Auto });
        content.ColumnDefinitions.Add(new());
        content.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        content.Children.Add(heading);
        SetRow(track, 1);
        content.Children.Add(track);
        content.Children.Add(controls);
        ArrangeControls(false);

        SizeChanged += (_, _) => ArrangeSampleDetails();

        // Override the Settings window's own tone so an uncommitted light/dark
        // sample can be read in Settings with the opposite applied theme.
        ThemeInk.SetTone(desktop, Tone.Fixed);
        MayFinderAppearance.Preserve(this);
        FitContents();
    }

    // "Dark / Light" on the preview: the picture washed almost white.
    internal bool LightWallpaper { get; set; }
    internal void Refresh(Settings source, bool systemLight, bool darkWallpaper)
    {
        bool comparisonLight = source.MayFinderStyle == "System" ? systemLight : !darkWallpaper;
        var sample = new Settings
        {
            MayFinderStyle = MayFinderAppearance.ResolveStyle(source.MayFinderStyle, systemLight),
            GlassOpacity = source.GlassOpacity, GlassPalette = source.GlassPalette,
            GlassTintColor = source.GlassTintColor, GlassTintStrength = source.GlassTintStrength,
            GlassStyle = source.GlassStyle, GlassStrength = source.GlassStrength,
            Radius = source.Radius, Preset = source.Preset, DockEdge = source.DockEdge,
            ControlFill = source.ControlFill, ControlBorder = source.ControlBorder,
            SelectionFill = source.SelectionFill, UiAccent = source.UiAccent, SurfaceAccents = source.SurfaceAccents
        };
        // This example represents the global MayBi theme. The separate island
        // colors tile uses the draft's custom island colors and opacity.
        IslandProfilePreview.ApplySurface(material, sample, false, sample.DockEdge);
        material.GlassStyle &= sample.MayFinderStyle == "Glass";
        frame.VerticalAlignment = material.Notch ? VerticalAlignment.Top : VerticalAlignment.Center;
        SizeSample();
        var presentation = new IslandProfilePreview(sample, true);
        presentation.Scope(content, false);
        var palette = MayFinderAppearance.For(sample);
        playButton.Background = Accessibility.HighContrast ? SystemColors.HighlightBrush : palette.Ink;
        playButton.Foreground = Accessibility.HighContrast ? SystemColors.HighlightTextBrush : palette.Light ? Brushes.White : Brushes.Black;
        playButton.Content = Icons.Create("pause", 20, playButton.Foreground);
        desktop.Background = Accessibility.HighContrast ? SystemColors.WindowBrush : new ImageBrush(PreviewArtwork.Coast)
        {
            Stretch = Stretch.UniformToFill,
            AlignmentY = AlignmentY.Center
        };
        wallpaperShade.Background = LightWallpaper ? UI.Brush("#96FFFFFF") : darkWallpaperShade;
        wallpaperShade.Visibility = !Accessibility.HighContrast && (LightWallpaper || !comparisonLight) ? Visibility.Visible : Visibility.Collapsed;
        dockLayer.Child = PanelSettingPreviewScene.DockOverlay(source);
        petLayer.Child = new AssistantOrb
        {
            PreviewSettings = source, Character = source.PetCharacter, PreviewMode = true, ReduceMotion = true
        };

        ArrangeSampleDetails();
    }

    // The look and colour rows are judged on a whole desk, not on one card.
    internal void ShowDesk(FrameworkElement desk)
    {
        deskLayer.Child = desk;
        stage.BorderThickness = new(0);
        Tag = PanelSettingPreviewScene.CardBleed;
        frame.Visibility = dockLayer.Visibility = petLayer.Visibility = wallpaperShade.Visibility = Visibility.Collapsed;
    }

    internal bool HasDesk => deskLayer.Child != null;

    internal void FitViewport(double height)
    {
        Height = height > 0 ? height : double.NaN;
    }

    private void SizeSample()
    {
        double width = frame.ActualWidth, height = frame.ActualHeight;
        if (width == 0 || height == 0) return;
        bool nextCompact = width < 300 + 90 * Accessibility.TextScale;
        if (compact != nextCompact) ArrangeControls(nextCompact);
        ArrangeSampleDetails();
        material.BeginUpdate();
        material.SurfaceWidth = width;
        material.SurfaceHeight = height;
        material.Refresh();
        material.EndUpdate();
        FitContents();
    }

    private void FitContents()
    {
        stage.MinHeight = Math.Max(148, content.DesiredSize.Height + frame.Margin.Top + frame.Margin.Bottom + 2);
        MinHeight = stage.MinHeight;
    }

    private void ArrangeSampleDetails()
    {
        bool small=ActualWidth>0&&ActualWidth<300*Accessibility.TextScale;
        // Preserve real text and playback sizes. The cover and repeated heading
        // are optional context when the resizable editor leaves a narrow scene.
        cover.Visibility=heading.Visibility=small?Visibility.Collapsed:Visibility.Visible;
        frame.Margin=small?new Thickness(7,material.Notch?0:8,7,8):new Thickness(12,material.Notch?0:12,12,12);
        content.Margin=small?new Thickness(19,10,19,10):new Thickness(23,18,23,16);
        FitContents();
    }

    private void ArrangeControls(bool narrow)
    {
        compact = narrow;
        SetColumnSpan(track, narrow ? 2 : 1);
        SetRow(controls, narrow ? 2 : 1);
        SetColumn(controls, narrow ? 0 : 1);
        SetColumnSpan(controls, narrow ? 2 : 1);
        controls.Margin = narrow ? new(0, 6, 0, 0) : new(20, 13, 0, 0);
    }

}
