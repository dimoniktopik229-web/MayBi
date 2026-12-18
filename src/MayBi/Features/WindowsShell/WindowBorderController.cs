using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using Microsoft.Win32;

namespace MayBi;

internal sealed class WindowBorderController : IDisposable
{
    private const string AppliedMarker = "MayBi.InvisibleBorders.Applied.v1";
    private const uint BorderColorAttribute = 34, NonClientRenderingAttribute = 1;
    private const uint InvisibleColor = 0xFFFFFFFE, DefaultColor = 0xFFFFFFFF;
    private const uint ForegroundEvent = 3, DestroyEvent = 0x8001, ShowEvent = 0x8002;
    private const int StyleIndex = -16, ExtendedStyleIndex = -20;
    private const uint Child = 0x40000000, Popup = 0x80000000, Caption = 0x00C00000, ThickFrame = 0x00040000;
    private const uint ToolWindow = 0x80, NoActivate = 0x08000000;
    private readonly App app;
    private readonly WinEventProc windowEvent;
    private readonly Dictionary<nint, uint> changedWindows = [];
    // Process names are resolved once per PID; Process.GetProcessById enumerates all processes.
    private readonly Dictionary<uint, bool> allowedProcesses = [];
    private (bool Enabled, bool Special, bool HighContrast)? lastRefreshState;
    private readonly nint marker = new(Environment.ProcessId);
    private nint foregroundHook, visibilityHook;
    private Window? preview;
    private nint previewHwnd;
    private bool previewVisibleBorder, disposed, scannedStaleMarks;

    internal static bool IsSupported => OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000);

    internal WindowBorderController(App app)
    {
        this.app = app;
        windowEvent = OnWindowEvent;
        app.SettingsChanged += OnSettingsChanged;
        SystemParameters.StaticPropertyChanged += SystemParametersChanged;
        SystemEvents.UserPreferenceChanged += SystemPreferenceChanged;
        Refresh();
    }

    private bool IsActive => !disposed && app.Settings.InvisibleWindowBordersEnabled && !Accessibility.HighContrast;

    internal void WindowOpened(StableWindow window)
    {
        if (IsActive) Apply(new WindowInteropHelper(window).Handle);
    }

    internal static bool MatchesWindowStyle(uint style, uint extendedStyle, bool dialog, bool includeSpecial)
    {
        if ((style & Child) != 0 || (extendedStyle & NoActivate) != 0) return false;
        bool regularFrame = (style & ThickFrame) != 0 || (style & Caption) == Caption;
        bool special = dialog || (extendedStyle & ToolWindow) != 0;
        return special ? includeSpecial && regularFrame : regularFrame || includeSpecial && (style & Popup) == 0;
    }

    private void OnSettingsChanged()
    {
        // SettingsChanged fires for every applied setting in MayBi. Rescanning every window and
        // closing the preview is only needed when this feature's own inputs changed.
        var state = (app.Settings.InvisibleWindowBordersEnabled, app.Settings.InvisibleWindowBordersSpecialWindows, Accessibility.HighContrast);
        if (lastRefreshState == state) return;
        Refresh();
    }

    private void Refresh()
    {
        if (disposed) return;
        lastRefreshState = (app.Settings.InvisibleWindowBordersEnabled, app.Settings.InvisibleWindowBordersSpecialWindows, Accessibility.HighContrast);
        allowedProcesses.Clear();
        ClosePreview();
        if (!IsActive && scannedStaleMarks && changedWindows.Count == 0) return;
        if (IsActive) StartObserving();
        else StopObserving();
        // Named HWND properties disappear when Windows destroys a window. Also recover marks
        // from a previous MayBi process if it exited before restoring the system palette.
        EnumWindows((window, _) =>
        {
            nint previousOwner = GetProp(window, AppliedMarker);
            if (IsActive) Apply(window);
            if (previousOwner != 0 && (!IsActive || !changedWindows.ContainsKey(window)))
                Restore(window, previousOwner);
            return true;
        }, 0);
        scannedStaleMarks = true;
        if (!IsActive) RestoreTracked();
        else
            foreach (var item in changedWindows.ToArray())
                if (GetWindowThreadProcessId(item.Key, out uint pid) == 0 || pid != item.Value || !IsCandidate(item.Key, pid))
                {
                    if (pid != item.Value || Restore(item.Key, marker))
                        changedWindows.Remove(item.Key);
                }
    }

    private void OnWindowEvent(nint hook, uint eventType, nint window, int objectId, int childId, uint thread, uint time)
    {
        if (!IsActive || window == 0 || objectId != 0 || childId != 0) return;
        if (eventType == DestroyEvent)
        {
            changedWindows.Remove(window);
            pins.Remove(window);
            return;
        }
        // An exception must never escape a native WinEvent callback.
        try { Apply(window); }
        catch (Exception ex) { app.Store.Log(ex); }
    }

    private void StartObserving()
    {
        if (foregroundHook == 0) foregroundHook = SetWinEventHook(ForegroundEvent, ForegroundEvent, 0, windowEvent, 0, 0, 0);
        if (visibilityHook == 0) visibilityHook = SetWinEventHook(DestroyEvent, ShowEvent, 0, windowEvent, 0, 0, 0);
    }

    private void StopObserving()
    {
        if (foregroundHook != 0) UnhookWinEvent(foregroundHook);
        if (visibilityHook != 0) UnhookWinEvent(visibilityHook);
        foregroundHook = visibilityHook = 0;
    }

    // Pin colour takes precedence over invisible borders. Keep the original DWM value
    // separately so that changing the global border policy during a pin is reversible.
    private readonly Dictionary<nint,(uint Pid,uint Original,uint Color)> pins=[];
    internal void PinColor(DockWindowIdentity id,uint color)
    {
        var h=id.Handle;
        if(DockWindowCatalog.Identity(h)!=id)return;
        if(!pins.TryGetValue(h,out var old)||old.Pid!=id.Pid)
        {
            uint original=DefaultColor;
            if(GetProp(h,AppliedMarker)!=marker&&DwmGetWindowAttribute(h,BorderColorAttribute,out int raw,sizeof(uint))==0)
                original=unchecked((uint)raw);
            old=(id.Pid,original,color);
        }
        else if(old.Color==color)return;
        if(DwmSetWindowAttribute(h,BorderColorAttribute,in color,sizeof(uint))==0)
            pins[h]=(id.Pid,old.Original,color);
    }
    internal void UnpinColor(DockWindowIdentity id,bool valid)
    {
        if(!pins.TryGetValue(id.Handle,out var pin)||pin.Pid!=id.Pid)return;
        pins.Remove(id.Handle);
        if(!valid||DockWindowCatalog.Identity(id.Handle)!=id)return;
        uint original=pin.Original;
        DwmSetWindowAttribute(id.Handle,BorderColorAttribute,in original,sizeof(uint));
        if(IsActive)Apply(id.Handle);
        else if(changedWindows.Remove(id.Handle))Restore(id.Handle,marker);
    }
    private bool HasPin(nint window)
    {
        if(!pins.TryGetValue(window,out var pin))return false;
        if(DockWindowCatalog.Identity(window).Pid==pin.Pid)return true;
        pins.Remove(window);return false;
    }

    private void Apply(nint window)
    {
        if(HasPin(window))return;
        if (window == 0 || window == previewHwnd || GetWindowThreadProcessId(window, out uint pid) == 0 || !IsCandidate(window, pid))
            return;
        nint currentMark = GetProp(window, AppliedMarker);
        if (currentMark != marker && !SetProp(window, AppliedMarker, marker)) return;
        uint color = InvisibleColor;
        if (DwmSetWindowAttribute(window, BorderColorAttribute, in color, sizeof(uint)) == 0)
            changedWindows[window] = pid;
        else if (currentMark != marker)
        {
            if (currentMark != 0) SetProp(window, AppliedMarker, currentMark);
            else RemoveProp(window, AppliedMarker);
        }
    }

    private bool IsCandidate(nint window, uint pid)
    {
        if (!IsWindowVisible(window) || GetAncestor(window, 2) != window || window == GetShellWindow()) return false;
        var buffer = new StringBuilder(64);
        if (GetClassName(window, buffer, buffer.Capacity) == 0) return false;
        string name = buffer.ToString();
        if (name is "Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd" or "#32768" or "tooltips_class32") return false;
        uint style = unchecked((uint)Native.GetWindowLong(window, StyleIndex));
        uint extendedStyle = unchecked((uint)Native.GetWindowLong(window, ExtendedStyleIndex));
        if (!MatchesWindowStyle(style, extendedStyle, name == "#32770", app.Settings.InvisibleWindowBordersSpecialWindows) ||
            DwmGetWindowAttribute(window, NonClientRenderingAttribute, out int rendered, sizeof(int)) != 0 || rendered == 0)
            return false;
        if (changedWindows.TryGetValue(window, out uint previousPid) && previousPid == pid) return true;
        if (allowedProcesses.TryGetValue(pid, out bool allowed)) return allowed;
        if (allowedProcesses.Count > 512) allowedProcesses.Clear();
        try
        {
            using var owner = Process.GetProcessById(checked((int)pid));
            allowed = !string.Equals(owner.ProcessName, "devenv", StringComparison.OrdinalIgnoreCase);
        }
        catch (ArgumentException) { allowed = false; }
        catch (InvalidOperationException) { allowed = false; }
        catch (Win32Exception) { allowed = false; }
        allowedProcesses[pid] = allowed;
        return allowed;
    }

    private bool Restore(nint window, nint owner)
    {
        if(HasPin(window))return false;
        if (owner == 0 || GetProp(window, AppliedMarker) != owner) return true;
        uint color = DefaultColor;
        if (DwmSetWindowAttribute(window, BorderColorAttribute, in color, sizeof(uint)) != 0) return false;
        RemoveProp(window, AppliedMarker);
        return true;
    }

    private void RestoreTracked()
    {
        foreach (var (window, pid) in changedWindows.ToArray())
            if (GetWindowThreadProcessId(window, out uint owner) == 0 || owner != pid || Restore(window, marker))
                changedWindows.Remove(window);
    }

    internal void OpenPreview(Window owner, bool hide)
    {
        if (disposed) return;
        if (preview != null)
        {
            UpdatePreview(hide);
            preview.Activate();
            return;
        }
        previewVisibleBorder = !hide;
        var window = new Window
        {
            Title = Localization.Text("Windows border preview"), Owner = owner,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            WindowStyle = WindowStyle.SingleBorderWindow, ResizeMode = ResizeMode.CanResize,
            Width = 380, Height = 160, MinWidth = 280, MinHeight = 140, ShowInTaskbar = false,
            Background = SystemColors.WindowBrush, Foreground = SystemColors.WindowTextBrush
        };
        var toggle = new CheckBox
        {
            Content = Localization.Text("Show the system border"), IsChecked = previewVisibleBorder,
            VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center
        };
        toggle.Click += (_, _) => UpdatePreview(toggle.IsChecked != true);
        window.Content = toggle;
        window.SourceInitialized += (_, _) =>
        {
            previewHwnd = new WindowInteropHelper(window).Handle;
            UpdatePreview(hide);
        };
        window.Closed += (_, _) => { preview = null; previewHwnd = 0; };
        preview = window;
        window.Show();
    }

    internal void UpdatePreview(bool hide)
    {
        if (previewHwnd == 0) return;
        previewVisibleBorder = !hide || Accessibility.HighContrast;
        if (preview?.Content is CheckBox toggle) toggle.IsChecked = previewVisibleBorder;
        uint color = previewVisibleBorder ? DefaultColor : InvisibleColor;
        DwmSetWindowAttribute(previewHwnd, BorderColorAttribute, in color, sizeof(uint));
    }

    internal void ClosePreview() => preview?.Close();

    private void SystemParametersChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName == nameof(SystemParameters.HighContrast)) _ = app.Dispatcher.BeginInvoke(Refresh);
    }

    private void SystemPreferenceChanged(object? sender, UserPreferenceChangedEventArgs args)
    {
        if (IsActive && args.Category is UserPreferenceCategory.Color or UserPreferenceCategory.VisualStyle)
            _ = app.Dispatcher.BeginInvoke(Refresh);
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        app.SettingsChanged -= OnSettingsChanged;
        SystemParameters.StaticPropertyChanged -= SystemParametersChanged;
        SystemEvents.UserPreferenceChanged -= SystemPreferenceChanged;
        ClosePreview();
        StopObserving();
        RestoreTracked();
    }

    private delegate bool EnumWindowsProc(nint window, nint data);
    private delegate void WinEventProc(nint hook, uint eventType, nint window, int objectId, int childId, uint thread, uint time);

    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowsProc callback, nint value);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(nint window);
    [DllImport("user32.dll")] private static extern nint GetAncestor(nint window, uint flags);
    [DllImport("user32.dll")] private static extern nint GetShellWindow();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint window, out uint processId);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(nint window, StringBuilder target, int capacity);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool SetProp(nint window, string name, nint value);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern nint GetProp(nint window, string name);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern nint RemoveProp(nint window, string name);
    [DllImport("user32.dll")] private static extern nint SetWinEventHook(uint first, uint last, nint module, WinEventProc callback, uint process, uint thread, uint flags);
    [DllImport("user32.dll")] private static extern bool UnhookWinEvent(nint hook);
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(nint window, uint attribute, out int value, uint size);
    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(nint window, uint attribute, in uint value, uint size);
}
