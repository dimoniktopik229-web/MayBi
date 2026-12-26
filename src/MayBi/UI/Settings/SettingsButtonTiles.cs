using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MayBi;

// "Buttons and text" of the theme page (mockup mk64-6): the right-click menu and the
// switching of the island's panels are chosen on pictures.
public sealed partial class SettingsWindow
{
    private FrameworkElement MenuStyleTiles(Settings s,ComboBox choice)
    {
        (string Id,string Title,string Note)[] looks=[("Classic","Classic menu¦tile","Solid dark background¦menu"),("Glass","Glass menu¦tile","Wallpaper shows through¦menu")];
        return PictureChoice("Right-click menu style",choice,looks.Select(look=>(look.Title,(string?)look.Note,(FrameworkElement)MenuPicture(look.Id=="Glass"),
            (Func<bool>)(()=>s.ContextMenuStyle==look.Id))).ToArray());
    }

    private FrameworkElement PanelDotsTiles(Settings s,ComboBox choice)
    {
        (string Id,string Title)[] styles=[("Dots","Dots"),("Dashes","Dashes"),("Icons only","Icons only"),("Icons + labels","Icons + labels")];
        return PictureChoice("Navigation style",choice,styles.Select((style,index)=>(style.Title,(string?)null,(FrameworkElement)SwitchPicture(style.Id),
            (Func<bool>)(()=>choice.SelectedIndex==index))).ToArray());
    }

    // The tiles pick through the ordinary list, which stays hidden and keeps the saving in one place.
    private FrameworkElement PictureChoice(string identity,ComboBox choice,(string Title,string? Note,FrameworkElement Art,Func<bool> Chosen)[] looks)
    {
        var tiles=StageTiles(identity,looks.Select((look,index)=>(look.Title,look.Note,look.Art,look.Chosen,(Action)(()=>choice.SelectedIndex=index))).ToArray());
        choice.Visibility=Visibility.Collapsed;
        return new StackPanel{Children={tiles,choice}};
    }

    // The island with the smart clipboard: its real dots, fields and colours at a size that reads.
    private (Grid Island,Size Size) ClipboardIsland(Settings s)
    {
        var fill=UI.Brush(s.ControlFill);var line=UI.Brush(s.ControlBorder);var chosen=UI.Brush(s.SelectionFill);
        var ink=UI.ContrastText(s.ControlFill);
        Border Box(UIElement child,Brush back,Thickness padding)=>new(){Child=child,Background=back,BorderBrush=line,BorderThickness=new(1),CornerRadius=new(10),Padding=padding};
        TextBlock Words(string text,double size,Brush brush)=>UI.Text(Localization.Text(text),size,brush);
        var title=Words("Smart clipboard¦sample",18,Brushes.White);title.FontWeight=s.BoldHeadings?FontWeights.Bold:FontWeights.Normal;
        var lens=Icons.Create("search",14,ink);lens.Margin=new(0,0,10,0);
        var search=Box(new StackPanel{Orientation=Orientation.Horizontal,Children={lens,Words("Search text¦sample",13,ink)}},fill,new(14,8,14,8));search.Margin=new(0,12,0,12);
        var filters=new StackPanel{Orientation=Orientation.Horizontal};
        foreach(var (name,index) in new[]{"All¦sample","Text¦sample","Links¦sample","Colors¦sample"}.Select((name,index)=>(name,index)))
        {
            var button=Box(Words(name,13,ink),index==0?chosen:fill,new(14,6,14,6));button.Margin=new(0,0,8,0);filters.Children.Add(button);
        }
        var row=new DockPanel{Margin=new(0,10,0,0)};
        var copy=Box(Words("Copy",13,ink),fill,new(14,6,14,6));DockPanel.SetDock(copy,Dock.Right);row.Children.Add(copy);
        var code=UI.Text("#7C5CFF",13,Brushes.White);code.VerticalAlignment=VerticalAlignment.Center;
        row.Children.Add(new StackPanel{Orientation=Orientation.Horizontal,Children={new Border{Width=28,Height=28,CornerRadius=new(8),Margin=new(0,0,12,0),Background=UI.Brush("#7C5CFF")},code}});
        var dots=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,Margin=new(0,0,0,10)};
        for(int i=0;i<5;i++)dots.Children.Add(new Border{Width=i==1?18:6,Height=6,CornerRadius=new(3),Margin=new(3,0,3,0),Background=i==1?Brushes.White:UI.Brush("#70FFFFFF")});
        var body=new Border{Padding=new(36,14,36,18),VerticalAlignment=VerticalAlignment.Top,Child=new StackPanel{Children={dots,title,search,filters,row}}};
        var size=new Size(520,250);
        return (OpenWeatherIsland(s,size,body),size);
    }

    private static Border TilePicture(double height,UIElement over)
    {
        var picture=new Border
        {
        Height=height,CornerRadius=new(16,16,0,0),ClipToBounds=true,IsHitTestVisible=false,
        // The wallpaper fills the tile at any width; the menu or island keeps its size.
        Child=new Grid{Children=
        {
            new Border{Background=Accessibility.HighContrast?SystemColors.WindowBrush:new ImageBrush(PreviewArtwork.Coast){Stretch=Stretch.UniformToFill}},over
        }}
    };
        // A border does not clip its child to its round corners by itself; the top corners follow the tile's.
        picture.SizeChanged+=(_,_)=>picture.Clip=new RectangleGeometry(new Rect(0,0,picture.ActualWidth,picture.ActualHeight+16),16,16);
        return picture;
    }

    private static Border MenuPicture(bool glass)
    {
        var rows=new StackPanel();
        foreach(var (glyph,name) in new[]{("external-link","Open"),("settings-pin","Pin"),("image","Change icon"),("trash","Delete")})
        {
            var line=new StackPanel{Orientation=Orientation.Horizontal};
            line.Children.Add(Icons.Create(glyph,11,name=="Pin"?UI.Brush("#F2A07C"):Brushes.White));
            var caption=UI.Text(Localization.Text(name),11,Brushes.White);caption.Margin=new(8,0,0,0);line.Children.Add(caption);
            rows.Children.Add(new Border{Child=line,Padding=new(8,4,8,4),CornerRadius=new(6),Background=name=="Pin"?UI.Brush("#30F2A07C"):Brushes.Transparent,
                BorderThickness=new(1),BorderBrush=name=="Pin"?UI.Brush("#F2A07C"):Brushes.Transparent});
        }
        return TilePicture(132,new Border{Child=rows,Width=150,Padding=new(4),CornerRadius=new(10),BorderThickness=new(1),BorderBrush=UI.Brush("#30FFFFFF"),
            Background=UI.Brush(glass?"#66505866":"#F216171B"),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center});
    }

    private static Border SwitchPicture(string style)
    {
        var line=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
        if(style is "Dots" or "Dashes")
            for(int i=0;i<5;i++)line.Children.Add(new Border{Width=style=="Dashes"?16:i==1?18:6,Height=style=="Dashes"?4:6,CornerRadius=new(3),Margin=new(3,0,3,0),
                Background=i==1?Brushes.White:UI.Brush("#80FFFFFF")});
        else
        {
            bool named=style=="Icons + labels";
            foreach(var (glyph,name,index) in new[]{("home","Home",0),("music","Music",1),("calendar","Days¦switch",2),("notes","Notes",3)})
            {
                if(named&&index==3)continue;
                FrameworkElement drawn=glyph=="home"
                    ?new System.Windows.Shapes.Path{Data=Geometry.Parse("M1,6 L6,1.500 11,6 M2.500,5 V11 H9.500 V5"),Stroke=Brushes.White,StrokeThickness=1.3,Width=12,Height=12,HorizontalAlignment=HorizontalAlignment.Center}
                    :Icons.Create(glyph,12,Brushes.White);
                var item=new StackPanel{Children={drawn}};
                if(named){var caption=UI.Text(Localization.Text(name),9,Brushes.White);caption.HorizontalAlignment=HorizontalAlignment.Center;item.Children.Add(caption);}
                line.Children.Add(new Border{Child=item,Padding=new(7,4,7,4),CornerRadius=new(7),Background=index==1?UI.Brush("#40FFFFFF"):Brushes.Transparent});
            }
        }
        return TilePicture(86,new Border{Child=line,Width=140,Height=52,CornerRadius=new(0,0,16,16),Background=UI.Brush("#CC2A2E36"),
            HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Top});
    }
}
