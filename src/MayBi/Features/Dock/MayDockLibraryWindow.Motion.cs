using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;

namespace MayBi;

internal sealed partial class MayDockLibraryWindow
{
    private readonly Grid libraryPageSurface = new();
    private readonly TranslateTransform libraryPageShift = new();
    private readonly ScaleTransform libraryOpenScale = new(1, 1);
    private readonly TranslateTransform libraryOpenShift = new();
    private Image? libraryOutgoingPage;
    private int libraryPageMotionVersion, libraryWindowMotionVersion;
    private bool libraryMotionClosing;
    private bool LibraryMotionEnabled => Motion.Enabled && !Motion.SimplifyEffects &&
        !app.Settings.ReduceMotion && !Accessibility.HighContrast;

    private void InitializeLibraryMotion()
    {
        // Animate a page as a single visual without moving the header, navigation,
        // backdrop or HWND. The live controls remain the actual input targets.
        foreach (UIElement element in viewport.Children.Cast<UIElement>().ToArray())
        {
            viewport.Children.Remove(element);
            libraryPageSurface.Children.Add(element);
        }
        viewport.Children.Add(libraryPageSurface);
        viewport.ClipToBounds = true;
        libraryPageSurface.RenderTransform = libraryPageShift;
        root.RenderTransformOrigin = new Point(.5, .5);
        root.RenderTransform = new TransformGroup { Children = { libraryOpenScale, libraryOpenShift } };
        app.SettingsChanged += LibraryMotionSettingsChanged;
        Closed += (_, _) =>
        {
            app.SettingsChanged -= LibraryMotionSettingsChanged;
            ResetLibraryPageMotion();
            ResetLibraryWindowMotion();
        };
    }

    private void LibraryMotionSettingsChanged()
    {
        if (LibraryMotionEnabled) return;
        bool finishClose = libraryMotionClosing;
        ResetLibraryPageMotion();
        ResetLibraryWindowMotion();
        if (finishClose && !closed) Close();
    }

    private void OpenWithLibraryMotion()
    {
        ResetLibraryWindowMotion();
        if (!LibraryMotionEnabled) return;
        string edge = coordinator.LibraryDock?.SurfaceSettings.MayDockEdge ?? app.Settings.MayDockEdge;
        bool horizontal = edge is "Left" or "Right";
        double offset = edge is "Top" or "Left" ? -16 : 16;
        root.Opacity = .15;
        libraryOpenScale.ScaleX = libraryOpenScale.ScaleY = .985;
        if (horizontal) libraryOpenShift.X = offset; else libraryOpenShift.Y = offset;
        AnimateLibraryValue(root, OpacityProperty, 1, 200);
        AnimateLibraryValue(libraryOpenScale, ScaleTransform.ScaleXProperty, 1, 250);
        AnimateLibraryValue(libraryOpenScale, ScaleTransform.ScaleYProperty, 1, 250);
        AnimateLibraryValue(libraryOpenShift, horizontal ? TranslateTransform.XProperty : TranslateTransform.YProperty, 0, 250);
    }

    // The person leaves without choosing anything, so the keyboard goes back to the window the library was opened over.
    private readonly IntPtr openedOver = Native.GetForegroundWindow();
    private bool leaving;
    internal void LeaveToPrevious() => leaving = IsActive && !coordinator.Fixture;
    private void ReturnFocus() { ProbeTrace.Add($"library closed, leaving {leaving}, opened over {openedOver:X}"); if (leaving && Native.IsWindowVisible(openedOver)) RunKeyHook.BringForward(openedOver); }

    private void CloseWithLibraryMotion()
    {
        if (closed || libraryMotionClosing) return;
        LeaveToPrevious();
        // External focus changes, launch and coordinator teardown still use Close()
        // directly, so an exit never delays another application's activation.
        if (!LibraryMotionEnabled || dragging || !IsActive) { Close(); return; }
        libraryMotionClosing = true;
        int version = ++libraryWindowMotionVersion;
        ResetLibraryPageMotion();
        string edge = coordinator.LibraryDock?.SurfaceSettings.MayDockEdge ?? app.Settings.MayDockEdge;
        bool horizontal = edge is "Left" or "Right";
        double offset = edge is "Top" or "Left" ? -10 : 10;
        AnimateLibraryValue(libraryOpenScale, ScaleTransform.ScaleXProperty, .99, 125);
        AnimateLibraryValue(libraryOpenScale, ScaleTransform.ScaleYProperty, .99, 125);
        AnimateLibraryValue(libraryOpenShift, horizontal ? TranslateTransform.XProperty : TranslateTransform.YProperty, offset, 125);
        AnimateLibraryValue(root, OpacityProperty, 0, 125, () =>
        {
            if (!closed && libraryMotionClosing && version == libraryWindowMotionVersion) Close();
        });
    }

    private void ResetLibraryWindowMotion()
    {
        libraryWindowMotionVersion++;
        libraryMotionClosing = false;
        root.BeginAnimation(OpacityProperty, null); root.Opacity = 1;
        foreach (DependencyProperty property in new[] { ScaleTransform.ScaleXProperty, ScaleTransform.ScaleYProperty })
        { libraryOpenScale.BeginAnimation(property, null); libraryOpenScale.SetValue(property, 1d); }
        foreach (DependencyProperty property in new[] { TranslateTransform.XProperty, TranslateTransform.YProperty })
        { libraryOpenShift.BeginAnimation(property, null); libraryOpenShift.SetValue(property, 0d); }
    }

    private void TransitionLibraryPage(int direction, bool animate, Action render)
    {
        bool enabled = animate && LibraryMotionEnabled && IsVisible && !dragging && !libraryMotionClosing;
        BitmapSource? outgoing = enabled ? CaptureLibraryPage() : null;
        // A focused tile may be rebuilt by Render. Keep navigation on the same
        // tile ordinal, while leaving search and editor focus entirely alone.
        int focusedTile = visibleButtons.FindIndex(button => button.IsKeyboardFocusWithin);
        render();
        if (focusedTile >= 0 && visibleButtons.Count > 0)
            visibleButtons[Math.Min(focusedTile, visibleButtons.Count - 1)].Focus();
        if (!enabled) return;
        int version = libraryPageMotionVersion;
        double distance = Math.Clamp(viewport.ActualWidth * .065, 32, 76) * Math.Sign(direction);
        if (outgoing != null)
        {
            var shift = new TranslateTransform();
            libraryOutgoingPage = new Image
            {
                Source = outgoing, Stretch = Stretch.Fill, IsHitTestVisible = false,
                Focusable = false, RenderTransform = shift
            };
            Panel.SetZIndex(libraryOutgoingPage, 20);
            viewport.Children.Add(libraryOutgoingPage);
            AnimateLibraryValue(shift, TranslateTransform.XProperty, -distance, 220);
            AnimateLibraryValue(libraryOutgoingPage, OpacityProperty, 0, 180);
        }
        libraryPageShift.X = distance;
        libraryPageSurface.Opacity = outgoing == null ? .2 : .35;
        AnimateLibraryValue(libraryPageShift, TranslateTransform.XProperty, 0, 240);
        AnimateLibraryValue(libraryPageSurface, OpacityProperty, 1, 240, () =>
        {
            if (!closed && version == libraryPageMotionVersion) ResetLibraryPageMotion();
        });
    }

    private BitmapSource? CaptureLibraryPage()
    {
        if (viewport.ActualWidth < 1 || viewport.ActualHeight < 1) return null;
        // Bound transient bitmap memory on very large monitors. A fast reversal
        // captures the current composite and replaces the previous bitmap.
        double scale = Math.Min(1, 1600 / Math.Max(viewport.ActualWidth, viewport.ActualHeight));
        int width = Math.Max(1, (int)Math.Ceiling(viewport.ActualWidth * scale));
        int height = Math.Max(1, (int)Math.Ceiling(viewport.ActualHeight * scale));
        try
        {
            var bitmap = new RenderTargetBitmap(width, height, 96 * scale, 96 * scale, PixelFormats.Pbgra32);
            bitmap.Render(viewport); bitmap.Freeze(); return bitmap;
        }
        catch (InvalidOperationException) { return null; }
        catch (ArgumentException) { return null; }
    }

    private void ResetLibraryPageMotion()
    {
        libraryPageMotionVersion++;
        libraryPageShift.BeginAnimation(TranslateTransform.XProperty, null); libraryPageShift.X = 0;
        libraryPageSurface.BeginAnimation(OpacityProperty, null); libraryPageSurface.Opacity = 1;
        if (libraryOutgoingPage == null) return;
        viewport.Children.Remove(libraryOutgoingPage);
        libraryOutgoingPage.Source = null;
        libraryOutgoingPage = null;
    }

    private static void AnimateLibraryValue(DependencyObject target, DependencyProperty property, double destination, double milliseconds, Action? complete = null)
    {
        var animated = (IAnimatable)target;
        double from = (double)target.GetValue(property);
        animated.BeginAnimation(property, null); target.SetValue(property, destination);
        var animation = new DoubleAnimation(from, destination, TimeSpan.FromMilliseconds(milliseconds))
        { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }, FillBehavior = FillBehavior.Stop };
        Timeline.SetDesiredFrameRate(animation, Math.Clamp(Motion.FrameLimit, 15, 60));
        if (complete != null) animation.Completed += (_, _) => complete();
        animated.BeginAnimation(property, animation, HandoffBehavior.SnapshotAndReplace);
    }
}
