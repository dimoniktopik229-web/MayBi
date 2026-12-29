using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Win32;

namespace MayBi;

internal sealed partial class MayBiTools
{
    private ScreenRecordingService? captureRecorder;
    private CancellationTokenSource? captureCountdown;
    private CancellationTokenSource? captureOcrCancellation;
    private DispatcherTimer? captureTimer;
    private CaptureSource? captureSource;
    private string captureStatus = "Choose a source, then start recording.";
    private string captureLastFile = "";
    private readonly System.Collections.Generic.List<RecordingBookmark> captureBookmarks=new();
    private string captureOcrText = "";
    private string captureOcrStatus = "Select any text on your screens. Recognition stays on this device.";
    private bool captureBusy, captureOcrBusy, captureStopping;
    // Each loaded host owns its controls; recording/OCR data is shared.
    private event Action? captureUiChanged;
    partial void InitializeCaptureTools() { }
    partial void DisposeCaptureTools()
    {
        captureTimer?.Stop(); EndRecordingSpace(); CloseMicrophoneProbe(true); captureCountdown?.Cancel(); captureOcrCancellation?.Cancel();
        captureRecorder?.Dispose(); captureCountdown?.Dispose(); captureOcrCancellation?.Dispose(); captureUiChanged = null;
    }
    internal FrameworkElement? CapturePage(string id, ToolPageNavigation? navigation = null) => id switch { "tools-record" => RecordingPage(navigation), "tools-ocr" => OcrPage(navigation), _ => null };
    private static TextBlock CaptureText(string english, double size = 12, bool muted = false) => ToolText(Localization.Text(english), size, muted);
    private static Button CaptureButton(string english, Action action) => ToolButton(Localization.Text(english), action);
    // Use a single row for related controls on the inline island. A collapsed
    // action does not reserve a column; the remaining actions take its space.
    // Put the gap on the cells instead of the controls, whose margins are
    // normalized by ApplyInlineAppearance.
    private static Panel PrimaryRow(bool compact, params FrameworkElement[] children)
    {
        if (!compact)
        {
            var column = new StackPanel(); foreach (var child in children) column.Children.Add(child);
            return column;
        }
        var row = new System.Windows.Controls.Primitives.UniformGrid { Rows = 1, Margin = new(-3, 0, -3, 0) };
        foreach (var child in children)
        {
            var cell = new Border { Child = child, Margin = new(3, 0, 3, 0) };
            cell.SetBinding(UIElement.VisibilityProperty, new System.Windows.Data.Binding(nameof(UIElement.Visibility)) { Source = child });
            row.Children.Add(cell);
        }
        return row;
    }
    private static FrameworkElement PrimaryDetails(bool compact, FrameworkElement content, string caption = "More details")
    {
        if (!compact) return content;
        var header = new TextBlock { Text = Localization.Text(caption), TextWrapping = TextWrapping.Wrap, FontSize = 12, FontWeight = FontWeights.Medium };
        var details = new Expander { Header = header, Content = content, Margin = new(0, 3, 0, 3) };
        UI.LocalizedName(details, caption);
        return details;
    }
    private static Button PrimaryShortCaption(Button button, bool compact, string caption)
    {
        if (compact)
        {
            button.ToolTip ??= button.Content;
            button.Content = Localization.Text(caption);
        }
        return button;
    }
    private static ComboBox CaptureChoice(string name, string[] labels, int selected, Action<int> change)
    {
        var box = new ComboBox { ItemsSource = labels.Select(Localization.Text).ToArray(), SelectedIndex = selected, Margin = new(0, 3, 0, 7), MinHeight = 32 };
        UI.LocalizedName(box, name); box.SelectionChanged += (_, _) => { if (box.SelectedIndex >= 0) change(box.SelectedIndex); }; return box;
    }
    private void CaptureSave() { App.ChangeSettings(); }
    // For values that belong to a set: the chosen set remembers them too.
    private void CaptureKeep() { CapturePresets.Keep(App.Settings); CaptureSave(); }
    private FrameworkElement RecordingPage(ToolPageNavigation? navigation = null)
    {
        bool compact = navigation != null;
        var p = new StackPanel(); var options = new StackPanel(); bool alive = true; int sourceRequest = 0;
        options.Children.Add(CaptureText("Recording source", 13));
        var kind = CaptureChoice("Recording source", new[] { "Display", "Window", "Area" }, captureSource == null ? Math.Max(0, Array.IndexOf(CapturePresets.Sources, App.Settings.CaptureSourceKind)) : captureSource.Window != IntPtr.Zero ? 1 : captureSource?.Display == null && captureSource != null ? 2 : 0, _ => { });
        var available = new ComboBox { MinHeight = 32, Margin = new(0, 2, 0, 5) }; UI.LocalizedName(available, "Choose a display or window");
        var choose = CaptureButton("Select an area…", async () => await ChooseRecordingRegion(navigation));
        var sourceStatus = CaptureText("", 11, true);
        async Task Sources()
        {
            int request = ++sourceRequest;
            available.Visibility = kind.SelectedIndex == 2 ? Visibility.Collapsed : Visibility.Visible; choose.Visibility = kind.SelectedIndex == 2 ? Visibility.Visible : Visibility.Collapsed;
            if (kind.SelectedIndex == 2) { sourceStatus.Text = captureSource?.Display == null && captureSource?.Window == IntPtr.Zero ? captureSource.Title : Localization.Text("Drag an area across one or several displays."); return; }
            available.IsEnabled = false; sourceStatus.Text = Localization.Text("Loading sources…");
            try
            {
                int selectedKind = kind.SelectedIndex;
                System.Collections.Generic.IReadOnlyList<CaptureSource> list = App.DiagnosticMode
                    ? new[] { new CaptureSource(selectedKind == 1 ? "MayBi · Synthetic document" : "Display 1 · Synthetic fixture", selectedKind == 1 ? null : "fixture-display", selectedKind == 1 ? new IntPtr(1) : IntPtr.Zero, new System.Drawing.Rectangle(0, 0, 1920, 1080)) }
                    : await Task.Run(() => selectedKind == 1 ? ScreenRecordingService.Windows() : ScreenRecordingService.Displays());
                if (!alive || navigation?.IsCurrent == false || request != sourceRequest || kind.SelectedIndex != selectedKind) return;
                available.ItemsSource = list; available.SelectedItem = list.FirstOrDefault(s => s.Window == captureSource?.Window && s.Display == captureSource?.Display);
                if (available.SelectedIndex < 0 && list.Count > 0) available.SelectedIndex = 0;
                sourceStatus.Text = list.Count == 0 ? Localization.Text("No available sources. Restore the window and refresh.") : Localization.Text("Only the selected source will be recorded.");
            }
            catch (Exception ex) { if (alive && request == sourceRequest) sourceStatus.Text = CaptureError(ex); }
            finally { if (alive && request == sourceRequest) { available.IsEnabled = true; UpdateCaptureState(); } }
        }
        available.SelectionChanged += (_, _) => { if (available.SelectedItem is CaptureSource selected) captureSource = selected; UpdateCaptureState(); };
        kind.SelectionChanged += async (_, _) => { captureSource = null; if (kind.SelectedIndex >= 0) App.Settings.CaptureSourceKind = CapturePresets.Sources[kind.SelectedIndex]; CaptureKeep(); await Sources(); };
        var refreshSources = CaptureButton("Refresh sources", async () => await Sources());
        if (compact)
        {
            options.Children.Add(PrimaryRow(true, kind, refreshSources));
            options.Children.Add(available); options.Children.Add(choose); options.Children.Add(sourceStatus);
        }
        else
        {
            options.Children.Add(kind); options.Children.Add(available); options.Children.Add(choose); options.Children.Add(sourceStatus);
            options.Children.Add(refreshSources);
        }
        var s = App.Settings;
        options.Children.Add(CaptureText("Quality", 13));
        options.Children.Add(CaptureChoice("Recording resolution", new[] { "Source resolution", "720p · smaller file" }, s.CaptureRecording720p ? 1 : 0, n => { s.CaptureRecording720p = n == 1; CaptureKeep(); }));
        var frameRate = CaptureChoice("Recording frame rate", new[] { "24 fps", "30 fps", "60 fps" }, Array.IndexOf(CapturePresets.Rates, CapturePresets.Rate(s.CaptureRecordingFps)), n => { s.CaptureRecordingFps = CapturePresets.Rates[n]; CaptureKeep(); });
        var countdown = CaptureChoice("Recording countdown", new[] { "3 second countdown", "No countdown" }, s.CaptureRecordingCountdown == 0 ? 1 : 0, n => { s.CaptureRecordingCountdown = n == 1 ? 0 : 3; CaptureSave(); });
        if (compact)
        {
            // Give both localized selectors room for their selected value and arrow.
            var row = new Grid(); row.ColumnDefinitions.Add(new() { Width = new(1, GridUnitType.Star) }); row.ColumnDefinitions.Add(new() { Width = new(1, GridUnitType.Star) });
            row.RowDefinitions.Add(new() { Height = GridLength.Auto }); row.RowDefinitions.Add(new() { Height = GridLength.Auto });
            row.Children.Add(frameRate); var cell = new Border { Child = countdown, Margin = new(6, 0, 0, 0) }; Grid.SetColumn(cell, 1); row.Children.Add(cell);
            // If the island is extremely narrow or text is enlarged, the full
            // countdown choice must remain readable rather than lose its value.
            bool stacked = false;
            row.SizeChanged += (_, _) =>
            {
                bool narrow = row.ActualWidth < 292 * Accessibility.TextScale;
                if (narrow == stacked) return;
                stacked = narrow;
                Grid.SetColumnSpan(frameRate, stacked ? 2 : 1);
                Grid.SetColumn(cell, stacked ? 0 : 1); Grid.SetColumnSpan(cell, stacked ? 2 : 1); Grid.SetRow(cell, stacked ? 1 : 0);
                cell.Margin = stacked ? new(0) : new(6, 0, 0, 0);
            };
            options.Children.Add(row);
        }
        else { options.Children.Add(frameRate); options.Children.Add(countdown); }
        CheckBox Audio(string label, bool value, Action<bool> changed)
        {
            var box = new CheckBox { Content = Localization.Text(label), IsChecked = value, Margin = new(0, 4, 0, 6) }; UI.LocalizedName(box, label);
            box.Click += (_, _) => { changed(box.IsChecked == true); CaptureKeep(); }; return box;
        }
        options.Children.Add(PrimaryRow(compact, Audio("System sound", s.CaptureRecordingSystemAudio, v => s.CaptureRecordingSystemAudio = v),
            Audio("Microphone", s.CaptureRecordingMicrophone, v => s.CaptureRecordingMicrophone = v)));
        options.Children.Add(ExpandedRecordingOptions());
        p.Children.Add(ToolCard(options));
        var state = new StackPanel(); var captureStatusBlock = CaptureText("", 12); state.Children.Add(captureStatusBlock);
        var diskStatus=CaptureText("",11,true);UI.LocalizedName(diskStatus,"Recording disk space");state.Children.Add(diskStatus);
        var captureRecordButton = CaptureButton("Start recording", async () => await StartRecording(navigation));
        var capturePauseButton = CaptureButton("Pause", async () => { try { if (captureRecorder != null) await captureRecorder.TogglePause(); UpdateCaptureState(); } catch (Exception ex) { captureStatus = CaptureError(ex); UpdateCaptureState(); } });
        var captureStopButton = CaptureButton("Stop and save", async () => await StopRecording(navigation));
        state.Children.Add(PrimaryRow(compact, captureRecordButton, capturePauseButton, captureStopButton));
        var markPanel=new StackPanel();var markName=UI.Input("Bookmark name","","Optional bookmark name");markName.MaxLength=100;
        var markStatus=CaptureText("",11,true);markPanel.Children.Add(markName);
        markPanel.Children.Add(CaptureButton("Add recording bookmark",()=>
        {
            if(captureRecorder?.IsRecording!=true||captureStopping||captureBookmarks.Count>=2000)return;
            var label=markName.Text.Trim();if(label.Length==0)label=Localization.Format("Bookmark {0}",captureBookmarks.Count+1);
            captureBookmarks.Add(new((long)captureRecorder.Elapsed.TotalMilliseconds,label));markName.Clear();
            markStatus.Text=Localization.Format("Bookmarks: {0}",captureBookmarks.Count);
        }));markPanel.Children.Add(markStatus);state.Children.Add(markPanel);
        p.Children.Add(ToolCard(state));
        if (!string.IsNullOrEmpty(captureLastFile))
        {
            p.Children.Add(ToolText(Path.GetFileName(captureLastFile), 11, true));
            p.Children.Add(CaptureButton("Open in mini player",()=>{try{var window=new LocalMiniPlayerWindow(captureLastFile,App.Settings);TrackCaptureWindow(window);window.Show();}catch(Exception ex){captureStatus=CaptureError(ex);UpdateCaptureState();}}));
            p.Children.Add(PrimaryRow(compact, CaptureButton("Open saved video", () => CaptureOpenFile(captureLastFile)),
                CaptureButton("Show in folder", () =>
                {
                    if (ExplorerLaunch.TryRevealConfiguredItem(captureLastFile)) return;
                    captureStatus = Localization.Text("Could not show file");
                    UpdateCaptureState();
                })));
        }
        p.Children.Add(CaptureButton("Recording and OCR settings", () => App.ShowSettings("CaptureTools")));
        p.Children.Add(CaptureText("MP4 · H.264 · hardware encoding when available", 11, true));
        void Refresh()
        {
            bool active = captureRecorder?.IsRecording == true, paused = captureRecorder?.IsPaused == true;
            string elapsed = captureRecorder?.Elapsed.ToString(@"hh\:mm\:ss") ?? "00:00:00";
            options.IsEnabled = !active && !captureBusy && !captureStopping;
            markPanel.Visibility=active&&!captureStopping?Visibility.Visible:Visibility.Collapsed;
            markStatus.Text=Localization.Format("Bookmarks: {0}",captureBookmarks.Count);
            captureStatusBlock.Text = Localization.Text(active && paused ? "Paused" : captureStatus) + (active ? " · " + elapsed : "");
            diskStatus.Visibility=active&&!captureStopping&&recordingSpace!=null?Visibility.Visible:Visibility.Collapsed;
            if(diskStatus.Visibility==Visibility.Visible)diskStatus.Text=recordingSpaceStatus.Detail+(recordingSpaceStatus.Warn?" · "+Localization.Text("Stop and save"):"");
            captureRecordButton.Visibility = active || captureBusy || captureStopping ? Visibility.Collapsed : Visibility.Visible; captureRecordButton.IsEnabled = captureSource != null&&!MicrophoneProbeBusy;
            capturePauseButton.Visibility = active && !captureStopping ? Visibility.Visible : Visibility.Collapsed; capturePauseButton.Content = Localization.Text(paused ? "Resume" : "Pause");
            captureStopButton.Visibility = active || captureBusy || captureStopping ? Visibility.Visible : Visibility.Collapsed; captureStopButton.Content = Localization.Text(captureBusy ? "Cancel countdown" : "Stop and save"); captureStopButton.IsEnabled = !captureStopping;
        }
        p.Loaded += async (_, _) => { alive = true; captureUiChanged -= Refresh; captureUiChanged += Refresh; Refresh(); if (!captureBusy && captureRecorder?.IsRecording != true) await Sources(); };
        p.Unloaded += (_, _) => { alive = false; ++sourceRequest; captureUiChanged -= Refresh; };
        Refresh(); return p;
    }
    private async Task ChooseRecordingRegion(ToolPageNavigation? navigation = null)
    {
        if (App.DiagnosticMode) { captureStatus = "Capture is disabled in visual diagnostics."; UpdateCaptureState(); return; }
        using (navigation?.SuspendForPicker())
        {
            if (navigation == null) App.MayFinder?.HidePanel();
            var area = await CaptureRegionPicker.Pick(RecordingArea);
            if (navigation?.IsCurrent == false) return;
            if (area.HasValue) captureSource = new(Localization.Text("Area") + $" · {area.Value.Width} × {area.Value.Height}", null, IntPtr.Zero, area.Value);
            else { Navigate(navigation, "tools-record"); return; }
        }
        Navigate(navigation, "tools-record");
        // The bar under the area already said "Record".
        await StartRecording(navigation);
    }
    private async Task StartRecording(ToolPageNavigation? navigation = null, bool toFolder = false)
    {
        if (captureBusy || captureStopping || captureRecorder?.IsRecording == true || captureSource == null || MicrophoneProbeBusy) return;
        if (App.DiagnosticMode) { captureStatus = "Capture is disabled in visual diagnostics."; UpdateCaptureState(); return; }
        string path; var s = App.Settings;
        string folder = string.IsNullOrWhiteSpace(s.CaptureRecordingFolder) ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), "MayBi") : s.CaptureRecordingFolder;
        try
        {
            bool still=Gif(s);string ending=still?".gif":".mp4";
            if (!s.CaptureRecordingAutoSave && !toFolder)
            {
                using var suspension = navigation?.SuspendForPicker();
                var dialog = new SaveFileDialog { Title = Localization.Text("Save screen recording"), Filter = still ? "GIF|*.gif" : "MP4|*.mp4", DefaultExt = ending, FileName = "MayBi-" + DateTime.Now.ToString("yyyy-MM-dd-HHmmss") + ending, InitialDirectory = Directory.Exists(folder) ? folder : Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), OverwritePrompt = true };
                if (dialog.ShowDialog() != true || navigation?.IsCurrent == false) return; path = dialog.FileName;
            }
            else { Directory.CreateDirectory(folder); path = Path.Combine(folder, "MayBi-" + DateTime.Now.ToString("yyyy-MM-dd-HHmmss-fff") + ending); }
            s.NormalizeCaptureExpansion();
            var source = captureSource; var options = new CaptureRecordingOptions(s.CaptureRecording720p, s.CaptureRecordingFps, s.CaptureRecordingSystemAudio, s.CaptureRecordingMicrophone, s.CaptureQuality, s.CaptureBitrateMbps, s.CaptureCodec, s.CaptureSystemEndpoint, s.CaptureMicrophoneEndpoint, s.CaptureMaximumHeight, s.CaptureRecordingPointer, s.CaptureMicrophoneMode == "Auto", s.CaptureMicrophoneVolume, Gif(s) ? s.CaptureGifFps : 0);
            captureBusy = true; captureCountdown?.Dispose(); captureCountdown = new(); var token = captureCountdown.Token; UpdateCaptureState();
            for (int n = Settings.CountdownSeconds(s.CaptureRecordingCountdown); n > 0; n--)
            {
                captureStatus = Localization.Text("Starting in") + " " + n; UpdateCaptureState();
                PublishActivity("record", Localization.Text("Screen recording"), "screen", n.ToString(), Localization.Text("Countdown"), () => OpenPage("tools-record"), () => captureCountdown?.Cancel());
                await Task.Delay(1000, token);
            }
            token.ThrowIfCancellationRequested(); captureStatus = "Starting recording…"; UpdateCaptureState();
            if (captureRecorder != null)
            {
                // Dispose has a bounded wait for application shutdown. A new
                // recording must await the actual cleanup, even if a prior
                // native worker is still finalizing after that deadline.
                await captureRecorder.Stop();
                captureRecorder.Dispose();
            }
            captureRecorder = new ScreenRecordingService();
            await captureRecorder.Start(source, options, path, token);captureBookmarks.Clear();BeginRecordingSpace(captureRecorder.WritingPath);ShowRecordingFrame(source);
            captureBusy = false; captureStatus = captureRecorder.UsedCompatibilityMode ? "Recording · compatibility mode: 720p, 30 fps, software encoding" : "Recording";
            captureTimer ??= new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) }; captureTimer.Tick -= CaptureTick; captureTimer.Tick += CaptureTick; captureTimer.Start();
            UpdateCaptureState(); _ = SampleRecordingSpace(); _ = ObserveRecording(captureRecorder);
        }
        catch (OperationCanceledException) { captureStatus = "Recording cancelled."; captureBusy = false; RemoveActivity("record"); UpdateCaptureState(); }
        catch (Exception ex) { captureStatus = CaptureError(ex); captureBusy = false; RemoveActivity("record"); UpdateCaptureState(); }
    }
    private async Task ObserveRecording(ScreenRecordingService service)
    {
        await service.Finished;
        if (IsDisposed || service != captureRecorder || captureStopping) return;
        // A native completion/failure callback does not close our FileStream.
        // Use the same serialized cleanup as the Stop button before publishing
        // the saved file or allowing a new recording.
        await StopRecording(refreshPage: false);
    }
    private void CaptureTick(object? sender, EventArgs e){UpdateCaptureState();_ = SampleRecordingSpace();}
    // From the countdown until the file is saved.
    internal bool RecordingBusy => captureBusy || captureStopping || captureRecorder?.IsRecording == true;
    // Null when nothing is being recorded and MayBi can close at once.
    internal Task? FinishRecordingForExit()
    {
        captureCountdown?.Cancel();
        if (captureRecorder is not { } recorder || !recorder.IsRecording && !captureStopping) return null;
        return recorder.FinishBeforeExit(captureStopping ? recorder.Stop() : StopRecording(refreshPage: false), TimeSpan.FromSeconds(35));
    }
    private async Task StopRecording(ToolPageNavigation? navigation = null, bool refreshPage = true)
    {
        if (captureBusy) { captureCountdown?.Cancel(); return; }
        if (captureRecorder == null || captureStopping) return;
        captureStopping = true; bool picture = captureRecorder.IsGif; captureStatus = picture ? "Saving GIF…" : "Saving video…"; UpdateCaptureState();
        try
        {
            var result = await captureRecorder.Stop(); captureStatus = result.Error == null ? (picture ? "GIF saved" : "Video saved.") : Localization.Text("Recording failed:") + " " + result.Error;
            // Bookmarks go only to a finished new video, to the file it really has: one that lies under the chosen name from before keeps its own.
            if (result.HasVideo)
            {
                captureLastFile = result.Path; if (picture && result.Error == null) GifReady(result.Path);
                try { RecordingBookmarks.Save(result.Path, captureBookmarks); } catch (Exception ex) { App.Store.Log(ex); if (result.Error == null) captureStatus = "Video saved, but bookmarks could not be saved."; }
                if (result.Error == null) RecordLocalActivity("recording-saved");
            }
        }
        catch (Exception ex) { captureStatus = CaptureError(ex); }
        finally { captureStopping = false; captureTimer?.Stop(); EndRecordingSpace(); RemoveActivity("record"); UpdateCaptureState(); RaiseChanged(); if (refreshPage) Navigate(navigation, "tools-record"); }
    }
    private void UpdateCaptureState()
    {
        bool active = captureRecorder?.IsRecording == true; bool paused = captureRecorder?.IsPaused == true;
        string elapsed = RecordingClock(captureRecorder?.Elapsed ?? default);
        captureUiChanged?.Invoke();
        if(active&&!captureStopping)
        {
            string summary=paused?Localization.Text("Paused"):recordingSpaceStatus.CompactCaption;
            string? details=recordingSpace==null?null:recordingSpaceStatus.Detail;
            PublishActivity("record",Localization.Text("Screen recording"),"screen",elapsed,summary,()=>OpenPage("tools-record"),
                async()=>await StopRecording(refreshPage:false),tooltip:details);
        }
        App.Island?.RecordingChanged();
    }
    private FrameworkElement OcrPage(ToolPageNavigation? navigation = null)
    {
        bool compact = navigation != null;
        var p = new StackPanel();
        if (!compact) { p.Children.Add(CaptureText("Text from any area", 15)); p.Children.Add(CaptureText("Select any text on your screens. Recognition stays on this device.", 12, true)); }
        var controls = new StackPanel(); var language = new ComboBox { MinHeight = 32, Margin = new(0, 4, 0, 8) }; UI.LocalizedName(language, "Recognition language");
        language.Items.Add(new CaptureOcrLanguage("auto", Localization.Text("Automatic · Windows languages")));
        try { if (!App.DiagnosticMode) foreach (var item in CaptureOcrService.Languages()) language.Items.Add(item); }
        catch (Exception ex) { captureOcrStatus = CaptureError(ex); }
        language.SelectedItem = language.Items.Cast<CaptureOcrLanguage>().FirstOrDefault(l => l.Tag == App.Settings.CaptureOcrLanguage) ?? language.Items[0];
        language.SelectionChanged += (_, _) => { if (language.SelectedItem is CaptureOcrLanguage l) { App.Settings.CaptureOcrLanguage = l.Tag; CaptureSave(); } };
        controls.Children.Add(language); var select = CaptureButton("Select text area…", async () => await RecognizeRegion(navigation)); select.IsEnabled = !captureOcrBusy; controls.Children.Add(select); p.Children.Add(ToolCard(controls));
        var captureOcrStatusBlock = CaptureText(captureOcrStatus, 12, true); p.Children.Add(captureOcrStatusBlock);
        var captureOcrEditor = UI.Input("Recognized text", captureOcrText); captureOcrEditor.AcceptsReturn = true; captureOcrEditor.TextWrapping = TextWrapping.Wrap; captureOcrEditor.VerticalScrollBarVisibility = ScrollBarVisibility.Auto; captureOcrEditor.MinHeight = compact ? 90 : 125; captureOcrEditor.MaxHeight = 250; captureOcrEditor.Margin = new(0, 6, 0, 8);
        captureOcrEditor.TextChanged += (_, _) => { captureOcrText = captureOcrEditor.Text; captureUiChanged?.Invoke(); }; p.Children.Add(captureOcrEditor);
        p.Children.Add(PrimaryRow(compact, CaptureButton("Copy text", () => { if (string.IsNullOrWhiteSpace(captureOcrText)) return; try { Clipboard.SetText(captureOcrText); captureOcrStatus = "Text copied."; } catch (Exception ex) { captureOcrStatus = CaptureError(ex); } captureUiChanged?.Invoke(); }),
            CaptureButton("Clear text", () => { captureOcrText = ""; captureUiChanged?.Invoke(); })));
        p.Children.Add(PrimaryDetails(compact, OcrTranslationPanel(), "Translate recognized text"));
        p.Children.Add(PrimaryRow(compact, CaptureButton("Language settings in Windows", () => CaptureOpenFile("ms-settings:regionlanguage")),
            PrimaryShortCaption(CaptureButton("Recording and OCR settings", () => App.ShowSettings("CaptureTools")), compact, "Settings")));
        if (compact) p.Children.Add(PrimaryDetails(true, CaptureText("Select any text on your screens. Recognition stays on this device.", 11, true)));
        void Refresh()
        {
            select.IsEnabled = !captureOcrBusy;
            captureOcrStatusBlock.Text = Localization.Text(captureOcrStatus);
            if (captureOcrEditor.Text != captureOcrText) captureOcrEditor.Text = captureOcrText;
        }
        p.Loaded += (_, _) => { captureUiChanged -= Refresh; captureUiChanged += Refresh; Refresh(); };
        p.Unloaded += (_, _) => captureUiChanged -= Refresh;
        return p;
    }
    private async Task RecognizeRegion(ToolPageNavigation? navigation = null)
    {
        if (captureOcrBusy) return;
        if (App.DiagnosticMode) { captureOcrStatus = "Capture is disabled in visual diagnostics."; Navigate(navigation, "tools-ocr"); return; }
        captureOcrBusy = true; captureUiChanged?.Invoke();
        try
        {
            using var suspension = navigation?.SuspendForPicker();
            if (navigation == null) App.MayFinder?.HidePanel();
            var area = await CaptureRegionPicker.Pick(); if (!area.HasValue || navigation?.IsCurrent == false) return;
            CaptureOcrService.ValidateArea(area.Value); await Task.Delay(180);
            if (navigation?.IsCurrent == false) return;
            captureOcrStatus = "Recognizing…"; captureOcrCancellation?.Dispose(); captureOcrCancellation = new();
            // Keep the originating host suspended until the screenshot has been read.
            var recognition = CaptureOcrService.CaptureAndRecognize(area.Value, App.Settings.CaptureOcrLanguage, captureOcrCancellation.Token);
            captureOcrText = await recognition; captureOcrStatus = string.IsNullOrWhiteSpace(captureOcrText) ? "No text found. Select a clearer, smaller area." : "Ready. You can edit the text before copying.";
        }
        catch (OperationCanceledException) { captureOcrStatus = "Recognition cancelled."; }
        catch (Exception ex) { captureOcrStatus = CaptureError(ex); }
        finally { captureOcrBusy = false; captureUiChanged?.Invoke(); if (!IsDisposed) Navigate(navigation, "tools-ocr"); }
    }
    private static string CaptureError(Exception ex)
    {
        var root = ex; while (root.InnerException != null) root = root.InnerException;
        if (root is DllNotFoundException or BadImageFormatException or FileLoadException) return Localization.Text("The recording component could not load. Install Microsoft Visual C++ 2015–2022 Redistributable for your Windows architecture and restart MayBi.");
        return Localization.Text(root.Message);
    }
    private static void CaptureOpenFile(string target) { try { Process.Start(new ProcessStartInfo(target) { UseShellExecute = true }); } catch { } }
}
