using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace MayBi;

// What the quick look shows for one file or clipboard entry.
internal sealed record QuickLookView(BitmapSource? Image, string? Text, string Detail);

// One entry of the row that the arrows leaf through. Act is the button in the header.
internal sealed record QuickLookItem(string Name, Func<Task<QuickLookView>> Read, Func<int, Task<BitmapSource?>> Small, string ActName, Action Act)
{
    internal string? Path { get; init; }
}

// Space over a file shows it without opening a program.
internal static class QuickLook
{
    internal const int Neighbours = 200, TextLimit = 64 * 1024;
    private static readonly HashSet<string> pictures = new(StringComparer.OrdinalIgnoreCase) { ".png", ".jpg", ".jpeg", ".bmp", ".gif", ".tif", ".tiff", ".webp", ".heic", ".ico", ".jfif" };
    private static readonly HashSet<string> texts = new(StringComparer.OrdinalIgnoreCase)
        { ".txt", ".md", ".log", ".json", ".xml", ".csv", ".ini", ".cfg", ".yml", ".yaml", ".toml", ".cs", ".js", ".ts", ".py", ".html", ".css", ".ps1", ".bat", ".sql", ".srt", ".lrc" };
    // Programs and shortcuts are started, not looked at.
    private static readonly HashSet<string> programs = new(StringComparer.OrdinalIgnoreCase) { ".exe", ".lnk", ".url", ".appref-ms", ".msc", ".com", ".cpl" };

    internal static bool Picture(string path) => pictures.Contains(System.IO.Path.GetExtension(path));
    internal static bool PlainText(string path) => texts.Contains(System.IO.Path.GetExtension(path));

    // Decides by the name alone: a hover must not wake a sleeping disk.
    internal static string? FileOf(Shortcut shortcut) => shortcut.AppId != null ? null : FileOf(shortcut.Target);
    internal static string? FileOf(string? text)
    {
        if (string.IsNullOrWhiteSpace(text) || text.Length > 1024) return null;
        string path = Environment.ExpandEnvironmentVariables(text.Trim().Trim('"'));
        if (path.IndexOfAny(System.IO.Path.GetInvalidPathChars()) >= 0 || !System.IO.Path.IsPathFullyQualified(path) || path.StartsWith(@"\\", StringComparison.Ordinal)) return null;
        string extension = System.IO.Path.GetExtension(path);
        return extension.Length > 1 && !programs.Contains(extension) ? path : null;
    }

    // A single file is leafed through together with its neighbours in the folder: pictures with pictures, the rest with everything.
    internal static (string[] Paths, int Index) Row(IReadOnlyList<string> given, string current)
    {
        if (given.Count > 1) return (given.ToArray(), Math.Max(0, given.ToList().FindIndex(path => path.Equals(current, StringComparison.OrdinalIgnoreCase))));
        try
        {
            bool picture = Picture(current);
            var near = Directory.EnumerateFiles(System.IO.Path.GetDirectoryName(current)!, "*", new EnumerationOptions { AttributesToSkip = FileAttributes.Hidden | FileAttributes.System, IgnoreInaccessible = true })
                .Where(path => FileOf(path) != null && (!picture || Picture(path))).Take(5000).OrderBy(path => path, StringComparer.CurrentCultureIgnoreCase).ToList();
            int index = near.FindIndex(path => path.Equals(current, StringComparison.OrdinalIgnoreCase));
            if (index < 0) return ([current], 0);
            int first = Math.Clamp(index - Neighbours / 2, 0, Math.Max(0, near.Count - Neighbours));
            return (near.Skip(first).Take(Neighbours).ToArray(), index - first);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or System.Security.SecurityException) { return ([current], 0); }
    }

    internal static QuickLookItem File(string path) => new(System.IO.Path.GetFileName(path), () => Read(path), pixels => Small(path, pixels), "Open", () => ShortcutService.Open(new() { Target = path })) { Path = path };

    private static async Task<BitmapSource?> Small(string path, int pixels)
    {
        try
        {
            // Explorer may be told to show icons only; a picture still gets its own small copy then.
            if (Picture(path))
            {
                if (await AppIconCache.Thumbnail(path, pixels, true) is { } ready) return ready;
                try { return (await Task.Run(() => LocalPhotoViewerWindow.Decode(path, pixels))).Item1; }
                catch (Exception ex) when (Unreadable(ex)) { /* The icon of its kind remains. */ }
            }
            return await AppIconCache.Thumbnail(path, pixels);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or COMException or ArgumentException or NotSupportedException) { return null; }
    }

    private static async Task<QuickLookView> Read(string path)
    {
        try
        {
            var info = await Task.Run(() => { var file = new FileInfo(path); return (file.Exists, Length: file.Exists ? file.Length : 0); });
            if (!info.Exists) return new(null, null, Localization.Text("File not found"));
            string size = ProgressText.Bytes(info.Length);
            if (Picture(path))
            {
                try
                {
                    var (image, width, height) = await Task.Run(() => LocalPhotoViewerWindow.Decode(path, 2560));
                    return new(image, null, size + ", " + width + " × " + height);
                }
                catch (Exception ex) when (Unreadable(ex)) { /* Windows may still have a picture of it. */ }
            }
            if (PlainText(path)) return new(null, await Task.Run(() => Head(path)), size);
            return new(await Small(path, 768), null, size);
        }
        catch (Exception ex) when (Unreadable(ex)) { return new(null, null, Localization.Text("This file cannot be shown.")); }
    }
    private static bool Unreadable(Exception ex) => ex is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException or COMException or InvalidOperationException or FormatException or OverflowException or OutOfMemoryException or System.Security.SecurityException;

    internal static string Head(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var reader = new StreamReader(stream, Encoding.UTF8, true);
        var buffer = new char[TextLimit];
        int count = reader.ReadBlock(buffer, 0, buffer.Length);
        return new string(buffer, 0, count).Replace("\0", "") + (reader.Peek() >= 0 ? "\n…" : "");
    }
}

// Space belongs to the quick look only while the pointer moves over a file, or rested there a moment ago:
// someone who types with the mouse left on the dock keeps every space.
internal sealed class QuickLookKey : IDisposable
{
    internal static readonly TimeSpan Rest = TimeSpan.FromSeconds(3);
    private const int Id = 0x4D51;
    private readonly DispatcherTimer rest = new() { Interval = Rest };
    private Action? open;
    private bool registered;
    internal static QuickLookKey Shared { get; } = new();

    private QuickLookKey()
    {
        rest.Tick += (_, _) => Release();
        ComponentDispatcher.ThreadFilterMessage += Message;
    }

    internal void Watch(FrameworkElement element, Func<bool> wanted, Action look)
    {
        void Arm()
        {
            if (!wanted() || Mouse.LeftButton == MouseButtonState.Pressed || Keyboard.FocusedElement is System.Windows.Controls.TextBox { Text.Length: > 0 }) return;
            open = look;
            if (!registered) registered = RegisterHotKey(IntPtr.Zero, Id, 0x4000, 0x20);
            rest.Stop();
            rest.Start();
        }
        element.MouseEnter += (_, _) => Arm();
        element.PreviewMouseMove += (_, _) => Arm();
        element.MouseLeave += (_, _) => { if (open == look) Release(); };
        element.PreviewMouseDown += (_, _) => { if (open == look) Release(); };
        element.Unloaded += (_, _) => { if (open == look) Release(); };
    }

    internal void Release()
    {
        rest.Stop();
        open = null;
        if (registered) UnregisterHotKey(IntPtr.Zero, Id);
        registered = false;
    }

    private void Message(ref MSG message, ref bool handled)
    {
        if (message.message != 0x312 || message.wParam.ToInt64() != Id || message.hwnd != IntPtr.Zero) return;
        handled = true;
        var look = open;
        Release();
        look?.Invoke();
    }

    public void Dispose() { Release(); ComponentDispatcher.ThreadFilterMessage -= Message; }

    [DllImport("user32.dll", SetLastError = true)] private static extern bool RegisterHotKey(IntPtr window, int id, uint modifiers, uint key);
    [DllImport("user32.dll")] private static extern bool UnregisterHotKey(IntPtr window, int id);
}
