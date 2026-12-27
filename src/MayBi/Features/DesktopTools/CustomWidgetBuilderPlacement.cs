using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Microsoft.Win32;
using Forms = System.Windows.Forms;

namespace MayBi;

internal static class CustomWidgetBuilderPlacement
{
    internal static FrameworkElement Create(Settings draft, CustomWidgetDefinition active, Action changed) =>
        new PlacementEditor(draft, active, changed);

    internal static Rect? FindFreeSpace(Rect preferred, Rect work, double scale, bool snap, int grid, IEnumerable<Rect> occupied)
    {
        if (preferred.IsEmpty || work.IsEmpty || scale <= 0 || !double.IsFinite(scale)) return null;

        var blockers = occupied.Where(rect => !rect.IsEmpty).ToArray();
        bool Clear(Rect rect) => !blockers.Any(other => rect.Left < other.Right && other.Left < rect.Right &&
            rect.Top < other.Bottom && other.Top < rect.Bottom);
        if (Clear(preferred)) return preferred;

        double step = Math.Clamp(grid, 8, 64) * scale;
        double[] Axis(double begin, double end, double size, double current, Func<Rect, double> start, Func<Rect, double> finish)
        {
            double last = Math.Max(begin, end - size);
            var values = new HashSet<double> { begin, last };
            void Add(double value, Func<double, double> round)
            {
                double next = snap ? begin + round((value - begin) / step) * step : value;
                values.Add(Math.Clamp(next, begin, last));
            }
            Add(current, Math.Round);
            // Each obstacle excludes an interval of valid top-left positions on
            // either axis. Its two edges bound every remaining free region.
            foreach (var blocker in blockers)
            {
                Add(start(blocker) - size, Math.Floor);
                Add(finish(blocker), Math.Ceiling);
            }
            return values.Order().ToArray();
        }

        var xs = Axis(work.Left, work.Right, preferred.Width, preferred.X, rect => rect.Left, rect => rect.Right);
        var ys = Axis(work.Top, work.Bottom, preferred.Height, preferred.Y, rect => rect.Top, rect => rect.Bottom);
        double bestDistance = double.PositiveInfinity;
        Rect? best = null;
        foreach (double y in ys)
        foreach (double x in xs)
        {
            double dx = x - preferred.X, dy = y - preferred.Y;
            double distance = dx * dx + dy * dy;
            if (distance >= bestDistance) continue;
            var candidate = new Rect(x, y, preferred.Width, preferred.Height);
            if (!Clear(candidate)) continue;
            bestDistance = distance;
            best = candidate;
        }
        return best;
    }

    private sealed record Display(string Id, string Name, string Caption, Rect Bounds, Rect Work, double Scale, bool Primary);
    private sealed record DisplayChoice(string Id, string Caption);

    private sealed class MonitorMap : Canvas
    {
        protected override AutomationPeer OnCreateAutomationPeer() => new MonitorMapPeer(this);
        private sealed class MonitorMapPeer(MonitorMap owner) : FrameworkElementAutomationPeer(owner)
        {
            protected override string GetClassNameCore() => nameof(MonitorMap);
            protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Pane;
            protected override bool IsControlElementCore() => true;
            protected override bool IsContentElementCore() => true;
        }
    }

    private sealed class PlacementEditor : StackPanel
    {
        private readonly Settings draft;
        private readonly CustomWidgetDefinition active;
        private readonly Action changed;
        private readonly MayFinderAppearance.Palette palette;
        private readonly MonitorMap map = new() { Height = 176, Background = Brushes.Transparent, ClipToBounds = true };
        private readonly Canvas scenery = new() { IsHitTestVisible = false };
        private readonly Border footprint = new() { IsHitTestVisible = false, CornerRadius = new(3), BorderThickness = new(1.2) };
        private readonly Button marker = new() { Cursor = Cursors.SizeAll, Padding = new(0), BorderThickness = new(0) };
        private readonly ComboBox monitor = new() { DisplayMemberPath = nameof(DisplayChoice.Caption) };
        private readonly TextBox x = UI.Input("Horizontal position percent", "");
        private readonly TextBox y = UI.Input("Vertical position percent", "");
        private readonly TextBlock message;
        private readonly TextBlock fallback;
        private readonly Brush accent;
        private readonly Dictionary<CustomWidgetDefinition, Size> widgetSizes = new();
        private readonly Dictionary<string, Border> displayOutlines = new(StringComparer.Ordinal);
        private Display[] displays = [];
        private Display? defaultDisplay;
        private Rect desktop = Rect.Empty;
        private Point mapOffset;
        private double mapScale;
        private bool syncing;
        private bool snap;
        private bool crossedThreshold;
        private Point dragStart;
        private Point grab;
        private MonitoringPinPosition? dragPosition;

        internal PlacementEditor(Settings draft, CustomWidgetDefinition active, Action changed)
        {
            this.draft = draft;
            this.active = active;
            this.changed = changed;
            snap = draft.MayFinderMonitoringSnapToGrid;
            palette = MayFinderAppearance.For(draft);
            accent = Accessibility.HighContrast ? SystemColors.HighlightBrush : SettingsTheme.NeutralAccent;
            footprint.Background = Accessibility.HighContrast ? SystemColors.WindowBrush : new SolidColorBrush(((SolidColorBrush)SettingsTheme.NeutralAccent).Color) { Opacity = .32 };
            footprint.BorderBrush = accent;
            marker.Background = Brushes.Transparent;
            var hitTarget = new FrameworkElementFactory(typeof(Border));
            hitTarget.SetValue(Border.BackgroundProperty, Brushes.Transparent);
            marker.Template = new ControlTemplate(typeof(Button)) { VisualTree = hitTarget };
            marker.GotKeyboardFocus += (_, _) => footprint.BorderThickness = new(2.4);
            marker.LostKeyboardFocus += (_, _) => footprint.BorderThickness = new(1.2);
            string name = string.IsNullOrWhiteSpace(active.Name) ? Localization.Text("Custom widget") : active.Name;
            string help = Localization.Text("Drag the widget marker or move it with the arrow keys.");
            marker.ToolTip = name + "\n" + help;
            SetIdentity(marker, "move", "Move widget");
            AutomationProperties.SetHelpText(marker, help);
            SetIdentity(map, "map", "Widget placement map");
            map.Children.Add(scenery);
            map.Children.Add(footprint);
            map.Children.Add(marker);
            var mapFrame = new Border { Child = map, Background = palette.Tile, BorderBrush = palette.Line,
                BorderThickness = new(.7), CornerRadius = new(10), Margin = new(0, 0, 0, 10) };
            Children.Add(mapFrame);

            SetIdentity(monitor, "monitor", "Widget display");
            Children.Add(Field("Widget display", monitor));
            fallback = UI.Text("", 11, palette.Muted);
            fallback.Margin = new(0, 4, 0, 0);
            Children.Add(fallback);

            SetIdentity(x, "x", "Horizontal position percent");
            SetIdentity(y, "y", "Vertical position percent");
            var coordinates = new Grid { Margin = new(0, 8, 0, 0) };
            coordinates.ColumnDefinitions.Add(new());
            coordinates.ColumnDefinitions.Add(new());
            var horizontal = Field("X (%)", x);
            horizontal.Margin = new(0, 0, 6, 0);
            var vertical = Field("Y (%)", y);
            vertical.Margin = new(6, 0, 0, 0);
            Grid.SetColumn(vertical, 1);
            coordinates.Children.Add(horizontal);
            coordinates.Children.Add(vertical);
            Children.Add(coordinates);
            var coordinateHelp = UI.Caption("Widget placement uses the display’s work area.", 11, palette.Muted);
            coordinateHelp.Margin = new(0, 5, 0, 7);
            Children.Add(coordinateHelp);

            var snapToggle = new CheckBox { Content = Localization.Text("Snap this widget to grid"), IsChecked = snap };
            SetIdentity(snapToggle, "snap", "Snap this widget to grid");
            void ChangeSnap(object sender, RoutedEventArgs args) { snap = snapToggle.IsChecked == true; DrawScenery(); }
            snapToggle.Checked += ChangeSnap;
            snapToggle.Unchecked += ChangeSnap;
            Children.Add(snapToggle);

            var find = UI.CaptionButton("Find free space", FindSpace);
            var right = UI.CaptionButton("Align to right edge", AlignRight);
            SetIdentity(find, "find", "Find free space");
            SetIdentity(right, "right", "Align to right edge");
            find.Margin = new(0, 0, 6, 4);
            right.Margin = new(0, 0, 0, 4);
            var actions = new WrapPanel { Margin = new(0, 9, 0, 0) };
            actions.Children.Add(find);
            actions.Children.Add(right);
            Children.Add(actions);
            message = UI.Text("", 11, palette.Muted);
            message.Visibility = Visibility.Collapsed;
            Children.Add(message);

            monitor.SelectionChanged += (_, _) => SelectDisplay();
            ConnectCoordinate(x, true);
            ConnectCoordinate(y, false);
            map.SizeChanged += (_, _) => DrawScenery();
            marker.PreviewMouseLeftButtonDown += BeginDrag;
            marker.PreviewKeyDown += MoveWithKey;
            map.MouseMove += (_, e) => UpdateDrag(e.GetPosition(map));
            map.MouseLeftButtonUp += FinishDrag;
            map.LostMouseCapture += (_, _) => CancelDrag();
            Loaded += (_, _) => { SystemEvents.DisplaySettingsChanged += DisplaysChanged; ReadDisplays(); };
            Unloaded += (_, _) => { SystemEvents.DisplaySettingsChanged -= DisplaysChanged; CancelDrag(); };
        }

        private static void SetIdentity(DependencyObject control, string id, string caption)
        {
            AutomationProperties.SetAutomationId(control, "widget-builder-placement-" + id);
            UI.Named(control, Localization.Text(caption));
        }

        private StackPanel Field(string caption, Control control)
        {
            var field = new StackPanel();
            var label = UI.Caption(caption, 12, palette.Ink);
            label.Margin = new(0, 0, 0, 4);
            field.Children.Add(label);
            field.Children.Add(control);
            return field;
        }

        private static Rect WpfRect(System.Drawing.Rectangle rect) => new(rect.X, rect.Y, rect.Width, rect.Height);

        private void DisplaysChanged(object? sender, EventArgs e) => Dispatcher.BeginInvoke(new Action(() =>
        {
            if (IsLoaded) ReadDisplays();
        }));

        private void ReadDisplays()
        {
            CancelDrag();
            displays = Forms.Screen.AllScreens.Select((screen, index) => new Display(screen.DeviceName,
                screen.Primary ? Localization.Text("Primary display") : Localization.Format("Display {0}", index + 1),
                Localization.Format("Display {0} · {1} × {2}", index + 1, screen.Bounds.Width, screen.Bounds.Height) +
                    (screen.Primary ? " · " + Localization.Text("Primary") : ""),
                WpfRect(screen.Bounds), WpfRect(screen.WorkingArea), Native.Scale(screen), screen.Primary)).ToArray();
            var primary = displays.FirstOrDefault(display => display.Primary) ?? displays.FirstOrDefault();
            string? defaultId = primary == null ? null : MonitorFollowPolicy.Target(displays.Select(display => display.Id).ToArray(),
                primary.Id, draft.DisplayMode, draft.Monitor, Native.FollowMonitor);
            defaultDisplay = GetDisplay(defaultId);
            desktop = Rect.Empty;
            foreach (var display in displays) desktop.Union(display.Bounds);
            widgetSizes.Clear();
            RefreshChoices();
            DrawScenery();
        }

        private void RefreshChoices()
        {
            var position = CurrentPosition;
            syncing = true;
            var choices = new List<DisplayChoice> { new("", Localization.Text("Use island display")) };
            choices.AddRange(displays.Select(display => new DisplayChoice(display.Id, display.Caption)));
            bool disconnected = position.Monitor.Length > 0 && GetDisplay(position.Monitor) == null;
            if (disconnected) choices.Add(new(position.Monitor, Localization.Format("Disconnected display · {0}", position.Monitor)));
            monitor.ItemsSource = choices;
            monitor.SelectedItem = choices.First(choice => choice.Id == position.Monitor);
            monitor.IsEnabled = displays.Length > 0;
            fallback.Text = disconnected && defaultDisplay != null
                ? Localization.Format("Display {0} is disconnected. Using {1}.", position.Monitor, defaultDisplay.Name) : "";
            fallback.Visibility = fallback.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
            SetCoordinates(position);
            syncing = false;
        }

        private Display? GetDisplay(string? id) => displays.FirstOrDefault(display => display.Id == id);
        private Display? Resolve(string? id) => GetDisplay(id) ?? defaultDisplay;

        private static MonitoringPinPosition PositionOf(CustomWidgetDefinition widget) => new()
        {
            Monitor = widget.Position?.Monitor ?? "",
            X = widget.Position?.X is double x && double.IsFinite(x) ? Math.Clamp(x, 0, 1) : .85,
            Y = widget.Position?.Y is double y && double.IsFinite(y) ? Math.Clamp(y, 0, 1) : .25,
        };

        private MonitoringPinPosition CurrentPosition => PositionOf(active);

        private void SelectDisplay()
        {
            if (syncing || monitor.SelectedItem is not DisplayChoice option) return;
            var position = CurrentPosition;
            position.Monitor = option.Id;
            Commit(position);
        }

        private void SetCoordinates(MonitoringPinPosition position)
        {
            x.Text = (position.X * 100).ToString("0.##", Localization.DisplayCulture);
            y.Text = (position.Y * 100).ToString("0.##", Localization.DisplayCulture);
        }

        private void ConnectCoordinate(TextBox input, bool horizontal)
        {
            void Apply()
            {
                if (syncing || map.IsMouseCaptured) return;
                var position = CurrentPosition;
                string shown = ((horizontal ? position.X : position.Y) * 100).ToString("0.##", Localization.DisplayCulture);
                if (input.Text == shown) return;
                if ((double.TryParse(input.Text, NumberStyles.Float, Localization.DisplayCulture, out var value) ||
                    double.TryParse(input.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out value)) && double.IsFinite(value))
                {
                    if (horizontal) position.X = Math.Clamp(value / 100, 0, 1);
                    else position.Y = Math.Clamp(value / 100, 0, 1);
                    Commit(position);
                }
                SetCoordinates(CurrentPosition);
            }
            input.LostKeyboardFocus += (_, _) => Apply();
            input.PreviewKeyDown += (_, e) =>
            {
                if (e.Key == Key.Escape) SetCoordinates(CurrentPosition);
                else if (e.Key == Key.Enter) Apply();
                else return;
                e.Handled = true;
            };
        }

        private Size WidgetSize(CustomWidgetDefinition widget)
        {
            if (widgetSizes.TryGetValue(widget, out var size)) return size;
            double width = Math.Clamp(widget.Width, 160, 340);
            var visual = CustomWidgetBuilderPreview.Card(draft, widget);
            visual.Measure(new Size(width, double.PositiveInfinity));
            size = new(width, Math.Max(40, visual.DesiredSize.Height));
            widgetSizes.Add(widget, size);
            return size;
        }

        private Rect WidgetBounds(CustomWidgetDefinition widget, Display display, MonitoringPinPosition position) =>
            MayFinderMonitoringPlacement.Restore(display.Work, display.Scale, WidgetSize(widget), position);

        private Rect ToMap(Rect actual) => new(ToMap(actual.TopLeft), new Size(actual.Width * mapScale, actual.Height * mapScale));
        private Point ToMap(Point actual) => new(mapOffset.X + (actual.X - desktop.X) * mapScale, mapOffset.Y + (actual.Y - desktop.Y) * mapScale);
        private Point ToDesktop(Point point) => new(desktop.X + (point.X - mapOffset.X) / mapScale, desktop.Y + (point.Y - mapOffset.Y) / mapScale);

        private void DrawScenery()
        {
            scenery.Children.Clear();
            displayOutlines.Clear();
            if (desktop.IsEmpty || map.ActualWidth <= 28 || map.ActualHeight <= 28 || desktop.Width <= 0 || desktop.Height <= 0)
            {
                mapScale = 0;
                DrawMarker();
                return;
            }

            mapScale = Math.Min((map.ActualWidth - 28) / desktop.Width, (map.ActualHeight - 28) / desktop.Height);
            mapOffset = new((map.ActualWidth - desktop.Width * mapScale) / 2, (map.ActualHeight - desktop.Height * mapScale) / 2);
            foreach (var display in displays)
            {
                var screen = ToMap(display.Bounds);
                var work = ToMap(display.Work);
                displayOutlines[display.Id] = AddBox(screen, palette.Surface, palette.Line, 1, 5);
                AddBox(work, palette.Tile, null, 0, 3);
                if (snap) DrawGrid(display, work);
                if (screen.Width >= 56 && screen.Height >= 28)
                {
                    var label = UI.Text(display.Name, 10, palette.Ink);
                    label.TextTrimming = TextTrimming.CharacterEllipsis;
                    label.TextWrapping = TextWrapping.NoWrap;
                    label.MaxWidth = screen.Width - 12;
                    label.Measure(new Size(label.MaxWidth, double.PositiveInfinity));
                    Canvas.SetLeft(label, screen.X + 6);
                    Canvas.SetTop(label, screen.Bottom - label.DesiredSize.Height - 3);
                    scenery.Children.Add(label);
                }
            }

            foreach (var widget in draft.CustomIslandWidgets.Where(widget => widget.Enabled && widget.Id != active.Id))
            {
                var position = PositionOf(widget);
                var target = Resolve(position.Monitor);
                if (target == null) continue;
                var bounds = WidgetBounds(widget, target, position);
                if (!bounds.IsEmpty) AddBox(ToMap(bounds), palette.Muted, palette.Ink, .65, 2);
            }
            DrawMarker();
        }

        private Border AddBox(Rect bounds, Brush background, Brush? border, double thickness, double radius)
        {
            var box = new Border { Background = background, BorderBrush = border, BorderThickness = new(thickness), CornerRadius = new(radius) };
            Position(box, bounds);
            scenery.Children.Add(box);
            return box;
        }

        private void DrawGrid(Display display, Rect work)
        {
            double step = Math.Clamp(draft.MayFinderMonitoringGridSize, 8, 64) * display.Scale * mapScale;
            if (step <= 0) return;
            step *= Math.Max(1, Math.Ceiling(9 / step));
            void Line(double x1, double y1, double x2, double y2) => scenery.Children.Add(new Line
            {
                X1 = x1, Y1 = y1, X2 = x2, Y2 = y2, Stroke = palette.Muted, StrokeThickness = .55, Opacity = .28,
            });
            for (double x = work.Left + step; x < work.Right; x += step) Line(x, work.Top, x, work.Bottom);
            for (double y = work.Top + step; y < work.Bottom; y += step) Line(work.Left, y, work.Right, y);
        }

        private static void Position(FrameworkElement element, Rect bounds)
        {
            Canvas.SetLeft(element, bounds.X);
            Canvas.SetTop(element, bounds.Y);
            element.Width = bounds.Width;
            element.Height = bounds.Height;
        }

        private void DrawMarker()
        {
            var position = dragPosition ?? CurrentPosition;
            var display = Resolve(position.Monitor);
            foreach (var (id, outline) in displayOutlines)
            {
                bool selected = display?.Id == id;
                outline.BorderBrush = selected ? accent : palette.Line;
                outline.BorderThickness = new(selected ? 1.4 : 1);
            }
            var bounds = mapScale > 0 && display != null ? WidgetBounds(active, display, position) : Rect.Empty;
            footprint.Visibility = marker.Visibility = bounds.IsEmpty ? Visibility.Collapsed : Visibility.Visible;
            if (bounds.IsEmpty) return;
            var painted = ToMap(bounds);
            Position(footprint, painted);
            double width = Math.Max(26, painted.Width), height = Math.Max(22, painted.Height);
            Position(marker, new Rect(painted.X + (painted.Width - width) / 2, painted.Y + (painted.Height - height) / 2, width, height));
        }

        private void BeginDrag(object sender, MouseButtonEventArgs e)
        {
            var position = CurrentPosition;
            var display = Resolve(position.Monitor);
            if (display == null || mapScale <= 0) return;
            var bounds = WidgetBounds(active, display, position);
            if (bounds.IsEmpty || bounds.Width <= 0 || bounds.Height <= 0) return;
            marker.Focus();
            dragStart = e.GetPosition(map);
            Point point = ToDesktop(dragStart);
            grab = new(Math.Clamp((point.X - bounds.X) / bounds.Width, 0, 1), Math.Clamp((point.Y - bounds.Y) / bounds.Height, 0, 1));
            crossedThreshold = false;
            map.CaptureMouse();
            e.Handled = true;
        }

        private void UpdateDrag(Point mapPoint)
        {
            if (!map.IsMouseCaptured || mapScale <= 0) return;
            crossedThreshold |= Math.Abs(mapPoint.X - dragStart.X) >= SystemParameters.MinimumHorizontalDragDistance ||
                Math.Abs(mapPoint.Y - dragStart.Y) >= SystemParameters.MinimumVerticalDragDistance;
            if (!crossedThreshold) return;

            Point point = ToDesktop(mapPoint);
            var display = displays.FirstOrDefault(candidate => candidate.Bounds.Contains(point));
            dragPosition = null;
            if (display != null)
            {
                var size = WidgetSize(active);
                var topLeft = new Point(point.X - grab.X * Math.Min(display.Work.Width, size.Width * display.Scale),
                    point.Y - grab.Y * Math.Min(display.Work.Height, size.Height * display.Scale));
                var bounds = MayFinderMonitoringPlacement.ClampAndSnap(display.Work, display.Scale, size, topLeft,
                    snap, draft.MayFinderMonitoringGridSize);
                if (!bounds.IsEmpty) dragPosition = SavePosition(display, bounds);
            }
            SetCoordinates(dragPosition ?? CurrentPosition);
            DrawMarker();
        }

        private void FinishDrag(object sender, MouseButtonEventArgs e)
        {
            if (!map.IsMouseCaptured) return;
            UpdateDrag(e.GetPosition(map));
            var position = dragPosition;
            CancelDrag();
            if (position != null) Commit(position);
            e.Handled = true;
        }

        private void CancelDrag()
        {
            crossedThreshold = false;
            if (map.IsMouseCaptured) map.ReleaseMouseCapture();
            if (dragPosition == null) return;
            dragPosition = null;
            SetCoordinates(CurrentPosition);
            DrawMarker();
        }

        private void MoveWithKey(object sender, KeyEventArgs e)
        {
            if (map.IsMouseCaptured)
            {
                if (e.Key == Key.Escape) { CancelDrag(); e.Handled = true; }
                return;
            }
            var direction = e.Key switch
            {
                Key.Left => new Vector(-1, 0), Key.Right => new Vector(1, 0),
                Key.Up => new Vector(0, -1), Key.Down => new Vector(0, 1), _ => new Vector(),
            };
            if (direction.LengthSquared == 0) return;
            var position = CurrentPosition;
            var display = Resolve(position.Monitor);
            if (display == null) return;
            var bounds = WidgetBounds(active, display, position);
            if (bounds.IsEmpty) return;
            int gridSize = draft.MayFinderMonitoringGridSize;
            double step = snap ? Math.Clamp(gridSize, 8, 64) * display.Scale :
                (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) ? 10 : 1) * display.Scale;
            double MoveAxis(double value, double min, double sign)
            {
                if (sign == 0 || !snap) return value + sign * step;
                double relative = (value - min) / step;
                double gridLine = sign > 0 ? Math.Floor(relative + 1e-9) + 1 : Math.Ceiling(relative - 1e-9) - 1;
                return min + gridLine * step;
            }
            var topLeft = new Point(MoveAxis(bounds.X, display.Work.Left, direction.X), MoveAxis(bounds.Y, display.Work.Top, direction.Y));
            var next = MayFinderMonitoringPlacement.ClampAndSnap(display.Work, display.Scale, WidgetSize(active),
                topLeft, false, gridSize);
            if (!next.IsEmpty) Commit(SavePosition(display, next));
            e.Handled = true;
        }

        private MonitoringPinPosition SavePosition(Display display, Rect bounds)
        {
            var old = CurrentPosition;
            string storedMonitor = display == Resolve(old.Monitor) ? old.Monitor : display.Id;
            return MayFinderMonitoringPlacement.Save(storedMonitor, display.Work, bounds);
        }

        private void AlignRight()
        {
            var position = CurrentPosition;
            position.X = 1;
            Commit(position);
        }

        private void FindSpace()
        {
            var position = CurrentPosition;
            var display = Resolve(position.Monitor);
            if (display == null) return;
            var others = draft.CustomIslandWidgets.Where(widget => widget.Enabled && widget.Id != active.Id).Select(widget =>
            {
                var other = PositionOf(widget);
                return Resolve(other.Monitor) == display ? WidgetBounds(widget, display, other) : Rect.Empty;
            });
            var found = FindFreeSpace(WidgetBounds(active, display, position), display.Work, display.Scale,
                snap, draft.MayFinderMonitoringGridSize, others);
            if (found.HasValue) Commit(SavePosition(display, found.Value));
            message.Text = Localization.Text(found.HasValue ? "Free space found on this display." : "No free space for this widget on this display.");
            message.Visibility = Visibility.Visible;
        }

        private void Commit(MonitoringPinPosition next)
        {
            var previous = CurrentPosition;
            if (next.Monitor == previous.Monitor && Math.Abs(next.X - previous.X) < 1e-9 && Math.Abs(next.Y - previous.Y) < 1e-9)
                return;
            active.Position = next;
            message.Visibility = Visibility.Collapsed;
            if (next.Monitor != previous.Monitor)
            {
                RefreshChoices();
                DrawScenery();
            }
            else
            {
                SetCoordinates(next);
                DrawMarker();
            }
            changed();
        }
    }
}
