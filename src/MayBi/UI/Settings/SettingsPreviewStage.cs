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
        CornerRadius=new(12);
        ClipToBounds=true;
        BorderThickness=new(1);
        BorderBrush=Accessibility.HighContrast?SystemColors.WindowTextBrush:SettingsTheme.LineSoft;
        Background=Accessibility.HighContrast?SystemColors.WindowBrush:new ImageBrush(PreviewArtwork.Coast){Stretch=Stretch.UniformToFill};
        SizeChanged+=(_,_)=>Clip=new RectangleGeometry(new Rect(RenderSize),12,12);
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
    private double CardSceneHeight=>Math.Max(140,requestedPreviewHeight-82*Accessibility.TextScale);

    // Stages a desktop-rail scene that is much shorter than the card on the wallpaper;
    // full scenes that already paint a desktop are left as they are.
    private FrameworkElement StageForCard(FrameworkElement scene)
    {
        if(scene is StagedScene or FittedScene||!UsesDesktopPreviewRail(current)||appearanceRailScroll==null)return scene;
        // Until the card has been laid out there is no reliable width to judge by.
        double width=Math.Max(appearanceRailScroll.ActualWidth,appearanceRail?.ActualWidth??0)-24;
        if(width<300)width=ActualWidth-300; // the sidebar and page margins
        if(width<300)return scene;
        scene.Measure(new Size(width,double.PositiveInfinity));
        double height=CardSceneHeight;
        if(scene.DesiredSize.Height<height*.72)return new StagedScene(scene,height);
        if(scene.DesiredSize.Height<=height+4)return scene;
        if(double.IsNaN(scene.Width))scene.Width=width;
        return new FittedScene(scene,height);
    }
}
