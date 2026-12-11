using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace MayBi;

// Applies Windows 11 Settings Styler to the real Windows Settings app (SystemSettings.exe).
// All members run on the WPF dispatcher thread; the hook runs inside Settings on its own UI thread.
internal sealed class NativeSettingsStylerController : IDisposable
{
    private const string AppliedProperty = "MayBi.SettingsStyler.Applied.v1";
    private const string CoreWindowClass = "Windows.UI.Core.CoreWindow";
    private const string FrameWindowClass = "ApplicationFrameWindow";
    private const uint ObjectShow = 0x8002;
    private const int HookCallWindowProc = 4; // WH_CALLWNDPROC
    private const uint MessageTimeout = 0x0003; // SMTO_BLOCK | SMTO_ABORTIFHUNG
    private const uint QueryLimitedInformation = 0x1000;
    private const int ConfirmationMilliseconds = 3000;
    private const int MaximumResetAttempts = 5;
    private const long VerdictLifetimeMilliseconds = 60_000;

    private sealed class Attachment
    {
        internal nint Window, Hook;
        internal uint Thread, Process;
        internal string Theme = "";
        internal int ResetAttempts;
    }

    private readonly App app;
    private readonly DispatcherTimer timer;
    private readonly WinEventProc eventCallback;
    private readonly uint applyMessage = RegisterWindowMessage("MayBi.SettingsStyler.Apply.v1");
    private readonly uint reloadMessage = RegisterWindowMessage("MayBi.SettingsStyler.Reload.v1");
    private readonly uint resetMessage = RegisterWindowMessage("MayBi.SettingsStyler.Reset.v1");
    private readonly Dictionary<uint, bool> verdicts = new();
    private readonly HashSet<uint> reportedProcesses = new();
    private readonly string settingsImage = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.Windows), "ImmersiveControlPanel", "SystemSettings.exe");
    private Attachment? attached;
    private nint eventHook, module, callbackAddress, rejectedWindow;
    private long verdictsStamp;
    private string theme = NativeSettingsStylerThemes.DefaultTitle;
    private bool enabled, queued, reconciling, reconcileAgain, stopped;

    internal NativeSettingsStylerController(App app)
    {
        this.app = app;
        eventCallback = OnWindowEvent;
        timer = new DispatcherTimer(DispatcherPriority.Background, app.Dispatcher)
        {
            Interval = TimeSpan.FromSeconds(2)
        };
        timer.Tick += (_, _) => Schedule();
        app.SettingsChanged += OnSettingsChanged;
        OnSettingsChanged();
    }

    private void OnSettingsChanged()
    {
        bool wasEnabled = enabled;
        string previousTheme = theme;
        enabled = app.Settings.SettingsStylerEnabled;
        theme = NativeSettingsStylerThemes.Normalize(app.Settings.SettingsStylerTheme);
        // A changed choice is a new request, so a window that failed earlier is tried again.
        if (enabled && (!wasEnabled || theme != previousTheme)) rejectedWindow = 0;
        if (enabled || attached != null) Wake();
    }

    private void Wake()
    {
        if (!timer.IsEnabled) timer.Start();
        Schedule();
    }

    private void Schedule()
    {
        if (stopped || queued) return;
        if (reconciling)
        {
            reconcileAgain = true;
            return;
        }
        queued = true;
        _ = app.Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(Reconcile));
    }

    private async void Reconcile()
    {
        queued = false;
        if (stopped) return;
        reconciling = true;
        try
        {
            if (attached != null && !IsAttachmentAlive(attached)) ReleaseAttachment();
            if (rejectedWindow != 0 && !IsWindow(rejectedWindow)) rejectedWindow = 0;

            if (!enabled)
            {
                if (attached != null) await ResetAttached();
                if (attached == null)
                {
                    StopWatching();
                    timer.Stop();
                }
                return;
            }

            StartWatching();
            if (attached == null)
            {
                nint window = FindSettingsWindow();
                if (window == 0 || window == rejectedWindow) return;
                await AttachAsync(window);
            }
            if (attached != null && attached.Theme != theme)
            {
                NativeSettingsStylerRegistry.WriteTheme(theme);
                attached.Theme = theme;
                await SendAsync(attached.Window, reloadMessage);
            }
        }
        catch (Exception error)
        {
            app.Store.Log(error);
            // A failed attempt is not retried for the same window until the request changes.
            if (attached != null && GetProp(attached.Window, AppliedProperty) == 0)
            {
                rejectedWindow = attached.Window;
                ReleaseAttachment();
            }
        }
        finally
        {
            reconciling = false;
            if (reconcileAgain)
            {
                reconcileAgain = false;
                Schedule();
            }
        }
    }

    private async Task AttachAsync(nint window)
    {
        // Any failure below leaves the window rejected, so one broken window cannot cause a retry every pass.
        rejectedWindow = window;
        uint thread = GetWindowThreadProcessId(window, out uint process);
        if (thread == 0 || process == 0) return;
        if (module == 0)
        {
            string profile = app.Store.DirectoryPath;
            string path = await Task.Run(() => NativeSettingsStylerPayload.Extract(profile));
            if (stopped) return;
            module = LoadLibraryEx(path, 0, 0x00000900); // DLL directory and System32
            if (module == 0) throw new Win32Exception(Marshal.GetLastWin32Error());
            callbackAddress = GetProcAddress(module, "MayBiSettingsStylerHook");
            if (callbackAddress == 0)
            {
                FreeLibrary(module);
                module = 0;
                throw new EntryPointNotFoundException("MayBiSettingsStylerHook");
            }
        }

        string requested = theme;
        NativeSettingsStylerRegistry.WriteTheme(requested);
        nint hook = SetWindowsHookEx(HookCallWindowProc, callbackAddress, module, thread);
        if (hook == 0)
        {
            // Typically an elevated or protected Settings process; the caller logs it once.
            throw new Win32Exception(Marshal.GetLastWin32Error(), "Windows Settings did not accept the styling hook.");
        }
        attached = new Attachment { Window = window, Hook = hook, Thread = thread, Process = process, Theme = requested };

        await SendAsync(window, applyMessage);
        // The first apply initializes XAML diagnostics inside Settings and can outlive the send
        // timeout. The message is still processed later, so wait for the marker before the hook is dropped.
        for (int waited = 0; waited < ConfirmationMilliseconds && GetProp(window, AppliedProperty) == 0 && IsWindow(window); waited += 100)
        {
            await Task.Delay(100);
            if (stopped) return;
        }
        if (GetProp(window, AppliedProperty) != 0)
        {
            rejectedWindow = 0;
            return;
        }

        if (IsWindow(window)) await SendAsync(window, resetMessage);
        ReleaseAttachment();
        app.Store.Log(new InvalidOperationException("Windows Settings did not confirm applying the Settings Styler theme."));
    }

    private async Task ResetAttached()
    {
        var current = attached;
        if (current == null) return;
        if (IsWindow(current.Window) && GetProp(current.Window, AppliedProperty) != 0)
        {
            await SendAsync(current.Window, resetMessage);
            for (int waited = 0; waited < ConfirmationMilliseconds && GetProp(current.Window, AppliedProperty) != 0 && IsWindow(current.Window); waited += 100)
                await Task.Delay(100);
            if (GetProp(current.Window, AppliedProperty) != 0 && IsWindow(current.Window) && ++current.ResetAttempts < MaximumResetAttempts)
            {
                // Keep the hook so that the next pass can ask again.
                return;
            }
            if (GetProp(current.Window, AppliedProperty) != 0 && IsWindow(current.Window))
                app.Store.Log(new InvalidOperationException("Windows Settings did not confirm removing the Settings Styler theme."));
        }
        if (ReferenceEquals(attached, current)) ReleaseAttachment();
        try { NativeSettingsStylerRegistry.ClearTheme(); }
        catch (Exception error) when (error is UnauthorizedAccessException or IOException or System.Security.SecurityException)
        {
            app.Store.Log(error);
        }
    }

    private bool IsAttachmentAlive(Attachment current) =>
        IsWindow(current.Window) && GetWindowThreadProcessId(current.Window, out uint process) == current.Thread &&
        process == current.Process;

    private void ReleaseAttachment()
    {
        if (attached == null) return;
        if (attached.Hook != 0) UnhookWindowsHookEx(attached.Hook);
        attached = null;
        // A new Settings process may reuse the identifier of a process seen earlier.
        verdicts.Clear();
        reportedProcesses.Clear();
    }

    private void StartWatching()
    {
        if (eventHook != 0) return;
        // Out-of-context callbacks arrive on this thread. The callback does only a class-name test.
        eventHook = SetWinEventHook(ObjectShow, ObjectShow, 0, eventCallback, 0, 0, 0);
        if (eventHook == 0) app.Store.Log(new Win32Exception(Marshal.GetLastWin32Error(), "The Settings window listener could not start."));
    }

    private void StopWatching()
    {
        if (eventHook != 0) UnhookWinEvent(eventHook);
        eventHook = 0;
    }

    private void OnWindowEvent(nint hook, uint eventType, nint window, int objectId, int childId, uint thread, uint time)
    {
        if (stopped || eventType != ObjectShow || objectId != 0 || childId != 0 || attached != null) return;
        string name = ClassName(window);
        if (name == CoreWindowClass || name == FrameWindowClass) Schedule();
    }

    private nint FindSettingsWindow()
    {
        long now = Environment.TickCount64;
        if (now - verdictsStamp > VerdictLifetimeMilliseconds)
        {
            verdicts.Clear();
            verdictsStamp = now;
        }
        nint found = 0;
        EnumWindows((window, _) =>
        {
            string name = ClassName(window);
            if (name == CoreWindowClass)
            {
                if (IsSettingsWindow(window)) found = window;
            }
            else if (name == FrameWindowClass)
            {
                nint child = 0;
                while (found == 0 && (child = FindWindowEx(window, child, CoreWindowClass, null)) != 0)
                    if (IsSettingsWindow(child)) found = child;
            }
            return found == 0;
        }, 0);
        return found;
    }

    private bool IsSettingsWindow(nint window)
    {
        if (GetWindowThreadProcessId(window, out uint process) == 0 || process == 0) return false;
        if (verdicts.TryGetValue(process, out bool known)) return known;
        bool result = false;
        nint handle = OpenProcess(QueryLimitedInformation, false, process);
        if (handle != 0)
        {
            try
            {
                var image = new StringBuilder(1024);
                uint length = (uint)image.Capacity;
                if (QueryFullProcessImageName(handle, 0, image, ref length))
                    result = string.Equals(image.ToString(), settingsImage, StringComparison.OrdinalIgnoreCase);
                else if (reportedProcesses.Add(process))
                    app.Store.Log(new Win32Exception(Marshal.GetLastWin32Error(), "A window process image could not be read."));
            }
            finally { CloseHandle(handle); }
        }
        else if (reportedProcesses.Add(process))
            app.Store.Log(new Win32Exception(Marshal.GetLastWin32Error(), "A window process could not be opened."));
        verdicts[process] = result;
        return result;
    }

    private static string ClassName(nint window)
    {
        var name = new StringBuilder(64);
        return GetClassName(window, name, name.Capacity) != 0 ? name.ToString() : "";
    }

    private static Task SendAsync(nint window, uint message) => Task.Run(() => Send(window, message));

    private static void Send(nint window, uint message, uint timeout = 900)
    {
        if (window != 0 && message != 0)
            SendMessageTimeout(window, message, 0, 0, MessageTimeout, timeout, out _);
    }

    public void Dispose()
    {
        if (stopped) return;
        stopped = true;
        app.SettingsChanged -= OnSettingsChanged;
        timer.Stop();
        StopWatching();
        var current = attached;
        if (current != null)
        {
            // Restore the original appearance before the hook is removed.
            if (IsWindow(current.Window) && GetProp(current.Window, AppliedProperty) != 0)
            {
                Send(current.Window, resetMessage, 2000);
                for (int waited = 0; waited < 1000 && GetProp(current.Window, AppliedProperty) != 0 && IsWindow(current.Window); waited += 25)
                    System.Threading.Thread.Sleep(25);
            }
            ReleaseAttachment();
        }
        if (module != 0) FreeLibrary(module);
        module = 0;
    }

    private delegate void WinEventProc(nint hook, uint eventType, nint window, int objectId, int childId, uint thread, uint time);
    private delegate bool EnumWindowProc(nint window, nint data);
    [DllImport("user32.dll")] private static extern bool IsWindow(nint window);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint window, out uint process);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "GetClassNameW")] private static extern int GetClassName(nint window, StringBuilder name, int capacity);
    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowProc callback, nint data);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "FindWindowExW")] private static extern nint FindWindowEx(nint parent, nint childAfter, string className, string? title);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "GetPropW")] private static extern nint GetProp(nint window, string name);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "RegisterWindowMessageW")] private static extern uint RegisterWindowMessage(string name);
    [DllImport("user32.dll", SetLastError = true)] private static extern nint SetWinEventHook(uint first, uint last, nint module, WinEventProc callback, uint process, uint thread, uint flags);
    [DllImport("user32.dll")] private static extern bool UnhookWinEvent(nint hook);
    [DllImport("user32.dll", EntryPoint = "SetWindowsHookExW", SetLastError = true)] private static extern nint SetWindowsHookEx(int kind, nint callback, nint module, uint thread);
    [DllImport("user32.dll")] private static extern bool UnhookWindowsHookEx(nint hook);
    [DllImport("user32.dll", EntryPoint = "SendMessageTimeoutW")] private static extern nint SendMessageTimeout(nint window, uint message, nint word, nint data, uint flags, uint timeout, out nuint result);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern nint OpenProcess(uint access, bool inherit, uint process);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern bool CloseHandle(nint handle);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "QueryFullProcessImageNameW", SetLastError = true)] private static extern bool QueryFullProcessImageName(nint process, uint flags, StringBuilder name, ref uint size);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "LoadLibraryExW", SetLastError = true)] private static extern nint LoadLibraryEx(string file, nint reserved, uint flags);
    [DllImport("kernel32.dll", ExactSpelling = true, CharSet = CharSet.Ansi)] private static extern nint GetProcAddress(nint module, string name);
    [DllImport("kernel32.dll")] private static extern bool FreeLibrary(nint module);
}
