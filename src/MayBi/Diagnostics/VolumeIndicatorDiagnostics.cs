using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Forms = System.Windows.Forms;

namespace MayBi;

// Synthetic feedback only: this suite never sends system keys or changes endpoint volume.
internal static class VolumeIndicatorDiagnostics
{
    internal static async Task Run(App app, OverlayWindow island, string directory, Action<string, bool> check)
    {
        if (!Environment.GetCommandLineArgs().Contains("--isolated-diagnostics"))
            throw new InvalidOperationException("Volume indicator fixtures require --isolated-diagnostics.");
        Directory.CreateDirectory(directory);
        void Check(string name, bool pass) => check("Volume indicators: " + name, pass);
        AudioFeedbackTests.Run(Check);
        var settings = app.Settings;
        string originalStyle = settings.VolumeIndicatorStyle, originalEdge = settings.DockEdge;
        string originalAccent = settings.Accent, originalCollapsed = settings.CollapsedBackground;
        bool? originalSameColor = settings.CollapsedSameColor;
        bool originalReactive = settings.ReactiveFeedback, originalVolume = settings.VolumeFeedback;
        bool originalBrightness = settings.BrightnessFeedback, originalMotion = settings.ReduceMotion;
        bool originalMaximized = settings.HideMaximized, originalFullscreen = settings.HideFullscreen;
        bool originalTucked = settings.AlwaysTucked;
        var observations = new List<object>();
        var editor = new TextBox
        {
            Text = "Синтетический текст: проверка сохранения фокуса.",
            FontSize = 18, TextWrapping = TextWrapping.Wrap, AcceptsReturn = true,
            Margin = new Thickness(20), Background = Brushes.White, Foreground = Brushes.Black
        };
        AutomationProperties.SetAutomationId(editor, "volume-focus-editor");
        var fixture = new Window
        {
            Title = "MayBi · тест фокуса индикатора громкости", Width = 520, Height = 220,
            WindowStartupLocation = WindowStartupLocation.CenterScreen, Content = editor,
            ShowInTaskbar = false, ShowActivated = true
        };
        try
        {
            settings.DockEdge = "Top";
            settings.ReactiveFeedback = settings.VolumeFeedback = settings.BrightnessFeedback = true;
            settings.ReduceMotion = true;
            settings.HideMaximized = settings.HideFullscreen = settings.AlwaysTucked = false;
            app.ChangeSettings();
            if (island.UserHidden) island.ToggleVisibility();
            island.Show(); island.Collapse();
            fixture.Show(); fixture.Activate(); editor.Focus(); editor.Select(13, 5);
            await Task.Delay(160);
            IntPtr fixtureHandle = new WindowInteropHelper(fixture).Handle;
            bool FocusRetained() => Native.GetForegroundWindow() == fixtureHandle && editor.IsKeyboardFocused;
            if (Environment.GetCommandLineArgs().Contains("--volume-focus-uia"))
            {
                File.WriteAllText(Path.Combine(directory, "volume-focus-window.json"),
                    JsonSerializer.Serialize(new { ProcessId = Environment.ProcessId, Handle = fixtureHandle.ToInt64() }));
                var deadline = DateTime.UtcNow.AddSeconds(20);
                while (!FocusRetained() && DateTime.UtcNow < deadline) await Task.Delay(80);
                editor.Select(13, 5);
            }
            Check("owned synthetic editor receives initial keyboard focus", FocusRetained());

            foreach (string style in VolumeIndicatorVisual.Styles)
            {
                // Keep previous windows open while switching: catches stale native HWND dimensions.
                settings.VolumeIndicatorStyle = style;
                island.DiagnosticFeedFeedback(false, 58);
                await Task.Delay(150);
                var displays = island.DiagnosticVolumeIndicators;
                Check(style + " shows one HUD on every connected display", displays?.VisibleCount == Forms.Screen.AllScreens.Length);
                Check(style + " updates style and percentage", displays?.Style == style && displays.Label == "58%");
                Check(style + " preserves editor focus and selection", FocusRetained() && editor.SelectionStart == 13 && editor.SelectionLength == 5);
                var seen = new HashSet<string>(StringComparer.Ordinal);
                if (displays != null)
                foreach (VolumeIndicatorWindow window in displays.Windows)
                {
                    bool hasBounds = Native.GetWindowRect(window.Handle, out var native);
                    var screen = Forms.Screen.FromHandle(window.Handle);
                    double scale = Native.Scale(screen);
                    var size = VolumeIndicatorVisual.SizeFor(style);
                    var actual = new Rect(native.Left, native.Top, Math.Max(0, native.Right - native.Left), Math.Max(0, native.Bottom - native.Top));
                    var bounds = screen.Bounds;
                    var display = new Rect(bounds.Left, bounds.Top, bounds.Width, bounds.Height);
                    Check($"{style} native bounds fit {screen.DeviceName}", hasBounds && display.Contains(actual));
                    Check($"{style} native size matches DPI on {screen.DeviceName}", hasBounds && actual.Width == Math.Ceiling(size.Width * scale) && actual.Height == Math.Ceiling(size.Height * scale));
                    Check($"{style} native HWND rejects activation and pointer input on {screen.DeviceName}",
                        (Native.GetWindowLong(window.Handle, -20) & (0x08000000 | 0x20 | 0x80)) == (0x08000000 | 0x20 | 0x80) && !window.ShowActivated && !window.Focusable);
                    seen.Add(screen.DeviceName);
                    observations.Add(new { style, display = screen.DeviceName, scale, handle = window.Handle.ToInt64(), x = actual.X, y = actual.Y, width = actual.Width, height = actual.Height });
                }
                Check(style + " uses distinct windows for distinct displays", seen.Count == Forms.Screen.AllScreens.Length);
                SaveVisual(new VolumeIndicatorVisual(style, .58, false), Path.Combine(directory, "native-volume-" + style.ToLowerInvariant() + ".png"));
            }

            island.DiagnosticFeedFeedback(false, 71, true);
            await Task.Delay(80);
            Check("mute reports zero without altering synthetic source level", island.DiagnosticVolumeIndicators?.Label == "0%");
            SaveVisual(new VolumeIndicatorVisual("Wave", .71, true), Path.Combine(directory, "native-volume-muted.png"));
            island.DiagnosticFeedFeedback(true, 42);
            await Task.Delay(80);
            Check("brightness keeps its own header feedback", island.HeaderLabel.Text.Contains("42%"));
            Check("brightness does not replace or unmute volume HUD", island.DiagnosticVolumeIndicators?.Label == "0%" && island.DiagnosticVolumeIndicators.VisibleCount == Forms.Screen.AllScreens.Length);
            Check("brightness and mute preserve external editor focus", FocusRetained());

            island.DiagnosticFeedFeedback(false, 37);
            await Task.Delay(2350);
            Check("all display HUDs dismiss after the shared timeout", island.DiagnosticVolumeIndicators?.VisibleCount == 0);
            Check("dismissal preserves editor focus", FocusRetained());

            island.DiagnosticFeedFeedback(false, 63);
            await Task.Delay(60);
            island.ToggleVisibility();
            Check("manual island hide dismisses every HUD", island.UserHidden && island.DiagnosticVolumeIndicators?.VisibleCount == 0);
            island.DiagnosticFeedFeedback(false, 82);
            Check("manual hide prevents feedback from reopening", island.DiagnosticVolumeIndicators?.VisibleCount == 0);
            island.ToggleVisibility();

            settings.VolumeFeedback = false;
            island.DiagnosticFeedFeedback(false, 88);
            Check("disabled volume feedback leaves all HUDs closed", island.DiagnosticVolumeIndicators?.VisibleCount == 0);
            settings.VolumeFeedback = true;
            settings.ReactiveFeedback = false;
            island.DiagnosticFeedFeedback(false, 88);
            Check("disabled reactive feedback leaves all HUDs closed", island.DiagnosticVolumeIndicators?.VisibleCount == 0);
            settings.ReactiveFeedback = true;
            island.DiagnosticFeedFeedback(false, 88);
            Check("enabled feedback can reopen after suppression", island.DiagnosticVolumeIndicators?.VisibleCount == Forms.Screen.AllScreens.Length);
            settings.CollapsedSameColor = false;
            settings.CollapsedBackground = "#234D5A";
            settings.Accent = "#AAE1F5";
            app.ChangeSettings();
            var active = island.DiagnosticVolumeIndicators;
            Check("visible indicators update with the island background and accent", active?.VisibleCount == Forms.Screen.AllScreens.Length &&
                active.Windows.All(window => window.Palette == new VolumeIndicatorPalette(Color.FromRgb(35,77,90),Color.FromRgb(170,225,245))));
            SaveVisual(new VolumeIndicatorVisual("Wave", .88, false, VolumeIndicatorPalette.For(settings)), Path.Combine(directory, "native-volume-island-colors.png"));
            settings.VolumeFeedback = false;
            app.ChangeSettings();
            Check("turning off volume feedback dismisses existing HUDs", active?.VisibleCount == 0);

            var lifecycle = new VolumeIndicatorDisplays();
            lifecycle.Show(settings, .45, false, null, VolumeIndicatorPalette.For(settings));
            var retiredWindows = lifecycle.Windows.ToArray();
            var retiredHandles = retiredWindows.Select(window => window.Handle).ToArray();
            lifecycle.Dispose();
            Check("disposing indicators destroys every owned HWND and clears its handle",
                retiredWindows.All(window => window.Handle == IntPtr.Zero) &&
                retiredHandles.All(handle => handle != IntPtr.Zero && !Native.GetWindowRect(handle, out _)));
            lifecycle.Show(settings, .62, false, null, VolumeIndicatorPalette.For(settings));
            Check("a disposed indicator owner cannot recreate windows", lifecycle.Windows.Count == 0 && lifecycle.VisibleCount == 0);
            lifecycle.Dispose();
            Check("indicator disposal and rejected late updates preserve editor focus", FocusRetained());
        }
        finally
        {
            fixture.Close();
            settings.VolumeIndicatorStyle = originalStyle; settings.DockEdge = originalEdge;
            settings.CollapsedSameColor = originalSameColor; settings.CollapsedBackground = originalCollapsed; settings.Accent = originalAccent;
            settings.ReactiveFeedback = originalReactive; settings.VolumeFeedback = originalVolume;
            settings.BrightnessFeedback = originalBrightness; settings.ReduceMotion = originalMotion;
            settings.HideMaximized = originalMaximized; settings.HideFullscreen = originalFullscreen;
            settings.AlwaysTucked = originalTucked;
            app.ChangeSettings();
            File.WriteAllText(Path.Combine(directory, "volume-native-bounds.json"), JsonSerializer.Serialize(observations, new JsonSerializerOptions { WriteIndented = true }));
            File.WriteAllText(Path.Combine(directory, "volume-indicators-notes.txt"),
                "Изолированный профиль; синтетическая громкость и яркость. Фокус проверяется только на собственном тестовом окне. " +
                "Системные клавиши не отправлялись, реальная громкость не менялась. PNG — рендеринг общего WPF-компонента при 100% масштабе; " +
                "нативные размеры и стили HWND проверяются отдельно на подключённых экранах. Физическое отключение мониторов и другие значения DPI не эмулируются; " +
                "расчёт размещения на отрицательных координатах и DPI 100/125/150/200% проверяется чистыми тестами.");
        }
    }

    private static void SaveVisual(VolumeIndicatorVisual visual, string path)
    {
        var frame = new Border { Padding = new Thickness(16), Background = new SolidColorBrush(Color.FromRgb(49, 50, 50)), Child = visual };
        frame.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        frame.Arrange(new Rect(frame.DesiredSize)); frame.UpdateLayout();
        var image = new RenderTargetBitmap((int)Math.Ceiling(frame.ActualWidth), (int)Math.Ceiling(frame.ActualHeight), 96, 96, PixelFormats.Pbgra32);
        image.Render(frame);
        var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(image));
        using var file = File.Create(path); encoder.Save(file);
    }
}
