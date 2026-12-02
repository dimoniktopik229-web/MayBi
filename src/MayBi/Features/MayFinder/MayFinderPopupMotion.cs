using System;
using System.Windows;
using System.Windows.Media;

namespace MayBi;

internal static class MayFinderPopupMotion
{
    internal static bool Active=>Motion.Enabled && !Accessibility.HighContrast;
    internal static void Prepare(FrameworkElement surface)
    {
        // Set the first painted state before showing the HWND, including when it
        // is already visible from the previous page or a reverse close.
        surface.Opacity=Active?0:1;
        surface.RenderTransform=Active?new TransformGroup{Children={new ScaleTransform(.78,.78),new TranslateTransform(0,-12)}}:Transform.Identity;
    }
    internal static void Open(FrameworkElement surface,Point origin,Action? shape=null)
    {
        surface.RenderTransformOrigin=origin;
        if(!Active){surface.Opacity=1;surface.RenderTransform=Transform.Identity;shape?.Invoke();return;}
        if(surface.RenderTransform is not TransformGroup)Prepare(surface);
        var transform=(TransformGroup)surface.RenderTransform;var scale=(ScaleTransform)transform.Children[0];var move=(TranslateTransform)transform.Children[1];
        if(shape!=null)transform.Changed+=(_,_)=>shape();surface.CacheMode=new BitmapCache();shape?.Invoke();
        Motion.Fade(surface,1,190);Motion.To(scale,ScaleTransform.ScaleXProperty,1,300);Motion.To(scale,ScaleTransform.ScaleYProperty,1,300);Motion.To(move,TranslateTransform.YProperty,0,300,completed:()=>surface.CacheMode=null);
    }
    internal static void Close(FrameworkElement surface,Action done)
    {
        if(!Active){surface.Opacity=1;done();return;}
        if(surface.RenderTransform is TransformGroup group && group.Children.Count==2 && group.Children[0] is ScaleTransform scale && group.Children[1] is TranslateTransform move)
        {Motion.To(scale,ScaleTransform.ScaleXProperty,.78,150);Motion.To(scale,ScaleTransform.ScaleYProperty,.78,150);Motion.To(move,TranslateTransform.YProperty,-12,150);}
        surface.CacheMode=new BitmapCache();Motion.Fade(surface,0,150,completed:()=>{surface.CacheMode=null;done();});
    }
}
