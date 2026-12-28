using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using Windows.Media.Editing;
using Windows.Storage;

namespace MayBi;

internal static class InlineTimelineDiagnostics
{
    internal static async Task Run(string fixture, string directory, string encoderCache, Action<string, bool> check)
    {
        check("The timeline starts with an empty synthetic encoder cache", !Directory.Exists(encoderCache));
        var editor = new MediaTimelineWindow(fixture, encoderCache) { Width = 1360, Height = 890 };
        try
        {
            foreach (var player in Diagnostics.Descendants(editor).OfType<MediaElement>()) player.IsMuted = true;
            editor.Show(); editor.Activate();
            var project = Field<MediaTimelineProject>(editor, "project");
            bool opened = await Until(editor, () => project.Items.Count == 1, 12000);
            check("Inline timeline imports the synthetic source", opened);
            if (!opened) return;
            check("Opening a plain project leaves the encoder unextracted", !Directory.Exists(encoderCache));
            check("The editor exposes no executable chooser", !Diagnostics.Descendants(editor).OfType<Button>()
                .Any(button => UI.Identity(button) == "Choose FFmpeg for effects"));

            var item = project.Items.Single();
            string initialSnapshot = project.Snapshot();
            Button left = ById<Button>(editor, "TimelineTrimStart_" + item.Id.ToString("N"));
            left.Focus();
            foreach (int _ in Enumerable.Range(0, 9)) KeyPress(editor, left, Key.Right);
            check("Timeline edge preview changes geometry before committing a model edit", project.Snapshot() == initialSnapshot &&
                Diagnostics.Descendants(editor).OfType<TextBlock>().Any(text => text.IsVisible && text.Text.StartsWith(Localization.Text("Source {0} — {1} · {2}").Split('{')[0])));
            KeyPress(editor, left, Key.Enter);
            check("Timeline edge trim commits one source-boundary change", Math.Abs(project.Items.Single().InSeconds - .3) < .01);
            Click(Control<Button>(editor, "Undo"));
            check("One undo restores the original source boundaries", project.Snapshot() == initialSnapshot);

            Slider position = Control<Slider>(editor, "Timeline playhead");
            position.Value = 4;
            Click(Control<Button>(editor, "Split at playhead"));
            Guid first = project.Items[0].Id;
            Click(ById<Button>(editor, "TimelineTransition_" + first.ToString("N")));
            Control<TextBox>(editor, "Transition seconds").Text = .5.ToString(Localization.DisplayCulture);
            Click(Control<Button>(editor, "Apply transition"));
            check("A transition applied using the seam control overlaps the two video clips", project.Items[0].Transition is { DurationSeconds: .5 } &&
                Math.Abs(project.Items[1].OffsetSeconds - 3.5) < .01);

            Click(Control<Button>(editor, "Video effects…"));
            ComboBox color = Control<ComboBox>(editor, "Color filter");
            color.SelectedItem = color.Items.OfType<ComboBoxItem>().Single(option => Equals(option.Tag, "Monochrome"));
            Control<Slider>(editor, "Playback speed").Value = 1.25;
            Click(Control<Button>(editor, "Apply effects to clip"));
            check("Applying effects via the clip inspector stores color and speed and updates project timing",
                project.Items[0].Effects is { Color: "Monochrome", Speed: 1.25 } && Math.Abs(project.Items[1].OffsetSeconds - 2.7) < .01 &&
                Diagnostics.Descendants(editor).OfType<Button>().Any(button => AutomationProperties.GetAutomationId(button) == "TimelineEffects_" + first.ToString("N")));

            Click(Control<Button>(editor, "Crop preview"));
            bool sourceReady = await Until(editor, () => Control<Canvas>(editor, "Crop frame").IsVisible &&
                Field<MediaElement>(editor, "video").NaturalDuration.HasTimeSpan, 6500);
            await Task.Delay(350);
            check("The crop tool shows an overlay on the decoded source picture", sourceReady);
            MethodInfo nudge = editor.GetType().GetMethod("NudgeCrop", BindingFlags.Instance | BindingFlags.NonPublic)!;
            nudge.Invoke(editor, [-.18, -.16, true]);
            StartVisualDiagnostics.Save(editor, Path.Combine(directory, "inline-crop.png"));
            Click(Control<Button>(editor, "Cancel framing"));
            check("Cancel framing leaves the saved clip untouched", project.Items[0].Crop == null && !Control<Canvas>(editor, "Crop frame").IsVisible);
            Click(Control<Button>(editor, "Crop preview"));
            nudge.Invoke(editor, [-.18, -.16, true]);
            Click(Control<Button>(editor, "Apply framing"));
            check("Applying the crop frame saves the resized image boundaries in the clip",
                project.Items[0].Crop is { } frame && Math.Abs(frame.Right - .18) < .01 && Math.Abs(frame.Bottom - .16) < .01);

            bool ready = await Until(editor, () =>
            {
                var player = Field<MediaElement>(editor, "renderedPlayer");
                return player.IsVisible && player.NaturalDuration.HasTimeSpan &&
                    Field<double>(editor, "previewRangeStart") <= .002 &&
                    Field<double>(editor, "previewRangeEnd") >= project.DurationSeconds - .014;
            }, 55000);
            var rendered = Field<MediaElement>(editor, "renderedPlayer");
            double duration = 0;
            if (ready && rendered.Source?.LocalPath is { } cachedPath)
            {
                // MediaElement rounds the duration of some MP4 files down to an integer.
                // Check the encoded stream with Media Foundation's Editing API independently.
                var mediaFile = await StorageFile.GetFileFromPathAsync(cachedPath);
                var clip = await MediaClip.CreateFromFileAsync(mediaFile);
                duration = clip.OriginalDuration.TotalSeconds;
                File.WriteAllText(Path.Combine(directory, "inline-preview-duration.txt"), FormattableString.Invariant(
                    $"Model={project.DurationSeconds:F4} Decoded={duration:F4} WPF metadata={rendered.NaturalDuration.TimeSpan.TotalSeconds:F4}"));
                File.Copy(cachedPath, Path.Combine(directory, "inline-preview.mp4"), overwrite: true);
            }
            check("The edited preview decodes the rendered timeline including the saved effects and transition",
                ready && Math.Abs(duration - project.DurationSeconds) < .22);
            if (ready)
            {
                position.Value = project.Items[1].OffsetSeconds + .2;
                await Task.Delay(550);
                check("Scrubbing an overlap seeks inside the rendered transition", Math.Abs(rendered.Position.TotalSeconds - position.Value) < .3);
                StartVisualDiagnostics.Save(editor, Path.Combine(directory, "inline-edited-preview.png"));
                position.Value = project.DurationSeconds - .12;
                await Task.Delay(400);
                check("Processed preview seeks through the fractional last second of the project",
                    Math.Abs(rendered.Position.TotalSeconds - position.Value) < .25);
            }
            check("Processed preview extracts the executable inside the new isolated cache",
                Directory.Exists(encoderCache) && Directory.EnumerateFiles(encoderCache, "ffmpeg.exe", SearchOption.AllDirectories).Any());
            position.Value = .35;
            Click(Control<Button>(editor, "Add text"));
            Control<TextBox>(editor, "Clip title or text").Text = "MAYBI BUNDLED ENCODER";
            Click(Control<Button>(editor, "Apply clip settings"));
            string exported = Path.Combine(directory, "bundled-timeline-export.mp4");
            await editor.ExportTimelineFileAsync(exported);
            check("The editor exports a full effected project using the built-in encoder with no executable path provided",
                File.Exists(exported) && new FileInfo(exported).Length > 1024);
            if (File.Exists(exported))
                await CheckBundledExport(exported, directory, project.DurationSeconds, check);
            var saved = new MediaTimelineProject();
            saved.Restore(project.Snapshot(), clearHistory: true);
            check("Reopening a saved project preserves edited clip state", saved.Items[0].Effects == project.Items[0].Effects &&
                saved.Items[0].Transition == project.Items[0].Transition && saved.Items[0].Crop == project.Items[0].Crop && !saved.CanUndo);
        }
        catch (Exception error)
        {
            File.WriteAllText(Path.Combine(directory, "inline-timeline-error.txt"), error.ToString());
            check("Inline timeline diagnostic completed (" + error.GetType().Name + ")", false);
        }
        finally { editor.Close(); }
    }

    private static async Task CheckBundledExport(string output, string directory, double expectedSeconds, Action<string, bool> check)
    {
        var file = await StorageFile.GetFileFromPathAsync(output);
        var video = await MediaClip.CreateFromFileAsync(file);
        check("The bundled export decodes at the expected duration with an audio stream",
            Math.Abs(video.OriginalDuration.TotalSeconds - expectedSeconds) < .22 && video.EmbeddedAudioTracks.Count > 0);
        var composition = new MediaComposition();
        composition.Clips.Add(video);
        try
        {
            using var picture = await composition.GetThumbnailAsync(TimeSpan.FromSeconds(1), 640, 360, VideoFramePrecision.NearestFrame);
            using var input = picture.AsStreamForRead();
            var frame = new BitmapImage();
            frame.BeginInit(); frame.CacheOption = BitmapCacheOption.OnLoad; frame.StreamSource = input; frame.EndInit();
            var png = new PngBitmapEncoder(); png.Frames.Add(BitmapFrame.Create(frame));
            using var destination = File.Create(Path.Combine(directory, "bundled-export-frame.png"));
            png.Save(destination);
            var rgb = new FormatConvertedBitmap(frame, System.Windows.Media.PixelFormats.Bgra32, null, 0);
            int stride = rgb.PixelWidth * 4;
            var pixels = new byte[stride * rgb.PixelHeight];
            rgb.CopyPixels(pixels, stride, 0);
            long chroma = 0;
            int brightTitle = 0;
            for (int y = rgb.PixelHeight * 2 / 3; y < rgb.PixelHeight; y++)
            for (int x = 0; x < rgb.PixelWidth; x++)
            {
                int offset = y * stride + x * 4;
                int low = Math.Min(pixels[offset], Math.Min(pixels[offset + 1], pixels[offset + 2]));
                int high = Math.Max(pixels[offset], Math.Max(pixels[offset + 1], pixels[offset + 2]));
                chroma += high - low;
                if (x > rgb.PixelWidth / 4 && x < 3 * rgb.PixelWidth / 4 &&
                    y > rgb.PixelHeight * .84 && y < rgb.PixelHeight * .94 && low > 205) brightTitle++;
            }
            double meanChroma = (double)chroma / (rgb.PixelWidth * (rgb.PixelHeight - rgb.PixelHeight * 2 / 3));
            File.WriteAllText(Path.Combine(directory, "bundled-export-pixels.txt"), FormattableString.Invariant(
                $"Mean RGB channel spread {meanChroma:F3}; bright pixels within title bounds {brightTitle}"));
            // YUV conversion can introduce a few RGB levels of spread in a neutral frame.
            check("The decoded export frame contains the monochrome effect and visible title pixels",
                meanChroma < 6 && brightTitle > 80);
        }
        finally { composition.Clips.Clear(); }
    }

    private static void Click(Button button) => button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    private static T Field<T>(object owner, string name) => (T)owner.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(owner)!;
    private static T ById<T>(DependencyObject root, string id) where T : FrameworkElement =>
        Diagnostics.Descendants(root).OfType<T>().First(element => AutomationProperties.GetAutomationId(element) == id);
    private static T Control<T>(DependencyObject root, string identity) where T : FrameworkElement =>
        Diagnostics.Descendants(root).OfType<T>().First(element => UI.Identity(element) == identity);
    private static void KeyPress(Window window, FrameworkElement element, Key key) =>
        element.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(window)!, 0, key) { RoutedEvent = Keyboard.PreviewKeyDownEvent });

    private static async Task<bool> Until(Window window, Func<bool> ready, int milliseconds)
    {
        var deadline = DateTime.UtcNow.AddMilliseconds(milliseconds);
        do
        {
            window.UpdateLayout();
            if (ready()) return true;
            await Task.Delay(100);
        } while (DateTime.UtcNow < deadline);
        return false;
    }
}
