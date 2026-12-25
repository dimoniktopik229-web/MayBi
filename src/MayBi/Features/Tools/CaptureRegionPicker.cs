using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using Drawing = System.Drawing;
using Forms = System.Windows.Forms;

namespace MayBi;

// One native-positioned window per monitor avoids WPF's single-window DPI scaling
// across mixed-DPI displays. Selection coordinates always remain physical pixels.
internal sealed class CaptureRegionPicker
{
    private readonly List<RegionWindow> windows = new();
    private readonly TaskCompletionSource<Drawing.Rectangle?> result = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private Drawing.Point? origin;
    private Drawing.Rectangle selection;
    private bool dragging, closing;
    // An area for a recording gets the dashed line and its own bar; other areas keep the plain picker.
    private Func<Action,Action,RecordingAreaBar>? bar;
    internal static async Task<Drawing.Rectangle?> Pick(Func<Action,Action,RecordingAreaBar>? bar = null)
    {
        var picker = new CaptureRegionPicker { bar = bar };
        try
        {
            foreach (var monitor in Forms.Screen.AllScreens) picker.windows.Add(new RegionWindow(picker, monitor.Bounds));
            foreach (var window in picker.windows) window.Show();
            var active = picker.windows.FirstOrDefault(w => w.Bounds.Contains(Forms.Cursor.Position)) ?? picker.windows.First();
            active.Activate(); active.Focus(); return await picker.result.Task;
        }
        finally { picker.closing = true; foreach (var window in picker.windows) window.Close(); }
    }
    private void Cancel() => result.TrySetResult(null);
    private void Confirm() { if (selection.Width >= 4 && selection.Height >= 4) result.TrySetResult(selection); }
    private void Start(RegionWindow window)
    {
        GetCursorPos(out var p); origin = new(p.X, p.Y); selection = Drawing.Rectangle.Empty; dragging = true;
        window.CaptureMouse(); Redraw();
    }
    private void Move()
    {
        if (!dragging || origin is not Drawing.Point start) return;
        GetCursorPos(out var p); selection = Normalize(start, new(p.X, p.Y)); Redraw();
    }
    internal static Drawing.Rectangle Normalize(Drawing.Point a, Drawing.Point b) => Drawing.Rectangle.FromLTRB(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Max(a.X, b.X), Math.Max(a.Y, b.Y));
    private void End(RegionWindow window) { Move(); dragging = false; window.ReleaseMouseCapture(); Redraw(); }
    private void Redraw() { foreach (var window in windows) window.Draw(selection, !dragging && selection.Width >= 4 && selection.Height >= 4); }
    private sealed class RegionWindow : Window
    {
        private readonly CaptureRegionPicker picker;
        private readonly Canvas canvas = new();
        private readonly Rectangle outline;
        private readonly RecordingAreaBar? bar;
        private readonly StackPanel help = new() { Orientation = Orientation.Vertical, Background = UI.Brush("#F01C2028"), Margin = new(0) };
        private readonly TextBlock hint = UI.Text("", 13, Brushes.White);
        private readonly Button confirm;
        internal Drawing.Rectangle Bounds { get; }
        internal RegionWindow(CaptureRegionPicker picker, Drawing.Rectangle bounds)
        {
            this.picker = picker; Bounds = bounds;
            outline = picker.bar == null ? new() { Stroke = Brushes.White, StrokeThickness = 2, Fill = UI.Brush("#3066B8FF"), IsHitTestVisible = false } : RecordingFrame.Outline();
            Title = "MayBi · " + Localization.Text("Select an area"); ShowInTaskbar = false; WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize; AllowsTransparency = true; Topmost = true; Background = UI.Brush(picker.bar == null ? "#40000000" : "#66000000");
            Width = bounds.Width; Height = bounds.Height; Left = bounds.Left; Top = bounds.Top; Cursor = Cursors.Cross;
            Content = canvas; canvas.Background = Brushes.Transparent; canvas.Children.Add(outline);
            hint.Text = Localization.Text("Drag to select · Enter to confirm · Esc to cancel"); hint.Margin = new(12); help.Children.Add(hint);
            confirm = UI.CaptionButton("Use this area", picker.Confirm, true); confirm.Margin = new(12, 0, 12, 8); confirm.Visibility = Visibility.Collapsed; help.Children.Add(confirm);
            var cancel = UI.CaptionButton("Cancel", picker.Cancel); cancel.Margin = new(12, 0, 12, 8); help.Children.Add(cancel);
            if (picker.bar != null)
            {
                bar = picker.bar(picker.Confirm, picker.Cancel); bar.Visibility = Visibility.Collapsed; canvas.Children.Add(bar);
                confirm.Visibility = cancel.Visibility = Visibility.Collapsed;
            }
            canvas.Children.Add(help); Canvas.SetLeft(help, 24); Canvas.SetTop(help, 24);
            SourceInitialized += (_, _) => { var handle = new WindowInteropHelper(this).Handle; SetWindowPos(handle, new IntPtr(-1), bounds.Left, bounds.Top, bounds.Width, bounds.Height, 0x0040); };
            PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) { picker.Cancel(); e.Handled = true; } if (e.Key == Key.Enter) { picker.Confirm(); e.Handled = true; } };
            MouseLeftButtonDown += (_, e) => { if (e.OriginalSource is DependencyObject d && IsHelp(d)) return; picker.Start(this); e.Handled = true; };
            MouseMove += (_, _) => picker.Move(); MouseLeftButtonUp += (_, e) => { if (!picker.dragging) return; picker.End(this); e.Handled = true; };
            Closed += (_, _) => { if (!picker.closing) picker.Cancel(); };
        }
        private bool IsHelp(DependencyObject item) { for (DependencyObject? node = item; node != null; node = VisualTreeHelper.GetParent(node)) if (node == help || node == bar && bar != null) return true; return false; }
        private void DrawBar(Drawing.Rectangle selected, bool ready)
        {
            help.Visibility = selected.Width > 0 ? Visibility.Collapsed : Visibility.Visible;
            // One bar only: on the display that holds the lower middle of the area.
            bool mine = ready && Bounds.Contains(new Drawing.Point(selected.Left + selected.Width / 2, selected.Bottom - 1));
            bar!.Visibility = mine ? Visibility.Visible : Visibility.Collapsed; if (!mine) return;
            bar.Show(selected.Width, selected.Height); bar.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            Point a = PointFromScreen(new Point(selected.Left, selected.Top)), b = PointFromScreen(new Point(selected.Right, selected.Bottom));
            var place = RecordingAreaBar.Place(new Rect(a, b), bar.DesiredSize, new Size(ActualWidth, ActualHeight));
            Canvas.SetLeft(bar, place.X); Canvas.SetTop(bar, place.Y);
        }
        internal void Draw(Drawing.Rectangle selected, bool ready)
        {
            var part = Drawing.Rectangle.Intersect(Bounds, selected);
            outline.Visibility = part.Width > 0 && part.Height > 0 ? Visibility.Visible : Visibility.Collapsed;
            if (outline.Visibility == Visibility.Visible)
            {
                Point a = PointFromScreen(new Point(part.Left, part.Top)), b = PointFromScreen(new Point(part.Right, part.Bottom));
                Canvas.SetLeft(outline, a.X); Canvas.SetTop(outline, a.Y); outline.Width = Math.Max(0, b.X - a.X); outline.Height = Math.Max(0, b.Y - a.Y);
            }
            if (bar != null) { DrawBar(selected, ready); return; }
            confirm.Visibility = ready ? Visibility.Visible : Visibility.Collapsed;
            hint.Text = ready ? $"{selected.Width} × {selected.Height} · " + Localization.Text("Enter to confirm · Esc to cancel") : Localization.Text("Drag to select · Enter to confirm · Esc to cancel");
        }
    }
    [StructLayout(LayoutKind.Sequential)] private struct NativePoint { internal int X, Y; }
    [DllImport("user32.dll")] private static extern bool GetCursorPos(out NativePoint point);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);
}
