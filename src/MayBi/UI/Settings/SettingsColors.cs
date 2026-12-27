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

// The colour tab of "Theme & colors": one accent for all of MayBi and a switch
// per part for its own colour.
public sealed partial class SettingsWindow
{
    private static readonly string[] AccentSwatches=[SettingsTheme.DefaultAccent,"#FFFFFF","#9FD3FF","#D9CCFF","#F1DBAD","#FF9EB5","#4F6BFF",SettingsTheme.LegacyDefaultAccent];
    private static readonly (ThemeSurface Surface,string Title)[] ColorSurfaces=
    [
        (ThemeSurface.Island,"Island"),(ThemeSurface.Capsules,"Capsules and timers"),(ThemeSurface.Start,"MayBi Start"),
        (ThemeSurface.Dock,"MayDock"),(ThemeSurface.Settings,"Settings window"),(ThemeSurface.Menus,"Menus")
    ];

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

    // Mockup mk64-2: each part as a tile with its real picture, "Shared / Own" and the dot of its colour.
    private FrameworkElement SurfaceTiles(Settings s,Action changed)
    {
        var grid=new UniformGrid{Columns=3,Margin=new(0,8,-10,0)};
        foreach(var (surface,title) in ColorSurfaces)grid.Children.Add(SurfaceTile(s,surface,title,changed));
        grid.SizeChanged+=(_,_)=>grid.Columns=grid.ActualWidth<700*Accessibility.TextScale?2:3;
        var note=Note(Localization.Text("With the factory accent the island, capsules and dock stay white."));note.Margin=new(0,2,0,4);
        return new StackPanel{Children={grid,note}};
    }

    private FrameworkElement SurfaceTile(Settings s,ThemeSurface surface,string title,Action changed)
    {
        bool own=!ThemePalette.Follows(surface,s);
        string part=surface switch
        {
            ThemeSurface.Island=>"Island",ThemeSurface.Capsules=>"Capsules",ThemeSurface.Start=>"Start",
            ThemeSurface.Dock=>"Dock",ThemeSurface.Settings=>"Settings",_=>"Menus"
        };
        var picture=PartPicture(s,TrackSamples[0],part,true,song:false);
        var name=UI.Text(Localization.Text(title),13,SettingsTheme.Bone);name.FontWeight=FontWeights.SemiBold;name.Margin=new(14,10,14,0);
        var dot=new Border{Width=26,Height=26,CornerRadius=new(13),Background=ThemePalette.AccentBrush(surface,s),VerticalAlignment=VerticalAlignment.Center,
            BorderBrush=SettingsTheme.LineSoft,BorderThickness=new(1)};
        AutomationProperties.SetName(dot,ThemePalette.Hex(surface,s));
        var switcher=Segmented(title,["Shared","Own"],own?1:0,at=>
        {
            if((at==1)==own)return;
            ThemePalette.SetOwn(surface,s,at==1?ThemePalette.Hex(surface,s):null);
            changed();
        });
        var line=new DockPanel{LastChildFill=false,Margin=new(10,8,14,12)};
        DockPanel.SetDock(dot,Dock.Right);line.Children.Add(dot);
        line.Children.Add(switcher.Host);
        var body=new StackPanel{Children={picture,name,line}};
        if(own)
        {
            var choices=new WrapPanel{Margin=new(14,0,8,8)};
            foreach(var hex in AccentSwatches)
                choices.Children.Add(Swatch(hex,ThemePalette.Hex(surface,s).Equals(hex,StringComparison.OrdinalIgnoreCase),()=>{ThemePalette.SetOwn(surface,s,hex);changed();},20));
            body.Children.Add(choices);
        }
        var tile=new Border{CornerRadius=new(16),BorderThickness=new(1),BorderBrush=SettingsTheme.LineSoft,Background=SettingsTheme.CardRaised,Margin=new(0,0,10,10),Child=body};
        MayFinderAppearance.Preserve(tile);
        AutomationProperties.SetAutomationId(tile,"surface-tile:"+surface);
        return tile;
    }

    // The mockup names the accent ("Peach"), not its code.
    private static string AccentName(string hex)
    {
        int at=Array.FindIndex(AccentSwatches,swatch=>swatch.Equals(hex,StringComparison.OrdinalIgnoreCase));
        string[] names=["Peach¦accent","White¦accent","Sky blue¦accent","Lilac¦accent","Sand¦accent","Pink¦accent","Blue¦accent","Lime¦accent"];
        return at>=0&&at<names.Length?Localization.Text(names[at]):hex;
    }
}
