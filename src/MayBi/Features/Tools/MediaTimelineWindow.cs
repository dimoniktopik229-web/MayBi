using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;

namespace MayBi;

internal sealed partial class MediaTimelineWindow : StableWindow
{
    private sealed record Asset(string Path, MediaTimelineKind Kind, double Seconds, BitmapSource? Thumbnail);
    private readonly MediaTimelineProject project = new();
    private readonly List<Asset> assets = [];
    private readonly Dictionary<string, BitmapSource?> thumbnails = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Size> sourceSizes = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<Guid, MediaPlayer> audioPlayers = [];
    private readonly ListBox bin = new();
    private readonly TextBox binFilter = new();
    private readonly MediaElement video = new() { LoadedBehavior = MediaState.Manual, UnloadedBehavior = MediaState.Manual, ScrubbingEnabled = true, Stretch = Stretch.Uniform };
    private readonly Image photo = new() { Stretch = Stretch.Uniform, Visibility = Visibility.Collapsed };
    private readonly Grid programCanvas = new() { Width = 1280, Height = 720, Background = Brushes.Black, ClipToBounds = true };
    private readonly Grid textOverlay = new() { IsHitTestVisible = false };
    private readonly TextBlock emptyPreview = new() { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, TextAlignment = TextAlignment.Center };
    private readonly TextBlock status = new();
    private readonly TextBlock clock = new();
    private readonly TextBlock projectInfo = new();
    private readonly TextBlock projectName = new();
    private readonly TextBlock selectionTitle = new();
    private readonly TextBlock selectionSource = new();
    private readonly TextBlock inspectorHint = new();
    private readonly TextBox trimIn = new(), trimOut = new(), offset = new(), clipTitle = new(), clipDuration = new();
    private Button effectsButton = null!, transitionButton = null!, applyInspector = null!;
    private readonly StackPanel trimFields = new(), durationFields = new(), offsetFields = new(), volumeFields = new(), videoTools = new();
    private readonly ScrollViewer inspectorScroll = new() { HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    private readonly Slider clipVolume = new() { Minimum = 0, Maximum = 1, TickFrequency = .1 };
    private readonly Slider position = new() { Minimum = 0, Maximum = 1, IsMoveToPointEnabled = true };
    private readonly Canvas timeline = new() { Height = 236, ClipToBounds = true };
    private readonly ScrollViewer timelineScroll = new() { HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled };
    private readonly ProgressBar exportProgress = new() { Minimum = 0, Maximum = 100, Height = 5, Visibility = Visibility.Collapsed };
    private readonly DispatcherTimer playbackTimer = new() { Interval = TimeSpan.FromMilliseconds(40) };
    private readonly Stopwatch playbackWatch = new();
    private readonly CancellationTokenSource lifetime = new();
    private Button playButton = null!, undoButton = null!, redoButton = null!, splitButton = null!, removeButton = null!, exportButton = null!, cancelExportButton = null!, openExportButton = null!;
    private FrameworkElement inspector = null!;
    private Guid? inspectedId;
    private Guid? selectedId, previewId;
    private double playhead, playbackOrigin, pixelsPerSecond = 40;
    private bool playing, closed, positionUpdating, importing, updatingInspector, previewReady;
    private CancellationTokenSource? exportCancellation;
    private string? lastExportPath;
    private string? imagePath;
    private static Brush Surface => Accessibility.HighContrast ? SystemColors.WindowBrush : UI.Brush("#171719");
    private static Brush Panel => Accessibility.HighContrast ? SystemColors.WindowBrush : UI.Brush("#222225");
    private static Brush Ink => Accessibility.HighContrast ? SystemColors.WindowTextBrush : UI.Brush("#F3F3F4");
    private static Brush Muted => Accessibility.HighContrast ? SystemColors.WindowTextBrush : UI.Brush("#B7B7BC");
    private static Brush Accent => Accessibility.HighContrast ? SystemColors.HighlightBrush : SettingsTheme.Lime;
    private static Brush Line => Accessibility.HighContrast ? SystemColors.WindowTextBrush : UI.Brush("#3C3C41");
    private MediaTimelineItem? Selected => project.Items.FirstOrDefault(item => item.Id == selectedId);
    private Window? editorHost;
    private Action? returnToPlayer;
    private Action<string>? openHostedVideo;
    private bool initialized;
    private Window EditorOwner => editorHost ?? this;
    internal bool IsHosted => editorHost != null;
    private void CloseEditor() { if (returnToPlayer != null) returnToPlayer(); else Close(); }
    private void ReturnToPlayer() => CloseEditor();

    // The controller Window is never shown in hosted mode: only this view is
    // transferred to the existing player HWND. Dialogs use that HWND's owner.
    internal FrameworkElement AttachToPlayer(Window host, Action onReturn, Action<string> onOpenVideo)
    {
        if (IsVisible || returnToPlayer != null || editorHost != null && editorHost != host) throw new InvalidOperationException("Editor is already attached.");
        editorHost = host; returnToPlayer = onReturn;
        openHostedVideo = onOpenVideo;
        var view = (FrameworkElement)Content;
        Content = null;
        view.SetValue(System.Windows.Documents.TextElement.ForegroundProperty, Ink);
        return new Border { Background = Surface, Child = view };
    }

    internal void DisposeHostedEditor()
    {
        CleanupEditor(); returnToPlayer = null; openHostedVideo = null; editorHost = null;
        Close();
    }

    private void CleanupEditor()
    {
        if (closed) return;
        closed = true; lifetime.Cancel(); exportCancellation?.Cancel();
        playbackTimer.Stop(); playbackWatch.Stop();
        CancelPreviewWork(); ReleaseRenderedPreview();
        video.Stop(); video.Source = null; photo.Source = null;
        foreach (var player in audioPlayers.Values) player.Close();
        audioPlayers.Clear(); project.Changed -= ProjectChanged;
        lifetime.Dispose();
    }

    internal MediaTimelineWindow(string? initialPath, string? isolatedEncoderCache = null, double initialPosition = 0, Window? host = null)
    {
        editorHost = host;
        Title = Localization.Text("MayBi timeline editor");
        Width = 1360; Height = 890; MinWidth = 960; MinHeight = 690;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        LocalMediaDisclosure.ApplyWindowChrome(this);
        Background = Surface; Foreground = Ink;
        encoderCache = isolatedEncoderCache;
        var editorView = BuildLayout();
        Content = editorView;
        project.Changed += ProjectChanged;
        playbackTimer.Tick += (_, _) => TickPlayback();
        video.MediaOpened += (_, _) =>
        {
            if (closed || previewId == null) return;
            previewReady = true;
            SyncVideo(true);
        };
        video.MediaFailed += (_, e) =>
        {
            if (closed) return;
            StopPlayback();
            SetStatus("Windows could not play this media. Try a supported local format.", true);
            emptyPreview.Text = Localization.Text("Preview unavailable");
            emptyPreview.Visibility = Visibility.Visible;
            _ = e.ErrorException;
        };
        position.ValueChanged += (_, _) => { if (!positionUpdating) Seek(position.Value); };
        binFilter.TextChanged += (_, _) => RenderBin();
        editorView.PreviewKeyDown += OnEditorKeyDown;
        editorView.AllowDrop = true;
        editorView.DragOver += (_, e) =>
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop)) { e.Effects = DragDropEffects.Copy; e.Handled = true; }
        };
        editorView.Drop += async (_, e) =>
        {
            if (e.Data.GetData(DataFormats.FileDrop) is string[] paths) { e.Handled = true; await ImportPaths(paths); }
        };
        editorView.Loaded += async (_, _) =>
        {
            if (initialized || closed) return;
            initialized = true;
            ProjectChanged();
            if (!string.IsNullOrWhiteSpace(initialPath)) await ImportPaths([initialPath]);
            if (!closed) Seek(initialPosition);
        };
        Closed += (_, _) => CleanupEditor();
        SetStatus("Import local media to start. Drag files here or use Import media.");
    }

    private void ProjectChanged()
    {
        if (closed) return;
        StopPlayback();
        if (Selected == null) selectedId = project.Items.FirstOrDefault()?.Id;
        if (cropClipId is Guid cropId && Selected?.Id != cropId) EndCrop(false);
        playhead = Math.Clamp(playhead, 0, project.DurationSeconds);
        positionUpdating = true;
        position.Maximum = Math.Max(.01, project.DurationSeconds);
        position.Value = playhead;
        positionUpdating = false;
        undoButton.IsEnabled = project.CanUndo;
        redoButton.IsEnabled = project.CanRedo;
        exportButton.IsEnabled = exportCancellation == null && project.Items.Count > 0;
        projectInfo.Text = string.Format(Localization.DisplayCulture, Localization.Text("{0} clips · {1}"), project.Items.Count, TimeText(project.DurationSeconds));
        RenderTimeline(); RenderInspector(); UpdateClock(); QueueRenderedPreview(); UpdatePreview(true);
        UpdateProjectIdentity();
    }

    private void Select(Guid id)
    {
        if (cropClipId != null && cropClipId != id) EndCrop(false);
        selectedId = id; RenderTimeline(); RenderInspector();
    }

    private void SetStatus(string message, bool error = false)
    {
        status.Text = Localization.Text(message);
        status.Foreground = error && !Accessibility.HighContrast ? UI.Brush("#FFBDB5") : Muted;
    }

    private static string TimeText(double seconds)
    {
        var value = TimeSpan.FromSeconds(Math.Max(0, double.IsFinite(seconds) ? seconds : 0));
        return value.TotalHours >= 1 ? $"{(int)value.TotalHours:00}:{value.Minutes:00}:{value.Seconds:00}.{value.Milliseconds / 10:00}" : $"{value.Minutes:00}:{value.Seconds:00}.{value.Milliseconds / 10:00}";
    }

    private static string ItemTitle(MediaTimelineItem item) => string.IsNullOrWhiteSpace(item.Title) ? Path.GetFileName(item.Path) : item.Title;
    private static bool IsPhoto(string path) => MediaTimelineExport.IsImage(path);
    private static double Length(MediaTimelineItem item) => item.PlaybackSeconds;
    private static string Number(double value) => value.ToString("0.###", Localization.DisplayCulture);
    private static bool TryNumber(TextBox box, out double value) => double.TryParse(box.Text, NumberStyles.Float, Localization.DisplayCulture, out value) && double.IsFinite(value);

    private static Button ActionButton(string caption, Action action, bool primary = false)
    {
        var button = UI.CaptionButton(caption, action);
        button.Margin = new Thickness(0, 0, 6, 0); button.Padding = new Thickness(12, 8, 12, 8);
        button.MinHeight = 34; button.Foreground = primary && !Accessibility.HighContrast ? SettingsTheme.LimeInk : Ink;
        button.Background = primary ? Accent : Panel;
        button.BorderBrush = Line; button.BorderThickness = new Thickness(1);
        return button;
    }

    private static TextBlock Caption(string key, double size = 12, bool muted = false)
        => UI.Caption(key, size, muted ? Muted : Ink);

    private static Border Frame(UIElement child, Thickness? padding = null)
        => new() { Child = child, Background = Panel, BorderBrush = Line, BorderThickness = new Thickness(1), Padding = padding ?? new Thickness(16), CornerRadius = new CornerRadius(8) };

    private void RunEdit(Func<bool> action, string success)
    {
        try
        {
            if (action()) SetStatus(success);
            else SetStatus("This change is not available for the selected clip.", true);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or IOException)
        { SetStatus("The clip settings are invalid. Check the time range and try again.", true); }
    }
}
