using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace MayBi;

// Sizes and colours of the May Ai chat (approved mockup mk42-ai at 85%). The window takes the glass of Start;
// inside the island the same parts lie on the island's own dark surface.
internal sealed class AssistantLook
{
    internal const double Bubble=17,Corner=5,Round=32,Side=15;
    internal readonly Brush Ink,Muted,Chip,Raised,Line,OnAccent,Tint;
    internal readonly SolidColorBrush Accent,Dots;
    internal AssistantLook(bool island)
    {
        if(!island)
        {
            var palette=MayFinderAppearance.Live;Ink=palette.Ink;Muted=StartCards.Muted(palette);Chip=StartCards.Chip(palette);Raised=StartCards.Raised(palette);Line=StartCards.Line(palette);Tint=palette.Surface;
            Accent=StartCards.Accent();Dots=StartCards.AccentInk(palette);OnAccent=StartCards.OnAccent();return;
        }
        bool contrast=Accessibility.HighContrast;
        Ink=contrast?SystemColors.WindowTextBrush:Brushes.White;Muted=contrast?SystemColors.WindowTextBrush:UI.Brush("#B4B7BE");
        Chip=contrast?SystemColors.WindowBrush:UI.Brush("#17FFFFFF");Raised=contrast?SystemColors.WindowBrush:UI.Brush("#1CFFFFFF");Line=contrast?SystemColors.WindowTextBrush:UI.Brush("#12FFFFFF");Tint=UI.Brush("#17181C");
        Accent=Dots=contrast?SystemColors.HighlightBrush:ThemePalette.LiveAccentBrush(ThemeSurface.Island);
        // White words on white glass: a pale accent becomes a soft grey there, its dark text stays.
        if(!contrast && App.Current?.Settings is {} settings && IslandPalette.OpenTone(settings)==Tone.Light && ThemeInk.Luminance(Accent.Color)>.7){Accent=UI.Brush("#DDE0E6");Dots=UI.Brush("#5B616B");}
        OnAccent=contrast?SystemColors.HighlightTextBrush:UI.ContrastText(Accent.Color.ToString());
    }

    // Which model answers and where it runs.
    internal static string Model(AssistantProvider? provider)
    {
        if(provider==null)return Localization.Text("Choose a provider to get started");
        string name=provider.Model.Length>0?provider.Model:provider.Name;
        string host=Uri.TryCreate(provider.BaseUrl,UriKind.Absolute,out var address)?address.Host:"";
        string place=AssistantTransport.IsLocalHost(host)?Localization.Text("on this PC"):AssistantTransport.IsHomeHost(host)?Localization.Text("on the home network"):provider.Name;
        return name==place?name:name+", "+place;
    }

    internal Button Circle(string name,string icon,Action action,double size=Round)
    {
        var button=UI.Button("",action);UI.LocalizedName(button,name);button.ToolTip=Localization.Text(name);
        button.Width=button.Height=size;button.MinWidth=button.MinHeight=0;button.Padding=new(0);button.Margin=new(7,0,0,0);button.BorderThickness=new(0);button.Tag=new CornerRadius(size/2);
        button.HorizontalContentAlignment=HorizontalAlignment.Center;button.VerticalContentAlignment=VerticalAlignment.Center;button.Background=Raised;button.Foreground=Ink;
        button.Content=StartLineIcons.Ink(icon,Math.Round(size*.48),Ink);return button;
    }
    // A row of the empty chat: a coloured tile and what it does.
    internal Button Way(string name,string icon,string from,string to,Action action)
    {
        var row=new StackPanel{Orientation=Orientation.Horizontal,Margin=new(12,0,12,0)};
        row.Children.Add(StartCards.Tile(icon,StartCards.Gradient(from,to),31));
        var words=UI.Text(Localization.Text(name),13.5,Ink);words.FontWeight=FontWeights.Medium;words.Margin=new(11,0,0,0);words.VerticalAlignment=VerticalAlignment.Center;row.Children.Add(words);
        var button=UI.CaptionButton(name,action);button.Content=row;button.Background=Chip;button.BorderBrush=Line;button.BorderThickness=new(1);button.Tag=new CornerRadius(15);
        button.MinWidth=0;button.MinHeight=51;button.Padding=new(0);button.Margin=new(0,0,0,8);button.HorizontalContentAlignment=HorizontalAlignment.Left;button.HorizontalAlignment=HorizontalAlignment.Stretch;return button;
    }

    // The person's words stand on the right in the accent, answers on the left beside the pet.
    // A picture lies in a frame of the island's glass (owner, on the plan page), plain words stay in the accent.
    internal FrameworkElement Mine(UIElement content,bool picture)
    {
        Border bubble=picture?new GlassBubble(Raised,Tint):new Border{Background=Accent};
        bubble.Child=content;bubble.CornerRadius=new(Bubble,Bubble,Corner,Bubble);bubble.Padding=picture?new(6):new(14.5,9,14.5,10);
        bubble.HorizontalAlignment=HorizontalAlignment.Right;bubble.Margin=new(46,0,0,12);bubble.MaxWidth=picture?320:520;return bubble;
    }
    internal Grid Answer(UIElement content,double? width=null)
    {
        var row=new Grid{Margin=new(0,0,20,12),HorizontalAlignment=HorizontalAlignment.Left};row.ColumnDefinitions.Add(new(){Width=GridLength.Auto});row.ColumnDefinitions.Add(new());
        var pet=NoticeAvatar.CreatePet(29);pet.VerticalAlignment=VerticalAlignment.Bottom;pet.Margin=new(0,0,9,0);row.Children.Add(pet);
        var bubble=new Border{Child=content,Background=Chip,BorderBrush=Line,BorderThickness=new(1),CornerRadius=new(Bubble,Bubble,Bubble,Corner),Padding=new(14,9,14,10)};
        if(width is {} exact)bubble.Width=exact;Grid.SetColumn(bubble,1);row.Children.Add(bubble);return row;
    }
    // Three dots while an answer is being prepared. They stand still when motion is reduced.
    internal Grid Thinking(bool still)
    {
        var dots=new StackPanel{Orientation=Orientation.Horizontal,Height=20,VerticalAlignment=VerticalAlignment.Center};
        double[] rest=[1,.6,.3];
        for(int i=0;i<3;i++)
        {
            var dot=new Ellipse{Width=8,Height=8,Fill=Dots,Opacity=rest[i],Margin=new(i==0?0:5,0,0,0),VerticalAlignment=VerticalAlignment.Center};dots.Children.Add(dot);
            if(still)continue;
            var beat=new DoubleAnimationUsingKeyFrames{Duration=TimeSpan.FromMilliseconds(1200),RepeatBehavior=RepeatBehavior.Forever,BeginTime=TimeSpan.FromMilliseconds(i*180)};
            beat.KeyFrames.Add(new SplineDoubleKeyFrame(rest[i],KeyTime.FromPercent(0)));beat.KeyFrames.Add(new SplineDoubleKeyFrame(1,KeyTime.FromPercent(.3),new(.3,0,.3,1)));
            beat.KeyFrames.Add(new SplineDoubleKeyFrame(.3,KeyTime.FromPercent(.7),new(.3,0,.3,1)));beat.KeyFrames.Add(new SplineDoubleKeyFrame(rest[i],KeyTime.FromPercent(1)));
            // An animation that nobody sees would keep the renderer awake.
            dot.IsVisibleChanged+=(_,_)=>dot.BeginAnimation(UIElement.OpacityProperty,dot.IsVisible?beat:null);
        }
        var row=Answer(dots);AutomationProperties.SetName(row,Localization.Text("Thinking…"));return row;
    }
    internal Button Copy(Action action)
    {
        var icon=StartLineIcons.Ink("ai-copy",13,Muted);var words=UI.Text(Localization.Text("Copy"),12,Muted);words.Margin=new(6,0,0,0);words.VerticalAlignment=VerticalAlignment.Center;
        var button=StartCards.Plain("Copy message",action,new StackPanel{Orientation=Orientation.Horizontal,Children={icon,words}},7);UI.LocalizedName(button,"Copy message");
        button.HorizontalAlignment=HorizontalAlignment.Left;button.Padding=new(5,2,7,2);button.Margin=new(-5,8,0,-3);return button;
    }
    internal void Font(FrameworkElement root){TextElement.SetFontFamily(root,StartCards.Font);TextOptions.SetTextFormattingMode(root,TextFormattingMode.Ideal);}
}
