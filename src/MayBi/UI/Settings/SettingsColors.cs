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
}
