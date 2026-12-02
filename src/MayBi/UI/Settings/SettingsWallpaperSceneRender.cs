using System;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Controls;

namespace MayBi;

public sealed partial class SettingsWindow
{
    private Expander WallpaperSceneRenderControls(Func<string> package, Func<WallpaperEntry?> selected,
        Action<WallpaperEntry> completed, CancellationToken pageCancellation, Action<Exception> report)
    {
        var body = new StackPanel();
        body.Children.Add(UI.Caption("Experimental offline capture: renders the complete scene into a video. Live scripts, pointer interaction and audio response are not preserved in the video. Compatibility varies by project.", 11, UI.Muted));
        body.Children.Add(UI.Caption("Choose your own WPE Baker renderer and FFmpeg. MayBi does not install or bundle them. Original scene files and shared assets are read only.", 11, UI.Muted));
        var runtime = new TextBox { IsReadOnly = true, Margin = new(0,4,0,4) };
        var encoder = new TextBox { IsReadOnly = true, Margin = new(0,4,0,4) };
        var assets = new TextBox { IsReadOnly = true, Margin = new(0,4,0,4) };
        UI.LocalizedName(runtime, "External scene renderer"); UI.LocalizedName(encoder, "External video encoder"); UI.LocalizedName(assets, "Optional original scene assets folder");
        var selectors = new StackPanel();
        selectors.Children.Add(UI.CaptionButton("Choose wpe-render.exe…", () =>
        {
            var picker = new Microsoft.Win32.OpenFileDialog { Title = Localization.Text("Choose wpe-render.exe…"), Filter = "WPE Baker renderer|wpe-render.exe" };
            if (picker.ShowDialog(this) != true) return;
            runtime.Text = picker.FileName;
            string sibling = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(picker.FileName)!, "..", "encoder", "ffmpeg.exe"));
            if (File.Exists(sibling)) encoder.Text = sibling;
        }));
        selectors.Children.Add(runtime);
        selectors.Children.Add(UI.CaptionButton("Choose ffmpeg.exe…", () =>
        {
            var picker = new Microsoft.Win32.OpenFileDialog { Title = Localization.Text("Choose ffmpeg.exe…"), Filter = "FFmpeg encoder|ffmpeg.exe" };
            if (picker.ShowDialog(this) == true) encoder.Text = picker.FileName;
        }));
        selectors.Children.Add(encoder);
        selectors.Children.Add(UI.CaptionButton("Choose original scene assets folder (optional)…", () =>
        {
            var picker = new Microsoft.Win32.OpenFolderDialog { Title = Localization.Text("Choose original scene assets folder (optional)…") };
            if (picker.ShowDialog(this) == true) assets.Text = picker.FolderName;
        }));
        selectors.Children.Add(assets);
        selectors.Children.Add(UI.CaptionButton("Use only assets included in the project", () => assets.Text = ""));
        selectors.Children.Add(UI.Caption("Some scenes require the original Wallpaper Engine assets folder. It is never copied. Self-contained scenes can leave this empty.", 11, UI.Muted));
        var resolution = new ComboBox { ItemsSource = new[] { "640 × 360", "1280 × 720" }, SelectedIndex = 0, Margin = new(0,6,0,6) };
        var duration = new ComboBox { ItemsSource = new[] { "5", "10" }, SelectedIndex = 0, Margin = new(0,6,0,6) };
        UI.LocalizedName(resolution, "Scene capture resolution"); UI.LocalizedName(duration, "Scene capture duration in seconds");
        selectors.Children.Add(UI.Caption("Scene capture resolution", 11, UI.Muted)); selectors.Children.Add(resolution);
        selectors.Children.Add(UI.Caption("Scene capture duration in seconds", 11, UI.Muted)); selectors.Children.Add(duration);
        body.Children.Add(selectors);
        var status = UI.Caption("A prepared video is added to the library. Apply it separately. A seamless loop is not guaranteed.", 11, UI.Muted);
        Accessibility.Live(status);
        var progress = new ProgressBar { IsIndeterminate = true, Height = 3, Margin = new(0,6,0,6), Visibility = Visibility.Collapsed };
        var render = UI.CaptionButton("Prepare scene as video…", () => { });
        CancellationTokenSource? running = null;
        var stop = UI.CaptionButton("Cancel scene preparation", () => running?.Cancel()); stop.IsEnabled = false;
        render.Click += async (_, _) =>
        {
            if (running != null || selected() is not WallpaperEntry project || package().Length == 0) return;
            if (!File.Exists(runtime.Text) || !File.Exists(encoder.Text))
            { Accessibility.Announce(status, Localization.Text("Choose both external renderer and FFmpeg executables first.")); return; }
            var picker = new Microsoft.Win32.OpenFolderDialog { Title = Localization.Text("Choose a folder for the prepared scene video"), InitialDirectory = Path.GetPathRoot(AppContext.BaseDirectory)??AppContext.BaseDirectory };
            if (picker.ShowDialog(this) != true) return;
            string source = package(), output = Path.Combine(picker.FolderName, "MayBi Scene Captures");
            using var capture = CancellationTokenSource.CreateLinkedTokenSource(pageCancellation); running = capture;
            selectors.IsEnabled = render.IsEnabled = false; stop.IsEnabled = true; progress.Visibility = Visibility.Visible;
            try
            {
                string assetPath = assets.Text;
                Accessibility.Announce(status, Localization.Text("Rendering scene frames… This can take up to three minutes."));
                int width = resolution.SelectedIndex == 1 ? 1280 : 640, height = resolution.SelectedIndex == 1 ? 720 : 360;
                var result = await WorkshopSceneRenderer.RenderAsync(new(runtime.Text, assetPath, source, output,
                    Width: width, Height: height, Fps: 30, Seconds: duration.SelectedIndex == 1 ? 10 : 5), capture.Token);
                Accessibility.Announce(status, Localization.Text("Encoding the prepared scene video…"));
                string video = await WorkshopSceneRenderer.EncodeVideoAsync(result, encoder.Text, capture.Token);
                // The encoded wallpaper is now published. Free the private raw
                // frame spool from this job and keep the receipt and encoder log.
                try
                {
                    string spool=Path.Combine(result.Directory,"render","frames.rgba");
                    if(string.Equals(spool,result.Frames,StringComparison.OrdinalIgnoreCase))File.Delete(spool);
                }
                catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){app.Store.Log(ex);}
                capture.Token.ThrowIfCancellationRequested();
                var entry = WallpaperLibraryService.Import(video); entry.Name = project.Name + " · " + Localization.Text("Prepared scene video");
                completed(entry);
                Accessibility.Announce(status, Localization.Text("Prepared scene video added. Select a display and press Apply wallpaper."));
            }
            catch (OperationCanceledException) { if (!pageCancellation.IsCancellationRequested) Accessibility.Announce(status, Localization.Text("Scene preparation cancelled. Original project files are unchanged.")); }
            catch (Exception ex) { if (!pageCancellation.IsCancellationRequested) { report(ex); Accessibility.Announce(status, Localization.Text("Scene preparation failed. Review the diagnostic logs in the selected output folder.") + " " + ex.Message); } }
            finally { running = null; if (!pageCancellation.IsCancellationRequested) { selectors.IsEnabled = render.IsEnabled = true; stop.IsEnabled = false; progress.Visibility = Visibility.Collapsed; } }
        };
        body.Children.Add(render); body.Children.Add(stop); body.Children.Add(progress); body.Children.Add(status);
        return new Expander { Header = Localization.Text("Prepare scene as video"), Content = body, Margin = new(0,8,0,8), Visibility = Visibility.Collapsed };
    }
}
