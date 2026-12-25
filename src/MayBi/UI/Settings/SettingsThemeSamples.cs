using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MayBi;

// Small pictures for the tiles of "Theme & colors": the person's wallpaper with the real
// glass of each choice on it.
public sealed partial class SettingsWindow
{
    private static Border SampleDesk(params UIElement[] parts)
    {
        var desk=new Grid();
        foreach(var part in parts)desk.Children.Add(part);
        return new Border{Child=desk,Height=84,CornerRadius=new(14),ClipToBounds=true,Background=PreviewCardWallpaper,IsHitTestVisible=false};
    }

    // A clone with one choice changed; the draft stays as it is.
    private static MayFinderAppearance.Palette SampleLook(Settings draft,System.Action<Settings> change)
    {
        var s=PreferenceReset.CloneOf(draft);change(s);
        return MayFinderAppearance.For(s);
    }

    private static Border SampleGlass(MayFinderAppearance.Palette look,UIElement child,double width,double height,double radius,VerticalAlignment vertical)
    {
        var part=look.Card(child,radius);
        part.Width=width;part.Height=height;part.Padding=new(4,2,4,2);
        part.HorizontalAlignment=HorizontalAlignment.Center;part.VerticalAlignment=vertical;
        MayFinderAppearance.Preserve(part);
        return part;
    }

    private static TextBlock SampleWords(string text,double size,Brush ink)
    {
        var words=UI.Text(text,size,ink);
        words.HorizontalAlignment=HorizontalAlignment.Center;words.VerticalAlignment=VerticalAlignment.Center;
        return words;
    }

    private Border ThemeSample(Settings draft,string style)
    {
        var look=SampleLook(draft,s=>s.MayFinderStyle=style);
        var island=SampleGlass(look,SampleWords("12:30",9,look.Ink),78,18,8,VerticalAlignment.Top);
        var icons=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
        foreach(string tint in new[]{"#5AA8FF","#F4C04E","#79D88B","#B18CF2"})
            icons.Children.Add(new Border{Width=12,Height=12,CornerRadius=new(3),Margin=new(2,0,2,0),Background=UI.Brush(tint)});
        var dock=SampleGlass(look,icons,86,22,9,VerticalAlignment.Bottom);dock.Margin=new(0,0,0,8);
        return SampleDesk(island,dock);
    }

    private Border PaletteSample(Settings draft,string palette)
    {
        var look=SampleLook(draft,s=>s.GlassPalette=palette);
        var words=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Children={SampleWords("21°",18,look.Ink),SampleWords(Localization.Text("Cloudy¦preview"),10,look.Ink)}};
        return SampleDesk(SampleGlass(look,words,96,60,14,VerticalAlignment.Center));
    }

    // 0 MayDock, 1 island, 2 capsules, 3 panels and widgets.
    private Border LensSample(Settings draft,int place)
    {
        var look=SampleLook(draft,s=>s.LiquidGlass=true);
        var part=place switch
        {
            0=>SampleGlass(look,SampleWords("▪ ▪ ▪ ▪",12,look.Ink),96,30,11,VerticalAlignment.Center),
            1=>SampleGlass(look,SampleWords("12:30",9,look.Ink),90,20,9,VerticalAlignment.Top),
            2=>SampleGlass(look,SampleWords(Localization.Text("Now playing"),10,look.Ink),100,26,13,VerticalAlignment.Center),
            _=>SampleGlass(look,SampleWords("21°",18,look.Ink),96,56,14,VerticalAlignment.Center)
        };
        return SampleDesk(part);
    }
}
