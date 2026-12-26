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

    private static Border TilePicture(double width,double height,UIElement over)=>new()
    {
        Height=height,CornerRadius=new(14),ClipToBounds=true,IsHitTestVisible=false,
        Child=new Viewbox{Stretch=Stretch.UniformToFill,Child=new Grid{Width=width,Height=height,Children=
        {
            new Border{Background=Accessibility.HighContrast?SystemColors.WindowBrush:new ImageBrush(PreviewArtwork.Coast){Stretch=Stretch.UniformToFill}},over
        }}}
    };

    private static Border MenuPicture(bool glass)
    {
        var rows=new StackPanel();
        foreach(var (glyph,name) in new[]{("external-link","Open"),("settings-pin","Pin"),("image","Change icon"),("trash","Delete")})
        {
            var line=new StackPanel{Orientation=Orientation.Horizontal};
            line.Children.Add(Icons.Create(glyph,11,Brushes.White));
            var caption=UI.Text(Localization.Text(name),11,Brushes.White);caption.Margin=new(8,0,0,0);line.Children.Add(caption);
            rows.Children.Add(new Border{Child=line,Padding=new(8,4,8,4),CornerRadius=new(6),Background=name=="Pin"?UI.Brush("#40F2A07C"):Brushes.Transparent});
        }
        return TilePicture(340,122,new Border{Child=rows,Width=150,Padding=new(4),CornerRadius=new(10),BorderThickness=new(1),BorderBrush=UI.Brush("#30FFFFFF"),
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
            foreach(var (glyph,name,index) in new[]{("tiles","Home",0),("music","Music",1),("calendar","Days¦switch",2)})
            {
                var item=new StackPanel{Children={Icons.Create(glyph,12,Brushes.White)}};
                if(named){var caption=UI.Text(Localization.Text(name),9,Brushes.White);caption.HorizontalAlignment=HorizontalAlignment.Center;item.Children.Add(caption);}
                line.Children.Add(new Border{Child=item,Padding=new(7,4,7,4),CornerRadius=new(7),Background=index==1?UI.Brush("#40FFFFFF"):Brushes.Transparent});
            }
        }
        return TilePicture(170,86,new Border{Child=line,Width=140,Height=52,CornerRadius=new(0,0,16,16),Background=UI.Brush("#CC2A2E36"),
            HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Top});
    }
}
