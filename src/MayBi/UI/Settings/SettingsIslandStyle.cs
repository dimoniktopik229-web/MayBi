using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace MayBi;

public sealed partial class SettingsWindow
{
    // Island style: one card per ready-made design, each a small live island
    // over a sample wallpaper. A click stages the style for Apply.
    private FrameworkElement IslandStyleEditor(Settings s,Action changed)
    {
        var panel=new StackPanel();
        var gallery=new System.Windows.Controls.Primitives.UniformGrid{Columns=2,Margin=new(-4,0,-4,0)};
        var frames=new List<(string Id,Border Frame,Button Card)>();
        var note=UI.Caption("Your own island colors apply to the Classic style.",11,SettingsTheme.Quiet);
        note.TextWrapping=TextWrapping.Wrap;note.Margin=new(2,6,2,0);
        void Mark()
        {
            string selected=IslandSkins.Normalize(s.IslandStyle);
            foreach(var (id,frame,card) in frames)
            {
                bool on=id==selected;
                frame.BorderBrush=on?SettingsTheme.NeutralAccent:SettingsTheme.Line;
                frame.BorderThickness=new(on?2:1);frame.Padding=new(on?2:3);
                AutomationProperties.SetItemStatus(card,on?Localization.Text("Selected"):"");
            }
            note.Visibility=IslandPalette.CustomColors(s)&&selected!=IslandSkins.Classic?Visibility.Visible:Visibility.Collapsed;
        }
        foreach(string id in IslandSkins.Ids)
        {
            string style=id;
            var title=UI.Caption(IslandSkins.Caption(style),12,SettingsTheme.Bone);
            title.FontWeight=FontWeights.SemiBold;title.Margin=new(3,6,3,0);
            title.TextTrimming=TextTrimming.CharacterEllipsis;title.TextWrapping=TextWrapping.NoWrap;
            var help=UI.Caption(IslandSkins.Description(style),10.5,SettingsTheme.Quiet);
            help.TextWrapping=TextWrapping.Wrap;help.Margin=new(3,2,3,0);help.MaxWidth=150;
            var frame=new Border{CornerRadius=new(14),BorderThickness=new(1),Padding=new(3),Child=IslandStyleSwatch(s,style)};
            var card=new Button
            {
                Content=new StackPanel{Children={frame,title,help}},Padding=new(4),Margin=new(0,0,0,6),
                Background=Brushes.Transparent,BorderThickness=new(0),Tag=new CornerRadius(14),
                HorizontalContentAlignment=HorizontalAlignment.Left,VerticalContentAlignment=VerticalAlignment.Top,
                Cursor=System.Windows.Input.Cursors.Hand,ToolTip=Localization.Text(IslandSkins.Description(style))
            };
            AutomationProperties.SetName(card,Localization.Text(IslandSkins.Caption(style)));
            AutomationProperties.SetHelpText(card,Localization.Text(IslandSkins.Description(style)));
            AutomationProperties.SetAutomationId(card,"island-style:"+style);
            card.Click+=(_,_)=>
            {
                if(IslandSkins.Normalize(s.IslandStyle)==style)return;
                s.IslandStyle=style;Mark();changed();
            };
            frames.Add((style,frame,card));gallery.Children.Add(card);
        }
        Mark();
        panel.Children.Add(gallery);panel.Children.Add(note);
        return panel;
    }

    // A miniature: sample wallpaper, a floating island in the chosen style, a
    // clock and an accent dot, so the readability of each style shows at a glance.
    private static FrameworkElement IslandStyleSwatch(Settings s,string style)
    {
        const double width=132,height=72;
        var scene=new Grid{Width=width,Height=height,ClipToBounds=true,IsHitTestVisible=false};
        scene.Clip=new RectangleGeometry(new Rect(0,0,width,height),11,11);
        scene.Background=new LinearGradientBrush(new GradientStopCollection
        {
            new(Color.FromRgb(58,78,120),0),new(Color.FromRgb(132,104,150),.55),new(Color.FromRgb(232,160,128),1)
        },new Point(0,0),new Point(1,1));
        var island=new IslandSurface
        {
            Width=width,Height=34,SurfaceWidth=92,SurfaceHeight=28,
            HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Top,
            Margin=new(0,10,0,0),IsHitTestVisible=false,GlassLift=0
        };
        IslandProfilePreview.ApplySurface(island,s,false,"Top",style);
        island.Notch=false;island.Radius=14;island.Refresh();
        scene.Children.Add(island);
        bool lightInk=style!=IslandSkins.Classic||!MayFinderAppearance.For(s).Light||IslandPalette.CustomColors(s);
        var ink=style==IslandSkins.Classic&&IslandPalette.CustomColors(s)
            ?UI.ContrastText(s.Background):lightInk?Brushes.White:UI.Brush("#1C1C1E");
        var row=new DockPanel{Width=74,Height=28,Margin=new(0,10,0,0),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Top,LastChildFill=false};
        var dot=new System.Windows.Shapes.Ellipse{Width=7,Height=7,Fill=ThemePalette.AccentBrush(ThemeSurface.Island,s),VerticalAlignment=VerticalAlignment.Center};
        DockPanel.SetDock(dot,Dock.Right);
        var clock=new TextBlock{Text="9:41",FontSize=11,FontWeight=FontWeights.SemiBold,Foreground=ink,VerticalAlignment=VerticalAlignment.Center};
        row.Children.Add(dot);row.Children.Add(clock);
        scene.Children.Add(row);
        return scene;
    }
}
