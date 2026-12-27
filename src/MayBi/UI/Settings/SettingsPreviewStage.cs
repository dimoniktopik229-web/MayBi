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

// A picture made for the whole preview card: 240 units high and as wide as the card allows,
// so the island can hang from the top edge and nothing is framed twice.
internal sealed class CardScene : Grid
{
    internal const double DesignHeight=240;
    internal Grid Stage { get; } = new(){Height=DesignHeight,Width=910};
    // The scene names its own parts, so the card's floating caption would only cover it.
    internal bool OwnCaption { get; init; }

    internal CardScene(params UIElement[] parts)
    {
        Height=DesignHeight;ClipToBounds=true;
        foreach(var part in parts)Stage.Children.Add(part);
        Children.Add(new Viewbox{Child=Stage,Stretch=Stretch.Uniform,VerticalAlignment=VerticalAlignment.Top,HorizontalAlignment=HorizontalAlignment.Center});
        SizeChanged+=(_,_)=>{if(ActualHeight>1&&ActualWidth>1)Stage.Width=Math.Max(520,ActualWidth*DesignHeight/ActualHeight);};
    }

    // A part named on the picture keeps its size on screen while the whole scene is scaled down.
    internal void Steady(FrameworkElement part)=>SizeChanged+=(_,_)=>
    {
        if(ActualHeight<1)return;
        double back=DesignHeight/ActualHeight;
        part.LayoutTransform=new ScaleTransform(back,back);
    };

    // A short line on a dark chip, readable over any wallpaper.
    internal static Border Chip(string text)
    {
        var words=UI.Caption(text,12.5,Accessibility.HighContrast?SystemColors.WindowTextBrush:Brushes.White);
        words.FontWeight=FontWeights.SemiBold;words.TextWrapping=TextWrapping.NoWrap;
        var chip=new Border{Child=words,CornerRadius=new(11),Padding=new(12,6,12,7),IsHitTestVisible=false,
            Background=Accessibility.HighContrast?SystemColors.WindowBrush:UI.Brush("#D815181D"),BorderBrush=UI.Brush("#2EFFFFFF"),BorderThickness=new(.8)};
        MayFinderAppearance.Preserve(chip);
        return chip;
    }

    internal static TextBlock Line(string text,double size=13)
    {
        var words=UI.Caption(text,size,Accessibility.HighContrast?SystemColors.WindowTextBrush:Brushes.White);
        words.FontWeight=FontWeights.SemiBold;words.HorizontalAlignment=HorizontalAlignment.Center;words.IsHitTestVisible=false;
        if(!Accessibility.HighContrast)words.Effect=new System.Windows.Media.Effects.DropShadowEffect{BlurRadius=7,ShadowDepth=1,Opacity=.75};
        MayFinderAppearance.Preserve(words);
        return words;
    }

    internal static System.Windows.Shapes.Rectangle Dashed(double width,double height,double radius)=>new()
    {
        Width=width,Height=height,RadiusX=radius,RadiusY=radius,Fill=UI.Brush("#26FFFFFF"),Stroke=Accessibility.HighContrast?SystemColors.WindowTextBrush:UI.Brush("#C8FFFFFF"),
        StrokeThickness=1.2,StrokeDashArray=new([3.2,2.6]),IsHitTestVisible=false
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
    private double CardSceneHeight=>appearanceRailScroll is {ActualHeight:>80} scroll?scroll.ActualHeight:Math.Max(140,requestedPreviewHeight-16);

    // Stages a desktop-rail scene that is much shorter than the card on the wallpaper;
    // full scenes that already paint a desktop are left as they are.
    private FrameworkElement StageForCard(FrameworkElement scene)
    {
        if(scene is CardScene card){card.Height=CardSceneHeight;return card;}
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
