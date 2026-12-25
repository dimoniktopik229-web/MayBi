using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace MayBi;

public sealed partial class SettingsWindow
{
    private sealed class WallpaperManagerPreview
    {
        private readonly double frameRadius;
        // The lock screen page fills the width like every other preview; the picture is cropped to fit.
        internal bool Wide { get; init; }
        private static readonly Brush Glass = UI.Brush("#CA171F2B");
        private static readonly Brush GlassLine = UI.Brush("#49F2F7FF");
        private static readonly FontFamily ShellFont = new("Segoe UI Variable, Segoe UI");
        private readonly Grid screen = new() { Background = SettingsTheme.Void, ClipToBounds = true };
        private readonly Grid chrome = new() { IsHitTestVisible = false };
        private readonly Canvas desktop = new() { ClipToBounds = true, IsHitTestVisible = false };
        private readonly Viewbox desktopShell;
        private readonly Image wallpaper;
        private readonly Grid locked = new();
        // MayBi's own lock screen draws its clock itself; the Windows-like one steps aside.
        private readonly Viewbox own = new() { Stretch = Stretch.Uniform, IsHitTestVisible = false, Visibility = Visibility.Collapsed };
        private string ownKey = "";
        private readonly StackPanel clock;
        private readonly StackPanel widgets;
        private readonly Grid signIn;
        private readonly TextBlock lockTime = Label("", 68);
        private readonly TextBlock lockDate = Label("", 20);
        private readonly TextBlock calendarDate = Label("", 13);
        private WallpaperMonitor? desiredDesktop;
        private WallpaperMonitor? loadedDesktop;
        private CancellationTokenSource? desktopRequest;
        private readonly Func<WallpaperMonitor, CancellationToken, Task<DesktopPreviewLayer[]>>? desktopFixture;
        private double ratio = 16d / 9;
        private double centeredDisplayWidth;
        private readonly ScaleTransform centerScale = new();

        internal Grid View { get; } = new() { Height = 185 };
        internal double HeightLimit { get; set; } = 300;

        internal WallpaperManagerPreview(Image image, Border shade, TextBlock empty,
            Func<WallpaperMonitor, CancellationToken, Task<DesktopPreviewLayer[]>>? desktopFixture = null, double frameRadius = 10)
        {
            this.frameRadius = frameRadius;
            wallpaper = image;
            this.desktopFixture = desktopFixture;
            AutomationProperties.SetAutomationId(screen, "wallpaper-preview:surface");
            AutomationProperties.SetAutomationId(desktop, "wallpaper-preview:desktop");
            screen.HorizontalAlignment = HorizontalAlignment.Center;
            screen.VerticalAlignment = VerticalAlignment.Center;
            View.Children.Add(screen);
            screen.Children.Add(image);
            screen.Children.Add(shade);
            empty.HorizontalAlignment = HorizontalAlignment.Center;
            empty.VerticalAlignment = VerticalAlignment.Center;
            empty.TextAlignment = TextAlignment.Center;
            empty.Margin = new(10);
            empty.Foreground = Brushes.White;
            screen.Children.Add(empty);
            desktopShell = new Viewbox { Child = desktop, Stretch = Stretch.Uniform, IsHitTestVisible = false, Visibility = Visibility.Collapsed };
            screen.Children.Add(desktopShell);
            var shell = new Viewbox { Child = chrome, Stretch = Stretch.Uniform, IsHitTestVisible = false };
            screen.Children.Add(shell);
            screen.Children.Add(new Border
            {
                BorderBrush = GlassLine, BorderThickness = new(1), CornerRadius = new(frameRadius), IsHitTestVisible = false
            });
            chrome.Children.Add(locked);
            screen.Children.Insert(screen.Children.IndexOf(shell), own);

            lockTime.FontWeight = FontWeights.SemiBold;
            lockTime.Effect = TextShadow();
            lockDate.Effect = TextShadow();
            clock = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top };
            clock.Children.Add(lockTime);
            clock.Children.Add(lockDate);
            AutomationProperties.SetAutomationId(clock, "wallpaper-preview:lock-clock");
            locked.Children.Add(clock);

            widgets = new StackPanel
            {
                Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Bottom, Margin = new(0, 0, 0, 43)
            };
            widgets.Children.Add(Widget("Weather", "weather", Label("19 °C", 15)));
            widgets.Children.Add(Widget("Calendar", "calendar", calendarDate));
            AutomationProperties.SetAutomationId(widgets, "wallpaper-preview:lock-widgets");
            locked.Children.Add(widgets);
            signIn = SignIn();
            AutomationProperties.SetAutomationId(signIn, "wallpaper-preview:sign-in");
            locked.Children.Add(signIn);
            var status = GlassPanel(StatusIcons(), 10, new(7, 5, 7, 5));
            status.HorizontalAlignment = HorizontalAlignment.Right;
            status.VerticalAlignment = VerticalAlignment.Bottom;
            status.Margin = new(0, 0, 15, 12);
            locked.Children.Add(status);

            chrome.Visibility = Visibility.Collapsed;
            View.SizeChanged += (_, _) => Arrange();
            View.Loaded += (_, _) => RefreshDesktop();
            View.IsVisibleChanged += (_, _) => RefreshDesktop();
            View.Unloaded += (_, _) => StopDesktop();
        }

        internal void Arrange()
        {
            if (View.ActualWidth <= 0) return;
            double width = Wide ? View.ActualWidth : Math.Min(View.ActualWidth, HeightLimit * ratio);
            double height = Wide ? HeightLimit : width / ratio;
            if (centeredDisplayWidth > 0)
                centerScale.ScaleX = centerScale.ScaleY = width / centeredDisplayWidth;
            if (Math.Abs(screen.Width - width) < .01 && Math.Abs(screen.Height - height) < .01) return;

            // Keep a full monitor visible and scale its controls along with it.
            // A short design side of 360 keeps portrait and ultrawide layouts usable.
            double scale = Math.Min(width, height) / 360;
            chrome.Width = width / scale;
            chrome.Height = height / scale;
            clock.Margin = new(0, chrome.Height * .13, 0, 0);
            screen.Width = width;
            screen.Height = height;
            screen.Clip = new RectangleGeometry(new Rect(0, 0, width, height), frameRadius, frameRadius);
            View.Height = height;
            FitOwnClock();
        }

        // The face is laid out in the preview's own shape, so nothing on it is cut off.
        private void FitOwnClock()
        {
            if (own.Child is not FrameworkElement face || !(screen.Width > 0 && screen.Height > 0)) return;
            double shape = screen.Width / screen.Height, design = LiveLockFace.UnitWidth / LiveLockFace.UnitHeight;
            face.Width = shape > design ? LiveLockFace.UnitHeight * shape : LiveLockFace.UnitWidth;
            face.Height = shape > design ? LiveLockFace.UnitHeight : LiveLockFace.UnitWidth / shape;
        }

        internal void Update(bool lockScreen, bool showChrome, string name, string type, WallpaperMonitor? monitor = null,
            bool showLockClock = true, bool showLockWidgets = false, bool showSignIn = false, Settings? desktopSettings = null)
        {
            screen.Background=lockScreen?Brushes.Black:SettingsTheme.Void;
            ratio = monitor is { Bounds.Width: > 0, Bounds.Height: > 0 }
                ? (double)monitor.Bounds.Width / monitor.Bounds.Height : 16d / 9;
            if (!lockScreen && wallpaper.Stretch == Stretch.None && monitor is { Bounds.Width: > 0 } centered)
            {
                // Center uses the renderer's natural image size in the selected display's DIPs.
                var display = Native.MonitorFromPoint(new()
                {
                    X = centered.Bounds.Left + centered.Bounds.Width / 2,
                    Y = centered.Bounds.Top + centered.Bounds.Height / 2
                }, 0);
                double dpi = display != IntPtr.Zero && Native.GetDpiForMonitor(display, 0, out uint x, out _) == 0 && x > 0 ? x : 96;
                centeredDisplayWidth = centered.Bounds.Width * 96 / dpi;
                wallpaper.LayoutTransform = centerScale;
            }
            else if (centeredDisplayWidth > 0)
            {
                centeredDisplayWidth = 0;
                wallpaper.ClearValue(FrameworkElement.LayoutTransformProperty);
            }
            var culture = Localization.DisplayCulture;
            var now = DateTime.Now;
            lockTime.Text = now.ToString("t", culture);
            lockDate.Text = now.ToString("dddd, d MMMM", culture);
            calendarDate.Text = now.ToString("ddd, d MMM", culture);
            string destination = Localization.Text(lockScreen ? "Lock screen" : "Desktop");
            AutomationProperties.SetName(screen, string.Join(" · ",
                new[] { destination, monitor?.Name, name, type }.Where(value => !string.IsNullOrWhiteSpace(value))));
            chrome.Visibility = VisibilityFor(showChrome && lockScreen);
            desktopShell.Visibility = VisibilityFor(showChrome && !lockScreen);
            desktop.Visibility = VisibilityFor(!lockScreen);
            clock.Visibility = VisibilityFor(showLockClock && !showSignIn);
            widgets.Visibility = VisibilityFor(showLockWidgets && !showSignIn);
            signIn.Visibility = VisibilityFor(showSignIn);
            ShowOwnClock(lockScreen && showChrome && showLockClock && !showSignIn && desktopSettings is { WallpaperLiveLockEnabled: true } ? desktopSettings : null);
            desiredDesktop = showChrome && !lockScreen ? monitor : null;
            RefreshDesktop();
            Arrange();
        }

        private void ShowOwnClock(Settings? settings)
        {
            own.Visibility = VisibilityFor(settings != null);
            locked.Visibility = VisibilityFor(settings == null);
            if (settings == null) return;
            var now = DateTime.Now;
            string key = string.Join("|", settings.WallpaperLiveLockClock, settings.WallpaperLiveLockDate, settings.WallpaperLiveLockWeather,
                settings.WallpaperLiveLockMusic, settings.WallpaperLiveLockEvent, settings.WallpaperLiveLockHint, now.ToString("g"), Localization.DisplayCulture.Name);
            if (key == ownKey) return;
            ownKey = key;
            var face = new LiveLockFace(PreferenceReset.CloneOf(settings), true) { IsHitTestVisible = false };
            face.Update(LockSample(now));
            own.Child = new Grid { Children = { face } };
            FitOwnClock();
        }

        private void RefreshDesktop()
        {
            if (!View.IsLoaded || !View.IsVisible || desiredDesktop is not {} monitor ||
                monitor.Bounds.Width <= 0 || monitor.Bounds.Height <= 0)
            {
                StopDesktop();
                return;
            }
            if (loadedDesktop == monitor || Window.GetWindow(View) is not SettingsWindow owner) return;
            StopDesktop();
            loadedDesktop = monitor;
            desktop.Width = monitor.Bounds.Width;
            desktop.Height = monitor.Bounds.Height;
            if (owner.app.DiagnosticMode && desktopFixture == null) return;
            desktopRequest = new CancellationTokenSource();
            _ = LoadDesktopAsync(owner.app, monitor, desktopRequest);
        }

        private void StopDesktop()
        {
            var request = desktopRequest;
            desktopRequest = null;
            request?.Cancel();
            loadedDesktop = null;
            desktop.Children.Clear();
        }

        private async Task LoadDesktopAsync(App app, WallpaperMonitor monitor, CancellationTokenSource request)
        {
            var display = WallpaperDesktopPreview.Display(monitor);
            try
            {
                var reader = desktopFixture ?? WallpaperDesktopPreview.ReadAsync;
                var layers = await reader(monitor, request.Token);
                if (desktopRequest != request || request.IsCancellationRequested) return;
                foreach (var layer in layers) AddDesktopLayer(layer, display);
                if (!app.DiagnosticMode)
                    foreach (var layer in OpenMayBiSurfaces(app, display)) AddDesktopLayer(layer, display);
            }
            catch (OperationCanceledException) when (request.IsCancellationRequested) { }
            catch (Exception error) when (error is InvalidOperationException or System.Runtime.InteropServices.ExternalException or System.IO.IOException)
            {
                // An Explorer restart can remove the source while it is being read.
            }
            finally
            {
                if (desktopRequest == request) desktopRequest = null;
                request.Dispose();
            }
        }

        private static IEnumerable<DesktopPreviewLayer> OpenMayBiSurfaces(App app, Rect display)
        {
            foreach (Window window in app.Windows)
            {
                if (window is OverlayWindow island)
                {
                    if (island.DesktopPreviewOutline(display) is {} outline) yield return outline;
                    continue;
                }
                if (window is not (MayDockWindow or CustomWidgetWindow or MayFinderEdgeMonitoring or MayFinderFloatingPin or
                    CornerStartWindow { IsOpen: false, RevealProgress: <= .001 }) ||
                    !window.IsVisible || window.Content is not FrameworkElement element)
                    continue;
                var bounds = MayFinderWindow.ScreenBounds(element);
                if (bounds.IsEmpty || !display.IntersectsWith(bounds)) continue;
                double scale = Math.Min(1, 640 / Math.Max(element.ActualWidth, element.ActualHeight));
                var bitmap = new RenderTargetBitmap(Math.Max(1, (int)Math.Ceiling(element.ActualWidth * scale)),
                    Math.Max(1, (int)Math.Ceiling(element.ActualHeight * scale)), 96 * scale, 96 * scale, PixelFormats.Pbgra32);
                bitmap.Render(element);
                bitmap.Freeze();
                yield return new(bounds, bitmap);
            }
        }

        private void AddDesktopLayer(DesktopPreviewLayer layer, Rect display)
        {
            if (layer.Bounds.IsEmpty || !display.IntersectsWith(layer.Bounds)) return;
            FrameworkElement element;
            if (layer.Caption is {} caption)
            {
                var icon = new Grid();
                double labelHeight = Math.Min(36, layer.Bounds.Height * .45);
                icon.RowDefinitions.Add(new());
                icon.RowDefinitions.Add(new() { Height = new GridLength(labelHeight) });
                if (layer.Image != null)
                    icon.Children.Add(new Image { Source = layer.Image, Stretch = Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Center });
                var label = Label(caption, Math.Clamp(labelHeight * .51, 11, 20));
                label.TextWrapping = TextWrapping.Wrap;
                label.TextTrimming = TextTrimming.CharacterEllipsis;
                label.Effect = TextShadow();
                Grid.SetRow(label, 1);
                icon.Children.Add(label);
                element = icon;
            }
            else
            {
                if (layer.Image == null) return;
                element = new Image { Source = layer.Image, Stretch = Stretch.Fill };
            }
            element.Width = layer.Bounds.Width;
            element.Height = layer.Bounds.Height;
            Canvas.SetLeft(element, layer.Bounds.Left - display.Left);
            Canvas.SetTop(element, layer.Bounds.Top - display.Top);
            desktop.Children.Add(element);
        }

        private static StackPanel StatusIcons()
        {
            var status = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            foreach (string icon in new[] { "settings-network", "volume", "battery" })
            {
                var glyph = Icons.Create(icon, 12, Brushes.White);
                glyph.Margin = new(2, 0, 2, 0);
                glyph.VerticalAlignment = VerticalAlignment.Center;
                status.Children.Add(glyph);
            }
            return status;
        }

        private static Grid SignIn()
        {
            var preview = new Grid { Background = UI.Brush("#780B1220") };
            var user = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            var avatar = new Border
            {
                Width = 74, Height = 74, Background = UI.Brush("#56EDF4FF"), CornerRadius = new(37),
                BorderBrush = GlassLine, BorderThickness = new(1),
                Child = new Path
                {
                    Data = Geometry.Parse("M12,4 A4,4 0 1 1 11.99,4 Z M4,21 Q4,14 12,14 Q20,14 20,21 Z"),
                    Width = 37, Height = 37, Fill = Brushes.White, Stretch = Stretch.Uniform,
                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
                }
            };
            var account = Label(Localization.Text("Sample account"), 22);
            account.Margin = new(0, 9, 0, 13);
            var action = GlassPanel(Label(Localization.Text("Sign in"), 13), 6, new(21, 6, 21, 6));
            action.HorizontalAlignment = HorizontalAlignment.Center;
            user.Children.Add(avatar);
            user.Children.Add(account);
            user.Children.Add(action);
            preview.Children.Add(user);
            return preview;
        }

        private static Border Widget(string title, string icon, TextBlock value)
        {
            var text = new StackPanel { Margin = new(8, 0, 0, 0) };
            var heading = Label(Localization.Text(title), 11);
            heading.Foreground = UI.Brush("#D5E2F2");
            heading.TextAlignment = value.TextAlignment = TextAlignment.Left;
            heading.TextTrimming = value.TextTrimming = TextTrimming.CharacterEllipsis;
            text.Children.Add(heading);
            text.Children.Add(value);
            var row = new DockPanel { VerticalAlignment = VerticalAlignment.Center };
            var glyph = Icons.Create(icon, 22, UI.Brush("#BFDAFF"));
            DockPanel.SetDock(glyph, Dock.Left);
            row.Children.Add(glyph);
            row.Children.Add(text);
            var card = GlassPanel(row, 10, new(12, 9, 12, 9));
            card.Width = 126;
            card.Margin = new(4, 0, 4, 0);
            return card;
        }

        private static Visibility VisibilityFor(bool visible) => visible ? Visibility.Visible : Visibility.Collapsed;

        private static Border GlassPanel(UIElement child, double radius, Thickness padding) => new()
        {
            Child = child, Background = Glass, BorderBrush = GlassLine, BorderThickness = new(1),
            CornerRadius = new(radius), Padding = padding
        };

        private static DropShadowEffect TextShadow() => new() { Color = Colors.Black, BlurRadius = 6, ShadowDepth = 1, Opacity = .85 };

        private static TextBlock Label(string text, double size) => new()
        {
            Text = text, FontSize = size, Foreground = Brushes.White, FontFamily = ShellFont, TextAlignment = TextAlignment.Center
        };
    }
}
