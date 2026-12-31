using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Windows.Media.Editing;
using Windows.Storage;

namespace MayBi;

internal static class MediaWorkspaceDiagnostics
{
    internal static async Task Run(App app, string directory, Action<string, bool> check)
    {
        string[] args = Environment.GetCommandLineArgs();
        if (!args.Contains("--isolated-diagnostics", StringComparer.OrdinalIgnoreCase) || !app.DiagnosticMode)
            throw new InvalidOperationException("Media workspace diagnostics require an isolated diagnostic profile.");
        if (!app.Dispatcher.CheckAccess())
            throw new InvalidOperationException("Media workspace diagnostics must run on the application dispatcher.");
        int artworkArgument = Array.IndexOf(args, "--media-artwork-fixtures");
        if (artworkArgument >= 0 && artworkArgument + 1 < args.Length)
        {
            await CheckArtwork(Path.GetFullPath(args[artworkArgument + 1]), directory, check);
            return;
        }
        int sourceArgument = Array.FindIndex(args, value => value == "--timeline-performance-input");
        if (sourceArgument >= 0 && sourceArgument + 1 < args.Length)
        {
            await TimelinePerformanceDiagnostics.Run(args[sourceArgument + 1], directory, check);
            return;
        }
        int fixtureArgument = Array.FindIndex(args, value => value == "--media-workspace-fixtures");
        if (fixtureArgument < 0 || fixtureArgument + 1 >= args.Length)
        {
            check("Media workspace synthetic fixture directory was explicitly supplied", false);
            return;
        }

        Directory.CreateDirectory(directory);
        string run = Path.Combine(directory, "media-workspace-fixture-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(run);
        string supplied = Path.GetFullPath(args[fixtureArgument + 1]);
        string[] names = ["sample.mp4", "sample.wav", "sample-2.mp4"];
        if (names.Any(name => !File.Exists(Path.Combine(supplied, name))))
        {
            check("Media workspace has all three explicitly supplied synthetic sources", false);
            return;
        }
        foreach (string name in names) File.Copy(Path.Combine(supplied, name), Path.Combine(run, name));
        string video = Path.Combine(run, names[0]), audio = Path.Combine(run, names[1]), secondVideo = Path.Combine(run, names[2]);
        if (args.Contains("--local-media-pair-only",StringComparer.OrdinalIgnoreCase))
        {
            await CheckPairedViewers(run,directory,video,audio,check);
            return;
        }
        string profile = Path.Combine(run, "catalog");
        var seed = new MediaLibraryCatalog(profile);
        seed.Add([video, audio, secondVideo]);
        Guid playlist = seed.CreatePlaylist("Synthetic playlist");
        seed.SetPlaylist(playlist, [audio]);
        check("Media workspace uses a fresh synthetic catalog independent of the user profile", seed.Items.Count == 3);

        try { await CheckWorkspace(profile, directory, video, audio, secondVideo, playlist, check); }
        catch (Exception error) { check("Media workspace UI probe completed (" + error.GetType().Name + ")", false); }
        try { await CheckTimelineEditor(video, directory, check); }
        catch (Exception error) { check("Native timeline editor UI probe completed (" + error.GetType().Name + ")", false); }
        try { await CheckNativeExport(run, directory, video, audio, check); }
        catch (Exception error) { check("Media workspace native export probe completed (" + error.GetType().Name + ")", false); }

        if (args.Contains("--timeline-bundled-ffmpeg", StringComparer.OrdinalIgnoreCase))
            await InlineTimelineDiagnostics.Run(video, directory, Path.Combine(run, "encoder-cache"), check);
    }

    private static async Task CheckPairedViewers(string run,string directory,string video,string audio,Action<string,bool> check)
    {
        string photo=Path.Combine(run,"Glass sample.png");
        var shape=new DrawingVisual();
        using (var draw=shape.RenderOpen())
        {
            draw.DrawRectangle(new LinearGradientBrush(Colors.DarkSlateGray,Colors.RosyBrown,30),null,new Rect(0,0,960,640));
            draw.DrawEllipse(Brushes.Wheat,null,new Point(550,270),175,175);
            draw.DrawRectangle(Brushes.DarkCyan,null,new Rect(30,400,900,55));
        }
        var bitmap=new RenderTargetBitmap(960,640,96,96,PixelFormats.Pbgra32);
        bitmap.Render(shape);
        var png=new PngBitmapEncoder(); png.Frames.Add(BitmapFrame.Create(bitmap));
        using (var stream=File.Create(photo)) png.Save(stream);

        var preferences=new Settings { LocalMediaAutoPlay=false, LocalMediaMenuColor="#262E33", LocalMediaMenuSelection="#3B5558" };
        var picture=new LocalPhotoViewerWindow(photo,preferences);
        var movie=new LocalMiniPlayerWindow(video,preferences);
        var sound=new LocalMiniPlayerWindow(audio,preferences);
        try
        {
            picture.Show();movie.Show();sound.Show();
            bool opened=await WaitUntil(()=>picture.HasImage &&
                Diagnostics.Descendants(movie).OfType<MediaElement>().Any(element=>element.NaturalVideoWidth>0),9000);
            check("Photo and video decode concurrently in separate native windows",opened &&
                new WindowInteropHelper(picture).Handle!=new WindowInteropHelper(movie).Handle);
            check("Photos use the shared glass window commands and transport",Diagnostics.Descendants(picture)
                .OfType<FrameworkElement>().Select(UI.Identity).Contains("MayBiPhotoTransport"));
            StartVisualDiagnostics.Save(picture,Path.Combine(directory,"media-photo-glass.png"));
            var editor=Diagnostics.Descendants(picture).OfType<Button>().First(button=>
                UI.Identity(button)=="Open in MayBi editor"&&button.IsVisible);
            Click(editor);await Settle(picture);
            check("The editor opens in the same photo window",Diagnostics.Descendants(picture)
                .OfType<Button>().Any(button=>UI.Identity(button)=="Crop photo"&&button.IsVisible));
            StartVisualDiagnostics.Save(picture,Path.Combine(directory,"media-photo-edit.png"));
            Click(editor);
            await picture.Comparison.OpenAsync(video);
            bool compared=await WaitUntil(()=>Diagnostics.Descendants(picture.Comparison.View)
                .OfType<MediaElement>().Any(element=>element.NaturalVideoWidth>0),8000);
            check("Comparison opens and decodes a video beside the original photo",
                compared&&picture.Comparison.IsOpen&&picture.HasImage&&picture.CurrentPath==photo);
            StartVisualDiagnostics.Save(picture,Path.Combine(directory,"media-photo-video-split.png"));
            picture.Comparison.Close();
            check("Closing the second pane releases its decoder and retains the original image",
                !picture.Comparison.IsOpen&&picture.HasImage&&!Diagnostics.Descendants(picture.Comparison.View).OfType<MediaElement>().Any());

            bool seek=Diagnostics.Descendants(movie).OfType<Button>().Where(button=>button.IsVisible)
                .Select(AutomationProperties.GetName).Intersect(new[]{Localization.Format("Back {0} seconds",5),
                    Localization.Format("Forward {0} seconds",5)}).Count()==2;
            check("Video shows five seconds for both seek buttons by default",seek);
            var videoMore=Diagnostics.Descendants(movie).OfType<Button>().First(button=>button.IsVisible&&UI.Identity(button)=="More video actions");
            Click(videoMore);await Settle(movie);
            var videoMenu=videoMore.ContextMenu!;
            var settings=Menu(videoMenu,"Video settings");
            var seekSteps=settings.Items.OfType<MenuItem>().Single(item=>Equals(item.Header,Localization.Text("Seek steps")));
            var forward=seekSteps.Items.OfType<MenuItem>().Single(item=>Equals(item.Header,Localization.Text("Fast-forward step")));
            var fifteen=forward.Items.OfType<MenuItem>().Single(item=>Equals(item.Header,Localization.Format("{0} s",15)));
            fifteen.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            videoMenu.IsOpen=false;
            check("Choosing a new forward step updates the video control",
                Diagnostics.Descendants(movie).OfType<Button>().Any(button=>AutomationProperties.GetName(button)==Localization.Format("Forward {0} seconds",15)));

            var audioMore=Diagnostics.Descendants(sound).OfType<Button>().First(button=>UI.Identity(button)=="More audio actions");
            Click(audioMore);await Settle(sound);
            var audioMenu=audioMore.ContextMenu!;
            check("Audio uses its own menu and the configured reading color",audioMenu.IsOpen&&
                audioMenu.Background is SolidColorBrush paint&&paint.Color.R==0x26&&paint.Color.G==0x2E&&
                audioMenu.Items.OfType<MenuItem>().Any(item=>Equals(item.Header,Localization.Text("Equalizer"))));
            StartVisualDiagnostics.Save(audioMenu,Path.Combine(directory,"media-audio-menu.png"));
            audioMenu.IsOpen=false;
        }
        finally { sound.Close();movie.Close();picture.Close(); }
    }

    private static async Task CheckArtwork(string fixtures, string directory, Action<string, bool> check)
    {
        string[] withArtwork = ["video.mp4", "video.m4v", "video.wmv", "video.avi", "video.mov",
            "video.mkv", "video.webm", "cover.mp3", "cover.flac", "cover.m4a"];
        string[] withoutArtwork = ["no-cover.wav", "no-cover.opus", "corrupt.mkv"];
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(35));
        foreach (string name in withArtwork)
        {
            string path = Path.Combine(fixtures, name);
            var fallback = await MediaWorkspaceWindow.ReadBundledArtwork(path, 150, deadline.Token);
            check("Bundled thumbnail decoder reads " + name, fallback is { PixelWidth: > 0, PixelHeight: > 0, IsFrozen: true });
            var displayed = await MediaWorkspaceWindow.ReadArtwork(path, 150, deadline.Token);
            check("Artwork pipeline returns a decoded bitmap for " + name, displayed is { PixelWidth: > 0, PixelHeight: > 0 });
        }
        foreach (string name in withoutArtwork)
        {
            string path = Path.Combine(fixtures, name);
            check("Artwork pipeline tolerates " + name, File.Exists(path) &&
                await MediaWorkspaceWindow.ReadArtwork(path, 150, deadline.Token) == null);
        }

        string webm = Path.Combine(fixtures, "video.webm");
        string flac = Path.Combine(fixtures, "cover.flac");
        string profile = Path.Combine(directory, "artwork-catalog");
        var catalog = new MediaLibraryCatalog(profile);
        catalog.Add([webm, flac]);
        var window = new MediaWorkspaceWindow(new Settings { LocalMediaAutoPlay = false }, profile) { Width = 960, Height = 650 };
        try
        {
            window.Show();
            bool shown = await WaitUntil(() => new[] { webm, flac }.All(path =>
                Diagnostics.Descendants(window).OfType<Border>().Any(row =>
                    Equals(row.Tag, path) && row.Child is Image { Source: BitmapSource })), 6000);
            check("Media library rows display the WebM video frame and FLAC album artwork", shown);
        }
        finally { window.Close(); }
    }

    private static async Task CheckWorkspace(string profile, string directory, string video, string audio,
        string secondVideo, Guid playlist, Action<string, bool> check)
    {
        MediaWorkspaceWindow? window = null;
        var preferences = new Settings { LocalMediaAutoPlay = false };
        try
        {
            window = new(preferences, profile) { Width = 1210, Height = 760 };
            window.Show();
            await Settle(window);
            Slider volume = Control<Slider>(window, "Playback volume");
            volume.Value = 0; // Only the diagnostic player is silenced; system audio is untouched.
            check("Media workspace Home shows three synthetic recent items", Paths(window).Count == 3 &&
                HasText(window, Localization.Text("Recent media")));

            await Tab(window, "Music library");
            check("Media workspace Music shows only the synthetic WAV", Paths(window).SequenceEqual(new[] { audio }));
            await Tab(window, "Video library");
            check("Media workspace Videos shows both synthetic MP4 files", Paths(window).Count == 2 &&
                Paths(window).Contains(video) && Paths(window).Contains(secondVideo));

            TextBox search = Control<TextBox>(window, "Search media");
            search.Text = "sample-2";
            await Settle(window);
            check("Media workspace search filters the real list to one matching video", Paths(window).SequenceEqual(new[] { secondVideo }));
            search.Text = "no-synthetic-match-47921";
            await Settle(window);
            check("Media workspace search displays its empty result state", Paths(window).Count == 0 &&
                HasText(window, Localization.Text("No matching media.")));
            search.Text = "sample-2";
            await Settle(window);

            Button actions = Control<Button>(window, "Media actions");
            Click(actions);
            ContextMenu menu = actions.ContextMenu ?? throw new InvalidOperationException("The synthetic row has no media menu.");
            await Settle(window);
            Menu(menu, "Add to playback queue").RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            menu.IsOpen = false;
            await Settle(window);
            check("Media workspace row action persists an item in the playback queue",
                new MediaLibraryCatalog(profile).Queue.SequenceEqual(new[] { secondVideo }));

            actions = Control<Button>(window, "Media actions");
            Click(actions);
            menu = actions.ContextMenu!;
            MenuItem add = menu.Items.OfType<MenuItem>().Single(item => Equals(item.Header, Localization.Text("Add to playlist")));
            MenuItem choice = add.Items.OfType<MenuItem>().Single(item => Equals(item.Header, "Synthetic playlist"));
            choice.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            menu.IsOpen = false;
            await Settle(window);
            check("Media workspace row action appends to the selected playlist without replacing its first track",
                new MediaLibraryCatalog(profile).Playlists.Single(item => item.Id == playlist).Paths.SequenceEqual(new[] { audio, secondVideo }));

            Click(Control<Button>(window, "Play media"));
            bool decoded = await WaitUntil(() => Control<Slider>(window, "Playback position").IsEnabled &&
                Diagnostics.Descendants(window).OfType<MediaElement>().Any(element => element.NaturalDuration.HasTimeSpan), 12000);
            check("Media workspace Play opens the synthetic video in the real media element", decoded);
            if (decoded)
            {
                MediaElement player = Diagnostics.Descendants(window).OfType<MediaElement>().Single();
                await WaitUntil(() => player.Position.TotalSeconds > .1 && new MediaLibraryCatalog(profile).Items.Single(item => item.Path == secondVideo).PlayedAt != null, 3000);
                check("Media workspace playback advances and records recent play", player.Position.TotalSeconds > .1 &&
                    new MediaLibraryCatalog(profile).Items.Single(item => item.Path == secondVideo).PlayedAt != null);
                Button? pause = Find<Button>(window, "Pause");
                if (pause != null) Click(pause);
                Slider position = Control<Slider>(window, "Playback position");
                double target = position.Maximum * .45;
                position.Value = target;
                await Task.Delay(180);
                check("Media workspace position slider seeks the actual paused player", target > .05 &&
                    Math.Abs(player.Position.TotalSeconds - target) < .3 && Find<Button>(window, "Play") != null);
            }

            search.Text = "";
            await Tab(window, "Playback queue");
            check("Media workspace Queue shows the item added through its row action", Paths(window).SequenceEqual(new[] { secondVideo }));
            await Tab(window, "Playlists");
            Click(Control<Button>(window, "Synthetic playlist"));
            await Settle(window);
            check("Media workspace opens a real playlist and preserves its track order", Paths(window).SequenceEqual(new[] { audio, secondVideo }));

            await Tab(window, "Video library");
            await Settle(window);
            CheckLayout(window, "wide", check);
            StartVisualDiagnostics.Save(window, Path.Combine(directory, "media-workspace-wide.png"));
            window.Width = 800;
            window.Height = 640;
            await Settle(window);
            CheckLayout(window, "narrow", check);
            StartVisualDiagnostics.Save(window, Path.Combine(directory, "media-workspace-narrow.png"));
            await Tab(window, "Music library");
            check("Media workspace narrow navigation still switches to Music", Paths(window).SequenceEqual(new[] { audio }));
            StartVisualDiagnostics.Save(window, Path.Combine(directory, "media-workspace-narrow-music.png"));
            window.Close();
            window = null;

            var restored = new MediaLibraryCatalog(profile);
            check("Media workspace catalog reload retains files, queue, playlist and recent-play timestamp",
                restored.Items.Count == 3 && restored.Queue.SequenceEqual(new[] { secondVideo }) &&
                restored.Playlists.Single(item => item.Id == playlist).Paths.SequenceEqual(new[] { audio, secondVideo }) &&
                (!decoded || restored.Items.Single(item => item.Path == secondVideo).PlayedAt != null));
            window = new(preferences, profile) { Width = 1210, Height = 760 };
            window.Show();
            await Settle(window);
            check("Media workspace reopened window renders all persisted media", Paths(window).Count == 3);
            await Tab(window, "Playback queue");
            check("Media workspace reopened window renders its persisted queue", Paths(window).SequenceEqual(new[] { secondVideo }));
            Click(Control<Button>(window, "Clear queue"));
            await Settle(window);
            check("Media workspace Clear queue changes both UI and stored catalog", Paths(window).Count == 0 &&
                new MediaLibraryCatalog(profile).Queue.Count == 0);
            await Tab(window, "Playlists");
            Click(Control<Button>(window, "Synthetic playlist"));
            await Settle(window);
            Click(Control<Button>(window, "Delete playlist"));
            await Settle(window);
            check("Media workspace Delete playlist removes the saved playlist while preserving sources",
                new MediaLibraryCatalog(profile).Playlists.Count == 0 && File.Exists(video) && File.Exists(audio) && File.Exists(secondVideo));
        }
        finally { window?.Close(); }
    }

    private static async Task CheckTimelineEditor(string video, string directory, Action<string, bool> check)
    {
        var editor = new MediaTimelineWindow(video) { Width = 1360, Height = 890 };
        try
        {
            foreach (var player in Diagnostics.Descendants(editor).OfType<MediaElement>()) player.IsMuted = true;
            editor.Show();
            await Settle(editor);
            bool imported = await WaitUntil(() => Find<ListBox>(editor, "Imported media")?.Items.Count == 1 &&
                TimelineClips(editor).Count == 1, 12000);
            check("Native timeline editor imports the synthetic video into its real media bin and picture track", imported);
            if (imported)
            {
                Slider playhead = Control<Slider>(editor, "Timeline playhead");
                playhead.Value = playhead.Maximum * .5;
                Click(Control<Button>(editor, "Split at playhead"));
                await Settle(editor);
                check("Native timeline Split at playhead creates two actual clip controls", TimelineClips(editor).Count == 2);
                TimelineClips(editor)[0].RaiseEvent(new System.Windows.Input.MouseButtonEventArgs(
                    System.Windows.Input.Mouse.PrimaryDevice, 0, System.Windows.Input.MouseButton.Left)
                    { RoutedEvent = UIElement.MouseLeftButtonDownEvent });
                check("Native timeline offers transitions between adjacent picture clips",
                    Control<Button>(editor, "Transition between clips").IsEnabled);
                Click(Control<Button>(editor, "Undo"));
                await Settle(editor);
                check("Native timeline Undo restores the original picture clip", TimelineClips(editor).Count == 1);
                Click(Control<Button>(editor, "Redo"));
                await Settle(editor);
                check("Native timeline Redo restores the split without losing its media source", TimelineClips(editor).Count == 2 &&
                    Control<ListBox>(editor, "Imported media").Items.Count == 1);
                Click(Control<Button>(editor, "Undo"));
                await Settle(editor);

                Click(Control<Button>(editor, "Add text"));
                await Settle(editor);
                const string caption = "MAYBI SYNTHETIC EDITOR TITLE";
                Control<TextBox>(editor, "Clip title or text").Text = caption;
                Button apply = Control<Button>(editor, "Apply clip settings");
                Rect applyBounds = apply.TransformToAncestor(editor).TransformBounds(new Rect(apply.RenderSize));
                check("Native timeline title inspector keeps Apply fully visible without scrolling",
                    apply.IsVisible && applyBounds.Height > 20 && applyBounds.Bottom <= editor.ActualHeight);
                Click(apply);
                await Settle(editor);
                FrameworkElement preview = Control<FrameworkElement>(editor, "Timeline preview");
                check("Native timeline Add text and inspector Apply update the real title track and program preview",
                    TimelineClips(editor).Count == 2 && TimelineClips(editor).Any(clip => AutomationProperties.GetName(clip) == caption) &&
                    Diagnostics.Descendants(preview).OfType<TextBlock>().Any(text => text.IsVisible && text.Text == caption));
                check("Native timeline editor exposes picture, audio and title lanes with its editable tracks",
                    new[] { "Picture", "Background audio", "Titles" }.All(key => HasText(editor, Localization.Text(key))) &&
                    Control<ScrollViewer>(editor, "Timeline tracks").IsVisible);
            }
            await Settle(editor);
            StartVisualDiagnostics.Save(editor, Path.Combine(directory, "media-timeline-editor.png"));
        }
        finally { editor.Close(); }
    }

    private static IReadOnlyList<Border> TimelineClips(Window editor) => Diagnostics.Descendants(editor)
        .OfType<Border>().Where(element => AutomationProperties.GetAutomationId(element).StartsWith("TimelineClip_", StringComparison.Ordinal)).ToArray();

    private static async Task CheckNativeExport(string run, string directory, string video, string audio,
        Action<string, bool> check)
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromMinutes(2));
        CancellationToken cancellation = deadline.Token;
        StorageFile videoFile = await StorageFile.GetFileFromPathAsync(video).AsTask(cancellation);
        StorageFile audioFile = await StorageFile.GetFileFromPathAsync(audio).AsTask(cancellation);
        MediaClip source = await MediaClip.CreateFromFileAsync(videoFile).AsTask(cancellation);
        BackgroundAudioTrack sound = await BackgroundAudioTrack.CreateFromFileAsync(audioFile).AsTask(cancellation);
        double seconds = Math.Min(2, Math.Min(source.OriginalDuration.TotalSeconds, sound.OriginalDuration.TotalSeconds));
        if (seconds < .5) throw new InvalidOperationException("Synthetic export fixtures must last at least half a second.");
        MediaTimelineItem[] timeline =
        [
            new(Guid.NewGuid(), video, MediaTimelineKind.Video, source.OriginalDuration.TotalSeconds, 0, seconds, Volume: 0),
            new(Guid.NewGuid(), audio, MediaTimelineKind.Audio, sound.OriginalDuration.TotalSeconds, 0, seconds, Volume: .65),
            new(Guid.NewGuid(), "", MediaTimelineKind.Text, seconds, 0, seconds, Title: "MAYBI SYNTHETIC TITLE 47921")
        ];
        string output = Path.Combine(run, "native-timeline-export.mp4");
        await MediaTimelineExport.WriteAsync(timeline, output, cancellation);
        StorageFile exportedFile = await StorageFile.GetFileFromPathAsync(output).AsTask(cancellation);
        MediaClip exported = await MediaClip.CreateFromFileAsync(exportedFile).AsTask(cancellation);
        var properties = exported.GetVideoEncodingProperties();
        check("Native timeline export decodes with the expected duration and video dimensions",
            new FileInfo(output).Length > 1000 && properties.Width > 0 && properties.Height > 0 &&
            Math.Abs(exported.OriginalDuration.TotalSeconds - seconds) < .2);
        check("Native timeline export retains an embedded audio track from the synthetic WAV", exported.EmbeddedAudioTracks.Count > 0);

        var composition = new MediaComposition();
        composition.Clips.Add(exported);
        string framePath = Path.Combine(directory, "media-workspace-export-title-frame.png");
        try
        {
            using var frame = await composition.GetThumbnailAsync(TimeSpan.FromSeconds(seconds * .5), 640, 360,
                VideoFramePrecision.NearestFrame).AsTask(cancellation);
            using var input = frame.AsStreamForRead();
            var bitmap = new BitmapImage();
            bitmap.BeginInit(); bitmap.CacheOption = BitmapCacheOption.OnLoad; bitmap.StreamSource = input; bitmap.EndInit();
            var png = new PngBitmapEncoder(); png.Frames.Add(BitmapFrame.Create(bitmap));
            using (var saved = File.Create(framePath)) png.Save(saved);
            check("Native timeline export supplies a decoded frame for separate caption visual verification", bitmap.PixelWidth == 640 && bitmap.PixelHeight == 360);
        }
        finally { composition.Clips.Clear(); }
        File.WriteAllText(Path.Combine(directory, "media-workspace-export-evidence.json"), JsonSerializer.Serialize(new
        {
            output, expectedDurationSeconds = seconds, actualDurationSeconds = exported.OriginalDuration.TotalSeconds,
            properties.Width, properties.Height, embeddedAudioTracks = exported.EmbeddedAudioTracks.Count,
            caption = "MAYBI SYNTHETIC TITLE 47921", frame = framePath,
            captionVisualVerification = "Required: inspect the decoded frame; frame generation alone does not establish caption visibility."
        }, new JsonSerializerOptions { WriteIndented = true }));
    }

    private static void CheckLayout(Window window, string size, Action<string, bool> check)
    {
        var required = new[] { "Home", "Music library", "Video library", "Playback queue", "Playlists",
            "Playback volume", "Playback position", "Previous track", "Next track", "Playback options" };
        bool contained = required.All(id =>
        {
            FrameworkElement? control = Find<FrameworkElement>(window, id);
            if (control == null || !control.IsVisible || control.ActualWidth <= 0 || control.ActualHeight <= 0) return false;
            Rect bounds = control.TransformToAncestor(window).TransformBounds(new Rect(control.RenderSize));
            return bounds.Left >= -1 && bounds.Top >= -1 && bounds.Right <= window.ActualWidth + 1 && bounds.Bottom <= window.ActualHeight + 1;
        });
        check("Media workspace required controls stay visible and inside the " + size + " window", contained);
    }

    private static IReadOnlyList<string> Paths(Window window) =>
        Find<ListBox>(window, "Media files")?.Items.OfType<MediaLibraryItem>().Select(item => item.Path).ToArray() ?? [];
    private static bool HasText(Window window, string value) => Diagnostics.Descendants(window).OfType<TextBlock>().Any(text => text.IsVisible && text.Text == value);
    private static T? Find<T>(DependencyObject root, string identity) where T : FrameworkElement =>
        Diagnostics.Descendants(root).OfType<T>().FirstOrDefault(control => UI.Identity(control) == identity);
    private static T Control<T>(DependencyObject root, string identity) where T : FrameworkElement =>
        Find<T>(root, identity) ?? throw new InvalidOperationException("A required media workspace control is missing: " + identity);
    private static MenuItem Menu(ContextMenu menu, string identity) =>
        menu.Items.OfType<MenuItem>().Single(item => UI.Identity(item) == identity);
    private static void Click(Button button) => button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    private static async Task Tab(Window window, string identity)
    {
        Click(Control<Button>(window, identity));
        await Settle(window);
    }
    private static async Task Settle(Window window)
    {
        await window.Dispatcher.InvokeAsync(window.UpdateLayout, DispatcherPriority.ApplicationIdle);
        await Task.Delay(120);
        await window.Dispatcher.InvokeAsync(window.UpdateLayout, DispatcherPriority.ApplicationIdle);
    }
    private static async Task<bool> WaitUntil(Func<bool> predicate, int milliseconds)
    {
        var elapsed = Stopwatch.StartNew();
        while (elapsed.ElapsedMilliseconds < milliseconds)
        {
            if (predicate()) return true;
            await Task.Delay(50);
        }
        return predicate();
    }
}
