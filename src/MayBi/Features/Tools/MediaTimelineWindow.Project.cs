using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using Microsoft.Win32;
using Windows.Storage;

namespace MayBi;

internal sealed partial class MediaTimelineWindow
{
    internal const int MaximumProjectBytes = 2 * 1024 * 1024;
    private string savedProjectSnapshot = "[]";
    private string? projectPath;
    private bool projectFileBusy;

    private void UpdateProjectIdentity()
    {
        string name = projectPath == null ? Localization.Text("Timeline studio") : Path.GetFileName(projectPath);
        bool dirty = !string.Equals(project.Snapshot(), savedProjectSnapshot, StringComparison.Ordinal);
        projectName.Text = name + (dirty ? " *" : ""); projectName.ToolTip = projectPath;
        EditorOwner.Title = Localization.Text("MayBi timeline editor") + " · " + name + (dirty ? " *" : "");
    }

    internal static MediaTimelineItem[] ValidateProjectDocument(string json)
    {
        if (Encoding.UTF8.GetByteCount(json) > MaximumProjectBytes) throw new InvalidDataException();
        var items = JsonSerializer.Deserialize<MediaTimelineItem[]>(json) ?? throw new InvalidDataException();
        if (items.Length > 1000 || items.Any(i => i == null || !MediaTimelineProject.IsValid(i)) || items.Select(i => i.Id).Distinct().Count() != items.Length)
            throw new InvalidDataException();
        foreach (var item in items.Where(i => i.Kind != MediaTimelineKind.Text))
            if (!Path.IsPathFullyQualified(item.Path) || item.Path.StartsWith("\\\\", StringComparison.Ordinal) || item.Path.StartsWith("//", StringComparison.Ordinal))
                throw new InvalidDataException();
        return items;
    }

    private async Task OpenProjectAsync()
    {
        if (projectFileBusy || importing || closed) return;
        var picker = new OpenFileDialog { Title = Localization.Text("Open project…"), Filter = "MayBi timeline|*.maybi-timeline", CheckFileExists = true, Multiselect = false };
        if (picker.ShowDialog(EditorOwner) != true) return;
        if (!string.Equals(Path.GetExtension(picker.FileName), ".maybi-timeline", StringComparison.OrdinalIgnoreCase))
        { SetStatus("Choose a .maybi-timeline project file.", true); return; }
        projectFileBusy = true;
        var token = lifetime.Token;
        try
        {
            string json;
            using (var stream = new FileStream(picker.FileName, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, FileOptions.Asynchronous))
            {
                if (stream.Length > MaximumProjectBytes) throw new InvalidDataException();
                using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
                json = await reader.ReadToEndAsync(token);
            }
            var loaded = ValidateProjectDocument(json);
            if (closed) return;
            if (!string.Equals(project.Snapshot(), savedProjectSnapshot, StringComparison.Ordinal)
                && MessageBox.Show(EditorOwner, Localization.Text("This timeline has unsaved changes. Open another project and replace them?"),
                    Localization.Text("Open project…"), MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
            StopPlayback(); playhead = 0; selectedId = null;
            assets.Clear(); thumbnails.Clear(); sourceSizes.Clear();
            project.Restore(JsonSerializer.Serialize(loaded), clearHistory: true);
            projectPath = Path.GetFullPath(picker.FileName); savedProjectSnapshot = project.Snapshot(); UpdateProjectIdentity();
            importing = true;
            int missing = 0;
            foreach (var group in loaded.Where(i => i.Kind != MediaTimelineKind.Text).GroupBy(i => i.Path, StringComparer.OrdinalIgnoreCase))
            {
                token.ThrowIfCancellationRequested();
                var item = group.First();
                System.Windows.Media.Imaging.BitmapSource? thumbnail = null;
                if (!File.Exists(item.Path)) missing++;
                else
                {
                    try
                    {
                        thumbnail = await AppIconCache.Thumbnail(item.Path, 240, thumbnailOnly: true);
                        if (item.Kind == MediaTimelineKind.Video)
                        {
                            if (IsPhoto(item.Path))
                            {
                                var bitmap = await Task.Run(() => LoadPhoto(item.Path, 320), token);
                                sourceSizes[item.Path] = new Size(bitmap.PixelWidth, bitmap.PixelHeight);
                            }
                            else
                            {
                                var file = await StorageFile.GetFileFromPathAsync(item.Path).AsTask(token);
                                var info = await file.Properties.GetVideoPropertiesAsync().AsTask(token);
                                sourceSizes[item.Path] = new Size(info.Width, info.Height);
                            }
                        }
                    }
                    catch (OperationCanceledException) { throw; }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException or NotSupportedException or FormatException or System.Runtime.InteropServices.COMException) { }
                }
                if (closed) return;
                thumbnails[item.Path] = thumbnail;
                assets.Add(new(item.Path, item.Kind, group.Max(i => i.SourceSeconds), thumbnail));
            }
            if (closed) return;
            RenderBin(); RenderTimeline(); RenderInspector(); UpdatePreview(true);
            status.Text = string.Format(Localization.DisplayCulture, Localization.Text("Project opened. Missing source files: {0}."), missing); status.Foreground = Muted;
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException or JsonException or NotSupportedException or FormatException)
        { if (!closed) SetStatus("Could not open this project. Choose a valid local project under 2 MiB.", true); }
        finally { projectFileBusy = false; importing = false; }
    }

    private async Task SaveProjectAsync()
    {
        if (projectFileBusy || closed) return;
        var picker = new SaveFileDialog
        {
            Title = Localization.Text("Save project…"), Filter = "MayBi timeline|*.maybi-timeline", DefaultExt = ".maybi-timeline", AddExtension = true,
            OverwritePrompt = false, FileName = projectPath == null ? "MayBi-project.maybi-timeline" : Path.GetFileNameWithoutExtension(projectPath) + "-copy.maybi-timeline"
        };
        if (picker.ShowDialog(EditorOwner) != true) return;
        if (File.Exists(picker.FileName)) { SetStatus("Choose a new file name to save a copy.", true); return; }
        if (!string.Equals(Path.GetExtension(picker.FileName), ".maybi-timeline", StringComparison.OrdinalIgnoreCase))
        { SetStatus("Choose a .maybi-timeline project file.", true); return; }
        string snapshot = project.Snapshot();
        if (Encoding.UTF8.GetByteCount(snapshot) > MaximumProjectBytes) { SetStatus("This project exceeds the 2 MiB project limit.", true); return; }
        string destination = Path.GetFullPath(picker.FileName);
        string temporary = Path.Combine(Path.GetDirectoryName(destination)!, ".maybi-project-" + Guid.NewGuid().ToString("N") + ".tmp");
        projectFileBusy = true; bool created = false;
        try
        {
            var bytes = Encoding.UTF8.GetBytes(snapshot);
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, FileOptions.Asynchronous))
            {
                created = true; await stream.WriteAsync(bytes, lifetime.Token); await stream.FlushAsync(lifetime.Token);
            }
            lifetime.Token.ThrowIfCancellationRequested(); File.Move(temporary, destination); created = false;
            if (!closed) { projectPath = destination; savedProjectSnapshot = snapshot; UpdateProjectIdentity(); SetStatus("Project saved as a new copy. Source media files were not changed."); }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException)
        { if (!closed) SetStatus("Could not save this project. Choose a writable folder and a new file name.", true); }
        finally
        {
            if (created) try { File.Delete(temporary); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            projectFileBusy = false;
        }
    }
}
