using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using Windows.Storage;

namespace MayBi;

internal sealed partial class MediaTimelineWindow
{
    private async void ChooseImport()
    {
        var picker = new OpenFileDialog
        {
            Title = Localization.Text("Import media"), Multiselect = true, CheckFileExists = true,
            Filter = Localization.Text("Local media") + "|*.mp4;*.m4v;*.mov;*.wmv;*.avi;*.mkv;*.webm;*.mp3;*.wav;*.wma;*.m4a;*.aac;*.flac;*.ogg;*.jpg;*.jpeg;*.png;*.bmp;*.tif;*.tiff|" + Localization.Text("All files") + "|*.*"
        };
        if (picker.ShowDialog(EditorOwner) == true) await ImportPaths(picker.FileNames);
    }

    private async Task ImportPaths(string[] paths)
    {
        if (importing || closed) return;
        importing = true;
        var token = lifetime.Token;
        StopPlayback(); SetStatus("Reading media…");
        int added = 0, rejected = 0; string? limit = null;
        try
        {
            foreach (var rawPath in paths.Take(100))
            {
                token.ThrowIfCancellationRequested();
                try
                {
                    if (!LocalMiniPlayerWindow.IsLocalFile(rawPath)) { rejected++; continue; }
                    string path = Path.GetFullPath(rawPath);
                    var kind = LocalAudioQueue.IsAudio(path) || Path.GetExtension(path).ToLowerInvariant() is ".flac" or ".ogg" ? MediaTimelineKind.Audio : MediaTimelineKind.Video;
                    double seconds;
                    if (IsPhoto(path))
                    {
                        // Validate the WPF decoder too, since this image is used by the preview.
                        var bitmap = await Task.Run(() => LoadPhoto(path, 320), token);
                        sourceSizes[path] = new Size(bitmap.PixelWidth, bitmap.PixelHeight);
                        seconds = 5;
                    }
                    else
                    {
                        var file = await StorageFile.GetFileFromPathAsync(path).AsTask(token);
                        if (kind == MediaTimelineKind.Audio) seconds = (await file.Properties.GetMusicPropertiesAsync().AsTask(token)).Duration.TotalSeconds;
                        else
                        {
                            var properties = await file.Properties.GetVideoPropertiesAsync().AsTask(token);
                            seconds = properties.Duration.TotalSeconds;
                            sourceSizes[path] = new Size(properties.Width, properties.Height);
                        }
                        if (!double.IsFinite(seconds) || seconds < MediaTimelineProject.MinimumDuration || seconds > TimeSpan.FromDays(1).TotalSeconds)
                        { rejected++; continue; }
                    }
                    BitmapSource? thumbnail = null;
                    try { thumbnail = await AppIconCache.Thumbnail(path, 240, thumbnailOnly: true); }
                    catch (Exception ex) when (ex is IOException or ArgumentException or InvalidOperationException) { }
                    if (closed) return;
                    thumbnails[path] = thumbnail;
                    if (!assets.Any(a => a.Path.Equals(path, StringComparison.OrdinalIgnoreCase))) assets.Add(new(path, kind, seconds, thumbnail));
                    Guid id = project.Add(path, kind, seconds, kind == MediaTimelineKind.Audio ? playhead : 0);
                    selectedId = id; added++;
                }
                catch (OperationCanceledException) { throw; }
                catch (MediaTimelineLimitException ex) { limit = ex.Message; break; }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException or NotSupportedException or FormatException or System.Runtime.InteropServices.COMException)
                { rejected++; }
            }
            if (closed) return;
            RenderBin(); RenderInspector(); RenderTimeline();
            if (limit != null) { SetStatus(limit, true); return; }
            status.Text = string.Format(Localization.DisplayCulture, Localization.Text("Imported: {0}. Unsupported or unavailable: {1}."), added, rejected);
            status.Foreground = rejected > 0 && added == 0 ? MediaPalette.Error : Muted;
        }
        catch (OperationCanceledException) { }
        finally { importing = false; }
    }

    private static BitmapSource LoadPhoto(string path, int width)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        var bitmap = new BitmapImage(); bitmap.BeginInit(); bitmap.CacheOption = BitmapCacheOption.OnLoad;
        bitmap.DecodePixelWidth = width; bitmap.StreamSource = stream; bitmap.EndInit(); bitmap.Freeze(); return bitmap;
    }

    private void RenderBin()
    {
        var selected = (bin.SelectedItem as ListBoxItem)?.Tag as Asset;
        bin.Items.Clear();
        var filter = binFilter.Text.Trim();
        foreach (var asset in assets.Where(a => Path.GetFileName(a.Path).Contains(filter, StringComparison.CurrentCultureIgnoreCase)))
        {
            var body = new StackPanel();
            if (asset.Thumbnail != null)
                body.Children.Add(new Image { Source = asset.Thumbnail, Height = 76, Stretch = Stretch.UniformToFill, Margin = new Thickness(0, 0, 0, 8) });
            var label = UI.Text(Path.GetFileName(asset.Path), 12, Ink); label.TextWrapping = TextWrapping.NoWrap; label.TextTrimming = TextTrimming.CharacterEllipsis;
            body.Children.Add(label);
            var kind = IsPhoto(asset.Path) ? "Photo" : asset.Kind == MediaTimelineKind.Audio ? "Audio" : "Video";
            body.Children.Add(UI.Text(Localization.Text(kind) + " · " + TimeText(asset.Seconds), 10, Muted));
            var entry = new ListBoxItem { Content = body, Tag = asset, Padding = new Thickness(9), Margin = new Thickness(0, 0, 0, 7), ToolTip = asset.Path, HorizontalContentAlignment = HorizontalAlignment.Stretch };
            UI.LocalizedName(entry, "Imported media item"); bin.Items.Add(entry);
            if (selected?.Path == asset.Path) bin.SelectedItem = entry;
        }
    }

    private void InsertSelectedAsset()
    {
        if (bin.SelectedItem is ListBoxItem { Tag: Asset asset }) InsertAsset(asset);
        else SetStatus("Select imported media first.");
    }

    private void InsertAsset(Asset asset)
    {
        try
        {
            Guid id = project.Add(asset.Path, asset.Kind, asset.Seconds, asset.Kind == MediaTimelineKind.Audio ? playhead : 0);
            Select(id); SetStatus("Media inserted into the timeline.");
        }
        catch (MediaTimelineLimitException ex) { SetStatus(ex.Message, true); }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or IOException)
        { SetStatus("Could not insert this media.", true); }
    }

    private void ApplyTrim()
    {
        if (updatingInspector || Selected is not { } item) return;
        if (!TryNumber(trimIn, out double start) || !TryNumber(trimOut, out double end) || start < 0 || end - start + 1e-9 < MediaTimelineProject.MinimumDuration || end > item.SourceSeconds)
        { SetStatus("Enter a valid source range within the media duration.", true); return; }
        RunEdit(() => project.Trim(item.Id, start, end), "Clip trimmed.");
    }

    private void ApplySettings()
    {
        if (updatingInspector || Selected is not { } item) return;
        if (!TryNumber(offset, out double start) || start < 0 || start > TimeSpan.FromDays(1).TotalSeconds || (item.Kind == MediaTimelineKind.Text && string.IsNullOrWhiteSpace(clipTitle.Text)))
        { SetStatus("Enter a valid timeline offset and title.", true); return; }
        RunEdit(() => project.Change(item.Id, item.Kind == MediaTimelineKind.Video ? item.OffsetSeconds : start, clipVolume.Value, clipTitle.Text), "Clip settings applied.");
    }

    private void ApplyDuration()
    {
        if (Selected is not { } item) return;
        if (!TryNumber(clipDuration, out double seconds) || seconds < MediaTimelineProject.MinimumDuration || seconds > 3600)
        { SetStatus("Enter a duration between 0.1 and 3600 seconds.", true); return; }
        RunEdit(() => project.SetDuration(item.Id, seconds), "Clip duration updated.");
    }

    private void SplitSelected()
    {
        if (Selected is not { } item) return;
        double sourceTime = item.InSeconds + (playhead - item.OffsetSeconds) * (item.Effects?.Speed ?? 1);
        if (sourceTime - item.InSeconds + 1e-9 < MediaTimelineProject.MinimumDuration || item.OutSeconds - sourceTime + 1e-9 < MediaTimelineProject.MinimumDuration)
        { SetStatus("Place the playhead inside the selected clip to split it.", true); return; }
        RunEdit(() => project.Split(item.Id, sourceTime), "Clip split at playhead.");
    }

    private void RemoveSelected()
    {
        if (Selected is { } item) RunEdit(() => project.Remove(item.Id), "Clip removed.");
    }

    private void MoveSelected(int direction)
    {
        if (Selected is not { } item) return;
        if (item.Kind == MediaTimelineKind.Video) RunEdit(() => project.Move(item.Id, direction), "Clip moved.");
        else RunEdit(() => project.Change(item.Id, Math.Max(0, item.OffsetSeconds + direction), item.Volume, item.Title), "Clip moved.");
    }

    private void AddText()
    {
        Guid id;
        try { id = project.AddText(Localization.Text("Your title"), playhead, 4); }
        catch (MediaTimelineLimitException ex) { SetStatus(ex.Message, true); return; }
        Select(id); clipTitle.Focus(); clipTitle.SelectAll(); SetStatus("Text added. Edit its caption in Clip properties.");
    }

    private async Task ExportAsync()
    {
        if (exportCancellation != null || project.Items.Count == 0) return;
        var snapshot = project.Items.ToArray();
        var picker = new SaveFileDialog { Title = Localization.Text("Export MP4"), Filter = "MP4|*.mp4", DefaultExt = ".mp4", AddExtension = true, OverwritePrompt = false, FileName = "MayBi-film.mp4" };
        if (picker.ShowDialog(EditorOwner) != true) return;
        await ExportTimelineFileAsync(picker.FileName, snapshot);
    }

    internal async Task ExportTimelineFileAsync(string destination, MediaTimelineItem[]? snapshot = null)
    {
        snapshot ??= project.Items.ToArray();
        if (exportCancellation != null || closed || snapshot.Length == 0) return;
        if (snapshot.Length > MediaTimelineProject.MaximumItems) { SetStatus("A timeline holds up to 1000 clips. Remove some of them first.", true); return; }
        bool editRender = NeedsRenderedTimeline(snapshot);
        if (File.Exists(destination)) { SetStatus("Choose a new file name to save a copy.", true); return; }
        StopPlayback();
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
        exportCancellation = cancellation; exportButton.IsEnabled = false;
        exportProgress.Value = 0; exportProgress.Visibility = Visibility.Visible;
        cancelExportButton.Visibility = Visibility.Visible; openExportButton.Visibility = Visibility.Collapsed;
        SetStatus("Exporting the current timeline snapshot…");
        var progress = new Progress<double>(value => { if (!closed) exportProgress.Value = Math.Clamp(value, 0, 100); });
        try
        {
            if (editRender)
            {
                string? encoder = await BundledFFmpeg.GetPathAsync(cancellation.Token, encoderCache);
                if (encoder == null) { SetStatus("The built-in video encoder is unavailable.", true); return; }
                await MediaTimelineRenderedExport.WriteAsync(snapshot, encoder, destination, cancellation.Token, progress);
            }
            else
                await MediaTimelineExport.WriteAsync(snapshot, destination, cancellation.Token, progress);
            if (closed) return;
            if (!File.Exists(destination) || new FileInfo(destination).Length == 0) throw new IOException();
            lastExportPath = destination; openExportButton.Visibility = Visibility.Visible;
            SetStatus("MP4 exported. Open the exported video to review it.");
        }
        catch (OperationCanceledException) { if (!closed) SetStatus("Export canceled."); }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException or InvalidOperationException or NotSupportedException or System.ComponentModel.Win32Exception or System.Runtime.InteropServices.COMException)
        { if (!closed) SetStatus("Export failed. Check the source files, output folder and supported media formats.", true); }
        finally
        {
            exportCancellation = null;
            if (!closed)
            {
                exportProgress.Visibility = Visibility.Collapsed; cancelExportButton.Visibility = Visibility.Collapsed;
                exportButton.IsEnabled = project.Items.Count > 0;
            }
        }
    }

    private async void OpenExport()
    {
        if (lastExportPath == null || !File.Exists(lastExportPath)) { SetStatus("The exported video is no longer available.", true); return; }
        if (openHostedVideo is { } openInPlayer)
        {
            if (await ConfirmLeaveAsync() && !closed) openInPlayer(lastExportPath);
            return;
        }
        try { new LocalMiniPlayerWindow(lastExportPath, System.Windows.Application.Current is App app ? app.Settings : null).Show(); }
        catch (Exception ex) when (ex is IOException or ArgumentException or InvalidOperationException) { SetStatus("Could not open the exported video.", true); }
    }

    private void OnEditorKeyDown(object sender, KeyEventArgs e)
    {
        if (HandleTrackTrimKey(e)) return;
        if (HandleCropKey(e)) return;
        bool editingText = Keyboard.FocusedElement is TextBox;
        if ((Keyboard.Modifiers & ModifierKeys.Control) != 0)
        {
            if (e.Key == Key.O) { ChooseImport(); e.Handled = true; }
            else if (e.Key == Key.S) { _ = SaveProjectAsync(); e.Handled = true; }
            else if (!editingText && e.Key == Key.Z) { RunEdit(() => (Keyboard.Modifiers & ModifierKeys.Shift) != 0 ? project.Redo() : project.Undo(), "Timeline updated."); e.Handled = true; }
            else if (!editingText && e.Key == Key.Y) { RunEdit(project.Redo, "Change restored."); e.Handled = true; }
            else if (e.Key == Key.E) { _ = ExportAsync(); e.Handled = true; }
            return;
        }
        if (editingText || Keyboard.FocusedElement is ComboBox or Slider) return;
        switch (e.Key)
        {
            case Key.Space: TogglePlayback(); e.Handled = true; break;
            case Key.Delete: RemoveSelected(); e.Handled = true; break;
            case Key.S: SplitSelected(); e.Handled = true; break;
            case Key.Home: Seek(0); e.Handled = true; break;
            case Key.End: Seek(project.DurationSeconds); e.Handled = true; break;
            case Key.Left: Seek(playhead - ((Keyboard.Modifiers & ModifierKeys.Shift) != 0 ? 1 : 1d / 30)); e.Handled = true; break;
            case Key.Right: Seek(playhead + ((Keyboard.Modifiers & ModifierKeys.Shift) != 0 ? 1 : 1d / 30)); e.Handled = true; break;
        }
    }
}
