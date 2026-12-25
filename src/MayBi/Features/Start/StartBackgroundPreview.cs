using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace MayBi;

// Settings and the standalone editor compose the same Start surfaces. This
// specimen has synthetic content, no app actions, monitors or runtime samplers.
internal static class StartBackgroundPreview
{
    private static BitmapSource? glassSample;
    private static BitmapSource GlassSample()
    {
        if(glassSample!=null)return glassSample;
        var visual=new DrawingVisual();
        using(var dc=visual.RenderOpen())
        {
            dc.DrawRectangle(new LinearGradientBrush(UI.Brush("#8BABA9").Color,UI.Brush("#A7BCCF").Color,35),null,new Rect(0,0,510,414));
            dc.DrawRectangle(UI.Brush("#B2A18B"),null,new Rect(240,0,150,414));
            dc.DrawRectangle(UI.Brush("#456A77"),null,new Rect(390,0,120,414));
            for(int y=0;y<414;y+=14)dc.DrawRectangle(UI.Brush("#82E8EBE4"),null,new Rect(0,y,510,4));
            for(int x=20;x<510;x+=45)dc.DrawRectangle(UI.Brush("#49445E68"),null,new Rect(x,0,3,414));
        }
        var bitmap=new RenderTargetBitmap(510,414,96,96,PixelFormats.Pbgra32);bitmap.Render(visual);bitmap.Freeze();return glassSample=bitmap;
    }
    internal static FrameworkElement Create(Settings settings,ImageSource? source=null)
    {
        var palette=MayFinderAppearance.For(settings);
        var size=CornerStartVisual.MaximumViewport;
        var shape=CornerStartVisual.Contour(size,1,0,settings.StartMenuCorner);
        var root=new Grid{Width=size.Width,Height=size.Height,Clip=shape,IsHitTestVisible=false,UseLayoutRounding=true,SnapsToDevicePixels=true};
        // This original sample illustrates clear versus softened glass without
        // reading the desktop or changing any live compositor before Apply.
        if(palette.Style=="Glass"&&!Accessibility.HighContrast)
        {
            var sample=GlassSample();root.Children.Add(new Image{Source=sample,Stretch=Stretch.Fill});
            var blur=new BlurEffect{Radius=18,KernelType=KernelType.Gaussian};blur.Freeze();
            root.Children.Add(new Image{Source=sample,Stretch=Stretch.Fill,Effect=blur,Opacity=Math.Clamp(settings.StartBackdropBlur,0,1)});
        }
        var skin=new Path{Data=shape};CornerStartVisual.Color(skin,palette,settings);root.Children.Add(skin);
        var photo=StartBackground.Surface(settings,source);photo.Margin=new(CornerStartVisual.RailWidth,42,0,0);photo.VerticalAlignment=VerticalAlignment.Top;root.Children.Add(photo);
        var body=new Grid();for(int row=0;row<4;row++)body.RowDefinitions.Add(new(){Height=GridLength.Auto});
        var greeting=UI.Caption("Good afternoon.",23,palette.Ink);
        var mood=UI.Caption("Work tools, files and a quick way to continue.",11,palette.Muted);
        var (header,_,_face)=CornerStartVisual.Header(greeting,mood,new RotateTransform(),new ScaleTransform(1,1),palette,()=>{});
        var (search,_placeholder)=CornerStartVisual.Search(new TextBox{IsReadOnly=true,Focusable=false},palette);
        var (footer,_,_power)=CornerStartVisual.Footer(palette,null,settings);
        var list=CornerStartVisual.ToolsPreview(size.Width-CornerStartVisual.RailWidth-2*CornerStartVisual.Side,palette);
        body.Children.Add(header);body.Children.Add(search);body.Children.Add(footer);body.Children.Add(list);
        CornerStartVisual.Layout(body,header,search,footer,list);root.Children.Add(body);
        UI.LocalizedName(root,"Start appearance preview");MayFinderAppearance.Preserve(root);
        TextOptions.SetTextFormattingMode(root,TextFormattingMode.Display);TextOptions.SetTextRenderingMode(root,TextRenderingMode.Grayscale);
        return root;
    }
}
