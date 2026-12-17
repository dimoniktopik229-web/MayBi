using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;
using Forms=System.Windows.Forms;

namespace MayBi;

internal static class AdjacentContextMenu
{
    // shadow: transparent room around the visible surface, not counted
    // against the limits.
    internal static void FitRoot(ContextMenu menu,Thickness? shadow=null)
    {
        if(menu.PlacementTarget is not Visual anchor||PresentationSource.FromVisual(anchor) is not HwndSource source)return;
        var area=Forms.Screen.FromHandle(source.Handle).WorkingArea;
        var dpi=VisualTreeHelper.GetDpi(anchor);var room=shadow??default;
        // Preserve enough room above or below a wide menu on small displays.
        menu.SetCurrentValue(FrameworkElement.MaxHeightProperty,Math.Min(580,area.Height*.62/dpi.DpiScaleY)+room.Top+room.Bottom);
        menu.SetCurrentValue(FrameworkElement.MaxWidthProperty,Math.Min(460,area.Width*.84/dpi.DpiScaleX)+room.Left+room.Right);
    }

    // shadow: transparent room that both the parent menu window and the
    // submenu window keep around their surfaces (MayDock menus). Placement
    // works on the surfaces, so the submenu still sits right next to its parent.
    internal static void Configure(Popup popup,MenuItem anchor,Thickness? shadow=null)
    {
        if(popup.Placement==PlacementMode.Custom)return;
        popup.PlacementTarget=anchor;
        popup.HorizontalOffset=0;
        popup.VerticalOffset=0;
        popup.CustomPopupPlacementCallback=(size,_,_)=>Position(popup,anchor,size,shadow??default);
        popup.Placement=PlacementMode.Custom;
        if(popup.Child is FrameworkElement surface)
        {
            double min=surface.MinWidth,max=surface.MaxWidth,height=surface.MaxHeight;
            popup.Closed+=(_,_)=>
            {
                surface.SetCurrentValue(FrameworkElement.MaxWidthProperty,max);
                surface.SetCurrentValue(FrameworkElement.MinWidthProperty,min);
                surface.SetCurrentValue(FrameworkElement.MaxHeightProperty,height);
            };
        }
    }

    private static CustomPopupPlacement[] Position(Popup popup,MenuItem anchor,Size size,Thickness shadow)
    {
        if(PresentationSource.FromVisual(anchor) is not HwndSource source
            ||!Native.GetWindowRect(source.Handle,out var parentPixels))return [];
        var origin=anchor.PointToScreen(new Point());
        var display=Forms.Screen.FromHandle(source.Handle).WorkingArea;
        var dpi=VisualTreeHelper.GetDpi(anchor);
        double l=shadow.Left*dpi.DpiScaleX,t=shadow.Top*dpi.DpiScaleY,r=shadow.Right*dpi.DpiScaleX,b=shadow.Bottom*dpi.DpiScaleY;
        var parent=new Rect(parentPixels.Left+l,parentPixels.Top+t,Math.Max(1,parentPixels.Right-parentPixels.Left-l-r),Math.Max(1,parentPixels.Bottom-parentPixels.Top-t-b));
        var work=new Rect(display.X,display.Y,display.Width,display.Height);
        var desired=new Size(Math.Max(1,size.Width-l-r),Math.Max(1,size.Height-t-b));
        // WPF supplies Popup child size and consumes the offset in device pixels.
        var position=Place(origin,parent,work,desired,Math.Ceiling(3*dpi.DpiScaleX),SystemParameters.MenuDropAlignment);
        if(position.IsEmpty)return [new(new Point(parent.Right-origin.X-l,-t),PopupPrimaryAxis.None)];
        if(popup.Child is FrameworkElement surface)
        {
            if(position.Width+1<desired.Width)
            {
                surface.MinWidth=Math.Min(surface.MinWidth,position.Width/dpi.DpiScaleX);
                surface.MaxWidth=position.Width/dpi.DpiScaleX;
            }
            if(position.Height+1<desired.Height)surface.MaxHeight=position.Height/dpi.DpiScaleY;
        }
        return [new(new Point(position.X-origin.X-l,position.Y-origin.Y-t),PopupPrimaryAxis.None)];
    }

    internal static Rect Place(Point anchor,Rect parent,Rect work,Size desired,double gap,bool preferLeft)
    {
        double left=Math.Max(0,parent.Left-work.Left-gap);
        double right=Math.Max(0,work.Right-parent.Right-gap);
        double above=Math.Max(0,parent.Top-work.Top-gap);
        double below=Math.Max(0,work.Bottom-parent.Bottom-gap);
        double width=Math.Min(work.Width,desired.Width);
        double height=Math.Min(work.Height,desired.Height);

        if((preferLeft?left:right)>=width)return Side(preferLeft,width,height);
        if((preferLeft?right:left)>=width)return Side(!preferLeft,width,height);
        if(below>=height||above>=height)return Vertical(below>=height,width,height);

        double sideWidth=Math.Max(left,right),verticalHeight=Math.Max(above,below);
        if(sideWidth<1&&verticalHeight<1)return Rect.Empty;
        if(sideWidth*height>=width*verticalHeight)return Side(left>right,sideWidth,height);
        return Vertical(below>=above,width,verticalHeight);

        Rect Side(bool onLeft,double w,double h)=>
            new(onLeft?parent.Left-gap-w:parent.Right+gap,Math.Clamp(anchor.Y,work.Top,work.Bottom-h),w,h);
        Rect Vertical(bool onBottom,double w,double h)=>
            new(Math.Clamp(anchor.X,work.Left,work.Right-w),onBottom?parent.Bottom+gap:parent.Top-gap-h,w,h);
    }
}
