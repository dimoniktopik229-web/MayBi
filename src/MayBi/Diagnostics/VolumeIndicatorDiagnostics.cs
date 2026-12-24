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
        string originalStyle = settings.VolumeIndicatorStyle, originalEdge = settings.DockEdge, originalPreset = settings.Preset;
        string originalAccent = settings.Accent, originalCollapsed = settings.CollapsedBackground;
        var originalSurfaceAccents = ThemePalette.NormalizeOverrides(settings.SurfaceAccents);
        bool? originalSameColor = settings.CollapsedSameColor;
        bool originalReactive = settings.ReactiveFeedback, originalVolume = settings.VolumeFeedback;
        bool originalBrightness = settings.BrightnessFeedback, originalMotion = settings.ReduceMotion;
        bool originalMaximized = settings.HideMaximized, originalFullscreen = settings.HideFullscreen;
        bool originalTucked = settings.AlwaysTucked;
        double originalTop = settings.Top, originalHorizontal = settings.Horizontal;
        var observations = new List<object>();
        bool capture = Environment.GetCommandLineArgs().Contains("--volume-composition");
        var screen = Forms.Screen.PrimaryScreen ?? Forms.Screen.AllScreens[0];
        double fixtureScale = Native.Scale(screen);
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
            WindowStartupLocation = WindowStartupLocation.CenterScreen,
            ShowInTaskbar = false, ShowActivated = true
        };
        Border? document = null;
        TextBlock? documentTitle = null;
        TextBlock? documentCaption = null;
        if (capture)
        {
            document = new Border { Padding = new Thickness(29, 174, 29, 20) };
            var body = new StackPanel();
            documentTitle = new TextBlock { Text = "Черновик заметки", FontSize = 26, FontWeight = FontWeights.SemiBold };
            documentCaption = new TextBlock { Text = "Тестовый редактор MayBi", FontSize = 13, Margin = new Thickness(0, 5, 0, 8) };
            editor.Margin = new Thickness(0, 12, 0, 0);
            editor.Padding = new Thickness(14, 9, 14, 9);
            editor.Height = 73;
            body.Children.Add(documentTitle);
            body.Children.Add(documentCaption);
            body.Children.Add(editor);
            document.Child = body;
            fixture.WindowStyle = WindowStyle.None;
            fixture.ResizeMode = ResizeMode.NoResize;
            fixture.WindowStartupLocation = WindowStartupLocation.Manual;
            fixture.Topmost = true;
            fixture.Width = Math.Min(760, (screen.WorkingArea.Width - 40) / fixtureScale);
            fixture.Height = 342;
            fixture.Content = document;
        }
        else
            fixture.Content = editor;
        void UseColors(string background, string accent)
        {
            settings.CollapsedSameColor = false;
            settings.CollapsedBackground = background;
            ThemePalette.SetLegacyAccent(settings, accent);
            app.ChangeSettings();
        }
        void ColorDocument(bool light)
        {
            if (document == null || documentTitle == null || documentCaption == null) return;
            document.Background = UI.Brush(light ? "#E9F0F3" : "#20252D");
            documentTitle.Foreground = UI.Brush(light ? "#172B38" : "#EBEFF2");
            documentCaption.Foreground = UI.Brush(light ? "#486375" : "#9EA9BA");
            editor.Background = UI.Brush(light ? "#F8FBFC" : "#2C333D");
            editor.Foreground = documentTitle.Foreground;
            editor.BorderBrush = UI.Brush(light ? "#AFBFC9" : "#495568");
        }
        try
        {
            settings.DockEdge = "Top";
            if (capture)
            {
                settings.Preset = "iPhone";
                settings.Top = 125;
                settings.Horizontal = 50;
                ColorDocument(false);
            }
            settings.ReactiveFeedback = settings.VolumeFeedback = settings.BrightnessFeedback = true;
            settings.VolumeInIsland = false;
            settings.ReduceMotion = true;
            settings.HideMaximized = settings.HideFullscreen = settings.AlwaysTucked = false;
            app.ChangeSettings();
            if (island.UserHidden) island.ToggleVisibility();
            island.Show(); island.Collapse();
            fixture.Show();
            if (capture)
            {
                var placement = screen.WorkingArea;
                Native.SetWindowPos(new WindowInteropHelper(fixture).Handle, IntPtr.Zero,
                    placement.Left + (placement.Width - (int)Math.Round(fixture.Width * fixtureScale)) / 2,
                    placement.Top + (int)Math.Round(90 * fixtureScale), 0, 0, 0x0015);
                Native.SetWindowPos(new WindowInteropHelper(island).Handle, new IntPtr(-1), 0, 0, 0, 0, 0x0013);
            }
            fixture.Activate(); editor.Focus(); editor.Select(13, 5);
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
                ColorDocument(false);
                UseColors("#292622", "#F2D5AE");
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
                    var displayScreen = Forms.Screen.FromHandle(window.Handle);
                    double scale = Native.Scale(displayScreen);
                    var size = VolumeIndicatorVisual.SizeFor(style);
                    var actual = new Rect(native.Left, native.Top, Math.Max(0, native.Right - native.Left), Math.Max(0, native.Bottom - native.Top));
                    var bounds = displayScreen.Bounds;
                    var display = new Rect(bounds.Left, bounds.Top, bounds.Width, bounds.Height);
                    Check($"{style} native bounds fit {displayScreen.DeviceName}", hasBounds && display.Contains(actual));
                    Check($"{style} native size matches DPI on {displayScreen.DeviceName}", hasBounds && actual.Width == Math.Ceiling(size.Width * scale) && actual.Height == Math.Ceiling(size.Height * scale));
                    Check($"{style} native HWND rejects activation and pointer input on {displayScreen.DeviceName}",
                        (Native.GetWindowLong(window.Handle, -20) & (0x08000000 | 0x20 | 0x80)) == (0x08000000 | 0x20 | 0x80) && !window.ShowActivated && !window.Focusable);
                    seen.Add(displayScreen.DeviceName);
                    observations.Add(new { style, display = displayScreen.DeviceName, scale, handle = window.Handle.ToInt64(), x = actual.X, y = actual.Y, width = actual.Width, height = actual.Height });
                }
                Check(style + " uses distinct windows for distinct displays", seen.Count == Forms.Screen.AllScreens.Length);
                SaveVisual(new VolumeIndicatorVisual(style, .58, false), Path.Combine(directory, "native-volume-" + style.ToLowerInvariant() + ".png"));
                var primary = displays?.Windows.SingleOrDefault(window => Forms.Screen.FromHandle(window.Handle).DeviceName == screen.DeviceName);
                IntPtr originalHandle = primary?.Handle ?? IntPtr.Zero;
                Check(style + " is above the editor in Windows Z-order", originalHandle != IntPtr.Zero &&
                    VolumeCompositionCapture.IsAbove(originalHandle, fixtureHandle));
                if (capture && originalHandle != IntPtr.Zero)
                    Check(style + " is visible in the composed dark frame",
                        VolumeCompositionCapture.Save(fixtureHandle, originalHandle, directory, style + "-dark"));
                if (style == "Seam" && Environment.GetCommandLineArgs().Contains("--volume-focus-uia"))
                {
                    var activeMarker = Path.Combine(directory, "volume-focus-active");
                    var read = Path.Combine(directory, "volume-focus-read");
                    File.WriteAllText(activeMarker, originalHandle.ToInt64().ToString());
                    for (int attempt = 0; attempt < 36 && !File.Exists(read); attempt++)
                    {
                        island.DiagnosticFeedFeedback(false, 58);
                        await Task.Delay(220);
                    }
                    Check("WinApp inspected the editor while the HUD was shown", File.Exists(read) && FocusRetained());
                }

                ColorDocument(true);
                UseColors("#C5E1EB", "#176787");
                await Task.Delay(150);
                Check(style + " updates both colors on the same visible native window", primary is { IsVisible: true } &&
                    primary.Handle == originalHandle && primary.Palette is { } updated &&
                    updated.Background == Color.FromRgb(197, 225, 235) && updated.Accent == Color.FromRgb(23, 103, 135));
                Check(style + " preserves focus and selection through a live palette change",
                    FocusRetained() && editor.SelectionStart == 13 && editor.SelectionLength == 5);
                if (capture && originalHandle != IntPtr.Zero)
                    Check(style + " is visible in the composed light frame",
                        VolumeCompositionCapture.Save(fixtureHandle, originalHandle, directory, style + "-light"));
            }

            island.DiagnosticFeedFeedback(false, 100);
            Check("100% is visible without expanding the island", !island.IsExpanded &&
                island.DiagnosticVolumeIndicators is { Label: "100%", VisibleCount: > 0 });
            island.DiagnosticFeedFeedback(false, 0);
            Check("0% is visible without expanding the island", !island.IsExpanded &&
                island.DiagnosticVolumeIndicators is { Label: "0%", VisibleCount: > 0 });
            island.DiagnosticFeedFeedback(false, 71, true);
            await Task.Delay(80);
            Check("mute reports zero without altering synthetic source level", island.DiagnosticVolumeIndicators?.Label == "0%");
            SaveVisual(new VolumeIndicatorVisual("Wave", .71, true), Path.Combine(directory, "native-volume-muted.png"));
            island.DiagnosticFeedFeedback(true, 42);
            await Task.Delay(80);
            Check("brightness keeps its own header feedback", island.HeaderLabel.Text.Contains("42%"));
            Check("brightness does not replace or unmute volume HUD", island.DiagnosticVolumeIndicators?.Label == "0%" && island.DiagnosticVolumeIndicators.VisibleCount == Forms.Screen.AllScreens.Length);
            Check("brightness and mute preserve external editor focus", FocusRetained());

            island.DiagnosticFeedFeedback(false, 36);
            var repeated = island.DiagnosticVolumeIndicators?.Windows.Select(window => window.Handle).ToArray();
            await Task.Delay(950);
            island.DiagnosticFeedFeedback(false, 56);
            await Task.Delay(1160);
            Check("repeated feedback refreshes the timeout on the same windows", repeated != null &&
                island.DiagnosticVolumeIndicators is { Label: "56%", VisibleCount: > 0 } live &&
                live.Windows.Select(window => window.Handle).SequenceEqual(repeated) && FocusRetained());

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
            ThemePalette.SetLegacyAccent(settings, "#AAE1F5");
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
            settings.VolumeIndicatorStyle = originalStyle; settings.DockEdge = originalEdge; settings.Preset = originalPreset;
            settings.CollapsedSameColor = originalSameColor; settings.CollapsedBackground = originalCollapsed; settings.Accent = originalAccent; settings.SurfaceAccents = originalSurfaceAccents;
            settings.ReactiveFeedback = originalReactive; settings.VolumeFeedback = originalVolume;
            settings.BrightnessFeedback = originalBrightness; settings.ReduceMotion = originalMotion;
            settings.HideMaximized = originalMaximized; settings.HideFullscreen = originalFullscreen;
            settings.AlwaysTucked = originalTucked;
            settings.Top = originalTop; settings.Horizontal = originalHorizontal;
            app.ChangeSettings();
            File.WriteAllText(Path.Combine(directory, "volume-native-bounds.json"), JsonSerializer.Serialize(observations, new JsonSerializerOptions { WriteIndented = true }));
            File.WriteAllText(Path.Combine(directory, "volume-indicators-notes.txt"),
                "Изолированный профиль; синтетическая громкость и яркость. Фокус проверяется только на собственном тестовом окне. " +
                "Системные клавиши не отправлялись, реальная громкость не менялась. PNG — рендеринг общего WPF-компонента при 100% масштабе; " +
                "кадры *-dark и *-light показывают итоговую композицию в границах синтетического окна. " +
                "Нативные размеры и стили HWND проверяются на подключённых экранах. Физическое отключение мониторов и другие значения DPI не эмулируются; " +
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
