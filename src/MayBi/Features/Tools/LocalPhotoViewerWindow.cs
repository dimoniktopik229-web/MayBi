using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

internal sealed class LocalPhotoViewerWindow : StableWindow
{
    internal const int MaximumDecodeEdge = 4096;
    private static readonly string[] Extensions = [".jpg", ".jpeg", ".png", ".bmp", ".gif", ".tif", ".tiff", ".webp"];
    internal static bool IsSupportedImage(string path) => Extensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);
    internal static double FitScale(int width, int height, double viewportWidth, double viewportHeight)
        => Math.Clamp(Math.Min(viewportWidth / Math.Max(1, width), viewportHeight / Math.Max(1, height)), .01, 1);
    private readonly System.Threading.SemaphoreSlim decodeGate = new(1, 1);
    private readonly Image preview = new() { Stretch = Stretch.Fill, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
    private readonly ScrollViewer viewport = new() { HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    private readonly TextBlock status;
    private readonly TextBlock name;
    private string[] files;
    private int index, originalWidth, originalHeight, rotation, generation;
    private double scale = 1;
    private bool fit = true, closed;
    internal string CurrentPath => files[index];
    internal double ZoomScale => scale;
    internal int RotationDegrees => rotation;
    internal bool HasImage => preview.Source != null;

    internal LocalPhotoViewerWindow(string path, Settings? preferences = null)
    {
        if (!LocalMiniPlayerWindow.IsLocalFile(path) || !IsSupportedImage(path)) throw new ArgumentException(Localization.Text("Choose a local image file."));
        path = Path.GetFullPath(path);
        files = [path];
        try
        {
            // Bound directory enumeration as well as decoder memory. Always retain the explicitly chosen file.
            files = Directory.EnumerateFiles(Path.GetDirectoryName(path)!).Take(5000).Where(IsSupportedImage)
                .Append(path).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(p => p, StringComparer.OrdinalIgnoreCase).ToArray();
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        index = Array.FindIndex(files, p => string.Equals(p, path, StringComparison.OrdinalIgnoreCase));
        Title = Localization.Text("MayBi photo viewer"); Width = 900; Height = 680; MinWidth = 380; MinHeight = 300;
        Background = UI.Brush("#101115"); ShowInTaskbar = true; Topmost = preferences?.LocalMediaKeepOnTop ?? false;
        var root = new DockPanel();
        var controls = new StackPanel();
        var shell = new Border { Background = UI.Brush("#202228"), Padding = new(12, 9, 12, 10), Child = controls };
        DockPanel.SetDock(shell, Dock.Bottom); root.Children.Add(shell);
        var disclosure = new LocalMediaDisclosure(root, shell, preferences?.LocalMediaStartExpanded ?? false);
        name = UI.Text("", 14, Brushes.White); name.TextTrimming = TextTrimming.CharacterEllipsis; name.TextWrapping = TextWrapping.NoWrap; controls.Children.Add(name);
        status = UI.Text("", 11, UI.Brush("#C4CAD4")); controls.Children.Add(status);
        var buttons = new WrapPanel(); controls.Children.Add(buttons);
        buttons.Children.Add(UI.CaptionButton("Previous image", () => Navigate(-1)));
        buttons.Children.Add(UI.CaptionButton("Next image", () => Navigate(1)));
        buttons.Children.Add(UI.CaptionButton("Fit", () => { fit = true; RefreshScale(); }));
        buttons.Children.Add(UI.CaptionButton("100%", () => { fit = false; scale = 1; RefreshScale(); }));
        buttons.Children.Add(UI.CaptionButton("Zoom out", () => Zoom(1 / 1.2)));
        buttons.Children.Add(UI.CaptionButton("Zoom in", () => Zoom(1.2)));
        buttons.Children.Add(UI.CaptionButton("Rotate image", () => { rotation = (rotation + 90) % 360; RefreshScale(); }));
        var pin = new CheckBox { Content = Localization.Text("Keep on top"), Foreground = Brushes.White, Margin = new(8, 6, 4, 4), IsChecked = Topmost };
        pin.Click += (_, _) => Topmost = pin.IsChecked == true; buttons.Children.Add(pin);
        viewport.Content = preview; root.Children.Add(viewport); Content = root;
        viewport.SizeChanged += (_, _) => { if (fit) RefreshScale(); };
        DpiChanged += (_, _) => Dispatcher.BeginInvoke(RefreshScale);
        viewport.PreviewMouseWheel += (_, e) => { Zoom(e.Delta > 0 ? 1.2 : 1 / 1.2); e.Handled = true; };
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.T && Keyboard.Modifiers == ModifierKeys.Control)
            { disclosure.SetExpanded(!disclosure.Expanded); e.Handled = true; }
            else if (e.Key == Key.Left) { Navigate(-1); e.Handled = true; }
            else if (e.Key == Key.Right) { Navigate(1); e.Handled = true; }
            else if (e.Key == Key.Escape) Close();
        };
        Closed += (_, _) => { closed = true; generation++; preview.Source = null; viewport.Content = null; Content = null; };
        Loaded += async (_, _) => await LoadImage();
    }

    private async void Navigate(int direction)
    {
        if (files.Length <= 1 || closed) return;
        index = (index + direction + files.Length) % files.Length;
        await LoadImage();
    }

    private async Task LoadImage()
    {
        int request = ++generation;
        string path = CurrentPath;
        name.Text = Path.GetFileName(path); name.ToolTip = path;
        Title = Localization.Text("MayBi photo viewer") + " · " + Path.GetFileName(path);
        status.Text = Localization.Text("Opening image…"); preview.Source = null; rotation = 0; fit = true;
        try
        {
            await decodeGate.WaitAsync();
            (BitmapSource Source, int Width, int Height) loaded;
            try
            {
                if (closed || request != generation) return;
                loaded = await Task.Run(() => Decode(path));
            }
            finally { decodeGate.Release(); }
            if (closed || request != generation) return;
            originalWidth = loaded.Width; originalHeight = loaded.Height; preview.Source = loaded.Source;
            RefreshScale();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException or System.Runtime.InteropServices.COMException or InvalidOperationException or System.Security.SecurityException or FileFormatException or FormatException or OutOfMemoryException or InvalidDataException or OverflowException)
        {
            if (closed || request != generation) return;
            originalWidth = originalHeight = 0; preview.Source = null;
            status.Text = Localization.Text("Image unavailable. The file may be missing, damaged, or unsupported.");
        }
    }

    private static (BitmapSource Source, int Width, int Height) Decode(string path)
    {
        if (!LocalMiniPlayerWindow.IsLocalFile(path)) throw new IOException();
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        if (stream.Length > 128L * 1024 * 1024) throw new NotSupportedException();
        var decoder = BitmapDecoder.Create(stream, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None);
        int width = decoder.Frames[0].PixelWidth, height = decoder.Frames[0].PixelHeight;
        if (width <= 0 || height <= 0 || width > 100000 || height > 100000 || (long)width * height > 1_000_000_000) throw new NotSupportedException();
        stream.Position = 0;
        var bitmap = new BitmapImage(); bitmap.BeginInit(); bitmap.CacheOption = BitmapCacheOption.OnLoad;
        bitmap.StreamSource = stream;
        if (width >= height) bitmap.DecodePixelWidth = Math.Min(width, MaximumDecodeEdge);
        else bitmap.DecodePixelHeight = Math.Min(height, MaximumDecodeEdge);
        bitmap.EndInit(); bitmap.Freeze();
        return (bitmap, width, height);
    }

    private void Zoom(double factor)
    {
        if (!HasImage) return;
        fit = false; scale = Math.Clamp(scale * factor, .01, 8); RefreshScale();
    }

    private void RefreshScale()
    {
        if (!HasImage) return;
        var dpi = VisualTreeHelper.GetDpi(preview);
        bool sideways = rotation % 180 != 0;
        if (fit) scale = FitScale(sideways ? originalHeight : originalWidth, sideways ? originalWidth : originalHeight,
            Math.Max(1, viewport.ActualWidth - 20) * dpi.DpiScaleX, Math.Max(1, viewport.ActualHeight - 20) * dpi.DpiScaleY);
        preview.LayoutTransform = new RotateTransform(rotation);
        preview.Width = originalWidth * scale / dpi.DpiScaleX;
        preview.Height = originalHeight * scale / dpi.DpiScaleY;
        status.Text = $"{index + 1} / {files.Length} · {originalWidth} × {originalHeight} · {scale:P0}" + " · " + Localization.Text("Wheel to zoom · Arrow keys to browse");
    }
}

