using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace MayBi;

internal sealed class LocalMediaComparison
{
    private readonly Window owner;
    private readonly ColumnDefinition dividerColumn = new() { Width = new(0) };
    private readonly ColumnDefinition secondaryColumn = new() { Width = new(0) };
    private readonly Grid side = new() { Background = LocalMediaDisclosure.StageFill, ClipToBounds=true };
    private readonly ContentControl content = new() { HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch };
    private readonly TextBlock title = UI.Text("", 12, LocalMediaDisclosure.PanelText);
    private MediaElement? player;
    private readonly System.Threading.SemaphoreSlim imageDecode = new(1,1);
    private int generation;
    internal Grid View { get; } = new() { Background = LocalMediaDisclosure.StageFill, AllowDrop = true };
    internal bool IsOpen => side.Visibility == Visibility.Visible;
    internal bool SecondaryHasKeyboardFocus => side.IsKeyboardFocusWithin;

    internal LocalMediaComparison(Window owner, FrameworkElement primary)
    {
        this.owner = owner;
        View.ColumnDefinitions.Add(new());
        View.ColumnDefinitions.Add(dividerColumn);
        View.ColumnDefinitions.Add(secondaryColumn);
        View.Children.Add(primary);
        var divider = new GridSplitter
        {
            Width = 5, Background = LocalMediaDisclosure.Separator, HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch, ResizeDirection = GridResizeDirection.Columns,
            ResizeBehavior = GridResizeBehavior.PreviousAndNext, Visibility = Visibility.Collapsed
        };
        UI.Named(divider, "Resize media panels");
        Grid.SetColumn(divider, 1);
        View.Children.Add(divider);
        var bar = new DockPanel { LastChildFill = true, Margin = new(1,0,2,0) };
        var header = new Border
        {
            VerticalAlignment=VerticalAlignment.Top, Margin=new(10,7,10,0), Height=30,
            CornerRadius=new(9), BorderBrush=LocalVideoChrome.GlassRim(), BorderThickness=new(1)
        };
        var dismiss = LocalVideoChrome.Button("Close comparison panel", "M7 7L17 17M17 7L7 17", Close);
        DockPanel.SetDock(dismiss, Dock.Right);
        bar.Children.Add(dismiss);
        title.Margin = new(10, 0, 6, 0);
        title.VerticalAlignment = VerticalAlignment.Center;
        title.TextTrimming = TextTrimming.CharacterEllipsis;
        bar.Children.Add(title);
        side.Children.Add(content);
        side.Children.Add(header);
        var headerGlass = new LocalVideoChrome.GlassPanel(header,bar,9);
        header.SizeChanged+=(_,_)=>headerGlass.Refresh(content);
        side.SizeChanged+=(_,_)=>headerGlass.Refresh(content);
        header.Loaded+=(_,_)=>headerGlass.Refresh(content);
        side.Visibility = Visibility.Collapsed;
        AutomationProperties.SetAutomationId(side, "MayBiMediaComparisonPane");
        side.IsVisibleChanged += (_, _) => divider.Visibility = IsOpen ? Visibility.Visible : Visibility.Collapsed;
        Grid.SetColumn(side, 2);
        View.Children.Add(side);
        View.PreviewDragOver += (_, e) =>
        {
            e.Effects = (e.AllowedEffects & DragDropEffects.Copy) != 0 && DroppedPath(e.Data) != null
                ? DragDropEffects.Copy : DragDropEffects.None;
            e.Handled = true;
        };
        View.PreviewDrop += async (_, e) =>
        {
            e.Handled = true;
            if (DroppedPath(e.Data) is string path) await OpenAsync(path);
        };
        View.IsVisibleChanged += (_, _) => { if (!View.IsVisible) player?.Pause(); };
        owner.Closed += (_, _) => Close();
    }

    private static string? DroppedPath(IDataObject data) =>
        data.GetDataPresent(DataFormats.FileDrop, false) && data.GetData(DataFormats.FileDrop, false) is string[] files
            ? files.Take(16).FirstOrDefault(path=>Path.IsPathFullyQualified(path) &&
                !path.StartsWith(@"\\",StringComparison.Ordinal) &&
                (LocalPhotoViewerWindow.IsSupportedImage(path) || MediaLibraryCatalog.IsVideo(path))) : null;

    private static bool SupportedPath(string path) => LocalMiniPlayerWindow.IsLocalFile(path) &&
        (LocalPhotoViewerWindow.IsSupportedImage(path) || MediaLibraryCatalog.IsVideo(path));

    internal async void Pick()
    {
        var picker=new Microsoft.Win32.OpenFileDialog
        {
            Title=Localization.Text("Open a photo or video beside this file"),
            Filter=Localization.Text("Photos and videos")+"|*.jpg;*.jpeg;*.png;*.bmp;*.gif;*.tif;*.tiff;*.webp;*.mp4;*.m4v;*.wmv;*.avi;*.mov;*.mkv;*.webm",
            CheckFileExists=true
        };
        if (picker.ShowDialog(owner)==true) await OpenAsync(picker.FileName);
    }

    internal async Task OpenAsync(string path)
    {
        if (!SupportedPath(path)) return;
        Close();
        int requested = generation;
        title.Text = Path.GetFileName(path);
        title.ToolTip = title.Text;
        dividerColumn.Width = new(5);
        secondaryColumn.Width = new(1, GridUnitType.Star);
        side.Visibility = Visibility.Visible;
        if (owner.WindowState == WindowState.Normal)
            owner.Width = Math.Max(owner.MinWidth, Math.Max(owner.ActualWidth, Math.Min(960, SystemParameters.WorkArea.Width - 24)));
        if (!LocalPhotoViewerWindow.IsSupportedImage(path))
        {
            ShowVideo(path);
            return;
        }
        content.Content = Notice("Opening media…");
        try
        {
            await imageDecode.WaitAsync();
            try
            {
                if (requested != generation) return;
                var decoded = await Task.Run(() => LocalPhotoViewerWindow.Decode(path,1600));
                if (requested == generation) content.Content = new Image { Source = decoded.Source, Stretch = Stretch.Uniform };
            }
            finally { imageDecode.Release(); }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException or NotSupportedException
            or System.Runtime.InteropServices.COMException or System.Security.SecurityException)
        {
            if (requested == generation) content.Content = Notice("This image could not be opened.");
        }
    }

    private void ShowVideo(string path)
    {
        var video = new MediaElement
        {
            LoadedBehavior = MediaState.Manual, UnloadedBehavior = MediaState.Manual,
            Stretch = Stretch.Uniform, ScrubbingEnabled = true, IsMuted = true
        };
        player = video;
        var area = new Grid();
        var commands = new DockPanel { Margin = new(6,3,6,3) };
        var floatingFooter = new Border
        {
            VerticalAlignment=VerticalAlignment.Bottom, Margin=new(10,0,10,8),
            CornerRadius=new(11), BorderBrush=LocalVideoChrome.GlassRim(), BorderThickness=new(1)
        };
        var footerGlass=new LocalVideoChrome.GlassPanel(floatingFooter,commands,11);
        var slider = new Slider { Minimum = 0, IsEnabled = false, VerticalAlignment = VerticalAlignment.Center, IsMoveToPointEnabled = true };
        UI.Named(slider, "Comparison video position");
        bool playing = false;
        var play = LocalVideoChrome.Button("Play comparison video", "M8 5L19 12 8 19Z", () => { });
        var mute = LocalVideoChrome.Button("Unmute comparison video", "M3 9H7L12 5V19L7 15H3ZM16 9L21 15M21 9L16 15", () => { });
        bool updating = false;
        var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        timer.Tick += (_, _) => { updating = true; slider.Value = video.Position.TotalSeconds; updating = false; };
        play.Click += (_, _) => SetPlaying(!playing);
        mute.Click += (_, _) => ToggleMute();
        DockPanel.SetDock(play, Dock.Left);
        DockPanel.SetDock(mute, Dock.Right);
        commands.Children.Add(play);
        commands.Children.Add(mute);
        commands.Children.Add(slider);
        area.Children.Add(video);
        area.Children.Add(floatingFooter);
        floatingFooter.SizeChanged+=(_,_)=>footerGlass.Refresh(video);
        area.SizeChanged+=(_,_)=>footerGlass.Refresh(video);
        content.Content = area;
        video.Unloaded += (_, _) => timer.Stop();
        video.IsVisibleChanged += (_, _) => { if (!video.IsVisible && ReferenceEquals(player,video)) SetPlaying(false); };
        slider.ValueChanged += (_, _) => { if (!updating && slider.IsEnabled) video.Position = TimeSpan.FromSeconds(slider.Value); };
        video.MediaOpened += (_, _) =>
        {
            if (video.NaturalDuration.HasTimeSpan)
            {
                slider.Maximum = video.NaturalDuration.TimeSpan.TotalSeconds;
                slider.IsEnabled = true;
            }
            SetPlaying(false);
            footerGlass.Refresh(video);
        };
        video.MediaEnded += (_, _) => SetPlaying(false);
        video.MediaFailed += (_, _) =>
        {
            if (!ReferenceEquals(player, video)) return;
            timer.Stop();
            content.Content = Notice("This video could not be played.");
        };
        video.Source = new Uri(Path.GetFullPath(path));
        // Start the decoder to obtain the first frame; MediaOpened pauses it.
        video.Play();

        void SetPlaying(bool next)
        {
            playing = next;
            if (next)
            {
                if (video.NaturalDuration.HasTimeSpan && video.Position >= video.NaturalDuration.TimeSpan)
                    video.Position = TimeSpan.Zero;
                video.Play();
                timer.Start();
            }
            else { video.Pause(); timer.Stop(); }
            string label = next ? "Pause comparison video" : "Play comparison video";
            play.Content = LocalVideoChrome.Glyph(next ? "M8 5V19M16 5V19" : "M8 5L19 12 8 19Z");
            play.ToolTip = Localization.Text(label);
            UI.Named(play, label);
        }

        void ToggleMute()
        {
            video.IsMuted = !video.IsMuted;
            string label = video.IsMuted ? "Unmute comparison video" : "Mute comparison video";
            mute.ToolTip = Localization.Text(label);
            UI.Named(mute, label);
            mute.Content = Icons.Create(video.IsMuted ? "muted" : "volume", 16, LocalMediaDisclosure.PanelText);
        }
    }

    private static TextBlock Notice(string text) => new()
    {
        Text = Localization.Text(text), Foreground = LocalMediaDisclosure.PanelMutedText,
        HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
        TextWrapping = TextWrapping.Wrap, Margin = new(12)
    };

    internal void Close()
    {
        generation++;
        var old = player;
        player = null;
        old?.Close();
        if (old != null) old.Source = null;
        content.Content = null;
        side.Visibility = Visibility.Collapsed;
        dividerColumn.Width = secondaryColumn.Width = new(0);
        View.ColumnDefinitions[0].Width = new(1, GridUnitType.Star);
    }
}
