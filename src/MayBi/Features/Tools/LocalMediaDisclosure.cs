using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Shell;
using System.Windows.Threading;
using Forms = System.Windows.Forms;
using PixelRect = System.Drawing.Rectangle;

namespace MayBi;

internal sealed class LocalMediaDisclosure
{
    private const double MaximumToolHeight = 320;
    private const double HandleHeight = 30;
    private const uint KeepActivationAndZOrder = 0x0014;
    internal const int WmSizing = 0x0214;
    internal const int WmExitSizeMove = 0x0232;
    internal static Brush StageFill => Accessibility.HighContrast ? SystemColors.WindowBrush : UI.Brush("#1E1E1D");
    internal static Brush PanelFill => Accessibility.HighContrast ? SystemColors.WindowBrush : UI.Brush("#2D2C2A");
    internal static Brush TileFill => Accessibility.HighContrast ? SystemColors.WindowBrush : UI.Brush("#383734");
    internal static Brush PanelText => Accessibility.HighContrast ? SystemColors.WindowTextBrush : UI.Brush("#F6F3EE");
    internal static Brush PanelMutedText => Accessibility.HighContrast ? SystemColors.WindowTextBrush : UI.Brush("#BCB9B2");
    internal static Brush Separator => Accessibility.HighContrast ? SystemColors.WindowTextBrush : UI.Brush("#4A4945");
    private readonly Window owner;
    private readonly DockPanel layout;
    private readonly Border handle;
    private readonly ScrollViewer toolsViewport;
    private readonly FrameworkElement tools;
    private readonly double preferredToolsHeight;
    private readonly Button toggle;
    private readonly bool toolsEnabled;
    private readonly Path arrow;
    private (double Height, double UpwardShift)? windowGrowth;
    private (int Width, int Height)? manualResizeStart;
    internal bool Expanded { get; private set; }

    // "themed" is for the media library and its editors; the viewer and the players stay dark in every theme.
    internal static WindowChrome ApplyWindowChrome(Window window, bool themed = false)
    {
        window.WindowStyle = WindowStyle.None;
        window.ResizeMode = ResizeMode.CanResize;
        window.Background = themed ? MediaPalette.Back : StageFill;
        if (themed) MediaPalette.Follow(window);
        else ThemeInk.KeepDark(window);
        window.UseLayoutRounding = true;
        var chrome = new WindowChrome
        {
            CaptionHeight = 0,
            ResizeBorderThickness = new Thickness(6),
            CornerRadius = new CornerRadius(10),
            GlassFrameThickness = new Thickness(0),
            UseAeroCaptionButtons = false
        };
        WindowChrome.SetWindowChrome(window, chrome);
        return chrome;
    }

    internal static TextBlock AddPanelHeader(Panel panel, string title, string closeCaption, Action closeAction)
    {
        var header = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
        var close = UI.CaptionButton(closeCaption, closeAction);
        close.Content = Icons.Create("x", 13, PanelText);
        close.ToolTip = Localization.Text(closeCaption);
        close.Background = TileFill;
        close.Tag = new CornerRadius(8);
        close.MinHeight = close.Height = close.Width = 30;
        close.Padding = new Thickness(0);
        close.Margin = new Thickness(8, 0, 0, 0);
        DockPanel.SetDock(close, Dock.Right);
        header.Children.Add(close);
        var name = UI.Text(title, 17, PanelText);
        name.FontWeight = FontWeights.SemiBold;
        name.TextTrimming = TextTrimming.CharacterEllipsis;
        name.TextWrapping = TextWrapping.NoWrap;
        name.ToolTip = title;
        header.Children.Add(name);
        panel.Children.Add(header);
        return name;
    }

    internal FrameworkElement WrapStage(FrameworkElement surface)
    {
        var stage = new Grid { ClipToBounds = true, Background = StageFill };
        stage.Children.Add(surface);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal };
        var captions = new Border
        {
            Child = buttons, Background = PanelFill, BorderBrush = Separator, BorderThickness = new(1),
            CornerRadius = new(11), Padding = new(2), Margin = new(0, 10, 10, 0),
            HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Opacity = 0
        };
        AutomationProperties.SetAutomationId(captions, "LocalMediaWindowCommands");
        var minimize = CreateWindowAction("Minimize", "M 3 8 H 13", () => SystemCommands.MinimizeWindow(owner));
        var maximize = CreateWindowAction("Maximize", "M 4 4 H 12 V 12 H 4 Z", () =>
        {
            if (owner.WindowState == WindowState.Maximized) SystemCommands.RestoreWindow(owner);
            else SystemCommands.MaximizeWindow(owner);
        });
        var close = CreateWindowAction("Close window", "M 4 4 L 12 12 M 12 4 L 4 12", owner.Close);
        buttons.Children.Add(minimize);
        buttons.Children.Add(maximize);
        buttons.Children.Add(close);
        stage.Children.Add(captions);

        void UpdateCaptions()
        {
            captions.Opacity = stage.IsMouseOver || captions.IsKeyboardFocusWithin ? 1 : 0;
        }
        stage.MouseEnter += (_, _) => UpdateCaptions();
        stage.MouseLeave += (_, _) => UpdateCaptions();
        captions.IsKeyboardFocusWithinChanged += (_, _) => UpdateCaptions();
        owner.StateChanged += (_, _) => owner.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() =>
        {
            minimize.Visibility = maximize.Visibility = owner.ResizeMode == ResizeMode.NoResize ? Visibility.Collapsed : Visibility.Visible;
            bool maximized = owner.WindowState == WindowState.Maximized;
            var caption = maximized ? "Restore window" : "Maximize";
            UI.LocalizedName(maximize, caption);
            maximize.ToolTip = Localization.Text(caption);
            ((Path)maximize.Content).Data = Geometry.Parse(maximized
                ? "M 6 4 H 12 V 10 M 4 6 H 10 V 12 H 4 Z" : "M 4 4 H 12 V 12 H 4 Z");
        }));
        return stage;
    }

    private static Button CreateWindowAction(string caption, string shape, Action action)
    {
        var button = UI.CaptionButton(caption, action);
        button.Content = new Path
        {
            Data = Geometry.Parse(shape), Stroke = PanelText, StrokeThickness = 1.3,
            StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round
        };
        button.ToolTip = Localization.Text(caption);
        button.Background = Brushes.Transparent;
        button.MinHeight = button.Height = button.Width = 32;
        button.Padding = new(0);
        button.Margin = new(0);
        button.Tag = new CornerRadius(8);
        button.HorizontalContentAlignment = HorizontalAlignment.Center;
        WindowChrome.SetIsHitTestVisibleInChrome(button, true);
        return button;
    }

    internal LocalMediaDisclosure(Window owner, DockPanel layout, FrameworkElement tools, bool expanded, double preferredToolsHeight = 0,
        bool showHandle = true, bool? enableTools = null)
    {
        this.owner = owner;
        toolsEnabled = enableTools ?? showHandle;
        expanded &= toolsEnabled;
        this.layout = layout;
        this.tools = tools;
        this.preferredToolsHeight = preferredToolsHeight;
        arrow = new Path
        {
            Data = Geometry.Parse("M 1,2 L 6,7 L 11,2"),
            Stroke = PanelText,
            StrokeThickness = 1.45,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            StrokeLineJoin = PenLineJoin.Round,
            RenderTransformOrigin = new Point(.5, .5)
        };
        toggle = UI.CaptionButton("Show media tools", Toggle);
        toggle.Content = arrow;
        toggle.Width = 58;
        toggle.MinHeight = toggle.Height = 26;
        toggle.Padding = new Thickness(0);
        toggle.Margin = new Thickness(0);
        toggle.Tag = new CornerRadius(9);
        toggle.HorizontalAlignment = HorizontalAlignment.Center;
        toggle.HorizontalContentAlignment = HorizontalAlignment.Center;
        toggle.Background = TileFill;
        toggle.BorderBrush = Separator;
        toggle.BorderThickness = new Thickness(1);
        handle = new Border
        {
            Child = toggle,
            Height = HandleHeight,
            Background = StageFill,
            Visibility = showHandle ? Visibility.Visible : Visibility.Collapsed
        };
        WindowChrome.SetIsHitTestVisibleInChrome(toggle, true);
        handle.MouseLeftButtonDown += (_, e) =>
        {
            if (e.OriginalSource != handle || owner.ResizeMode == ResizeMode.NoResize) return;
            if (e.ClickCount == 2)
                owner.WindowState = owner.WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
            else if (owner.WindowState == WindowState.Normal && Mouse.LeftButton == MouseButtonState.Pressed)
                owner.DragMove();
            e.Handled = true;
        };
        handle.MouseRightButtonUp += (_, e) =>
        {
            if (owner.ResizeMode == ResizeMode.NoResize) return;
            SystemCommands.ShowSystemMenu(owner, handle.PointToScreen(e.GetPosition(handle)));
            e.Handled = true;
        };
        owner.PreviewKeyDown += (_, e) =>
        {
            if (e.SystemKey != Key.Space || owner.ResizeMode == ResizeMode.NoResize) return;
            SystemCommands.ShowSystemMenu(owner, layout.PointToScreen(new Point(0, 0)));
            e.Handled = true;
        };
        // The footer always lays out below the media. The window can grow to
        // make room for tools, and the panel scrolls on smaller displays.
        toolsViewport = new ScrollViewer
        {
            Content = tools,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            MaxHeight = 0,
            Focusable = false,
            Visibility = expanded ? Visibility.Visible : Visibility.Collapsed
        };
        AutomationProperties.SetAutomationId(toolsViewport, "LocalMediaToolsViewport");
        var footer = new DockPanel { LastChildFill = true, ClipToBounds = true, Background = PanelFill };
        AutomationProperties.SetAutomationId(footer, "LocalMediaBottomTools");
        DockPanel.SetDock(handle, Dock.Top);
        footer.Children.Add(handle);
        footer.Children.Add(toolsViewport);
        DockPanel.SetDock(footer, Dock.Bottom);
        if (toolsEnabled) layout.Children.Add(footer);
        layout.SizeChanged += (_, _) =>
        {
            var client = layout.ActualHeight - handle.ActualHeight;
            toolsViewport.MaxHeight = Math.Max(ToolHeightLimit(layout.ActualHeight, handle.ActualHeight),
                Math.Min(preferredToolsHeight, Math.Max(0, client - 106)));
        };
        owner.Loaded += (_, _) => UpdateWindowGeometry();
        // Fullscreen changes can pass through Normal on the way to Maximized.
        owner.StateChanged += (_, _) => owner.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, UpdateWindowGeometry);
        owner.SourceInitialized += (_, _) =>
        {
            var source = HwndSource.FromHwnd(new WindowInteropHelper(owner).Handle);
            if (source == null) return;
            source.AddHook(OnResizeMessage);
            owner.Closed += (_, _) => source.RemoveHook(OnResizeMessage);
        };
        Expanded = expanded;
        UpdateToggle(expanded);
    }

    private IntPtr OnResizeMessage(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (message == WmSizing && Expanded && windowGrowth.HasValue && !manualResizeStart.HasValue &&
            owner.WindowState == WindowState.Normal && Native.GetWindowRect(hwnd, out var start))
            manualResizeStart = (start.Right - start.Left, start.Bottom - start.Top);
        if (message == WmExitSizeMove && manualResizeStart is { } originalSize)
        {
            manualResizeStart = null;
            if (Expanded && windowGrowth.HasValue && Native.GetWindowRect(hwnd, out var final) &&
                originalSize != (final.Right - final.Left, final.Bottom - final.Top))
                windowGrowth = (0, 0);
        }
        return IntPtr.Zero;
    }

    internal void Toggle() => SetExpanded(toolsViewport.Visibility != Visibility.Visible);

    internal void SetExpanded(bool expanded)
    {
        expanded &= toolsEnabled;
        bool changed = Expanded != expanded;
        Expanded = expanded;
        SetToolsVisible(expanded);
        if (changed)
            UpdateWindowGeometry();
    }

    internal static double ToolHeightLimit(double clientHeight, double handleHeight) =>
        Math.Clamp((clientHeight - handleHeight) / 3, 0, MaximumToolHeight);

    internal void FitInitialMedia(double aspect, Size defaultSize)
    {
        if (!double.IsFinite(aspect) || aspect <= 0 || Expanded || owner.WindowState != WindowState.Normal ||
            Math.Abs(owner.ActualWidth - defaultSize.Width) > 3 || Math.Abs(owner.ActualHeight - defaultSize.Height) > 3)
            return;
        IntPtr hwnd = new WindowInteropHelper(owner).Handle;
        if (hwnd == IntPtr.Zero || !Native.GetWindowRect(hwnd, out var native)) return;
        var work = Forms.Screen.FromHandle(hwnd).WorkingArea;
        var dpi = VisualTreeHelper.GetDpi(owner);
        double otherHeight = handle.ActualHeight;
        double availableWidth = Math.Min(owner.MaxWidth, work.Width / dpi.DpiScaleX);
        double availableHeight = Math.Min(owner.MaxHeight, work.Height / dpi.DpiScaleY);
        double minimum = Math.Max(owner.MinHeight - otherHeight, owner.MinWidth / aspect);
        double maximum = Math.Min(availableHeight - otherHeight, availableWidth / aspect);
        if (maximum <= 0 || minimum > maximum) return;

        double stage = Math.Clamp(Math.Min(defaultSize.Width / aspect, defaultSize.Height - otherHeight), minimum, maximum);
        int width = Math.Min(work.Width, (int)Math.Round(stage * aspect * dpi.DpiScaleX));
        int height = Math.Min(work.Height, (int)Math.Round((stage + otherHeight) * dpi.DpiScaleY));
        int left = Math.Clamp(native.Left + (native.Right - native.Left - width) / 2, work.Left, work.Right - width);
        int top = Math.Clamp(native.Top + (native.Bottom - native.Top - height) / 2, work.Top, work.Bottom - height);
        Native.SetWindowPos(hwnd, IntPtr.Zero, left, top, width, height, KeepActivationAndZOrder);
    }

    internal static PixelRect GrowWithinWorkArea(PixelRect window, PixelRect workArea, int requestedHeight)
    {
        int extra = Math.Clamp(requestedHeight, 0, Math.Max(0, workArea.Height - window.Height));
        if (extra == 0) return window;
        int height = window.Height + extra;
        int top = Math.Clamp(window.Top, workArea.Top, workArea.Bottom - height);
        return new PixelRect(window.Left, top, window.Width, height);
    }

    internal static PixelRect RestoreWithinWorkArea(PixelRect window, PixelRect workArea, int extraHeight, int upwardShift, int minimumHeight)
    {
        int height = Math.Max(Math.Min(window.Height, minimumHeight), window.Height - extraHeight);
        int top = height <= workArea.Height ? Math.Clamp(window.Top + upwardShift, workArea.Top, workArea.Bottom - height) : window.Top;
        return new PixelRect(window.Left, top, window.Width, height);
    }

    private void UpdateWindowGeometry()
    {
        if (!owner.IsVisible || owner.WindowState != WindowState.Normal || owner.ResizeMode == ResizeMode.NoResize ||
            Expanded == windowGrowth.HasValue || layout.ActualHeight <= 0 || layout.ActualWidth <= 0) return;

        IntPtr hwnd = new WindowInteropHelper(owner).Handle;
        if (hwnd == IntPtr.Zero || !Native.GetWindowRect(hwnd, out var nativeBounds)) return;

        var bounds = PixelRect.FromLTRB(nativeBounds.Left, nativeBounds.Top, nativeBounds.Right, nativeBounds.Bottom);
        var workArea = Forms.Screen.FromHandle(hwnd).WorkingArea;
        double dpi = VisualTreeHelper.GetDpi(owner).DpiScaleY;
        PixelRect target;
        if (Expanded)
        {
            // Ask for panel space once. Manual resizing and video auto-hide should then
            // change the visible client without repeatedly moving the native window.
            tools.Measure(new Size(layout.ActualWidth, double.PositiveInfinity));
            double height = Math.Min(tools.DesiredSize.Height, Math.Min(MaximumToolHeight,
                Math.Max(preferredToolsHeight, (layout.ActualHeight - handle.ActualHeight) / 2)));
            height = Math.Min(height, Math.Max(0, owner.MaxHeight - owner.ActualHeight));
            target = GrowWithinWorkArea(bounds, workArea, (int)Math.Round(height * dpi));
        }
        else
        {
            var growth = windowGrowth!.Value;
            if (growth == (0, 0))
            {
                // The user chose the entire window size during an interactive drag.
                windowGrowth = null;
                return;
            }
            target = RestoreWithinWorkArea(bounds, workArea, (int)Math.Round(growth.Height * dpi),
                (int)Math.Round(growth.UpwardShift * dpi), (int)Math.Ceiling(owner.MinHeight * dpi));
        }

        if (target != bounds && !Native.SetWindowPos(hwnd, IntPtr.Zero, target.Left, target.Top, target.Width, target.Height, KeepActivationAndZOrder)) return;
        windowGrowth = Expanded && target != bounds ? ((target.Height - bounds.Height) / dpi, (bounds.Top - target.Top) / dpi) : null;
    }

    internal void SetToolsVisible(bool visible)
    {
        var visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        if (toolsViewport.Visibility == visibility) return;
        if (!visible && tools.IsKeyboardFocusWithin) toggle.Focus();
        toolsViewport.Visibility = visibility;
        UpdateToggle(visible);
        if (visible) Motion.Enter(toolsViewport, 10);
    }

    private void UpdateToggle(bool visible)
    {
        arrow.RenderTransform = visible ? new RotateTransform(180) : Transform.Identity;
        handle.Background = visible ? PanelFill : StageFill;
        string caption = visible ? "Hide media tools" : "Show media tools";
        UI.LocalizedName(toggle, caption);
        toggle.ToolTip = Localization.Text(caption);
    }
}
