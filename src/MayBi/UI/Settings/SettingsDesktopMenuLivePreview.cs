using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

public sealed partial class SettingsWindow
{
    private static readonly Lazy<BitmapImage> WindowsDesktopMenuCapture = new(() =>
    {
        var image = new BitmapImage(new Uri(
            "pack://application:,,,/Assets/SettingsHome/windows-desktop-context-menu-ru.png"));
        image.Freeze();
        return image;
    });

    private static FrameworkElement DesktopMenuLivePreview(Settings draft, bool useMayBi, double maxHeight = 242,
        bool nativeWindows = false)
    {
        if (!useMayBi)
        {
            var capture = new Image
            {
                Source = WindowsDesktopMenuCapture.Value,
                Stretch = Stretch.Uniform,
                StretchDirection = StretchDirection.DownOnly,
                HorizontalAlignment = HorizontalAlignment.Left,
                MaxHeight = nativeWindows ? 320 : maxHeight
            };
            AutomationProperties.SetAutomationId(capture, "desktop-menu-capture-windows");
            AutomationProperties.SetName(capture, Localization.Text("Windows desktop menu screenshot"));
            RenderOptions.SetBitmapScalingMode(capture, BitmapScalingMode.HighQuality);
            if (nativeWindows)
            {
                var slot = new Grid { Height = 326, Focusable = true, Background = Brushes.Transparent };
                AutomationProperties.SetAutomationId(slot, "desktop-menu-native-windows");
                AutomationProperties.SetName(slot, Localization.Text("Windows desktop menu"));
                slot.Children.Add(capture);
                _ = new NativeShellMenuPreview(slot);
                return slot;
            }
            return capture;
        }

        var status = GeneralCaption("Preview", 11, SettingsTheme.Quiet);
        status.Visibility = Visibility.Collapsed;
        status.Margin = new Thickness(0, 4, 0, 0);
        Accessibility.Live(status);
        Menu? menu = null;
        menu = DesktopContextMenu.CreateInlinePreview(draft, id =>
        {
            if (menu is not { IsLoaded: true }) return;
            if (FindDesktopMenuCaption(menu, "desktop-menu-" + id) is not { } caption) return;
            status.Visibility = Visibility.Visible;
            Accessibility.Announce(status, $"{Localization.Text("Preview")} · {caption}");
        });
        var scaled = new Viewbox
        {
            Child = menu,
            Stretch = Stretch.Uniform,
            StretchDirection = StretchDirection.DownOnly,
            HorizontalAlignment = HorizontalAlignment.Left,
            MaxHeight = maxHeight
        };
        return new StackPanel { Children = { scaled, status } };
    }

    private static string? FindDesktopMenuCaption(ItemsControl menu, string automationId)
    {
        foreach (var entry in menu.Items)
        {
            if (entry is not MenuItem item) continue;
            if (AutomationProperties.GetAutomationId(item) == automationId)
                return AutomationProperties.GetName(item);
            if (FindDesktopMenuCaption(item, automationId) is { } caption) return caption;
        }
        return null;
    }
}
