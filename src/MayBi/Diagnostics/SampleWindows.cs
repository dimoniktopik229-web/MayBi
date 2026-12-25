using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

// Ordinary-looking windows for the pictures of diagnostics: rounded like on Windows 11, with drawn photos inside, over a
// drawn wallpaper that covers whatever the test machine has on its screen.
internal static class SampleWindows
{
    private static readonly (string Top,string Low,string Hill,string Ground)[] moods=
    [
        ("#7FB2E5","#DCEBF5","#5E7A66","#3E5A3F"),("#3D4C73","#F0935A","#3A2F45","#8A5B4A"),("#F3C04D","#FBE3A1","#7E8F4A","#4C6B33"),("#9BB7C9","#EDE6DA","#7F8D91","#B9AE98"),
        ("#6E8FA6","#C9D4D6","#4F5D63","#6E7B66"),("#8A3F1F","#F2A64B","#6B2C17","#C9702B"),("#16305E","#E0697A","#101A33","#27406B"),("#5E9A57","#D9E8B0","#2E5A33","#1F4427"),
        ("#6A5AA8","#F2B8C6","#463B73","#8B79B8"),("#4A86B8","#FBC9A6","#2B4A5E","#5E92B0"),("#0F2A52","#4E7FB5","#0B1B33","#1D3A5E"),("#2C4A35","#8FB07C","#183021","#24402B"),
    ];
    // A small landscape, a different one for every number.
    internal static ImageSource Photo(int number,int width=320,int height=200)
    {
        var mood=moods[number%moods.Length];var random=new Random(number*31+7);var visual=new DrawingVisual();
        Color C(string text)=>(Color)ColorConverter.ConvertFromString(text);
        using(var dc=visual.RenderOpen())
        {
            dc.DrawRectangle(new LinearGradientBrush(C(mood.Top),C(mood.Low),90),null,new Rect(0,0,width,height));
            dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(190,255,244,214)),null,new(width*(.2+random.NextDouble()*.6),height*.36),height*.07,height*.07);
            for(int layer=0;layer<3;layer++)
            {
                double top=height*(.46+layer*.15),phase=random.NextDouble()*6,wave=height*(.12-layer*.03);var shape=new StreamGeometry();
                using(var draw=shape.Open())
                {
                    draw.BeginFigure(new(0,height),true,true);
                    for(int x=0;x<=width;x+=4)draw.LineTo(new(x,top+wave*Math.Sin(x*.021+phase)+wave*.4*Math.Sin(x*.057+phase*2)),true,true);
                    draw.LineTo(new(width,height),true,true);
                }
                var near=C(layer<2?mood.Hill:mood.Ground);if(layer==0)near.A=150;dc.DrawGeometry(new SolidColorBrush(near),null,shape);
            }
        }
        var image=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);image.Render(visual);image.Freeze();return image;
    }
    internal static Window Backdrop()
    {
        var bounds=System.Windows.Forms.Screen.PrimaryScreen!.Bounds;
        return new Window{Title="Wallpaper",WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,ShowInTaskbar=false,ShowActivated=false,WindowStartupLocation=WindowStartupLocation.Manual,
            Left=0,Top=0,Width=bounds.Width,Height=bounds.Height,Content=new Image{Source=AssistantLookDiagnostics.Lake(bounds.Width,bounds.Height),Stretch=Stretch.Fill}};
    }
    // A browser with a grid of photos: the window of the approved mockups.
    internal static Window Browser(string title,double width,double height,int columns,int rows,int first)
    {
        var bar=new Grid{Height=38,Background=UI.Brush("#DEE3EA")};
        var tab=new Border{Background=Brushes.White,CornerRadius=new(9,9,0,0),Width=Math.Min(180,width*.45),Margin=new(10,7,0,0),HorizontalAlignment=HorizontalAlignment.Left};
        var name=UI.Text(title,13,UI.Brush("#222222"));name.VerticalAlignment=VerticalAlignment.Center;name.Margin=new(12,0,8,0);name.TextTrimming=TextTrimming.CharacterEllipsis;name.TextWrapping=TextWrapping.NoWrap;tab.Child=name;bar.Children.Add(tab);
        var buttons=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Center};
        foreach(string glyph in new[]{"M0 5H10","M1 1H9V9H1Z","M1 1L9 9M9 1L1 9"})buttons.Children.Add(new System.Windows.Shapes.Path{Data=Geometry.Parse(glyph),Stroke=UI.Brush("#333333"),StrokeThickness=1,Width=10,Height=10,Margin=new(17,0,17,0)});
        bar.Children.Add(buttons);
        var address=new Border{Height=26,CornerRadius=new(13),Background=UI.Brush("#EEF0F4"),Margin=new(14,6,14,6),Child=new TextBlock{Text="photos.example",FontSize=12.5,Foreground=UI.Brush("#555555"),Margin=new(14,0,0,0),VerticalAlignment=VerticalAlignment.Center}};
        var photos=new System.Windows.Controls.Primitives.UniformGrid{Columns=columns,Rows=rows,Margin=new(10)};
        for(int i=0;i<columns*rows;i++)photos.Children.Add(new Border{CornerRadius=new(7),Margin=new(4.5),Background=new ImageBrush(Photo(first+i)){Stretch=Stretch.UniformToFill}});
        var page=new DockPanel();DockPanel.SetDock(bar,System.Windows.Controls.Dock.Top);DockPanel.SetDock(address,System.Windows.Controls.Dock.Top);page.Children.Add(bar);page.Children.Add(address);page.Children.Add(photos);
        return Rounded(title,width,height,page,Brushes.White);
    }
    internal static Window Chat(double width,double height)
    {
        var talk=new StackPanel{Margin=new(20,16,20,0)};
        foreach(var (text,mine) in new[]{("Увидимся в 7?",false),("Да, давай у озера",true),("Возьму камеру",false),("Отлично!",true)})
            talk.Children.Add(new Border{Child=UI.Text(text,24,Brushes.White),Background=UI.Brush(mine?"#2B5278":"#1D2A38"),CornerRadius=new(20),Padding=new(20,13,20,13),Margin=new(0,0,0,14),HorizontalAlignment=mine?HorizontalAlignment.Right:HorizontalAlignment.Left});
        var name=UI.Text("Аня",25,Brushes.White);name.Margin=new(24,20,0,18);var page=new DockPanel();var top=new Border{Child=name,Background=UI.Brush("#17212B")};DockPanel.SetDock(top,System.Windows.Controls.Dock.Top);page.Children.Add(top);page.Children.Add(talk);
        return Rounded("Аня",width,height,page,UI.Brush("#0E1621"));
    }
    internal static Window Rounded(string title,double width,double height,UIElement content,Brush back)
    {
        const double radius=12;
        var inside=new Border{Child=content,Background=back,CornerRadius=new(radius),Clip=new RectangleGeometry(new Rect(0,0,width,height),radius,radius)};
        return new Window{Title=title,Width=width,Height=height,WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,AllowsTransparency=true,Background=Brushes.Transparent,
            ShowInTaskbar=false,ShowActivated=false,WindowStartupLocation=WindowStartupLocation.Manual,Content=inside};
    }
}
