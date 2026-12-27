using System;
using System.Collections.Generic;
using System.Linq;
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
        // The island, music and controls rows are judged on the open island hanging from the edge.
        string? open=activeAppearanceOption?.Id switch
        {
            "collapsedColor" or "collapsedOpacity"=>"closed",
            "trackColors" or "album"=>"media",
            "controlFill" or "controlBorder" or "selection" or "contextMenuStyle" or "boldMedia" or "boldHeadings" or "panelDots"=>"clips",
            { } id when IslandRows.Contains(id)=>"media",
            _=>null
        };
        // The buttons tab is judged on the clipboard alone, as in the mockup: no dock under it.
        var desk=DeskWall(s,light,open!="clips");
        // Under the open player the dock sits a little lower, so the two never overlap.
        if(open=="media"&&desk.Children.Count>0&&desk.Children[0] is StudioDesktop lowered)lowered.DockLift=-62;
        if(open!=null)return OpenDesk(desk,s,open);
        var look=MayFinderAppearance.For(s);
        // The palette itself keeps the island, capsules and dock white with the factory accent; the controls of the
        // quick panel show the accent, peach at the factory (mockup mk64-2).
        Brush Accent(ThemeSurface surface)=>Accessibility.HighContrast?look.Ink:ThemePalette.AccentBrush(surface,s);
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
        foreach(var (glyph,value,surface) in new[]{("volume",.62,ThemeSurface.Settings),("sun",.45,ThemeSurface.Settings)})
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
            var fill=ThemePalette.Accent(ThemeSurface.Settings,s);
            // Dark words on a light accent, white on a deep one.
            var ink=on?(.2126*fill.R+.7152*fill.G+.0722*fill.B>200?Brushes.Black:Brushes.White):look.Ink;
            words.Children.Add(Icons.Create(glyph,14,ink));
            var caption=UI.Text(Localization.Text(name),12,ink);caption.Margin=new(6,0,0,0);words.Children.Add(caption);
            words.VerticalAlignment=VerticalAlignment.Center;
            pills.Children.Add(new Border{Child=words,Height=28,CornerRadius=new(14),Margin=new(0,0,6,0),Background=on?Accent(ThemeSurface.Settings):look.Tile});
        }
        sound.Children.Add(pills);
        Part(sound,694,56,234,118,22);
        // The desk covers the whole card from the top edge, so no second frame of wallpaper shows around it.
        return new Viewbox{Child=desk,Stretch=Stretch.UniformToFill,VerticalAlignment=VerticalAlignment.Top,HorizontalAlignment=HorizontalAlignment.Center};
    }

    private static readonly string[] IslandRows=["islandStyle","same","islandColor","collapsedColor","collapsedOpacity","useTheme","accent","opacity","blackGlass","contrast","manualOpacity","glassStrength"];

    // The wallpaper with the person's dock, as wide as the preview card.
    private Grid DeskWall(Settings s,bool light,bool dock=true)
    {
        var desk=new Grid{Width=960,Height=240,ClipToBounds=true};
        if(Accessibility.HighContrast)return desk;
        var wall=new StudioDesktop(false,app.Assistant.Options.Enabled,app.Assistant.Options.IslandCharacter,new Size(960,240))
            {NoIsland=true,SampleDock=dock,Bare=!dock,LightWallpaper=light};
        wall.Paint(s);desk.Children.Add(wall);
        return desk;
    }

    private FrameworkElement OpenDesk(Grid desk,Settings s,string tab)
    {
        // On "From music" the player shows the chosen cover, and its background when that is switched on.
        // On its own tab the song's colours show at once, without pointing at a row (mockup mk64-5).
        bool musicTab=openSections.GetValueOrDefault(current)=="Colors from music"&&s.TrackColorsEnabled;
        ImageSource? cover=activeAppearanceOption?.Id is "trackColors" or "album"||musicTab&&activeAppearanceOption==null?trackSample.Cover:null;
        if(musicTab&&desk.Children.Count>0)
        {
            var wash=trackSample.Palette.Primary;
            desk.Children.Insert(1,new Border{Background=new SolidColorBrush(Color.FromArgb(54,wash.R,wash.G,wash.B)),IsHitTestVisible=false});
        }
        // The island and music rows use the player of "Music and sound": large, with no column of words.
        var made=tab=="closed"?CapsuleIsland(s,false):tab=="clips"?ClipboardIsland(s)
            :HoverMusic(s,cover==null?null:new ImageBrush(cover){Stretch=Stretch.UniformToFill});
        if(cover!=null&&(s.AlbumCoverBackdrop||s.AlbumAccent)&&made.Island.Children[0] is IslandSurface surface)
        {
            if(s.AlbumCoverBackdrop&&cover is System.Windows.Media.Imaging.BitmapSource picture)surface.AlbumCover=picture;
            else surface.AlbumTint=IslandMockupStyle.ApplyColors(made.Island.Resources,trackSample.Palette.Primary);
        }
        // Whole, with its round corners and large (mockup mk64-4: about half the picture wide); the dock steps down under it.
        double scale=tab switch{"closed"=>1,"clips"=>Math.Min(1,210/made.Size.Height),_=>Math.Min(184/made.Size.Height,480/made.Size.Width)};
        made.Island.LayoutTransform=new ScaleTransform(scale,scale);
        made.Island.HorizontalAlignment=HorizontalAlignment.Center;made.Island.VerticalAlignment=VerticalAlignment.Top;
        desk.Children.Add(made.Island);
        return new Viewbox{Child=desk,Stretch=Stretch.UniformToFill,VerticalAlignment=VerticalAlignment.Top,HorizontalAlignment=HorizontalAlignment.Center};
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
        FrameworkElement Desk(string wanted)
        {
            var s=PreferenceReset.CloneOf(draft);s.MayFinderStyle=wanted;
            return ThemeTileDesk(s,168,84,null);
        }
        FrameworkElement picture;
        if(style=="System")
        {
            var dark=Desk("Dark");dark.Clip=new RectangleGeometry(new Rect(84,0,84,84));
            picture=new Grid{Width=168,Height=84,Children={Desk("Light"),dark}};
        }
        else picture=Desk(style);
        return new Border{Child=new Viewbox{Child=picture,Stretch=Stretch.UniformToFill},Height=84,CornerRadius=new(14),ClipToBounds=true,IsHitTestVisible=false};
    }

    // The person's wallpaper with their dock and island in the given look, for a tile.
    private FrameworkElement ThemeTileDesk(Settings s,double width,double height,UIElement? over,bool dock=true)
    {
        var desk=new Grid{Width=width,Height=height,ClipToBounds=true,IsHitTestVisible=false};
        if(!Accessibility.HighContrast)
        {
            var wall=new StudioDesktop(false,app.Assistant.Options.Enabled,app.Assistant.Options.IslandCharacter,new Size(width,height),width*4.2)
                {NoIsland=true,SampleDock=dock,Bare=!dock,DockLift=30,Width=width,Height=height};
            wall.Paint(s);desk.Children.Add(wall);
        }
        var island=CapsuleIsland(s,false);
        island.Island.LayoutTransform=new ScaleTransform(.55,.55);
        island.Island.HorizontalAlignment=HorizontalAlignment.Center;island.Island.VerticalAlignment=VerticalAlignment.Top;
        desk.Children.Add(island.Island);
        if(over!=null)desk.Children.Add(over);
        desk.Clip=new RectangleGeometry(new Rect(0,0,width,height),12,12);
        return desk;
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
