using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

internal static class CaptureExpansionDiagnostics
{
    [DllImport("user32.dll", EntryPoint = "SendMessageW")]
    private static extern IntPtr SendSizingMessage(IntPtr window, int message, IntPtr edge, ref Native.Rect bounds);

    [DllImport("user32.dll", EntryPoint = "SendMessageW")]
    private static extern IntPtr SendSizeMoveEnded(IntPtr window, int message, IntPtr unusedWParam, IntPtr unusedLParam);

    internal static async Task Run(App app, string directory, string? syntheticVideo, Action<string, bool> check)
    {
        if (!app.DiagnosticMode || !Environment.GetCommandLineArgs().Contains("--isolated-diagnostics")) throw new InvalidOperationException("Capture expansion checks require isolated diagnostics.");
        Directory.CreateDirectory(directory); var evidence = new Dictionary<string, object>();
        async Task Probe(string name, Func<Task> run)
        {
            try { await run(); }
            catch (Exception ex) { check(name + ": " + ex.GetType().Name + " — " + ex.Message, false); evidence[name] = new { error = ex.ToString() }; }
            File.WriteAllText(Path.Combine(directory, "capture-expansion-operations.json"), JsonSerializer.Serialize(evidence, new JsonSerializerOptions { WriteIndented = true }));
        }
        void Click(Button button) => button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        static IEnumerable<DependencyObject> MediaDescendants(DependencyObject root) =>
            Diagnostics.Descendants(root).Concat(Diagnostics.LogicalDescendants(root)).Distinct();
        Button FindButton(DependencyObject root, string identity)
        {
            var descendants = root is LocalPhotoViewerWindow or LocalMiniPlayerWindow ? MediaDescendants(root) : Diagnostics.Descendants(root);
            return descendants.OfType<Button>().Single(button => UI.Identity(button) == identity || button.Content?.ToString() == Localization.Text(identity));
        }

        await Probe("Phone transfer web page fixtures", () =>
        {
            // Preview the very same production templates without opening listeners or accessing user files.
            DateTimeOffset expiry = DateTimeOffset.Now.AddMinutes(10);
            File.WriteAllText(Path.Combine(directory, "phone-send-preview.html"), PhoneTransferPages.Download("Фото — тестовый файл.jpg", 2_740_000, "/synthetic-fixture/download", expiry));
            File.WriteAllText(Path.Combine(directory, "phone-receive-preview.html"), PhoneUploadSession.CreateLandingPage(expiry));
            evidence["phone-web"] = new { template = "Production templates", token = "Synthetic only", listenerOpened = false };
            return Task.CompletedTask;
        });

        await Probe("Static snapshot operations", async () =>
        {
            var visual = new DrawingVisual();
            using (var drawing = visual.RenderOpen())
            {
                drawing.DrawRectangle(Brushes.White, null, new Rect(0, 0, 640, 360));
                drawing.DrawRectangle(Brushes.Cyan, null, new Rect(20, 40, 280, 260));
                drawing.DrawRectangle(Brushes.Magenta, null, new Rect(340, 40, 280, 260));
            }
            var bitmap = new RenderTargetBitmap(640, 360, 96, 96, PixelFormats.Pbgra32); bitmap.Render(visual); bitmap.Freeze();
            var window = new PinnedSnapshotWindow(bitmap);
            try
            {
                window.Show(); await Task.Delay(120); window.UpdateLayout();
                var image = Diagnostics.Descendants(window).OfType<System.Windows.Controls.Image>().Single();
                var zoom = Diagnostics.Descendants(window).OfType<Slider>().Single(s => UI.Identity(s) == "Snapshot zoom");
                var opacity = Diagnostics.Descendants(window).OfType<Slider>().Single(s => UI.Identity(s) == "Snapshot opacity");
                zoom.Value = .5; opacity.Value = .65;
                var pin = Diagnostics.Descendants(window).OfType<CheckBox>().Single(); pin.IsChecked = false; pin.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
                await Task.Delay(80);
                check("Pinned snapshot creates an owned native window with the exact synthetic bitmap and working zoom opacity pin controls", new WindowInteropHelper(window).Handle != IntPtr.Zero && ReferenceEquals(image.Source, bitmap) && Math.Abs(image.Width - 320) < .1 && Math.Abs(window.Opacity - .65) < .001 && !window.Topmost);
                opacity.Value = 1; StartVisualDiagnostics.Save(window, Path.Combine(directory, "snapshot-synthetic.png"));
                Click(FindButton(window, "Close snapshot"));
                check("Snapshot Close action releases its visual image reference", !window.IsVisible && window.Content == null && image.Source == null);
                evidence["snapshot"] = new { source = "Generated in-memory 640×360 cyan/magenta bitmap, no screen read", zoom = .5, opacity = .65, closed = !window.IsVisible };
            }
            finally { window.Close(); }
            var guarded = app.Tools.CaptureExpansionPage("tools-pin")!;
            Click(FindButton(guarded, "Select and pin a region…"));
            check("Snapshot region action retains its real-screen guard in isolated diagnostics", Diagnostics.Descendants(guarded).OfType<TextBlock>().Any(t => t.Text == Localization.Text("Capture is disabled in visual diagnostics.")));
        });

        await Probe("Screenshot editor synthetic",async()=>
        {
            var pixels=new byte[320*180*4];
            for(int i=0;i<pixels.Length;i+=4){pixels[i]=(byte)(i/4%320);pixels[i+1]=(byte)(i/1280%180);pixels[i+2]=140;pixels[i+3]=255;}
            var bitmap=BitmapSource.Create(320,180,96,96,PixelFormats.Bgra32,null,pixels,1280);bitmap.Freeze();
            var editor=new ScreenshotEditorWindow(bitmap){ShowActivated=false};
            try
            {
                editor.Show();await Task.Delay(150);editor.UpdateLayout();
                check("Screenshot editor opens with native resolution and editing controls",Diagnostics.Descendants(editor).OfType<TextBox>().Any(t=>UI.Identity(t)=="Image width"&&t.Text=="320")&&Diagnostics.Descendants(editor).OfType<TextBox>().Any(t=>UI.Identity(t)=="Image height"&&t.Text=="180")&&Diagnostics.Descendants(editor).OfType<Button>().Any(b=>UI.Identity(b)=="Select crop")&&Diagnostics.Descendants(editor).OfType<Button>().Any(b=>UI.Identity(b)=="Save image…"));
                StartVisualDiagnostics.Save(editor,Path.Combine(directory,"screenshot-editor-synthetic.png"));
                Click(FindButton(editor, "Hide private area"));
                var colors = Diagnostics.Descendants(editor).OfType<ComboBox>().Single(c => UI.Identity(c) == "Privacy fill color");
                colors.SelectedIndex = 1;
                var canvas = Diagnostics.Descendants(editor).OfType<Canvas>().Single(c => UI.Identity(c) == "Screenshot canvas");
                var source = PresentationSource.FromVisual(canvas)!;
                foreach (var key in new[] { Key.Right, Key.Enter })
                    canvas.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, source, Environment.TickCount, key) { RoutedEvent = Keyboard.KeyDownEvent });
                Click(FindButton(editor, "Preview export"));
                editor.UpdateLayout();
                var preview = Diagnostics.Descendants(editor).OfType<System.Windows.Controls.Image>().Single(i => UI.Identity(i) == "Export preview image");
                byte[] Pixel(BitmapSource image)
                {
                    byte[] bytes = new byte[4];
                    new FormatConvertedBitmap(image, PixelFormats.Bgra32, null, 0).CopyPixels(new Int32Rect(140, 69, 1, 1), bytes, 4, 0);
                    return bytes;
                }
                check("Screenshot redaction keyboard route shows the exact flattened light fill preview", preview.IsVisible && preview.Source is BitmapSource output && Pixel(output).SequenceEqual(new byte[] { 250, 247, 245, 255 }));
                StartVisualDiagnostics.Save(editor, Path.Combine(directory, "screenshot-private-preview.png"));
                Click(FindButton(editor, "Back to screenshot editing"));
                Click(FindButton(editor, "Undo privacy fill"));
                Click(FindButton(editor, "Preview export"));
                check("Undo redaction restores original pixels to a fresh export preview", preview.Source is BitmapSource restored && Pixel(restored).SequenceEqual(Pixel(bitmap)));
            }
            finally{editor.Close();}
            var page=app.Tools.Page("tools-screenshot");
            Click(FindButton(page,"Capture screenshot"));
            check("Screenshot page never captures the real desktop during isolated diagnostics",Diagnostics.Descendants(page).OfType<TextBlock>().Any(t=>t.Text==Localization.Text("Capture is disabled in visual diagnostics.")));
        });

        await Probe("Local QR screenshot and generation", async () =>
        {
            const string text = "https://example.test/maybi";
            var page = app.Tools.Page("tools-screenshot");
            Click(FindButton(page, "QR from text…"));
            var generator = app.Windows.OfType<CaptureQrWindow>().Single();
            try
            {
                generator.UpdateLayout();
                var input = Diagnostics.Descendants(generator).OfType<TextBox>().Single(t => UI.Identity(t) == "Text for QR code");
                var generate = FindButton(generator, "Create QR code");
                var rendered = Diagnostics.Descendants(generator).OfType<System.Windows.Controls.Image>().Single(i => UI.Identity(i) == "Generated QR code");
                input.Text = text;
                Click(generate);
                if (rendered.Source is not BitmapSource code) throw new InvalidOperationException("QR generation did not produce a bitmap preview.");
                check("Screenshot tools open the QR generator with a decodable local preview", CaptureQr.Read(code) == text && FindButton(generator, "Copy QR image").IsEnabled);
                StartVisualDiagnostics.Save(generator, Path.Combine(directory, "qr-text-preview.png"));
                input.Text = "Changed input";
                check("Editing QR input invalidates its previously generated image", rendered.Source == null && !FindButton(generator, "Copy QR image").IsEnabled);

                var editor = new ScreenshotEditorWindow(code) { ShowActivated = false };
                try
                {
                    editor.Show();
                    editor.UpdateLayout();
                    Click(FindButton(editor, "Read QR from screenshot"));
                    CaptureQrResultWindow? result = null;
                    for (int wait = 0; result == null && wait < 20; wait++)
                    {
                        await Task.Delay(50);
                        result = editor.OwnedWindows.OfType<CaptureQrResultWindow>().FirstOrDefault();
                    }
                    if (result == null) throw new InvalidOperationException("QR recognition did not surface the reviewed text.");
                    var output = Diagnostics.Descendants(result).OfType<TextBox>().Single(t => UI.Identity(t) == "Recognized QR content");
                    check("Reading QR from the screenshot shows the exact read-only text and a separate open action", output.Text == text && output.IsReadOnly && FindButton(result, "Open QR link…").IsEnabled);
                    StartVisualDiagnostics.Save(result, Path.Combine(directory, "qr-read-result.png"));
                    evidence["qr"] = new { width = code.PixelWidth, height = code.PixelHeight, decoded = output.Text, openInvoked = false };
                }
                finally { editor.Close(); }
            }
            finally { generator.Close(); }
        });

        await Probe("Review shelf package without listening", async () =>
        {
            string fixture = Path.Combine(directory, "phone-package-fixture");
            Directory.CreateDirectory(fixture);
            string first = Path.Combine(fixture, "Synthetic photo.txt"), second = Path.Combine(fixture, "Synthetic note.txt");
            await File.WriteAllTextAsync(first, "fixture only");
            await File.WriteAllTextAsync(second, "another fixture");
            await app.Tools.ReviewShelfPhonePackage([first, second]);
            var page = app.Tools.Page("tools-phone");
            var window = new Window { Title = "Synthetic MayBi phone package", Content = new ScrollViewer { Content = page }, Width = 465, Height = 665, Background = UI.Brush("#171A20"), ShowActivated = false };
            try
            {
                window.Show(); window.UpdateLayout();
                var text = Diagnostics.Descendants(page).OfType<TextBlock>().Select(t => t.Text).ToArray();
                var fields = Diagnostics.Descendants(page).OfType<ComboBox>().Select(UI.Identity).ToArray();
                check("Phone package reviews selected names, total size, its name and editable expiry and limit before sharing",
                    text.Contains("Synthetic photo.txt") && text.Contains("Synthetic note.txt") && text.Contains(Localization.Format("{0} files · {1} before compression", 2, Localization.Format("{0:N0} bytes", 27))) &&
                    Diagnostics.Descendants(page).OfType<TextBox>().Any(t => UI.Identity(t) == "Archive file name") && fields.Contains("Phone package link lifetime") && fields.Contains("Phone package size limit") &&
                    !Diagnostics.Descendants(page).OfType<System.Windows.Controls.Image>().Any(i => UI.Identity(i) == "Scan this QR code on your phone"));
                var share=FindButton(page,"Prepare ZIP and share");
                static double Luminance(Color c)
                {
                    static double Linear(byte channel){double s=channel/255d;return s<=.04045?s/12.92:Math.Pow((s+.055)/1.055,2.4);}
                    return .2126*Linear(c.R)+.7152*Linear(c.G)+.0722*Linear(c.B);
                }
                check("Phone package primary action keeps readable contrast after the MayFinder theme is applied",
                    share.Background is SolidColorBrush fill&&share.Content is TextBlock{Foreground:SolidColorBrush ink}
                    && (Math.Max(Luminance(fill.Color),Luminance(ink.Color))+.05)/(Math.Min(Luminance(fill.Color),Luminance(ink.Color))+.05)>=4.5);
                StartVisualDiagnostics.Save(window, Path.Combine(directory, "phone-package-preview.png"));
                Click(share);
                var refreshed = app.Tools.Page("tools-phone");
                check("Isolated phone package preparation has a live-network guard and never creates a receiver QR",
                    Diagnostics.Descendants(refreshed).OfType<TextBlock>().Any(t => t.Text == Localization.Text("Network sharing requires an explicit live user action.")) &&
                    !Diagnostics.Descendants(refreshed).OfType<System.Windows.Controls.Image>().Any(i => UI.Identity(i) == "Scan this QR code on your phone"));
                evidence["phone-package"] = new { selected = 2, bytes = 27, listenerOpened = false };
            }
            finally
            {
                Click(FindButton(page, "Back to single file"));
                window.Close();
            }
        });

        await Probe("Workspace schematic", async () =>
        {
            var workspace = new SavedWorkspace { Name = "Synthetic two display layout", Apps = [
                new WorkspaceApp { Path = "C:\\MayBi-Fixtures\\Editor.exe", Title = "Synthetic editor", Monitor = "fixture-main", X = .1, Y = .1, Width = .5, Height = .7 },
                new WorkspaceApp { Path = "C:\\MayBi-Fixtures\\Music.exe", Title = "Synthetic music", Monitor = "fixture-main", X = .62, Y = .2, Width = .35, Height = .55 },
                new WorkspaceApp { Path = "C:\\MayBi-Fixtures\\Browser.exe", Title = "Synthetic browser", Monitor = "fixture-other", Maximized = true }
            ] };
            var preview = (FrameworkElement)typeof(MayBiTools).GetMethod("WorkspacePreview", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(app.Tools, [workspace])!;
            var window = new Window { Title = "Synthetic workspace preview", Content = new ScrollViewer { Content = preview }, Width = 380, Height = 550, Background = UI.Brush("#171A20") };
            try
            {
                window.Show(); await Task.Delay(100); window.UpdateLayout();
                var canvases = Diagnostics.Descendants(window).OfType<Canvas>().ToArray();
                var apps = canvases.SelectMany(c => c.Children.OfType<Border>()).ToArray();
                check("Production workspace preview draws two saved monitors and all three synthetic app rectangles", canvases.Length == 2 && apps.Length == 3 && Math.Abs(apps[0].Width - 160) < .1 && Math.Abs(Canvas.GetLeft(apps[0]) - 32) < .1 && Math.Abs(apps[2].Width - 320) < .1);
                StartVisualDiagnostics.Save(window, Path.Combine(directory, "workspace-synthetic.png"));
                evidence["workspace"] = new { monitors = canvases.Length, appRectangles = apps.Length, source = "Synthetic saved geometry only", screenshotRead = false };
            }
            finally { window.Close(); }
        });

        await Probe("Embedded screen recording component", () =>
        {
            var component = Assembly.Load(new AssemblyName("ScreenRecorderLib"));
#pragma warning disable IL3000 // CaptureNativeBootstrap extracts and loads this mixed-mode assembly from disk.
            string path = component.Location;
#pragma warning restore IL3000
            check("The embedded recording component loads from a path supported by its native loader",
                Path.IsPathFullyQualified(path) && path.Length <= CaptureNativeBootstrap.MaximumLoadPathLength &&
                component.GetType("ScreenRecorderLib.Recorder") != null);
            evidence["recording-component"] = new { path, pathLength = path.Length };
            return Task.CompletedTask;
        });

        await Probe("Advanced recording settings controls", async () =>
        {
            var page = app.Tools.CapturePage("tools-record")!;
            var window = new Window { Title = "Synthetic recording settings", Content = new ScrollViewer { Content = page }, Width = 430, Height = 720, Background = UI.Brush("#171A20") };
            try
            {
                window.Show(); await Task.Delay(100);
                Diagnostics.Descendants(window).OfType<Expander>().Single().IsExpanded = true; window.UpdateLayout();
                ComboBox Choice(string identity) => Diagnostics.Descendants(window).OfType<ComboBox>().Single(c => UI.Identity(c) == identity);
                Choice("Recording quality preset").SelectedIndex = 2;
                Choice("Video bitrate").SelectedIndex = 4;
                Choice("Video codec and profile").SelectedIndex = 1;
                Choice("Maximum recording resolution").SelectedIndex = 1;
                await Task.Delay(900); await app.Dispatcher.InvokeAsync(() => { }, System.Windows.Threading.DispatcherPriority.ContextIdle);
                var saved = app.Store.Load<Settings>("settings");
                check("Real advanced recording controls persist quality bitrate codec profile and resolution without enabling audio", saved.CaptureQuality == 95 && saved.CaptureBitrateMbps == 12 && saved.CaptureCodec == "H264Main" && saved.CaptureMaximumHeight == 1080 && !saved.CaptureRecordingSystemAudio && !saved.CaptureRecordingMicrophone);
                StartVisualDiagnostics.Save(window, Path.Combine(directory, "recording-advanced-settings.png"));
                evidence["recording-settings"] = new { saved.CaptureQuality, saved.CaptureBitrateMbps, saved.CaptureCodec, saved.CaptureMaximumHeight, saved.CaptureRecordingSystemAudio, saved.CaptureRecordingMicrophone };
            }
            finally { window.Close(); }
        });

        await Probe("Translation consent and loopback transport", async () =>
        {
            var providers = app.Assistant.Options.Providers;
            try
            {
                app.Assistant.Options.Providers = [];
                var page = app.Tools.CapturePage("tools-ocr")!;
                var translate = FindButton(page, "Translate");
                check("OCR translation with no configured provider is visibly disabled", !translate.IsEnabled && Diagnostics.Descendants(page).OfType<TextBlock>().Any(t => t.Text == Localization.Text("Configure a text provider in assistant settings first.")));
                var spy = new NeverCalledTransport(); bool rejected = false;
                try { await CaptureTranslationService.Translate(null, null, "Synthetic OCR", "Русский", spy, CancellationToken.None); }
                catch (InvalidOperationException) { rejected = true; }
                check("Missing provider fails before any transport request", rejected && spy.Calls == 0);
                var window = new Window { Title = "Synthetic translation provider refresh", Content = new ScrollViewer { Content = page }, Width = 430, Height = 720, ShowActivated = false, Background = UI.Brush("#171A20") };
                try
                {
                    window.Show(); await Task.Delay(100); window.UpdateLayout();
                    var picker = Diagnostics.Descendants(page).OfType<ComboBox>().Single(c => UI.Identity(c) == "Translation provider");
                    var first = new AssistantProvider { Name = "Synthetic first", BaseUrl = "http://127.0.0.1:1/", Model = "fixture-first" };
                    var second = new AssistantProvider { Name = "Synthetic second", BaseUrl = "http://127.0.0.1:1/", Model = "fixture-second" };
                    app.Assistant.Options.Providers = [first, second]; app.Assistant.SaveOptions();
                    check("An already open OCR panel enables translation when a text provider is configured", translate.IsEnabled && picker.Items.Count == 2 && ReferenceEquals(picker.SelectedItem, first));
                    picker.SelectedItem = second;
                    var edited = new AssistantProvider { Id = second.Id, Name = "Synthetic second edited", BaseUrl = second.BaseUrl, Model = "fixture-edited" };
                    app.Assistant.Options.Providers = [first, edited]; app.Assistant.SaveOptions();
                    check("An already open OCR panel retains the selection but uses the updated saved provider", translate.IsEnabled && ReferenceEquals(picker.SelectedItem, edited));
                    app.Assistant.Options.Providers = []; app.Assistant.SaveOptions();
                    check("Removing providers immediately disables translation in the still-open OCR panel", !translate.IsEnabled && picker.Items.Count == 0);
                }
                finally { window.Close(); }
            }
            finally { app.Assistant.Options.Providers = providers; app.Assistant.SaveOptions(); }
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            var listener = new TcpListener(IPAddress.Loopback, 0); listener.Start();
            try
            {
                int port = ((IPEndPoint)listener.LocalEndpoint).Port;
                string requestBody = ""; int requests = 0;
                var server = Task.Run(async () =>
                {
                    using var socket = await listener.AcceptTcpClientAsync(timeout.Token); using var stream = socket.GetStream();
                    var bytes = new List<byte>(); var one = new byte[1];
                    while (bytes.Count < 8192)
                    {
                        if (await stream.ReadAsync(one, timeout.Token) == 0) throw new IOException("Incomplete fixture header.");
                        bytes.Add(one[0]); int n = bytes.Count; if (n >= 4 && bytes[n - 4] == 13 && bytes[n - 3] == 10 && bytes[n - 2] == 13 && bytes[n - 1] == 10) break;
                    }
                    string header = Encoding.ASCII.GetString(bytes.ToArray());
                    string line = header.Split("\r\n").Single(l => l.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase));
                    int length = int.Parse(line[(line.IndexOf(':') + 1)..]); if (length < 0 || length > 100000) throw new IOException("Fixture request too large.");
                    var body = new byte[length]; await stream.ReadExactlyAsync(body, timeout.Token); requestBody = Encoding.UTF8.GetString(body); requests++;
                    byte[] response = Encoding.UTF8.GetBytes("{\"choices\":[{\"finish_reason\":\"stop\",\"message\":{\"role\":\"assistant\",\"content\":\"Синтетический перевод 123\"}}]}");
                    await stream.WriteAsync(Encoding.ASCII.GetBytes($"HTTP/1.1 200 OK\r\nContent-Type: application/json\r\nContent-Length: {response.Length}\r\nConnection: close\r\n\r\n"), timeout.Token); await stream.WriteAsync(response, timeout.Token);
                }, timeout.Token);
                var provider = new AssistantProvider { Name = "Synthetic local translator", BaseUrl = $"http://127.0.0.1:{port}/v1/", Model = "synthetic-translation", Protocol = "ChatCompletions", Tools = true, Vision = true };
                using var transport = new AssistantTransport();
                string translated = await CaptureTranslationService.Translate(provider, null, "Synthetic edited OCR 123", "Русский", transport, timeout.Token);
                await server;
                using var body = JsonDocument.Parse(requestBody); var messages = body.RootElement.GetProperty("messages");
                bool inputMatches = messages.EnumerateArray().Any(m => m.GetProperty("role").GetString() == "user" && m.GetProperty("content").GetString() == "Synthetic edited OCR 123");
                check("Production translation sends only explicit edited text to loopback and parses the real HTTP provider response without tools", requests == 1 && translated == "Синтетический перевод 123" && inputMatches && !body.RootElement.TryGetProperty("tools", out _));
                evidence["translation"] = new { requests, explicitText = "Synthetic edited OCR 123", translated, provider = "Loopback synthetic HTTP only", credentialsRead = false, toolsSent = false };
            }
            finally { listener.Stop(); }
        });

        await Probe("Native local video player", async () =>
        {
            if (string.IsNullOrWhiteSpace(syntheticVideo) || !LocalMiniPlayerWindow.IsLocalFile(syntheticVideo)) throw new InvalidOperationException("Pass an explicit generated silent MP4 using --capture-expansion-video.");
            string destination = Path.Combine(directory, "mini-player-synthetic.mp4");
            if (!string.Equals(Path.GetFullPath(syntheticVideo), Path.GetFullPath(destination), StringComparison.OrdinalIgnoreCase)) File.Copy(syntheticVideo, destination, true);
            if (new FileInfo(destination).Length > 32 * 1024 * 1024) throw new InvalidOperationException("Use a short generated silent MP4 under 32 MB.");
            byte[] container = await File.ReadAllBytesAsync(destination);
            // Conservative additional guard: an MP4 audio handler contains 'soun'.
            // Muting below independently prevents audio playback, even for a malformed input.
            if (container.Length < 32 || Encoding.ASCII.GetString(container, 4, 4) != "ftyp" || container.AsSpan().IndexOf("soun"u8) >= 0) throw new InvalidOperationException("Diagnostic player requires a silent synthetic MP4.");
            RecordingBookmarks.Save(destination,[new RecordingBookmark(200,"Synthetic bookmark")]);
            var window = new LocalMiniPlayerWindow(destination); var video = Diagnostics.Descendants((DependencyObject)window.Content).OfType<MediaElement>().Single();
            video.IsMuted = true; video.Volume = 0;
            var opened = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            video.MediaOpened += (_, _) =>
            {
                // OpenSource applies the player's mute preference while opening. Keep
                // the generated fixture muted after the production handler runs, too.
                video.IsMuted = true;
                video.Volume = 0;
                opened.TrySetResult();
            };
            video.MediaFailed += (_, e) => opened.TrySetException(e.ErrorException ?? new IOException("Windows media failed."));
            try
            {
                window.Show(); await opened.Task.WaitAsync(TimeSpan.FromSeconds(12));
                window.UpdateLayout();
                check("Actual mini player opens the explicitly supplied silent local MP4 in its native window", video.NaturalVideoWidth > 0 && video.NaturalVideoHeight > 0 && video.NaturalDuration.HasTimeSpan && new WindowInteropHelper(window).Handle != IntPtr.Zero && video.IsMuted);
                var playButton=FindButton(window,"Play");
                var pauseButton=FindButton(window,"Pause");
                check("Video starts with a borderless, resizable window and a collapsed toolbar",window.WindowStyle==WindowStyle.None&&window.ResizeMode==ResizeMode.CanResize&&!playButton.IsVisible&&!pauseButton.IsVisible&&FindButton(window,"Show media tools").IsVisible);
                var mediaLayout = (DockPanel)window.Content;
                var tools = MediaDescendants(mediaLayout).OfType<ScrollViewer>().Single(view => UI.Identity(view) == "LocalMediaToolsViewport");
                var stage = (FrameworkElement)mediaLayout.Children[1];
                double closedStageHeight = stage.ActualHeight;
                var hwnd = new WindowInteropHelper(window).Handle;
                Native.GetWindowRect(hwnd, out var beforeTools);
                Click(FindButton(window,"Show media tools"));
                window.UpdateLayout();
                check("Video disclosure reveals the moving timeline and the single Pause control during autoplay",pauseButton.IsVisible&&!playButton.IsVisible&&FindButton(window,"Hide media tools").IsVisible);
                check("Expanded video tools stay below the stage and never use more than half of its height", tools.ActualHeight > 0 && stage.ActualHeight >= 2 * tools.ActualHeight - 2);
                var workArea = System.Windows.Forms.Screen.FromHandle(hwnd).WorkingArea;
                if (workArea.Height >= beforeTools.Bottom - beforeTools.Top + Math.Ceiling(tools.ActualHeight * VisualTreeHelper.GetDpi(window).DpiScaleY))
                    check("Opening video tools keeps the original stage height when the monitor has room", stage.ActualHeight >= closedStageHeight - 2);
                Click(FindButton(window,"Hide media tools"));
                window.UpdateLayout();
                Native.GetWindowRect(hwnd, out var afterTools);
                check("Closing video tools restores the original window size", beforeTools.Bottom - beforeTools.Top == afterTools.Bottom - afterTools.Top && beforeTools.Right - beforeTools.Left == afterTools.Right - afterTools.Left);
                Click(FindButton(window,"Show media tools"));
                Native.GetWindowRect(hwnd, out var requested);
                if (requested.Bottom - requested.Top > afterTools.Bottom - afterTools.Top)
                {
                    requested.Bottom -= 24;
                    SendSizingMessage(hwnd, LocalMediaDisclosure.WmSizing, new IntPtr((int)LocalMiniPlayerWindow.SizingEdge.Bottom), ref requested);
                    Native.SetWindowPos(hwnd, IntPtr.Zero, requested.Left, requested.Top, requested.Right - requested.Left, requested.Bottom - requested.Top, 0x0014);
                    SendSizeMoveEnded(hwnd, LocalMediaDisclosure.WmExitSizeMove, IntPtr.Zero, IntPtr.Zero);
                    Native.GetWindowRect(hwnd, out var manuallySized);
                    Click(FindButton(window,"Hide media tools"));
                    Native.GetWindowRect(hwnd, out var afterManualResize);
                    check("Closing video tools keeps the size explicitly set during a native resize", manuallySized.Bottom - manuallySized.Top == afterManualResize.Bottom - afterManualResize.Top);
                    Native.SetWindowPos(hwnd, IntPtr.Zero, beforeTools.Left, beforeTools.Top, beforeTools.Right - beforeTools.Left, beforeTools.Bottom - beforeTools.Top, 0x0014);
                    Click(FindButton(window,"Show media tools"));
                }
                await Task.Delay(400); double playing = video.Position.TotalMilliseconds;
                Click(FindButton(window, "Pause")); await Task.Delay(100); double paused = video.Position.TotalMilliseconds; await Task.Delay(300); double afterPause = video.Position.TotalMilliseconds;
                check("Mini player Play advances decoded video and Pause stops its position", playing > 50 && Math.Abs(afterPause - paused) < 100&&playButton.IsVisible&&!pauseButton.IsVisible);
                Click(FindButton(window, "Play")); await Task.Delay(350); double resumed = video.Position.TotalMilliseconds;
                check("Mini player resumes the actual video after its Pause action", resumed > paused + 100);
                Click(FindButton(window,"Pause"));await Task.Delay(100);
                var bookmarks=Diagnostics.Descendants(window).OfType<ComboBox>().Single(c=>UI.Identity(c)=="Recording bookmarks");bookmarks.SelectedIndex=0;await Task.Delay(160);
                check("Mini player jumps to a saved recording bookmark",Math.Abs(video.Position.TotalMilliseconds-200)<180);
                var position=Diagnostics.Descendants(window).OfType<Slider>().Single(c=>UI.Identity(c)=="Playback position");
                position.Value=.4;await Task.Delay(110);Click(FindButton(window,"Set A"));
                position.Value=1.2;await Task.Delay(110);Click(FindButton(window,"Set B"));
                Click(FindButton(window,"Play"));
                bool repeated=false;double before=video.Position.TotalSeconds;
                for(int i=0;i<40&&!repeated;i++)
                {
                    await Task.Delay(80);double current=video.Position.TotalSeconds;
                    repeated=before>.95&&current<.85&&before-current>.2;before=current;
                }
                check("Mini player actually repeats A–B while decoding the silent video",repeated);
                Click(FindButton(window,"Clear A–B"));
                bool continued=false;
                for(int i=0;i<30&&!continued;i++){await Task.Delay(75);continued=video.Position.TotalSeconds>1.45;}
                check("Clearing A–B releases the repeat without restarting playback",continued);
                check("Mini player exposes a separate auto-hide option",Diagnostics.Descendants(window).OfType<CheckBox>().Any(c=>c.Content?.ToString()==Localization.Text("Auto-hide video controls")));
                var fillVideo = Diagnostics.Descendants(window).Concat(Diagnostics.LogicalDescendants(window)).Distinct()
                    .OfType<CheckBox>().Single(control => UI.Identity(control) == "Fill video area");
                fillVideo.IsChecked = true;
                check("Video fill uses proportional cropping", video.Stretch == Stretch.UniformToFill);
                fillVideo.IsChecked = false;
                check("Turning off video fill restores the full frame", video.Stretch == Stretch.Uniform);
                var originalStyle=window.WindowStyle;var originalSize=window.WindowState;
                Click(FindButton(window,"Fullscreen"));
                check("Video fullscreen removes window chrome and maximizes the player",window.WindowStyle==WindowStyle.None&&window.WindowState==WindowState.Maximized);
                Click(FindButton(window,"Exit fullscreen"));
                check("Exiting video fullscreen restores windowed mode",window.WindowStyle==originalStyle&&window.WindowState==originalSize);
                Click(FindButton(window,"Pause"));
                Click(FindButton(window,"Forward 5 seconds"));
                await Task.Delay(110);
                check("Forward seek clamps to the end of a short video",Math.Abs(video.Position.TotalMilliseconds-video.NaturalDuration.TimeSpan.TotalMilliseconds)<200);
                Click(FindButton(window,"Back 5 seconds"));
                await Task.Delay(110);
                check("Backward seek clamps to the start of a short video",video.Position.TotalMilliseconds<150);
                Click(FindButton(window,"Stop"));
                check("Stop resets the video timeline immediately",position.Value==0);
                StartVisualDiagnostics.Save(window, Path.Combine(directory, "mini-player-window.png"));
                int width = video.NaturalVideoWidth, height = video.NaturalVideoHeight;
                Click(FindButton(window, "Close player")); await Task.Delay(200);
                bool unlocked = false; var wait = Stopwatch.StartNew();
                while (!unlocked && wait.Elapsed < TimeSpan.FromSeconds(4))
                {
                    try { using var handle = new FileStream(destination, FileMode.Open, FileAccess.ReadWrite, FileShare.None); unlocked = true; }
                    catch (IOException) { await Task.Delay(80); }
                }
                check("Mini player Close action releases its media source window and local file", !window.IsVisible && window.Content == null && video.Source == null && unlocked);
                evidence["mini-player"] = new { file = destination, width, height, playingMs = playing, pausedMs = paused, afterPauseMs = afterPause, resumedMs = resumed, repeated, continued, fileUnlocked = unlocked, audioHandlerAbsent = true, muted = video.IsMuted };
            }
            finally { window.Close(); }
        });
        await Probe("Native photo viewer", async () =>
        {
            string folder=Path.Combine(directory,"photo-viewer-fixture");
            Directory.CreateDirectory(folder);
            string first=Path.Combine(folder,"01.png"), second=Path.Combine(folder,"02.png"), damaged=Path.Combine(folder,"03.png");
            void SaveImage(string path,int width,int height)
            {
                var drawing=new DrawingVisual();
                using(var dc=drawing.RenderOpen())
                {
                    dc.DrawRectangle(new LinearGradientBrush(Colors.DimGray,Colors.Beige,55),null,new Rect(0,0,width,height));
                    dc.DrawEllipse(Brushes.DarkSeaGreen,null,new Point(width*.63,height*.48),height*.22,height*.22);
                }
                var bitmap=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);bitmap.Render(drawing);
                var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));
                using var stream=File.Create(path);encoder.Save(stream);
            }
            SaveImage(first,1200,760);SaveImage(second,760,1200);File.WriteAllText(damaged,"Generated invalid image");
            byte[] source=File.ReadAllBytes(first);
            var window=new LocalPhotoViewerWindow(first){ShowActivated=false};
            async Task<bool> Until(Func<bool> condition)
            {
                for(int attempt=0;attempt<80&&!condition();attempt++)await Task.Delay(40);
                return condition();
            }
            try
            {
                window.Show();
                check("Photo viewer opens a local image in fit mode without pinning itself",await Until(()=>window.HasImage)&&window.CurrentPath==first&&window.ZoomScale<1&&!window.Topmost);
                StartVisualDiagnostics.Save(window,Path.Combine(directory,"photo-viewer-window.png"));
                var rotateButton=FindButton(window,"Rotate image");
                Button editor=MediaDescendants(window).OfType<Button>().First(button=>button.IsVisible&&UI.Identity(button)=="Open in MayBi editor");
                check("Photo starts with a borderless, resizable window and hidden photo tools",window.WindowStyle==WindowStyle.None&&window.ResizeMode==ResizeMode.CanResize&&!rotateButton.IsVisible);
                Click(editor);
                Click(FindButton(window,"100%"));
                bool actualSize=window.ZoomScale==1;
                Click(rotateButton);
                Click(editor);
                check("Photo viewer can switch to 100% and rotate without changing the file",actualSize&&window.RotationDegrees==90&&File.ReadAllBytes(first).SequenceEqual(source));
                check("Collapsing the photo controls keeps the rotation and bitmap",!rotateButton.IsVisible&&window.RotationDegrees==90&&window.HasImage);
                Click(editor);
                Click(FindButton(window,"Next image"));
                check("Photo viewer navigates to the next image in the same folder and resets rotation",await Until(()=>window.HasImage&&window.CurrentPath==second)&&window.RotationDegrees==0);
                Click(FindButton(window,"Next image"));
                check("Photo viewer shows a recoverable error on an invalid image",await Until(()=>Diagnostics.Descendants(window).OfType<TextBlock>().Any(
                    text=>text.Text==Localization.Text("Image unavailable. The file may be missing, damaged, or unsupported.")))&&!window.HasImage);
                Click(FindButton(window,"Previous image"));
                check("Photo navigation recovers after an invalid file",await Until(()=>window.HasImage&&window.CurrentPath==second));
                using var unlocked=new FileStream(second,FileMode.Open,FileAccess.ReadWrite,FileShare.None);
                check("Decoded photos release the source file while the viewer stays open",unlocked.CanWrite&&window.HasImage);
            }
            finally { window.Close(); }
            check("Closing the photo viewer releases the visual image source",!window.HasImage&&window.Content==null);
        });
        await Probe("Native audio playback",async()=>
        {
            const int rate=16000;
            var silence=new byte[rate*2*2];
            string path=Path.Combine(directory,"mini-player-synthetic-silence.wav");
            using(var writer=new BinaryWriter(File.Create(path)))
            {
                writer.Write("RIFF"u8);writer.Write(36+silence.Length);writer.Write("WAVEfmt "u8);writer.Write(16);
                writer.Write((short)1);writer.Write((short)1);writer.Write(rate);writer.Write(rate*2);writer.Write((short)2);writer.Write((short)16);
                writer.Write("data"u8);writer.Write(silence.Length);writer.Write(silence);
            }
            var window=new LocalMiniPlayerWindow(path,new Settings{LocalMediaStartExpanded=true,LocalMediaAutoPlay=false,LocalMediaKeepOnTop=true});
            var media=Diagnostics.Descendants((DependencyObject)window.Content).OfType<MediaElement>().Single();
            media.IsMuted=true;
            var opened=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            media.MediaOpened+=(_,_)=>opened.TrySetResult();media.MediaFailed+=(_,e)=>opened.TrySetException(e.ErrorException??new IOException());
            try
            {
                window.Show();await opened.Task.WaitAsync(TimeSpan.FromSeconds(10));await Task.Delay(250);
                check("Local audio uses a borderless, resizable window and honors initial tools, pin and autoplay",window.WindowStyle==WindowStyle.None&&window.ResizeMode==ResizeMode.CanResize&&FindButton(window,"Play").IsVisible&&window.Topmost&&media.Position.TotalMilliseconds<90);
                Click(FindButton(window,"Play"));await Task.Delay(100);
                Click(FindButton(window,"Hide media tools"));await Task.Delay(300);
                check("The same native player decodes a generated silent WAV and shows its audio view",
                    media.NaturalVideoWidth==0&&media.NaturalDuration.HasTimeSpan&&media.Position.TotalMilliseconds>80
                    &&Diagnostics.Descendants(window).OfType<TextBlock>().Any(text=>text.IsVisible&&text.Text==Localization.Text("Audio playback")));
                StartVisualDiagnostics.Save(window,Path.Combine(directory,"mini-player-audio-window.png"));
            }
            finally{window.Close();}
        });
        File.WriteAllText(Path.Combine(directory, "capture-expansion-scope.txt"), "Operations use generated bitmap and workspace geometry, one explicitly supplied silent local MP4 and loopback-only synthetic translation. Snapshot region and provider diagnostic guards remain enabled. No microphone, private screen, real credentials, external provider or phone Wi-Fi was accessed. Clipboard action is not invoked.");
    }
    private sealed class NeverCalledTransport : IAssistantTransport
    {
        internal int Calls;
        public Task<AssistantReply> Complete(AssistantProvider provider, string? apiKey, IReadOnlyList<AssistantMessage> messages, IReadOnlyList<AssistantTool> tools, CancellationToken cancellationToken)
        { Calls++; throw new InvalidOperationException("Unexpected transport request."); }
    }
}
