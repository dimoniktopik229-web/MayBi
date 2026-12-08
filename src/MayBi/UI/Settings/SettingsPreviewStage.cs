using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MayBi;

// Small previews (a glass card, a capsule, a status panel) are drawn for a
// desktop. In the preview card they sit on the user's wallpaper at the card's
// full size instead of floating on the dark settings surface.
internal sealed class StagedScene : Border
{
    internal FrameworkElement Inner { get; }

    internal StagedScene(FrameworkElement inner,double height)
    {
        Inner=inner;
        inner.HorizontalAlignment=HorizontalAlignment.Center;
        inner.VerticalAlignment=VerticalAlignment.Center;
        inner.Margin=new(18,14,18,14);
        if(double.IsNaN(inner.Width)&&inner.MaxWidth>560)inner.MaxWidth=560;
        var shade=new Border{Background=Accessibility.HighContrast?Brushes.Transparent:new SolidColorBrush(Color.FromArgb(40,0,0,0)),IsHitTestVisible=false};
        Child=new Grid{Children={shade,new Viewbox{Child=inner,Stretch=Stretch.Uniform,StretchDirection=StretchDirection.DownOnly}}};
        Height=height;
        ClipToBounds=true;
        Background=Accessibility.HighContrast?SystemColors.WindowBrush:new ImageBrush(PreviewArtwork.Coast){Stretch=Stretch.UniformToFill};
    }

    internal static FrameworkElement Unwrap(object? child)=>child switch
    {
        StagedScene staged=>staged.Inner,
        FittedScene fitted=>(FrameworkElement)fitted.Child,
        FrameworkElement element=>element,
        _=>new Border()
    };
}

// A scene taller than the card is scaled as a whole so nothing is cut off.
internal sealed class FittedScene : Viewbox
{
    internal FittedScene(FrameworkElement scene,double height)
    {
        Child=scene;Stretch=Stretch.Uniform;StretchDirection=StretchDirection.DownOnly;
        MaxHeight=height;HorizontalAlignment=HorizontalAlignment.Center;
    }
}

public sealed partial class SettingsWindow
{
    // The card body under its caption row; the card height itself is fixed by design.
    private double CardSceneHeight=>appearanceRailScroll is {ActualHeight:>80} scroll?scroll.ActualHeight-2:Math.Max(140,requestedPreviewHeight-16);

    // Stages a desktop-rail scene that is much shorter than the card on the wallpaper;
    // full scenes that already paint a desktop are left as they are.
    private FrameworkElement StageForCard(FrameworkElement scene)
    {
        if(scene is StagedScene or FittedScene||!UsesDesktopPreviewRail(current)||appearanceRailScroll==null)return scene;
        // Until the card has been laid out there is no reliable width to judge by.
        double width=Math.Max(appearanceRailScroll.ActualWidth,appearanceRail?.ActualWidth??0)-2;
        if(width<300)width=ActualWidth-300; // the sidebar and page margins
        if(width<300)return scene;
        scene.Measure(new Size(width,double.PositiveInfinity));
        double height=CardSceneHeight;
        if(scene.DesiredSize.Height<height*.72)return new StagedScene(scene,height);
        // Scenes that are not a whole desktop start under the floating caption, so they get the height below it.
        double room=height-46*Accessibility.TextScale;
        if(scene.DesiredSize.Height<=room+4)return scene;
        if(double.IsNaN(scene.Width))scene.Width=width;
        return new FittedScene(scene,room);
    }
}
