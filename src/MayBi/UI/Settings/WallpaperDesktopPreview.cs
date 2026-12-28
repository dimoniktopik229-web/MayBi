using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Drawing = System.Drawing;

namespace MayBi;

internal sealed record DesktopPreviewLayer(Rect Bounds, ImageSource? Image, string? Caption = null);

internal static class WallpaperDesktopPreview
{
    private const int MaximumIcons = 256;
    private static readonly SemaphoreSlim ReadGate = new(1, 1);

    internal static Rect Display(WallpaperMonitor monitor) =>
        new(monitor.Bounds.Left, monitor.Bounds.Top, monitor.Bounds.Width, monitor.Bounds.Height);

    internal static async Task<DesktopPreviewLayer[]> ReadAsync(WallpaperMonitor monitor, CancellationToken token)
    {
        await ReadGate.WaitAsync(token).ConfigureAwait(false);
        try
        {
            var display = Display(monitor);
            var shell = await Task.Run(() => ReadShell(display, token), token).ConfigureAwait(false);
            if (shell.Icons.Length == 0) return shell.Taskbars;
            var paths = await ShellWorker.Run(() => DesktopPaths(token), token).ConfigureAwait(false);
            var icons = await Task.WhenAll(shell.Icons.Select(async item =>
            {
                token.ThrowIfCancellationRequested();
                if (!paths.TryGetValue(item.Caption!, out var path)) return item;
                int pixels = (int)Math.Clamp(item.Bounds.Height * .65, 24, 128);
                var artwork = IsNamespacePath(path)
                    ? await ShellWorker.Run(() => NamespaceIcon(path, pixels), token).ConfigureAwait(false)
                    : await MayDockLibraryIcons.GetAsync(new Shortcut { Name = item.Caption!, Target = path }, pixels).ConfigureAwait(false);
                return item with { Image = artwork };
            })).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            return [.. icons, .. shell.Taskbars];
        }
        finally { ReadGate.Release(); }
    }

    private static (DesktopPreviewLayer[] Icons, DesktopPreviewLayer[] Taskbars) ReadShell(Rect display, CancellationToken token)
    {
        var previous = SetThreadDpiAwarenessContext(new IntPtr(-4));
        try
        {
            var desktop = FindWindow("Progman", null);
            var icons = FindDesktopIcons(desktop);
            var visible = ReadIcons(icons, display, token);
            var taskbars = new List<DesktopPreviewLayer>();
            foreach (string name in new[] { "Shell_TrayWnd", "Shell_SecondaryTrayWnd" })
            {
                for (var window = FindWindowEx(IntPtr.Zero, IntPtr.Zero, name, null); window != IntPtr.Zero;
                    window = FindWindowEx(IntPtr.Zero, window, name, null))
                {
                    token.ThrowIfCancellationRequested();
                    if (desktop == IntPtr.Zero || !SameProcess(window, desktop) || !IsWindowVisible(window) ||
                        !Native.GetWindowRect(window, out var native) || native.Right <= native.Left || native.Bottom <= native.Top)
                        continue;
                    var bounds = new Rect(native.Left, native.Top, native.Right - native.Left, native.Bottom - native.Top);
                    var visiblePart = Rect.Intersect(bounds, display);
                    if (visiblePart.Width >= 8 && visiblePart.Height >= 8 &&
                        PaintTaskbar(window, (int)bounds.Width, (int)bounds.Height) is {} image)
                        taskbars.Add(new(bounds, image));
                }
            }
            return (visible, taskbars.ToArray());
        }
        finally { if (previous != IntPtr.Zero) SetThreadDpiAwarenessContext(previous); }
    }

    private static IntPtr FindDesktopIcons(IntPtr desktop)
    {
        IntPtr IconsIn(IntPtr candidate)
        {
            if (candidate == IntPtr.Zero) return IntPtr.Zero;
            var view = FindWindowEx(candidate, IntPtr.Zero, "SHELLDLL_DefView", null);
            return view != IntPtr.Zero && IsWindowVisible(view) && SameProcess(view, desktop)
                ? FindWindowEx(view, IntPtr.Zero, "SysListView32", null) : IntPtr.Zero;
        }
        if (desktop == IntPtr.Zero) return IntPtr.Zero;
        var icons = IconsIn(desktop);
        for (var worker = FindWindowEx(IntPtr.Zero, IntPtr.Zero, "WorkerW", null);
            icons == IntPtr.Zero && worker != IntPtr.Zero; worker = FindWindowEx(IntPtr.Zero, worker, "WorkerW", null))
            icons = IconsIn(worker);
        return icons;
    }

    private static DesktopPreviewLayer[] ReadIcons(IntPtr window, Rect display, CancellationToken token)
    {
        if (window == IntPtr.Zero || !IsWindowVisible(window)) return [];
        try
        {
            var list = AutomationElement.FromHandle(window);
            var request = new CacheRequest { AutomationElementMode = AutomationElementMode.None };
            request.Add(AutomationElement.NameProperty);
            request.Add(AutomationElement.BoundingRectangleProperty);
            request.Add(AutomationElement.IsOffscreenProperty);
            AutomationElementCollection items;
            using (request.Activate())
                items = list.FindAll(TreeScope.Children, new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.ListItem));
            var result = new List<DesktopPreviewLayer>();
            for (int i = 0; i < items.Count && result.Count < MaximumIcons; i++)
            {
                token.ThrowIfCancellationRequested();
                var item = items[i].Cached;
                if (!item.IsOffscreen && !item.BoundingRectangle.IsEmpty && display.IntersectsWith(item.BoundingRectangle) &&
                    !string.IsNullOrWhiteSpace(item.Name))
                    result.Add(new(item.BoundingRectangle, null, item.Name));
            }
            return result.ToArray();
        }
        catch (Exception ex) when (ex is COMException or ElementNotAvailableException or InvalidOperationException)
        {
            return [];
        }
    }

    private static Dictionary<string, string> DesktopPaths(CancellationToken token)
    {
        var paths = new Dictionary<string, string>(StringComparer.CurrentCultureIgnoreCase);
        object? shell = null, folder = null, items = null;
        try
        {
            if (Type.GetTypeFromProgID("Shell.Application") is not {} type) return paths;
            shell = Activator.CreateInstance(type);
            if (shell == null) return paths;
            folder = ((dynamic)shell).NameSpace(0);
            if (folder == null) return paths;
            items = ((dynamic)folder).Items();
            if (items == null) return paths;
            int count = Math.Min((int)((dynamic)items).Count, MaximumIcons * 2);
            for (int i = 0; i < count; i++)
            {
                token.ThrowIfCancellationRequested();
                object? item = ((dynamic)items).Item(i);
                if (item == null) continue;
                try
                {
                    string path = Convert.ToString(((dynamic)item).Path) ?? "";
                    string name = Convert.ToString(((dynamic)item).Name) ?? "";
                    if (IsNamespacePath(path) || AppIconCache.LocalPath(path)) paths.TryAdd(name, path);
                }
                finally { ShellWorker.Release(item); }
            }
        }
        catch (Exception ex) when (ex is COMException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException) { }
        finally { ShellWorker.Release(items); ShellWorker.Release(folder); ShellWorker.Release(shell); }
        return paths;
    }

    private static bool IsNamespacePath(string path) =>
        path.StartsWith("::{", StringComparison.Ordinal) && Guid.TryParseExact(path.AsSpan(2), "B", out _);

    private static BitmapSource? NamespaceIcon(string path, int pixels)
    {
        if (SHParseDisplayName(path, IntPtr.Zero, out var id, 0, out _) < 0 || id == IntPtr.Zero) return null;
        var info = new ShellFileInfo();
        try
        {
            if (SHGetFileInfo(id, 0, ref info, (uint)Marshal.SizeOf<ShellFileInfo>(), 0x108) == IntPtr.Zero || info.Icon == IntPtr.Zero)
                return null;
            var image = Imaging.CreateBitmapSourceFromHIcon(info.Icon, Int32Rect.Empty, BitmapSizeOptions.FromWidthAndHeight(pixels, pixels));
            image.Freeze();
            return image;
        }
        finally
        {
            if (info.Icon != IntPtr.Zero) DestroyIcon(info.Icon);
            Marshal.FreeCoTaskMem(id);
        }
    }

    private static BitmapSource? PaintTaskbar(IntPtr window, int width, int height)
    {
        if (width < 8 || height < 8 || width > 8192 || height > 8192 || (long)width * height > 2_097_152) return null;
        try
        {
            using var bitmap = new Drawing.Bitmap(width, height, Drawing.Imaging.PixelFormat.Format32bppRgb);
            var mark = Drawing.Color.FromArgb(251, 13, 177);
            using (var graphics = Drawing.Graphics.FromImage(bitmap))
            {
                graphics.Clear(mark);
                IntPtr dc = graphics.GetHdc();
                bool painted;
                try { painted = PrintWindow(window, dc, 2); }
                finally { graphics.ReleaseHdc(dc); }
                if (!painted) return null;
            }
            var colors = new HashSet<int>();
            for (int y = 0; y < 7; y++)
                for (int x = 0; x < 31; x++)
                {
                    int pixel = bitmap.GetPixel(x * (width - 1) / 30, y * (height - 1) / 6).ToArgb();
                    if (pixel == mark.ToArgb()) return null;
                    colors.Add(pixel);
                }
            if (colors.Count <= 1) return null;
            IntPtr native = bitmap.GetHbitmap();
            try
            {
                var image = Imaging.CreateBitmapSourceFromHBitmap(native, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                image.Freeze();
                return image;
            }
            finally { DeleteObject(native); }
        }
        catch (Exception ex) when (ex is ArgumentException or ExternalException or Win32Exception) { return null; }
    }

    private static bool SameProcess(IntPtr left, IntPtr right)
    {
        GetWindowThreadProcessId(left, out uint first);
        GetWindowThreadProcessId(right, out uint second);
        return first != 0 && first == second;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct ShellFileInfo
    {
        internal IntPtr Icon;
        internal int IconIndex;
        internal uint Attributes;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] internal string DisplayName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)] internal string TypeName;
    }
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindow(string className, string? title);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string className, string? title);
    [DllImport("user32.dll")] private static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")] private static extern bool PrintWindow(IntPtr window, IntPtr dc, uint flags);
    [DllImport("user32.dll")] private static extern bool DestroyIcon(IntPtr icon);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr bitmap);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)] private static extern int SHParseDisplayName(string path, IntPtr bind, out IntPtr id, uint attributes, out uint returned);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr SHGetFileInfo(IntPtr id, uint attributes, ref ShellFileInfo info, uint size, uint flags);
}
