using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using Forms = System.Windows.Forms;

namespace MayBi;

// This view never decides which Explorer item was clicked and never installs an
// input hook. Its owner may open it only after identifying empty desktop space.
// Shell operations are explicit callbacks so unavailable commands stay absent.
internal static class DesktopContextMenu
{
    internal static Menu CreateInlinePreview(Settings settings, Action<string> previewAction)
    {
        Action sample = static () => { };
        var popup = Create(settings, refresh: sample, nativeOptions: sample, createFolder: sample,
            createText: sample, setIconSize: static _ => { }, sortBy: static _ => { },
            toggleDesktopIcons: sample, previewAction: previewAction, inlinePreview: true);
        bool glass = ContextMenuMaterial.GetGlass(popup);
        var frame = new FrameworkElementFactory(typeof(Border));
        frame.SetValue(Border.BackgroundProperty, popup.Background);
        frame.SetValue(Border.BorderBrushProperty, popup.BorderBrush);
        frame.SetValue(Border.BorderThicknessProperty, new Thickness(1));
        frame.SetValue(Border.CornerRadiusProperty, new CornerRadius(glass ? 16 : 10));
        frame.SetValue(Border.PaddingProperty, glass ? new Thickness(8) : popup.Padding);
        frame.AppendChild(new FrameworkElementFactory(typeof(ItemsPresenter)));
        var menu = new Menu
        {
            Width = popup.MinWidth,
            FontFamily = popup.FontFamily,
            FontSize = popup.FontSize,
            IsMainMenu = false,
            Template = new ControlTemplate(typeof(Menu)) { VisualTree = frame },
            ItemsPanel = new ItemsPanelTemplate(new FrameworkElementFactory(typeof(StackPanel)))
        };
        foreach (var key in popup.Resources.Keys) menu.Resources[key] = popup.Resources[key];
        ContextMenuMaterial.SetGlass(menu, glass);
        MayFinderAppearance.Preserve(menu);
        AutomationProperties.SetAutomationId(menu, "desktop-menu-inline-maybi");
        AutomationProperties.SetName(menu, Localization.Text("MayBi desktop menu"));
        while (popup.Items.Count > 0)
        {
            var item = popup.Items[0];
            popup.Items.RemoveAt(0);
            menu.Items.Add(item);
        }
        return menu;
    }

    internal static ContextMenu Create(Settings settings, Action? refresh = null,
        Action? nativeOptions = null, Action<Exception>? reportError = null,
        Action? createFolder = null, Action? createText = null,
        Action<int>? setIconSize = null, Action<string>? sortBy = null, Action? toggleDesktopIcons = null,
        Action<string>? previewAction = null, bool inlinePreview = false)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var theme = MayFinderAppearance.For(settings);
        bool highContrast = Accessibility.HighContrast;
        Brush ink = theme.Ink;
        Brush fill = highContrast ? SystemColors.WindowBrush : UI.Brush(theme.Light ? "#F7F8F8" : "#1C2124");
        Brush line = highContrast ? SystemColors.WindowTextBrush : theme.Light ? theme.Line : UI.Brush("#626668");
        var menu = new ContextMenu
        {
            MinWidth = 278,
            Padding = new Thickness(7),
            FontFamily = new FontFamily("Segoe UI Variable, Segoe UI"),
            FontSize = 13,
            Background = fill,
            Foreground = ink,
            BorderBrush = line,
            StaysOpen = false
        };
        // A desktop command surface needs an opaque readable body in every
        // theme, independent of the island's backdrop opacity and rendering.
        ContextMenuMaterial.SetEnabled(menu, false);
        ContextMenuMaterial.SetGlass(menu,!highContrast&&settings.ContextMenuStyle=="Glass");
        MayFinderAppearance.Preserve(menu);
        menu.Resources["ControlText"] = ink;
        menu.Resources["ControlBorder"] = line;
        menu.Resources["SelectionFill"] = highContrast ? SystemColors.HighlightBrush : UI.Brush(theme.Light ? "#E3EAED" : "#343C40");
        menu.Resources["SelectionText"] = highContrast ? SystemColors.HighlightTextBrush : ink;
        menu.Resources["ContextMenuFill"] = fill;
        menu.Resources["ContextMenuLine"] = line;
        menu.Resources["MenuAccent"] = highContrast ? SystemColors.HighlightBrush : SettingsTheme.AccentOn(ThemeSurface.Menus, theme.Light, ink, settings);
        AutomationProperties.SetAutomationId(menu, "desktop-context-menu");
        AutomationProperties.SetName(menu, "MayBi · " + Localization.Text("Desktop"));
        KeyboardNavigation.SetDirectionalNavigation(menu, KeyboardNavigationMode.Cycle);
        KeyboardNavigation.SetTabNavigation(menu, KeyboardNavigationMode.Cycle);

        menu.Items.Add(Header(ink, theme.Muted));
        if (setIconSize != null || toggleDesktopIcons != null)
        {
            var view = Submenu("view", "View", "nav-launch");
            if (setIconSize != null)
            {
                view.Items.Add(Command("view-large", "Large icons", "nav-launch", () => setIconSize(96), 16));
                view.Items.Add(Command("view-medium", "Medium icons", "nav-launch", () => setIconSize(48), 14));
                view.Items.Add(Command("view-small", "Small icons", "nav-launch", () => setIconSize(32), 12));
            }
            if (toggleDesktopIcons != null)
            {
                if (view.Items.Count > 0) view.Items.Add(Divider(line));
                view.Items.Add(Command("toggle-desktop-icons", "Show or hide desktop icons", "eye", toggleDesktopIcons));
            }
            menu.Items.Add(view);
        }
        if (sortBy != null)
        {
            var sort = Submenu("sort", "Sort by", "sort-category");
            sort.Items.Add(Command("sort-name", "Name", "file-text", () => sortBy("Name")));
            sort.Items.Add(Command("sort-size", "Size", "settings-diskSpace", () => sortBy("Size")));
            sort.Items.Add(Command("sort-type", "Type", "layers", () => sortBy("Type")));
            sort.Items.Add(Command("sort-date-modified", "Date modified", "calendar", () => sortBy("DateModified")));
            menu.Items.Add(sort);
        }
        var refreshItem = Command("refresh", "Refresh desktop", "reset", refresh);
        menu.Items.Add(refreshItem);
        if (refresh == null)
        {
            refreshItem.ToolTip = Localization.Text("Desktop refresh is unavailable. Use the standard Windows menu.");
            ToolTipService.SetShowOnDisabled(refreshItem, true);
        }

        if (createFolder != null || createText != null)
        {
            var create = Submenu("new", "New", "plus");
            if (createFolder != null) create.Items.Add(Command("new-folder", "Folder", "folder", createFolder));
            if (createText != null) create.Items.Add(Command("new-text", "Text document", "file-text", createText));
            menu.Items.Add(create);
        }

        menu.Items.Add(Divider(line));
        menu.Items.Add(Command("display-settings", "Display settings", "screen", () => OpenSettings("display")));
        menu.Items.Add(Command("personalization", "Personalization", "wallpaper", () => OpenSettings("personalization")));
        if (nativeOptions != null)
        {
            menu.Items.Add(Divider(line));
            menu.Items.Add(Command("native-options", "Show more options", "widget-more", nativeOptions));
        }
        return menu;

        MenuItem Submenu(string id, string caption, string icon)
        {
            var item = new MenuItem
            {
                Header = Caption(caption), Icon = Icons.Create(icon, 16, ink),
                MinHeight = 37, Padding = new Thickness(10, 8, 12, 8)
            };
            AutomationProperties.SetAutomationId(item, "desktop-menu-" + id);
            AutomationProperties.SetName(item, Localization.Text(caption));
            // Retain the regular MayBi submenu placement and keyboard behavior.
            // This local surface remains opaque just like its parent menu.
            ContextMenuMaterial.SetEnabled(item, false);
            item.SubmenuOpened += (_, args) =>
            {
                if (args.OriginalSource != null && !ReferenceEquals(args.OriginalSource, item)) return;
                if (item.Template?.FindName("PART_Popup", item) is not Popup popup) return;
                if (inlinePreview)
                {
                    PlacePreviewSubmenu(popup, item);
                    item.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded,
                        new Action(() => PlacePreviewSubmenu(popup, item)));
                }
                else AdjacentContextMenu.Configure(popup, item);
            };
            return item;
        }

        MenuItem Command(string id, string caption, string icon, Action? action, double iconSize = 16)
        {
            var item = new MenuItem
            {
                Header = Caption(caption), Icon = Icons.Create(icon, iconSize, ink),
                MinHeight = 37, Padding = new Thickness(10, 8, 12, 8), IsEnabled = action != null
            };
            AutomationProperties.SetAutomationId(item, "desktop-menu-" + id);
            AutomationProperties.SetName(item, Localization.Text(caption));
            if (action != null) item.Click += (_, args) =>
            {
                args.Handled = true;
                menu.IsOpen = false;
                // Finish popup capture before opening another menu or shell UI.
                menu.Dispatcher.BeginInvoke(new Action(() =>
                {
                    try
                    {
                        if (previewAction != null) previewAction(id);
                        else action();
                    }
                    catch (Exception error)
                    {
                        if (reportError != null) reportError(error);
                        else if (Application.Current is App app)
                        {
                            app.Store.Log(error);
                            app.Notify(Localization.Text("Could not run desktop command"), error.Message);
                        }
                    }
                }));
            };
            return item;
        }
    }

    private static void PlacePreviewSubmenu(Popup popup, MenuItem item)
    {
        if (!popup.IsOpen || !item.IsLoaded || popup.Child is not Visual child ||
            PresentationSource.FromVisual(child) is not HwndSource source ||
            !Native.GetWindowRect(source.Handle, out var bounds)) return;
        DependencyObject? ancestor = VisualTreeHelper.GetParent(item);
        while (ancestor != null && ancestor is not ScrollViewer) ancestor = VisualTreeHelper.GetParent(ancestor);
        if (ancestor is not ScrollViewer viewport) return;

        Point top = viewport.PointToScreen(new Point());
        Point bottom = viewport.PointToScreen(new Point(viewport.ActualWidth, viewport.ActualHeight));
        Point edge = item.PointToScreen(new Point(item.ActualWidth, 0));
        int width = bounds.Right - bounds.Left, height = bounds.Bottom - bounds.Top;
        if (width < 1 || height < 1 || width > bottom.X - top.X || height > bottom.Y - top.Y) return;
        Native.SetWindowPos(source.Handle, IntPtr.Zero,
            (int)Math.Clamp(edge.X, top.X, bottom.X - width),
            (int)Math.Clamp(edge.Y, top.Y, bottom.Y - height), 0, 0,
            0x0001 | 0x0004 | 0x0010);
    }

    // screenPoint is a physical desktop coordinate, including negative monitor
    // origins. Final HWND placement avoids treating those pixels as WPF DIPs.
    internal static ContextMenu Show(Settings settings, Point screenPoint, Action? refresh = null,
        Action? nativeOptions = null, Action<Exception>? reportError = null,
        Action? createFolder = null, Action? createText = null,
        Action<int>? setIconSize = null, Action<string>? sortBy = null, Action? toggleDesktopIcons = null)
    {
        if (!double.IsFinite(screenPoint.X) || !double.IsFinite(screenPoint.Y))
            throw new ArgumentOutOfRangeException(nameof(screenPoint));
        var menu = Create(settings, refresh, nativeOptions, reportError, createFolder, createText,
            setIconSize, sortBy, toggleDesktopIcons);
        var screen = Forms.Screen.FromPoint(new System.Drawing.Point((int)screenPoint.X, (int)screenPoint.Y));
        double scale = Native.Scale(screen);
        menu.MaxWidth = Math.Max(1, screen.WorkingArea.Width / scale);
        menu.MinWidth = Math.Min(menu.MinWidth, menu.MaxWidth);
        menu.MaxHeight = Math.Max(1, screen.WorkingArea.Height / scale);
        menu.Placement = PlacementMode.MousePoint;
        menu.Opened += (_, _) =>
        {
            Position();
            menu.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, new Action(Position));
        };
        menu.IsOpen = true;
        return menu;

        void Position()
        {
            if (!menu.IsOpen || PresentationSource.FromVisual(menu) is not HwndSource source ||
                !Native.GetWindowRect(source.Handle, out var bounds)) return;
            var area = screen.WorkingArea;
            Rect target = Place(screenPoint, new Rect(area.Left, area.Top, area.Width, area.Height),
                new Size(Math.Max(0, bounds.Right - bounds.Left), Math.Max(0, bounds.Bottom - bounds.Top)));
            Native.SetWindowPos(source.Handle, IntPtr.Zero, (int)target.Left, (int)target.Top, 0, 0,
                0x0001 | 0x0004 | 0x0010); // SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE
        }
    }

    internal static Rect Place(Point point, Rect workArea, Size size)
    {
        double width = Math.Min(size.Width, workArea.Width), height = Math.Min(size.Height, workArea.Height);
        double left = point.X + width > workArea.Right ? point.X - width : point.X;
        double top = point.Y + height > workArea.Bottom ? point.Y - height : point.Y;
        return new Rect(Math.Round(Math.Clamp(left, workArea.Left, workArea.Right - width)),
            Math.Round(Math.Clamp(top, workArea.Top, workArea.Bottom - height)), width, height);
    }

    private static TextBlock Caption(string caption) => new()
    {
        Text = Localization.Text(caption), Margin = new Thickness(9, 0, 0, 0),
        VerticalAlignment = VerticalAlignment.Center
    };

    private static MenuItem Header(Brush ink, Brush muted)
    {
        var row = new Grid();
        row.ColumnDefinitions.Add(new ColumnDefinition());
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.Children.Add(new TextBlock
        {
            Text = Localization.Text("Desktop"), Foreground = ink,
            FontSize = 14, FontWeight = FontWeights.SemiBold
        });
        var brand = new TextBlock { Text = "MayBi", FontSize = 11, Foreground = muted, VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(brand, 1); row.Children.Add(brand);
        var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
        presenter.SetBinding(ContentPresenter.ContentProperty, new Binding(nameof(MenuItem.Header))
            { RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent) });
        var frame = new FrameworkElementFactory(typeof(Border));
        frame.SetValue(Border.PaddingProperty, new Thickness(12, 7, 12, 12));
        frame.AppendChild(presenter);
        return new MenuItem
        {
            Header = row, Focusable = false, IsTabStop = false, IsHitTestVisible = false,
            Template = new ControlTemplate(typeof(MenuItem)) { VisualTree = frame }
        };
    }

    private static Separator Divider(Brush line)
    {
        var frame = new FrameworkElementFactory(typeof(Border));
        frame.SetValue(Border.BackgroundProperty, line);
        frame.SetValue(FrameworkElement.HeightProperty, 1d);
        frame.SetValue(FrameworkElement.MarginProperty, new Thickness(11, 5, 11, 5));
        return new Separator { Template = new ControlTemplate(typeof(Separator)) { VisualTree = frame } };
    }

    private static void OpenSettings(string page)
    {
        // The first opening of the Windows settings takes its time; the island and the dock must not wait with it.
        _ = App.Current?.Launch(() => Process.Start(new ProcessStartInfo("ms-settings:" + page) { UseShellExecute = true })?.Dispose());
    }
}
