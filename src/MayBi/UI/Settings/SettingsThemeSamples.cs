using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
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

    // The mockup's desk: the person's own wallpaper, island and dock, the weather, sound with
    // brightness and what is playing, all in the glass and colours of the draft.
    private FrameworkElement ThemeDesk(Settings s,bool light)
    {
        // On "From music" the desk wears the colours of the chosen cover.
        if(activeAppearanceOption?.Id is "trackColors" or "album")s=WithSongColors(s);
        var desk=new Grid{Width=960,Height=240,ClipToBounds=true};
        if(!Accessibility.HighContrast)
        {
            var wall=new StudioDesktop(false,app.Assistant.Options.Enabled,app.Assistant.Options.IslandCharacter,new Size(960,240))
                {NoIsland=true,SampleDock=true,LightWallpaper=light};
            wall.Paint(s);desk.Children.Add(wall);
        }
        var look=MayFinderAppearance.For(s);
        Brush Accent(ThemeSurface surface)=>Accessibility.HighContrast||ThemePalette.UsesDefault(surface,s)
            ?look.Ink:ThemePalette.AccentBrush(surface,s);
        void Part(UIElement child,double x,double y,double width,double height,double radius)
        {
            var part=look.Card(child,radius);
            part.Width=width;part.Height=height;part.Padding=new(14,8,14,8);
            part.HorizontalAlignment=HorizontalAlignment.Left;part.VerticalAlignment=VerticalAlignment.Top;
            part.Margin=new(x,y,0,0);
            MayFinderAppearance.Preserve(part);
            desk.Children.Add(part);
        }
        // The real closed island at the edge with what is playing in a capsule beside it.
        var island=CapsuleIsland(s,false);
        double left=(960-island.Size.Width)/2;
        foreach(var (body,x,y) in new (FrameworkElement,double,double)[]{(island.Island,left,0)})
        {
            body.HorizontalAlignment=HorizontalAlignment.Left;body.VerticalAlignment=VerticalAlignment.Top;
            body.Margin=new(x,y,0,0);desk.Children.Add(body);
        }
        // What is playing, on one line in a capsule beside the island: cover, words and the wave.
        var line1=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
        line1.Children.Add(new Border{Width=22,Height=22,CornerRadius=new(6),Margin=new(0,0,8,0),Background=new ImageBrush(PreviewArtwork.Coast){Stretch=Stretch.UniformToFill}});
        line1.Children.Add(UI.Text(Localization.Text("Now playing"),12,look.Ink));
        var wave=new ActivityVisual{Width=26,Height=16,WaveOnly=true,Slender=true,Margin=new(8,0,0,0)};wave.Pose();
        line1.Children.Add(wave);
        // It hangs from the edge like the island: square above, round below.
        Part(line1,left+island.Size.Width+8,0,176,34,17);
        ((Border)desk.Children[desk.Children.Count-1]).CornerRadius=new(0,0,17,17);
        var forecast=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        forecast.Children.Add(SampleWords(PreviewCity(s),14,look.Ink));
        forecast.Children.Add(SampleWords(Localization.Text("Today"),11,look.Ink));
        forecast.Children.Add(new WeatherArtwork{Code=2,Width=54,Height=44,DecorativeMotion=false,Margin=new(0,2,0,0)});
        forecast.Children.Add(SampleWords("21°",26,look.Ink));
        forecast.Children.Add(SampleWords(Localization.Text("Cloudy¦preview"),11,look.Ink));
        Part(forecast,32,66,150,162,24);

        var sound=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        sound.Children.Add(UI.Text(Localization.Text("Sound and brightness"),14,look.Ink));
        foreach(var (glyph,value,surface) in new[]{("volume",.62,ThemeSurface.Island),("sun",.45,ThemeSurface.Settings)})
        {
            var line=new DockPanel{Margin=new(0,8,0,0)};
            var icon=Icons.Create(glyph,16,look.Ink);icon.Margin=new(0,0,10,0);
            DockPanel.SetDock(icon,Dock.Left);line.Children.Add(icon);
            var track=new Grid{VerticalAlignment=VerticalAlignment.Center,Height=12};
            track.Children.Add(new ProgressBar{Maximum=1,Value=value,Height=6,BorderThickness=new(0),VerticalAlignment=VerticalAlignment.Center,
                Foreground=Accent(surface),Background=look.Tile});
            track.Children.Add(new System.Windows.Shapes.Ellipse{Width=12,Height=12,Fill=Brushes.White,HorizontalAlignment=HorizontalAlignment.Left,Margin=new(value*158-6,0,0,0)});
            line.Children.Add(track);
            sound.Children.Add(line);
        }
        var pills=new UniformGrid{Columns=2,Margin=new(0,8,-6,0)};
        foreach(var (glyph,name,on) in new[]{("settings-network","Network",true),("sleep","Night",false)})
        {
            var words=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center};
            var ink=on?Brushes.Black:look.Ink;
            words.Children.Add(Icons.Create(glyph,14,ink));
            var caption=UI.Text(Localization.Text(name),12,ink);caption.Margin=new(6,0,0,0);words.Children.Add(caption);
            pills.Children.Add(new Border{Child=words,Height=28,CornerRadius=new(14),Padding=new(0,5,0,0),Margin=new(0,0,6,0),Background=on?Accent(ThemeSurface.Settings):look.Tile});
        }
        sound.Children.Add(pills);
        Part(sound,694,56,234,118,22);
        return new Viewbox{Child=desk,Stretch=Stretch.Uniform,VerticalAlignment=VerticalAlignment.Center};
    }

    // The person's own city from the weather settings; never one written into the program.
    private static string PreviewCity(Settings s)
    {
        string city=s.WeatherCity.Split(',')[0].Trim();
        return city.Length>0?city:Localization.Text("Your city¦effects");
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
