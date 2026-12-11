using System;
using System.Collections.Generic;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shell;
using System.Windows.Threading;
using Microsoft.Win32;
using Forms = System.Windows.Forms;

namespace MayBi;

internal static class ScreenSnapshot
{
    internal static BitmapSource Capture(System.Drawing.Rectangle area)
    {
        CaptureOcrService.ValidateArea(area);
        using var bitmap = new System.Drawing.Bitmap(area.Width, area.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        using (var graphics = System.Drawing.Graphics.FromImage(bitmap)) graphics.CopyFromScreen(area.Location, System.Drawing.Point.Empty, area.Size, System.Drawing.CopyPixelOperation.SourceCopy);
        using var memory = new MemoryStream(); bitmap.Save(memory, ImageFormat.Png); memory.Position = 0;
        var image = new BitmapImage(); image.BeginInit(); image.CacheOption = BitmapCacheOption.OnLoad; image.StreamSource = memory; image.EndInit(); return DisplayThumbnail.Detach(image);
    }
}

internal sealed class PinnedSnapshotWindow : StableWindow
{
    internal static double FitZoom(int width,int height,double viewportWidth,double viewportHeight)
        => Math.Clamp(Math.Min(viewportWidth / Math.Max(1,width), viewportHeight / Math.Max(1,height)), .01, 1);
    internal PinnedSnapshotWindow(BitmapSource snapshot)
    {
        Title = Localization.Text("Pinned screen snapshot"); Width = Math.Clamp(snapshot.PixelWidth + 32, 320, 900); Height = Math.Clamp(snapshot.PixelHeight + 150, 250, 750);
        MinWidth = 280; MinHeight = 220; Topmost = true; ShowInTaskbar = true; Background = UI.Brush("#171719");
        var root = new DockPanel { Margin = new(10) }; var controls = new StackPanel(); DockPanel.SetDock(controls, Dock.Bottom); root.Children.Add(controls);
        var buttons = new WrapPanel(); controls.Children.Add(buttons);
        var pin = new CheckBox { Content = Localization.Text("Keep on top"), IsChecked = true, Margin = new(4) }; pin.Click += (_, _) => Topmost = pin.IsChecked == true; buttons.Children.Add(pin);
        var status = UI.Text("", 11, UI.Muted);
        buttons.Children.Add(UI.CaptionButton("Copy snapshot", () => { try { Clipboard.SetImage(snapshot); status.Text = Localization.Text("Snapshot copied."); } catch (Exception) { status.Text = Localization.Text("Clipboard unavailable. Try again."); } }));
        buttons.Children.Add(UI.CaptionButton("Close snapshot", Close));
        var image = new System.Windows.Controls.Image { Source = snapshot, Width = snapshot.PixelWidth, Height = snapshot.PixelHeight, Stretch = Stretch.Uniform };
        controls.Children.Add(UI.Caption("Snapshot zoom", 11, UI.Muted));
        var zoom = new Slider { Minimum = .01, Maximum = 3, Value = FitZoom(snapshot.PixelWidth,snapshot.PixelHeight,Width-32,Height-150), Margin = new(4) }; UI.LocalizedName(zoom, "Snapshot zoom");
        void Zoom() { image.Width = snapshot.PixelWidth * zoom.Value; image.Height = snapshot.PixelHeight * zoom.Value; }
        zoom.ValueChanged += (_, _) => Zoom(); Zoom(); controls.Children.Add(zoom);
        controls.Children.Add(UI.Caption("Snapshot opacity", 11, UI.Muted));
        var opacity = new Slider { Minimum = .3, Maximum = 1, Value = 1, Margin = new(4) }; UI.LocalizedName(opacity, "Snapshot opacity"); opacity.ValueChanged += (_, _) => Opacity = opacity.Value; controls.Children.Add(opacity); controls.Children.Add(status);
        var scroll = new ScrollViewer { Content = image, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        void Fit() { if(scroll.ActualWidth>0&&scroll.ActualHeight>0)zoom.Value=FitZoom(snapshot.PixelWidth,snapshot.PixelHeight,Math.Max(1,scroll.ActualWidth-2),Math.Max(1,scroll.ActualHeight-2)); }
        buttons.Children.Add(UI.CaptionButton("Fit",Fit));
        root.Children.Add(scroll); Content = root;
        bool fitted=false; scroll.Loaded+=(_,_)=>{if(fitted)return;fitted=true;Fit();};
        Closed += (_, _) => { image.Source = null; Content = null; };
    }
}

internal sealed class LocalMiniPlayerWindow : StableWindow
{
    internal enum SizingEdge { Left = 1, Right, Top, TopLeft, TopRight, Bottom, BottomLeft, BottomRight }

    internal static bool IsLocalFile(string path) => Path.IsPathFullyQualified(path) && !path.StartsWith("\\\\", StringComparison.Ordinal) && !path.StartsWith("//", StringComparison.Ordinal) && File.Exists(path);
    internal static TimeSpan SeekPosition(double seconds, TimeSpan duration) => TimeSpan.FromSeconds(Math.Clamp(double.IsFinite(seconds)?seconds:0,0,Math.Max(0,duration.TotalSeconds)));
    internal static string PositionText(TimeSpan position) => $"{(long)position.TotalHours:00}:{position.Minutes:00}:{position.Seconds:00}";
    private static string TimelineText(TimeSpan position) => position.TotalHours >= 1 ? PositionText(position) : $"{position.Minutes}:{position.Seconds:00}";
    private static string MarkerText(TimeSpan position)=>PositionText(position)+Localization.DisplayCulture.NumberFormat.NumberDecimalSeparator+position.Milliseconds.ToString("000",Localization.DisplayCulture);
    internal static bool IsRepeatRange(TimeSpan a,TimeSpan b,TimeSpan duration)
        => a>=TimeSpan.Zero&&b<=duration&&b-a>=TimeSpan.FromMilliseconds(300);
    internal LocalMiniPlayerWindow(string path, Settings? preferences = null, TimeSpan? startingPosition = null)
    {
        if (!IsLocalFile(path)) throw new ArgumentException(Localization.Text("Choose a local media file."));
        path = Path.GetFullPath(path);
        string fileName=Path.GetFileName(path);
        string currentPath = path;
        MediaTimelineWindow? hostedEditor = null;
        AudioClipEditorView? audioEditor = null;
        bool audioMode = LocalAudioQueue.IsAudio(path);
        bool autoPlay = preferences?.LocalMediaAutoPlay ?? true;
        bool onTop = preferences?.LocalMediaKeepOnTop ?? false;
        int rewindSeconds=Settings.NormalizeMediaSeek(preferences?.LocalMediaRewindSeconds??5);
        int forwardSeconds=Settings.NormalizeMediaSeek(preferences?.LocalMediaForwardSeconds??5);
        var defaultSize = audioMode ? new Size(450, 270) : new Size(980, 600);
        Title = Localization.Text("MayBi media player") + " · " + fileName;
        Width = defaultSize.Width; Height = defaultSize.Height;
        MinWidth = 325; MinHeight = audioMode ? 220 : 290; Topmost = onTop; ShowInTaskbar = true;
        var windowedChrome = LocalMediaDisclosure.ApplyWindowChrome(this);
        var root = new DockPanel();
        var controls = new StackPanel();
        var controlShell = new Border { Padding = new(16, 8, 16, 14), Child = controls };
        var disclosure = new LocalMediaDisclosure(this, root, controlShell, audioMode && (preferences?.LocalMediaStartExpanded ?? false), audioMode ? 198 : 0, showHandle: audioMode);
        var fillVideo = new CheckBox
        {
            Content = Localization.Text("Fill video area"),
            Foreground = LocalMediaDisclosure.PanelText,
            Margin = new Thickness(0, 5, 12, 5)
        };
        UI.LocalizedName(fillVideo, "Fill video area");
        Stretch VideoStretch() => fillVideo.IsChecked == true ? Stretch.UniformToFill : Stretch.Uniform;
        MediaElement CreateElement()
        {
            var element = new MediaElement
            {
                Focusable = true,
                LoadedBehavior = MediaState.Manual,
                UnloadedBehavior = MediaState.Manual,
                Stretch = VideoStretch(),
                ScrubbingEnabled = true
            };
            RenderOptions.SetBitmapScalingMode(element, BitmapScalingMode.HighQuality);
            return element;
        }
        var video = CreateElement();
        var title = LocalMediaDisclosure.AddPanelHeader(controls, fileName, "Close player", Close);
        if (!audioMode) title.Text = Localization.Text("Media tools");
        var status = UI.Text(Localization.Text("Opening media…"), 12, LocalMediaDisclosure.PanelMutedText);
        status.Margin = new Thickness(0, 0, 0, 8);
        controls.Children.Add(status);
        bool dragging = false, ended = false, updatingSlider = false, ready = false, closed = false, started = false, failed = false, playing = false;
        bool playOnOpen = autoPlay;
        CancellationTokenSource? exportCancellation = null, metadataCancellation = null;
        CancellationTokenSource? equalizerCancellation = null;
        LocalVideoEqualizer.Lease? equalizedAudio = null;
        LocalVideoCasting? casting = null;
        string equalizerPreset = "Flat";
        var equalizerOptions = LocalVideoEqualizer.Preset(equalizerPreset);
        string[] playlist = [path];
        bool repeatVideo = false, shuffleVideos = false;
        Action refreshNavigation = () => { };
        bool fullscreen = false;
        (Rect Bounds, WindowState State, bool Topmost)? compactFrom = null;
        var windowedState = WindowState;
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        var hideTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        var autoHide = new CheckBox { Content = Localization.Text("Auto-hide video controls"), Foreground = LocalMediaDisclosure.PanelText, Margin = new(0, 5, 12, 5), IsChecked = !audioMode };
        LocalVideoChrome? videoChrome = null;
        var frameName = UI.Text(fileName, 14, LocalMediaDisclosure.PanelText);
        frameName.ToolTip = fileName;
        var frameStatus = UI.Text("", 13, LocalMediaDisclosure.PanelText);
        frameStatus.TextWrapping = TextWrapping.Wrap;
        frameStatus.MaxWidth = 480;
        frameStatus.TextAlignment = TextAlignment.Center;
        var frameNotice = new Border
        {
            Child = frameStatus, Background = LocalMediaDisclosure.PanelFill, CornerRadius = new(10), Padding = new(14, 10, 14, 10),
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            Margin = new(22, 48, 22, 108), IsHitTestVisible = false, Visibility = Visibility.Collapsed
        };
        void NotifyFrame(string message)
        {
            frameStatus.Text = message;
            frameNotice.Visibility = message.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        }
        var captionText = UI.Text("", 18, Brushes.White);
        captionText.TextWrapping = TextWrapping.Wrap;
        captionText.TextAlignment = TextAlignment.Center;
        var captionPlate = new Border
        {
            Child = captionText, Background = UI.Brush("#DA0B0B0C"), CornerRadius = new(5), Padding = new(8, 3, 8, 3),
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new(30, 0, 30, 110), IsHitTestVisible = false, Visibility = Visibility.Collapsed
        };
        LocalVideoSubtitles? captions = null;
        CancellationTokenSource? captionsCancellation = null;
        void UpdateCaptions(TimeSpan position)
        {
            string? cue = captions?.GetText(position);
            if (captionText.Text != cue) captionText.Text = cue ?? "";
            captionPlate.Visibility = cue == null ? Visibility.Collapsed : Visibility.Visible;
        }
        void ChooseCaptions(string? file, bool reportFailure)
        {
            captionsCancellation?.Cancel(); captionsCancellation?.Dispose(); captionsCancellation = null;
            captions = null;
            UpdateCaptions(TimeSpan.Zero);
            if (file == null) return;
            var pending = new CancellationTokenSource();
            captionsCancellation = pending;
            _ = ReadCaptions(file, reportFailure, pending.Token);
        }
        async Task ReadCaptions(string file, bool reportFailure, CancellationToken token)
        {
            try
            {
                var parsed = await Task.Run(() => LocalVideoSubtitles.Load(file), token);
                if (closed || token.IsCancellationRequested) return;
                if (parsed.Count == 0) throw new InvalidDataException();
                captions = parsed;
                if (reportFailure) NotifyFrame("");
                UpdateCaptions(ready ? video.Position : TimeSpan.Zero);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or OperationCanceledException)
            {
                if (reportFailure && !closed && !token.IsCancellationRequested)
                    NotifyFrame(Localization.Text("This subtitle file could not be read."));
            }
        }
        TimeSpan? repeatStart=null,repeatEnd=null;
        var seek = new Slider { Minimum = 0, Maximum = 1, IsEnabled = false, IsMoveToPointEnabled = true, Margin = new(10, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center };
        UI.LocalizedName(seek, "Playback position");
        var currentTime = TimeLabel();
        var durationTime = TimeLabel();
        durationTime.TextAlignment = TextAlignment.Right;
        void ShowTimes(TimeSpan current, TimeSpan duration)
        {
            string position = TimelineText(current);
            if (currentTime.Text != position) currentTime.Text = position;
            string length = TimelineText(duration);
            if (durationTime.Text != length) durationTime.Text = length;
            UpdateCaptions(current);
        }
        void CommitSeek()
        {
            if (!ready || closed || !video.NaturalDuration.HasTimeSpan) return;
            var duration=video.NaturalDuration.TimeSpan; var next=SeekPosition(seek.Value,duration);
            video.Position=next; ended=next>=duration;
            ShowTimes(next, duration);
        }
        // Thumb drag completion also fires for canceled drags (mouse capture loss).
        // Track clicks, keyboard navigation and accessibility changes use ValueChanged.
        seek.AddHandler(Thumb.DragStartedEvent,new DragStartedEventHandler((_,_)=>dragging=true));
        seek.AddHandler(Thumb.DragCompletedEvent,new DragCompletedEventHandler((_,e)=>{dragging=false;if(e.Canceled)UpdatePosition();else CommitSeek();}));
        seek.ValueChanged+=(_,_)=>{if(!updatingSlider&&!dragging)CommitSeek();};
        var play = TransportButton("Play", "play");
        var pause = TransportButton("Pause", "pause");
        play.Click += (_, _) => Play();
        pause.Click += (_, _) => Pause();
        pause.Visibility = Visibility.Collapsed;
        double transportSize = audioMode ? 40 : 34;
        var playPause = new Grid { Width = transportSize, Height = transportSize };
        playPause.Children.Add(play);
        playPause.Children.Add(pause);
        var transport = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
        DockPanel.SetDock(playPause, Dock.Left);
        DockPanel.SetDock(currentTime, Dock.Left);
        DockPanel.SetDock(durationTime, Dock.Right);
        currentTime.Margin = new Thickness(10, 0, 0, 0);
        if (audioMode) transport.Children.Add(playPause);
        transport.Children.Add(currentTime);
        transport.Children.Add(durationTime);
        transport.Children.Add(seek);
        var playback = new StackPanel();
        controls.Children.Add(playback);
        if (audioMode) playback.Children.Add(transport);

        void SetPlaying(bool value)
        {
            if (playing == value) return;
            playing = value;
            var shown = playing ? pause : play;
            var hidden = playing ? play : pause;
            shown.Visibility = Visibility.Visible;
            if (hidden.IsKeyboardFocused) shown.Focus();
            hidden.Visibility = Visibility.Collapsed;
        }
        void Play()
        {
            if(!ready||closed)return;
            if (casting?.IsActive == true) return;
            if(ended){video.Position=repeatEnd.HasValue?repeatStart.GetValueOrDefault():TimeSpan.Zero;ended=false;}
            SetPlaying(true);video.Play();timer.Start();ScheduleHide();
        }
        void Pause(){if(ready&&!closed){SetPlaying(false);video.Pause();timer.Stop();UpdatePosition();Reveal();}}
        void Stop()
        {
            if(!ready||closed)return;
            SetPlaying(false);ended=false;dragging=false;video.Stop();video.Position=TimeSpan.Zero;timer.Stop();
            // The decoder can report the old sample until its async stop is processed.
            UpdatePosition(reset:true);
        }
        void SeekBy(int seconds)
        {
            if(!seek.IsEnabled||closed)return;
            double next=SeekPosition(video.Position.TotalSeconds+seconds,video.NaturalDuration.TimeSpan).TotalSeconds;
            if(seek.Value==next)CommitSeek();else seek.Value=next;
        }
        var commands = new WrapPanel { Margin = new Thickness(0, 5, 0, 0) };
        var stop = SecondaryButton("Stop", Stop, Icons.Create("stop", 15, LocalMediaDisclosure.PanelText));
        var back = SecondaryButton("Rewind step", () => SeekBy(-rewindSeconds));
        var forward = SecondaryButton("Fast-forward step", () => SeekBy(forwardSeconds));
        Action updateSeekLabels = UpdateTransportSeekLabels;
        void UpdateTransportSeekLabels()
        {
            LabelSeekButton(back,true,rewindSeconds);
            LabelSeekButton(forward,false,forwardSeconds);
            back.Content=ToolContent("back","−"+rewindSeconds.ToString(Localization.DisplayCulture));
            forward.Content=ToolContent("chevron-right","+"+forwardSeconds.ToString(Localization.DisplayCulture));
        }
        UpdateTransportSeekLabels();

        static void LabelSeekButton(Button button,bool backwards,int seconds)
        {
            string label=Localization.Format(backwards?"Back {0} seconds":"Forward {0} seconds",seconds);
            System.Windows.Automation.AutomationProperties.SetName(button,label);
            button.ToolTip=label;
        }
        commands.Children.Add(back);
        commands.Children.Add(stop);
        commands.Children.Add(forward);

        var speed = new ComboBox { MinWidth = 70, MinHeight = 30, Margin = new(0, 3, 0, 0) };
        UI.LocalizedName(speed, "Playback speed");
        double[] speeds=[.5,.75,1,1.25,1.5,2];
        foreach(double rate in speeds)speed.Items.Add(rate.ToString("0.##",Localization.DisplayCulture)+"×");
        speed.SelectedIndex=2;speed.SelectionChanged+=(_,_)=>{if(speed.SelectedIndex>=0)video.SpeedRatio=speeds[speed.SelectedIndex];};
        var mute = new CheckBox { Content = Localization.Text("Mute"), Foreground = LocalMediaDisclosure.PanelText, VerticalAlignment = VerticalAlignment.Center, Margin = new(8, 5, 0, 5) };
        mute.Click += (_, _) => video.IsMuted = mute.IsChecked == true;
        commands.Children.Add(mute);
        var volume = new Slider { Minimum = 0, Maximum = 1, Value = .5, VerticalAlignment = VerticalAlignment.Center, Margin = new(0, 6, 0, 0), IsMoveToPointEnabled = true };
        UI.LocalizedName(volume, "Playback volume");
        var volumeValue = UI.Text(volume.Value.ToString("P0", Localization.DisplayCulture), 12, LocalMediaDisclosure.PanelText);
        Typography.SetNumeralAlignment(volumeValue, FontNumeralAlignment.Tabular);
        volume.ValueChanged += (_, _) =>
        {
            video.Volume = volume.Value;
            volumeValue.Text = volume.Value.ToString("P0", Localization.DisplayCulture);
        };
        video.Volume = volume.Value;
        var playbackSettings = new DockPanel();
        var speedRow = new StackPanel { Margin = new Thickness(0, 0, 16, 0) };
        speedRow.Children.Add(UI.Caption("Playback speed", 12, LocalMediaDisclosure.PanelMutedText));
        speedRow.Children.Add(speed);
        DockPanel.SetDock(speedRow, Dock.Left);
        playbackSettings.Children.Add(speedRow);
        var volumeRow = new StackPanel();
        var volumeHeader = new DockPanel();
        DockPanel.SetDock(volumeValue, Dock.Right);
        volumeHeader.Children.Add(volumeValue);
        volumeHeader.Children.Add(UI.Caption("Volume", 12, LocalMediaDisclosure.PanelMutedText));
        volumeRow.Children.Add(volumeHeader);
        volumeRow.Children.Add(volume);
        playbackSettings.Children.Add(volumeRow);
        playback.Children.Add(playbackSettings);
        playback.Children.Add(commands);
        var balance = new Slider { Minimum = -1, Maximum = 1, Width = 124, IsMoveToPointEnabled = true, VerticalAlignment = VerticalAlignment.Center };
        var balanceLabel = UI.Caption("Stereo balance", 12, LocalMediaDisclosure.PanelMutedText);
        balanceLabel.VerticalAlignment = VerticalAlignment.Center;
        UI.LocalizedName(balance, "Stereo balance");
        balance.ToolTip = Localization.Text("Left channel · center · right channel");
        balance.ValueChanged += (_, _) => video.Balance = balance.Value;
        if (audioMode)
        {
            var balanceRow = new DockPanel { Margin = new(0, 8, 0, 0) };
            DockPanel.SetDock(balance, Dock.Right);
            balanceRow.Children.Add(balance);
            balanceRow.Children.Add(balanceLabel);
            playback.Children.Add(balanceRow);
        }
        var loop = AddSection(controls, "A–B");
        var loopRow = new WrapPanel();
        loop.Children.Add(loopRow);
        var clipStatus = UI.Text("", 12, LocalMediaDisclosure.PanelMutedText);
        var clipProgress = new ProgressBar { Minimum = 0, Maximum = 100, Height = 5, Margin = new(4), Visibility = Visibility.Collapsed };
        Action? beginExport = null;
        var exportClip = SecondaryButton("Export clip…", () => beginExport?.Invoke(), ToolContent("save-file", Localization.Text("Export clip…")));
        var cancelExport = SecondaryButton("Cancel export", () => exportCancellation?.Cancel(), ToolContent("x", Localization.Text("Cancel export")));
        cancelExport.Visibility = Visibility.Collapsed;
        if (!audioMode)
        {
            exportClip.ToolTip = Localization.Text("Set A and B, then export that interval as an MP4 copy.");
            loop.Children.Add(clipStatus);
            loop.Children.Add(clipProgress);
        }
        void RefreshExportButton() => exportClip.IsEnabled = !audioMode && ready && video.NaturalVideoWidth > 0 && repeatEnd.HasValue && exportCancellation == null;
        var loopStatus = UI.Caption("Repeat off", 12, LocalMediaDisclosure.PanelMutedText);
        loopStatus.Margin = new Thickness(0, 4, 0, 0);
        var setA=SecondaryButton("Set A",()=>
        {
            if(!ready||!video.NaturalDuration.HasTimeSpan)return;
            repeatStart=SeekPosition(video.Position.TotalSeconds,video.NaturalDuration.TimeSpan);repeatEnd=null;
            loopStatus.Text=Localization.Format("From {0} · set B",MarkerText(repeatStart.Value));
            RefreshExportButton();
        });
        var setB=SecondaryButton("Set B",()=>
        {
            if(!ready||repeatStart is not TimeSpan a||!video.NaturalDuration.HasTimeSpan){loopStatus.Text=Localization.Text("Set A first.");return;}
            TimeSpan duration=video.NaturalDuration.TimeSpan;
            TimeSpan b=SeekPosition(video.Position.TotalSeconds,duration);
            if(!IsRepeatRange(a,b,duration)){loopStatus.Text=Localization.Text("Set B at least 0.3 seconds after A.");return;}
            repeatEnd=b;video.Position=a;ended=false;
            loopStatus.Text=Localization.Format("Repeat {0} – {1}",MarkerText(a),MarkerText(b));
            RefreshExportButton();
        });
        var clear=SecondaryButton("Clear A–B",()=>{repeatStart=repeatEnd=null;loopStatus.Text=Localization.Text("Repeat off");RefreshExportButton();},
            ToolContent("reset", Localization.Text("Clear A–B")));
        loopRow.Children.Add(setA);loopRow.Children.Add(setB);loopRow.Children.Add(clear);
        if (!audioMode) { loopRow.Children.Add(exportClip); loopRow.Children.Add(cancelExport); }
        loop.Children.Insert(2, loopStatus);
        void SetControls(bool enabled)
        {
            play.IsEnabled=pause.IsEnabled=stop.IsEnabled=speed.IsEnabled=enabled;
            seek.IsEnabled=enabled&&video.NaturalDuration.HasTimeSpan&&video.NaturalDuration.TimeSpan>TimeSpan.Zero;
            back.IsEnabled=forward.IsEnabled=seek.IsEnabled;
            setA.IsEnabled=setB.IsEnabled=clear.IsEnabled=seek.IsEnabled;
            RefreshExportButton();
        }
        SetControls(false);
        var bookmarks=audioMode ? [] : RecordingBookmarks.Read(path);if(bookmarks.Length>0)
        {
            var markerList=new ComboBox{ItemsSource=Array.ConvertAll(bookmarks,mark=>PositionText(mark.Position)+" · "+mark.Label),SelectedIndex=-1};UI.LocalizedName(markerList,"Recording bookmarks");
            markerList.SelectionChanged+=(_,_)=>{if(ready&&markerList.SelectedIndex>=0){seek.Value=bookmarks[markerList.SelectedIndex].Position.TotalSeconds;CommitSeek();}};controls.Children.Add(markerList);
        }
        var options = new WrapPanel();
        AddSection(controls, "Window").Children.Add(options);
        var pin = new CheckBox { Content = Localization.Text("Keep on top"), IsChecked = onTop, Foreground = LocalMediaDisclosure.PanelText, Margin = new(0, 5, 12, 5) };
        pin.Click += (_, _) => Topmost = pin.IsChecked == true;
        options.Children.Add(pin);
        if (!audioMode)
        {
            options.Children.Add(fillVideo);
            options.Children.Add(autoHide);
            fillVideo.Checked += (_, _) => video.Stretch = VideoStretch();
            fillVideo.Unchecked += (_, _) => video.Stretch = VideoStretch();
        }
        bool keyboardNavigation=false;
        PreviewKeyDown += (_, _) => { if (hostedEditor != null || audioEditor != null) return; keyboardNavigation = true; Reveal(); };
        PreviewMouseDown += (_, _) => keyboardNavigation = false;
        bool videoPopupOpen = false;
        void Reveal(){hideTimer.Stop();videoChrome?.Show(true,fullscreen);}
        void ScheduleHide(){hideTimer.Stop();if(!failed&&exportCancellation==null&&playing&&autoHide.IsChecked==true&&!controls.IsKeyboardFocusWithin)hideTimer.Start();}
        Button? screenButton=null;
        void ToggleFullscreen()
        {
            if(!fullscreen&&(!ready||video.NaturalVideoWidth==0))return;
            if(fullscreen)
            {
                WindowState=WindowState.Normal;
                ResizeMode=ResizeMode.CanResize;
                WindowChrome.SetWindowChrome(this, windowedChrome);
                WindowState=windowedState;
            }
            else
            {
                windowedState=WindowState;
                WindowState=WindowState.Normal;
                WindowChrome.SetWindowChrome(this, null);
                ResizeMode=ResizeMode.NoResize;
                WindowState=WindowState.Maximized;
            }
            fullscreen=!fullscreen;
            string label=fullscreen?"Exit fullscreen":"Fullscreen";
            if(screenButton!=null){screenButton.Content=Localization.Text(label);UI.LocalizedName(screenButton,label);}
            video.Focus();Reveal();ScheduleHide();
        }
        screenButton=SecondaryButton("Fullscreen",ToggleFullscreen,ToolContent("fit-frame",Localization.Text("Fullscreen")));
        screenButton.IsEnabled=false;if (!audioMode) options.Children.Add(screenButton);
        hideTimer.Tick+=(_,_)=>{hideTimer.Stop();if(autoHide.IsChecked==true&&!dragging&&!videoPopupOpen&&videoChrome?.IsInteracting(keyboardNavigation)!=true&&!controlShell.IsMouseOver&&!controls.IsKeyboardFocusWithin)videoChrome?.Show(false,fullscreen);};
        controls.MouseEnter+=(_,_)=>Reveal();controls.MouseLeave+=(_,_)=>{if(!keyboardNavigation&&controls.IsKeyboardFocusWithin)video.Focus();ScheduleHide();};autoHide.Click+=(_,_)=>{Reveal();ScheduleHide();};MouseLeave+=(_,_)=>ScheduleHide();MouseEnter+=(_,_)=>Reveal();
        LocalAudioQueuePanel? queue = null;
        var media = new Grid { Background = LocalMediaDisclosure.StageFill, ClipToBounds = true };
        var comparison = audioMode ? null : new LocalMediaComparison(this,media);
        media.Children.Add(video);
        var audio = new Grid { IsHitTestVisible = false, Visibility = Visibility.Collapsed, Background = LocalMediaDisclosure.PanelFill };
        var nowPlaying = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new(18, 12, 18, 0), MaxWidth = 470 };
        var album = new Border { Width = 84, Height = 84, CornerRadius = new(14), Background = LocalMediaDisclosure.TileFill, Margin = new(0, 0, 0, 9), ClipToBounds = true };
        FrameworkElement AlbumGlyph() => Icons.Create("music-outline", 34, LocalMediaDisclosure.PanelMutedText);
        album.Child = AlbumGlyph();
        nowPlaying.Children.Add(album);
        var audioLabel = UI.Caption("Audio playback", 11, LocalMediaDisclosure.PanelMutedText);
        audioLabel.TextAlignment = TextAlignment.Center;
        nowPlaying.Children.Add(audioLabel);
        var audioTrack = UI.Text("", 21, LocalMediaDisclosure.PanelText);
        audioTrack.FontWeight = FontWeights.SemiBold;
        var audioDetails = UI.Text("", 12, LocalMediaDisclosure.PanelMutedText);
        audioTrack.TextAlignment = audioDetails.TextAlignment = TextAlignment.Center;
        audioTrack.TextWrapping = audioDetails.TextWrapping = TextWrapping.NoWrap;
        audioTrack.TextTrimming = audioDetails.TextTrimming = TextTrimming.CharacterEllipsis;
        nowPlaying.Children.Add(audioTrack); nowPlaying.Children.Add(audioDetails);
        audio.Children.Add(nowPlaying); media.Children.Add(audio);
        if (!audioMode)
        {
            media.Children.Add(captionPlate);
            media.Children.Add(frameNotice);
        }
        Grid? audioStage = audioMode ? (Grid)disclosure.WrapStage(media) : null;
        if (audioStage!=null) root.Children.Add(audioStage);
        else root.Children.Add(comparison!.View);
        Content = root;
        bool initialFrameSized = false;
        if (!audioMode)
            AttachVideoSizing(media, () => hostedEditor == null && ready && !fullscreen && comparison?.IsOpen != true && !disclosure.Expanded && fillVideo.IsChecked != true ? video : null);
        void BuildAudioChrome(Grid stage)
        {
            var audioMenu=LocalMediaMenu.Create(preferences);
            audioMenu.Items.Add(LocalMediaMenu.Item("Open media in a new window","folder",()=>LocalMediaRegistration.PickViewerFile(this),"Ctrl+O"));
            audioMenu.Items.Add(LocalMediaMenu.Item("Open in MayBi editor","settings-film",OpenAudioEditor));
            audioMenu.Items.Add(LocalMediaMenu.Item("Equalizer","mixer",AdjustEqualizer));
            audioMenu.Items.Add(LocalMediaMenu.Item("Mute","muted",()=>{mute.IsChecked=mute.IsChecked!=true;video.IsMuted=mute.IsChecked==true;}));
            audioMenu.Items.Add(CreateSeekMenu());
            var moreAudio=LocalVideoChrome.Button("More audio actions","M5 12h.1M12 12h.1M19 12h.1",()=>{});
            moreAudio.HorizontalAlignment=HorizontalAlignment.Right;
            moreAudio.VerticalAlignment=VerticalAlignment.Bottom;
            moreAudio.Margin=new(0,0,10,8);
            moreAudio.ContextMenu=audioMenu;
            moreAudio.Click+=(_,_)=>LocalMediaMenu.Open(moreAudio,audioMenu);
            stage.Children.Add(moreAudio);
        }
        PreviewKeyDown+=(_,e)=>
        {
            if (hostedEditor != null || audioEditor != null) return;
            if(e.Key==Key.O&&Keyboard.Modifiers==ModifierKeys.Control)
            {LocalMediaRegistration.PickViewerFile(this);e.Handled=true;return;}
            if(audioMode&&e.Key==Key.T&&Keyboard.Modifiers==ModifierKeys.Control)
            {disclosure.Toggle();e.Handled=true;return;}
            if(Keyboard.Modifiers!=ModifierKeys.None)return;
            if((e.Key==Key.Escape&&fullscreen)||(e.Key==Key.F&&screenButton.IsEnabled))
            {ToggleFullscreen();e.Handled=true;}
        };
        void UpdatePosition(bool reset=false)
        {
            if(!ready||closed||dragging||!video.NaturalDuration.HasTimeSpan)return;
            TimeSpan position=reset?TimeSpan.Zero:video.Position;
            if(playing&&repeatEnd is TimeSpan b&&position>=b){video.Position=repeatStart.GetValueOrDefault();position=video.Position;}
            updatingSlider=true;
            try
            {
                TimeSpan duration = video.NaturalDuration.TimeSpan;
                seek.Value = SeekPosition(position.TotalSeconds, duration).TotalSeconds;
                ShowTimes(TimeSpan.FromSeconds(seek.Value), duration);
            }
            finally{updatingSlider=false;}
        }
        timer.Tick += (_, _) =>
        {
            UpdatePosition();
            var interval=TimeSpan.FromMilliseconds(playing&&(repeatEnd.HasValue||captions!=null)?80:250);
            if(timer.Interval!=interval)timer.Interval=interval;
        };
        async void LoadAudioMetadata(MediaElement element, string source)
        {
            metadataCancellation?.Cancel(); metadataCancellation?.Dispose();
            metadataCancellation = new CancellationTokenSource();
            CancellationToken token = metadataCancellation.Token;
            try
            {
                var tags = await LocalAudioMetadata.ReadAsync(source, token);
                if (closed || token.IsCancellationRequested || !ReferenceEquals(video, element)) return;
                if (!string.IsNullOrWhiteSpace(tags.Title)) audioTrack.Text = tags.Title;
                string bits = tags.Bitrate > 0 ? Localization.Format("{0} kbps", tags.Bitrate / 1000) : "";
                audioDetails.Text = string.Join(" · ", Array.FindAll(new[] { tags.Artist, tags.Album, bits }, tag => !string.IsNullOrWhiteSpace(tag)));
            }
            catch (Exception ex) when (ex is OperationCanceledException or IOException or UnauthorizedAccessException or COMException or ArgumentException or InvalidOperationException or NotSupportedException) { }
            try
            {
                var cover = await MediaWorkspaceWindow.ReadArtwork(source, 180, token);
                if (closed || token.IsCancellationRequested || !ReferenceEquals(video, element) || cover == null) return;
                album.Background = new ImageBrush(cover) { Stretch = Stretch.UniformToFill };
                album.Child = null;
                audioLabel.Visibility = Visibility.Collapsed;
            }
            catch (Exception ex) when (ex is OperationCanceledException or IOException or UnauthorizedAccessException or COMException or ArgumentException or InvalidOperationException or NotSupportedException) { }
        }

        void BindElement(MediaElement element)
        {
            bool Current() => !closed && ReferenceEquals(video, element);
            element.IsVisibleChanged += (_, _) => { if (Current() && !element.IsVisible) hideTimer.Stop(); };
            element.MouseDown += (_, _) => { element.Focus(); Reveal(); ScheduleHide(); };
            element.MouseLeftButtonDown += (_, e) => { if (e.ClickCount == 2) { ToggleFullscreen(); e.Handled = true; } };
            element.MouseMove += (_, _) => { Reveal(); ScheduleHide(); };
            element.PreviewKeyDown += (_, e) =>
            {
                if (!ready || Keyboard.Modifiers != ModifierKeys.None) return;
                Reveal();
                if (e.Key == Key.Space) { if (playing) Pause(); else Play(); }
                else if (e.Key == Key.Left && seek.IsEnabled) SeekBy(-rewindSeconds);
                else if (e.Key == Key.Right && seek.IsEnabled) SeekBy(forwardSeconds);
                else return;
                e.Handled = true;
            };
            element.MediaOpened += (_, _) =>
            {
                if (!Current() || failed) return;
                ready = true;
                if (element.NaturalDuration.HasTimeSpan)
                {
                    updatingSlider = true; seek.Maximum = Math.Max(0, element.NaturalDuration.TimeSpan.TotalSeconds); updatingSlider = false;
                }
                bool positioned = startingPosition.HasValue && element.NaturalDuration.HasTimeSpan;
                if (positioned)
                    element.Position = SeekPosition(startingPosition!.Value.TotalSeconds, element.NaturalDuration.TimeSpan);
                startingPosition = null;
                bool isAudio = element.NaturalVideoWidth == 0 && element.NaturalVideoHeight == 0;
                audio.Visibility = isAudio ? Visibility.Visible : Visibility.Collapsed;
                audioTrack.Text = Path.GetFileNameWithoutExtension(currentPath);
                if (isAudio) LoadAudioMetadata(element, currentPath);
                else if (!initialFrameSized && comparison?.IsOpen != true && element.NaturalVideoHeight > 0)
                {
                    initialFrameSized = true;
                    disclosure.FitInitialMedia((double)element.NaturalVideoWidth / element.NaturalVideoHeight, defaultSize);
                }
                screenButton.IsEnabled = !isAudio;
                SetControls(true);
                status.Visibility = Visibility.Collapsed;
                if (!audioMode)
                {
                    if (frameStatus.Text == Localization.Text("Opening media…")) NotifyFrame("");
                    Reveal();
                }
                LocalMediaRegistration.RecordPlayback(currentPath);
                if (playOnOpen) { SetPlaying(true); UpdatePosition(); timer.Start(); ScheduleHide(); }
                else
                {
                    element.Pause();
                    if (!positioned) element.Position = TimeSpan.Zero;
                    element.IsMuted = mute.IsChecked == true;
                    UpdatePosition(reset: !positioned);
                }
            };
            element.MediaFailed += (_, _) =>
            {
                if (!Current() || failed) return;
                if (equalizedAudio != null && equalizerPreset != "Flat")
                {
                    NotifyFrame(Localization.Text("Could not apply the equalizer to this video."));
                    SwitchTrack(currentPath, playOnOpen, startingPosition);
                    return;
                }
                failed = true; ready = dragging = false; SetPlaying(false); hideTimer.Stop(); timer.Stop();
                SetControls(false); if (fullscreen) ToggleFullscreen(); screenButton.IsEnabled = false;
                status.Text = Localization.Text("Windows could not play this media file. The file or codec may be unsupported.");
                status.Visibility = Visibility.Visible;
                if (audioMode) disclosure.SetExpanded(true); else { NotifyFrame(status.Text); Reveal(); }
                element.Close(); element.Source = null;
            };
            element.MediaEnded += (_, _) =>
            {
                if (!Current() || !ready) return;
                if (playing && repeatEnd.HasValue) { element.Position = repeatStart.GetValueOrDefault(); element.Play(); return; }
                if (playing && repeatVideo) { element.Position = TimeSpan.Zero; element.Play(); return; }
                if (playing && queue?.Advance() == true) return;
                if (playing && shuffleVideos && MoveVideo(1)) return;
                Pause(); ended = true; UpdatePosition();
            };
        }

        void OpenSource()
        {
            video.IsMuted = !playOnOpen || mute.IsChecked == true;
            video.Source = new Uri(equalizedAudio?.Path ?? currentPath, UriKind.Absolute);
            video.Play();
        }

        void SwitchTrack(string track, bool resume, TimeSpan? position = null, LocalVideoEqualizer.Lease? replacement = null)
        {
            if (closed) return;
            bool sameSource = string.Equals(currentPath, track, StringComparison.OrdinalIgnoreCase);
            if (replacement == null)
            {
                equalizerCancellation?.Cancel(); equalizerPreset = "Flat";
                equalizerOptions = LocalVideoEqualizer.Preset(equalizerPreset);
            }
            var old = video;
            video = CreateElement();
            ready = ended = dragging = failed = false;
            SetPlaying(false);
            metadataCancellation?.Cancel();
            old.Close(); old.Source = null;
            equalizedAudio?.Dispose(); equalizedAudio = replacement;
            media.Children.Remove(old);
            startingPosition = position;
            currentPath = track; playOnOpen = resume;
            frameName.Text = Path.GetFileName(track);
            frameName.ToolTip = frameName.Text;
            if (audioMode) { title.Text = frameName.Text; title.ToolTip = frameName.Text; }
            Title = Localization.Text("MayBi media player") + " · " + frameName.Text;
            if (!audioMode && !sameSource) { ChooseCaptions(LocalVideoSubtitles.FindSidecar(track), false); NotifyFrame(""); }
            audioTrack.Text = audioDetails.Text = "";
            album.Background = LocalMediaDisclosure.TileFill;
            album.Child = AlbumGlyph();
            audioLabel.Visibility = Visibility.Visible;
            audio.Visibility = Visibility.Collapsed;
            seek.Value = 0; repeatStart = repeatEnd = null;
            ShowTimes(TimeSpan.Zero, TimeSpan.Zero);
            loopStatus.Text = Localization.Text("Repeat off");
            status.Text = Localization.Text("Opening media…");
            status.Visibility = Visibility.Visible;
            timer.Stop(); SetControls(false);
            video.Volume = volume.Value; video.Balance = balance.Value; video.SpeedRatio = speeds[speed.SelectedIndex];
            BindElement(video);
            media.Children.Insert(0, video);
            videoChrome?.SetBackdrop(video);
            OpenSource();
            refreshNavigation();
        }

        async void ExportClip()
        {
            if (!exportClip.IsEnabled || repeatStart is not TimeSpan start || repeatEnd is not TimeSpan end) return;
            var picker = new SaveFileDialog
            {
                Title = Localization.Text("Export clip…"),
                FileName = Path.GetFileNameWithoutExtension(currentPath) + "-clip.mp4",
                Filter = Localization.Text("MP4 video") + "|*.mp4",
                OverwritePrompt = false
            };
            if (picker.ShowDialog(this) != true) return;
            if (File.Exists(picker.FileName)) { clipStatus.Text = Localization.Text("Choose a new file name to save a copy."); NotifyFrame(clipStatus.Text); return; }
            using var cancellation = new CancellationTokenSource();
            exportCancellation = cancellation;
            RefreshExportButton(); Reveal();
            clipStatus.Text = Localization.Text("Exporting clip…");
            NotifyFrame(clipStatus.Text);
            clipProgress.Value = 0;
            clipProgress.Visibility = cancelExport.Visibility = Visibility.Visible;
            var progress = new Progress<double>(percent => { if (!closed && exportCancellation == cancellation) { clipProgress.Value = percent; NotifyFrame(clipStatus.Text + " " + percent.ToString("0", Localization.DisplayCulture) + "%"); } });
            try
            {
                await LocalVideoExport.WriteAsync(currentPath, picker.FileName, start, end, cancellation.Token, progress);
                if (!closed) clipStatus.Text = Localization.Format("Saved copy as {0}.", Path.GetFileName(picker.FileName));
            }
            catch (OperationCanceledException) { if (!closed) clipStatus.Text = Localization.Text("Clip export canceled."); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or COMException or NotSupportedException or InvalidOperationException or ArgumentException or TypeLoadException)
            {
                if (!closed) clipStatus.Text = Localization.Text("The clip could not be saved. Check the file, Windows media components, and the output folder.");
            }
            finally
            {
                exportCancellation = null;
                clipProgress.Visibility = cancelExport.Visibility = Visibility.Collapsed;
                if (!closed) { RefreshExportButton(); NotifyFrame(clipStatus.Text); }
            }
        }

        beginExport = ExportClip;
        if (audioMode)
        {
            queue = new LocalAudioQueuePanel(this, path, (track, resume) => SwitchTrack(track, resume), () => playing);
            controls.Children.Add(queue);
            options.Children.Add(SecondaryButton("Audio clip editor", OpenAudioEditor, Icons.Create("settings-film", 16, LocalMediaDisclosure.PanelText)));
        }
        var library = SecondaryButton("Open media library", OpenLibrary, ToolContent("folder", Localization.Text("Open media library")));
        options.Children.Add(library);
        if (audioStage!=null) BuildAudioChrome(audioStage);
        else BuildVideoChrome();
        BindElement(video);
        Loaded += (_, _) =>
        {
            if (started || closed) return;
            started = true;
            if (!audioMode)
            {
                NotifyFrame(Localization.Text("Opening media…"));
                ChooseCaptions(LocalVideoSubtitles.FindSidecar(currentPath), false);
                _ = LoadVideoFolder(path);
            }
            OpenSource();
        };
        Closed += (_, _) =>
        {
            hostedEditor?.DisposeHostedEditor(); hostedEditor = null;
            audioEditor?.Dispose(); audioEditor = null;
            closed = true; ready = false; hideTimer.Stop(); timer.Stop();
            exportCancellation?.Cancel(); metadataCancellation?.Cancel(); metadataCancellation?.Dispose();
            captionsCancellation?.Cancel(); captionsCancellation?.Dispose();
            equalizerCancellation?.Cancel();
            casting?.Dispose();
            video.Close(); video.Source = null; equalizedAudio?.Dispose(); Content = null;
        };

        void OpenAudioEditor()
        {
            if (!audioMode || audioEditor != null || closed) return;
            bool resume = playing;
            TimeSpan position = video.Position;
            Pause();
            var previousContent = Content;
            string previousTitle = Title;
            var previousSize = new Size(Width, Height);
            var previousMinimum = new Size(MinWidth, MinHeight);
            var previousState = WindowState;
            audioEditor = new AudioClipEditorView(this, currentPath, ReturnAudio);
            Content = audioEditor;
            Title = Localization.Text("Audio clip editor");
            MinWidth = 640; MinHeight = 470;
            if (WindowState == WindowState.Normal) { Width = Math.Max(Width, 800); Height = Math.Max(Height, 540); }
            void ReturnAudio()
            {
                audioEditor?.Dispose(); audioEditor = null;
                if (closed) return;
                Content = previousContent; Title = previousTitle;
                MinWidth = previousMinimum.Width; MinHeight = previousMinimum.Height;
                WindowState = WindowState.Normal; Width = previousSize.Width; Height = previousSize.Height; WindowState = previousState;
                if (ready) video.Position = position;
                UpdatePosition();
                if (resume) Play();
            }
        }

        void OpenEditor()
        {
            if (hostedEditor != null || closed) return;
            if (fullscreen) ToggleFullscreen();
            bool resumePlayback = playing;
            TimeSpan resumePosition = video.Position;
            Pause(); hideTimer.Stop();
            var playerContent = Content;
            var playerTitle = Title;
            var playerSize = new Size(Width, Height);
            var playerMinimum = new Size(MinWidth, MinHeight);
            var playerState = WindowState;
            var playerTopmost = Topmost;
            try
            {
                var editor = new MediaTimelineWindow(currentPath, initialPosition: resumePosition.TotalSeconds, host: this);
                hostedEditor = editor;
                var editorView = editor.AttachToPlayer(this, Return, exportedPath => { Return(); if (!closed) SwitchTrack(exportedPath, true); });
                MinWidth = 960; MinHeight = 690;
                if (WindowState == WindowState.Normal) { Width = Math.Max(Width, 1360); Height = Math.Max(Height, 890); }
                Topmost = false;
                Title = Localization.Text("MayBi timeline editor");
                Content = editorView;
                editorView.Focusable = true; editorView.Focus();
            }
            catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or IOException)
            {
                Return();
                NotifyFrame(Localization.Text("The editor could not be opened. Try again."));
            }

            void Return()
            {
                hostedEditor?.DisposeHostedEditor(); hostedEditor = null;
                if (closed) return;
                Content = playerContent; Title = playerTitle;
                MinWidth = playerMinimum.Width; MinHeight = playerMinimum.Height;
                WindowState = WindowState.Normal; Width = playerSize.Width; Height = playerSize.Height; WindowState = playerState;
                Topmost = playerTopmost;
                if (ready) video.Position = resumePosition;
                UpdatePosition(); Reveal(); video.Focus();
                if (resumePlayback) Play();
            }
        }

        void OpenLibrary()
        {
            Pause();
            LocalMediaRegistration.LaunchWorkspace(currentPath);
        }

        async Task LoadVideoFolder(string source)
        {
            try
            {
                var paths = await Task.Run(() => Directory.EnumerateFiles(Path.GetDirectoryName(source)!)
                    .Where(MediaLibraryCatalog.IsVideo).Take(2048).Append(source).Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderBy(Path.GetFileName, StringComparer.CurrentCultureIgnoreCase).ToArray());
                if (closed) return;
                playlist = paths;
                refreshNavigation();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }

        bool MoveVideo(int step)
        {
            if (playlist.Length < 2 || casting?.IsActive == true) return false;
            int index = Array.FindIndex(playlist, item => item.Equals(currentPath, StringComparison.OrdinalIgnoreCase));
            if (shuffleVideos && step > 0)
            {
                int candidate = Random.Shared.Next(playlist.Length - 1);
                if (candidate >= index) candidate++;
                SwitchTrack(playlist[candidate], true);
                return true;
            }
            int next = index + step;
            if (next < 0 || next >= playlist.Length) return false;
            SwitchTrack(playlist[next], true);
            return true;
        }

        void ToggleCompact()
        {
            if (fullscreen) ToggleFullscreen();
            if (compactFrom is { } normal)
            {
                WindowState = WindowState.Normal;
                Left = normal.Bounds.Left; Top = normal.Bounds.Top;
                Width = normal.Bounds.Width; Height = normal.Bounds.Height;
                Topmost = normal.Topmost || pin.IsChecked == true;
                WindowState = normal.State;
                compactFrom = null;
                return;
            }
            Rect bounds = WindowState == WindowState.Normal ? new Rect(Left, Top, ActualWidth, ActualHeight) : RestoreBounds;
            compactFrom = (bounds, WindowState, Topmost);
            var work = Forms.Screen.FromHandle(new WindowInteropHelper(this).Handle).WorkingArea;
            var dpi = VisualTreeHelper.GetDpi(this);
            disclosure.SetExpanded(false);
            WindowState = WindowState.Normal;
            Topmost = true;
            Width = Math.Max(MinWidth, Math.Min(400, work.Width / dpi.DpiScaleX - 30));
            Height = Math.Max(MinHeight, Math.Min(290, work.Height / dpi.DpiScaleY - 30));
            Left = work.Right / dpi.DpiScaleX - Width - 16;
            Top = work.Bottom / dpi.DpiScaleY - Height - 16;
        }

        void ShowProperties()
        {
            var info = new StackPanel { Margin = new(18) };
            var properties = new StableWindow
            {
                Owner = this, Title = Localization.Text("Media properties"), Width = 460, SizeToContent = SizeToContent.Height,
                MaxHeight = 530, ResizeMode = ResizeMode.NoResize, WindowStartupLocation = WindowStartupLocation.CenterOwner,
                ShowInTaskbar = false, Background = LocalMediaDisclosure.PanelFill
            };
            LocalMediaDisclosure.AddPanelHeader(info, Localization.Text("Media properties"), "Close", properties.Close);
            AddProperty("Name", Path.GetFileName(currentPath));
            AddProperty("Location", Path.GetDirectoryName(currentPath) ?? "");
            try { AddProperty("Size", Localization.Format("{0:N0} bytes", new FileInfo(currentPath).Length)); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            if (video.NaturalVideoWidth > 0) AddProperty("Resolution", $"{video.NaturalVideoWidth} × {video.NaturalVideoHeight}");
            if (video.NaturalDuration.HasTimeSpan) AddProperty("Duration", PositionText(video.NaturalDuration.TimeSpan));
            properties.Content = new ScrollViewer { Content = info, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            properties.Show();

            void AddProperty(string label, string value)
            {
                info.Children.Add(UI.Caption(label, 11, LocalMediaDisclosure.PanelMutedText));
                var field = UI.Text(value, 13, LocalMediaDisclosure.PanelText);
                field.TextWrapping = TextWrapping.Wrap;
                field.Margin = new(0, 2, 0, 10);
                info.Children.Add(field);
            }
        }

        async void CastVideo()
        {
            if (!ready || closed) return;
            casting ??= new LocalVideoCasting(this, key => { if (!closed) NotifyFrame(Localization.Text(key)); }, active =>
            {
                if (active && !closed) Pause();
            });
            if (casting.IsActive) await casting.DisconnectAsync();
            else await casting.ShowPickerAsync(currentPath, video.Position);
        }

        async Task ApplyEqualizer(string preset, LocalVideoEqualizer.Options? custom = null)
        {
            var requested = custom ?? LocalVideoEqualizer.Preset(preset);
            if (!ready || closed || casting?.IsActive == true || equalizerPreset == preset && equalizerOptions == requested && equalizerCancellation == null) return;
            equalizerCancellation?.Cancel();
            using var pending = new CancellationTokenSource();
            equalizerCancellation = pending;
            string source = currentPath;
            LocalVideoEqualizer.Lease? prepared = null;
            try
            {
                NotifyFrame(Localization.Text("Preparing equalized audio…"));
                prepared = await LocalVideoEqualizer.PrepareAsync(source, requested, pending.Token);
                if (closed || pending.IsCancellationRequested || currentPath != source) return;
                equalizerPreset = preset;
                equalizerOptions = requested;
                SwitchTrack(source, playing, video.Position, prepared);
                prepared = null;
                NotifyFrame("");
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or NotSupportedException or ArgumentException or TimeoutException)
            {
                if (!closed && !pending.IsCancellationRequested)
                    NotifyFrame(Localization.Text("Could not apply the equalizer to this video."));
            }
            finally
            {
                prepared?.Dispose();
                if (ReferenceEquals(equalizerCancellation, pending)) equalizerCancellation = null;
            }
        }

        void AdjustEqualizer()
        {
            if (!ready || closed || casting?.IsActive == true) return;
            var panel = new StackPanel { Margin = new(18) };
            var editor = new StableWindow
            {
                Owner = this, Title = Localization.Text("Equalizer"), Width = 380, SizeToContent = SizeToContent.Height,
                ResizeMode = ResizeMode.NoResize, WindowStartupLocation = WindowStartupLocation.CenterOwner,
                ShowInTaskbar = false, Background = LocalMediaDisclosure.PanelFill, Content = panel
            };
            LocalMediaDisclosure.AddPanelHeader(panel, Localization.Text("Equalizer"), "Close", editor.Close);
            var bass = Band("Bass", equalizerOptions.BassDb);
            var mid = Band("Midrange", equalizerOptions.MidDb);
            var treble = Band("Treble", equalizerOptions.TrebleDb);
            var apply = UI.CaptionButton("Apply", () =>
            {
                editor.Close();
                _ = ApplyEqualizer("Custom", new(bass.Value, mid.Value, treble.Value));
            }, primary: true);
            apply.HorizontalAlignment = HorizontalAlignment.Right;
            panel.Children.Add(apply);
            editor.ShowDialog();

            Slider Band(string label, double value)
            {
                var row = new DockPanel();
                var gain = UI.Text("", 12, LocalMediaDisclosure.PanelMutedText);
                var slider = new Slider { Minimum = -12, Maximum = 12, Value = value, TickFrequency = 1, IsSnapToTickEnabled = true, IsMoveToPointEnabled = true };
                void ShowValue() => gain.Text = slider.Value.ToString("+0;-0;0", Localization.DisplayCulture) + " dB";
                ShowValue();
                slider.ValueChanged += (_, _) => ShowValue();
                UI.LocalizedName(slider, label);
                DockPanel.SetDock(gain, Dock.Right);
                row.Children.Add(gain);
                row.Children.Add(UI.Caption(label, 13, LocalMediaDisclosure.PanelText));
                panel.Children.Add(row);
                panel.Children.Add(slider);
                return slider;
            }
        }

        MenuItem CreateSeekMenu()
        {
            var menu=LocalMediaMenu.Item("Seek steps","clock");
            menu.Items.Add(Choose("Rewind step",true));
            menu.Items.Add(Choose("Fast-forward step",false));
            return menu;

            MenuItem Choose(string label,bool backwards)
            {
                var group=LocalMediaMenu.Item(label,backwards?"back":"chevron-right");
                foreach (int step in Settings.MediaSeekSteps)
                {
                    var value=new MenuItem { Header=Localization.Format("{0} s",step), IsCheckable=true };
                    group.SubmenuOpened+=(_,_)=>value.IsChecked=step==(backwards?rewindSeconds:forwardSeconds);
                    value.Click+=(_,_) =>
                    {
                        if (backwards) rewindSeconds=step; else forwardSeconds=step;
                        updateSeekLabels();
                    };
                    group.Items.Add(value);
                }
                return group;
            }
        }

        static MenuItem CreateMenuItem(string name,string glyph,Action? action=null,string shortcut="") =>
            LocalMediaMenu.Item(name,glyph,action,shortcut);

        void BuildVideoChrome()
        {
            const string moreGlyph = "M 5 12 H 6 M 11.5 12 H 12.5 M 18 12 H 19";
            const string screenGlyph = "M 9 4 H 4 V 9 M 15 4 H 20 V 9 M 20 15 V 20 H 15 M 4 15 V 20 H 9";
            const string volumeGlyph = "M 3 9 H 7 L 12 5 V 19 L 7 15 H 3 Z M 15 9 Q 18 12 15 15 M 18 6 Q 23 12 18 18";
            const string subtitleGlyph = "M 4 6 H 20 Q 21 6 21 7 V 17 Q 21 18 20 18 H 4 Q 3 18 3 17 V 7 Q 3 6 4 6 Z M 7 13 H 11 M 14 13 H 17";
            const string compactGlyph = "M 3 5 H 21 V 19 H 3 Z M 12 12 H 18 V 16 H 12 Z";
            const string repeatGlyph = "M 5 10 V 8 Q 5 6 8 6 H 19 M 16 3 L 19 6 L 16 9 M 19 14 V 16 Q 19 18 16 18 H 5 M 8 15 L 5 18 L 8 21";
            const string shuffleGlyph = "M 4 7 H 7 C 11 7 13 17 17 17 H 20 M 17 14 L 20 17 L 17 20 M 4 17 H 7 Q 9 17 10 15 M 14 9 Q 15 7 17 7 H 20 M 17 4 L 20 7 L 17 10";
            Button Button(string label, string graphic, Action action) => LocalVideoChrome.Button(label, graphic, action);
            StackPanel Row() => new() { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var strip = Row();
            var shuffle = ToggleButtonWithIcon("Shuffle videos", shuffleGlyph, () => shuffleVideos = !shuffleVideos, () => shuffleVideos);
            var previous = Button("Previous video", "M 5 6 V 18 M 18 6 L 9 12 L 18 18 Z", () => MoveVideo(-1));
            var next = Button("Next video", "M 19 6 V 18 M 6 6 L 15 12 L 6 18 Z", () => MoveVideo(1));
            var repeat = ToggleButtonWithIcon("Repeat video", repeatGlyph, () => repeatVideo = !repeatVideo, () => repeatVideo);
            var rewind = TimeButton("Rewind step", "M 3 4 V 9 H 8 M 3 9 A 9 9 0 0 1 21 11 L 20 14", () => SeekBy(-rewindSeconds),out var rewindMark);
            var jump = TimeButton("Fast-forward step", "M 21 4 V 9 H 16 M 21 9 A 9 9 0 0 0 3 11 L 4 14", () => SeekBy(forwardSeconds),out var jumpMark);
            updateSeekLabels = () =>
            {
                UpdateTransportSeekLabels();
                LabelSeekButton(rewind,true,rewindSeconds);
                LabelSeekButton(jump,false,forwardSeconds);
                rewindMark.Text=rewindSeconds.ToString(Localization.DisplayCulture);
                jumpMark.Text=forwardSeconds.ToString(Localization.DisplayCulture);
            };
            updateSeekLabels();
            LocalVideoChrome.StyleTransport(play, Icons.Create("play", 15, LocalVideoChrome.TransportInk));
            LocalVideoChrome.StyleTransport(pause, Icons.Create("pause", 15, LocalVideoChrome.TransportInk));
            foreach (var control in new FrameworkElement[] { shuffle, previous, rewind, playPause, jump, next, repeat }) strip.Children.Add(control);
            LocalVideoChrome.StyleSeek(seek);
            transport.Margin = new(0);
            currentTime.Margin = new(0);
            refreshNavigation = () =>
            {
                int index = Array.FindIndex(playlist, file => file.Equals(currentPath, StringComparison.OrdinalIgnoreCase));
                previous.IsEnabled = index > 0;
                next.IsEnabled = index + 1 < playlist.Length || shuffleVideos && playlist.Length > 1;
                shuffle.IsEnabled = playlist.Length > 1;
            };
            refreshNavigation();
            rewind.SetBinding(IsEnabledProperty, new System.Windows.Data.Binding(nameof(IsEnabled)) { Source = seek });
            jump.SetBinding(IsEnabledProperty, new System.Windows.Data.Binding(nameof(IsEnabled)) { Source = seek });
            var actions = Row(); var smallActions = Row();
            ContextMenu NewMenu() => LocalMediaMenu.Create(preferences);
            var more = NewMenu(); var sound = NewMenu(); var subtitle = NewMenu();
            void ShowMenu(Button button, ContextMenu menu)
            {
                menu.PlacementTarget = button;
                videoPopupOpen = true;
                menu.IsOpen = true;
            }
            foreach (var popup in new[] { more, sound, subtitle })
            {
                popup.Closed += (_, _) => { videoPopupOpen = false; ScheduleHide(); };
            }
            Button MenuButton(string label, string glyph, ContextMenu popup)
            {
                var anchor = Button(label, glyph, () => { });
                anchor.ContextMenu = popup;
                anchor.Click += (_, _) => ShowMenu(anchor, popup);
                return anchor;
            }
            actions.Children.Add(MenuButton("Subtitles", subtitleGlyph, subtitle));
            actions.Children.Add(MenuButton("Volume", volumeGlyph, sound));
            actions.Children.Add(Button("Fullscreen", screenGlyph, ToggleFullscreen));
            actions.Children.Add(Button("Compact video", compactGlyph, ToggleCompact));
            actions.Children.Add(MenuButton("More video actions", moreGlyph, more));
            smallActions.Children.Add(Button("Fullscreen", screenGlyph, ToggleFullscreen));
            smallActions.Children.Add(MenuButton("More video actions", moreGlyph, more));

            var volumeAdjust = new Slider
            {
                Minimum = 0, Maximum = 1, Width = 180, IsMoveToPointEnabled = true,
                Margin = new(6, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center
            };
            UI.LocalizedName(volumeAdjust, "Playback volume");
            volumeAdjust.SetBinding(Slider.ValueProperty, new System.Windows.Data.Binding(nameof(Slider.Value))
            { Source = volume, Mode = System.Windows.Data.BindingMode.TwoWay });
            LocalVideoChrome.StyleSeek(volumeAdjust);
            sound.Items.Add(new MenuItem
            {
                Header = volumeAdjust, StaysOpenOnClick = true
            });
            sound.Items.Add(CreateMenuItem("Mute", "muted", ToggleMute));
            var audioMenu = CreateMenuItem("Volume", "volume");
            for (int i = 0; i <= 4; i++)
            {
                int level = i;
                var item = new MenuItem { Header = (level / 4.0).ToString("P0", Localization.DisplayCulture) };
                item.Click += (_, _) => volume.Value = level / 4.0;
                audioMenu.Items.Add(item);
            }
            audioMenu.Items.Add(CreateMenuItem("Mute", "muted", ToggleMute));

            void AddSubtitleItems(ItemsControl parent)
            {
                var automatic = CreateMenuItem("Use matching subtitle file", "file-text", () =>
                {
                    string? found = LocalVideoSubtitles.FindSidecar(currentPath);
                    ChooseCaptions(found, true);
                    NotifyFrame(found == null ? Localization.Text("No matching SRT or VTT file was found.") : "");
                });
                parent.Items.Add(automatic);
                parent.Items.Add(CreateMenuItem("Open subtitle file…", "folder", () =>
                {
                    var picker = new OpenFileDialog { Title = Localization.Text("Open subtitle file…"), Filter = "SRT / WebVTT|*.srt;*.vtt" };
                    if (picker.ShowDialog(this) == true) ChooseCaptions(picker.FileName, true);
                }));
                parent.Items.Add(CreateMenuItem("Turn subtitles off", "x", () => { ChooseCaptions(null, false); NotifyFrame(""); }));
            }

            AddSubtitleItems(subtitle);
            more.Items.Add(CreateMenuItem("Media properties", "file-text", ShowProperties, "Ctrl+I"));
            more.Items.Add(CreateMenuItem("Open in MayBi editor", "settings-film", OpenEditor));
            more.Items.Add(CreateMenuItem("Open media in a new window","folder",()=>LocalMediaRegistration.PickViewerFile(this),"Ctrl+O"));
            more.Items.Add(CreateMenuItem("Open a photo or video beside this file","dock-rail",()=>comparison?.Pick()));
            more.Items.Add(CreateMenuItem("Open media library", "folder", OpenLibrary));
            var stopItem = CreateMenuItem("Stop", "stop", Stop);
            stopItem.SetBinding(IsEnabledProperty, new System.Windows.Data.Binding(nameof(IsEnabled)) { Source = stop });
            more.Items.Add(stopItem);
            var rangeMenu = CreateMenuItem("A–B", "reset");
            AddRangeCommand("Set A", "nav-focus", setA);
            AddRangeCommand("Set B", "nav-focus", setB);
            AddRangeCommand("Clear A–B", "reset", clear);
            rangeMenu.Items.Add(new Separator());
            AddRangeCommand("Export clip…", "save-file", exportClip);
            AddRangeCommand("Cancel export", "x", cancelExport, true);
            var rangeState = new MenuItem { IsEnabled = false };
            var exportState = new MenuItem { IsEnabled = false };
            rangeMenu.Items.Add(rangeState); rangeMenu.Items.Add(exportState);
            rangeMenu.SubmenuOpened += (_, _) =>
            {
                rangeState.Header = loopStatus.Text;
                exportState.Header = clipStatus.Text;
                exportState.Visibility = string.IsNullOrWhiteSpace(clipStatus.Text) ? Visibility.Collapsed : Visibility.Visible;
            };
            more.Items.Add(rangeMenu);

            void AddRangeCommand(string label, string glyph, Button command, bool transient = false)
            {
                var item = CreateMenuItem(label, glyph, () =>
                {
                    command.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, command));
                    if (!transient && command != exportClip) NotifyFrame(loopStatus.Text);
                });
                item.ToolTip = command.ToolTip ?? Localization.Text(label);
                item.SetBinding(IsEnabledProperty, new System.Windows.Data.Binding(nameof(IsEnabled)) { Source = command });
                if (transient) item.SetBinding(VisibilityProperty, new System.Windows.Data.Binding(nameof(Visibility)) { Source = command });
                rangeMenu.Items.Add(item);
            }
            var equalizer = CreateMenuItem("Equalizer", "mixer", null, "Ctrl+Shift+E");
            foreach (var preset in new[] { ("Flat", "Flat sound"), ("Bass", "Bass boost"), ("Voice", "Clear dialogue"), ("Bright", "Bright sound") })
            {
                var item = CreateMenuItem(preset.Item2, "music-outline", () => _ = ApplyEqualizer(preset.Item1));
                item.IsCheckable = true;
                equalizer.SubmenuOpened += (_, _) => item.IsChecked = equalizerPreset == preset.Item1;
                equalizer.Items.Add(item);
            }
            equalizer.Items.Add(new Separator());
            equalizer.Items.Add(CreateMenuItem("Adjust equalizer…", "mixer", AdjustEqualizer));
            more.Items.Add(equalizer);
            var speedMenu = CreateMenuItem("Playback speed", "nav-focus");
            for (int i = 0; i < speeds.Length; i++)
            {
                int index = i;
                var item = new MenuItem { Header = speed.Items[i], IsCheckable = true };
                speedMenu.SubmenuOpened += (_, _) => item.IsChecked = speed.SelectedIndex == index;
                item.Click += (_, _) => speed.SelectedIndex = index;
                speedMenu.Items.Add(item);
            }
            more.Items.Add(speedMenu);
            more.Items.Add(CreateMenuItem("Cast to device", "screen", CastVideo, "Ctrl+K"));
            var movieOptions = CreateMenuItem("Video settings", "nav-settings");
            AddOption("Fill video area", fillVideo, "fit-frame");
            AddOption("Auto-hide video controls", autoHide, "widget-eye-off");
            AddOption("Keep on top", pin, "settings-pin");
            movieOptions.Items.Add(CreateMenuItem("Compact video", "screen", ToggleCompact));
            movieOptions.Items.Add(CreateMenuItem("Fullscreen", "screen", ToggleFullscreen, "F"));
            movieOptions.Items.Add(CreateSeekMenu());
            more.Items.Add(movieOptions);
            more.Items.Add(new Separator());
            var subtitleMenu = CreateMenuItem("Subtitles", "file-text");
            AddSubtitleItems(subtitleMenu);
            more.Items.Add(subtitleMenu);
            more.Items.Add(audioMenu);

            videoChrome = new LocalVideoChrome(this, media, frameName, transport, strip, actions, smallActions, captionPlate, OpenLibrary);
            videoChrome.SetBackdrop(video);
            PreviewKeyDown += (_, e) =>
            {
                if (hostedEditor != null || audioEditor != null) return;
                if (e.Key == Key.I && Keyboard.Modifiers == ModifierKeys.Control) ShowProperties();
                else if (e.Key == Key.K && Keyboard.Modifiers == ModifierKeys.Control) CastVideo();
                else if (e.Key == Key.E && Keyboard.Modifiers == (ModifierKeys.Control | ModifierKeys.Shift)) AdjustEqualizer();
                else return;
                e.Handled = true;
            };

            void AddOption(string label, CheckBox option, string glyph)
            {
                var item = CreateMenuItem(label, glyph, () =>
                {
                    option.IsChecked = option.IsChecked != true;
                    option.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, option));
                });
                item.IsCheckable = true;
                movieOptions.SubmenuOpened += (_, _) => item.IsChecked = option.IsChecked == true;
                movieOptions.Items.Add(item);
            }

            Button ToggleButtonWithIcon(string label, string geometry, Action action, Func<bool> active)
            {
                var button = Button(label, geometry, () => { });
                button.Click += (_, _) =>
                {
                    action(); refreshNavigation();
                    button.Background = active() ? LocalMediaDisclosure.TileFill : Brushes.Transparent;
                    System.Windows.Automation.AutomationProperties.SetItemStatus(button, active() ? Localization.Text("On") : Localization.Text("Off"));
                };
                return button;
            }

            Button TimeButton(string label,string geometry,Action action,out TextBlock mark)
            {
                var button = Button(label, geometry, action);
                mark = UI.Text("", 9, LocalMediaDisclosure.PanelText);
                mark.FontWeight = FontWeights.SemiBold;
                Typography.SetNumeralAlignment(mark, FontNumeralAlignment.Tabular);
                mark.HorizontalAlignment = HorizontalAlignment.Center;
                mark.VerticalAlignment = VerticalAlignment.Center;
                mark.Margin = new(0, 8, 0, 0);
                var content = new Grid { IsHitTestVisible = false };
                var graphic = (FrameworkElement)button.Content;
                button.Content = null;
                content.Children.Add(graphic);
                content.Children.Add(mark);
                button.Content = content;
                return button;
            }

            void ToggleMute()
            {
                mute.IsChecked = mute.IsChecked != true;
                video.IsMuted = mute.IsChecked == true;
            }
        }
    }

    private void AttachVideoSizing(FrameworkElement stage, Func<MediaElement?> currentVideo)
    {
        HwndSource? source = null;
        SourceInitialized += (_, _) =>
        {
            source = HwndSource.FromHwnd(new WindowInteropHelper(this).Handle);
            source?.AddHook(OnSizing);
        };
        Closed += (_, _) => source?.RemoveHook(OnSizing);

        IntPtr OnSizing(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (message != LocalMediaDisclosure.WmSizing || WindowState != WindowState.Normal || ResizeMode == ResizeMode.NoResize || lParam == IntPtr.Zero ||
                currentVideo() is not { NaturalVideoWidth: > 0, NaturalVideoHeight: > 0 } element || stage.ActualHeight <= 0 ||
                !Native.GetWindowRect(hwnd, out var bounds)) return IntPtr.Zero;

            int nativeEdge = wParam.ToInt32();
            if (nativeEdge is < (int)SizingEdge.Left or > (int)SizingEdge.BottomRight) return IntPtr.Zero;
            var edge = (SizingEdge)nativeEdge;
            var dpi = VisualTreeHelper.GetDpi(this);
            int otherHeight = Math.Max(0, bounds.Bottom - bounds.Top - (int)Math.Round(stage.ActualHeight * dpi.DpiScaleY));
            var workArea = Forms.Screen.FromHandle(hwnd).WorkingArea;
            var proposed = Marshal.PtrToStructure<Native.Rect>(lParam);
            var fitted = ConstrainVideoSize(proposed, edge, (double)element.NaturalVideoWidth / element.NaturalVideoHeight, otherHeight,
                (int)Math.Ceiling(MinWidth * dpi.DpiScaleX), (int)Math.Ceiling(MinHeight * dpi.DpiScaleY), workArea.Width, workArea.Height);
            Marshal.StructureToPtr(fitted, lParam, false);
            handled = true;
            return new IntPtr(1);
        }
    }

    internal static Native.Rect ConstrainVideoSize(Native.Rect bounds, SizingEdge edge, double aspect, int otherHeight,
        int minWidth, int minHeight, int maxWidth, int maxHeight)
    {
        double minimumStage = Math.Max(1, Math.Max(minHeight - otherHeight, minWidth / aspect));
        double maximumStage = Math.Min(maxHeight - otherHeight, maxWidth / aspect);
        if (maximumStage < minimumStage) return bounds;

        int width = bounds.Right - bounds.Left;
        int height = bounds.Bottom - bounds.Top;
        bool horizontal = edge is SizingEdge.Left or SizingEdge.Right;
        bool vertical = edge is SizingEdge.Top or SizingEdge.Bottom;
        // Corner drags use the closest size on the video's aspect-ratio line.
        double stage = horizontal ? width / aspect : vertical ? height - otherHeight : (width * aspect + height - otherHeight) / (aspect * aspect + 1);
        stage = Math.Clamp(stage, minimumStage, maximumStage);
        int fittedWidth = (int)Math.Round(stage * aspect);
        int fittedHeight = (int)Math.Round(stage) + otherHeight;
        int left = vertical ? bounds.Left + (width - fittedWidth) / 2 :
            edge is SizingEdge.Left or SizingEdge.TopLeft or SizingEdge.BottomLeft ? bounds.Right - fittedWidth : bounds.Left;
        int top = horizontal ? bounds.Top + (height - fittedHeight) / 2 :
            edge is SizingEdge.Top or SizingEdge.TopLeft or SizingEdge.TopRight ? bounds.Bottom - fittedHeight : bounds.Top;
        return new Native.Rect { Left = left, Top = top, Right = left + fittedWidth, Bottom = top + fittedHeight };
    }

    private static TextBlock TimeLabel()
    {
        var label = UI.Text("0:00", 12, LocalMediaDisclosure.PanelText);
        label.TextWrapping = TextWrapping.NoWrap;
        Typography.SetNumeralAlignment(label, FontNumeralAlignment.Tabular);
        return label;
    }

    private static Button TransportButton(string caption, string icon)
    {
        var button = new Button
        {
            Content = Icons.Create(icon, 18, Accessibility.HighContrast ? SystemColors.HighlightTextBrush : SettingsTheme.LimeInk),
            Background = Accessibility.HighContrast ? SystemColors.HighlightBrush : SettingsTheme.Lime,
            Height = 40,
            Width = 40,
            Margin = new Thickness(0),
            Padding = new Thickness(0),
            Tag = new CornerRadius(12),
            HorizontalContentAlignment = HorizontalAlignment.Center,
            ToolTip = Localization.Text(caption)
        };
        UI.LocalizedName(button, caption);
        Motion.Button(button);
        return button;
    }

    private static Button SecondaryButton(string caption, Action action, object? content = null)
    {
        var button = UI.CaptionButton(caption, action);
        if (content != null) button.Content = content;
        button.ToolTip = Localization.Text(caption);
        button.MinHeight = 34;
        button.MinWidth = 40;
        button.Background = LocalMediaDisclosure.TileFill;
        button.BorderBrush = LocalMediaDisclosure.Separator;
        button.Tag = new CornerRadius(9);
        button.FontSize = 12;
        button.Padding = new Thickness(10, 6, 10, 6);
        button.Margin = new Thickness(0, 2, 6, 2);
        return button;
    }

    private static FrameworkElement ToolContent(string icon, string text)
    {
        var glyph = Icons.Create(icon, 15, LocalMediaDisclosure.PanelMutedText);
        glyph.Margin = new(0, 0, 6, 0);
        return UI.Row(glyph, UI.Text(text, 12, LocalMediaDisclosure.PanelText));
    }

    private static StackPanel AddSection(Panel panel, string caption)
    {
        var section = new StackPanel();
        var heading = UI.Caption(caption, 13, LocalMediaDisclosure.PanelText);
        heading.FontWeight = FontWeights.SemiBold;
        heading.Margin = new Thickness(0, 0, 0, 8);
        section.Children.Add(heading);
        panel.Children.Add(new Border
        {
            BorderThickness = new Thickness(0, 1, 0, 0),
            BorderBrush = LocalMediaDisclosure.Separator,
            Padding = new Thickness(0, 12, 0, 0),
            Margin = new Thickness(0, 0, 0, 14),
            Child = section
        });
        return section;
    }
}
