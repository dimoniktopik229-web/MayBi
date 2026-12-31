using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace MayBi;

internal sealed partial class MayBiTools
{
    private readonly List<Window> captureFloatingWindows = [];
    private CancellationTokenSource? captureTranslationCancel;
    internal FrameworkElement? CaptureExpansionPage(string id, ToolPageNavigation? navigation = null) => id switch
    {
        "tools-pin" => ScreenPinPage(navigation), "tools-mini-player" => MiniPlayerPage(navigation), _ => null
    };
    internal void InitializeCaptureExpansion() { }
    internal void DisposeCaptureExpansion()
    {
        captureTranslationCancel?.Cancel();
        foreach (var window in captureFloatingWindows.ToArray()) window.Close();
        captureFloatingWindows.Clear(); phoneUpload?.Dispose(); phoneUpload = null;
    }
    private FrameworkElement ExpandedRecordingOptions()
    {
        var p = new StackPanel(); var s = App.Settings; s.NormalizeCaptureExpansion();
        var quality=CaptureChoice("Recording quality preset", ["Compact · quality 60", "Balanced · quality 85", "Detailed · quality 95"], s.CaptureQuality >= 95 ? 2 : s.CaptureQuality < 75 ? 0 : 1,
            n => { s.CaptureQuality = new[] { 60, 85, 95 }[n]; CaptureKeep(); });
        int[] rates = [0, 2, 4, 8, 12, 20, 35, 50];
        var bitrate=CaptureChoice("Video bitrate", ["Automatic bitrate · quality preset", "2 Mbps", "4 Mbps", "8 Mbps", "12 Mbps", "20 Mbps", "35 Mbps", "50 Mbps"], Math.Max(0, Array.IndexOf(rates, s.CaptureBitrateMbps)), n => { s.CaptureBitrateMbps = rates[n]; CaptureSave(); });
        var codec=CaptureChoice("Video codec and profile", ["H.264 High · MP4", "H.264 Main · compatible MP4"], s.CaptureCodec == "H264Main" ? 1 : 0, n => { s.CaptureCodec = n == 1 ? "H264Main" : "H264"; CaptureSave(); });
        int[] heights = [0, 1080, 1440, 2160];
        var resolution=CaptureChoice("Maximum recording resolution", ["Source resolution", "1080p maximum", "1440p maximum", "2160p maximum"], Math.Max(0, Array.IndexOf(heights, s.CaptureMaximumHeight)), n => { s.CaptureMaximumHeight = heights[n]; CaptureKeep(); });
        p.Children.Add(SecondaryRow(true,2,160,SecondaryField("Recording quality preset",quality),SecondaryField("Video bitrate",bitrate),SecondaryField("Video codec and profile",codec),SecondaryField("Maximum recording resolution",resolution)));
        p.Children.Add(CaptureText("720p takes priority. Fixed bitrate overrides the quality preset. H.265 and AV1 are not advertised without a verified encoder.", 11, true));
        var endpoints = new StackPanel();
        FrameworkElement Endpoint(string label, bool microphone)
        {
            var devices = new List<(string Id, string Label)> { ("", Localization.Text("Windows default device")) };
            try
            {
                if (!App.DiagnosticMode) devices.AddRange(RecordingAudioEndpoints(microphone));
            }
            catch (Exception ex) { endpoints.Children.Add(CaptureText(CaptureError(ex), 11, true)); }
            string selected = microphone ? s.CaptureMicrophoneEndpoint : s.CaptureSystemEndpoint;
            if (selected.Length > 0 && devices.All(d => d.Id != selected)) devices.Add((selected, Localization.Text("Saved device unavailable")));
            var list = new ComboBox { ItemsSource = devices.Select(d => d.Label).ToArray(), SelectedIndex = Math.Max(0, devices.FindIndex(d => d.Id == selected)), MinHeight = 32, Margin = new(0, 3, 0, 8) };
            UI.LocalizedName(list, label);
            list.SelectionChanged += (_, _) => { if (list.SelectedIndex < 0) return; if (microphone) s.CaptureMicrophoneEndpoint = devices[list.SelectedIndex].Id; else s.CaptureSystemEndpoint = devices[list.SelectedIndex].Id; CaptureSave(); };
            return SecondaryField(label,list);
        }
        p.Children.Add(endpoints);
        p.Children.Add(MicrophoneProbePanel());
        p.Children.Add(CaptureText("Devices are recorded only when their sound switches above are enabled. System sound includes all apps playing on the selected output.", 11, true));
        var advanced = new Expander { Header = Localization.Text("Advanced recording settings"), Content = p, Margin = new(0, 8, 0, 4) };
        // Asking Windows for the sound devices takes time on the interface thread, so it waits until the section is opened.
        bool listed = false;
        advanced.Expanded += (_, _) =>
        {
            if (listed) return;
            listed = true;
            endpoints.Children.Add(SecondaryRow(true,2,160,Endpoint("System sound output", false),Endpoint("Recording microphone", true)));
        };
        return advanced;
    }

    // Keep mixed-mode binding inside the guarded settings call.
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static (string Id, string Label)[] RecordingAudioEndpoints(bool microphone) =>
        microphone
            ? ScreenRecorderLib.Recorder.GetSystemAudioCaptureDevices().Select(d => (d.DeviceName, d.FriendlyName)).ToArray()
            : ScreenRecorderLib.Recorder.GetSystemAudioLoopbackDevices().Select(d => (d.DeviceName, d.FriendlyName)).ToArray();

    private FrameworkElement OcrTranslationPanel()
    {
        var p = new StackPanel(); p.Children.Add(CaptureText("Translate recognized text", 13));
        p.Children.Add(CaptureText("Only clicking Translate sends the edited text to the selected configured provider. Windows OCR does not translate text.", 11, true));
        var assistant = App.Assistant;
        AssistantProvider[] providers = [];
        var provider = new ComboBox { MinHeight = 32, Margin = new(0, 5, 0, 6) }; UI.LocalizedName(provider, "Translation provider");
        var target = UI.Input("Translation target language", Localization.Language switch { "ru" => "Russian", "es" => "Spanish", "id" => "Indonesian", _ => "English" }); target.MaxLength = 80; p.Children.Add(SecondaryRow(true,SecondaryField("Translation provider",provider),SecondaryField("Translation target language",target)));
        var result = UI.Input("Translated text", ""); result.IsReadOnly = true; result.AcceptsReturn = true; result.TextWrapping = TextWrapping.Wrap; result.MinHeight = 100; result.MaxHeight = 240; result.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        var status = CaptureText("Configure a text provider in assistant settings first.", 11, true);
        bool alive = true, busy = false;
        Button? translate = null;
        translate = CaptureButton("Translate", async () =>
        {
            if (busy || provider.SelectedItem is not AssistantProvider selected || string.IsNullOrWhiteSpace(captureOcrText)) return;
            if (App.DiagnosticMode) { status.Text = Localization.Text("Provider requests are disabled in visual diagnostics."); return; }
            if (captureOcrText.Length > 16000 || string.IsNullOrWhiteSpace(target.Text)) { status.Text = Localization.Text("Enter a target language and use no more than 16000 text characters."); return; }
            // Snapshot exactly the visible edited text and selected configuration for this explicit request.
            var snapshot = System.Text.Json.JsonSerializer.Deserialize<AssistantProvider>(System.Text.Json.JsonSerializer.Serialize(selected))!;
            snapshot.Tools = false;
            string input = captureOcrText, language = target.Text.Trim();
            captureTranslationCancel?.Cancel(); captureTranslationCancel = new(); var cancellation = captureTranslationCancel;
            busy = true; translate!.IsEnabled = false; status.Text = Localization.Text("Translating…");
            try
            {
                using var transport = new AssistantTransport();
                string translated = await CaptureTranslationService.Translate(snapshot, App.Assistant?.Keys.Read(snapshot.Id), input, language, transport, cancellation.Token);
                if (alive) { result.Text = translated; status.Text = Localization.Text("Translation ready."); }
            }
            catch (OperationCanceledException) { if (alive) status.Text = Localization.Text("Translation canceled."); }
            catch (Exception ex) { if (alive) status.Text = CaptureError(ex); }
            finally { busy = false; if (alive) translate!.IsEnabled = providers.Length > 0; if (captureTranslationCancel == cancellation) captureTranslationCancel = null; cancellation.Dispose(); }
        });
        translate.IsEnabled = false; p.Children.Add(SecondaryRow(true,translate,CaptureButton("Configure translation provider", App.ShowAssistantProviders)));
        p.Children.Add(status); p.Children.Add(result); p.Children.Add(CaptureButton("Copy translation", () => { if (result.Text.Length > 0) try { Clipboard.SetText(result.Text); } catch (Exception ex) { status.Text = CaptureError(ex); } }));
        void RefreshProviders()
        {
            var next = assistant?.Options.Providers.Where(v => v.Backend != "Hermes" && !string.IsNullOrWhiteSpace(v.Model) && Uri.TryCreate(v.BaseUrl, UriKind.Absolute, out _)).ToArray() ?? [];
            if (providers.SequenceEqual(next)) return;
            string? selectedId = (provider.SelectedItem as AssistantProvider)?.Id;
            providers = next; provider.ItemsSource = providers;
            provider.SelectedItem = providers.FirstOrDefault(v => v.Id == selectedId) ?? providers.FirstOrDefault();
            translate.IsEnabled = !busy && providers.Length > 0;
            if (!busy) status.Text = Localization.Text(providers.Length == 0 ? "Configure a text provider in assistant settings first." : "Translation is optional. No text is sent automatically.");
        }
        RefreshProviders();
        p.Loaded += (_, _) => { alive = true; if (assistant != null) { assistant.Changed -= RefreshProviders; assistant.Changed += RefreshProviders; } RefreshProviders(); };
        p.Unloaded += (_, _) => { alive = false; if (assistant != null) assistant.Changed -= RefreshProviders; captureTranslationCancel?.Cancel(); };
        return ToolCard(p);
    }
    private FrameworkElement ScreenPinPage(ToolPageNavigation? navigation)
    {
        var p = new StackPanel(); if(navigation==null)p.Children.Add(CaptureText("Pinned screen snapshot", 15));
        p.Children.Add(CaptureText("Select a region to keep a static snapshot in a floating window. Nothing is captured before you confirm the region; it stays in memory until closed.", 12, true));
        var status = CaptureText("", 11, true);
        p.Children.Add(CaptureButton("Select and pin a region…", async () =>
        {
            if (App.DiagnosticMode) { status.Text = Localization.Text("Capture is disabled in visual diagnostics."); return; }
            try
            {
                BitmapSource? snapshot = null;
                using (navigation?.SuspendForPicker())
                {
                    if (navigation == null) App.MayFinder?.HidePanel();
                    var area = await CaptureRegionPicker.Pick(); if (!area.HasValue || navigation?.IsCurrent == false) return;
                    CaptureOcrService.ValidateArea(area.Value); await Task.Delay(180); if (navigation?.IsCurrent == false || IsDisposed) return;
                    snapshot = await Task.Run(() => ScreenSnapshot.Capture(area.Value));
                }
                if (IsDisposed || navigation?.IsCurrent == false) return;
                var window = new PinnedSnapshotWindow(snapshot!); TrackCaptureWindow(window); window.Show();
                RecordLocalActivity("snapshot-pinned");
                status.Text = Localization.Text("Snapshot pinned. Close its window to discard the image.");
            }
            catch (Exception ex) { status.Text = CaptureError(ex); }
        })); p.Children.Add(status); return p;
    }
    private FrameworkElement MiniPlayerPage(ToolPageNavigation? navigation)
    {
        var p = new StackPanel(); if(navigation==null)p.Children.Add(CaptureText("MayBi media player", 15));
        p.Children.Add(CaptureText("Open a local photo, audio, or video file. Photos support zoom and rotation; videos support timeline repeat. Windows provides the media codecs.", 12, true));
        var status = CaptureText("", 11, true);
        p.Children.Add(CaptureButton("Open media library", () =>
        {
            if (App.DiagnosticMode) { status.Text = Localization.Text("Local file playback requires an explicit live user action."); return; }
            try { LocalMediaRegistration.LaunchWorkspace(); }
            catch (Exception ex) { status.Text = CaptureError(ex); }
        }));
        p.Children.Add(CaptureButton("Choose local media…", () =>
        {
            if (App.DiagnosticMode) { status.Text = Localization.Text("Local file playback requires an explicit live user action."); return; }
            using var suspension = navigation?.SuspendForPicker();
            var picker = new OpenFileDialog { Title = Localization.Text("Choose local media…"), Filter = Localization.Text("Photos, audio and video") + "|*.jpg;*.jpeg;*.png;*.bmp;*.gif;*.tif;*.tiff;*.webp;*.mp4;*.m4v;*.wmv;*.avi;*.mkv;*.mov;*.webm;*.mp3;*.wav;*.m4a;*.aac;*.flac;*.ogg;*.opus;*.wma|"+Localization.Text("All files")+"|*.*", CheckFileExists = true };
            if (picker.ShowDialog() != true || navigation?.IsCurrent == false) return;
            if (!LocalMiniPlayerWindow.IsLocalFile(picker.FileName)) { status.Text = Localization.Text("Choose a local media file."); return; }
            try
            {
                if (!LocalMediaRegistration.LaunchViewer(picker.FileName))
                    status.Text = Localization.Text("The media window could not be opened.");
            }
            catch (Exception ex) { status.Text = CaptureError(ex); }
        })); p.Children.Add(status); return p;
    }
    private void TrackCaptureWindow(Window window)
    {
        // Bound retained images and decoders; closing a previous window releases its resources.
        // Screenshot editors may hold unsaved work, so only viewers and pins are auto-closed; editors stay until the user closes them.
        if (captureFloatingWindows.Count >= 6 && captureFloatingWindows.Find(w => w is not ScreenshotEditorWindow) is { } oldest) oldest.Close();
        captureFloatingWindows.Add(window); window.Closed += (_, _) => captureFloatingWindows.Remove(window);
    }
}

