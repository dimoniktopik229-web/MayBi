using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;

namespace MayBi;

// The pictures of "Colors from music" (mockup mk64-5): drawn covers, the real parts that take the colour.
public sealed partial class SettingsWindow
{
    // A small drawn cover on the two colours of its sample, so no one's album art ships with the app.
    private static ImageSource CoverArt(string name,Color top,Color bottom,Color light)
    {
        var drawing=new DrawingGroup();
        using(var dc=drawing.Open())
        {
            Brush Fill(Color color){var brush=new SolidColorBrush(color);brush.Freeze();return brush;}
            Brush Dark(double share)=>Fill(TrackColorPolicy.Mix(bottom,Colors.Black,share));
            void Shape(Brush? fill,Pen? pen,string path)=>dc.DrawGeometry(fill,pen,Geometry.Parse(path));
            Pen Line(Color color,double width)=>new(Fill(color),width);
            dc.DrawRectangle(new LinearGradientBrush(top,bottom,90),null,new Rect(0,0,100,100));
            switch(name)
            {
                case "Sunset":
                    dc.DrawEllipse(Fill(light),null,new Point(50,56),20,20);
                    Shape(Dark(.45),null,"M0,62 H100 V100 H0 Z");
                    Shape(null,Line(light,3),"M34,70 H66 M28,78 H72 M38,86 H62");
                    break;
                case "Ocean":
                    Shape(Fill(Color.FromRgb(0x1F,0x6F,0xC0)),null,"M0,54 Q14,42 28,54 T56,54 T84,54 T112,54 V100 H0 Z");
                    Shape(Fill(Color.FromRgb(0x14,0x50,0x8F)),null,"M0,68 Q14,56 28,68 T56,68 T84,68 T112,68 V100 H0 Z");
                    dc.DrawEllipse(Fill(light),null,new Point(74,26),9,9);
                    break;
                case "Forest":
                    Shape(Fill(Color.FromRgb(0x1F,0x5A,0x3C)),null,"M22,30 L38,64 H6 Z M50,18 L72,68 H28 Z M80,32 L96,66 H64 Z");
                    Shape(Fill(Color.FromRgb(0x0F,0x2C,0x20)),null,"M0,66 H100 V100 H0 Z");
                    dc.DrawEllipse(Fill(light),null,new Point(80,20),7,7);
                    break;
                case "Neon":
                    Shape(Fill(Color.FromRgb(0x18,0x0A,0x3C)),Line(light,2.5),"M18,84 V38 H36 V84 M42,84 V24 H62 V84 M68,84 V46 H84 V84");
                    Shape(null,Line(Color.FromRgb(0xFF,0x4F,0xD0),3),"M0,84 H100");
                    break;
                default:
                    dc.DrawEllipse(Fill(light),null,new Point(66,34),13,13);
                    Shape(Dark(.25),null,"M0,74 L28,52 L50,68 L68,56 L100,76 V100 H0 Z");
                    break;
            }
        }
        drawing.ClipGeometry=new RectangleGeometry(new Rect(0,0,100,100));
        var image=new DrawingImage(drawing);image.Freeze();return image;
    }

    // A border does not clip its picture to its round corners by itself.
    private static Border RoundedTop(Border picture)
    {
        picture.SizeChanged+=(_,_)=>picture.Clip=new RectangleGeometry(new Rect(0,0,picture.ActualWidth,picture.ActualHeight+16),16,16);
        return picture;
    }

    private static FrameworkElement CoverPicture(TrackSample option)
    {
        Color a=option.Palette.Primary,b=option.Palette.Secondary.A>0?option.Palette.Secondary:option.Palette.Primary;
        var cover=new Border{Width=80,Height=80,CornerRadius=new(13),Background=new ImageBrush(option.Cover){Stretch=Stretch.UniformToFill},
            HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,
            Effect=new System.Windows.Media.Effects.DropShadowEffect{BlurRadius=14,ShadowDepth=5,Direction=270,Opacity=.4}};
        return RoundedTop(new Border{Child=cover,Height=112,CornerRadius=new(16,16,0,0),
            Background=new LinearGradientBrush(Color.FromArgb(0x70,a.R,a.G,a.B),Color.FromArgb(0xB0,b.R,b.G,b.B),45)});
    }

    // A real piece of MayBi on the person's wallpaper, in the colours it has while the cover plays.
    // With song false the same pictures show the part in the draft's own colours, for the tab "Colors".
    private Border PartPicture(Settings s,TrackSample sample,string part,bool on,bool song=true)
    {
        var painted=song?WithSongColors(s):s;
        var look=MayFinderAppearance.For(painted);
        ThemeSurface? own=part=="Settings"?ThemeSurface.Settings:TrackSurface(part);
        Brush accent=own is { } surface?ThemePalette.AccentBrush(surface,painted)
            :new SolidColorBrush(TrackColorPolicy.SongColor(s,trackPreviewPalette)??Colors.Gray);
        const double width=240,height=118;
        var desk=new Grid{Width=width,Height=height,ClipToBounds=true};
        if(!Accessibility.HighContrast)
        {
            bool dock=part=="Dock";
            var wall=new StudioDesktop(false,app.Assistant.Options.Enabled,app.Assistant.Options.IslandCharacter,new Size(width,height),width*(dock?2.2:3.4))
                {NoIsland=true,SampleDock=dock,Bare=!dock,DockLift=dock?30:0,Width=width,Height=height};
            wall.Paint(painted);desk.Children.Add(wall);
            // In the song's colours the whole picture takes a wash of the song, as in mockup mk64-5.
            if(song&&TrackColorPolicy.SongColor(s,trackPreviewPalette) is {} wash)
                desk.Children.Add(new Border{Background=new SolidColorBrush(Color.FromArgb(54,wash.R,wash.G,wash.B)),IsHitTestVisible=false});
        }
        void Card(UIElement child,double radius,VerticalAlignment vertical,double top=0)
        {
            var card=look.Card(child,radius);
            card.HorizontalAlignment=HorizontalAlignment.Center;card.VerticalAlignment=vertical;card.Margin=new(0,top,0,0);
            MayFinderAppearance.Preserve(card);desk.Children.Add(card);
        }
        switch(part)
        {
            case "Island":
                // The closed island while the song plays: its cover and the wave in the song's colour.
                // On "Colours" the tile shows the island the mockup shows (mk64-2): the hover player with its cover.
                var island=song?CapsuleIsland(painted,true):HoverMusic(painted);
                double fit=song?.8:Math.Min(.8,Math.Min((width-24)/Math.Max(1,island.Size.Width),(height-14)/Math.Max(1,island.Size.Height)));
                island.Island.HorizontalAlignment=HorizontalAlignment.Center;island.Island.VerticalAlignment=VerticalAlignment.Top;
                island.Island.LayoutTransform=new ScaleTransform(fit,fit);
                desk.Children.Add(island.Island);
                break;
            case "Capsules":
                var row=new StackPanel{Orientation=Orientation.Horizontal,Margin=new(2,0,8,0)};
                row.Children.Add(new Border{Width=22,Height=22,CornerRadius=new(11),Margin=new(0,0,9,0),Background=new ImageBrush(sample.Cover){Stretch=Stretch.UniformToFill}});
                var words=UI.Text(Localization.Text("Now playing"),12,look.Ink);words.VerticalAlignment=VerticalAlignment.Center;row.Children.Add(words);
                row.Children.Add(new Border{Width=16,Height=3,CornerRadius=new(1.5),Margin=new(9,0,0,0),Background=accent,VerticalAlignment=VerticalAlignment.Center});
                Card(row,17,VerticalAlignment.Center,song?0:-30);
                if(!song)
                {
                    // Mockup mk64-2: a timer capsule under the song, its ring in the colour of the capsules.
                    var timer=new StackPanel{Orientation=Orientation.Horizontal,Margin=new(2,0,6,0)};
                    timer.Children.Add(new CapsuleRing{Paint=accent,Share=.72,Margin=new(0,0,8,0),VerticalAlignment=VerticalAlignment.Center});
                    var time=UI.Text("18:24",12,look.Ink);time.VerticalAlignment=VerticalAlignment.Center;timer.Children.Add(time);
                    Card(timer,17,VerticalAlignment.Center,52);
                }
                break;
            case "Settings":
                // A small Settings window: its menu, a slider, a switch and Apply in the accent of the window.
                var side=new StackPanel{Width=30,Margin=new(0,2,12,0)};
                foreach(bool lit in new[]{false,true,false,false})
                    side.Children.Add(new Border{Height=7,CornerRadius=new(3.5),Margin=new(0,3,0,3),Background=lit?accent:look.Ink,Opacity=lit?.85:.16});
                var pane=new StackPanel{Width=112};
                var heading=UI.Text(Localization.Text("Appearance"),10,look.Ink);heading.FontWeight=FontWeights.SemiBold;pane.Children.Add(heading);
                pane.Children.Add(new Border{Height=2,Width=60,HorizontalAlignment=HorizontalAlignment.Left,Margin=new(0,3,0,8),Background=accent});
                var controlsRow=new Grid{Margin=new(0,0,0,8)};
                controlsRow.Children.Add(new Border{Height=3,Width=60,CornerRadius=new(1.5),HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Center,Background=look.Ink,Opacity=.2});
                controlsRow.Children.Add(new Border{Height=3,Width=36,CornerRadius=new(1.5),HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Center,Background=accent});
                controlsRow.Children.Add(new Ellipse{Width=9,Height=9,Fill=Brushes.White,HorizontalAlignment=HorizontalAlignment.Left,Margin=new(32,0,0,0),VerticalAlignment=VerticalAlignment.Center});
                var toggle=new Border{Width=22,Height=12,CornerRadius=new(6),Background=accent,HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Center,
                    Child=new Ellipse{Width=8,Height=8,Fill=Brushes.White,HorizontalAlignment=HorizontalAlignment.Right,Margin=new(0,0,2,0)}};
                controlsRow.Children.Add(toggle);pane.Children.Add(controlsRow);
                var apply=UI.Text(Localization.Text("Apply"),9,UI.Brush("#1B1A1A"));apply.FontWeight=FontWeights.SemiBold;
                pane.Children.Add(new Border{Child=apply,Background=accent,CornerRadius=new(6),Padding=new(9,3,9,3),HorizontalAlignment=HorizontalAlignment.Left});
                Card(new StackPanel{Orientation=Orientation.Horizontal,Children={side,pane}},12,VerticalAlignment.Center);
                break;
            case "Start":
                var start=new StackPanel{Width=136};
                var search=new StackPanel{Orientation=Orientation.Horizontal,Margin=new(8,2,8,2)};
                var glass=Icons.Create("search",10,accent);glass.Margin=new(0,0,6,0);search.Children.Add(glass);
                search.Children.Add(UI.Text(Localization.Text("Search¦start picture"),9.5,look.Ink));
                start.Children.Add(new Border{Child=search,CornerRadius=new(10),BorderThickness=new(1.5),BorderBrush=accent,Margin=new(0,0,0,7)});
                var apps=new UniformGrid{Columns=4};
                // Real programs of Windows with their own icons, as Start shows them on the other pages.
                foreach(var program in StartPicturePrograms)
                {
                    var icon=new Image{Width=22,Height=22,Margin=new(0,4,0,4),Stretch=Stretch.Uniform};
                    apps.Children.Add(icon);_=ShowProgramIcon(icon,program);
                }
                start.Children.Add(apps);
                Card(start,14,VerticalAlignment.Center);
                break;
            case "Menus":
                var menu=new StackPanel{Width=130};
                foreach(var (glyph,name,chosen) in song?new[]{("external-link","Open¦menu picture",false),("settings-pin","Pin¦menu picture",true),("trash","Delete¦menu picture",false)}
                    :new[]{("external-link","Open¦menu picture",false),("settings-pin","Pin¦menu picture",true),("image","Change icon¦menu picture",false),("trash","Delete¦menu picture",false)})
                {
                    var line=new StackPanel{Orientation=Orientation.Horizontal,Margin=new(8,4,8,4)};
                    var icon=Icons.Create(glyph,11,chosen?accent:look.Ink);icon.Margin=new(0,0,8,0);line.Children.Add(icon);
                    line.Children.Add(UI.Text(Localization.Text(name),10,look.Ink));
                    menu.Children.Add(new Border{Child=line,CornerRadius=new(8),BorderThickness=new(1),BorderBrush=chosen?accent:Brushes.Transparent});
                }
                Card(menu,12,VerticalAlignment.Center);
                break;
            case "Wallpaper":
                desk.Children.Add(new Border{Background=accent,Opacity=.38});
                break;
        }
        if(!song)
            return RoundedTop(new Border{Child=new Viewbox{Child=desk,Stretch=Stretch.UniformToFill},Height=height,ClipToBounds=true,CornerRadius=new(16,16,0,0),IsHitTestVisible=false});
        // The mockup marks a chosen part with a round tick in the corner.
        var tick=new Grid{Width=22,Height=22,HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Top,Margin=new(0,8,8,0)};
        tick.Children.Add(new Ellipse{Fill=on?SettingsTheme.NeutralAccent:UI.Brush("#8015181D"),Stroke=on?null:UI.Brush("#B0FFFFFF"),StrokeThickness=1.4});
        if(on)tick.Children.Add(new System.Windows.Shapes.Path{Data=Geometry.Parse("M6.5,11.5 L9.8,14.6 L15.8,8"),Stroke=UI.Brush("#1B1A1A"),StrokeThickness=2});
        var frame=new Grid{Height=height,Children={new Viewbox{Child=desk,Stretch=Stretch.UniformToFill},tick}};
        // A part that does not take the colour stays dim, as in the mockup.
        if(!on)((UIElement)frame.Children[0]).Opacity=.42;
        return RoundedTop(new Border{Child=frame,Height=height,ClipToBounds=true,CornerRadius=new(16,16,0,0),IsHitTestVisible=false});
    }

    private static readonly string[] StartPicturePrograms=
    [
        System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),
        System.IO.Path.Combine(Environment.SystemDirectory,"notepad.exe"),System.IO.Path.Combine(Environment.SystemDirectory,"control.exe"),
        System.IO.Path.Combine(Environment.SystemDirectory,"taskmgr.exe"),System.IO.Path.Combine(Environment.SystemDirectory,"cmd.exe"),
        System.IO.Path.Combine(Environment.SystemDirectory,"charmap.exe"),System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"regedit.exe"),
        System.IO.Path.Combine(Environment.SystemDirectory,"mstsc.exe")
    ];

    private static async Task ShowProgramIcon(Image icon,string path)
    {
        if(!System.IO.File.Exists(path))return;
        if(await AppIconCache.GetAsync(new Shortcut{Name=System.IO.Path.GetFileNameWithoutExtension(path),Target=path},48) is {} image)icon.Source=image;
    }

    // The way the colour is taken, as the blend of the cover's own colours.
    private FrameworkElement StylePicture(Settings s,string style)
    {
        var second=trackPreviewPalette.Secondary.A>0?trackPreviewPalette.Secondary:trackPreviewPalette.Primary;
        Color main=TrackColorPolicy.Shape(TrackColorPolicy.Pick(trackPreviewPalette,s.TrackColorSource),style),
            back=TrackColorPolicy.Shape(second,style),
            glow=TrackColorPolicy.Shape(TrackColorPolicy.Mix(trackPreviewPalette.Primary,Color.FromRgb(0xFF,0xD2,0x7A),.65),style);
        Border Light(Color color,double x,double y)=>new()
        {
            Background=new RadialGradientBrush(color,Color.FromArgb(0,color.R,color.G,color.B)){Center=new(x,y),GradientOrigin=new(x,y),RadiusX=.7,RadiusY=1.1}
        };
        return RoundedTop(new Border
        {
            Height=72,CornerRadius=new(16,16,0,0),ClipToBounds=true,Background=new SolidColorBrush(back),
            Child=new Grid{Children={Light(main,.12,1),Light(glow,.92,.1)}}
        });
    }
}
