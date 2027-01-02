using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Core;
using Drawing = System.Drawing;
using Forms = System.Windows.Forms;

namespace MayBi;

// The quick setup: one clear page over the whole main screen, drawn by the graphics card. Under it is the live desk; only the question,
// its drops and Spark are on the page, and the mouse goes through everywhere else. The page is part of MayBi (Assets/FirstRun),
// reaches neither the internet nor the disk, and only tells what was pressed through Message.
internal sealed class SetupScene
{
    private const string Origin = "https://setup.maybi.invalid/";
    private const int ClickThrough = 0x20;
    private readonly Forms.Screen screen;
    private readonly Host window;
    private readonly Dispatcher dispatcher = Dispatcher.CurrentDispatcher;
    private readonly Dictionary<string, byte[]> pictures = new(StringComparer.Ordinal);
    private readonly Queue<string> shots = new();
    private readonly bool measure;
    private CoreWebView2Controller? controller;
    private string host = "";
    private int shotNumber;
    private bool shown;
    private volatile bool closed, dim, drag, feeding;
    // What of the page takes the mouse, in pixels of the screen.
    private volatile Drawing.RectangleF[] solid = [];

    // The name of the message and the whole message.
    internal event Action<string, JsonElement>? Message;
    // The page cannot be shown or has stopped; the window is to be closed.
    internal event Action<string>? Failed;
    internal event Action? Closed;
    // May Ai is in use already, so the page does not start with it switched off.
    internal bool May { get; init; }
    internal string Graphics { get; private set; } = "";
    internal Drawing.Rectangle Bounds => screen.Bounds;
    internal string Screen => $"{screen.Bounds.Width}x{screen.Bounds.Height}, {Native.RefreshRate(screen)} Hz, {Native.Scale(screen):0.##}x";
    // The programs of the Windows taskbar, for the dock; open ones that are not pinned stay out.
    internal IReadOnlyList<Shortcut> Pins { get; private set; } = [];
    internal CoreWebView2 Core => controller!.CoreWebView2;

    internal SetupScene(Forms.Screen screen, bool measure = false)
    {
        this.screen = screen; this.measure = measure; window = new(this);
    }

    // A window without a picture of its own: where the page is clear, the desk shows.
    private sealed class Host(SetupScene scene) : Forms.NativeWindow
    {
        internal void Create(Drawing.Rectangle at) => CreateHandle(new Forms.CreateParams
        {
            // Popup; above all, not in the list of windows, layered so that the mouse can go through, no bitmap behind the page.
            Caption = "MayBi", X = at.X, Y = at.Y, Width = at.Width, Height = at.Height, Style = unchecked((int)0x82000000), ExStyle = 0x200000 | 0x80000 | 0x80 | ClickThrough | 0x8
        });

        protected override void WndProc(ref Forms.Message message)
        {
            switch (message.Msg)
            {
                case 0x10: scene.Close(); return;
                case 0x14: message.Result = 1; return;
                case 0x07: scene.Focus(); break;
            }
            base.WndProc(ref message);
        }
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
            window.Create(bounds); SetLayeredWindowAttributes(window.Handle, 0, 255, 2);
            Native.SetWindowPos(window.Handle, new IntPtr(-1), bounds.Left, bounds.Top, bounds.Width, bounds.Height, 0x10 | 0x40);
            await Prepare();
            if (await desk is {} picture) pictures["desk.bmp"] = picture;
            var (text, best) = await pc;
            host = "window.MB_HOST=" + JsonSerializer.Serialize(new
            {
                live = true, apps = await apps, wall = pictures.ContainsKey("desk.bmp") ? "desk.bmp" : null, we = await engine, perf = measure, ai = May ? "chat" : null, pc = new { text, best }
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
            string name = "app" + apps.Count + ".png"; pictures[name] = await Task.Run(() => SetupPc.Png(icon));
            apps.Add(new { name = entry.Shortcut.Name, icon = name, pin = entry.Pinned, run = entry.Windows.Length > 0 });
        }
        return apps.ToArray();
    }

    private async Task Prepare()
    {
        string folder = Path.Combine(Path.GetTempPath(), "MayBi setup"), profile;
        try { if (Directory.Exists(folder)) Directory.Delete(folder, true); } catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
        profile = Path.Combine(folder, Guid.NewGuid().ToString("N")); Directory.CreateDirectory(profile);
        // Everything the page needs comes from MayBi itself, so no name on the network resolves.
        var options = new CoreWebView2EnvironmentOptions("--disable-background-networking --disable-component-update --no-pings --host-resolver-rules=\"MAP * ~NOTFOUND\" " +
            // The glass may look at the screen while a window lies under it (Feed): this screen, without a question and without a frame around it.
            "--use-fake-ui-for-media-stream --disable-features=AllowWgcScreenCapturer,AllowWgcWindowCapturer,AllowWgcZeroHz")
            { AllowSingleSignOnUsingOSPrimaryAccount = false };
        var environment = await CoreWebView2Environment.CreateAsync(null, profile, options);
        environment.BrowserProcessExited += (_, _) => Forget(profile);
        var privately = environment.CreateCoreWebView2ControllerOptions(); privately.IsInPrivateModeEnabled = true;
        controller = await environment.CreateCoreWebView2ControllerAsync(window.Handle, privately);
        if (closed) { controller.Close(); throw new InvalidOperationException("Closed."); }
        controller.DefaultBackgroundColor = Drawing.Color.Transparent; controller.AllowExternalDrop = false;
        controller.Bounds = new(0, 0, screen.Bounds.Width, screen.Bounds.Height); controller.IsVisible = true;
        // The page has the keyboard, so Windows never sees these keys itself.
        controller.AcceleratorKeyPressed += (_, e) => { if (e.VirtualKey == 0x73 && e.KeyEventKind == CoreWebView2KeyEventKind.SystemKeyDown) { e.Handled = true; dispatcher.BeginInvoke(Close); } };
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
        if (name == "solid")
        {
            var at = screen.Bounds;
            solid = message.GetProperty("at").EnumerateArray().Select(box => box.EnumerateArray().Select(value => value.GetSingle()).ToArray())
                .Select(box => new Drawing.RectangleF(at.Left + box[0] * at.Width, at.Top + box[1] * at.Height, box[2] * at.Width, box[3] * at.Height)).ToArray();
            return;
        }
        if (name == "fed") { feeding = false; SetWindowDisplayAffinity(window.Handle, 0); return; }
        if (name == "dim") { dim = message.GetProperty("to").GetDouble() > 0; return; }
        if (name == "ready")
        {
            if (message.TryGetProperty("gpu", out var gpu)) Graphics = gpu.ToString();
            Appear();
        }
        Message?.Invoke(name, message);
    }

    private void Appear()
    {
        if (shown || closed) return;
        shown = true;
        new Thread(Watch) { IsBackground = true, Name = "MayBi setup mouse" }.Start();
        Activate();
    }

    internal void Activate() { if (!closed && shown) { SetForegroundWindow(window.Handle); Focus(); } }
    private void Focus() { if (!closed && controller != null && shown) try { controller.MoveFocus(CoreWebView2MoveFocusReason.Programmatic); } catch (Exception error) when (error is COMException or ArgumentException or InvalidOperationException) { } }

    // The wings of the finder reach under the island, and the question stands in its place, so it lies over them.
    private static void OverFinder(IntPtr handle)
    {
        for (IntPtr next = GetWindow(handle, 3); next != IntPtr.Zero; next = GetWindow(next, 3))
        {
            GetWindowThreadProcessId(next, out uint process);
            if (process != Environment.ProcessId || !IsWindowVisible(next)) continue;
            // The ordinary way to read a title waits for the interface thread.
            var title = new char[32]; int length = GetWindowText(next, title, title.Length);
            if (new string(title, 0, length) is not ("MayFinder traffic" or "MayFinder controls")) continue;
            Native.SetWindowPos(handle, new IntPtr(-1), 0, 0, 0, 0, 0x1 | 0x2 | 0x10 | 0x4000); return;
        }
    }

    // Only the drops and what belongs to them take the mouse. Everywhere else it goes to the real windows under the page.
    private void Watch()
    {
        using var shade = new SetupShade(screen.Bounds);
        bool through = true; Native.Point last = default; int beat = 0, clear = 0;
        IntPtr handle = window.Handle;
        while (!closed)
        {
            Thread.Sleep(8); shade.Step(dim);
            if (++beat % 12 == 0) OverFinder(handle);
            if (beat % 50 == 25 && !blind)
            {
                if (Covered()) { clear = 0; if (!feeding) { feeding = true; SetWindowDisplayAffinity(handle, 0x11); dispatcher.BeginInvoke(() => Feed(true)); } }
                else if (feeding && ++clear > 6) { clear = 0; dispatcher.BeginInvoke(() => Feed(false)); }
            }
            if (!Native.GetCursorPos(out var at)) continue;
            // A press keeps going where it began.
            bool held = GetAsyncKeyState(1) < 0 || GetAsyncKeyState(2) < 0, over = Array.Exists(solid, box => box.Contains(at.X, at.Y));
            if (!held && over == through)
            {
                through = !over;
                int style = Native.GetWindowLong(handle, -20);
                Native.SetWindowLong(handle, -20, through ? style | ClickThrough : style & ~ClickThrough);
            }
            bool end = drag && GetAsyncKeyState(1) >= 0; if (end) drag = false;
            if (!end && (!drag && beat % 3 != 0 || at.X == last.X && at.Y == last.Y)) continue;
            last = at; bool outside = through;
            dispatcher.BeginInvoke(DispatcherPriority.Input, () => Send(new
            {
                type = "mouse", x = (at.X - screen.Bounds.Left) / (double)screen.Bounds.Width, y = (at.Y - screen.Bounds.Top) / (double)screen.Bounds.Height, outside, end
            }));
        }
    }

    // A real panel is being dragged: until the button is up the page hears of every movement.
    internal void Drag(string kind) { drag = true; Send(new { type = "drag", kind }); }

    internal void Send(object message)
    {
        if (closed || controller == null) return;
        try { Core.PostWebMessageAsJson(JsonSerializer.Serialize(message)); }
        catch (Exception error) when (error is COMException or InvalidOperationException) { /* The page has stopped; ProcessFailed tells about it. */ }
    }

    // A picture of a part of the screen without the page itself. It lives in memory until a few later ones have come.
    internal byte[]? Shot(Drawing.Rectangle part)
    {
        part.Intersect(screen.Bounds);
        if (closed || part.Width < 2 || part.Height < 2) return null;
        try
        {
            using var picture = new Drawing.Bitmap(part.Width, part.Height, Drawing.Imaging.PixelFormat.Format24bppRgb);
            using (var graphics = Drawing.Graphics.FromImage(picture)) graphics.CopyFromScreen(part.Location, Drawing.Point.Empty, part.Size);
            return SetupPc.Save(picture);
        }
        catch (Exception error) when (error is System.ComponentModel.Win32Exception or ExternalException or ArgumentException) { return null; }
    }

    // While it lasts, pictures of the screen do not contain the page.
    internal void Unseen(bool value)
    {
        if (closed) return;
        if (feeding) return;
        SetWindowDisplayAffinity(window.Handle, value ? 0x11u : 0u);
        if (value) { DwmFlush(); DwmFlush(); }
    }

    // While an open window lies under the drops, their glass bends what is really there. The page takes that from the screen by itself, with the page
    // left out; the pictures stay on the graphics card of this PC.
    private async void Feed(bool value)
    {
        if (closed || controller == null) return;
        if (!value) { Send(new { type = "feed", on = false }); return; }
        var all = Forms.SystemInformation.VirtualScreen; var at = screen.Bounds;
        string part = JsonSerializer.Serialize(new[] { (at.X - all.X) / (double)all.Width, (at.Y - all.Y) / (double)all.Height, at.Width / (double)all.Width, at.Height / (double)all.Height });
        try
        {
            string answer = await Core.CallDevToolsProtocolMethodAsync("Runtime.evaluate", JsonSerializer.Serialize(new { expression = $"QS.watchScreen({part})", userGesture = true, awaitPromise = true, returnByValue = true }));
            string told = JsonDocument.Parse(answer).RootElement.GetProperty("result").TryGetProperty("value", out var result) ? result.ToString() : "";
            if (told != "calm") Message?.Invoke("note", JsonSerializer.SerializeToElement(new { text = "Screen in the glass: " + told }));
            if (told.Contains('x') || told == "on") return;
            // Without movement the still of the desk is enough; anything else means that this PC does not allow it.
            blind = told != "calm";
        }
        catch (Exception error) when (error is COMException or InvalidOperationException or JsonException or KeyNotFoundException) { blind = true; }
        feeding = false; if (!closed) SetWindowDisplayAffinity(window.Handle, 0);
    }
    private volatile bool blind;

    // Is there an open window of a program under what the page draws?
    private bool Covered() => solid is { Length: > 0 } parts && SetupWindows.Open(screen.Bounds).Exists(window => Array.Exists(parts, part => { part.Inflate(30, 30); return part.IntersectsWith(window.At); }));

    internal string Name(string kind) => "shot" + ++shotNumber + kind;
    internal void Keep(string name, byte[] picture)
    {
        pictures[name] = picture; shots.Enqueue(name);
        while (shots.Count > 90) pictures.Remove(shots.Dequeue());
    }

    // For the time of a window of Windows, such as the choice of a file.
    internal void Show(bool value) { if (!closed) ShowWindow(window.Handle, value ? 8 : 0); }

    internal void Close()
    {
        if (closed) return;
        closed = true; solid = [];
        try { controller?.Close(); } catch (Exception error) when (error is COMException or InvalidOperationException) { }
        if (window.Handle != IntPtr.Zero) window.DestroyHandle();
        pictures.Clear(); Closed?.Invoke();
    }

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

    [DllImport("user32.dll")] private static extern bool SetLayeredWindowAttributes(IntPtr window, uint key, byte alpha, uint flags);
    [DllImport("user32.dll")] private static extern bool SetWindowDisplayAffinity(IntPtr window, uint affinity);
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr window);
    [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr window, int command);
    [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr window, uint relation);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "InternalGetWindowText")] private static extern int GetWindowText(IntPtr window, [Out] char[] text, int length);
    [DllImport("dwmapi.dll")] private static extern int DwmFlush();
}
