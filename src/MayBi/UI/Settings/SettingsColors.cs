using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace MayBi;

// "Colors": one theme and accent for all of MayBi, a live picture of every part
// of the person's own setup, and a switch per part for its own colour.
public sealed partial class SettingsWindow
{
    private static readonly string[] AccentSwatches=[SettingsTheme.DefaultAccent,"#FFFFFF","#9FD3FF","#D9CCFF","#F1DBAD","#FF9EB5","#4F6BFF",SettingsTheme.LegacyDefaultAccent];
    private static readonly (ThemeSurface Surface,string Title)[] ColorSurfaces=
    [
        (ThemeSurface.Island,"Island"),(ThemeSurface.Capsules,"Capsules and timers"),(ThemeSurface.Start,"MayBi Start"),
        (ThemeSurface.Dock,"MayDock"),(ThemeSurface.Settings,"Settings window"),(ThemeSurface.Menus,"Menus")
    ];

    private void ColorsSettings()
    {
        var s=Draft;
        var body=new StackPanel();AutomationProperties.SetAutomationId(body,"colors-page");
        var preview=new Grid{Width=960,Height=360};
        var frame=new Viewbox{Child=new Border{Width=960,Height=360,CornerRadius=new(18),ClipToBounds=true,Child=preview},Stretch=Stretch.Uniform,Margin=new(0,0,0,18)};
        ((Border)frame.Child).Loaded+=(sender,_)=>((Border)sender).Clip=new RectangleGeometry(new Rect(0,0,960,360),18,18);
        UI.LocalizedName(preview,"Colour preview");
        body.Children.Add(frame);

        var themes=new UniformGrid{Columns=6,Margin=new(0,0,0,16)};
        var accents=new WrapPanel{Margin=new(0,2,0,14)};
        var rows=new StackPanel();
        Action paint=()=>{};
        void Changed(){Save();paint();}

        body.Children.Add(Heading("Theme"));body.Children.Add(themes);
        var left=new StackPanel{Children={Heading("Shared accent"),accents}};
        var custom=new ColorPicker("Shared accent",s.UiAccent,[],s.RecentColors,value=>{s.UiAccent=value;Changed();},_=>{});
        var more=new Expander{Header=Localization.Text("Another colour"),Content=custom,Margin=new(0,0,0,14)};
        left.Children.Add(more);
        var glass=new Slider{Minimum=20,Maximum=100,Value=Math.Round(s.GlassOpacity*100),SmallChange=1,LargeChange=10,IsSnapToTickEnabled=true,TickFrequency=1};
        UI.LocalizedName(glass,"Glass opacity");
        glass.ValueChanged+=(_,e)=>{s.GlassOpacity=e.NewValue/100;Changed();};
        left.Children.Add(UI.Caption("Glass opacity",11.5,SettingsTheme.Quiet));left.Children.Add(glass);
        var columns=new Grid();columns.ColumnDefinitions.Add(new());columns.ColumnDefinitions.Add(new());
        var leftCard=ColorCard(left);var rightCard=ColorCard(new StackPanel{Children={Heading("Each part"),rows,Note("With the factory accent the island, capsules and dock stay white.")}});
        columns.RowDefinitions.Add(new(){Height=GridLength.Auto});columns.RowDefinitions.Add(new(){Height=GridLength.Auto});
        columns.Children.Add(leftCard);columns.Children.Add(rightCard);
        columns.SizeChanged+=(_,e)=>
        {
            if(!e.WidthChanged)return;
            bool wide=columns.ActualWidth>=720*Accessibility.TextScale;
            columns.ColumnDefinitions[1].Width=wide?new GridLength(1,GridUnitType.Star):new GridLength(0);
            Grid.SetColumn(rightCard,wide?1:0);Grid.SetRow(rightCard,wide?0:1);
            rightCard.Margin=wide?new(14,0,0,0):new(0,14,0,0);
        };
        body.Children.Add(columns);
        var music=TrackColorsCard(s);music.Margin=new(0,14,0,0);body.Children.Add(music);

        paint=()=>
        {
            PaintColorPreview(preview,s);
            themes.Children.Clear();
            // Short names fit the tiles; the packs keep their longer names elsewhere.
            string[] names=["From wallpaper","White","Black","Graphite","Glass","Warm"];
            for(int i=0;i<names.Length&&i<AppearancePackPolicy.BuiltIn.Length;i++)themes.Children.Add(ThemeTile(s,names[i],AppearancePackPolicy.BuiltIn[i].Pack,Changed));
            accents.Children.Clear();
            foreach(var hex in AccentSwatches)accents.Children.Add(Swatch(hex,s.UiAccent.Equals(hex,StringComparison.OrdinalIgnoreCase),()=>{s.UiAccent=hex;Changed();}));
            rows.Children.Clear();
            foreach(var (surface,title) in ColorSurfaces)rows.Children.Add(SurfaceRow(s,surface,title,Changed));
        };
        paint();
        page.Children.Add(body);
    }

    private static TextBlock Heading(string text)
    {
        var label=UI.Caption(text,13,SettingsTheme.Bone);label.FontWeight=FontWeights.SemiBold;label.Margin=new(0,0,0,8);
        return label;
    }

    private static TextBlock Note(string text)
    {
        var note=UI.Caption(text,11,SettingsTheme.Quiet);note.TextWrapping=TextWrapping.Wrap;note.Margin=new(0,8,0,0);
        return note;
    }

    private static Border ColorCard(UIElement child)=>new()
    {
        CornerRadius=new(16),Padding=new(18,14,18,16),Background=SettingsTheme.CardRaised,BorderBrush=SettingsTheme.Line,BorderThickness=new(1),
        VerticalAlignment=VerticalAlignment.Top,Child=child
    };

    private static Button Swatch(string hex,bool selected,Action choose,double size=28)
    {
        var color=UI.Brush(hex).Color;
        var button=new Button
        {
            Width=size,Height=size,MinWidth=0,MinHeight=0,Padding=new(0),Margin=new(0,0,10,8),Cursor=Cursors.Hand,Background=new SolidColorBrush(color),
            BorderBrush=selected?SettingsTheme.Bone:SettingsTheme.Line,BorderThickness=new(selected?2.5:1),Tag=new CornerRadius(size/2)
        };
        MayFinderAppearance.Preserve(button);
        AutomationProperties.SetName(button,hex);
        AutomationProperties.SetItemStatus(button,selected?Localization.Text("Selected"):"");
        button.Click+=(_,_)=>choose();
        return button;
    }

    private Button ThemeTile(Settings s,string caption,AppearancePack pack,Action changed)
    {
        bool light=pack.Style=="Light",dark=pack.Style=="Dark";
        Color tint=UI.Brush(pack.Palette=="Wallpaper"?WallpaperTint.Hex:pack.Palette=="Custom"?pack.Tint:pack.Palette=="Warm"?"#9A8A77":"#8D9399").Color;
        Brush fill=light?UI.Brush("#EEF1F4"):dark?UI.Brush("#14171B"):new LinearGradientBrush(tint,Color.FromRgb(0x30,0x34,0x3A),45);
        var dot=new Border{Width=14,Height=14,CornerRadius=new(7),Background=new SolidColorBrush(UI.Brush(pack.UiAccent).Color),
            HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Bottom,Margin=new(8)};
        var picture=new Border{Height=52,CornerRadius=new(9),Background=fill,Child=dot};
        var label=UI.Caption(caption,11.5,SettingsTheme.Bone);label.HorizontalAlignment=HorizontalAlignment.Center;label.Margin=new(0,7,0,0);
        label.TextTrimming=TextTrimming.CharacterEllipsis;label.TextWrapping=TextWrapping.NoWrap;
        bool on=s.MayFinderStyle==pack.Style&&s.GlassPalette==pack.Palette&&s.UiAccent.Equals(pack.UiAccent,StringComparison.OrdinalIgnoreCase);
        var button=new Button
        {
            Content=new StackPanel{Children={picture,label}},Padding=new(7),Margin=new(0,0,8,0),Cursor=Cursors.Hand,HorizontalContentAlignment=HorizontalAlignment.Stretch,
            Background=SettingsTheme.Card,BorderBrush=on?SettingsTheme.Lime:SettingsTheme.Line,BorderThickness=new(on?2:1),Tag=new CornerRadius(14),ToolTip=Localization.Text(caption)
        };
        MayFinderAppearance.Preserve(button);
        AutomationProperties.SetName(button,Localization.Text(caption));
        AutomationProperties.SetItemStatus(button,on?Localization.Text("Selected"):"");
        button.Click+=(_,_)=>{AppearancePackPolicy.Apply(s,pack);changed();};
        return button;
    }

    private FrameworkElement SurfaceRow(Settings s,ThemeSurface surface,string title,Action changed)
    {
        bool own=!ThemePalette.Follows(surface,s);
        var name=UI.Text(Localization.Text(title),13,SettingsTheme.Bone);name.VerticalAlignment=VerticalAlignment.Center;
        var dot=new Border{Width=16,Height=16,CornerRadius=new(8),Margin=new(0,0,12,0),Background=ThemePalette.AccentBrush(surface,s),VerticalAlignment=VerticalAlignment.Center};
        var switcher=Segmented(title,["Shared","Own"],own?1:0,at=>
        {
            if((at==1)==own)return;
            ThemePalette.SetOwn(surface,s,at==1?ThemePalette.Hex(surface,s):null);
            changed();
        });
        switcher.Host.Width=170;
        var line=new DockPanel{LastChildFill=true};
        DockPanel.SetDock(switcher.Host,Dock.Right);line.Children.Add(switcher.Host);
        DockPanel.SetDock(dot,Dock.Right);line.Children.Add(dot);
        line.Children.Add(name);
        var row=new StackPanel{Margin=new(0,0,0,4),Children={new Border{Padding=new(0,7,0,7),BorderBrush=SettingsTheme.Line,BorderThickness=new(0,1,0,0),Child=line}}};
        if(own)
        {
            var choices=new WrapPanel();
            foreach(var hex in AccentSwatches)
                choices.Children.Add(Swatch(hex,ThemePalette.Hex(surface,s).Equals(hex,StringComparison.OrdinalIgnoreCase),()=>{ThemePalette.SetOwn(surface,s,hex);changed();},20));
            row.Children.Add(choices);
        }
        return row;
    }

    // Sample widgets share the draft's glass and show custom accents on their controls.
    private void PaintColorPreview(Grid preview,Settings s)
    {
        preview.Children.Clear();
        if(!Accessibility.HighContrast)
        {
            var desk=new StudioDesktop(false,app.Assistant.Options.Enabled,app.Assistant.Options.IslandCharacter,new Size(960,360))
                {CapsuleIsland=true,SampleDock=true};
            desk.Paint(s);preview.Children.Add(desk);
        }
        var look=MayFinderAppearance.For(s);
        Brush Accent(ThemeSurface surface)=>Accessibility.HighContrast||ThemePalette.UsesDefault(surface,s)
            ?look.Ink:ThemePalette.AccentBrush(surface,s);
        void Part(UIElement child,double x,double y,double width,double height,double radius=22)
        {
            var part=look.Card(new Viewbox{Child=child,StretchDirection=StretchDirection.DownOnly},radius);
            part.Width=width;part.Height=height;part.Padding=new(9,4,9,4);
            part.HorizontalAlignment=HorizontalAlignment.Left;part.VerticalAlignment=VerticalAlignment.Top;
            part.Margin=new(x,y,0,0);
            MayFinderAppearance.Preserve(part);
            preview.Children.Add(part);
        }
        TextBlock Center(string text,double size)
        {
            var label=UI.Text(text,size,look.Ink);label.HorizontalAlignment=HorizontalAlignment.Center;
            if(size>=18)label.FontWeight=FontWeights.SemiBold;
            return label;
        }

        Part(PreviewMusic(Accent(ThemeSurface.Capsules),true),562,6,174,42);
        var forecast=new StackPanel{Width=166};
        forecast.Children.Add(Center(Localization.Text("Dushanbe"),20));
        forecast.Children.Add(Center(Localization.Text("Today"),13));
        forecast.Children.Add(new WeatherArtwork{Code=2,Width=94,Height=80,DecorativeMotion=false,Margin=new(0,8,0,0)});
        forecast.Children.Add(Center("21°",36));
        forecast.Children.Add(Center(Localization.Text("Cloudy¦preview"),14));
        var details=Center(Localization.Format("{0:0} km/h",4)+"       45 %       56 %",12);
        details.Margin=new(0,12,0,0);forecast.Children.Add(details);
        Part(forecast,32,62,194,256,30);

        for(int column=0;column<2;column++)
        {
            double x=684+column*132;
            var tile=PreviewTile(look.Ink,calendar:column==0);tile.Width=94;
            Part(tile,x,62,122,106);
            var controls=new UniformGrid{Columns=2,Rows=2,Width=102,Height=94};
            for(int i=0;i<4;i++)
                controls.Children.Add(new Border{Width=38,Height=38,CornerRadius=new(19),Background=look.Tile,
                    BorderBrush=look.Line,BorderThickness=new(1),
                    Child=new System.Windows.Shapes.Ellipse{Width=9,Height=9,Fill=Accent(column==0?ThemeSurface.Settings:ThemeSurface.Menus)}});
            Part(controls,x,178,122,106);
        }
    }
}
