using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Microsoft.Win32;

namespace MayBi;

internal sealed class MediaTransitionWindow : StableWindow
{
    private readonly string first, second;
    private readonly TimeSpan firstIn, firstOut, secondIn, secondOut;
    private readonly ComboBox transition;
    private readonly Slider duration;
    private readonly TextBlock status, encoder;
    private readonly ProgressBar progress;
    private readonly Button save, cancel, show;
    private CancellationTokenSource? active;
    private CancellationTokenSource? encoderPreparation;
    private string? ffmpeg, result;
    private bool closed, encoderRequested;

    internal MediaTransitionWindow(string first, string second, TimeSpan firstIn, TimeSpan firstOut, TimeSpan secondIn, TimeSpan secondOut)
    {
        this.first = first; this.second = second; this.firstIn = firstIn; this.firstOut = firstOut; this.secondIn = secondIn; this.secondOut = secondOut;
        Title = L("Transition between clips"); Width = 590; Height = 550; MinWidth = 440; MinHeight = 450; WindowStartupLocation = WindowStartupLocation.CenterOwner;
        LocalMediaDisclosure.ApplyWindowChrome(this);
        var content = new StackPanel { Margin = new Thickness(22) };
        var header = new DockPanel(); var close = Action("Close", Close); DockPanel.SetDock(close, Dock.Right); header.Children.Add(close); header.Children.Add(Label("Transition between clips", 21));
        header.MouseLeftButtonDown += (_, e) => { if (e.OriginalSource is TextBlock) { try { DragMove(); } catch (InvalidOperationException) { } } };
        content.Children.Add(header);
        content.Children.Add(new TextBlock { Text = Path.GetFileName(first) + "  →  " + Path.GetFileName(second), Foreground = LocalMediaDisclosure.PanelMutedText, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 10, 0, 8) });
        content.Children.Add(Label("Export a joined MP4 copy with a real video and audio crossfade. Sources stay unchanged.", 12));
        content.Children.Add(Label("Output follows the first clip frame, up to 1080p at 30 fps. Missing audio is replaced with silence.", 12));
        content.Children.Add(Label("Transition", 13));
        transition = new ComboBox { MinHeight = 32, Margin = new Thickness(0, 3, 0, 8) };
        foreach (var pair in new[] { ("fade", "Dissolve"), ("fadeblack", "Fade through black"), ("wipeleft", "Wipe left") }) transition.Items.Add(new ComboBoxItem { Tag = pair.Item1, Content = L(pair.Item2) });
        transition.SelectedIndex = 0; Mark(transition, "Transition"); content.Children.Add(transition);
        var readout = Label("Transition seconds", 13); content.Children.Add(readout);
        duration = new Slider { Minimum = .1, Maximum = Math.Max(.1, Math.Min(5, Math.Min((firstOut - firstIn).TotalSeconds, (secondOut - secondIn).TotalSeconds) - .1)), Value = .5, IsMoveToPointEnabled = true, Margin = new Thickness(0, 5, 0, 9) };
        Mark(duration, "Transition seconds"); duration.ValueChanged += (_, _) => readout.Text = L("Transition seconds") + ": " + duration.Value.ToString("0.00", Localization.DisplayCulture); content.Children.Add(duration);
        encoder = Label("Preparing video processing…", 12); content.Children.Add(encoder);
        status = Label("", 12); Mark(status, "Transition status"); content.Children.Add(status);
        progress = new ProgressBar { Height = 5, Minimum = 0, Maximum = 100, Margin = new Thickness(0, 9, 0, 9), Visibility = Visibility.Collapsed }; content.Children.Add(progress);
        var buttons = new WrapPanel(); save = Action("Export transition copy…", () => _ = Save()); cancel = Action("Cancel export", () => active?.Cancel());
        show = Action("Show result", () => { if (result != null && File.Exists(result)) new LocalMiniPlayerWindow(result) { Owner = this }.Show(); });
        buttons.Children.Add(save); buttons.Children.Add(cancel); buttons.Children.Add(show); content.Children.Add(buttons);
        Content = new Border { Background = LocalMediaDisclosure.PanelFill, Child = new ScrollViewer { Content = content, VerticalScrollBarVisibility = ScrollBarVisibility.Auto } };
        Loaded += (_, _) => _ = PrepareEncoder();
        Closed += (_, _) => { closed = true; encoderPreparation?.Cancel(); active?.Cancel(); }; Update();
    }
    private static string L(string key) => Localization.Text(key);
    private static TextBlock Label(string key, double size) => new() { Text = L(key), FontSize = size, Foreground = LocalMediaDisclosure.PanelText, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 5, 0, 5) };
    private static void Mark(FrameworkElement element, string name) { UI.Named(element, L(name)); AutomationProperties.SetAutomationId(element, "MediaTransition:" + name); }
    private static Button Action(string key, System.Action click)
    {
        var button = new Button { Content = L(key), Foreground = LocalMediaDisclosure.PanelText, Background = SystemParameters.HighContrast ? SystemColors.ControlBrush : UI.Brush("#2A2A2E"), BorderBrush = LocalMediaDisclosure.Separator, Padding = new Thickness(10, 7, 10, 7), Margin = new Thickness(0, 4, 7, 4) };
        Mark(button, key); button.Click += (_, _) => click(); return button;
    }
    private async Task PrepareEncoder()
    {
        if (encoderRequested) return;
        encoderRequested = true;
        using var cancellation = new CancellationTokenSource(); encoderPreparation = cancellation;
        try
        {
            ffmpeg = await BundledFFmpeg.GetPathAsync(cancellation.Token);
            if (!closed) encoder.Text = L(ffmpeg != null ? "Video processing is ready." : "Video processing is unavailable in this installation.");
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException or InvalidOperationException or NotSupportedException or System.ComponentModel.Win32Exception)
        { if (!closed) encoder.Text = L("Video processing could not be prepared.") + " " + ex.Message; }
        finally { encoderPreparation = null; if (!closed) Update(); }
    }
    private void Update() { bool busy = active != null; save.IsEnabled = !busy && ffmpeg != null; transition.IsEnabled = duration.IsEnabled = !busy; cancel.IsEnabled = busy; show.IsEnabled = !busy && result != null; progress.Visibility = busy ? Visibility.Visible : Visibility.Collapsed; }
    private async Task Save()
    {
        if (active != null || ffmpeg == null) return;
        var picker = new SaveFileDialog { Title = L("Export transition copy…"), Filter = "MP4|*.mp4", FileName = Path.GetFileNameWithoutExtension(first) + "-transition.mp4", OverwritePrompt = false };
        if (picker.ShowDialog(this) != true) return;
        using var cancellation = new CancellationTokenSource(); active = cancellation; progress.Value = 0; status.Text = L("Rendering transition…"); Update();
        try
        {
            await MediaTransitionExport.WriteAsync(first, second, firstIn, firstOut, secondIn, secondOut, ffmpeg, picker.FileName, duration.Value, ((ComboBoxItem)transition.SelectedItem).Tag.ToString()!, cancellation.Token,
                new Progress<double>(value => { if (!closed && active == cancellation) progress.Value = value; }));
            if (!closed) { result = picker.FileName; status.Text = Localization.Format("Saved copy as {0}.", Path.GetFileName(result)); }
        }
        catch (OperationCanceledException) { if (!closed) status.Text = L("Clip export canceled."); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException or NotSupportedException or System.Runtime.InteropServices.COMException or System.ComponentModel.Win32Exception)
        { if (!closed) status.Text = L("The transition could not be rendered.") + " " + ex.Message; }
        finally { active = null; if (!closed) Update(); }
    }
}
