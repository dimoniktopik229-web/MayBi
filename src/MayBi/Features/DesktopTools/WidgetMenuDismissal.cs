using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;

namespace MayBi;

internal static class WidgetMenuDismissal
{
    internal static void Attach(App app, FrameworkElement anchor, ContextMenu menu)
    {
        OutsideClick? outside = null;
        var visibility = VisibilityCoordinator.For(app);
        IntPtr originalForeground = IntPtr.Zero;
        IntPtr ownerHandle = IntPtr.Zero;

        void Close()
        {
            Stop();
            menu.IsOpen = false;
        }
        void OnForeground(VisibilitySnapshot snapshot)
        {
            var foreground = snapshot.Foreground;
            if (foreground != IntPtr.Zero && foreground != originalForeground && foreground != ownerHandle &&
                !OpenVisuals(menu).Any(visual => PresentationSource.FromVisual(visual) is HwndSource source && source.Handle == foreground))
                Close();
        }
        void OnAnchorVisibility(object sender, DependencyPropertyChangedEventArgs args)
        {
            if (!anchor.IsVisible) Close();
        }
        void OnAnchorUnloaded(object sender, RoutedEventArgs args) => Close();
        void Stop()
        {
            outside?.Dispose();
            outside = null;
            visibility.Changed -= OnForeground;
            anchor.IsVisibleChanged -= OnAnchorVisibility;
            anchor.Unloaded -= OnAnchorUnloaded;
        }

        menu.Opened += (_, _) =>
        {
            Stop();
            if (Window.GetWindow(anchor) is not {} owner || !anchor.IsVisible) { Close(); return; }
            originalForeground = app.DiagnosticMode ? visibility.Current.Foreground : Native.GetForegroundWindow();
            ownerHandle = new WindowInteropHelper(owner).Handle;
            // A non-activating widget can already sit above the foreground
            // window. A click there may produce no foreground notification.
            outside = new OutsideClick(owner, Close, contains: _ => false,
                additionalScreenArea: point => Contains(menu, point), isolatedSynthetic: app.DiagnosticMode);
            visibility.Changed += OnForeground;
            anchor.IsVisibleChanged += OnAnchorVisibility;
            anchor.Unloaded += OnAnchorUnloaded;
        };
        menu.Closed += (_, _) => Stop();
    }

    internal static bool Contains(ContextMenu menu, Point point) =>
        menu.IsOpen && OpenVisuals(menu).Any(visual => MayFinderWindow.ScreenBounds(visual).Contains(point));

    private static IEnumerable<FrameworkElement> OpenVisuals(ContextMenu menu)
    {
        yield return menu;
        foreach (var child in OpenSubmenus(menu)) yield return child;
    }

    private static IEnumerable<FrameworkElement> OpenSubmenus(ItemsControl parent)
    {
        foreach (var item in parent.Items.OfType<MenuItem>())
        {
            if (!item.IsSubmenuOpen) continue;
            if (item.Template?.FindName("PART_Popup", item) is Popup { IsOpen: true, Child: FrameworkElement child })
                yield return child;
            foreach (var submenu in OpenSubmenus(item)) yield return submenu;
        }
    }
}
