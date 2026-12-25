using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace MayBi;

// The menu of the MayBi icon beside the clock (approved mockup mk42-tray): the
// glass of the dock menus, three switches on top, the same commands as before.
public sealed partial class App
{
    private TrayMenuHost? trayMenu;
    // The mode the switch in the tray menu goes back to; "Media" covers fullscreen video and games.
    private string lastForcedHide = "Media";

    private void WireTrayMenu(Forms.NotifyIcon icon) => icon.MouseUp += (_, e) =>
    {
        if (e.Button == Forms.MouseButtons.Right)
            Dispatcher.BeginInvoke(DispatcherPriority.Input, OpenTrayMenu);
    };

    private void OpenTrayMenu()
    {
        if (quitting) return;
        trayMenu?.Close();
        trayMenu = new TrayMenuHost(BuildTrayMenu());
        trayMenu.Open();
    }

    private void ToggleForcedHide()
    {
        if (Settings.ForcedHideMode != "Off") { lastForcedHide = Settings.ForcedHideMode; Settings.ForcedHideMode = "Off"; }
        else Settings.ForcedHideMode = lastForcedHide;
        ChangeSettings();
    }

    internal ContextMenu BuildTrayMenu()
    {
        var menu = TrayMenuLook.Menu();
        menu.Items.Add(TrayMenuLook.Switches(menu,
            new("tray-game", "Game mode", () => GameModeOn, ToggleGameMode),
            new("tray-hide", "Forced hiding", () => Settings.ForcedHideMode != "Off", ToggleForcedHide),
            // The menu leaves first, or it would be in the picture and in the way of choosing an area.
            new("tray-record", "Screen recording", () => Tools.RecordingNow != null, () => _ = Tools.ToggleRecording(), Closes: true)));

        void Add(ItemsControl parent, string icon, string title, Action run) => parent.Items.Add(TrayMenuLook.Row(icon, title, run));
        MenuItem Group(string icon, string title) { var group = TrayMenuLook.Group(icon, title); menu.Items.Add(group); return group; }

        Add(menu, "settings", "Settings", ShowSettings);
        Add(menu, "tray-island", "Show the island", () => { ShowInterface(); overlay?.Reveal(); });
        Add(menu, "tray-start", "MayBi Start", OpenStartMenu);
        Add(menu, "tray-run", "Run", OpenRunDialog);
        Add(menu, "folder", "File Explorer", () => OpenExplorer());
        Add(menu, "tray-bell", "Notifications", OpenNotifications);
        menu.Items.Add(TrayMenuLook.Line());

        var island = Group("tray-dock", "The island");
        Add(island, "tray-eye", "Hide or show", () => overlay?.ToggleVisibility());
        Add(island, "tray-reset", "Tuck away", () => overlay?.ToggleTuck());
        Add(island, "tray-resize", "Place and size", () => overlay?.ToggleDockEditing());

        var companion = Group("tray-spark", "AI companion");
        Add(companion, "tray-chat", "Open AI companion", ShowAssistant);
        var wake = TrayMenuLook.Row("tray-mic", Assistant.WakeArmed ? "Pause wake word" : "Resume wake word", () => Assistant.ToggleWakeListening());
        wake.IsEnabled = Assistant.Options.Enabled && Assistant.Options.WakeWord.Enabled;
        companion.Items.Add(wake);
        Add(companion, "tray-mic-off", "Stop all microphones", () => Assistant.StopSession());

        var tools = Group("tray-tools", "Tools");
        Add(tools, "tray-command", "Command bar", () => overlay?.ShowCommands());
        Add(tools, "tray-rail", "MayDock settings", () => ShowSettings("MayDock"));
        Add(tools, "tray-bell", "Send test notification", SendTestNotification);
        Add(tools, "tray-lock", "Live lock screen", () => LiveLock?.Show());
        Add(tools, "tray-screen", "Restore Windows taskbars", () => WindowsShell?.AskAndRestore());

        menu.Items.Add(TrayMenuLook.Line());
        menu.Items.Add(TrayMenuLook.Row("power", "Quit", Quit, danger: true));
        return menu;
    }
}

internal static class TrayMenuLook
{
    private const double Width = 326, SubmenuWidth = 219, Tallest = 36, Shortest = 28;

    internal sealed record Switch(string Icon, string Title, Func<bool> On, Action Press, bool Closes = false);

    // A menu gets three quarters of the screen without the taskbar. The mockup is 490 high with a shadow of 80 around it;
    // on a lower screen the ten rows get lower, so that "Quit" is never below the edge.
    internal static double RowHeight(double work) => Math.Clamp(Math.Floor((work * .75 - 80 - 150) / 10), Shortest, Tallest);

    internal static ContextMenu Menu()
    {
        var menu = MayDockMenuLook.Menu(Width);
        ScrollViewer.SetVerticalScrollBarVisibility(menu, ScrollBarVisibility.Hidden);
        menu.FontFamily = MayDockMenuLook.CardFont;
        UI.Named(menu, "MayBi");
        MayDockMenuLook.Corners(menu.Resources, 22);
        menu.Resources["DockMenuRowInset"] = new Thickness(11, 0, 11, 0);
        menu.Resources["DockMenuRowRadius"] = new CornerRadius(11);
        menu.Resources["DockMenuRowStart"] = new Thickness(22, 0, 8, 0);
        menu.Resources["DockMenuBar"] = 0d;
        menu.Resources["DockMenuIcon"] = 15.5;
        menu.Resources["DockMenuSubWidth"] = SubmenuWidth;
        menu.Resources["DockMenuSubScroll"] = ScrollBarVisibility.Hidden;
        return menu;
    }

    internal static MenuItem Row(string icon, string title, Action? run = null, bool danger = false)
    {
        string ink = danger ? "DockMenuDanger" : "DockMenuInk";
        var item = MayDockMenuLook.Row("menu-window", Localization.Text(title), run, danger: danger);
        item.Height = RowHeight(SystemParameters.WorkArea.Height);
        item.Icon = Icon(icon, 15.5, ink);
        return item;
    }

    internal static MenuItem Group(string icon, string title)
    {
        var item = Row(icon, title);
        MayDockMenuLook.Corners(item.Resources, 19);
        return item;
    }

    internal static Separator Line()
    {
        var line = MayDockMenuLook.Line();
        line.Margin = new Thickness(8, 2.5, 8, 2.5);
        return line;
    }

    private static FrameworkElement Icon(string name, double size, string ink)
    {
        var icon = StartLineIcons.Create(name, size);
        icon.Tag = null;
        icon.SetResourceReference(Border.BackgroundProperty, ink);
        return icon;
    }

    internal static MenuItem Switches(ContextMenu menu, params Switch[] switches)
    {
        var row = new UniformGrid { Rows = 1, Margin = new Thickness(7.5, 3, 7.5, 9), Height = 72 };
        var refresh = new List<Action>();
        foreach (var item in switches)
        {
            string name = Localization.Text(item.Title);
            var icon = Icon(item.Icon, 18, "DockMenuInk");
            icon.HorizontalAlignment = HorizontalAlignment.Center;
            var label = new TextBlock
            {
                // Two words stand on two lines, as drawn, so all three captions look alike.
                Text = name.Split(' ') is [var first, var second] ? first + "\n" + second : name, FontSize = 11, FontWeight = FontWeights.SemiBold, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.WrapWithOverflow,
                LineHeight = 13.5, LineStackingStrategy = LineStackingStrategy.BlockLineHeight, MaxHeight = 27, Margin = new Thickness(0, 7, 0, 0)
            };
            var face = new Border { CornerRadius = new CornerRadius(14), Child = new StackPanel { Margin = new Thickness(2, 10, 2, 0), Children = { icon, label } } };
            var tile = MayDockMenuLook.Tile(face, name, () =>
            {
                if (item.Closes) { menu.IsOpen = false; menu.Dispatcher.BeginInvoke(DispatcherPriority.Background, item.Press); return; }
                item.Press();
                foreach (var update in refresh) update();
            }, 14, "DockMenuHover");
            tile.Margin = new Thickness(3.5, 0, 3.5, 0);
            refresh.Add(() =>
            {
                bool on = item.On();
                if (on) face.SetResourceReference(Border.BackgroundProperty, "MenuAccent"); else face.Background = Brushes.Transparent;
                if (on && Ink(menu) is { } ink) { icon.SetValue(Border.BackgroundProperty, ink); label.Foreground = ink; }
                else { icon.SetResourceReference(Border.BackgroundProperty, "DockMenuInk"); label.SetResourceReference(TextBlock.ForegroundProperty, "DockMenuInk"); }
                System.Windows.Automation.AutomationProperties.SetItemStatus(tile, Localization.Text(on ? "On" : "Off"));
            });
            row.Children.Add(tile);
        }
        void Refresh() { foreach (var update in refresh) update(); }
        Refresh();
        menu.Opened += (_, _) => Refresh();
        return MayDockMenuLook.Block(row);
    }

    // Letters on the accent fill: dark on a light accent, light on a dark one.
    private static Brush? Ink(ContextMenu menu) => Accessibility.HighContrast ? SystemColors.HighlightTextBrush
        : menu.TryFindResource("MenuAccent") is SolidColorBrush accent ? UI.ContrastText($"#{accent.Color.R:X2}{accent.Color.G:X2}{accent.Color.B:X2}") : null;

    // Where the visible menu goes, in device pixels: centred on the icon, a
    // little away from the taskbar and from the screen edges.
    internal static Point Place(Point cursor, Rect work, Size menu, double gap)
    {
        double x = Math.Max(work.Left + gap, Math.Min(cursor.X - menu.Width / 2, work.Right - gap - menu.Width));
        double y = cursor.Y > work.Top + work.Height / 2 ? Math.Min(work.Bottom, cursor.Y) - gap - menu.Height : Math.Max(work.Top, cursor.Y) + gap;
        return new(x, Math.Max(work.Top + gap, Math.Min(y, work.Bottom - gap - menu.Height)));
    }
}

// A tray icon has no window of its own. This invisible one takes the focus, so
// that the keyboard works in the menu and a click anywhere else closes it.
internal sealed class TrayMenuHost : StableWindow
{
    private readonly ContextMenu menu;
    private bool closing;

    internal TrayMenuHost(ContextMenu menu)
    {
        this.menu = menu;
        Title = "MayBi";
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ShowInTaskbar = false;
        Topmost = true;
        Width = Height = 1;
        Content = new Border();
        menu.Closed += (_, _) => Dispatcher.BeginInvoke(DispatcherPriority.Background, Close);
        Deactivated += (_, _) => menu.IsOpen = false;
        Closing += (_, _) => { closing = true; menu.IsOpen = false; };
    }

    internal new void Close() { if (!closing) base.Close(); }

    internal void Open()
    {
        var cursor = Forms.Cursor.Position;
        var work = Forms.Screen.FromPoint(cursor).WorkingArea;
        var handle = new WindowInteropHelper(this).EnsureHandle();
        SetWindowPos(handle, IntPtr.Zero, cursor.X, cursor.Y, 0, 0, 0x0001 | 0x0004 | 0x0010);
        Show();
        Activate();
        var target = (FrameworkElement)Content;
        menu.PlacementTarget = target;
        menu.Placement = PlacementMode.Custom;
        menu.CustomPopupPlacementCallback = (popup, _, _) =>
        {
            var dpi = VisualTreeHelper.GetDpi(target);
            var origin = target.PointToScreen(new Point());
            var room = MayDockMenuShadow.Space;
            double left = room.Left * dpi.DpiScaleX, top = room.Top * dpi.DpiScaleY;
            var place = TrayMenuLook.Place(new(cursor.X, cursor.Y), new(work.X, work.Y, work.Width, work.Height),
                new(popup.Width - left - room.Right * dpi.DpiScaleX, popup.Height - top - room.Bottom * dpi.DpiScaleY), 12 * dpi.DpiScaleX);
            return [new(new Point(place.X - left - origin.X, place.Y - top - origin.Y), PopupPrimaryAxis.None)];
        };
        menu.IsOpen = true;
    }

    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);
}
