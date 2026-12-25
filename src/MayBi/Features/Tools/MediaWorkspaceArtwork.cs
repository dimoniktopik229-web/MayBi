using System;
using System.Buffers;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Windows.Media.Editing;
using Windows.Storage;
using Windows.Storage.FileProperties;

namespace MayBi;

internal sealed partial class MediaWorkspaceWindow
{
    private readonly SemaphoreSlim thumbnailSlots = new(2);
    private static readonly SemaphoreSlim encoderArtworkSlot = new(1);
    private readonly Dictionary<(string Path, int Width), BitmapSource> artwork = new();

    private DataTemplate MediaRowTemplate()
    {
        var node = new FrameworkElementFactory(typeof(ContentControl));
        node.SetValue(HorizontalContentAlignmentProperty, HorizontalAlignment.Stretch);
        node.AddHandler(LoadedEvent, new RoutedEventHandler((sender, _) =>
        {
            if (sender is ContentControl { DataContext: MediaLibraryItem item } presenter && presenter.Content == null)
                presenter.Content = MakeMediaRow(item);
        }));
        return new DataTemplate { VisualTree = node };
    }

    private FrameworkElement MakeMediaRow(MediaLibraryItem item)
    {
        var contents = new DockPanel { LastChildFill = true };
        var art = new Border
        {
            Width = 75, Height = 46, CornerRadius = new CornerRadius(6), ClipToBounds = true, Background = Chip,
            Child = Icons.Create(item.IsAudio ? "music" : "settings-film", 19, Muted),
            Margin = new Thickness(0, 0, 11, 0), Tag = item.Path
        };
        DockPanel.SetDock(art, Dock.Left);
        contents.Children.Add(art);
        _ = FillArtwork(item.Path, art, 150);

        var more = Command("Media actions", null, () => { }, iconOnly: true);
        more.Content = "···";
        more.MinWidth = 31;
        more.Margin = new Thickness(7, 0, 0, 0);
        var menu = BuildMediaMenu(item.Path);
        more.ContextMenu = menu;
        more.Click += (_, _) => { menu.PlacementTarget = more; menu.IsOpen = true; };
        DockPanel.SetDock(more, Dock.Right);
        contents.Children.Add(more);
        var play = Command("Play media", "play", () => PlayItem(item.Path), iconOnly: true);
        play.MinWidth = 31;
        play.Margin = new Thickness(5, 0, 0, 0);
        DockPanel.SetDock(play, Dock.Right);
        contents.Children.Add(play);

        var label = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        var name = DisplayName(item.Path);
        var title = Label(name, 13, Ink, true);
        title.ToolTip = name;
        label.Children.Add(title);
        string extension = Path.GetExtension(item.Path).TrimStart('.').ToUpperInvariant();
        label.Children.Add(Label(extension, 10, Muted));
        contents.Children.Add(label);
        var row = new Border
        {
            Child = contents, CornerRadius = new CornerRadius(8), BorderBrush = Edge, Background = Surface,
            BorderThickness = new Thickness(1), Padding = new Thickness(7, 4, 7, 4), Margin = new Thickness(0, 0, 0, 4),
            ContextMenu = BuildMediaMenu(item.Path)
        };
        UI.Named(row, name);
        return row;
    }

    private ContextMenu BuildMediaMenu(string path)
    {
        var menu = new ContextMenu();
        menu.Items.Add(MediaMenuItem("Play media", () => PlayItem(path)));
        if (!LocalAudioQueue.IsAudio(path))
        {
            menu.Items.Add(MediaMenuItem("Video editor", () => OpenEditor(path)));
            menu.Items.Add(MediaMenuItem("Video effects…", () => { PausePlayback(); new MediaClipEffectsWindow(path) { Owner = this }.Show(); }));
        }
        menu.Items.Add(new Separator());
        menu.Items.Add(MediaMenuItem("Add to playback queue", () => RunCatalog(() => catalog.SetQueue(catalog.Queue.Append(path)))));
        if (page == Section.Queue)
        {
            menu.Items.Add(MediaMenuItem("Move earlier", () => MoveInList(path, -1, null)));
            menu.Items.Add(MediaMenuItem("Move later", () => MoveInList(path, 1, null)));
            menu.Items.Add(MediaMenuItem("Remove from playback queue", () =>
                RunCatalog(() => catalog.SetQueue(catalog.Queue.Where(item => !SamePath(item, path))))));
        }
        if (catalog.Playlists.Count > 0)
        {
            var add = new MenuItem { Header = Localization.Text("Add to playlist") };
            foreach (var list in catalog.Playlists)
            {
                var choice = new MenuItem { Header = list.Name };
                choice.Click += (_, _) => RunCatalog(() =>
                {
                    var current = catalog.Playlists.FirstOrDefault(value => value.Id == list.Id);
                    if (current != null) catalog.SetPlaylist(current.Id, current.Paths.Append(path));
                });
                add.Items.Add(choice);
            }
            menu.Items.Add(add);
        }
        if (page == Section.Playlists && playlistId is Guid selected)
        {
            menu.Items.Add(MediaMenuItem("Move earlier", () => MoveInList(path, -1, selected)));
            menu.Items.Add(MediaMenuItem("Move later", () => MoveInList(path, 1, selected)));
            menu.Items.Add(MediaMenuItem("Remove from playlist", () => RunCatalog(() =>
            {
                var list = catalog.Playlists.FirstOrDefault(item => item.Id == selected);
                if (list != null) catalog.SetPlaylist(selected, list.Paths.Where(item => !SamePath(item, path)));
            })));
        }
        menu.Items.Add(new Separator());
        menu.Items.Add(MediaMenuItem("Remove from media library", () => RunCatalog(() => catalog.Remove(path))));
        MediaPalette.Dress(menu);
        return menu;
    }

    private void MoveInList(string path, int direction, Guid? listId)
    {
        RunCatalog(() =>
        {
            var playlist = listId is Guid id ? catalog.Playlists.FirstOrDefault(item => item.Id == id) : null;
            if (listId.HasValue && playlist == null) return;
            var paths = (playlist?.Paths ?? catalog.Queue).ToArray();
            int index = Array.FindIndex(paths, item => SamePath(item, path));
            if (index < 0 || index + direction < 0 || index + direction >= paths.Length) return;
            (paths[index], paths[index + direction]) = (paths[index + direction], paths[index]);
            if (playlist != null) catalog.SetPlaylist(playlist.Id, paths);
            else catalog.SetQueue(paths);
            if (playingPath != null && playbackOrder.Contains(playingPath, StringComparer.OrdinalIgnoreCase))
                SetSequence(paths, playingPath);
        });
    }

    private static bool SamePath(string a, string b) => StringComparer.OrdinalIgnoreCase.Equals(a, b);

    private static MenuItem MediaMenuItem(string caption, Action action)
    {
        var item = new MenuItem { Header = Localization.Text(caption) };
        UI.LocalizedName(item, caption);
        item.Click += (_, _) => action();
        return item;
    }

    private async Task ShowAudioArtwork(string path, Border target)
    {
        target.Tag = path;
        await FillArtwork(path, target, 240);
        if (closed || !SamePath(playingPath ?? "", path)) return;
        try
        {
            var metadata = await LocalAudioMetadata.ReadAsync(path, lifetime.Token);
            if (closed || !SamePath(playingPath ?? "", path)) return;
            if (!string.IsNullOrWhiteSpace(metadata.Title)) stageTitle.Text = playerTitle.Text = metadata.Title;
            string subtitle = string.Join(" · ", new[] { metadata.Artist, metadata.Album }.Where(value => !string.IsNullOrWhiteSpace(value)));
            if (subtitle.Length > 0) stageDetail.Text = playerType.Text = subtitle;
        }
        catch (Exception error) when (StorageError(error) || error is COMException or NotSupportedException or OperationCanceledException) { }
    }

    private async Task FillArtwork(string path, Border target, int width)
    {
        if (closed) return;
        var token = lifetime.Token;
        bool entered = false;
        try
        {
            if (!artwork.TryGetValue((path, width), out BitmapSource? image))
            {
                await thumbnailSlots.WaitAsync(token);
                entered = true;
                if (!target.IsLoaded && target.Parent == null) return;
                if (!artwork.TryGetValue((path, width), out image))
                {
                    image = await ReadArtwork(path, width, token);
                    if (image != null)
                    {
                        if (artwork.Count >= 160) artwork.Remove(artwork.Keys.First());
                        artwork[(path, width)] = image;
                    }
                }
            }
            if (!closed && image != null && target.Tag is string bound && SamePath(bound, path))
                target.Child = new Image { Source = image, Stretch = Stretch.UniformToFill };
        }
        catch (Exception error) when (IsArtworkFailure(error) || error is OperationCanceledException) { }
        finally { if (entered) thumbnailSlots.Release(); }
    }

    internal static async Task<BitmapSource?> ReadArtwork(string path, int width, CancellationToken token)
    {
        bool audio = LocalAudioQueue.IsAudio(path);
        using var nativeBudget = CancellationTokenSource.CreateLinkedTokenSource(token);
        nativeBudget.CancelAfter(TimeSpan.FromSeconds(3));
        StorageFile? file = null;
        try
        {
            file = await StorageFile.GetFileFromPathAsync(path).AsTask(nativeBudget.Token).ConfigureAwait(false);
            using var image = await file.GetThumbnailAsync(audio ? ThumbnailMode.MusicView : ThumbnailMode.VideosView,
                (uint)width, ThumbnailOptions.UseCurrentScale).AsTask(nativeBudget.Token).ConfigureAwait(false);
            if (image is { Type: ThumbnailType.Image, Size: > 0 })
            {
                using var input = image.AsStreamForRead();
                return Decode(input, width);
            }
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested) { }
        catch (Exception error) when (IsArtworkFailure(error)) { }

        if (!audio && file != null && !nativeBudget.IsCancellationRequested)
        {
            try
            {
                var clip = await MediaClip.CreateFromFileAsync(file).AsTask(nativeBudget.Token).ConfigureAwait(false);
                var composition = new MediaComposition();
                composition.Clips.Add(clip);
                using var frame = await composition.GetThumbnailAsync(TimeSpan.FromSeconds(clip.OriginalDuration.TotalSeconds * .2),
                    width, (int)Math.Round(width * .5625), VideoFramePrecision.NearestFrame).AsTask(nativeBudget.Token).ConfigureAwait(false);
                if (frame != null)
                {
                    using var input = frame.AsStreamForRead();
                    return Decode(input, width);
                }
            }
            catch (OperationCanceledException) when (!token.IsCancellationRequested) { }
            catch (Exception error) when (IsArtworkFailure(error)) { }
        }

        return await ReadBundledArtwork(path, width, token).ConfigureAwait(false);
    }

    internal static async Task<BitmapSource?> ReadBundledArtwork(string path, int width, CancellationToken token)
    {
        if (!LocalMiniPlayerWindow.IsLocalFile(path)) return null;
        bool audio = LocalAudioQueue.IsAudio(path);
        if (!audio && !MediaLibraryCatalog.IsVideo(path)) return null;
        await encoderArtworkSlot.WaitAsync(token).ConfigureAwait(false);
        try
        {
            string? encoder = await BundledFFmpeg.GetPathAsync(token).ConfigureAwait(false);
            if (encoder == null) return null;
            using var budget = CancellationTokenSource.CreateLinkedTokenSource(token);
            budget.CancelAfter(TimeSpan.FromSeconds(6));
            int side = Math.Clamp(width, 16, 320);
            var info = new ProcessStartInfo(encoder)
            {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true,
                WorkingDirectory = Path.GetDirectoryName(encoder)!
            };
            string scale = FormattableString.Invariant($"scale={side}:{side}:force_original_aspect_ratio=decrease");
            string[] args = ["-nostdin", "-hide_banner", "-loglevel", "quiet", "-protocol_whitelist", "file,pipe",
                "-threads", "1", "-i", path, "-map", audio ? "0:v:disp:attached_pic" : "0:V:0", "-an", "-sn", "-dn",
                "-filter_threads", "1", "-vf", audio ? scale : scale + ",thumbnail=8",
                "-frames:v", "1", "-c:v", "mjpeg", "-q:v", "4", "-threads", "1", "-f", "image2pipe", "pipe:1"];
            foreach (string argument in args) info.ArgumentList.Add(argument);
            using var process = Process.Start(info);
            if (process == null) return null;
            using var stop = budget.Token.Register(() => StopArtworkProcess(process));
            const int maximum = 256 * 1024;
            byte[] bytes = ArrayPool<byte>.Shared.Rent(maximum);
            try
            {
                Stream output = process.StandardOutput.BaseStream;
                int length = await output.ReadAtLeastAsync(bytes.AsMemory(0, maximum), maximum,
                    throwOnEndOfStream: false, cancellationToken: budget.Token).ConfigureAwait(false);
                if (length == maximum)
                {
                    StopArtworkProcess(process);
                    return null;
                }
                await process.WaitForExitAsync(budget.Token).ConfigureAwait(false);
                if (process.ExitCode != 0 || length == 0) return null;
                using var input = new MemoryStream(bytes, 0, length, writable: false);
                return Decode(input, width);
            }
            finally { ArrayPool<byte>.Shared.Return(bytes); }
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested) { return null; }
        catch (Exception error) when (IsArtworkFailure(error)) { return null; }
        finally { encoderArtworkSlot.Release(); }
    }

    private static void StopArtworkProcess(Process process)
    {
        try { if (!process.HasExited) process.Kill(entireProcessTree: true); }
        catch (Exception error) when (error is InvalidOperationException or Win32Exception) { }
    }

    private static bool IsArtworkFailure(Exception error) => StorageError(error) ||
        error is COMException or InvalidDataException or NotSupportedException or FormatException or Win32Exception;

    private static BitmapSource Decode(Stream input, int width)
    {
        var bitmap = new BitmapImage();
        bitmap.BeginInit();
        bitmap.CacheOption = BitmapCacheOption.OnLoad;
        bitmap.DecodePixelWidth = width;
        bitmap.StreamSource = input;
        bitmap.EndInit();
        bitmap.Freeze();
        return bitmap;
    }
}
