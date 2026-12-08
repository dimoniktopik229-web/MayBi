using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace MayBi;

// The desktop popup remains owned by Explorer. Track only the windows opened
// for this preview, and dismiss them when the preview stops being visible.
internal sealed class NativeShellMenuPreview
{
    private const string PopupClass = "Microsoft.UI.Content.PopupWindowSiteBridge";
    private const uint MoveWithoutActivation = 0x0211;
    private static readonly IntPtr Topmost = new(-1);
    private readonly FrameworkElement slot;
    private readonly DispatcherTimer monitor;
    private readonly HashSet<IntPtr> children = [];
    private Window? window;
    private IntPtr root;
    private uint shellProcess, menuThread;
    private int rootWidth, rootHeight;
    private HashSet<IntPtr> excluded = [];
    private bool opening, initiallyOpened, pointerWasInSlot;
    private int generation;
    private DateTime retryAfter, rightEntered;

    internal NativeShellMenuPreview(FrameworkElement slot)
    {
        this.slot = slot;
        monitor = new DispatcherTimer(DispatcherPriority.Background, slot.Dispatcher)
        {
            Interval = TimeSpan.FromMilliseconds(85)
        };
        monitor.Tick += (_, _) => Refresh();
        slot.Loaded += (_, _) =>
        {
            window = Window.GetWindow(slot);
            if (window == null) return;
            window.Activated += Activated;
            monitor.Start();
            ActivateInitialPreview();
        };
        slot.Unloaded += (_, _) =>
        {
            generation++;
            monitor.Stop();
            Close();
            if (window != null) window.Activated -= Activated;
            window = null;
            initiallyOpened = false;
            pointerWasInSlot = false;
        };
        slot.MouseEnter += (_, _) => Open();
        slot.PreviewMouseLeftButtonDown += (_, _) => Open();
        slot.GotKeyboardFocus += (_, _) => Open();
    }

    private void Activated(object? sender, EventArgs args) => ActivateInitialPreview();

    private void ActivateInitialPreview()
    {
        if (!initiallyOpened && window?.IsActive == true)
            slot.Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle, new Action(() =>
            {
                if (TryBounds(out var cell, out var preview) && Native.GetCursorPos(out var cursor) &&
                    cursor.X >= cell.Right && cursor.X < preview.Right &&
                    cursor.Y >= preview.Top && cursor.Y < preview.Bottom)
                    return;
                Open();
            }));
    }

    private async void Open()
    {
        if (opening || root != IntPtr.Zero || DateTime.UtcNow < retryAfter ||
            window?.IsActive != true || !TryBounds(out _, out _))
            return;

        opening = true;
        retryAfter = DateTime.UtcNow.AddMilliseconds(850);
        int request = generation;
        try
        {
            GetWindowThreadProcessId(Native.GetShellWindow(), out shellProcess);
            if (shellProcess == 0) return;
            excluded = VisibleShellPopups(shellProcess).ToHashSet();
            uint expectedShell = shellProcess;
            if (!await DesktopContextMenuHost.TryPreviewWindowsMenuAsync(slot.PointToScreen(new Point()),
                () => generation == request && slot.IsLoaded && window?.IsActive == true))
                return;

            var candidate = await FindRootAsync(expectedShell, excluded);
            if (candidate == IntPtr.Zero) return;
            if (!IsPopup(candidate, expectedShell)) return;
            if (generation != request || !TryBounds(out _, out _))
            {
                Dismiss(candidate);
                return;
            }
            root = candidate;
            menuThread = GetWindowThreadProcessId(root, out _);
            initiallyOpened = true;
            Refresh();
        }
        catch (Exception error)
        {
            Close();
            if (Application.Current is App app) app.Store.Log(error);
        }
        finally { opening = false; }
    }

    private static async Task<IntPtr> FindRootAsync(uint expectedShell, HashSet<IntPtr> before)
    {
        for (int attempt = 0; attempt < 5; attempt++)
        {
            await Task.Delay(attempt == 0 ? 110 : 45);
            var newWindows = VisibleShellPopups(expectedShell).Where(handle => !before.Contains(handle)).ToArray();
            if (newWindows.Length == 0) continue;
            var candidate = await Task.Run(() => newWindows.FirstOrDefault(HasDesktopCommands))
                .WaitAsync(TimeSpan.FromMilliseconds(600));
            if (candidate != IntPtr.Zero) return candidate;
        }
        return IntPtr.Zero;
    }

    private static bool HasDesktopCommands(IntPtr popup)
    {
        try
        {
            if (!Native.GetWindowRect(popup, out var bounds) || bounds.Bottom - bounds.Top < 180)
                return false;
            var menu = AutomationElement.FromHandle(popup);
            return menu.FindFirst(TreeScope.Descendants,
                       new PropertyCondition(AutomationElement.AutomationIdProperty, "arrange")) is { } sorting &&
                   !sorting.Current.IsOffscreen &&
                   menu.FindFirst(TreeScope.Descendants,
                       new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.MenuItem)) != null;
        }
        catch (Exception error) when (error is ElementNotAvailableException or InvalidOperationException or COMException)
        {
            return false;
        }
    }

    private void Refresh()
    {
        bool visible = TryBounds(out var cell, out var preview);
        bool hasPointer = Native.GetCursorPos(out var pointer);
        bool pointerInside = visible && hasPointer &&
            pointer.X >= cell.Left && pointer.X < cell.Right && pointer.Y >= cell.Top && pointer.Y < cell.Bottom;
        bool entered = pointerInside && !pointerWasInSlot;
        pointerWasInSlot = pointerInside;
        if (root == IntPtr.Zero)
        {
            if (entered) Open();
            return;
        }
        if (!visible || !OwnsInteraction())
        {
            Close();
            return;
        }
        if (hasPointer && MovingToMayBi(pointer, cell, preview))
        {
            var foreground = Native.GetForegroundWindow();
            // Explorer can keep its menu input mode in the private XAML host
            // after the visible popup is gone. Cancel that session before
            // giving the settings window back its normal mouse input.
            if (GetWindowThreadProcessId(foreground, out uint process) == menuThread &&
                process == shellProcess && WindowClass(foreground) == "XamlExplorerHostIslandWindow_WASDK")
                PostMessage(foreground, 0x001f, IntPtr.Zero, IntPtr.Zero);
            Close();
            slot.Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() =>
            {
                if (slot.IsLoaded && Native.GetCursorPos(out var cursor) &&
                    cursor.X >= cell.Right && cursor.X < preview.Right &&
                    cursor.Y >= cell.Top && cursor.Y < cell.Bottom)
                    window?.Activate();
            }));
            return;
        }
        var popups = VisibleShellPopups(shellProcess)
            .Where(handle => !excluded.Contains(handle) && GetWindowThreadProcessId(handle, out _) == menuThread)
            .ToArray();
        var rect = default(Native.Rect);
        if (!popups.Contains(root) || !Native.GetWindowRect(root, out rect) || rect.Bottom - rect.Top < 180)
        {
            // Win11 can replace the outer PopupHost when a flyout opens. The old
            // handle remains visible briefly as a narrow transition surface.
            var replacement = popups.FirstOrDefault(handle =>
                Native.GetWindowRect(handle, out var other) && IsMainSize(other));
            if (replacement == IntPtr.Zero || !Native.GetWindowRect(replacement, out rect)) { Close(); return; }
            if (root != replacement && IsPopup(root, shellProcess))
            {
                excluded.Add(root);
                children.Add(root);
            }
            root = replacement;
            children.Remove(root);
        }
        rootWidth = rect.Right - rect.Left;
        rootHeight = rect.Bottom - rect.Top;
        if (!Fits(rect, cell) ||
            !Place(root, rect, cell.Left, cell.Top))
        {
            Close();
            return;
        }

        foreach (var popup in popups)
        {
            if (popup == root || excluded.Contains(popup) ||
                !Native.GetWindowRect(popup, out var child))
                continue;
            int width = child.Right - child.Left, height = child.Bottom - child.Top;
            if (width is < 90 or > 560 || height is < 30 || !Fits(child, preview)) continue;
            if (height < 90 && width >= rootWidth - 12)
            {
                // The modern menu also creates a short copy of its top rows. It
                // belongs behind the full menu, at the same location, not on the desktop.
                if (child.Left != cell.Left || child.Top != cell.Top)
                    Native.SetWindowPos(popup, root, cell.Left, cell.Top, 0, 0, MoveWithoutActivation);
                children.Add(popup);
                continue;
            }
            // Explorer initially places flyouts next to its desktop popup. Keep the
            // right edge within the scroll viewport and leave room for MayBi's menu.
            if (!children.Contains(popup) && IsMainSize(child)) continue;
            int x = preview.Right - width - 5;
            int y = Math.Clamp(cell.Top + 30, preview.Top, preview.Bottom - height);
            if (Place(popup, child, x, y)) children.Add(popup);
        }

        children.RemoveWhere(handle => !IsPopup(handle, shellProcess));
    }

    private bool MovingToMayBi(Native.Point pointer, Native.Rect cell, Native.Rect preview)
    {
        double menuWidth = 208 * VisualTreeHelper.GetDpi(slot).DpiScaleX;
        bool overMayBi = pointer.X >= cell.Right && pointer.X < Math.Min(preview.Right, cell.Right + menuWidth) &&
            pointer.Y >= cell.Top && pointer.Y < cell.Bottom;
        bool overWindowsFlyout = overMayBi && children.Any(handle => !excluded.Contains(handle) &&
            IsPopup(handle, shellProcess) && Native.GetWindowRect(handle, out var rect) &&
            pointer.X >= rect.Left && pointer.X < rect.Right && pointer.Y >= rect.Top && pointer.Y < rect.Bottom);
        if (!overMayBi || overWindowsFlyout)
        {
            rightEntered = default;
            return false;
        }
        // Give the pointer time to cross the MayBi column on its way to a
        // Windows flyout. A stop over MayBi releases Explorer's mouse capture.
        var now = DateTime.UtcNow;
        if (rightEntered == default) rightEntered = now;
        return now - rightEntered >= TimeSpan.FromMilliseconds(90);
    }

    private bool IsMainSize(Native.Rect rect) => rootWidth > 0 &&
        Math.Abs(rect.Right - rect.Left - rootWidth) <= 8 &&
        Math.Abs(rect.Bottom - rect.Top - rootHeight) <= 12;

    private bool OwnsInteraction()
    {
        if (window?.IsActive == true) return true;
        var foreground = Native.GetForegroundWindow();
        if (foreground == root || children.Contains(foreground)) return true;
        uint foregroundThread = GetWindowThreadProcessId(foreground, out uint process);
        if (foregroundThread == 0 || process != shellProcess) return false;
        string foregroundClass = WindowClass(foreground);
        return foreground == Native.GetShellWindow() ||
            foregroundClass is "Progman" or "WorkerW" or "SHELLDLL_DefView" ||
            foregroundThread == menuThread && foregroundClass is PopupClass or "XamlExplorerHostIslandWindow_WASDK";
    }

    private void Close()
    {
        foreach (var child in children)
            if (IsPopup(child, shellProcess)) Dismiss(child);
        children.Clear();
        if (IsPopup(root, shellProcess)) Dismiss(root);
        root = IntPtr.Zero;
        rootWidth = rootHeight = 0;
        rightEntered = default;
    }

    private bool TryBounds(out Native.Rect cell, out Native.Rect preview)
    {
        cell = default;
        preview = default;
        if (!slot.IsVisible || window is not { WindowState: not WindowState.Minimized } ||
            PresentationSource.FromVisual(slot) == null || slot.ActualWidth < 250)
            return false;

        DependencyObject? ancestor = VisualTreeHelper.GetParent(slot);
        while (ancestor != null && ancestor is not ScrollViewer) ancestor = VisualTreeHelper.GetParent(ancestor);
        if (ancestor is not ScrollViewer viewport) return false;
        preview = Bounds(viewport);
        preview.Right -= 10;
        cell = Bounds(slot);
        cell.Right = Math.Min(cell.Right, preview.Right);
        cell.Bottom = Math.Min(cell.Bottom, preview.Bottom);
        return cell.Top >= preview.Top && cell.Left >= preview.Left &&
            (cell.Right - cell.Left) >= 250 && (cell.Bottom - cell.Top) >= 210;
    }

    private static Native.Rect Bounds(FrameworkElement element)
    {
        var top = element.PointToScreen(new Point());
        var bottom = element.PointToScreen(new Point(element.ActualWidth, element.ActualHeight));
        return new Native.Rect
        {
            Left = (int)Math.Ceiling(top.X), Top = (int)Math.Ceiling(top.Y),
            Right = (int)Math.Floor(bottom.X), Bottom = (int)Math.Floor(bottom.Y)
        };
    }

    private static bool Fits(Native.Rect window, Native.Rect surface) =>
        window.Right - window.Left <= surface.Right - surface.Left &&
        window.Bottom - window.Top <= surface.Bottom - surface.Top;

    private static bool Place(IntPtr hwnd, Native.Rect rect, int x, int y) =>
        rect.Left == x && rect.Top == y || Native.SetWindowPos(hwnd, Topmost, x, y, 0, 0, MoveWithoutActivation);

    private static List<IntPtr> VisibleShellPopups(uint expectedShell)
    {
        var result = new List<IntPtr>();
        EnumWindows((hwnd, _) => { if (IsPopup(hwnd, expectedShell)) result.Add(hwnd); return true; }, IntPtr.Zero);
        return result;
    }

    private static bool IsPopup(IntPtr handle, uint expectedShell)
    {
        if (handle == IntPtr.Zero || expectedShell == 0 || !Native.IsWindowVisible(handle) ||
            GetWindowThreadProcessId(handle, out uint process) == 0 || process != expectedShell)
            return false;
        return WindowClass(handle) == PopupClass;
    }

    private static string WindowClass(IntPtr handle)
    {
        var name = new StringBuilder(64);
        return GetClassName(handle, name, name.Capacity) > 0 ? name.ToString() : "";
    }

    private static void Dismiss(IntPtr hwnd)
    {
        PostMessage(hwnd, 0x001f, IntPtr.Zero, IntPtr.Zero);
        PostMessage(hwnd, 0x0010, IntPtr.Zero, IntPtr.Zero);
    }

    private delegate bool EnumWindowCallback(IntPtr hwnd, IntPtr state);
    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowCallback callback, IntPtr state);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint process);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr hwnd, StringBuilder name, int length);
    [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr hwnd, uint message, IntPtr wparam, IntPtr lparam);
}
