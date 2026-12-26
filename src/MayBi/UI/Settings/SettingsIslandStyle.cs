using System;
using System.Linq;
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
        var gallery=new System.Windows.Controls.Primitives.UniformGrid{Columns=5,Margin=new(-4,0,-4,0)};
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
                frame.BorderThickness=new(on?2:1);frame.Padding=new(on?0:1);
                AutomationProperties.SetItemStatus(card,on?Localization.Text("Selected"):"");
            }
            note.Visibility=IslandPalette.CustomColors(s)&&selected!=IslandSkins.Classic?Visibility.Visible:Visibility.Collapsed;
        }
        foreach(string id in IslandSkins.Ids)
        {
            string style=id;
            var title=UI.Caption(IslandSkins.Caption(style),12,SettingsTheme.Bone);
            title.FontWeight=FontWeights.SemiBold;title.Margin=new(3,6,3,0);
            title.TextWrapping=TextWrapping.Wrap;
            var help=UI.Caption(Localization.Text(style switch
            {
                "Obsidian"=>"Gloss and a thin edge¦island","Graphite"=>"Matte dark grey¦island","Midnight"=>"Glows with the accent¦island",
                "Halo"=>"Black with an outline¦island",_=>"Your theme and colors¦island"
            }),10.5,SettingsTheme.Quiet);
            help.TextWrapping=TextWrapping.Wrap;help.Margin=new(3,2,3,0);help.MaxWidth=150;
            title.Margin=new(10,7,8,0);help.Margin=new(10,2,8,9);help.MaxWidth=double.PositiveInfinity;
            var frame=new Border{CornerRadius=new(14),BorderThickness=new(1),Padding=new(1),Background=SettingsTheme.CardRaised,
                Child=new StackPanel{Children={IslandStyleSwatch(s,style),title,help}}};
            var card=new Button
            {
                Content=frame,Padding=new(0),Margin=new(0,0,4,8),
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

    // The wallpaper with the real closed island of that design.
    private FrameworkElement IslandStyleSwatch(Settings s,string style)
    {
        var sample=PreferenceReset.CloneOf(s);sample.IslandStyle=style;
        var desk=ThemeTileDesk(sample,132,72,null,dock:false);
        // The pet and its hat are a little taller than the closed island, which would cut them off.
        foreach(var orb in SettingTree(desk).OfType<AssistantOrb>()){orb.RenderTransformOrigin=new(.5,.7);orb.RenderTransform=new ScaleTransform(.74,.74);}
        return new Viewbox{Child=desk,Stretch=Stretch.Uniform,IsHitTestVisible=false};
    }
}
