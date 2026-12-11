using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

namespace MayBi;

internal sealed class MediaClipEffectsWindow : StableWindow
{
    private readonly string source;
    private readonly TimeSpan? start, end;
    private readonly ComboBox crop, color, speed;
    private readonly Slider brightness, contrast, saturation, fadeIn, fadeOut;
    private readonly CheckBox sharpen;
    private readonly TextBlock encoderPath, status;
    private readonly Button export, preview, cancel, show;
    private readonly ProgressBar progress;
    private readonly StackPanel settings;
    private CancellationTokenSource? active;
    private CancellationTokenSource? encoderPreparation;
    private string? ffmpeg, result, previewResult;
    private LocalMiniPlayerWindow? previewWindow;
    private bool closed, encoderRequested;

    internal MediaClipEffectsWindow(string source, TimeSpan? start = null, TimeSpan? end = null)
    {
        if (!LocalMiniPlayerWindow.IsLocalFile(source)) throw new ArgumentException(Localization.Text("Choose a local media file."));
        this.source = Path.GetFullPath(source); this.start = start; this.end = end;
        Title = L("Clip effects"); Width = 650; Height = 760; MinWidth = 460; MinHeight = 460;
        WindowStartupLocation = WindowStartupLocation.CenterOwner; ShowInTaskbar = true;
        LocalMediaDisclosure.ApplyWindowChrome(this);
        var root = new DockPanel { Background = LocalMediaDisclosure.PanelFill, LastChildFill = true };
        var header = new DockPanel { Margin = new Thickness(22, 15, 14, 10) };
        header.MouseLeftButtonDown += (_, e) => { if (e.ClickCount == 1 && e.OriginalSource is not System.Windows.Controls.Button) { try { DragMove(); } catch (InvalidOperationException) { } } };
        var close = Button("Close", Close); close.Width = 60; DockPanel.SetDock(close, Dock.Right); header.Children.Add(close);
        var names = new StackPanel(); names.Children.Add(Text("Clip effects", 22));
        names.Children.Add(new TextBlock { Text = Path.GetFileName(source), Foreground = LocalMediaDisclosure.PanelMutedText,
            FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis, ToolTip = source });
        header.Children.Add(names); DockPanel.SetDock(header, Dock.Top); root.Children.Add(header);

        var footer = new StackPanel { Margin = new Thickness(22, 12, 22, 18) };
        status = new TextBlock { Foreground = LocalMediaDisclosure.PanelMutedText, TextWrapping = TextWrapping.Wrap, FontSize = 12 };
        UI.Named(status, L("Effect export status")); AutomationProperties.SetAutomationId(status, "MediaClipEffectStatus");
        footer.Children.Add(status);
        progress = new ProgressBar { Minimum = 0, Maximum = 100, Height = 5, Margin = new Thickness(0, 9, 0, 9), Visibility = Visibility.Collapsed };
        footer.Children.Add(progress);
        var buttons = new WrapPanel();
        preview = Button("Preview rendered result", () => _ = Render(true));
        export = Button("Export MP4 copy…", () => _ = Render(false));
        cancel = Button("Cancel export", () => active?.Cancel()); cancel.IsEnabled = false;
        show = Button("Show result", ShowResult); show.IsEnabled = false;
        buttons.Children.Add(preview); buttons.Children.Add(export); buttons.Children.Add(cancel); buttons.Children.Add(show); footer.Children.Add(buttons);
        DockPanel.SetDock(footer, Dock.Bottom); root.Children.Add(footer);

        settings = new StackPanel { Margin = new Thickness(22, 6, 22, 10) };
        var hint = Text("Effects are applied to a new copy. Preview renders the selected interval with these settings.", 12);
        hint.TextWrapping = TextWrapping.Wrap; hint.Foreground = LocalMediaDisclosure.PanelMutedText; settings.Children.Add(hint);
        if (start.HasValue || end.HasValue)
            settings.Children.Add(new TextBlock { Text = L("Selected interval") + ": " + (start ?? TimeSpan.Zero).ToString(@"hh\:mm\:ss\.fff") + " – " + (end?.ToString(@"hh\:mm\:ss\.fff") ?? "…"), Foreground = LocalMediaDisclosure.PanelMutedText, Margin = new Thickness(0, 6, 0, 4) });
        encoderPath = new TextBlock { Text = L("Preparing video processing…"), Foreground = LocalMediaDisclosure.PanelMutedText, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 7, 0, 3) };
        settings.Children.Add(encoderPath);
        Section("Frame and color");
        crop = Choice("Crop", ["Original", "16:9", "9:16", "1:1"]);
        color = Choice("Color filter", ["Original", "Monochrome", "Warm", "Cool"]);
        brightness = Adjustment("Brightness", -.5, .5, 0);
        contrast = Adjustment("Contrast", .5, 2, 1);
        saturation = Adjustment("Saturation", 0, 2, 1);
        sharpen = new CheckBox { Content = L("Mild sharpening"), Foreground = LocalMediaDisclosure.PanelText, Margin = new Thickness(0, 9, 0, 8) };
        UI.Named(sharpen, L("Mild sharpening")); AutomationProperties.SetAutomationId(sharpen, "MediaClipEffectSharpen"); settings.Children.Add(sharpen);
        Section("Timing and fades");
        speed = Choice("Playback speed", ["0.25×", "0.5×", "0.75×", "1×", "1.25×", "1.5×", "2×", "4×"]); speed.SelectedIndex = 3;
        fadeIn = Adjustment("Fade in seconds", 0, 10, 0);
        fadeOut = Adjustment("Fade out seconds", 0, 10, 0);
        settings.Children.Add(Text("Fades affect video and its embedded audio. Each fade is limited to half of the rendered interval.", 12));
        var reset = Button("Reset effects", () => { crop.SelectedIndex = color.SelectedIndex = 0; brightness.Value = 0; contrast.Value = saturation.Value = 1; speed.SelectedIndex = 3; fadeIn.Value = fadeOut.Value = 0; sharpen.IsChecked = false; });
        settings.Children.Add(reset);
        var scroll = new ScrollViewer { Content = settings, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
        root.Children.Add(scroll); Content = root;
        Loaded += (_, _) => _ = PrepareEncoder();
        Closed += (_, _) => { closed = true; encoderPreparation?.Cancel(); active?.Cancel(); previewWindow?.Close(); DeletePreview(); };
        UpdateButtons();
    }

    private static string L(string key) => Localization.Text(key);
    private static TextBlock Text(string key, double size) => new() { Text = L(key), FontSize = size, Foreground = LocalMediaDisclosure.PanelText,
        TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 3, 0, 4) };
    private static Button Button(string key, Action action)
    {
        var button = new Button { Content = L(key), Padding = new Thickness(11, 7, 11, 7), Margin = new Thickness(0, 4, 7, 4),
            Background = SystemParameters.HighContrast ? SystemColors.ControlBrush : UI.Brush("#2A2A2E"), Foreground = LocalMediaDisclosure.PanelText,
            BorderBrush = LocalMediaDisclosure.Separator, MinHeight = 32 };
        UI.Named(button, L(key)); AutomationProperties.SetAutomationId(button, "MediaClipEffect:" + key);
        button.Click += (_, _) => action(); return button;
    }
    private void Section(string key)
    {
        var heading = Text(key, 15); heading.FontWeight = FontWeights.SemiBold; heading.Margin = new Thickness(0, 19, 0, 6); settings.Children.Add(heading);
    }
    private ComboBox Choice(string key, string[] choices)
    {
        var row = new Grid { Margin = new Thickness(0, 4, 0, 4) };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(160) }); row.ColumnDefinitions.Add(new ColumnDefinition());
        var label = Text(key, 12); label.VerticalAlignment = VerticalAlignment.Center; row.Children.Add(label);
        var choice = new ComboBox { MinHeight = 30, SelectedIndex = 0, Foreground = SystemParameters.HighContrast ? SystemColors.ControlTextBrush : Brushes.Black };
        foreach (string id in choices) choice.Items.Add(new ComboBoxItem { Content = L(id), Tag = id });
        UI.Named(choice, L(key)); AutomationProperties.SetAutomationId(choice, "MediaClipEffect:" + key);
        Grid.SetColumn(choice, 1); row.Children.Add(choice); settings.Children.Add(row); return choice;
    }
    private Slider Adjustment(string key, double min, double max, double value)
    {
        var row = new DockPanel { Margin = new Thickness(0, 6, 0, 6) };
        var label = Text(key, 12); label.Width = 160; label.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(label, Dock.Left); row.Children.Add(label);
        var readout = Text("", 12); readout.Width = 50; readout.TextAlignment = TextAlignment.Right; DockPanel.SetDock(readout, Dock.Right); row.Children.Add(readout);
        var slider = new Slider { Minimum = min, Maximum = max, Value = value, IsMoveToPointEnabled = true, VerticalAlignment = VerticalAlignment.Center };
        UI.Named(slider, L(key)); AutomationProperties.SetAutomationId(slider, "MediaClipEffect:" + key);
        void Update() => readout.Text = slider.Value.ToString("0.##", Localization.DisplayCulture);
        slider.ValueChanged += (_, _) => Update(); Update(); row.Children.Add(slider); settings.Children.Add(row); return slider;
    }
    private static string Selected(ComboBox box) => ((ComboBoxItem)box.SelectedItem).Tag.ToString()!;
    private MediaClipEffectOptions Options() => new(Selected(crop), brightness.Value, contrast.Value, saturation.Value, Selected(color),
        new[] { .25, .5, .75, 1, 1.25, 1.5, 2, 4 }[speed.SelectedIndex], fadeIn.Value, fadeOut.Value, sharpen.IsChecked == true);
    private async Task PrepareEncoder()
    {
        if (encoderRequested) return;
        encoderRequested = true;
        using var cancellation = new CancellationTokenSource(); encoderPreparation = cancellation;
        try
        {
            ffmpeg = await BundledFFmpeg.GetPathAsync(cancellation.Token);
            if (!closed) encoderPath.Text = L(ffmpeg != null ? "Video processing is ready." : "Video processing is unavailable in this installation.");
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException or InvalidOperationException or NotSupportedException or System.ComponentModel.Win32Exception)
        { if (!closed) encoderPath.Text = L("Video processing could not be prepared.") + " " + ex.Message; }
        finally { encoderPreparation = null; if (!closed) UpdateButtons(); }
    }
    private void UpdateButtons()
    {
        bool running = active != null; settings.IsEnabled = !running;
        preview.IsEnabled = export.IsEnabled = !running && ffmpeg != null; cancel.IsEnabled = running;
        show.IsEnabled = !running && result != null && File.Exists(result);
        progress.Visibility = running ? Visibility.Visible : Visibility.Collapsed;
    }
    private async Task Render(bool forPreview)
    {
        if (active != null || ffmpeg == null) return;
        string target;
        if (forPreview)
        {
            previewWindow?.Close(); previewWindow = null; DeletePreview();
            target = Path.Combine(Path.GetTempPath(), "MayBi-effects-preview-" + Guid.NewGuid().ToString("N") + ".mp4");
            previewResult = target;
        }
        else
        {
            var picker = new SaveFileDialog { Title = L("Export MP4 copy…"), Filter = "MP4|*.mp4", FileName = Path.GetFileNameWithoutExtension(source) + "-effects.mp4", OverwritePrompt = false };
            if (picker.ShowDialog(this) != true) return; target = picker.FileName;
            if (File.Exists(target)) { status.Text = L("Choose a new file name to save a copy."); return; }
        }
        using var cancellation = new CancellationTokenSource(); active = cancellation; progress.Value = 0;
        status.Text = forPreview ? L("Rendering preview…") : L("Exporting clip…"); UpdateButtons();
        var updates = new Progress<double>(value => { if (!closed && active == cancellation) progress.Value = value; });
        try
        {
            var options = Options();
            await MediaClipEffects.WriteAsync(source, ffmpeg, target, start, end, options, cancellation.Token, updates);
            if (closed) { if (forPreview) DeletePreview(); return; }
            status.Text = forPreview ? L("Rendered preview is ready.") : Localization.Format("Saved copy as {0}.", Path.GetFileName(target));
            if (forPreview)
            {
                previewWindow = new LocalMiniPlayerWindow(target) { Owner = this };
                previewWindow.Closed += (_, _) => { previewWindow = null; DeletePreview(); };
                previewWindow.Show();
            }
            else result = target;
        }
        catch (OperationCanceledException) { if (!closed) status.Text = L("Clip export canceled."); if (forPreview) DeletePreview(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException or NotSupportedException or System.Runtime.InteropServices.COMException or System.ComponentModel.Win32Exception)
        { if (!closed) status.Text = L("The effects could not be rendered.") + " " + ex.Message; if (forPreview) DeletePreview(); }
        finally { active = null; if (!closed) UpdateButtons(); }
    }
    private void ShowResult()
    {
        if (result != null && File.Exists(result)) new LocalMiniPlayerWindow(result) { Owner = this }.Show();
    }
    private void DeletePreview()
    {
        if (previewResult == null) return;
        string owned = previewResult; previewResult = null;
        try { File.Delete(owned); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // MediaElement releases its decoder asynchronously after Close.
            _ = Task.Run(async () =>
            {
                for (int attempt = 0; attempt < 8; attempt++)
                {
                    await Task.Delay(250 * (attempt + 1));
                    try { File.Delete(owned); return; }
                    catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
                }
            });
        }
    }
}
