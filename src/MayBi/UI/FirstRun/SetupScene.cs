using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using Forms = System.Windows.Forms;

namespace MayBi;

// The quick setup: one page over the whole main screen, drawn by the graphics card. The page is part of MayBi
// (Assets/FirstRun), reaches neither the internet nor the disk, and only tells what was pressed through Message.
internal sealed class SetupScene : Window
{
    private const string Origin = "https://setup.maybi.invalid/";
    private readonly Forms.Screen screen;
    private readonly WebView2 view = new() { DefaultBackgroundColor = System.Drawing.Color.Black, AllowExternalDrop = false };
    private readonly Dictionary<string, byte[]> pictures = new(StringComparer.Ordinal);
    private readonly bool measure;
    private string host = "", profile = "";
    private bool shown, closed;

    // The name of the message and the whole message.
    internal event Action<string, JsonElement>? Message;
    // The page cannot be shown or has stopped; the window is to be closed.
    internal event Action<string>? Failed;
    // May Ai is in use already, so the page does not start with it switched off.
    internal bool May { get; init; }
    internal string Graphics { get; private set; } = "";
    internal string Screen => $"{screen.Bounds.Width}x{screen.Bounds.Height}, {Native.RefreshRate(screen)} Hz, {VisualTreeHelper.GetDpi(this).PixelsPerInchX / 96:0.##}x";
    // The programs of the Windows taskbar, for the dock; open ones that are not pinned stay out.
    internal IReadOnlyList<Shortcut> Pins { get; private set; } = [];
    internal CoreWebView2 Core => view.CoreWebView2;

    internal SetupScene(Forms.Screen screen, bool measure = false)
    {
        this.screen = screen; this.measure = measure;
        Title = "MayBi"; WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; Topmost = true; ShowActivated = false;
        Background = Brushes.Black; WindowStartupLocation = WindowStartupLocation.Manual;
        // On the right screen from the start: the size in pixels follows once the window exists.
        Left = screen.Bounds.Left; Top = screen.Bounds.Top; Width = Height = 400;
        Content = view;
        view.PreviewKeyDown += (_, e) =>
        {
            // The page has the keyboard, so Windows never sees these keys itself.
            if (e.Key == Key.System && e.SystemKey == Key.F4) { e.Handled = true; Close(); }
        };
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        // Unseen and letting the mouse through until the page is drawn.
        IntPtr handle = new WindowInteropHelper(this).Handle;
        Native.SetWindowLong(handle, -20, Native.GetWindowLong(handle, -20) | 0x80000 | 0x20);
        Alpha(0);
        Native.SetWindowPos(handle, new IntPtr(-1), screen.Bounds.Left, screen.Bounds.Top, screen.Bounds.Width, screen.Bounds.Height, 0x10);
    }

    internal async Task Start()
    {
        try
        {
            var bounds = screen.Bounds;
            var desk = Task.Run(() => SetupPc.Desk(bounds) ?? SetupPc.Wallpaper(bounds));
            var apps = ReadApps();
            var engine = Task.Run(SetupPc.WallpaperEngine);
            var pc = SetupPc.Read();
            Show();
            await Prepare();
            if (await desk is {} picture) pictures["desk.bmp"] = picture;
            var (text, best) = await pc;
            host = "window.MB_HOST=" + JsonSerializer.Serialize(new
            {
                apps = await apps, wall = pictures.ContainsKey("desk.bmp") ? "desk.bmp" : null, we = await engine, perf = measure, ai = May ? "chat" : null, pc = new { text, best }
            });
            if (!closed) Core.Navigate(Origin + "index.html");
        }
        catch (Exception error) when (!closed) { Fail(error.Message); }
        catch (Exception) { /* Closed while it was being prepared. */ }
    }

    private async Task<object[]> ReadApps()
    {
        var entries = await ShellWorker.Run(SetupPc.Apps);
        Pins = entries.Where(entry => entry.Pinned).Select(entry => entry.Shortcut).ToArray();
        var apps = new List<object>();
        foreach (var entry in entries)
        {
            string? running = entry.Windows.FirstOrDefault()?.Path;
            if (await MayDockLibraryIcons.GetAsync(entry.Shortcut, 128, running) is not {} icon) continue;
            string name = "app" + apps.Count + ".png"; pictures[name] = SetupPc.Png(icon);
            apps.Add(new { name = entry.Shortcut.Name, icon = name, run = entry.Windows.Length > 0 });
        }
        return apps.ToArray();
    }

    private async Task Prepare()
    {
        string folder = Path.Combine(Path.GetTempPath(), "MayBi setup");
        try { if (Directory.Exists(folder)) Directory.Delete(folder, true); } catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
        profile = Path.Combine(folder, Guid.NewGuid().ToString("N")); Directory.CreateDirectory(profile);
        // Everything the page needs comes from MayBi itself, so no name on the network resolves.
        var options = new CoreWebView2EnvironmentOptions("--disable-background-networking --disable-component-update --no-pings --host-resolver-rules=\"MAP * ~NOTFOUND\"")
            { AllowSingleSignOnUsingOSPrimaryAccount = false };
        var environment = await CoreWebView2Environment.CreateAsync(null, profile, options);
        environment.BrowserProcessExited += (_, _) => Forget(profile);
        var controller = environment.CreateCoreWebView2ControllerOptions(); controller.IsInPrivateModeEnabled = true;
        await view.EnsureCoreWebView2Async(environment, controller);
        var settings = Core.Settings;
        settings.AreDefaultScriptDialogsEnabled = settings.AreHostObjectsAllowed = settings.AreDevToolsEnabled = settings.AreDefaultContextMenusEnabled =
            settings.AreBrowserAcceleratorKeysEnabled = settings.IsZoomControlEnabled = settings.IsPinchZoomEnabled = settings.IsSwipeNavigationEnabled =
            settings.IsStatusBarEnabled = settings.IsBuiltInErrorPageEnabled = false;
        Core.AddWebResourceRequestedFilter("*", CoreWebView2WebResourceContext.All, CoreWebView2WebResourceRequestSourceKinds.All);
        Core.WebResourceRequested += (_, e) => e.Response = Answer(e.Request.Uri);
        Core.NavigationStarting += (_, e) => e.Cancel = e.Uri != Origin + "index.html";
        Core.FrameNavigationStarting += (_, e) => e.Cancel = true;
        Core.NewWindowRequested += (_, e) => e.Handled = true;
        Core.DownloadStarting += (_, e) => { e.Cancel = true; e.Handled = true; };
        Core.PermissionRequested += (_, e) => { e.State = CoreWebView2PermissionState.Deny; e.Handled = true; };
        Core.LaunchingExternalUriScheme += (_, e) => e.Cancel = true;
        Core.ProcessFailed += (_, e) =>
        {
            // The browser starts its graphics helper again by itself.
            if (e.ProcessFailedKind is CoreWebView2ProcessFailedKind.BrowserProcessExited or CoreWebView2ProcessFailedKind.RenderProcessExited
                or CoreWebView2ProcessFailedKind.RenderProcessUnresponsive) Fail(e.ProcessFailedKind.ToString());
        };
        Core.NavigationCompleted += (_, e) => { if (!e.IsSuccess) Fail(e.WebErrorStatus.ToString()); };
        Core.WebMessageReceived += (_, e) => { if (e.Source.StartsWith(Origin, StringComparison.Ordinal)) Receive(e.WebMessageAsJson); };
    }

    private void Receive(string json)
    {
        using var document = JsonDocument.Parse(json);
        if (document.RootElement.ValueKind != JsonValueKind.Object || !document.RootElement.TryGetProperty("type", out var type)) return;
        var message = document.RootElement.Clone();
        string name = type.GetString() ?? "";
        if (name == "fail") { Fail(message.TryGetProperty("error", out var error) ? error.ToString() : ""); return; }
        if (name == "ready")
        {
            if (message.TryGetProperty("gpu", out var gpu)) Graphics = gpu.ToString();
            Appear();
        }
        Message?.Invoke(name, message);
    }

    private async void Appear()
    {
        if (shown || closed) return;
        shown = true;
        IntPtr handle = new WindowInteropHelper(this).Handle;
        Native.SetWindowLong(handle, -20, Native.GetWindowLong(handle, -20) & ~0x20);
        Activate(); view.Focus();
        await Fade(0, 255, 320);
    }

    // The real panels stand in their places already; the drawn desk melts into the real one.
    internal async Task Leave()
    {
        IntPtr handle = new WindowInteropHelper(this).Handle;
        if (!closed) Native.SetWindowLong(handle, -20, Native.GetWindowLong(handle, -20) | 0x20);
        await Fade(255, 0, 420);
        if (!closed) Close();
    }

    private Task Fade(byte from, byte to, double ms)
    {
        var done = new TaskCompletionSource(); var clock = Stopwatch.StartNew();
        void Step(object? sender, EventArgs e)
        {
            double t = closed ? 1 : Math.Min(1, clock.Elapsed.TotalMilliseconds / ms), ease = t * t * (3 - 2 * t);
            if (!closed) Alpha((byte)Math.Round(from + (to - from) * ease));
            if (t < 1) return;
            CompositionTarget.Rendering -= Step; done.TrySetResult();
        }
        CompositionTarget.Rendering += Step;
        return done.Task;
    }

    private void Alpha(byte value) => SetLayeredWindowAttributes(new WindowInteropHelper(this).Handle, 0, value, 2);

    private void Fail(string reason) { if (!closed) Failed?.Invoke(reason); }

    private CoreWebView2WebResourceResponse Answer(string uri)
    {
        byte[]? body = null; string name = uri.StartsWith(Origin, StringComparison.Ordinal) ? uri[Origin.Length..] : "";
        if (name == "host.js") body = Encoding.UTF8.GetBytes(host);
        else if (!pictures.TryGetValue(name, out body) && Page(name) is {} path)
        {
            try
            {
                using var stream = Application.GetResourceStream(new Uri("pack://application:,,,/Assets/" + path))!.Stream;
                using var copy = new MemoryStream(); stream.CopyTo(copy); body = copy.ToArray();
            }
            catch (IOException) { /* Not a part of the page. */ }
        }
        if (body == null) return Core.Environment.CreateWebResourceResponse(null, 404, "Not Found", "");
        string type = Path.GetExtension(name) switch
        {
            ".html" => "text/html; charset=utf-8", ".js" => "text/javascript; charset=utf-8", ".png" => "image/png",
            ".webp" => "image/webp", ".bmp" => "image/bmp", ".ttf" => "font/ttf", _ => "application/octet-stream"
        };
        return Core.Environment.CreateWebResourceResponse(new MemoryStream(body), 200, "OK", "Content-Type: " + type + "\r\nCache-Control: no-store\r\n" +
            "Content-Security-Policy: default-src 'none'; script-src 'self' 'unsafe-inline'; style-src 'self' 'unsafe-inline'; img-src 'self' data: blob:; font-src 'self'\r\n");
    }

    // Only plain names of the page's own files and of the two typefaces.
    private static string? Page(string name)
        => name.Length is 0 or > 64 || name.Contains("..") || !name.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '/' or '-' or '_') ? null
            : name.StartsWith("font/", StringComparison.Ordinal) ? "Fonts/" + name[5..] : "FirstRun/" + name;

    private static void Forget(string folder)
    {
        try { Directory.Delete(folder, true); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { /* The next start of the setup removes what is left. */ }
    }

    protected override void OnClosed(EventArgs e) { closed = true; base.OnClosed(e); view.Dispose(); }

    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern bool SetLayeredWindowAttributes(IntPtr window, uint key, byte alpha, uint flags);
}
