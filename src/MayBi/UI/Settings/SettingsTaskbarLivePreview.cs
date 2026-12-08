using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

public sealed partial class SettingsWindow
{
    private static readonly object taskbarPreviewLock = new();
    private static Task<(string Status, BitmapSource? Image)>? taskbarPreviewRead;

    private static FrameworkElement TaskbarLivePreview(App? runtime, bool hidden)
    {
        var body = WindowsSpecimenBody("screen", "Original Windows taskbars");
        var status = GeneralCaption("", 11, SettingsTheme.Quiet);
        Accessibility.Live(status);
        body.Children.Add(status);

        var image = new Image { MaxHeight = 112, Stretch = Stretch.Uniform, Visibility = Visibility.Collapsed };
        AutomationProperties.SetName(image, Localization.Text("Original Windows taskbars"));
        AutomationProperties.SetAutomationId(image, "windows-taskbar-current-image");
        body.Children.Add(image);

        var surface = WindowsSpecimen(body);
        AutomationProperties.SetAutomationId(surface, "windows-taskbar-current-preview");
        if (runtime is not { DiagnosticMode: false } app)
        {
            Accessibility.Announce(status, Localization.Text(hidden ? "Hidden taskbars" : "Preview unavailable"));
            return surface;
        }

        CancellationTokenSource? pending = null;
        surface.Loaded += async (_, _) =>
        {
            if (pending != null) return;
            using var request = new CancellationTokenSource();
            pending = request;
            try
            {
                Task<(string Status, BitmapSource? Image)> capture;
                lock (taskbarPreviewLock)
                {
                    // A timed-out PrintWindow call can still be running. Reuse it until it finishes.
                    capture = taskbarPreviewRead ??= Task.Run(() =>
                    {
                        try { return ReadCurrentTaskbar(); }
                        finally
                        {
                            lock (taskbarPreviewLock) taskbarPreviewRead = null;
                        }
                    });
                }

                var result = await capture.WaitAsync(TimeSpan.FromSeconds(2), request.Token);
                if (request.IsCancellationRequested) return;
                Accessibility.Announce(status, Localization.Text(result.Status));
                image.Source = result.Image;
                image.Visibility = result.Image != null ? Visibility.Visible : Visibility.Collapsed;
            }
            catch (OperationCanceledException) when (request.IsCancellationRequested) { }
            catch (TimeoutException)
            {
                if (!request.IsCancellationRequested)
                    Accessibility.Announce(status, Localization.Text("Preview unavailable"));
            }
            catch (Exception error)
            {
                app.Store.Log(error);
                if (!request.IsCancellationRequested)
                    Accessibility.Announce(status, Localization.Text("Preview unavailable"));
            }
            finally
            {
                if (ReferenceEquals(pending, request)) pending = null;
            }
        };
        surface.Unloaded += (_, _) =>
        {
            pending?.Cancel();
            pending = null;
            image.Source = null;
            image.Visibility = Visibility.Collapsed;
        };
        return surface;
    }

    private static (string Status, BitmapSource? Image) ReadCurrentTaskbar()
    {
        var shell = new NativeTaskbarWindows();
        var taskbar = shell.Capture().FirstOrDefault(window => window.ClassName == "Shell_TrayWnd");
        if (taskbar.Handle == IntPtr.Zero) return ("Preview unavailable", null);
        if (!taskbar.Visible) return ("Hidden taskbars", null);
        if (!Native.GetWindowRect(taskbar.Handle, out var bounds)) return ("Preview unavailable", null);

        int width = bounds.Right - bounds.Left;
        int height = bounds.Bottom - bounds.Top;
        if (width < 8 || height < 8 || (long)width * height > 2_097_152)
            return ("Preview unavailable", null);
        var area = new System.Drawing.Rectangle(bounds.Left, bounds.Top, width, height);
        if (!System.Windows.Forms.Screen.AllScreens.Any(screen =>
            System.Drawing.Rectangle.Intersect(screen.Bounds, area) is { Width: >= 8, Height: >= 8 }))
            return ("Hidden taskbars", null);

        try
        {
            var image = ScreenshotImage.CaptureWindow(taskbar.Handle);
            if (shell.IsCurrent(taskbar) && HasTaskbarPixels(image)) return ("Visible taskbars", image);
        }
        catch (Exception error) when (error is InvalidOperationException or ArgumentException or ExternalException)
        {
            return ("Preview unavailable", null);
        }
        return ("Preview unavailable", null);
    }

    private static bool HasTaskbarPixels(BitmapSource image)
    {
        // PrintWindow can report success for a blank compositor surface.
        var pixels = new FormatConvertedBitmap(image, PixelFormats.Bgr32, null, 0);
        var row = new int[image.PixelWidth];
        for (int sample = 0; sample < 5; sample++)
        {
            int y = sample * (image.PixelHeight - 1) / 4;
            pixels.CopyPixels(new Int32Rect(0, y, image.PixelWidth, 1), row, image.PixelWidth * sizeof(int), 0);
            int first = row[0] & 0x00ffffff;
            if (Array.Exists(row, color => (color & 0x00ffffff) != first)) return true;
        }
        return false;
    }
}
