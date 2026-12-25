using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace MayBi;

internal sealed partial class MediaWorkspaceWindow
{
    private readonly DispatcherTimer playbackClock = new() { Interval = TimeSpan.FromMilliseconds(200) };
    private readonly ContextMenu playbackOptions = new();
    private readonly TextBlock playerTitle = Label("", 13, Ink, true);
    private readonly TextBlock playerType = Label("", 10, Muted);
    private readonly TextBlock elapsed = Label("0:00", 11, Muted);
    private readonly TextBlock duration = Label("0:00", 11, Muted);
    private readonly Slider progress = new() { Minimum = 0, Maximum = 1, IsEnabled = false, IsMoveToPointEnabled = true };
    private readonly Slider volume = new() { Minimum = 0, Maximum = 1, Value = .65, Width = 85, IsMoveToPointEnabled = true };
    private Button playButton = null!;
    private Button repeatButton = null!;
    private Button shuffleButton = null!;
    private Button muteButton = null!;
    private MediaElement? media;
    private string? playingPath;
    private string[] sequence = Array.Empty<string>();
    private string[] playbackOrder = Array.Empty<string>();
    private bool playing;
    private bool opened;
    private bool muted;
    private bool shuffle;
    private bool seeking;
    private bool updatingPosition;
    private int repeatMode;
    private double rate = 1;
    private WindowState libraryState;

    private Border BuildPlayback()
    {
        var controls = new DockPanel { LastChildFill = true };
        var track = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
        elapsed.Width = 42;
        duration.MinWidth = 48;
        duration.TextAlignment = TextAlignment.Right;
        progress.Margin = new Thickness(4, 0, 4, 0);
        DockPanel.SetDock(elapsed, Dock.Left);
        DockPanel.SetDock(duration, Dock.Right);
        track.Children.Add(elapsed);
        track.Children.Add(duration);
        track.Children.Add(progress);
        DockPanel.SetDock(track, Dock.Top);
        controls.Children.Add(track);
        UI.LocalizedName(progress, "Playback position");
        UI.LocalizedName(volume, "Playback volume");
        progress.AddHandler(Thumb.DragStartedEvent, new DragStartedEventHandler((_, _) => seeking = true));
        progress.AddHandler(Thumb.DragCompletedEvent, new DragCompletedEventHandler((_, e) =>
        {
            seeking = false;
            if (!e.Canceled) Seek(progress.Value);
            else RefreshPosition();
        }));
        progress.ValueChanged += (_, _) => { if (!seeking && !updatingPosition) Seek(progress.Value); };
        volume.ValueChanged += (_, _) => { if (media != null) media.Volume = volume.Value; };
        playbackClock.Tick += (_, _) => RefreshPosition();

        var layout = new Grid();
        layout.ColumnDefinitions.Add(new() { Width = new GridLength(1, GridUnitType.Star) });
        layout.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        layout.ColumnDefinitions.Add(new() { Width = new GridLength(1, GridUnitType.Star) });
        var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
        info.Children.Add(playerTitle);
        info.Children.Add(playerType);
        layout.Children.Add(info);
        var transport = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        shuffleButton = Command("Shuffle", null, ToggleShuffle, iconOnly: true);
        shuffleButton.Content = "⤨";
        transport.Children.Add(shuffleButton);
        transport.Children.Add(Command("Previous track", "previous", PreviousMedia, iconOnly: true));
        playButton = Command("Play", "play", TogglePlayback, primary: true, iconOnly: true);
        playButton.Width = 48;
        playButton.Height = 38;
        transport.Children.Add(playButton);
        transport.Children.Add(Command("Next track", "next", () => Advance(manual: true), iconOnly: true));
        repeatButton = Command("Repeat is off", null, ToggleRepeat, iconOnly: true);
        repeatButton.Content = "↻";
        transport.Children.Add(repeatButton);
        Grid.SetColumn(transport, 1);
        layout.Children.Add(transport);
        var secondary = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
        muteButton = Command("Mute", "volume", ToggleMute, iconOnly: true);
        secondary.Children.Add(muteButton);
        volume.Margin = new Thickness(2, 0, 8, 0);
        secondary.Children.Add(volume);
        secondary.Children.Add(Command("Fullscreen playback", "fit-frame", ToggleTheater, iconOnly: true));
        secondary.Children.Add(Command("Open in mini player", "pip", OpenMiniPlayer, iconOnly: true));
        var more = Command("Playback options", null, () => { }, iconOnly: true);
        more.Content = "···";
        var options = playbackOptions;
        var speeds = new MenuItem { Header = Localization.Text("Playback speed") };
        foreach (double option in new[] { .5, .75, 1, 1.25, 1.5, 2 })
        {
            var item = new MenuItem { Header = option.ToString("0.##", Localization.DisplayCulture) + "×" };
            item.Click += (_, _) => { rate = option; if (media != null) media.SpeedRatio = rate; };
            speeds.Items.Add(item);
        }
        options.Items.Add(speeds);
        options.Items.Add(MediaMenuItem("Stop", StopPlayback));
        options.Items.Add(MediaMenuItem("Video editor", () => OpenEditor(playingPath)));
        MediaPalette.Dress(options);
        more.ContextMenu = options;
        more.Click += (_, _) => { options.PlacementTarget = more; options.Placement = PlacementMode.Top; options.IsOpen = true; };
        secondary.Children.Add(more);
        Grid.SetColumn(secondary, 2);
        layout.Children.Add(secondary);
        controls.Children.Add(layout);
        return new Border
        {
            Child = controls, Background = Surface, BorderBrush = Edge,
            BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(20, 9, 20, 11)
        };
    }

    private void FormatStage(string? path)
    {
        bool audio = path != null && LocalAudioQueue.IsAudio(path);
        string label = path == null ? Localization.Text("Nothing playing") : DisplayName(path);
        string type = path == null ? "" : Path.GetExtension(path).TrimStart('.').ToUpperInvariant();
        stageTitle.Text = playerTitle.Text = label;
        stageDetail.Text = playerType.Text = type;
        stage.Children.Clear();
        if (media != null)
        {
            media.Visibility = audio ? Visibility.Hidden : Visibility.Visible;
            stage.Children.Add(media);
        }
        if (audio || path == null)
        {
            var icon = new Border
            {
                Child = Icons.Create(audio ? "music" : "settings-film", 54, MediaPalette.AccentOnDark),
                Background = MediaPalette.StageTile, BorderBrush = MediaPalette.StageEdge, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(20),
                Width = 108, Height = 108, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
            };
            stage.Children.Add(icon);
            if (path != null) _ = ShowAudioArtwork(path, icon);
        }
    }

    private void PlayItem(string path)
    {
        if (playingPath != null && string.Equals(playingPath, path, StringComparison.OrdinalIgnoreCase))
        {
            if (opened) TogglePlayback(); else LoadMedia(path, true);
            return;
        }
        var paths = VisibleItems().Select(item => item.Path).Where(Supported).ToArray();
        SetSequence(paths, path);
        LoadMedia(path, true);
    }

    private void PlaySequence(IEnumerable<string> paths)
    {
        var playable = paths.Where(Supported).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        if (playable.Length == 0) return;
        SetSequence(playable, null);
        LoadMedia(playbackOrder[0], true);
    }

    private void SetSequence(IEnumerable<string> paths, string? first)
    {
        sequence = paths.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        if (first != null && !sequence.Contains(first, StringComparer.OrdinalIgnoreCase)) sequence = [first, .. sequence];
        UpdatePlaybackOrder(first);
    }

    private void UpdatePlaybackOrder(string? first)
    {
        playbackOrder = sequence.ToArray();
        if (!shuffle) return;
        Random.Shared.Shuffle(playbackOrder);
        if (first == null) return;
        int index = Array.FindIndex(playbackOrder, item => StringComparer.OrdinalIgnoreCase.Equals(item, first));
        if (index > 0) (playbackOrder[0], playbackOrder[index]) = (playbackOrder[index], playbackOrder[0]);
    }

    private void LoadMedia(string path, bool play)
    {
        if (closed) return;
        if (!Supported(path)) { status.Text = Localization.Text("This media file is no longer available."); return; }
        DisposePlayback();
        playingPath = path;
        if (sequence.Length == 0) SetSequence(VisibleItems().Select(item => item.Path), path);
        elapsed.Text = duration.Text = "0:00";
        progress.IsEnabled = false;
        updatingPosition = true;
        progress.Value = 0;
        updatingPosition = false;
        var element = new MediaElement
        {
            LoadedBehavior = MediaState.Manual, UnloadedBehavior = MediaState.Manual,
            Stretch = Stretch.Uniform, Volume = volume.Value, IsMuted = muted || !play, SpeedRatio = rate, ScrubbingEnabled = true
        };
        RenderOptions.SetBitmapScalingMode(element, BitmapScalingMode.HighQuality);
        media = element;
        FormatStage(path);
        bool firstPlayback = true;
        element.MediaOpened += (_, _) =>
        {
            if (media != element || closed) return;
            opened = true;
            if (element.NaturalDuration.HasTimeSpan)
            {
                progress.Maximum = Math.Max(.001, element.NaturalDuration.TimeSpan.TotalSeconds);
                progress.IsEnabled = true;
            }
            RefreshPosition();
            if (play && firstPlayback) { StartPlayback(); MarkPlayback(path); }
            else { element.Pause(); element.IsMuted = muted; }
            firstPlayback = false;
        };
        element.MediaFailed += (_, _) =>
        {
            if (media != element || closed) return;
            StopPlayback();
            opened = false;
            progress.IsEnabled = false;
            status.Text = stageDetail.Text = Localization.Text("Windows could not play this media file.");
        };
        element.MediaEnded += (_, _) =>
        {
            if (media != element || closed) return;
            if (repeatMode == 2) { Seek(0); StartPlayback(); }
            else Advance(manual: false);
        };
        element.Source = new Uri(path);
        element.Play();
    }

    private void TogglePlayback()
    {
        if (playing) { PausePlayback(); return; }
        if (opened)
        {
            if (media!.NaturalDuration.HasTimeSpan && media.Position >= media.NaturalDuration.TimeSpan) Seek(0);
            StartPlayback();
            if (playingPath != null) MarkPlayback(playingPath);
            return;
        }
        var first = playingPath ?? VisibleItems().FirstOrDefault()?.Path;
        if (first != null) LoadMedia(first, true);
    }

    private void MarkPlayback(string path)
    {
        try { catalog.MarkPlayed(path); }
        catch (Exception error) when (StorageError(error)) { ShowStorageError(); }
    }

    private void StartPlayback()
    {
        if (!opened || media == null) return;
        media.Play();
        playing = true;
        playbackClock.Start();
        UpdatePlayButton();
    }

    private void PausePlayback()
    {
        if (opened) media?.Pause();
        playing = false;
        playbackClock.Stop();
        UpdatePlayButton();
        RefreshPosition();
    }

    private void StopPlayback()
    {
        PausePlayback();
        if (opened) Seek(0);
    }

    private void PreviousMedia()
    {
        if (opened && media!.Position.TotalSeconds > 3) { Seek(0); return; }
        int current = Array.FindIndex(playbackOrder, item => StringComparer.OrdinalIgnoreCase.Equals(item, playingPath));
        if (current > 0)
        {
            string? previous = playbackOrder.Take(current).LastOrDefault(Supported);
            if (previous != null) LoadMedia(previous, true);
        }
        else if (repeatMode == 1 && playbackOrder.LastOrDefault(Supported) is string last) LoadMedia(last, true);
    }

    private void Advance(bool manual)
    {
        if (playbackOrder.Length == 0)
        {
            if (!manual) { PausePlayback(); return; }
            PlaySequence(VisibleItems().Select(item => item.Path));
            return;
        }
        int current = Array.FindIndex(playbackOrder, item => StringComparer.OrdinalIgnoreCase.Equals(item, playingPath));
        string? next = playbackOrder.Skip(current + 1).FirstOrDefault(Supported);
        if (next == null && repeatMode == 1) next = playbackOrder.FirstOrDefault(Supported);
        if (next != null) LoadMedia(next, true);
        else if (!manual) PausePlayback();
    }

    private void Seek(double position)
    {
        if (!opened || media == null || !media.NaturalDuration.HasTimeSpan) return;
        media.Position = LocalMiniPlayerWindow.SeekPosition(position, media.NaturalDuration.TimeSpan);
        RefreshPosition();
    }

    private void RefreshPosition()
    {
        if (!opened || media == null || !media.NaturalDuration.HasTimeSpan || seeking) return;
        var length = media.NaturalDuration.TimeSpan;
        var position = LocalMiniPlayerWindow.SeekPosition(media.Position.TotalSeconds, length);
        updatingPosition = true;
        progress.Value = position.TotalSeconds;
        updatingPosition = false;
        elapsed.Text = MediaTime(position);
        duration.Text = MediaTime(length);
    }

    private static string MediaTime(TimeSpan time) => time.TotalHours >= 1
        ? LocalMiniPlayerWindow.PositionText(time) : $"{time.Minutes}:{time.Seconds:00}";

    private void UpdatePlayButton()
    {
        string label = playing ? "Pause" : "Play";
        playButton.Content = Icons.Create(playing ? "pause" : "play", 16, AccentInk);
        playButton.ToolTip = Localization.Text(label);
        UI.LocalizedName(playButton, label);
    }

    private void ToggleShuffle()
    {
        shuffle = !shuffle;
        shuffleButton.Background = shuffle ? Accent : Chip;
        shuffleButton.Foreground = shuffle ? AccentInk : Ink;
        System.Windows.Automation.AutomationProperties.SetItemStatus(shuffleButton, Localization.Text(shuffle ? "On" : "Off"));
        UpdatePlaybackOrder(playingPath);
    }

    private void ToggleRepeat()
    {
        repeatMode = (repeatMode + 1) % 3;
        string label = repeatMode == 1 ? "Repeat all" : repeatMode == 2 ? "Repeat one" : "Repeat is off";
        repeatButton.Background = repeatMode == 0 ? Chip : Accent;
        repeatButton.Foreground = repeatMode == 0 ? Ink : AccentInk;
        repeatButton.Content = repeatMode == 2 ? "↻¹" : "↻";
        repeatButton.ToolTip = Localization.Text(label);
        UI.LocalizedName(repeatButton, label);
    }

    private void ToggleMute()
    {
        muted = !muted;
        if (media != null) media.IsMuted = muted;
        string label = muted ? "Unmute" : "Mute";
        muteButton.Content = Icons.Create(muted ? "muted" : "volume", 14, Ink);
        muteButton.ToolTip = Localization.Text(label);
        UI.LocalizedName(muteButton, label);
    }

    private void ToggleTheater()
    {
        if (!theater)
        {
            libraryState = WindowState;
            theater = true;
            WindowState = WindowState.Maximized;
        }
        else
        {
            theater = false;
            WindowState = libraryState;
        }
        UpdateStageLayout();
    }

    private void OpenMiniPlayer()
    {
        if (playingPath == null || !Supported(playingPath)) return;
        TimeSpan? position = opened ? media?.Position : null;
        PausePlayback();
        new LocalMiniPlayerWindow(playingPath, preferences, position) { Owner = this }.Show();
    }

    private void HandleKeys(object sender, KeyEventArgs e)
    {
        if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.O) { PickMedia(); e.Handled = true; }
        else if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.F && !theater) { search.Focus(); e.Handled = true; }
        else if (e.Key == Key.F11 && Keyboard.Modifiers == ModifierKeys.None) { ToggleTheater(); e.Handled = true; }
        else if (e.Key == Key.Escape && theater) { ToggleTheater(); e.Handled = true; }
        else if (e.OriginalSource is not TextBoxBase and not ButtonBase and not Slider && Keyboard.Modifiers == ModifierKeys.None)
        {
            if (e.Key == Key.Space) { TogglePlayback(); e.Handled = true; }
            else if (theater && media != null && e.Key is Key.Left or Key.Right)
            { Seek(media.Position.TotalSeconds + (e.Key == Key.Right ? 5 : -5)); e.Handled = true; }
        }
    }

    private void DisposePlayback()
    {
        opened = false;
        playing = false;
        playbackClock.Stop();
        if (media != null)
        {
            media.Close();
            media.Source = null;
            stage.Children.Remove(media);
            media = null;
        }
        UpdatePlayButton();
    }
}
