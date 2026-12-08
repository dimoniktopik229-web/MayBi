using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using NAudio.Wave;

namespace MayBi;

// The source stays read-only. Waveform memory is bounded regardless of track length.
internal sealed class AudioClipEditorView : Border, IDisposable
{
    private readonly string path;
    private readonly CancellationTokenSource lifetime = new();
    private CancellationTokenSource? export;
    private readonly MediaElement preview = new() { LoadedBehavior = MediaState.Manual, UnloadedBehavior = MediaState.Manual };
    private readonly DispatcherTimer clock = new() { Interval = TimeSpan.FromMilliseconds(30) };
    private readonly AudioWaveform wave = new();
    private readonly Slider start = new(), end = new();
    private readonly TextBlock selection, status;
    private readonly Button listen, save, cancel;
    private bool disposed, updating, previewReady;
    private double duration;

    internal AudioClipEditorView(Window owner, string path, Action back)
    {
        this.path = path;
        System.Windows.Automation.AutomationProperties.SetAutomationId(this, "AudioClipEditor");
        Background = LocalMediaDisclosure.PanelFill;
        Padding = new Thickness(24);
        var root = new DockPanel(); Child = root;
        var header = new StackPanel(); DockPanel.SetDock(header, Dock.Top); root.Children.Add(header);
        header.Children.Add(UI.Caption("Audio clip editor", 22, LocalMediaDisclosure.PanelText));
        header.Children.Add(UI.Text(Path.GetFileName(path), 13, LocalMediaDisclosure.PanelMutedText));
        header.Children.Add(UI.Caption("Drag A and B to keep the interval between them. The original file stays unchanged.", 12, LocalMediaDisclosure.PanelMutedText));
        var footer = new StackPanel(); DockPanel.SetDock(footer, Dock.Bottom); root.Children.Add(footer);
        selection = UI.Text("", 14, LocalMediaDisclosure.PanelText); selection.Margin = new(0, 12, 0, 8); footer.Children.Add(selection);
        AddBoundary("Selection start A", start); AddBoundary("Selection end B", end);
        var buttons = new WrapPanel { Margin = new(0, 14, 0, 8) }; footer.Children.Add(buttons);
        buttons.Children.Add(Command("Back to player", "back", back));
        listen = Command("Preview selection", "play", Play); buttons.Children.Add(listen);
        buttons.Children.Add(Command("Stop preview", "stop", Stop));
        save = Command("Export WAV copy…", "save-file", () => _ = Save(owner)); buttons.Children.Add(save);
        cancel = Command("Cancel export", "x", () => export?.Cancel()); cancel.Visibility = Visibility.Collapsed; buttons.Children.Add(cancel);
        status = UI.Text(Localization.Text("Reading audio waveform…"), 12, LocalMediaDisclosure.PanelMutedText); status.TextWrapping = TextWrapping.Wrap; footer.Children.Add(status);
        var stage = new Grid { Margin = new(0, 24, 0, 0), MinHeight = 140 }; root.Children.Add(stage); stage.Children.Add(wave); stage.Children.Add(preview);
        preview.Width = preview.Height = 0;
        start.IsEnabled = end.IsEnabled = listen.IsEnabled = save.IsEnabled = false;
        wave.BoundaryChanged += (isStart, seconds) => { if (isStart) start.Value = Math.Min(seconds, end.Value - .01); else end.Value = Math.Max(seconds, start.Value + .01); };
        start.ValueChanged += (_, _) => Changed(true); end.ValueChanged += (_, _) => Changed(false);
        preview.MediaOpened += (_, _) => previewReady = true;
        preview.MediaFailed += (_, _) => { previewReady = false; status.Text = Localization.Text("Audio preview is unavailable. You can still export the selection."); };
        preview.MediaEnded += (_, _) => Stop();
        clock.Tick += (_, _) => { wave.Playhead = preview.Position.TotalSeconds; wave.InvalidateVisual(); if (preview.Position.TotalSeconds >= end.Value) Stop(); };
        preview.Source = new Uri(path); preview.Play(); preview.Pause();
        _ = Load();

        void AddBoundary(string label, Slider slider)
        {
            var row = new DockPanel { Margin = new(0, 3, 0, 3) }; footer.Children.Add(row);
            var caption = UI.Caption(label, 12, LocalMediaDisclosure.PanelText); caption.Width = 150; DockPanel.SetDock(caption, Dock.Left); row.Children.Add(caption);
            slider.Minimum = 0; slider.SmallChange = .01; slider.LargeChange = 1; slider.IsMoveToPointEnabled = true;
            UI.LocalizedName(slider, label); System.Windows.Automation.AutomationProperties.SetAutomationId(slider, slider == start ? "AudioClipStart" : "AudioClipEnd"); row.Children.Add(slider);
        }
    }

    private static Button Command(string caption, string icon, Action action)
    {
        var button = UI.CaptionButton(caption, action); button.Content = Icons.Create(icon, 18, LocalMediaDisclosure.PanelText);
        button.ToolTip = Localization.Text(caption); UI.LocalizedName(button, caption);
        System.Windows.Automation.AutomationProperties.SetAutomationId(button, caption switch { "Back to player" => "AudioClipBack", "Preview selection" => "AudioClipPreview", "Stop preview" => "AudioClipStop", "Export WAV copy…" => "AudioClipExport", _ => "AudioClipCancelExport" });
        button.MinWidth = button.MinHeight = 40; button.Margin = new(0, 0, 8, 0); return button;
    }
    private async Task Load()
    {
        try
        {
            var data = await Task.Run(() => ReadWaveform(path, lifetime.Token), lifetime.Token);
            if (disposed) return;
            duration = data.Duration; wave.Duration = duration; wave.Peaks = data.Peaks;
            start.Maximum = end.Maximum = duration; end.Value = duration;
            start.IsEnabled = end.IsEnabled = listen.IsEnabled = save.IsEnabled = duration >= .01;
            Changed(false); status.Text = Localization.Text("Ready to trim. Export creates a new WAV file.");
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException or System.Runtime.InteropServices.COMException or NAudio.MmException)
        { if (!disposed) status.Text = Localization.Text("This audio format could not be decoded. Try a WAV, MP3, AAC or WMA file."); }
    }
    private void Changed(bool movedStart)
    {
        if (updating || duration <= 0) return;
        updating = true;
        if (end.Value - start.Value < .01) { if (movedStart) start.Value = Math.Max(0, end.Value - .01); else end.Value = Math.Min(duration, start.Value + .01); }
        wave.A = start.Value; wave.B = end.Value; wave.InvalidateVisual();
        selection.Text = $"A {Time(start.Value)}   →   B {Time(end.Value)}   ·   {Time(end.Value - start.Value)}";
        updating = false; Stop();
    }
    private static string Time(double value) => TimeSpan.FromSeconds(Math.Max(0, value)).ToString(@"hh\:mm\:ss\.fff", Localization.DisplayCulture);
    private void Play() { if (!previewReady) return; preview.Position = TimeSpan.FromSeconds(start.Value); preview.Play(); clock.Start(); }
    private void Stop() { preview.Pause(); clock.Stop(); wave.Playhead = -1; wave.InvalidateVisual(); }
    private async Task Save(Window owner)
    {
        if (export != null || end.Value <= start.Value) return;
        var dialog = new SaveFileDialog { Title = Localization.Text("Export WAV copy…"), Filter = "WAV|*.wav", FileName = Path.GetFileNameWithoutExtension(path) + "-clip.wav", DefaultExt = ".wav", AddExtension = true, OverwritePrompt = false };
        if (dialog.ShowDialog(owner) != true) return;
        if (File.Exists(dialog.FileName) || Path.GetFullPath(dialog.FileName).Equals(Path.GetFullPath(path), StringComparison.OrdinalIgnoreCase))
        { status.Text = Localization.Text("Choose a new filename. Existing files are never overwritten."); return; }
        var pending = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token); export = pending;
        double a = start.Value, b = end.Value;
        save.IsEnabled = start.IsEnabled = end.IsEnabled = false; cancel.Visibility = Visibility.Visible;
        status.Text = Localization.Text("Exporting WAV copy…");
        try { await Task.Run(() => Export(path, dialog.FileName, a, b, pending.Token), pending.Token); if (!disposed) status.Text = Localization.Text("WAV copy saved.") + " " + dialog.FileName; }
        catch (OperationCanceledException) { if (!disposed) status.Text = Localization.Text("Audio export canceled."); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException or System.Runtime.InteropServices.COMException or NAudio.MmException)
        { if (!disposed) status.Text = Localization.Text("Audio export failed. Check the output folder and try again."); }
        finally { export = null; pending.Dispose(); if (!disposed) { save.IsEnabled = start.IsEnabled = end.IsEnabled = true; cancel.Visibility = Visibility.Collapsed; } }
    }
    internal static (double Duration, float[] Peaks) ReadWaveform(string path, CancellationToken token)
    {
        using var reader = new AudioFileReader(path);
        double seconds = reader.TotalTime.TotalSeconds;
        if (!double.IsFinite(seconds) || seconds <= 0) throw new InvalidDataException();
        var peaks = new float[1200]; var buffer = new float[16384]; long position = 0;
        long samples = Math.Max(1, reader.Length / sizeof(float));
        int read;
        while ((read = reader.Read(buffer, 0, buffer.Length)) > 0)
        {
            token.ThrowIfCancellationRequested();
            for (int i = 0; i < read; i++, position++)
            { int bucket = (int)Math.Min(peaks.Length - 1, position * peaks.Length / samples); if (float.IsFinite(buffer[i])) peaks[bucket] = Math.Max(peaks[bucket], Math.Min(1, Math.Abs(buffer[i]))); }
        }
        return (seconds, peaks);
    }
    internal static void Export(string source, string target, double a, double b, CancellationToken token)
    {
        if (Path.GetFullPath(source).Equals(Path.GetFullPath(target), StringComparison.OrdinalIgnoreCase)) throw new IOException();
        string temporary = target + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var reader = new AudioFileReader(source))
            {
                if (!double.IsFinite(a) || !double.IsFinite(b) || a < 0 || b <= a || b > reader.TotalTime.TotalSeconds + .001) throw new ArgumentException();
                int channels = reader.WaveFormat.Channels;
                long first = (long)Math.Round(a * reader.WaveFormat.SampleRate), last = (long)Math.Round(b * reader.WaveFormat.SampleRate);
                reader.Position = first * channels * sizeof(float);
                long remaining = (last - first) * channels;
                using var writer = new WaveFileWriter(temporary, reader.WaveFormat);
                var buffer = new float[16384 / channels * channels];
                while (remaining > 0)
                {
                    token.ThrowIfCancellationRequested(); int read = reader.Read(buffer, 0, (int)Math.Min(buffer.Length, remaining));
                    if (read == 0) throw new EndOfStreamException(); writer.WriteSamples(buffer, 0, read); remaining -= read;
                }
            }
            token.ThrowIfCancellationRequested(); File.Move(temporary, target, false);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }
    public void Dispose() { if (disposed) return; disposed = true; lifetime.Cancel(); export?.Cancel(); clock.Stop(); preview.Close(); preview.Source = null; lifetime.Dispose(); }
}

internal sealed class AudioWaveform : FrameworkElement
{
    internal float[] Peaks = [];
    internal double Duration, A, B, Playhead = -1;
    internal event Action<bool, double>? BoundaryChanged;
    private bool dragging, dragStart;
    internal AudioWaveform()
    {
        Cursor = Cursors.SizeWE;
        MouseLeftButtonDown += (_, e) => { if (Duration <= 0 || ActualWidth <= 0) return; double seconds = e.GetPosition(this).X / ActualWidth * Duration; dragStart = Math.Abs(seconds - A) <= Math.Abs(seconds - B); dragging = CaptureMouse(); Move(e); e.Handled = true; };
        MouseMove += (_, e) => { if (dragging) Move(e); };
        MouseLeftButtonUp += (_, _) => { dragging = false; ReleaseMouseCapture(); };
        LostMouseCapture += (_, _) => dragging = false;
        SizeChanged += (_, _) => InvalidateVisual();
    }
    private void Move(MouseEventArgs e) => BoundaryChanged?.Invoke(dragStart, Math.Clamp(e.GetPosition(this).X / Math.Max(1, ActualWidth) * Duration, 0, Duration));
    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight, mid = h / 2;
        dc.DrawRoundedRectangle(LocalMediaDisclosure.TileFill, null, new Rect(0, 0, w, h), 12, 12);
        if (Duration <= 0 || w <= 0 || h <= 0) return;
        double left = A / Duration * w, right = B / Duration * w;
        dc.DrawRectangle(UI.Brush("#253F6884"), null, new Rect(left, 0, Math.Max(0, right - left), h));
        var pen = new Pen(LocalMediaDisclosure.PanelMutedText, 1);
        for (int i = 0; i < Peaks.Length; i++) { double x = (i + .5) / Peaks.Length * w, amplitude = Peaks[i] * (mid - 18); dc.DrawLine(pen, new Point(x, mid - amplitude), new Point(x, mid + amplitude)); }
        var marker = new Pen(LocalMediaDisclosure.PanelText, 2);
        foreach (double x in new[] { left, right }) { dc.DrawLine(marker, new Point(x, 0), new Point(x, h)); dc.DrawRoundedRectangle(LocalMediaDisclosure.PanelText, null, new Rect(Math.Clamp(x - 5, 0, Math.Max(0, w - 10)), 0, 10, 24), 4, 4); }
        if (Playhead >= 0) dc.DrawLine(new Pen(Brushes.Orange, 2), new Point(Playhead / Duration * w, 0), new Point(Playhead / Duration * w, h));
    }
}
