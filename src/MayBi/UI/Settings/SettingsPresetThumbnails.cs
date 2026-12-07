using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
namespace MayBi;

// Small pictures of appearance packs: the card wallpaper with the pack's island, dock and accent,
// so a preset can be chosen by how it looks instead of by name.
public sealed partial class SettingsWindow
{
    private static Color PresetSurface(AppearancePack p)
    {
        if(p.Style=="Light")return Color.FromRgb(0xEC,0xEC,0xF0);
        if(p.Style=="Dark")return Color.FromRgb(0x10,0x10,0x12);
        var tint=p.Palette switch
        {
            "Warm"=>Color.FromRgb(0x8A,0x78,0x60),"Original"=>Color.FromRgb(0x6C,0x82,0x9A),
            "Wallpaper"=>Color.FromRgb(0x5E,0x72,0x78),"Custom"=>(Color)ColorConverter.ConvertFromString(p.Tint),
            _=>Color.FromRgb(0x7A,0x7A,0x7E)
        };
        // Glass: the tint over a dark base, denser as the opacity grows.
        byte Mix(byte c)=>(byte)Math.Clamp(c*(.35+.45*p.TintStrength)+18*(1-p.GlassOpacity),0,255);
        return Color.FromArgb((byte)(110+140*p.GlassOpacity),Mix(tint.R),Mix(tint.G),Mix(tint.B));
    }

    private static Brush PresetAccent(AppearancePack p)
    {
        try{return new SolidColorBrush((Color)ColorConverter.ConvertFromString(p.UiAccent));}
        catch(FormatException){return Brushes.White;}
    }

    internal static FrameworkElement PresetSwatch(AppearancePack p,double size)=>new Border
    {
        Width=size,Height=size,CornerRadius=new(size/3.5),Background=new SolidColorBrush(PresetSurface(p)),
        BorderBrush=PresetAccent(p),BorderThickness=new(1.5)
    };

    private static FrameworkElement PresetThumbnail(AppearancePack p,double width,double height)
    {
        var surface=new SolidColorBrush(PresetSurface(p));
        bool light=p.Style=="Light";
        var ink=light?Brushes.Black:Brushes.White;
        double radius=Math.Clamp(p.CornerRadius/4,2,9);
        var scene=new Grid{Width=width,Height=height,ClipToBounds=true};
        scene.Children.Add(new Border{Background=Accessibility.HighContrast?SystemColors.WindowBrush:
            new ImageBrush(PreviewArtwork.Coast){Stretch=Stretch.UniformToFill,AlignmentY=AlignmentY.Center}});
        // Island with a clock and the accent dot.
        var island=new Border{Width=width*.42,Height=13,CornerRadius=new(6.5),Background=surface,Margin=new(0,7,0,0),
            HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Top,
            Child=new DockPanel{Margin=new(6,0,6,0),Children=
            {
                new TextBlock{Text="12:30",FontSize=7,Foreground=ink,VerticalAlignment=VerticalAlignment.Center},
                new Border{Width=5,Height=5,CornerRadius=new(2.5),Background=PresetAccent(p),HorizontalAlignment=HorizontalAlignment.Right}
            }}};
        scene.Children.Add(island);
        // A widget card in the middle, showing the corner radius.
        scene.Children.Add(new Border{Width=width*.34,Height=height*.3,CornerRadius=new(radius),Background=surface,
            HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Center,Margin=new(width*.1,4,0,0),
            Child=new StackPanel{Margin=new(6,5,6,0),Children=
            {
                new Border{Height=3,Width=width*.16,CornerRadius=new(1.5),Background=ink,Opacity=p.BoldHeadings?.9:.6,HorizontalAlignment=HorizontalAlignment.Left},
                new Border{Height=3,Width=width*.24,CornerRadius=new(1.5),Background=ink,Opacity=.35,Margin=new(0,4,0,0),HorizontalAlignment=HorizontalAlignment.Left}
            }}});
        // Dock with icons in the pack's shape.
        var dock=new StackPanel{Orientation=Orientation.Horizontal,Margin=new(5,3,5,3)};
        string[] icons=["#4F8DF5","#F5B342","#4CC38A","#E35D6A","#A78BFA"];
        double iconRadius=p.IconShape switch{"Circle"=>4.5,"Square"=>1,"Original"=>2,_=>2.8};
        foreach(string color in icons)
            dock.Children.Add(new Border{Width=9,Height=9,Margin=new(2,0,2,0),CornerRadius=new(iconRadius),Background=UI.Brush(color),
                Effect=p.IconShadow>0&&!Accessibility.HighContrast?new System.Windows.Media.Effects.DropShadowEffect{BlurRadius=p.IconShadow/6.0,ShadowDepth=1,Opacity=.45}:null});
        scene.Children.Add(new Border{Child=dock,CornerRadius=new(Math.Clamp(radius,3,8)),Background=surface,Margin=new(0,0,0,7),
            HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Bottom});
        return new Border{Child=scene,CornerRadius=new(10),ClipToBounds=true,BorderThickness=new(.7),
            BorderBrush=Accessibility.HighContrast?SystemColors.WindowTextBrush:UI.Brush("#40FFFFFF"),
            Clip=new RectangleGeometry(new Rect(0,0,width,height),10,10)};
    }
}
