using System;
using System.Windows;
using System.Windows.Interop;

namespace MayBi;

internal sealed partial class MayFinderWindow
{
    // Screen pixels of the right (tools) or left (traffic) capsule while it is shown, so other companions of the island keep clear of it.
    internal Rect? RightCapsuleScreenBounds()=>ShownBounds(tools);
    internal Rect? LeftCapsuleScreenBounds()=>ShownBounds(traffic);
    // The activity capsule and its open carousel, while shown.
    internal System.Collections.Generic.List<Rect> ActivityScreenBounds()
    {
        var list=new System.Collections.Generic.List<Rect>();
        if(activitySurface==null)return list;
        if(ShownBounds(activitySurface.FrontWindow) is Rect front)list.Add(front);
        if(ShownBounds(activitySurface.ReelWindow) is Rect reel)list.Add(reel);
        return list;
    }
    private Rect? ShownBounds(Window window)
    {
        if(disposed||!window.IsVisible)return null;
        var handle=new WindowInteropHelper(window).Handle;
        if(handle==IntPtr.Zero||!Native.GetWindowRect(handle,out var r)||r.Right<=r.Left)return null;
        // The window of a strip reaches to the island; only what is drawn counts.
        if(Strip&&(window==traffic||window==tools)&&window.Content is SurfaceBorder strip)
        {
            var drawn=strip.Contour.Bounds;drawn.Intersect(new Rect(0,0,window.ActualWidth,window.ActualHeight));if(drawn.IsEmpty)return null;
            double scale=System.Windows.Media.VisualTreeHelper.GetDpi(window).DpiScaleX;return new Rect(r.Left+drawn.X*scale,r.Top+drawn.Y*scale,drawn.Width*scale,drawn.Height*scale);
        }
        return new Rect(r.Left,r.Top,r.Right-r.Left,r.Bottom-r.Top);
    }

    private bool IsRightCapsuleSource(FrameworkElement? invoker)=>invoker!=null&&(ReferenceEquals(invoker,tools)||Window.GetWindow(invoker)==tools);

    private void CloseRightCapsulePanel()
    {
        // Reuse normal cancellation and native preview rollback for the owned popup family.
        MayFinderDevicePicker.DismissForHost(flyout);
        HidePanel();
        // An applied visibility choice takes effect immediately, including during an exit animation.
        flyout.Hide();notices?.Hide();
    }

    private void UpdateRightCapsuleVisibility()
    {
        bool visible=RightShown&&!disposed&&island.IsVisible&&!island.GameSuppressed&&
            !app.DesktopLibraryVisible&&activitySurface?.ReelOpen!=true;
        if(visible){if(!tools.IsVisible)tools.Show();}
        else if(tools.IsVisible)tools.Hide();
    }
}
