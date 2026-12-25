using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Threading;
using Microsoft.Win32;

namespace MayBi;

internal sealed partial class NativeRunDialogController : IDisposable
{
    private const string SettingsKey = @"Software\MayBi\WindowsIntegration\ModernRunDialog";
    private const string AppliedProperty = "MayBi.NativeRun.Applied.v1";
    private const uint ObjectDestroy = 0x8001, ObjectShow = 0x8002;
    private const int CallWindowProc = 4;
    private const uint MessageTimeout = 0x0003; // SMTO_BLOCK | SMTO_ABORTIFHUNG
    private readonly App app;
    private readonly DispatcherTimer shellTimer;
    private readonly WinEventProc eventCallback;
    private readonly uint applyMessage = RegisterWindowMessage("MayBi.NativeRun.Apply.v1");
    private readonly uint reloadMessage = RegisterWindowMessage("MayBi.NativeRun.Reload.v1");
    private readonly uint resetMessage = RegisterWindowMessage("MayBi.NativeRun.Reset.v1");
    private NativeRunDialogAppearance? previewAppearance, lastAppearance;
    private NativeRunDialogAppearance savedAppearance;
    private nint eventHook, shellWindow, dialogHint, previewWindow, attemptedWindow, rejectedShell;
    private nint module, callbackAddress, dialogHook, attachedWindow;
    private uint shellPid;
    private long previewDeadline;
    private bool enabled, initialScan, queued, reconciling, reconcileAgain, stopped;

    internal NativeRunDialogController(App app)
    {
        this.app = app;
        eventCallback = OnWindowEvent;
        shellTimer = new DispatcherTimer(DispatcherPriority.Background, app.Dispatcher)
        {
            Interval = TimeSpan.FromMilliseconds(750)
        };
        shellTimer.Tick += (_, _) => Schedule();
        app.SettingsChanged += OnSettingsChanged;
        OnSettingsChanged();
    }

    internal void ShowPreview(Settings draft)
    {
        previewAppearance = NativeRunDialogAppearance.From(draft);
        previewDeadline = Environment.TickCount64 + 5000;
        previewWindow = 0;
        initialScan = true;
        try
        {
            RefreshShell();
            if (shellPid == 0) throw new InvalidOperationException("The Windows desktop shell is unavailable.");
            // Arm the process-specific listener before opening the modeless shell dialog.
            OpenStockDialog();
            Wake();
        }
        catch (Exception error)
        {
            CancelPreview();
            app.Store.Log(error);
            app.Notify(Localization.Text("Could not open the Windows Run preview"), Localization.Text("Try opening the preview again."));
        }
    }

    internal void UpdatePreview(Settings draft)
    {
        if (previewAppearance.HasValue)
        {
            previewAppearance = NativeRunDialogAppearance.From(draft);
            Schedule();
        }
    }

    internal void CancelPreview()
    {
        if (!previewAppearance.HasValue) return;
        previewAppearance = null;
        previewWindow = 0;
        previewDeadline = 0;
        lastAppearance = null;
        TryClearPreview();
        Schedule();
    }

    private void OnSettingsChanged()
    {
        bool wasEnabled = enabled;
        enabled = app.Settings.NativeRunDialogEnabled && app.Settings.RunDialogKind != "MayBi";
        var appearance = NativeRunDialogAppearance.From(app.Settings);
        bool appearanceChanged = savedAppearance != appearance;
        if (appearanceChanged) lastAppearance = null;
        savedAppearance = appearance;
        if (wasEnabled != enabled) initialScan = enabled;
        // SettingsChanged fires for every applied MayBi setting. Keep an open preview unless
        // this feature's own state changed.
        if (wasEnabled != enabled || appearanceChanged) CancelPreview();
        if (enabled || dialogHook != 0) Wake();
    }

    private void Wake()
    {
        if (!shellTimer.IsEnabled) shellTimer.Start();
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
            if (attachedWindow != 0 && !IsRunDialog(attachedWindow)) ReleaseDialog();
            if (previewAppearance.HasValue && (previewWindow != 0 && !IsWindow(previewWindow) ||
                previewWindow == 0 && Environment.TickCount64 > previewDeadline))
                CancelPreview();

            if (!enabled && !previewAppearance.HasValue)
            {
                if (attachedWindow != 0)
                    await ResetDialog();
                if (dialogHook == 0 && !enabled && !previewAppearance.HasValue)
                {
                    StopWatching();
                    shellTimer.Stop();
                }
                return;
            }

            RefreshShell();
            if (shellPid == 0) return;
            nint candidate = attachedWindow != 0 ? attachedWindow : dialogHint;
            if (!IsRunDialog(candidate) && (initialScan || previewAppearance.HasValue && previewWindow == 0))
            {
                initialScan = false;
                candidate = FindOpenDialog();
            }
            if (!IsRunDialog(candidate)) return;
            if (previewAppearance.HasValue && previewWindow == 0)
                previewWindow = candidate;
            if (!enabled && candidate != previewWindow) return;

            bool applied = GetProp(candidate, AppliedProperty) != 0;
            if (attachedWindow == 0)
            {
                if (candidate == attemptedWindow || GetProp(candidate, "WindhawkModernRunApplied") != 0) return;
                attemptedWindow = candidate;
                Attach(candidate);
            }
            if (attachedWindow != candidate) return;
            var appearance = candidate == previewWindow && previewAppearance.HasValue
                ? previewAppearance.Value : savedAppearance;
            if (applied && lastAppearance == appearance) return;
            SaveAppearance(appearance, candidate == previewWindow ? candidate : 0);
            await SendAsync(candidate, applied ? reloadMessage : applyMessage);
            if (stopped) return;
            // The first apply initializes D2D and loads resources inside Explorer and can outlive
            // the send timeout. The message is still processed later, so wait for confirmation
            // before dropping the hook; otherwise a styled dialog is left without its hook.
            for (int waited = 0; waited < 3000 && GetProp(candidate, AppliedProperty) == 0 && IsWindow(candidate); waited += 100)
            {
                await Task.Delay(100);
                if (stopped) return;
            }
            if (GetProp(candidate, AppliedProperty) != 0)
                lastAppearance = appearance;
            else
            {
                ReleaseDialog();
                app.Store.Log(new InvalidOperationException("Explorer did not confirm applying the native Run dialog theme."));
            }
        }
        catch (Exception error)
        {
            app.Store.Log(error);
            // A failed attach has no subclass. An active author dialog keeps its hook for reset.
            if (attachedWindow != 0 && GetProp(attachedWindow, AppliedProperty) == 0) ReleaseDialog();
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

    private void RefreshShell()
    {
        nint current = GetShellWindow();
        GetWindowThreadProcessId(current, out uint pid);
        if (current != 0 && current == shellWindow && pid == shellPid && eventHook != 0) return;
        if (current != 0 && current == rejectedShell) return;
        StopWatching();
        if (current == 0 || pid == 0 || !IsWindowsExplorer(pid))
        {
            rejectedShell = current;
            return;
        }
        rejectedShell = 0;
        eventHook = SetWinEventHook(ObjectDestroy, ObjectShow, 0, eventCallback, pid, 0, 0);
        if (eventHook == 0) throw new Win32Exception(Marshal.GetLastWin32Error());
        shellWindow = current;
        shellPid = pid;
        initialScan = true;
    }

    private static bool IsWindowsExplorer(uint pid)
    {
        // Explorer may be starting or exiting; MainModule then throws. Treat that as "not the
        // shell" so the caller remembers the rejection instead of retrying and logging every tick.
        try
        {
            using var shell = Process.GetProcessById(checked((int)pid));
            string expected = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
            return string.Equals(shell.MainModule?.FileName, expected, StringComparison.OrdinalIgnoreCase);
        }
        catch (ArgumentException) { return false; }
        catch (InvalidOperationException) { return false; }
        catch (Win32Exception) { return false; }
    }

    private void OnWindowEvent(nint hook, uint eventType, nint window, int objectId, int childId, uint thread, uint time)
    {
        if (stopped || objectId != 0 || childId != 0) return;
        if (eventType == ObjectShow && IsRunDialog(window))
        {
            dialogHint = window;
            Schedule();
        }
        else if (eventType == ObjectDestroy && (window == attachedWindow || window == previewWindow || window == attemptedWindow))
        {
            if (window == attemptedWindow) attemptedWindow = 0;
            Schedule();
        }
    }

    private bool IsRunDialog(nint window)
    {
        if (window == 0 || shellPid == 0 || GetWindowThreadProcessId(window, out uint pid) == 0 || pid != shellPid)
            return false;
        var name = new StringBuilder(24);
        return GetClassName(window, name, name.Capacity) != 0 && name.ToString() == "#32770" &&
            GetDlgItem(window, 12298) != 0 && GetDlgItem(window, 12288) != 0 &&
            GetDlgItem(window, 1) != 0 && GetDlgItem(window, 2) != 0;
    }

    private nint FindOpenDialog()
    {
        nint found = 0;
        EnumWindows((window, _) =>
        {
            if (!IsWindowVisible(window) || !IsRunDialog(window)) return true;
            found = window;
            return false;
        }, 0);
        return found;
    }

    private void Attach(nint candidate)
    {
        if (module == 0)
        {
            string path = NativeRunDialogPayload.Extract(app.Store.DirectoryPath);
            module = LoadLibraryEx(path, 0, 0x00000900); // DLL directory and System32
            if (module == 0) throw new Win32Exception(Marshal.GetLastWin32Error());
            callbackAddress = GetProcAddress(module, "MayBiRunDialogHook");
            if (callbackAddress == 0)
            {
                FreeLibrary(module);
                module = 0;
                throw new EntryPointNotFoundException("MayBiRunDialogHook");
            }
        }
        uint thread = GetWindowThreadProcessId(candidate, out uint pid);
        if (thread == 0 || pid != shellPid || !IsRunDialog(candidate)) return;
        dialogHook = SetWindowsHookEx(CallWindowProc, callbackAddress, module, thread);
        if (dialogHook == 0) throw new Win32Exception(Marshal.GetLastWin32Error());
        attachedWindow = candidate;
    }

    private void SaveAppearance(NativeRunDialogAppearance appearance, nint preview)
    {
        using var values = Registry.CurrentUser.CreateSubKey(SettingsKey);
        Write(values, "", savedAppearance);
        if (preview != 0)
        {
            Write(values, "Preview", appearance);
            values.SetValue("PreviewWindow", (long)preview, RegistryValueKind.QWord);
        }
        else values.DeleteValue("PreviewWindow", false);

        static void Write(RegistryKey target, string prefix, NativeRunDialogAppearance state)
        {
            target.SetValue(prefix + "Layout", state.Layout);
            target.SetValue(prefix + "Theme", state.Theme);
            target.SetValue(prefix + "Width", state.Width);
            target.SetValue(prefix + "CustomBackground", state.CustomBackground);
            target.SetValue(prefix + "CustomCornerRadius", state.CustomCornerRadius, RegistryValueKind.DWord);
        }
    }

    private void TryClearPreview()
    {
        try
        {
            using var values = Registry.CurrentUser.OpenSubKey(SettingsKey, writable: true);
            if (values != null)
                foreach (string field in new[] { "Window", "Layout", "Theme", "Width", "CustomBackground", "CustomCornerRadius" })
                    values.DeleteValue("Preview" + field, false);
        }
        catch (UnauthorizedAccessException error) { app.Store.Log(error); }
        catch (IOException error) { app.Store.Log(error); }
    }

    private async Task ResetDialog()
    {
        nint target = attachedWindow;
        if (IsRunDialog(target) && GetProp(target, AppliedProperty) != 0)
        {
            await SendAsync(target, resetMessage);
            for (int waited = 0; waited < 3000 && GetProp(target, AppliedProperty) != 0 && IsWindow(target); waited += 100)
                await Task.Delay(100);
        }
        if (GetProp(target, AppliedProperty) == 0 || !IsWindow(target)) ReleaseDialog();
    }

    private static Task SendAsync(nint window, uint message) => Task.Run(() => Send(window, message));

    private static void Send(nint window, uint message, uint timeout = 900)
    {
        if (window != 0 && message != 0)
            SendMessageTimeout(window, message, 0, 0, MessageTimeout, timeout, out _);
    }

    private void ReleaseDialog()
    {
        if (dialogHook != 0) UnhookWindowsHookEx(dialogHook);
        dialogHook = 0;
        attachedWindow = 0;
        lastAppearance = null;
    }

    private void StopWatching()
    {
        if (eventHook != 0) UnhookWinEvent(eventHook);
        eventHook = 0;
        shellPid = 0;
        shellWindow = 0;
        dialogHint = 0;
        attemptedWindow = 0;
    }

    private static void OpenStockDialog()
    {
        var type = Type.GetTypeFromProgID("Shell.Application", throwOnError: true)!;
        var shell = Activator.CreateInstance(type)!;
        try { type.InvokeMember("FileRun", BindingFlags.InvokeMethod, null, shell, null); }
        finally { Marshal.FinalReleaseComObject(shell); }
    }

    public void Dispose()
    {
        if (stopped) return;
        stopped = true;
        app.SettingsChanged -= OnSettingsChanged;
        shellTimer.Stop();
        TryClearPreview();
        if (IsRunDialog(attachedWindow)) Send(attachedWindow, resetMessage, 2000);
        ReleaseDialog();
        StopWatching();
        if (module != 0) FreeLibrary(module);
    }

    private delegate void WinEventProc(nint hook, uint eventType, nint window, int objectId, int childId, uint thread, uint time);
    private delegate bool EnumWindowProc(nint window, nint data);
    [DllImport("user32.dll")] private static extern nint GetShellWindow();
    [DllImport("user32.dll")] private static extern bool IsWindow(nint window);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(nint window);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint window, out uint process);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "GetClassNameW")] private static extern int GetClassName(nint window, StringBuilder name, int capacity);
    [DllImport("user32.dll")] private static extern nint GetDlgItem(nint window, int id);
    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowProc callback, nint data);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "GetPropW")] private static extern nint GetProp(nint window, string name);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "RegisterWindowMessageW")] private static extern uint RegisterWindowMessage(string name);
    [DllImport("user32.dll", SetLastError = true)] private static extern nint SetWinEventHook(uint first, uint last, nint module, WinEventProc callback, uint process, uint thread, uint flags);
    [DllImport("user32.dll")] private static extern bool UnhookWinEvent(nint hook);
    [DllImport("user32.dll", EntryPoint = "SetWindowsHookExW", SetLastError = true)] private static extern nint SetWindowsHookEx(int kind, nint callback, nint module, uint thread);
    [DllImport("user32.dll")] private static extern bool UnhookWindowsHookEx(nint hook);
    [DllImport("user32.dll", EntryPoint = "SendMessageTimeoutW")] private static extern nint SendMessageTimeout(nint window, uint message, nint word, nint data, uint flags, uint timeout, out nuint result);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "LoadLibraryExW", SetLastError = true)] private static extern nint LoadLibraryEx(string file, nint reserved, uint flags);
    [DllImport("kernel32.dll", ExactSpelling = true, CharSet = CharSet.Ansi)] private static extern nint GetProcAddress(nint module, string name);
    [DllImport("kernel32.dll")] private static extern bool FreeLibrary(nint module);
}
